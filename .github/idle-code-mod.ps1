# SPDX-License-Identifier: AGPL-3.0-only
#
# Builds the idle game's C# mod the way its readme tells a modder to build it and installs the two packs the
# mod is, so that every job that needs the mod as a player would have it builds it one way
# (samples/IdleGameCodeMod/README.md).
#
# The mod is not committed as a loadable pack: its manifest names an assembly the mod kit lays out at build
# time, and the mod is two folders - the half the simulation ticks and the half that only draws, which is the
# half the pack is authored in and the only one whose build output holds both assemblies. So this copies both
# committed folders out of the checkout, restores the engine from a feed this checkout's own packages make,
# builds the half that draws, and nothing else: what it installs needs nothing of this repository's own build.
#
#   pwsh -NoProfile -File .github/idle-code-mod.ps1 -Work <a scratch folder> -Into <a folder>
#     [-Configuration Release] [-Feed <folder>...]
#
# What it installs, under -Into:
#
#   IdleGameCodeMod/pack       the pack the build laid out, with both assemblies under code/
#   IdleGameCodeMod/screens    the mod's second pack, the screen it adds, which no build lays out
#
# The folder name is the one the mod's own shipped scenario names its packs relative to, so a caller that
# runs that scenario installs it here too.
#
# Exit code 0 = both packs are installed, 1 = the feed, the build or the layout failed.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$Into,
    [string]$Configuration = 'Release',

    # The folders to restore from, for a caller that has already packed this checkout's packages: those
    # folders are then the only sources, so the restore reaches no network at all. Left out, the packages are
    # packed here and the engine's own dependencies come from nuget.org. Several may be given as one
    # comma-separated value, which is the only way a caller running this script with -File hands over a list.
    [string[]]$Feed = @()
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. Each step below says what failed with its exit code and output, which is more use in a CI log.
$PSNativeCommandUseErrorActionPreference = $false

# Absolute from here on: NuGet resolves a source path against the folder its config file is in, not against
# the working directory, so a relative -Work would send the restore looking for the feed under the modder's
# folder.
$Work = [System.IO.Path]::GetFullPath($Work, $PWD.Path)
$Into = [System.IO.Path]::GetFullPath($Into, $PWD.Path)

$repository = Split-Path -Parent $PSScriptRoot
$samples = Join-Path $repository 'samples'

# The mod's two committed folders, the project a modder builds and where that build lays the pack out, each
# relative to the folder the two are copied into. The half the simulation ticks keeps its folder name because
# the shipped scenario sits in it and names the other packs relative to itself; the half that only draws is
# the one with the pack folder in it, so it is the project built here. IdleGameCodeModBuildTests installs the
# mod from the same names and IdleCodeModStepsTests holds this script to them, so moving the pack again fails
# a test rather than only a job.
$modFolder = 'IdleGameCodeMod'
$screensFolder = 'IdleGameCodeMod.Screens'
$modProject = 'IdleGameCodeMod.Screens/IdleGameCodeMod.Screens.csproj'

function Invoke-Step {
    param([string]$What, [string[]]$Arguments)

    "$What :"
    $printed = & dotnet @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        $printed
        throw "$What exited $LASTEXITCODE."
    }
}

# The packages this checkout ships, as a folder that is a NuGet feed: the mod restores the engine from it and
# nowhere else, which is what proves the mod needs nothing of this repository's own build.
$sources = @($Feed | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
if ($sources.Count -eq 0) {
    $packed = Join-Path $Work 'feed'
    Invoke-Step -What 'Packing the shipped packages' -Arguments @(
        'pack', (Join-Path $repository 'Economicon.slnx'), '--nologo', '-c', $Configuration, '-o', $packed)
    # Every other package from nuget.org: that pack holds the engine's own and not what it depends on.
    $sources = @($packed, 'https://api.nuget.org/v3/index.json')
}

# The mod as it is committed, in a folder of a modder's own: both halves' sources, side by side as they are
# committed, with no build output of this checkout's copied in beside them. Side by side and under their own
# names because the half that draws names the other half by a path relative to itself.
$mod = Join-Path $Work 'mod'
foreach ($folder in @($modFolder, $screensFolder)) {
    $from = Join-Path $samples $folder
    # Not $into: PowerShell reads a variable's name without case, so that would be the -Into parameter.
    $copiedInto = Join-Path $mod $folder
    New-Item -ItemType Directory -Force -Path $copiedInto | Out-Null
    foreach ($file in Get-ChildItem -LiteralPath $from -File -Recurse) {
        $within = [System.IO.Path]::GetRelativePath($from, $file.FullName)
        if ($within -split '[\\/]' | Where-Object { $_ -in 'bin', 'obj' }) { continue }
        $copy = Join-Path $copiedInto $within
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $copy
    }
}

# A modder's folder is not inside another repository; a runner's temp folder is not either, but a work
# folder given inside this checkout would be, and MSBuild and NuGet walk every ancestor for these files. The
# empty ones stop that walk at the modder's folder, so the mod is built under its own project and the kit
# alone wherever the work folder is put. What the mod may name of this repository is held to by
# IdleGameCodeModBuildTests, which builds it outside the checkout.
foreach ($stopper in 'Directory.Build.props', 'Directory.Build.targets') {
    '<Project />' | Set-Content -LiteralPath (Join-Path $mod $stopper) -Encoding utf8NoBOM
}

@'
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath (Join-Path $mod 'Directory.Packages.props') -Encoding utf8NoBOM

# The sources above and nothing else, with the package folder the modder's own: the machine's cache is out of
# the way both as a folder to install into and as a fallback NuGet reads before any source, where a package of
# the same version left by an earlier build would shadow the feed in silence.
$i = 0
$added = @(foreach ($source in $sources) {
        "    <add key=""source-$i"" value=""$source"" />"
        $i++
    }) -join "`n"

@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value="packages" />
  </config>
  <packageSources>
    <clear />
$added
  </packageSources>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
"@ | Set-Content -LiteralPath (Join-Path $mod 'NuGet.config') -Encoding utf8NoBOM

# The half that draws, which references the half the simulation ticks: one build produces both assemblies
# and lays the pack out holding each of them.
Invoke-Step -What 'Building the mod from the kit alone' -Arguments @(
    'build', (Join-Path $mod $modProject), '--nologo', '-c', $Configuration)

$builtPack = Join-Path $mod "IdleGameCodeMod.Screens/bin/$Configuration/net10.0/pack"
if (-not (Test-Path -LiteralPath (Join-Path $builtPack 'pack.json'))) {
    throw "The mod's build laid out no pack at $builtPack."
}

# The two packs the mod is, side by side under the folder the mod is installed as: the one the build laid
# out, and the one that carries the screen it adds, which is files alone and which no build lays out.
foreach ($pack in @(
        @{ From = $builtPack; To = "$modFolder/pack" }
        @{ From = Join-Path $samples "$screensFolder/screens"; To = "$modFolder/screens" })) {
    $to = Join-Path $Into $pack.To
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    # -Path and not -LiteralPath: the wildcard copies the folder's contents into $to, and -LiteralPath would
    # read the asterisk as part of a name.
    Copy-Item -Path (Join-Path $pack.From '*') -Destination $to -Recurse -Force
}

"Installed the C# mod's two packs under $Into."
exit 0
