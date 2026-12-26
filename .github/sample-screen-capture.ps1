# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's capture of the sample screen: one named size case, drawn at one recorded specification by the sample
# program this checkout built, with everything the run did kept on disk beside the picture
# (work/m5-sample-screen/goal.md, T7). The reference pictures every machine is compared against are taken at
# these same specifications, so they live here and nowhere else.
#
# The six cases are the goals' own: one layout at three display sizes, the reflow a player who scales the
# interface up gets, the same screen with the sample's data mod loaded over its base pack, and the screen the
# sample C# mod brings, drawn with that mod's two packs named on the line as a player would name them
# (work/m6-sample-mod/goal.md, *Screen*). Each is one documented command anybody can run by hand, in this
# checkout, on any machine:
#
#   SampleScreen.Run --capture <picture> --tick 120 --size 1920x1080 --display-scale 1   --player-scale 100 --variant base   --screen samplescreen:main
#   SampleScreen.Run --capture <picture> --tick 120 --size 2560x1440 --display-scale 4/3 --player-scale 100 --variant base   --screen samplescreen:main
#   SampleScreen.Run --capture <picture> --tick 120 --size 3840x2160 --display-scale 2   --player-scale 100 --variant base   --screen samplescreen:main
#   SampleScreen.Run --capture <picture> --tick 120 --size 1920x1080 --display-scale 1   --player-scale 125 --variant base   --screen samplescreen:main
#   SampleScreen.Run --capture <picture> --tick 120 --size 1920x1080 --display-scale 1   --player-scale 100 --variant modded --screen samplescreen:main
#   SampleScreen.Run --capture <picture> --tick 120 --size 1920x1080 --display-scale 1   --player-scale 100 --variant base   --screen sample.code:tally --mod <its pack> --mod <its screens pack>
#
# The last one needs the mod built first (.github/sample-mod-screen.ps1), which is why its pack folders are
# named on this script's own command line and in no case's specification: a built pack has no path until a
# build has laid it out.
#
# The run holds its simulation on the tick asked for and is let through the ticks before it one at a time, so
# every publication the screen reads is that tick's and the chart's history is the whole published history:
# the picture is the same on every run of the same backend, however busy the machine was
# (work/m5-sample-screen/progress.md, T7). Nothing here adds a second renderer, composition or simulation
# runner.
#
#   pwsh -NoProfile -File .github/sample-screen-capture.ps1 -Sample dotnet -Assembly <the built SampleScreen.Run.dll> -Case fullhd -Into <folder>
#   pwsh -NoProfile -File .github/sample-screen-capture.ps1 -Sample <the published sample> -Case ultrahd -Into <folder>
#
# What it leaves in -Into, named for the system, architecture and case it came from, so the downloads of
# several machines can sit in one place:
#
#   screen-<system>-<architecture>-<case>.png          the picture, written by the sample itself
#   screen-<system>-<architecture>-<case>.json         the report, written by the sample beside its picture
#   screen-<system>-<architecture>-<case>.stdout.txt   everything the run printed, the report included
#   screen-<system>-<architecture>-<case>.stderr.txt   everything the run complained about
#
# A capture of a named build carries that word before the case - screen-<system>-<architecture>-aot-fullhd -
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
# of the size, scale, screen and tick asked for, with every word of the screen drawn: a frame still waiting
# for glyphs or for an atlas page is a picture of a screen that was not fully drawn, which is a reference
# nobody should commit.
#
# Exit code 0 = the capture holds, 1 = it does not, with every reason named.

