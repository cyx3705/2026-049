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

# LS.A-AS drawing dimensions for the 14 mm ball joint: D, h, rubber pad + l1.
$baseRows = @((40, 17, 28), (50, 19, 30), (60, 24, 36))
$threadRows = @{
    8 = @(43, 68)
    10 = @(43, 68, 98)
    12 = @(43, 68, 98)
    16 = @(68, 108, 148, 168)
}
$count = 0
foreach ($base in $baseRows) {
    $diameter, $baseHeight, $threadStart = $base
    foreach ($thread in ($threadRows.Keys | Sort-Object)) {
        foreach ($length in $threadRows[$thread]) {
            $name = "d$diameter-M${thread}x$length"
            $stem = Join-Path $output $name
            Invoke-Engine @('--build-leveling-foot-report', $diameter, $thread, $length, "$stem.step", "$stem.json")
            $report = Get-Content -LiteralPath "$stem.json" -Raw | ConvertFrom-Json
            $reading = $report.readback
            if ($report.reference_model -ne "LS.A-$diameter-14-AS-M${thread}x$length" -or
                $reading.part_count -ne 4 -or $reading.interference_count -ne 0 -or
                $report.mounting_axis -ne '+Z' -or $report.swivel_angle_deg -ne 0) {
                throw "$name has unexpected reference, assembly or datum"
            }
            Assert-Near $report.ground_plane_z_mm 0 "$name ground"
            Assert-Near $reading.base_diameter_mm $diameter "$name base diameter"
            Assert-Near $reading.base_height_mm $baseHeight "$name base height"
            Assert-Near $reading.pad_thickness_mm 3 "$name pad thickness"
            Assert-Near $reading.thread_diameter_mm $thread "$name thread diameter"
            Assert-Near $reading.locknut_bore_mm $thread "$name locknut bore"
            Assert-Near $reading.thread_length_mm $length "$name thread length"
            Assert-Near $reading.thread_start_z_mm $threadStart "$name thread datum"
            Assert-Near $reading.overall_height_mm ($threadStart + $length) "$name overall height"
            $count++
        }
    }
}

$sample = Join-Path $output 'd60-M12x68'
Invoke-Engine @('--render-step', "$sample.step", $sample, 'false')
$render = Get-Content -LiteralPath (Join-Path $sample 'measurements.json') -Raw | ConvertFrom-Json
Assert-Near $render.bounds_mm.min.z 0 'Ground datum in four views'
Assert-Near $render.bounds_mm.max.z 104 'Overall height in four views'
Assert-Near ($render.bounds_mm.max.x - $render.bounds_mm.min.x) 60 'Foot diameter in four views'
foreach ($file in 'front.png', 'top.png', 'right.png', 'isometric.png', 'views.png') {
    if (!(Test-Path -LiteralPath (Join-Path $sample $file) -PathType Leaf)) { throw "Missing $file" }
}
Write-Host "PASS $count leveling feet and dimensioned sample views"
