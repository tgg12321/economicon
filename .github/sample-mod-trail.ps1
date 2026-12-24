# SPDX-License-Identifier: AGPL-3.0-only
#
# The sample C# mod's own cross-machine file: the committed sample built the way a modder builds it, its
# scenario played, and what every machine of the run must agree on written out as lines
# (work/m6-sample-mod/goal.md, *Done when*, "the same state hash ... on all three systems in CI").
#
# It is the one pack of this repository whose assembly a machine compiles for itself. So the build is part of
# what is proved: the sample is copied out of the checkout into -Folder, restored from -Sources alone, and
# built there, with nothing of this repository above it and nothing in it reaching back in. A system the mod
# does not build on fails here.
#
#   pwsh -NoProfile -File .github/sample-mod-trail.ps1 -Econ <the built econ.dll>
#     -Sources <feed,feed> -Folder <a folder outside the checkout> -Out <file>
#
# The lines, in the order they are written:
#
#   samplemod:content pack=<id>/<version> ... 0x<16 hex>
#   samplemod:tick <tick> <16 hex>          (one per tick of the run, oldest first)
#
# The content line carries the packs of the load with their versions and, as its last field, the hash over the
# canonical form of every resolved def - and deliberately not the whole content fingerprint. That number folds
# in the bytes of every assembly the packs brought, and two builds of one source do not share those: measured
# on one machine, the same sample built in two folders gave assemblies hashed a83f3aa1ce8ca57b and
# 74ef7309bbff49ef and so fingerprints 0x1E8E7BA491406561 and 0xE60FE55CEB6810D4, while the content hash was
# 0xA5712AEC575D75A6 for both (work/m6-sample-mod/progress.md, T6). That the same assembly *file* gives the
# same fingerprint on every machine is proved over a committed pack instead, by .github/sample-fingerprints.ps1.
#
# The tick lines are the state the world reached at every tick, which is what the mod's code actually decides
# and what every machine must reach alike. The scenario is the one the mod's own tests play - the base pack
# and the mod's pack, seed 1, twelve ticks, a checkpoint every tick - so a CI run and a run on a developer's
# PC can be read against each other.
#
# Exit code 0 = the file was written, 1 = the build, the run or a read failed and nothing was written: half a
# file would be compared as happily as a whole one.

[CmdletBinding()]
param(
    # The econ this run is judging, as the assembly `dotnet` is given.
    [Parameter(Mandatory)][string]$Econ,
    # The NuGet sources the mod's restore may use, comma separated: folders, URLs, or both. One string and not
    # an array, because pwsh -File hands a script every argument as one string.
    [Parameter(Mandatory)][string]$Sources,
    # Where the sample is copied to and built. Outside the checkout: a project under this repository would
    # read its build settings, and a modder's folder has none of them.
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][string]$Out
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says which step failed, with its exit code and what the program printed, which is
# more use in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The repository as found from this script and not from the working directory, so the command is the same
# whatever folder it is run from.
$repository = Split-Path -Parent $PSScriptRoot
$sample = Join-Path $repository 'samples/SampleCodeMod'
$basePack = Join-Path $repository 'samples/SampleBasePack/pack'

# The run, as the mod's own determinism tests play it (SampleCodeModScenario, SampleCodeModDeterminismTests).
$ticks = 12
$seed = 1

function Invoke-Step {
    param([string]$Name, [string]$Program, [string[]]$Arguments)

    $printed = & $Program @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "'$Name' exited $LASTEXITCODE : $($printed -join [System.Environment]::NewLine)"
    }

    return $printed
}

# The committed sample as a modder would have it: its own files, and none of the output of a build that may
# have been run on it in the checkout.
function Copy-Sample {
    param([string]$Destination)

    $skipped = [System.IO.Path]::DirectorySeparatorChar
    foreach ($file in Get-ChildItem -LiteralPath $sample -File -Recurse) {
        $relative = [System.IO.Path]::GetRelativePath($sample, $file.FullName)
        if ($relative -like "bin$skipped*" -or $relative -like "obj$skipped*") {
            continue
        }

        $copy = Join-Path $Destination $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $copy
    }
}

