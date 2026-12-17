using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace RxMedia {
 public partial class Desk {
    readonly Store store;
    readonly Watcher watcher;
    Book book;
    readonly StackPanel nav=Stack(),rowsPanel=Stack();
    readonly TextBlock title=Txt("",25,Ink,true), sub=Txt("",13,Sub), counter=Txt("",12,Sub);
    readonly TextBox find=new TextBox{MaxLength=100,Padding=new Thickness(40,6,36,6)};
    readonly ComboBox platform=Pick(new object[]{"全部平台"}.Concat(Site.All)), browser=Pick(new[]{"全部浏览器","Chrome","Edge"});
    readonly Border head=Box(null,"#F2F5FB",8);
    readonly ScrollViewer list;
    readonly Button create;
    string section="chat", group;
    Dictionary<string,IntPtr> active=new Dictionary<string,IntPtr>(StringComparer.OrdinalIgnoreCase);
    Dictionary<string,DateTime> pending=new Dictionary<string,DateTime>();
    readonly DispatcherTimer timer=new DispatcherTimer(), toastTimer=new DispatcherTimer();
    readonly Border toast=Box(null,"#273E31",9);
    bool watching,quitting;
    Forms.NotifyIcon tray;
    System.Drawing.Icon appIcon;
    string lastError;
    public Desk(Store db,bool live=true){
        store=db;book=store.Read();watcher=new Watcher(store.Root);state=Studio.Read(store.Root);
        Base(this,"Rx-自媒体工作台");
        Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
        Width=1160;Height=746;
        Background=C("#F9FAFD");
        mainSurface=GridOf("198,*");var main=mainSurface;Content=main;
        var side=Add(main,GridOf("*","Auto,*,Auto"));
        side.Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#E9F2FF"),(Color)ColorConverter.ConvertFromString("#F0F0F7"),90);
        var edge=Add(side,new Border{Width=1,Background=C("#DBE1EC"),HorizontalAlignment=HorizontalAlignment.Right});Grid.SetRowSpan(edge,3);
        var logo=Add(side,M(GridOf("*,Auto"),22,17,14,19));
        var mark=Add(logo,BrandImage("Symbol.png",38));mark.HorizontalAlignment=HorizontalAlignment.Left;
        var toggle=Add(logo,IconBtn("\uE700",()=>{state.CompactNav=!state.CompactNav;ApplyWidth();Persist();},"收起或展开侧栏"),1);
        var sideScroll=Add(side,Scroll(nav),0,1);sideScroll.PanningMode=PanningMode.VerticalOnly;
        var foot=Add(side,M(Stack(),11,4,11,14),0,2);
        Action placeNav=()=>{
            bool compact=state.CompactNav||ActualWidth>0&&ActualWidth<920;
            mark.Width=compact?29:38;
            toggle.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            mark.Cursor=Cursors.Hand;mark.ToolTip=compact?"展开侧栏":"回到创作助手";
            logo.Margin=new Thickness(compact?18:22,17,compact?10:14,19);
            toggle.ToolTip=compact&&ActualWidth<920?"放大窗口可展开侧栏":"收起或展开侧栏";
            foot.Children.Clear();Add(foot,M(new Border{Height=1,Background=C("#D9DFEB")},7,0,7,8));
            Add(foot,NavButton("\uE897","新手引导",null,false,Tour));
            Add(foot,NavButton("\uE713","设置",null,false,Settings));
            if(!compact)Add(foot,M(VersionButton(),6,5,4,0));
            else if(ActualWidth>=920)Add(foot,Center(IconBtn("\uE700",()=>{state.CompactNav=false;ApplyWidth();Persist();},"展开侧栏")));
        };
        mark.MouseLeftButtonUp+=(s,e)=>{
            if(compactSide&&ActualWidth>=920){state.CompactNav=false;ApplyWidth();Persist();}
            else {showStart=true;Go("chat");}
        };
        placeSidebar=placeNav;
        SizeChanged+=(s,e)=>ApplyWidth();ApplyWidth();
        var page=Add(main,M(GridOf("*","Auto,Auto,*,36"),24,20,24,6),1);
        accountsPage=page;
        work=Add(main,M(GridOf(),26,20,26,18),1);
        InitStudio(live);
        var top=Add(page,GridOf("*,Auto"));
        var intro=Add(top,Stack());Add(intro,title);Add(intro,M(sub,0,6));
        create=Add(top,Primary("添加账号",Create,"\uE710"),1);
        var tools=Add(page,M(GridOf("*,145,145"),0,22,0,17),0,1);
        var search=Add(tools,GridOf());
        Add(search,find);
        var glass=Add(search,M(Glyph("\uE721",16,Sub),14));glass.HorizontalAlignment=HorizontalAlignment.Left;glass.IsHitTestVisible=false;
        var hint=Add(search,M(Txt("搜索账号、分组或平台",13,Sub),40,0,35));hint.IsHitTestVisible=false;
        A11y(find,"搜索账号");A11y(platform,"筛选平台");A11y(browser,"筛选浏览器");
        var clear=Add(search,M(IconBtn("\uE711",()=>{find.Clear();find.Focus();},"清空搜索"),0,0,3));clear.HorizontalAlignment=HorizontalAlignment.Right;clear.Visibility=Visibility.Collapsed;
        Add(tools,M(platform,11),1);Add(tools,M(browser,11),2);
        var table=GridOf("*","Auto,*");head.Height=42;Add(table,head);
        list=Add(table,Scroll(rowsPanel),0,1);
        list.ScrollChanged+=(s,e)=>AlignHeader();
        Add(page,Box(table,"White",11,Line),0,2);
        var bottom=Add(page,GridOf("*,Auto"),0,3);
        Add(bottom,counter);
        var trayBtn=Add(bottom,Btn("收起到托盘",ToTray,"Transparent",Sub,"关闭主窗口也可收起到托盘"),1);trayBtn.FontSize=12;trayBtn.Padding=new Thickness(5,0,0,0);
        Add(main,M(toast,10,0,10,44),1);toast.VerticalAlignment=VerticalAlignment.Bottom;toast.HorizontalAlignment=HorizontalAlignment.Center;
        toast.Visibility=Visibility.Collapsed;toast.IsHitTestVisible=false;
        toastTimer.Interval=TimeSpan.FromSeconds(3.6);toastTimer.Tick+=(s,e)=>{toastTimer.Stop();toast.Visibility=Visibility.Collapsed;};
        find.TextChanged+=(s,e)=>{hint.Visibility=find.Text.Length>0?Visibility.Collapsed:Visibility.Visible;clear.Visibility=find.Text.Length>0?Visibility.Visible:Visibility.Collapsed;DrawRows(true);};
        platform.SelectionChanged+=(s,e)=>DrawRows(true); browser.SelectionChanged+=(s,e)=>DrawRows(true);
        PreviewKeyDown+=(s,e)=>{
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){if(section=="chat")input.Focus();else if(section=="radar"&&newsSearch!=null){newsSearch.Focus();newsSearch.SelectAll();}else if(section=="ideas"&&ideaSearch!=null){ideaSearch.Focus();ideaSearch.SelectAll();}else if(accountsPage.IsVisible){find.Focus();find.SelectAll();}e.Handled=true;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.N){if(section=="chat")NewThread();else if(section=="ideas"||section=="radar")NewIdea();else Create();e.Handled=true;}
            if(e.Key==Key.Escape&&reader!=null){CloseReader();e.Handled=true;return;}
            if(e.Key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox)){if(section=="ideas")OpenIdeas("全部");else if(section=="radar"){SetKind("推荐");}else ClearFilters();e.Handled=true;}
        };
        Draw();RenderWork();
        if(live){
            SetupTray();
            timer.Interval=TimeSpan.FromMilliseconds(1300);
            timer.Tick+=(s,e)=>Refresh();
            Loaded+=(s,e)=>{timer.Start();Refresh();};
            Activated+=(s,e)=>Refresh();
            Closing+=(s,e)=>{if(!quitting&&tray!=null){e.Cancel=true;ToTray();}};
            Closed+=(s,e)=>{timer.Stop();toastTimer.Stop();if(tray!=null){tray.Visible=false;tray.Dispose();appIcon.Dispose();}};
        }
    }
    void Create(){
        if(section=="log"&&book.Accounts.Any(a=>!a.Archived))EditNote(Selected(),null);
        else EditAccount(null);
    }
    void Toast(string msg){
        toast.Child=M(Para(msg,13,"White"),18,8,18,8);
        toast.Visibility=Visibility.Visible;toastTimer.Stop();toastTimer.Start();
    }
    void ClearFilters(){find.Clear();platform.SelectedIndex=browser.SelectedIndex=0;}
    void Go(string target,string key=null){
        toastTimer.Stop();toast.Visibility=Visibility.Collapsed;
        ClearFilters();section=target;group=key;Draw();list.ScrollToTop();RenderWork();
    }
    Button NavButton(string icon,string name,string count,bool on,Action action){
        bool folded=compactSide;
        var g=GridOf(folded?"*":"22,*,Auto");
        var symbol=Add(g,Glyph(icon,17,on?Blue:"#52617A"));
        if(!folded){
            Add(g,M(Txt(name,14,on?"#005CBC":"#303A4B",on),10,0,3),1);
            if(!string.IsNullOrEmpty(count)){
                var countTag=Add(g,Pill(count,on?Blue:Sub,on?"#EDF5FF":"#E4E9F2"),2);
                countTag.Padding=new Thickness(0);
            }
        }
        var b=A11y(Btn(g,action,on?"#FFFFFF":"Transparent",Ink,folded||name.Length>8?name:null),name);
        b.Height=39;b.Padding=new Thickness(folded?2:10,0,folded?2:9,0);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        if(on){b.BorderThickness=new Thickness(1);b.BorderBrush=C("#DFE7F4");}
        return b;
    }
    bool compactSide;
    Action placeSidebar;
    Grid mainSurface;
    void ApplyWidth(){
        bool next=state.CompactNav||ActualWidth>0&&ActualWidth<920;
        if(next==compactSide&&mainSurface.Tag!=null)return;
        compactSide=next;mainSurface.Tag=true;
        mainSurface.ColumnDefinitions[0].Width=new GridLength(compactSide?66:198);
        placeSidebar();
        if(list!=null)Draw();
    }
    Button VersionButton(){
        var line=GridOf("Auto,*,Auto");Add(line,M(Dot("#25A472"),0,0,8));
        Add(line,Txt(Store.Portable?"免安装版":"本机版",12,Sub),1);
        Add(line,Txt("2.8.2",12,Sub),2);
        var b=Btn(line,Help,"Transparent",Sub,"帮助与版本信息");b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(7,3,7,3);return b;
    }
    bool Running(Entry a){return active.ContainsKey(Browser.Profile(store.Root,a));}
    bool Busy(Entry a){return pending.ContainsKey(a.Id);}
    IEnumerable<Entry> Current(){
        return book.Accounts.Where(a=>section=="archive"?a.Archived:!a.Archived&&
            (section!="group"||a.Group==group)&&(section!="running"||Running(a)||Busy(a)));
    }
    string lastNav="";
    Book lastDrawBook;
    void Draw(){
        var all=book.Accounts.Where(a=>!a.Archived).ToList();
        int opened=all.Count(Running);
        bool deskPage=section=="chat"||section=="radar"||section=="ideas";
        bool redrawNav=lastDrawBook!=book;
        lastDrawBook=book;
        int ideaCount=state.Ideas.Count(LiveIdea);
        int alerts=WatchUnread();
        string navKey=alerts+"/"+DownloadCount()+"/"+section+"/"+group+"/"+compactSide+"/"+state.Unread+"/"+lib.High+"/"+ideaCount+"/"+string.Join(",",all.Where(Running).Select(q=>q.Id));
        if(redrawNav||navKey!=lastNav){
        lastNav=navKey;nav.Children.Clear();
        if(!compactSide)Add(nav,M(Txt("工作台",12,"#68768C",true),23,0,0,9));
        accountsPage.Visibility=deskPage?Visibility.Collapsed:Visibility.Visible;
        work.Visibility=deskPage?Visibility.Visible:Visibility.Collapsed;
        Add(nav,M(NavButton("\uE8BD","创作助手",null,section=="chat",()=>Go("chat")),13,0,13,4));
        Add(nav,M(NavButton("\uE8A9","我的账号",all.Count.ToString(),section=="all",()=>Go("all")),13,0,13,4));
        Add(nav,M(NavButton("\uE9D9","热点发现",lib.High>0?"匹配 "+lib.High:state.Unread>0?(state.Unread>99?"99+":state.Unread.ToString()):null,section=="radar"&&radarFilter!="对标动态",()=>{if(radarFilter=="对标动态")radarFilter="推荐";Go("radar");}),13,0,13,4));
        Add(nav,M(NavButton("\uE8F1","选题与排期",ideaCount>0?ideaCount.ToString():null,section=="ideas",()=>Go("ideas")),13,0,13,4));
        Add(nav,M(NavButton("\uE9D2","运营记录",null,section=="log",()=>Go("log")),13,0,13,4));
        Add(nav,M(NavButton("\uE7F4","对标动态",alerts>0?alerts.ToString():null,section=="radar"&&radarFilter=="对标动态",()=>ShowWatch()),13,0,13,4));
        Add(nav,M(NavButton("\uE896","视频下载",DownloadCount()>0?DownloadCount().ToString():null,false,()=>DownloadWindow()),13,0,13,4));
        if(!deskPage){
        Add(nav,M(NavButton("\uE768","运行中",opened.ToString(),section=="running",()=>Go("running")),13,0,13,4));
        Add(nav,M(NavButton("\uE7B8","已归档",book.Accounts.Count(a=>a.Archived).ToString(),section=="archive",()=>Go("archive")),13,0,13,4));
            if(!compactSide){
                Add(nav,M(new Border{Height=1,Background=C("#D7DFED")},21,11,21,14));
                Add(nav,M(Txt("账号分组",12,"#68768C",true),24,0,0,6));
                foreach(var groupRow in all.GroupBy(x=>x.Group).OrderBy(z=>z.Key=="").ThenBy(z=>z.Key)){
                    string key=groupRow.Key;
                    Add(nav,M(NavButton("\uE8B7",key==""?"未分组":key,groupRow.Count().ToString(),section=="group"&&group==key,()=>Go("group",key)),12,0,12,2));
                }
            }
        }else if(!compactSide){
            Add(nav,M(new Border{Height=1,Background=C("#D7DFED")},21,15,21,12));
            var label=Add(nav,M(GridOf("*,Auto"),23,0,14,4));
            Add(label,Txt("打开账号",12,"#68768C",true));Add(label,IconBtn("\uE710",()=>EditAccount(null),"添加账号"),1);
            foreach(var item in all.Take(10)){
                var inner=GridOf("28,*,Auto");
                var badge=Badge(item.Name);badge.Height=badge.Width=26;badge.CornerRadius=new CornerRadius(8);((TextBlock)badge.Child).FontSize=12;Add(inner,badge);
                Add(inner,M(Txt(item.Name,13,"#344055"),9,0,5),1);
                Add(inner,Running(item)?(FrameworkElement)Dot("#25A472"):Glyph("\uE8A7",11,"#8793A5"),2);
                var quick=Add(nav,M(Btn(inner,()=>Launch(item),"Transparent",Ink,"打开或切回 "+item.Name),10,0,10,2));
                quick.Padding=new Thickness(10,5,10,5);quick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            }
            if(all.Count>10)Add(nav,M(Small("查看全部 "+all.Count+" 个账号  ›",()=>Go("all")),14,2,14));
            if(all.Count==0)Add(nav,M(Para("添加账号后，可在这里一键切换浏览器。",12,Sub),24,0,22));
        }
        }
        if(deskPage)return;
        title.Text=section=="group"?(group==""?"未分组":group):section=="log"?"运营记录":section=="archive"?"已归档":section=="running"?"运行中":"我的账号";
        sub.Text=section=="log"?"按平台手动记录粉丝数、发布量和运营笔记":section=="archive"?"归档会保留浏览器数据和运营记录，恢复后即可继续使用":
            section=="running"?"点击账号名切回已有窗口，最小化的窗口也会还原":
            all.Count==0?"集中管理 Chrome 和 Edge 中的自媒体账号":
            "点账号名登录。有作品点「画像」导入，新号到「创作助手」点「白号起步」。";
        ((TextBlock)((StackPanel)create.Content).Children[1]).Text=section=="log"&&all.Count>0?"新增记录":"添加账号";
        head.Child=section=="log"?Header(LogCols,"账号 / 日期","平台","粉丝数","发布数","运营笔记","操作"):
            Header(Cols,"账号 / 分组","平台","浏览器","状态","操作");
        DrawRows(false);AlignHeader();
    }
    void AlignHeader(){
        if(head.Child!=null)((FrameworkElement)head.Child).Margin=new Thickness(20,0,15+
            (list.ComputedVerticalScrollBarVisibility==Visibility.Visible?10:0),0);
    }
    const string Cols="1.14*,1.15*,92,88,194",LogCols="1.1*,108,95,70,1.45*,61";
    Grid Header(string widths,params string[] labels){
        var g=M(GridOf(widths),20,0,20);
        for(int i=0;i<labels.Length;i++)Add(g,Txt(labels[i],12,Sub,true),i);
        return g;
    }
    string lastTable="";Book tableBook;
    void DrawRows(bool reset){
        if(list==null||accountsPage.Visibility!=Visibility.Visible)return;
        string tableKey=section+"#"+group+"#"+find.Text+"#"+platform.SelectedIndex+"#"+browser.SelectedIndex+"#"+
            string.Join("|",book.Accounts.Where(a=>Running(a)||Busy(a)).Select(a=>a.Id+Running(a)+Busy(a)));
        if(tableBook==book&&lastTable==tableKey&&book.Accounts.Count>0){if(reset)list.ScrollToTop();return;}
        lastTable=tableKey;tableBook=book;
        rowsPanel.Children.Clear();
        var site=platform.SelectedItem as Site;
        string b=browser.SelectedIndex>0?(string)browser.SelectedItem:null;
        var entries=Current().Where(a=>a.Matches(find.Text,section=="log"||site==null?null:site.Key,b)).ToList();
        bool filtered=find.Text.Trim()!=""||b!=null||site!=null;
        if(section=="log"){
            var byId=entries.ToDictionary(a=>a.Id);
            foreach(var n in book.Notes.OrderByDescending(n=>n.Day)){
                if(byId.ContainsKey(n.Owner)&&(site==null||n.SiteKey==site.Key))LogRow(byId[n.Owner],n);
            }
        }else foreach(var a in entries)AccountRow(a);
        int count=rowsPanel.Children.Count;
        counter.Text=section=="log"?"共 "+count+" 条记录":"共 "+count+" 个账号   ·   "+entries.Count(Running)+" 个运行中";
        if(count==0){
            head.Visibility=Visibility.Collapsed;
            if(filtered)Empty("\uE721","没有匹配的结果","换个关键词，或清空当前筛选条件。","清空筛选",ClearFilters);
            else if(section=="archive")Empty("\uE7B8","暂无归档账号","暂时不用的账号可以归档，之后可随时恢复。");
            else if(section=="running")Empty("\uE768","还没有打开的账号","从全部账号中选择一个账号，即可在这里查看。","查看全部账号",()=>Go("all"));
            else if(section=="log"&&entries.Count>0)Empty("\uE9D2","记下第一次更新","在这里按平台整理每日粉丝数、发布数和运营笔记。","新增记录",Create);
            else Empty("\uE8A9","添加你的第一个账号","选一个平台管理单账号，或勾选多个平台管理同一品牌。\n首次在浏览器中登录后，之后点账号名即可打开。","添加账号",Create);
        }else head.Visibility=Visibility.Visible;
        if(reset)list.ScrollToTop();
    }
    void Empty(string icon,string label,string message,string action=null,Action click=null){
        var p=Add(rowsPanel,M(Stack(),12,Math.Max(26,Math.Min(108,(Height-470)/2)),12,26));
        if(action=="添加账号")Add(p,Center(BrandImage("Symbol.png",52)));else{var mark=Add(p,Center(Box(Glyph(icon,34,Blue),Pale,19)));mark.Width=mark.Height=72;}
        Add(p,Center(M(Txt(label,21,Ink,true),0,20,0,9)));
        var hint=Add(p,Center(Para(message,14,Sub)));hint.TextAlignment=TextAlignment.Center;
        if(action!=null)Add(p,Center(M(Primary(action,click,action=="添加账号"||action=="新增记录"?"\uE710":null),0,23)));
    }
    Grid Row(string widths){
        var g=M(GridOf(widths),20,4,15,4);g.MinHeight=68;
        var frame=Add(rowsPanel,Box(g,"White",0));frame.BorderBrush=C("#EDF0F5");frame.BorderThickness=new Thickness(0,0,0,1);
        frame.MouseEnter+=(s,e)=>frame.Background=C("#F7FAFF");frame.MouseLeave+=(s,e)=>frame.Background=C("White");return g;
    }
    void AccountRow(Entry a){
        bool on=Running(a),busy=Busy(a);
        var row=Row(Cols);
        var name=GridOf("49,*");var badge=Add(name,Badge(a.Name));badge.HorizontalAlignment=HorizontalAlignment.Left;
        var lines=Add(name,Stack(),1);lines.VerticalAlignment=VerticalAlignment.Center;
        Add(lines,Txt(a.Name,15,Ink,true));Add(lines,M(Txt(a.Group==""?"未分组":a.Group,12,Sub),0,3));
        var open=Add(row,M(Btn(name,()=>Launch(a),"Transparent",Ink,a.Name+"  ·  "+(on?"切换窗口":"打开账号")),0,0,8));
        open.Padding=new Thickness(0,5,4,5);open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        if(a.Archived){open.IsHitTestVisible=false;open.Focusable=false;}
        var cell=Add(row,GridOf(),1);var sites=Add(cell,Stack(true));sites.VerticalAlignment=VerticalAlignment.Center;
        sites.ToolTip=string.Join("  /  ",a.Sites.Select(k=>Site.Get(k).Name));
        cell.SizeChanged+=(sender,args)=>{
            if(!args.WidthChanged)return;
            sites.Children.Clear();
            double available=cell.ActualWidth-8;
            for(int i=0;i<a.Sites.Count;i++){
                var s=Site.Get(a.Sites[i]);
                var tag=M(Pill(s.Name,s.Ink,s.Tint),0,0,5);
                tag.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                double need=tag.DesiredSize.Width;
                if(i>0 && need+(i+1<a.Sites.Count?36:0)>available){
                    Add(sites,Pill("+"+(a.Sites.Count-i),Sub,"#EFF3F9"));break;
                }
                available-=need;Add(sites,tag);
            }
        };
        var engine=Add(row,Stack(true),2);Add(engine,M(Dot(a.Browser=="Edge"?"#12A7A5":"#507CE3",8),1,0,7));Add(engine,Txt(a.Browser,13,"#394667"));
        var flag=Add(row,Stack(true),3);
        Add(flag,M(Dot(on?"#12B184":busy?"#EAA128":"#B9C5BB"),0,0,7));
        Add(flag,Txt(on?"已打开":busy?"启动中":"未运行",13,on?Green:busy?"#AA6B0F":Sub));
        flag.ToolTip="只显示浏览器窗口状态。登录后打开作品页，点「画像」导入。";
        var actions=Add(row,Stack(true),4);
        if(a.Archived){
            Add(actions,Btn("恢复账号",()=>Archive(a,false),Pale,Blue));
        }else{
            var launch=Add(actions,Btn(on?"切换":busy?"稍候":"打开",()=>Launch(a),on?"#E0F8EF":Pale,on?Green:Blue));
            launch.Width=59;launch.Padding=new Thickness(0);launch.FontWeight=FontWeights.Bold;
            var profileButton=Add(actions,Btn("画像",()=>EnterProfile(a),"Transparent",Blue,"登录后打开个人作品页，从这里导入作品并诊断。"));
            profileButton.Padding=new Thickness(7,5,7,5);profileButton.FontSize=13;A11y(profileButton,a.Name+" · 账号画像");
            var record=Add(actions,M(Btn("记录",()=>EditNote(a,null),"Transparent",Sub,"填写该账号的运营记录"),3,0,1));
            record.Padding=new Thickness(8,5,8,5);record.FontSize=13;
            Add(actions,IconBtn("\uE70F",()=>EditAccount(a),"编辑或归档账号"));
        }
    }
    void LogRow(Entry a,Note n){
        var g=Row(LogCols);var p=Add(g,M(Stack(),0,0,8));p.VerticalAlignment=VerticalAlignment.Center;
        Add(p,Txt(a.Name,14,Ink,true)).ToolTip=a.Name;Add(p,M(Txt(n.Day,12,Sub),0,3));
        var s=Site.Get(n.SiteKey);Add(g,Pill(s.Name,s.Ink,s.Tint),1).HorizontalAlignment=HorizontalAlignment.Left;
        Add(g,Txt(n.Fans.HasValue?n.Fans.Value.ToString("N0"):"—",14,Ink,true),2);
        Add(g,Txt(n.Posts.HasValue?n.Posts.Value.ToString("N0"):"—",14),3);
        var memo=Add(g,M(Txt(n.Memo==""?"—":n.Memo.Replace("\r"," ").Replace("\n"," "),13,Sub),0,0,9),4);
        if(n.Memo!="")memo.ToolTip=n.Memo;
        var edit=Add(g,Btn("编辑",()=>EditNote(a,n),"Transparent",Blue),5);edit.Padding=new Thickness(6);
    }
 }
}
