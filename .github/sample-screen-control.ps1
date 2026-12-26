# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's driven run of the sample screen: the sample screen's program started with --control, drawing offscreen,
# driven over the control API by the client that ships, with every reply and every tree it read kept on disk
# (work/m5-sample-screen/goal.md, "Input on the next frame"). Nothing here renders or asserts about pixels:
# the run does the drawing and `econ call` does the asking.
#
# The run is one documented command anybody can run by hand, in this checkout, on any machine:
#
#   SampleScreen.Run --control <run folder> --size 1920x1080 --tick 20
#
# which is the sample's own capture line with --capture <picture> replaced by --control <run folder>: the
# screen is drawn ready at the tick its line names before any client reaches it, and from there the run is
# the client's to drive.
#
# What the client drives, twice over - once with the run held at a tick and once with it running - is the five
# inputs the goal names:
#
#   a click on a button          ui:click    on the toolbar's bound button
#   a click on a table header     ui:sort     on the ten thousand row table, by one of its columns
#   Tab                          ui:navigate economicon.ui:focus-the-next
#   an arrow key                 ui:navigate economicon.ui:move-down, inside the focused table
#   typed text                   ui:type     into the toolbar's field
#
# After each one the tree is read and the effect checked in it, and the frame the tree was taken at is held
# against the frame the input's own answer named: the tree must come from a later frame than the input was
# applied at. Exactly one frame later is what the tests of the screen itself prove
# (tests/SampleScreen.Run.Tests/SampleScreenInputTests.cs); a run free-running on a hosted machine draws
# thousands of frames a second, so what can be held here is the order and not the exact frame.
#
# The held round also checks the run ran no tick for any of the five, which is what "paused" means for an
# input: the effect is the screen's and needs no tick of the simulation behind it.
#
# What it leaves in -Into, named for the system and architecture it came from, so the downloads of several
# machines can sit in one place:
#
#   screen-<system>-<arch>-control.json             the report the run printed when it was stopped
#   screen-<system>-<arch>-control.replies.json     every request and the reply it got
#   screen-<system>-<arch>-control.trees.json       every tree the client read, by round and input
#   screen-<system>-<arch>-control.stdout.txt       everything the run printed
#   screen-<system>-<arch>-control.stderr.txt       everything the run complained about
#
# The stream files are always written, including when the run served nothing: they are what a failure is read
# from. Anything of these names an earlier run left behind is removed first, so nothing old can be read as
# this run's.
#
# Exit code 0 = every input landed where it should, 1 = one did not, with every reason named.

[CmdletBinding()]
param(
    # The sample to run: the runtime for a regular build, with -Assembly naming its SampleScreen.Run.dll, or
    # the published binary on its own.
    [Parameter(Mandatory)][string]$Sample,
    [string]$Assembly,

    # The engine CLI the client requests go through, the same way.
    [Parameter(Mandatory)][string]$Econ,
    [string]$EconAssembly,

    # Where the report, the replies, the trees and the two streams are left.
    [Parameter(Mandatory)][string]$Into,

    # The folder the run serves control out of.
    [Parameter(Mandatory)][string]$RunFolder,

    # The specification. The defaults are the size the screen's layout file is written in, which is the size
    # its widgets are laid out at; the tests of this script ask for a small screen instead.
    [long]$Tick = 20,
    [int]$Width = 1920,
    [int]$Height = 1080,

    # How long the run is given to serve, and each request to be answered. The run loads packs and makes a
    # device first, which a busy hosted runner can take a minute over; five minutes is the point at which it
    # is not slow but stuck, and a stuck run must be stopped rather than hang the job.
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what the run did with its exit code and everything it kept, which is more use
# in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The widgets of the sample's own screen the five inputs reach, as its layout file names them.
$stepButton = 'samplescreen:step'
$table = 'samplescreen:entries'
$field = 'samplescreen:note'

# Which column the table is sorted by: its readings, which are not the order it starts in.
$readingColumn = 2

# What is typed into the field each round.
$typed = 'note'

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$name = "screen-$system-$architecture-control"

$null = New-Item -ItemType Directory -Force -Path $Into
$reportedTo = Join-Path $Into "$name.json"
$repliedTo = Join-Path $Into "$name.replies.json"
$treesTo = Join-Path $Into "$name.trees.json"
$printedTo = Join-Path $Into "$name.stdout.txt"
$complainedTo = Join-Path $Into "$name.stderr.txt"

foreach ($stale in @($reportedTo, $repliedTo, $treesTo, $printedTo, $complainedTo)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Force }
}

