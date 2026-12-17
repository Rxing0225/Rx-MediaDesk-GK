$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$label='Rx-自媒体工作台'
$dest=Join-Path $PSScriptRoot ('out\package-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$stage=Join-Path $dest 'stage'
$code=Join-Path $stage 'source'
$portable=Join-Path $stage 'portable'
$drop=Join-Path $dest '交付'
$docs=Join-Path $drop '文档'
foreach($p in @($code,"$code\src\brand","$code\tests","$code\docs",$portable,$docs)){
    New-Item -Path $p -ItemType Directory | Out-Null
}
Copy-Item -LiteralPath 'build.ps1','package.ps1','restore-engine.ps1','README.md','.gitignore' -Destination $code
foreach($name in @('app.manifest','AiHot.cs','Materials.cs','Settings.cs','Board.cs','Studio.cs','Storage.cs','RuntimeTools.cs','Editorial.cs','engine.zip','engine.sha256','Watch.cs','Downloads.cs','Discover.cs','Covers.cs','Collection.cs','Explore.cs','Library.cs','Reading.cs','Flow.cs','Chat.cs','Insights.cs','Radar.cs','Wire.cs','Frame.cs','Welcome.cs','ModelEditor.cs','Browser.cs','Data.cs','Desk.cs','Dialogs.cs','Layout.cs','NOTICE.txt','Program.cs','Setup.cs','Theme.xaml','UI.cs')){
    Copy-Item -LiteralPath "src\$name" -Destination "$code\src"
}
foreach($name in @('favicon.ico','Rxing-Symbol-Ink-512w.png','Rxing-Symbol-Light-512w.png')){
    Copy-Item -LiteralPath "src\brand\$name" -Destination "$code\src\brand"
}
Copy-Item -LiteralPath 'docs\components' -Destination ("\docs") -Recurse
Copy-Item -LiteralPath 'tests\Experience.cs','tests\Everyday.cs','tests\Discovery.cs','tests\Expansion.cs','tests\StudioTests.cs','tests\Tests.cs','tests\Release.cs','tests\release.ps1' -Destination "$code\tests"
Copy-Item -LiteralPath 'docs\使用说明.txt','docs\快速上手.html','docs\项目选型.md','docs\V1选型.md' -Destination "$code\docs"
Copy-Item -LiteralPath 'docs\使用说明.txt','docs\快速上手.html','docs\项目选型.md','docs\V1选型.md','src\NOTICE.txt' -Destination $docs
Copy-Item -LiteralPath "out\$label.exe","out\$label-安装程序.exe" -Destination $drop
Copy-Item -LiteralPath "out\$label.exe",'docs\使用说明.txt','docs\快速上手.html','src\NOTICE.txt' -Destination $portable
Set-Content -LiteralPath "$portable\portable.ini" -Encoding ASCII -Value '[Portable]'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tools=[System.IO.Compression.ZipFile]::OpenRead((Resolve-Path 'src\engine.zip'))
try{
    foreach($folder in @("$portable\视频组件许可","$docs\视频组件许可")){
        New-Item -ItemType Directory -Path $folder | Out-Null
        foreach($entry in $tools.Entries){
            if($entry.Name -match '^[a-zA-Z0-9_.-]+\.txt$'){
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $folder $entry.Name))
            }
        }
    }
}finally{$tools.Dispose()}
[System.IO.Compression.ZipFile]::CreateFromDirectory($code,"$drop\$label-完整源码.zip",[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
[System.IO.Compression.ZipFile]::CreateFromDirectory($portable,"$drop\$label-免安装版.zip",[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
Write-Output $drop
