# Smoke test: esporta in PDF i campioni con la CLI dell'app e riporta exit code, durata ed errori console.
# Uso: pwsh tools/smoke-export.ps1 -OutDir <cartella> [-Exe <MdViewer.exe|MdViewer.dll>]
param(
    [Parameter(Mandatory)] [string] $OutDir,
    [string] $Exe = (Join-Path $PSScriptRoot '..\src\MdViewer\bin\Debug\net10.0-windows\MdViewer.dll')
)
$samples = Join-Path $PSScriptRoot '..\samples'
$cases = @(
    'completo.md',
    'altro.md',
    'Cartella con àccenti\nota.md',
    'generated\con-bom.md',
    'generated\grande.md'
)
New-Item -ItemType Directory -Force $OutDir | Out-Null
$env:MDVIEWER_LOG = Join-Path $OutDir 'console.log'

foreach ($c in $cases) {
    $in = Join-Path $samples $c
    $out = Join-Path $OutDir (([IO.Path]::GetFileNameWithoutExtension($c)) + '.pdf')
    $sw = [Diagnostics.Stopwatch]::StartNew()
    if ($Exe.EndsWith('.dll')) {
        $p = Start-Process dotnet -ArgumentList "`"$Exe`"", '--export-pdf', "`"$in`"", "`"$out`"" -Wait -PassThru -WindowStyle Hidden
    } else {
        $p = Start-Process $Exe -ArgumentList '--export-pdf', "`"$in`"", "`"$out`"" -Wait -PassThru
    }
    $size = if (Test-Path $out) { (Get-Item $out).Length } else { 0 }
    '{0,-32} exit={1} {2,5:n1}s pdf={3:n0} byte' -f $c, $p.ExitCode, $sw.Elapsed.TotalSeconds, $size
}
'--- errori console ---'
if (Test-Path $env:MDVIEWER_LOG) {
    Get-Content $env:MDVIEWER_LOG | Where-Object { $_ -match '"level":"error"|exceptionThrown|"type":"error"' } |
        ForEach-Object { if ($_.Length -gt 300) { $_.Substring(0, 300) } else { $_ } }
}
