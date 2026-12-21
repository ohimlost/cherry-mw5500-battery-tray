$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build=Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Path $build -Force | Out-Null
& $compiler /nologo /codepage:65001 /optimize+ /target:library ('/out:'+(Join-Path $build 'MouseBatteryNative.dll')) (Join-Path $PSScriptRoot 'MouseBatteryNative.cs') (Join-Path $PSScriptRoot 'BatteryMonitor.cs') (Join-Path $PSScriptRoot 'UiText.cs')
if($LASTEXITCODE -ne 0){throw 'Battery library build failed.'}
& $compiler /nologo /codepage:65001 /optimize+ /target:winexe ('/out:'+(Join-Path $build 'CherryMouseBattery.exe')) ('/reference:'+(Join-Path $build 'MouseBatteryNative.dll')) /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll (Join-Path $PSScriptRoot 'app\TrayApp.cs') (Join-Path $PSScriptRoot 'app\DiagnosticsWriter.cs')
if($LASTEXITCODE -ne 0){throw 'Battery tray build failed.'}
Copy-Item (Join-Path $PSScriptRoot "app\CherryMouseBattery.exe.config"), (Join-Path $PSScriptRoot "Readme.txt") $build -Force
Get-ChildItem -LiteralPath $build -File | ForEach-Object {[pscustomobject]@{Name=$_.Name;Length=$_.Length;Sha256=(Get-FileHash -LiteralPath $_.FullName).Hash}} | ConvertTo-Json