# A run folder holding an earlier run's connection file would send this run's client to a world that is gone.
if (Test-Path -LiteralPath $RunFolder) { Remove-Item -LiteralPath $RunFolder -Recurse -Force }
$null = New-Item -ItemType Directory -Force -Path $RunFolder
$runFolderPath = (Get-Item -LiteralPath $RunFolder).FullName

$problems = [System.Collections.Generic.List[string]]::new()
$requests = [System.Collections.Generic.List[object]]::new()
$trees = [System.Collections.Generic.List[object]]::new()

# Start-Process is not used anywhere here: its argument list is joined into one string, and
# ProcessStartInfo.ArgumentList escapes each argument for the platform it is on, which a namespaced ID and a
# path have to rely on.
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

# One request of the served run, through the client that ships. Every request and its reply is kept, whatever
# it answered, so a failed run reads as the sequence it got through and not as one message.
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
    try { $answer = $printed | ConvertFrom-Json } catch { $answer = $null }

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

# One widget of a tree the client read, by the ID its screen gave it.
function Get-Widget {
    param($Tree, [string]$Id)

    if ($null -eq $Tree) { return $null }
    return $Tree.widgets | Where-Object { $_.id -eq $Id } | Select-Object -First 1
}

# The tree as it stands, kept under the round and input it belongs to so a download reads as the sequence
# that was driven.
function Read-Tree {
    param([string]$Round, [string]$After)

    $tree = Invoke-ServedMethod -Method 'ui:tree'
    $trees.Add([ordered]@{ round = $Round; after = $After; tree = $tree })
    return $tree
}

# What every one of the ten drives is held to: the input reached the widget, and the tree read after it comes
# from a later frame than the one the input's own answer named.
function Test-LandedAfterTheFrameItNamed {
    param($Answer, $Tree, [string]$What)

    if ($null -eq $Answer -or $null -eq $Tree) { return }

    if ($null -ne $Answer.refusal -and $Answer.refusal -ne 'none') {
        $problems.Add("$What was refused as '$($Answer.refusal)'.")
    }

    if ($Answer.frame -le 0) {
        $problems.Add("$What was answered at frame $($Answer.frame), which is no frame of a run.")
    }

    if ($Tree.frame -le $Answer.frame) {
        $problems.Add(
            "$What was applied at frame $($Answer.frame) and the tree after it was taken at frame " +
            "$($Tree.frame), which is not a later frame.")
    }
}

