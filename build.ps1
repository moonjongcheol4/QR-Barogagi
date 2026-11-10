# QR 바로 가기 - 빌드 스크립트
# 사용법: PowerShell에서  .\build.ps1
# 결과물: dist\QR-Barogagi.exe  (이 파일 하나만 배포하면 됩니다)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

# dotnet 명령 찾기 (PATH에 없으면 사용자 폴더 설치본 사용)
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe" }
if (-not (Test-Path $dotnet)) { throw ".NET SDK를 찾을 수 없습니다. https://dot.net 에서 SDK를 설치하세요." }

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

$proj = Join-Path $root "src\QR-Barogagi\QR-Barogagi.csproj"
$out = Join-Path $root "build-output"
$dist = Join-Path $root "dist"

Write-Host "빌드 중..." -ForegroundColor Cyan
& $dotnet build $proj -c Release -o $out --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "빌드 실패" }

New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item (Join-Path $out "QR-Barogagi.exe") (Join-Path $dist "QR-Barogagi.exe") -Force

$size = (Get-Item (Join-Path $dist "QR-Barogagi.exe")).Length
Write-Host ("완료: dist\QR-Barogagi.exe  ({0:N0} KB)" -f ($size / 1KB)) -ForegroundColor Green
