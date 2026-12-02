#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$engineDir = (Resolve-Path -LiteralPath $EngineDirectory).Path
$engine = Join-Path $engineDir 'Compago.Engine.dll'
$catalog = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot '../../Compago.Engine/managed/SealCatalog.json') | ConvertFrom-Json
$run = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory ([guid]::NewGuid().ToString('N'))) -Force
$previousPath = $env:PATH
try {
    $env:PATH = $engineDir + [IO.Path]::PathSeparator + $previousPath
    foreach ($row in $catalog.Rows) {
        $stem = Join-Path $run.FullName ($row.Type + '-' + $row.Size)
        & dotnet $engine --build-seal-report $row.Type $row.Size "$stem.step" "$stem.json"
        if ($LASTEXITCODE -ne 0) { throw "STEP 回读失败 $($row.Type) $($row.Size)" }
    }
    Write-Host "PASS $($catalog.Rows.Count) 个密封件配置  $($run.FullName)"
}
finally { $env:PATH = $previousPath }
