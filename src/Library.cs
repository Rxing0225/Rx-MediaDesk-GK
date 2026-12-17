using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
namespace RxMedia {
 public partial class Desk {
    string ideaMode="选题";
    DateTime month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
    SourceItem OriginOf(Idea i){var src=i.Origin??(Studio.Public(i.Link)!=""?Sources26.Imported(i.Link,i.Title):null);return Editorial.Signal(src)?null:src;}
    void OpenIdea(Idea i){
        var src=OriginOf(i);Detail(src==null?null:Evaluate(src,Preferences(Accounts().FirstOrDefault(a=>a.Id==i.Scope))),i);
    }
    static string Performance(Idea item){
        if(item.State!="已发布"||item.Plays<0)return "";
        return "播放 "+Num(item.Plays)+(item.Engagements<0?"":"  ·  互动 "+Num(item.Engagements)+(item.Plays>0?"  ·  互动率 "+(100.0*item.Engagements/item.Plays).ToString("0.0")+"%":""));
    }
    static double Median(IEnumerable<double> data){
        var values=data.OrderBy(x=>x).ToArray();if(values.Length<3)return 0;
        return (values[(values.Length-1)/2]+values[values.Length/2])/2;
    }
    int CompareResults(Idea item,Idea old){
        if(item.Result!=0||item.Plays<0)return item.Result;
        var baseline=state.Ideas.Where(i=>i!=old&&i!=item&&i.Scope==item.Scope&&i.Fresh==item.Fresh&&i.Platform==item.Platform&&i.State=="已发布"&&i.Plays>0&&string.CompareOrdinal(i.Day,item.Day)<=0)
            .OrderByDescending(x=>x.Day).Take(12).ToList();
        double views=Median(baseline.Select(i=>(double)i.Plays));if(views<=0)return 0;
        double rate=Median(baseline.Where(i=>i.Engagements>=0).Select(i=>(double)i.Engagements/i.Plays));
        double value=item.Plays/views;
        if(rate>0&&item.Plays>0&&item.Engagements>=0)value=.5*Math.Min(value,3)+.5*Math.Min(3,item.Engagements/(double)item.Plays/rate);
        return value>1.2?1:value<.8?3:2;
    }
    void RecordOutcome(Idea item,Idea old){
        if(old!=null&&old.State==item.State&&old.Result==item.Result&&old.Scope==item.Scope&&old.Link==item.Link&&old.Plays==item.Plays&&old.Engagements==item.Engagements&&old.Platform==item.Platform&&old.Title==item.Title)return;
        if(old!=null&&old.State=="已发布"){
            var key=old.Origin!=null?IdOf(old.Origin):"manual-"+old.Title;
            lib.Signals.RemoveAll(s=>s.Scope==scopeOf(old.Scope)&&s.Key==key&&s.Action.StartsWith("发布表现"));
        }
        if(item.Scope==""||item.State!="已发布")return;
        int result=CompareResults(item,old);if(result==0||result==2)return;
        var src=item.Origin??new SourceItem{Title=item.Title,Source=item.Platform};
        Teach(item.Scope,src,(result==1?"发布表现优于平时":"发布表现低于平时")+(item.Result==0?" · 数据":" · 自评"),result==1?9:-8);
    }
    void LocalArt(Sheet s,Idea item){
        var row=Add(s.Body,M(GridOf("*,Auto"),0,6));
        var note=Add(row,Txt(item.ArtKey!=""?"已设置本地封面":item.Origin!=null?"将沿用来源封面":"可从本地图片或视频提取预览",13,Sub));
        var picture=Add(s.Body,Stack());
        Action paint=()=>{
            picture.Children.Clear();
            if(item.ArtKey!="")Add(picture,Thumb(null,172,103,item.ArtKey,item.Title,true)).HorizontalAlignment=HorizontalAlignment.Left;
        };
        paint();bool pendingArt=false;
        Add(row,Soft("选择封面 / 视频",async ()=>{
            if(pendingArt)return;
            var dlg=new Microsoft.Win32.OpenFileDialog{Title="选择本地封面或视频，仅保留缩略图",Filter="封面与视频|*.jpg;*.jpeg;*.png;*.bmp;*.mp4;*.mov;*.mkv;*.webm;*.avi"};
            if(dlg.ShowDialog(s)!=true)return;
            pendingArt=true;note.Text="正在读取本地画面…";s.Buttons.IsEnabled=false;
            try{
                var path=dlg.FileName;
                item.ArtKey=await Task.Run(()=>Photos.Local(store.Root,path,life.Token));
                note.Text="本机预览 · 不上传原文件";paint();
            }catch(Exception ex){s.Fail("读取失败。"+Studio.Cut(ex.Message,85));note.Text="可换用本地 JPG 或 PNG。";}
            finally{pendingArt=false;s.Buttons.IsEnabled=true;}
        }),1);
    }
    void IdeaTile(Panel rows,Idea i,bool recent){
        var src=OriginOf(i);
        var outer=GridOf("155,*");
        Add(outer,Thumb(src,148,119,i.ArtKey,i.Title,true));
        var panel=Add(outer,M(Stack(),10,0,0,0),1);
        var line=Add(panel,GridOf("Auto,*,Auto"));
        Add(line,Pill((recent?"刚保存 · ":"")+(Overdue(i)?"逾期 · ":i.Day==DateTime.Today.ToString("yyyy-MM-dd")&&i.State!="已发布"&&i.State!="暂缓"?"今天 · ":"")+i.State,Overdue(i)?"#A04D12":Blue,Overdue(i)?"#FFF1E7":Pale));
        var a=book.Accounts.FirstOrDefault(x=>x.Id==i.Scope);
        Add(line,M(Txt((a==null?"通用":a.Name)+"   ·   "+PlanLabel(i),12,Sub),8),1);
        Add(line,Small("编辑",()=>EditIdea(i,null,null,i.Scope)),2);
        Add(panel,M(Lines(i.Title,16,2,Ink,true),0,3)).ToolTip=i.Title;
        var origin=Add(panel,M(new WrapPanel(),0,5));
        if(src!=null){Add(origin,SourceBadge(Sources26.Platform(src)));Add(origin,M(Txt("来源  →",12,Sub),4,0,7));}
        else if(i.Kind!="")Add(origin,M(Txt(i.Kind+"  · ",12,Sub),0,0,4));
        Add(origin,SourceBadge(i.Platform));Add(origin,M(Txt(i.State=="已发布"?"已发布":"计划发布",12,Sub),6));
        string copy=i.Body!=""?i.Body:src!=null?Abstract(src):"点击编辑补充内容或封面";
        Add(panel,M(Lines(copy.Replace("\n"," "),13,2,Sub),0,5));
        if(i.OriginReason!="")Add(panel,M(Txt(i.OriginReason,12,Blue),0,4));
        if(Performance(i)!="")Add(panel,M(Txt(Performance(i),13,Green),0,4));
        if(i.Outcome!="")Add(panel,M(Lines("发布表现  "+i.Outcome,13,1,Green),0,4));
        var act=Add(panel,M(new WrapPanel(),0,5));
        Add(act,Soft("详情",()=>OpenIdea(i)));
        Add(act,Small("复制文案",()=>Copy(PublishText(i.Title+"\n"+i.Body))));
        Add(act,Small("拟标题",()=>ForIdea(i,"给这个选题拟三个标题")));
        Add(act,Small("多平台改写",()=>ForIdea(i,AdaptRequest)));
        if(i.State=="已发布"||i.Outcome!="")Add(act,Small("复盘",()=>ForIdea(i,"分析已记录的发布结果，复盘下一步。")));
        else Add(act,Small("发布前检查",()=>ForIdea(i,"只根据选题和样片的文字描述，列出发布前应该核对的三件事。没有真实数据，别假设已经发布。控制在 160 字。")));
        if(src!=null&&VideoFetch.IsPost(Sources26.Original(src)))Add(act,Small("下载视频",()=>DownloadWindow(Sources26.Original(src),src.Title)));
        if(src!=null)Add(act,Small("原平台",()=>OpenLink(Sources26.Original(src))));
        var card=Add(rows,M(Box(M(outer,13,12,14,10),"White",14,Line),0,7,6,1));
        Inspect(card,()=>OpenIdea(i),i.Title,copy);
    }
    void Collections(Grid g){
        ideaSearch=null;
        var rows=Stack();readingScroll=Add(g,Scroll(rows),0,3);
        bool stars=ideaMode=="灵感收藏";
        Add(g,M(Para(stars?"收藏原始内容，点「加入选题」后才进入制作清单。":"高匹配热点生成的建议。点「采用」核对后保存，原文与分析会保留。",13),0,10,0,10),0,2);
        int count=0;
        if(stars){
            var items=lib.Stars.Where(ActiveStar).Where(b=>!Editorial.Signal(b.Item)).ToList();count=items.Count;
            foreach(var b in items.Take(ideaLimit)){
                var a=Accounts().FirstOrDefault(z=>scopeOf(z.Id)==b.Scope);
                NewsTile(rows,Evaluate(b.Item,Preferences(a)),0,0);
            }
        }else{
            var items=lib.Studies.Where(x=>!Editorial.Signal(x.Item)&&!Rejected(x)).Where(x=>state.Focus!=""?x.Scope==scopeOf(state.Focus):x.Scope==""||Accounts().Any(a=>scopeOf(a.Id)==x.Scope)).ToList();
            count=items.Count;
            foreach(var x in items.Take(ideaLimit)){
                var a=Accounts().FirstOrDefault(z=>scopeOf(z.Id)==x.Scope);var f=Evaluate(x.Item,Preferences(a));
                var grid=GridOf("145,*");Add(grid,Thumb(x.Item,136,115));
                var p=Add(grid,Stack(),1);
                Add(p,Txt((a==null?"通用":a.Name)+"   ·   来源 "+Sources26.Platform(x.Item)+"   ·   "+x.When,12,Sub));
                Add(p,M(Lines(x.Topic,16,2,Ink,true),0,6));
                bool changed=Basis(a==null?"":a.Id)!=x.Basis;
                Add(p,M(Lines(f.Excluded?"历史分析 · "+f.Reason:changed?"定位或已发作品有更新，建议在详情中重新分析。":x.Why,13,2,Blue),0,4));
                Add(p,M(Lines(x.Angle,13,2,Sub),0,4));
                var buttons=Add(p,M(new WrapPanel(),0,6));
                Add(buttons,Soft("采用",()=>SaveNews(f,x)));Add(buttons,Small("详情",()=>Detail(f,null)));Add(buttons,Small("原平台",()=>OpenLink(Sources26.Original(x.Item))));
                var card=Add(rows,M(Box(M(grid,14,13,12,11),"White",14,Line),0,0,6,10));
                Inspect(card,()=>Detail(f,null),x.Topic,x.Why+"\n"+x.Cause);
            }
        }
        if(count==0){
            Add(rows,Center(M(Txt(stars?"还没有收藏":"还没有 AI 推荐选题",18,Ink,true),0,54)));
            Add(rows,Center(M(Para(stars?"在热点卡片点「收藏」，也可以导入作品。":"选择账号后，打开一条热点的详情，点「用模型深入分析」。",13),0,9,0,12)));
            Add(rows,Center(Soft("去热点发现",()=>Go("radar"))));
        }else if(count>ideaLimit)Add(rows,Soft("查看更多",()=>{ideaLimit+=12;KeepPage();}));
    }
    void Kanban(StackPanel rows,List<Idea> items,TextBlock summary){
        summary.Text=items.Count+" 条  ·  拖动卡片改变状态，点卡片编辑。发布和排期需要核对日期。";
        var rail=Stack(true);
        var sc=Add(rows,new ScrollViewer{Content=rail,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        sc.MaxHeight=Math.Max(180,ActualHeight-239);
        foreach(string stage in new[]{"待创作","创作中","待发布","已排期","已发布","暂缓"}){
            var list=items.Where(x=>x.State==stage).ToList();
            var column=GridOf("*","Auto,*");var inside=Stack();
            var frame=Add(rail,M(Box(M(column,8,11,8,8),"#EDF2F9",14),0,8,9,0));
            frame.Width=222;frame.Height=Math.Max(144,sc.MaxHeight-39);frame.AllowDrop=true;
            Add(column,M(Txt(stage+"   "+list.Count,14,Ink,true),4,0,0,9));Add(column,Scroll(inside),0,1);
            frame.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(typeof(Idea))?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
            frame.Drop+=(s,e)=>{
                var moved=e.Data.GetData(typeof(Idea)) as Idea;if(moved==null||!state.Ideas.Contains(moved)||moved.State==stage)return;
                e.Handled=true;
                if(stage=="已发布"||stage=="已排期"||moved.State=="已发布"){
                    EditIdea(moved,null,null,moved.Scope,stageOverride:stage);return;
                }
                var before=moved.State;var day=moved.Day;var time=moved.Time;moved.State=stage;
                if(stage=="待创作"){moved.Day="";moved.Time="";}
                if(!Persist()){moved.Day=day;moved.Time=time;moved.State=before;return;}RenderWork();Toast("状态已更新为「"+stage+"」");
            };
            int shown=0;Action more=null;more=()=>{
                foreach(var i in list.Skip(shown).Take(12)){
                    var p=Stack();Add(p,Thumb(OriginOf(i),0,91,i.ArtKey,i.Title,true));Add(p,M(Lines(i.Title,14,2,Ink,true),0,6));
                    Add(p,M(Txt(i.Platform+"  ·  "+PlanLabel(i),12,Sub),0,4));
                    var card=Add(inside,M(Box(M(p,8,8,8,9),"White",11,Line),0,0,4,8));card.Cursor=Cursors.Hand;card.ToolTip=i.Title+"\n"+Studio.Cut(i.Body,120);
                    Point start=new Point();bool held=false;
                    card.MouseLeftButtonDown+=(s,e)=>{held=true;start=e.GetPosition(card);card.CaptureMouse();};
                    card.MouseMove+=(s,e)=>{if(held&&e.LeftButton==MouseButtonState.Pressed&&(e.GetPosition(card)-start).Length>7){
                        held=false;card.ReleaseMouseCapture();DragDrop.DoDragDrop(card,new DataObject(typeof(Idea),i),DragDropEffects.Move);
                    }};
                    card.MouseLeftButtonUp+=(s,e)=>{if(!held)return;held=false;card.ReleaseMouseCapture();EditIdea(i,null,null,i.Scope);};
                }
                shown+=12;
                if(shown<list.Count){Button load=null;load=Add(inside,Soft("更多",()=>{inside.Children.Remove(load);more();}));}
            };more();
        }
    }
    void CalendarView(StackPanel rows,List<Idea> items,TextBlock summary){
        summary.Text="点日期新增排期，点已有选题查看详情。日期按本机时间展示。";
        var bar=Add(rows,M(GridOf("Auto,Auto,Auto,*,Auto"),0,6));
        Add(bar,Small("‹ 上月",()=>{month=month.AddMonths(-1);RenderWork();}));
        Add(bar,Txt(month.ToString("yyyy 年 M 月"),16,Ink,true),1);
        Add(bar,Small("下月 ›",()=>{month=month.AddMonths(1);RenderWork();}),2);
        Add(bar,Soft("本月",()=>{month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);RenderWork();}),4);
        var grid=Add(rows,M(GridOf("*,*,*,*,*,*,*","Auto,Auto,Auto,Auto,Auto,Auto,Auto"),0,8,3,0));
        for(int j=0;j<7;j++)Add(grid,Center(Txt("周"+"一二三四五六日"[j],12,Sub)),j);
        int start=((int)month.DayOfWeek+6)%7;
        for(int n=0;n<DateTime.DaysInMonth(month.Year,month.Month);n++){
            DateTime day=month.AddDays(n);string key=day.ToString("yyyy-MM-dd");
            var v=Stack();var b=Add(grid,M(Box(v,day==DateTime.Today?Pale:"White",9,day==DateTime.Today?"#9CC4FF":Line),2,3,2), (n+start)%7,1+(n+start)/7);
            b.MinHeight=69;
            var dayBtn=Add(v,Small(day.Day+(day==DateTime.Today?" 今天":""),()=>EditIdea(null,"",new List<SourceItem>(),state.Focus,day)));
            dayBtn.ToolTip="添加 "+key+" 的排期";
            foreach(var i in items.Where(z=>z.Day==key)){
                var btn=Add(v,M(Btn(Txt((i.Time!=""?i.Time+" ":"")+i.Title,12,i.State=="已发布"?Green:Blue),()=>OpenIdea(i),i.State=="已发布"?"#E6F7EF":Pale,Blue,i.Title+"  ·  "+i.Platform+"  ·  "+i.State),3,1,3,3));
                btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Padding=new Thickness(4,3,4,3);
            }
        }
        var unscheduled=items.Where(x=>x.Day=="").ToList();
        Add(rows,M(Txt("未排期   "+unscheduled.Count,14,Ink,true),0,12));
        foreach(var i in unscheduled.Take(ideaLimit))IdeaTile(rows,i,false);
        if(unscheduled.Count>ideaLimit)Add(rows,Small("查看更多未排期",()=>{ideaLimit+=12;KeepPage();}));
    }
 }
}
