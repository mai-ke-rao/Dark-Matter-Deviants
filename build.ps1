# Builds Dark Matter Deviants for Windows and packages the installer.
#   .\build.ps1            -> dist\DarkMatterDeviants\ (portable, self-contained) + dist\DarkMatterDeviants_Setup_1.0.0.exe
#   .\build.ps1 -NoInstaller
param([switch]$NoInstaller)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = "$env:LOCALAPPDATA\dotnet-sdk\dotnet.exe" }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1; $env:DOTNET_NOLOGO = 1

$out = Join-Path $root 'dist\DarkMatterDeviants'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
& $dotnet publish (Join-Path $root 'DarkMatterDeviants.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true -p:DebugType=none -o $out
if ($LASTEXITCODE -ne 0) { throw 'publish failed' }
Write-Host "Portable build: $out"

if (-not $NoInstaller) {
    $iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "C:\Program Files (x86)\Inno Setup 6\ISCC.exe", "C:\Program Files\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 not found (winget install JRSoftware.InnoSetup)' }
    & $iscc /Q (Join-Path $root 'installer\DarkMatterDeviants.iss')
    if ($LASTEXITCODE -ne 0) { throw 'installer build failed' }
    Write-Host "Installer: $(Join-Path $root 'dist\DarkMatterDeviants_Setup_1.0.0.exe')"
}
