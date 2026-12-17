using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;
namespace RxMedia {
 public static class TrendsX {
    public static readonly string[] Regions={"全球","美国","日本","英国","韩国","印度","加拿大"};
    static string[] areas={"","united-states/","japan/","united-kingdom/","korea/","india/","canada/"};
    public static string Name(string area){return "X · "+area+"趋势";}
    static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=2200000};
    public static Batch Parse(string html,string area){
        var b=new Batch{Channel="x-chart",Name=Name(area)};
        int pos=html.IndexOf("id=\"trends\"",StringComparison.Ordinal);
        if(pos<0){b.Error="来源未提供当前趋势";return b;}
        html=html.Substring(pos);int end=html.IndexOf("</table>");if(end>=0)html=html.Substring(0,end);
        foreach(Match m in Regex.Matches(html,@"(?is)<tr\b[^>]*>.*?</tr>")){
            int rank;if(!int.TryParse(Regex.Match(m.Value,@"class=""pos"">(\d+)").Groups[1].Value,out rank))continue;
            string word=Radar.Plain(Regex.Match(m.Value,@"(?is)<td class=""main""><a [^>]*>(.*?)</a>").Groups[1].Value,145);
            if(word=="")continue;
            string count=Radar.Plain(Regex.Match(m.Value,@"(?is)<span class=""small text-muted"">(.*?)</span>").Groups[1].Value,45);
            count=Regex.Replace(count,@"(?i)\s*(tweets|posts)\b"," 条推文").Replace("Under ","少于 ");
            string now=Studio.Stamp();
            b.Rows.Add(new SourceItem{Channel="x-chart",Source=b.Name,Category="话题",Title=word,Rank=rank,Snapshot=now,Seen=now,Found=now,
                Url="https://x.com/search?q="+Uri.EscapeDataString(word)+"&src=typed_query",
                Story="https://getdaytrends.com/"+areas[Math.Max(0,Array.IndexOf(Regions,area))],
                Summary="X "+area+"趋势"+(count==""?"":" · "+count)+"。GetDayTrends 公开榜单，点击查看相关帖子。"});
        }
        if(b.Rows.Count==0)b.Error="趋势暂不可用";return b;
    }
    public static async Task<Batch> Get(string area,CancellationToken t){
        try{
            using(var result=await client.GetAsync("https://getdaytrends.com/"+areas[Math.Max(0,Array.IndexOf(Regions,area))],t).ConfigureAwait(false)){
                result.EnsureSuccessStatusCode();return Parse(Encoding.UTF8.GetString(await result.Content.ReadAsByteArrayAsync().ConfigureAwait(false)),area);
            }
        }catch(Exception e){t.ThrowIfCancellationRequested();return new Batch{Name=Name(area),Channel="x-chart",Error=Radar.Failure(e)};}
    }
 }
 public class CreatorWatch {
    public string Scope="",Name="",Home="",Rss="",Last="",Status="";
    public bool Enabled=true,Ready,Linked;
    public List<string> Known=new List<string>(),Unread=new List<string>();
    public List<SourceItem> Posts=new List<SourceItem>();
    public static string AutoFeed(string home){
        var match=Regex.Match(home,@"^https?://(?:www\.)?youtube\.com/channel/(UC[\w-]{22})(?:/|$)",RegexOptions.IgnoreCase);
        return match.Success?"https://www.youtube.com/feeds/videos.xml?channel_id="+match.Groups[1].Value:"";
    }
    public bool Matches(SourceItem item){
        if(item.AuthorUrl!="")return string.Equals(item.AuthorUrl.TrimEnd('/'),Home.TrimEnd('/'),StringComparison.Ordinal);
        return Name!=""&&item.Author==Name&&Sources26.Platform(item)==Sources26.Platform(new SourceItem{Url=Home});
    }
    public int Process(IEnumerable<SourceItem> posts,bool established){
        if(!Enabled)return 0;
        var latest=posts.Where(i=>i.Url!=""&&i.Url!=Home&&!Editorial.Signal(i)).GroupBy(Sources26.Id).Select(g=>g.First()).OrderByDescending(i=>i.Date).Take(24).ToList();
        var keys=latest.Select(Sources26.Id).ToList();
        var fresh=keys.Except(Known).ToList();
        if(Ready)Unread=Unread.Concat(fresh).Distinct().ToList();else fresh.Clear();
        Known=keys.Concat(Known).Distinct().Take(450).ToList();
        Posts=latest.Concat(Posts).GroupBy(Sources26.Id).Select(x=>x.First()).OrderByDescending(x=>x.Date).Take(60).ToList();
        Unread=Unread.Where(k=>Posts.Any(post=>Sources26.Id(post)==k)).ToList();
        if(established||latest.Count>0)Ready=true;
        Last=Studio.Stamp();return fresh.Count;
    }
 }
 public partial class Desk {
    bool unreadOnly;
    bool LiveWatch(CreatorWatch w){
        return book.Accounts.Any(a=>!a.Archived&&scopeOf(a.Id)==w.Scope&&(!w.Linked||state.P(a.Id).Accepted.Any(p=>p.Url.TrimEnd('/')==w.Home)));
    }
    List<CreatorWatch> WatchList(){return lib.Watches.Where(w=>LiveWatch(w)&&(state.Focus==""||w.Scope==scopeOf(state.Focus))).ToList();}
    int WatchUnread(){return lib.Watches.Where(w=>w.Enabled&&LiveWatch(w)).Sum(w=>w.Unread.Count);}
    void SyncWatches(){
        foreach(var a in Accounts()){
            var scope=scopeOf(a.Id);
            foreach(var peer in state.P(a.Id).Accepted.Where(p=>Radar.IsCreator(p.Url))){
                string home=peer.Url.TrimEnd('/');
                if(!lib.Watches.Any(x=>x.Scope==scope&&x.Home==home))
                    lib.Watches.Add(new CreatorWatch{Scope=scope,Name=peer.Name,Home=home,Rss=CreatorWatch.AutoFeed(home),Linked=true});
            }
        }
    }
    async Task<Dictionary<string,Batch>> GetWatchFeeds(CancellationToken token){
        var urls=lib.Watches.Where(w=>w.Enabled&&w.Rss!=""&&LiveWatch(w)).Select(w=>w.Rss).Distinct().Where(u=>!DanceChannels.Any(k=>state.DanceFeed&&Accounts().Any(a=>Dance(state.P(a.Id)))&&u=="https://www.youtube.com/feeds/videos.xml?channel_id="+k.Value)).ToArray();
        var result=new Dictionary<string,Batch>();
        for(int k=0;k<urls.Length;k+=25){
            var group=urls.Skip(k).Take(25).ToArray();
            var list=await Radar.Pull(string.Join("\n",group.Select((v,j)=>"订阅"+j+" "+v)),token);
            for(int j=0;j<Math.Min(group.Length,list.Length);j++)result[group[j]]=list[j];
        }
        return result;
    }
    void CheckWatches(Dictionary<string,Batch> data,Batch[] batches){
        var notices=new List<string>();
        foreach(var w in lib.Watches.Where(z=>z.Enabled&&LiveWatch(z))){
            Batch b=null;
            if(w.Rss!=""&&!data.TryGetValue(w.Rss,out b)){
                var k=DanceChannels.FirstOrDefault(kv=>w.Rss.EndsWith("channel_id="+kv.Value));
                if(k.Key!=null)b=batches.FirstOrDefault(x=>x.Name==k.Key);
            }
            var related=batches.Where(x=>x.Error=="").SelectMany(g=>g.Rows).Where(w.Matches).ToList();
            if(b!=null&&b.Error=="")related.AddRange(b.Rows);
            int fresh=w.Process(related,b!=null&&b.Error=="");
            w.Status=b!=null&&b.Error!=""?"订阅未更新 · "+b.Error:b==null?"在已接入来源和手动导入中匹配":"已同步作者订阅";
            if(fresh>0)notices.Add(w.Name+" +"+fresh);
        }
        if(notices.Count>0)Toast("对标更新  ·  "+string.Join("，",notices.Take(4))+"。点左栏「对标动态」查看。");
    }
    void CheckImports(List<SourceItem> items){
        SyncWatches();
        foreach(var w in WatchList().Where(z=>z.Enabled)){
            var hits=items.Where(w.Matches).ToList();if(hits.Count>0)w.Process(hits,true);
        }
        Persist();Draw();
    }
    void ShowWatch(){
        SyncWatches();unreadOnly=false;searchNews="";siteFilter="全部平台";sectorFilter="全部行业";takeNews=15;radarFilter="对标动态";Go("radar");
    }
    void WatchEditor(Window owner,string id,string title,string home){
        if(id==""){Toast("请在右上角选择要接收提醒的运营账号。");return;}
        string scope=scopeOf(id);home=home.TrimEnd('/');
        var existing=lib.Watches.FirstOrDefault(v=>v.Scope==scope&&v.Home==home);
        var s=new Sheet(owner,"对标更新提醒","只跟踪公开更新。开启提醒不会授权创作助手参考该账号。",560);
        s.Label("创作者名称");var name=A11y(Field(s.Body,title,38,90),"创作者名称");
        s.Label("公开主页");var url=A11y(Field(s.Body,home,38,1024),"对标主页");url.IsReadOnly=existing!=null;
        s.Label("作者 RSS / Atom 链接（可选）");
        var feed=A11y(Field(s.Body,existing==null?CreatorWatch.AutoFeed(home):existing.Rss,38,1400),"对标订阅");
        url.TextChanged+=(a,b)=>{var value=CreatorWatch.AutoFeed(url.Text.Trim());if(feed.Text==""||feed.Text.StartsWith("https://www.youtube.com/feeds/videos.xml?channel_id="))feed.Text=value;};
        s.Info("提醒范围","YouTube 的 /channel/UC… 主页可自动生成订阅。其他主页没有订阅时，只能从已启用的数据源与手动导入中识别作者，无法保证发现全部新作。首次同步仅建立基线。");
        var enabled=Check(s.Body,"有新作品时在工作台内提醒",existing==null||existing.Enabled);
        s.ActionBar("保存提醒",()=>{
            string path=Studio.Public(url.Text.Trim()).TrimEnd('/'),rss=Studio.Public(feed.Text.Trim());
            if(!Radar.IsCreator(path)||name.Text.Trim()==""){s.Fail("请填写作者名称和创作者公开主页。");return;}
            if(feed.Text.Trim()!=""&&rss==""){s.Fail("订阅地址无效。");return;}
            var old=lib.Watches.FirstOrDefault(x=>x.Scope==scope&&x.Home==path);
            var w=old==null?new CreatorWatch{Scope=scope,Home=path}:Studio.Json().Deserialize<CreatorWatch>(Studio.Json().Serialize(old));
            if(w.Rss!=rss||!w.Enabled){w.Ready=false;w.Unread.Clear();w.Known.Clear();w.Posts.Clear();}
            w.Name=Studio.Clean(name.Text.Trim());w.Rss=rss;w.Enabled=enabled.IsChecked==true;
            if(old!=null)lib.Watches.Remove(old);lib.Watches.Add(w);
            if(!Persist()){lib.Watches.Remove(w);if(old!=null)lib.Watches.Add(old);s.Fail("保存失败，请检查磁盘。");return;}
            s.Close();Draw();Toast("已保存，下一轮刷新时同步。");
        });s.ShowDialog();
    }
    void ManageWatches(){
        if(Selected()==null){Toast("先在右上角选择一个运营账号。");return;}
        SyncWatches();
        var s=new Sheet(this,"更新提醒 · "+Selected().Name,"随热点一起刷新。首次记录已有作品，以后只提醒新增内容。暂停时保留历史。",606);
        var list=Add(s.Body,Stack());Action show=null;
        show=()=>{
            list.Children.Clear();
            foreach(var w in WatchList()){
                var p=Stack();var line=Add(p,GridOf("*,Auto"));Add(line,Txt(w.Name+"  ·  "+(w.Enabled?"已开启":"已暂停"),14,Ink,true));
                Add(line,Small("编辑提醒",()=>{WatchEditor(s,state.Focus,w.Name,w.Home);show();}),1);
                Add(p,Para((w.Last==""?"等待首次同步":w.Last)+"  ·  "+(w.Status!=""?w.Status:w.Rss==""?"匹配现有来源":"作者订阅")+(w.Unread.Count>0?"  ·  "+w.Unread.Count+" 条未读":""),12));
                Card(list,M(p,14,10,14,11));
            }
            if(list.Children.Count==0)Add(list,M(Para("可直接添加主页，或在对标候选旁点「更新提醒」。已选作参考的账号也会出现在这里。"),0,18));
        };show();
        Add(s.Buttons,Soft("＋ 添加提醒",()=>{WatchEditor(s,state.Focus,"","");show();})).HorizontalAlignment=HorizontalAlignment.Left;
        s.OnlyClose();s.ShowDialog();Draw();RenderWork();
    }
    void WatchBar(Panel group){
        var watches=WatchList();int n=watches.Where(w=>w.Enabled).Sum(w=>w.Unread.Count);
        var row=Add(group,M(new WrapPanel(),0,5));
        Add(row,Small("管理提醒 · "+watches.Count,ManageWatches));
        Add(row,Segment("仅看未读 "+n,unreadOnly,()=>{unreadOnly=!unreadOnly;RenderWork();}));
        if(n!=0)Add(row,Small("全部标为已读",()=>{
            foreach(var w in watches.Where(x=>x.Enabled))w.Unread.Clear();
            unreadOnly=false;Persist();Draw();RenderWork();
        }));
        if(state.Focus!=""&&n==0&&WatchUnread()>0)Add(row,Small("其他账号有更新",()=>SwitchFocus("")));
    }
    bool IsUpdate(SourceItem item){return WatchList().Any(w=>w.Enabled&&w.Unread.Contains(IdOf(item)));}

 }
}
