#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Builds SmoothTalker and produces Releases/SmoothTalker.zip

.DESCRIPTION
    SmoothTalker is client-only, so this is a single Release build.

    The SPT install is only ever read from: the mod compiles against the game's
    assemblies (BepInEx, spt-reflection, Assembly-CSharp), and nothing is
    written back into it. Everything the build produces stays in this repo,
    under bin/, build/ and Releases/ — all gitignored.

    The archive unpacks as BepInEx/plugins/SmoothTalker/SmoothTalker.dll, which
    is the layout the README's install instructions describe.

.PARAMETER TarkovDir
    Root of the SPT install used to resolve references. Read-only.

.EXAMPLE
    ./build.ps1

.EXAMPLE
    ./build.ps1 -TarkovDir 'D:\SPT 4.1 BE'
#>
[CmdletBinding()]
param(
    [string]$TarkovDir = 'E:\Games\SPT 4.1'
)

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot

try {
    # MSBuild needs a trailing separator: the csproj concatenates this with
    # subpaths. Forward slashes avoid the trailing-backslash escaping problem
    # in -p: arguments.
    $tarkov = $TarkovDir.Replace('\', '/').TrimEnd('/') + '/'

    $required = @(
        'BepInEx/core/BepInEx.dll'
        'BepInEx/core/0Harmony.dll'
        'BepInEx/plugins/spt/spt-reflection.dll'
        'EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll'
    )
    foreach ($rel in $required) {
        if (-not (Test-Path (Join-Path $tarkov $rel))) {
            throw "Not an SPT install (missing $rel): $TarkovDir`nPass a different one with -TarkovDir '<path>'."
        }
    }

    Write-Host "==> SmoothTalker (Release)" -ForegroundColor Cyan
    Write-Host ("    referencing {0}" -f $tarkov)
    dotnet build SmoothTalker.csproj -c Release --nologo -p:TarkovDir="$tarkov"
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)." }

    $zip = Join-Path $PSScriptRoot 'Releases/SmoothTalker.zip'
    if (-not (Test-Path $zip)) { throw "Build reported success but no archive at $zip." }

    $item = Get-Item $zip
    Write-Host "`n==> Archive" -ForegroundColor Green
    Write-Host ("    {0}" -f $item.FullName)
    Write-Host ("    {0:N0} bytes" -f $item.Length)
}
finally {
    Pop-Location
}
