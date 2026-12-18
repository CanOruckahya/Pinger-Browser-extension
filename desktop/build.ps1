#Requires -Version 5.1
<#
.SYNOPSIS
  Pinger Desktop Windows .exe derleme scripti.
  Hem hafif (.NET 8 Desktop Runtime gerektiren) hem de bagimsiz (standalone) tek-dosya .exe uretir.
#>
param(
  [ValidateSet("All", "Light", "Standalone")]
  [string]$Mode = "All",
  [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$DesktopDir = $PSScriptRoot
$DistDir = Join-Path $DesktopDir "dist"
$CoreTests = Join-Path $DesktopDir "Pinger.Core.Tests\Pinger.Core.Tests.csproj"
$DesktopProj = Join-Path $DesktopDir "Pinger.Desktop\Pinger.Desktop.csproj"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
  throw ".NET 8 SDK bulunamadi. https://dotnet.microsoft.com/download/dotnet/8.0"
}

if (-not $SkipTests) {
  Write-Host "[1/3] Core testleri calistiriliyor..." -ForegroundColor Yellow
  dotnet run --project $CoreTests -c Release
  if ($LASTEXITCODE -ne 0) { throw "Core testleri basarisiz." }
}

if ($Mode -eq "All" -or $Mode -eq "Light") {
  $LightOut = Join-Path $DistDir "light"
  Write-Host "[2/3] Hafif tek-dosya PingerDesktop.exe derleniyor..." -ForegroundColor Yellow
  dotnet publish $DesktopProj -c Release -r win-x64 `
    --self-contained false `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $LightOut
  if ($LASTEXITCODE -ne 0) { throw "Light publish basarisiz." }
}

if ($Mode -eq "All" -or $Mode -eq "Standalone") {
  $StandaloneOut = Join-Path $DistDir "standalone"
  Write-Host "[3/3] Bagimsiz tek-dosya PingerDesktop-standalone.exe derleniyor..." -ForegroundColor Yellow
  dotnet publish $DesktopProj -c Release -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $StandaloneOut
  if ($LASTEXITCODE -ne 0) { throw "Standalone publish basarisiz." }

  $BuiltExe = Join-Path $StandaloneOut "PingerDesktop.exe"
  $TargetExe = Join-Path $StandaloneOut "PingerDesktop-standalone.exe"
  if (Test-Path $BuiltExe) {
    Move-Item -Path $BuiltExe -Destination $TargetExe -Force
  }
}

Write-Host ""
Write-Host "[OK] Derleme tamamlandi!" -ForegroundColor Green
Get-ChildItem -Path $DistDir -Recurse -Filter "*.exe" | ForEach-Object {
  $mb = [math]::Round($_.Length / 1MB, 2)
  $kb = [math]::Round($_.Length / 1KB, 0)
  Write-Host ("  - {0} ({1} KB / {2} MB)" -f $_.FullName, $kb, $mb) -ForegroundColor Cyan
}
