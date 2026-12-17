using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.IO;
using Forms=System.Windows.Forms;
namespace RxMedia {
 public partial class Desk:UI {

    void SetupTray(){
        appIcon=TrayIcon();
        tray=new Forms.NotifyIcon{Icon=appIcon,Text="Rx-自媒体工作台",Visible=true};
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Dispatcher.BeginInvoke(new Action(Restore));};
        var menu=new Forms.ContextMenuStrip{ShowImageMargin=false};
        menu.Items.Add("打开 Rx-自媒体工作台",null,(s,e)=>Dispatcher.BeginInvoke(new Action(Restore)));
        var quick=new Forms.ToolStripMenuItem("切换账号");
        menu.Items.Add(quick);
        menu.Opening+=(s,e)=>{
            while(quick.DropDownItems.Count>0){var old=quick.DropDownItems[0];quick.DropDownItems.RemoveAt(0);old.Dispose();}
            foreach(var a in book.Accounts.Where(a=>!a.Archived)){
                var item=quick.DropDownItems.Add((Running(a)?"●  ":"    ")+a.Name.Replace("&","&&"));
                item.Click+=(sender,ev)=>Dispatcher.BeginInvoke(new Action(()=>Launch(a)));
            }
            quick.Enabled=quick.DropDownItems.Count!=0;
        };
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出 Rx-自媒体工作台",null,(s,e)=>Dispatcher.BeginInvoke(new Action(Quit)));
        tray.ContextMenuStrip=menu;
    }
    void Restore(){
        var sheet=OwnedWindows.OfType<Window>().FirstOrDefault(w=>w.IsVisible);
        if(sheet!=null){sheet.Activate();return;}
        Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal; FrameFit.Apply(this);Activate();
        Refresh();
    }
    public void Wake(){Dispatcher.BeginInvoke(new Action(Restore));}
    void ToTray(){if(tray!=null&&IsEnabled)Hide();}
    void Quit(){
        if(!IsEnabled||OwnedWindows.OfType<Window>().Any(w=>w.IsVisible)){Restore();return;}
        if(DownloadCount()>0){Restore();Toast("下载任务还在运行，可收起到托盘或在「视频下载」中取消。");return;}
        if(!Program.Restart&&(job!=null||HasDraft())){Restore();Go("chat");Toast("还有未发送的草稿、附件或任务。请处理后再退出。");return;}
        quitting=true;Close();
    }
    void Error(string msg){
        if(!IsVisible)Restore();
        MessageBox.Show(this,msg,"Rx-自媒体工作台",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    int offscreenTicks;
    async void Refresh(){
        if(watching||quitting||book.Accounts.Count==0||(!IsVisible&&pending.Count==0&& ++offscreenTicks%5!=0))return;
        watching=true;
        try{
            bool check=pending.Count>0;
            var windows=await Task.Run(()=>watcher.Scan(check));
            if(quitting)return;
            bool changed=active.Count!=windows.Count||windows.Any(w=>!active.ContainsKey(w.Key)||active[w.Key]!=w.Value);
            active=windows;
            if(changed)ConsiderScan();
            foreach(var a in book.Accounts.Where(Busy).ToList()){
                if(Running(a)){pending.Remove(a.Id);changed=true;}
                else if((DateTime.UtcNow-pending[a.Id]).TotalSeconds>24){
                    pending.Remove(a.Id);changed=true;
                    Toast("尚未识别到「"+a.Name+"」的窗口，请检查浏览器提示。");
                }
            }
            lastError=null;
            if(changed)Draw();
        }catch(Exception ex){
            if(lastError!=ex.Message){lastError=ex.Message;Toast("暂时无法识别窗口，请检查 Windows 管理服务。");}
        }finally{watching=false;}
    }
    async void Launch(Entry item){
        var a=book.Accounts.FirstOrDefault(v=>v.Id==item.Id&&!v.Archived);
        if(a==null||quitting||storageChanging)return;
        if(!IsEnabled||OwnedWindows.OfType<Window>().Any(w=>w.IsVisible)){Restore();return;}
        string path=Browser.Profile(store.Root,a);
        if(Busy(a)){Toast("正在启动「"+a.Name+"」，请稍候");return;}
        if(state.Focus!=a.Id&&!SwitchFocus(a.Id)){
            const string note="仅切换浏览器，创作账号保持不变。请先处理草稿、附件或当前任务。";
            if(!IsVisible&&tray!=null)tray.ShowBalloonTip(3000,"创作账号未切换",note,Forms.ToolTipIcon.Info);else Toast(note);
        }
        pending[a.Id]=DateTime.UtcNow;
        try{
            var windows=await Task.Run(()=>watcher.Scan(true));
            if(quitting)return;
            active=windows;
            IntPtr h;
            if(windows.TryGetValue(path,out h)){
                pending.Remove(a.Id);
                bool focused=Win.Focus(h);
                // Waking a minimized Chromium window can finish after SetForegroundWindow returns.
                if(Win.GetForegroundWindow()!=h){
                    await Task.Delay(220);
                    if(quitting)return;
                    focused=Win.GetForegroundWindow()==h;
                }
                if(!focused){
                    if(IsVisible)Toast("窗口已打开。若其他应用占用前台，请从任务栏切换，无需重复登录。");
                    else if(tray!=null)tray.ShowBalloonTip(2000,"Rx-自媒体工作台","请在任务栏选择「"+a.Name+"」的浏览器窗口。",Forms.ToolTipIcon.Info);
                }
            }else{
                Browser.Open(store.Root,a);
                pending[a.Id]=DateTime.UtcNow;
            }
        }catch(Exception ex){pending.Remove(a.Id);Error("打开「"+a.Name+"」失败。\n"+ex.Message);}
        finally{if(!quitting)Draw();}
    }
    bool Save(Action<Book> edit){
        try{book=store.Save(book,edit);return true;}
        catch(Exception e){MessageBox.Show(OwnedWindows.OfType<Window>().FirstOrDefault()??this,"保存失败，原资料未更改。\n"+e.Message,"Rx-自媒体工作台");return false;}
    }
    void Archive(Entry a,bool archive){
        if(archive&&(job!=null||detecting||state.Focus==a.Id&&HasDraft())){Error("请先处理创作助手里的草稿、附件或进行中的任务，再归档。");return;}
        if(archive&&(Busy(a)||Running(a))){Error("请先关闭这个账号的浏览器窗口，再归档。");return;}
        if(archive&&MessageBox.Show(this,"将「"+a.Name+"」移至已归档？浏览器数据和运营记录都会保留。","归档账号",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        if(Save(b=>b.Accounts.First(x=>x.Id==a.Id).Archived=archive)){
            if(archive&&state.Focus==a.Id){state.Focus="";Persist();showStart=true;}
            Go(archive?"archive":"all");Toast(archive?"账号已归档":"已恢复「"+a.Name+"」");
        }
    }
    void Help(){
        var p=new Sheet(this,"使用帮助","Rx-自媒体工作台  ·  v2.8.2",565);
        Add(p.Body,M(Soft("打开新手引导",()=>{p.Close();Tour();}),0,6)).HorizontalAlignment=HorizontalAlignment.Left;
        p.Info("对话与热点","在对话顶部选择账号，直接输入目标。设置里填入自己的模型密钥。无需密钥也能刷新订阅、浏览来源、记录选题和排期。对标候选需先选参考维度。");
        p.Info("01   创建账号或品牌","选一个平台就是独立账号，勾选多个平台时，各首页会在同一窗口的不同标签中打开。同一平台的两个账号请分开添加，并取不同名称。");
        p.Info("02   第一次登录","请在浏览器中手动登录。账号改名不影响数据。Chrome 和 Edge 使用不同目录，换浏览器后需另行登录。平台可能要求重新验证。");
        p.Info("03   切换与记录","点击账号名或「切换」回到原窗口，不会重复打开首页。已打开只表示浏览器在运行。登录后进入作品页，点「画像」导入标题。点「记录」填写每日数据，在运营记录页查看和修改。");
        p.Info("看推荐和下载","从「热点发现」点作品，查看摘要和推荐理由。视频点「一键下载」会直接保存。左侧「视频下载」可改目录、看进度，也可粘贴公开链接。新电脑上解压免安装包即可使用。");
        p.Info("选题怎么排期","先让助手列出带编号的选题。再说「把第2条排到明天下午三点半」，核对内容后保存。工作台不会自动发布。");
          p.Info("04   托盘与快捷键","关闭主窗口会收起到托盘。左键唤回，右键可切换账号或退出。退出不关闭浏览器。Ctrl + F 搜索，Ctrl + N 在热点和排期页新增选题，在助手里开启新对话。Esc 清除筛选。");
        p.Info("本机数据目录 · 设置 → 数据存储位置 → 查看 / 更改",store.Root+"\n请妥善保护该目录。不要将已登录的浏览器资料分享给他人。");
        Add(p.Body,Btn("第三方许可",()=>{
            var q=new Sheet(p,"第三方许可","第三方组件声明",580);
            using(var reader=new StreamReader(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("NOTICE.txt")))
                Add(q.Body,Para(reader.ReadToEnd(),13));
            q.OnlyClose();q.ShowDialog();
        },Pale,Blue)).HorizontalAlignment=HorizontalAlignment.Left;
        p.OnlyClose();p.ShowDialog();
    }
 }
}


