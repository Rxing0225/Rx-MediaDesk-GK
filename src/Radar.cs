using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
namespace RxMedia {
 public class Batch {
    public string Channel="",Name="",Error=""; public List<SourceItem> Rows=new List<SourceItem>();
 }
 public static class Radar {
    public const string Feeds="IT之家 https://www.ithome.com/rss/\n36氪 https://www.36kr.com/feed\nV2EX https://www.v2ex.com/index.xml\nOpenAI https://openai.com/news/rss.xml\nHuggingFace https://huggingface.co/blog/feed.xml\nHackerNews https://news.ycombinator.com/rss";
    static HttpClient client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(13),MaxResponseContentBufferSize=5000000};
    public static string Plain(string raw,int n){
        return Studio.Cut(Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(Studio.Cut(raw,12000),"<[^>]*>"," "))??"",@"\s+"," ").Trim(),n);
    }
    static string Val(XElement row,params string[] names){
        foreach(var name in names){var e=row.Elements().FirstOrDefault(y=>y.Name.LocalName==name);if(e!=null&&!string.IsNullOrWhiteSpace(e.Value))return e.Value;}
        return "";
    }
    public static XDocument Xml(Stream s){
        using(var reader=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=12000000}))
            return XDocument.Load(reader);
    }
    public static List<SourceItem> Parse(Stream input,string name){
        var list=new List<SourceItem>();var doc=Xml(input);
        foreach(var e in doc.Descendants().Where(x=>x.Name.LocalName=="item"||x.Name.LocalName=="entry").Take(48)){
            var link=e.Elements().FirstOrDefault(x=>x.Name.LocalName=="link"&&((string)x.Attribute("rel")??"alternate")=="alternate");
            string url=Studio.Public(link==null?Val(e,"guid","id"):((string)link.Attribute("href")??link.Value));
            string title=Plain(Val(e,"title"),165);if(title==""||url=="")continue;
            DateTimeOffset dt;string date=Val(e,"pubDate","published","updated","date");
            var entry=new SourceItem{Source=name,Title=title,Url=url,Author=Plain(Val(e,"creator","author"),65),Summary=Plain(Val(e,"description","summary","content"),260),
                Date=DateTimeOffset.TryParse(date,out dt)?dt.LocalDateTime.ToString("yyyy-MM-dd HH:mm"):"",Found=Studio.Stamp(),Seen=Studio.Stamp()};
            Sources26.Enrich(entry,e);list.Add(entry);
        }
        return list;
    }
    public static string Failure(Exception error){
        if(error is OperationCanceledException)return "响应超时";
        if(error is XmlException||error is FormatException||error is InvalidOperationException)return "无法解析订阅";
        for(Exception e=error;e!=null;e=e.InnerException){
            var web=e as WebException;
            if(web!=null){
                switch(web.Status){
                    case WebExceptionStatus.SecureChannelFailure:return "无法建立 HTTPS 连接";
                    case WebExceptionStatus.TrustFailure:return "证书验证失败";
                    case WebExceptionStatus.NameResolutionFailure:return "域名解析失败";
                    case WebExceptionStatus.Timeout:return "响应超时";
                    case WebExceptionStatus.ConnectFailure:return "无法连接来源";
                    default:return "连接失败（"+web.Status+"）";
                }
            }
            if(e is System.Security.Authentication.AuthenticationException)return "证书或加密连接异常";
        }
        return "本轮无法读取";
    }
    static async Task<Batch> Fetch(string spec,CancellationToken ct){
        var b=new Batch();
        try{
            int split=spec.IndexOf("http",StringComparison.OrdinalIgnoreCase);
            string uri=Studio.Public(split<0?"":spec.Substring(split));
            if(uri=="")throw new InvalidDataException("订阅地址无效");
            b.Name=split==0?new Uri(uri).Host:spec.Substring(0,split).Trim();
            for(int redirect=0;redirect<4;redirect++){
                using(var req=new HttpRequestMessage(HttpMethod.Get,uri)){
                    req.Headers.UserAgent.ParseAdd("RxMediaDesk/2.0 (RSS Reader)");
                    using(var response=await client.SendAsync(req,ct).ConfigureAwait(false)){
                        int code=(int)response.StatusCode;
                        if(code>=300&&code<400&&response.Headers.Location!=null){
                            uri=Studio.Public(new Uri(new Uri(uri),response.Headers.Location).AbsoluteUri);
                            if(uri=="")throw new InvalidDataException("来源跳转不可用");continue;
                        }
                        if(code==503&&redirect==0&&response.Headers.RetryAfter==null){
                            await Task.Delay(1800,ct).ConfigureAwait(false);continue;
                        }
                        if(code!=200)throw new InvalidDataException("HTTP "+code);
                        using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))b.Rows=Parse(stream,b.Name);
                        if(b.Rows.Count==0)b.Error="无有效条目";return b;
                    }
                }
            }
            b.Error="跳转次数过多";
        }catch(InvalidDataException ex){b.Error=ex.Message;}
        catch(Exception ex){b.Error=Failure(ex);}
        return b;
    }
    public static async Task<Batch[]> Pull(string specs,CancellationToken ct){
        var jobs=specs.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct().Take(25).ToList();
        var groups=new List<Batch>();for(int i=0;i<jobs.Count;i+=8){
            ct.ThrowIfCancellationRequested();
            groups.AddRange(await Task.WhenAll(jobs.Skip(i).Take(8).Select(x=>Fetch(x,ct))).ConfigureAwait(false));
        }
        return groups.ToArray();
    }
    public static string Key(string title){return Regex.Replace(title.ToLowerInvariant(),@"[\W_]+","");}
    public static int Merge(Studio state,Batch[] batches){
        int added=0;
        foreach(var b in batches.Where(b=>b.Error==""&&(b.Channel=="skill"||b.Channel=="hot-topics"||b.Channel.Contains("resets")||b.Channel.EndsWith("-chart")||b.Channel=="bili-dance"))){
            state.Items.RemoveAll(x=>x.Channel==b.Channel&&!b.Rows.Any(y=>x.ExternalId==""?x.Url==y.Url:y.ExternalId==x.ExternalId));
        }
        foreach(var row in batches.SelectMany(x=>x.Rows)){
            var item=state.Items.FirstOrDefault(x=>x.Channel==row.Channel&&(row.ExternalId==""?x.Url==row.Url:row.ExternalId==x.ExternalId));
            if(item==null){state.Items.Add(row);added++;}
            else{
                if(item.Channel.Contains("resets")&&item.Date!=row.Date)added++;
                if(row.Brief==""&&row.Title==item.Title&&row.Identity==item.Identity)row.Brief=item.Brief;
                row.PriorRank=item.Rank;if(row.Cover=="")row.Cover=item.Cover;if(row.Picture=="")row.Picture=item.Picture;row.Found=item.Found;row.Times=item.Times+1;row.Ignored=item.Ignored;
                state.Items[state.Items.IndexOf(item)]=row;
            }
        }
        state.Items=state.Items.OrderByDescending(x=>x.Channel=="skill"||Sources26.ChartItem(x)||x.Channel=="dance-public"||x.Channel.Contains("resets")||x.Channel=="hot-topics").ThenByDescending(x=>x.Date==""?x.Found:x.Date).Take(950).ToList();
        state.Last=Studio.Stamp();
        state.Health=string.Join("\n",batches.Select(b=>b.Name+"    "+(b.Error==""?b.Rows.Count+" 条":b.Error)));
        state.Unread=Math.Min(999,state.Unread+added);return added;
    }
    public static IEnumerable<SourceItem> Rank(IEnumerable<SourceItem> items,string focus,string query,bool demand){

        var subjectTerms=Studio.Tokens(Studio.Expand(focus));var queryTerms=Studio.Tokens(Studio.Expand(query));
        return items.Where(x=>!x.Ignored).Select(x=>{
            string reason;
            var body=x.Title+" "+x.Summary;
            var expanded=Studio.Expand(body).ToLowerInvariant();
            var score=Studio.ScoreExpanded(subjectTerms,expanded,out reason);
            string why;score+=3*Studio.ScoreExpanded(queryTerms,expanded,out why);
            DateTime dt;
            var age=DateTime.TryParse(x.Date,out dt)?Math.Max(0,(DateTime.Now-dt).TotalHours):48;
            double value=(score+Math.Max(0,10-Math.Log(1+age)*2.2))*Math.Max(.1,36.0/(36+age));
            if(x.Rank>0)value+=Math.Max(0,22-x.Rank*1.4);
            if(Studio.Has(x.Title,@"\[推广\]|【广告】|付费推广|返利|邀请注册送|优惠码|拼车|拉新"))value-=150;
            return new{Item=x,Score=value,Ask=demand&&Studio.Demand(body)};
        }).Where(x=>!demand||x.Ask).OrderByDescending(x=>x.Score).ThenByDescending(x=>x.Item.Date)
          .GroupBy(x=>Key(x.Item.Title)).Select(g=>g.First().Item);
    }
    public static string[] WatchTerms(string text){return Regex.Split(text??"",@"[，,、；;\n]+").Select(s=>s.Trim().TrimStart('#')).Where(s=>s!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
    public static bool Includes(SourceItem item,string word){return (item.Title+" "+item.Source+" "+item.Summary+" "+item.Brief+" "+item.Related).IndexOf(word.TrimStart('#'),StringComparison.OrdinalIgnoreCase)>=0;}
    public static bool IsCreator(string url){
        var clean=Studio.Public(url);if(clean==""||Materials.SelfPage(clean))return false;
        var u=new Uri(clean);var path=u.AbsolutePath.TrimEnd('/');
        return Studio.Has(u.Host+path,@"(^|\.)(xiaohongshu\.com/user/profile/[\w-]+|douyin\.com/user/[\w-]+|space\.bilibili\.com/\d+|kuaishou\.com/profile/[\w-]+|youtube\.com/(@[^/]+|(?:channel|c|user)/[^/]+)(/videos|/shorts|/featured)?|tiktok\.com/@[^/]+|instagram\.com/(?!p$|reels?$|explore$)[\w.]+|reddit\.com/(user|u)/[\w-]+|x\.com/(?!search$|home$|explore$)\w+|zhihu\.com/people/[^/]+|weibo\.com/u/\d+|github\.com/(?!search$|topics$|trending$)[\w-]+)$");
    }
    public static List<Peer> Peers(Profile profile,string subject,List<SourceItem> items){
        var peers=new List<Peer>();
        foreach(var row in items){
            if(!IsCreator(row.Url))continue;
            var u=new Uri(row.Url);
            bool cn=Studio.Has(u.Host,"xiaohongshu|douyin|bilibili|kuaishou|zhihu|weibo");
            if(profile.Market=="国内"&&!cn||profile.Market=="海外"&&cn)continue;
            string key=u.GetLeftPart(UriPartial.Path).TrimEnd('/');
            if(key==profile.PublicPage.TrimEnd('/')||peers.Any(x=>x.Url==key))continue;
            if(profile.Filter!=""&&!Includes(row,profile.Filter))continue;
            string reason;int fit=Studio.MatchScore(subject,row.Title+" "+row.Summary,out reason);
            DateTime dt;double age=DateTime.TryParse(row.Date,out dt)?Math.Max(0,(DateTime.Now-dt).TotalDays):999;
            double evidence=Math.Min(1,row.Summary.Length/140.0);
            int rank=(int)(Math.Min(1.0,fit/24.0)*profile.Fit+Math.Max(0,1-age/90)*profile.Fresh+evidence*profile.Evidence);
            peers.Add(new Peer{Url=key,Name=row.Title,Sample=row.Summary,Origin=u.Host,Rank=rank,Kind=profile.Target,
                Reason=(reason==""?"领域待核对":"匹配 "+reason)+" · "+(row.Date==""?"时间未知":row.Date)+" · "+(cn?"国内":"海外")});
        }
        return peers.OrderByDescending(x=>x.Rank).Take(profile.Count).ToList();
    }
 }
}
