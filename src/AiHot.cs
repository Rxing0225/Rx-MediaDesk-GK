using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Net.Http;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Text;
using System.Security.Cryptography;
using System.Globalization;

namespace RxMedia {
 public class ApiCache {
    public string Tag="",Text="";public long Until;
 }
 public class AiHot {
    static readonly HttpClient Client=new HttpClient(new HttpClientHandler{
        UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip
    }){Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=4000000};
    public static readonly Dictionary<string,string> Products=new Dictionary<string,string>{
        {"codex","Codex"},{"antigravity","Antigravity"},{"claude","Claude"},{"grok-bot","Grok Bot"}};
    readonly SemaphoreSlim serial=new SemaphoreSlim(1,1);
    readonly string root;
    readonly Queue<DateTime> requests=new Queue<DateTime>();
    DateTime blocked=DateTime.MinValue;
    public AiHot(string folder){root=Path.Combine(folder,"public-cache");}
    static string Key(string path){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-","").Substring(0,32);
    }
    public int Sent{get;private set;}
    async Task<string> Read(string path,CancellationToken ct){
        await serial.WaitAsync(ct);
        try{
            var now=DateTime.UtcNow;
            var file=Path.Combine(root,Key(path)+".cache");
            bool retain=!path.Contains("&q=");
            var cache=new ApiCache();
            if(retain&&File.Exists(file))try{cache=Studio.Json().Deserialize<ApiCache>(File.ReadAllText(file))??new ApiCache();}catch(Exception){}
            if(cache.Until>now.Ticks&&cache.Text!="")return cache.Text;
            while(requests.Count>0&&(now-requests.Peek()).TotalHours>=1)requests.Dequeue();
            if(blocked>now||requests.Count>=110||requests.Count(t=>(now-t).TotalMinutes<1)>=30)
                throw new IOException("已按服务限额暂停，稍后再试");
            using(var msg=new HttpRequestMessage(HttpMethod.Get,"https://aihot.news/api/v1/"+path)){
                msg.Headers.UserAgent.ParseAdd("aihot-api/2.0.0");
                msg.Headers.AcceptEncoding.ParseAdd("gzip");
                if(!string.IsNullOrEmpty(cache.Tag))msg.Headers.TryAddWithoutValidation("If-None-Match",cache.Tag);
                requests.Enqueue(now);Sent++;
                using(var r=await Client.SendAsync(msg,ct)){
                    int code=(int)r.StatusCode;
                    if(code==429||code==503||code==566||code==567){
                        var wait=r.Headers.RetryAfter;
                        blocked=wait!=null&&wait.Date.HasValue?wait.Date.Value.UtcDateTime:now.Add(wait!=null&&wait.Delta.HasValue?wait.Delta.Value:TimeSpan.FromMinutes(code>=566?60:5));
                        throw new IOException("服务限流，稍后重试");
                    }
                    if(code==200){
                        string text=Encoding.UTF8.GetString(await r.Content.ReadAsByteArrayAsync());
                        var check=Studio.Json().DeserializeObject(text);
                        if(Wire.Str(check,"schemaVersion")!="1")throw new IOException("接口版本变化");
                        cache.Text=text;cache.Tag=r.Headers.ETag==null?"":r.Headers.ETag.ToString();
                    }else if(code!=304||cache.Text=="")throw new IOException("HTTP "+code);
                    var directive=r.Headers.CacheControl;
                    double ttl=directive==null?60:(directive.SharedMaxAge??directive.MaxAge??TimeSpan.FromMinutes(1)).TotalSeconds;
                    double minimum=path.Contains("resets")?600:path.Contains("/latest")?3600:120;
                    cache.Until=now.AddSeconds(Math.Max(ttl,minimum)).Ticks;
                    if(retain){
                        Directory.CreateDirectory(root);
                        File.WriteAllText(file,Studio.Json().Serialize(cache),new UTF8Encoding(false));
                    }
                    return cache.Text;
                }
            }
        }finally{serial.Release();}
    }
    static string Time(string text){
        DateTimeOffset t;return DateTimeOffset.TryParse(text,out t)?t.LocalDateTime.ToString("yyyy-MM-dd HH:mm"):"";
    }
    static string Clean(string t){return Radar.Plain(t,430);}
    static SourceItem Make(string endpoint,object raw,string link){
        string url=Studio.Public(link);
        return new SourceItem{Url=url,Canonical=url,Found=Studio.Stamp(),Seen=Studio.Stamp(),Channel=endpoint,Source="AIHOT",
            Provenance=Studio.Json().Serialize(new{source=Wire.Get(raw,"source"),links=Wire.Get(raw,"links"),attribution=Wire.Get(raw,"attribution"),rights=Wire.Get(raw,"rights"),canonical=Wire.Get(raw,"canonical")})};
    }
    public static Batch Parse(string path,string raw){
        var root=Studio.Json().DeserializeObject(raw);var batch=new Batch{Name="AIHOT · "};
        var endpoint=path.Split('?')[0];batch.Channel=endpoint;
        if(endpoint=="hot-topics"||endpoint=="items"){
            bool hot=endpoint=="hot-topics";
            batch.Name+=hot?"热点榜":"精选动态";
            foreach(var item in Wire.Seq(Wire.Get(root,"items"))){
                var r=Make(endpoint,item,Wire.Str(item,"links","aihot"));
                r.Original=Studio.Public(Wire.Str(item,"links","original"));
                r.Story=Studio.Public(Wire.Str(item,"links","story"));
                r.ExternalId=Wire.Str(item,"id");r.Title=Clean(Wire.Str(item,"title"));
                r.Date=Time(Wire.Str(item,hot?"latestAt":"publishedAt"));r.Author=Wire.Str(item,"source","name");
                if(hot){
                    int pos;int.TryParse(Wire.Str(item,"rank"),out pos);r.Rank=pos;
                    r.Source+=" · 热榜 "+pos;
                    r.Summary="涉及 "+Wire.Str(item,"sourceCount")+" 个来源，"+Wire.Str(item,"signalCount")+" 条信号。最近进展 "+r.Date+"。"+r.Author;
                }else{
                    r.Source+=" · 精选";r.Summary=Clean(Wire.Str(item,"summary"));
                }
                if(r.Title!=""&&r.Url!="")batch.Rows.Add(r);
            }
        }else if(endpoint.Contains("resets")){
            var product=Products[endpoint.Split('/')[0].Replace("-resets","")];
            batch.Name+=product+" 额度";
            var time=Time(Wire.Str(root,"checkedAt"));
            foreach(var ev in Wire.Seq(Wire.Get(root,"events"))){
                var row=Make(endpoint,ev,Wire.Str(ev,"url"));
                row.ExternalId=Wire.Str(ev,"id");row.Source+=" · 额度监控";
                string status=Wire.Str(ev,"status");
                string scope=Wire.Str(ev,"presentation","audienceZh");if(scope=="")scope=Wire.Str(ev,"scope");
                var label=Wire.Str(ev,"displayLabel");string when=Wire.Str(ev,"occurredOn");
                string stage=status=="confirmed"?"已核实事件":status=="scheduled"?"预告":status=="cancelled"?"已取消":"待核对";
                row.Title=product+" · "+(label==""?"额度动态":label)+" · "+(when==""?stage:when);
                row.Date=Time(Wire.Str(ev,"updatedAt"));row.Summary=Clean(stage+"。"+Wire.Str(ev,"title")+"。适用范围 "+(scope==""?"未确认":scope)+"。核查时间 "+time+"。以本人账户显示为准。");
                row.Original=Wire.Seq(Wire.Get(ev,"posts")).Select(x=>Studio.Public(Wire.Str(x,"url"))).FirstOrDefault(v=>v!="")??"";
                if(row.Url!="")batch.Rows.Add(row);
            }
        }else if(endpoint.EndsWith("/latest")){
            var report=Wire.Get(root,"report");
            var r=Make(endpoint,report,Wire.Str(report,"links","aihot"));
            string title=endpoint.StartsWith("dailies")?"日报":endpoint.StartsWith("weeklies")?"周报":"月报";
            batch.Name+=title;r.Source+=" · "+title;r.Title=Clean(Wire.Str(report,"headline")+Wire.Str(report,"lead","title"));
            if(r.Title=="")r.Title="AI "+title;
            r.Date=Time(Wire.Str(report,"generatedAt"));
            string overview=Wire.Str(report,"overview")+Wire.Str(report,"lead","leadParagraph");
            r.Summary=Clean(overview);r.ExternalId=r.Url;
            if(r.Url!="")batch.Rows.Add(r);
        }
        return batch;
    }
    public async Task<Batch> Get(string path,CancellationToken ct){
        try{return Parse(path,await Read(path,ct));}
        catch(Exception e){ct.ThrowIfCancellationRequested();return new Batch{Name="AIHOT · "+path.Split('?')[0],Error=e is IOException?e.Message:Radar.Failure(e)};}
    }
    public static string[] Paths(){
        return new[]{"items?mode=selected&window=24h&limit=50","hot-topics"}.Concat(Products.Keys.Select(k=>k+"-resets/recent")).ToArray();
    }
    public async Task<Batch[]> Poll(CancellationToken ct){
        var batches=new List<Batch>();foreach(string path in Paths()){ct.ThrowIfCancellationRequested();batches.Add(await Get(path,ct));}
        return batches.ToArray();
    }
    public static string Resolve(string question){
        if(Studio.Has(question,"周报"))return "weeklies/latest";
        if(Studio.Has(question,"日报"))return "dailies/latest";
        if(Studio.Has(question,"月报"))return "monthlies/latest";
        if(Studio.Has(question,"重置|额度|限额|配额")){
            foreach(var p in Products)if(Studio.Has(question,p.Key.Replace("-bot","")))return p.Key+"-resets/recent";
        }
        if(Studio.Has(question,"AI.*(热榜|最热|热门|热点榜)|AIHOT.*榜"))return "items?mode=selected&window=24h&limit=50";
        if(Studio.Has(question,"AIHOT|近一周.*AI|最近.*AI.*消息|今天.*AI.*资讯"))return "items?mode=selected&window="+(Studio.Has(question,"一周|7天|七天")?"7d":"24h")+"&limit=50";
        var keyword=Regex.Match(question,@"(?i)(ChatGPT|OpenAI|DeepSeek|Claude|Codex|Gemini|Antigravity|GPT[-.0-9]*|Grok|Llama|Qwen|豆包|通义千问|智谱|Kimi|人工智能)");
        if(keyword.Success&&Studio.Has(question,"新|发布|动态|今天|刚刚|最近|查|额度|重置|热点|新闻|这周|变化|消息"))
            return "items?mode=all&window=7d&limit=20&q="+Uri.EscapeDataString(keyword.Value);
        return "";
    }
 }
}
