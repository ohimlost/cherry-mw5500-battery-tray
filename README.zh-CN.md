# Cherry MW5500 Battery Tray

专为 CHERRY MW5500 设计的 Windows 托盘电量工具。通过 2.4 GHz 接收器读取电量，无需打开 CHERRY Fusion。

[下载](https://github.com/ohimlost/cherry-mw5500-battery-tray/releases/latest) · [English](README.md) · [自动语言介绍页](https://ohimlost.github.io/cherry-mw5500-battery-tray/)

## 截图

<img src="docs/images/MW5500-tray.png" alt="实机托盘电量 79%">

实机托盘电量 79%。

<img src="docs/images/MW5500-icon-styles.png" alt="三种托盘图标样式" width="192">

简约鼠标 · 大数字 · 鼠标内嵌数字

<img src="docs/images/MW5500-details.png" width="600" alt="电量详情窗口">

## 功能

- 三种图标：鼠标轮廓、大数字、鼠标内嵌数字。
- 充电时显示绿色，低电量时显示红色。
- 双击托盘图标查看当前电量、报告时间和原始 HID 数据。
- 电量数据过期时隐藏数字，收到新报告后自动恢复。
- 支持开机自启、重新连接和卸载。
- 无需管理员权限或额外驱动，所有数据保存在本地。

## 安装

从 [Releases](https://github.com/ohimlost/cherry-mw5500-battery-tray/releases/latest) 下载：

| 文件 | 用途 |
| --- | --- |
| CherryMouseBattery-Setup-1.2.2.exe | 安装版，支持开机自启和卸载 |
| CherryMouseBattery-Portable-1.2.2.zip | 便携版，解压后运行 CherryMouseBattery.exe |

连接 MW5500 的 2.4 GHz 接收器，即可在系统托盘查看电量。右键图标可切换图标样式。

## 兼容性

- Windows 10/11 x64，.NET Framework 4.7.2 或以上。
- CHERRY MW5500 2.4 GHz 无线连接。
- 界面自动适配系统语言：中文系统显示中文，其他语言默认英语。

程序被动监听接收器的 HID FF11 电量报告，显示设备直接上报的百分比。启动、重连或电量突变时需要独立报告确认，90 秒没有新报告时隐藏当前百分比。


## 编译

在 Windows PowerShell 中运行：

    powershell -ExecutionPolicy Bypass -File .\Build.ps1
    powershell -ExecutionPolicy Bypass -File .\Build-Setup.ps1

编译后的文件保存在 build 目录中。

诊断数据目录为 %LOCALAPPDATA%\CherryMouseBattery。

## 许可证

[MIT](LICENSE) · 第三方独立工具。
