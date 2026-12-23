# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's capture of the sample scene: one named variant, rendered at one recorded specification by the sample
# program this checkout built, with everything the run did kept on disk beside the picture
# (work/m4-sample-ci/goal.md). The reference pictures every machine is compared against are taken at this
# same specification, so it lives here and nowhere else.
#
# The two captures are one documented command anybody can run by hand, in this checkout, on any machine:
#
#   SampleScene.Run --capture <picture> --seed 1 --tick 120 --size 2560x1440 --variant base
#   SampleScene.Run --capture <picture> --seed 1 --tick 120 --size 2560x1440 --variant modded --press
#
# The modded variant always presses: the rebound key is what the mod changes, so a modded capture that did
# not press it would not show the mod at work. The sample draws a fixed number of frames with wall-clock
# interpolation off and prepares the scene until it is ready before it captures, so the picture is the same
# on every run of the same backend; nothing here adds a second renderer, composition or simulation runner.
#
#   pwsh -NoProfile -File .github/sample-capture.ps1 -Sample dotnet -Assembly <the built SampleScene.Run.dll> -Variant base -Into <folder>
#   pwsh -NoProfile -File .github/sample-capture.ps1 -Sample <the published sample> -Variant modded -Into <folder>
#
# What it leaves in -Into, named for the system, architecture and variant it came from, so the downloads of
# several machines can sit in one place:
#
#   sample-<system>-<architecture>-<variant>.png          the picture, written by the sample itself
#   sample-<system>-<architecture>-<variant>.json         the report, written by the sample beside its picture
#   sample-<system>-<architecture>-<variant>.stdout.txt   everything the run printed, the report included
#   sample-<system>-<architecture>-<variant>.stderr.txt   everything the run complained about
#
# A capture of a named build carries that word before the variant - sample-<system>-<architecture>-aot-base -
# so the published binary's four files sit beside the regular runtime's in one folder.
#
# It also prints the picture's sha256, so a reference committed from a capture can be traced to the run that
# drew it from that run's log alone.
#
# The two stream files are always written, including when the run drew nothing: they are what a failure is
# read from. The picture and the report beside it are the sample's own doing and are never written here, so
# a run that failed leaves no picture and no report to mistake for a good one. Anything of those four names
# an earlier capture left behind is removed before the run, so nothing old can be read as this run's.
#
# The capture holds when the sample exits 0, wrote a picture, and the report it printed says the capture was
# of the size, seed, variant and tick asked for, with the tick it published at or past the one requested
# (the modded variant's press is a command the simulation runs a tick later, so its picture is one tick on).
#
# Exit code 0 = the capture holds, 1 = it does not, with every reason named.

[CmdletBinding()]
param(
    # The sample to run: the runtime for a regular build, with -Assembly naming its SampleScene.Run.dll, or
    # the published binary on its own.
    [Parameter(Mandatory)][string]$Sample,
    [string]$Assembly,

    [Parameter(Mandatory)][ValidateSet('base', 'modded')][string]$Variant,

    # Which build drew it, added to the capture's name: the regular runtime passes none, and the published
    # binary passes 'aot', so the two builds' captures of one variant sit in one folder without one
    # overwriting the other. The references carry no build: there is one picture per machine and variant,
    # however the sample that drew it was built.
    [ValidatePattern('^[a-z0-9]+$')][string]$Build,

    # Where the picture, the report and the two streams are left.
    [Parameter(Mandatory)][string]$Into,

    # The capture specification. The defaults are the one the reference pictures are taken at; the tests of
    # this script ask for a small picture instead.
    [int]$Seed = 1,
    [long]$Tick = 120,
    [int]$Width = 2560,
    [int]$Height = 1440,

    # A capture of this size draws in seconds on a machine that can render at all. Five minutes is the point
    # at which a hosted runner is not slow but stuck, and a stuck run must be stopped rather than hang the job.
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what the run did with its exit code and both streams, which is more use in a
# CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$name = if ($Build) { "sample-$system-$architecture-$Build-$Variant" } else { "sample-$system-$architecture-$Variant" }

$null = New-Item -ItemType Directory -Force -Path $Into
$picture = Join-Path $Into "$name.png"
$beside = Join-Path $Into "$name.json"
$printedTo = Join-Path $Into "$name.stdout.txt"
$complainedTo = Join-Path $Into "$name.stderr.txt"

foreach ($stale in @($picture, $beside, $printedTo, $complainedTo)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Force }
}

# What comes before the sample's own arguments: the assembly for a regular build, nothing for the published
# binary. Held as an array, because a splatted string is read a character at a time.
$beforeTheArguments = @()
if ($Assembly) { $beforeTheArguments = @($Assembly) }

