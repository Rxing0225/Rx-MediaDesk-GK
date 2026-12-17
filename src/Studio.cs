using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RxMedia {
 public class Provider {
    public string Id=Guid.NewGuid().ToString("N"), Name="DeepSeek",Endpoint="https://api.deepseek.com",Protocol="DeepSeek",Model="deepseek-flash",Secret="",Alias="",Backup="";
    public List<string> Models=new List<string>{"deepseek-flash","deepseek-v4-pro"};
    public int Timeout=120,Retry=1,Limit=0;
    public string LastCheck="",CheckSummary="";
    public int CheckMs;
    public bool CheckOk,HasRates,FastLocal=false;
    public double InputRate,OutputRate;
    public long InTokens,OutTokens,SearchCount;
    public string Key(){
        return string.IsNullOrEmpty(Secret)?"":Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Secret),null,DataProtectionScope.CurrentUser));
    }
    public void SetKey(string s){Secret=s.Length==0?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s),null,DataProtectionScope.CurrentUser));}
    public override string ToString(){return Name+"  ·  "+(string.IsNullOrWhiteSpace(Alias)?Model:Alias);}
    public bool Official(){Uri u;return Protocol=="DeepSeek"&&Uri.TryCreate(Endpoint,UriKind.Absolute,out u)&&u.GetLeftPart(UriPartial.Authority)=="https://api.deepseek.com";}
 }
 public class Profile {
    public string Position="",Questions="",Material="",PublicPage="",Diagnosis="",LastScan="",Depth="深度诊断",Target="全部类型",Market="国内外",Filter="";
    public bool Locked,Auto;
    public int Count=10,Fit=50,Fresh=25,Evidence=25;
    public List<Peer> Accepted=new List<Peer>();
    public List<Peer> Candidates=new List<Peer>();
 }
 public class SourceItem {
    public string Cover="",Picture="",Preview="",AuthorUrl="",Category="",Metric="",Identity="",Brief="",Related="";
    public long Views=-1,Likes=-1,Comments=-1,Saves=-1,Shares=-1,Fans=-1,Heat=-1;
    public int PriorRank;
    public string Snapshot="";
    public string Title="",Url="",Summary="",Source="",Date="",Found="",Seen="",Scope="",Author="";
    public string Channel="",ExternalId="",Original="",Canonical="",Story="",Provenance="";
    public int Rank;
    public int Times=1;
    public bool Ignored;
    public string Ref(){return Title+"  ["+Source+" · "+(Date==""?"发布日期未知":Date)+"]\n"+Url+(Original!=""?"\n原文 "+Original:"");}
 }
 public class Peer {
    public string Name="",Url="",Reason="",Sample="",Dimensions="",Origin="",Kind="";
    public int Rank;
 }
 public class Turn {
    public bool Fresh;
    public string Scope="",Ask="",Reply="",When="",Task="",Attachment="";
    public List<SourceItem> Sources=new List<SourceItem>();
    public List<Peer> Choices=new List<Peer>();
 }
 public class Idea {
    public string ArtKey="",Angle="",Kind="",OriginReason="";
    public SourceItem Origin;
    public int Result;
    public long Plays=-1,Engagements=-1;
    public bool Fresh;
    public string Scope="",Title="",Body="",Memo="",Day="",Time="",Platform="",State="待创作",Outcome="",Link="",Refs="";
 }
 public class Studio {
    public string Focus="",Keywords="",Feeds="",Last="",Health="",SelectedTask="";
    public string DefaultId="";
    public bool HideIntro,CompactNav;
    public int Minutes=30,Unread;
    public Discovery Library=new Discovery();
    public bool UpgradeFeeds;
    public bool DanceFeed=true,AiFeed=true,Scheduled=true,Web=true,Structured=true,WatchOnline=false;
    public List<Provider> Providers=new List<Provider>();
    public Dictionary<string,string> Routes=new Dictionary<string,string>();
    public Dictionary<string,Profile> Profiles=new Dictionary<string,Profile>();
    public List<SourceItem> Items=new List<SourceItem>();
    public List<Turn> Turns=new List<Turn>();
    public List<Idea> Ideas=new List<Idea>();
    public static readonly string[] Jobs={"对话","账号诊断","对标发现","热点分析","需求挖掘","选题推荐","标题生成","多平台改写","复盘","视频分析","翻译"};
    public static readonly string[] Dims={"选题","标题","封面","内容结构","表达方式","脚本","镜头节奏","发布规律","评论需求","商业模式","爆款共性"};
    public List<string> FreshIds=new List<string>();
    public Dictionary<string,Profile> FreshProfiles=new Dictionary<string,Profile>();
    public bool Fresh(string key){return !string.IsNullOrEmpty(key)&&FreshIds.Contains(key);}
    public Profile P(string key){
        var map=Fresh(key)?FreshProfiles:Profiles;
        if(!map.ContainsKey(key))map[key]=new Profile();return map[key];
    }
    public Provider For(string task){
        string id;
        if(!Routes.TryGetValue(task,out id))id=DefaultId;
        return Providers.FirstOrDefault(p=>p.Id==id)??Providers.FirstOrDefault(p=>p.Id==DefaultId)??Providers.FirstOrDefault();
    }
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=33554432,RecursionLimit=76};}
    // Keep V2 read-only during the upgrade. V2.1 has a separate, recoverable state and provider file.
    const string WorkFile="studio.v21.json";
    const string ConfigFile="providers.json";
    string configSnapshot;
    static string Lookup(string root,string file){return Path.Combine(root,file);}
    static void Atomic(string file,string json){
        var temp=file+".new";
        byte[] bytes=new UTF8Encoding(false).GetBytes(json);
        using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
            stream.Write(bytes,0,bytes.Length);stream.Flush(true);
        }
        if(File.Exists(file))File.Replace(temp,file,file+".bak");else File.Move(temp,file);
    }
    static Studio Validate(string text){
        if(!text.Contains("\"Ideas\"")||!text.Contains("\"Turns\"")||!text.Contains("\"Profiles\""))throw new InvalidDataException("工作台内容不完整。");
        var data=Json().Deserialize<Studio>(text);
        if(data==null||data.Turns==null||data.Ideas==null||data.Profiles==null||data.Items==null||data.FreshIds==null||data.FreshProfiles==null||data.Usage==null||
           data.Ideas.Any(i=>i==null||i.Scope==null||i.Title==null)||data.Turns.Any(t=>t==null||t.Scope==null||t.Sources==null||t.Choices==null))
            throw new InvalidDataException("工作台数据无效，请检查备份。");
        return data;
    }
    public static void CheckBackup(string root,Func<string,bool> confirm){
        var path=Lookup(root,WorkFile);var bak=path+".bak";
        if(!File.Exists(bak)||!File.Exists(Lookup(root,ConfigFile)))return;
        if(File.Exists(path)){
            try{Validate(File.ReadAllText(path));return;}
            catch(InvalidDataException){}
            catch(InvalidOperationException){}
            catch(ArgumentException){}
        }
        var bytes=File.ReadAllText(bak);
        var backup=Validate(bytes);
        if(!confirm("当前工作台主文件缺失或损坏。可用备份时间 "+File.GetLastWriteTime(bak).ToString("yyyy-MM-dd HH:mm")+"，共 "+backup.Ideas.Count+" 条选题。\n"+bak+"\n恢复后可能缺少最后一次修改。原文件和备份都会保留。要恢复这份备份吗？"))throw new OperationCanceledException();
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".new";
        File.WriteAllText(tmp,bytes,new UTF8Encoding(false));
        if(File.Exists(path))File.Replace(tmp,path,path+".damaged-"+Guid.NewGuid().ToString("N"));
        else File.Move(tmp,path);
    }
    public static Studio Read(string root){
        var file=Lookup(root,WorkFile);bool migrating=!File.Exists(file);
        if(migrating&&(File.Exists(file+".bak")||File.Exists(file+".new")||File.Exists(Lookup(root,ConfigFile))||File.Exists(Lookup(root,ConfigFile+".bak"))))
            throw new InvalidDataException("工作台主文件缺失。已停止写入，避免覆盖记录。请在关闭工作台后检查 studio.v21.json 及其 .bak 备份。");
        if(migrating)file=Lookup(root,"studio.v2.json");
        var js=Json();
        var s=!File.Exists(file)?new Studio():migrating?js.Deserialize<Studio>(File.ReadAllText(file,Encoding.UTF8)):Validate(File.ReadAllText(file,Encoding.UTF8));
        if(s==null||s.Turns==null||s.Profiles==null||s.Providers==null||s.Ideas==null||s.Items==null||s.Usage==null||s.FreshIds==null||s.FreshProfiles==null)throw new InvalidDataException("工作台数据异常，请核对原文件及其备份。");
        var path=Lookup(root,ConfigFile);
        if(File.Exists(path)){
            var cfg=js.Deserialize<Config>(File.ReadAllText(path,Encoding.UTF8));
            if(cfg==null||cfg.Providers==null||cfg.Routes==null||cfg.Providers.Any(p=>p==null||string.IsNullOrEmpty(p.Id)))throw new InvalidDataException("模型配置无法读取，请检查 providers.json 和备份。");
            s.Providers=cfg.Providers;s.Routes=cfg.Routes;s.DefaultId=cfg.DefaultId??"";
            foreach(var p in s.Providers){
                long[] n;if(s.Usage.TryGetValue(p.Id,out n)&&n.Length==3){p.InTokens=n[0];p.OutTokens=n[1];p.SearchCount=n[2];}
            }
            s.configSnapshot=s.ConfigData();
        }else if(!migrating)throw new InvalidDataException("未找到 providers.json。请先检查同目录备份，避免覆盖模型配置。");
        if(migrating&&File.Exists(file)){
            foreach(var p in s.Providers)p.HasRates=p.InputRate>0||p.OutputRate>0;
            s.Write(root);
        }
        if(s.Library==null)s.Library=new Discovery();
        if(s.Library.Version<1){
            if(s.Minutes==60)s.Minutes=30;
            s.Library.Version=1;s.UpgradeFeeds=File.Exists(file);
        }
        if(s.Library.Version<2){
            s.Library.Version=2;s.UpgradeFeeds=File.Exists(file);
            foreach(var item in s.Items.Concat(s.Library.Stars.Select(b=>b.Item)).Concat(s.Ideas.Where(i=>i.Origin!=null).Select(i=>i.Origin)).Concat(s.Library.Studies.Select(v=>v.Item))){
                if(item==null||item.Channel!="dance-public")continue;
                item.Author=Regex.Replace(item.Author,@"\s*https?://.*$","").Trim();
                if(item.Preview=="")item.Preview=Sources26.Preview(item.Url);
            }
        }
        if(s.Library.Version<4){
            var pins=s.Library.Pins;
            if(string.Join("|",pins)=="推荐|X 榜|全网热榜|求助|收藏夹"||string.Join("|",pins)=="推荐|全网热榜|求助|收藏夹")
                s.Library.Pins=new Discovery().Pins;
            else s.Library.Pins=pins.Select(n=>n=="X 榜"?"X 帖子":n=="全网热榜"?"精选文章":n=="平台热榜"?"精选视频":n=="AI 榜"?"AI 资讯":n).Distinct().ToList();
            if(s.Library.View=="榜单")s.Library.View="精简";
            s.Items.RemoveAll(Editorial.Signal);
            s.Library.Version=4;s.UpgradeFeeds=File.Exists(file);
        }
        return s;
    }
    public class Config {
        public List<Provider> Providers;
        public Dictionary<string,string> Routes;
        public string DefaultId;
    }
    public Dictionary<string,long[]> Usage=new Dictionary<string,long[]>();
    string ConfigData(){
        var js=Json();
        var data=js.Deserialize<Dictionary<string,object>>(js.Serialize(new Config{Providers=Providers,Routes=Routes,DefaultId=DefaultId}));
        foreach(var entry in (System.Collections.IEnumerable)data["Providers"]){
            var row=(Dictionary<string,object>)entry;
            foreach(var k in new[]{"InTokens","OutTokens","SearchCount"})row.Remove(k);
        }
        return js.Serialize(data);
    }
    public Studio ShallowCopy(){return (Studio)MemberwiseClone();}
    public void WriteConfig(string root){
        if(configSnapshot==null){Write(root);return;}
        if(!File.Exists(Lookup(root,WorkFile))||!File.Exists(Lookup(root,ConfigFile)))throw new IOException("原始数据缺失。请检查磁盘或备份。");
        SaveConfig(root);
    }
    void SaveConfig(string root){
        var config=ConfigData();
        if(configSnapshot!=config){
            Atomic(Lookup(root,ConfigFile),config);
            configSnapshot=config;
        }
    }
    public void Write(string root){
        Directory.CreateDirectory(root);
        if(configSnapshot!=null&&(!File.Exists(Lookup(root,WorkFile))||!File.Exists(Lookup(root,ConfigFile))))throw new IOException("原始数据缺失。请检查磁盘或备份。");
        Usage=Providers.ToDictionary(x=>x.Id,x=>new[]{x.InTokens,x.OutTokens,x.SearchCount});
        Library.Version=4;var snapshot=new {Library,Focus,Keywords,Feeds,Last,Health,SelectedTask,HideIntro,CompactNav,Minutes,Unread,DanceFeed,AiFeed,Scheduled,Web,Structured,WatchOnline,Profiles,FreshIds,FreshProfiles,Items,Turns,Ideas,Usage};
        var json=Json().Serialize(snapshot);
        Atomic(Lookup(root,WorkFile),json);
        SaveConfig(root);
    }
    public static string Stamp(){return DateTime.Now.ToString("yyyy-MM-dd HH:mm");}
    public static string Cut(string s,int max=300){
        s=s??"";if(s.Length<=max)return s;
        return s.Substring(0,max-(char.IsHighSurrogate(s[max-1])?1:0))+"…";
    }
    public static bool Has(string s,string alternatives){
        return Regex.IsMatch(s??"",alternatives,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public static string Public(string address){
        Uri u;if(string.IsNullOrWhiteSpace(address)||!Uri.TryCreate(address.Trim(),UriKind.Absolute,out u)||!string.IsNullOrEmpty(u.UserInfo)||
            (u.Scheme!="https"&&u.Scheme!="http")||u.IsLoopback||u.HostNameType!=UriHostNameType.Dns||!u.Host.Contains(".")||
            Has(u.Host,@"\.(internal|local|localhost|lan)$")||Has(u.Query,@"(token|secret|password|cookie|session|auth|api[_-]?key|signature|xsec_)[^&]*="))return "";
        return u.GetLeftPart(UriPartial.Query);
    }
    public static string Clean(string text){
        text=Regex.Replace(text??"", @"(?im)^.*(?:\bcookie\s*[:=]|set-cookie\s*:|authorization\s*:|bearer\s+\S+|密码\s*[:：=]|password\s*[:=]|api[_ -]?key\s*[:=]).*$","[已省略敏感字段]");
        text=Regex.Replace(text,@"(?i)\bsk-[A-Za-z0-9_-]{10,}","[已省略密钥]");
        return Regex.Replace(text,@"https?://[^\s，。<>]+",m=>Public(m.Value)==""?"[已省略私有地址]":m.Value);
    }
    public static List<string> Tokens(string text){
        var terms=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(Match m in Regex.Matches((text??"").ToLowerInvariant(),@"[a-z0-9][a-z0-9_+.\-]{1,27}|[\u4e00-\u9fff]{2,}")){
            string part=m.Value.Trim('.');
            if(part.Length<2)continue;
            if(part[0]<128){terms.Add(part);continue;}
            if(part.Length<=6)terms.Add(part);
            for(int i=0;i<part.Length-1;i++)terms.Add(part.Substring(i,2));
        }
        terms.ExceptWith(new[]{"账号","一个","今天","什么","内容","适合","最近","哪些","更新","帮我","发布","怎么","以及","推荐","热点","最新","资讯","现在","问题","我的","分享","寻找","对标","这个","分析","我们","用户","国内","国外","the","and","of","to","for","is","on","in","at","from"});
        return terms.OrderByDescending(x=>x.Length).Take(96).ToList();
    }
    public static string Expand(string raw){
        string s=raw??"";
        if(Has(s,@"人工智能|大模型|\bAI\b|OpenAI|GPT|DeepSeek|Claude|Gemini|LLM|模型发布"))s+=" AI 模型 人工智能";
        if(Has(s,"ChatGPT|GPT[- ]?[0-9]"))s+=" GPT";
        if(!Finance(s)&&Has(s,"额度|限额|配额|重置|quota|usage limit|reset"))s+=" 额度 配额 quota";
        if(Has(s,"视频|镜头|剪辑|video|影视"))s+=" 视频 video";
        if(Has(s,"编程|代码|coding|开发者|程序员|codex"))s+=" 代码 编程";
        return s;
    }
    static bool Finance(string s){return Has(s,"信贷|贷款|融资|上市|借款|银行|负债|IPO|股价|账款|市值|信用卡|授信");}
    public static int MatchScore(string subject,string target,out string why){
        return ScoreExpanded(Tokens(Expand(subject)),Expand(target).ToLowerInvariant(),out why);
    }
    public static int ScoreExpanded(List<string> terms,string expanded,out string why){
        if(terms.Count==0){why="";return 0;}
        var hits=terms.Where(t=>ContainsTerm(expanded,t)).Take(8).ToList();
        why=string.Join("、",hits.Take(4));return hits.Sum(x=>Math.Min(7,x.Length))+(hits.Count>0?3:0);
    }
    static bool Latin(char x){return x>='a'&&x<='z';}
    static bool ContainsTerm(string body,string term){
        int i=0;while((i=body.IndexOf(term,i,StringComparison.Ordinal))>=0){
            int end=i+term.Length;
            if(term[0]>=128||((i==0||!Latin(body[i-1]))&&(end==body.Length||!Latin(body[end]))))return true;
            i++;
        }return false;
    }
    public static int AccountScore(string subject,SourceItem news,out string reason){
        string title=news.Title,body=title+" "+news.Summary;
        bool billing=Has(subject,"额度|限额|配额|重置|订阅|教程|使用指南|quota");
        bool tech=Has(subject,"资讯|前沿|行业|科技|AI新闻|动态|大模型");
        bool ask=!Finance(title)&&Has(title,"额度|配额|用量|重置|限额|限流|订阅|免费版|使用上限|quota|usage limit|reset");
        bool model=Has(title,@"新模型|大模型|模型.*(上线|发布|更新|开源)|GPT.?[0-9]|Claude|Gemini|DeepSeek|\bLLM\b|人工智能|AI|OpenAI|ChatGPT");
        if(billing&&Finance(title)&&!Has(subject,"财经|股票|银行|金融|信贷")){reason="";return 0;}
        string bodyWhy;int score=MatchScore(subject,title,out reason)*2+MatchScore(subject,body,out bodyWhy)/3;
        if(reason=="")reason=bodyWhy;
        if(score==0)return 0;
        if(billing&&ask&&Has(title,"GPT|OpenAI|Codex")&&Has(subject,"GPT|OpenAI|Codex")){reason="产品用量规则";return score+80;}
        if(tech&&model&&!ask){reason="模型与行业动态";score+=34;}
        if(billing&&!ask&&!Has(title,"教程|指南|技巧|怎么|如何|实测|攻略|how to"))score/=4;
        if(score<6)return 0;
        return score;
    }
    public static bool Demand(string text){return Has(text,@"求助|求推荐|求教|红薯求助站|如何|有没有|怎么办|请问|为什么|能否|求解|问题|有谁|怎么|[?？]|\b(ask hn|help|how (to|do|can)|question|why (do|is))\b");}
    public static string Route(string text){
        if(Has(text,@"找.{0,10}(对标|竞品|博主|创作者|同类账号|相似账号)|对标(账号|推荐|搜索|名单)|同行有哪些|该学谁|参考谁|搜.{0,6}达人"))return "对标发现";
        if(Has(text,"(整理|保存|做|生成|建立).{0,12}(待发布|待发成片|待发).{0,6}选题卡"))return "选题推荐";
        if(Has(text,"改写|适配|改成|改为|完整文案|多平台|重写"))return "多平台改写";
        if(Has(text,"复盘|发布效果|涨粉|数据表现"))return "复盘";
        if(Has(text,"(拟|取|想|写|改|起|优化).{0,5}(标题|题目)|给这个选题.{0,6}标题"))return "标题生成";
        if(Has(text,"求助|需求|痛点|提问|评论区|问什么|用户在问|吐槽")&&!Has(text,"诊断|体检"))return "需求挖掘";
        if(Has(text,"热点|热搜|时事|动态|新闻|热点榜|趋势|更新了什么|适合哪个号|哪些账号|今日|这两天")&&!Has(text,"诊断|体检"))return "热点分析";
        if(Has(text,"(给|出|做|写|想|列|来|推荐|提炼|生成|提供).{0,16}选题|选题(和|与|及|、)标题|选题.{0,10}(每条|每个|附|搭配)")&&!Has(text,"诊断|体检"))return "选题推荐";
        if(Has(text,"转型|定位|冷启动|诊断|体检|账号画像|检测|新号|分析.{0,6}(账号|主页)"))return "账号诊断";
        if(Has(text,"标题|题目"))return "标题生成";
        if(Has(text,"选题|灵感|发什么|写什么|更什么|拍什么|方向|下一条|内容建议|下周|空白"))return "选题推荐";
        if(Has(text,"翻译|译成"))return "翻译";
        return "对话";
    }
 }
}
