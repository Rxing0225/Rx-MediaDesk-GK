$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$dir=Join-Path ([IO.Path]::GetTempPath()) ('RxMedia Package 测试 '+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -Path $dir -ItemType Directory | Out-Null
Copy-Item -LiteralPath 'out\Rx-自媒体工作台.exe','out\Rx-自媒体工作台-安装程序.exe' -Destination $dir
Set-Content -LiteralPath (Join-Path $dir portable.ini) -Value '[Portable]'
$fx = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$exe = Join-Path $dir 'Release.exe'
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/out:$exe" "/lib:$fx\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll tests\Release.cs
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
& $exe
if($LASTEXITCODE -ne 0){throw 'Release smoke test failed'}
