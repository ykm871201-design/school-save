# 우리반 생기부 도우미 빌드
#   powershell -ExecutionPolicy Bypass -File build.ps1
# 결과: dist\app\ (프로그램), dist\우리반생기부도우미_설치.exe (설치 파일)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$fw = Split-Path $csc

$dist = Join-Path $root 'dist'
$app = Join-Path $dist 'app'
if (Test-Path $app) { Remove-Item $app -Recurse -Force }
New-Item -ItemType Directory -Force $app | Out-Null

$icon = Join-Path $root 'assets\app.ico'
$iconArg = @()
if (Test-Path $icon) { $iconArg = @("/win32icon:$icon") }

$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Xml.dll', 'System.IO.Compression.dll', "$fw\System.Web.Extensions.dll") | ForEach-Object { "/r:$_" }
$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$exe = Join-Path $app 'SaenggibuHelper.exe'

& $csc /nologo /target:winexe /codepage:65001 /optimize+ /platform:anycpu /utf8output "/out:$exe" @iconArg @refs @src
if ($LASTEXITCODE -ne 0) { throw "프로그램 컴파일 실패" }

Copy-Item (Join-Path $root 'bank') (Join-Path $app 'bank') -Recurse
if (Test-Path (Join-Path $root 'README.txt')) { Copy-Item (Join-Path $root 'README.txt') $app }
Write-Host "프로그램: $exe"

# 설치 파일: 앱 폴더를 zip으로 묶어 Setup.exe 안에 넣음
$setupSrc = Join-Path $root 'setup\Setup.cs'
if (Test-Path $setupSrc) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = Join-Path $dist 'payload.zip'
    if (Test-Path $zip) { Remove-Item $zip -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    $setupExe = Join-Path $dist '우리반생기부도우미_설치.exe'
    $srefs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll') | ForEach-Object { "/r:$_" }
    & $csc /nologo /target:winexe /codepage:65001 /optimize+ /utf8output "/out:$setupExe" @iconArg @srefs "/resource:$zip,payload.zip" $setupSrc
    if ($LASTEXITCODE -ne 0) { throw "설치 파일 컴파일 실패" }
    Remove-Item $zip -Force
    Write-Host "설치 파일: $setupExe"
}
