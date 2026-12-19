# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's content check of the packs the engine ships: the sample base pack on its own, and the same pack with
# the sample data mod over it (work/m3-acceptance/goal.md, *Done when*, "Samples validated in CI"). The
# fingerprint comparison runs the same two loads for their numbers alone; this step is what reads the rest of
# what they printed, so a load that stopped checking the defs, lost a pack's place in the load order or came
# back without a fingerprint part is red here instead of going unseen.
#
# Each load is one documented econ command anybody can run by hand, in this checkout, on any machine:
#
#   econ content validate samples/SampleBasePack/pack --json
#   econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
#
# A load holds when econ exits 0 and what it printed says all of:
#
#   - no content error, and the load itself sound;
#   - the defs were checked rather than only the manifests read, with at least one def carrying the pack,
#     file and line its fields came from;
#   - one pack listed per pack folder it was given, each with the reason it sits where it does, and every
#     pack that follows another listed after that one;
#   - a fingerprint with its pack, module and content-hash parts.
#
#   pwsh -NoProfile -File .github/sample-validation.ps1 -Econ dotnet -Assembly <the built econ>
#   pwsh -NoProfile -File .github/sample-validation.ps1 -Econ <the native econ>
#
# Exit code 0 = both loads hold, 1 = a load could not be run or one of them does not hold, with every problem
# of every load that ran named.

