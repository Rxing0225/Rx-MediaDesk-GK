using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using UA=System.Windows.Automation;
namespace RxMedia {
 public static class Sources26 {
    static HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=3400000};
    public static string Id(SourceItem i){return i.Url==""?"manual-"+i.Title:i.Channel.Contains("resets")?i.Url+i.ExternalId:i.Url;}
    public static string Original(SourceItem i){return Studio.Public(i.Original)!=""?i.Original:Studio.Public(i.Url);}
    public static string Platform(SourceItem item){
        if(item.Channel=="skill")return "GitHub Skill";if(item.Channel=="x-index")return "X";
        Uri u;if(!Uri.TryCreate(Original(item),UriKind.Absolute,out u))return item.Source==""?"自主创作":item.Source;
        string h=u.Host.ToLowerInvariant();
        string[] sites={"douyin.com|iesdouyin.com","xiaohongshu.com|xhslink.com","bilibili.com|b23.tv","youtube.com|youtu.be","mp.weixin.qq.com","channels.weixin.qq.com","instagram.com","tiktok.com","kuaishou.com","weibo.com|weibo.cn","baidu.com","zhihu.com","reddit.com","x.com|twitter.com","aihot.news","36kr.com","ithome.com","news.ycombinator.com","v2ex.com","openai.com","huggingface.co","github.com"};
        string[] names={"抖音","小红书","哔哩哔哩","YouTube","微信公众号","微信视频号","Instagram","TikTok","快手","微博","百度","知乎","Reddit","X","AIHOT","36氪","IT之家","Hacker News","V2EX","OpenAI","Hugging Face","GitHub"};
        for(int k=0;k<sites.Length;k++)if(sites[k].Split('|').Any(s=>h==s||h.EndsWith("."+s)))return names[k];
        return h.StartsWith("www.")?h.Substring(4):h;
    }
    public static long Metric(string value){long v;return long.TryParse(value,out v)&&v>=0?v:-1;}
    public static string ImageUrl(string source,string value){
        Uri url,origin;
        if(string.IsNullOrWhiteSpace(value)||!Uri.TryCreate(source,UriKind.Absolute,out origin)||!Uri.TryCreate(origin,WebUtility.HtmlDecode(value.Trim()),out url))return "";
        string clean=Studio.Public(url.AbsoluteUri);
        if(clean==""||clean.Length>1800||!url.IsDefaultPort)return "";
        if(clean.StartsWith("http://"))clean="https://"+clean.Substring(7);
        return clean;
    }
    static string Attr(string tag,string key){
        var m=Regex.Match(tag,@"(?i)(?:^|\s)"+key+@"\s*=\s*[""']([^""']+)[""']");
        return m.Success?m.Groups[1].Value:"";
    }
    public static string Art(string url,string html){
        foreach(Match m in Regex.Matches(html??"", @"(?i)<meta\s[^>]{1,2200}>")){
            if(Studio.Has(Attr(m.Value,"property")+Attr(m.Value,"name"),@"^(og:image(:url)?|twitter:image(:src)?)$")){
                var src=ImageUrl(url,Attr(m.Value,"content"));if(src!="")return src;
            }
        }
        return "";
    }
    public static void Enrich(SourceItem r,XElement e){
        foreach(var node in e.Descendants()){
            string name=node.Name.LocalName,v=(string)node.Attribute("url")??(string)node.Attribute("href")??"";
            string mime=(string)node.Attribute("type")??"";
            if(r.Cover==""&&(name=="thumbnail"||((name=="enclosure"||name=="content"||name=="link")&&(mime.StartsWith("image/")||(string)node.Attribute("medium")=="image"))))
                r.Cover=ImageUrl(r.Url,v);
            if(name=="statistics")r.Views=Metric((string)node.Attribute("views"));
            
            if(name=="author"){
                var a=node.Elements().FirstOrDefault(x=>x.Name.LocalName=="name");if(a!=null)r.Author=Radar.Plain(a.Value,70);
                var u=node.Elements().FirstOrDefault(x=>x.Name.LocalName=="uri");if(u!=null)r.AuthorUrl=Studio.Public(u.Value);
            }
            if(name=="category"&&r.Category=="")r.Category=Radar.Plain(node.Value,50);
            if(name=="description"&&r.Summary=="")r.Summary=Radar.Plain(node.Value,420);
            if((name=="encoded"||name=="content"||name=="description"||name=="summary")&&r.Picture==""){
                var tag=Regex.Match(Studio.Cut(node.Value,14000),@"(?i)<img\s[^>]{1,2400}>").Value;
                r.Picture=ImageUrl(r.Url,Attr(tag,"src"));
            }
        }
        r.Preview=Preview(r.Url);
    }
    public static string Preview(string url){
        var match=Regex.Match(url??"", @"(?i)^https?://(?:(?:www\.|m\.)?youtube\.com/(?:watch\?(?:[^\s]*&)?v=|shorts/|embed/)|youtu\.be/)([\w\-]{11})(?:$|[?&/])");
        return match.Success?"https://i.ytimg.com/vi/"+match.Groups[1].Value+"/hqdefault.jpg":"";
    }
    public static Batch Parse(string type,string name,string data){
        var b=new Batch{Name=name,Channel=type};string now=Studio.Stamp();
        if(type=="bd-chart")data=Regex.Match(data,@"(?s)<!--s-data:(.+?)-->").Groups[1].Value;
        if(string.IsNullOrWhiteSpace(data)){b.Error="无可用数据";return b;}
        var doc=Studio.Json().DeserializeObject(data);
        var list=type=="dy-chart"?Wire.Get(doc,"word_list"):type=="bd-chart"?Wire.Get(doc,"data","cards","0","content"):Wire.Get(doc,"data","list");
        foreach(var v in Wire.Seq(list).Take(50)){
            var r=new SourceItem{Source=name,Channel=type,Rank=b.Rows.Count+1,Snapshot=now,Found=now,Seen=now};
            if(type=="dy-chart"){
                r.Title=Wire.Str(v,"word");r.Metric="热度";r.Heat=Metric(Wire.Str(v,"hot_value"));
                r.Url="https://www.douyin.com/search/"+Uri.EscapeDataString(r.Title);r.Category="热搜词";
                r.Snapshot=Wire.Str(doc,"active_time");if(r.Snapshot=="")r.Snapshot=now;
            }else if(type=="bd-chart"){
                r.Title=Wire.Str(v,"word");r.Url="https://www.baidu.com/s?wd="+Uri.EscapeDataString(r.Title);r.Category="热搜";
                r.Summary=Radar.Plain(Wire.Str(v,"desc"),320);r.Cover=ImageUrl(r.Url,Wire.Str(v,"img"));
                r.Metric="热度";r.Heat=Metric(Wire.Str(v,"hotScore"));
            }else{
                string bv=Wire.Str(v,"bvid");if(!Regex.IsMatch(bv,@"^BV[a-zA-Z0-9]{8,16}$"))continue;
                r.Title=Wire.Str(v,"title");r.Url="https://www.bilibili.com/video/"+bv;
                r.Author=Wire.Str(v,"owner","name");r.Category=Wire.Str(v,"tname");
                r.AuthorUrl="https://space.bilibili.com/"+Wire.Str(v,"owner","mid");r.Summary=Radar.Plain(Wire.Str(v,"desc"),360);
                r.Cover=ImageUrl(r.Url,Wire.Str(v,"pic"));
                r.Views=Metric(Wire.Str(v,"stat","view"));r.Likes=Metric(Wire.Str(v,"stat","like"));r.Comments=Metric(Wire.Str(v,"stat","reply"));r.Shares=Metric(Wire.Str(v,"stat","share"));r.Saves=Metric(Wire.Str(v,"stat","favorite"));
                long at=Metric(Wire.Str(v,"pubdate"));if(at>0)r.Date=DateTimeOffset.FromUnixTimeSeconds(at).LocalDateTime.ToString("yyyy-MM-dd HH:mm");
                if(type=="bili-dance"&&Desk.AgeInDays(r)>45)continue;
            }
            if(r.Title!="")b.Rows.Add(r);
        }
        if(b.Rows.Count==0)b.Error="来源未返回可用的近期条目";return b;
    }
    static async Task<Batch> Chart(string type,string name,string url,CancellationToken token){
        try{
            using(var res=await client.GetAsync(url,token).ConfigureAwait(false)){
                res.EnsureSuccessStatusCode();
                string data=Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
                return await Task.Run(()=>Parse(type,name,data),token).ConfigureAwait(false);
            }
        }catch(Exception e){token.ThrowIfCancellationRequested();return new Batch{Name=name,Channel=type,Error=Radar.Failure(e)};}
    }
    public static Task<Batch[]> Charts(bool dance,CancellationToken t){
        var jobs=new List<Task<Batch>>{
            Chart("dy-chart","抖音 · 热搜","https://www.iesdouyin.com/web/api/v2/hotsearch/billboard/word/",t),
            Chart("bd-chart","百度 · 热搜","https://top.baidu.com/board?tab=realtime",t),
            Chart("bili-chart","哔哩哔哩 · 热门","https://api.bilibili.com/x/web-interface/popular?ps=50&pn=1",t)};
        if(dance)jobs.Add(Chart("bili-dance","哔哩哔哩 · 舞蹈榜","https://api.bilibili.com/x/web-interface/ranking/v2?rid=129&type=all",t));
        return Task.WhenAll(jobs);
    }
    public static bool ChartItem(SourceItem r){return r.Channel.EndsWith("-chart")||r.Channel=="bili-dance";}
    public static bool Work(string url){
        string clean=Studio.Public(url);
        if(clean=="")return false;
        var u=new Uri(clean);var key=Platform(new SourceItem{Url=clean});
        string p=u.AbsolutePath;
        if(key=="哔哩哔哩")return Regex.IsMatch(p,@"^/video/(BV|av)[\w]+");
        if(key=="抖音")return Regex.IsMatch(p,@"^/(video|note|article)/\d+");
        if(key=="小红书")return Regex.IsMatch(p,@"^/(explore|discovery/item|search_result)/[a-zA-Z0-9]{10,}");
        if(key=="YouTube")return Preview(clean)!="";
        if(key=="X")return Regex.IsMatch(p,@"^/[\w]+/status/\d+");
        if(key=="Instagram")return Regex.IsMatch(p,@"^/(reel|p)/[\w-]+");
        if(key=="快手")return p.StartsWith("/short-video/");
        if(key=="TikTok")return Regex.IsMatch(p,@"^/@[^/]+/video/\d+");
        if(key=="微信公众号")return p.StartsWith("/s/");
        return false;
    }
    static string UrlOf(UA.AutomationElement el){
        object o;return el.TryGetCurrentPattern(UA.ValuePattern.Pattern,out o)?((UA.ValuePattern)o).Current.Value:"";
    }
    public static List<SourceItem> Visible(IntPtr h){
        var found=new List<SourceItem>();if(h==IntPtr.Zero)return found;
        var win=UA.AutomationElement.FromHandle(h);
        UA.AutomationElement doc=null;string page="";
        for(int step=0;step<6&&doc==null;step++){
            if(step>0)Thread.Sleep(270);
            double area=0;
            foreach(UA.AutomationElement candidate in win.FindAll(UA.TreeScope.Descendants,new UA.PropertyCondition(UA.AutomationElement.ControlTypeProperty,UA.ControlType.Document))){
                if(candidate.Current.IsOffscreen)continue;
                var rect=candidate.Current.BoundingRectangle;
                if(rect.IsEmpty||rect.Width*rect.Height<=area)continue;
                string current=UrlOf(candidate);if(current=="")continue;
                bool available=Work(current)||Radar.IsCreator(current)||Materials.SelfPage(current)||Studio.Has(Studio.Public(current),@"^https?://[^/]+/(?:search|explore|results|discover|hot|feed)(?:[/?]|$)");
#if TEST
                if(Browser.TestHomes!=null&&Browser.TestHomes.Contains(current)&&current.StartsWith("http://127.0.0.1:"))available=true;
#endif
                if(!available)continue;
                doc=candidate;page=current;area=rect.Width*rect.Height;
            }
        }
        if(doc==null)return found;
        if(Studio.Has(page,@"private|favorite|history|message|im/chat|tab=like|collection"))return found;
        if(Materials.SelfPage(page)){
            var works=doc.FindFirst(UA.TreeScope.Descendants,new UA.PropertyCondition(UA.AutomationElement.AutomationIdProperty,"semiTabPanelvideo"));
            if(works==null||works.Current.IsOffscreen)return found;
            doc=works;
        }
        Action<UA.AutomationElement> add=el=>{
            var c=el.Current;if(c.IsOffscreen||c.IsPassword)return;
            string link=UrlOf(el),title=c.Name??"";
            if(!Work(link)||title.Length<3||title.Length>450||Studio.Has(title,@"私密|好友可见|仅自己|验证码|私信|密码|登录|token|cookie|https?://|1[3-9]\d{9}"))return;
            var uri=new Uri(link);var url=uri.GetLeftPart(UriPartial.Path);
            var yt=Regex.Match(link,@"[?&]v=([\w-]{11})");if(yt.Success&&uri.AbsolutePath=="/watch")url+="?v="+yt.Groups[1].Value;
            if(!Work(url)||found.Any(x=>x.Url==url))return;
            var entry=Imported(url,title);
            if(Radar.IsCreator(page))entry.AuthorUrl=new Uri(page).GetLeftPart(UriPartial.Path).TrimEnd('/');
            found.Add(entry);
        };
        if(!Materials.SelfPage(page))add(doc);
        foreach(UA.AutomationElement link in doc.FindAll(UA.TreeScope.Descendants,new UA.PropertyCondition(UA.AutomationElement.ControlTypeProperty,UA.ControlType.Hyperlink))){
            if(found.Count>=25)break;
            try{add(link);}catch(UA.ElementNotAvailableException){}
        }
        return found;
    }
    public static SourceItem Imported(string url,string title){
        return new SourceItem{Url=url,Title=Studio.Clean(Studio.Cut(title.Trim(),160)),Preview=Preview(url),Source="手动导入",Channel="import",Found=Studio.Stamp(),Seen=Studio.Stamp()};
    }
 }
 public partial class Desk {
    public static double AgeInDays(SourceItem i){return Age(i)/24;}
    void ImportWorks(){
        var a=Selected();var s=new Sheet(this,"导入公开作品","从当前账号浏览器可见的作品链接中勾选，或粘贴公开链接。只导入你确认的条目，不读取登录信息。",610);
        var intro=Add(s.Body,M(Para(a==null?"从浏览器读取需先选择账号。":"请在「"+a.Name+"」的浏览器中打开作品页或搜索结果。动态页面可能只提供部分标题。"),0,7));
        var box=Add(s.Body,Stack());var choices=new Dictionary<CheckBox,SourceItem>();
        var read=Add(s.Body,Soft("读取当前窗口",()=>{}));read.HorizontalAlignment=HorizontalAlignment.Left;read.IsEnabled=a!=null;
        read.AddHandler(Button.ClickEvent,new RoutedEventHandler(async (x,y)=>{
            IntPtr hwnd;if(!active.TryGetValue(Browser.Profile(store.Root,a),out hwnd)){s.Fail("未找到该账号的窗口，请先打开账号浏览器。");return;}
            read.IsEnabled=false;intro.Text="正在读取公开作品链接…";choices.Clear();box.Children.Clear();
            try{
                var values=await Task.Run(()=>Sources26.Visible(hwnd));
                foreach(var item in values){var c=Check(box,Sources26.Platform(item)+"  ·  "+Studio.Cut(item.Title,32),false);c.ToolTip=item.Title+"\n"+item.Url;choices[c]=item;}
                intro.Text=values.Count==0?"没有可用的公开作品链接。请切到作品列表，或在下方粘贴公开链接。":"选中要加入当前账号收藏夹的内容。";
            }catch{intro.Text="没有读到可用内容，请改用下方的公开链接。";}finally{read.IsEnabled=true;}
        }),true);
        s.Label("作品链接（选填）");var link=A11y(Field(s.Body,"",38,1400),"作品链接");
        s.Label("标题与简介");var title=A11y(Field(s.Body,"",38,160),"作品标题");var desc=A11y(Field(s.Body,"",63,560),"作品简介");
        var extra=Stack();More(s.Body,"补充作者、封面和数据（选填）",extra);
        Add(extra,Txt("作者昵称"));var author=Field(extra,"");
        Add(extra,Txt("作者主页"));var home=Field(extra,"",38,1200);
        Add(extra,Txt("公开封面地址"));var img=Field(extra,"",38,1600);
        Add(extra,Txt("粉丝数 / 播放量 / 点赞数（填数字）"));var nums=Add(extra,GridOf("*,*,*"));
        var fans=A11y(Field(nums,""),"作者粉丝数");var play=A11y(Field(nums,""),"播放量");var like=A11y(Field(nums,""),"点赞数");
        Grid.SetColumn(play,1);Grid.SetColumn(like,2);
        s.ActionBar("导入并收藏",()=>{
            var selected=choices.Where(x=>x.Key.IsChecked==true).Select(x=>x.Value).ToList();
            if(link.Text.Trim()!=""){
                var url=Studio.Public(link.Text);
                if(url==""||title.Text.Trim()==""){s.Fail("请填写不带私有参数的公开网址和标题。");return;}
                var r=Sources26.Imported(url,title.Text);r.Author=Studio.Clean(author.Text.Trim());r.AuthorUrl=Studio.Public(home.Text);r.Summary=Studio.Clean(desc.Text);r.Cover=Sources26.ImageUrl(url,img.Text);
                if(img.Text!=""&&r.Cover==""){s.Fail("封面需要公开的图片网址。");return;}
                if(new[]{fans,play,like}.Any(z=>z.Text.Trim()!=""&&Sources26.Metric(z.Text)<0)){s.Fail("粉丝、播放和点赞请填非负整数，未知留空。");return;}
                r.Fans=Sources26.Metric(fans.Text);r.Views=Sources26.Metric(play.Text);r.Likes=Sources26.Metric(like.Text);selected.Add(r);
            }
            if(selected.Count==0){s.Fail("请勾选至少一条作品，或填写公开链接和标题。");return;}
            var old=lib.Stars.ToList();var prev=lib.Signals.ToList();
            foreach(var r in selected){
                r.Scope=scopeOf(state.Focus);lib.Stars.RemoveAll(z=>z.Scope==r.Scope&&IdOf(z.Item)==r.Url);
                lib.Stars.Insert(0,new Bookmark{Item=r,Scope=r.Scope,When=Studio.Stamp()});Teach(state.Focus,r,"收藏",4);
            }
            if(!Persist()){lib.Stars=old;lib.Signals=prev;s.Fail("保存失败，请检查数据目录。");return;}
            CheckImports(selected);s.Close();radarFilter="收藏夹";searchNews="";Go("radar");Toast("已加入收藏夹，未选择任何对标账号。");
        });s.ShowDialog();
    }
 }
}