# The five inputs of one round, each followed by the tree it shows in. -Held says the run is paused, which is
# what lets a check compare two reads of the same widget: with the simulation running, a tick between them can
# have moved what they are compared on. Whether it really is held is checked by the tick either side of the
# round, not here.
function Invoke-TheFiveInputs {
    param([string]$Round, [switch]$Held)

    $before = Read-Tree -Round $Round -After 'nothing'
    $textBefore = (Get-Widget -Tree $before -Id $field).text
    if ($null -eq $textBefore) { $textBefore = '' }

    $clicked = Invoke-ServedMethod -Method 'ui:click' -Takes @('--widget', $stepButton)
    $afterClick = Read-Tree -Round $Round -After 'a click on a button'
    Test-LandedAfterTheFrameItNamed -Answer $clicked -Tree $afterClick -What "$Round, the click on the button"
    $button = Get-Widget -Tree $afterClick -Id $stepButton
    if ($null -ne $button -and -not $button.state.pressed) {
        $problems.Add("$Round, the button the click landed on does not read as pressed in the tree after it.")
    }

    $sorted = Invoke-ServedMethod -Method 'ui:sort' -Takes @('--widget', $table, '--column', "$readingColumn")
    $afterSort = Read-Tree -Round $Round -After 'a click on a table header'
    Test-LandedAfterTheFrameItNamed -Answer $sorted -Tree $afterSort -What "$Round, the press on the header"
    $sortedTable = Get-Widget -Tree $afterSort -Id $table
    if ($null -ne $sortedTable -and $sortedTable.state.sortedColumn -ne $readingColumn) {
        $problems.Add(
            "$Round, the table is sorted by column $($sortedTable.state.sortedColumn), " +
            "not the $readingColumn its header was pressed on.")
    }

    $tabbed = Invoke-ServedMethod -Method 'ui:navigate' -Takes @('--action', 'economicon.ui:focus-the-next')
    $afterTab = Read-Tree -Round $Round -After 'Tab'
    Test-LandedAfterTheFrameItNamed -Answer $tabbed -Tree $afterTab -What "$Round, Tab"
    if ($null -ne $tabbed) {
        if ([string]::IsNullOrEmpty($tabbed.widget)) {
            $problems.Add("$Round, Tab moved the keyboard onto no widget of a screen full of them.")
        }
        else {
            $took = Get-Widget -Tree $afterTab -Id $tabbed.widget
            if ($null -ne $took -and -not $took.focused) {
                $problems.Add(
                    "$Round, Tab answered '$($tabbed.widget)' and the tree after it does not show it " +
                    "holding the keyboard.")
            }
        }
    }

    # The keyboard goes to the table before the arrow key: an arrow is the focused widget's own move, and
    # Tab above left the keyboard wherever the screen's order put it.
    $null = Invoke-ServedMethod -Method 'ui:focus' -Takes @('--widget', $table)
    $onTheTable = Read-Tree -Round $Round -After 'the keyboard given to the table'
    $rowBefore = (Get-Widget -Tree $onTheTable -Id $table).state.selectedRow

    $arrowed = Invoke-ServedMethod -Method 'ui:navigate' -Takes @('--action', 'economicon.ui:move-down')
    $afterArrow = Read-Tree -Round $Round -After 'an arrow key'
    Test-LandedAfterTheFrameItNamed -Answer $arrowed -Tree $afterArrow -What "$Round, the arrow key"
    if ($null -ne $arrowed -and $arrowed.widget -ne $table) {
        $problems.Add(
            "$Round, the arrow key was answered by '$($arrowed.widget)' and not by the table holding the " +
            "keyboard; an arrow key is the focused widget's own move.")
    }

    # Which row it moved onto is the table's own order, and a sorted table's rows are not its source rows in
    # order, so what is held here is that it moved: one row down is what the tests of the screen itself
    # prove, on a table nothing has sorted (tests/SampleScreen.Run.Tests/SampleScreenInputTests.cs). Only
    # while the run is held: a tick of the running round republishes the rows and re-sorts them, which moves
    # the selected row without any key being pressed.
    $movedTable = Get-Widget -Tree $afterArrow -Id $table
    if ($Held -and $null -ne $movedTable -and $null -ne $rowBefore -and
        $movedTable.state.selectedRow -eq $rowBefore) {
        $problems.Add(
            "$Round, the arrow key left the table on row $rowBefore, which is the row it was already on.")
    }

    $typedIn = Invoke-ServedMethod -Method 'ui:type' -Takes @('--widget', $field, '--text', $typed)
    $afterTyping = Read-Tree -Round $Round -After 'typed text'
    Test-LandedAfterTheFrameItNamed -Answer $typedIn -Tree $afterTyping -What "$Round, the typed text"
    $typedField = Get-Widget -Tree $afterTyping -Id $field
    if ($null -ne $typedField -and $typedField.text -ne "$textBefore$typed") {
        $problems.Add(
            "$Round, the field holds '$($typedField.text)' and not the '$textBefore$typed' that was typed " +
            "into it.")
    }
}

