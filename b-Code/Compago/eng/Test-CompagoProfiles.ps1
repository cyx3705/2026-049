#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$engine = (Resolve-Path -LiteralPath (Join-Path $EngineDirectory 'Compago.Engine.dll')).Path
$output = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
$savedPathForCatalog = $env:PATH
try {
    $env:PATH = (Split-Path -Parent $engine) + [IO.Path]::PathSeparator + $savedPathForCatalog
    $sections = & dotnet $engine --list-specs profiles | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw "Failed to read aluminum profile specs" }
}
finally { $env:PATH = $savedPathForCatalog }
$referenceCases = @(
    @{ Id = 'gb_2040';     Width = 40; Height = 20; Slots = 6; Throat = 4.3; Bore = 3.2; Corner = 4;   Lobed = $false }
    @{ Id = 'eu_2040';     Width = 40; Height = 20; Slots = 6; Throat = 6.2; Bore = 5;   Corner = 0;   Lobed = $false }
    @{ Id = 'eu_1515';     Width = 15; Height = 15; Slots = 4; Throat = 6.2; Bore = 3.3; Corner = 0;   Lobed = $false }
    @{ Id = 'gb_2020';     Width = 20; Height = 20; Slots = 4; Throat = 4.3; Bore = 3.3; Corner = 4;   Lobed = $false }
    @{ Id = 'eu_2020';     Width = 20; Height = 20; Slots = 4; Throat = 6.2; Bore = 5;   Corner = 0;   Lobed = $false }
    @{ Id = 'gb_3030';     Width = 30; Height = 30; Slots = 4; Throat = 6.3; Bore = 5;   Corner = 6;   Lobed = $false }
    @{ Id = 'eu_3030';     Width = 30; Height = 30; Slots = 4; Throat = 8.2; Bore = 6.8; Corner = 4.2; Lobed = $true }
    @{ Id = 'gb_3060';     Width = 60; Height = 30; Slots = 6; Throat = 6.3; Bore = 5;   Corner = 6;   Lobed = $false }
    @{ Id = 'eu_3060';     Width = 60; Height = 30; Slots = 6; Throat = 8.2; Bore = 6.8; Corner = 4.2; Lobed = $true }
    @{ Id = 'gb_4040';     Width = 40; Height = 40; Slots = 4; Throat = 8.5; Bore = 8.8; Corner = 9;   Lobed = $false }
    @{ Id = 'eu_j4040ge';  Width = 40; Height = 40; Slots = 4; Throat = 8.2; Bore = 6.8; Corner = 0;   Lobed = $false }
    @{ Id = 'gb_4080';     Width = 80; Height = 40; Slots = 6; Throat = 8.3; Bore = 6.8; Corner = 0;   Lobed = $false }
    @{ Id = 'eu_4080';     Width = 80; Height = 40; Slots = 6; Throat = 8.2; Bore = 6.8; Corner = 0;   Lobed = $true }
    @{ Id = 'gb_6060';     Width = 60; Height = 60; Slots = 8; Throat = 6.3; Bore = 5;   Corner = 6;   Lobed = $false }
    @{ Id = 'eu_6060';     Width = 60; Height = 60; Slots = 8; Throat = 8.2; Bore = 6.8; Corner = 4.2; Lobed = $true }
)
$references = @{}
foreach ($case in $referenceCases) {
    if ($case.Id -notin $sections.id) { throw "Missing reference section $($case.Id)" }
    $references[$case.Id] = $case
}

function Invoke-Engine([string[]]$Arguments) {
    $log = & dotnet $engine @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
}

function Assert-Near([double]$Actual, [double]$Expected, [string]$Name, [double]$Tolerance = 0.002) {
    if ([Math]::Abs($Actual - $Expected) -gt $Tolerance) { throw "$Name expected $Expected, read $Actual" }
}

function Check-Render([string]$Stem, [double]$Width, [double]$Height, [double]$Length) {
    Invoke-Engine @('--render-step', "$Stem.step", $Stem, 'true')
    $report = Get-Content -LiteralPath (Join-Path $Stem 'measurements.json') -Raw | ConvertFrom-Json
    Assert-Near ($report.bounds_mm.max.x - $report.bounds_mm.min.x) $Width "$Stem rendered X" 0.04
    Assert-Near ($report.bounds_mm.max.y - $report.bounds_mm.min.y) $Height "$Stem rendered Y" 0.04
    Assert-Near ($report.bounds_mm.max.z - $report.bounds_mm.min.z) $Length "$Stem rendered Z"
    foreach ($file in 'front.png', 'top.png', 'right.png', 'isometric.png', 'views.png') {
        if (!(Test-Path -LiteralPath (Join-Path $Stem $file) -PathType Leaf)) { throw "$Stem missing $file" }
    }
}

