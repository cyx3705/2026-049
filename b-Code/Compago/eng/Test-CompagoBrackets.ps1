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

# Nominal drawing dimensions: model, width, foot, upright, openings per face, round holes per face, ribs.
$cases = @(
    ('TPDB-206-2020', 20, 28, 28, 1, 0, 2),
    ('TPPC-306-3030', 29, 35, 35, 1, 0, 2),
    ('TPEA-308-3030', 28, 35, 35, 1, 0, 2),
    ('TPEA-308-3060', 29.5, 55.9, 56, 2, 1, 1),
    ('TPEA-308-6060', 59, 57, 57, 4, 2, 2),
    ('TPFE-408-4040', 35, 38.5, 38.5, 1, 0, 2),
    ('TPFE-408-4080', 40, 78, 78, 2, 0, 1),
    ('TPFE-408-8080', 78, 78, 78, 4, 2, 2),
    ('TPGK-4010-4040', 34.5, 38.5, 38.5, 1, 0, 2),
    ('TPGK-4010-4080', 40, 78, 78, 2, 0, 1),
    ('TPGK-4010-8080', 78, 78, 78, 4, 2, 2),
    ('TPGY-4510-4545', 43, 42, 42, 1, 0, 2),
    ('TPGY-4510-4590', 42, 88, 88, 2, 1, 1)
)

function Invoke-Engine([string[]]$Arguments) {
    $log = & dotnet $engine @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
}

function Assert-Near([double]$Actual, [double]$Expected, [string]$Name) {
    if ([Math]::Abs($Actual - $Expected) -gt 0.002) { throw "$Name expected $Expected, read $Actual" }
}

foreach ($case in $cases) {
    $model, $width, $foot, $upright, $openings, $round, $ribs = $case
    $stem = Join-Path $output $model
    Invoke-Engine @('--build-bracket-report', $model, "$stem.step", "$stem.json")
    $report = Get-Content -LiteralPath "$stem.json" -Raw | ConvertFrom-Json
    $reading = $report.readback
    if ($report.model -ne $model -or $reading.solid_count -ne 1 -or $reading.volume_mm3 -le 0 -or
        $reading.mounting_angle_deg -ne 90 -or $reading.rib_count -ne $ribs -or $reading.mounting_faces.Count -ne 2) {
        throw "$model has invalid model name, geometry or mounting faces"
    }
    Assert-Near $reading.width_mm $width "$model width"
    Assert-Near $reading.horizontal_leg_mm $foot "$model foot"
    Assert-Near $reading.vertical_leg_mm $upright "$model upright"
    foreach ($face in $reading.mounting_faces) {
        if ($face.openings.Count -ne $openings -or @($face.openings | Where-Object kind -eq 'round').Count -ne $round) {
            throw "$model $($face.face) has unexpected openings"
        }
    }
    if ($model -eq 'TPFE-408-4040') {
        Assert-Near $reading.mounting_faces[0].openings[0].width_mm 8.7 "$model foot slot width"
        Assert-Near $reading.mounting_faces[1].openings[0].width_mm 9 "$model upright slot width"
        Assert-Near $reading.mounting_faces[1].openings[0].axis_center_mm 20 "$model upright slot center"
        if (($report.mounting_interfaces.series -join ',') -ne 'gb_40,eu_40') { throw "$model mounting series" }
    }

    Invoke-Engine @('--render-step', "$stem.step", $stem, 'false')
    $measurements = Get-Content -LiteralPath (Join-Path $stem 'measurements.json') -Raw | ConvertFrom-Json
    $bounds = $measurements.bounds_mm
    Assert-Near ($bounds.max.x - $bounds.min.x) $width "$model rendered width"
    Assert-Near $bounds.min.y (-$foot) "$model rendered foot tip"
    Assert-Near $bounds.max.z $upright "$model rendered upright tip"
    Assert-Near ($bounds.max.y - $bounds.min.y) $reading.overall_depth_mm "$model rendered depth"
    Assert-Near ($bounds.max.z - $bounds.min.z) $reading.overall_height_mm "$model rendered height"
    if ($measurements.panels[2].isometric_axis_tick_mm -le 0 -or
        ($measurements.panels[0].horizontal.axis, $measurements.panels[1].horizontal.axis,
            $measurements.panels[3].vertical.axis -join ',') -ne 'Y,X,Y') {
        throw "$model has unexpected rendering axes"
    }
    foreach ($file in 'front.png', 'top.png', 'right.png', 'isometric.png', 'views.png') {
        if (!(Test-Path -LiteralPath (Join-Path $stem $file) -PathType Leaf)) { throw "$model missing $file" }
    }
    Write-Host "PASS $model"
}
