#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('Samples','Bounds','Splines')][string]$Cases = 'Samples'
)

$ErrorActionPreference = 'Stop'
$engineDir = (Resolve-Path -LiteralPath $EngineDirectory).Path
$engine = Join-Path $engineDir 'Compago.Engine.dll'
$catalog = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot '../../Compago.Engine/managed/KeyPinCatalog.json') |
    ConvertFrom-Json -AsHashtable
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$run = [IO.Directory]::CreateDirectory((Join-Path $output ([guid]::NewGuid().ToString('N')))).FullName
$previousPath = $env:PATH
$env:PATH = $engineDir + [IO.Path]::PathSeparator + $previousPath
$count = 0
try {
    foreach ($family in $catalog) {
        foreach ($type in $family.types) {
            if ($Cases -eq 'Splines' -and $type -ne 'spline') { continue }
            $sizes = @($family.rows.Keys)
            if ($Cases -eq 'Samples') {
                $preferred = switch ($type) {
                    'spline' { '6x23x26x6' }
                    'woodruff' { '4x7.5x19' }
                    'tangential' { '80' }
                    'split' { '4' }
                    default { if ($family.kind -eq 'key') { '8x7' } else { '6' } }
                }
                $sizes = if ($sizes -contains $preferred) { @($preferred) } else { @($sizes[[int][Math]::Floor($sizes.Count / 2)]) }
            }
            foreach ($size in $sizes) {
                $lengths = @($family.rows[$size].l)
                if ($lengths.Count -eq 0) { $lengths = @('-') }
                elseif ($Cases -eq 'Bounds') { $lengths = @($lengths[0], $lengths[-1]) | Select-Object -Unique }
                elseif ($Cases -eq 'Samples') {
                    $length = if ($family.kind -eq 'key' -and $lengths -contains '40') { '40' }
                        elseif ($lengths -contains '30') { '30' }
                        else { $lengths[[int][Math]::Floor($lengths.Count / 2)] }
                    $lengths = @($length)
                }
                foreach ($length in $lengths) {
                    $stem = @($family.kind,$type,$size,$length).Where({ $_ -ne '-' }) -join '-'
                    $step = Join-Path $run "$stem.step"
                    $report = Join-Path $run "$stem.json"
                    & dotnet $engine --build-key-pin-report $family.kind $type $size $length $step $report | Out-Null
                    if ($LASTEXITCODE -ne 0) { throw "STEP 回读失败 $stem" }
                    $count++
                    if ($Cases -ne 'Samples') { Remove-Item -LiteralPath $step }
                }
            }
        }
    }
    Write-Output "PASS $Cases  $count  $run"
}
finally {
    $env:PATH = $previousPath
}
