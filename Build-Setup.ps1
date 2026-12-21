$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Build.ps1')
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build = Join-Path $PSScriptRoot 'build'
$argsList = @('/nologo','/codepage:65001','/target:winexe','/optimize+','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:Microsoft.CSharp.dll',"/win32manifest:$PSScriptRoot\app\app.manifest","/out:$build\CherryMouseBattery-Setup-1.2.2.exe")
foreach ($file in @('CherryMouseBattery.exe','MouseBatteryNative.dll','CherryMouseBattery.exe.config','Readme.txt')) {
    $argsList += "/resource:$build\$file,$file"
}
$argsList += "/resource:$PSScriptRoot\LICENSE,LICENSE"
$argsList += "$PSScriptRoot\app\Setup.cs", "$PSScriptRoot\UiText.cs"
& $compiler @argsList
if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }
