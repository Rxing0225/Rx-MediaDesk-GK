using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;
using System.IO;

namespace RxMedia {
 public partial class Desk {
    static TextBox Field(Panel p,string text,int height=38,int limit=300){
        var box=Add(p,new TextBox{Height=height,MaxLength=limit,Text=text??""});
        if(height>40){box.AcceptsReturn=true;box.TextWrapping=TextWrapping.Wrap;box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;box.VerticalContentAlignment=VerticalAlignment.Top;}
        return box;
    }
    static Button Soft(string s,Action a){
        var b=Btn(s,a,Pale,Blue);b.FontSize=13;b.Padding=new Thickness(12,6,12,6);return b;
    }
    static CheckBox Check(Panel p,string label,bool value){
        return Add(p,M(new CheckBox{Content=label,IsChecked=value,FontSize=13},0,4,6,3));
    }
    static Expander More(Panel parent,string label,Panel body,bool open=false){
        return Add(parent,M(new Expander{Header=label,Content=body,IsExpanded=open,FontSize=13,Foreground=C(Ink)},0,14,0,3));
    }
    bool Persist(){
        try{state.Write(store.Root);return true;}
        catch(Exception ex){Toast("保存失败，请检查本地目录。"+ex.Message);return false;}
    }
    bool SaveConfig(){
        try{state.WriteConfig(store.Root);return true;}
        catch(Exception ex){Toast("模型配置未保存。"+ex.Message);return false;}
    }
    string savedMessage="";
    void Settings(){SettingsWindow().ShowDialog();RenderWork();}
    Sheet SettingsWindow(){
        var s=new Sheet(this,"设置","管理模型和热点来源。已有默认服务时，可以直接开始对话。",636);
        s.Height=580;
        var disk=GridOf("*,Auto");
        var infoDisk=Add(disk,Stack());
        Add(infoDisk,Txt("数据存储位置",14,Ink,true));
        Add(infoDisk,Txt(store.Root,12,Sub)).ToolTip=store.Root;
        Add(disk,Soft("查看 / 更改",()=>StorageSheet(s).ShowDialog()),1);
        Add(s.Body,M(Box(M(disk,14,8,12,8),Pale,12),0,0,0,7));
        var list=Add(s.Body,M(Stack(),0,6));
        Action draw=null;
        Action<Provider,bool> editor=(original,copy)=>{
            savedMessage="";
            var w=ProviderWindow(s,original,copy);w.ShowDialog();draw();
            if(savedMessage!="")s.View.ScrollToTop();
        };
        draw=()=>{
            list.Children.Clear();
            if(savedMessage!=""){
                var msg=GridOf("*,Auto");Add(msg,Txt(savedMessage,13,Green,true));
                Add(msg,Small("去对话试试  ›",()=>{s.Close();showStart=true;Go("chat");input.Focus();}),1);
                Add(list,M(Box(M(msg,12,5,6,5),"#E8F8F1",12),0,0,0,8));
            }
            var top=Add(list,GridOf("*,Auto"));Add(top,Txt("模型服务",15,Ink,true));
            Add(top,Soft("＋ 添加服务",()=>editor(null,false)),1);
            foreach(var p in state.Providers){
                var r=GridOf("*,Auto,Auto,Auto");
                var t=Add(r,M(Stack(),0,0,7));
                Add(t,Txt(p.ToString(),14,Ink,true)).ToolTip=p.ToString();
                var info=Add(t,M(Txt(p.Protocol+"  ·  "+(p.Secret==""?"未填密钥":"密钥已加密"),12,Sub),0,4));
                string last=p.LastCheck==""?(p.OutTokens>0?"已有模型用量记录 · 未单独测试连接":"未单独测试连接"):(p.CheckOk?"连接正常":"测试失败")+"  ·  "+p.LastCheck+"  ·  "+p.CheckMs+" ms";
                Add(t,M(Txt(last,12,p.LastCheck==""?Sub:p.CheckOk?Green:"#BC3634"),0,4)).ToolTip=p.CheckSummary;
                if(p.Id==state.DefaultId)Add(r,M(Pill("默认",Blue,Pale),0,0,5),1);
                else Add(r,Small("设为默认",()=>{string old=state.DefaultId;state.DefaultId=p.Id;if(!SaveConfig()){state.DefaultId=old;s.Fail("未能保存默认服务。");return;}savedMessage="已设为默认服务";draw();}),1);
                Add(r,IconBtn("\uE8C8",()=>editor(p,true),"复制配置，不含密钥"),2);
                Add(r,M(Soft("编辑",()=>editor(p,false)),5),3);
                Add(list,M(Box(M(r,14,12,11,12),"#F8FAFD",13,Line),0,10));
            }
            if(state.Providers.Count==0){
                var g=GridOf("*,Auto");var left=Add(g,Stack());
                Add(left,Txt("连接第一个模型",15,Ink,true));
                Add(left,M(Txt("选择官方服务、本机网关或兼容接口。",13,Sub),0,5));
                Add(g,Primary("开始连接",()=>editor(null,false)),1);
                Add(list,M(Box(M(g,14,15,14,15),Pale,12),0,12));
            }
        };
        draw();
        s.Label("偏好设置");
        Action<string,string,Action> setting=(label,desc,act)=>{
            var v=GridOf("*,24");
            var text=Add(v,Stack());
            Add(text,Txt(label,14,Ink,true));Add(text,M(Txt(desc,12,Sub),0,4));
            Add(v,Glyph("\uE76C",12,Sub),1);
            var button=Add(s.Body,M(Btn(v,act,"White"),0,0,0,8));
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(14,10,11,10);
            button.BorderBrush=C(Line);button.BorderThickness=new Thickness(1);A11y(button,label);
        };
        setting("图片缓存","查看占用、调整位置与保留时间，清理临时封面",()=>PictureSettings(s));
        setting("任务模型","为诊断、选题和改写分别选择模型",()=>{Routes(s);draw();});
        setting("热点来源与更新频率","调整订阅、关注词与联网方式",()=>Sources(s));
        Add(s.Body,M(Para("模型密钥由 Windows DPAPI 加密，仅本机当前用户可解密。工作台会将对话与所选资料发送给指定服务。",12),0,5));
        if(tray!=null)Add(s.Buttons,Small("退出工作台",()=>{
            if(DownloadCount()>0){s.Fail("还有下载任务，请先等待完成或在视频下载中取消。");return;}
            if(job!=null||!string.IsNullOrWhiteSpace(input.Text)||pieceName!=""){s.Fail("请先处理对话草稿或等待当前任务结束。");return;}
            s.Close();Dispatcher.BeginInvoke(new Action(Quit));
        })).HorizontalAlignment=HorizontalAlignment.Left;
        Add(s.Buttons,Primary("完成",()=>s.Close()),2).IsDefault=true;return s;
    }
    void Routes(Window parent){
        var s=new Sheet(parent,"任务模型","没有指定模型的任务会沿用默认服务。",565);
        var controls=new Dictionary<string,ComboBox>();
        foreach(var task in Studio.Jobs){
            var g=Add(s.Body,M(GridOf("130,*"),0,6));Add(g,Txt(task));string id;state.Routes.TryGetValue(task,out id);
            controls[task]=A11y(Add(g,Pick(new object[]{"默认模型"}.Concat(state.Providers),1+state.Providers.FindIndex(v=>v.Id==id)),1),task+"使用的模型");
        }
        s.ActionBar("保存",()=>{
            var old=new Dictionary<string,string>(state.Routes);foreach(var pair in controls){var p=pair.Value.SelectedItem as Provider;if(p==null)state.Routes.Remove(pair.Key);else state.Routes[pair.Key]=p.Id;}
            if(!SaveConfig()){state.Routes=old;s.Fail("分配未保存，请检查目录权限。");return;}s.Close();
        });s.ShowDialog();
    }
    void Sources(Window parent){
        var s=new Sheet(parent,"热点与搜索","默认只读公开订阅，另可启用关注词搜索。退出后停止。",580);
        var useAi=Check(s.Body,"同步 AIHOT 精选、热点与额度事件（公开只读）",state.AiFeed);
        var dance=Check(s.Body,"有舞蹈账号时同步两个公开舞蹈频道（YouTube）",state.DanceFeed);
        var xFeed=Check(s.Body,"推荐 X（推特）公开帖和单帖摘录",lib.XEnabled);
        var skills=Check(s.Body,"推荐 GitHub 热门 Skill · 仅读取公开说明",lib.Skills);
        var charts=Check(s.Body,"用抖音、百度的热门话题筛选内容，获取哔哩哔哩热门作品",lib.Charts);
        var enabled=Check(s.Body,"工作台运行时自动更新",state.Scheduled);
        s.Label("更新间隔（分钟）");var interval=A11y(Field(s.Body,state.Minutes.ToString()),"更新间隔（分钟）");
        var automatic=Check(s.Body,"自动分析高匹配新内容（使用热点分析模型，可能计费）",lib.Automatic);
        var brief=Check(s.Body,"自动分析时，为外语帖子和技能补充中文摘要",lib.Digests);
        Add(s.Body,Para("每轮另用最多 3 次模型，每次最多摘编 4 条公开帖子或技能。深度分析时使用定位、近期作品标题和公开摘要，不发送图片或视频。",12));
        s.Label("每轮最多深度分析几条（1 至 10，全部账号合计）");var cap=Field(s.Body,lib.AutoCount.ToString());
        s.Label("重点关注的词，用逗号分隔");var key=A11y(Field(s.Body,state.Keywords,66,900),"关注词");
        s.Label("公开 RSS / Atom 订阅，每行一个名称和网址");
        var feeds=A11y(Field(s.Body,state.Feeds==""?Radar.Feeds:state.Feeds,132,7000),"订阅地址");
        Add(s.Body,M(Soft("恢复默认来源",()=>feeds.Text=Radar.Feeds),0,5)).HorizontalAlignment=HorizontalAlignment.Left;
        s.Label("DeepSeek 官方服务");
        var web=Check(s.Body,"允许对话按需联网搜索和阅读链接",state.Web);
        var api=Check(s.Body,"对标、求助检索和主页分析可用独立搜索 / 抓取（单独计费）",state.Structured);
        var watch=Check(s.Body,"每轮也查公开网页中的关注词（每轮至多 2 次独立搜索）",state.WatchOnline);
        if(state.Health!="")s.Info("上次刷新  "+state.Last,state.Health);
        s.ActionBar("保存",()=>{
            int m;if(!int.TryParse(interval.Text,out m)||m<1||m>10080){s.Fail("请输入 1 到 10080 分钟。");return;}
            var lines=feeds.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            if(lines.Length>25||lines.Any(z=>Studio.Public(Regex.Match(z,@"https?://\S+").Value)=="")){s.Fail("请检查订阅地址，每行一个，最多 25 个。");return;}
            int max;if(!int.TryParse(cap.Text,out max)||max<1||max>10){s.Fail("每轮分析数量请输入 1 至 10。");return;}
            var prior=state.ShallowCopy();bool was=lib.Automatic,chartsBefore=lib.Charts,oldX=lib.XEnabled,oldSkills=lib.Skills,oldBrief=lib.Digests;lib.Digests=brief.IsChecked==true;lib.Skills=skills.IsChecked==true;lib.XEnabled=xFeed.IsChecked==true;int oldMax=lib.AutoCount;
            lib.Automatic=automatic.IsChecked==true;lib.AutoCount=max;lib.Charts=charts.IsChecked==true;
            state.DanceFeed=dance.IsChecked==true;state.AiFeed=useAi.IsChecked==true;state.Feeds=feeds.Text.Trim();state.Minutes=m;state.Scheduled=enabled.IsChecked==true;state.Keywords=key.Text.Trim();
            state.Structured=api.IsChecked==true;state.Web=web.IsChecked==true;state.WatchOnline=watch.IsChecked==true&&state.Structured;
            if(!Persist()){state=prior;lib.Automatic=was;lib.AutoCount=oldMax;lib.Charts=chartsBefore;lib.XEnabled=oldX;lib.Skills=oldSkills;lib.Digests=oldBrief;s.Fail("设置未保存，已保留原订阅和更新频率。");return;}s.Close();
        });
        s.ShowDialog();
    }
 }
}
