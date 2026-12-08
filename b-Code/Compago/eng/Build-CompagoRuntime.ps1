#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OcctSdkRoot,
    [Parameter(Mandatory)][string]$BuildRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$code = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$sdk = (Resolve-Path -LiteralPath $OcctSdkRoot).Path
$occt = Join-Path $sdk 'opencascade-7.9.3-vc14-64'
$third = Join-Path $sdk '3rdparty-vc14-64'
$build = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BuildRoot)
$engine = Join-Path $build 'engine'
$native = Join-Path $build 'native'

& cmake -S (Join-Path $code 'Compago.Engine/native') -B $native -G Ninja `
    '-DCMAKE_BUILD_TYPE=Release' "-DOpenCASCADE_DIR=$occt/cmake"
if ($LASTEXITCODE -ne 0) { throw "Compago CMake configure failed: $LASTEXITCODE" }
& cmake --build $native
if ($LASTEXITCODE -ne 0) { throw "Compago native build failed: $LASTEXITCODE" }
& dotnet build (Join-Path $code 'Compago.Engine/managed/Compago.Engine.csproj') `
    -c Release -o $engine --nologo -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw "Compago engine build failed: $LASTEXITCODE" }

$project = Get-Content -LiteralPath (Join-Path $code '../project.manifest.json') -Raw | ConvertFrom-Json
$thirdDlls = Get-ChildItem -LiteralPath $third -Recurse -File -Filter '*.dll' |
    Where-Object { $_.FullName -notmatch '[\\/]debug[\\/]' }
$notices = @{
    'occt-LICENSE_LGPL_21.txt' = Join-Path $occt 'LICENSE_LGPL_21.txt'
    'occt-OCCT_LGPL_EXCEPTION.txt' = Join-Path $occt 'OCCT_LGPL_EXCEPTION.txt'
    'freeimage-license-fi.txt' = Join-Path $third 'freeimage-3.18.0-x64/license-fi.txt'
    'freetype-LICENSE.TXT' = Join-Path $third 'freetype-2.13.3-x64/LICENSE.TXT'
    'tbb-LICENSE.txt' = Join-Path $third 'tbb-2021.13.0-x64/LICENSE.txt'
}
$linuxLayout = $project.publish.package.linuxX64
foreach ($item in $project.publish.package.files | Where-Object { $_ -like 'engine/*' }) {
    $file = $item.Substring('engine/'.Length)
    if ($file -eq $linuxLayout.bridge -or $file -like $linuxLayout.toolkits) {
        continue
    }
    $target = Join-Path $engine $file
    if ($file -like 'Compago.Engine.*' -or $file -in 'Compago.Parts.dll', 'Compago.HexNut.Model.dll', 'Compago.ModelApi.dll') {
        if (!(Test-Path -LiteralPath $target -PathType Leaf)) { throw "Missing managed output: $target" }
        continue
    }
    $source = switch -Wildcard ($file) {
        'compago_occt.dll' { Join-Path $native $file }
        'licenses/*' { $notices[(Split-Path -Leaf $file)] }
        'TK*.dll' { Join-Path $occt "win64/vc14/bin/$file" }
        default {
            $found = @($thirdDlls | Where-Object Name -eq $file)
            if ($found.Count -ne 1) { throw "Expected one OCCT dependency named $file, got $($found.Count)" }
            $found[0].FullName
        }
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $target -Force
}
Write-Host "Compago runtime prepared: $engine"