function Check-Section($Case, [string]$Length, [bool]$Render) {
    $name = "$($Case.id)-$Length"
    $stem = Join-Path $output $name
    Invoke-Engine @('--build-aluminum-profile-report', $Case.id, $Length, "$stem.step", "$stem.json")
    $report = Get-Content -LiteralPath "$stem.json" -Raw | ConvertFrom-Json
    $reading = $report.readback
    $inspection = $Case.inspection
    $holes = @($inspection.voids | Where-Object kind -eq 'axial')
    $corners = @($inspection.voids | Where-Object kind -eq 'corner')
    $pockets = @($inspection.voids | Where-Object kind -eq 'pocket')
    if ($report.model -ne $Case.model -or $reading.solid_count -ne 1 -or
        $reading.slot_count -ne $inspection.slots.Count -or $reading.slot_throat_widths_mm.Count -ne $inspection.slots.Count -or
        $reading.axial_bores.Count -ne $holes.Count -or $reading.corner_bores_mm.Count -ne $corners.Count -or
        $reading.pocket_count -ne $pockets.Count) {
        throw "$name has invalid model, solid, slot or hole counts"
    }
    Assert-Near $reading.width_mm $inspection.width "$name width" 0.04
    Assert-Near $reading.height_mm $inspection.height "$name height" 0.04
    Assert-Near $reading.length_mm ([double]$Length) "$name length"
    Assert-Near $reading.area_mm2 $inspection.area "$name area" ([Math]::Max(0.08, $inspection.area * 0.0005))
    for ($i = 0; $i -lt $holes.Count; $i++) {
        $bore = $reading.axial_bores[$i]
        Assert-Near $bore.x_mm $holes[$i].x "$name bore X"
        Assert-Near $bore.y_mm $holes[$i].y "$name bore Y"
        Assert-Near $bore.diameter_mm $holes[$i].width "$name bore width" 0.06
        if ($bore.lobed -ne $holes[$i].lobed) { throw "$name invalid bore shape" }
    }
    for ($i = 0; $i -lt $inspection.slots.Count; $i++) {
        Assert-Near $reading.slot_throat_widths_mm[$i] $inspection.slots[$i].width "$name throat" 0.06
    }
    if ($references.ContainsKey($Case.id)) { Check-Reference $references[$Case.id] $reading $name }
    if ($Render) { Check-Render $stem $inspection.width $inspection.height ([double]$Length) }
    Write-Host "PASS $name"
    return [double]$reading.area_mm2
}

function Check-Reference($Case, $Profile, [string]$Name) {
    Assert-Near $profile.width_mm $Case.Width "$name width"
    Assert-Near $profile.height_mm $Case.Height "$name height"
    if ($profile.slot_throat_widths_mm.Count -ne $Case.Slots) { throw "$name missing slots" }
    foreach ($width in $profile.slot_throat_widths_mm) { Assert-Near $width $Case.Throat "$name throat" }
    $positions = @(switch -Wildcard ($Case.Id) {
        '*_2040' { '-10,0'; '10,0' }
        '*_3060' { '-15,0'; '15,0' }
        '*_4080' { '-20,0'; '20,0' }
        '*_6060' { '15,15'; '-15,15'; '-15,-15'; '15,-15' }
        default { '0,0' }
    })
    if ($profile.axial_bores.Count -ne $positions.Count) { throw "$name missing axial bores" }
    for ($i = 0; $i -lt $positions.Count; $i++) {
        $bore = $profile.axial_bores[$i]
        $x, $y = $positions[$i].Split(',')
        Assert-Near $bore.diameter_mm $Case.Bore "$name axial bore"
        Assert-Near $bore.x_mm $x "$name axial bore X"
        Assert-Near $bore.y_mm $y "$name axial bore Y"
        if ($bore.lobed -ne $Case.Lobed) { throw "$name has unexpected bore shape" }
    }
    $cornerCount = if ($Case.Corner -gt 0) { 4 } else { 0 }
    if ($profile.corner_bores_mm.Count -ne $cornerCount) { throw "$name has unexpected corner bores" }
    foreach ($diameter in $profile.corner_bores_mm) { Assert-Near $diameter $Case.Corner "$name corner bore" }
}

$savedPath = $env:PATH
try {
    $env:PATH = (Split-Path -Parent $engine) + [IO.Path]::PathSeparator + $savedPath
    foreach ($case in $sections) {
        $area = Check-Section $case '80' $true
        $newArea = Check-Section $case '81.5' $false
        Assert-Near $newArea $area "$($case.id) cross section after changing length"
    }
}
finally {
    $env:PATH = $savedPath
}
