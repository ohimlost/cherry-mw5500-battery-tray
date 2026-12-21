using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Mw5500;

[assembly: System.Reflection.AssemblyTitle("CHERRY MW5500 Battery Tray")]
[assembly: System.Reflection.AssemblyVersion("1.2.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.2.0")]

namespace CherryBattery
{
    public static class Program
    {
        public const string MutexName = "Local\\MouseBatteryTray-MW5500";
        public const string StopName = "Local\\MouseBatteryTray.Stop-MW5500";
        public const string DetailsName = "Local\\MouseBatteryTray.Details-MW5500";
        [STAThread]
        public static int Main(string[] args)
        {
            if (Array.IndexOf(args,"--stop") >= 0) return StopExisting();
            if (Array.IndexOf(args,"--startup=on") >= 0) { TrayContext.SetStartup(true);return 0; }
            if (Array.IndexOf(args,"--startup=off") >= 0) { TrayContext.SetStartup(false);return 0; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            using(var single = new Mutex(true,MutexName,out created)) {
                if(!created) return Array.IndexOf(args,"--details")>=0 ? ShowExistingDetails() : 0;
                try {
                    using(var context=new TrayContext(Array.IndexOf(args,"--details")>=0)) Application.Run(context);
                    return 0;
                } catch(Exception ex) {
                    MessageBox.Show(UiText.T("鼠标电量工具启动失败：\r\n","Could not start the battery tray:\r\n")+ex.Message,UiText.T("启动失败","Startup failed"),MessageBoxButtons.OK,MessageBoxIcon.Error);
                    return 1;
                } finally { single.ReleaseMutex(); }
            }
        }
        public static int ShowExistingDetails() {
            try {using(var signal=EventWaitHandle.OpenExisting(DetailsName))signal.Set();return 0;}
            catch(WaitHandleCannotBeOpenedException){return 2;}
        }
        public static int StopExisting()
        {
            try { using(var signal=EventWaitHandle.OpenExisting(StopName)) signal.Set(); }
            catch(WaitHandleCannotBeOpenedException) { return 0; }
            try {
                using(var mutex=Mutex.OpenExisting(MutexName)) {
                    bool taken=false;
                    try { taken=mutex.WaitOne(10000); }
                    catch(AbandonedMutexException) { taken=true; }
                    if(taken) mutex.ReleaseMutex();
                    if(!taken) return 2;
                }
            } catch(WaitHandleCannotBeOpenedException) { }
            // The mutex releases just before process teardown; wait for executable locks as well.
            foreach(var p in Process.GetProcessesByName("CherryMouseBattery")) {
                using(p) { if(p.Id!=Process.GetCurrentProcess().Id && !p.WaitForExit(5000)) return 2; }
            }
            return 0;
        }
    }

