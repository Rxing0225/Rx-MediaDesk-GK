using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Security.Cryptography;

namespace RxMedia {
    public sealed class Site {
        public readonly string Key, Name, Url, Ink, Tint;
        public Site(string k,string n,string u,string ink,string tint) {
            Key=k;Name=n;Url=u;Ink=ink;Tint=tint;
        }
        public static readonly Site[] All = {
            new Site("red","小红书","https://www.xiaohongshu.com/","#CC2946","#FFEAF0"),
            new Site("dy","抖音","https://www.douyin.com/","#2E3851","#EBEFF6"),
            new Site("bili","哔哩哔哩","https://www.bilibili.com/","#0079AF","#E3F6FF"),
            new Site("mp","微信公众号","https://mp.weixin.qq.com/","#008659","#E0F8EF"),
            new Site("channel","微信视频号","https://channels.weixin.qq.com/","#AB5C0C","#FFF0DC"),
            new Site("ks","快手","https://www.kuaishou.com/","#CC4C0C","#FFEEE3"),
            new Site("yt","YouTube","https://www.youtube.com/","#CB2929","#FFEDED"),
            new Site("tt","TikTok","https://www.tiktok.com/","#027675","#DDF7F6"),
            new Site("ig","Instagram","https://www.instagram.com/","#A43D9E","#F9E9FA"),
            new Site("x","X","https://x.com/","#212329","#E6E8ED")
        };
        public static Site Get(string key) { return All.First(x=>x.Key==key); }
        public override string ToString() {return Name;}
    }
    public sealed class Entry {
        public string Id {get;set;}
        public string Name {get;set;}
        public string Group {get;set;}
        public string Browser {get;set;}
        public List<string> Sites {get;set;}
        public bool Archived {get;set;}
        public bool Matches(string text,string site,string browser) {
            var words=Name+" "+Group+" "+Browser+" "+string.Join(" ",Sites.Select(k=>Site.Get(k).Name));
            return (site==null||Sites.Contains(site)) && (browser==null||Browser==browser) &&
                text.Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)
                    .All(w=>words.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0);
        }
        public override string ToString(){return Name;}
    }
    public sealed class Note {
        public string Owner {get;set;}
        public string SiteKey {get;set;}
        public string Day {get;set;}
        public long? Fans {get;set;}
        public int? Posts {get;set;}
        public string Memo {get;set;}
    }
    public sealed class Book {
        public int Version {get;set;}
        public List<Entry> Accounts {get;set;}
        public List<Note> Notes {get;set;}
        public Book(){Version=1; Accounts=new List<Entry>(); Notes=new List<Note>();}
        public void Check(){
            if(Version!=1||Accounts==null||Notes==null) throw new InvalidDataException("不支持的资料版本。");
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var a in Accounts){
                Guid id;
                if(!Guid.TryParseExact(a.Id,"N",out id)||!ids.Add(a.Id)||string.IsNullOrWhiteSpace(a.Name) ||
                   !names.Add(a.Name)||a.Group==null||!(a.Browser=="Chrome"||a.Browser=="Edge")||
                   a.Sites==null||a.Sites.Count<1||a.Sites.Distinct().Count()!=a.Sites.Count||
                   a.Sites.Any(k=>!Site.All.Any(s=>s.Key==k))) throw new InvalidDataException("账号资料无效或重名。");
            }
            var seen=new HashSet<string>();
            foreach(var n in Notes){
                DateTime day;
                if(!ids.Contains(n.Owner)||!Site.All.Any(s=>s.Key==n.SiteKey)||n.Fans<0||n.Posts<0||n.Memo==null||
                   !DateTime.TryParseExact(n.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day)||
                   !seen.Add(n.Owner+"/"+n.SiteKey+"/"+n.Day)) throw new InvalidDataException("运营记录无效或同一天重复。");
            }
        }
    }
    public sealed class Store {
        public readonly string Root, FilePath;
        public static bool Portable { get {return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"portable.ini"));} }
        public static string Home {get{return Location.Resolve(DefaultHome);}}
        public static string DefaultHome {get{return Portable?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RxMediaData"):
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RxMediaDesk","Data");}}
        public string Identity {get {using(var hash=SHA256.Create())
            return "Local\\RxMedia_"+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Root.ToUpperInvariant()))).Replace("-","").Substring(0,28);}}
        public Store(string path){
            Root=Path.GetFullPath(path);
            FilePath=Path.Combine(Root,"accounts.json");
        }
        static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64*1024*1024};}
        public Book Read(){
            if(!File.Exists(FilePath)){
                if(File.Exists(FilePath+".bak")||File.Exists(FilePath+".new")||Directory.Exists(Path.Combine(Root,"RxMediaProfiles")))
                    throw new InvalidDataException("缺少账号清单，请先核对原目录及 .bak 备份。");
                return new Book();
            }
            var b=Json().Deserialize<Book>(File.ReadAllText(FilePath,Encoding.UTF8));
            if(b==null)throw new InvalidDataException("资料为空。");
            b.Check(); return b;
        }
        public Book Save(Book before,Action<Book> change){
            var js=Json(); var after=js.Deserialize<Book>(js.Serialize(before));
            change(after); after.Check();
            Directory.CreateDirectory(Root);
            string tmp=FilePath+".new";
            string payload=js.Serialize(after);
            js.Deserialize<Book>(payload).Check();
            using(var f=File.Open(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
                var bytes=Encoding.UTF8.GetBytes(payload); f.Write(bytes,0,bytes.Length);f.Flush(true);
            }
            if(File.Exists(FilePath)) File.Replace(tmp,FilePath,FilePath+".bak");
            else File.Move(tmp,FilePath);
            return after;
        }
    }
}
