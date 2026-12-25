# SPDX-License-Identifier: AGPL-3.0-only
#
# What the idle game prints when its two sample mods run together, as lines a comparison between machines can
# stop on. The scenario is the one the C# mod ships beside its pack
# (samples/IdleGameCodeMod/both-mods.json), naming the game's pack, the data mod and the C# mod by paths
# relative to itself, so the file that runs here is the file the mod's folder holds
# (work/m7-idle-mods/goal.md, *Done when*, "Together").
#
# The C# mod is not committed as a loadable pack: its manifest names an assembly the mod kit lays out at
# build time, and the mod is two folders - the half the simulation ticks and the half that only draws, which
# is the half the pack is authored in and the only one whose build output holds both assemblies. So this
# builds it the way its readme tells a modder to - both committed folders copied out, the half that draws
# built, the engine restored from a feed this checkout's own packages make, and nothing else - and lays the
# three packs out side by side under the folder names the scenario's own relative paths resolve against.
#
# Every line it writes is the run's own result and nothing of the machine's: the hash of every checkpoint the
# run took, and what each of the scenario's claims found. No time is written - a tick's nanoseconds differ
# between machines by design - so the file is comparable byte for byte.
#
#   pwsh -NoProfile -File .github/idle-mods-trail.ps1 -Econ <the built econ> -Work <a scratch folder> -Out <file>
#     [-Configuration Release] [-Threads 2]
#
# Exit code 0 = the run passed and every line was appended, 1 = the pack, the build or the run failed, or the
# run did not pass, and nothing was appended: half a file would be compared as happily as a whole one.

[CmdletBinding()]
param(
    # The engine's own assembly, as the trail steps beside this one name it.
    [Parameter(Mandatory)][string]$Econ,
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$Out,
    [string]$Configuration = 'Release',
    [int]$Threads = 2
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. Each step below says what failed with its exit code and output, which is more use in a CI log.
$PSNativeCommandUseErrorActionPreference = $false

# Absolute from here on: NuGet resolves a source path against the folder its config file is in, not against
# the working directory, so a relative -Work would send the restore looking for the feed under the modder's
# folder.
$Work = [System.IO.Path]::GetFullPath($Work, $PWD.Path)

$repository = Split-Path -Parent $PSScriptRoot
$samples = Join-Path $repository 'samples'

# The mod's two committed folders, the project a modder builds and where that build lays the pack out, each
# relative to the folder the two are copied into. The half the simulation ticks keeps its folder name because
# the shipped scenario sits in it and names the other packs relative to itself; the half that only draws is
# the one with the pack folder in it, so it is the project built here. IdleGameCodeModBuildTests installs the
# mod from the same names and IdleModsTrailTests holds this script to them, so moving the pack again fails a
# test rather than only this job.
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
$feed = Join-Path $Work 'feed'
Invoke-Step -What 'Packing the shipped packages' -Arguments @(
    'pack', (Join-Path $repository 'Economicon.slnx'), '--nologo', '-c', $Configuration, '-o', $feed)

# The mod as it is committed, in a folder of a modder's own: both halves' sources, side by side as they are
# committed, with no build output of this checkout's copied in beside them. Side by side and under their own
# names because the half that draws names the other half by a path relative to itself.
$mod = Join-Path $Work 'mod'
$committed = Join-Path $samples $modFolder
foreach ($folder in @($modFolder, $screensFolder)) {
    $from = Join-Path $samples $folder
    $into = Join-Path $mod $folder
    New-Item -ItemType Directory -Force -Path $into | Out-Null
    foreach ($file in Get-ChildItem -LiteralPath $from -File -Recurse) {
        $within = [System.IO.Path]::GetRelativePath($from, $file.FullName)
        if ($within -split '[\\/]' | Where-Object { $_ -in 'bin', 'obj' }) { continue }
        $copy = Join-Path $into $within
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

# The engine from the feed, every other package from nuget.org, and the package folder the modder's own: the
# machine's cache is out of the way both as a folder to install into and as a fallback NuGet reads before any
# source, where a package of the same version left by an earlier build would shadow the feed in silence.
@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value="packages" />
  </config>
  <packageSources>
    <clear />
    <add key="engine" value="$feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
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

# The three mods installed side by side: what the shipped scenario's own relative paths resolve against. The
# game and the data mod keep the folder names they are committed under; the C# mod's one built pack goes
# under the folder the scenario sits in, which is the folder the scenario names its own pack relative to.
$install = Join-Path $Work 'install'
Remove-Item -LiteralPath $install -Recurse -Force -ErrorAction SilentlyContinue
foreach ($pack in @(
        @{ From = Join-Path $samples 'IdleGame/pack'; To = 'IdleGame/pack' }
        @{ From = Join-Path $samples 'IdleGameMod/pack'; To = 'IdleGameMod/pack' }
        @{ From = $builtPack; To = "$modFolder/pack" })) {
    $to = Join-Path $install $pack.To
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    # -Path and not -LiteralPath: the wildcard copies the folder's contents into $to, and -LiteralPath would
    # read the asterisk as part of a name.
    Copy-Item -Path (Join-Path $pack.From '*') -Destination $to -Recurse -Force
}

# The scenario itself, copied byte for byte beside the pack it names: the file that runs is the committed one.
$scenario = Join-Path $install "$modFolder/both-mods.json"
Copy-Item -LiteralPath (Join-Path $committed 'both-mods.json') -Destination $scenario


$runs = Join-Path $Work 'runs'
Remove-Item -LiteralPath $runs -Recurse -Force -ErrorAction SilentlyContinue
"Running $scenario on $Threads worker threads:"
& dotnet $Econ run $scenario --runs $runs --threads $Threads
if ($LASTEXITCODE -ne 0) {
    throw "The run of both mods exited $LASTEXITCODE."
}

$folder = @(Get-ChildItem -LiteralPath $runs -Directory)
if ($folder.Count -ne 1) {
    throw "The run left $($folder.Count) run folders under $runs, not one."
}

$report = Get-Content -LiteralPath (Join-Path $folder[0].FullName 'report.json') -Raw | ConvertFrom-Json
if (-not $report.pass) {
    throw 'The run of both mods did not pass its own claims.'
}
if ($report.hashTrail.Count -eq 0) {
    throw 'The run of both mods took no checkpoint, so there is nothing to compare.'
}

# The final hash first, so a comparison required to find this trail's name finds a line carrying a hash, then
# every checkpoint in the order the run took them, then what each claim found.
$name = 'idle:both-mods'
$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add("$name final value=0x$($report.hashTrail[-1].hash)")
foreach ($checkpoint in $report.hashTrail) {
    $lines.Add("$name tick=$($checkpoint.tick) 0x$($checkpoint.hash)")
}
foreach ($claim in $report.assertions) {
    $lines.Add("$name claim=$($claim.select) found=$($claim.actual)")
}

# Line feeds and no byte order mark, as the trails beside this one write their lines: these files are
# compared byte for byte between Windows, Linux and macOS, so this machine's newline would read as a
# difference between platforms.
$text = ($lines -join "`n") + "`n"
[System.IO.File]::AppendAllText(
    [System.IO.Path]::GetFullPath($Out, $PWD.Path), $text, [System.Text.UTF8Encoding]::new($false))

$lines
exit 0