[CmdletBinding()]
param(
    # The build to ask: the runtime for a regular build, with -Assembly naming its econ, or the native
    # binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$Assembly
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says which load failed, with its exit code and what econ printed, which is more
# use in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# What comes before the verb: the assembly for a regular build, nothing for the native binary. Held as an
# array, because a splatted string is read a character at a time. Assigned in two steps, because an `if` whose
# branch is an empty array has no value at all, and splatting the $null that leaves passes one empty argument
# to anything but a native command.
$beforeTheVerb = @()
if ($Assembly) { $beforeTheVerb = @($Assembly) }

# The packs as they lie in this checkout, found from this script and not from the working directory, so the
# command is the same whatever folder it is run from.
$repository = Split-Path -Parent $PSScriptRoot
$basePack = Join-Path $repository 'samples/SampleBasePack/pack'
$dataMod = Join-Path $repository 'samples/SampleDataMod/pack'

# One load's report, or nothing at all: a build that exited red, or printed something that is not a report,
# has told us nothing about the packs and the step stops there.
function Get-LoadReport {
    param([string]$Name, [string[]]$Packs)

    $printed = & $Econ @beforeTheVerb content validate @Packs --json
    if ($LASTEXITCODE -ne 0) {
        throw "'$Name' exited $LASTEXITCODE over $($Packs -join ' '): $printed"
    }

    $report = $printed | ConvertFrom-Json
    if (-not $report) {
        throw "'$Name' printed no report over $($Packs -join ' '): $printed"
    }

    return $report
}

# What the load said, for the log: the packs in the order they load and why each is there, what was checked,
# and the fingerprint with the three parts it was folded from, in the shape ContentTrail writes the engine's
# own lines in.
function Show-LoadReport {
    param([string]$Name, [string[]]$Packs, $Report)

    "$Name over $($Packs -join ' ')"
    foreach ($pack in @($Report.packs.shown)) {
        $follows = if ($pack.follows) { " after $($pack.follows)" } else { '' }
        $code = if ($pack.carriesCode) { ', carries code' } else { '' }
        "  pack $($pack.id)/$($pack.version)  $($pack.reason)$follows$code"
    }

    $checked = if ($Report.defsChecked) { 'defs checked' } else { 'defs NOT checked' }
    "  $checked, $($Report.engineDefs.total) engine defs, $($Report.errors.total) content errors"

    $pieces = [System.Collections.Generic.List[string]]::new()
    $pieces.Add("value=$($Report.fingerprint.value)")
    foreach ($pack in $Report.fingerprint.packs) { $pieces.Add("pack=$($pack.id)/$($pack.version)") }
    foreach ($module in $Report.fingerprint.modules) { $pieces.Add("module=$($module.id)/$($module.version)") }
    $pieces.Add("hash=$($Report.fingerprint.contentHash)")
    "  fingerprint $($pieces -join ' ')"
}

# Everything the load was supposed to say and did not. All of them, not the first: a CI log that names one
# problem per run takes one run per problem to read.
function Get-LoadProblems {
    param([string]$Name, [string[]]$Packs, $Report)

    $found = [System.Collections.Generic.List[string]]::new()

    if (-not $Report.ok) {
        $found.Add("$Name did not load.")
    }

    if ($Report.errors.total -ne 0) {
        $shown = @($Report.errors.shown | ForEach-Object { $_ | ConvertTo-Json -Compress -Depth 6 })
        $found.Add("$Name reported $($Report.errors.total) content errors: $($shown -join ' ')")
    }

    if (-not $Report.defsChecked) {
        $found.Add("$Name read the manifests without checking the defs.")
    }

    # A def whose fields carry where they came from is what says a def file was parsed and bound, rather than
    # a manifest opened and the rest taken on trust.
    $traced = @($Report.engineDefs.shown | Where-Object { $_.pack -and $_.file -and $_.line })
    if ($traced.Count -eq 0) {
        $found.Add("$Name listed no def with its pack, file and line.")
    }

    # Not $packs: PowerShell tells no variable from another by case, and this function's $Packs is the pack
    # folders it was given.
    $listed = @($Report.packs.shown)
    if ($Report.packs.total -ne $Packs.Count -or $Report.packs.skipped -ne 0 -or $listed.Count -ne $Packs.Count) {
        $found.Add(
            "$Name pack folders given: $($Packs.Count); packs listed: $($Report.packs.total), " +
            "shown: $($listed.Count), skipped: $($Report.packs.skipped).")
    }

    $order = @($listed | ForEach-Object { $_.id })
    foreach ($pack in $listed) {
        if (-not $pack.reason) {
            $found.Add("$Name lists $($pack.id) with no reason for its place in the load order.")
        }

        if (-not $pack.follows) {
            continue
        }

        $follows = [Array]::IndexOf($order, $pack.follows)
        if ($follows -lt 0) {
            $found.Add("$Name lists $($pack.id) as loading after $($pack.follows), which it does not list.")
        }
        elseif ($follows -ge [Array]::IndexOf($order, $pack.id)) {
            $found.Add("$Name lists $($pack.id) before $($pack.follows), which it says it loads after.")
        }
    }

    if (-not $Report.fingerprint.value) {
        $found.Add("$Name took no fingerprint.")
        return $found
    }

    if (-not $Report.fingerprint.packs) { $found.Add("$Name took a fingerprint with no pack in it.") }
    if (-not $Report.fingerprint.modules) { $found.Add("$Name took a fingerprint with no module in it.") }
    if (-not $Report.fingerprint.contentHash) { $found.Add("$Name took a fingerprint with no content hash in it.") }

    return $found
}

$loads = @(
    @{ Name = 'samples:base-pack'; Packs = @($basePack) }
    @{ Name = 'samples:base-pack-and-data-mod'; Packs = @($basePack, $dataMod) }
)

$problems = [System.Collections.Generic.List[string]]::new()
foreach ($load in $loads) {
    $report = Get-LoadReport -Name $load.Name -Packs $load.Packs
    Show-LoadReport -Name $load.Name -Packs $load.Packs -Report $report
    $problems.AddRange([string[]]@(Get-LoadProblems -Name $load.Name -Packs $load.Packs -Report $report))
}

if ($problems.Count -eq 0) {
    ''
    'Both loads hold: no content error, the defs checked, the packs in load order with the reason for each place, and a whole fingerprint.'
    exit 0
}

''
'The shipped packs do not validate:'
$problems | ForEach-Object { "  $_" }
exit 1
