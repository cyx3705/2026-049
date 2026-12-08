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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label) {
    if ([Math]::Abs($Measured - $Expected) -gt 0.01) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-Belt {
    param(
        [string]$Name, [string]$Section, [int]$Grooves, [int]$Solids,
        [string]$Diameter = '-', [string]$Length = '-', [string]$Width = '-', [string]$Thickness = '-',
        [string]$Path = '-', [string]$Closed = 'auto', [string]$Layout = 'loop',
        [double]$ExpectedLength = 0, [switch]$CheckFit
    )
    $step = Join-Path $output "$Name.step"
    $report = Join-Path $output "$Name.json"
    $log = & dotnet $engine --build-belt-report $Section $Length $Grooves $Width $Thickness $Diameter $Path $Closed $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw "$Name failed: $($log -join [Environment]::NewLine)" }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $readback = $spec.readback
    if ($spec.section -ne $Section -or $spec.grooves -ne $Grooves -or $spec.layout -ne $Layout) {
        throw "$Name report returned an unexpected section, groove count or layout"
    }
    if ($readback.solid_count -ne $Solids -or $readback.volume_mm3 -le 0) {
        throw "$Name expected $Solids valid solids with positive volume"
    }

    $lengthMm = if ($ExpectedLength -gt 0) { $ExpectedLength }
        elseif ($Length -ne '-') { [double]$Length }
        else { [Math]::PI * [double]$Diameter }
    Assert-Near $readback.length_mm $lengthMm "$Name length"
    Assert-Near $readback.width_mm $spec.width_mm "$Name belt width"
    Assert-Near $readback.set_width_mm $spec.set_width_mm "$Name set width"
    Assert-Near $readback.thickness_mm $spec.thickness_mm "$Name thickness"
    if ($Width -ne '-') { Assert-Near $readback.width_mm ([double]$Width) "$Name requested width" }
    if ($Thickness -ne '-') { Assert-Near $readback.thickness_mm ([double]$Thickness) "$Name requested thickness" }
    if ($Section -match '^R(\d+)$') {
        Assert-Near $readback.width_mm ([double]$Matches[1]) "$Name round cross section"
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$Name did not produce STEP" }
    if ($CheckFit) {
        $log = & dotnet $engine --verify-belt-pulley-fit $Section $Diameter $Grooves $step 2>&1
        if ($LASTEXITCODE -ne 0) { throw "$Name fit failed: $($log -join [Environment]::NewLine)" }
    }
    Write-Output "PASS $Name ($Layout, $Solids solid(s))"
}

# At these diameters, the default belt length wraps the matching pulley.
$sections = [ordered]@{
    Y = 32; Z = 63; A = 100; B = 224; C = 355; D = 400; E = 500
    SPZ = 71; SPA = 125; SPB = 250; SPC = 400
    PH = 16; PJ = 32; PK = 80; PL = 160; PM = 280
    FLAT = 125
    R3 = 25; R4 = 32; R5 = 63; R6 = 80; R8 = 125; R10 = 160; R12 = 200
}
foreach ($entry in $sections.GetEnumerator()) {
    $section = $entry.Key
    $ribbed = $section -in 'PH', 'PJ', 'PK', 'PL', 'PM'
    $grooves = if ($ribbed) { 4 } elseif ($section -eq 'FLAT') { 1 } else { 2 }
    $solids = if ($ribbed) { 1 } else { $grooves }
    Assert-Belt "belt-$section" $section $grooves $solids -Diameter $entry.Value -CheckFit
}

Assert-Belt 'belt-SPA-max-grooves' SPA 12 12 -Length 800
Assert-Belt 'belt-R6-max-grooves' R6 8 8 -Length 400
Assert-Belt 'belt-PK-max-ribs' PK 24 1 -Length 600
Assert-Belt 'belt-flat-linear' FLAT 1 1 -Length 200 -Width 28 -Thickness 3 -Closed false -Layout straight
Assert-Belt 'belt-spa-svg' SPA 2 2 -Diameter 125 -Layout closed-path -ExpectedLength (300 + 125 * [Math]::PI) -Path 'M 0,-62.5 L 150,-62.5 A 62.5,62.5 0 0 1 150,62.5 L 0,62.5 A 62.5,62.5 0 0 1 0,-62.5 Z'
Assert-Belt 'belt-r6-svg-cw' R6 1 1 -Layout closed-path -ExpectedLength (300 + 60 * [Math]::PI) -Path 'M 0,30 L 150,30 A 30,30 0 0 0 150,-30 L 0,-30 A 30,30 0 0 0 0,30 Z'
Assert-Belt 'belt-pj-json' PJ 6 1 -Path '[[0,0],[120,0],[180,60]]' -Layout open-path -ExpectedLength (120 + 60 * [Math]::Sqrt(2))
Assert-Belt 'belt-flat-miter' FLAT 1 1 -Path '0,0; 100,0; 100,80; 0,80' -Closed true -Layout closed-path -ExpectedLength 360
Assert-Belt 'belt-r4-open-arc' R4 1 1 -Path 'M 50,0 A 50,50 0 1 1 0,-50' -Layout open-path -ExpectedLength (75 * [Math]::PI)
Assert-Belt 'belt-flat-bezier-straight' FLAT 1 1 -Path 'M 0,0 Q 50,0 100,0 C 120,0 170,0 200,0' -Layout open-path -Length 200
Assert-Belt 'belt-flat-bezier-curve' FLAT 1 1 -Path 'M 0,0 Q 20,0 40,20' -Layout open-path -ExpectedLength (20 * ([Math]::Sqrt(2) + [Math]::Asinh(1)))
