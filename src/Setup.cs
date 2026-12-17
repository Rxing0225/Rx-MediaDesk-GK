using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
[assembly:AssemblyProduct("Rx-自媒体工作台 · 当前用户安装程序")]
[assembly:AssemblyVersion("2.8.2.0")]
[assembly:AssemblyFileVersion("2.8.2.0")]
namespace RxMedia {
 public static class Setup {
    public static string ExtractTo(string folder){
        string file=Path.Combine(folder,"Rx-自媒体工作台.exe");
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("RxMedia.exe"))
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            if(stream==null||stream.Length<2048||stream.ReadByte()!='M'||stream.ReadByte()!='Z')throw new InvalidDataException("安装包中的应用程序无效。");
            stream.Position=0;var digest=hash.ComputeHash(stream);stream.Position=0;
            Directory.CreateDirectory(folder);
            if(File.Exists(file)){
                using(var existing=File.OpenRead(file))if(hash.ComputeHash(existing).SequenceEqual(digest))return file;
                throw new IOException("目标位置已有其他版本或同名程序，未覆盖。请先核对原文件。");
            }
            using(var dest=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.CopyTo(dest);dest.Flush(true);
            }
            using(var check=File.OpenRead(file))if(!hash.ComputeHash(check).SequenceEqual(digest))throw new InvalidDataException("写入后校验失败。");
        }
        return file;
    }
    public static void Shortcut(string folder,string file){
        string link=Path.Combine(folder,"Rx-自媒体工作台 V2.8.2.lnk");
        if(File.Exists(link))throw new IOException("已有同名快捷方式，未覆盖。");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut=shell.CreateShortcut(link);
        shortcut.TargetPath=file;shortcut.WorkingDirectory=Path.GetDirectoryName(file);
        shortcut.Description="Rx-自媒体工作台";shortcut.IconLocation=file+",0";shortcut.Save();
    }
    [STAThread] public static void Main(){
        Application.EnableVisualStyles();
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","RxMediaDeskV282");
        using(var f=new Form{Text="安装 Rx-自媒体工作台",Font=new Font("Microsoft YaHei UI",10f),BackColor=Color.White,
            AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,
            ClientSize=new Size(490,294),MaximizeBox=false,MinimizeBox=false,Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)}){
            var title=new Label{Text="Rx-自媒体工作台",Font=new Font("Microsoft YaHei UI",16,FontStyle.Bold),ForeColor=Color.FromArgb(29,29,31),AutoSize=true,Left=22,Top=20};
            var desc=new Label{Left=24,Top=68,AutoSize=true,Text="仅为当前 Windows 用户安装，不需要管理员权限。"};
            var path=new TextBox{Text=folder,ReadOnly=true,Location=new Point(26,104),Width=438,BackColor=Color.WhiteSmoke};
            var check=new CheckBox{Text="在桌面创建快捷方式",Checked=true,AutoSize=true,Left=25,Top=151};
            var launch=new CheckBox{Text="安装完成后打开 Rx-自媒体工作台",Checked=true,AutoSize=true,Left=25,Top=184};
            var cancel=new Button{Text="取消",Left=242,Top=233,Width=95,Height=38,DialogResult=DialogResult.Cancel};
            var go=new Button{Text="安装",Left=349,Top=233,Width=115,Height=38,BackColor=Color.FromArgb(0,104,222),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            f.Controls.AddRange(new Control[]{title,desc,path,check,launch,cancel,go});
            go.Click+=(s,e)=>{
                string file;
                try{file=ExtractTo(folder);}catch(Exception ex){MessageBox.Show(f,ex.Message,"无法安装");return;}
                if(check.Checked)try{Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),file);}
                    catch(Exception ex){MessageBox.Show(f,"已安装到 "+folder+"\n快捷方式未创建。"+ex.Message,"Rx-自媒体工作台");}
                if(launch.Checked)try{Process.Start(new ProcessStartInfo(file){UseShellExecute=false,WorkingDirectory=folder});}
                    catch(Exception ex){MessageBox.Show(f,"请从安装目录打开程序。\n"+ex.Message,"Rx-自媒体工作台");}
                else MessageBox.Show(f,"已安装到 "+folder,"Rx-自媒体工作台");
                f.Close();
            };
            f.CancelButton=cancel;f.ShowDialog();
        }
    }
 }
}
