#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$engineDir = (Resolve-Path -LiteralPath $EngineDirectory).Path
$engine = Join-Path $engineDir 'Compago.Engine.dll'
$catalog = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot '../../../b-Samples/FlatLockWashers/verification.json') | ConvertFrom-Json
$run = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory ([guid]::NewGuid().ToString('N'))) -Force
$previousPath = $env:PATH
try {
    $env:PATH = $engineDir + [IO.Path]::PathSeparator + $previousPath
    foreach ($row in $catalog) {
        $stem = Join-Path $run.FullName ($row.type + '-' + $row.size)
        & dotnet $engine --build-washer-report $row.size $row.type "$stem.step" "$stem.json"
        if ($LASTEXITCODE -ne 0) { throw "STEP 回读失败 $($row.type) $($row.size)" }
        $r = (Get-Content -Raw -Encoding utf8 "$stem.json" | ConvertFrom-Json).readback
        for ($i = 0; $i -lt 3; $i++) {
            if ([Math]::Abs($r.extents_mm[$i] - $row.extents_mm[$i]) -gt 0.002) { throw "外包尺寸不符 $($row.type) $($row.size)" }
        }
        if ([Math]::Abs($r.volume_mm3 - $row.toolbox_volume_mm3) -gt [Math]::Max(0.0005, $row.toolbox_volume_mm3 * 0.00002)) {
            throw "体积不符 $($row.type) $($row.size)"
        }
    }
    Write-Host "PASS $($catalog.Count) 个 Toolbox 平垫圈或锁紧垫圈配置  $($run.FullName)"
}
finally { $env:PATH = $previousPath }
