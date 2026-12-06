# GitHub Actions용: 빌드 → 자체 시험 → 설치·제거 시험 → 배포 파일 만들기
# 결과: 저장소 맨 위 out\ 폴더 (설치 파일, 압축 파일, 시험 결과)
# 이 파일은 한글이 들어 있으므로 UTF-8 BOM으로 저장합니다.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)   # saenggibu-helper
$repo = Split-Path -Parent $root
$out = Join-Path $repo 'out'
$tmp = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [IO.Path]::GetTempPath() }
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null

# 프로그램 실행 후 끝날 때까지 기다림. Start-Process -Wait는 그 프로그램이 띄운 다른 프로그램까지
# 기다리므로(업데이트 설치 뒤 다시 실행되는 프로그램 등) 쓰지 않음. 3분이 넘으면 실패로 봄
function Invoke-Exe([string]$file, [string]$arguments) {
    $p = [Diagnostics.Process]::Start($file, $arguments)
    if (-not $p.WaitForExit(180000)) { try { $p.Kill() } catch { }; throw "시간 초과: $file $arguments" }
    return $p.ExitCode
}

# 1. 버전 확인: Program.cs, Setup.cs, README.txt 가 같아야 함
function Get-Ver($file, $pattern) {
    $m = [regex]::Match([IO.File]::ReadAllText($file), $pattern)
    if (-not $m.Success) { throw "버전을 찾지 못함: $file" }
    return $m.Groups[1].Value
}
$ver = Get-Ver (Join-Path $root 'src\Program.cs') 'const string Version = "([0-9.]+)"'
$verSetup = Get-Ver (Join-Path $root 'setup\Setup.cs') 'const string Version = "([0-9.]+)"'
$verReadme = Get-Ver (Join-Path $root 'README.txt') '우리반 생기부 도우미 ([0-9.]+)'
if ($ver -ne $verSetup -or $ver -ne $verReadme) {
    throw "버전이 서로 다릅니다. Program.cs=$ver, Setup.cs=$verSetup, README.txt=$verReadme"
}
Write-Host "버전: $ver"
if ($env:GITHUB_OUTPUT) { [IO.File]::AppendAllText($env:GITHUB_OUTPUT, "version=$ver`n") }

# 2. 빌드
& (Join-Path $root 'build.ps1')
$app = Join-Path $root 'dist\app'
$exe = Join-Path $app 'SaenggibuHelper.exe'
$setup = Get-ChildItem (Join-Path $root 'dist') -Filter *.exe | Select-Object -First 1
if (-not (Test-Path $exe) -or -not $setup) { throw "빌드 결과 파일이 없습니다." }

# 3. 자체 시험 (화면 시험은 빼고 단위 시험·예시문 검사만. 화면 시험은 PC에서)
$result = Join-Path $out 'selftest.txt'
$data = Join-Path $tmp 'sh_testdata'
$code = Invoke-Exe $exe "/selftest /nouitest /net `"/out=$result`" `"/data=$data`" `"/shots=$out\shots`""
if (Test-Path $result) { Get-Content $result -Encoding UTF8 | ForEach-Object { Write-Host $_ } }
if ($code -ne 0) { throw "자체 시험 실패 (종료 코드 $code)" }

# 4. 설치·제거 시험 (조용한 설치). 제거 프로그램은 폴더 이름이 SaenggibuHelper일 때만 폴더를 지움
$inst = Join-Path $tmp 'sh_install\SaenggibuHelper'
$setupLog = Join-Path ([IO.Path]::GetTempPath()) 'SaenggibuHelper_setup.log'
if (Test-Path $setupLog) { Remove-Item $setupLog -Force }
function Show-SetupLog { if (Test-Path $setupLog) { Get-Content $setupLog -Encoding UTF8 | ForEach-Object { Write-Host "  설치 기록: $_" }; Remove-Item $setupLog -Force } }
$code = Invoke-Exe $setup.FullName "/silent `"/dir=$inst`""
Show-SetupLog
if ($code -ne 0) { throw "설치 시험 실패 (종료 코드 $code)" }
foreach ($f in @('SaenggibuHelper.exe', 'uninstall.exe', 'bank', 'README.txt')) {
    if (-not (Test-Path (Join-Path $inst $f))) { throw "설치 후 $f 가 없습니다." }
}
# 프로그램 안 [업데이트 확인]이 쓰는 덮어 설치(/update) 시험: 설치 후 프로그램을 다시 실행하므로 바로 닫음
$code = Invoke-Exe $setup.FullName "/update `"/dir=$inst`""
Show-SetupLog
if ($code -ne 0) { throw "업데이트 설치 시험 실패 (종료 코드 $code)" }
Start-Sleep -Seconds 3
$started = Get-Process SaenggibuHelper -ErrorAction SilentlyContinue
if (-not $started) { Write-Host "::warning::업데이트 뒤 프로그램이 다시 실행되지 않았습니다." }
$started | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SaenggibuHelper'
if (-not (Test-Path $reg)) { throw "앱 제거 목록에 등록되지 않았습니다." }
$code = Invoke-Exe (Join-Path $inst 'uninstall.exe') '/uninstall /silent'
Show-SetupLog
if ($code -ne 0) { throw "제거 시험 실패 (종료 코드 $code)" }
if (Test-Path $reg) { throw "제거 후에도 앱 제거 목록에 남아 있습니다." }
Start-Sleep -Seconds 5
if (Test-Path $inst) { Write-Host "::warning::제거 후 설치 폴더가 남아 있습니다: $inst" }
Write-Host "설치·제거 시험 통과"

# 5. 설치 없이 쓰는 폴더의 [지금 업데이트](/update /portable): 파일만 바꾸고 제거 목록·uninstall.exe는 만들지 않음
$port = Join-Path $tmp 'sh_portable\SaenggibuHelper'
if (Test-Path $port) { Remove-Item $port -Recurse -Force }
New-Item -ItemType Directory -Force -Path $port | Out-Null
Copy-Item (Join-Path $app '*') $port -Recurse -Force
Set-Content -Path (Join-Path $port 'README.txt') -Value 'old' -Encoding UTF8
$code = Invoke-Exe $setup.FullName "/update /portable `"/dir=$port`""
Show-SetupLog
if ($code -ne 0) { throw "압축판 업데이트 시험 실패 (종료 코드 $code)" }
Start-Sleep -Seconds 3
Get-Process SaenggibuHelper -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
if ((Get-Content (Join-Path $port 'README.txt') -Raw -Encoding UTF8).Trim() -eq 'old') { throw "압축판 업데이트 뒤에도 파일이 바뀌지 않았습니다." }
if (Test-Path (Join-Path $port 'uninstall.exe')) { throw "압축판 업데이트가 uninstall.exe를 만들었습니다." }
if (Test-Path $reg) { throw "압축판 업데이트가 앱 제거 목록에 등록했습니다." }
Remove-Item (Split-Path $port) -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "압축판 업데이트 시험 통과"

# 5. 배포 파일 (GitHub 첨부 파일 이름은 영문으로)
Copy-Item $setup.FullName (Join-Path $out "SaenggibuHelper_Setup_v$ver.exe")
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($app, (Join-Path $out "SaenggibuHelper_v${ver}_portable.zip"), [IO.Compression.CompressionLevel]::Optimal, $true)
Get-ChildItem $out | ForEach-Object { Write-Host ("  {0}  {1:N0} bytes" -f $_.Name, $_.Length) }
