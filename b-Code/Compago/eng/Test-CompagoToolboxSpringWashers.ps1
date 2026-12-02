#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$engineDir = (Resolve-Path -LiteralPath $EngineDirectory).Path
$engine = Join-Path $engineDir 'Compago.Engine.dll'
$catalog = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot '../../../b-Samples/ToolboxSpringWashers/verification.json') | ConvertFrom-Json
$run = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory ([guid]::NewGuid().ToString('N'))) -Force
$previousPath = $env:PATH
try {
    $env:PATH = $engineDir + [IO.Path]::PathSeparator + $previousPath
    foreach ($row in $catalog) {
        $stem = Join-Path $run.FullName ($row.Type + '-' + $row.Size)
        & dotnet $engine --build-washer-report $row.Size $row.Type "$stem.step" "$stem.json"
        if ($LASTEXITCODE -ne 0) { throw "STEP 回读失败 $($row.Type) $($row.Size)" }
    }
    Write-Host "PASS $($catalog.Count) 个 Toolbox 弹性垫圈配置  $($run.FullName)"
}
finally { $env:PATH = $previousPath }
