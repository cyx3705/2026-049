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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.015) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-Sprocket([string]$Chain, [int]$Teeth, [int]$Strands, [string]$HubType, [string]$Bore, [bool]$Keyway) {
    $name = "sprocket-$Chain-z$Teeth-s$Strands-$HubType-b$Bore-k$Keyway"
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $log = & dotnet $engine --build-sprocket-report $Chain $Teeth $Strands $HubType $Bore ($Keyway.ToString().ToLowerInvariant()) $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    Assert-Near $rb.tip_diameter_mm $spec.tip_diameter_mm "$name tip diameter" 0.02
    Assert-Near $rb.seating_diameter_mm $spec.seating_diameter_mm "$name seating diameter" 0.015
    Assert-Near $rb.bore_mm $spec.bore_mm "$name bore" 0.01
    Assert-Near $rb.overall_length_mm $spec.overall_length_mm "$name overall length" 0.01
    if ($rb.solid_count -ne 1) { throw "$name expected 1 solid, got $($rb.solid_count)" }
    if ($rb.strands.Count -ne $Strands) { throw "$name expected $Strands strands" }
    foreach ($strand in $rb.strands) {
        Assert-Near $strand.width_mm $spec.tooth_width_mm "$name strand $($strand.strand) width" 0.01
    }
    if ($HubType -ne 'a') {
        Assert-Near $rb.hub_diameter_mm $spec.hub_diameter_mm "$name hub diameter" 0.01
    }
    if ($spec.bore_chamfer_mm -ge 0.4) {
        Assert-Near $rb.bore_chamfer_mm $spec.bore_chamfer_mm "$name bore chamfer" 0.03
    }
    if ($Keyway) {
        Assert-Near $rb.keyway.width_mm $spec.keyway.width_mm "$name keyway width" 0.01
        Assert-Near $rb.keyway.hub_depth_mm $spec.keyway.hub_depth_mm "$name keyway depth" 0.01
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce STEP" }
    Write-Output "PASS $name"
}

$chains = @('04B', '05B', '06B', '08B', '10B', '12B', '16B', '20B', '24B', '08A', '10A', '12A', '16A', '20A', '24A')
foreach ($chain in $chains) {
    Assert-Sprocket $chain 17 1 'a' '-' $false
}

Assert-Sprocket '08B' 9 1 'a' '-' $false
Assert-Sprocket '08B' 20 1 'b' '20' $true
Assert-Sprocket '08B' 25 2 'c' '25' $true
Assert-Sprocket '10A' 18 3 'b' '20' $true
Assert-Sprocket '16B' 30 2 'c' '40' $true
Assert-Sprocket '06B' 60 1 'a' '16' $true
