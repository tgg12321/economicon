# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's check that the build games ship as drew and reported the same sample screen as the regular runtime
# (work/m5-sample-screen/goal.md, T10). Both captures are of one size case, taken on one machine in one run
# by .github/sample-screen-capture.ps1, and sit in one folder: the regular runtime's under
# screen-<system>-<architecture>-<case>, the named build's with its word before the case.
#
#   pwsh -NoProfile -File .github/sample-screen-builds.ps1 -Econ dotnet -Assembly <the built econ.dll> -Case fullhd -Build aot -Captures <folder>
#
# Two things have to agree, and a run where either does not is red:
#
#   the pictures, under the rule the committed references are compared under: `econ compare-pictures`, which
#   decodes both and holds them to exact pixel equality with no tolerance
#   (work/m4-sample-ci/progress.md, T2);
#
#   the reports the two runs printed, field by field, except where two runs of the same screen are allowed to
#   differ: how long a frame took (anything in milliseconds, and which view took longest), how much of the art
#   had loaded when the window's first picture was shown (docs/formats/late-frames.md), where on the machine the files were
#   (contentRoot, capture), how many frames the run drew before the picture was taken, and what the frame the
#   picture came out of laid out again. Everything else is compared - the screen, the packs, the widgets, the
#   scale, the tick shown, what the frame drew and what its text drawing did - so a field the sample gains
#   later is compared without this script being touched.
#
# Why those last two are not compared, measured on this screen rather than assumed: the run draws frames
# until the tick it was asked for has been published, so how many it gets through is the machine's speed
# (1,579 to 10,157 frames over seven runs of the two builds, work/m5-sample-screen/progress.md, T10), and
# whether the frame the picture came out of happened to be one that laid the screen out again follows from
# that. What that frame drew - its sprites, draw calls, passes and glyphs - was the same in every one of
# those runs, which is why it is compared and these are not.
#
# What it leaves in -Captures, beside the named build's capture, so that build's own upload carries them:
#
#   screen-<system>-<architecture>-<build>-<case>.builds.json            the picture comparison's report
#   screen-<system>-<architecture>-<build>-<case>.builds.difference.png  the per-channel difference, written
#                                                                        only where they differ
#
# Anything of those two names an earlier run left behind is removed first, so a run that agreed is never
# uploaded beside an older difference picture.
#
# Exit code 0 = the two builds drew and reported the same screen, 1 = they did not, or no comparison could be
# made (a capture one of them never wrote, a report that cannot be read).

[CmdletBinding()]
param(
    # The engine CLI: the runtime for a regular build, with -Assembly naming its econ.dll, or the published
    # binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$Assembly,

    [Parameter(Mandatory)][ValidateSet('fullhd', 'quadhd', 'ultrahd', 'playerscaled', 'modded')][string]$Case,

    # The word the capture of the other build is marked with (.github/sample-screen-capture.ps1).
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9]+$')][string]$Build,

    # Where .github/sample-screen-capture.ps1 left both builds' captures of this case.
    [Parameter(Mandatory)][string]$Captures
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what it found with its exit code and the comparator's own message, which is
# more use in a CI log than the runtime's.
$PSNativeCommandUseErrorActionPreference = $false

# What two runs of the same screen may differ in: times, where the files are, how many frames the run drew
# before its picture was taken - counted again under several names, the fence's own observation among them -
# and what the frame the picture came out of laid out again. Everything else is compared, so a new report
# field is held to agreement until someone says otherwise.
$transient = @(
    'contentRoot'
    'capture'
    'frames'
    'hostFrame'
    'submittedFrame'
    'completedFrame'
    'unfinishedFrames'
    'widgetsLaidOut'
    'glyphRunsRebuilt'
    'rowsLaidOut'
    'slowestView'
    'firstPicture'
)

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$regular = "screen-$system-$architecture-$Case"
$built = "screen-$system-$architecture-$Build-$Case"

$regularPicture = Join-Path $Captures "$regular.png"
$builtPicture = Join-Path $Captures "$built.png"
$reportedTo = Join-Path $Captures "$built.builds.json"
$difference = Join-Path $Captures "$built.builds.difference.png"

