# Genera i campioni non versionati: samples\generated\ (file con BOM, file > 2 MB) e samples\img\icona.png
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Join-Path $PSScriptRoot '..\samples'

# Immagine per il test dei percorsi relativi
New-Item -ItemType Directory -Force (Join-Path $root 'img') | Out-Null
$ico = New-Object System.Drawing.Icon (Join-Path $PSScriptRoot '..\src\MdViewer\Assets\app.ico'), 128, 128
$ico.ToBitmap().Save((Join-Path $root 'img\icona.png'), [System.Drawing.Imaging.ImageFormat]::Png)

$gen = Join-Path $root 'generated'
New-Item -ItemType Directory -Force $gen | Out-Null

# UTF-8 con BOM
$bom = New-Object System.Text.UTF8Encoding $true
[System.IO.File]::WriteAllText((Join-Path $gen 'con-bom.md'), "# File con BOM`n`nAccenti: àèìòù — il titolo non deve avere caratteri strani.`n", $bom)

# File grande (> 2 MB)
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# File grande')
for ($i = 1; $i -le 2500; $i++) {
    [void]$sb.AppendLine("## Sezione $i")
    [void]$sb.AppendLine(('Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore. ' * 8))
    if ($i % 500 -eq 0) {
        [void]$sb.AppendLine('```mermaid')
        [void]$sb.AppendLine("graph LR; A$i-->B$i")
        [void]$sb.AppendLine('```')
    }
}
[System.IO.File]::WriteAllText((Join-Path $gen 'grande.md'), $sb.ToString(), (New-Object System.Text.UTF8Encoding $false))
Get-ChildItem $gen | Select-Object Name, Length
