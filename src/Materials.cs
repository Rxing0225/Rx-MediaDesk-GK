using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Automation;
using System.Threading;
using TextFieldParser=Microsoft.VisualBasic.FileIO.TextFieldParser;
namespace RxMedia {
 public class Materials {
    static string Table(List<string[]> rows){
        if(rows.Count==0)throw new InvalidDataException("表格中没有可用行。");
        var head=rows[0];var take=Enumerable.Range(0,head.Length).Where(i=>Studio.Has(head[i],"标题|作品|日期|时间|名称|粉丝|标签|简介|正文|笔记|视频|展示|播放|点赞|互动|收藏|转发|评论|完播|分享|性别|地区|曝光|阅读|浏览|点击|内容|数据|涨粉|文案|链接|title|description|caption|publish|view|impression|like|comment|follower|share|day|date|post|url|content|watch|rate|name|note")&&!Studio.Has(head[i],"密钥|密码|授权|手机|电话|邮箱|证件|私信|cookie|token|password|secret|key|auth|session|phone|email")).Take(38).ToArray();
        if(take.Length==0)throw new InvalidDataException("首行需要包含标题、日期、正文、播放、粉丝、评论等表头。");
        var sb=new StringBuilder();
        foreach(var row in rows){
            sb.AppendLine(string.Join(" | ",take.Select(i=>i<row.Length?Studio.Cut((row[i]??"").Replace("\n"," "),300):"")));
            if(sb.Length>22000)break;
        }
        return Studio.Clean(sb.ToString());
    }
    static string Excel(string file){
        using(var zip=ZipFile.OpenRead(file)){
            var shared=new List<string>();var strings=zip.GetEntry("xl/sharedStrings.xml");
            if(strings!=null)using(var s=strings.Open())
                shared=Radar.Xml(s).Descendants().Where(x=>x.Name.LocalName=="si").Select(x=>x.Value).ToList();
            var page=zip.Entries.FirstOrDefault(x=>Regex.IsMatch(x.FullName,@"^xl/worksheets/sheet\d+\.xml$"));
            if(page==null)throw new InvalidDataException("未找到工作表。");
            var rows=new List<string[]>();
            using(var s=page.Open())foreach(var row in Radar.Xml(s).Descendants().Where(x=>x.Name.LocalName=="row").Take(301)){
                var cells=new string[256];int pos=0;
                foreach(var c in row.Elements().Where(x=>x.Name.LocalName=="c")){
                    var address=((string)c.Attribute("r")??"").TakeWhile(char.IsLetter);
                    if(address.Any())pos=address.Aggregate(0,(sum,ch)=>sum*26+ch-'A'+1)-1;
                    if(pos<0||pos>=cells.Length)continue;
                    string v=c.Elements().Where(z=>z.Name.LocalName=="v"||z.Name.LocalName=="is").Select(z=>z.Value).FirstOrDefault()??"";
                    int n;
                    if((string)c.Attribute("t")=="s"&&int.TryParse(v,out n)&&n>=0&&n<shared.Count)v=shared[n];
                    cells[pos++]=v;
                }
                if(cells.Any(v=>!string.IsNullOrEmpty(v)))rows.Add(cells);
            }
            return Table(rows);
        }
    }
    public static string Read(string file,string root){
        var path=Path.GetFullPath(file);
        if(path.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)||
           Studio.Has(path,@"[\\/](RxMediaProfiles|User Data|Cookies|Network)[\\/]|(password|cookie|密码|凭据|密钥|token|login data|session)"))throw new InvalidDataException("请使用单独导出的作品表或正文，不要导入登录资料。");
        if(new FileInfo(file).Length>12*1024*1024)throw new InvalidDataException("请截取 12 MB 以内的作品数据。");
        string ext=Path.GetExtension(file).ToLowerInvariant();
        if(ext==".xlsx")return Excel(file);
        if(!Studio.Has(ext,@"^\.(csv|tsv|txt|srt|vtt|md)$"))throw new InvalidDataException("请选择 XLSX、CSV、TSV、TXT、MD、SRT 或 VTT。");
        string text;
        try{text=File.ReadAllText(file,new UTF8Encoding(false,true));}
        catch(DecoderFallbackException){text=File.ReadAllText(file,Encoding.GetEncoding(936));}
        if(ext==".csv"||ext==".tsv"){
            using(var parser=new TextFieldParser(new StringReader(text))){
                parser.HasFieldsEnclosedInQuotes=true;
                parser.SetDelimiters(ext==".tsv"||text.Split('\n')[0].Contains("\t")?"\t":",");
                var rows=new List<string[]>();
                while(!parser.EndOfData&&rows.Count<301)rows.Add(parser.ReadFields());
                return Table(rows);
            }
        }
        return Studio.Clean(Studio.Cut(text,22000));
    }
    public static bool Douyin(string address){
        Uri u;return Uri.TryCreate(address,UriKind.Absolute,out u)&&Studio.Has(u.Host,@"(^|\.)douyin\.com$");
    }
    public static bool SelfPage(string address){
        return Douyin(address)&&new Uri(address).AbsolutePath.TrimEnd('/')=="/user/self";
    }
    // On Douyin the public Works tab has a different panel from private works,
    // favorites and history. A missing panel must not fall back to scraping the page.
    public static string DouyinTitle(string label,string url){
        if(!Douyin(url)||!Studio.Has(new Uri(url).AbsolutePath,@"^/(video|article|note)/\d+/?$"))return "";
        var text=Regex.Replace(label??"",@"\s+"," ").Trim();
        if(text.Length<3||text.Length>800||Studio.Has(text,"私密|仅自己可见|好友可见|抖音号|验证码|密码|登录|私信|token|cookie|https?://"))return "";
        var m=Regex.Match(text,@"^(?:.{1,50}?[：:]\s*)?(.{2,320}?)\s+[0-9.]+(?:万|亿|[wWkK])?\+?\s+\1$");
        if(m.Success)text=m.Groups[1].Value;
        else {
            text=Regex.Replace(text,@"^.{1,36}?[：:]\s*","");
            text=Regex.Replace(text,@"\s+[0-9.]+(?:万|亿|[wWkK])?\+?$","").Trim();
        }
        if(text.Length<2||text.Length>320||Studio.Has(text,@"1[3-9]\d{9}|[\w.+-]+@[\w.-]+\.\w+"))return "";
        return Studio.Clean(text);
    }
    static string[] VisibleDouyin(AutomationElement doc,string clean){
        var works=doc.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"semiTabPanelvideo"));
        if(works==null||works.Current.IsOffscreen)return new[]{clean,""};
        var filter=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink);
        var links=works.FindAll(TreeScope.Descendants,filter);
        // Chromium exposes the list as a following sibling of the tab panel on some builds.
        if(links.Count==0){
            var walker=TreeWalker.ControlViewWalker;
            var sibling=works;
            for(int i=0;i<10;i++){
                sibling=walker.GetNextSibling(sibling);
                if(sibling==null)break;
                if(sibling.Current.AutomationId.StartsWith("semiTab")||sibling.Current.ControlType==ControlType.Tab)break;
                if(sibling.Current.ControlType==ControlType.List&&!sibling.Current.IsOffscreen){
                    links=sibling.FindAll(TreeScope.Descendants,filter);break;
                }
            }
        }
        var titles=new List<string>();
        foreach(AutomationElement link in links){
            if(titles.Count==30)break;
            var props=link.Current;if(props.IsOffscreen||props.IsPassword)continue;
            object value;if(!link.TryGetCurrentPattern(ValuePattern.Pattern,out value))continue;
            string title=DouyinTitle(props.Name,((ValuePattern)value).Current.Value);
            if(title!=""&&!titles.Contains(title))titles.Add(title);
        }
        return new[]{clean,string.Join("\n",titles)};
    }
    // Read only public text labels in the visible creator page of the selected profile.
    // No address-bar text, cookies, credential fields, DevTools or browser storage.
    public static string[] VisibleProfile(IntPtr handle,string expected){
        if(handle==IntPtr.Zero)return null;
        try{
            var win=AutomationElement.FromHandle(handle);
            var doc=win.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
            if(doc==null||doc.Current.IsOffscreen)return null;
            object pattern;
            if(!doc.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return null;
            string raw=((ValuePattern)pattern).Current.Value;
            if(!Radar.IsCreator(raw)&&!SelfPage(raw))return null;
            var clean=new Uri(raw).GetLeftPart(UriPartial.Path).TrimEnd('/');
            if(!string.IsNullOrEmpty(expected)&&!string.Equals(expected.TrimEnd('/'),clean,StringComparison.OrdinalIgnoreCase))return null;
            if(Douyin(clean))return VisibleDouyin(doc,clean);
            var text=new List<string>();
            var matches=doc.FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink)));
            foreach(AutomationElement item in matches){
                if(text.Count>=100)break;
                var props=item.Current;if(props.IsOffscreen||props.IsPassword)continue;
                var value=props.Name.Trim();
                if(value.Length>1&&value.Length<350&&!Studio.Has(value,"登录|私信|密码|验证码|cookie|token|账户安全|退出|个人设置|消息中心"))text.Add(value);
            }
            return new[]{clean,Studio.Clean(string.Join("\n",text.Distinct()))};
        }catch{return null;}
    }
    static string Executable(string name){return RuntimeTools.PathOf(name);}
    static byte[] ReadTool(string exe,string arguments,CancellationToken ct){
        using(var proc=Process.Start(new ProcessStartInfo(Executable(exe),arguments){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}))
        using(var t=CancellationTokenSource.CreateLinkedTokenSource(ct))
        using(var result=new MemoryStream()){
            proc.BeginErrorReadLine();t.CancelAfter(30000);
            using(t.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch{}})){
                proc.StandardOutput.BaseStream.CopyTo(result);proc.WaitForExit();
                ct.ThrowIfCancellationRequested();
                if(proc.ExitCode!=0||result.Length==0)throw new InvalidDataException("没有读取到视频画面，请检查格式。");
                return result.ToArray();
            }
        }
    }
    public static List<string> Frames(string file,int count,CancellationToken ct){
        if(!Studio.Has(Path.GetExtension(file),@"^\.(mov|mp4|mkv|webm|avi)$")||file.Contains("\""))throw new InvalidDataException("视频文件类型无效。");
        string input=" -protocol_whitelist file -i \""+Path.GetFullPath(file)+"\" ";
        double seconds;
        if(!double.TryParse(Encoding.UTF8.GetString(ReadTool("ffprobe","-v error -show_entries format=duration -of csv=p=0"+input,ct)),NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)||seconds<=0)
            throw new InvalidDataException("无法获取视频时长。");
        var frames=new List<string>();
        for(int i=0;i<count;i++){
            string at=(Math.Min(Math.Max(0,seconds-0.12),seconds*(i+.2)/count)).ToString("0.000",CultureInfo.InvariantCulture);
            frames.Add(Convert.ToBase64String(ReadTool("ffmpeg","-v error -ss "+at+input+"-frames:v 1 -an -vf scale=512:512:force_original_aspect_ratio=decrease -q:v 5 -f image2pipe -vcodec mjpeg pipe:1",ct)));
        }
        return frames;
    }
 }
}
