# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's comparison of one sample screen capture with the reference committed for the machine that drew it
# (work/m5-sample-screen/goal.md, T7). The machine names its own reference: system, architecture and size
# case, the same words .github/sample-screen-capture.ps1 names the capture it compares, so no run can be
# held against a picture another system drew.
#
# The comparison is `econ compare-pictures`, which decodes both pictures and holds them to exact pixel
# equality with no tolerance - the rule and the tolerance the sample scene's references are compared at
# (work/m4-sample-ci/progress.md, T2), unchanged and not raised for this screen. Nothing here compares
# anything itself.
#
#   pwsh -NoProfile -File .github/sample-screen-comparison.ps1 -Econ dotnet -Assembly <the built econ.dll> -Case fullhd -Captures <folder>
#   pwsh -NoProfile -File .github/sample-screen-comparison.ps1 -Econ <the published econ> -Case ultrahd -Captures <folder>
#
# What it leaves in -Captures, beside the capture it compared, so the case's own upload carries them:
#
#   screen-<system>-<architecture>-<case>.comparison.json   the report: both pictures, the rule, the
#                                                           measured difference and the verdict
#   screen-<system>-<architecture>-<case>.difference.png    the per-channel difference, written only where
#                                                           the pictures differ at all
#
# A capture of a named build carries that word before the case, and so do the two files written beside it;
# the reference it is held to never does, there being one picture per machine and case.
#
# Anything of those two names an earlier comparison left behind is removed before the run, so a capture that
# matches is never uploaded beside an older run's difference picture.
#
# The references are read and never written: this script writes nothing into -References, and a reference
# picture changes only as a commit with a reason.
#
# Exit code 0 = the capture is the reference's picture, 1 = it is not, or no comparison could be made (a
# reference nobody committed, a picture that cannot be read, a capture that was never written).

[CmdletBinding()]
param(
    # The engine CLI: the runtime for a regular build, with -Assembly naming its econ.dll, or the published
    # binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$Assembly,

    [Parameter(Mandatory)][ValidateSet('fullhd', 'quadhd', 'ultrahd', 'playerscaled', 'modded', 'codemod')][string]$Case,

    # Which build drew the capture, as .github/sample-screen-capture.ps1 marked it: the regular runtime
    # passes none, the published binary passes 'aot'. It names the capture and the two files written beside
    # it, and never the reference, which is one picture per machine and case however the sample was built.
    [ValidatePattern('^[a-z0-9]+$')][string]$Build,

    # Where .github/sample-screen-capture.ps1 left this machine's capture, and where the report and the
    # difference picture are left beside it.
    [Parameter(Mandatory)][string]$Captures,

    # The committed references, one per system, architecture and case. The tests of this script point it at
    # references of their own.
    [string]$References = (Join-Path $PSScriptRoot 'sample-screen-references')
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what the comparison found with its exit code and the comparator's own message,
# which is more use in a CI log than the runtime's.
$PSNativeCommandUseErrorActionPreference = $false

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$name = "screen-$system-$architecture-$Case"
$captured = if ($Build) { "screen-$system-$architecture-$Build-$Case" } else { $name }

$reference = Join-Path $References "$name.png"
$actual = Join-Path $Captures "$captured.png"
$reportedTo = Join-Path $Captures "$captured.comparison.json"
$difference = Join-Path $Captures "$captured.difference.png"

foreach ($stale in @($reportedTo, $difference)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Force }
}

# What comes before the verb: the assembly for a regular build, nothing for the published binary. Held as an
# array, because a splatted string is read a character at a time.
$beforeTheVerb = @()
if ($Assembly) { $beforeTheVerb = @($Assembly) }

$line = $beforeTheVerb + @(
    'compare-pictures', $reference, $actual
    '--json'
    '--difference', $difference
)

# Start-Process is not used: its argument list is joined into one string, and ProcessStartInfo.ArgumentList
# escapes each argument for the platform it is on, which a picture's path has to rely on.
$start = [System.Diagnostics.ProcessStartInfo]::new()
$start.FileName = $Econ
foreach ($argument in $line) { $start.ArgumentList.Add("$argument") }
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.UseShellExecute = $false

$run = [System.Diagnostics.Process]::Start($start)

# Both streams are read before the wait: a run that fills a pipe while nothing drains it stops there.
$printing = $run.StandardOutput.ReadToEndAsync()
$complaining = $run.StandardError.ReadToEndAsync()
$run.WaitForExit()

$printed = $printing.GetAwaiter().GetResult()
$complained = $complaining.GetAwaiter().GetResult()

# The report is the comparator's own JSON, written only where there is one: a comparison that could not be
# made writes no report rather than an empty file a download would read as one.
if ($printed) { Set-Content -LiteralPath $reportedTo -Value $printed -NoNewline }

$comparison = $null
try {
    $comparison = $printed | ConvertFrom-Json
}
catch {
    $comparison = $null
}

if ($comparison) {
    "$captured  $($comparison.verdict) against $reference"
    "  rule: $($comparison.metric), tolerance $($comparison.tolerancePerChannel) per channel"
    "  measured: $($comparison.pixelsDiffering) of $($comparison.pixelsCompared) pixels differ, largest channel difference $($comparison.largestChannelDifference)"
    if ($comparison.differencePicture) {
        "  the difference is drawn in $($comparison.differencePicture)"
    }
}

if ($complained) {
    "  the comparison complained: $complained"
}

if ($run.ExitCode -eq 0) {
    "  held: $actual is the picture committed for this machine"
    exit 0
}

''
"The $Case sample screen is not the picture committed for this machine:"
"  reference $reference"
"  rendered  $actual"
if ($comparison) { "  the report is in $reportedTo" }
exit 1
