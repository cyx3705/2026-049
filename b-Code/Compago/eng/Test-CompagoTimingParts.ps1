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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.025) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-TimingPulley(
    [string]$Section,
    [int]$Teeth,
    [string]$Width,
    [string]$Flange,
    [string]$Structure,
    [string]$HubType,
    [string]$Bore,
    [bool]$Keyway
) {
    $name = "tp-$Section-z$Teeth-w$Width-$Flange-$Structure-$HubType-b$Bore-k$Keyway"
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $log = & dotnet $engine --build-timing-pulley-report $Section $Teeth $Width $Flange $Structure $HubType $Bore ($Keyway.ToString().ToLowerInvariant()) $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    if ($rb.solid_count -ne 1) { throw "$name expected 1 solid, got $($rb.solid_count)" }
    Assert-Near $rb.outer_diameter_mm $spec.outer_diameter_mm "$name outer diameter"
    Assert-Near $rb.root_diameter_mm $spec.root_diameter_mm "$name root diameter"
    Assert-Near $rb.tooth_face_width_mm $spec.tooth_face_width_mm "$name tooth face width"
    Assert-Near $rb.rim_width_mm $spec.rim_width_mm "$name rim width"
    Assert-Near $rb.bore_mm $spec.bore_mm "$name bore" 0.015
    Assert-Near $rb.overall_length_mm $spec.overall_length_mm "$name overall length"
    if ($spec.flange -ne 'none') {
        Assert-Near $rb.flange_diameter_mm $spec.flange_diameter_mm "$name flange diameter"
    }
    if ($HubType -ne 'a') {
        Assert-Near $rb.hub_diameter_mm $spec.hub_diameter_mm "$name hub diameter"
    }
    if ($spec.bore_chamfer_mm -ge 0.4) {
        Assert-Near $rb.bore_chamfer_mm $spec.bore_chamfer_mm "$name bore chamfer" 0.035
    }
    if ($Keyway) {
        Assert-Near $rb.keyway.width_mm $spec.keyway.width_mm "$name keyway width" 0.015
        Assert-Near $rb.keyway.hub_depth_mm $spec.keyway.hub_depth_mm "$name keyway depth" 0.015
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce STEP" }
    Write-Output "PASS $name ($($spec.structure), $($spec.flange))"
}

function Assert-TimingBelt(
    [string]$Name,
    [string]$Section,
    [string]$Teeth,
    [string]$Width,
    [string]$Path,
    [string]$Closed
) {
    $step = Join-Path $output "$Name.step"
    $report = Join-Path $output "$Name.json"
    $log = & dotnet $engine --build-timing-belt-report $Section $Teeth $Width $Path $Closed $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    if ($rb.solid_count -ne 1) { throw "$Name expected 1 solid, got $($rb.solid_count)" }
    Assert-Near $rb.width_mm $spec.width_mm "$Name width"
    Assert-Near $rb.belt_height_mm $spec.belt_height_mm "$Name belt height" 0.045
    Assert-Near $rb.backing_thickness_mm $spec.backing_thickness_mm "$Name backing thickness" 0.045
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$Name did not produce STEP" }
    Write-Output "PASS $Name ($($spec.teeth)T, closed=$($spec.closed))"
}

# 1. 英制梯形齿同步轮 (GB/T 11361-2018: MXL/XXL/XL/L/H/XH/XXH)
Assert-TimingPulley 'MXL' 24  '-' 'double' 'solid'  'b' '-'  $false
Assert-TimingPulley 'XXL' 20  '-' 'double' 'solid'  'b' '6'  $true
Assert-TimingPulley 'XL'  21  '-' 'double' 'solid'  'b' '10' $true
Assert-TimingPulley 'L'   28  '19.1' 'single' 'web' 'c' '20' $true
Assert-TimingPulley 'H'   30  '25.4' 'double' 'web' 'c' '30' $true
Assert-TimingPulley 'XH'  24  '-' 'auto'   'holed'  'c' '45' $true
Assert-TimingPulley 'XXH' 28  '-' 'none'   'spoked' 'c' '60' $true

# 2. 圆弧齿 HTD 同步轮 (GB/T 24619-2021: 3M/5M/8M/14M/20M)
Assert-TimingPulley '3M'  24  '9'  'double' 'solid'  'b' '8'  $true
Assert-TimingPulley '5M'  25  '15' 'double' 'solid'  'b' '14' $true
Assert-TimingPulley '8M'  36  '30' 'auto'   'web'    'c' '25' $true
Assert-TimingPulley '14M' 32  '55' 'auto'   'web'    'c' '40' $true
Assert-TimingPulley '20M' 36  '115' 'none'  'holed'  'c' '75' $true

# 3. 公制梯形齿同步轮 (GB/T 13487-2025 / ISO 17396: T2.5/T5/T10/T20/AT5/AT10/AT20)
Assert-TimingPulley 'T2.5' 24 '-' 'double' 'solid'  'a' '-'  $false
Assert-TimingPulley 'T5'   24 '16' 'double' 'solid' 'b' '10' $true
Assert-TimingPulley 'T10'  28 '25' 'double' 'web'   'c' '22' $true
Assert-TimingPulley 'T20'  24 '50' 'auto'   'web'   'c' '40' $true
Assert-TimingPulley 'AT5'  25 '16' 'double' 'solid' 'b' '12' $true
Assert-TimingPulley 'AT10' 26 '25' 'single' 'web'   'c' '25' $true
Assert-TimingPulley 'AT20' 22 '50' 'auto'   'web'   'c' '35' $true

# 4. 同步带：默认闭环环形、直线开口、及二维路径排布（覆盖全部三大系列）
Assert-TimingBelt 'belt-MXL-loop' 'MXL' '48' '-' '-' 'auto'
Assert-TimingBelt 'belt-XXL-loop' 'XXL' '40' '-' '-' 'auto'
Assert-TimingBelt 'belt-XL-loop'  'XL'  '40' '9.5' '-' 'auto'
Assert-TimingBelt 'belt-L-loop'   'L'   '36' '-' '-' 'auto'
Assert-TimingBelt 'belt-H-loop'   'H'   '36' '-' '-' 'auto'
Assert-TimingBelt 'belt-XH-loop'  'XH'  '30' '-' '-' 'auto'
Assert-TimingBelt 'belt-XXH-loop' 'XXH' '28' '-' '-' 'auto'
Assert-TimingBelt 'belt-3M-loop'  '3M'  '45' '-' '-' 'auto'
Assert-TimingBelt 'belt-5M-loop'  '5M'  '40' '15' '-' 'auto'
Assert-TimingBelt 'belt-8M-loop'  '8M'  '40' '30' '-' 'auto'
Assert-TimingBelt 'belt-14M-loop' '14M' '40' '55' '-' 'auto'
Assert-TimingBelt 'belt-20M-loop' '20M' '40' '-' '-' 'auto'
Assert-TimingBelt 'belt-T2_5-loop' 'T2.5' '40' '-' '-' 'auto'
Assert-TimingBelt 'belt-T5-straight' 'T5' '16' '10' '-' 'false'
Assert-TimingBelt 'belt-T10-loop' 'T10' '36' '-' '-' 'auto'
Assert-TimingBelt 'belt-T20-loop' 'T20' '30' '-' '-' 'auto'
Assert-TimingBelt 'belt-AT5-loop' 'AT5' '40' '-' '-' 'auto'
Assert-TimingBelt 'belt-AT10-loop' 'AT10' '36' '-' '-' 'auto'
Assert-TimingBelt 'belt-AT20-loop' 'AT20' '30' '-' '-' 'auto'

# 二维路径排布验证
Assert-TimingBelt 'belt-5M-svg-closed' '5M' '-' '15' 'M 0,-30 L 150,-30 A 30,30 0 0 1 150,30 L 0,30 A 30,30 0 0 1 0,-30 Z' 'auto'
Assert-TimingBelt 'belt-T5-poly-open'  'T5' '-' '10' '0,0; 120,0; 200,80' 'auto'
Assert-TimingBelt 'belt-XL-rect-closed' 'XL' '-' '9.5' '0,0; 120,0; 120,60; 0,60' 'true'
Assert-TimingBelt 'belt-8M-json-open'  '8M' '-' '20' '[[0,0],[120,0],[180,60]]' 'auto'
