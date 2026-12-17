using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading.Tasks;

namespace RxMedia {
 public partial class Desk {
    public void Display(string page){Go(page);}
    public void ProbeLaunch(int i){
        if(section!="all")Go("all");var frame=(Border)rowsPanel.Children[i];
        var button=ChildrenButton((Grid)frame.Child);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    Button ChildrenButton(Grid g){return g.Children.OfType<Button>().First();}
    public void EndTest(){Quit();}
    public bool IsReady(int i){return Running(book.Accounts[i])&&!Busy(book.Accounts[i]);}
    public void UpdateView(){Refresh();}
    public void CheckUI(){
        Tests.Snap(this,"accounts");
        find.Text="城市";Tests.Ok(rowsPanel.Children.Count==1,"search by name");
        ClearFilters();platform.SelectedIndex=1;Tests.Ok(rowsPanel.Children.Count==3,"filter by site");
        browser.SelectedIndex=2;Tests.Ok(rowsPanel.Children.Count==1,"filter by browser");
        Go("group","生活方式");Tests.Ok(rowsPanel.Children.Count==3,"group filter");
        Go("log");Tests.Snap(this,"logs");
        var previous=book.Notes.First();
        var modify=NoteSheet(book.Accounts.First(x=>x.Id==previous.Owner),previous);
        Tests.Show(modify);
        Tests.Children<TextBox>(modify.Body).Last().Text="已修改运营记录";
        Tests.Children<Button>(modify.Buttons).Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Ok(store.Read().Notes.First().Memo=="已修改运营记录","edit a saved note");
        var edit=AccountSheet(book.Accounts[0]);Tests.Show(edit);
        Tests.Children<TextBox>(edit.Body).First().Text="晴天食堂 · 主号";
        Tests.Children<Button>(edit.Buttons).Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Ok(store.Read().Accounts.First().Name=="晴天食堂 · 主号","edit account from dialog");
        Go("all");var w=AccountSheet(null);Tests.Show(w);Tests.Snap(w,"add");
        var inputs=Tests.Children<TextBox>(w.Body).ToList();inputs[0].Text="界面测试";inputs[1].Text="测试";
        Tests.Children<CheckBox>(w.Body).First().IsChecked=true;
        Tests.Children<Button>(w.Buttons).Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Ok(book.Accounts.Count==11&&store.Read().Accounts[0].Name=="界面测试","add from dialog");
        var n=NoteSheet(book.Accounts.First(),null);Tests.Show(n);Tests.Snap(n,"record");
        Tests.Children<TextBox>(n.Body).Last().Text="手动编辑一条运营笔记";
        Tests.Children<Button>(n.Buttons).Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Ok(store.Read().Notes.First().Memo=="手动编辑一条运营笔记","save log from dialog");
        Go("all");Width=970;Height=542;Tests.Snap(this,"compact");
    }
    public void CheckTray(){
        ToTray();Tests.Ok(!IsVisible&&tray.Visible,"tray minimize");
        Restore();Tests.Ok(IsVisible,"tray restore");
        Close();Tests.Ok(!IsVisible,"window close hides to tray");Restore();Quit();
    }
 }
 public static class Tests {
    public static void Ok(bool yes,string label){
        if(!yes)throw new Exception("FAIL "+label);
        Console.WriteLine("PASS "+label);
    }
    public static IEnumerable<T> Children<T>(DependencyObject p) where T:DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(p);i++){
            var v=VisualTreeHelper.GetChild(p,i);if(v is T)yield return (T)v;
            foreach(var child in Children<T>(v))yield return child;
        }
    }
    public static void Show(Window w){
        w.ShowInTaskbar=false;w.ShowActivated=false;w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Left=-5000;w.Top=0;w.Show();Pump();
    }
    public static void Pump(){Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);}
    public static void Snap(Window w,string name){
        w.UpdateLayout();Pump();var v=(FrameworkElement)w.Content;
        var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);
        var d=new DrawingVisual();using(var dc=d.RenderOpen()){dc.DrawRectangle(w.Background,null,new Rect(0,0,v.ActualWidth,v.ActualHeight));}bmp.Render(d);bmp.Render(v);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create("out\\"+name+".png"))png.Save(f);
    }
    static Entry NewEntry(string name,string group,string engine,string keys){
        return new Entry{Id=Guid.NewGuid().ToString("N"),Name=name,Group=group,Browser=engine,Sites=keys.Split(',').ToList()};
    }
    public static Book Demo(Store db){
        return db.Save(new Book(),b=>{
            b.Accounts.AddRange(new[]{
                NewEntry("晴天食堂","生活方式","Chrome","red,dy,bili"),
                NewEntry("城市漫游指南","旅行","Edge","red"),
                NewEntry("像素观察室","数码科技","Chrome","bili"),
                NewEntry("山海周刊","旅行","Edge","mp,channel"),
                NewEntry("晚风花园","生活方式","Chrome","dy"),
                NewEntry("白昼实验室","数码科技","Chrome","yt,tt,ig"),
                NewEntry("慢慢做甜品","生活方式","Edge","ks"),
                NewEntry("镜头笔记","旅行","Chrome","red"),
                NewEntry("随手开箱","数码科技","Edge","ig"),
                NewEntry("Studio 10","","Chrome","tt")
            });
            string[] memos={"春日便当系列，封面改为俯拍","周末步行路线整理","收集评论区的问题"};
            for(int i=0;i<3;i++)b.Notes.Add(new Note{Owner=b.Accounts[i].Id,SiteKey=b.Accounts[i].Sites[0],
                Day=DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd"),Fans=3528+1234*i,Posts=1+i,Memo=memos[i]});
        });
    }
    static void Basic(Store store){
        var empty=new Desk(store,false);Show(empty);Snap(empty,"empty");empty.Close();
        var book=Demo(store);
        Ok(store.Read().Accounts.Count==10&&store.Read().Notes.Count==3,"round trip 10 accounts and 3 notes");
        var a=book.Accounts[0];string path=Browser.Profile(store.Root,a);
        Ok(book.Accounts.Select(x=>Browser.Profile(store.Root,x)).Distinct().Count()==10,"10 distinct roots");
        a.Name="新名字";Ok(path==Browser.Profile(store.Root,a),"rename keeps directory");
        a.Browser="Edge";Ok(path!=Browser.Profile(store.Root,a),"change browser separates data");
        Ok(Browser.Args(path,a.Sites.Select(k=>Site.Get(k).Url)).Split(new[]{"https://"},StringSplitOptions.None).Length==4,"brand has 3 home pages");
        Ok(Site.All.Length==10&&Site.All.All(x=>new Uri(x.Url).Scheme=="https"),"10 HTTPS presets");
        bool rejected=false;
        try{store.Save(book,b=>b.Notes.Add(b.Notes[0]));}catch(InvalidDataException){rejected=true;}
        Ok(rejected&&store.Read().Notes.Count==3,"duplicate daily log blocked");
        book=store.Save(store.Read(),b=>b.Accounts[0].Archived=true);
        Ok(book.Accounts[0].Archived&&File.Exists(store.FilePath+".bak"),"archive and backup");
        store.Save(book,b=>b.Accounts[0].Archived=false);
        var desk=new Desk(store,false);Show(desk);desk.Display("all");desk.CheckUI();desk.Close();
        var live=new Desk(store);Show(live);live.CheckTray();
    }
    [STAThread]public static int Main(string[] args){
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};UI.Load();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var root=Path.Combine(Path.GetTempPath(),"RxMedia Test 测试",Guid.NewGuid().ToString("N").Substring(0,10));
            Console.WriteLine("Test root "+root);
            var db=new Store(root);
            if(args.Length>0&&args[0]=="expand")Expansion.Run(db);
            else if(args.Length>0&&args[0]=="discover")DiscoveryTests.Run(db);
            else if(args.Length>0&&args[0]=="daily")DailyTests.Run(db);
            else if(args.Length>0&&args[0]=="flow"){Demo(db);var desk=new Desk(db,false);Show(desk);desk.VerifyFlow();desk.Close();}
            else if(args.Length>0&&args[0]=="ui")Experience.Run(db);
            else if(args.Length>0&&args[0]=="stress")StudioTests.Stress(db);
            else if(args.Length>0&&args[0]=="studio")StudioTests.Run(db);
            else if(args.Length>0&&args[0]=="browser")Real(db);
            else Basic(db);
            app.Shutdown();return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int mode);
    static List<string> visits=new List<string>();
    static bool Seen(string key){lock(visits)return visits.Contains(key);}
    static int Count(string key){lock(visits)return visits.Count(s=>s==key);}
    static void Serve(TcpListener http){
        while(true){
            try{
                var client=http.AcceptTcpClient();
                Task.Run(()=>{
                    try{
                        using(client)using(var net=client.GetStream())using(var input=new StreamReader(net,Encoding.ASCII)){
                            net.ReadTimeout=5000;
                            var request=input.ReadLine();if(request==null)return;
                            var path=request.Split(' ')[1];
                            while(!string.IsNullOrEmpty(input.ReadLine())){}
                            string page="<title>Local test</title>";
                            if(path.Length==3&&path.StartsWith("/")){
                                char id=path[1];if("ABC".IndexOf(id)<0)return;
                                bool first=path[2]=='1';
                                string cookie="hy_sample=demo"+id;
                                string test=first?"!document.cookie && !localStorage.getItem('sample')":
                                    "document.cookie==='"+cookie+"' && localStorage.getItem('sample')==='"+id+"'";
                                page="<title>Rx-自媒体工作台本地验证 "+id+"</title><body>仅测试本机浏览器数据隔离。完成后窗口将自动关闭。<script>const ok="+test+";"+
                                    (first?"localStorage.setItem('sample','"+id+"');document.cookie='"+cookie+"; Max-Age=3600; Path=/; SameSite=Strict';":"")+
                                    "fetch('/check"+path+"'+(ok?'ok':'bad'),{cache:'no-store'});</script>"+
                                    "<p><a href='https://www.douyin.com/video/123456789'>公开示例作品</a></p><p><a href='https://www.douyin.com/video/678912345'>私密作品</a></p>";
                            }
                            lock(visits)visits.Add(path);
                            byte[] bytes=Encoding.UTF8.GetBytes(page);
                            byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
                            net.Write(header,0,header.Length);net.Write(bytes,0,bytes.Length);
                        }
                    }catch(IOException){}catch(SocketException){}
                });
            }catch(SocketException){return;}catch(ObjectDisposedException){return;}
        }
    }
    static void Wait(Func<bool> condition,string label,int timeout=18000){
        var sw=Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<timeout){
            Pump();if(condition()){Ok(true,label);return;}Thread.Sleep(120);
        }
        lock(visits)Console.WriteLine("Local test routes: "+string.Join(",",visits));
        throw new Exception("Timed out: "+label);
    }
    static void Pause(int ms){var watch=Stopwatch.StartNew();while(watch.ElapsedMilliseconds<ms){Pump();Thread.Sleep(45);}}
    static void Real(Store store){
        var book=Demo(store);
        new Studio{Scheduled=false}.Write(store.Root);
        var http=new TcpListener(IPAddress.Loopback,0);http.Start();
        string url="http://127.0.0.1:"+((IPEndPoint)http.LocalEndpoint).Port+"/";
        Task.Run(()=>Serve(http));
        var watch=new Watcher(store.Root);
        var desk=new Desk(store,true);Show(desk);
        var handles=new List<IntPtr>();
        int[] indices={0,2,1};
        string[] labels={"A","B","C"};
        Action close=()=>{
            foreach(var h in watch.Scan(true).Values)PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero);
        };
        try{
            for(int round=1;round<=2;round++){
                for(int i=0;i<indices.Length;i++){
                    var account=book.Accounts[indices[i]];string key=labels[i]+round;
                    var path=Browser.Profile(store.Root,account);
                    Browser.TestHomes=i==0?new[]{url+key,url+"second"+round}:new[]{url+key};
                    if(round==1){
                        desk.ProbeLaunch(indices[i]);desk.ProbeLaunch(indices[i]);
                    }else Browser.Open(store.Root,account);
                    Wait(()=>Seen("/check/"+key+"ok"),account.Browser+" "+key+(round==1?" isolated":" persistent cookie + localStorage"));
                    Wait(()=>watch.Scan(true).ContainsKey(path),account.Browser+" "+key+" visible and mapped");
                    if(i==0)Wait(()=>Seen("/second"+round),"brand opens second tab");
                    if(round==1){
                        desk.UpdateView();Wait(()=>desk.IsReady(indices[i]),"running state "+key);
                        handles.Add(watch.Scan(true)[path]);
                        if(i>0){
                            var handle=handles.Last();Pause(650);
                            var sample=Task.Run(()=>Sources26.Visible(handle));
                            Wait(()=>sample.IsCompleted,"read visible work links "+key);
                            Console.WriteLine("VISIBLE "+account.Browser+" "+sample.Result.Count);
                            Ok(sample.Result.Count==1&&sample.Result[0].Title.Contains("公开示例")&&!sample.Result.Any(z=>z.Title.Contains("私密")),"exclude non-public work "+key);
                        }
                    }
                }
                Ok(watch.Scan(true).Count==3,"2 Chrome + 1 Edge coexist");
                if(round==1){
                    Pause(500);desk.UpdateView();Pause(300);Snap(desk,"running");
                    bool busyBlocked=false;
                    try{Location.Transfer(store.Root,store.Root,Location.NewFolder(Path.GetDirectoryName(store.Root)),null,CancellationToken.None);}
                    catch(IOException err){busyBlocked=err.Message.Contains("浏览器");}
                    Ok(busyBlocked,"move refused while test browsers are open");
                    desk.EndTest();desk=new Desk(store,true);Show(desk);desk.UpdateView();
                    Wait(()=>indices.All(i=>desk.IsReady(i)),"manager restart recovers all windows");
                    for(int i=0;i<3;i++){
                        var h=handles[i];ShowWindow(h,6);Pause(300);
                        Ok(IsIconic(h),"minimize "+labels[i]);
                        bool ok=desk.Activate();Pause(200);
                        Console.WriteLine("Before click "+labels[i]+" manager active="+desk.IsActive+" activation="+ok+" foreground pid "+Win.Pid(Win.GetForegroundWindow())+" target pid "+Win.Pid(h));
                        desk.ProbeLaunch(indices[i]);
                        Wait(()=>!IsIconic(h),"restored "+labels[i]);
                        Wait(()=>Win.GetForegroundWindow()==h,"foreground on switch "+labels[i],1200);
                        for(int j=0;j<12;j++){
                            var front=Win.GetForegroundWindow();
                            if(j==0||front!=h)Console.WriteLine("After "+labels[i]+" tick "+j+" same="+(front==h)+" same process="+(Win.Pid(front)==Win.Pid(h))+" manager active="+desk.IsActive+" foreground pid "+Win.Pid(front));
                            Pause(100);
                        }
                        Console.WriteLine((Win.GetForegroundWindow()==h?"PASS":"OBSERVE")+" foreground after 1.2 s "+labels[i]);
                        Ok(Count("/"+labels[i]+"1")==1&&watch.Scan(true).Values.Contains(h)&&Win.Visible().Count(w=>Win.Pid(h)==Win.Pid(w))==1,"same window no relaunch "+labels[i]);
                    }
                }
                var pids=watch.Scan(true).Values.Select(Win.Pid).ToArray();
                Pause(550);close();Wait(()=>watch.Scan(true).Count==0,"test windows closed");
                Pause(1800);
                int alive=pids.Count(id=>{try{using(var p=Process.GetProcessById(id))return !p.HasExited;}catch(ArgumentException){return false;}});
                Console.WriteLine("Original browser processes remaining: "+alive);
                desk.UpdateView();Wait(()=>indices.All(i=>!desk.IsReady(i)),"closed window status");
                if(round==1){
                    desk.EndTest();
                    string home=store.Root;string target=Location.NewFolder(Path.GetDirectoryName(home));
                    var copyTime=Stopwatch.StartNew();
                    Location.Transfer(home,home,target,null,CancellationToken.None);
                    Console.WriteLine("TIME browser profiles migration_ms="+copyTime.ElapsedMilliseconds);
                    store=new Store(Location.Resolve(home));watch=new Watcher(store.Root);
                    desk=new Desk(store,true);Show(desk);
                    Ok(store.Root==target&&store.Read().Accounts.Count==book.Accounts.Count,"fresh application opens relocated test profiles");
                }
            }
        }finally{http.Stop();close();desk.EndTest();}
    }
 }
}
