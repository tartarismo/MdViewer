# Build completa: test → publish self-contained single-file → MSI per-utente in artifacts\
# Uso: pwsh ./build.ps1 [-Version 1.1.0] [-SkipTests]
param(
    [string] $Version = '1.1.0',
    [switch] $SkipTests
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$publish = Join-Path $PSScriptRoot 'artifacts\publish\'

if (-not $SkipTests) {
    dotnet test tests/MdViewer.Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Test falliti' }
}

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
dotnet publish src/MdViewer/MdViewer.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:Version=$Version -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Publish fallito' }

dotnet build installer/MdViewer.Installer.wixproj -c Release --no-incremental -p:Version=$Version -p:PublishDir=$publish
if ($LASTEXITCODE -ne 0) { throw 'Build MSI fallita' }

foreach ($culture in 'it-IT', 'en-US') {
    $msi = Get-ChildItem artifacts -Filter "MdViewer-$Version.msi" -Recurse |
        Where-Object { $_.Directory.Name -eq $culture }
    if (!$msi) { throw "MSI mancante per $culture" }
    Copy-Item $msi.FullName "artifacts/MdViewer-$Version-$culture.msi" -Force
}

Get-ChildItem artifacts -Filter *.msi | Select-Object FullName, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
