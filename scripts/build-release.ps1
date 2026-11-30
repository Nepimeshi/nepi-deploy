param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$LocalToolsDotnet = Join-Path $RepoRoot ".tools\dotnet\dotnet.exe"
$Dotnet = if (Test-Path $LocalToolsDotnet) { $LocalToolsDotnet } elseif (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe") { "$env:USERPROFILE\.dotnet\dotnet.exe" } else { "dotnet" }
$ReleaseDir = Join-Path $RepoRoot "release\NepiDeploy"

Write-Host "=== Nepi Deploy Portable Release Builder ===" -ForegroundColor Cyan
Write-Host "Using dotnet: $Dotnet"

if (-not $SkipTests) {
    Write-Host "`n[1/4] Running automated unit & integration test suite..." -ForegroundColor Yellow
    & $Dotnet test (Join-Path $RepoRoot "tests\NepiDeploy.Tests\NepiDeploy.Tests.csproj") -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw "Automated tests failed!" }
}

Write-Host "`n[2/4] Publishing self-contained single-file portable NepiDeploy.exe ($Runtime)..." -ForegroundColor Yellow
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null
$running = Get-Process -Name "NepiDeploy" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Closing running NepiDeploy.exe before updating executable..." -ForegroundColor DarkYellow
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

& $Dotnet publish (Join-Path $RepoRoot "src\NepiDeploy.App\NepiDeploy.App.csproj") `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $ReleaseDir

if ($LASTEXITCODE -ne 0) { throw "Publish failed!" }

Write-Host "`n[3/4] Running portable smoke test & memory footprint benchmark..." -ForegroundColor Yellow
$ExePath = Join-Path $ReleaseDir "NepiDeploy.exe"
Start-Process -FilePath $ExePath -ArgumentList "--smoke-test" -Wait
$SmokeLog = Join-Path $ReleaseDir "Logs\smoke-test-result.txt"
if (Test-Path $SmokeLog) {
    $result = Get-Content $SmokeLog -Raw
    Write-Host "Smoke & Memory Benchmark: $result" -ForegroundColor Green
}

Write-Host "`n[4/4] Packaging complete!" -ForegroundColor Green
$exeInfo = Get-Item $ExePath
Write-Host "Portable Executable: $($exeInfo.FullName) ($([Math]::Round($exeInfo.Length / 1MB, 2)) MB)"
Write-Host "Copy the entire '$ReleaseDir' folder to any USB drive, external HDD, or SSD."
