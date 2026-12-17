using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace RxMedia {
 public class Expansion {
    public static void Run(Store db){
        Tests.Demo(db);var desk=new Desk(db,false);Tests.Show(desk);desk.CheckExpansion();desk.Close();
    }
 }
 public partial class Desk {
    public void CheckExpansion(){
        state.Scheduled=false;var a=book.Accounts[0];var other=book.Accounts[1];
        SwitchFocus(a.Id);
        var x=TrendsX.Get("全球",CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine("X live count="+x.Rows.Count+" error="+x.Error);
        Tests.Ok(x.Rows.Count>=10&&x.Rows.First().Rank==1&&x.Rows.All(r=>Sources26.Platform(r)=="X"),"live X worldwide list with source ranks");
        var us=TrendsX.Get("美国",CancellationToken.None).GetAwaiter().GetResult();
        Tests.Ok(us.Rows.Count>=10&&us.Name!=x.Name,"X region switch available");
        var tips=Editorial.Skills(CancellationToken.None).GetAwaiter().GetResult();
        var live=aiHot.Get("items?mode=all&window=24h&limit=50",CancellationToken.None);while(!live.IsCompleted)PauseView(40);
        var direct=live.GetAwaiter().GetResult();
        var indexed=Editorial.Posts(x,true,CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine("skills="+tips.Rows.Count+" "+tips.Error+" X posts="+direct.Rows.Count(Editorial.IsX)+" "+direct.Error+" indexed="+indexed.Rows.Count);
        Radar.Merge(state,new[]{x,tips,direct,indexed});Go("radar");SetKind("X 帖子");Tests.Snap(this,"x-posts");
        var posts=NewsResults();
        Tests.Ok(posts.Any()&&posts.All(z=>Editorial.IsX(z.Item)&&!Editorial.Signal(z.Item)&&z.Item.Summary.Length>8),"X filter contains only individual posts with summaries");
        SetKind("热门 Skill");Tests.Snap(this,"skills");
        Tests.Ok(NewsResults().Any()&&NewsResults().All(z=>Editorial.IsSkill(z.Item)&&z.Item.Identity!=""&&z.Item.Summary!=""),"specific skill descriptions and uses");
        SetKind("最新");Tests.Ok(!NewsResults().Any(z=>Editorial.Signal(z.Item)),"no chart or search links");
        Tests.Ok(VideoFetch.CleanUrl("https://www.douyin.com/user/demo?modal_id=123456789")=="https://www.douyin.com/video/123456789","Douyin modal link");
        var peer=new Peer{Name="示例创作者",Url="https://www.youtube.com/channel/UCyxsaI97EoXaSlYe7uxTWvg",Dimensions="选题"};
        state.P(a.Id).Accepted.Add(peer);SyncWatches();
        var w=WatchList().Single();Tests.Ok(w.Rss.EndsWith("UCyxsaI97EoXaSlYe7uxTWvg")&&w.Enabled,"automatic feed for approved YouTube creator");
        Func<int,SourceItem> post=i=>new SourceItem{Title="创作者第 "+i+" 期",Author=peer.Name,AuthorUrl=peer.Url,Url="https://example.org/watch/"+i,Source="创作者公开内容",Summary="已接入的作品摘要",Date=DateTime.Today.AddDays(i-3).ToString("yyyy-MM-dd")};
        var batch=new Batch{Name=peer.Name,Rows=new List<SourceItem>{post(1),post(2)}};
        var data=new Dictionary<string,Batch>{{w.Rss,batch}};
        CheckWatches(data,new Batch[0]);Tests.Ok(w.Ready&&WatchUnread()==0&&w.Posts.Count==2,"baseline does not alert on history");
        batch.Rows.Insert(0,post(3));CheckWatches(data,new Batch[0]);CheckWatches(data,new Batch[0]);
        Tests.Ok(WatchUnread()==1&&w.Posts.Count==3,"one new item alerts once");
        SwitchFocus(other.Id);Tests.Ok(WatchList().Count==0,"other account has separate alerts");
        SwitchFocus(a.Id);ShowWatch();Tests.Snap(this,"peer-news");
        Tests.Ok(NewsResults().Count==3,"peer feed integrated into news view");
        ClickUI(FindUI<Button>(work,"仅看未读 1"));Tests.Ok(NewsResults().Count==1,"filter to new item");
        ClickUI(FindUI<Button>(work,"全部标为已读"));Tests.Ok(WatchUnread()==0,"mark read");
        w.Enabled=false;batch.Rows.Add(post(4));CheckWatches(data,new Batch[0]);
        Tests.Ok(w.Posts.Count==3,"paused monitor");
        w.Enabled=true;Persist();Tests.Ok(Studio.Read(store.Root).Library.Watches[0].Known.Count==3,"watch state persisted");
        Tests.Ok(VideoFetch.CleanUrl("分享 https://www.douyin.com/video/123456789 复制链接")=="https://www.douyin.com/video/123456789","pasted share text");
        Tests.Ok(VideoFetch.CleanUrl("file:///c:/test.mp4")==""&&VideoFetch.CleanUrl("http://127.0.0.1/movie.mp4")==""&&VideoFetch.CleanUrl("https://cdn.example.org/a?token=bad")=="","local paths and credential-bearing URLs rejected");
        Tests.Ok(VideoFetch.Describe("DRM").Contains("保护")&&VideoFetch.Describe("login required").Contains("登录"),"descriptive unsupported platform errors");
        int tries=0;
        var p=new Provider{Protocol="OpenAI Chat Completions",Model="deepseek-v4.1-flash",Endpoint="http://127.0.0.1:3065/v1",Limit=4096};state.Providers.Add(p);state.DefaultId=p.Id;
        Wire.Stub=(u,j)=>{
            tries++;
            if(!j.Contains("disabled"))throw new Exception("Expected task scoped quick mode");
            if(tries==1)return Studio.Json().DeserializeObject("{\"choices\":[{\"message\":{\"content\":\"\"},\"finish_reason\":\"length\"}]}");
            return Studio.Json().DeserializeObject("{\"choices\":[{\"message\":{\"content\":\"{\\\"why\\\":\\\"示例依据\\\",\\\"cause\\\":\\\"依据不足\\\",\\\"angle\\\":\\\"差异化\\\",\\\"topic\\\":\\\"测试选题\\\"}\"}}]}");
        };
        var study=Interpret(Evaluate(posts.First().Item,Preferences(a)),CancellationToken.None);while(!study.IsCompleted)PauseView(40);study.GetAwaiter().GetResult();Wire.Stub=null;
        Tests.Ok(tries==2&&lib.Studies.Count==1&&!p.FastLocal&&p.Limit==4096,"one concise retry on cutoff without provider changes");
        var path=Path.Combine(Path.GetDirectoryName(store.Root),"Rx test videos "+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(path);
        lib.DownloadPath=Path.Combine(path,"old-PC-missing");
        Tests.Ok(VideoFolder()!=lib.DownloadPath,"missing old computer directory falls back to default");
        lib.DownloadPath=path;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        string status="";int step=0;
        timer.Tick+=(r,e)=>{
            var s=OwnedWindows.OfType<Sheet>().FirstOrDefault();if(s==null)return;
            if(step++==0){
                Tests.Snap(s,"download-window");FindUI<Button>(s,"开始下载").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;
            }
            if(step>260||downloads.Any(j=>j.Done)){
                timer.Stop();status=downloads.Count==0?"missing":downloads.First().Status;Tests.Snap(s,"download-end");s.Close();
            }
        };
        timer.Start();
        DownloadWindow("https://developer.mozilla.org/shared-assets/videos/flower.mp4","花朵 · 公开视频测试");
        Console.WriteLine("download result "+status);
        Tests.Ok(lib.Videos.Count==1&&VideoFetch.IsVideo(lib.Videos.First().File,CancellationToken.None),"real MP4 download checked by FFprobe");
        Tests.Ok(Studio.Read(store.Root).Library.Videos.Count==1&&File.Exists(lib.Videos.Single().File),"record reload and local file");
        var video=new SourceItem{Title="花朵样片 · 详情下载",Source="MDN",Url="https://developer.mozilla.org/shared-assets/videos/flower.mp4",Summary="公开授权的视频文件，用于检查下载和本地播放。"};
        PauseView(3650);Detail(Evaluate(video,Preferences(a)),null);PauseView(200);Tests.Snap(this,"one-click");
        ClickUI(FindUI<Button>(reader,"一键下载"));
        Tests.Ok(DownloadCount()==1&&!OwnedWindows.OfType<Sheet>().Any(),"one click starts download inside details");
        QuickVideo(video.Url,video.Title);Tests.Ok(DownloadCount()==1,"prevent duplicate jobs");
        for(int n=0;n<800&&DownloadCount()>0;n++)PauseView(100);
        Tests.Ok(lib.Videos.Count==2&&lib.Videos.Select(v=>v.File).Distinct().Count()==2&&lib.Videos.All(v=>File.Exists(v.File)),"two independent playable downloads");
        Console.WriteLine("Verified clip "+lib.Videos.First().File);
    }
 }
}
