# Builds dist\LayoutFix.exe with the compiler that is part of Windows. Nothing has to be installed.
#   build.ps1          the program
#   build.ps1 -Icon    draws src\app.ico again first
param([switch]$Icon)
$ErrorActionPreference = 'Stop'; $root = $PSScriptRoot; $net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $csc = "$net\csc.exe"
New-Item -ItemType Directory -Force "$root\dist", "$root\build" | Out-Null
if ($Icon -or -not (Test-Path "$root\src\app.ico")) {
    & $csc /nologo /utf8output /codepage:65001 /r:System.Drawing.dll /out:"$root\build\Icon.exe" "$root\tools\icon\Icon.cs" "$root\src\Look.cs"; if ($LASTEXITCODE) { exit 1 }
    & "$root\build\Icon.exe" "$root\src\app.ico"
}
$src = 'Core', 'Sender', 'Native', 'Desk', 'Hook', 'Settings', 'Look', 'Texts', 'Program' | ForEach-Object { "$root\src\$_.cs" }
& $csc /nologo /utf8output /codepage:65001 /target:winexe /platform:anycpu /optimize+ /warn:4 "/win32icon:$root\src\app.ico" "/win32manifest:$root\src\app.manifest" "/resource:$root\src\model.bin,model.bin" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/r:$net\WPF\UIAutomationClient.dll" "/r:$net\WPF\UIAutomationTypes.dll" "/r:$net\WPF\WindowsBase.dll" `
    "/out:$root\dist\LayoutFix.exe" $src
if ($LASTEXITCODE) { exit 1 }
$exe = Get-Item "$root\dist\LayoutFix.exe"; "built $($exe.FullName), $([math]::Round($exe.Length / 1KB)) KB"
