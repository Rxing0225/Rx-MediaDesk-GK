using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RxMedia {
    // Browser path discovery, profile selection and base switches adapted from
    // xiaoyaodev/musechrome, musechrome/store.py. See NOTICE.txt (MIT).
    public static class Browser {
        public static string Find(string browser){
            bool edge=browser=="Edge";
            if(!edge&&browser!="Chrome")throw new ArgumentException("浏览器无效");
            string exe=edge?"msedge.exe":"chrome.exe";
            string sub=edge?@"Microsoft\Edge\Application":@"Google\Chrome\Application";
            var options=new List<string>();
            foreach(string k in new[]{"HKEY_LOCAL_MACHINE","HKEY_CURRENT_USER"}){
                try{
                    var value=Registry.GetValue(k+@"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+exe,"",null) as string;
                    if(!string.IsNullOrWhiteSpace(value))options.Add(value.Trim('"'));
                }catch(System.Security.SecurityException){}
            }
            foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)})
                if(root.Length>0)options.Add(Path.Combine(root,sub,exe));
            return options.FirstOrDefault(p=>Path.IsPathRooted(p)&&File.Exists(p)&&
                string.Equals(Path.GetFileName(p),exe,StringComparison.OrdinalIgnoreCase));
        }
        public static string Profile(string root,Entry a){
            Guid id;
            if(!Guid.TryParseExact(a.Id,"N",out id))throw new InvalidDataException("账号标识无效");
            return Path.GetFullPath(Path.Combine(root,"RxMediaProfiles",a.Browser=="Edge"?"Edge":"Chrome",id.ToString("N")));
        }
        public static string Args(string profile,IEnumerable<string> homes){
            return "--user-data-dir=\""+profile+"\" --no-first-run --no-default-browser-check --disable-background-mode --new-window "+
                string.Join(" ",homes.Select(u=>"\""+u+"\""));
        }
        public static void CheckPolicy(string browser) {
            string key=browser=="Edge"?@"Microsoft\Edge":@"Google\Chrome";
            foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser})
              using(var k=hive.OpenSubKey(@"SOFTWARE\Policies\"+key)){
                if(k!=null && !string.IsNullOrWhiteSpace(k.GetValue("UserDataDir") as string))
                    throw new InvalidOperationException("系统策略固定了 "+browser+" 的用户数据目录，无法保证账号独立。请选择另一浏览器。");
              }
        }
        public static int Open(string root,Entry a){
            var urls=a.Sites.Select(k=>Site.Get(k).Url).ToArray();
#if TEST
            if(TestHomes!=null)urls=TestHomes;
#endif
            string exe=Find(a.Browser);
            if(exe==null)throw new FileNotFoundException("没有找到 "+a.Browser+"，请在编辑账号中改选本机已安装的浏览器。");
            CheckPolicy(a.Browser);
            string path=Profile(root,a);
            if(path.Length>205)throw new IOException("数据目录路径太长。请把免安装版移至较短的本地目录。");
            Directory.CreateDirectory(path);
            using(var child=Process.Start(new ProcessStartInfo(exe,Args(path,urls)){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)})){
                if(child==null)throw new InvalidOperationException("浏览器未启动。");
                return child.Id;
            }
        }
#if TEST
        public static string[] TestHomes;
#endif
    }

    public static class Win {
        delegate bool Callback(IntPtr hwnd,IntPtr state);
        [DllImport("user32.dll")] static extern bool EnumWindows(Callback cb,IntPtr ptr);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int flag);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int mode);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h,bool invert);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int processId);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CommandLineToArgvW(string line,out int n);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        public static int Pid(IntPtr h){int id;GetWindowThreadProcessId(h,out id);return id;}
        public static bool Focus(IntPtr h){
            if(!IsWindowVisible(h))return false;
            if(IsIconic(h))ShowWindow(h,9);
            if(SetForegroundWindow(h)||GetForegroundWindow()==h)return true;
            FlashWindow(h,true); return false;
        }
        static string ParsePath(string cmd){
            if(string.IsNullOrEmpty(cmd))return null;
            int n;IntPtr argv=CommandLineToArgvW(cmd,out n);
            if(argv==IntPtr.Zero)return null;
            try{
                const string prefix="--user-data-dir=";
                for(int i=1;i<n;i++){
                    string a=Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv,IntPtr.Size*i));
                    if(a.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                        return Path.GetFullPath(a.Substring(prefix.Length)).TrimEnd('\\');
                }
            }catch(ArgumentException){}catch(NotSupportedException){}catch(IOException){}
            finally{LocalFree(argv);}
            return null;
        }
        public static List<IntPtr> Visible(){
            var list=new List<IntPtr>();
            EnumWindows(delegate(IntPtr h,IntPtr _){
                if(!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero)return true;
                var name=new StringBuilder(80);
                if(GetClassName(h,name,80)>0 && name.ToString()=="Chrome_WidgetWin_1")list.Add(h);
                return true;
            },IntPtr.Zero);
            return list;
        }
        // Only ask WMI for browser windows with our dedicated directory marker.
        // Never record command lines, page titles or data inside browser profiles.
        public static Dictionary<int,string> Locate(string root, IEnumerable<int> candidateIds){
            var ids=candidateIds.Distinct().Where(id=>id>0).ToList();
            var found=new Dictionary<int,string>();
            string prefix=Path.GetFullPath(Path.Combine(root,"RxMediaProfiles"))+"\\";
            for(int start=0;start<ids.Count;start+=32){
                var part=ids.Skip(start).Take(32);
                var query="SELECT ProcessId,CommandLine,Name FROM Win32_Process WHERE ("+
                    string.Join(" OR ",part.Select(id=>"ProcessId="+id))+") AND (Name='chrome.exe' OR Name='msedge.exe') "+
                    "AND CommandLine LIKE '%RxMediaProfiles%'";
                using(var search=new ManagementObjectSearcher(query))
                using(var result=search.Get()){
                    foreach(ManagementObject p in result)using(p){
                        string path=ParsePath(p["CommandLine"] as string);
                        string browser=string.Equals(p["Name"] as string,"msedge.exe",StringComparison.OrdinalIgnoreCase)?"Edge":"Chrome";
                        if(path!=null&&path.StartsWith(prefix+browser+"\\",StringComparison.OrdinalIgnoreCase))
                            found[Convert.ToInt32(p["ProcessId"])]=path;
                    }
                }
            }
            return found;
        }
    }
    public sealed class Watcher {
        readonly string root;
        string signature;
        Dictionary<int,string> known=new Dictionary<int,string>();
        public Watcher(string path){root=path;}
        // Each scan is serialized. Recheck ownership on a launch, a new HWND, or a PID change.
        public Dictionary<string,IntPtr> Scan(bool force){
            lock(this){
                var windows=Win.Visible().Select(h=>new{Handle=h,Id=Win.Pid(h)}).ToList();
                string sig=string.Join("|",windows.Select(w=>w.Id+"@"+w.Handle).OrderBy(v=>v));
                if(force||sig!=signature){
                    known=Win.Locate(root,windows.Select(w=>w.Id));
                    signature=sig;
                }
                var current=new Dictionary<string,IntPtr>(StringComparer.OrdinalIgnoreCase);
                foreach(var w in windows){
                    string path;
                    if(known.TryGetValue(w.Id,out path)&& !current.ContainsKey(path))current.Add(path,w.Handle);
                }
                return current;
            }
        }
    }
}
