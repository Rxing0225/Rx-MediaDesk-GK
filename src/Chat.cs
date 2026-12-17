using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace RxMedia {
 public partial class Desk {
    Studio state;
    AiHot aiHot;
    Grid accountsPage,work;
    readonly TextBox input=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=72,MaxLength=14500,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(13,11,12,6),FontSize=15,BorderThickness=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent};
    readonly DispatcherTimer schedule=new DispatcherTimer();
    readonly CancellationTokenSource life=new CancellationTokenSource();
    CancellationTokenSource job;
    ScrollViewer thread;
    TextBlock progressLabel;
    string working="",piece="",pieceName="",video="",notice="",radarFilter="推荐",searchNews="";
    bool refreshing;
    Task refreshTask;
    readonly HashSet<string> autoSeen=new HashSet<string>();
    DateTime nextScan;
    Entry Selected(){return book.Accounts.FirstOrDefault(a=>!a.Archived&&a.Id==state.Focus);}
    List<Entry> Accounts(){return book.Accounts.Where(a=>!a.Archived).ToList();}
    void InitStudio(bool live){
        aiHot=new AiHot(store.Root);
        A11y(input,"输入创作需求","prompt");
        showStart=true;
        if(Selected()==null)state.Focus="";
        input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers!=ModifierKeys.Shift&&!e.ImeProcessedKey.Equals(Key.Enter)){e.Handled=true;Submit(input.Text);}};
        waitClock.Tick+=(s,e)=>ShowElapsed();
        schedule.Interval=TimeSpan.FromSeconds(20);
        schedule.Tick+=(s,e)=>{Tick();ConsiderScan();};
        if(live){
            Loaded+=(s,e)=>{schedule.Start();Tick();};
            Closed+=(s,e)=>{schedule.Stop();waitClock.Stop();life.Cancel();if(job!=null)job.Cancel();};
        }
    }
    void Tick(){
        DateTime last;
        if(!storageChanging&&state.Scheduled&&!refreshing&&(state.UpgradeFeeds||!DateTime.TryParse(state.Last,out last)||(DateTime.Now-last).TotalMinutes>=state.Minutes))RefreshNews(false);
    }
    void RenderWork(){
        if(work==null)return;
        if(Selected()==null&&state.Focus!="")state.Focus="";
        var host=input.Parent as Panel;if(host!=null)host.Children.Remove(input);
        CloseReader();work.Children.Clear();
        if(section=="chat")ChatPage();
        else if(section=="radar")NewsPage();
        else if(section=="ideas")IdeaPage();
    }
    bool HasDraft(){return input.Text.Trim()!=""||pieceName!=""||piece!=""||video!="";}
    bool ProtectDraft(){
        if(job==null&&!HasDraft())return false;
        Toast(job!=null?"请等待当前任务完成。":"还有未发送的内容，请先发送或清空输入并移除附件。");return true;
    }
    bool SwitchFocus(string id,bool render=true){
        if(state.Focus==id)return true;
        if(job!=null||HasDraft()||storageChanging||id!=""&&!Accounts().Any(a=>a.Id==id))return false;
        string old=state.Focus;state.Focus=id;
        if(!Persist()){state.Focus=old;return false;}
        input.Clear();showStart=true;ideaQuery="";ideaFilter="全部";ideaLimit=12;ideaMode="选题";
        if(render)RenderWork();return true;
    }
    bool LiveIdea(Idea i){return (i.Scope==""||book.Accounts.Any(x=>x.Id==i.Scope&&!x.Archived))&&i.Fresh==state.Fresh(i.Scope);}
    void Remember(Turn msg){
        state.Turns.Add(msg);
        var own=state.Turns.Where(x=>x.Scope==msg.Scope&&x.Fresh==msg.Fresh).ToList();
        foreach(var old in own.Take(Math.Max(0,own.Count-240)))state.Turns.Remove(old);
    }
    ComboBox ContextPick(bool refresh=true){
        var ac=Accounts();var pick=Pick(new object[]{"全部账号"}.Concat(ac),ac.FindIndex(a=>a.Id==state.Focus)+1);pick.Width=158;A11y(pick,"当前账号");pick.IsEnabled=job==null;
        pick.SelectionChanged+=(s,e)=>{
            var a=pick.SelectedItem as Entry;
            string target=a==null?"":a.Id;
            if(state.Focus==target)return;
            if(!SwitchFocus(target,refresh)){
                pick.SelectedIndex=ac.FindIndex(x=>x.Id==state.Focus)+1;
                ProtectDraft();
            }

        };
        return pick;
    }
    void NewThread(){
        if(ProtectDraft())return;
        if(state.Turns.LastOrDefault(Current)!=null&&state.Turns.Last(Current).Task!="新对话"){
            Remember(new Turn{Fresh=state.Fresh(state.Focus),Task="新对话",Scope=state.Focus,When=Studio.Stamp()});Persist();
        }
        showStart=true;input.Clear();piece=pieceName=video="";Go("chat");
    }
    static Border Card(Panel p,UIElement content,int top=9){
        return Add(p,M(Box(content,"White",15,Line),0,top,5,0));
    }
    Button Small(string title,Action action){
        var b=Btn(title,action,"Transparent",Blue);b.FontSize=13;b.Padding=new Thickness(9,4,9,4);return b;
    }
    bool showStart;
    TextChangedEventHandler hintListener;
    void History(){
        var s=new Sheet(this,"历史对话","点击问题可带回输入框，按当前账号显示。",626);
        if(!state.Turns.Any(t=>Current(t)&&t.Task!="新对话")){
            s.Height=302;s.Info("还没有对话","从创作助手中选择示例，或输入你的目标，发出的内容会出现在这里。");s.OnlyClose();s.ShowDialog();return;
        }
        var entries=state.Turns.Where(t=>Current(t)&&t.Task!="新对话").Reverse().ToList();
        int shown=0;Action page=null;
        page=()=>{
        foreach(var t in entries.Skip(shown).Take(20)){
            var t0=t;
            Add(s.Body,M(Soft(Studio.Cut(t.When+"   "+t.Ask,38),()=>{if(job!=null||HasDraft()){s.Fail("当前有任务、草稿或附件，请先处理后再带回问题。");return;}input.Text=t0.Ask;s.Close();input.Focus();}),0,8));
            Add(s.Body,M(Para(t.Reply,13,Ink),0,6,0,12));
        }
        shown+=20;
        if(entries.Count>shown){
            Button next=null;next=Add(s.Body,Soft("更早的对话  ·  还剩 "+(entries.Count-shown)+" 条",()=>{s.Body.Children.Remove(next);page();}));
        }};page();
        Add(s.Buttons,Soft("回到最近对话",()=>{s.Close();showStart=false;RenderWork();})).HorizontalAlignment=HorizontalAlignment.Left;
        s.OnlyClose();s.ShowDialog();
    }
    void Bubble(Panel parent,Turn turn){
        var ask=Add(parent,M(Box(M(Para(turn.Ask,14,Ink),15,9,15,9),"#E8F2FF",10),64,12,8,5));
        ask.HorizontalAlignment=HorizontalAlignment.Right;
        var panel=Stack();Card(parent,M(panel,17,12,17,11));
        Add(panel,Txt(turn.Task+"   ·   "+turn.When+(turn.Attachment==""?"":"   ·   "+Studio.Cut(turn.Attachment,32)),12,Sub,true));
        if(turn.Reply!="")Add(panel,M(Para(turn.Reply,14,Ink),0,9,0,6));
        var note=ReviewNote(turn.Reply);
        if(note!="")Add(panel,M(Para("发布前核对  ·  "+note,13,"#995210"),0,3,0,6));
        foreach(var peer in turn.Choices){
            var peerRow=Add(panel,M(GridOf("*,Auto,Auto,Auto"),0,8,0,4));
            var left=Add(peerRow,M(Stack(),0,0,5));Add(left,Txt(peer.Name,14,Ink,true)).ToolTip=peer.Url;
            Add(left,Txt(peer.Origin+"  ·  "+peer.Reason,12,Sub));Add(peerRow,Small("原页",()=>OpenLink(peer.Url)),1);
            if(turn.Scope!="")Add(peerRow,Small("更新提醒",()=>WatchEditor(this,turn.Scope,peer.Name,peer.Url)),3);
            bool adopted=state.P(turn.Scope).Accepted.Any(x=>x.Url==peer.Url);
            Add(peerRow,Soft(adopted?"已选 · 调整":"选择参考",()=>Accept(turn.Scope,peer)),2);
        }
        var materials=turn.Sources.Where(i=>!Editorial.Signal(i)||Radar.IsCreator(i.Url)).Take(30).ToList();
        if(materials.Count>0){
            var refs=Stack();
            foreach(var src in materials){
                var row=Add(refs,GridOf("*,Auto"));
                var link=Add(row,Small(Studio.Cut(src.Title,55),()=>OpenLink(Sources26.Original(src))));link.ToolTip=Sources26.Original(src);link.HorizontalAlignment=HorizontalAlignment.Left;
                Add(row,Txt(src.Source+"  "+src.Date,11,Sub),1);
                if(VideoFetch.IsPost(Sources26.Original(src)))Add(refs,Small("一键下载",()=>QuickVideo(Sources26.Original(src),src.Title))).HorizontalAlignment=HorizontalAlignment.Left;
            }
            More(panel,"查看来源  "+materials.Count,refs);
        }
        var buttons=Add(panel,M(new WrapPanel(),0,6));
        if(turn.Task!="补充资料"&&turn.Task!="提示")Add(buttons,Small("复制",()=>Copy(PublishText(turn.Reply))));
        if(turn.Task=="补充资料")Add(buttons,Soft("导入主页或作品",()=>{ProfileSheet();RenderWork();}));
        if(turn.Task!="对标发现"&&turn.Task!="提示"&&turn.Task!="关注"&&turn.Task!="补充资料"){
            int count=turn.Task=="选题推荐"?ChoicesOf(turn.Reply).Count:0;
            if(count>=2&&count<=4){
                for(int n=1;n<=count;n++){
                    int pick=n;
                    Add(buttons,Small("存第 "+n+" 条",()=>EditIdea(null,turn.Reply,turn.Sources,turn.Scope,null,"",pick)));
                }
            }else Add(buttons,Small("存入选题 / 排期",()=>EditIdea(null,turn.Reply,turn.Sources,turn.Scope,ready:Studio.Has(turn.Ask,"待发成片|待发布|即将发布"))));
            Add(buttons,Small("改写为多平台文案",()=>FromCard(turn.Scope,AdaptRequest,PublishText(turn.Reply),"选中的回复","多平台改写",turn.Sources)));
        }
        if(turn.Task=="对标发现")Add(buttons,Soft("找创作者",PeerSearch));
        if(turn.Choices.Count>0)Add(buttons,Soft("按已选对标提炼选题",()=>{if(state.P(turn.Scope).Accepted.Count==0)Toast("请先选择一个参考账号和维度");else if(!ProtectDraft())Submit("只用我已选的对标与维度，提出三条原创选题和标题。");}));
        if(turn.Task=="账号诊断")Add(buttons,Soft("查找对标",()=>{if(!ProtectDraft())Submit("寻找与定位匹配的国内外对标账号");}));
        if(turn.Task=="账号诊断"||turn.Task=="对标发现"&&turn.Choices.Count==0)Add(buttons,Soft("直接出 3 个选题",FirstTopics));
        if(turn.Task=="提示"){
            Add(buttons,Small("重试",()=>{
                if(ProtectDraft())return;
                if(turn.Attachment!=""&&(turn!=failedTurn||turn.Scope!=state.Focus||retryLabel=="")){Toast("请回到原卡片重试，或重新附加资料。");return;}
                if(turn==failedTurn)StartTurn(turn.Scope,turn.Ask,retryBody,retryPath,retryLabel,false,retryTask,turn.Sources);
                else if(input.Text==""&&pieceName=="")Submit(turn.Ask);
                else Toast("请先处理输入框中的草稿。");
            }));
            if(Studio.Has(turn.Reply,"网关|密钥|模型|上限|连接|超时|服务|HTTP"))Add(buttons,Small("检查模型设置",Settings));
        }
    }
    void Copy(string text){try{Clipboard.SetText(text);Toast("已复制");}catch{Toast("剪贴板正忙，请稍后重试");}}
    void OpenLink(string url){
        if(Studio.Public(url)==""){Toast("没有有效的公开网址");return;}
        try{Process.Start(new ProcessStartInfo(Studio.Public(url)){UseShellExecute=true});}catch{Toast("无法打开此网页");}
    }
    void Attach(){
        if(job!=null)return;
        if(pieceName!=""){Toast("已有附件，请先移除原附件再添加。");return;}
        var dlg=new Microsoft.Win32.OpenFileDialog{Title="导入账号作品、原文、字幕或本地视频",Filter="可用材料|*.csv;*.tsv;*.xlsx;*.txt;*.md;*.srt;*.vtt;*.mp4;*.mov;*.mkv;*.webm;*.avi"};
        if(dlg.ShowDialog(this)!=true)return;
        try{
            string file=dlg.FileName;
            bool isVideo=Studio.Has(Path.GetExtension(file),"mp4|mov|mkv|webm|avi");
            string content=isVideo?"":Materials.Read(file,store.Root);
            piece=content;pieceName=Path.GetFileName(file)+(isVideo?"  ·  发送时将抽样画面交给所选模型":"");video=isVideo?file:"";
            if(input.Text=="")input.Text=isVideo?"分析这个视频的开头、镜头与画面节奏，明确抽样局限。":"基于这份材料，分析账号定位和适合的下一批选题。";
            RenderWork();input.Focus();
        }catch(Exception ex){Error(ex.Message);}
    }

    void Submit(string question){
        if(job!=null){Toast("正在处理上一条消息");return;}
        if(LocalOnly(question)){Toast("未调用模型，输入已保留。可直接在选题与排期中手动建稿。");return;}
        question=Studio.Clean(question.Trim());if(question==""){input.Focus();return;}
        showStart=false;
        var a=Accounts().OrderByDescending(x=>x.Name.Length).FirstOrDefault(x=>Studio.Has(question,@"^(?:打开|切换到|切换)\s*[「“]?"+Regex.Escape(x.Name)+@"[」”]?(?:的)?(?:账号|窗口)?[。！]?$"));
        var fresh=Regex.Match(question,@"^(?:按|当作|当成|这是|我是)?(?:白号|新号)(?:起步|开始|冷启动)?[，,：:\s]*(.*)$",RegexOptions.Singleline);
        if(fresh.Success){if(fresh.Groups[1].Value.Trim()=="")input.Clear();FreshSheet(fresh.Groups[1].Value.Trim());return;}
        var watch=Regex.Match(question,@"^(?:帮我|请|以后)?(?:持续|长期|重点|每小时|每天)?(?:关注|跟踪|监控|订阅关键词)[：:\s]*(.{2,70})$");
        if(watch.Success){
            string word=watch.Groups[1].Value.Trim().Trim('。','“','”','「','」');
            state.Keywords=string.Join("，",Radar.WatchTerms(state.Keywords+"，"+word));
            Remember(new Turn{Fresh=state.Fresh(state.Focus),Task="关注",Ask=question,Scope=state.Focus,When=Studio.Stamp(),Reply="已加入关注词「"+word+"」。在热点页点「关注」查看匹配内容。"+(state.WatchOnline?"已启用网页检索。":"目前从订阅中匹配，可在订阅设置中开启独立网页检索。")});
            input.Clear();Persist();RenderWork();return;
        }
        if(Studio.Has(question,@"^(打开|切换到|切换)\s*")&&a!=null&&question.Length<=a.Name.Length+8){input.Clear();Launch(a);return;}
        if(Studio.Has(question,@"^(查看|打开|看看|进入)?(我的)?(选题库|排期表|内容排期)$")){input.Clear();Go("ideas");return;}
        if(Studio.Has(question,@"^(查看|打开|看看|进入)?(我的)?(所有账号|账号列表|账号管理)$")){input.Clear();Go("all");return;}
        if(Studio.Has(question,@"^(查看|打开|看看|进入)?(我的)?(热点列表|热点中心|热点榜)$")){input.Clear();Go("radar");return;}
        if(Studio.Has(question,@"^(打开|设置|修改)?(我的)?(账号画像|定位设置|画像设置)$")){ProfileSheet();return;}
        if(PlanReply(question))return;
        if(pieceName==""&&state.Focus==""){
            var hit=Accounts().Where(x=>Studio.Has(question,@"^(?:请|帮我)?(?:给|为|分析|诊断)[「“]?"+Regex.Escape(x.Name)+@"(?:[」”\s，,的]|账号|做|找|写|推荐|生成|$)")).ToList();
            if(hit.Count==1){state.Focus=hit[0].Id;ideaQuery="";ideaFilter="全部";}
        }
        if(Studio.Has(question,"^打开模型|^设置模型|^配置模型|^设置API")){Settings();return;}
        if(Studio.Has(question,"^忽略|^不参考")&&question.Contains("对标")){
            input.Clear();Toast("可在账号画像中管理已选参考，候选不会自动采用。");return;
        }
        var scope=state.Focus;
        var content=piece;var file=video;var label=pieceName;
        input.Clear();pieceName=piece=video="";
        StartTurn(scope,question,content,file,label,false);
    }
    readonly DispatcherTimer waitClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    readonly Stopwatch elapsed=new Stopwatch();
    void ShowElapsed(){
        if(job==null||progressLabel==null||section!="chat"||!IsVisible)return;
        int secs=(int)elapsed.Elapsed.TotalSeconds;
        progressLabel.Text=working+(secs>=3?"  ·  "+secs+" 秒":"")+(secs>=18?"\n可以先去看热点，完成后回到创作助手查看。":"");
    }
    Turn failedTurn;
    string retryBody="",retryPath="",retryLabel="",retryTask="";
    async void StartTurn(string scope,string question,string material,string file,string label,bool background,string task="",List<SourceItem> refs=null){
        if(job!=null||quitting||storageChanging)return;
        if(!background)showStart=false;
        job=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
        var msg=new Turn{Fresh=state.Fresh(scope),Scope=scope,Ask=question,When=Studio.Stamp(),Task=task!=""?task:file!=""?"视频分析":Studio.Route(question),Attachment=label};
        if(refs!=null)msg.Sources=refs.ToList();
        if(!background){failedTurn=null;retryBody=retryPath=retryLabel=retryTask="";}
        elapsed.Restart();waitClock.Start();
        if(!background){working=Studio.Cut(question,65)+"\n正在整理账号资料和来源…";RenderWork();}
        bool interrupted=false;
        try{
            await Answer(msg,material,file,job.Token);
            job.Token.ThrowIfCancellationRequested();
        }catch(OperationCanceledException){interrupted=true;
            if(!background&&scope==state.Focus){
                if(input.Text==""&&pieceName==""&&task==""){input.Text=question;piece=material;video=file;pieceName=label;}
                Toast("已停止本次任务。");
            }
            return;}
        catch(Exception ex){
            msg.Reply="这一步没有完成。"+Studio.Cut(Studio.Clean(ex.Message),220);
            msg.Task="提示";
            if(!background){failedTurn=msg;retryBody=material;retryLabel=label;retryPath=file;retryTask=task;}
        }finally{
            waitClock.Stop();elapsed.Stop();job.Dispose();job=null;working="";
            if(!quitting&&(interrupted||background||scope!=state.Focus||section!="chat"))RenderWork();
        }
        if(quitting)return;
        Remember(msg);
        Persist();
        if(section=="chat"&&scope==state.Focus){if(background)showStart=false;RenderWork();}
        else Toast((msg.Task=="提示"?"任务未完成":"已完成"+msg.Task)+"，回到创作助手查看。");
    }
    void ProgressText(string s){working=s;if(section=="chat"&&job!=null&&progressLabel!=null)progressLabel.Text=s;}
 }
}
