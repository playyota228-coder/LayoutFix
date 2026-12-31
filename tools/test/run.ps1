# Builds and runs the headless checks. Example: tools\test\run.ps1 show=20
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Rest)
$root = Split-Path (Split-Path $PSScriptRoot); $out = Join-Path $root 'build'; New-Item -ItemType Directory -Force $out | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$files = @("$root\src\Core.cs", "$root\src\Sender.cs", "$PSScriptRoot\Test.cs", "$PSScriptRoot\PumpTest.cs")
& $csc /nologo /optimize+ /utf8output /codepage:65001 /out:"$out\Test.exe" $files; if ($LASTEXITCODE) { exit 1 }
$model = "$root\src\model.bin"; foreach ($r in $Rest) { if ($r -like 'model=*') { $model = $r.Substring(6) } }
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
& "$out\Test.exe" $model $PSScriptRoot @Rest
exit $LASTEXITCODE
