# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's controlled run of the sample scene: the sample started with --control behind a hidden window, or a shown
# one with -Visible, at the specification the reference pictures are taken at, driven over the control API by
# the client that ships, with every reply, both streams and both pictures kept on disk
# (work/m4-control-screenshots/goal.md). Nothing here renders, steps or compares anything itself: the run does
# the drawing and `econ call` does the asking.
#
# The two runs are one documented pair of commands anybody can run by hand, in this checkout, on any machine:
#
#   SampleScene.Run --control <run folder> --seed 1 --tick 120 --size 2560x1440 --variant base
#   SampleScene.Run --control <run folder> --seed 1 --tick 120 --size 2560x1440 --variant modded --press
#
# They are .github/sample-capture.ps1's two capture lines with --capture <picture> replaced by --control <run
# folder>: a run started that way is held at the tick its line names, with the scene drawn ready and, for the
# modded variant, the bound key already pressed and its command already run. So a picture a client takes of
# the held frame is the picture a capture of that line writes, and the stored references compare.
#
#   pwsh -NoProfile -File .github/sample-control.ps1 -Sample dotnet -Assembly <SampleScene.Run.dll>
#     -Econ dotnet -EconAssembly <econ.dll> -Variant base -Into <folder> -RunFolder <folder>
#
# and on the owner's PC, where the acceptance is of a shown window and of what its frames cost, the same line
# with -Visible -SettleSeconds 5.
#
# What the client asks for, in order: the pause, a picture of the window frame and a picture of the scene's
# own view, ten steps, the tick, the state hash, a run to a tick of its choosing, both pictures again, and the
# stop. The first pair is of the held frame and is what the comparison holds to the references; the second
# pair is of the frame the client drove the run to, and shows that a driven run still pictures.
#
# What it leaves in -Into, named for the system, architecture and variant it came from, so the downloads of
# several machines can sit in one place:
#
#   sample-<system>-<arch>-control-<variant>.png                the picture of the window frame, held
#   sample-<system>-<arch>-controlview-<variant>.png            the picture of the scene's own view, held
#   sample-<system>-<arch>-control-<variant>.driven-on.png      the window frame the client drove the run to
#   sample-<system>-<arch>-controlview-<variant>.driven-on.png  that same frame as the view alone
#   sample-<system>-<arch>-control-<variant>.json               the report the run printed when it was stopped
#   sample-<system>-<arch>-control-<variant>.replies.json       every request and the reply it got
#   sample-<system>-<arch>-control-<variant>.stdout.txt         everything the run printed
#   sample-<system>-<arch>-control-<variant>.stderr.txt         everything the run complained about
#
# The two build words are what .github/sample-comparison.ps1 is given to find each picture: -Build control for
# the window frame and -Build controlview for the view, both held to the one reference committed for this
# machine and variant, which carries no build word.
#
# The two stream files are always written, including when the run served nothing: they are what a failure is
# read from. Anything of these names an earlier run left behind is removed before this one, so nothing old can
# be read as this run's, and no comparison can pass over a frame nothing drew today.
#
# The run holds when it served, answered every request, was held at the tick asked for, pictured both ways at
# the size asked for, moved exactly ten ticks over the ten steps, landed exactly where it was sent, pictured a
# later frame afterwards, and left with code 0 and nothing on its error stream.
#
# What each picture cost the run - the accepted request to the file being closed, and the longest GPU frame
# completed while it was written - is printed for every run and kept with every reply. It is printed and not
# held to a limit: the owner's PC has a second for a picture and 14.5 ms for a frame
# (work/m4-control-screenshots/goal.md), and CI's machines draw on software drivers, where a GPU frame time
# means nothing. The numbers are read where the run was made, not judged here.
#
# Exit code 0 = the controlled run holds, 1 = it does not, with every reason named.

