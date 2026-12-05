#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$engine = (Resolve-Path -LiteralPath (Join-Path $EngineDirectory 'Compago.Engine.dll')).Path
$output = (New-Item -ItemType Directory -Path $OutputDirectory).FullName

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.005) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-Screw($Section, [double]$Length, [int]$Starts, [string]$Hand, [string]$EndStyle = 'plain') {
    $name = "tr$($Section.Diameter)-p$($Section.Pitch)-l$Length-$Starts-$Hand-$EndStyle"
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $modelArgs = @($Section.Diameter, $Section.Pitch, $Length, $Starts, $Hand)
    if ($EndStyle -eq 'mounted') { $modelArgs += $EndStyle }
    $log = & dotnet $engine --build-lead-screw-report @modelArgs $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $dimensions = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $result = $dimensions.readback
    Assert-Near $result.diameter_mm $Section.Diameter "$name major diameter"
    Assert-Near $result.pitch_diameter_mm $Section.Middle "$name pitch diameter"
    Assert-Near $result.root_diameter_mm $Section.Root "$name minor diameter"
    Assert-Near $result.pitch_mm $Section.Pitch "$name pitch"
    Assert-Near $result.lead_mm ($Section.Pitch * $Starts) "$name lead" 0.015
    Assert-Near $result.thread_angle_deg 30 "$name profile angle" 0.5
    Assert-Near $result.length_mm $Length "$name overall length"
    $ends = $result.end_chamfers
    if ($ends.Count -ne 2) { throw "$name must have two independently measured chamfers" }
    if ($dimensions.end_style -ne $EndStyle) { throw "$name has the wrong end style" }
    if ($EndStyle -eq 'mounted') {
        Assert-Near $ends[0].end_z_mm 46 "$name first thread end"
        Assert-Near $ends[1].end_z_mm ($Length - 17) "$name second thread end"
        Assert-Near $dimensions.thread_span_mm ($Length - 63) "$name threaded span"
        Assert-Near $dimensions.full_thread_span_mm ($Length - 67.6) "$name full-form threaded span"
        $mount = $result.mounted_ends
        Assert-Near $mount.coupling.diameter_mm 8 "$name coupling diameter"
        Assert-Near $mount.coupling.length_mm 15 "$name coupling length"
        Assert-Near $mount.fixed_journal.diameter_mm 10 "$name fixed journal diameter"
        Assert-Near $mount.fixed_journal.length_mm 26 "$name fixed journal length"
        Assert-Near $mount.floating_journal.diameter_mm 10 "$name floating journal diameter"
        Assert-Near $mount.floating_journal.length_mm 12 "$name floating journal length"
        foreach ($shoulder in $mount.fixed_shoulder, $mount.floating_shoulder) {
            Assert-Near $shoulder.diameter_mm 14 "$name shoulder diameter"
            Assert-Near $shoulder.length_mm 3 "$name shoulder length"
        }
    }
    else {
        Assert-Near $ends[0].end_z_mm 0 "$name first end"
        Assert-Near $ends[1].end_z_mm $Length "$name second end"
    }
    foreach ($end in $ends) {
        Assert-Near $end.angle_deg 45 "$name chamfer angle" 0.1
        Assert-Near $end.depth_mm ((($Section.Diameter - $Section.Root) / 2) + 0.05) "$name chamfer depth"
        Assert-Near $end.end_diameter_mm ($Section.Root - 0.1) "$name chamfer end diameter"
    }
    if ($result.hand -ne $Hand -or $result.starts -ne $Starts -or $result.solid_count -ne 1) {
        throw "$name has an unexpected hand, starts or solid count"
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce a STEP" }
    Write-Output "PASS $name"
}

$sections = @(
    @{ Diameter = 8;  Pitch = 1.5; Middle = 7.25; Root = 6.2 },
    @{ Diameter = 10; Pitch = 2;   Middle = 9;    Root = 7.5 },
    @{ Diameter = 12; Pitch = 3;   Middle = 10.5; Root = 8.5 },
    @{ Diameter = 16; Pitch = 4;   Middle = 14;   Root = 11.5 },
    @{ Diameter = 18; Pitch = 4;   Middle = 16;   Root = 13.5 },
    @{ Diameter = 20; Pitch = 4;   Middle = 18;   Root = 15.5 }
)

foreach ($section in $sections) {
    foreach ($starts in 1, 2) {
        foreach ($hand in 'right', 'left') {
            Assert-Screw $section (5 * $section.Pitch + 0.375) $starts $hand
            Assert-Screw $section (2 * $section.Pitch) $starts $hand
        }
    }
}
Assert-Screw $sections[3] 16.00001 1 'left'
Assert-Screw $sections[3] 300 1 'right'
foreach ($starts in 1, 2) {
    foreach ($hand in 'right', 'left') {
        Assert-Screw $sections[3] 71 $starts $hand 'mounted'
        Assert-Screw $sections[3] 103.375 $starts $hand 'mounted'
    }
}
Assert-Screw $sections[3] 300 1 'right' 'mounted'
