#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$engine = (Resolve-Path -LiteralPath (Join-Path $EngineDirectory 'Compago.Engine.dll')).Path
$output = (New-Item -ItemType Directory -Path $OutputDirectory).FullName

function Invoke-Engine([string[]]$Arguments) {
    $log = & dotnet $engine @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
}

function Assert-Near([double]$Actual, [double]$Expected, [string]$Name) {
    if ([Math]::Abs($Actual - $Expected) -gt 0.002) { throw "$Name expected $Expected, read $Actual" }
}

# Name, length, width, height, mode, fixed pitch, ratio, head, expected column-center pitches.
$cases = @(
    @('fixed_bay', 2100, 850, 900, 'fixed_bay', '-', '-', 'countersunk', @(800,800,460)),
    @('cap-fixed_bay', 2100, 850, 900, 'fixed_bay', '-', '-', 'cap', @(800,800,460)),
    @('proportional', 2100, 850, 900, 'proportional', '-', '-', 'countersunk', @(1030,1030)),
    @('cap-proportional', 2100, 850, 900, 'proportional', '-', '-', 'cap', @(1030,1030)),
    @('short-tail', 1700, 850, 900, 'fixed_bay', 800, '-', 'countersunk', @(800,430,430)),
    @('exact-multiple', 1640, 850, 900, 'fixed_bay', 800, '-', 'countersunk', @(800,800)),
    @('four-feet', 1000, 850, 900, 'proportional', '-', 1.5, 'cap', @(960)),
    @('ten-feet', 2440, 850, 1000, 'fixed_bay', 600, '-', 'countersunk', @(600,600,600,600))
)

