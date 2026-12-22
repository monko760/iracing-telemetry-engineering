$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Push-Location (Join-Path $root "web")
npm install
npm run build
Pop-Location

dotnet test (Join-Path $root "IRacingStudio.sln") -c Release
dotnet publish (Join-Path $root "src\IRacingStudio.App\IRacingStudio.App.csproj") -c Release -r win-x64 --self-contained true -o (Join-Path $root "publish\win-x64")

Write-Host "Published to publish\win-x64"
Write-Host "Run publish\win-x64\IRacingStudio.App.exe and open http://127.0.0.1:5177"
