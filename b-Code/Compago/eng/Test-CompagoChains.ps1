[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$engine = (Resolve-Path -LiteralPath (Join-Path $EngineDirectory 'Compago.Engine.dll')).Path
$output = (New-Item -ItemType Directory -Path $OutputDirectory -Force).FullName

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.015) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-Chain([string]$Name, [string]$Chain, [int]$Strands, [string]$Links, [string]$Path, [string]$Closed) {
    $step = Join-Path $output "$Name.step"
    $report = Join-Path $output "$Name.json"
    $log = & dotnet $engine --build-chain-report $Chain $Strands $Links $Path $Closed $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    Assert-Near $rb.roller_diameter_mm $spec.roller_diameter_mm "$Name roller diameter"
    Assert-Near $rb.pin_diameter_mm $spec.pin_diameter_mm "$Name pin diameter"
    Assert-Near $rb.pin_length_mm $spec.pin_length_mm "$Name pin length"
    Assert-Near $rb.inner_plate_height_mm $spec.inner_plate_height_mm "$Name inner plate height"
    Assert-Near $rb.outer_plate_height_mm $spec.outer_plate_height_mm "$Name outer plate height"
    Assert-Near $rb.max_pitch_error_mm 0 "$Name pitch error" 0.005
    if ($rb.part_definition_count -ne 5) { throw "$Name expected 5 part definitions, got $($rb.part_definition_count)" }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$Name did not produce STEP" }
    Write-Output "PASS $Name ($($spec.links)L, x$Strands, closed=$($spec.closed))"
}

$chains = @('04B', '05B', '06B', '08B', '10B', '12B', '16B', '20B', '24B', '08A', '10A', '12A', '16A', '20A', '24A')
foreach ($c in $chains) {
    Assert-Chain "chain-$c-straight" $c 1 '6' '-' 'auto'
}

Assert-Chain 'chain-08B-duplex-open-poly' '08B' 2 '-' '0,0; 120,0; 200,80; 300,80' 'auto'
Assert-Chain 'chain-10A-triplex-straight' '10A' 3 '8' '-' 'false'
Assert-Chain 'chain-08B-svg-closed-sprocket-loop' '08B' 1 '-' 'M 0,-40.43 L 150,-40.43 A 40.43,40.43 0 0 1 150,40.43 L 0,40.43 A 40.43,40.43 0 0 1 0,-40.43 Z' 'auto'
Assert-Chain 'chain-08B-rect-closed-26L' '08B' 1 '26' '0,0; 120,0; 120,45; 0,45' 'true'
Assert-Chain 'chain-12B-json-open' '12B' 1 '-' '[[0,0],[100,0],[160,60]]' 'auto'
