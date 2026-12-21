CHERRY MW5500 电量工具 1.2.2

支持 MW5500 2.4 GHz 接收器的 FF11 电量输入报告。
百分比是设备上报值，未通过电压换算、平均、估算或强制维持100%。

启动、重新连接或恢复后，先等两份独立一致的新报告，再显示确认的百分比。
正常读到并确认的新报告显示百分比；充电状态由“充电”变为“未报告充电”时，
进入“电量确认中”，至少两份独立新报告、间隔至少2秒且百分比相差不超过1点后，
显示最新实际上报值。明显突变（至少5点）也会先确认；正常1%放电立即显示。
重复轮询同一报告不算新证据，也不会延长其新鲜度。

90秒没有新报告后，图标不显示数字。详情分别显示最新上报、收到时间、
上次确认值与时间、待确认原因和原始包，历史值不会当作当前实时电量。

双击托盘图标查看电量详情。也可运行 CherryMouseBattery.exe --details：
已有实例会打开同一个详情窗口，不启动第二个HID读取器。
右键可以重连、选择图标样式、设置开机启动或退出。

状态保存在 LocalAppData\CherryMouseBattery\current.json，最多15秒更新一次发布心跳。
TimestampUtc / Pid 是状态发布时刻与来源进程；ReceivedUtc 是最近一份HID报告的时间。
Status=Fresh时Percent才是已确认且新鲜的当前值；Confirming / Stale等状态Percent为空。
ReportedPercent保留最近设备上报，LastStablePercent带上次确认时间，仅作历史诊断。
事件日志最多保留两个约1MB的文件；事件日志故障不再阻止current.json更新。
持久化错误会显示在详情中，并尽可能写入diagnostics-error.json，不再静默忽略。

本程序不联网、不安装驱动、不发送鼠标配置或充电控制命令。

CHERRY MW5500 Battery Tray 1.2.2
Windows 10/11 x64, .NET Framework 4.7.2 or later.
Connect the mouse using its 2.4 GHz USB receiver.

The tray icon shows the battery percentage reported by the mouse. Right-click
to reconnect, choose one of three icon styles, control launch at sign-in, or
exit. Double-click the icon to open battery details.

On startup, after reconnecting and after major battery changes, independent
reports confirm the current value. The displayed percentage is hidden when
no fresh report is received for 90 seconds. Charging is indicated in green.

The interface automatically uses Chinese on Chinese-language Windows and
English on other systems. Diagnostic data is stored locally in
LocalAppData\CherryMouseBattery. The program does not access the network or
send mouse configuration or charging control commands.