$line = $beforeTheArguments + @(
    '--capture', $picture
    '--seed', "$Seed"
    '--tick', "$Tick"
    '--size', "${Width}x${Height}"
    '--variant', $Variant
)

# The mod's own key, pressed on every modded capture; see the note at the top.
if ($Variant -eq 'modded') { $line += '--press' }

# Start-Process is not used: its argument list is joined into one string, and ProcessStartInfo.ArgumentList
# escapes each argument for the platform it is on, which a capture path has to rely on.
$start = [System.Diagnostics.ProcessStartInfo]::new()
$start.FileName = $Sample
foreach ($argument in $line) { $start.ArgumentList.Add("$argument") }
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.UseShellExecute = $false

$problems = [System.Collections.Generic.List[string]]::new()

$run = [System.Diagnostics.Process]::Start($start)

# Both streams are read before the wait: a run that fills a pipe while nothing drains it stops there, and a
# report of a 1440p capture is more than a pipe holds.
$printing = $run.StandardOutput.ReadToEndAsync()
$complaining = $run.StandardError.ReadToEndAsync()

$finished = $run.WaitForExit($TimeoutSeconds * 1000)
if (-not $finished) {
    $run.Kill($true)
    $problems.Add("$name did not finish within $TimeoutSeconds seconds and was stopped.")
}

# Waits for the streams to close as well as the process to leave, which is what flushes the last of them.
$run.WaitForExit()

$printed = $printing.GetAwaiter().GetResult()
$complained = $complaining.GetAwaiter().GetResult()
Set-Content -LiteralPath $printedTo -Value $printed -NoNewline
Set-Content -LiteralPath $complainedTo -Value $complained -NoNewline

if ($finished -and $run.ExitCode -ne 0) {
    # The sample's own codes: 3 is a machine that cannot render, 2 a command line it would not take, and
    # anything else a run that started and did not finish drawing.
    $problems.Add($(switch ($run.ExitCode) {
        3 { "$name cannot render on this machine (the sample exited 3)." }
        2 { "$name refused the command line (the sample exited 2)." }
        default { "$name exited $($run.ExitCode)." }
    }))
}

if (-not (Test-Path -LiteralPath $picture) -or (Get-Item -LiteralPath $picture).Length -eq 0) {
    $problems.Add("$name wrote no picture at $picture.")
}

$report = $null
try {
    $report = $printed | ConvertFrom-Json
}
catch {
    $report = $null
}

if (-not $report) {
    $problems.Add("$name printed no report that can be read.")
}
else {
    if ($report.width -ne $Width) { $problems.Add("$name reported width $($report.width), not the $Width asked for.") }
    if ($report.height -ne $Height) { $problems.Add("$name reported height $($report.height), not the $Height asked for.") }
    if ($report.seed -ne $Seed) { $problems.Add("$name reported seed $($report.seed), not the $Seed asked for.") }
    if ($report.variant -ne $Variant) { $problems.Add("$name reported variant '$($report.variant)', not the '$Variant' asked for.") }

    if ($report.requestedTick -ne $Tick) {
        $problems.Add("$name reported requested tick $($report.requestedTick), not the $Tick asked for.")
    }

    # At or past, not equal: the modded variant's press is a command the simulation runs a tick later.
    if ($report.publicationTick -lt $Tick) {
        $problems.Add("$name showed tick $($report.publicationTick), earlier than the $Tick asked for.")
    }

    "$name  $($report.width)x$($report.height) seed $($report.seed) variant $($report.variant)"
    "  tick $($report.publicationTick) of $($report.requestedTick) asked for, $($report.frames) frames on $($report.gpuBackend)"
    "  $($report.figuresDrawn) figures, $($report.spritesDrawn) sprites, $($report.glyphsDrawn) glyphs, $($report.packs.Count) packs"

    # The picture's own fingerprint in the log of the run that drew it. A reference committed from a capture
    # records this hash in its provenance, so anybody can tell from the log whether the reference in the
    # repository is that machine's picture, without having the file to hand.
    if (Test-Path -LiteralPath $picture) {
        $fingerprint = (Get-FileHash -LiteralPath $picture -Algorithm SHA256).Hash.ToLowerInvariant()
        "  sha256 $fingerprint of $((Get-Item -LiteralPath $picture).Length) bytes"
    }
}

if ($complained) {
    "  the run complained: $complained"
}

if ($problems.Count -eq 0) {
    "  held: $picture with its report beside it"
    exit 0
}

''
"The capture of the $Variant sample scene does not hold:"
$problems | ForEach-Object { "  $_" }
"  what it printed is in $printedTo, what it complained about in $complainedTo"
exit 1
