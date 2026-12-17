# Restore only the verified video archive from the corresponding GitHub release.
param([string]$SourceZip)
$ErrorActionPreference = 'Stop'
$target = Join-Path $PSScriptRoot 'src\engine.zip'
$expected = '0F803158A3D73EDF9AC425A45CA55D9FB9EBAB3406C4C4FF4400D7C66E953E76'
$sourceHash = '53EA3796715DED3736A4833A138023A3445C85C2D33E2939C93CABD5C784B960'
$url = 'https://github.com/Rxing0225/Rx-MediaDesk/releases/download/v2.8.2/Rx-MediaDesk-2.8.2-source-full.zip'
if (Test-Path -LiteralPath $target) {
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $expected) {
        throw 'src\engine.zip already exists and differs from the published file. No file was replaced.'
    }
    Write-Host 'Video components already verified.'
    return
}
$dir = Join-Path $PSScriptRoot 'out'
[void][IO.Directory]::CreateDirectory($dir)
if (!$SourceZip) {
    $SourceZip = Join-Path $dir 'Rx-MediaDesk-2.8.2-source-full.zip'
    if (!(Test-Path -LiteralPath $SourceZip)) {
        $part = Join-Path $dir ([Guid]::NewGuid().ToString('N') + '.part')
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -Uri $url -UseBasicParsing -OutFile $part -TimeoutSec 600
        if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -ne $sourceHash) {
            throw 'The release archive failed SHA-256 verification.'
        }
        [IO.File]::Move($part,$SourceZip)
    }
}
$sourceFile = (Resolve-Path -LiteralPath $SourceZip).ProviderPath
if ((Get-FileHash -LiteralPath $sourceFile -Algorithm SHA256).Hash -ne $sourceHash) {
    throw 'Expected the full source archive from v2.8.2. SHA-256 mismatch.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($sourceFile)
try {
    $entry = @($archive.Entries | Where-Object { $_.FullName.Replace('\','/') -eq 'src/engine.zip' })
    if ($entry.Count -ne 1 -or $entry[0].Length -ne 138819368) { throw 'Missing or invalid video archive.' }
    $staged = Join-Path $PSScriptRoot ('src\' + [Guid]::NewGuid().ToString('N') + '.new')
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0],$staged)
    if ((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $expected) {
        throw 'Video archive did not pass SHA-256 verification.'
    }
    [IO.File]::Move($staged,$target)
} finally { $archive.Dispose() }
Write-Host 'Verified src\engine.zip.'
