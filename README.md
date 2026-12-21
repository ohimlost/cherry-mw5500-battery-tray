# Cherry MW5500 Battery Tray

A Windows system tray utility dedicated to the CHERRY MW5500 wireless mouse. Check battery level through the 2.4 GHz receiver without opening CHERRY Fusion.

[Download](https://github.com/ohimlost/cherry-mw5500-battery-tray/releases/latest) · [简体中文](README.zh-CN.md) · [Automatic language site](https://ohimlost.github.io/cherry-mw5500-battery-tray/)

## Screenshots

<img src="docs/images/MW5500-tray.png" alt="Windows tray at 79 percent">

Actual Windows tray at 79%.

<img src="docs/images/MW5500-icon-styles.png" alt="Three tray icon styles" width="192">

Mouse outline · Large percentage · Mouse with percentage

<img src="docs/images/MW5500-details-en.png" width="600" alt="Battery details window">

## Features

- Three tray icons: mouse outline, large percentage, or percentage inside the mouse outline.
- Green while charging and red when the battery is low.
- Double-click the tray icon to view the battery level, report timestamp, and raw HID report.
- Stale values are hidden until fresh reports arrive.
- Optional launch at sign-in, reconnect, and uninstall.
- No administrator privileges, extra drivers, or network access. All data stays on the PC.

## Installation

Download the installer or portable ZIP from [Releases](https://github.com/ohimlost/cherry-mw5500-battery-tray/releases/latest). Run the installer or extract the ZIP and launch CherryMouseBattery.exe.

Plug in the MW5500 2.4 GHz receiver. Right-click the tray icon to select a display style.

## Compatibility

- Windows 10/11 x64 and .NET Framework 4.7.2 or later.
- CHERRY MW5500 with a 2.4 GHz wireless receiver.
- Automatic language selection: Chinese on Chinese-language Windows, English on all other systems.

The utility passively listens for FF11 HID battery reports and displays the reported percentage. Independent reports confirm readings at startup, reconnection, and significant battery changes. The current percentage is hidden after 90 seconds without a fresh report.


## Build

On Windows, run these PowerShell commands:

    powershell -ExecutionPolicy Bypass -File .\Build.ps1
    powershell -ExecutionPolicy Bypass -File .\Build-Setup.ps1

Output files are placed in the build directory.

Diagnostic data: %LOCALAPPDATA%\CherryMouseBattery

## License

[MIT](LICENSE) · Independent, unofficial utility.
