using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DrawingPath=System.Windows.Shapes.Path;

namespace RxMedia {
 public partial class Desk {
    static Border Art(int i){
        string[] paths={
          "M13 2 C15 9 22 10 21 16 C20 23 5 25 3 15 C2 11 5 8 7 7 C6 11 9 13 9 13 C10 8 14 6 13 2 Z M9 21 Q8 18 12 15 Q16 17 15 21",
          "M4 4 H20 Q22 4 22 7 V15 Q22 18 19 18 H13 L7 22 V18 H4 Q2 18 2 15 V7 Q2 4 4 4 Z M7 9 H17 M7 13 H13",
          "M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M15 15 L22 22 M10 7 V13 M7 10 H13",
          "M4 21 V13 M10 21 V8 M16 21 V12 M22 21 V4 M3 8 L10 3 L15 6 L21 1"
        };
        string[] fg={"#E36026","#7858D6","#126BDC","#0A907A"},bg={"#FFF1E7","#F0ECFF","#E8F2FF","#E1F7F2"};
        var pen=new DrawingPath{Data=Geometry.Parse(paths[i]),Width=19,Height=19,Stroke=C(fg[i]),StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var box=Box(pen,bg[i],11);box.Width=box.Height=36;box.VerticalAlignment=VerticalAlignment.Center;return box;
    }
    static FrameworkElement Shine(){
        var p=new DrawingPath{Data=Geometry.Parse("M20,4 C23,18 25,20 39,23 C25,26 23,28 20,42 C17,28 15,26 1,23 C15,20 17,18 20,4 Z M38,0 Q39,7 46,8 Q39,9 38,16 Q37,9 30,8 Q37,7 38,0 Z"),Width=38,Height=35,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
        p.Fill=new LinearGradientBrush(Color.FromRgb(114,73,238),Color.FromRgb(2,145,246),28);return p;
    }
    void Prepare(string text){
        if(job!=null)return;
        if(pieceName!=""){Toast("已附加资料，请先移除附件，再使用示例。");return;}
        if(input.Text.Length>0&&input.Text!=text){
            if(MessageBox.Show(this,"用这条示例替换当前输入内容？","使用示例",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        }
        input.Text=text;input.Focus();input.CaretIndex=input.Text.Length;
    }
    bool Helpful(Turn t){return Current(t)&&t.Task!="新对话"&&t.Task!="提示"&&t.Task!="补充资料"&&t.Task!="关注"&&t.Reply!="";}
    bool Direction(){return Selected()!=null&&(state.P(state.Focus).Position.Trim()!=""||state.P(state.Focus).Diagnosis!="");}
    int NextAction(){
        if(Accounts().Count==0)return 0;
        if(!Direction())return 2;
        if(state.Ideas.Any(x=>x.Scope==state.Focus&&LiveIdea(x)))return 5;
        if(state.Providers.Count==0)return 1;
        if(!state.Turns.Any(Helpful))return 3;
        return 4;
    }
    void ChooseDirection(){
        if(ProtectDraft())return;
        if(Accounts().Count==0){EditAccount(null);return;}
        var s=new Sheet(this,"确定创作账号","选好账号后，有作品可以导入，新号只需要写一句方向。",495){Height=330};
        var current=Accounts();
        s.Label("这次要运营哪个账号？");
        var pick=A11y(Add(s.Body,Pick(current,current.FindIndex(x=>x.Id==state.Focus))),"选择创作账号");
        Action<bool> start=clean=>{
            var a=pick.SelectedItem as Entry;
            if(a==null){s.Fail("请先选择一个账号。");s.Aim(pick);return;}
            if(!SwitchFocus(a.Id,false)){s.Fail("暂时无法切换账号，请检查草稿与数据目录。");return;}
            s.Close();showStart=true;Go("chat");if(clean)FreshSheet();else{ProfileSheet();RenderWork();}
        };
        Add(s.Buttons,Soft("白号起步",()=>start(true))).HorizontalAlignment=HorizontalAlignment.Left;
        s.ActionBar("查看 / 导入作品",()=>start(false));s.ShowDialog();
    }
        void GuideStep(int step){
        if(step==0){EditAccount(null);return;}
        if(step==1){Settings();return;}
        if(step==2){if(Selected()==null)ChooseDirection();else{showStart=true;Go("chat");ProfileSheet();RenderWork();}return;}
        if(step==3){showStart=true;Go("chat");Prepare("只按我的账号定位，给出 3 个下次发布的选题。按 1. 2. 3. 编号，每条独立一段，包含短标题和一句具体做法。");return;}
        if(step==4&&state.Turns.Where(Current).Reverse().TakeWhile(t=>t.Task!="新对话").Take(12).Any(t=>Helpful(t)&&t.Task!="对标发现")){showStart=false;Go("chat");Toast("在回复下方点「存第 1 条」或「存入选题 / 排期」。");return;}
        if(step==4){Go("radar");Toast("点感兴趣的内容下方的「加入选题」，再选择日期。");return;}
        Go("ideas");
    }
    static readonly string[] stepNames={"添加第一个账号","连接创作模型","告诉助手你在做什么","从一个问题开始","保存第一个选题","查看选题和排期"};
    static readonly string[] stepActions={"添加账号","连接模型","导入作品","试用示例","去保存","打开选题"};
    string StepTip(int n){
        if(n==2&&Selected()==null)return "先选一个创作账号，避免把不同账号的资料混在一起。";
        return new[]{"选择平台和浏览器，首次打开后手动登录。","生成内容需要模型。只记灵感和排期可以跳过。","有作品就导入。新号或转方向，选「白号起步」。","点示例填入输入框，确认后发送。","从助手回复或热点加入选题，也可手动记录。","发布后回来记录效果，看看下一次可以改进什么。"}[n];
    }
    void Tour(){
        var s=new Sheet(this,"快速上手","按当前账号显示进度。模型可选，发布由你手动完成。",555);
        int next=NextAction();
        bool[] done={Accounts().Count>0,state.Providers.Count>0,Direction(),state.Turns.Any(Helpful),state.Ideas.Any(x=>x.Scope==state.Focus&&LiveIdea(x))};
        var order=new[]{0,2,1,3,4};
        Add(s.Body,Soft("跳过模型，直接记录选题",()=>{s.Close();NewIdea();})).HorizontalAlignment=HorizontalAlignment.Left;
        for(int i=0;i<5;i++){
            int k=order[i];
            var g=GridOf("35,*,Auto");
            var num=Box(Center(Txt(done[k]?"✓":(i+1).ToString(),14,done[k]?Green:Blue,true)),done[k]?"#DDF7EB":Pale,15);num.Height=num.Width=29;
            num.VerticalAlignment=VerticalAlignment.Center;Add(g,num);
            var text=Add(g,M(Stack(),7,1,8,1),1);
            Add(text,Txt(stepNames[k],14,Ink,true));Add(text,M(Para(done[k]?new[]{"已添加账号，可随时在左侧切换。","已保存模型，不需要再次填写。","已有定位或诊断结果，可随时修改。","可通过右上角的历史按钮回看。","在选题与排期页填写发布结果。"}[k]:StepTip(k),12),0,3));
            Add(g,Small(done[k]?"查看":k==2&&Selected()==null?"选择账号":stepActions[k],()=>{s.Close();if(done[k]&&k==0)Go("all");else if(done[k]&&k==3)History();else if(done[k]&&k==4)Go("ideas");else GuideStep(k);}),2);
            Add(s.Body,M(Box(M(g,12,13,10,13),next==k?"#F1F7FF":"White",12,next==k?"#C6DDFF":Line),0,9));
        }
        var show=Check(s.Body,"在首页提示下一步",!state.HideIntro);
        show.Click+=(sender,e)=>{
            bool previous=state.HideIntro;state.HideIntro=show.IsChecked!=true;
            if(!Persist()){state.HideIntro=previous;show.IsChecked=!previous;s.Fail("偏好未保存，请检查数据目录。");return;}
            if(section=="chat")RenderWork();
        };
        Add(s.Buttons,Small("使用帮助",()=>{s.Close();Help();})).HorizontalAlignment=HorizontalAlignment.Left;
        s.OnlyClose();s.ShowDialog();
    }
    void GuideBanner(Panel root,int next){
        var g=GridOf("28,*,Auto,Auto,32");
        Add(g,Glyph("\uE946",18,Blue));var text=Add(g,M(Stack(),7,0,10),1);
        Add(text,Txt(stepNames[next],14,Ink,true));Add(text,M(Para(StepTip(next),12,Sub),0,3));
        var action=Add(g,Btn(next==2&&Selected()==null?"选择账号":stepActions[next],()=>GuideStep(next),"White",Blue),2);action.Padding=new Thickness(12,5,12,5);
        if(next==1||next==4)Add(g,Small("直接记选题",NewIdea),3);
        if(next==2&&Selected()!=null)Add(g,Small("白号起步",()=>FreshSheet()),3);
        Add(g,IconBtn("\uE711",()=>{state.HideIntro=true;Persist();RenderWork();Toast("提示已收起，可从「新手引导」重新查看。");},"收起提示"),4);
        var panel=Add(root,M(Box(M(g,12,11,7,11),"#EFF6FF",14,"#D9E9FF"),0,0,0,15));
        panel.MaxWidth=755;
    }
    void ChatPage(){
        progressLabel=null;
        var topGrid=Add(work,GridOf("*","Auto,*,Auto"));
        var header=Add(topGrid,GridOf("*,Auto,Auto,Auto,Auto"));
        Add(header,Txt("创作助手",21,Ink,true));Add(header,ContextPick(),1);
        Add(header,M(Small(Selected()==null?"创作方向":state.Fresh(state.Focus)?"白号 · 画像":"账号画像",()=>{ProfileSheet();RenderWork();}),6),2);
        Add(header,M(IconBtn("\uE81C",History,"历史对话"),6),3);
        Add(header,M(IconBtn("\uE710",NewThread,"新对话"),2),4);
        var all=state.Turns.Where(Current).ToList();
        int first=all.FindLastIndex(x=>x.Task=="新对话")+1;
        var current=all.Skip(first).ToList();
        bool welcome=(showStart||current.Count==0)&&job==null;
        if(welcome){
            var body=M(Stack(),10,12,10,15);body.MaxWidth=748;body.VerticalAlignment=VerticalAlignment.Center;
            var host=GridOf();Add(host,body);
            thread=Add(topGrid,M(Scroll(host),0,8),0,1);
            int next=NextAction();
            var pendingIdeas=state.Ideas.Where(i=>LiveIdea(i)&&(state.Focus==""||i.Scope==state.Focus)&&i.State!="已发布"&&i.State!="暂缓").ToList();
            int today=pendingIdeas.Count(i=>i.Day==DateTime.Today.ToString("yyyy-MM-dd"));
            int ready=pendingIdeas.Count(i=>i.State=="待发布");
            int late=pendingIdeas.Count(Overdue);
            if(next==0&&!state.HideIntro){
                var hero=Add(body,Center(M(Stack(true),0,0,0,9)));
                Add(hero,M(Shine(),0,0,10));Add(hero,Txt("先添加一个账号",27,Ink,true));
                Add(body,Center(M(Para("选择平台和浏览器，首次打开后手动登录。新号也能从一句方向开始。",14,Sub),0,0,0,15)));
                var actions=Add(body,Center(M(Stack(true),0,0,0,24)));
                Add(actions,Primary("添加第一个账号",()=>EditAccount(null)));
                Add(actions,M(Small("直接记选题",NewIdea),12));
                Add(actions,Small("先看热点",()=>Go("radar")));
            }else{
                if(!state.HideIntro&&next<5)GuideBanner(body,next);
                if(next==2&&Selected()!=null&&!state.HideIntro){
                    var a=Selected();
                    var line=Add(body,M(GridOf("*,Auto"),2,0,0,10));
                    Add(line,Txt("已有账号请先登录，进入个人作品页。新号可直接填写方向。",13,Sub));
                    Add(line,Small(Running(a)?"切回浏览器":"打开浏览器登录",()=>Launch(a)),1);
                }
                if(pendingIdeas.Count>0||current.Count>0){
                    var strip=Add(body,M(GridOf("*,Auto"),0,0,0,12));
                    var pills=Add(strip,new WrapPanel());
                    if(late>0)Add(pills,Small("逾期 "+late,()=>OpenIdeas("已逾期")));
                    if(today>0)Add(pills,Soft("今日排期 "+today,()=>OpenIdeas("今日")));
                    if(ready>0)Add(pills,Soft("待发布 "+ready,()=>OpenIdeas("待发布")));
                    if(pendingIdeas.Count>0&&today+ready+late==0)Add(pills,Soft("待处理 "+pendingIdeas.Count,()=>OpenIdeas("待处理")));
                    if(current.Count>0)Add(strip,Small("继续上次对话  ›",()=>{showStart=false;RenderWork();}),1);
                }
                if(next==5||state.HideIntro){
                    var hero=Add(body,Center(M(Stack(true),0,0,0,16)));
                    Add(hero,M(Shine(),0,0,10));Add(hero,Txt("今天想做点什么？",26,Ink,true));
                }
            }
            Composer(body,true);
            if(state.Providers.Count==0){
                if(next!=0){
                    var free=Add(body,Center(M(new WrapPanel(),0,12,0,0)));
                    Add(free,Small("浏览热点",()=>Go("radar")));Add(free,Small("查看排期",()=>OpenIdeas("全部")));
                    if(next!=1)Add(free,Small("直接记选题",NewIdea));
                }
                Add(body,Center(M(Para("浏览订阅、记选题和排期无需模型。生成文案时再点「连接模型」。",12,Sub),0,9)));
                return;
            }
            var tasks=Add(body,M(GridOf("*,*,*,*"),0,16,0,0));
            string[] names={"追热点","找需求","找对标","诊断账号"};
            string[] hints={"今天有哪些新动态","从真实求助中选题","筛选同领域创作者","找到下一步方向"};
            string[] examples={"结合我的账号定位，推荐今天最值得跟进的三个热点。列出适合的账号、角度和来源。","从 #红薯求助站 和海外社区里找到真实问题，整理成适合我的账号的选题。","先诊断我的账号，再找 10 个国内外对标账号，列出匹配理由，等我选择后再创作。","分析我的账号定位和历史内容，给出一个下次更新时能验证的改进建议。"};
            if(Selected()!=null&&Dance(state.P(state.Focus))){
                hints=new[]{"查找舞蹈相关热点","看观众在问什么","只选认可的创作者","核对表演方向"};
                examples=new[]{"查看订阅里最近的手势舞热点，附实际出处。没有就直说。","查找观众对手势舞的真实提问，没有原帖就给几个站内搜索词。","找 10 个国内外手势舞对标账号，先列候选，等我选择。","诊断账号，按已锁定的定位检查样片描述。保留方向，只建议下条验证一件事。"};
            }
            for(int i=0;i<4;i++){
                int k=i;var panel=Stack();var line=Add(panel,GridOf("*,Auto"));
                Add(line,Art(i)).HorizontalAlignment=HorizontalAlignment.Left;
                Add(line,Glyph("\uE8A7",11,"#8893A8"),1);
                Add(panel,M(Txt(names[i],15,Ink,true),1,10,0,4));Add(panel,M(Txt(hints[i],12,Sub),1));
                var b=Add(tasks,M(A11y(Btn(panel,()=>Prepare(examples[k]),"White",Ink,examples[i]),names[i]),i==0?0:5,0,i==3?0:5),i);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(14,12,14,13);
                b.BorderThickness=new Thickness(1);b.BorderBrush=C("#E1E7F1");
            }
            if(state.Fresh(state.Focus)){
                var row=Add(body,M(GridOf("*,Auto"),0,16));
                Add(row,Txt("当前方向  ·  "+Studio.Cut(state.P(state.Focus).Position,28),13,Sub)).ToolTip=state.P(state.Focus).Position;
                Add(row,Soft(state.Ideas.Any(x=>x.Scope==state.Focus&&x.Fresh)?"生成后续选题":"生成首批选题",FirstTopics),1);
            }
        }else{
            var container=Stack();thread=Add(topGrid,M(Scroll(container),0,12,0,10),0,1);
            if(first>0||current.Count>12)Add(container,Center(Small("查看历史对话",History)));
            foreach(var t in current.Skip(Math.Max(0,current.Count-12)))Bubble(container,t);
            if(job!=null)progressLabel=Add(container,M(Para(working,14,Blue),10,15,0,6));
            var bottom=Add(topGrid,Stack(),0,2);Composer(bottom,false);
            var target=thread;Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>target.ScrollToEnd()));
        }
    }
    void Composer(Panel parent,bool first){
        if(pieceName!=""){
            var info=Add(parent,GridOf("*,Auto"));Add(info,Txt("已附加  "+pieceName,13,Blue));
            Add(info,Small("移除",()=>{pieceName=piece=video="";RenderWork();}),1);
        }
        var box=GridOf("*","Auto,Auto");
        var border=Box(box,"White",19,"#D6DDEA");
        Add(parent,Box(M(border,0,0,0,3),"#E9EDF6",20));
        var layer=Add(box,M(GridOf(),6,5,6));
        input.Height=first?78:61;
        Add(layer,input);
        var hint=Add(layer,M(Txt(first?state.Providers.Count==0?"试试输入「打开选题库」或「关注 城市漫步」":"想做什么？比如「按我的方向，给我三个适合下次发布的选题」":"继续提问，或说明要修改的部分…",14,Sub),15,12,13,0));
        hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Top;hint.Visibility=input.Text==""?Visibility.Visible:Visibility.Collapsed;
        if(hintListener!=null)input.TextChanged-=hintListener;
        
        box.IsKeyboardFocusWithinChanged+=(s,e)=>border.BorderBrush=C(box.IsKeyboardFocusWithin?"#74AEF7":"#D6DDEA");
        var actions=Add(box,M(GridOf("Auto,*,Auto,Auto"),11,3,12,11),0,1);
        var att=Add(actions,Small("＋ 添加资料",Attach));att.ToolTip="支持作品表、字幕、文档和本地视频";
        var pick=Add(actions,M(Btn("",Settings,"#F2F5F9",Sub,"切换或管理模型"),4),1);
        Action update=()=>{
            string q=input.Text.Trim();
            hint.Visibility=q==""?Visibility.Visible:Visibility.Collapsed;
            string task=video!=""?"视频分析":Studio.Route(q);
            if(Studio.Has(q,"作为对标|加入对标|参考账号|找.*博主|寻找.*主页"))task="对标发现";
            var model=state.For(task);
            var name=model==null?"连接模型":!string.IsNullOrWhiteSpace(model.Alias)?model.Alias:model.Model;
            string text=LocalOnly(q)?"仅本机 · 不调用模型":(q==""?"":task+" · ")+name;
            pick.Content=Studio.Cut(text,22)+" ﹀";pick.ToolTip=text+"  ·  点击管理任务模型";
        };
        hintListener=(s,e)=>update();input.TextChanged+=hintListener;update();
        pick.HorizontalAlignment=HorizontalAlignment.Left;pick.FontSize=12;pick.MaxWidth=224;pick.Padding=new Thickness(11,5,11,5);
        Add(actions,M(Txt("Shift + Enter 换行",11,Sub),5,0,13),2);
        var send=Add(actions,Primary(job==null?"发送":"停止",()=>{if(job==null)Submit(input.Text);else job.Cancel();},job==null?"\uE74A":null),3);
        send.Height=35;send.Padding=new Thickness(14,0,14,0);
    }
 }
}
