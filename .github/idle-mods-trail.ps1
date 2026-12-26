# SPDX-License-Identifier: AGPL-3.0-only
#
# What the idle game prints when its two sample mods run together, as lines a comparison between machines can
# stop on. The scenario is the one the C# mod ships beside its pack
# (samples/IdleGameCodeMod/both-mods.json), naming the game's pack, the data mod and the C# mod by paths
# relative to itself, so the file that runs here is the file the mod's folder holds
# (work/m7-idle-mods/goal.md, *Done when*, "Together").
#
# The C# mod is built and installed by .github/idle-code-mod.ps1, which every job that needs the mod as a
# player would have it goes through: the committed folders copied out, the engine restored from a feed this
# checkout's own packages make, the half that draws built, and nothing else. This lays the game's pack and the
# data mod's out beside what that installed, under the folder names the scenario's own relative paths resolve
# against.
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

# The folder the C# mod is installed under, which is the folder its shipped scenario sits in and names the
# other packs relative to. The build script installs it under the same name.
$modFolder = 'IdleGameCodeMod'

# The three mods installed side by side: what the shipped scenario's own relative paths resolve against. The
# game and the data mod keep the folder names they are committed under; the C# mod's packs are installed by
# the script every job builds it through, under the folder the scenario sits in, which is the folder the
# scenario names its own pack relative to.
$install = Join-Path $Work 'install'
Remove-Item -LiteralPath $install -Recurse -Force -ErrorAction SilentlyContinue

& (Join-Path $PSScriptRoot 'idle-code-mod.ps1') -Work $Work -Into $install -Configuration $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "Building and installing the C# mod exited $LASTEXITCODE."
}

foreach ($pack in @(
        @{ From = Join-Path $samples 'IdleGame/pack'; To = 'IdleGame/pack' }
        @{ From = Join-Path $samples 'IdleGameMod/pack'; To = 'IdleGameMod/pack' })) {
    $to = Join-Path $install $pack.To
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    # -Path and not -LiteralPath: the wildcard copies the folder's contents into $to, and -LiteralPath would
    # read the asterisk as part of a name.
    Copy-Item -Path (Join-Path $pack.From '*') -Destination $to -Recurse -Force
}

# The scenario itself, copied byte for byte beside the pack it names: the file that runs is the committed one.
$scenario = Join-Path $install "$modFolder/both-mods.json"
Copy-Item -LiteralPath (Join-Path $samples "$modFolder/both-mods.json") -Destination $scenario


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
