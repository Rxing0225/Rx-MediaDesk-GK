using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace RxMedia {
 public partial class Desk {
    bool Current(Turn t){return t.Scope==state.Focus&&t.Fresh==state.Fresh(t.Scope);}
    const string StarterQuestion="只按我填写的新方向，给我 3 条抖音首发选题。按 1. 2. 3. 编号，每条第一行只放 14 字内的标题，第二行用不超过 55 字写一个具体场景、一个动作和结尾的变化。三条场景与结尾都要不同，别用「解决某某问题」来解释。不要前言、标签和总结。";
    void FirstTopics(){
        var account=Selected();
        if(job!=null||input.Text.Trim()!=""||pieceName!=""){Toast("请先处理输入框里的内容或等待当前任务完成。");return;}
        var site=account!=null&&account.Sites.Count==1?Site.Get(account.Sites[0]).Name:"";
        string ask=StarterQuestion.Replace("抖音",site);
        if(!state.Fresh(state.Focus))ask=ask.Replace("我填写的新方向","我的定位和作品");
        if(Dance(state.P(state.Focus)))ask="只按我的舞蹈号定位和待发片描述，提出3条后续手势舞新选题。保留人物、穿搭和风格，避开原片的动作组合。第一条只换起手，第二条只换重拍手势，第三条只换收尾。每条只描述新动作，不再复述保留部分。动作必须彼此不同、能在正面半身镜头看清。按 1. 标题、2. 标题、3. 标题 编号，标题14字内独占一行。下一行写新动作与测试目标，合计50字以内。不写故事、配角、前言和总结。";
        if(state.For("选题推荐")==null){Prepare(ask);Toast("请先连接模型，然后发送。");return;}
        StartTurn(state.Focus,ask,"","","",false,"选题推荐");
    }
    void FreshSheet(string seed=""){
        var a=Selected();
        if(a==null){Toast("先在右上角选择一个账号。");return;}
        if(job!=null){Toast("请等待当前任务完成。");return;}
        string id=a.Id;bool before=state.Fresh(id);
        Profile saved;state.FreshProfiles.TryGetValue(id,out saved);
        var s=new Sheet(this,"白号起步 · "+Studio.Cut(a.Name,18),saved==null?"旧作品、旧对话和运营记录留在原方向。可随时切回。":"会沿用上次白号方向的资料、已选参考和选题。修改方向会开启新对话。",576);
        s.Height=425;
        s.Label("准备做什么内容？");
        var direction=A11y(Field(s.Body,seed!=""?seed:saved==null?"":saved.Position,104,1200),"新号方向");
        Add(s.Body,M(Para("写下人物特点、内容风格和制作条件即可。保存后会锁定方向，随时可以修改。",13,Sub),0,9));
        Action<bool> save=generate=>{
            string text=Studio.Clean(direction.Text.Trim());
            if(text==""){s.Fail("请先填写一个方向，例如「一个人也能做的通勤穿搭」。");s.Aim(direction);return;}
            if(job!=null||pieceName!=""||input.Text!=""&&seed==""){s.Fail("创作助手还有任务或未发的内容，处理后再继续。");return;}
            if(!before)state.FreshIds.Add(id);
            bool changed=saved==null||saved.Position!=text;
            var next=saved==null?new Profile():Studio.Json().Deserialize<Profile>(Studio.Json().Serialize(saved));
            next.Position=text;next.Locked=true;next.Auto=false;
            if(changed)next.Diagnosis=next.LastScan="";
            state.FreshProfiles[id]=next;
            var cut=new Turn{Scope=id,Fresh=true,Task="新对话",When=Studio.Stamp()};
            if(changed)state.Turns.Add(cut);
            if(!Persist()){
                if(saved==null)state.FreshProfiles.Remove(id);else state.FreshProfiles[id]=saved;
                if(!before)state.FreshIds.Remove(id);
                if(changed)state.Turns.Remove(cut);s.Fail("保存失败，原资料已保留。");return;
            }
            s.Close();if(seed!="")input.Clear();showStart=true;Go("chat");
            if(generate)FirstTopics();else if(state.For("选题推荐")==null)Toast("方向已保存。现在可以手动建选题，或连接模型生成。 ");else Toast("已保存新方向。点「生成首批选题」即可开始。");
        };
        if(state.For("选题推荐")==null)s.ActionBar("保存方向",()=>save(false));else{
        Add(s.Buttons,Small("仅保存方向",()=>save(false))).HorizontalAlignment=HorizontalAlignment.Left;
        s.ActionBar("保存并出 3 个选题",()=>save(true));}
        s.Loaded+=(sender,args)=>s.Aim(direction);s.ShowDialog();
    }
    void BackToHistory(){
        string id=state.Focus;
        if(job!=null||pieceName!=""||input.Text!=""){Toast("请先处理当前任务或草稿。");return;}
        if(!state.FreshIds.Remove(id))return;
        if(!Persist()){state.FreshIds.Add(id);return;}
        showStart=true;Go("chat");Toast("已恢复原画像。新方向的选题和对话仍保留。");
    }
    static string PublicTags(Profile profile){
        return string.Join(" ",Regex.Matches(profile.Material??"", @"(?:^|\s)#([\p{L}\p{N}]{2,16})").Cast<Match>().Select(m=>m.Groups[1].Value).Distinct().Take(4));
    }
    void PeerSearch(){
        if(job!=null)return;
        var p=state.P(state.Focus);
        var s=new Sheet(this,"找创作者","选择平台后用浏览器搜索。只发送你确认的搜索词。找到作者后复制个人主页链接，回这里添加候选。",556);
        s.Height=510;
        s.Label("搜索词（一次尝试一个方向）");
        var term=A11y(Field(s.Body,Studio.Cut(p.Filter!=""?p.Filter:Dance(p)?"手势舞 卡点 对口型":PublicTags(p),70),38,100),"创作者搜索词");
        var buttons=Add(s.Body,M(new WrapPanel(),0,8));
        var sites=new[]{"抖音","哔哩哔哩","YouTube"};
        var paths=new[]{"https://www.douyin.com/search/{0}?type=user","https://search.bilibili.com/upuser?keyword={0}","https://www.youtube.com/results?search_query={0}"};
        for(int i=0;i<sites.Length;i++){
            int k=i;
            Add(buttons,M(Soft(sites[i],()=>{
                string q=term.Text.Trim();
                if(q.Length==0){s.Fail("先输入领域关键词，如「寓言故事」。");s.Aim(term);return;}
                OpenLink(string.Format(paths[k],Uri.EscapeDataString(q)));
            }),0,0,8));
        }
        s.Label("个人主页链接（每行一个，最多 8 个）");
        var links=A11y(Field(s.Body,"",99,4200),"候选主页链接");
        s.ActionBar("添加候选",()=>{
            var found=Links(links.Text).Where(Radar.IsCreator).Distinct().ToList();
            if(found.Count==0){s.Fail("请粘贴作者主页，不要粘贴单条视频、短链接或「我的」页面。");s.Aim(links);return;}
            if(job!=null){s.Fail("当前任务尚未完成。");return;}
            s.Close();StartTurn(state.Focus,"作为对标\n"+string.Join("\n",found),"","","",false,"对标发现");
        });
        s.ShowDialog();
    }
    static string ReviewNote(string text){
        if(string.IsNullOrEmpty(text))return "";
        var headings=Regex.Matches(text,@"(?m)^[ \t*#]*标题[：:]\s*([^\r\n]+)");
        var distinct=new HashSet<string>();
        for(int k=0;k<headings.Count;k++){
            var heading=headings[k];string title=heading.Groups[1].Value.Trim('*',' ');
            if(!distinct.Add(title))return "不同版本用了相同的标题，建议按平台调整开头。";
            var m=Regex.Match(title,@"([1-9一二两三四五六七八九十]|10)\s*步");
            if(!m.Success)continue;
            int start=heading.Index+heading.Length,end=k+1==headings.Count?text.Length:headings[k+1].Index;
            string body=text.Substring(start,end-start);
            int count=Regex.Matches(body,@"[①②③④⑤⑥⑦⑧⑨⑩]").Count;
            if(count==0)count=Regex.Matches(body,@"(?m)^[ \t]*(?:正文[：:]\s*)?[1-9][.、．](?!\d)").Count;
            if(count>1&&count!=Numeral(m.Groups[1].Value))return "标题写了“"+m.Value+"”，正文识别到 "+count+" 项。复制前请核对步骤数量。";
        }
        return "";
    }
    static string PublishText(string raw){
        return Regex.Split(raw??"", @"(?m)^[\t *#]*内部备注[\t *]*[：:]")[0].TrimEnd();
    }
    static string NoteText(string raw){
        var split=Regex.Split(raw??"", @"(?m)^[\t *#]*内部备注[\t *]*[：:]");
        return string.Join("\n",split.Skip(1)).Trim();
    }
    static string BodyOf(string text){
        string t=(text??"").Trim(),title=TitleOf(t);
        if(title=="")return t;
        int i=t.IndexOf('\n');
        if(i>=0&&t.Substring(0,i).Replace("**","").Trim(' ','#','\r','*')==title)return t.Substring(i+1).Trim();
        if(t.StartsWith(title+"｜"))return t.Substring(title.Length+1).Trim();
        return t==title?"":t;
    }
    static string TitleOf(string body){
        var head=(body??"").Split('\n').Select(x=>x.Replace("**","").Trim(' ','#','\r','*')).FirstOrDefault(x=>x.Length>0)??"";
        if(head.IndexOf('｜')>0&&!(body??"").Trim().Contains("\n"))head=head.Substring(0,head.IndexOf('｜'));
        return Studio.Cut(Regex.Replace(head,@"^(?:选题\s*)?(?:\d{1,2}[.．、)）:：]\s*)?(?:标题[：:]\s*)?","").Trim('《','》','“','”'),70);
    }
    static List<string> ChoicesOf(string body){
        var result=new List<string>();
        var markers=Regex.Matches(body,@"(?m)^[ \t]*(?:#{1,4}[ \t]+)?(?:\*\*)?(?:选题[ \t]*)?(\d{1,2})(?:[.．、）):：](?!\d))[ \t]*(?:\*\*)?(?=\S)");
        if(markers.Count<2||markers.Count>30)return result;
        for(int i=0;i<markers.Count;i++){
            if(int.Parse(markers[i].Groups[1].Value)!=i+1)return new List<string>();
            int start=markers[i].Index+markers[i].Length;
            int end=i+1==markers.Count?body.Length:markers[i+1].Index;
            result.Add(body.Substring(start,end-start).Trim());
        }
        return result;
    }
    static int Numeral(string t){
        int n;if(int.TryParse(t,out n))return n;
        if(t=="两")return 2;
        if(t.Length==1)return "零一二三四五六七八九十".IndexOf(t);
        var parts=t.Split('十');
        return parts.Length==2?(parts[0]==""?1:Numeral(parts[0]))*10+(parts[1]==""?0:Numeral(parts[1])):-1;
    }
    static string TimeOf(string ask){
        var m=Regex.Match(ask,@"(上午|早上|中午|下午|傍晚|晚上|今晚|明晚|凌晨)?\s*([0-9]{1,2}|[一二三四五六七八九十两]{1,3})\s*(?:(?:点|时)(半|[0-9]{1,2}分?)?|[:：]([0-9]{2}))");
        if(!m.Success)return "";
        string part=m.Groups[1].Value,minute=(m.Groups[3].Value+m.Groups[4].Value).TrimEnd('分');
        int h=Numeral(m.Groups[2].Value),n=minute==""?0:minute=="半"?30:int.Parse(minute);
        if(h<0||h>23||n>59||part!=""&&h>12)return "?";
        if(h==12&&Studio.Has(part,"早上|上午|凌晨"))h=0;
        else if(h<12&&(Studio.Has(part,"下午|傍晚|晚")||part=="中午"&&h<=3))h+=12;
        return h.ToString("00")+":"+n.ToString("00");
    }
    bool PlanReply(string question){
        if(!Studio.Has(question,@"^(?:请|帮我|请帮我)?(把|将|保存|收藏|加入|存入|安排|排期|第|选|存下).{0,40}(选题库|存为选题|排到|安排|排在|排期|明天|后天|明晚|今晚|存起来|存入)"))return false;
        var last=state.Turns.Where(Current).Reverse().TakeWhile(t=>t.Task!="新对话")
            .FirstOrDefault(t=>!Studio.Has(t.Task,"提示|对标发现|补充资料|关注"));
        if(last==null){Toast("先生成一组选题，或从「选题与排期」新增。");return true;}
        var m=Regex.Match(question,@"第\s*([0-9]{1,2}|[一二三四五六七八九十两]{1,3})\s*(条|个|项|篇|则|种|套|号|选题|标题|$)");
        int index=m.Success?Numeral(m.Groups[1].Value):0;
        var options=ChoicesOf(last.Reply);
        if(m.Success&&(index<1||index>options.Count)){Toast("上一条回复中没找到该编号，请点原回复下方的「存入选题 / 排期」。");return true;}
        string at=TimeOf(question);
        if(at=="?"){Toast("请检查时间，例如「明天下午三点」或「15:30」。");return true;}
        int offset=question.Contains("后天")?2:Studio.Has(question,"明天|明晚")?1:0;
        DateTime? day=offset!=0||Studio.Has(question,"今天|今晚")?DateTime.Today.AddDays(offset):new DateTime?();
        EditIdea(null,last.Reply,last.Sources,last.Scope,day,at,index,question);
        return true;
    }
    // A card's body is material. It must never be parsed as a command or an account switch.
    void FromCard(string scope,string question,string body,string label,string task,List<SourceItem> sources=null){
        if(job!=null){Toast("请等待当前任务完成。");return;}
        if(scope!=""&&!Accounts().Any(a=>a.Id==scope)){Toast("请先恢复该选题对应的账号。");return;}
        if(!string.IsNullOrWhiteSpace(input.Text)||pieceName!=""){Toast("输入框有未发送的内容，请先发送或清空。");return;}
        if(!SwitchFocus(scope,false))return;Go("chat");
        StartTurn(scope,question,Studio.Clean(body),"",label,false,task,sources);
    }
    void EnterProfile(Entry account){
        if(job!=null){Toast("当前任务进行中，请稍后打开画像。");return;}
        if(state.Focus!=account.Id&&(input.Text!=""||pieceName!="")){Toast("请先处理创作助手中的草稿，再切换账号。");return;}
        if(!SwitchFocus(account.Id,false))return;showStart=true;Go("chat");ProfileSheet();RenderWork();
    }
 }
}
