using System;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Reflection;
using System.Globalization;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyProduct("Rx-自媒体工作台")]
[assembly:AssemblyVersion("2.8.2.0")]
[assembly:AssemblyFileVersion("2.8.2.0")]
[assembly:AssemblyDescription("账号切换、对话选题与运营复盘")]
namespace RxMedia {
 public static class Program {
    public static bool Restart;
    static Store Open(){
        try{return new Store(Store.Home);}
        catch(Exception ex){
            var record=Location.Read(Store.DefaultHome);
            if(string.IsNullOrEmpty(record.Previous)||MessageBox.Show(ex.Message+"\n当前目录\n"+record.Root+"\n\n要改用上一次的快照吗？\n"+record.Previous+"\n之后的修改只留在原位置，两个目录不会合并。","存储位置暂时不可用",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)throw;
            Location.Revert(Store.DefaultHome);return new Store(Store.Home);
        }
    }
    [STAThread] public static void Main(){
        var db=new Store(Store.DefaultHome);
        try{
            bool own;
            using(var instance=new Mutex(true,db.Identity,out own))
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,db.Identity+"_wake")){
                if(!own){
                    using(var me=Process.GetCurrentProcess()){
                        foreach(var p in Process.GetProcessesByName(me.ProcessName))using(p){
                            try{if(p.Id!=me.Id&&p.MainModule.FileName==me.MainModule.FileName)Win.AllowSetForegroundWindow(p.Id);}catch{}
                        }
                    }
                    wake.Set();return;
                }
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    UI.Load();
                    db=Open();
                    Desk main;
                    try{main=new Desk(db);}
                    catch(Exception){
                        bool accepted=false;
                        try{Studio.CheckBackup(db.Root,message=>accepted=MessageBox.Show(message,"恢复本地工作台",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes);}
                        catch(OperationCanceledException){return;}
                        if(!accepted)throw;
                        main=new Desk(db);
                    }
                    var waiter=ThreadPool.RegisterWaitForSingleObject(wake,(s,t)=>main.Wake(),null,-1,false);
                    try{app.Run(main);}finally{waiter.Unregister(null);}
                }finally{instance.ReleaseMutex();}
            }
            if(Restart)Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location){UseShellExecute=false});
        }catch(Exception ex){
            MessageBox.Show("Rx-自媒体工作台启动或运行遇到问题。\n"+ex.GetBaseException().Message+"\n资料位置\n"+db.Root,"Rx-自媒体工作台",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
 }
}
