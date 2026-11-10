# 자동 시험 실행 스크립트
# 사용법: PowerShell에서  .\tests\run-smoke.ps1
# 실제 창을 띄워 파일 넣기·붙여넣기·화면 캡처를 자동으로 해 보고 PASS/FAIL을 출력합니다.
# (화면 캡처 검사는 화면이 잠겨 있으면 실패할 수 있습니다)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe" }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

$out = Join-Path $root "build-output\smoke"
& $dotnet build (Join-Path $root "tests\SmokeTest\SmokeTest.csproj") -c Release -o $out --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "시험 프로그램 빌드 실패" }

$shots = Join-Path $root "build-output\smoke-shots"
& (Join-Path $out "SmokeTest.exe") (Join-Path $root "test-images") $shots
Write-Host "화면 그림: $shots"
exit $LASTEXITCODE
