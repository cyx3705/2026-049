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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.03) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Invoke-GearCase(
    [string]$Tag,
    [string]$Type,
    [double]$Module,
    [int]$Teeth,
    [string]$Width = '-',
    [string]$Helix = '-',
    [string]$Hand = '-',
    [string]$Mate = '-',
    [string]$Outer = '-',
    [string]$Height = '-',
    [string]$Shift = '0',
    [string]$Structure = 'auto',
    [string]$Hub = 'auto',
    [string]$Bore = '-',
    [bool]$Keyway = $false
) {
    $step = Join-Path $output "$Tag.step"
    $report = Join-Path $output "$Tag.json"
    $log = & dotnet $engine --build-gear-report $Type $Module $Teeth $Width $Helix $Hand $Mate $Outer $Height $Shift $Structure $Hub $Bore ($Keyway.ToString().ToLowerInvariant()) $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$Tag did not produce STEP" }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    if ($rb.solid_count -ne 1 -or $rb.volume_mm3 -le 0) { throw "$Tag invalid solid readback" }
    Write-Host "PASS $Tag ($($spec.designation), m=$($spec.module_mm), z=$($spec.teeth), V=$($rb.volume_mm3))"
    return $spec
}

# 1. GB/T 1356 / 1357 直齿圆柱齿轮：覆盖小模数、大模数、变位、四种轮体结构与 A/B/C 轮毂及键槽
$s1 = Invoke-GearCase 'spur-m1-z14-a' 'spur' 1 14 '-' '-' '-' '-' '-' '-' '0.3' 'solid' 'a' '6' $false
Assert-Near $s1.readback.tip_diameter_mm $s1.tip_diameter_mm 'spur-m1-z14 da'
$s2 = Invoke-GearCase 'spur-m2-z24-b' 'spur' 2 24 '20' '-' '-' '-' '-' '-' '0' 'solid' 'b' '16' $true
Assert-Near $s2.readback.tip_diameter_mm $s2.tip_diameter_mm 'spur-m2-z24 da'
Assert-Near $s2.readback.root_diameter_mm $s2.root_diameter_mm 'spur-m2-z24 df'
$s3 = Invoke-GearCase 'spur-m2.5-z44-web' 'spur' 2.5 44 '25' '-' '-' '-' '-' '-' '0' 'web' 'c' '20' $true
Assert-Near $s3.readback.tip_diameter_mm $s3.tip_diameter_mm 'spur-m2.5-z44 da'
$s4 = Invoke-GearCase 'spur-m4-z56-holed' 'spur' 4 56 '40' '-' '-' '-' '-' '-' '0' 'holed' 'b' '35' $true
Assert-Near $s4.readback.tip_diameter_mm $s4.tip_diameter_mm 'spur-m4-z56 da'
$s5 = Invoke-GearCase 'spur-m6-z60-spoked' 'spur' 6 60 '55' '-' '-' '-' '-' '-' '0' 'spoked' 'c' '45' $true
Assert-Near $s5.readback.tip_diameter_mm $s5.tip_diameter_mm 'spur-m6-z60 da'
$null = Invoke-GearCase 'spur-m1.75-z30-s2' 'spur' 1.75 30 '-' '-' '-' '-' '-' '-' '0' 'auto' 'auto' '-' $false

# 2. 斜齿圆柱齿轮：左旋、右旋及腹板/轮毂
$h1 = Invoke-GearCase 'helical-m2-z24-r' 'helical' 2 24 '22' '15' 'right' '-' '-' '-' '0' 'solid' 'b' '15' $true
Assert-Near $h1.readback.tip_diameter_mm $h1.tip_diameter_mm 'helical right da'
$h2 = Invoke-GearCase 'helical-m3-z36-l-web' 'helical' 3 36 '30' '20' 'left' '-' '-' '-' '0' 'web' 'c' '25' $true
Assert-Near $h2.readback.tip_diameter_mm $h2.tip_diameter_mm 'helical left da'

# 3. 人字齿轮：带中心退刀槽
$hb1 = Invoke-GearCase 'herringbone-m2.5-z28' 'herringbone' 2.5 28 '36' '25' '-' '-' '-' '-' '0' 'web' 'c' '22' $true
Assert-Near $hb1.readback.tip_diameter_mm $hb1.tip_diameter_mm 'herringbone da'

# 4. 内齿圈
$in1 = Invoke-GearCase 'internal-m2-z48' 'internal' 2 48 '18' '-' '-' '-' '120' '-' '0' 'auto' 'auto' '-' $false
Assert-Near $in1.readback.tip_diameter_mm $in1.tip_diameter_mm 'internal da'
Assert-Near $in1.readback.root_diameter_mm $in1.root_diameter_mm 'internal df'
Assert-Near $in1.readback.outer_diameter_mm 120 'internal D'

# 5. GB/T 12368 / 12369 直齿锥齿轮（1:1 与 20:40 速比）
$bv1 = Invoke-GearCase 'bevel-m2.5-z20-20' 'bevel' 2.5 20 '-' '-' '-' '20' '-' '-' '0' 'auto' 'b' '12' $true
Assert-Near $bv1.readback.outer_tip_diameter_mm $bv1.tip_diameter_mm 'bevel 1:1 dae' 0.1
$bv2 = Invoke-GearCase 'bevel-m2-z20-40' 'bevel' 2 20 '-' '-' '-' '40' '-' '-' '0' 'auto' 'b' '10' $false
Assert-Near $bv2.readback.outer_tip_diameter_mm $bv2.tip_diameter_mm 'bevel 20:40 dae' 0.1

# 6. GB/T 1356 直齿条
$rk1 = Invoke-GearCase 'rack-m2-z12' 'rack' 2 12 '20' '-' '-' '-' '-' '18' '0' 'auto' 'auto' '-' $false
Assert-Near $rk1.readback.overall_length_mm $rk1.overall_length_mm 'rack L'
Assert-Near $rk1.readback.total_height_mm 18 'rack H'
