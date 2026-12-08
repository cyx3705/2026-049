#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$engineDir = (Resolve-Path -LiteralPath $EngineDirectory).Path
$engine = Join-Path $engineDir 'Compago.Engine.dll'
$catalog = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot '../../../b-Samples/RingFamilies/verification.json') | ConvertFrom-Json
$run = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory ([guid]::NewGuid().ToString('N'))) -Force
$previousPath = $env:PATH
try {
    $env:PATH = $engineDir + [IO.Path]::PathSeparator + $previousPath
    $count = 0
    foreach ($row in $catalog) {
        $stem = Join-Path $run.FullName ($row.type + '-' + $row.size)
        & dotnet $engine --build-ring-report $row.type $row.size "$stem.step" "$stem.json"
        if ($LASTEXITCODE -ne 0) { throw "STEP 回读失败 $($row.type) $($row.size)" }
        $r = Get-Content -Raw -Encoding utf8 "$stem.json" | ConvertFrom-Json
        if ([Math]::Abs($r.width_mm - $row.extents_mm[0]) -gt [Math]::Max(0.002, 1e-6 * $row.extents_mm[0]) -or
            [Math]::Abs($r.depth_mm - $row.extents_mm[1]) -gt [Math]::Max(0.002, 1e-6 * $row.extents_mm[1]) -or
            [Math]::Abs($r.height_mm - $row.extents_mm[2]) -gt [Math]::Max(0.002, 1e-6 * $row.extents_mm[2]) -or
            [Math]::Abs($r.volume_mm3 - $row.volume_mm3) -gt [Math]::Max(0.002, 0.0008 * $row.volume_mm3)) {
            throw "Toolbox 参考尺寸或体积不符 $($row.type) $($row.size)"
        }
        $count++
    }
    Write-Host "PASS $count 个挡圈配置  $($run.FullName)"
}
finally { $env:PATH = $previousPath }
