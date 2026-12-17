using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Threading;
using System.IO;
namespace RxMedia {
 public class Discovery {
    public int Version;
    public bool Digests=true,Skills=true,XEnabled=true;
    public string XArea="全球",DownloadPath="";
    public List<CreatorWatch> Watches=new List<CreatorWatch>();
    public List<VideoRecord> Videos=new List<VideoRecord>();
    public string View="图文",Plan="卡片",Cache="",CacheId=Guid.NewGuid().ToString("N"),LastAuto="";
    public int Limit=512,Days=30,AutoCount=3;
    public bool Automatic=true,Charts=true;
    public List<string> Pins=new List<string>{"推荐","X 帖子","热门 Skill","精选文章","收藏夹"};
    public List<Signal> Signals=new List<Signal>();
    public List<Reading> Studies=new List<Reading>();
    public List<Bookmark> Stars=new List<Bookmark>();
    public Dictionary<string,string> Feeds=new Dictionary<string,string>();
    public int High;
 }
 public class Bookmark {public string Scope="",When="";public SourceItem Item;}
 public class Reading {
    public string Scope="",Key="",Basis="",When="",Model="",Why="",Cause="",Angle="",Topic="",Summary="";
    public SourceItem Item;
 }
 public class Signal {
    public string Scope="",Key="",Title="",Action="",When="",Author="",Platform="",Terms="";
    public int Value;
 }
 public class Fit {
    public SourceItem Item;
    public Entry Account;
    public string Reason="",Cause="",Angle="",Terms="";
    public bool Excluded,ReferenceOnly;
    public int Score,Topic,Proof,Time,Learned;
    public double Order;
 }
 public partial class Desk {
    Discovery lib {get{return state.Library;}}
    bool analyzing;
    string scopeOf(string id){return (id??"")+(state.Fresh(id)?"-fresh":"");}
    static string Who(SourceItem item){return !string.IsNullOrWhiteSpace(item.AuthorUrl)?item.AuthorUrl:item.Author.Trim()==""?"":Sources26.Platform(item)+" · "+item.Author.Trim();}
    static string IdOf(SourceItem item){return Sources26.Id(item);}
    bool Saved(SourceItem item,string id){return lib.Stars.Any(b=>b.Scope==scopeOf(id)&&IdOf(b.Item)==IdOf(item));}
    static bool IsHot(SourceItem i){return i.Rank>0||i.Heat>0;}
    static string Num(long n){return n<0?"":n>=100000000?(n/1e8).ToString("0.#")+"亿":n>=10000?(n/1e4).ToString("0.#")+"万":n.ToString("N0");}
    static string Figures(SourceItem i){
        var metrics=new[]{i.Heat,i.Views,i.Likes,i.Comments,i.Saves,i.Shares,i.Fans};
        var names=new[]{i.Metric==""?"热度":i.Metric,"播放","赞","评论","收藏","分享","粉丝"};
        return string.Join("   ",metrics.Select((n,k)=>n<0?"":Num(n)+" "+names[k]).Where(x=>x!=""));
    }
    static string Trend(SourceItem i){
        if(i.Rank<=0)return "";
        return "来源排名 #"+i.Rank+(i.PriorRank<=0?"":i.PriorRank==i.Rank?"  持平":i.PriorRank>i.Rank?"  ↑"+(i.PriorRank-i.Rank):"  ↓"+(i.Rank-i.PriorRank));
    }
    static double Age(SourceItem i){
        DateTime dt;return DateTime.TryParse(i.Date!=""?i.Date:i.Snapshot!=""?i.Snapshot:i.Found,out dt)?Math.Max(0,(DateTime.Now-dt).TotalHours):120;
    }
    static string DanceLine(SourceItem i){
        var t=i.Title;
        if(Studio.Has(t,@"hand dance|finger dance|手势舞"))return "手势舞 · 先核对手部动作是否适合半身构图";
        if(Studio.Has(t,@"slow|0\.5x|慢速"))return "慢速动作示范 · 适合拆分重拍和动作衔接";
        if(Studio.Has(t,"mirror|镜面"))return "镜面跟跳 · 适合核对左右手与动作顺序";
        if(Studio.Has(t,"tutorial|教学"))return "分步教学 · 适合挑选一个短动作练习";
        if(Studio.Has(t,"remix|混音"))return "混音编舞 · 适合比较同一首歌的节拍变化";
        if(Studio.Has(t,"challenge|挑战"))return "舞蹈挑战 · 先核对参与规则和标志动作";
        if(Studio.Has(t,"choreography|编舞"))return "舞室编舞 · 可参考选曲和起拍，先核对动作幅度";
        return "舞蹈视频 · 先看原片，再判断能否改成手势动作";
    }
    static string Abstract(SourceItem i){
        if(i.Channel=="dance-public"){
            var track=Regex.Split(i.Title,@"(?i)\s+/\s+|\s+(?:0\.\dx|mirror|dance trend|dance challenge|choreography|tutorial|#)")[0].Trim();
            return "《"+Studio.Cut(track,65)+"》"+DanceLine(i).Split('·')[0].Trim()+"。";
        }
        string s=Regex.Replace(i.Summary??"",@"\s+"," ").Trim();
        if(s!=""&&s!=i.Title)return Studio.Cut(s,320);
        if(i.Channel=="dy-chart")return "抖音热搜词，打开原平台可查看相关作品。热度是话题数据。";
        if(i.Channel=="dance-public")return "舞蹈频道发布的视频。来源没有提供更多简介，点开原视频核对动作和节奏。";
        return "来源仅提供标题。打开原文了解完整内容。";
    }
    string Basis(string id){
        var p=state.P(id);
        return Photos.Hash(p.Position+"|"+p.Material+"|"+string.Join("|",state.Ideas.Where(i=>i.Scope==id&&i.Fresh==state.Fresh(id)&&i.State=="已发布").Take(8).Select(i=>i.Title+i.Outcome)));
    }
    Reading Study(string id,SourceItem item){
        var key=IdOf(item);var value=lib.Studies.FirstOrDefault(x=>x.Scope==scopeOf(id)&&x.Key==key);
        return value!=null&&value.Basis==Basis(id)?value:null;
    }
    static string Words(SourceItem item){return string.Join(" ",Studio.Tokens(item.Title+" "+item.Category).Take(18));}
    bool Hidden(SourceItem i,string id){
        string owner=Who(i),scope=scopeOf(id);
        return i.Ignored||lib.Signals.Any(s=>s.Scope==scope&&(s.Action=="屏蔽作者"&&owner!=""&&s.Author==owner||s.Key==IdOf(i)&&(s.Action=="不感兴趣"||s.Action=="推荐错账号")));
    }
    class Taste {
        public string Subject; public Entry Account;public bool Dance;public string Avoid;
        public List<Signal> Signals; public List<Idea> Work;
        public Dictionary<string,Reading> Reviews;
    }
    Taste Preferences(Entry a){
        string id=a==null?"":a.Id;
        string profile=Subject(id);string basis=Basis(id);
        string avoid=string.Join(" ",Regex.Matches(profile,@"(?:不做|不发|不要|排除|拒绝|避免|不参考|不涉及|不考虑|避开)[^。！？\n；;]{1,80}").Cast<Match>().Select(m=>m.Value));
        string positive=Regex.Replace(profile,@"(?:不做|不发|不要|排除|拒绝|避免|不参考|不涉及|不考虑|避开)[^。！？\n；;]{1,80}"," ");
        return new Taste{Account=a,Subject=positive,Avoid=avoid,Dance=Dance(state.P(id)),Signals=lib.Signals.Where(x=>x.Scope==scopeOf(id)).ToList(),
            Reviews=lib.Studies.Where(r=>r.Scope==scopeOf(id)&&r.Key!=""&&r.Basis==basis).GroupBy(r=>r.Key).ToDictionary(g=>g.Key,g=>g.First()),
            Work=state.Ideas.Where(i=>i.Scope==id&&i.Fresh==state.Fresh(id)&&i.State=="已发布").Take(12).ToList()};
    }
    static string Conflict(string avoid,SourceItem item){
        if(string.IsNullOrWhiteSpace(avoid))return "";
        string title=item.Title+" "+item.Category;
        string[] cases={"教程|教学|教程类|tutorial|how to|教学版|分步讲解","短剧|剧情|skit","带货|直播卖货","财经|股票|金融","资讯|新闻|news","测评|评测|review","游戏|电竞|gaming","美妆|彩妆|makeup","舞蹈|跳舞|手势舞|dance","广告|推广|sponsored"};
        foreach(var category in cases)if(Studio.Has(avoid,category)&&Studio.Has(title,category))return category.Split('|')[0];
        return "";
    }
    static bool Rejected(Reading r){return r!=null&&Studio.Has(r.Why,"不匹配|基本不符|方向不符|匹配度(很低|较低|低)|不适合该账号|不建议参考|关联很弱|与定位不符|方向不同|明显不符|方向相悖");}
    static bool Strong(Fit f){
        return !f.Excluded&&!f.ReferenceOnly&&f.Topic>=38&&(f.Score>=60||f.Score>=52&&f.Time>=5&&f.Item.Channel=="dance-public"&&(f.Item.Cover!=""||f.Item.Preview!="")&&Studio.Has(f.Item.Title,"choreography|编舞|手势舞|dance cover|舞挑战|dance trend"));
    }
    Fit Evaluate(SourceItem i,Taste t){
        string terms;int raw=Studio.AccountScore(t.Subject,i,out terms);
        if(t.Dance&&DanceItem(i)){
            bool hand=Studio.Has(i.Title,"手势舞|finger dance|hand dance");
            bool mirror=Studio.Has(i.Title,"mirror|tutorial|镜面");
            raw=Math.Max(raw,hand?42:mirror?25:i.Channel=="dance-public"?23:28);
            terms=hand?"手势舞":mirror?"动作拆解":"舞蹈表演";
        }
        if(t.Dance&&!DanceItem(i)&&!Editorial.IsSkill(i)){raw=0;terms="";}
        if(i.Channel.Contains("resets")&&!Studio.Has(t.Subject,Regex.Escape(i.Channel.Split('/')[0].Split('-')[0])))raw=0;
        string platform=Sources26.Platform(i),artist=Who(i);
        int learned=0;string feedback="";
        string words=i.Title+" "+i.Category;
        foreach(var v in t.Signals){
            bool same=v.Key==IdOf(i),author=artist!=""&&v.Author==artist;
            if(v.Action=="屏蔽作者")continue;
            int change=same?v.Value*2:author?v.Value:v.Terms.Split(' ').Any(w=>w.Length>=2&&words.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0)?v.Value:0;
            if(change!=0){learned+=change;feedback=v.Action;}
        }
        var f=new Fit{Item=i,Account=t.Account,Terms=terms,Topic=raw<=0?0:Math.Min(66,23+raw),Learned=Math.Max(-20,Math.Min(12,learned))};
        f.Proof=(i.Rank>0?7:0)+(i.Views>0||i.Heat>0?4:0)+(i.Summary.Length>20?3:0);
        f.Time=Age(i)<=24?8:Age(i)<=72?5:Age(i)<=168?2:0;
        f.Score=Math.Max(0,Math.Min(100,f.Topic+f.Learned+f.Proof+f.Time));
        f.Order=f.Score+Math.Max(0,5-Age(i)/6)+(i.Rank>0?3.0/i.Rank:0);
        f.Reason=(raw==0?(t.Account==null?"尚未匹配具体账号":"与定位暂无明确交集"):"匹配「"+Studio.Cut(terms,23)+"」")+
            (f.Learned!=0?" · "+feedback+(f.Learned>0?"加权":"降权"):i.Related!=""?"":i.Rank>0?" · 近期热门作品":i.Channel=="dance-public"?" · 可参考舞种和选曲":f.Time>=5?" · 近期更新":"");
        f.Cause=(i.Rank>0?"来源排名第 "+i.Rank+"。":"")+(i.PriorRank>i.Rank&&i.Rank>0?"较上次上升 "+(i.PriorRank-i.Rank)+" 位。":"")+
            (i.Views>0&&i.Likes>=0?"赞播比约 "+(100.0*i.Likes/i.Views).ToString("0.0")+"%，不能代表完播或转化。":i.Heat>0?"来源给出的"+i.Metric+"为 "+Num(i.Heat)+"，不能据此推断单条视频播放量。":"缺少可对比的互动数据，目前无法确认走红原因。");
        var related=t.Work.FirstOrDefault(x=>Studio.MatchScore(x.Title,words,out terms)>=8);
        string anchor=related!=null?"与已发《"+Studio.Cut(related.Title,18)+"》相近，":t.Work.Count>0?"对比已发《"+Studio.Cut(t.Work[0].Title,18)+"》，":"暂时缺少已发作品记录。";
        f.Angle=anchor+(t.Dance?"保留自己的辨识点，只换开场动作或音乐重拍，用下一条作品验证。":Studio.Demand(words)?"用真实提问开场，演示一件能验证的解决方法。":related!=null?"先核对原文有什么新变化，再补充上次没覆盖的场景。":"选一个具体使用场景，给出你能验证的结果。");
        if(t.Dance&&i.Channel=="dance-public"){
            var line=DanceLine(i);
            var check=line.Split('·').Last().Trim();
            f.Reason="匹配「"+f.Terms+"」 · "+check;
            f.Angle=anchor+check+"。"+(Studio.Has(i.Title,"mirror|slow")?"取最有辨识度的一拍，换成自己的手势再试。":"只选一小段适合半身构图的节奏，不照搬整段编舞。");
        }
        var source=i.Title+" "+i.Identity;
        Reading review;t.Reviews.TryGetValue(IdOf(i),out review);
        bool solo=t.Dance&&Studio.Has(t.Subject,"单人|独舞|单独出镜");
        bool group=solo&&Studio.Has(source,"group of|children|kids|duet|多人|双人|群舞|齐舞|团舞|儿童|小学生");
        bool workshop=t.Dance&&Studio.Has(t.Avoid,"教学|教程")&&Studio.Has(source,"instructor|master class|workshop|舞蹈课|课程");
        if(group||workshop||Rejected(review)){
            f.ReferenceOnly=true;f.Topic=0;f.Score=Math.Max(0,f.Proof+f.Time+f.Learned);f.Order=-2;
            f.Reason=group?"与单人表演定位不符":workshop?"课程类素材，仅供选曲参考":"模型判断与账号定位关联较弱";
        }else if(t.Dance&&i.Channel=="x-index"&&!Studio.Has(source,"hand dance|finger dance|手势舞|对口型")){
            f.Topic=Math.Min(f.Topic,28);f.Score=Math.Max(0,f.Topic+f.Proof+f.Time+f.Learned);f.Order=f.Score;
            f.Reason="仅有挑战帖摘录，尚未核对动作与画面";
        }
        string conflict=Conflict(t.Avoid,i);
        if(conflict!=""){
            f.Excluded=true;f.Topic=0;f.Learned=Math.Min(0,f.Learned);f.Score=Math.Max(0,f.Proof+f.Time+f.Learned);f.Order=-1;
            f.Reason="账号已排除「"+conflict+"」，不进入个性推荐";
        }
        return f;
    }
    Fit Best(SourceItem i,List<Taste> profiles){
        return profiles.Select(t=>Evaluate(i,t)).OrderBy(f=>f.Excluded).ThenByDescending(f=>f.Score).First();
    }
    List<Taste> Tastes(){
        if(Selected()!=null)return new List<Taste>{Preferences(Selected())};
        var list=Accounts().Select(Preferences).ToList();if(list.Count==0)list.Add(Preferences(null));return list;
    }
    void Teach(string id,SourceItem item,string action,int value){
        string scope=scopeOf(id);string key=IdOf(item);
        lib.Signals.RemoveAll(x=>x.Scope==scope&&x.Key==key&&(x.Action==action||new[]{"感兴趣","减少此类","不感兴趣","推荐错账号"}.Contains(action)&&new[]{"感兴趣","减少此类","不感兴趣","推荐错账号"}.Contains(x.Action)));
        if(value!=0)lib.Signals.Insert(0,new Signal{Scope=scope,Action=action,Key=key,Title=Studio.Cut(item.Title,90),Terms=Words(item),When=Studio.Stamp(),Platform=Sources26.Platform(item),Author=Who(item),Value=value});
        foreach(var old in lib.Signals.Where(x=>x.Scope==scope&&x.Action!="屏蔽作者").Skip(300).ToList())lib.Signals.Remove(old);
    }
    void React(SourceItem item,string id,string action){
        if(id==""&&action!="收藏"){Toast("请先选择账号，反馈只用于这个账号。");return;}
        var prior=lib.Signals.ToList();var stars=lib.Stars.ToList();bool ignored=item.Ignored;
        if(action=="收藏"){
            bool old=Saved(item,id);
            if(old)lib.Stars.RemoveAll(x=>x.Scope==scopeOf(id)&&IdOf(x.Item)==IdOf(item));
            else lib.Stars.Insert(0,new Bookmark{Scope=scopeOf(id),When=Studio.Stamp(),Item=item});
            Teach(id,item,action,old?0:4);
        }else if(action=="恢复显示"){
            item.Ignored=false;lib.Signals.RemoveAll(x=>x.Scope==scopeOf(id)&&(x.Key==IdOf(item)&&x.Value<0||x.Action=="屏蔽作者"&&x.Author==Who(item)));
        }else Teach(id,item,action,action=="感兴趣"?5:action=="减少此类"?-4:-10);
        if(!Persist()){lib.Signals=prior;lib.Stars=stars;item.Ignored=ignored;return;}
        if(action=="收藏"&&Saved(item,id))ArchivePhoto(item);
        KeepPage();Toast(action=="收藏"?(Saved(item,id)?"已加入收藏夹":"已取消收藏"):"已更新当前账号偏好");
    }
    void Tuning(){
        if(Selected()==null){Toast("请在上方选择一个账号，查看它的独立偏好。");return;}
        var id=scopeOf(state.Focus);var s=new Sheet(this,"推荐偏好 · "+Selected().Name,"匹配分会结合账号定位、来源依据、时效和操作反馈。仅在当前账号与画像模式生效。",575);
        var data=lib.Signals.Where(x=>x.Scope==id).ToList();
        s.Info("如何计算","定位相关度最高 66 分，热度与互动等依据最高 14 分，时效最高 8 分。近期操作调整 −20 至 +12 分。分数只用于排序，不预测播放量。");
        s.Label("已记录 "+data.Count+" 条反馈");
        if(data.Count==0)Add(s.Body,Para("收藏、加入选题、评价发布效果或在详情中反馈后，这里就会出现记录。"));
        foreach(var v in data)Add(s.Body,M(Para(v.Action+"  ·  "+v.Platform+"   "+Studio.Cut(v.Title,38)+"   "+v.When),0,6));
        Add(s.Buttons,Small("重置本账号偏好",()=>{
            if(MessageBox.Show(s,"清空这个账号当前方向的推荐反馈和屏蔽记录？收藏、选题、定位和发布记录都会保留。","重置推荐偏好",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            lib.Signals.RemoveAll(x=>x.Scope==id);if(!Persist()){lib.Signals.AddRange(data);s.Fail("未能保存。");return;}s.Close();KeepPage();
        })).HorizontalAlignment=HorizontalAlignment.Left;
        s.OnlyClose();s.ShowDialog();
    }
 }
}
