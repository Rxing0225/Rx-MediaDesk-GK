using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;

namespace RxMedia {
 public partial class Desk {
    static readonly Dictionary<string,string> DanceChannels=new Dictionary<string,string>{
        {"舞蹈 · Dancing Duck","UCtmmapxh4Yl5oCuobjJZSmA"},
        {"舞蹈 · 1MILLION Class","UCyxsaI97EoXaSlYe7uxTWvg"}
    };
    const string AdaptRequest="把这条既有选题改写成三个平台版本。必须分别输出【抖音】【小红书】【哔哩哔哩】三个小节，每节各有不同的标题和一句短配文。保留原片动作与气质，不能变更题材，不写幕后说明、不编经历或成绩。原平台也要给新版。每版不超过 75 字。";
    async void RefreshNews(bool manual){
        try{await EnsureFresh();if(manual)Toast(notice);}catch(OperationCanceledException){}catch(Exception e){Toast("刷新未完成。"+e.Message);}
    }
    Task EnsureFresh(){
        if(refreshTask==null||refreshTask.IsCompleted)refreshTask=PullFeeds();
        return refreshTask;
    }
    async Task PullFeeds(){
        refreshing=true;
        try{
            bool initialize=state.UpgradeFeeds;ProgressLine("正在获取最新内容…");state.UpgradeFeeds=false;
            bool dance=state.DanceFeed&&Accounts().Any(a=>Dance(state.P(a.Id)));
            var skills=lib.Skills?Editorial.Skills(life.Token):Task.FromResult<Batch>(null);
            var directX=lib.XEnabled&&state.AiFeed?aiHot.Get("items?mode=all&window=24h&limit=50",life.Token):Task.FromResult<Batch>(null);
            var twitter=lib.XEnabled?TrendsX.Get(lib.XArea,life.Token):Task.FromResult<Batch>(null);
            SyncWatches();
            var creatorFeeds=GetWatchFeeds(life.Token);
            var charts=lib.Charts?Sources26.Charts(dance,life.Token):Task.FromResult(new Batch[0]);
            var batch=await Radar.Pull(state.Feeds==""?Radar.Feeds:state.Feeds,life.Token);
            if(dance){
                string spec=string.Join("\n",DanceChannels.Select(k=>k.Key+" https://www.youtube.com/feeds/videos.xml?channel_id="+k.Value));
                var more=await Radar.Pull(spec,life.Token);
                foreach(var b in more)foreach(var r in b.Rows)r.Channel="dance-public";
                batch=batch.Concat(more).ToArray();
            }
            if(state.AiFeed)batch=batch.Concat(await aiHot.Poll(life.Token)).ToArray();
            batch=batch.Concat(await charts).ToArray();
            var xFeed=await twitter;if(xFeed!=null&&lib.XEnabled&&xFeed.Name==TrendsX.Name(lib.XArea))batch=batch.Concat(new[]{xFeed}).ToArray();
            var posts=lib.XEnabled?Editorial.Posts(xFeed,dance,life.Token):Task.FromResult<Batch>(null);
            var watchFeeds=await creatorFeeds;
            var official=state.Providers.FirstOrDefault(z=>z.Official());
            var keys=Radar.WatchTerms(state.Keywords).Take(12).ToList();
            if(state.WatchOnline&&state.Structured&&official!=null&&keys.Count>0){
                string query=string.Join(" OR ",keys.Select(k=>"\""+Studio.Cut(k.Replace("\"",""),45)+"\""));
                foreach(string domain in new[]{" site:xiaohongshu.com OR site:zhihu.com OR site:weibo.com OR site:bilibili.com OR site:douyin.com",""}){
                    var watch=new Batch{Name=domain==""?"关注词 · 全网":"关注词 · 国内社区"};
                    try{
                        var result=await Wire.Query(official,query+domain+" after:"+DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd"),false,life.Token);
                        watch.Rows=result.Where(item=>keys.Any(k=>Radar.Includes(item,k))).ToList();
                    }catch(OperationCanceledException){throw;}catch(Exception ex){watch.Error=Studio.Cut(ex.Message,115);}
                    batch=batch.Concat(new[]{watch}).ToArray();
                }
            }
            if(quitting)return;
            var guides=await skills;var indexed=await posts;var direct=await directX;
            if(guides!=null&&lib.Skills)batch=batch.Concat(new[]{guides}).ToArray();
            if(indexed!=null&&lib.XEnabled)batch=batch.Concat(new[]{indexed}).ToArray();
            if(direct!=null&&lib.XEnabled&&state.AiFeed){
                var used=new HashSet<string>(batch.SelectMany(v=>v.Rows).Where(Editorial.IsX).Select(Sources26.Original));
                direct.Name="X · AIHOT 原帖补充";direct.Channel="x-article";
                direct.Rows=direct.Rows.Where(i=>Editorial.IsX(i)&&i.Summary.Length>8&&used.Add(Sources26.Original(i))).ToList();
                foreach(var row in direct.Rows){row.Channel=direct.Channel;row.Source="AIHOT · X 原帖";}
                batch=batch.Concat(new[]{direct}).ToArray();
            }
            if(quitting)return;
            Editorial.Join(batch);
            foreach(var i in batch.SelectMany(b=>b.Rows).Where(i=>Editorial.IsX(i)&&i.Channel!="x-index")){
                var author=new Uri(Sources26.Original(i)).Segments[1].Trim('/');
                if(author!="i")i.AuthorUrl="https://x.com/"+author;
            }
            int ok=batch.Count(x=>x.Error=="");
            bool first=state.Last=="";
            var known=new HashSet<string>(state.Items.Select(IdOf));
            state.Items.RemoveAll(Editorial.Signal);
            foreach(var b in batch)b.Rows.RemoveAll(Editorial.Signal);
            int count=Radar.Merge(state,batch);
            lib.Feeds=batch.Where(b=>b.Channel!="hot-topics"&&b.Channel!="x-chart"&&b.Channel!="dy-chart"&&b.Channel!="bd-chart").GroupBy(b=>b.Name).ToDictionary(g=>g.Key,g=>state.Last+"   "+string.Join(" / ",g.Select(b=>b.Error==""?b.Rows.Count+" 条":b.Error)));
            if(first)state.Unread=0;
            var watched=Radar.WatchTerms(state.Keywords);
            notice=ok==0?"全部来源暂时不可用，保留上次内容。请检查网络后刷新。":ok+"/"+batch.Length+" 个订阅可用，新增 "+count+" 条";
            if(watched.Length>0)notice+="，其中本轮命中 "+batch.SelectMany(x=>x.Rows).Count(x=>watched.Any(w=>Radar.Includes(x,w)))+" 条";
            CheckWatches(watchFeeds,batch);
            var additions=state.Items.Where(i=>!known.Contains(IdOf(i))||i.PriorRank>i.Rank&&i.Rank>0).ToList();
            Persist();Draw();RefreshFinished(count);
            if(!quitting)StartAuto(initialize?state.Items.ToList():additions);
        }finally{refreshing=false;if(!quitting)ProgressLine(notice);}
    }
    string Recommend(SourceItem item){
        var candidates=new List<Tuple<int,string>>();
        foreach(var a in Accounts()){
            if(item.Channel.Contains("resets")){
                string key=item.Channel.Split('/')[0].Replace("-resets","");string tag=AiHot.Products.ContainsKey(key)?AiHot.Products[key]:key;
                if(Subject(a.Id).IndexOf(tag,StringComparison.OrdinalIgnoreCase)<0)continue;
            }
            string terms;
            var match=Studio.AccountScore(Subject(a.Id),item,out terms);
            if(item.Channel=="dance-public"&&Dance(state.P(a.Id))){
                match+=15;terms="舞蹈灵感，需核对动作";
            }
            if(match>0)candidates.Add(Tuple.Create(match,a.Name+" · "+Studio.Cut(terms,16)));
        }
        return candidates.OrderByDescending(t=>t.Item1).Select(t=>"推荐给 "+t.Item2).FirstOrDefault()??"暂未匹配到账号";
    }
    string OldStory(SourceItem item){
        foreach(var x in state.Ideas.Where(q=>LiveIdea(q)&&(state.Focus==""||state.Focus==q.Scope)&&q.State=="已发布"&&q.Day!=""&&string.CompareOrdinal(q.Day,item.Date)<0)){
            string why;
            if(Studio.MatchScore(x.Title,item.Title,out why)>=12)return "可能需要更新旧作《"+Studio.Cut(x.Title,40)+"》";
        }
        return "";
    }
    TextBox newsSearch,ideaSearch;
    string ideaQuery="",ideaFilter="全部";
    int ideaLimit=12;
    Idea lastIdea;
    void NewIdea(){EditIdea(null,"",new List<SourceItem>(),state.Focus);}
    void OpenIdeas(string filter){ideaMode="选题";ideaFilter=filter;ideaQuery="";ideaLimit=12;Go("ideas");}
    static bool Overdue(Idea i){return i.State!="已发布"&&i.State!="暂缓"&&i.Day!=""&&string.CompareOrdinal(i.Day,DateTime.Today.ToString("yyyy-MM-dd"))<0;}
    bool MatchesIdea(Idea i){
        if(!LiveIdea(i)||state.Focus!=""&&i.Scope!=state.Focus)return false;
        bool pendingItem=i.State!="暂缓"&&i.State!="已发布";
        if(ideaFilter=="今日"&&(!pendingItem||i.Day!=DateTime.Today.ToString("yyyy-MM-dd")))return false;
        if(ideaFilter=="已逾期"&&!Overdue(i)||ideaFilter=="待处理"&&!pendingItem)return false;
        if(ideaFilter!="全部"&&ideaFilter!="待处理"&&ideaFilter!="今日"&&ideaFilter!="已逾期"&&i.State!=ideaFilter)return false;
        if(ideaQuery=="")return true;
        var a=book.Accounts.FirstOrDefault(x=>x.Id==i.Scope);
        return string.Join("\n",a==null?"通用":a.Name,i.Title,i.Platform,i.Body,i.Day,i.Memo,i.Outcome,i.Refs,i.Link).IndexOf(ideaQuery,StringComparison.OrdinalIgnoreCase)>=0;
    }
    void IdeaPage(){
        var g=Add(work,GridOf("*","Auto,Auto,Auto,*"));
        var top=Add(g,GridOf("*,Auto,Auto,Auto"));
        Add(top,Txt("选题与排期",22,Ink,true));
        var modes=Add(top,M(Stack(true),0,0,12),1);
        foreach(var m in new[]{"卡片","看板","日历"})Add(modes,Segment(m,lib.Plan==m&&ideaMode=="选题",()=>{lib.Plan=m;ideaMode="选题";Persist();RenderWork();}));
        Add(top,ContextPick(),2);
        Add(top,M(Primary("新增选题",NewIdea,"\uE710"),10),3);
        var toolStack=Add(g,Stack(),0,1);
        var row=Add(toolStack,M(new WrapPanel(),0,10,0,0));
        foreach(var m in new[]{"选题","灵感收藏","AI 推荐选题"})Add(row,Segment(m,ideaMode==m,()=>{ideaMode=m;ideaQuery="";ideaLimit=12;RenderWork();}));
        if(ideaMode!="选题"){Collections(g);return;}
        var tools=Add(toolStack,M(GridOf("*,128,Auto"),0,8,0,8));
        var field=Add(tools,GridOf());
        var search=ideaSearch=A11y(Add(field,new TextBox{Text=ideaQuery,MaxLength=120}),"搜索选题");
        var hint=Add(field,M(Txt("搜索标题、内容、账号或备注",13,Sub),12));
        hint.IsHitTestVisible=false;
        var options=new[]{"全部","待处理","今日","已逾期","待创作","创作中","待发布","已排期","已发布","暂缓"};
        var filter=A11y(Add(tools,M(Pick(options,Array.IndexOf(options,ideaFilter)),8),1),"选题状态");
        Add(tools,Small("重置",()=>OpenIdeas("全部")),2);
        var summary=Add(g,Txt("",13,Sub),0,2);
        var rows=Stack();var sc=Add(g,Scroll(rows),0,3);readingScroll=sc;
        Action draw=()=>{
        rows.Children.Clear();sc.ScrollToTop();
        hint.Visibility=search.Text==""?Visibility.Visible:Visibility.Collapsed;
        var items=state.Ideas.Where(MatchesIdea).OrderBy(i=>i.State=="已发布"?2:i.State=="暂缓"?1:0)
            .ThenByDescending(i=>i.State=="已发布"?i.Day:"").ThenBy(i=>i.Day==""?"9999":i.Day)
            .ThenBy(i=>i.Time==""?"99:99":i.Time).ToList();
        summary.Text=items.Count+" 条  ·  按日期排列，编辑可记录发布结果。排期不会自动发布。";
        var recent=lastIdea;lastIdea=null;
        if(recent!=null&&items.Contains(recent)){items.Remove(recent);items.Insert(0,recent);}
        if(lib.Plan=="日历"){CalendarView(rows,items,summary);return;}
        if(lib.Plan=="看板"&&items.Count>0){Kanban(rows,items,summary);return;}
        int count=0;Action more=null;
        more=()=>{
        foreach(var i in items.Skip(count).Take(ideaLimit-count)){
            IdeaTile(rows,i,recent==i);
        }
        count=Math.Min(items.Count,ideaLimit);
        if(count<items.Count){
            Button next=null;
            next=Add(rows,M(Soft("查看更多  ·  还剩 "+(items.Count-count)+" 条",()=>{rows.Children.Remove(next);ideaLimit+=12;more();}),0,10));
        }
        };more();
        if(items.Count==0){
            bool filtered=ideaQuery!=""||ideaFilter!="全部";
            Add(rows,Center(M(Txt(filtered?"没有符合条件的选题":"记下第一个选题",19,Ink,true),0,54)));
            Add(rows,Center(M(Para(filtered?"可以重置筛选，或在右上角切换账号。":"只填标题就能保存，日期和素材可以以后再补。",14,Sub),0,9,0,14)));
            if(filtered)Add(rows,Center(Soft("清除筛选",()=>OpenIdeas("全部"))));
            else Add(rows,Center(Soft("去热点发现找灵感",()=>Go("radar"))));
        }
        };
        var delay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(155)};
        delay.Tick+=(s,e)=>{delay.Stop();if(search.IsLoaded)draw();};
        search.Unloaded+=(s,e)=>delay.Stop();
        search.TextChanged+=(s,e)=>{ideaQuery=search.Text.Trim();ideaLimit=12;delay.Stop();delay.Start();};
        filter.SelectionChanged+=(s,e)=>{if(filter.SelectedItem==null)return;ideaFilter=(string)filter.SelectedItem;ideaLimit=12;delay.Stop();draw();};
        draw();
    }
    void ForIdea(Idea i,string task){
        if(job!=null){Toast("请等待当前任务完成。");return;}
        var sources=new List<SourceItem>();
        if(Studio.Public(i.Link)!="")sources.Add(new SourceItem{Title=i.Title,Url=i.Link,Source="选题原文"});
        FromCard(i.Scope,task,i.Platform+"  "+i.Title+"\n"+i.Body+"\n"+i.Outcome+" "+Performance(i)+"\n"+i.Refs,"选题 · "+Studio.Cut(i.Title,38),task.Contains("发布前应该")?"对话":Studio.Route(task),sources);
    }
    void EditIdea(Idea original,string body,List<SourceItem> sources,string scope,DateTime? suggested=null,string clock="",int ordinal=0,string command="",bool ready=false,string kind="",string angle="",string stageOverride=""){ 
        if(scope!=""&&!Accounts().Any(a=>a.Id==scope)){Toast("请先在已归档中恢复该账号。");return;}
        var split=original==null?ChoicesOf(body):new List<string>();
        var first=ordinal>0?split[ordinal-1]:body;
        var chosen=Accounts().FirstOrDefault(x=>x.Id==scope);
        var item=original==null?new Idea{Scope=scope,State=ready?"待发布":"待创作",Memo=NoteText(first),Body=BodyOf(PublishText(first)),Title=TitleOf(first),Platform=chosen!=null&&chosen.Sites.Count==1?Site.Get(chosen.Sites[0]).Name:"多平台",Link=sources.Select(Sources26.Original).FirstOrDefault()??"",Refs=string.Join("\n",sources.Take(12).Select(x=>x.Ref()))}:Studio.Json().Deserialize<Idea>(Studio.Json().Serialize(original));
        if(original==null){
            item.Origin=sources.FirstOrDefault();item.Angle=angle;
            item.Kind=kind!=""?kind:item.Origin!=null?"热点灵感":body==""?"自主创作":"助手选题";
        }
        var s=new Sheet(this,"选题与排期","确认内容和时间后保存到本机。到时请自行发布。",610);
        var ac=Accounts();
        s.Label("发布账号与平台");
        var pair=Add(s.Body,GridOf("*,*"));
        var owner=Add(pair,Pick(new object[]{"通用"}.Concat(ac),ac.FindIndex(a=>a.Id==scope)+1));
        A11y(owner,"发布账号");
        var options=new[]{"多平台"}.Concat(Site.All.Select(t=>t.Name)).ToArray();
        var site=Add(pair,M(Pick(options,Math.Max(0,Array.IndexOf(options,item.Platform))),8),1);
        A11y(site,"发布平台");ComboBox which=null;
        if(split.Count>1){
            s.Label("要保存哪一条？");
            which=A11y(Add(s.Body,Pick(new[]{"整段回复"}.Concat(split.Select((txt,i)=>(i+1)+". "+Studio.Cut(TitleOf(txt),36))),ordinal)),"选题范围");
        }
        s.Label("选题标题");var titleField=A11y(Field(s.Body,item.Title,38,180),"选题标题");
        s.Label("日期、时间（可留空，如 15:30）与状态");
        var line=Add(s.Body,GridOf("1.35*,98,*"));DateTime dt;
        var date=Add(line,new DatePicker{Height=38,SelectedDate=DateTime.TryParse(item.Day,out dt)?dt:suggested,Padding=new Thickness(7),BorderBrush=C(Line)});
        A11y(date,"计划或实际发布日期");
        var at=A11y(M(Field(line,original==null?clock:item.Time,38,5),8),"发布时间");Grid.SetColumn(at,1);
        owner.SelectionChanged+=(sender,args)=>{var target=owner.SelectedItem as Entry;site.SelectedIndex=target!=null&&target.Sites.Count==1?Array.IndexOf(options,Site.Get(target.Sites[0]).Name):0;};
        var stages=new[]{"待创作","已排期","已发布","暂缓","待发布","创作中"};
        var phase=Add(line,M(Pick(stages,stageOverride!=""?Array.IndexOf(stages,stageOverride):suggested.HasValue?1:Math.Max(0,Array.IndexOf(stages,item.State))),8),2);
        A11y(phase,"选题进度");s.Label("内容与素材");var content=A11y(Field(s.Body,item.Body,116,27000),"内容与素材");
        LocalArt(s,item);
        var memoPanel=Stack();More(s.Body,"内部备注（不随文案复制）",memoPanel,item.Memo!="");
        var memo=A11y(Field(memoPanel,item.Memo,60,2900),"内部备注");
        if(which!=null)which.SelectionChanged+=(sender,args)=>{var t=which.SelectedIndex<=0?body:split[which.SelectedIndex-1];titleField.Text=TitleOf(t);content.Text=BodyOf(PublishText(t));memo.Text=NoteText(t);};
        s.Label("发布效果与复盘（可选）");var outcome=Field(s.Body,item.Outcome,68,2900);
        var stats=Stack();More(s.Body,"发布数据与偏好学习（选填）",stats);
        Add(stats,Para("播放量 / 互动总数（赞、评论、收藏与分享之和）。输入整数，未知留空。",12));
        var pairStats=Add(stats,GridOf("*,*"));
        var plays=A11y(Field(pairStats,item.Plays<0?"":item.Plays.ToString(),38,14),"实际播放量");
        var engagements=A11y(M(Field(pairStats,item.Engagements<0?"":item.Engagements.ToString(),38,14),7),"实际互动总数");Grid.SetColumn(engagements,1);
        var rating=A11y(Add(stats,M(Pick(new[]{"按数据判断","表现优于平时","表现符合预期","表现低于平时"},item.Result),0,6)),"发布效果反馈");
        Add(stats,Para("已发布且同账号同平台至少有 3 条历史样本时，按播放量与互动率对比近期中位数。手动评价优先。",12));
        var more=Stack();More(s.Body,"参考链接与来源",more);
        var link=Field(more,item.Link,38,1200);Add(more,Para(item.Refs));
        s.ActionBar("保存",()=>{
            string name=titleField.Text.Trim();if(name==""){s.Fail("请填入选题标题。");return;}
            string target=owner.SelectedIndex==0?"":((Entry)owner.SelectedItem).Id;
            if(state.Ideas.Any(x=>x!=original&&x.Scope==target&&x.Fresh==state.Fresh(target)&&Radar.Key(x.Title)==Radar.Key(name))){s.Fail("这个账号已经有同名选题，请检查已有记录。");return;}
            var tm=at.Text.Trim().Replace('：',':');DateTime time;
            if(tm!=""&&!DateTime.TryParseExact(tm,new[]{"H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out time)){s.Fail("请按 24 小时制填写，例如 15:30。");s.Aim(at);return;}
            if(tm!="")tm=DateTime.ParseExact(tm,new[]{"H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None).ToString("HH:mm",CultureInfo.InvariantCulture);
            if((phase.SelectedIndex==1||tm!="")&&!date.SelectedDate.HasValue){s.Fail("请选择排期日期。");return;}
            if(phase.SelectedIndex==2&&date.SelectedDate>DateTime.Today){s.Fail("实际发布日期不能晚于今天。");return;}
            item.Time=tm;item.Memo=Studio.Clean(memo.Text.Trim());
            item.Title=Studio.Clean(name);item.Body=Studio.Clean(content.Text);item.Outcome=Studio.Clean(outcome.Text);
            item.Fresh=state.Fresh(target);item.Link=Studio.Public(link.Text);item.Scope=target;item.Platform=site.SelectedItem.ToString();
            item.Day=date.SelectedDate.HasValue?date.SelectedDate.Value.ToString("yyyy-MM-dd"):phase.SelectedIndex==2?DateTime.Today.ToString("yyyy-MM-dd"):"";
            item.State=phase.SelectedIndex==0&&item.Day!=""?"已排期":phase.SelectedItem.ToString();
            if(item.Link!=""&&(item.Origin==null||item.Origin.Url!=item.Link&&Sources26.Original(item.Origin)!=item.Link))item.Origin=Sources26.Imported(item.Link,item.Title);
            if(item.Link=="")item.Origin=null;
            if(new[]{plays,engagements}.Any(z=>z.Text.Trim()!=""&&Sources26.Metric(z.Text)<0)){s.Fail("实际数据请填写非负整数，或留空。");return;}
            item.Plays=Sources26.Metric(plays.Text);item.Engagements=Sources26.Metric(engagements.Text);
            item.Result=item.State=="已发布"?rating.SelectedIndex:0;
            var oldSignals=lib.Signals.ToList();
            if(item.Origin!=null){
                var f=Evaluate(item.Origin,Preferences(Accounts().FirstOrDefault(a=>a.Id==target)));
                if(original==null||original.Scope!=target||original.Link!=item.Link){
                    item.OriginReason=Rationale(f);if(target!="")Teach(target,item.Origin,"加入选题",5);
                }
            }
            RecordOutcome(item,original);
            int pos=original==null?0:state.Ideas.IndexOf(original);
            if(original==null)state.Ideas.Insert(0,item);else state.Ideas[pos]=item;
            if(!Persist()){lib.Signals=oldSignals;if(original==null)state.Ideas.Remove(item);else state.Ideas[pos]=original;s.Fail("保存失败，请检查磁盘空间。");return;}
            if(item.Origin!=null)ArchivePhoto(item.Origin);
            if(command!=""&&input.Text.Trim()==command)input.Clear();
            s.Close();Draw();
            if(section=="ideas"||original==null&&body==""){
                ideaMode="选题";if(target!=state.Focus&&state.Focus!="")SwitchFocus(target,false);
                if(lib.Plan=="日历"&&date.SelectedDate.HasValue)month=new DateTime(date.SelectedDate.Value.Year,date.SelectedDate.Value.Month,1);
                if(!MatchesIdea(item)){ideaQuery="";ideaFilter="全部";}
                lastIdea=item;
                if(section=="ideas")RenderWork();else Go("ideas");
                if(!MatchesIdea(item)){Toast("选题已保存，切换到对应账号后可查看。");return;}
            }
            Toast("已保存「"+Studio.Cut(item.Title,18)+"」"+(item.Day==""?"":"  "+item.Day+" "+item.Time)+(section=="ideas"?"":" · 在「选题与排期」查看"));
        });
        s.ShowDialog();
    }
 }
}