# The restore settings the copy is given: the sources it was handed and nothing else, its own package folder,
# and no fallback folder - a fallback NuGet reads before any source, so a pack of the same version left in the
# machine's cache by an earlier run would shadow the feed in silence.
function Write-RestoreSettings {
    param([string]$Path)

    $named = @($Sources -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($named.Count -eq 0) {
        throw "-Sources named no NuGet source: '$Sources'"
    }

    $lines = foreach ($source in $named) {
        '    <add key="source{0}" value="{1}" />' -f ([array]::IndexOf($named, $source)), $source
    }

    Set-Content -LiteralPath $Path -Encoding utf8 -Value @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value="packages" />
  </config>
  <packageSources>
    <clear />
$($lines -join "`n")
  </packageSources>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
"@
}

# The scenario the built pack is played by, beside the pack rather than committed: the pack's path is only
# known once the build has laid it out (work/m6-sample-mod/questions.md, A2). Forward slashes, which Windows
# reads as well as JSON does.
function Write-Scenario {
    param([string]$Path, [string]$ModPack)

    $packs = @($basePack, $ModPack) | ForEach-Object { '"{0}"' -f $_.Replace('\', '/') }
    Set-Content -LiteralPath $Path -Encoding utf8 -Value @"
{
  "formatVersion": 3,
  "name": "sample:code-mod",
  "modules": [
    { "id": "engine:defs", "version": "1.0.0" },
    { "id": "sample:base", "version": "1.0.0" },
    { "id": "sample.code:tally", "version": "1.0.0" }
  ],
  "packs": [$($packs -join ', ')],
  "seed": $seed,
  "ticks": $ticks,
  "settings": { "checkpointInterval": 1 }
}
"@
}

# The packs of the load with their versions, and the content hash as the line's last field - the shape the
# pack-rules lines write a hash in, which is how compare-trails.ps1 finds the number on a line that carries
# no fingerprint of its own.
function Get-ContentLine {
    param([string]$ModPack)

    $validated = Invoke-Step -Name 'econ content validate' -Program 'dotnet' -Arguments @(
        $Econ, 'content', 'validate', $basePack, $ModPack, '--json') | ConvertFrom-Json

    $fingerprint = $validated.fingerprint
    if (-not $fingerprint -or -not $fingerprint.contentHash) {
        throw "The content check took no content hash over '$ModPack': $($validated | ConvertTo-Json -Depth 9)"
    }

    $packs = foreach ($pack in $fingerprint.packs) { "pack=$($pack.id)/$($pack.version)" }
    return "$([string]::Join(' ', @('samplemod:content') + $packs)) $($fingerprint.contentHash)"
}

# Every tick of the run as the report recorded it, in the order the run hashed them. A run whose report held
# fewer ticks than it was asked for would compare equal to another such run, so the count is checked here.
function Get-TickLines {
    param([string]$Report)

    $trail = (Get-Content -LiteralPath $Report -Raw | ConvertFrom-Json).hashTrail
    if ($trail.Count -ne $ticks) {
        throw "The run hashed $($trail.Count) ticks of $ticks. A short trail would compare equal to another short trail."
    }

    return @(foreach ($entry in $trail) { "samplemod:tick $($entry.tick) $($entry.hash)" })
}

# Rooted before anything is written into it: the scenario names the pack folder, and a scenario file reads a
# relative path as relative to itself (src/Economicon.Cli/ScenarioFile.cs), not to the folder the script ran in.
$Folder = [System.IO.Path]::GetFullPath($Folder, $PWD.Path)

New-Item -ItemType Directory -Force -Path $Folder | Out-Null
$modFolder = Join-Path $Folder 'SampleCodeMod'
Copy-Sample -Destination $modFolder
Write-RestoreSettings -Path (Join-Path $Folder 'NuGet.config')

$project = Join-Path $modFolder 'SampleCodeMod.csproj'
Invoke-Step -Name 'dotnet build of the sample mod' -Program 'dotnet' -Arguments @(
    'build', $project, '-c', 'Release', '--nologo')

# Where the package's build step lays the pack: beside the assembly.
$modPack = Join-Path $modFolder 'bin/Release/net10.0/pack'
if (-not (Test-Path -LiteralPath $modPack)) {
    throw "The build of '$project' laid out no pack at '$modPack'."
}

$scenario = Join-Path $Folder 'scenario.json'
Write-Scenario -Path $scenario -ModPack $modPack
$runs = Join-Path $Folder 'runs'
Invoke-Step -Name 'econ run of the sample mod' -Program 'dotnet' -Arguments @(
    $Econ, 'run', $scenario, '--runs', $runs, '--json')

$report = Get-ChildItem -LiteralPath $runs -File -Recurse -Filter 'report.json'
if ($report.Count -ne 1) {
    throw "The run left $($report.Count) reports under '$runs'; it leaves one."
}

# Every line is taken before any is written, so a step that fails leaves no half-written file behind.
$lines = @(Get-ContentLine -ModPack $modPack) + (Get-TickLines -Report $report[0].FullName)

# Line feeds and no byte order mark: this file is compared byte for byte between Windows, Linux and macOS, so
# this machine's newline would read as a difference between platforms.
$path = [System.IO.Path]::GetFullPath($Out, $PWD.Path)
[System.IO.File]::AppendAllText($path, ($lines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))

$lines
exit 0
