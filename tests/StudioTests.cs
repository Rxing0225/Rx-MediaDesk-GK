using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Threading;
using System.Text;
using System.Diagnostics;

namespace RxMedia {
 public partial class Desk {
    public void VerifyFlow(){
        Tests.Ok(Studio.Route("结合我的账号定位，推荐今天最值得跟进的三个热点。列出适合的账号、角度和来源。")=="热点分析","hot prompt uses news route");
        Tests.Ok(Studio.Route("从 #红薯求助站 和海外社区里找到真实问题，整理成适合我的账号的选题。")=="需求挖掘","demand prompt routes correctly");
        Tests.Ok(Studio.Route("给抖音做3个不同选题，标题不超过16字")=="选题推荐"&&Studio.Route("给这个选题拟三个标题")=="标题生成","topic and headline routes distinct");
        Tests.Ok(ReviewNote("标题：入门两步\n正文：①选样；②演示；③比较").Contains("3 项")&&ReviewNote("标题：入门三步\n正文：①选样②演示③比较")=="","step mismatch detected before copying");
        Tests.Ok(TitleOf("假期去哪里｜带地图去公园")=="假期去哪里"&&BodyOf("假期去哪里｜带地图去公园")=="带地图去公园","title and body split");
        string link="https://www.douyin.com/article/123456";
        Tests.Ok(Materials.DouyinTitle("演示号：果园的一天 #果树 29 果园的一天 #果树",link)=="果园的一天 #果树","article label deduplicated / counter omitted");
        Tests.Ok(Materials.DouyinTitle("测试：周末种花 5 周末种花",link.Replace("article","video"))=="周末种花","video label deduplicated");
        Tests.Ok(Materials.DouyinTitle("首页",link)==""&&Materials.DouyinTitle("私密作品",link)==""&&Materials.DouyinTitle("测试：某个标题","https://example.org/video/123")==""&&!Radar.IsCreator("https://www.douyin.com/user/self"),"private and navigation links rejected");
        var account=book.Accounts[4];string id=account.Id;state.Focus=id;
        var profile=state.P(id);var other=book.Accounts[0];
        var model=new Provider{Model="test",Protocol="OpenAI Chat Completions",Endpoint="http://127.0.0.1:1/v1"};
        state.Providers.Add(model);state.DefaultId=model.Id;state.AiFeed=false;state.Scheduled=false;
        int calls=0;string sent="";bool fail=false;
        Wire.Stub=(url,json)=>{
            calls++;sent=json;
            if(fail)throw new IOException("本机网关未响应");
            return Studio.Json().DeserializeObject("{\"choices\":[{\"message\":{\"content\":\"测试回复\"}}]}");
        };
        Go("all");Tests.Snap(this,"flow-accounts");
        Tests.Ok(FindUI<Button>(this,account.Name+" · 账号画像")!=null,"account row links to profile");
        ClickSheet(s=>{Tests.Snap(s,"flow-profile");Footer(s,"profile");});EnterProfile(account);
        Submit("分析我的账号定位和历史内容，给出一个下次更新时能验证的改进建议。");
        Tests.Ok(calls==0&&state.Turns.Last().Task=="补充资料"&&profile.Position=="","no samples -> import hint, no model usage");
        Tests.Snap(this,"flow-guide");
        ApplyDiagnosis(profile,"定位建议｜为初学者讲种花。证据：有80条。差距：不明确");
        Tests.Ok(profile.Position=="为初学者讲种花","position excludes diagnostic body");
        profile.Locked=true;ApplyDiagnosis(profile,"定位建议｜更新为完全不同的定位");
        Tests.Ok(profile.Position=="为初学者讲种花","locked profile unchanged");
        profile.Material="花园里怎样给玫瑰换盆\n玫瑰花期的日常护理";
        var source=new SourceItem{Url="https://example.org/topic",Title="某条热点",Summary="指定材料对应的信息",Source="例子"};
        state.Items.Add(new SourceItem{Url="https://example.org/news",Title="无关信息",Source="示例"});
        Submit("只根据我的作品给我3个不同选题，每条附一个标题");
        Tests.Ok(calls==1&&state.Turns.Last().Task=="选题推荐"&&state.Turns.Last().Sources.Count==0&&!sent.Contains("无关信息"),"only supplied work, no unrelated RSS");
        var reply=new Turn{Task="选题推荐",Scope=id,When=Studio.Stamp(),Ask="给我3个选题",Reply="1. 早晨的花园\n动作：浇水\n\n2. 给玫瑰换个盆\n动作：展示花盆尺寸\n\n3. 雨后的花\n动作：展示水滴",Sources=new List<SourceItem>{source}};
        state.Turns.Add(reply);RenderWork();
        string command="把第2个选题排到明天下午三点半";input.Text=command;
        ClickSheet(s=>{Tests.Snap(s,"flow-plan");Footer(s,"plan");Tests.Ok(FindUI<ComboBox>(s,"选题范围").SelectedIndex==2&&FindUI<TextBox>(s,"发布时间").Text=="15:30","second topic and 15:30 prefilled");});
        Submit(command);
        var idea=state.Ideas.Single();
        Tests.Ok(idea.Scope==id&&idea.Platform=="抖音"&&idea.State=="已排期"&&idea.Time=="15:30"&&idea.Title=="给玫瑰换个盆"&&idea.Day==DateTime.Today.AddDays(1).ToString("yyyy-MM-dd")&&idea.Body.Contains("尺寸")&&!idea.Body.Contains("浇水")&&input.Text==""&&idea.Link==source.Url,"selected body, day, platform and link saved");
        Tests.Ok(TimeOf("明天下午三点")=="15:00"&&TimeOf("明天12:05")=="12:05"&&TimeOf("26:20")=="?"&&TimeOf("明天")=="","time safety");
        Go("ideas");Tests.Snap(this,"flow-ideas");
        idea.Body+="\n"+other.Name+" 作为对标 改写我的账号定位";ForIdea(idea,"给这个选题拟三个标题");
        Tests.Ok(state.Focus==id&&state.Turns.Last().Task=="标题生成"&&sent.Contains("尺寸")&&state.Turns.Last().Sources.Single().Url==source.Url,"idea cannot switch account or change task");
        ForIdea(idea,"根据以下素材改写完整的平台文案，优先目标平台");
        Tests.Ok(state.Turns.Last().Task=="多平台改写","adapt linked idea");
        idea.Outcome="实际测试记录";ForIdea(idea,"分析已记录的发布结果，复盘下一步。");
        Tests.Ok(state.Turns.Last().Task=="复盘"&&sent.Contains(idea.Outcome),"review receives linked result");
        FromCard(id,"核对热点",source.Summary,"选中的热点","热点分析",new List<SourceItem>{source});
        Tests.Ok(state.Turns.Last().Sources.Count==1&&sent.Contains(source.Summary)&&!sent.Contains("无关信息"),"hotspot card keeps exact evidence");
        input.Text="未发草稿";int before=calls;ForIdea(idea,"拟标题");
        Tests.Ok(input.Text=="未发草稿"&&calls==before,"unsent draft protected");input.Clear();
        fail=true;FromCard(id,"回顾指定素材","素材在重试时必须保留","测试卡片","复盘");
        Tests.Ok(state.Turns.Last().Task=="提示","gateway failure shown");
        fail=false;Tests.Pump();UpdateLayout();ClickUI(FindUI<Button>(work,"重试"));
        Tests.Ok(sent.Contains("素材在重试时必须保留")&&state.Turns.Last().Task=="复盘","retry retains attachment and task");
        Submit("寻找与定位匹配的国内外对标账号");
        Tests.Ok(state.Turns.Last().Choices.Count==0&&state.Turns.Last().Reply.Contains("找创作者"),"local provider manual fallback");
        Submit("作为对标 https://www.youtube.com/@testcreator");
        Tests.Ok(state.Turns.Last().Choices.Count==1&&profile.Accepted.Count==0&&!Timeline(id).Contains("@testcreator"),"no unselected creator in timeline");
        NewThread();Submit("把第2个选题排到明天下午三点半");
        Tests.Ok(state.Ideas.Count==1&&Studio.Read(store.Root).Ideas.Single().Time=="15:30","new thread isolated and time persisted");
        Tests.Ok(Studio.Route("请整理一张待发布选题卡，留出复盘建议。")=="选题推荐","draft intent wins over later review notes");
        Tests.Ok(Studio.Route(AdaptRequest)=="多平台改写"&&AdaptRequest.Contains("小红书")&&AdaptRequest.Contains("哔哩哔哩")&&AdaptRequest.Contains("抖音"),"three specific platforms requested");
        var sample="今晚的舞｜蓝色花园\n跟上节拍。\n内部备注：留意完播";
        Tests.Ok(TitleOf(sample)=="今晚的舞｜蓝色花园"&&BodyOf(PublishText(sample))=="跟上节拍。"&&NoteText(sample)=="留意完播","multiline headline and internal note separated");
        Tests.Ok(DanceItem(new SourceItem{Channel="dance-public",Title="Mirror"})&&!DanceItem(new SourceItem{Title="新款芯片发布"}),"dance channel accepts related updates, rejects unrelated tech");
        Tests.Ok(Dance(new Profile{Position="卡点手势舞"})&&!Dance(new Profile{Position="科技数码"}),"dance detection scoped to account");
        var old=state.P(id);old.Position="原有账号方向";old.Material="历史样本请勿引用";
        state.Turns.Add(new Turn{Scope=id,Ask="旧对话",Reply="历史样本请勿引用"});
        state.Ideas.Add(new Idea{Scope=id,Title="旧选题"});
        state.FreshIds.Add(id);
        var startup=state.P(id);startup.Position="新方向示例 手势舞";startup.Locked=true;
        Tests.Ok(Recommend(new SourceItem{Channel="dance-public",Title="Mirror step"}).Contains(account.Name),"cross-language dance feed routes to matching account");
        Tests.Ok(Timeline(id)==""&&startup.Material==""&&NotesFor(id)=="","fresh mode excludes earlier material, notes and chats");
        input.Clear();Go("chat");FirstTopics();
        Tests.Ok(state.Turns.Last().Fresh&&state.Turns.Last().Task=="选题推荐"&&sent.Contains("新方向示例")&&!sent.Contains("旧选题")&&!sent.Contains("原有账号方向")&&!sent.Contains("历史样本请勿引用")&&!sent.Contains("无关信息"),"new direction without history or unrelated topics");
        int priorCalls=calls;
        startup.Diagnosis="";
        Submit("找10个国内外手势舞对标账号，先列候选，等我选择。");
        Tests.Ok(calls==priorCalls&&state.Turns.Last().Task=="对标发现","locked direction does not trigger an extra diagnosis");
        var saved=Studio.Read(store.Root);
        Tests.Ok(saved.Fresh(id)&&saved.P(id).Locked&&saved.P(id).Position=="新方向示例 手势舞","fresh profile survives restart");
        BackToHistory();
        Tests.Ok(!state.Fresh(id)&&state.P(id).Position=="原有账号方向"&&Timeline(id).Contains("旧对话"),"previous direction restored");
        Wire.Stub=null;
    }
    public void SeedNews(Batch[] rows){
        int added=Radar.Merge(state,rows);
        Tests.Ok(added>0&&Radar.Merge(state,rows)==0,"feed dedup");
        state.Keywords="GPT,人工智能,大模型";
        state.P(book.Accounts[0].Id).Position="AI 资讯 大模型发布 科技行业动态";
        state.P(book.Accounts[1].Id).Position="GPT 额度重置 使用教程";
        Tests.Ok(Recommend(new SourceItem{Title="GPT 额度重置规则"}).Contains(book.Accounts[1].Name),"intent matches tutorial");
        Tests.Ok(Recommend(new SourceItem{Title="大模型发布 AI 行业动态"}).Contains(book.Accounts[0].Name),"model news matches AI");
        Tests.Ok(!Recommend(new SourceItem{Title="OpenAI 寻求扩大银行信贷额度"}).Contains(book.Accounts[1].Name),"finance unrelated to GPT usage");
        Go("chat");Tests.Snap(this,"home");
        var s=SettingsWindow();Tests.Show(s);Tests.Snap(s,"settings");s.Close();
        s=ProviderWindow(this,null);Tests.Show(s);Tests.Snap(s,"deepseek");s.Close();
        Go("radar");Tests.Snap(this,"news");
        radarFilter="AI 资讯";RenderWork();Tests.Snap(this,"events");
        radarFilter="额度";RenderWork();Tests.Snap(this,"resets");
        Go("chat");Submit("Codex 额度重置了吗");StudioTests.WaitUntil(()=>job==null);
        Tests.Ok(state.Turns.Last().Sources.All(x=>x.Channel=="codex-resets/recent")&&state.Turns.Last().Reply!="","Codex no-model route");
        NewThread();
        Submit("给我今天的 AI 日报");StudioTests.WaitUntil(()=>job==null);
        Tests.Ok(state.Turns.Last().Sources.Any(x=>x.Channel=="dailies/latest"&&x.Summary!=""),"daily digest live");
        NewThread();
        Go("chat");Submit("今天有哪些热点适合我的账号？");
        Tests.Ok(state.Turns.Last().Sources.Count>0,"no-key chat uses RSS");
        Tests.Snap(this,"localChat");
        NewThread();state.Focus=book.Accounts.First().Id;
        Submit("作为对标 https://www.youtube.com/@examplechannel");
        Tests.Ok(state.Turns.Last().Choices.Count==1&&state.P(state.Focus).Accepted.Count==0&&!Timeline(state.Focus).Contains("examplechannel"),"candidate not used before consent");
        var peer=state.Turns.Last().Choices[0];Tests.Snap(this,"peers");
        ClickSheet(w=>Tests.Children<CheckBox>(w.Body).First().IsChecked=true);Accept(state.Focus,peer);
        Tests.Ok(state.P(state.Focus).Accepted.Count==1,"explicit selection");
        ClickSheet(w=>{});EditIdea(null,"DeepSeek 新版本有哪些值得实测的功能？",new List<SourceItem>(),state.Focus,DateTime.Today.AddDays(1));
        Tests.Ok(state.Ideas.Count==1&&state.Ideas[0].State=="已排期","schedule locally");
        Go("ideas");Tests.Snap(this,"ideas");
        Go("chat");
        ClickSheet(w=>Tests.Snap(w,"profile"));ProfileSheet();
        state.Providers.Add(new Provider{Protocol="OpenAI Chat Completions",Endpoint=StudioTests.Address,Name="TEST",Model="local"});
        var p=state.P(state.Focus);p.Locked=true;string old=p.Position;
        Submit("诊断我的账号");
        StudioTests.WaitUntil(()=>job==null);Tests.Ok(state.Turns.Last().Reply.Contains("测试")&&p.Position==old,"model reply and lock");
        Submit("改写为小红书的完整文案");StudioTests.WaitUntil(()=>job==null);
        Tests.Ok(StudioTests.Last.Contains("examplechannel")&&StudioTests.Last.Contains("仅参考"),"approved reference included");
        Tests.Ok(Studio.Read(store.Root).Ideas.Count==1,"state reload");
    }
    void ClickSheet(Action<Sheet> action){
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
            var w=OwnedWindows.OfType<Sheet>().First();action(w);
            Tests.Children<Button>(w.Buttons).Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(w.IsVisible)w.Close();
        }));
    }
 }
 public static class StudioTests {
    public static string Address,Last;
    public static void WaitUntil(Func<bool> ok){
        var sw=Stopwatch.StartNew();
        while(!ok()&&sw.ElapsedMilliseconds<18000){
            Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);Thread.Sleep(20);
        }
        if(!ok())throw new Exception("wait timeout");
    }
    static void Server(TcpListener listener){
        try{
            while(true)using(var c=listener.AcceptTcpClient())using(var stream=c.GetStream()){
                var header=new List<byte>();int read;
                while((read=stream.ReadByte())>=0){
                    header.Add((byte)read);if(read==10&&header.Count>4&&header[header.Count-3]==10)break;
                }
                string h=Encoding.ASCII.GetString(header.ToArray());int len=0;
                foreach(string line in h.Split('\n'))if(line.ToLowerInvariant().StartsWith("content-length:"))int.TryParse(line.Split(':')[1].Trim(),out len);
                if(h.Contains("100-continue")){var cont=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");stream.Write(cont,0,cont.Length);}
                byte[] bytes=new byte[len];int pos=0;while(pos<len){int n=stream.Read(bytes,pos,len-pos);if(n<=0)break;pos+=n;}
                Last=Encoding.UTF8.GetString(bytes);
                string answer="定位建议｜测试定位";
                var json=Studio.Json().Serialize(new{choices=new[]{new{message=new{content=answer}}},data=new[]{new{id="sample"}},models=new[]{new{name="sample"}},output=new[]{new{type="message",content=new[]{new{text=answer}}}},content=new[]{new{text=answer}},candidates=new[]{new{content=new{parts=new[]{new{text=answer}}}}},message=new{content=answer},usage=new{prompt_tokens=9,completion_tokens=4}});
                bytes=Encoding.UTF8.GetBytes(json);byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+bytes.Length+"\r\nConnection: close\r\n\r\n");
                stream.Write(head,0,head.Length);stream.Write(bytes,0,bytes.Length);
            }
        }catch(SocketException){}catch(ObjectDisposedException){}
    }
    public static void Stress(Store db){
        var state=new Studio();var watch=Stopwatch.StartNew();
        int n=0,reloads=0,unique=0;
        var process=Process.GetCurrentProcess();
        for(int cycle=0;cycle<360;cycle++){
            var b=new Batch{Name="本地订阅"};
            for(int i=0;i<24;i++){
                int x=cycle*6+i;
                b.Rows.Add(new SourceItem{Title="测试条目"+x,Url="https://example.org/"+x,Source="演示",Date=DateTime.Today.AddMinutes(x).ToString("yyyy-MM-dd HH:mm"),Summary="验证缓存保留上限和合并结果"});
            }
            int added=Radar.Merge(state,new[]{b});n+=b.Rows.Count;unique+=added;
            if(added!=(cycle==0?24:6)||state.Items.Count>950)throw new Exception("unexpected rolling set");
            if((cycle+1)%20==0){
                state.Write(db.Root);state=Studio.Read(db.Root);reloads++;
            }
            if((cycle+1)%90==0){
                process.Refresh();
                Console.WriteLine("STRESS cycle="+(cycle+1)+" rows="+state.Items.Count+" private_mb="+process.PrivateMemorySize64/1048576+" handles="+process.HandleCount);
            }
        }
        Tests.Ok(n==8640&&unique==2178&&state.Items.Count==950,"360 simulated refreshes, bounded cache and accurate deduplication");
        Tests.Ok(state.Items.Select(i=>i.Url).Distinct().Count()==950&&state.Items.First().Title=="测试条目2177","newest items retained after eviction");
        Tests.Ok(reloads==18&&state.Unread==999&&state.Last!="","18 reloads and unread ceiling");
        int before=state.Items.Count;Radar.Merge(state,new[]{new Batch{Name="本地订阅",Error="超时"}});
        Tests.Ok(state.Health.Contains("超时")&&state.Items.Count==before,"feed outage retains prior items");
        Console.WriteLine("STRESS took "+watch.ElapsedMilliseconds+" ms");
    }
    public static void Run(Store db){
        var state=new Studio();Tests.Ok(state.Minutes==30&&state.P("").Count==10,"default interval and peer limit");
        Tests.Ok(Studio.Route("先诊断我的账号，找 10 个国内外对标账号")=="对标发现"&&Studio.Route("#红薯求助站")=="需求挖掘","routes");
        Tests.Ok(Studio.Public("https://127.0.0.1/token")==""&&Studio.Public("https://example.org/?session=123")==""&&!Studio.Clean("Cookie: dummy-local").Contains("dummy-local"),"private data filtered");
        var ds=new Provider();ds.SetKey("demo-temporary-only");
        Tests.Ok(!Studio.Json().Serialize(ds).Contains("demo-temporary-only")&&ds.Key()=="demo-temporary-only","DPAPI round trip");
        Tests.Ok(Wire.Url(ds,"v1/tools/search")=="https://api.deepseek.com/v1/tools/search","DeepSeek API path");
        var hub=new AiHot(db.Root);
        var data=hub.Poll(CancellationToken.None);WaitUntil(()=>data.IsCompleted);
        var batches=data.Result;
        foreach(var b in batches)Console.WriteLine(b.Name+" "+b.Rows.Count+" "+b.Error);
        Tests.Ok(batches.Length==6&&batches.All(b=>b.Error=="")&&batches[0].Rows.Count>0,"AIHOT six live JSON endpoints");
        Tests.Ok(batches[1].Rows.Any(x=>x.Rank==1&&x.Original!=""&&x.Story!=""),"hot rank and canonical links");
        int sent=hub.Sent;
        var again=hub.Poll(CancellationToken.None);WaitUntil(()=>again.IsCompleted);
        Tests.Ok(again.Result[1].Rows.Count>0&&hub.Sent==sent,"AIHOT cache hit no extra request");
        Tests.Ok(AiHot.Resolve("Codex额度重置了吗")=="codex-resets/recent"&&!AiHot.Resolve("GPT额度重置了吗").Contains("codex"),"separate ChatGPT and Codex scope");
        var items=Radar.Pull(Radar.Feeds,CancellationToken.None).GetAwaiter().GetResult();
        foreach(var b in items)Console.WriteLine(b.Name+" "+b.Rows.Count+" "+b.Error);
        Tests.Ok(items.Count(t=>t.Rows.Count>0)>1,"live RSS");
        var book=db.Save(new Book(),b=>{
            foreach(string name in new[]{"AI 前沿资讯","GPT 使用指南","城市漫游","周末食堂"})
                b.Accounts.Add(new Entry{Name=name,Group="",Id=Guid.NewGuid().ToString("N"),Browser="Chrome",Sites=new List<string>{"red"}});
        });
        var csv=Path.Combine(Path.GetDirectoryName(db.Root),Guid.NewGuid().ToString("N")+".csv");
        File.WriteAllText(csv,"标题,播放量,Cookie\n测试作品,123,sensitiveSample\n",Encoding.UTF8);
        var sample=Materials.Read(csv,db.Root);
        Tests.Ok(sample.Contains("测试作品")&&!sample.Contains("sensitiveSample"),"CSV filtered");
        Wire.Stub=(url,json)=>{
            var js=Studio.Json();
            if(url.EndsWith("/tools/search")&&json.Contains("query"))return js.DeserializeObject("{\"results\":[{\"url\":\"https://space.bilibili.com/123456\",\"title\":\"演示主页\",\"summary\":\"科技\"}]}");
            if(url.EndsWith("/tools/fetch")&&json.Contains("url"))return js.DeserializeObject("{\"content\":\"演示正文\"}");
            if(url.EndsWith("/chat/completions")&&json.Contains("deepseek_web_search")&&json.Contains("deepseek_read_url"))
                return js.DeserializeObject("{\"choices\":[{\"message\":{\"content\":\"测试回答\",\"server_tool_calls\":[{\"calls\":[{\"action\":{\"sources\":[{\"url\":\"https://example.org/report\",\"title\":\"演示证据\"}]}}]}]}}]}");
            throw new Exception("bad protocol");
        };
        var refs=new List<SourceItem>();
        var answer=Wire.Ask(ds,"test","test",true,refs,CancellationToken.None).GetAwaiter().GetResult();
        Tests.Ok(answer=="测试回答"&&refs.Single().Title=="演示证据","DeepSeek chat web tool contract (stub)");
        var hits=Wire.Query(ds,"测试关键词",false,CancellationToken.None).GetAwaiter().GetResult();
        Tests.Ok(Radar.IsCreator(hits.Single().Url)&&!Radar.IsCreator("https://www.bilibili.com/video/123456"),"DeepSeek search stub and account URL filter");
        Tests.Ok(Wire.Query(ds,"https://example.org/",true,CancellationToken.None).GetAwaiter().GetResult().Single().Summary=="演示正文","DeepSeek fetch contract (stub)");
        Wire.Stub=null;
        if(File.Exists("out\\test-sheet.xlsx"))Tests.Ok(Materials.Read("out\\test-sheet.xlsx",db.Root).Contains("TestWork"),"read xlsx");
        if(File.Exists("out\\test-video.mp4"))Tests.Ok(Materials.Frames("out\\test-video.mp4",3,CancellationToken.None).Count==3,"video frame sampling");
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();Address="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port;Task.Run(()=>Server(listener));
        try{
            foreach(string type in Wire.Protocols.Skip(1)){
                var p=new Provider{Protocol=type,Endpoint=Address,Model="sample"};var ask=Wire.Ask(p,"context","hello",false,new List<SourceItem>(),CancellationToken.None);
                WaitUntil(()=>ask.IsCompleted);Tests.Ok(ask.Result.Contains("测试定位"),"mock "+type);
            }
            var d=new Desk(db,false);Tests.Show(d);d.SeedNews(items.Concat(batches).ToArray());d.Close();
        }finally{listener.Stop();}
    }
 }
}
