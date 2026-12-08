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

function Assert-Near([double]$Measured, [double]$Expected, [string]$Label, [double]$Tolerance = 0.03) {
    if ([Math]::Abs($Measured - $Expected) -gt $Tolerance) {
        throw "$Label expected $Expected, read $Measured"
    }
}

function Assert-BearingHousing(
    [string]$Model,
    [bool]$IncludeBearing = $true,
    [string]$EndCover = 'none'
) {
    $name = "bh-$Model-b$IncludeBearing-$EndCover"
    $step = Join-Path $output "$name.step"
    $report = Join-Path $output "$name.json"
    $log = & dotnet $engine --build-bearing-housing-report $Model ($IncludeBearing.ToString().ToLowerInvariant()) $EndCover $step $report 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($log -join [Environment]::NewLine) }
    $spec = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $rb = $spec.readback
    if ($IncludeBearing) {
        Assert-Near $rb.shaft_bore_mm $spec.shaft_diameter_mm "$name shaft bore d" 0.03
    }
    if (!(Test-Path -LiteralPath $step -PathType Leaf)) { throw "$name did not produce STEP" }
    Write-Output "PASS $name ($($spec.family), d=$($spec.shaft_diameter_mm), defs=$($rb.part_definition_count), occ=$($rb.solid_occurrence_count))"
}

# 1. GB/T 7810-2017 UCP201–UCP215 (立式带座外球面球轴承)
Assert-BearingHousing 'UCP201' $true 'none'
Assert-BearingHousing 'UCP204' $true 'none'
Assert-BearingHousing 'UCP205' $true 'through'
Assert-BearingHousing 'UCP208' $false 'none'
Assert-BearingHousing 'UCP210' $true 'closed'
Assert-BearingHousing 'UCP215' $true 'none'

# 2. GB/T 7810-2017 UCPA201–UCPA210 (窄型底孔立式)
Assert-BearingHousing 'UCPA201' $true 'none'
Assert-BearingHousing 'UCPA204' $true 'none'
Assert-BearingHousing 'UCPA207' $true 'through'
Assert-BearingHousing 'UCPA210' $true 'none'

# 3. GB/T 7810-2017 UCF201–UCF215 (方形四孔法兰)
Assert-BearingHousing 'UCF201' $true 'none'
Assert-BearingHousing 'UCF205' $true 'none'
Assert-BearingHousing 'UCF206' $true 'closed'
Assert-BearingHousing 'UCF210' $false 'none'
Assert-BearingHousing 'UCF215' $true 'none'

# 4. GB/T 7810-2017 UCFL201–UCFL215 (菱形两孔法兰)
Assert-BearingHousing 'UCFL201' $true 'none'
Assert-BearingHousing 'UCFL205' $true 'through'
Assert-BearingHousing 'UCFL207' $true 'none'
Assert-BearingHousing 'UCFL212' $true 'closed'
Assert-BearingHousing 'UCFL215' $true 'none'

# 5. GB/T 7810-2017 UCFC201–UCFC215 (带止口圆形四孔法兰)
Assert-BearingHousing 'UCFC201' $true 'none'
Assert-BearingHousing 'UCFC205' $true 'none'
Assert-BearingHousing 'UCFC209' $true 'through'
Assert-BearingHousing 'UCFC215' $true 'none'

# 6. GB/T 7810-2017 UCT201–UCT215 (滑块式张紧)
Assert-BearingHousing 'UCT201' $true 'none'
Assert-BearingHousing 'UCT205' $true 'through'
Assert-BearingHousing 'UCT208' $true 'none'
Assert-BearingHousing 'UCT212' $false 'none'
Assert-BearingHousing 'UCT215' $true 'none'

# 7. GB/T 7813-2008 SN505–SN518 (剖分式立式轴承座)
Assert-BearingHousing 'SN505' $true 'none'
Assert-BearingHousing 'SN506' $true 'none'
Assert-BearingHousing 'SN508' $false 'none'
Assert-BearingHousing 'SN512' $true 'closed'
Assert-BearingHousing 'SN518' $true 'none'

# 8. FA/JIS 丝杠支撑座 BK10–BK40 & BF10–BF40
Assert-BearingHousing 'BK10' $true 'none'
Assert-BearingHousing 'BK12' $true 'none'
Assert-BearingHousing 'BK20' $false 'none'
Assert-BearingHousing 'BK40' $true 'none'
Assert-BearingHousing 'BF10' $true 'none'
Assert-BearingHousing 'BF12' $true 'none'
Assert-BearingHousing 'BF25' $false 'none'
Assert-BearingHousing 'BF40' $true 'none'

# 9. FA/JIS 低重心丝杠支撑座 EK06–EK20 & EF06–EF20
Assert-BearingHousing 'EK06' $true 'none'
Assert-BearingHousing 'EK10' $true 'none'
Assert-BearingHousing 'EK20' $true 'none'
Assert-BearingHousing 'EF06' $true 'none'
Assert-BearingHousing 'EF10' $true 'none'
Assert-BearingHousing 'EF20' $true 'none'

# 10. FA/JIS 圆形法兰丝杠支撑座 FK08–FK30 & FF08–FF30
Assert-BearingHousing 'FK08' $true 'none'
Assert-BearingHousing 'FK15' $true 'none'
Assert-BearingHousing 'FK30' $true 'none'
Assert-BearingHousing 'FF08' $true 'none'
Assert-BearingHousing 'FF15' $true 'none'
Assert-BearingHousing 'FF30' $true 'none'
