param([switch]$TestBuild)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '需要 Windows x64 和 .NET Framework 4.8' }
New-Item -ItemType Directory -Path out -Force | Out-Null
function Invoke-RxMediaBuild ([string[]]$Options) {
    & $compiler /nologo /optimize+ /platform:x64 /codepage:65001 @Options
    if ($LASTEXITCODE -ne 0) { throw '编译失败' }
}
$base = @('/win32manifest:src\app.manifest','/win32icon:src\brand\favicon.ico','/resource:src\NOTICE.txt,NOTICE.txt')
$common = $base + @("/lib:$fx\WPF",'/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll,System.Net.Http.dll,System.Xml.Linq.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Security.dll,Microsoft.VisualBasic.dll,UIAutomationClient.dll,UIAutomationTypes.dll','/resource:src\Theme.xaml,Theme.xaml','/resource:src\brand\Rxing-Symbol-Ink-512w.png,Symbol.png','/resource:src\brand\Rxing-Symbol-Light-512w.png,Reverse.png','src\Frame.cs','src\Welcome.cs','src\ModelEditor.cs','src\Program.cs','src\UI.cs','src\Desk.cs','src\Layout.cs','src\Dialogs.cs','src\AiHot.cs','src\Studio.cs','src\Wire.cs','src\Radar.cs','src\Materials.cs','src\Storage.cs','/resource:src\engine.zip,engine.zip','/resource:src\engine.sha256,engine.sha256','src\RuntimeTools.cs','src\Editorial.cs','src\Watch.cs','src\Downloads.cs','src\Discover.cs','src\Covers.cs','src\Collection.cs','src\Explore.cs','src\Library.cs','src\Reading.cs','src\Flow.cs','src\Chat.cs','src\Insights.cs','src\Settings.cs','src\Board.cs','src\Data.cs','src\Browser.cs')
Invoke-RxMediaBuild (@('/target:winexe','/out:out\Rx-自媒体工作台.exe') + $common)
if (Test-Path -LiteralPath 'src\Setup.cs') {
    Invoke-RxMediaBuild ($base + @('/target:winexe','/out:out\Rx-自媒体工作台-安装程序.exe','/resource:out\Rx-自媒体工作台.exe,RxMedia.exe','/r:System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll','src\Setup.cs'))
}
if($TestBuild){
    Invoke-RxMediaBuild (@('/define:TEST','/target:exe','/main:RxMedia.Tests','/out:out\Check.exe') + $common + @('tests\Tests.cs','tests\StudioTests.cs','tests\Experience.cs','tests\Everyday.cs','tests\Discovery.cs','tests\Expansion.cs'))
}
Write-Host '构建成功。文件位于 out。'