foreach ($stale in @($reportedTo, $difference)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Force }
}

$problems = [System.Collections.Generic.List[string]]::new()

# One line per field of a report, named by its path, leaving out what two runs may differ in. A report is a
# tree: the host's, the interface's and the text's reports are nested whole inside it, and the passes of a
# frame are an array, whose index is part of the path so the order they ran in is compared too.
function Get-ReportedFields {
    param($Reported, [string]$Path)

    if ($null -eq $Reported) { return @("$Path = null") }

    if ($Reported -is [System.Management.Automation.PSCustomObject]) {
        $fields = @()
        foreach ($field in $Reported.PSObject.Properties) {
            if ($transient -contains $field.Name -or $field.Name.EndsWith('Milliseconds', 'Ordinal')) { continue }
            $fields += Get-ReportedFields -Reported $field.Value -Path "$Path.$($field.Name)"
        }

        return $fields
    }

    if ($Reported -is [System.Collections.IEnumerable] -and $Reported -isnot [string]) {
        $fields = @()
        $at = 0
        foreach ($item in $Reported) {
            $fields += Get-ReportedFields -Reported $item -Path "$Path[$at]"
            $at++
        }

        return $fields
    }

    return @("$Path = $Reported")
}

# The fields of one build's report, or nothing and a problem naming the file it came from.
function Read-ReportedFields {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        $problems.Add("$Path is not there.")
        return $null
    }

    try {
        return Get-ReportedFields -Reported (Get-Content -Raw -LiteralPath $Path | ConvertFrom-Json) -Path ''
    }
    catch {
        $problems.Add("$Path could not be read as a report: $($_.Exception.Message)")
        return $null
    }
}

foreach ($picture in @($regularPicture, $builtPicture)) {
    if (-not (Test-Path -LiteralPath $picture)) { $problems.Add("$picture is not there.") }
}

$regularFields = Read-ReportedFields -Path (Join-Path $Captures "$regular.json")
$builtFields = Read-ReportedFields -Path (Join-Path $Captures "$built.json")

if ($null -ne $regularFields -and $null -ne $builtFields) {
    $disagreements = @(Compare-Object -ReferenceObject $regularFields -DifferenceObject $builtFields)
    foreach ($disagreement in $disagreements) {
        $whose = if ($disagreement.SideIndicator -eq '<=') { 'the regular runtime' } else { "the $Build build" }
        $problems.Add("$whose reported $($disagreement.InputObject.Trim('.'))")
    }
}

# The pictures are compared whenever both are there, whatever the reports said: a run whose reports disagree
# is red either way, and the difference picture is what says where.
if ((Test-Path -LiteralPath $regularPicture) -and (Test-Path -LiteralPath $builtPicture)) {
    # What comes before the verb: the assembly for a regular build, nothing for the published binary. Held as
    # an array, because a splatted string is read a character at a time.
    $beforeTheVerb = @()
    if ($Assembly) { $beforeTheVerb = @($Assembly) }

    $line = $beforeTheVerb + @(
        'compare-pictures', $regularPicture, $builtPicture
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
        "$built  $($comparison.verdict) against $regularPicture"
        "  rule: $($comparison.metric), tolerance $($comparison.tolerancePerChannel) per channel"
        "  measured: $($comparison.pixelsDiffering) of $($comparison.pixelsCompared) pixels differ, largest channel difference $($comparison.largestChannelDifference)"
        if ($comparison.differencePicture) {
            "  the difference is drawn in $($comparison.differencePicture)"
        }
    }

    if ($complained) {
        "  the comparison complained: $complained"
    }

    if ($run.ExitCode -ne 0) {
        $problems.Add("the $Build build drew a different picture from the regular runtime's.")
    }
}

if ($problems.Count -eq 0) {
    "  held: the $Build build drew and reported the same screen as the regular runtime"
    exit 0
}

''
"The $Build build of the $Case sample screen is not what the regular runtime drew:"
$problems | ForEach-Object { "  $_" }
"  the regular runtime's capture is $regularPicture, the $Build build's $builtPicture"
exit 1
