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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.02) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-Pulley(
    [string]$Section,
    [double]$Diameter,
    [int]$Grooves,
    [string]$Width,
    [string]$Structure,
    [string]$Crowned,
    [string]$HubType,
    [string]$Bore,
    [bool]$Keyway
) {
    $name = "pulley-$Section-d$Diameter-g$Grooves-$Structure-$HubType-b$Bore-k$Keyway"
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $log = & dotnet $engine --build-pulley-report $Section $Diameter $Grooves $Width $Structure $Crowned $HubType $Bore ($Keyway.ToString().ToLowerInvariant()) $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    Assert-Near $rb.outer_diameter_mm $spec.outer_diameter_mm "$name outer diameter" 0.02
    Assert-Near $rb.rim_width_mm $spec.rim_width_mm "$name rim width" 0.02
    Assert-Near $rb.bore_mm $spec.bore_mm "$name bore" 0.015
    Assert-Near $rb.overall_length_mm $spec.overall_length_mm "$name overall length" 0.02
    if ($rb.solid_count -ne 1) { throw "$name expected 1 solid, got $($rb.solid_count)" }
    if ($null -ne $rb.root_diameter_mm) {
        Assert-Near $rb.root_diameter_mm $spec.root_diameter_mm "$name root diameter" 0.05
    }
    if ($HubType -ne 'a') {
        Assert-Near $rb.hub_diameter_mm $spec.hub_diameter_mm "$name hub diameter" 0.02
    }
    if ($spec.bore_chamfer_mm -ge 0.4) {
        Assert-Near $rb.bore_chamfer_mm $spec.bore_chamfer_mm "$name bore chamfer" 0.03
    }
    if ($Keyway) {
        Assert-Near $rb.keyway.width_mm $spec.keyway.width_mm "$name keyway width" 0.015
        Assert-Near $rb.keyway.hub_depth_mm $spec.keyway.hub_depth_mm "$name keyway depth" 0.015
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce STEP" }
    Write-Output "PASS $name ($($spec.structure))"
}

# 1. 普通 V 带轮 (GB/T 13575.1: Y/Z/A/B/C/D/E)
Assert-Pulley 'Y'   32   1 '-' 'solid'  'auto' 'a' '-'  $false
Assert-Pulley 'Z'   63   2 '-' 'solid'  'auto' 'b' '14' $true
Assert-Pulley 'A'   100  2 '-' 'web'    'auto' 'c' '20' $true
Assert-Pulley 'B'   224  3 '-' 'holed'  'auto' 'c' '35' $true
Assert-Pulley 'C'   355  4 '-' 'spoked' 'auto' 'c' '50' $true
Assert-Pulley 'D'   400  2 '-' 'auto'   'auto' 'c' '60' $true
Assert-Pulley 'E'   500  2 '-' 'auto'   'auto' 'b' '75' $true

# 2. 窄 V 带轮 (GB/T 13575.1: SPZ/SPA/SPB/SPC)
Assert-Pulley 'SPZ' 71   1 '-' 'auto'   'auto' 'b' '16' $true
Assert-Pulley 'SPA' 125  2 '-' 'auto'   'auto' 'c' '22' $true
Assert-Pulley 'SPB' 250  3 '-' 'holed'  'auto' 'c' '35' $true
Assert-Pulley 'SPC' 400  4 '-' 'spoked' 'auto' 'c' '55' $true

# 3. 多楔带轮 (GB/T 16588 / ISO 9982: PH/PJ/PK/PL/PM)
Assert-Pulley 'PH'  16   4 '-' 'solid'  'auto' 'a' '-'  $false
Assert-Pulley 'PJ'  32   6 '-' 'solid'  'auto' 'b' '10' $true
Assert-Pulley 'PK'  80   6 '-' 'web'    'auto' 'c' '20' $true
Assert-Pulley 'PL'  160  6 '-' 'web'    'auto' 'c' '30' $true
Assert-Pulley 'PM'  280  6 '-' 'holed'  'auto' 'c' '45' $true

# 4. 平带轮 (GB/T 11358: 轮冠凸度 & 平直圆柱)
Assert-Pulley 'FLAT' 125 1 '40' 'web'   'true'  'c' '25' $true
Assert-Pulley 'FLAT' 250 1 '80' 'holed' 'true'  'c' '40' $true
Assert-Pulley 'FLAT' 400 1 '100' 'spoked' 'false' 'b' '55' $true

# 5. 工业圆带 U 型槽带轮 (R3-R12)
Assert-Pulley 'R3'  25   1 '-' 'solid'  'auto' 'a' '-'  $false
Assert-Pulley 'R5'  63   2 '-' 'web'    'auto' 'c' '15' $true
Assert-Pulley 'R8'  125  2 '-' 'web'    'auto' 'c' '25' $true
Assert-Pulley 'R12' 200  1 '-' 'holed'  'auto' 'c' '35' $true