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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label) {
    if ([Math]::Abs($Measured - $Expected) -gt 0.0001) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-Shaft($Case) {
    $name = $Case.Name
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $featureArgs = @()
    if ($Case.ContainsKey('Features')) { $featureArgs = $Case.Features }
    $log = & dotnet $engine --build-shaft-report $Case.Segments $Case.Bore $Case.StartChamfer $Case.EndChamfer @featureArgs $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce a STEP" }
    $result = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    if ($result.solid_count -ne 1 -or $result.profile.Count -ne $Case.Profile.Count -or
        $result.shoulder_z_mm.Count -ne $Case.Shoulders.Count -or $result.volume_mm3 -le 0) {
        throw "$name has an unexpected solid, profile or shoulder count"
    }
    Assert-Near $result.bore_mm $Case.Bore "$name bore"
    Assert-Near $result.length_mm $Case.Length "$name length"
    for ($index = 0; $index -lt $Case.Profile.Count; $index++) {
        $kind, $startZ, $endZ, $startDiameter, $endDiameter = $Case.Profile[$index]
        $span = $result.profile[$index]
        if ($span.kind -ne $kind) { throw "$name span $index should be $kind" }
        Assert-Near $span.start_z_mm $startZ "$name span $index start Z"
        Assert-Near $span.end_z_mm $endZ "$name span $index end Z"
        Assert-Near $span.start_diameter_mm $startDiameter "$name span $index start diameter"
        Assert-Near $span.end_diameter_mm $endDiameter "$name span $index end diameter"
    }
    for ($index = 0; $index -lt $Case.Shoulders.Count; $index++) {
        Assert-Near $result.shoulder_z_mm[$index] $Case.Shoulders[$index] "$name shoulder $index"
    }
    if ($result.keyways.Count -ne $Case.Keyways.Count -or $result.shoulder_fillets.Count -ne $Case.Fillets.Count) {
        throw "$name has an unexpected keyway or shoulder fillet count"
    }
    for ($index = 0; $index -lt $Case.Keyways.Count; $index++) {
        $start, $length, $width, $depth, $angle = $Case.Keyways[$index]
        $slot = $result.keyways[$index]
        Assert-Near $slot.start_z_mm $start "$name keyway $index start Z"
        Assert-Near $slot.end_z_mm ($start + $length) "$name keyway $index end Z"
        Assert-Near $slot.length_mm $length "$name keyway $index length"
        Assert-Near $slot.width_mm $width "$name keyway $index width"
        Assert-Near $slot.depth_mm $depth "$name keyway $index depth"
        Assert-Near $slot.angle_deg $angle "$name keyway $index angle"
    }
    for ($index = 0; $index -lt $Case.Fillets.Count; $index++) {
        $segment, $radius = $Case.Fillets[$index]
        $fillet = $result.shoulder_fillets[$index]
        if ($fillet.after_segment -ne $segment) { throw "$name fillet $index is on the wrong shoulder" }
        Assert-Near $fillet.radius_mm $radius "$name fillet $index radius"
    }
    Write-Output "PASS $name"
}

Assert-Shaft @{
    Name = 'plain'; Segments = '20x80'; Bore = 0; StartChamfer = 0; EndChamfer = 0; Length = 80
    Profile = ,@('body', 0, 80, 20, 20)
    Shoulders = @(); Keyways = @(); Fillets = @()
}
Assert-Shaft @{
    Name = 'stepped-groove'; Segments = '20×25，16x2, 20x8, 20x5, 28x40'; Bore = 0; StartChamfer = 0; EndChamfer = 0; Length = 80
    Profile = @(
        @('body', 0, 25, 20, 20), @('body', 25, 27, 16, 16), @('body', 27, 35, 20, 20),
        @('body', 35, 40, 20, 20), @('body', 40, 80, 28, 28)
    )
    Shoulders = @(25, 27, 40); Keyways = @(); Fillets = @()
}
Assert-Shaft @{
    Name = 'hollow-chamfered'; Segments = '20x25,30x50,30:16x20'; Bore = 8; StartChamfer = 1; EndChamfer = 0.5; Length = 95
    Profile = @(
        @('start_chamfer', 0, 1, 18, 20), @('body', 1, 25, 20, 20), @('body', 25, 75, 30, 30),
        @('body', 75, 94.230769, 30, 16.538462), @('end_chamfer', 94.230769, 95, 16.538462, 15)
    )
    Shoulders = @(25); Keyways = @(); Fillets = @()
}
Assert-Shaft @{
    Name = 'taper-chamfered'; Segments = '12:20x20'; Bore = 0; StartChamfer = 1; EndChamfer = 0.6; Length = 20
    Profile = @(
        @('start_chamfer', 0, 1.25, 10, 12.5), @('body', 1.25, 19.5, 12.5, 19.8),
        @('end_chamfer', 19.5, 20, 19.8, 18.8)
    )
    Shoulders = @(); Keyways = @(); Fillets = @()
}
Assert-Shaft @{
    Name = 'keyways-and-shoulder-fillets'; Segments = '20x25,30x50,24:16x20'
    Bore = 8; StartChamfer = 1; EndChamfer = 0.5; Length = 95
    Features = @('4:14:5:2,42:20:8:3:90', '2:0.6,1:1')
    Profile = @(
        @('start_chamfer', 0, 1, 18, 20), @('body', 1, 24, 20, 20), @('shoulder_fillet', 24, 25, 20, 22),
        @('body', 25, 75, 30, 30), @('shoulder_fillet', 75, 75.482330, 24.983765, 23.807068),
        @('body', 75.482330, 94.375, 23.807068, 16.25), @('end_chamfer', 94.375, 95, 16.25, 15)
    )
    Shoulders = @(25, 75)
    Keyways = @(@(4, 14, 5, 2, 0), @(42, 20, 8, 3, 90))
    Fillets = @(@(1, 1), @(2, 0.6))
}
Assert-Shaft @{
    Name = 'keyways-around-one-journal'; Segments = '30x20,20x15,20x15,28x20'
    Bore = 0; StartChamfer = 0; EndChamfer = 0; Length = 70
    Features = @('24:14:5:2:-45,30.1:5.7:5.7:2.2:100', '1:0.8,3:1.5')
    Profile = @(
        @('body', 0, 20, 30, 30), @('shoulder_fillet', 20, 20.8, 21.6, 20), @('body', 20.8, 35, 20, 20),
        @('body', 35, 48.5, 20, 20), @('shoulder_fillet', 48.5, 50, 20, 23), @('body', 50, 70, 28, 28)
    )
    Shoulders = @(20, 50)
    Keyways = @(@(24, 14, 5, 2, 315), @(30.1, 5.7, 5.7, 2.2, 100))
    Fillets = @(@(1, 0.8), @(3, 1.5))
}
