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

# Qiyu drawing rows: type, profile series, slot, X length, Y width, Z height, body height, thread diameter.
$cases = @(
    ('gb', 30, 6, 10,   6,  6.5, 5,   @(4, 5)),
    ('gb', 40, 8, 14,   8,  8.5, 5.5, @(5, 6)),
    ('eu', 20, 6, 10.5, 6,  4.3, 3.3, @(4, 5)),
    ('eu', 30, 8, 16,   8,  6.5, 5,   @(4, 5, 6)),
    ('eu', 40, 8, 19.5, 8,  8,   5.5, @(4, 5, 6)),
    ('eu', 40, 10, 19, 10, 7,   5.8, @(8)),
    ('eu', 45, 10, 19, 10, 8.5, 5.5, @(4, 5, 6, 8))
)

function Invoke-Engine([string[]]$Arguments) {
    $log = & dotnet $engine @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
}

function Assert-Near([double]$Actual, [double]$Expected, [string]$Name) {
    if ([Math]::Abs($Actual - $Expected) -gt 0.002) { throw "$Name expected $Expected, read $Actual" }
}

foreach ($case in $cases) {
    $type, $series, $slot, $length, $width, $height, $body, $threads = $case
    foreach ($diameter in $threads) {
        $model = "t-nut-$type-$series-slot$slot-M$diameter"
        $stem = Join-Path $output $model
        Invoke-Engine @('--build-profile-t-nut-report', $type, "$series", "$slot", "$diameter", "$stem.step", "$stem.json")
        $result = Get-Content -LiteralPath "$stem.json" -Raw | ConvertFrom-Json
        $reading = $result.readback
        if ($result.model -ne $model -or $result.thread -ne "M$diameter" -or $reading.solid_count -ne 1 -or $reading.volume_mm3 -le 0) {
            throw "$model has invalid identity, solid or volume"
        }
        if ($result.profile.type -ne $type -or $result.profile.series -ne $series -or $result.profile.slot_mm -ne $slot -or
            $reading.neck_across_slot_mm -gt $slot -or $reading.length_mm -le $slot) {
            throw "$model has invalid slot selection or shoulder"
        }
        Assert-Near $reading.length_mm $length "$model overall length"
        Assert-Near $reading.width_mm $width "$model overall width"
        Assert-Near $reading.height_mm $height "$model overall height"
        Assert-Near $reading.body_height_mm $body "$model shoulder datum"
        Assert-Near $reading.bore_envelope_mm $diameter "$model bore envelope"

        Invoke-Engine @('--render-step', "$stem.step", $stem, 'false')
        $render = Get-Content -LiteralPath (Join-Path $stem 'measurements.json') -Raw | ConvertFrom-Json
        $bounds = $render.bounds_mm
        Assert-Near ($bounds.max.x - $bounds.min.x) $length "$model rendered X"
        Assert-Near ($bounds.max.y - $bounds.min.y) $width "$model rendered Y"
        Assert-Near ($bounds.max.z - $bounds.min.z) $height "$model rendered Z"
        if ($render.panels[2].isometric_axis_tick_mm -le 0) { throw "$model missing isometric axis scale" }
        foreach ($file in 'front.png', 'top.png', 'right.png', 'isometric.png', 'views.png') {
            if (!(Test-Path -LiteralPath (Join-Path $stem $file) -PathType Leaf)) { throw "$model missing $file" }
        }
        Write-Host "PASS $model"
    }
}