foreach ($case in $cases) {
    $name,$length,$width,$height,$mode,$pitch,$ratio,$head,$expectedBays = $case
    $stem = Join-Path $output $name
    Invoke-Engine @('--build-machine-frame-report', $length, $width, $height, $mode, $pitch, $ratio, $head, "$stem.step", "$stem.json")
    $report = Get-Content -LiteralPath "$stem.json" -Raw | ConvertFrom-Json
    $reading = $report.readback
    $bays = $expectedBays.Count
    $feet = 2 * ($bays + 1)
    $rails = $feet + 4 * $bays
    $brackets = 2 * $rails
    if ($report.mode -ne $mode -or $report.grid.bay_count -ne $bays -or $reading.foot_count -ne $feet -or
        $reading.post_count -ne $feet -or $reading.foot_positions_mm.Count -ne $feet -or
        $reading.part_count -ne (6 * $feet + $rails + 5 * $brackets + 1) -or $reading.foot_thread_engagement_mm -ne 14) {
        throw "$name has unexpected grid or component counts"
    }
    $joints = $report.joints
    if ($joints.bracket_model -ne 'TPFE-408-4040' -or $joints.mounting_series -ne 'eu' -or
        $joints.bracket_count -ne $brackets -or $joints.upper_bracket_count -ne $rails -or
        $joints.lower_bracket_count -ne $rails -or $joints.screw -ne 'M6x12' -or
        $joints.screw_count -ne (2 * $brackets) -or $joints.t_nut_count -ne (2 * $brackets) -or $joints.interference_count -ne 0) {
        throw "$name has an unpopulated joint, wrong hardware or interference"
    }
    Assert-Near $reading.length_mm $length "$name length"
    Assert-Near $reading.width_mm $width "$name width"
    Assert-Near $reading.height_mm $height "$name height"
    $tabletop = $reading.tabletop
    if ($tabletop.quantity -ne 1) { throw "$name expected one tabletop" }
    Assert-Near $tabletop.length_mm $length "$name tabletop length"
    Assert-Near $tabletop.width_mm $width "$name tabletop width"
    Assert-Near $tabletop.thickness_mm 12 "$name tabletop thickness"
    Assert-Near $tabletop.bottom_z_mm ($height - 12) "$name tabletop seat Z"
    Assert-Near $tabletop.top_z_mm $height "$name tabletop top Z"
    $post = $reading.profile_cut_list | Where-Object role -eq 'post'
    Assert-Near $post.length_mm ($height - 12 - 57) "$name shortened post cut length"
    $fasteners = $tabletop.fasteners
    if ($fasteners.hole_count -ne $feet -or $fasteners.screw_count -ne $feet -or
        $fasteners.screw_head -ne $head -or
        $fasteners.interference_count -ne 0) {
        throw "$name tabletop must have one matching screw per post"
    }
    Assert-Near $fasteners.through_diameter_mm 9 "$name tabletop clearance hole"
    Assert-Near $fasteners.screw_head_recess_mm 1 "$name screw head recess below tabletop"
    if ($head -eq 'cap') {
        if ($fasteners.screw -ne 'M8x16' -or $fasteners.hole_profile -ne 'counterbore' -or
            $null -ne $fasteners.countersink_angle_deg) { throw "$name expected a flat-bottomed counterbore" }
        Assert-Near $fasteners.seat_diameter_mm 14 "$name counterbore diameter"
        Assert-Near $fasteners.seat_depth_mm 9 "$name counterbore depth"
        Assert-Near $fasteners.thread_engagement_mm 13 "$name post thread engagement"
        Assert-Near $fasteners.post_tap_depth_mm 15 "$name post tap depth"
    }
    else {
        if ($fasteners.screw -ne 'M8x25' -or $fasteners.hole_profile -ne 'countersink') { throw "$name expected a countersink" }
        Assert-Near $fasteners.countersink_angle_deg 90 "$name tabletop countersink angle"
        Assert-Near $fasteners.seat_diameter_mm 16.732 "$name tabletop countersink diameter"
        Assert-Near $fasteners.seat_depth_mm 4.866 "$name tabletop countersink depth"
        Assert-Near $fasteners.countersink_cone_depth_mm 3.866 "$name tabletop countersink cone depth"
        Assert-Near $fasteners.thread_engagement_mm 14 "$name post thread engagement"
        Assert-Near $fasteners.post_tap_depth_mm 16 "$name post tap depth"
    }
    for ($i = 0; $i -lt $bays; $i++) {
        Assert-Near $report.grid.bay_lengths_mm[$i] $expectedBays[$i] "$name bay $i"
    }
    Assert-Near $reading.foot_positions_mm[0].x 20 "$name first foot X"
    Assert-Near $reading.foot_positions_mm[-1].x ($length - 20) "$name last foot X"
    Assert-Near $reading.foot_positions_mm[-1].y ($width - 20) "$name last foot Y"
    Assert-Near $reading.foot_positions_mm[-1].z 0 "$name ground Z"
    $longRails = @($reading.profile_cut_list | Where-Object role -eq 'long_rail')
    if (($longRails | Measure-Object -Property quantity -Sum).Sum -ne (4 * $bays)) { throw "$name rail list mismatch" }

    if ($name -in 'fixed_bay','cap-fixed_bay','proportional') {
        Invoke-Engine @('--render-step', "$stem.step", $stem, 'false')
        $view = Get-Content -LiteralPath (Join-Path $stem 'measurements.json') -Raw | ConvertFrom-Json
        Assert-Near ($view.bounds_mm.max.x - $view.bounds_mm.min.x) $length "$name rendered length"
        Assert-Near ($view.bounds_mm.max.y - $view.bounds_mm.min.y) $width "$name rendered width"
        Assert-Near ($view.bounds_mm.max.z - $view.bounds_mm.min.z) $height "$name rendered height"
        if (!(Test-Path -LiteralPath (Join-Path $stem 'views.png') -PathType Leaf)) { throw "$name missing four views" }
    }
    Write-Host "PASS $name, $feet feet, $brackets brackets, $head tabletop screws"
}
