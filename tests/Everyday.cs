using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
namespace RxMedia {
 public partial class Desk {
    public void VerifyDaily(){
        state.Scheduled=false;
        ClickSheet(s=>{FindUI<TextBox>(s,"账号名称").Text="周末日记";Tests.Children<CheckBox>(s.Body).First().IsChecked=true;});
        ClickUI(FindUI<Button>(this,"添加第一个账号"));
        Tests.Ok(section=="chat"&&Selected().Name=="周末日记"&&NextAction()==2,"new user has explicit context and direction actions after adding");
        Tests.Snap(this,"first-account");
        ClickSheet(s=>{FindUI<TextBox>(s,"新号方向").Text="周末摄影和城市散步";});
        ClickUI(FindUI<Button>(this,"白号起步"));
        Tests.Ok(NextAction()==1&&state.Fresh(state.Focus)&&state.P(state.Focus).Locked,"no model needed to save a locked direction");
        ClickSheet(s=>{FindUI<TextBox>(s,"选题标题").Text="第一条散步路线";});
        ClickUI(FindUI<Button>(this,"直接记选题"));
        Tests.Ok(section=="ideas"&&state.Ideas.Single().Scope==state.Focus&&NextAction()==5,"offline first idea from the guide gets correct owner and progress");
        string id=state.Focus;
        var second=new Entry{Id=Guid.NewGuid().ToString("N"),Name="晚安读书",Group="",Sites=book.Accounts[0].Sites.ToList(),Browser="Chrome"};
        Save(b=>b.Accounts.Add(second));
        Go("radar");Tests.Ok(SwitchFocus(second.Id)&&((Entry)FindUI<ComboBox>(this,"当前账号").SelectedItem).Id==second.Id,"switch while on news refreshes displayed scope");
        Go("ideas");Tests.Ok(SwitchFocus(id)&&((Entry)FindUI<ComboBox>(this,"当前账号").SelectedItem).Id==id&&state.Ideas.Count(MatchesIdea)==1,"switch on calendar restores the intended owner");
        var model=new Provider{Model="model-x"};model.SetKey(Experience.dummy);state.Providers.Add(model);state.DefaultId=model.Id;
        var alternate=new Provider{Model="other"};state.Providers.Add(alternate);state.Routes["标题生成"]=alternate.Id;Persist();
        state.Turns.Add(new Turn{Scope=id,Fresh=true,Task="账号诊断",Ask="我的账号",Reply="已有方向"});
        int calls=0;Wire.Stub=(url,json)=>{calls++;throw new IOException("Unexpected request");};
        showStart=false;Go("chat");input.Text="给这个选题拟三个标题";
        Tests.Ok(Tests.Children<Button>(work).Any(x=>x.Content is string&&x.Content.ToString().Contains("other")),"task-specific route shown in composer");
        pieceName="demo.txt";piece="演示附件";RenderWork();Tests.Pump();
        ClickUI(FindUI<Button>(this,"查找对标"));NewThread();Prepare("其他示例");Quit();
        Tests.Ok(calls==0&&pieceName=="demo.txt"&&input.Text=="给这个选题拟三个标题"&&IsVisible&&!quitting&&!SwitchFocus(second.Id),"shortcut, new chat, tray exit and account switch protect unsent attachment");
        input.Clear();piece=pieceName="";
        input.Text="仅本机，不调用模型，写个标题";Submit(input.Text);
        Tests.Ok(calls==0&&input.Text!="","local-only request does not submit or clear draft");
        input.Clear();Submit("不联网，只用现有资料，寻找与定位匹配的对标账号");StudioTests.WaitUntil(()=>job==null);
        Tests.Ok(calls==0&&state.Turns.Last().Task=="对标发现"&&state.Turns.Last().Reply.Contains("未搜索网页"),"peer discovery honors no-web request with official route enabled");
        Wire.Stub=null;
        var old=new Turn{Scope=second.Id,Ask="独立的历史"};state.Turns.Add(old);
        for(int i=0;i<245;i++)Remember(new Turn{Scope=id,Fresh=true,Ask="问题"+i,Task="对话",Reply="答复"+i});
        Tests.Ok(state.Turns.Contains(old)&&state.Turns.Count(Current)==240,"per-account turn retention");
        for(int i=0;i<480;i++)state.Ideas.Add(new Idea{Title="城市随拍 "+i,Scope=id,Fresh=true,Day=DateTime.Today.AddDays(i-5).ToString("yyyy-MM-dd"),State=i<9?"待发布":"已排期",Memo=i==233?"稀有备注":"",Body="约朋友去拍日落",Platform="抖音"});
        var hidden=new Idea{Title="已归档题目",Scope=second.Id};state.Ideas.Add(hidden);Save(b=>b.Accounts.Last().Archived=true);
        Tests.Ok(!LiveIdea(hidden),"archived work excluded from recommendations and portfolio");
        showStart=true;Go("chat");Tests.Snap(this,"daily");
        ClickUI(FindUI<Button>(this,"今日排期 1"));Tests.Ok(section=="ideas"&&state.Ideas.Count(MatchesIdea)==1,"today count links to exact list");
        OpenIdeas("已逾期");Tests.Ok(state.Ideas.Count(MatchesIdea)==5,"overdue uses calendar day and excludes held or published");
        var clock=Stopwatch.StartNew();OpenIdeas("全部");Tests.Pump();
        Console.WriteLine("TIME render 481 ideas_ms="+clock.ElapsedMilliseconds);
        Func<int> cards=()=>Tests.Children<Button>(work).Count(x=>x.Content as string=="编辑");
        Tests.Ok(cards()==12,"only first 12 idea cards rendered");
        ClickUI(FindUI<Button>(work,"查看更多  ·  还剩 469 条"));Tests.Ok(cards()==24,"load more ideas");
        ideaSearch.Text="稀有备注";StudioTests.WaitUntil(()=>cards()==1);
        Tests.Ok(state.Ideas.Single(MatchesIdea).Title=="城市随拍 233","internal memo search");
        Tests.Snap(this,"find-idea");OpenIdeas("待发布");Tests.Snap(this,"pending");
        Tests.Ok(state.Ideas.Count(MatchesIdea)==9,"ready drafts filter");
        var settings=SettingsWindow();Tests.Show(settings);var storage=StorageSheet(settings);Tests.Show(storage);
        Footer(storage,"storage");Tests.Snap(storage,"storage");storage.Close();settings.Close();
        Tests.Ok(Persist(),"persist before moving");
        string workFile=Path.Combine(store.Root,"studio.v21.json");
        string cfg=Path.Combine(store.Root,"providers.json");
        using(File.Open(workFile,FileMode.Open,FileAccess.Read,FileShare.None)){
            state.DefaultId=alternate.Id;Tests.Ok(SaveConfig(),"provider-only change independent of locked conversation file");
        }
        Tests.Ok(Studio.Read(store.Root).DefaultId==alternate.Id,"provider choice persisted");
        using(File.Open(cfg,FileMode.Open,FileAccess.Read,FileShare.None)){
            state.DefaultId=model.Id;Tests.Ok(!SaveConfig(),"locked provider write reported");state.DefaultId=alternate.Id;
        }
        Tests.Ok(Studio.Read(store.Root).DefaultId==alternate.Id,"prior provider file intact");
    }
 }
 public static class DailyTests {
    static void Refused(Action a,string text){
        bool blocked=false;
        try{a();}catch(IOException){blocked=true;}catch(OperationCanceledException){blocked=true;}catch(InvalidDataException){blocked=true;}
        Tests.Ok(blocked,text);
    }
    public static void Run(Store db){
        var desk=new Desk(db,false);Tests.Show(desk);desk.VerifyDaily();desk.Close();
        var home=db.Root;
        var parent=Path.GetDirectoryName(home);
        var next=Location.NewFolder(parent);
        string profile=Browser.Profile(home,db.Read().Accounts[0]);
        Directory.CreateDirectory(profile);
        var test=Path.Combine(profile,"demo.txt");File.WriteAllText(test,"profile fixture");
        File.WriteAllText(Path.Combine(home,"unrelated.txt"),"not managed");
        long size=Location.Size(home);
        Action<string> move=target=>Location.Transfer(home,home,target,null,CancellationToken.None);
        Refused(()=>move(Path.Combine(home,"nested")),"nested target refused");
        Refused(()=>move(parent),"existing target refused");
        var token=new CancellationTokenSource();
        Refused(()=>Location.Transfer(home,home,Location.NewFolder(parent),n=>token.Cancel(),token.Token),"mid-copy cancel leaves active root unchanged");
        using(File.Open(test,FileMode.Open,FileAccess.Read,FileShare.None))Refused(()=>move(Location.NewFolder(parent)),"locked profile fails safely");
        Tests.Ok(Location.Resolve(home)==home&&Location.Size(home)==size,"failed moves preserve original data");
        move(next);
        var active=Location.Resolve(home);
        var state=Studio.Read(next);var account=new Store(active).Read().Accounts[0];
        Tests.Ok(active==next&&state.Ideas.Count==482&&state.Fresh(account.Id)&&state.P(account.Id).Locked&&state.Providers.First().Key()==Experience.dummy,"move + reload work, profiles and encrypted model configuration");
        Tests.Ok(File.ReadAllText(Path.Combine(Browser.Profile(active,account),"demo.txt"))=="profile fixture"&&File.Exists(test)&&Location.Size(active)==size&&!File.Exists(Path.Combine(next,"unrelated.txt")),"managed files copied and original retained");
        Location.Revert(home);Tests.Ok(Location.Resolve(home)==home&&Studio.Read(home).Ideas.Count==482,"return to prior snapshot");
        Location.Revert(home);Tests.Ok(Location.Resolve(home)==next,"return to relocated copy");
        File.WriteAllText(Path.Combine(next,".rx-workspace"),"bad");
        Refused(()=>Location.Resolve(home),"mismatched disk identity blocked");
        Location.Revert(home);Tests.Ok(Location.Resolve(home)==home,"recover despite missing target identity");
        var sparse=Location.NewFolder(parent);Directory.CreateDirectory(sparse);
        string file=Path.Combine(sparse,"studio.v21.json");File.Copy(Path.Combine(home,"providers.json"),Path.Combine(sparse,"providers.json"));
        File.Copy(Path.Combine(home,"studio.v21.json"),file+".bak");File.WriteAllText(Path.Combine(sparse,"studio.v2.json"),"{}");
        Refused(()=>Studio.Read(sparse),"missing master cannot silently resurrect stale V2");
        Refused(()=>Studio.CheckBackup(sparse,q=>false),"declining recovery writes nothing");
        Tests.Ok(!File.Exists(file),"no empty file created");
        Studio.CheckBackup(sparse,q=>true);Tests.Ok(Studio.Read(sparse).Ideas.Count==482&&File.Exists(file+".bak"),"explicit backup recovery");
        File.WriteAllText(file,"{}");Studio.CheckBackup(sparse,q=>true);
        Tests.Ok(Studio.Read(sparse).Ideas.Count==482&&Directory.GetFiles(sparse,"*.damaged-*").Length==1,"corrupt work retained for manual inspection after restore");
    }
 }
}
