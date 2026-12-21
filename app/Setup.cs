using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("CHERRY MW5500 Battery Tray Setup")]
[assembly: AssemblyVersion("1.2.2.0")]
static class Setup
{
    const string Product="CherryMouseBattery.Personal.v1", Run="Software\\Microsoft\\Windows\\CurrentVersion\\Run", Key="Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\CherryMouseBattery";
    static readonly string Target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","CherryMouseBattery");
        static readonly string Programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static readonly string ChineseLink=Path.Combine(Programs,"CHERRY MW5500 电量工具.lnk");
    static readonly string EnglishLink=Path.Combine(Programs,"CHERRY MW5500 Battery Tray.lnk");
    static readonly string Link=File.Exists(ChineseLink) ? ChineseLink : File.Exists(EnglishLink) ? EnglishLink : UiText.IsChinese ? ChineseLink : EnglishLink;
    static readonly string StartupLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"CHERRY MW5500 电量工具.lnk");
    static readonly string[] Files={"CherryMouseBattery.exe","MouseBatteryNative.dll","CherryMouseBattery.exe.config","Readme.txt","LICENSE","Uninstall.exe","install-id.txt"};
    static string Exe {get{return Path.Combine(Target,Files[0]);}}
    static string Command {get{return "\""+Exe+"\"";}}
    static bool Own {get{return File.Exists(Path.Combine(Target,"install-id.txt")) && File.ReadAllText(Path.Combine(Target,"install-id.txt"))==Product;}}
    static bool Startup {
        get {
            if(File.Exists(StartupLink)) {
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                try {
                    dynamic shortcut=shell.CreateShortcut(StartupLink);
                    try { if(String.Equals((string)shortcut.TargetPath,Exe,StringComparison.OrdinalIgnoreCase))return true; }
                    finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut); }
                } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
            }
            using(var k=Registry.CurrentUser.OpenSubKey(Run))return k!=null && String.Equals(Convert.ToString(k.GetValue("MouseBatteryTray")),Command,StringComparison.OrdinalIgnoreCase);
        }
    }
    [STAThread] static int Main(string[] args)
    {
        bool silent=args.Contains("--silent"),remove=args.Contains("--uninstall")||args.Contains("--remove");
        try {
            if(args.Contains("--uninstall")) {
                Validate();if(!Own)throw new IOException(UiText.T("安装归属标记不匹配，已停止卸载。","Installation ownership does not match. Uninstallation stopped."));
                string dir=Path.Combine(Path.GetTempPath(),"CherryMouseBattery-Uninstall",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
                string helper=Path.Combine(dir,"remove.exe");File.Copy(Application.ExecutablePath,helper);
                Process.Start(new ProcessStartInfo(helper,"--remove --parent="+Process.GetCurrentProcess().Id+(silent?" --silent":"")){UseShellExecute=false,CreateNoWindow=true});return 0;
            }
            string parent=args.FirstOrDefault(x=>x.StartsWith("--parent="));
            if(parent!=null){try{using(var p=Process.GetProcessById(Int32.Parse(parent.Substring(9))))if(!p.WaitForExit(10000))throw new IOException(UiText.T("卸载程序仍在运行。","The uninstaller is still running."));}catch(ArgumentException){}}
            using(var mutex=new Mutex(false,"Local\\CherryMouseBattery.Setup")) {
                bool acquired=false;try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
                if(!acquired)throw new IOException(UiText.T("另一个安装或卸载正在进行。","Another installation or uninstallation is in progress."));
                try {
                    if(remove){Uninstall();if(!silent)MessageBox.Show(UiText.T("卸载完成。图标偏好及诊断日志已保留。","Uninstallation completed. Icon preferences and diagnostic logs have been retained."),"CHERRY MW5500");return 0;}
                    using(var k=Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full"))
                        if(k==null || Convert.ToInt32(k.GetValue("Release",0))<461808)throw new IOException(UiText.T("需要 .NET Framework 4.7.2 或更新版本。",".NET Framework 4.7.2 or later is required."));
                    bool start=args.Contains("--startup") || (!args.Contains("--no-startup") && (!Own || Startup));
                    bool launch=!args.Contains("--no-start");
                    if(silent){Install(start,launch);return 0;}
                    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                    using(var form=new Form {Text=UiText.T("CHERRY MW5500 电量工具 · 安装","CHERRY MW5500 Battery Tray · Setup"),ClientSize=new Size(560,300),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,Font=new Font(UiText.T("Microsoft YaHei UI","Segoe UI"),10)}) {
                        var title=new Label{Text=UiText.T("CHERRY MW5500 电量工具","CHERRY MW5500 Battery Tray"),Font=new Font(UiText.T("Microsoft YaHei UI","Segoe UI"),17,FontStyle.Bold),AutoSize=true,Location=new Point(24,22)};
                        var info=new Label{Text=UiText.T("透明托盘电量数字 · 可切换鼠标轮廓 · 绿色表示充电\r\n支持 MW5500 2.4 GHz 接收器\r\n\r\n安装位置：","Battery in the system tray · 3 icon styles · Green while charging\r\nSupports the MW5500 2.4 GHz receiver\r\n\r\nInstall location: ")+Target,Location=new Point(24,65),Size=new Size(510,100)};
                        var startup=new CheckBox{Text=UiText.T("登录 Windows 时启动","Launch at Windows sign-in"),Checked=start,Location=new Point(24,180),AutoSize=true};
                        var run=new CheckBox{Text=UiText.T("安装完成后运行","Run after installation"),Checked=launch,Location=new Point(24,211),AutoSize=true};
                        var button=new Button{Text=Own?UiText.T("更新","Update"):UiText.T("安装","Install"),Location=new Point(422,249),Size=new Size(110,32)};
                        button.Click+=(s,e)=>{button.Enabled=false;try{Install(startup.Checked,run.Checked);MessageBox.Show(form,UiText.T("安装完成。可从开始菜单启动，或在系统应用列表中卸载。","Installation completed. Launch from the Start menu or uninstall from Windows Settings."),UiText.T("安装完成","Installation complete"));form.Close();}catch(Exception ex){MessageBox.Show(form,ex.Message,UiText.T("安装失败","Installation failed"),MessageBoxButtons.OK,MessageBoxIcon.Error);button.Enabled=true;}};
                        form.Controls.AddRange(new Control[]{title,info,startup,run,button});Application.Run(form);
                    }
                    return 0;
                }finally{mutex.ReleaseMutex();}
            }
        }catch(Exception ex){try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"CherryMouseBattery-Setup-error.txt"),DateTime.UtcNow+"\r\n"+ex);}catch{}if(!silent)MessageBox.Show(ex.Message,UiText.T("操作失败","Operation failed"),MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
    static void Validate()
    {
        for(var d=new DirectoryInfo(Target);d!=null;d=d.Parent)if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException(UiText.T("安装路径包含重解析点，已停止操作。","The installation path contains a reparse point. Operation stopped."));
        if(Directory.Exists(Target) && Directory.EnumerateFileSystemEntries(Target).Any() && !Own)throw new IOException(UiText.T("安装目录已有其他文件，且没有本程序的归属标记；不会覆盖。","The installation folder already contains files without a matching ownership marker."));
        foreach(string name in Files){string p=Path.Combine(Target,name);if(File.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException(UiText.T("安装文件是重解析点：","Installation file is a reparse point: ")+name);}
    }
    static byte[] Payload(string name){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){if(s==null)throw new IOException(UiText.T("安装资源缺失：","Missing installer resource: ")+name);using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}}}
    static void WriteChecked(string path,byte[] data){File.WriteAllBytes(path,data);using(var h=SHA256.Create())if(!h.ComputeHash(data).SequenceEqual(h.ComputeHash(File.ReadAllBytes(path))))throw new IOException(UiText.T("文件完整性校验失败。","File integrity verification failed."));}
    static Dictionary<string,object> SnapshotKey(string key){using(var k=Registry.CurrentUser.OpenSubKey(key))return k==null?null:k.GetValueNames().ToDictionary(n=>n,n=>k.GetValue(n));}
    static void RestoreKey(string key,Dictionary<string,object> values){Registry.CurrentUser.DeleteSubKeyTree(key,false);if(values!=null)using(var k=Registry.CurrentUser.CreateSubKey(key))foreach(var v in values)k.SetValue(v.Key,v.Value);}
    static void Stop(string path){using(var p=Process.Start(new ProcessStartInfo(path,"--stop"){UseShellExecute=false,CreateNoWindow=true})){if(!p.WaitForExit(20000)||p.ExitCode!=0)throw new IOException(UiText.T("电量程序尚未退出，请稍后重试。","The battery tray has not exited. Please try again."));}}
    static void ConfigureStartup(bool enabled) {
        using(var p=Process.Start(new ProcessStartInfo(Exe,enabled?"--startup=on":"--startup=off"){UseShellExecute=false,CreateNoWindow=true})) {
            if(!p.WaitForExit(20000)||p.ExitCode!=0)throw new IOException(UiText.T("无法更新开机启动设置。","Could not update the startup setting."));
        }
    }
    static void Install(bool startup,bool launch)
    {
        Validate();bool existed=Directory.Exists(Target),owned=Own;
        var previous=new Dictionary<string,byte[]>();foreach(string n in Files){string p=Path.Combine(Target,n);previous[n]=File.Exists(p)?File.ReadAllBytes(p):null;}
        byte[] oldLink=File.Exists(Link)?File.ReadAllBytes(Link):null;
        byte[] oldStartupLink=File.Exists(StartupLink)?File.ReadAllBytes(StartupLink):null;
        if(oldLink!=null&&!owned)throw new IOException(UiText.T("开始菜单已有同名快捷方式，已停止以避免覆盖。","A Start menu shortcut with the same name already exists."));
        var oldRegistry=SnapshotKey(Key);if(oldRegistry!=null&&!owned)throw new IOException(UiText.T("已存在同名安装记录，已停止以避免覆盖。","An installation record with the same name already exists."));
        object oldRun;using(var k=Registry.CurrentUser.OpenSubKey(Run))oldRun=k==null?null:k.GetValue("MouseBatteryTray");
        var payload=new Dictionary<string,byte[]>();foreach(string n in Files.Take(5))payload[n]=Payload(n);
        payload["Uninstall.exe"]=File.ReadAllBytes(Application.ExecutablePath);payload["install-id.txt"]=System.Text.Encoding.UTF8.GetBytes(Product);
        Directory.CreateDirectory(Target);
        // Probe every existing destination before changing any file (including executable locks).
        if(owned)Stop(Exe);
        foreach(string n in Files){string p=Path.Combine(Target,n);if(File.Exists(p))using(File.Open(p,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}
        var changed=new List<string>();bool registered=false;
        try {
            foreach(string n in Files){changed.Add(n);WriteChecked(Path.Combine(Target,n),payload[n]);}
            registered=true;
            using(var k=Registry.CurrentUser.CreateSubKey(Key)){
                k.SetValue("DisplayName",UiText.T("CHERRY MW5500 电量工具","CHERRY MW5500 Battery Tray"));k.SetValue("DisplayVersion","1.2.2");k.SetValue("Publisher","Personal Utility");k.SetValue("InstallLocation",Target);k.SetValue("DisplayIcon",Exe);
                k.SetValue("UninstallString","\""+Path.Combine(Target,"Uninstall.exe")+"\" --uninstall");k.SetValue("QuietUninstallString","\""+Path.Combine(Target,"Uninstall.exe")+"\" --uninstall --silent");k.SetValue("NoModify",1);k.SetValue("NoRepair",1);k.SetValue("EstimatedSize",payload.Values.Sum(b=>b.Length)/1024);k.SetValue("InstallDate",DateTime.Now.ToString("yyyyMMdd"));
            }
            ConfigureStartup(startup);
            Directory.CreateDirectory(Path.GetDirectoryName(Link));
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try{dynamic shortcut=shell.CreateShortcut(Link);try{shortcut.TargetPath=Exe;shortcut.WorkingDirectory=Target;shortcut.Description=UiText.T("CHERRY MW5500 电量工具","CHERRY MW5500 Battery Tray");shortcut.Save();}finally{System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);}}finally{System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}
        }catch(Exception original){
            try{foreach(string n in changed){string p=Path.Combine(Target,n);if(previous[n]==null)File.Delete(p);else WriteChecked(p,previous[n]);}
                if(registered){RestoreKey(Key,oldRegistry);using(var k=Registry.CurrentUser.CreateSubKey(Run)){if(oldRun==null)k.DeleteValue("MouseBatteryTray",false);else k.SetValue("MouseBatteryTray",oldRun);}if(oldLink==null)File.Delete(Link);else WriteChecked(Link,oldLink);if(oldStartupLink==null)File.Delete(StartupLink);else WriteChecked(StartupLink,oldStartupLink);}
                if(!existed&&!Directory.EnumerateFileSystemEntries(Target).Any())Directory.Delete(Target);
            }catch(Exception rollback){throw new IOException(UiText.T("安装失败，恢复也未完成：","Installation failed and rollback could not be completed: ")+rollback.Message,original);}throw;
        }
        if(launch){Stop(Exe);Process.Start(new ProcessStartInfo(Exe){UseShellExecute=false,CreateNoWindow=true});}
    }
    static void Uninstall()
    {
        Validate();if(!Own)throw new IOException(UiText.T("没有可验证的安装，未删除任何文件。","No matching installation was found. No files were removed."));Stop(Exe);ConfigureStartup(false);
        foreach(string n in Files){string p=Path.Combine(Target,n);if(File.Exists(p))using(File.Open(p,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}
        using(var k=Registry.CurrentUser.OpenSubKey(Run,true)){if(k!=null && String.Equals(Convert.ToString(k.GetValue("MouseBatteryTray")),Command,StringComparison.OrdinalIgnoreCase))k.DeleteValue("MouseBatteryTray",false);}
        Registry.CurrentUser.DeleteSubKeyTree(Key,false);File.Delete(Link);
        foreach(string n in Files)File.Delete(Path.Combine(Target,n));
        if(!Directory.EnumerateFileSystemEntries(Target).Any())Directory.Delete(Target);
    }
}
