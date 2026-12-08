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

function Assert-Coupling(
    [string]$Model,
    [string]$Bore1,
    [string]$Bore2,
    [string]$BoreType,
    [bool]$Keyway
) {
    $name = "cp-$Model-b1_$Bore1-b2_$Bore2-$BoreType-k$Keyway"
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $log = & dotnet $engine --build-coupling-report $Model $Bore1 $Bore2 $BoreType ($Keyway.ToString().ToLowerInvariant()) $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    Assert-Near $rb.drive_outer_diameter_mm $spec.outer_diameter_mm "$name drive OD"
    Assert-Near $rb.driven_outer_diameter_mm $spec.outer_diameter_mm "$name driven OD"
    Assert-Near $rb.overall_length_mm $spec.overall_length_mm "$name overall length"
    Assert-Near $rb.drive_bore_mm $spec.drive_bore.diameter_mm "$name drive bore" 0.015
    Assert-Near $rb.driven_bore_mm $spec.driven_bore.diameter_mm "$name driven bore" 0.015
    if ($Keyway) {
        Assert-Near $rb.drive_keyway.width_mm $spec.drive_bore.keyway.width_mm "$name drive keyway width" 0.015
        Assert-Near $rb.drive_keyway.hub_depth_mm $spec.drive_bore.keyway.hub_depth_mm "$name drive keyway depth" 0.015
        Assert-Near $rb.driven_keyway.width_mm $spec.driven_bore.keyway.width_mm "$name driven keyway width" 0.015
        Assert-Near $rb.driven_keyway.hub_depth_mm $spec.driven_bore.keyway.hub_depth_mm "$name driven keyway depth" 0.015
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce STEP" }
    Write-Output "PASS $name ($($spec.family), D=$($spec.outer_diameter_mm), L=$($spec.overall_length_mm), defs=$($rb.part_definition_count), occ=$($rb.solid_occurrence_count))"
}

# 1. GB/T 5272-2017 梅花形弹性联轴器 (LM50-LM200)
Assert-Coupling 'LM50'  '12'  '16'  'Y' $true
Assert-Coupling 'LM70'  '18'  '22'  'J' $true
Assert-Coupling 'LM85'  '20'  '25'  'Y' $true
Assert-Coupling 'LM105' '-'   '-'   'Y' $false
Assert-Coupling 'LM125' '28'  '35'  'Y' $true
Assert-Coupling 'LM145' '32'  '40'  'J' $true
Assert-Coupling 'LM170' '45'  '55'  'Y' $true
Assert-Coupling 'LM200' '60'  '75'  'Y' $true

# 2. GB/T 5843-2003 凸缘联轴器 (GY1-GY8 / GYS1-GYS8)
Assert-Coupling 'GY1'   '12'  '16'  'Y' $true
Assert-Coupling 'GY2'   '18'  '20'  'J' $true
Assert-Coupling 'GY3'   '22'  '25'  'Y' $true
Assert-Coupling 'GY4'   '28'  '32'  'Y' $false
Assert-Coupling 'GY5'   '32'  '38'  'Y' $true
Assert-Coupling 'GY6'   '40'  '45'  'J' $true
Assert-Coupling 'GY7'   '50'  '55'  'Y' $true
Assert-Coupling 'GY8'   '65'  '75'  'Y' $true

Assert-Coupling 'GYS1'  '14'  '18'  'Y' $true
Assert-Coupling 'GYS2'  '18'  '22'  'Y' $true
Assert-Coupling 'GYS3'  '20'  '25'  'J' $true
Assert-Coupling 'GYS4'  '28'  '30'  'Y' $true
Assert-Coupling 'GYS5'  '35'  '40'  'Y' $false
Assert-Coupling 'GYS6'  '42'  '48'  'Y' $true
Assert-Coupling 'GYS7'  '50'  '60'  'J' $true
Assert-Coupling 'GYS8'  '65'  '75'  'Y' $true

# 3. GB/T 4323-2017 弹性套柱销联轴器 (LT1-LT8)
Assert-Coupling 'LT1'   '10'  '12'  'J' $true
Assert-Coupling 'LT2'   '14'  '16'  'Y' $true
Assert-Coupling 'LT3'   '18'  '20'  'Y' $true
Assert-Coupling 'LT4'   '22'  '25'  'J' $true
Assert-Coupling 'LT5'   '28'  '32'  'Y' $true
Assert-Coupling 'LT6'   '35'  '40'  'Y' $false
Assert-Coupling 'LT7'   '42'  '45'  'J' $true
Assert-Coupling 'LT8'   '50'  '55'  'Y' $true

# 4. GB/T 5014-2003 弹性柱销联轴器 (LX1-LX6)
Assert-Coupling 'LX1'   '16'  '20'  'Y' $true
Assert-Coupling 'LX2'   '24'  '30'  'J' $true
Assert-Coupling 'LX3'   '35'  '42'  'Y' $true
Assert-Coupling 'LX4'   '45'  '55'  'Y' $false
Assert-Coupling 'LX5'   '55'  '65'  'Y' $true
Assert-Coupling 'LX6'   '65'  '75'  'Y' $true

# 5. JB/T 9147-1999 膜片联轴器 (JMI1-JMI6)
Assert-Coupling 'JMI1'  '16'  '20'  'Y' $true
Assert-Coupling 'JMI2'  '19'  '22'  'J' $true
Assert-Coupling 'JMI3'  '24'  '28'  'Y' $true
Assert-Coupling 'JMI4'  '28'  '32'  'Y' $false
Assert-Coupling 'JMI5'  '32'  '38'  'J' $true
Assert-Coupling 'JMI6'  '40'  '45'  'Y' $true
