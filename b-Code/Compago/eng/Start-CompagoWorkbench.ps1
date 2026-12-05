#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'ExistingRuntime')]
param(
    [Parameter(ParameterSetName = 'ExistingRuntime')][string]$EngineDirectory,
    [Parameter(Mandatory, ParameterSetName = 'BuildRuntime')][string]$OcctSdkRoot,
    [ValidateRange(1024,65535)][int]$Port = 8765
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$runtime = Join-Path $root 'build/compago/workbench/runtime'
if ($OcctSdkRoot) {
    & (Join-Path $PSScriptRoot 'Build-CompagoRuntime.ps1') -OcctSdkRoot $OcctSdkRoot -BuildRoot $runtime
    $EngineDirectory = Join-Path $runtime 'engine'
}
elseif (!$EngineDirectory) {
    $EngineDirectory = Join-Path $runtime 'engine'
    if (!(Test-Path -LiteralPath (Join-Path $EngineDirectory 'compago_occt.dll'))) {
        $EngineDirectory = Join-Path $root 'build/compago/engine'
    }
}
if (!(Test-Path -LiteralPath (Join-Path $EngineDirectory 'compago_occt.dll') -PathType Leaf)) {
    throw 'Provide -EngineDirectory with the native runtime, or build it with -OcctSdkRoot in a Visual Studio Developer PowerShell.'
}
$nativePath = (Resolve-Path -LiteralPath $EngineDirectory).Path
$project = Join-Path $root 'b-Code/Compago.Workbench/Compago.Workbench.csproj'
& dotnet run --project $project -c Release -p:NuGetAudit=false --no-launch-profile -- --workspace $root --native $nativePath --port $Port
exit $LASTEXITCODE
