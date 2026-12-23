# SPDX-License-Identifier: AGPL-3.0-only
#
# The lines of the cross-machine fingerprint files that come from pack folders committed in this checkout.
# Appended to the file `econ hash-trail content` wrote, so one artifact per machine carries both the
# generated fixtures and the committed packs and the comparing job needs no second download.
#
# -Out, written by every build: the engine's shipped sample content (work/m3-fingerprint/goal.md, *Done
# when*, "The same fingerprint on every machine").
#
#   econ content validate samples/SampleBasePack/pack --json
#   econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
#
# -CodeOut, written only by a build that loads mod code: the one committed pack that carries a mod's
# assembly (work/m6-code-fingerprint/goal.md, *Done when*, "The same file gives the same fingerprint"). It
# is a file of its own because the build games ship as refuses a pack that carries code at all, so the
# native build has no line to write here and cannot be compared over one.
#
#   econ content validate testmods/packs/testpack-rebuilt-code --json
#   econ content code testmods/packs/testpack-rebuilt-code --json
#
# Every line carries the fingerprint first and then the packs, the modules and the content hash it was
# folded from, in the shape ContentTrail writes the engine's own lines in: a comparison that stops on one of
# these lines reads which of the three parts moved. The code pack's line carries a fourth part, the hash of
# every file of it whose bytes became an assembly, so a machine that hashed that file differently is named
# by the file rather than only by the whole number.
#
#   pwsh -NoProfile -File .github/sample-fingerprints.ps1 -Econ dotnet -Assembly <the built econ> -Out <file> -CodeOut <file>
#   pwsh -NoProfile -File .github/sample-fingerprints.ps1 -Econ <the native econ> -Out <file>
#
# Exit code 0 = every line was appended, 1 = a load failed or printed no fingerprint, and nothing was
# appended: half a file would be compared as happily as a whole one.

[CmdletBinding()]
param(
    # The build to ask: the runtime for a regular build, with -Assembly naming its econ, or the native
    # binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$Assembly,
    [Parameter(Mandatory)][string]$Out,
    # Where the code pack's line goes. Left out by a build that loads no mod code, which then reads no pack
    # that carries any.
    [string]$CodeOut = ''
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
$codePack = Join-Path $repository 'testmods/packs/testpack-rebuilt-code'

# What one verb printed as JSON, or a throw naming the load that failed: a machine that could not read the
# packs stops the job rather than sending half a file to the comparison.
function Read-PackJson {
    param([string]$Name, [string]$Verb, [string[]]$Packs)

    $printed = & $Econ @beforeTheVerb content $Verb @Packs --json
    if ($LASTEXITCODE -ne 0) {
        throw "'$Name' exited $LASTEXITCODE over $($Packs -join ' '): $printed"
    }

    return $printed | ConvertFrom-Json
}

# One load's line: the name it is compared under, then the fingerprint and the three parts it is made of,
# and for a pack that carries code the hash of every file of it whose bytes became an assembly.
function Get-FingerprintLine {
    param([string]$Name, [string[]]$Packs, [switch]$AndItsCode)

    $validated = Read-PackJson -Name $Name -Verb 'validate' -Packs $Packs
    $fingerprint = $validated.fingerprint
    if (-not $fingerprint -or -not $fingerprint.value) {
        throw "'$Name' took no fingerprint over $($Packs -join ' '): $($validated | ConvertTo-Json -Depth 9)"
    }

    $pieces = [System.Collections.Generic.List[string]]::new()
    $pieces.Add("value=$($fingerprint.value)")
    foreach ($pack in $fingerprint.packs) { $pieces.Add("pack=$($pack.id)/$($pack.version)") }
    foreach ($module in $fingerprint.modules) { $pieces.Add("module=$($module.id)/$($module.version)") }
    $pieces.Add("hash=$($fingerprint.contentHash)")
    if ($AndItsCode) {
        foreach ($piece in (Get-CodePieces -Name $Name -Packs $Packs)) { $pieces.Add($piece) }
    }

    return "$Name $($pieces -join ' ')"
}

# The code part of that same load, by file: the hash the fingerprint above folded in, spelled out so a
# comparison that stops on this line names the file whose bytes differ. A pack that carries no code would
# give none, which is why only the code pack's line asks for them.
function Get-CodePieces {
    param([string]$Name, [string[]]$Packs)

    $code = (Read-PackJson -Name $Name -Verb 'code' -Packs $Packs).code
    $pieces = [System.Collections.Generic.List[string]]::new()
    foreach ($pack in $code.shown) {
        # A page of the files instead of all of them would compare a part of the code as if it were the whole.
        if ($pack.hashed.total -ne $pack.hashed.shown.Count) {
            throw "'$Name' hashed $($pack.hashed.total) files of '$($pack.id)' and showed $($pack.hashed.shown.Count)"
        }

        foreach ($file in $pack.hashed.shown) { $pieces.Add("code=$($pack.id)/$($file.path)/$($file.hash)") }
    }

    if ($pieces.Count -eq 0) {
        throw "'$Name' read no code out of $($Packs -join ' '): $($code | ConvertTo-Json -Depth 9)"
    }

    return $pieces
}

# Every line is taken before any is written, so a load that fails leaves both files as they were.
$lines = @(
    Get-FingerprintLine -Name 'samples:base-pack' -Packs @($basePack)
    Get-FingerprintLine -Name 'samples:base-pack-and-data-mod' -Packs @($basePack, $dataMod)
)
[string[]]$codeLines = if ($CodeOut) {
    @(Get-FingerprintLine -Name 'testmods:code-pack' -Packs @($codePack) -AndItsCode)
} else {
    @()
}

# Line feeds and no byte order mark, as the trail writes its own lines: these files are compared byte for
# byte between Windows, Linux and macOS, so this machine's newline would read as a difference between
# platforms.
function Add-Lines {
    param([string]$File, [string[]]$Lines)

    $text = ($Lines -join "`n") + "`n"
    $path = [System.IO.Path]::GetFullPath($File, $PWD.Path)
    [System.IO.File]::AppendAllText($path, $text, [System.Text.UTF8Encoding]::new($false))
}

Add-Lines -File $Out -Lines $lines
if ($CodeOut) { Add-Lines -File $CodeOut -Lines $codeLines }

$lines + $codeLines
exit 0