    public static class MouseIcons
    {
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]static extern IntPtr FindWindow(string className,string name);
        [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr window);
        [System.Runtime.InteropServices.DllImport("user32.dll")]static extern int GetSystemMetricsForDpi(int index,uint dpi);
        public static int TrayIconSize() {
            try {uint dpi=GetDpiForWindow(FindWindow("Shell_TrayWnd",null));if(dpi>0){int size=GetSystemMetricsForDpi(49,dpi);if(size>0)return Math.Max(16,Math.Min(256,size));}}catch(EntryPointNotFoundException){}
            return Math.Max(16,IconHandles.GetSystemMetrics(49));
        }
        public static Bitmap Render(int? percent,bool charging,int size,string style,bool light)
        {
            if(!percent.HasValue) charging=false;
            var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(bitmap))
            using(var path=new GraphicsPath()) {
                g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
                string hex=!percent.HasValue ? (light?"#727E8B":"#AAB4C0") : charging ? (light?"#157F50":"#8BE4BB") :
                    percent<30 ? (light?"#BD304A":"#F58D9B") : percent<60 ? (light?"#906100":"#EBCD88") : (light?"#253242":"#E8EDF3");
                using(var brush=new SolidBrush(ColorTranslator.FromHtml(hex))) {
                    if(style=="digits") {
                        string label=percent.HasValue?percent.Value.ToString():"?";
                        using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()) {
                            fmt.Alignment=StringAlignment.Center;fmt.LineAlignment=StringAlignment.Center;fmt.FormatFlags=StringFormatFlags.NoWrap;
                            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                            float fontSize=size*0.91f;
                            for(int attempt=0;attempt<4;attempt++) {
                                using(var font=new Font("Segoe UI",fontSize,FontStyle.Bold,GraphicsUnit.Pixel)) {
                                    SizeF measured=g.MeasureString(label,font,PointF.Empty,fmt);
                                    float scale=Math.Min((size-1)/measured.Width,(size-1)/measured.Height);
                                    if(scale>=0.99f || attempt==3){g.DrawString(label,font,brush,new PointF(size/2f,size/2f),fmt);break;}
                                    fontSize*=scale;
                                }
                            }
                        }
                    } else {
                        float scale=size/64f;
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        using(var pen=new Pen(brush,Math.Max(1f,3.5f*scale))) {
                            pen.StartCap=pen.EndCap=LineCap.Round;
                            path.AddBezier(8*scale,29*scale,8*scale,-6*scale,56*scale,-6*scale,56*scale,29*scale);
                            path.AddLine(56*scale,29*scale,56*scale,39*scale);
                            path.AddBezier(56*scale,39*scale,56*scale,69*scale,8*scale,69*scale,8*scale,39*scale);
                            path.CloseFigure();
                            g.DrawPath(pen,path);
                            g.DrawLine(pen,32*scale,10*scale,32*scale,19*scale);
                        }
                        if(style=="mouse-digits") {
                            string label=percent.HasValue?percent.Value.ToString():"?";
                            using(var glyph=new GraphicsPath())
                            using(var family=new FontFamily("Segoe UI"))
                            using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()) {
                                format.FormatFlags|=StringFormatFlags.NoWrap;
                                glyph.AddString(label,family,(int)FontStyle.Bold,40,PointF.Empty,format);
                                RectangleF bounds=glyph.GetBounds();
                                float fit=Math.Min(39*scale/bounds.Width,25*scale/bounds.Height);
                                using(var transform=new Matrix(fit,0,0,fit,32*scale-bounds.Width*fit/2-bounds.X*fit,40*scale-bounds.Height*fit/2-bounds.Y*fit))glyph.Transform(transform);
                                g.FillPath(brush,glyph);
                            }
                        }
                    }
                }
            }
            return bitmap;
        }
        public static Icon Create(int? percent,bool charging,int size,string style,bool light)
        {
            using(var bitmap=Render(percent,charging,size,style,light)) {
                int maskStride=((size+31)/32)*4,dataSize=40+size*size*4+maskStride*size;
                using(var stream=new MemoryStream()) {
                    using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true)) {
                        writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)1);
                        writer.Write((byte)(size==256?0:size));writer.Write((byte)(size==256?0:size));writer.Write((byte)0);writer.Write((byte)0);
                        writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(dataSize);writer.Write(22);
                        writer.Write(40);writer.Write(size);writer.Write(size*2);writer.Write((ushort)1);writer.Write((ushort)32);
                        writer.Write(0);writer.Write(size*size*4);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
                        for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++){var p=bitmap.GetPixel(x,y);writer.Write(p.B);writer.Write(p.G);writer.Write(p.R);writer.Write(p.A);}
                        writer.Write(new byte[maskStride*size]);
                    }
                    stream.Position=0;return new Icon(stream,size,size);
                }
            }
        }
    }

    public sealed class TrayContext : ApplicationContext
    {
        readonly NotifyIcon tray=new NotifyIcon();
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly ToolStripMenuItem status=new ToolStripMenuItem();
        readonly ToolStripMenuItem startup=new ToolStripMenuItem(UiText.T("开机启动","Start at sign-in")),mouse=new ToolStripMenuItem(UiText.T("简约鼠标 · 悬停查看电量","Mouse outline · hover for battery")),digits=new ToolStripMenuItem(UiText.T("大数字 · 直接显示电量","Large battery percentage")),combined=new ToolStripMenuItem(UiText.T("鼠标内显示电量","Percentage inside mouse"));
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=1000 };
        readonly EventWaitHandle stop=new EventWaitHandle(false,EventResetMode.ManualReset,Program.StopName);
        readonly EventWaitHandle showDetails=new EventWaitHandle(false,EventResetMode.AutoReset,Program.DetailsName);
        readonly string stateDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CherryMouseBattery");
        const string RunKey="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        const string StartupLinkName="CHERRY MW5500 电量工具.lnk";
        BatteryMonitor monitor;
        DiagnosticsWriter diagnostics;
        string style="mouse-digits",iconKey="",logKey="";
        bool warned,closed;
        volatile bool resume;
        DateTime lastTick=DateTime.UtcNow;
        DateTime lastSnapshot=DateTime.MinValue;
        Form detailForm;
        Label detailText;
        public TrayContext(bool details)
        {
            Directory.CreateDirectory(stateDir);
            diagnostics=new DiagnosticsWriter(stateDir);
            try { var saved=File.ReadAllText(Path.Combine(stateDir,"icon-style.txt")).Trim();if(saved=="mouse"||saved=="digits"||saved=="mouse-digits")style=saved; } catch { }
            status.Enabled=false;
            var refresh=new ToolStripMenuItem(UiText.T("重新连接","Reconnect"),null,(s,e)=>Guard(Restart));
            var info=new ToolStripMenuItem(UiText.T("诊断信息","Battery details"),null,(s,e)=>ShowDetails());
            var styles=new ToolStripMenuItem(UiText.T("图标样式","Icon style"));styles.DropDownItems.AddRange(new ToolStripItem[]{mouse,digits,combined});
            mouse.Click+=(s,e)=>SaveSetting(()=>SetStyle("mouse"));digits.Click+=(s,e)=>SaveSetting(()=>SetStyle("digits"));combined.Click+=(s,e)=>SaveSetting(()=>SetStyle("mouse-digits"));
            startup.Click+=(s,e)=>SaveSetting(()=>{SetStartup(!GetStartup());startup.Checked=GetStartup();});
            var exit=new ToolStripMenuItem(UiText.T("退出","Exit"),null,(s,e)=>ExitThread());
            menu.Items.AddRange(new ToolStripItem[]{status,new ToolStripSeparator(),refresh,info,styles,startup,exit});
            menu.Opening+=(s,e)=>{startup.Checked=GetStartup();mouse.Checked=style=="mouse";digits.Checked=style=="digits";combined.Checked=style=="mouse-digits";Guard(Update);};
            tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>ShowDetails();
            tray.Icon=MouseIcons.Create(null,false,MouseIcons.TrayIconSize(),style,LightTheme());tray.Text=UiText.T("CHERRY MW5500 · 电量未知","CHERRY MW5500 · Battery unknown");tray.Visible=true;
            Restart();
            timer.Tick+=(s,e)=>{if(stop.WaitOne(0)){ExitThread();return;}if(showDetails.WaitOne(0))ShowDetails();Guard(Update);};
            SystemEvents.PowerModeChanged+=PowerChanged;
            timer.Start();if(details)ShowDetails();
        }
        void PowerChanged(object sender,PowerModeChangedEventArgs e) { if(e.Mode==PowerModes.Resume)resume=true; }
        static bool LightTheme() {
            try { using(var k=Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize")) return k!=null && Convert.ToInt32(k.GetValue("SystemUsesLightTheme",0))==1; } catch { return false; }
        }
        public static bool GetStartup() {
            try {
                string target=ReadStartupShortcutTarget();
                if(String.Equals(target,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)) return true;
            } catch { }
            return IsLegacyRunEntryOwned();
        }
        public static void SetStartup(bool enabled) {
            string shortcutPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),StartupLinkName);
            if(enabled) {
                if(File.Exists(shortcutPath) && !String.Equals(ReadStartupShortcutTarget(),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                    throw new IOException(UiText.T("启动文件夹中已存在同名快捷方式，未覆盖它。","A shortcut with this name already exists in the Startup folder."));
                WriteStartupShortcut(shortcutPath);
            } else if(File.Exists(shortcutPath) && String.Equals(ReadStartupShortcutTarget(),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)) {
                File.Delete(shortcutPath);
            }
            RemoveLegacyRunEntry();
        }
        static bool IsLegacyRunEntryOwned() {
            try {
                using(var k=Registry.CurrentUser.OpenSubKey(RunKey)) {
                    if(k==null) return false;
                    string command=Convert.ToString(k.GetValue("MouseBatteryTray"));
                    string expected="\""+Application.ExecutablePath+"\"";
                    return String.Equals(command,expected,StringComparison.OrdinalIgnoreCase);
                }
            } catch { return false; }
        }
        static void RemoveLegacyRunEntry() {
            if(!IsLegacyRunEntryOwned()) return;
            using(var k=Registry.CurrentUser.OpenSubKey(RunKey,true)) if(k!=null) k.DeleteValue("MouseBatteryTray",false);
        }
        static object CreateShortcut(string path,out object shell,out Type shellType) {
            shellType=Type.GetTypeFromProgID("WScript.Shell",true);
            shell=Activator.CreateInstance(shellType);
            return shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
        }
        static string ReadStartupShortcutTarget() {
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),StartupLinkName);
            if(!File.Exists(path)) return null;
            object shell=null,shortcut=null;Type shellType=null;
            try {
                shortcut=CreateShortcut(path,out shell,out shellType);
                return Convert.ToString(shortcut.GetType().InvokeMember("TargetPath",BindingFlags.GetProperty,null,shortcut,null));
            } finally {
                if(shortcut!=null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
        }
        static void WriteStartupShortcut(string path) {
            object shell=null,shortcut=null;Type shellType=null;
            try {
                shortcut=CreateShortcut(path,out shell,out shellType);
                Type type=shortcut.GetType();
                type.InvokeMember("TargetPath",BindingFlags.SetProperty,null,shortcut,new object[]{Application.ExecutablePath});
                type.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,shortcut,new object[]{Path.GetDirectoryName(Application.ExecutablePath)});
                type.InvokeMember("IconLocation",BindingFlags.SetProperty,null,shortcut,new object[]{Application.ExecutablePath+",0"});
                type.InvokeMember("Description",BindingFlags.SetProperty,null,shortcut,new object[]{UiText.T("CHERRY MW5500 电量工具","CHERRY MW5500 Battery Tray")});
                type.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
            } finally {
                if(shortcut!=null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
        }
        void SaveSetting(Action change) { try { change(); }catch(Exception ex){MessageBox.Show(UiText.T("设置未保存：\r\n","Settings could not be saved:\r\n")+ex.Message,UiText.T("设置失败","Settings error"),MessageBoxButtons.OK,MessageBoxIcon.Warning);} }
        void SetStyle(string value) { File.WriteAllText(Path.Combine(stateDir,"icon-style.txt"),value);style=value;iconKey="";Guard(Update); }
        void Restart() {
            if(monitor!=null){monitor.Dispose();if(!monitor.HasStopped)throw new IOException(UiText.T("上一次读取尚未结束，请稍后重试。","The previous read has not finished. Please try again."));}
            monitor=new BatteryMonitor();lastTick=DateTime.UtcNow;resume=false;Update();
        }
        string Describe(BatterySnapshot s) {
            if(s.Status=="Fresh" && s.Percent.HasValue)
                return s.Percent.Value+"%"+(s.Charging?UiText.T(" · 充电中"," · Charging"):"");
            if(s.Status=="Confirming")return UiText.T("电量确认中","Confirming battery level")+(s.Charging?UiText.T(" · 充电中"," · Charging"):"");
            if(s.Status=="Stale")return UiText.T("等待新电量报告","Waiting for fresh battery report");
            if(s.Status=="ReceiverMissing")return UiText.T("接收器未连接","Receiver not connected");
            if(s.Status=="MultipleReceivers")return UiText.T("检测到多个接收器","Multiple receivers detected");
            if(s.Status=="ReadError")return UiText.T("电量读取异常","Battery read error");
            return UiText.T("电量未知","Battery unknown");
        }
        static string DescribeStatus(string status) {
            switch(status) {
                case "Fresh": return UiText.T("最新","Fresh");
                case "Confirming": return UiText.T("确认中","Confirming");
                case "Stale": return UiText.T("已过期","Stale");
                case "ReceiverMissing": return UiText.T("接收器未连接","Receiver not connected");
                case "MultipleReceivers": return UiText.T("检测到多个接收器","Multiple receivers");
                case "ReadError": return UiText.T("读取异常","Read error");
                case "Waiting": return UiText.T("等待报告","Waiting");
                default: return UiText.T("未知","Unknown");
            }
        }
        string Details(BatterySnapshot s) {
            string received=s.ReceivedUtc==default(DateTime)?UiText.T("尚未收到","Not received"):s.ReceivedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+UiText.T("（"," (")+s.AgeSeconds+UiText.T("秒前）"," seconds ago)");
            string reported=s.ReportedPercent.HasValue?s.ReportedPercent.Value+"%"+(s.ReportedCharging==true?UiText.T(" · 设备报告充电中"," · Device reports charging"):UiText.T(" · 设备未报告充电"," · Device does not report charging")):UiText.T("暂无","Unavailable");
            string stable=s.LastStablePercent.HasValue?s.LastStablePercent.Value+"%"+UiText.T("（"," (")+s.LastStableUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+UiText.T("）",")"):UiText.T("暂无","Unavailable");
            return status.Text+UiText.T("\r\n\r\n最新设备上报：","\r\n\r\nLatest device report: ")+reported+UiText.T("\r\n收到时间：","\r\nReceived: ")+received+UiText.T("\r\n上次确认：","\r\nLast confirmed: ")+stable+
                UiText.T("\r\n状态：","\r\nStatus: ")+DescribeStatus(s.Status)+(s.ConfirmationReason==null?"":" · "+s.ConfirmationReason+UiText.T("（"," (")+s.ConfirmationReports+UiText.T("份新报告）",s.ConfirmationReports==1?" fresh report)":" fresh reports)"))+
                UiText.T("\r\n数据来源：","\r\nSource: ")+s.Source+UiText.T("\r\n原始报告：","\r\nRaw report: ")+(s.Raw??UiText.T("暂无","Unavailable"))+
                (String.IsNullOrEmpty(s.Error)?"":UiText.T("\r\n读取原因：","\r\nRead error: ")+s.Error)+(String.IsNullOrEmpty(diagnostics.LastError)?"":"\r\n"+diagnostics.LastError);
        }
        void Update() {
            var now=DateTime.UtcNow;
            if(resume || (now-lastTick).TotalSeconds>10 || now<lastTick){Restart();return;}
            lastTick=now;
            var s=monitor.GetSnapshot();int size=MouseIcons.TrayIconSize();bool light=LightTheme();
            string key=style+"/"+s.Percent+"/"+s.Charging+"/"+size+"/"+light;
            if(key!=iconKey){var old=tray.Icon;tray.Icon=MouseIcons.Create(s.Percent,s.Charging,size,style,light);if(old!=null)old.Dispose();iconKey=key;}
            status.Text="CHERRY MW5500 · "+Describe(s);
            tray.Text=status.Text.Substring(0,Math.Min(63,status.Text.Length));
            if(s.Status=="Fresh" && s.Percent<30 && !s.Charging && !warned){tray.ShowBalloonTip(7000,UiText.T("鼠标电量低","Low mouse battery"),UiText.T("剩余 ","Battery remaining: ")+s.Percent+UiText.T("%，请及时充电。","%. Please charge your mouse."),ToolTipIcon.Warning);warned=true;}
            if(s.Status=="Fresh" && (s.Percent>=35 || s.Charging))warned=false;
            if(detailText!=null && !detailText.IsDisposed)detailText.Text=Details(s);
            string revision=s.Revision+"/"+s.Status+"/"+s.ReceivedUtc.Ticks+"/"+style;
            if(revision!=logKey || (now-lastSnapshot).TotalSeconds>=15){
                var record=new { TimestampUtc=now.ToString("o"),Pid=Process.GetCurrentProcess().Id,Version=typeof(TrayContext).Assembly.GetName().Version.ToString(3),IconSize=size,IconStyle=style,Status=s.Status,Percent=s.Percent,Charging=s.Charging,ReceivedUtc=s.ReceivedUtc==default(DateTime)?null:s.ReceivedUtc.ToString("o"),Raw=s.Raw,Error=s.Error,AgeSeconds=s.AgeSeconds,ReportedPercent=s.ReportedPercent,ReportedCharging=s.ReportedCharging,LastStablePercent=s.LastStablePercent,LastStableUtc=s.LastStableUtc==default(DateTime)?null:s.LastStableUtc.ToString("o"),ConfirmationReason=s.ConfirmationReason,ConfirmationReports=s.ConfirmationReports,Source=s.Source };
                diagnostics.Write(record,revision!=logKey);
                logKey=revision;lastSnapshot=now;
            }
        }
        void Guard(Action action) { try { action(); }catch(Exception ex){var old=tray.Icon;tray.Icon=MouseIcons.Create(null,false,MouseIcons.TrayIconSize(),style,LightTheme());if(old!=null)old.Dispose();iconKey="";status.Text=tray.Text=UiText.T("CHERRY MW5500 · 读取异常","CHERRY MW5500 · Read error");try{File.WriteAllText(Path.Combine(stateDir,"last-error.txt"),DateTime.UtcNow.ToString("o")+"\r\n"+ex);}catch{}} }
        void ShowDetails() {
            if(detailForm!=null&&!detailForm.IsDisposed){detailForm.Activate();return;}
            detailForm=new Form { Text=UiText.T("CHERRY MW5500 · 电量详情","CHERRY MW5500 · Battery details"),ClientSize=new Size(660,380),StartPosition=FormStartPosition.CenterScreen,Font=new Font(UiText.T("Microsoft YaHei UI","Segoe UI"),10),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false };
            detailText=new Label { Dock=DockStyle.Fill,Padding=new Padding(20),AutoSize=false };
            detailForm.Controls.Add(detailText);detailForm.Show();Guard(Update);
        }
        protected override void ExitThreadCore() { Cleanup();base.ExitThreadCore(); }
        void Cleanup() { if(closed)return;closed=true;timer.Stop();SystemEvents.PowerModeChanged-=PowerChanged;if(monitor!=null)monitor.Dispose();if(detailForm!=null)detailForm.Dispose();tray.Visible=false;if(tray.Icon!=null)tray.Icon.Dispose();tray.Dispose();menu.Dispose();timer.Dispose();stop.Dispose();showDetails.Dispose(); }
        protected override void Dispose(bool disposing) { if(disposing)Cleanup();base.Dispose(disposing); }
    }
}
