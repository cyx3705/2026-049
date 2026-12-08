#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OcctSdkRoot,
    [string]$OutputRoot,
    [string]$BuildRoot,
    [string]$HistoryVulcanPackageRoot,
    [string]$LinuxRuntimeRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$component = Split-Path -Parent $PSScriptRoot
$repo = [IO.Path]::GetFullPath((Join-Path $component '../..'))
if (!$BuildRoot) { $BuildRoot = Join-Path $repo 'build/compago' }
if (!$OutputRoot) { $OutputRoot = Join-Path $BuildRoot 'candidate' }
$build = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BuildRoot)
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputRoot)

$project = Get-Content -LiteralPath (Join-Path $repo 'project.manifest.json') -Raw | ConvertFrom-Json
$manifest = Get-Content -LiteralPath (Join-Path $component 'module.manifest.json') -Raw | ConvertFrom-Json
$props = [xml](Get-Content -LiteralPath (Join-Path $component 'CompagoVersion.props') -Raw)
$version = $props.SelectSingleNode('/Project/PropertyGroup/CompagoVersion').InnerText
if ($manifest.version -ne $version -or $project.project.version -ne $version) {
    throw 'CompagoVersion.props, module.manifest.json and project.manifest.json must agree.'
}

& (Join-Path $PSScriptRoot 'Build-CompagoRuntime.ps1') -OcctSdkRoot $OcctSdkRoot -BuildRoot $build
$runtime = Join-Path $build 'engine'
$module = Join-Path $build 'module'
$packageFiles = @($project.publish.package.files)
$layout = $project.publish.package.linuxX64
$linuxFiles = @($packageFiles | Where-Object { $_ -eq "engine/$($layout.bridge)" -or $_ -like "engine/$($layout.toolkits)" })
if ($LinuxRuntimeRoot) {
    $linux = (Resolve-Path -LiteralPath $LinuxRuntimeRoot).Path
    foreach ($file in $linuxFiles) {
        $library = Get-Item -LiteralPath (Join-Path $linux (Split-Path -Leaf $file))
        # Require a little-endian x86-64 ELF before it can enter a candidate.
        $reader = [IO.BinaryReader]::new($library.OpenRead())
        try {
            $header = $reader.ReadBytes(20)
        }
        finally { $reader.Dispose() }
        if ($header.Length -ne 20 -or ($header[0..5] -join ',') -ne '127,69,76,70,2,1' -or
            $header[18] -ne 62 -or $header[19] -ne 0) {
            throw "Linux runtime library is not an x86-64 ELF: $($library.Name)"
        }
        Copy-Item -LiteralPath $library.FullName -Destination $runtime -Force
    }
}
else {
    $packageFiles = @($packageFiles | Where-Object { $_ -notin $linuxFiles })
}
$properties = @('-p:NuGetAudit=false', "-p:CompagoRuntimeRoot=$runtime")
if ($HistoryVulcanPackageRoot) { $properties += "-p:HistoryVulcanPackageRoot=$HistoryVulcanPackageRoot" }
& dotnet build (Join-Path $component 'Compago.csproj') -c Release -o $module --nologo @properties
if ($LASTEXITCODE -ne 0) { throw "Compago module build failed: $LASTEXITCODE" }

New-Item -ItemType Directory -Path $output -Force | Out-Null
$candidate = Join-Path $output 'Compago.nupkg'
$staged = Join-Path $output ("Compago-" + [guid]::NewGuid().ToString('N') + '.tmp')
try {
    $archive = [IO.Compression.ZipFile]::Open($staged, [IO.Compression.ZipArchiveMode]::Create)
    try {
        $entry = $archive.CreateEntry('Compago.nuspec')
        $writer = [IO.StreamWriter]::new($entry.Open(), [Text.UTF8Encoding]::new($false))
        try {
            $writer.Write(@"
<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata><id>Compago</id><version>$version</version><authors>OneHistory</authors><description>Compago Vulcan module</description></metadata>
</package>
"@)
        }
        finally { $writer.Dispose() }
        foreach ($file in $packageFiles) {
            $source = Join-Path $module $file
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $source, $file.Replace('\', '/')) | Out-Null
        }
    }
    finally { $archive.Dispose() }
    [IO.File]::Move($staged, $candidate, $true)
}
finally {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
}
Write-Host "Compago $version candidate: $candidate"