$line = @()
if ($Assembly) { $line += $Assembly }
$line += @(
    '--control', $runFolderPath
    '--tick', "$Tick"
    '--size', "${Width}x${Height}"
)

$run = Start-Redirected -FileName $Sample -Line $line

# Both streams are read before anything waits on the run: a run that fills a pipe while nothing drains it
# stops there, and the report of a 1080p run is more than a pipe holds.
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
    # Held at a tick first: the screen answers an input with no tick of the simulation behind it, which is
    # what the tick either side of this round says.
    $paused = Invoke-ServedMethod -Method 'world:pause'
    Invoke-TheFiveInputs -Round 'held at a tick' -Held
    $stillAt = Invoke-ServedMethod -Method 'world:tick'
    if ($null -ne $paused -and $null -ne $stillAt -and $stillAt.tick -ne $paused.tick) {
        $problems.Add(
            "the run was held at tick $($paused.tick) and the five inputs left it at tick " +
            "$($stillAt.tick); a held run runs no tick for an input.")
    }

    # And then with the simulation running, where every frame is also taking a new publication.
    $resumed = Invoke-ServedMethod -Method 'world:resume'
    Invoke-TheFiveInputs -Round 'running'
    $ranOn = Invoke-ServedMethod -Method 'world:tick'
    if ($null -ne $resumed -and $null -ne $ranOn -and $ranOn.tick -le $resumed.tick) {
        $problems.Add(
            "the resumed run was at tick $($resumed.tick) and is still at $($ranOn.tick); " +
            "the running round ran no tick at all.")
    }

    $null = Invoke-ServedMethod -Method 'host:stop'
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
Set-Content -LiteralPath $repliedTo -Value (ConvertTo-Json -Depth 10 -InputObject @($requests)) -NoNewline
Set-Content -LiteralPath $treesTo -Value (ConvertTo-Json -Depth 10 -InputObject @($trees)) -NoNewline

if ($run.ExitCode -ne 0) {
    # The sample's own codes: 3 is a machine that cannot render, 2 a command line it would not take, and
    # anything else a run that started and did not finish.
    $problems.Add($(switch ($run.ExitCode) {
                3 { "$name cannot render on this machine (the sample exited 3)." }
                2 { "$name refused the command line (the sample exited 2)." }
                default { "$name exited $($run.ExitCode)." }
            }))
}

$report = $null
try { $report = $printed | ConvertFrom-Json } catch { $report = $null }

if ($null -eq $report) {
    if ($served) { $problems.Add("$name printed no report that can be read.") }
}
else {
    Set-Content -LiteralPath $reportedTo -Value $printed -NoNewline
    if ($report.width -ne $Width) { $problems.Add("$name reported width $($report.width), not the $Width asked for.") }
    if ($report.height -ne $Height) { $problems.Add("$name reported height $($report.height), not the $Height asked for.") }

    "$name  $($report.width)x$($report.height) screen $($report.screen), $($report.widgets) widgets"
    "  $($requests.Count) requests answered and $($trees.Count) trees read, $($report.frames) frames on $($report.gpuBackend)"
}

if ($complained) {
    "  the run complained: $complained"
    $problems.Add("$name complained on its error stream; a run a client drove and stopped complains about nothing.")
}

if ($problems.Count -eq 0) {
    "  held: every one of the five inputs landed in a later frame than the one its answer named, both rounds"
    "  the trees it read are in $treesTo, every reply in $repliedTo"
    exit 0
}

''
"The driven run of the sample screen does not hold:"
$problems | ForEach-Object { "  $_" }
"  what it printed is in $printedTo, what it complained about in $complainedTo"
exit 1
