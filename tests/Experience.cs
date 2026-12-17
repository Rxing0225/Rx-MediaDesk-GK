using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
namespace RxMedia {
 public partial class Desk {
    static T FindUI<T>(DependencyObject root,string name) where T:FrameworkElement {
        var target=Tests.Children<T>(root).FirstOrDefault(x=>AutomationProperties.GetName(x)==name||AutomationProperties.GetAutomationId(x)==name);
        if(target==null)throw new Exception("Missing control "+name);
        return target;
    }
    static void ClickUI(Button b){
        if(!b.IsEnabled)throw new Exception("Control disabled");
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Tests.Pump();
    }
    static void Commit(Sheet s){ClickUI(Tests.Children<Button>(s.Buttons).Last());}
    static void Footer(Sheet s,string key){
        s.UpdateLayout();Tests.Pump();
        var save=Tests.Children<Button>(s.Buttons).Last();
        var loc=save.TranslatePoint(new Point(),s);
        Tests.Ok(save.IsVisible&&loc.Y>0&&loc.Y+save.ActualHeight<=s.ActualHeight-3&&loc.X+save.ActualWidth<=s.ActualWidth,key+" footer within window");
    }
    static void ProfileTime(string label,Action action,int repetitions){
        var list=new List<double>();
        for(int i=0;i<repetitions;i++){
            var clock=Stopwatch.StartNew();action();Tests.Pump();clock.Stop();list.Add(clock.Elapsed.TotalMilliseconds);
        }
        var ordered=list.OrderBy(n=>n).ToList();
        Console.WriteLine("TIME "+label+" median_ms="+ordered[ordered.Count/2].ToString("0.0")+" max_ms="+ordered.Last().ToString("0.0")+" n="+ordered.Count);
    }
    public void VerifyUX(){
        Tests.Snap(this,"start");
        Tests.Ok(NextAction()==2&&state.Providers.Count==1,"skip configured account and connected service");
        ClickUI(FindUI<Button>(this,"追热点"));Tests.Ok(input.Text.Contains("热点")&&job==null,"examples fill without sending");
        input.Clear();
        var p=state.Providers[0];var config=Path.Combine(store.Root,"providers.json");
        Tests.Ok(p.Key()==Experience.dummy&&File.Exists(config),"legacy DPAPI configuration migrated");
        var snapshot=File.ReadAllText(config);
        var time=File.GetLastWriteTimeUtc(config);
        state.Turns.Add(new Turn{Scope="",Ask="验证账号",Reply="演示对话",Task="测试"});p.InTokens++;state.Write(store.Root);
        var json=File.ReadAllText(Path.Combine(store.Root,"studio.v21.json"));
        Tests.Ok(!snapshot.Contains(Experience.dummy)&&!snapshot.Contains("演示对话")&&!json.Contains("Secret")&&!json.Contains("Providers")&&!json.Contains(p.Secret),"no key or provider in conversation file");
        Tests.Ok(File.GetLastWriteTimeUtc(config)==time&&Studio.Read(store.Root).Providers[0].InTokens==p.InTokens,"chat updates usage without rewriting providers");
        var settings=SettingsWindow();Tests.Show(settings);Tests.Snap(settings,"prefs");Footer(settings,"settings");
        settings.Close();
        var w=ProviderWindow(this,p);Tests.Show(w);Tests.Snap(w,"editor");
        var pass=FindUI<PasswordBox>(w,"API 密钥");var id=FindUI<TextBox>(w,"modelId");
        var url=FindUI<TextBox>(w,"endpoint");var protocol=FindUI<ComboBox>(w,"protocol");
        Tests.Ok(pass.Password==""&&id.Text==p.Model,"encrypted key not displayed");
        var adv=Tests.Children<Expander>(w.Body).First();
        adv.IsExpanded=true;Tests.Pump();w.View.ScrollToEnd();Tests.Pump();
        Tests.Ok(w.View.ScrollableHeight>0&&w.View.VerticalOffset>0,"advanced form scrolls");
        Footer(w,"expanded");Tests.Snap(w,"advanced");
        w.View.ScrollToTop();adv.IsExpanded=false;Tests.Pump();
        protocol.SelectedIndex=0;protocol.SelectedIndex=1;Tests.Pump();
        Tests.Ok(id.Text==p.Model&&FindUI<TextBox>(w,"providerName").Text=="OpenAI 兼容","model retained when switching protocol");
        url.Text="https://example.com/v1";Commit(w);
        Tests.Ok(w.IsVisible&&Tests.Children<TextBlock>(w).Any(t=>t.Text.Contains("地址已变更"))&&pass.IsFocused,"changed URL blocks old secret and focuses key field");
        Tests.Snap(w,"address");
        url.Text=p.Endpoint;
        Commit(w);Tests.Ok(!w.IsVisible&&Studio.Read(store.Root).Providers.First().Key()==Experience.dummy,"restoring original address preserves key");
        p=state.Providers[0];
        w=ProviderWindow(this,p,true);Tests.Show(w);
        Tests.Ok(FindUI<PasswordBox>(w,"apiKey").Password==""&&FindUI<TextBox>(w,"modelId").Text==p.Model,"copy starts without key");w.Close();
        var oldId=p.Id;
        w=ProviderWindow(this,p);Tests.Show(w);
        string last="";
        Wire.Stub=(target,body)=>{
            last=body;
            if(target.EndsWith("/models"))return Studio.Json().DeserializeObject(Studio.Json().Serialize(new{data=Enumerable.Range(1,34).Select(n=>new{id="model-"+n.ToString("00")}).ToArray()}));
            return Studio.Json().DeserializeObject("{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}");
        };
        ClickUI(FindUI<Button>(w,"获取可用模型"));
        id=FindUI<TextBox>(w,"modelId");
        Tests.Pump();var chip=FindUI<Button>(w,"model-01");
        var chipTop=chip.TranslatePoint(new Point(),w.View).Y;
        Tests.Ok(chipTop>=0&&chipTop+chip.ActualHeight<=w.View.ViewportHeight+1,"first returned model visible automatically");
        Tests.Ok(id.Text=="model-01"&&Tests.Children<TextBlock>(w).Any(t=>t.Text.Contains("34 个模型")),"visible model count plus autofill");
        id.Text="34";Tests.Pump();ClickUI(FindUI<Button>(w,"model-34"));
        Tests.Ok(id.Text=="model-34","filter and select 34th model");Tests.Snap(w,"models");
        id.Text="manual";Tests.Pump();Tests.Ok(Tests.Children<TextBlock>(w).Any(t=>t.IsVisible&&t.Text.Contains("仍可保存")),"manual model mismatch is a warning");
        ClickUI(FindUI<Button>(w,"测试连接"));
        Tests.Ok(last.Contains("\"max_tokens\":1"),"connection test budget");
        Commit(w);Tests.Ok(!w.IsVisible&&Studio.Read(store.Root).Providers.First().CheckOk,"check status saved");
        var loaded=state.Providers[0];
        w=ProviderWindow(this,null);Tests.Show(w);ClickUI(FindUI<Button>(w,"本机网关"));
        Tests.Ok(FindUI<TextBox>(w,"endpoint").Text.StartsWith("http://127.0.0.1")&&FindUI<ComboBox>(w,"protocol").SelectedIndex==1,"local gateway preset");
        Commit(w);
        Tests.Ok(state.Providers.Count==2&&state.DefaultId==oldId,"second provider keeps current default");
        state.Routes["复盘"]=state.Providers[1].Id;Persist();
        Tests.Ok(Studio.Read(store.Root).For("复盘").Id!=oldId&&Studio.Read(store.Root).For("对话").Id==oldId,"persisted task routing");
        loaded.Limit=0;
        var request=Wire.Ask(loaded,"Test","Test",false,new List<SourceItem>(),CancellationToken.None);
        Tests.Ok(request.Result=="OK"&&!last.Contains("max_tokens"),"provider default output length");
        Wire.Stub=null;
        Tests.Ok(Wire.Explain(401,"{\"error\":{\"message\":\""+Experience.dummy+"\"}}",Experience.dummy).Contains("密钥无效")&&!Wire.Explain(401,"{\"error\":{\"message\":\""+Experience.dummy+"\"}}",Experience.dummy).Contains(Experience.dummy),"401 explanation masks exact secret");
        Tests.Ok(Wire.Explain(404,"{\"error\":{\"message\":\"not found\"}}","").Contains("not found"),"gateway reason surfaced");
        Tests.Ok(Wire.Explain(429,"{}","").Contains("频繁"),"rate limit explanation");
        var actual=FrameFit.Area(this);
        Console.WriteLine("AREA "+actual+" DIP; native scale="+PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11);
        foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0}){
            var rect=new Rect(0,0,1707/scale,1019/scale);FrameFit.Simulated=rect;FrameFit.Apply(this,true);
            Tests.Pump();
            Tests.Ok(ActualWidth*scale<=1707&&ActualHeight*scale<=1019,"main fits monitor "+(scale*100)+"%");
            var editor=ProviderWindow(this,loaded);Tests.Show(editor);
            Tests.Children<Expander>(editor.Body).First().IsExpanded=true;Tests.Pump();editor.View.ScrollToEnd();Tests.Pump();
            Footer(editor,"DPI "+(scale*100));Tests.Ok(editor.ActualHeight*scale<=1019,"modal fits monitor "+(scale*100)+"%");
            if(scale==1.5){
                Console.WriteLine("DPI150 outer main "+ActualWidth*scale+"x"+ActualHeight*scale+" editor "+editor.ActualWidth*scale+"x"+editor.ActualHeight*scale);
                Tests.Snap(editor,"dpi150");
            }
            if(scale==2.0)Tests.Snap(this,"narrow");
            editor.Close();
        }
        FrameFit.Simulated=null;Width=1100;Height=650;Tests.Pump();
        var adjusted=FrameFit.Bound(new Rect(-1366,0,1366,728),new Rect(4200,9999,1200,900),true,false);
        Tests.Ok(adjusted.Bottom<=728&&adjusted.Left>=-1366&&adjusted.Right<=0,"off-screen placement clamped");
        Go("chat");Tests.Pump();ProfileTime("Home",()=>{Go("chat");UpdateLayout();},7);
        ProfileTime("Account list",()=>{Go("all");UpdateLayout();},5);
        ProfileTime("Settings",()=>{var form=SettingsWindow();Tests.Show(form);form.Close();},5);
        ProfileTime("Provider editor",()=>{var form=ProviderWindow(this,loaded);Tests.Show(form);form.Close();},5);
        for(int n=0;n<280;n++)state.Items.Add(new SourceItem{Title="AI 模型更新 "+n,Date=DateTime.Now.ToString("yyyy-MM-dd HH:mm"),Summary="公开测试资料",Source="测试",Url="https://example.org/"+n});
        ProfileTime("News 280",()=>{Go("radar");UpdateLayout();},5);
    }
 }

 public static class Experience {
    public static string dummy=Guid.NewGuid().ToString("N");
    public static void Run(Store db){
        var book=Tests.Demo(db);var legacy=new Studio();
        var p=new Provider{Name="本机网关",Model="deepseek-flash",Endpoint="http://127.0.0.1:3065/v1",Protocol="OpenAI Chat Completions"};
        p.SetKey(dummy);legacy.Providers.Add(p);legacy.DefaultId=p.Id;legacy.Focus=book.Accounts[0].Id;legacy.Scheduled=false;
        legacy.P(legacy.Focus);
        string old=Path.Combine(db.Root,"studio.v2.json");string raw=Studio.Json().Serialize(legacy);
        File.WriteAllText(old,raw);
        var clock=Stopwatch.StartNew();var d=new Desk(db,false);Tests.Show(d);Console.WriteLine("TIME initial layout_ms="+clock.ElapsedMilliseconds);
        d.VerifyUX();d.Close();
        Tests.Ok(File.ReadAllText(old)==raw,"original V2 JSON unchanged");
    }
 }
}
