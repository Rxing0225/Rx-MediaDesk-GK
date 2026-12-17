using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace RxMedia {
 public class Location {
    public string Root="",Previous="",Token="",PriorToken="";
    public static string Link(string home){return Path.GetFullPath(home).TrimEnd('\\')+".location.json";}
    public static bool Same(string a,string b){return string.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
    static bool Under(string path,string parent){return Same(path,parent)||Path.GetFullPath(path).StartsWith(Path.GetFullPath(parent).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
    static string StampFile(string folder){return Path.Combine(folder,".rx-workspace");}
    public static Location Read(string home){
        var file=Link(home);
        if(!File.Exists(file)){
            if(File.Exists(file+".bak"))throw new IOException("存储位置记录缺失，未创建空工作台。请检查 "+file);
            return new Location{Root=home};
        }
        var v=Studio.Json().Deserialize<Location>(File.ReadAllText(file));
        if(v==null||string.IsNullOrWhiteSpace(v.Root))throw new InvalidDataException("位置记录无法读取。");
        return v;
    }
    internal static void Local(string path){
        if(string.IsNullOrWhiteSpace(path)||!System.Text.RegularExpressions.Regex.IsMatch(path,@"^[a-zA-Z]:\\"))
            throw new IOException("请选择存在的本地文件夹，或重新连接原磁盘。");
        string full=Path.GetFullPath(path);
        var drive=new DriveInfo(Path.GetPathRoot(full));
        if((drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)||!drive.IsReady)
            throw new IOException("请使用本机硬盘或本地移动盘，不支持网络目录。");
        if(!Directory.Exists(full))throw new IOException("找不到文件夹，请核对路径或重新连接磁盘。");
        for(var dir=new DirectoryInfo(full);dir!=null;dir=dir.Parent)
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("请选择真实本地目录，不使用链接、联接或云盘占位目录。");
    }
    public static string Resolve(string home){
        var v=Read(home);
        if(Same(v.Root,home)&&string.IsNullOrEmpty(v.Previous))return home;
        if(Same(v.Root,home)){Local(home);CheckData(home);return home;}
        Local(v.Root);
        if(string.IsNullOrWhiteSpace(v.Token)||!File.Exists(StampFile(v.Root))||File.ReadAllText(StampFile(v.Root))!=v.Token)
            throw new IOException("无法确认原数据文件夹。请接回对应磁盘，避免载入错误的账号数据。");
        if(!File.Exists(Path.Combine(v.Root,"accounts.json"))||!File.Exists(Path.Combine(v.Root,"studio.v21.json"))&&!File.Exists(Path.Combine(v.Root,"studio.v21.json.bak"))||!File.Exists(Path.Combine(v.Root,"providers.json")))
            throw new IOException("指定目录中的数据文件不完整。请检查原文件或返回上次位置。");
        return v.Root;
    }
    static void Commit(string home,Location next){
        var file=Link(home);Directory.CreateDirectory(Path.GetDirectoryName(file));
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".new";
        byte[] bytes=Encoding.UTF8.GetBytes(Studio.Json().Serialize(next));
        using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            stream.Write(bytes,0,bytes.Length);stream.Flush(true);
        }
        if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
    }
    static void CheckData(string path){
        if(!File.Exists(Path.Combine(path,"accounts.json"))||!File.Exists(Path.Combine(path,"studio.v21.json"))||!File.Exists(Path.Combine(path,"providers.json")))throw new IOException("缺少账号、工作台或模型配置文件。");
        new Store(path).Read();Studio.Read(path);
    }
    static void CheckProfiles(string path){
        if(!Directory.Exists(Path.Combine(path,"RxMediaProfiles")))return;
        var list=Process.GetProcessesByName("chrome").Concat(Process.GetProcessesByName("msedge")).ToList();
        try{if(Win.Locate(path,list.Select(p=>p.Id)).Count!=0)throw new IOException("请先关闭工作台打开的账号浏览器，包括后台仍在使用该账号的窗口。普通浏览器不用关闭。");}
        finally{foreach(var p in list)p.Dispose();}
    }
    public static void Revert(string home,CancellationToken cancellation=default(CancellationToken)){
        var old=Read(home);
        if(string.IsNullOrEmpty(old.Previous))throw new IOException("没有可恢复的位置。");
        Local(old.Previous);
        if(!Same(old.Previous,home)&&(old.PriorToken==""||File.ReadAllText(StampFile(old.Previous))!=old.PriorToken))throw new IOException("上一个位置与记录不符。");
        CheckData(old.Previous);CheckProfiles(old.Root);CheckProfiles(old.Previous);
        cancellation.ThrowIfCancellationRequested();Commit(home,new Location{Root=old.Previous,Previous=old.Root,Token=old.PriorToken,PriorToken=old.Token});
    }
    static string[] Names={"accounts.json","studio.v21.json","studio.v2.json","providers.json","drafts.json"};
    static bool Managed(string name){return Names.Contains(name)||Names.Any(x=>name==x+".bak")||name=="RxMediaProfiles"||name=="public-cache"||name=="saved-art";}
    static IEnumerable<FileInfo> Collect(DirectoryInfo folder,bool top){
        if(!folder.Exists)yield break;
        foreach(var obj in folder.EnumerateFileSystemInfos()){
            if(top&&!Managed(obj.Name))continue;
            if((obj.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("资料中有链接或联接，已停止复制，请检查数据目录。");
            var f=obj as FileInfo;
            if(f!=null)yield return f;
            else foreach(var child in Collect((DirectoryInfo)obj,false))yield return child;
        }
    }
    static string Extended(string path){
        string full=Path.GetFullPath(path);
        return full.StartsWith(@"\\?\")?full:@"\\?\"+full;
    }
    public static long Size(string root){return Collect(new DirectoryInfo(Extended(root)),true).Sum(f=>f.Length);}
    public static string NewFolder(string parent){return Path.Combine(parent,"RxMediaData-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,4));}
    public static void Transfer(string home,string from,string dest,Action<int> progress,CancellationToken token){
        Local(from);Local(Path.GetDirectoryName(dest));
        if(!Same(Resolve(home),from))throw new IOException("当前数据位置已改变，请重新打开工作台。");
        if(Under(dest,from)||Under(dest,home)||Under(from,dest)||(!string.IsNullOrEmpty(Read(home).Previous)&&Under(dest,Read(home).Previous))||Directory.Exists(dest)||File.Exists(dest))
            throw new IOException("请选其他位置。不能覆盖已有目录，也不能复制到原数据目录内。");
        if(Path.Combine(dest,"RxMediaProfiles","Chrome",new string('0',32)).Length>205)
            throw new IOException("路径过长，请选择更靠近盘符的文件夹。");
        var original=Read(home);CheckProfiles(from);CheckData(from);
        var info=new DirectoryInfo(Extended(from));var files=Collect(info,true).ToList();
        long total=files.Sum(f=>f.Length),done=0;
        if(new DriveInfo(Path.GetPathRoot(dest)).AvailableFreeSpace<total+1024*1024)throw new IOException("可用空间不足，请换一个磁盘。");
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(dest);Local(dest);
        int last=-1;
        foreach(var f in files){
            token.ThrowIfCancellationRequested();
            string output=Path.Combine(Extended(dest),f.FullName.Substring(info.FullName.TrimEnd('\\').Length+1));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            using(var sha=SHA256.Create())
            using(var input=f.Open(FileMode.Open,FileAccess.Read,FileShare.Read)){
                using(var copy=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    input.CopyTo(copy);copy.Flush();
                }
                input.Position=0;
                var expected=sha.ComputeHash(input);
                using(var verify=File.OpenRead(output))if(!expected.SequenceEqual(sha.ComputeHash(verify)))throw new IOException("校验失败，继续使用原位置。");
            }
            done+=f.Length;
            int pct=(int)(done*98.0/Math.Max(1L,total));if(progress!=null&&last!=pct){last=pct;progress(pct);}
        }
        CheckProfiles(from);
        if(Collect(info,true).Count()!=files.Count||files.Any(f=>!File.Exists(f.FullName)||File.GetLastWriteTimeUtc(f.FullName)!=f.LastWriteTimeUtc||new FileInfo(f.FullName).Length!=f.Length))
            throw new IOException("复制期间原资料有变化，继续使用原目录。请关闭账号浏览器后重试。");
        CheckData(dest);
        token.ThrowIfCancellationRequested();
        var id=Guid.NewGuid().ToString("N");
        using(var marker=new FileStream(StampFile(dest),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            var content=Encoding.UTF8.GetBytes(id);marker.Write(content,0,content.Length);marker.Flush(true);
        }
        Commit(home,new Location{Root=dest,Token=id,Previous=from,PriorToken=original.Token});
    }
 }
}

namespace RxMedia {
 public partial class Desk {
    void RequestRestart(){Dispatcher.BeginInvoke(new Action(Quit));}
    bool storageChanging;
    Sheet StorageSheet(Sheet parent){
        var s=new Sheet(parent,"数据存储位置","账号、浏览器登录资料、对话、选题、排期、模型配置和热点缓存一起切换。",614);
        string home=Store.DefaultHome;
        #if TEST
        home=store.Root;
        #endif
        var record=Location.Read(home);
        s.Label("当前目录");
        var box=A11y(Field(s.Body,store.Root,60,1024),"当前数据目录");box.IsReadOnly=true;
        var line=Add(s.Body,GridOf("*,Auto"));
        var size=Add(line,Txt("正在统计大小…",13,Sub));
        s.Loaded+=async (x,y)=>{
            try{long bytes=await Task.Run(()=>Location.Size(store.Root));size.Text="占用约 "+(bytes>1073741824?(bytes/1073741824.0).ToString("0.00")+" GB":(bytes/1048576.0).ToString("0.0")+" MB");}
            catch{size.Text="暂时无法统计大小，请检查目录。";}
        };
        Add(line,Small("打开文件夹",()=>{
            try{if(!Directory.Exists(store.Root)){s.Fail("首次保存账号或选题后就能打开此目录。");return;}
                Process.Start(new ProcessStartInfo(store.Root){UseShellExecute=true});}
            catch(Exception ex){s.Fail(ex.Message);}
        }),1);
        s.Info("切换前","先保存草稿，关闭工作台账号的浏览器。选择仅自己可访问、不同步到云端的本地文件夹。密钥仍由当前 Windows 用户加密，浏览器可能要求重新登录。");
        var row=Add(s.Body,M(GridOf("*,Auto"),0,13));
        Add(row,Txt("存放到  ·  可粘贴已有文件夹路径",14,Ink,true));
        var target=A11y(Field(s.Body,"",38,150),"目标文件夹");
        var preview=Add(s.Body,M(Para("",12,Sub),0,6));
        string suffix=Path.GetFileName(Location.NewFolder(store.Root));
        Func<string> chosen=()=>target.Text.Trim().Trim('"');
        target.TextChanged+=(x,y)=>{preview.Text=chosen()==""?"":"将新建  "+chosen().TrimEnd('\\')+"\\"+suffix;};
        Add(row,Soft("选择文件夹…",()=>{
            using(var picker=new Forms.FolderBrowserDialog{Description="选择存放位置，会自动创建独立子文件夹，不覆盖已有文件。",ShowNewFolderButton=true}){
                if(picker.ShowDialog()==Forms.DialogResult.OK){target.Text=picker.SelectedPath;s.Success("已选择。确认路径后点击下方「校验并切换」。");}
            }
        }),1);
        Add(s.Body,M(Para("将新建独立子目录，复制并校验后自动重启。旧目录完整保留，不会自动同步。中途取消或失败仍使用原位置，新目录可能留有副本。",13),0,6));
        var bar=Add(s.Body,M(new ProgressBar{Height=6,Maximum=100,Visibility=Visibility.Collapsed},0,12));
        var cancel=new CancellationTokenSource();bool busy=false;
        s.Closing+=(a,e)=>{if(busy){e.Cancel=true;cancel.Cancel();s.Success("正在安全停止，请稍等…");}};
        Action<bool> change=async revert=>{
            if(busy||storageChanging)return;
            if(DownloadCount()>0||job!=null||refreshing||analyzing||detecting||pending.Count>0||HasDraft()){s.Fail("请先处理创作助手中的草稿和附件，等任务或热点刷新完成。");return;}
            var next=record.Previous;
            if(!revert){
                try{Location.Local(chosen());next=Path.Combine(Path.GetFullPath(chosen()),suffix);}
                catch(Exception ex){s.Fail(ex.Message);s.Aim(target);return;}
            }
            if(MessageBox.Show(s,(revert?"将使用上次保留的资料。当前新增或修改的内容留在本目录，不会合并。":"将复制全部工作台资料，包括浏览器登录数据，请确认目标目录私密。")+"\n\n"+next+"\n\n确认切换并重启工作台？","更改存储位置",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            bool ticking=schedule.IsEnabled;
            if(!File.Exists(store.FilePath)&&!Save(b=>{})){s.Fail("账号数据暂时无法保存。");return;}
            if(!Persist()){s.Fail("请检查当前数据目录能否写入。");return;}
            busy=storageChanging=true;schedule.Stop();s.Body.IsEnabled=false;
            foreach(Button btn in s.Buttons.Children.OfType<Button>())if(Grid.GetColumn(btn)!=1)btn.IsEnabled=false;
            bar.Visibility=Visibility.Visible;bar.BringIntoView();bar.IsIndeterminate=true;
            s.Success("正在检查浏览器与文件，完成后自动重启…");
            IProgress<int> report=new Progress<int>(v=>{if(busy&&!cancel.IsCancellationRequested){bar.IsIndeterminate=false;bar.Value=v;s.Success("复制并校验中   "+v+"%");}});
            try{
                await Task.Run(()=>{if(revert)Location.Revert(home,cancel.Token);else Location.Transfer(home,store.Root,next,report.Report,cancel.Token);});
                busy=false;Program.Restart=true;s.Close();parent.Close();RequestRestart();return;
            }catch(OperationCanceledException){s.Fail("已取消，仍在使用原目录。目标目录可能有部分副本。");}
            catch(Exception ex){s.Fail("未切换。"+ex.GetBaseException().Message);}
            busy=storageChanging=false;
            if(!revert&&Directory.Exists(next)){
                suffix=Path.GetFileName(Location.NewFolder(store.Root));preview.Text="重试将新建  "+Path.Combine(chosen(),suffix);
            }
            cancel.Dispose();cancel=new CancellationTokenSource();
            s.Body.IsEnabled=true;bar.Visibility=Visibility.Collapsed;
            foreach(Button btn in s.Buttons.Children.OfType<Button>())btn.IsEnabled=true;
            if(ticking)schedule.Start();
        };
        if(!string.IsNullOrEmpty(record.Previous)){
            var back=Add(s.Buttons,Small("切回上次位置",()=>change(true)));back.HorizontalAlignment=HorizontalAlignment.Left;back.ToolTip=record.Previous;
            s.Info("上次保留的位置",record.Previous);
        }
        s.ActionBar("校验并切换",()=>change(false));return s;
    }
 }
}
