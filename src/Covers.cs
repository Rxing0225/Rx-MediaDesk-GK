using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;
namespace RxMedia {
 public static class Photos {
    static readonly SemaphoreSlim bandwidth=new SemaphoreSlim(5);
    static readonly HttpClient http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(9)};
    static readonly ConcurrentDictionary<string,DateTime> misses=new ConcurrentDictionary<string,DateTime>();
    static readonly object sync=new object();
    public static string Hash(string text){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
    }
    public static string Cache(string root,Discovery lib){
        Guid id;
        if(!Guid.TryParseExact(lib.CacheId,"N",out id))throw new IOException("缓存标识无效。");
        string dir=lib.Cache==""?root:lib.Cache;
        return Path.Combine(dir,"Rx-Covers-"+id.ToString("N").Substring(0,12));
    }
    public static string ArtFile(string root,string key){
        if(!Regex.IsMatch(key,@"^[a-f0-9]{64}$"))throw new IOException("封面标识无效。");
        return Path.Combine(root,"saved-art",key+".jpg");
    }
    public static bool Private(IPAddress ip){
        if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
        var v=ip.GetAddressBytes();
        if(v.Length==16)return (v[0]&224)!=32;
        return v[0]==0||v[0]==10||v[0]==127||v[0]>=224||v[0]==169&&v[1]==254||v[0]==192&&v[1]==168||v[0]==172&&v[1]>=16&&v[1]<=31||v[0]==100&&v[1]>=64&&v[1]<128||v[0]==198&&(v[1]==18||v[1]==19);
    }
    static async Task<byte[]> Fetch(string url,bool page,CancellationToken ct){
        for(int hop=0;hop<3;hop++){
            url=Studio.Public(url);if(url==""||!url.StartsWith("https://")||!new Uri(url).IsDefaultPort)return null;
            var u=new Uri(url);
            if((await Dns.GetHostAddressesAsync(u.DnsSafeHost).ConfigureAwait(false)).Any(Private))return null;
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct))
            using(var req=new HttpRequestMessage(HttpMethod.Get,u)){
                timeout.CancelAfter(9500);req.Headers.UserAgent.ParseAdd("RxMediaDesk/2.8");
                if(u.Host.EndsWith(".hdslb.com"))req.Headers.Referrer=new Uri("https://www.bilibili.com/");
                using(var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
                    if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){url=new Uri(u,res.Headers.Location).AbsoluteUri;continue;}
                    if(!res.IsSuccessStatusCode)return null;
                    string kind=res.Content.Headers.ContentType==null?"":res.Content.Headers.ContentType.MediaType;
                    if(page?!kind.Contains("html"):(!kind.StartsWith("image/")&&kind!="application/octet-stream"))return null;
                    int max=page?230000:6000000;
                    if(!page&&res.Content.Headers.ContentLength>max)return null;
                    using(var stream=await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(var mem=new MemoryStream())
                    using(timeout.Token.Register(()=>stream.Dispose())){
                        var buf=new byte[16384];int n;
                        while((n=await stream.ReadAsync(buf,0,buf.Length,timeout.Token).ConfigureAwait(false))>0){
                            mem.Write(buf,0,n);if(mem.Length>max){if(page)break;return null;}
                        }
                        return mem.ToArray();
                    }
                }
            }
        }
        return null;
    }
    public static BitmapSource Decode(byte[] bytes){
        if(bytes==null||bytes.Length==0||bytes.Length>15000000)throw new IOException("图片不可用。");
        using(var stream=new MemoryStream(bytes)){
            var meta=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            int w=meta.PixelWidth,h=meta.PixelHeight;
            if(w<48||h<38||(long)w*h>48000000)throw new IOException("图片过小或过大。");
            stream.Position=0;
            var photo=new BitmapImage();photo.BeginInit();photo.StreamSource=stream;photo.CacheOption=BitmapCacheOption.OnLoad;
            if(w>=h)photo.DecodePixelWidth=Math.Min(w,720);else photo.DecodePixelHeight=Math.Min(h,820);
            photo.EndInit();photo.Freeze();return photo;
        }
    }
    static void SaveImage(string path,BitmapSource bmp){
        lock(sync){
            if(File.Exists(path))return;
            var dir=Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("请使用本地真实文件夹。");
            var enc=new JpegBitmapEncoder{QualityLevel=85};enc.Frames.Add(BitmapFrame.Create(bmp));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))enc.Save(stream);
            File.Move(tmp,path);
        }
    }
    public static string Local(string root,string path,CancellationToken ct){
        bool video=Studio.Has(Path.GetExtension(path),@"^\.(mp4|mov|mkv|webm|avi)$");
        if(!video&&new FileInfo(path).Length>15000000)throw new IOException("图片请选用 15 MB 以内的文件。");
        var bytes=video?Convert.FromBase64String(Materials.Frames(path,1,ct)[0]):File.ReadAllBytes(path);
        string key=Hash(Convert.ToBase64String(bytes));SaveImage(ArtFile(root,key),Decode(bytes));return key;
    }
    static string PhotoId(SourceItem i){return Hash(Sources26.Id(i));}
    public static async Task<BitmapSource> Load(string root,Discovery lib,SourceItem item,string local,bool pin,CancellationToken token){
        if(item==null&&local=="")return null;
        string key=local!=""?local:PhotoId(item);
        string keep=ArtFile(root,key);var dir=Cache(root,lib);string file=Path.Combine(dir,key+".jpg");
        if(File.Exists(keep))return Decode(File.ReadAllBytes(keep));
        if(local!="")return null;
        DateTime miss;
        if(misses.TryGetValue(file,out miss)&&miss>DateTime.UtcNow)return null;
        await bandwidth.WaitAsync(token).ConfigureAwait(false);
        try{
            if(File.Exists(file)){
                var cached=Decode(File.ReadAllBytes(file));
                if(pin)SaveImage(keep,cached);
                try{File.SetLastWriteTimeUtc(file,DateTime.UtcNow);}catch{}
                return cached;
            }
            string origin=Sources26.Original(item);
            string preview=item.Preview!=""?item.Preview:Sources26.Preview(origin);
            string[] links={item.Cover,item.Picture,"",preview};
            for(int n=0;n<links.Length;n++){
                token.ThrowIfCancellationRequested();
                try{
                    string url=links[n];
                    if(n==2){
                        if(origin==""||item.Channel=="skill"||item.Channel=="x-index"||item.Channel=="dy-chart"||item.Channel=="x-chart"||item.Channel=="bd-chart"||preview!="")continue;
                        var html=await Fetch(origin,true,token).ConfigureAwait(false);if(html==null)continue;
                        url=Sources26.Art(origin,Encoding.UTF8.GetString(html));
                    }
                    if(url=="")continue;
                    var bytes=await Fetch(url,false,token).ConfigureAwait(false);if(bytes==null)continue;
                    var bmp=Decode(bytes);
                    try{
                        if(pin)SaveImage(keep,bmp);
                        else{
                            if(lib.Cache!="")Location.Local(lib.Cache);
                            SaveImage(file,bmp);
                            Trim(dir,lib.Limit,lib.Days,false);
                        }
                    }catch{}
                    return bmp;
                }catch{token.ThrowIfCancellationRequested();}
            }
            if(misses.Count>1400)misses.Clear();
            misses[file]=DateTime.UtcNow.AddMinutes(15);return null;
        }finally{bandwidth.Release();}
    }
    static FileInfo[] Files(string dir){
        if(!Directory.Exists(dir))return new FileInfo[0];
        if(!Regex.IsMatch(Path.GetFileName(dir),@"^Rx-Covers-[a-f0-9]{12}$"))throw new IOException("无效的缓存目录。");
        Location.Local(dir);
        return new DirectoryInfo(dir).GetFiles("*.jpg").Where(x=>Regex.IsMatch(x.Name,@"^[a-f0-9]{64}\.jpg$")&&(x.Attributes&FileAttributes.ReparsePoint)==0).ToArray();
    }
    public static long Bytes(string dir){return Files(dir).Sum(f=>f.Length);}
    public static int Trim(string dir,int mb,int days,bool clear){
        lock(sync){
            int n=0;long used=0;
            foreach(var f in Files(dir).OrderByDescending(x=>x.LastWriteTimeUtc)){
                if(clear||f.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-days)||used+f.Length>(long)mb*1048576){
                    try{f.Delete();n++;}catch(IOException){}
                }else used+=f.Length;
            }
            return n;
        }
    }
 }
 public partial class Desk {
    async void ArchivePhoto(SourceItem item){
        try{await Task.Run(()=>Photos.Load(store.Root,lib,item,"",true,life.Token));}catch{}
    }
    void PictureSettings(Window parent){
        var s=new Sheet(parent,"图片缓存","只缓存浏览过的缩略图。收藏与已保存选题的封面单独保留在工作台资料目录。",590);
        var dir=Photos.Cache(store.Root,lib);
        var size=Add(s.Body,Para("统计中…"));
        Action measure=async ()=>{
            try{long n=await Task.Run(()=>Photos.Bytes(dir));size.Text="当前缓存  "+(n/1048576.0).ToString("0.0")+" MB\n"+dir;}
            catch{size.Text="暂时无法访问缓存，请更换文件夹。";}
        };measure();
        s.Label("容量上限（MB，16 至 8192）");var limit=A11y(Field(s.Body,lib.Limit.ToString()),"缓存容量上限");
        s.Label("保留天数（按最后浏览，1 至 365）");var days=A11y(Field(s.Body,lib.Days.ToString()),"缓存保留天数");
        s.Label("单独指定本地文件夹，留空跟随工作台");var path=A11y(Field(s.Body,lib.Cache,38,165),"缓存目录");
        var row=Add(s.Body,new WrapPanel());
        Add(row,Small("选择文件夹",()=>{using(var f=new Forms.FolderBrowserDialog())if(f.ShowDialog()==Forms.DialogResult.OK)path.Text=f.SelectedPath;}));
        Add(row,Small("恢复默认",()=>path.Clear()));
        s.Info("更改位置","新图片会进入所选目录下的专用子文件夹。旧缓存保留，切换前可先清理。不会改动原始视频与照片。");
        Add(s.Buttons,Small("清理缓存",async ()=>{
            if(MessageBox.Show(s,"仅清理这个位置的临时封面。收藏、选题和本地素材不受影响。\n"+dir,"清理图片缓存",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            try{int count=await Task.Run(()=>Photos.Trim(dir,0,0,true));s.Success("已清理 "+count+" 张缓存图片。");measure();}catch(Exception ex){s.Fail(ex.Message);}
        })).HorizontalAlignment=HorizontalAlignment.Left;
        s.ActionBar("保存",()=>{
            int mb,day;
            if(!int.TryParse(limit.Text,out mb)||mb<16||mb>8192||!int.TryParse(days.Text,out day)||day<1||day>365){s.Fail("请核对容量和天数范围。");return;}
            string old=lib.Cache;int n=lib.Limit,d=lib.Days;
            try{
                var chosen=path.Text.Trim().Trim('"');if(chosen!="")Location.Local(chosen);
                lib.Cache=chosen;lib.Days=day;lib.Limit=mb;
                string dest=Photos.Cache(store.Root,lib);Directory.CreateDirectory(dest);Location.Local(dest);
                if(!Persist())throw new IOException("未能保存缓存设置。");
                Task.Run(()=>{try{Photos.Trim(dest,mb,day,false);}catch{}});s.Close();
            }catch(Exception ex){lib.Cache=old;lib.Limit=n;lib.Days=d;s.Fail(ex.Message);}
        });s.ShowDialog();
    }
 }
}