[CmdletBinding()]
param(
    # The sample to run: the runtime for a regular build, with -Assembly naming its SampleScene.Run.dll, or
    # the published binary on its own.
    [Parameter(Mandatory)][string]$Sample,
    [string]$Assembly,

    # The engine CLI the client requests go through, the same way: the runtime with -EconAssembly naming its
    # econ.dll, or the published binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$EconAssembly,

    [Parameter(Mandatory)][ValidateSet('base', 'modded')][string]$Variant,

    # Where the pictures, the report, the replies and the two streams are left.
    [Parameter(Mandatory)][string]$Into,

    # The folder the run serves control out of, which is also where it writes the pictures a client asks for.
    # Its own, not -Into: a run's pictures are named for the request that asked for them, and only the ones
    # this script compares are copied out under names a machine and a variant can be read from.
    [Parameter(Mandatory)][string]$RunFolder,

    # The capture specification. The defaults are the one the reference pictures are taken at; the tests of
    # this script ask for a small picture instead.
    [int]$Seed = 1,
    [long]$Tick = 120,
    [int]$Width = 2560,
    [int]$Height = 1440,

    # How long the run is given to serve, and each request to be answered. The run loads packs and makes a
    # device first, which a busy hosted runner can take a minute over; five minutes is the point at which it
    # is not slow but stuck, and a stuck run must be stopped rather than hang the job.
    [int]$TimeoutSeconds = 300,

    # Whether the run's window is shown. Hidden for CI, which has no display; shown for the owner's own PC,
    # where the acceptance is of a visible window (work/m4-control-screenshots/goal.md). The run is the same
    # either way: a served run has a window of its own, and this says only whether it is seen.
    [switch]$Visible,

    # How long the run draws before the first request, for a frame measurement of a shown window. A window
    # that has just appeared stutters for its first second or two - measured at 42 to 92 ms a frame on the
    # owner's PC with nothing being captured at all - and that is the window's own opening, not a picture's
    # cost. None by default, so CI and the tests of this script ask as soon as the run serves. The run is
    # held at the tick its line names either way, so waiting changes no pixel of the pictures compared.
    [int]$SettleSeconds = 0
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what the run did with its exit code and everything it kept, which is more use
# in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The sample's own content: the view it opens for its scene, and the action the loaded packs bind a key to.
# A picture of the modded variant presses that action, because the mark the press draws lives for one frame.
$sceneView = 'sample:scene'
$recolour = 'sample:scene-recolour'

# What the goal asks a client to drive: ten steps between the pause and the tick it reads back.
$steps = 10


# How far past the stepped tick the client sends the run, so landing exactly there means something.
$runsOn = 5

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$name = "sample-$system-$architecture-control-$Variant"
$viewName = "sample-$system-$architecture-controlview-$Variant"

$null = New-Item -ItemType Directory -Force -Path $Into
$held = Join-Path $Into "$name.png"
$heldView = Join-Path $Into "$viewName.png"
$drivenOn = Join-Path $Into "$name.driven-on.png"
$drivenOnView = Join-Path $Into "$viewName.driven-on.png"
$reportedTo = Join-Path $Into "$name.json"
$repliedTo = Join-Path $Into "$name.replies.json"
$printedTo = Join-Path $Into "$name.stdout.txt"
$complainedTo = Join-Path $Into "$name.stderr.txt"

foreach ($stale in @(
        $held, $heldView, $drivenOn, $drivenOnView, $reportedTo, $repliedTo, $printedTo, $complainedTo)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Force }
}

# A run folder holding an earlier run's connection file would send this run's client to a world that is gone.
if (Test-Path -LiteralPath $RunFolder) { Remove-Item -LiteralPath $RunFolder -Recurse -Force }
$null = New-Item -ItemType Directory -Force -Path $RunFolder
$runFolderPath = (Get-Item -LiteralPath $RunFolder).FullName

$problems = [System.Collections.Generic.List[string]]::new()
$requests = [System.Collections.Generic.List[object]]::new()