[CmdletBinding()]
param(
    # The sample to run: the runtime for a regular build, with -Assembly naming its SampleScreen.Run.dll, or
    # the published binary on its own.
    [Parameter(Mandatory)][string]$Sample,
    [string]$Assembly,

    # Which of the goal's cases to draw. The case decides the picture's size, the two scales and the packs
    # the run loads; nothing on the command line can move them, because the committed reference is the
    # picture of that case.
    [Parameter(Mandatory)][ValidateSet('fullhd', 'quadhd', 'ultrahd', 'playerscaled', 'modded', 'codemod')][string]$Case,

    # The pack folders of a mod the case is drawn with, comma separated, which the run loads after the
    # sample's own packs. One string and not an array, because pwsh -File hands a script every argument as one
    # string. Only the codemod case takes any; every other case is drawn with no mod of anybody's.
    [string]$Mods = '',

    # Which build drew it, added to the capture's name: the regular runtime passes none, and the published
    # binary passes 'aot', so the two builds' captures of one case sit in one folder without one overwriting
    # the other. The references carry no build: there is one picture per machine and case, however the sample
    # that drew it was built.
    [ValidatePattern('^[a-z0-9]+$')][string]$Build,

    # Where the picture, the report and the two streams are left.
    [Parameter(Mandatory)][string]$Into,

    # The tick the picture shows, and how big it is. The defaults are the ones the reference pictures are
    # taken at; the tests of this script ask for a small picture at an early tick instead, which is about the
    # helper and never about a reference.
    [long]$Tick = 120,
    [int]$Width,
    [int]$Height,

    # A capture of this size draws in seconds on a machine with a graphics card and in a few minutes on one
    # rendering in software. Ten minutes is the point at which a hosted runner is not slow but stuck, and a
    # stuck run must be stopped rather than hang the job.
    [int]$TimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what the run did with its exit code and both streams, which is more use in a
# CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The five cases, each the whole specification of one picture: how big it is, what the display reports its
# own scale as, what the player asked the interface to be scaled by, and which set of packs it loads. The
# scale the screen is laid out at is the two scales multiplied, which is one of the two fields the report
# answers with and these are checked by; the variant is the other. The modded case is drawn at the full HD
# specification, so what differs between its picture and the full HD one is the mod and nothing else.
$theSamplesOwnScreen = 'samplescreen:main'
$specifications = @{
    fullhd       = @{ Width = 1920; Height = 1080; DisplayScale = '1';   PlayerScale = 100; Scale = '1/1'; Variant = 'base';   Screen = $theSamplesOwnScreen }
    quadhd       = @{ Width = 2560; Height = 1440; DisplayScale = '4/3'; PlayerScale = 100; Scale = '4/3'; Variant = 'base';   Screen = $theSamplesOwnScreen }
    ultrahd      = @{ Width = 3840; Height = 2160; DisplayScale = '2';   PlayerScale = 100; Scale = '2/1'; Variant = 'base';   Screen = $theSamplesOwnScreen }
    playerscaled = @{ Width = 1920; Height = 1080; DisplayScale = '1';   PlayerScale = 125; Scale = '5/4'; Variant = 'base';   Screen = $theSamplesOwnScreen }
    modded       = @{ Width = 1920; Height = 1080; DisplayScale = '1';   PlayerScale = 100; Scale = '1/1'; Variant = 'modded'; Screen = $theSamplesOwnScreen }
    codemod      = @{ Width = 1920; Height = 1080; DisplayScale = '1';   PlayerScale = 100; Scale = '1/1'; Variant = 'base';   Screen = 'sample.code:tally' }
}

$specification = $specifications[$Case]
if (-not $PSBoundParameters.ContainsKey('Width')) { $Width = $specification.Width }
if (-not $PSBoundParameters.ContainsKey('Height')) { $Height = $specification.Height }

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$name = if ($Build) { "screen-$system-$architecture-$Build-$Case" } else { "screen-$system-$architecture-$Case" }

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
    '--tick', "$Tick"
    '--size', "${Width}x${Height}"
    '--display-scale', $specification.DisplayScale
    '--player-scale', "$($specification.PlayerScale)"
    '--variant', $specification.Variant
    '--screen', $specification.Screen
)

# The mod's pack folders, one --mod each, in the order they were named: a pack that patches another loads
# after it. Nothing is added for a case drawn with no mod.
foreach ($mod in @($Mods -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
    $line += @('--mod', $mod)
}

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
# report of a 4K capture is more than a pipe holds.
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

    # The one field that says which case was drawn: the display's scale times the player's, in its lowest
    # terms. A run given the wrong scales reports a scale no other case has.
    if ($report.scale -ne $specification.Scale) {
        $problems.Add("$name reported scale $($report.scale), not the $($specification.Scale) the $Case case is drawn at.")
    }

    # The other field that says which case was drawn: which set of packs the run loaded. A run given the
    # wrong one draws the other variant's picture at the same size and scale as this one.
    if ($report.variant -ne $specification.Variant) {
        $problems.Add("$name reported variant $($report.variant), not the $($specification.Variant) the $Case case is drawn with.")
    }

    # Which screen was drawn, which is the field that tells the mod's own screen from the sample's at the
    # same size, scale and variant.
    if ($report.screen -ne $specification.Screen) {
        $problems.Add("$name drew screen $($report.screen), not the $($specification.Screen) the $Case case is of.")
    }

    if ($report.requestedTick -ne $Tick) {
        $problems.Add("$name reported requested tick $($report.requestedTick), not the $Tick asked for.")
    }

    # Exactly the tick, not at or past it: the run holds its simulation there, so a picture of a later tick
    # is a run that did not hold and a picture no other machine would draw again.
    if ($report.publicationTick -ne $Tick) {
        $problems.Add("$name showed tick $($report.publicationTick), not the $Tick it was held at.")
    }

    # A frame still waiting for a glyph, or for an atlas page to reach the GPU, drew the screen's boxes and
    # not its words. The sample refuses to write such a picture at all; this says so by name when it does.
    if ($report.text.glyphsDrawn -le 0 -or $report.text.glyphsPending -ne 0 -or $report.text.pagesWaitingForTheGpu -ne 0) {
        $problems.Add(
            "$name drew a screen that is not fully drawn: $($report.text.glyphsDrawn) glyphs drawn, " +
            "$($report.text.glyphsPending) still waited for, $($report.text.pagesWaitingForTheGpu) atlas pages not on the GPU.")
    }

    "$name  $($report.width)x$($report.height) scale $($report.scale) screen $($report.screen)"
    "  tick $($report.publicationTick) of $($report.requestedTick) asked for, $($report.frames) frames on $($report.gpuBackend)"
    "  $($report.widgets) widgets, $($report.text.glyphsDrawn) glyphs, $($report.packs.Count) packs"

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
"The capture of the $Case sample screen does not hold:"
$problems | ForEach-Object { "  $_" }
"  what it printed is in $printedTo, what it complained about in $complainedTo"
exit 1
