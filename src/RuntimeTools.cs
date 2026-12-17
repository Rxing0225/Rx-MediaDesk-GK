using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Threading;
namespace RxMedia {
 public static class RuntimeTools {
    static readonly object gate=new object();
    static string dir;
    static Dictionary<string,string> expected;
    static string Digest(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
    static void Check(string file,string hash){
        if(!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("下载组件不完整，请重新打开完整的工作台程序。");
        using(var s=File.OpenRead(file))if(Digest(s)!=hash)throw new IOException("下载组件校验失败，已停止。请使用完整的发布包。");
    }
    public static string PathOf(string name){
        lock(gate){
            if(dir==null)Extract();
            string filename=name+".exe";if(!expected.ContainsKey(filename))throw new IOException("缺少对应的视频工具。");
            return Path.Combine(dir,filename);
        }
    }
    static void Extract(){
        var asm=typeof(RuntimeTools).Assembly;
        string id;
        using(var stream=asm.GetManifestResourceStream("engine.sha256")){
            if(stream==null)throw new IOException("未找到内置视频工具清单。");
            id=Digest(stream).Substring(0,16);stream.Position=0;
            using(var rd=new StreamReader(stream)){
                expected=rd.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).ToDictionary(s=>s.Substring(65),s=>s.Substring(0,64));
            }
        }
        string parent=Store.Portable?AppDomain.CurrentDomain.BaseDirectory:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RxMediaDesk");
#if TEST
        parent=AppDomain.CurrentDomain.BaseDirectory;
#endif
        var path=Path.Combine(parent,"RxEngines",id);
        Directory.CreateDirectory(path);Location.Local(path);
        using(var mutex=new Mutex(false,@"Local\RxMedia_Engines_"+id)){
            try{if(!mutex.WaitOne(TimeSpan.FromMinutes(2)))throw new IOException("其他实例正在准备下载组件，请稍后再试。");}catch(AbandonedMutexException){}
            try{
                using(var raw=asm.GetManifestResourceStream("engine.zip"))
                using(var zip=new ZipArchive(raw,ZipArchiveMode.Read)){
                    foreach(var v in expected){
                        if(!Regex.IsMatch(v.Key,@"^[a-zA-Z0-9_.-]+$")||v.Key.Contains(".."))throw new IOException("组件清单无效。");
                        var file=Path.Combine(path,v.Key);
                        if(!File.Exists(file)){
                            string tmp=file+"."+Guid.NewGuid().ToString("N")+".new";
                            var entry=zip.GetEntry(v.Key);
                            if(entry==null)throw new IOException("随附组件不完整。");
                            using(var src=entry.Open())using(var writer=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(writer);
                            Check(tmp,v.Value);File.Move(tmp,file);
                        }else Check(file,v.Value);
                    }
                }
                dir=path;
            }finally{mutex.ReleaseMutex();}
        }
    }
 }
}
