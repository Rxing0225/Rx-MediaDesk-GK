using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Globalization;

namespace RxMedia {
 public class Sheet:UI {
    public readonly StackPanel Body=Stack();
    public readonly Grid Buttons=GridOf("*,Auto,Auto");
    readonly TextBlock error=Para("",13,"#BA374C");
    public readonly ScrollViewer View;
    public Sheet(Window owner,string name,string caption,double width=540) {
        Base(this,name+"  ·  Rx-自媒体工作台");Owner=owner;ShowInTaskbar=false;
        Width=width;Height=680;SizeToContent=SizeToContent.Manual;ResizeMode=ResizeMode.NoResize;
        var frame=GridOf("*","Auto,*,Auto,Auto");Content=frame;
        var intro=Add(frame,M(Stack(),24,17,24,10));
        Add(intro,Txt(name,21,Ink,true));Add(intro,M(Para(caption,13),0,4,0,0));
        View=Add(frame,Scroll(M(Body,24,0,24,14)),0,1);
        View.PanningMode=PanningMode.VerticalOnly;
        error.MaxHeight=48;error.LineHeight=21;error.Margin=new Thickness(24,0,24,0);error.TextTrimming=TextTrimming.CharacterEllipsis;
        Add(frame,error,0,2);
        var bottom=Add(frame,Box(M(Buttons,24,12,24,14),"#F7F9FC",0),0,3);
        bottom.BorderBrush=C(Line);bottom.BorderThickness=new Thickness(0,1,0,0);
        Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){Close();e.Handled=true;}};
    }
    public void Info(string label,string body){
        Label(label);Add(Body,Para(body));
    }
    public void Label(string label){Add(Body,M(Txt(label,13,Ink,true),0,15,0,7));}
    public void Fail(string text){error.Foreground=C("#B92839");error.Text=text;error.ToolTip=text;}
    public void Success(string text){error.Foreground=C(Green);error.Text=text;error.ToolTip=text;}
    public void Aim(Control c){c.BringIntoView();c.Focus();Keyboard.Focus(c);}
    public void ActionBar(string label,Action save){
        Add(Buttons,M(Btn("取消",()=>Close(),"#E9EDF5",Sub),0,0,10),1).Height=40;
        Add(Buttons,Primary(label,save),2).IsDefault=true;
    }
    public void OnlyClose(){Add(Buttons,Primary("知道了",()=>Close()),2).IsDefault=true;}
 }

 public partial class Desk {
    Sheet AccountSheet(Entry a){
        bool fresh=a==null;
        var p=new Sheet(this,fresh?"添加账号":"编辑账号","每个账号使用独立的浏览器目录，首次打开后请手动登录。");
        p.Label("账号或品牌名称");
        var name=Add(p.Body,new TextBox{Text=fresh?"":a.Name,MaxLength=36});
        System.Windows.Automation.AutomationProperties.SetName(name,"账号名称");
        p.Label("分组（选填）");
        var groupRow=Add(p.Body,GridOf("*,145"));
        var groupName=Add(groupRow,new TextBox{MaxLength=30,Text=fresh?(group??""):a.Group});
        System.Windows.Automation.AutomationProperties.SetName(groupName,"账号分组");
        var groups=book.Accounts.Select(x=>x.Group).Where(x=>x.Length>0).Distinct().OrderBy(x=>x).ToList();
        var pickGroup=Add(groupRow,M(Pick(new[]{"已有分组"}.Concat(groups)),9),1);
        pickGroup.IsEnabled=groups.Count>0;
        pickGroup.SelectionChanged+=(s,e)=>{if(pickGroup.SelectedIndex>0){groupName.Text=pickGroup.SelectedItem.ToString();pickGroup.SelectedIndex=0;}};
        p.Label("浏览器");
        var engines=new[]{"Chrome","Edge"};
        var engine=Add(p.Body,Pick(engines,fresh?(Browser.Find("Chrome")==null?1:0):Array.IndexOf(engines,a.Browser)));
        var warning=Add(p.Body,M(Para("",12,"#A75D08"),0,3));warning.Visibility=Visibility.Collapsed;
        engine.SelectionChanged+=(s,e)=>{
            string choice=(string)engine.SelectedItem;
            warning.Text=Browser.Find(choice)==null?"本机未找到 "+choice+"，请改选已安装的浏览器。":
                !fresh&&a.Browser!=choice?"切换后使用另一套登录数据，原浏览器的数据仍会保留。":"";
            warning.Visibility=warning.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        };
        p.Label("平台首页（可多选）");
        var choices=Add(p.Body,GridOf("*,*,*","Auto,Auto,Auto"));
        var checks=new List<CheckBox>();
        for(int i=0;i<Site.All.Length;i++){
            var site=Site.All[i];
            var cb=Add(choices,M(new CheckBox{Content=site.Name,IsChecked=fresh?platform.SelectedItem==site:a.Sites.Contains(site.Key),ToolTip=site.Url},0,0,i%3==2?0:7,7),i%3,i/3);
            checks.Add(cb);
        }
        Add(p.Body,Para("多选会在同一窗口打开多个标签。同一平台的不同账号请分别添加。"));
        if(!fresh){
            var archive=Add(p.Buttons,Btn("归档账号",()=>{p.Close();Archive(a,true);},"Transparent","#AB5160"));
            archive.HorizontalAlignment=HorizontalAlignment.Left;archive.Padding=new Thickness(0,6,10,6);
        }
        p.ActionBar(fresh?"添加账号":"保存修改",()=>{
            var sites=Site.All.Where((s,i)=>checks[i].IsChecked==true).Select(s=>s.Key).ToList();
            var item=new Entry{Id=fresh?Guid.NewGuid().ToString("N"):a.Id,Name=name.Text.Trim(),Group=groupName.Text.Trim(),Browser=(string)engine.SelectedItem,Sites=sites};
            if(item.Name.Length==0){p.Fail("请填写账号或品牌名称。");name.Focus();return;}
            if(book.Accounts.Any(v=>v.Id!=item.Id&&v.Name.Equals(item.Name,StringComparison.OrdinalIgnoreCase))){p.Fail("账号名称已存在，请换个名称或从已归档中恢复。");return;}
            if(item.Group=="未分组")item.Group="";
            if(sites.Count==0){p.Fail("请至少选择一个平台。");return;}
            if(Browser.Find(item.Browser)==null){p.Fail("本机未找到所选浏览器。");return;}
            try{Browser.CheckPolicy(item.Browser);}catch(Exception ex){p.Fail(ex.Message);return;}
            if(!fresh&&(item.Browser!=a.Browser||!item.Sites.SequenceEqual(a.Sites))){
                if(Busy(a)||Running(a)){p.Fail("更换浏览器或平台前，请先关闭这个账号的窗口。");return;}
            }
            if(Save(b=>{if(fresh)b.Accounts.Insert(0,item);else b.Accounts[b.Accounts.FindIndex(x=>x.Id==item.Id)]=item;})){
                p.Close();if(fresh&&job==null&&!HasDraft())SwitchFocus(item.Id,false);
                if(fresh&&section=="chat"&&state.Focus==item.Id){showStart=true;Go("chat");Toast("已添加「"+item.Name+"」。可以导入作品或从白号起步。");return;}
                Go("all");Toast(fresh?"已添加「"+item.Name+"」，点击账号名即可打开":"已保存修改");
            }
        });
        System.Windows.Automation.AutomationProperties.SetName(engine,"浏览器");
        System.Windows.Automation.AutomationProperties.SetName(pickGroup,"已有分组");
        p.Loaded+=(s,e)=>name.Focus();return p;
    }
    void EditAccount(Entry a){AccountSheet(a).ShowDialog();}
    Sheet NoteSheet(Entry chosen,Note prior){
        bool edit=prior!=null;
        var p=new Sheet(this,edit?"编辑记录":"新增运营记录","同一账号的每个平台每天可保存一条记录。");
        var accounts=book.Accounts.Where(x=>!x.Archived).ToList();
        p.Label("账号与平台");
        var pair=Add(p.Body,GridOf("*,184"));
        var owner=Add(pair,Pick(accounts,chosen==null?0:accounts.FindIndex(x=>x.Id==chosen.Id)));
        var site=Add(pair,M(new ComboBox(),10),1);
        Action setSites=()=>{
            site.Items.Clear();
            var v=owner.SelectedItem as Entry;
            if(v==null)return;
            foreach(var k in v.Sites)site.Items.Add(Site.Get(k));
            if(edit&&!v.Sites.Contains(prior.SiteKey))site.Items.Add(Site.Get(prior.SiteKey));
            var initial=edit?Site.Get(prior.SiteKey):platform.SelectedItem as Site;
            site.SelectedIndex=initial!=null&&site.Items.Contains(initial)?site.Items.IndexOf(initial):0;
        };
        owner.SelectionChanged+=(s,e)=>setSites();setSites();
        if(edit)owner.IsEnabled=site.IsEnabled=false;
        p.Label("记录日期");
        var date=Add(p.Body,new DatePicker{SelectedDate=edit?DateTime.ParseExact(prior.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture):DateTime.Today,
            DisplayDateEnd=DateTime.Today,Height=36,FontSize=14,Padding=new Thickness(8,5,5,3),BorderBrush=C(Line)});
        var stats=Add(p.Body,GridOf("*,*","Auto,Auto"));
        Add(stats,M(Txt("粉丝数",13,Ink,true),0,15,0,7));
        Add(stats,M(Txt("当日发布数",13,Ink,true),6,15,0,7),1);
        var fans=Add(stats,M(new TextBox{MaxLength=13},0,0,6),0,1);
        var posts=Add(stats,M(new TextBox{MaxLength=8},6),1,1);
        p.Label("运营笔记");
        var memo=Add(p.Body,new TextBox{TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,Height=99,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=2000});
        if(edit){fans.Text=prior.Fans.ToString();posts.Text=prior.Posts.ToString();memo.Text=prior.Memo;}
        var recent=Add(p.Body,M(Para("",12,Sub),0,7));
        Action showRecent=()=>{
            var v=owner.SelectedItem as Entry;var s=site.SelectedItem as Site;if(v==null||s==null)return;
            if(date.SelectedDate.HasValue&&book.Notes.Any(n=>n!=prior&&n.Owner==v.Id&&n.SiteKey==s.Key&&n.Day==date.SelectedDate.Value.ToString("yyyy-MM-dd"))){recent.Text="这一天已有记录，请到「运营记录」编辑，或改选日期。";return;}
            var last=book.Notes.Where(n=>n.Owner==v.Id&&n.SiteKey==s.Key).OrderByDescending(n=>n.Day).FirstOrDefault();
            recent.Text=last==null?"粉丝数、发布数、笔记任选一项填写即可。":
                "最近记录  "+last.Day+"    粉丝  "+(last.Fans.HasValue?last.Fans.Value.ToString("N0"):"—")+"    发布  "+(last.Posts.HasValue?last.Posts.Value.ToString():"—");
        };
        site.SelectionChanged+=(s,e)=>showRecent();showRecent();
        bool badDate=false;date.DateValidationError+=(s,e)=>{badDate=true;p.Fail("请输入有效日期，不能晚于今天。");};
        date.SelectedDateChanged+=(s,e)=>{badDate=false;showRecent();};
        p.ActionBar("保存记录",()=>{
            if(badDate){p.Fail("日期无效，已重置。请核对日期后再保存。");badDate=false;return;}
            if(!date.SelectedDate.HasValue||date.SelectedDate.Value.Date>DateTime.Today||site.SelectedItem==null){p.Fail("请选择有效的日期和平台。");return;}
            var id=((Entry)owner.SelectedItem).Id;var k=((Site)site.SelectedItem).Key;
            string day=date.SelectedDate.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var n=new Note{Owner=id,SiteKey=k,Day=day,Memo=memo.Text.Trim()};
            long f;int count;
            if(fans.Text.Trim().Length>0){
                if(!long.TryParse(fans.Text.Trim(),out f)||f<0){p.Fail("粉丝数请填写非负整数。");return;}n.Fans=f;
            }
            if(posts.Text.Trim().Length>0){
                if(!int.TryParse(posts.Text.Trim(),out count)||count<0){p.Fail("发布数请填写非负整数。");return;}n.Posts=count;
            }
            if(n.Fans==null&&n.Posts==null&&n.Memo==""){p.Fail("请至少填写一项运营数据或笔记。");return;}
            if(book.Notes.Any(x=>x!=prior&&x.Owner==id&&x.Day==day&&x.SiteKey==k)){
                p.Fail("当天已有记录，请到「运营记录」编辑原记录。");return;
            }
            if(Save(b=>{if(edit)b.Notes[book.Notes.IndexOf(prior)]=n;else b.Notes.Insert(0,n);})){
                p.Close();Go("log");Toast("运营记录已保存");
            }
        });
        return p;
    }
    void EditNote(Entry a,Note prior){NoteSheet(a,prior).ShowDialog();}
 }
}
