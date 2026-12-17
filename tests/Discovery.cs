using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
namespace RxMedia {
 public static class DiscoveryTests {
    public static void Run(Store db){
        Tests.Demo(db);var state=new Studio{Minutes=60,Scheduled=false};state.Write(db.Root);
        string path=Path.Combine(db.Root,"studio.v21.json");
        var legacy=Studio.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
        legacy.Remove("Library");File.WriteAllText(path,Studio.Json().Serialize(legacy));
        Tests.Ok(Studio.Read(db.Root).Minutes==30,"upgrade from old hourly default");
        string xml="<rss xmlns:media='http://search.yahoo.com/mrss/'><channel><item><link>https://example.org/article</link><title>内容</title><media:thumbnail url='https://example.org/cover.jpg'/><description><![CDATA[<img src='/pic.jpg'>原文简介]]></description></item></channel></rss>";
        var item=Radar.Parse(new MemoryStream(Encoding.UTF8.GetBytes(xml)),"演示").Single();
        Tests.Ok(item.Cover.EndsWith("cover.jpg")&&item.Picture.EndsWith("pic.jpg")&&item.Summary=="原文简介","RSS cover and embedded image priority");
        Tests.Ok(Sources26.Art(item.Url,"<meta content='/hero.jpg' property='og:image'>")=="https://example.org/hero.jpg","article image metadata");
        Tests.Ok(Sources26.Preview("https://youtu.be/abcdef12345").EndsWith("hqdefault.jpg"),"video thumbnail fallback");
        Tests.Ok(Sources26.Work("https://www.douyin.com/video/12345678")&&!Sources26.Work("https://www.douyin.com/user/self")&&!Sources26.Work("https://example.org/video/1234")&&!Sources26.Work("https://www.douyin.com/video/123?token=a"),"browser import only public work links");
        var desk=new Desk(db,false);Tests.Show(desk);desk.CheckDiscovery();desk.Close();
    }
 }
 public partial class Desk {
    void PauseView(int ms){var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<ms){Tests.Pump();Thread.Sleep(35);}}
    public void CheckDiscovery(){
        string id=book.Accounts[4].Id;SwitchFocus(id);
        state.P(id).Position="舞蹈 翻跳 音乐 舞蹈表演 手势舞";
        state.P(id).Position+="。不做短剧、教学或资讯。";
        var blocked=Sources26.Imported("https://www.youtube.com/watch?v=abcdef12345","MIRRORED Dance Tutorial");blocked.Channel="dance-public";
        Tests.Ok(!DanceItem(new SourceItem{Title="游戏与手机联动",Summary="在音乐与舞蹈之间"}),"incidental mention of dancing is not a dance work");
        var batchDemo=new List<SourceItem>{new SourceItem(),new SourceItem(),new SourceItem()};
        Tests.Ok(ApplyBriefs(batchDemo,"0|整理视频字幕。\n1｜生成一段简短动画。\n2|https://example.org/\n99|索引错误的内容")==2&&batchDemo[2].Brief=="","Chinese brief indices, skip links and unknown rows");
        var pairDemo=new List<SourceItem>{new SourceItem(),new SourceItem()};
        Tests.Ok(ApplyBriefs(pairDemo,"只有一条译文")==0&&pairDemo.All(i=>i.Brief==""),"translation count mismatch keeps originals");
        Tests.Ok(ApplyBriefs(pairDemo,"这是第一条中文内容\n这是第二条中文内容")==2&&pairDemo[1].Brief.Contains("第二"),"aligned short Chinese translations");
        Tests.Ok(!UsableBrief("inference.sh可调用")&&!UsableBrief("使用剪辑软件完成以下"),"incomplete descriptions rejected");
        var scopeTaste=Preferences(Selected());
        var example=Sources26.Imported("https://www.douyin.com/video/123456789","单人手势舞");
        scopeTaste.Reviews[IdOf(example)]=new Reading{Why="题材与账号定位不匹配"};
        var rejected=Evaluate(example,scopeTaste);
        Tests.Ok(rejected.ReferenceOnly&&!Strong(rejected)&&rejected.Topic==0,"AI negative verdict overrides keyword score");
        var fitBlocked=Evaluate(blocked,Preferences(Selected()));
        Tests.Ok(fitBlocked.Excluded&&!Strong(fitBlocked),"excluded format takes precedence over topic match");
        state.P(id).Position="舞蹈 翻跳 音乐 舞蹈表演 手势舞";
        state.AiFeed=false;state.Feeds="IT之家 https://www.ithome.com/rss/";lib.Automatic=false;
        Go("radar");var task=EnsureFresh();
        while(!task.IsCompleted)PauseView(150);task.GetAwaiter().GetResult();
        foreach(var line in lib.Feeds)Console.WriteLine("FEED "+line.Key+" "+line.Value);
        Tests.Ok(lib.Feeds.Count>=7&&state.Items.Count>0,"source statuses with real refresh");
        var y=state.Items.FirstOrDefault(x=>x.Channel=="dance-public"&&x.Cover!="");
        var bili=state.Items.FirstOrDefault(x=>x.Channel=="bili-chart");
        var dy=state.Items.FirstOrDefault(x=>x.Channel=="dy-chart");
        var baidu=state.Items.FirstOrDefault(x=>x.Channel=="bd-chart");
        Console.WriteLine("VISUAL "+state.Items.Count(i=>i.Cover!="")+" of "+state.Items.Count);
        foreach(var source in new[]{y,bili,dy,baidu}.Where(x=>x!=null)){
            Console.WriteLine("SOURCE "+Sources26.Platform(source)+" cover="+(source.Cover!="")+" date="+source.Date+" metrics="+Figures(source));
        }
        Tests.Ok(state.Items.Any(x=>Sources26.ChartItem(x)),"platform charts reachable");
        Tests.Ok(y!=null&&y.Preview!="","real dance channel covers and fallback");
        SetKind("推荐");PauseView(3800);Tests.Snap(this,"discover");
        var imgs=Tests.Children<Border>(work).Count(x=>x.Background is ImageBrush);
        Console.WriteLine("LOADED "+imgs);
        if(imgs==0){PauseView(9000);Tests.Snap(this,"discover");}
        Tests.Ok(Tests.Children<Border>(work).Any(x=>x.Background is ImageBrush),"real thumbnails rendered in WPF");
        var first=NewsResults().First();Tests.Ok(first.Item.Channel=="dance-public"||DanceItem(first.Item),"dance account scoped suggestions");
        var why=first.Reason;Tests.Ok(why.Contains("匹配")&&first.Score>0,"visible match and explanation");
        ClickUI(FindUI<Button>(this,"查看分析  ›"));PauseView(380);Tests.Snap(this,"details");
        Tests.Ok(reader!=null&&Tests.Children<TextBlock>(reader).Any(x=>x.Text.Contains("如何与自己的作品区分")),"right drawer shows differences");CloseReader();
        ClickUI(FindUI<Button>(this,"瀑布流"));PauseView(2200);Tests.Snap(this,"waterfall");
        Tests.Ok(Studio.Read(store.Root).Library.View=="瀑布流","view preference persisted");
        ClickUI(FindUI<Button>(this,"精简"));SetKind("精选视频");PauseView(1800);Tests.Snap(this,"ranks");
        var selected=NewsResults().First();
        Tests.Ok(Editorial.IsVideo(selected.Item),"compact view contains specific videos");
        var item=y;var score=Evaluate(item,Preferences(Selected())).Score;
        React(item,id,"收藏");PauseView(800);
        Tests.Ok(Saved(item,id)&&!Saved(item,book.Accounts.First().Id),"account isolated favorites");
        Tests.Ok(Evaluate(item,Preferences(Selected())).Score>=score,"bookmark alters recommendation");
        React(item,id,"不感兴趣");Tests.Ok(Hidden(item,id)&&!Hidden(item,book.Accounts[1].Id),"negative feedback isolated");
        React(item,id,"恢复显示");Tests.Ok(!Hidden(item,id),"unhide works");
        var sample=Sources26.Imported("https://www.douyin.com/video/123456789","街头手势舞 #红薯求助站 怎么拍");sample.Date=Studio.Stamp();sample.Fans=800;sample.Views=31000;sample.Likes=3000;
        sample.Rank=4;sample.PriorRank=9;sample.Author="演示创作者";sample.AuthorUrl="https://www.douyin.com/user/example";
        state.Items.Add(sample);
        state.P(id).Accepted.Add(new Peer{Url=sample.AuthorUrl,Name=sample.Author});
        state.Keywords="手势舞";
        foreach(var key in new[]{"潜力爆款","低粉爆款","飙升热点","求助","热门话题","对标动态","关注"}){
            radarFilter=key;Tests.Ok(NewsResults().Any(x=>x.Item==sample),"qualified filter "+key);
        }
        radarFilter="推荐";lib.View="图文";
        var model=new Provider{Model="study-local-test",Protocol="OpenAI Chat Completions",Endpoint="http://127.0.0.1:1/v1"};state.Providers.Add(model);state.DefaultId=model.Id;
        int calls=0;lib.Skills=false;lib.XEnabled=false;lib.Automatic=true;lib.AutoCount=1;
        Wire.Stub=(url,json)=>{calls++;return Studio.Json().DeserializeObject("{\"choices\":[{\"message\":{\"content\":\"{\\\"why\\\":\\\"舞蹈定位\\\",\\\"cause\\\":\\\"缺少完播数据\\\",\\\"angle\\\":\\\"换开场节奏\\\",\\\"topic\\\":\\\"试试慢半拍\\\"}\"}}]}");};
        StartAuto(new List<SourceItem>{sample,sample,item});
        StudioTests.WaitUntil(()=>!analyzing);
        Tests.Ok(calls==1&&lib.Studies.Count==1,"high score dedupe limit one model request");
        var r=lib.Studies[0];StartAuto(new List<SourceItem>{r.Item});StudioTests.WaitUntil(()=>!analyzing);
        Tests.Ok(calls==1,"do not repeat existing analysis");
        Wire.Stub=null;lib.Automatic=false;
        var brief=Evaluate(item,Preferences(Selected()));
        ClickSheet(s=>{Tests.Ok(FindUI<ComboBox>(s,"发布平台").SelectedItem.ToString()=="抖音","target platform defaults to current account");});SaveNews(brief,null);
        var saved=Studio.Read(store.Root).Ideas.Single();
        Tests.Ok(saved.Origin!=null&&saved.Origin.Cover!=""&&saved.OriginReason!=""&&saved.Platform=="抖音"&&Sources26.Platform(saved.Origin)=="YouTube","save preserves origin, cover, rationale and publishing target");
        OpenIdeas("全部");PauseView(700);Tests.Snap(this,"library");
        Tests.Ok(Tests.Children<Border>(work).Any(x=>x.Background is ImageBrush),"idea cover rendered");
        state.Ideas.Add(new Idea{Title="创作中的选题",Scope=id,State="创作中",Platform="抖音"});
        state.Ideas.Add(new Idea{Title="今日待发",Scope=id,Day=DateTime.Today.ToString("yyyy-MM-dd"),State="待发布",Platform="抖音"});
        ClickUI(FindUI<Button>(this,"看板"));PauseView(260);Tests.Snap(this,"board26");
        ClickUI(FindUI<Button>(this,"日历"));Tests.Snap(this,"month26");
        Tests.Ok(lib.Plan=="日历"&&Tests.Children<TextBlock>(work).Any(x=>x.Text.Contains("今日待发")),"scheduled card on calendar");
        ClickUI(FindUI<Button>(this,"AI 推荐选题"));Tests.Snap(this,"picks26");
        Tests.Ok(FindUI<Button>(this,"采用")!=null,"AI proposals separate from saved topics");
        for(int k=0;k<3;k++)state.Ideas.Add(new Idea{Scope=id,State="已发布",Day=DateTime.Today.AddDays(-k-1).ToString("yyyy-MM-dd"),Title="公园记录 "+k,Platform="抖音",Plays=1000,Engagements=40});
        var stronger=new Idea{Scope=id,State="已发布",Day=DateTime.Today.ToString("yyyy-MM-dd"),Title="街角摄影",Platform="抖音",Plays=1800,Engagements=112};
        RecordOutcome(stronger,null);
        Tests.Ok(lib.Signals.Any(s=>s.Action.Contains("优于平时")&&s.Value>0),"published views and engagement above account median adjust preference");
        stronger.Result=3;Tests.Ok(CompareResults(stronger,null)==3,"manual rating overrides performance");
        Width=825;Height=508;lib.View="图文";SetKind("推荐");Go("radar");PauseView(600);Tests.Snap(this,"narrow26");
        readingScroll.ScrollToVerticalOffset(125);PauseView(300);double anchor=readingScroll.VerticalOffset;
        RefreshFinished(5);Tests.Pump();Tests.Ok(anchor>0&&Math.Abs(readingScroll.VerticalOffset-anchor)<1&&freshItems.IsVisible,"refresh keeps reading position");
        string temp=Photos.Cache(store.Root,lib);
        Tests.Ok(Photos.Bytes(temp)>0,"separate image cache populated");
        var savedPath=Photos.ArtFile(store.Root,Photos.Hash(IdOf(item)));
        Tests.Ok(File.Exists(savedPath),"bookmarked picture preserved separately");
        var other=Path.Combine(temp,"other.txt");File.WriteAllText(other,"keep");Photos.Trim(temp,0,0,true);
        Tests.Ok(File.Exists(other)&&File.Exists(savedPath)&&Photos.Bytes(temp)==0,"clear only managed thumbnails, retain bookmark and other files");
        lib.Cache=Path.GetDirectoryName(store.Root);Tests.Ok(!Photos.Cache(store.Root,lib).StartsWith(store.Root),"separate cache root option");
    }
 }
}
