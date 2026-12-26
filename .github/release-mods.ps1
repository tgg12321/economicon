# SPDX-License-Identifier: AGPL-3.0-only
#
# Installs the idle game's two sample mods into the mods folder of an unpacked release build, so that the
# build can be started as a player who installed them has it (work/m7-release-build/goal.md, *Mods work in
# it*). The build itself is untouched: a mod lives beside the program and nothing of the download changes
# when one arrives.
#
#   pwsh -NoProfile -File .github/release-mods.ps1 -Build <unpacked build> -Work <a scratch folder>
#     [-Configuration Release] [-Feed <folder>...]
#
# What it installs, under <build>/mods:
#
#   IdleGameMod/pack           the data mod, as it is committed
#   IdleGameMod/screens        the second pack of the data mod, the screen it restyles
#   IdleGameCodeMod/pack       the C# mod's pack, which .github/idle-code-mod.ps1 builds from the kit
#   IdleGameCodeMod/screens    the C# mod's second pack, the screen it adds
#
# Exit code 0 = every pack is installed, 1 = the C# mod could not be built or a pack could not be copied.

[CmdletBinding()]
param(
    # The folder the archive was expanded into, which holds the program a player starts.
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Work,
    [string]$Configuration = 'Release',
    # Folders to restore the C# mod's one package from, for a caller that has already packed this
    # checkout's packages. Left out, they are packed by the script below.
    [string[]]$Feed = @()
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$Build = [System.IO.Path]::GetFullPath($Build, $PWD.Path)
$repository = Split-Path -Parent $PSScriptRoot
$samples = Join-Path $repository 'samples'

if (-not (Test-Path -LiteralPath $Build -PathType Container)) {
    Write-Host "No mods were installed: there is no folder at '$Build' holding a build."
    exit 1
}

# The folder a player makes beside the program, under the one name every game on this engine reads
# (src/Economicon.Content/InstalledMods.cs). A folder already there is removed first, so a job that installs
# twice installs into an empty folder rather than over what an earlier run left.
$mods = Join-Path $Build 'mods'
Remove-Item -LiteralPath $mods -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $mods | Out-Null

# The data mod, which is files alone: both its packs as they are committed, under the folder it is committed
# as, because a mod's folder name is a player's business and not the game's.
foreach ($pack in @(
        @{ From = Join-Path $samples 'IdleGameMod/pack'; To = 'IdleGameMod/pack' }
        @{ From = Join-Path $samples 'IdleGameMod/screens'; To = 'IdleGameMod/screens' })) {
    $to = Join-Path $mods $pack.To
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    # -Path and not -LiteralPath: the wildcard copies the folder's contents into $to, and -LiteralPath would
    # read the asterisk as part of a name.
    Copy-Item -Path (Join-Path $pack.From '*') -Destination $to -Recurse -Force
}

# The C# mod, built from the kit alone by the one script every job builds it through.
# Splatted as a hashtable, because a list handed through as two arguments would bind the second one
# positionally and the script takes no positional parameter.
$feedArgument = if ($Feed.Count -gt 0) { @{ Feed = $Feed } } else { @{} }
& (Join-Path $PSScriptRoot 'idle-code-mod.ps1') -Work $Work -Into $mods -Configuration $Configuration @feedArgument
if ($LASTEXITCODE -ne 0) {
    Write-Host "No mods were installed: building the C# mod exited $LASTEXITCODE."
    exit 1
}

# Every pack that must be there for the build to be started as a player with both mods has it: a copy that
# silently reached nowhere would leave the start below reporting the game alone and passing.
$missing = @(
    'IdleGameMod/pack', 'IdleGameMod/screens', 'IdleGameCodeMod/pack', 'IdleGameCodeMod/screens' |
        Where-Object { -not (Test-Path -LiteralPath (Join-Path $mods "$_/pack.json") -PathType Leaf) })
if ($missing.Count -gt 0) {
    Write-Host "These mods were not installed into '$mods': $($missing -join ', ')."
    exit 1
}

Write-Host "Both of the idle game's mods are installed in $mods."
exit 0
