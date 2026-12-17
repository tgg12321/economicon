# SPDX-License-Identifier: AGPL-3.0-only
#
# The two lines of the cross-machine fingerprint file that are the engine's shipped sample content:
# the sample base pack on its own, and the same pack with the sample data mod over it
# (work/m3-fingerprint/goal.md, *Done when*, "The same fingerprint on every machine"). Appended to the file
# `econ hash-trail content` wrote, so one artifact per machine carries both the generated fixtures and the
# shipped packs and the comparing job needs no second download.
#
# Each line is one documented econ command anybody can run by hand, in this checkout, on any machine:
#
#   econ content validate samples/SampleBasePack/pack --json
#   econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
#
# The line carries the fingerprint first and then the packs, the modules and the content hash it was folded
# from, in the shape ContentTrail writes the engine's own lines in: a comparison that stops on one of these
# lines reads which of the three parts moved.
#
#   pwsh -NoProfile -File .github/sample-fingerprints.ps1 -Econ dotnet -Assembly <the built econ> -Out <file>
#   pwsh -NoProfile -File .github/sample-fingerprints.ps1 -Econ <the native econ> -Out <file>
#
# Exit code 0 = both lines were appended, 1 = a load failed or printed no fingerprint, and nothing was
# appended: half a file would be compared as happily as a whole one.

[CmdletBinding()]
param(
    # The build to ask: the runtime for a regular build, with -Assembly naming its econ, or the native
    # binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$Assembly,
    [Parameter(Mandatory)][string]$Out
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says which load failed, with its exit code and what econ printed, which is more
# use in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The packs as they lie in this checkout, found from this script and not from the working directory, so the
# command is the same whatever folder it is run from.
# What comes before the verb: the assembly for a regular build, nothing for the native binary. Held as an
# array, because PowerShell unwraps a one-element array a statement produced and a splatted string is read
# a character at a time.
[string[]]$beforeTheVerb = if ($Assembly) { @($Assembly) } else { @() }

$repository = Split-Path -Parent $PSScriptRoot
$basePack = Join-Path $repository 'samples/SampleBasePack/pack'
$dataMod = Join-Path $repository 'samples/SampleDataMod/pack'

# One load's line: the name it is compared under, then the fingerprint and the three parts it is made of.
function Get-FingerprintLine {
    param([string]$Name, [string[]]$Packs)

    $printed = & $Econ @beforeTheVerb content validate @Packs --json
    if ($LASTEXITCODE -ne 0) {
        throw "'$Name' exited $LASTEXITCODE over $($Packs -join ' '): $printed"
    }

    $fingerprint = ($printed | ConvertFrom-Json).fingerprint
    if (-not $fingerprint -or -not $fingerprint.value) {
        throw "'$Name' took no fingerprint over $($Packs -join ' '): $printed"
    }

    $pieces = [System.Collections.Generic.List[string]]::new()
    $pieces.Add("value=$($fingerprint.value)")
    foreach ($pack in $fingerprint.packs) { $pieces.Add("pack=$($pack.id)/$($pack.version)") }
    foreach ($module in $fingerprint.modules) { $pieces.Add("module=$($module.id)/$($module.version)") }
    $pieces.Add("hash=$($fingerprint.contentHash)")

    return "$Name $($pieces -join ' ')"
}

# Both lines are taken before either is written, so a load that fails leaves the file as it was.
$lines = @(
    Get-FingerprintLine -Name 'samples:base-pack' -Packs @($basePack)
    Get-FingerprintLine -Name 'samples:base-pack-and-data-mod' -Packs @($basePack, $dataMod)
)

# Line feeds and no byte order mark, as the trail writes its own lines: this file is compared byte for byte
# between Windows, Linux and macOS, so this machine's newline would read as a difference between platforms.
$text = ($lines -join "`n") + "`n"
$file = [System.IO.Path]::GetFullPath($Out, $PWD.Path)
[System.IO.File]::AppendAllText($file, $text, [System.Text.UTF8Encoding]::new($false))

$lines
exit 0
