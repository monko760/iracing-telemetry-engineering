# Starts iRacing Studio locally on Windows.
# The app binds to http://127.0.0.1:5177 only. It is not a hosted service.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error "The .NET 8 SDK is required. Install it from https://dotnet.microsoft.com/download/dotnet/8.0"
}

$wwwroot = Join-Path $root "src\IRacingStudio.App\wwwroot\index.html"
if (-not (Test-Path $wwwroot)) {
    if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
        Write-Error "The UI has not been built and npm is not available. Install Node.js 22+ or copy a published build."
    }
    Push-Location (Join-Path $root "web")
    npm install
    npm run build
    Pop-Location
}

Write-Host "Starting iRacing Studio at http://127.0.0.1:5177"
Write-Host "Open an .ibt file from Documents\iRacing\telemetry"
Start-Process "http://127.0.0.1:5177"
dotnet run --project (Join-Path $root "src\IRacingStudio.App\IRacingStudio.App.csproj") -c Release
