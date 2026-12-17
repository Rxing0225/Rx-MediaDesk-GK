using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using System.Diagnostics;
using System.Linq;

class ReleaseSmoke {
    static void Check(bool condition,string name){if(!condition)throw new Exception(name);Console.WriteLine("PASS "+name);}
    [STAThread] static int Main(){
        // Run from a fresh, private directory with a portable marker.
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        if(!File.Exists(Path.Combine(dir,"portable.ini"))||Directory.Exists(Path.Combine(dir,"RxMediaData")))return 3;
        try{
            var setup=Assembly.LoadFile(Path.Combine(dir,"Rx-自媒体工作台-安装程序.exe"));
            var type=setup.GetType("RxMedia.Setup");
            var payload=(string)type.GetMethod("ExtractTo").Invoke(null,new[]{Path.Combine(dir,"payload")});
            string exe=Path.Combine(dir,"Rx-自媒体工作台.exe");
            Check(File.ReadAllBytes(payload).SequenceEqual(File.ReadAllBytes(exe)),"installer extracts exact application");
            type.GetMethod("Shortcut").Invoke(null,new[]{dir,payload});
            Check(File.Exists(Path.Combine(dir,"Rx-自媒体工作台 V2.8.2.lnk")),"shortcut in temporary directory");
            var app=Assembly.LoadFile(exe);
            var store=app.GetType("RxMedia.Store");
            string home=(string)store.GetProperty("Home").GetValue(null,null);
            Check(home==Path.Combine(dir,"RxMediaData"),"portable root");
            Environment.SetEnvironmentVariable("PATH",Environment.SystemDirectory+";"+Environment.GetEnvironmentVariable("SystemRoot"));
            var resolve=app.GetType("RxMedia.RuntimeTools").GetMethod("PathOf");
            foreach(var name in new[]{"yt-dlp","ffmpeg","ffprobe","deno"}){
                string tool=(string)resolve.Invoke(null,new[]{name});
                Check(File.Exists(tool)&&tool.StartsWith(Path.Combine(dir,"RxEngines")),"portable engine "+name);
            }
            var jobType=app.GetType("RxMedia.FetchJob");var job=Activator.CreateInstance(jobType);
            jobType.GetField("Url").SetValue(job,"https://developer.mozilla.org/shared-assets/videos/flower.mp4");
            jobType.GetField("Title").SetValue(job,"免安装版校验");jobType.GetField("Folder").SetValue(job,dir);jobType.GetField("Quality").SetValue(job,"原始画质");
            var fetch=app.GetType("RxMedia.VideoFetch");
            var clip=fetch.GetMethod("Fetch").Invoke(null,new object[]{job,new Progress<string>(),System.Threading.CancellationToken.None});
            string media=(string)clip.GetType().GetField("File").GetValue(clip);
            Check(File.Exists(media)&&media.StartsWith(dir)&&(bool)fetch.GetMethod("IsVideo").Invoke(null,new object[]{media,System.Threading.CancellationToken.None}),"release EXE downloads MDN clip with only Windows PATH");
            Console.WriteLine("Verified clip "+media);
            int tick=0,exit=1;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
            Process again=null;
            timer.Tick+=(s,e)=>{
                var win=Application.Current.MainWindow;
                try{
                    if(tick==0){
                        Check(win!=null&&win.IsVisible,"released window loaded");
                        win.Close();Check(!win.IsVisible,"close goes to tray");
                        again=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false});
                    }else if(win.IsVisible&&again.HasExited){
                        Check(again.ExitCode==0,"second EXE activates original instance");
                        var field=win.GetType().GetField("tray",BindingFlags.Instance|BindingFlags.NonPublic);
                        var tray=(System.Windows.Forms.NotifyIcon)field.GetValue(win);
                        Check(tray.Visible,"tray icon enabled");
                        timer.Stop();exit=0;
                        tray.ContextMenuStrip.Items[tray.ContextMenuStrip.Items.Count-1].PerformClick();
                    }else if(tick>=12)throw new Exception("No wake signal");
                    tick++;
                }catch(Exception err){Console.Error.WriteLine(err);timer.Stop();Application.Current.Shutdown(2);}
            };
            timer.Start();
            app.EntryPoint.Invoke(null,null);
            Check(exit==0,"tray exit");
            return exit;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 2;}
    }
}
