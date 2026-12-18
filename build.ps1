param(
    [string]$SPTPath,

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$InstallMod,

    [switch]$PackageRelease,

    [switch]$Test
)

$ErrorActionPreference = 'Stop'

if (-not $PSBoundParameters.ContainsKey('SPTPath')) {
    $SPTPath = dotnet msbuild "$PSScriptRoot\Directory.Build.props" -getProperty:SPTPath
    if ($LASTEXITCODE -ne 0) { throw "Could not read SPTPath from MSBuild. $SPTPath" }
}
if (-not $SPTPath) { throw 'Pass -SPTPath or define SPTPath in SPT.4.1.local.props above the repository.' }

if (-not (Test-Path -LiteralPath "$SPTPath\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll")) {
    throw "SPT not found at '$SPTPath'"
}
$SPTPath = (Resolve-Path -LiteralPath $SPTPath).Path

$buildArgs = @(
    "$PSScriptRoot\SmoothTalker.slnx"
    "-c", $Configuration
    "-p:SPTPath=$SPTPath"
    "-p:InstallMod=$($InstallMod.IsPresent)"
    "-p:PackageRelease=$($PackageRelease.IsPresent)"
    "-tlp:verbosity=detailed"
)
dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

if ($Test) {
    dotnet test "$PSScriptRoot\Tests\SmoothTalker.Tests.csproj" -c $Configuration "-p:SPTPath=$SPTPath" -p:BuildProjectReferences=false -p:NuGetAudit=false -tl:off
    if ($LASTEXITCODE -ne 0) { throw "NUnit tests failed ($LASTEXITCODE)" }

    # The installed HarmonyX runtime needs the desktop CLR for method lookup.
    $clientAssembly = Join-Path $PSScriptRoot "bin\$Configuration\netstandard2.1\SmoothTalker.dll"
    powershell.exe -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "$PSScriptRoot\Tests\Test-PatchTargets.ps1" -SPTPath $SPTPath -ClientAssembly $clientAssembly
    if ($LASTEXITCODE -ne 0) { throw "Patch target checks failed ($LASTEXITCODE)" }
}
