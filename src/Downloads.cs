using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using Forms=System.Windows.Forms;
namespace RxMedia {
 public class VideoRecord {
    public string Title="",Url="",File="",When="",Quality="",Platform="";
    public long Bytes;
 }
 public class FetchJob {
    public string Title,Url,Folder,Quality,Status="等待下载";
    public bool Done;
    public CancellationTokenSource Cancel=new CancellationTokenSource();
 }
 public static class VideoFetch {
    public static string Find(string tool){return RuntimeTools.PathOf(tool);}
    public static bool IsPost(string url){
        if(Sources26.Work(url))return true;
        return Studio.Has(Studio.Public(url),@"(?i)\.(mp4|webm|mov|m4v|mkv)(\?|$)|^https?://(?:www\.)?(?:vimeo\.com/\d+|weibo\.com/[\w]+/[\w]+|channels\.weixin\.qq\.com/|v\.douyin\.com/|b23\.tv/|xhslink\.com/|v\.kuaishou\.com/)");
    }
    public static string CleanUrl(string input){
        var candidates=Regex.Matches(input??"",@"https?://[^\s<>""'，。；【】]+",RegexOptions.IgnoreCase);
        if(candidates.Count!=1)return "";
        string url=Studio.Public(candidates[0].Value.TrimEnd(')',']','。','！','）','，',',','.'));
        if(url==""||url.Length>2048||!new Uri(url).IsDefaultPort||Studio.Has(url,@"(?i)[?&](?:sig|auth_key|sign|password|xsec_token|sessionid|access_token|cookie|key|credential|security_token)="))return "";
        var modal=Regex.Match(url,@"[?&]modal_id=(\d{8,24})(?:&|$)");
        if(modal.Success&&Materials.Douyin(url))url="https://www.douyin.com/video/"+modal.Groups[1].Value;
        return url;
    }
    static string Q(string value){
        if(value.Contains("\"")||value.Contains("\n")||value.Contains("\r"))throw new IOException("请检查路径和网址。");
        return "\""+value+"\"";
    }
    static int Run(string exe,string args,string cwd,CancellationToken ct,Action<string> receive,int seconds){
        if(exe=="")throw new IOException("缺少所需工具，请检查 yt-dlp、FFmpeg 和 FFprobe。");
        var start=new ProcessStartInfo(exe,args){WorkingDirectory=cwd,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        using(var p=new Process{StartInfo=start})
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
            DataReceivedEventHandler accept=(s,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))receive(Studio.Cut(e.Data,1700));};
            p.OutputDataReceived+=accept;p.ErrorDataReceived+=accept;ct.ThrowIfCancellationRequested();
            if(!p.Start())throw new IOException("工具未能启动。");
            using(timeout.Token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}})){
                p.BeginOutputReadLine();p.BeginErrorReadLine();p.WaitForExit();
            }
            ct.ThrowIfCancellationRequested();if(timeout.IsCancellationRequested)throw new IOException("处理超时，可换较低清晰度后重试。");
            return p.ExitCode;
        }
    }
    public static string Describe(string err){
        if(Studio.Has(err,"No module named|No module|ModuleNotFound"))return "下载组件未能运行，请使用完整的工作台发布包。";
        if(Studio.Has(err,"DRM|encrypted|protected"))return "视频受保护，无法保存。请使用原平台授权的下载方式。";
        if(Studio.Has(err,"cookie|sign in|login|log in|403|401|private|captcha|verification|confirm your age|members-only"))return "平台需要登录、验证或授权。请在原平台使用官方保存功能。";
        if(Studio.Has(err,"unsupported|not supported|no video|unable to extract|no media"))return "没有找到可公开下载的视频。请提供单条作品或已授权的视频直链。";
        if(Studio.Has(err,"timed out|resolve|network|connection|SSL|429"))return "网络或来源暂不可用，请稍后再试。";
        if(Studio.Has(err,"disk|no space|permission|denied"))return "检查保存目录权限和可用空间。";
        if(Studio.Has(err,"format is not available"))return "没有对应画质，请换原始画质或其他单条作品。";
        return "未取得完整视频。请核对单条作品地址或在原平台查看。";
    }
    public static bool IsVideo(string file,CancellationToken ct){
        if(!File.Exists(file)||new FileInfo(file).Length<128)return false;
        bool valid=false;
        int code=Run(Find("ffprobe"),"-v error -protocol_whitelist file -select_streams V:0 -show_entries stream=codec_type,width,height -of csv=p=0 "+Q(file),Path.GetDirectoryName(file),ct,line=>{if(Regex.IsMatch(line,@"^video,[1-9]\d*,[1-9]\d*"))valid=true;},30);
        return code==0&&valid;
    }
    static void Validate(string url){
#if TEST
        if(url.StartsWith("http://127.0.0.1:"))return;
#endif
        if(CleanUrl(url)!=url)throw new IOException("仅支持公开作品链接，带登录参数的地址无法使用。");
        if(Radar.IsCreator(url)||Studio.Has(new Uri(url).AbsolutePath,@"^/(search|results|playlist|feed|explore/?$|hot|home)(/|$)"))throw new IOException("请粘贴单条作品地址，不能直接下载作者首页、搜索结果或合集。");
        var u=new Uri(url);if(Dns.GetHostAddresses(u.DnsSafeHost).Any(Photos.Private))throw new IOException("下载仅限公开网络地址。");
    }
    static string FindMedia(string address,CancellationToken ct){
        using(var cli=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=2500000}){
            using(var r=cli.GetAsync(address,ct).GetAwaiter().GetResult()){
                if(!r.IsSuccessStatusCode)return "";
                var html=Encoding.UTF8.GetString(r.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult());
                foreach(Match tag in Regex.Matches(html,@"(?i)<(?:meta|video|source)\b[^>]{1,3500}>")){
                    if(tag.Value.StartsWith("<meta",StringComparison.OrdinalIgnoreCase)&&!Studio.Has(tag.Value,@"og:video(?::url|:secure_url)?[""']|twitter:player:stream"))continue;
                    var path=Regex.Match(tag.Value,@"(?:content|src)\s*=\s*[""']([^""']+)[""']",RegexOptions.IgnoreCase);
                    Uri link;if(!path.Success||!Uri.TryCreate(new Uri(address),WebUtility.HtmlDecode(path.Groups[1].Value),out link))continue;
                    if(CleanUrl(link.AbsoluteUri)!=""&&Studio.Has(link.AbsolutePath,@"\.(mp4|webm|mov|m4v)$"))return link.AbsoluteUri;
                }
            }
        }
        return "";
    }
    public static VideoRecord Fetch(FetchJob job,IProgress<string> progress,CancellationToken ct){
        string url=job.Url;Validate(url);Location.Local(job.Folder);
        progress.Report("正在校验内置下载引擎…");
        var tool=Find("yt-dlp");
        string prefix="--no-remote-components --no-js-runtimes --js-runtimes "+Q("deno:"+Find("deno"))+" ";
        string id=Guid.NewGuid().ToString("N").Substring(0,12);
        var title=Regex.Replace(job.Title??"",@"[\\/:*?""<>|\x00-\x1f%]"," ").Trim(' ','.');
        string stem="Rx-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Studio.Cut(title,38)+"-"+id;
        string expected=Path.Combine(job.Folder,stem);
        if(expected.Length>211)throw new IOException("路径太长，请改用更短的保存目录。");
        string err="";string answer="";int last=-1;
        string limit=job.Quality=="720p"?"[height<=720]":job.Quality=="1080p"?"[height<=1080]":"";
        string format="bv*"+limit+"+ba/b"+limit+(limit==""?"/best":"");
        for(int pass=0;pass<2;pass++){
            ct.ThrowIfCancellationRequested();
            progress.Report(pass==0?"解析公开作品…":"检查页面公开的视频直链…");
            if(pass==1){
                if(Studio.Has(err,"DRM|encrypted|protected|cookie|login|sign in|403|401|private|captcha|members-only|No module"))break;
                string direct="";try{direct=FindMedia(job.Url,ct);}catch{ct.ThrowIfCancellationRequested();}
                if(direct==""||direct==url)break;url=direct;Validate(url);
            }
            string args=prefix+"--ignore-config --no-plugin-dirs --no-cookies --no-cookies-from-browser --no-playlist --playlist-items 1 --no-simulate --no-overwrites --no-write-info-json --no-write-thumbnail --no-write-subs --no-cache-dir --no-color --encoding utf-8 --socket-timeout 15 --retries 2 --fragment-retries 2 --abort-on-unavailable-fragments --newline --progress --progress-delta 0.5 --progress-template "+Q("download:RX_PROGRESS:%(progress._percent_str)s")+" --print "+Q("after_move:RX_FILE:%(filepath)s")+" -f "+Q(format)+" --merge-output-format mp4 --ffmpeg-location "+Q(Find("ffmpeg"))+" -o "+Q(stem+".%(ext)s")+" -- "+Q(url);
            var code=Run(tool,args,job.Folder,ct,line=>{
                if(line.StartsWith("RX_FILE:"))answer=line.Substring(8).Trim();
                if(line.StartsWith("RX_PROGRESS:")){
                    int v;var number=Regex.Match(line,@"\d+");
                    if(int.TryParse(number.Value,out v)&&v!=last&&v<=100){last=v;progress.Report("下载中  "+v+"%");}
                }else if(Studio.Has(line,"error|unsupported|No module"))err=line;
            },3600);
            if(code==0&&answer!="")break;
            answer="";
        }
        if(answer=="")throw new IOException(Describe(err));
        string file=Path.GetFullPath(Path.Combine(job.Folder,answer));
        if(!file.StartsWith(expected+".",StringComparison.OrdinalIgnoreCase)||!Location.Same(job.Folder,Path.GetDirectoryName(file))||!Regex.IsMatch(Path.GetExtension(file),@"^\.(mp4|mkv|mov|webm|m4v|flv|avi|ts)$",RegexOptions.IgnoreCase))throw new IOException("工具返回的文件路径或格式不符合预期。");
        progress.Report("校验视频轨道…");
        if(!IsVideo(file,ct))throw new IOException("没有检测到可播放的视频轨道，未记为成功。");
        return new VideoRecord{Title=job.Title,File=file,When=Studio.Stamp(),Quality=job.Quality,Platform=Sources26.Platform(new SourceItem{Url=job.Url}),Bytes=new FileInfo(file).Length};
    }
 }
 public partial class Desk {
    readonly List<FetchJob> downloads=new List<FetchJob>();
    readonly SemaphoreSlim videoGate=new SemaphoreSlim(2);
    Action paintDownloads;
    int DownloadCount(){return downloads.Count(j=>!j.Done);}
    string VideoFolder(){
        if(lib.DownloadPath!=""&&!lib.DownloadPath.StartsWith(@"\\")&&Directory.Exists(lib.DownloadPath))return lib.DownloadPath;
        string videos=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if(videos=="")videos=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Path.Combine(videos,"Rx-视频下载");
    }
    void FolderView(string dir){
        try{Location.Local(dir);Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}
        catch{Toast("保存目录暂时不可用。");}
    }
    async void StartVideo(FetchJob task){
        downloads.Insert(0,task);Draw();if(paintDownloads!=null)paintDownloads();
        var p=new Progress<string>(value=>{if(task.Done)return;task.Status=value;if(paintDownloads!=null)paintDownloads();});
        bool acquired=false;
        try{
            await videoGate.WaitAsync(task.Cancel.Token);acquired=true;
            var result=await Task.Run(()=>VideoFetch.Fetch(task,p,task.Cancel.Token));
            task.Status="已完成";lib.Videos.Insert(0,result);lib.Videos=lib.Videos.Take(180).ToList();
            bool saved=Persist();Toast(saved?"下载完成，已验证视频轨道。":"视频已保存，下载记录写入失败。");
        }catch(OperationCanceledException){task.Status="已取消，未完成的分段可能留在保存目录。";}
        catch(Exception e){task.Status="未完成 · "+Studio.Cut(Studio.Clean(e.GetBaseException().Message),125);Toast("下载未完成，请在「视频下载」中查看原因。");}
        finally{
            if(acquired)videoGate.Release();
            task.Done=true;task.Cancel.Dispose();Draw();if(paintDownloads!=null)paintDownloads();
        }
    }
    void CheckVideoFolder(string root){
        if(root==VideoFolder()&&!Directory.Exists(root)){
            Location.Local(Path.GetDirectoryName(root));Directory.CreateDirectory(root);
        }
        Location.Local(root);
        if((Path.GetFullPath(root).TrimEnd('\\')+"\\").StartsWith(store.Root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("请将视频保存在账号数据目录之外。");
    }
    void QuickVideo(string address,string title){
        try{
            var url=VideoFetch.CleanUrl(address);
            if(url==""){Toast("作品地址无效，请在「视频下载」中粘贴公开作品链接。");return;}
            if(downloads.Any(j=>!j.Done&&j.Url==url)){Toast("已在下载中，可在「视频下载」查看进度。");return;}
            var dir=VideoFolder();CheckVideoFolder(dir);
            StartVideo(new FetchJob{Url=url,Title=title,Folder=dir,Quality="原始画质"});
            Toast("已加入下载队列。左侧「视频下载」可查看进度和保存位置。");
        }catch(Exception e){Toast("请在「视频下载」检查保存位置。"+Studio.Cut(e.Message,66));}
    }
    void DownloadWindow(string address="",string name=""){
        var s=new Sheet(this,"视频下载","粘贴一条有权保存的公开视频链接或分享文本。内置下载引擎，不读取浏览器密码和 Cookie。",660);
        var support=Stack();More(s.Body,"内置视频引擎 · 支持范围",support);
        Add(support,Para("下载引擎随程序提供，首次使用会在本机解压并校验，无需安装 Python。抖音、小红书、B 站、YouTube、TikTok、Instagram、X 和微博使用平台解析器。快手、微信公众号和视频号使用公开网页视频或直链。",13));
        s.Label("作品链接");var inputUrl=A11y(Field(s.Body,address,61,3200),"视频链接");
        Add(s.Body,M(Para("支持多平台公开作品与视频直链。登录限制、加密内容或平台不提供公开视频时，使用原平台的保存功能。",12),0,5));
        var top=Add(s.Body,M(GridOf("*,125"),0,13));
        var folder=A11y(Field(top,VideoFolder(),38,170),"视频保存位置");
        if(lib.DownloadPath!=""&&folder.Text!=lib.DownloadPath)Add(s.Body,Para("上次目录在这台电脑不可用，暂用本机视频目录。可点「更改目录」重新指定。",12,"#955E16"));
        var quality=A11y(Add(top,M(Pick(new[]{"原始画质","1080p","720p"}),8),1),"下载画质");
        var actions=Add(s.Body,M(new WrapPanel(),0,5));
        Add(actions,Small("更改目录",()=>{
            using(var f=new Forms.FolderBrowserDialog{Description="选择视频保存目录",ShowNewFolderButton=true})if(f.ShowDialog()==Forms.DialogResult.OK){
                try{CheckVideoFolder(f.SelectedPath);string old=lib.DownloadPath;lib.DownloadPath=f.SelectedPath;if(!Persist()){lib.DownloadPath=old;s.Fail("路径未保存。");return;}folder.Text=f.SelectedPath;}
                catch(Exception e){s.Fail(e.Message);}
            }
        }));
        Add(actions,Small("打开文件夹",()=>{try{if(folder.Text==VideoFolder()&&!Directory.Exists(folder.Text))Directory.CreateDirectory(folder.Text);Location.Local(folder.Text);FolderView(folder.Text);}catch(Exception ex){s.Fail(ex.Message);}}));
        Add(actions,Small("原平台",()=>{string url=VideoFetch.CleanUrl(inputUrl.Text);if(url!="")OpenLink(url);else s.Fail("请先填入公开作品链接。");}));
        s.Label("下载任务与本机记录");var panel=Add(s.Body,Stack());var history=Add(s.Body,Stack());
        int count=-1;string latest="";
        Action redraw=()=>{
            panel.Children.Clear();
            foreach(var j in downloads.Where(x=>!x.Done||x.Status!="已完成").Take(18)){
                var row=GridOf("*,Auto");var text=Add(row,Stack());Add(text,Txt(j.Title,14,Ink,true));Add(text,M(Para(j.Status,12,j.Done?"#A65418":Blue),0,4));
                if(!j.Done)Add(row,Small("取消下载",()=>{if(!j.Done)j.Cancel.Cancel();}),1);
                else Add(row,Small("重新填入",()=>{inputUrl.Text=j.Url;s.Aim(inputUrl);}),1);
                Card(panel,M(row,12,8,10,8));
            }
            if(downloads.Count>0&&downloads.All(j=>j.Done)){
                if(downloads[0].Status=="已完成")s.Success("下载完成，已验证视频轨道。");
                else s.Fail(downloads[0].Status);
            }
            if(count==lib.Videos.Count&&count>0&&latest==lib.Videos[0].File)return;count=lib.Videos.Count;latest=count>0?lib.Videos[0].File:"";
            history.Children.Clear();
            foreach(var r in lib.Videos.Take(24)){
                var row=GridOf("*,Auto,Auto");var text=Add(row,Stack());Add(text,Txt(r.Title,14,Ink,true)).ToolTip=r.File;
                Add(text,M(Txt(r.Platform+"  ·  "+r.When+"  ·  "+(r.Bytes/1048576.0).ToString("0.0")+" MB",12,Sub),0,4));
                Add(row,Small("播放",()=>{
                    try{
                        Location.Local(Path.GetDirectoryName(r.File));
                        if(!File.Exists(r.File)||!Regex.IsMatch(Path.GetFileName(r.File),@"^Rx-.+\.(mp4|mkv|mov|webm|m4v|flv|avi|ts)$",RegexOptions.IgnoreCase))throw new IOException();
                        Process.Start(new ProcessStartInfo(r.File){UseShellExecute=true});
                    }catch{s.Fail("视频不存在或没有可用播放器。");}
                }),1);
                Add(row,Small("打开目录",()=>FolderView(Path.GetDirectoryName(r.File))),2);
                Card(history,M(row,12,8,10,8));
            }
            if(count==0&&downloads.Count==0)Add(history,Para("还没有任务。也可以从作品详情一键下载，默认保存到上面的文件夹。"));
        };
        paintDownloads=redraw;redraw();s.Closed+=(x,y)=>paintDownloads=null;
        Add(s.Buttons,Small("收起",()=>s.Close())).HorizontalAlignment=HorizontalAlignment.Left;
        Add(s.Buttons,Primary("开始下载",()=>{
            try{
                var url=VideoFetch.CleanUrl(inputUrl.Text);
                if(url==""){s.Fail("只填一条公开作品地址，去掉登录参数后再试。");s.Aim(inputUrl);return;}
                if(downloads.Any(x=>x.Url==url&&!x.Done)){s.Fail("该链接已经在队列中。");return;}
                var root=folder.Text.Trim().Trim('"');
                CheckVideoFolder(root);
                var old=lib.DownloadPath;lib.DownloadPath=root;
                if(!Persist()){lib.DownloadPath=old;s.Fail("保存位置未能写入。");return;}
                string title=url==address&&name!=""?name:Sources26.Platform(new SourceItem{Url=url})+" · "+DateTime.Now.ToString("HH-mm-ss");
                StartVideo(new FetchJob{Url=url,Folder=root,Quality=(string)quality.SelectedItem,Title=title});
                s.Success("已加入队列。收起窗口后继续下载。");inputUrl.Clear();
            }catch(Exception ex){s.Fail(ex.Message);}
        }),2);
        s.ShowDialog();
    }
 }
}
