using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Media;
using System.Threading.Tasks;
using System.IO;
using System.Threading;
using System.Text.RegularExpressions;
namespace RxMedia {
 public partial class Desk {
    static string[] Views={"图文","瀑布流","精简"};
    static string[] Kinds={"推荐","X 帖子","热门 Skill","最新","精选文章","精选视频","行业热点","飙升热点","潜力爆款","低粉爆款","求助","热门音乐","热门话题","海外趋势","对标动态","更新提醒","关注","收藏夹","AI 资讯","额度","已忽略"};
    string siteFilter="全部平台",sectorFilter="全部行业";
    int takeNews=15;
    TextBlock feedLine;
    Button freshItems;
    ScrollViewer readingScroll;
    string shownCount="";
    Button Segment(string name,bool selected,Action act){
        var btn=Btn(name,act,selected?"#E3EFFF":"Transparent",selected?"#075FD2":"#586677");
        btn.Padding=new Thickness(10,6,10,6);btn.FontSize=13;btn.Margin=new Thickness(0,0,2,0);
        if(selected)btn.FontWeight=FontWeights.SemiBold;
        return btn;
    }
    void KeepPage(){
        var old=readingScroll;double y=old==null?0:old.VerticalOffset;
        RenderWork();var next=readingScroll;
        if(next!=null)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>next.ScrollToVerticalOffset(y)));
    }
    void ProgressLine(string text){
        if(section=="radar"&&feedLine!=null)feedLine.Text=SummaryLine(text);
    }
    string SummaryLine(string msg){
        return (state.Scheduled?"每 "+state.Minutes+" 分钟":"手动更新")+"  ·  "+(state.Last==""?"尚未抓取":state.Last)+"  ·  "+(msg==""?shownCount:msg);
    }
    void RefreshFinished(int count){
        if(section!="radar"){if(count>0)Toast("热点发现 · 新增 "+count+" 条，点击左栏查看。");return;}
        if(readingScroll!=null&&readingScroll.VerticalOffset<1&&reader==null&&searchNews==""&&state.Items.Count>0&&newsSearch!=null&&!newsSearch.IsKeyboardFocusWithin){RenderWork();return;}
        if(freshItems!=null){freshItems.Content=count>0?"查看 "+count+" 条更新":"查看更新";freshItems.Visibility=Visibility.Visible;}
    }
    void FeedReport(){
        var s=new Sheet(this,"来源状态","时间为最近一次检查。暂不可用的来源保留上一次的可用内容。",580);
        if(lib.Feeds.Count==0)s.Info("上次记录",state.Health==""?"还没有刷新记录。":state.Health);
        foreach(var v in lib.Feeds){
            var line=Add(s.Body,M(GridOf("*,Auto"),0,7));Add(line,Txt(v.Key,14,Ink,true));Add(line,Txt(v.Value,13,v.Value.EndsWith("条")?Green:"#A66519"),1);
        }
        s.Info("智能分析",lib.Automatic?(lib.LastAuto==""?"符合条件的新内容将在刷新后分析。":lib.LastAuto):"已关闭自动分析，可在详情里手动运行。");
        s.Info("筛选依据","用热门话题寻找具体文章和作品，优先展示与所选账号相关的内容。各平台热度单位不同。");
        Add(s.Buttons,Small("管理订阅",()=>{s.Close();Sources(this);KeepPage();})).HorizontalAlignment=HorizontalAlignment.Left;
        s.OnlyClose();s.ShowDialog();
    }
    void PinPage(){
        var s=new Sheet(this,"固定栏目","选择常用栏目，其余仍可在「更多」中找到。",510);
        var choices=Add(s.Body,new WrapPanel());
        var boxes=Kinds.Select(x=>Check(choices,x,lib.Pins.Contains(x))).ToList();
        foreach(var c in boxes)c.Width=132;
        s.ActionBar("保存",()=>{
            var pins=boxes.Where(x=>x.IsChecked==true).Select(x=>x.Content.ToString()).ToList();
            if(pins.Count<1||pins.Count>5){s.Fail("请选择 1 至 5 个常用栏目。");return;}
            var prior=lib.Pins;lib.Pins=pins;if(!Persist()){lib.Pins=prior;s.Fail("没有保存，请重试。");return;}s.Close();RenderWork();
        });s.ShowDialog();
    }
    void PopupList(Button b,IEnumerable<string> labels,Action<string> select){
        var menu=new ContextMenu{PlacementTarget=b,Placement=PlacementMode.Bottom,MaxHeight=460};
        foreach(string value in labels){
            var item=new MenuItem{Header=value,Padding=new Thickness(10,5,15,5)};
            item.Click+=(x,y)=>select(value);menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    void SetKind(string kind){
        unreadOnly=false;radarFilter=kind;siteFilter="全部平台";sectorFilter="全部行业";searchNews="";takeNews=15;Draw();RenderWork();
    }
    void Extras(Button b){
        var options=Kinds.Where(x=>!lib.Pins.Contains(x)).Concat(new[]{"自定义固定栏目","推荐偏好","导入作品","订阅设置","图片缓存"});
        PopupList(b,options,x=>{
            if(x=="自定义固定栏目")PinPage();else if(x=="推荐偏好")Tuning();else if(x=="导入作品")ImportWorks();
            else if(x=="订阅设置"){Sources(this);KeepPage();}else if(x=="图片缓存")PictureSettings(this);else SetKind(x);
        });
    }
    bool ActiveStar(Bookmark b){
        return state.Focus!=""?b.Scope==scopeOf(state.Focus):b.Scope==""||Accounts().Any(a=>scopeOf(a.Id)==b.Scope);
    }
    static string Sector(SourceItem i){
        string s=i.Category+" "+i.Title;
        if(DanceItem(i)||Studio.Has(s,"舞蹈|宅舞|街舞"))return "舞蹈";
        if(Studio.Has(s,@"音乐|歌曲|演唱|单曲|翻唱|music|BGM|专辑"))return "音乐";
        if(Studio.Has(s,"美妆|时尚|穿搭|服饰|妆容|护肤"))return "时尚美妆";
        if(Studio.Has(s,"游戏|电竞|主机|玩家|手游|Steam"))return "游戏";
        if(Studio.Has(s,"旅行|美食|日常|生活|家居|探店|旅游"))return "生活";
        if(Studio.Has(s,"影视|电影|明星|综艺|娱乐|剧集"))return "影视娱乐";
        if(Studio.Has(s,"股票|证券|银行|融资|财经|金融|商业"))return "财经";
        if(Studio.Has(s,@"AI|科技|大模型|OpenAI|GPT|deepseek|芯片|软件|硬件|数码|开发|程序|相机|手机|Claude|Gemini|robot|machine learning|人工智能"))return "AI 科技";
        return "其他";
    }
    string ExplainKind(){
        switch(radarFilter){
            case "推荐":return "先看摘要和推荐理由，点开卡片看差异化建议。感兴趣的内容可直接加入选题。";
            case "X 帖子":return "优先展示相关的具体帖子。标有「单帖索引」的内容仅依据公开摘录，未核对全文。";
            case "热门 Skill":return "按具体用途看技能。热度取自 skills.sh 的趋势安装数据，打开说明可查看用法。工作台不会自动安装。";
            case "精选文章":return "优先阅读与账号相关、有内容摘要的报道。可从详情把素材保存为选题。";
            case "飙升热点":return "同一榜单连续两次排名上升至少 3 位的内容。";
            case "潜力爆款":return "近 72 小时且升榜或播放 ≥ 1000、赞播比 ≥ 5% 的线索。";
            case "低粉爆款":return "粉丝不超过 1 万、播放至少 1 万且达到粉丝数 5 倍。可导入补充数据。";
            case "对标动态":return "只展示已选对标或已开启提醒的作者。在管理提醒中可绑定作者专属订阅。";
            case "海外趋势":return "来自海外平台和订阅的更新，热度以原平台为准。";
            case "热门音乐":return "已接入来源内的音乐、舞曲和 BGM 线索。";
            case "更新提醒":return "关联已发布的作品标题，寻找后续变化。";
            case "求助":return "从标题和摘要寻找用户提问，包括 #红薯求助站。";
            case "额度":return "区分产品与适用人群，不能据此确认个人账户额度。";
        }
        return "";
    }
    bool PeerMatch(SourceItem i,List<Peer> peers){
        return peers.Any(p=>p.Url!=""&&i.AuthorUrl!=""&&p.Url.TrimEnd('/')==i.AuthorUrl.TrimEnd('/')||p.Name!=""&&i.Author!=""&&string.Equals(p.Name,i.Author,StringComparison.OrdinalIgnoreCase));
    }
    List<Fit> NewsResults(){
        var all=Tastes();
        var refs=all.Where(t=>t.Account!=null).SelectMany(t=>state.P(t.Account.Id).Accepted).ToList();
        var saved=lib.Stars.Where(ActiveStar).Select(x=>x.Item);
        IEnumerable<SourceItem> data=radarFilter=="收藏夹"?saved:state.Items.Where(Eligible).Concat(saved.Where(x=>x.Channel=="import"));
        var watched=WatchList().Where(w=>w.Enabled).ToList();
        if(radarFilter=="对标动态")data=watched.SelectMany(w=>w.Posts).Concat(data.Where(i=>watched.Any(w=>w.Matches(i))||PeerMatch(i,refs)));
        var terms=Radar.WatchTerms(state.Keywords);
        var results=new List<Fit>();
        var urls=new HashSet<string>();var ids=new HashSet<string>();var titles=new HashSet<string>();
        foreach(var i in data){
            if(Editorial.Signal(i)||!ids.Add(IdOf(i))||searchNews!=""&&!Radar.Includes(i,searchNews)&&!(i.Author+" "+Sources26.Platform(i)).ToLowerInvariant().Contains(searchNews.ToLowerInvariant()))continue;
            if(siteFilter!="全部平台"&&Sources26.Platform(i)!=siteFilter||sectorFilter!="全部行业"&&Sector(i)!=sectorFilter)continue;
            if(radarFilter!="收藏夹"&&radarFilter!="推荐"&&Hidden(i,state.Focus)!=(radarFilter=="已忽略"))continue;
            bool ok=true;
            switch(radarFilter){
                case "X 帖子":ok=Editorial.IsX(i)&&i.Summary.Length>8;break;
                case "热门 Skill":ok=Editorial.IsSkill(i);break;
                case "精选视频":ok=Editorial.IsVideo(i);break;
                case "精选文章":ok=!Editorial.IsSkill(i)&&!Editorial.IsVideo(i)&&!Editorial.IsX(i)&&i.Summary.Length>=26&&i.Summary!=i.Title&&!i.Channel.Contains("resets");break;
                case "飙升热点":ok=i.Rank>0&&i.PriorRank-i.Rank>=3;break;
                case "潜力爆款":ok=(i.Date!=""||i.Snapshot!="")&&Age(i)<=72&&(i.Rank>0&&i.PriorRank>i.Rank||i.Views>=1000&&i.Likes>=i.Views*.05);break;
                case "低粉爆款":ok=i.Fans>=0&&i.Fans<=10000&&i.Views>=10000&&i.Views>=i.Fans*5;break;
                case "求助":ok=Studio.Demand(i.Title+" "+i.Summary)||i.Title.Contains("红薯求助站");break;
                case "热门音乐":ok=Sector(i)=="音乐"||Studio.Has(i.Title+" "+i.Summary,"BGM|舞曲|音乐|音源|热歌|music|remix|单曲");break;
                case "热门话题":ok=i.Title.Contains("#")||i.Related!="";break;
                case "海外趋势":ok=Studio.Has(Sources26.Platform(i),"YouTube|TikTok|Hacker News|Instagram|Reddit|OpenAI|Hugging Face|GitHub|^X$");break;
                case "对标动态":ok=!unreadOnly||IsUpdate(i);break;
                case "更新提醒":ok=OldStory(i)!="";break;
                case "关注":ok=terms.Any(k=>Radar.Includes(i,k));break;
                case "AI 资讯":ok=i.Channel=="items"||Sector(i)=="AI 科技";break;
                case "额度":ok=i.Channel.Contains("resets");break;
                case "行业热点":ok=sectorFilter!="全部行业"||Sector(i)!="其他";break;
            }
            if(!ok)continue;
            var eligible=all;
            if(state.Focus==""&&all.Count>1){
                if(i.Channel=="import"&&i.Scope!="")eligible=all.Where(t=>scopeOf(t.Account.Id)==i.Scope).ToList();
                else if(radarFilter=="推荐")eligible=all.Where(t=>!Hidden(i,t.Account.Id)).ToList();
                if(eligible.Count==0)continue;
            }
            var f=Best(i,eligible);
            if(radarFilter=="推荐"){
                var who=f.Account==null?"":f.Account.Id;
                if(f.Excluded||f.ReferenceOnly||Hidden(i,who))continue;
                if(searchNews==""&&all.Any(t=>t.Subject!=""&&t.Account!=null)&&f.Topic==0&&f.Learned<=0)continue;
                if(searchNews==""&&Selected()!=null&&all[0].Dance&&!DanceItem(i)&&f.Learned<=0)continue;
                if(searchNews==""&&i.Channel=="x-index"&&i.Brief==""&&f.Learned<=0)continue;
            }
            if(!i.Channel.Contains("resets")&&(!urls.Add(Sources26.Original(i))||!titles.Add(Radar.Key(i.Title))))continue;
            results.Add(f);
        }
        if(radarFilter=="收藏夹")return results;
        if(radarFilter=="飙升热点")return results.OrderByDescending(x=>x.Item.PriorRank-x.Item.Rank).ToList();
        if(radarFilter=="X 帖子"||radarFilter=="热门 Skill"||radarFilter=="精选文章"||radarFilter=="推荐")
            return results.OrderByDescending(f=>f.Order+(f.Item.Related==""?0:4)+(Study(TargetId(f),f.Item)!=null?4:0)+(f.Item.Channel=="x-index"?-8:0)).ThenByDescending(f=>f.Item.Heat).ToList();
        if(radarFilter=="对标动态")return results.OrderByDescending(x=>IsUpdate(x.Item)).ThenBy(x=>Age(x.Item)).ToList();
        if(radarFilter=="最新")return results.OrderBy(x=>Age(x.Item)).ToList();
        return results.OrderByDescending(x=>x.Order).ToList();
    }
    void NewsPage(){
        if(state.Unread!=0||lib.High!=0){state.Unread=0;lib.High=0;Persist();Draw();}
        var g=Add(work,GridOf("*","Auto,Auto,Auto,*"));
        var top=Add(g,GridOf("*,Auto,Auto,Auto"));
        Add(top,Txt("热点发现",22,Ink,true));
        Add(top,ContextPick(),1);Add(top,M(Small("导入作品",ImportWorks),7,0,7),2);
        Add(top,Primary("刷新",()=>RefreshNews(true),"\uE72C"),3);
        var tabs=Add(g,M(GridOf("*,Auto"),0,12,0,6),0,1);
        var menu=Add(tabs,new WrapPanel());
        foreach(string kind in lib.Pins)Add(menu,Segment(kind,radarFilter==kind,()=>SetKind(kind)));
        Button extra=null;extra=Add(menu,Segment(lib.Pins.Contains(radarFilter)?"更多 ﹀":radarFilter+" ﹀",!lib.Pins.Contains(radarFilter),()=>Extras(extra)));
        var vrow=Add(tabs,Stack(true),1);
        foreach(var mode in Views)Add(vrow,Segment(mode,lib.View==mode,()=>{lib.View=mode;Persist();RenderWork();}));
        var group=Add(g,Stack(),0,2);
        var bar=Add(group,GridOf("*,Auto,Auto,Auto"));
        var holder=Add(bar,GridOf());var search=newsSearch=A11y(Add(holder,new TextBox{Text=searchNews,MaxLength=90,Height=34}),"搜索标题或来源");
        var hint=Add(holder,M(Txt("搜索标题、作者或平台",13,Sub),12));hint.IsHitTestVisible=false;
        hint.Visibility=searchNews==""?Visibility.Visible:Visibility.Collapsed;
        var sites=new[]{"全部平台"}.Concat(state.Items.Concat(lib.Stars.Where(ActiveStar).Select(x=>x.Item)).Where(i=>!Editorial.Signal(i)).Select(Sources26.Platform).Distinct().OrderBy(x=>x)).ToList();
        if(!sites.Contains(siteFilter))siteFilter="全部平台";
        var site=Add(bar,M(A11y(Pick(sites,sites.IndexOf(siteFilter)),"来源平台"),8),1);site.Width=126;site.Height=34;
        site.SelectionChanged+=(x,y)=>{if(site.SelectedIndex>=0){siteFilter=(string)site.SelectedItem;takeNews=15;RenderWork();}};
        string[] sectors={"全部行业","AI 科技","舞蹈","音乐","时尚美妆","游戏","生活","影视娱乐","财经","其他"};
        var sector=Add(bar,M(A11y(Pick(sectors,Array.IndexOf(sectors,sectorFilter)),"行业"),8),2);sector.Width=110;sector.Height=34;
        sector.SelectionChanged+=(x,y)=>{if(sector.SelectedIndex>=0){sectorFilter=(string)sector.SelectedItem;takeNews=15;RenderWork();}};
        Add(bar,Small("重置",()=>SetKind("推荐")),3);
        var info=Add(group,M(GridOf("*,Auto,Auto,Auto"),0,5,0,3));
        feedLine=Add(info,Txt("",12,Sub));
        freshItems=Add(info,Small("查看更新",()=>{takeNews=15;RenderWork();}),1);freshItems.Visibility=Visibility.Collapsed;
        Add(info,Small("推荐偏好",Tuning),2);
        Add(info,Small("来源状态",FeedReport),3);
        if(radarFilter=="对标动态")WatchBar(group);
        string explain=ExplainKind();if(explain!="")Add(group,M(Para(explain,12,Sub),0,0,0,4));
        var rows=Stack();var sc=readingScroll=Add(g,Scroll(rows),0,3);
        Action draw=()=>{
            rows.Children.Clear();
            var list=NewsResults();shownCount=list.Count+" 条";feedLine.Text=SummaryLine(refreshing?"更新中…":shownCount);
            if(list.Count==0){
                Add(rows,Center(M(Txt(refreshing?"正在读取公开内容…":"没有符合条件的内容",19,Ink,true),0,52)));
                Add(rows,Center(M(Para(radarFilter=="收藏夹"?"在热点卡片收藏，或从账号浏览器导入。":radarFilter=="对标动态"?"在「管理提醒」中添加创作者，也可从已选对标或公开订阅中获取更新。":"可以调整平台、行业或关键词，或到「最新」看全部来源。",13),0,9)));
                Add(rows,Center(M(Soft("查看最新",()=>SetKind("最新")),0,12)));return;
            }
            List<StackPanel> columns=new List<StackPanel>();
            if(lib.View=="瀑布流"){
                int n=ActualWidth>1310?4:ActualWidth>1010?3:2;
                var grid=Add(rows,GridOf(string.Join(",",Enumerable.Repeat("*",n))));
                for(int j=0;j<n;j++)columns.Add(Add(grid,M(Stack(),j==0?0:5,0,5),j));
            }
            int[] heights=new int[columns.Count];int at=0;
            Action more=null;more=()=>{
                while(at<Math.Min(list.Count,takeNews)){
                    var f=list[at++];
                    if(columns.Count==0)NewsTile(rows,f,at,0);
                    else{
                        int k=Array.IndexOf(heights,heights.Min());
                        int height=116+Math.Min(70,f.Item.Title.Length*2);
                        NewsTile(columns[k],f,at,height);heights[k]+=height+170;
                    }
                }
                if(at<list.Count){
                    Button next=null;next=Add(rows,Center(M(Soft("加载更多   ·   "+(list.Count-at)+" 条",()=>{rows.Children.Remove(next);takeNews+=15;more();}),0,11)));
                }
            };more();sc.ScrollToTop();
        };
        var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
        delay.Tick+=(s,e)=>{delay.Stop();if(search.IsLoaded)draw();};
        search.Unloaded+=(s,e)=>delay.Stop();
        search.TextChanged+=(s,e)=>{searchNews=search.Text.Trim();takeNews=15;hint.Visibility=search.Text==""?Visibility.Visible:Visibility.Collapsed;delay.Stop();delay.Start();};
        draw();
    }
 }
}