# Start-Process is not used anywhere here: its argument list is joined into one string, and
# ProcessStartInfo.ArgumentList escapes each argument for the platform it is on, which a picture's path and a
# namespaced ID have to rely on.
function Start-Redirected {
    param([string]$FileName, [string[]]$Line)

    $start = [System.Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $FileName
    foreach ($argument in $Line) { $start.ArgumentList.Add("$argument") }
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.UseShellExecute = $false
    return [System.Diagnostics.Process]::Start($start)
}

# One request of the served world, through the client that ships. Every request and its reply is kept,
# whatever it answered, so a failed run reads as the sequence it got through and not as one message.
function Invoke-ServedMethod {
    param([string]$Method, [string[]]$Takes = @())

    $line = @()
    if ($EconAssembly) { $line += $EconAssembly }
    $line += @('call', $Method, '--run', $runFolderPath) + $Takes

    $client = Start-Redirected -FileName $Econ -Line $line
    $printing = $client.StandardOutput.ReadToEndAsync()
    $complaining = $client.StandardError.ReadToEndAsync()
    if (-not $client.WaitForExit($TimeoutSeconds * 1000)) {
        $client.Kill($true)
        $problems.Add("'$Method' was not answered within $TimeoutSeconds seconds.")
    }

    $client.WaitForExit()
    $printed = $printing.GetAwaiter().GetResult()
    $complained = $complaining.GetAwaiter().GetResult()

    $answer = $null
    try {
        $answer = $printed | ConvertFrom-Json
    }
    catch {
        $answer = $null
    }

    $requests.Add([ordered]@{
            method = $Method
            takes = $Takes
            exitCode = $client.ExitCode
            reply = $answer
            complained = $complained
        })

    if ($client.ExitCode -ne 0) {
        $problems.Add("'$Method' was refused with code $($client.ExitCode): $complained$printed")
    }

    if ($null -eq $answer -or $null -eq $answer.result) {
        $problems.Add("'$Method' answered nothing that can be read as a result: $printed")
        return $null
    }

    return $answer.result
}

# What the client asks for one picture: nothing for the window frame, the view and its size for the view
# alone, and the mod's own action where the variant presses it.
function Get-PictureArguments {
    param([switch]$OfTheView)

    $takes = @()
    if ($OfTheView) {
        $takes += @('--view', $sceneView, '--width', "$Width", '--height', "$Height")
    }

    if ($Variant -eq 'modded') { $takes += @('--press', $recolour) }
    return , $takes
}

# A picture the run wrote into its own folder, copied out under the name this machine and variant are read
# by. Null where the request answered no picture, which is a problem already named.
function Copy-Picture {
    param($Answered, [string]$To, [string]$What)

    if ($null -eq $Answered) { return }

    if ($Answered.width -ne $Width -or $Answered.height -ne $Height) {
        $problems.Add("the $What is $($Answered.width)x$($Answered.height), not the ${Width}x${Height} asked for.")
    }

    if (-not (Test-Path -LiteralPath $Answered.path)) {
        $problems.Add("the $What was answered as '$($Answered.path)', where there is no picture.")
        return
    }

    Copy-Item -LiteralPath $Answered.path -Destination $To -Force
}

# What one picture cost the run, as the run itself measured it: from the request being accepted to the file
# being closed, and the longest GPU frame the run completed while it was being written.
function Measure-Picture {
    param($Answered, [string]$What)

    if ($null -eq $Answered) { return }

    $untimed = if ($Answered.framesUntimed -gt 0) { ", $($Answered.framesUntimed) untimed" } else { '' }
    "  $What  took $([math]::Round($Answered.tookMilliseconds, 1)) ms, " +
    "longest frame $([math]::Round($Answered.longestFrameMilliseconds, 2)) ms " +
    "over $($Answered.framesTimed) frames$untimed"
}

$line = @()
if ($Assembly) { $line += $Assembly }
$line += @(
    '--control', $runFolderPath
    '--seed', "$Seed"
    '--tick', "$Tick"
    '--size', "${Width}x${Height}"
    '--variant', $Variant
)

# The mod's own key, pressed on every modded run, as it is on every modded capture: the rebound key is what
# the mod changes, so a modded run that did not press it would not hold the scene the reference shows.
if ($Variant -eq 'modded') { $line += '--press' }

if ($Visible) { $line += '--window' }

$run = Start-Redirected -FileName $Sample -Line $line

# Both streams are read before anything waits on the run: a run that fills a pipe while nothing drains it
# stops there, and a report of a 1440p run is more than a pipe holds.
$printing = $run.StandardOutput.ReadToEndAsync()
$complaining = $run.StandardError.ReadToEndAsync()

$connection = Join-Path $runFolderPath 'control.json'
$waited = [System.Diagnostics.Stopwatch]::StartNew()
while (-not (Test-Path -LiteralPath $connection) -and -not $run.HasExited -and
    $waited.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
    Start-Sleep -Milliseconds 200
}

$served = Test-Path -LiteralPath $connection
if (-not $served) {
    $problems.Add("$name served nothing out of '$runFolderPath' within $TimeoutSeconds seconds.")
}
else {
    if ($SettleSeconds -gt 0) {
        "  the window draws for $SettleSeconds s before the first request"
        Start-Sleep -Seconds $SettleSeconds
    }

    $paused = Invoke-ServedMethod -Method 'world:pause'
    $heldPicture = Invoke-ServedMethod -Method 'world:screenshot' -Takes (Get-PictureArguments)
    $heldViewPicture = Invoke-ServedMethod -Method 'world:screenshot' -Takes (Get-PictureArguments -OfTheView)

    for ($step = 0; $step -lt $steps; $step++) { $null = Invoke-ServedMethod -Method 'world:step' }

    $stepped = Invoke-ServedMethod -Method 'world:tick'
    $hashed = Invoke-ServedMethod -Method 'world:state-hash'
    $sentTo = if ($null -eq $stepped) { $Tick + $runsOn } else { $stepped.tick + $runsOn }
    $reached = Invoke-ServedMethod -Method 'world:run-to' -Takes @('--tick', "$sentTo")
    $onPicture = Invoke-ServedMethod -Method 'world:screenshot' -Takes (Get-PictureArguments)
    $onViewPicture = Invoke-ServedMethod -Method 'world:screenshot' -Takes (Get-PictureArguments -OfTheView)
    $null = Invoke-ServedMethod -Method 'host:stop'

    Copy-Picture -Answered $heldPicture -To $held -What 'picture of the held window frame'
    Copy-Picture -Answered $heldViewPicture -To $heldView -What 'picture of the held view'
    Copy-Picture -Answered $onPicture -To $drivenOn -What 'picture of the window frame driven on'
    Copy-Picture -Answered $onViewPicture -To $drivenOnView -What 'picture of the view driven on'

    Measure-Picture -Answered $heldPicture -What 'picture of the held window frame'
    Measure-Picture -Answered $heldViewPicture -What 'picture of the held view'
    Measure-Picture -Answered $onPicture -What 'picture of the window frame driven on'
    Measure-Picture -Answered $onViewPicture -What 'picture of the view driven on'

    # What the run's own frames cost over everything up to the tick request - the pause, the two held
    # pictures and the ten steps - which is what the per-picture numbers above are held against.
    if ($null -ne $stepped) {
        "  frames up to the tick asked for  longest $([math]::Round($stepped.longestFrameMilliseconds, 2)) ms " +
        "over $($stepped.framesTimed) frames, $($stepped.framesUntimed) untimed"
    }

    # At or past, not equal: the modded variant's press is a command the simulation runs a tick later, as it
    # is in a capture of the same line (.github/sample-capture.ps1).
    if ($null -ne $heldPicture -and $heldPicture.shownTick -lt $Tick) {
        $problems.Add("$name pictured tick $($heldPicture.shownTick), earlier than the $Tick asked for.")
    }

    if ($null -ne $heldPicture -and $null -ne $heldViewPicture -and
        $heldViewPicture.shownTick -ne $heldPicture.shownTick) {
        $problems.Add(
            "the two pictures of the held frame are of different ticks: " +
            "$($heldPicture.shownTick) and $($heldViewPicture.shownTick).")
    }

    if ($null -ne $paused -and $null -ne $stepped -and $stepped.tick -ne $paused.tick + $steps) {
        $problems.Add(
            "$steps steps from tick $($paused.tick) reached tick $($stepped.tick), not $($paused.tick + $steps).")
    }

    if ($null -ne $reached -and $reached.tick -ne $sentTo) {
        $problems.Add("the run was sent to tick $sentTo and landed on $($reached.tick).")
    }

    if ($null -ne $hashed -and [string]::IsNullOrEmpty($hashed.stateHash)) {
        $problems.Add("the paused world answered no hash of its own state.")
    }

    if ($null -ne $heldPicture -and $null -ne $onPicture -and $onPicture.shownTick -le $heldPicture.shownTick) {
        $problems.Add(
            "the picture taken after the run was driven on is of tick $($onPicture.shownTick), " +
            "no later than the held frame's $($heldPicture.shownTick).")
    }
}

if (-not $run.WaitForExit($TimeoutSeconds * 1000)) {
    $run.Kill($true)
    $problems.Add("$name was stopped but had not left within $TimeoutSeconds seconds.")
}

# Waits for the streams to close as well as the process to leave, which is what flushes the last of them.
$run.WaitForExit()

$printed = $printing.GetAwaiter().GetResult()
$complained = $complaining.GetAwaiter().GetResult()
Set-Content -LiteralPath $printedTo -Value $printed -NoNewline
Set-Content -LiteralPath $complainedTo -Value $complained -NoNewline
Set-Content -LiteralPath $repliedTo -Value (ConvertTo-Json -Depth 8 -InputObject @($requests)) -NoNewline

if ($run.ExitCode -ne 0) {
    # The sample's own codes: 3 is a machine that cannot render, 2 a command line it would not take, and
    # anything else a run that started and did not finish.
    $problems.Add($(switch ($run.ExitCode) {
                3 { "$name cannot render on this machine (the sample exited 3)." }
                2 { "$name refused the command line (the sample exited 2)." }
                default { "$name exited $($run.ExitCode)." }
            }))
}

# The report the run printed as it left, which says what was driven. Written only where there is one: a run
# that printed nothing readable leaves no report rather than an empty file a download would read as one.
$report = $null
try {
    $report = $printed | ConvertFrom-Json
}
catch {
    $report = $null
}

if ($null -eq $report) {
    if ($served) { $problems.Add("$name printed no report that can be read.") }
}
else {
    Set-Content -LiteralPath $reportedTo -Value $printed -NoNewline
    if ($report.width -ne $Width) { $problems.Add("$name reported width $($report.width), not the $Width asked for.") }
    if ($report.height -ne $Height) { $problems.Add("$name reported height $($report.height), not the $Height asked for.") }
    if ($report.seed -ne $Seed) { $problems.Add("$name reported seed $($report.seed), not the $Seed asked for.") }
    if ($report.variant -ne $Variant) { $problems.Add("$name reported variant '$($report.variant)', not the '$Variant' asked for.") }

    "$name  $($report.width)x$($report.height) seed $($report.seed) variant $($report.variant)"
    "  $($requests.Count) requests answered, $($report.frames) frames on $($report.gpuBackend)"
    "  $($report.figuresDrawn) figures, $($report.spritesDrawn) sprites, $($report.glyphsDrawn) glyphs, $($report.packs.Count) packs"
}

# Each compared picture's own fingerprint in the log of the run that drew it, as a capture's is, so a run of
# CI can be tied to the pictures it uploaded without having the files to hand.
foreach ($picture in @($held, $heldView)) {
    if (Test-Path -LiteralPath $picture) {
        $fingerprint = (Get-FileHash -LiteralPath $picture -Algorithm SHA256).Hash.ToLowerInvariant()
        "  $(Split-Path -Leaf $picture)  sha256 $fingerprint of $((Get-Item -LiteralPath $picture).Length) bytes"
    }
    else {
        $problems.Add("$name wrote no picture at $picture.")
    }
}

if ($complained) {
    "  the run complained: $complained"
    $problems.Add("$name complained on its error stream; a run a client drove and stopped complains about nothing.")
}

if ($problems.Count -eq 0) {
    "  held: both pictures of the held frame, with every reply in $repliedTo"
    exit 0
}

''
"The controlled run of the $Variant sample scene does not hold:"
$problems | ForEach-Object { "  $_" }
"  what it printed is in $printedTo, what it complained about in $complainedTo"
exit 1
