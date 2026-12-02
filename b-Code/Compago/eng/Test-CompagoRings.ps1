#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$engineDir = (Resolve-Path -LiteralPath $EngineDirectory).Path
$engine = Join-Path $engineDir 'Compago.Engine.dll'
$catalog = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot '../../Compago.Engine/managed/RingCatalog.json') | ConvertFrom-Json
$run = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory ([guid]::NewGuid().ToString('N'))) -Force
$previousPath = $env:PATH
try {
    $env:PATH = $engineDir + [IO.Path]::PathSeparator + $previousPath
    $count = 0
    foreach ($family in $catalog) {
        foreach ($row in $family.Sizes) {
            $stem = Join-Path $run.FullName ($family.Type + '-' + $row.Size)
            & dotnet $engine --build-ring-report $family.Type $row.Size "$stem.step" "$stem.json"
            if ($LASTEXITCODE -ne 0) { throw "STEP 回读失败 $($family.Type) $($row.Size)" }
            $count++
        }
    }
    Write-Host "PASS $count 个挡圈配置  $($run.FullName)"
}
finally { $env:PATH = $previousPath }
