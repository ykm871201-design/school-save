# GitHub Actions용: 릴리즈 만들기 (main 브랜치에 올렸을 때)
# 같은 버전의 릴리즈가 이미 있으면 건너뜁니다. 새로 내려면 Program.cs, Setup.cs, README.txt의 버전을 올리세요.
# 이 파일은 한글이 들어 있으므로 UTF-8 BOM으로 저장합니다.
param([Parameter(Mandatory = $true)][string]$Version)
$ErrorActionPreference = 'Continue'   # gh, git 의 오류 출력 때문에 멈추지 않게 하고 종료 코드로 판단
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$tag = "v$Version"
$repo = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path))
$out = Join-Path $repo 'out'

cmd /c "gh release view $tag >nul 2>&1"
if ($LASTEXITCODE -eq 0) {
    Write-Host "::notice::릴리즈 $tag 가 이미 있어 건너뜁니다. 새로 내려면 버전을 올리세요."
    exit 0
}

# 바뀐 내용: 바로 앞 버전 태그부터 지금까지의 커밋 제목
$prev = git tag --list 'v*' --sort=-v:refname | Where-Object { $_ -ne $tag } | Select-Object -First 1
if ($prev) { $changes = git log --no-merges --pretty=format:'- %s' "$prev..HEAD" }
else { $changes = git log --no-merges --pretty=format:'- %s' }
$changes = ($changes | Select-Object -First 40) -join "`n"
if (-not $changes) { $changes = '- (커밋 기록 없음)' }

$notes = @"
## 설치 방법
1. 아래 **SaenggibuHelper_Setup_v$Version.exe** 를 내려받아 실행합니다. (관리자 권한 필요 없음)
2. Windows가 '알 수 없는 게시자' 경고를 보이면 [추가 정보] → [실행]을 누릅니다.
3. 이미 설치되어 있으면 그대로 덮어 설치합니다. 작성한 자료는 그대로 남습니다.

설치하지 않고 쓰려면 **SaenggibuHelper_v${Version}_portable.zip** 을 풀고 SaenggibuHelper.exe 를 실행합니다.

나이스 옮기기는 처음에 꼭 **[2명만 시험]** 으로 칸 이동이 맞는지 확인하세요.

## 바뀐 내용$(if ($prev) { " ($prev 이후)" })
$changes
"@
$notesFile = Join-Path $env:RUNNER_TEMP 'release_notes.md'
[IO.File]::WriteAllText($notesFile, $notes, (New-Object System.Text.UTF8Encoding($false)))

$setup = Join-Path $out "SaenggibuHelper_Setup_v$Version.exe"
$zip = Join-Path $out "SaenggibuHelper_v${Version}_portable.zip"
foreach ($f in @($setup, $zip)) { if (-not (Test-Path $f)) { Write-Host "::error::파일이 없습니다: $f"; exit 1 } }

gh release create $tag "$setup#설치 파일 (v$Version)" "$zip#설치 없이 쓰기 압축 파일 (v$Version)" `
    --target $env:GITHUB_SHA --title "우리반 생기부 도우미 $Version" --notes-file $notesFile
if ($LASTEXITCODE -ne 0) { Write-Host "::error::릴리즈 만들기 실패"; exit 1 }
Write-Host "릴리즈 $tag 를 만들었습니다."
