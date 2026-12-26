# SPDX-License-Identifier: AGPL-3.0-only
#
# The milestone's one driven run of everything a game shows: the sample screen and, over the sample scene's
# own running screen, the engine's development tools, every one of them reached by widget ID over the control
# API with the client that ships (work/m5-acceptance/goal.md, "End to end by widget ID"). Nothing here draws,
# ticks or decides anything itself: the runs do the drawing and `econ call` does the asking.
#
# Two runs, one of each sample, each a program of its own with its own window and its own run folder. They are
# the samples' own documented command lines with --capture <picture> replaced by --control <run folder>:
#
#   SampleScreen.Run --control <run folder> --tick 20 --size 1920x1080
#   SampleScene.Run  --control <run folder> --seed 1 --tick 5 --size 2560x1440 --variant base
#                    --mod-development --open-the-tools
#
#   pwsh -NoProfile -File .github/ui-acceptance.ps1 -Screen dotnet -ScreenAssembly <SampleScreen.Run.dll>
#     -Scene dotnet -SceneAssembly <SampleScene.Run.dll> -Econ dotnet -EconAssembly <econ.dll>
#     -Into <folder> -RunFolder <folder>
#
# What the client drives on the sample screen, held at a tick, is the five inputs the epic names:
#
#   a click on a button          ui:click    on the toolbar's bound button
#   a click on a table header    ui:sort     on the ten thousand row table, by one of its columns
#   focus                       ui:navigate economicon.ui:focus-the-next
#   an arrow key                ui:navigate economicon.ui:move-down, inside the focused table
#   typed text                  ui:type     into the toolbar's field
#
# What it drives over the scene's running screen, with the tools opened by the key their own pack binds to
# them (--open-the-tools presses it before any client reaches the run, so the tools are open and reading them
# is proof the key landed):
#
#   the console    runs the command the sample's module registered, and a method of this run's own control
#                  API, and shows what each answered in its transcript
#   the inspector  opens a store of the world and shows its rows, pages the world's own listing forward and
#                  back, and shows a def with the pack every one of its fields came from
#   the plots      adds a plot of a metric series the run publishes and draws it as a chart with points on it
#   the profiler   lists the world's systems by module with their tick times, and the frame's own passes
#
# After every input the tree is read and the effect checked in it, and the frame the tree was taken at is held
# against the frame the input's own answer named: the tree must come from a later frame than the input was
# applied at. Exactly one frame later is what the tests of the screens themselves prove; a run free-running on
# a hosted machine draws thousands of frames a second, so what can be held here is the order and not the exact
# frame.
#
# Which tool each step drove is named in the log and in the summary, so a tool left undriven is a failure with
# a name rather than a silence.
#
# What it leaves in -Into, named for the system and architecture it came from, so the downloads of several
# machines can sit in one place, with <run> being 'screen' or 'tools':
#
#   ui-<system>-<arch>-<run>.json             the report the run printed when it was stopped
#   ui-<system>-<arch>-<run>.replies.json     every request of that run and the reply it got
#   ui-<system>-<arch>-<run>.trees.json       every tree the client read, by the step it followed
#   ui-<system>-<arch>-<run>.stdout.txt       everything the run printed
#   ui-<system>-<arch>-<run>.stderr.txt       everything the run complained about
#
# The stream files are always written, including when a run served nothing: they are what a failure is read
# from. Anything of these names an earlier run left behind is removed first, so nothing old can be read as
# this run's.
#
# Exit code 0 = every step of both runs held, 1 = one did not, with every reason named.

[CmdletBinding()]
param(
    # The sample screen to run: the runtime for a regular build, with -ScreenAssembly naming its
    # SampleScreen.Run.dll, or the published binary on its own. The sample scene the same way.
    [Parameter(Mandatory)][string]$Screen,
    [string]$ScreenAssembly,
    [Parameter(Mandatory)][string]$Scene,
    [string]$SceneAssembly,

    # The engine CLI the client requests go through, the same way.
    [Parameter(Mandatory)][string]$Econ,
    [string]$EconAssembly,

    # Where the reports, the replies, the trees and the streams of both runs are left.
    [Parameter(Mandatory)][string]$Into,

    # Where the two runs serve control out of: each gets a folder of its own under this one.
    [Parameter(Mandatory)][string]$RunFolder,

    # The specification. The screen's defaults are the size its layout file is written in, which is the size
    # its widgets are laid out at. The scene's are larger than a capture of the tools is taken at: the panel
    # lays its seven tools out in 900 by 700 logical pixels, and a target that does not hold the whole of it
    # leaves a tool's own buttons under its neighbour, where a click by ID is refused as covered.
    [long]$ScreenTick = 20,
    [int]$ScreenWidth = 1920,
    [int]$ScreenHeight = 1080,
    [long]$SceneTick = 5,
    [int]$SceneWidth = 2560,
    [int]$SceneHeight = 1440,

    # How long a run is given to serve, each request to be answered, and a tool to show what a click asked
    # for. A run loads packs and makes a device first, which a busy hosted runner can take a minute over;
    # five minutes is the point at which it is not slow but stuck, and a stuck run must be stopped rather
    # than hang the job.
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what each run did with its exit code and everything it kept, which is more use
# in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The widgets of the sample screen's own layout the five inputs reach, as its layout file names them.
$stepButton = 'samplescreen:step'
$table = 'samplescreen:entries'
$field = 'samplescreen:note'

# Which column the table is sorted by: its readings, which are not the order it starts in.
$readingColumn = 2

# What is typed into the field.
$typed = 'note'

# The widgets of the development tools' own layout, as the economicon.devtools pack names them, tool by tool.
$consoleEntry = 'economicon.devtools:console-entry'
$consoleRun = 'economicon.devtools:console-run'
$consoleTranscript = 'economicon.devtools:console-transcript'
$inspectorQuery = 'economicon.devtools:inspector-query'
$inspectorOpen = 'economicon.devtools:inspector-open'
$inspectorHolds = 'economicon.devtools:inspector-what-it-holds'
$inspectorForward = 'economicon.devtools:inspector-forward'
$inspectorBack = 'economicon.devtools:inspector-back'
$inspectorPage = 'economicon.devtools:inspector-page'
$inspectorRows = 'economicon.devtools:inspector-rows'
$inspectorStores = 'economicon.devtools:inspector-stores'
$inspectorDef = 'economicon.devtools:inspector-def'
$plotSeries = 'economicon.devtools:plot-series'
$plotAdd = 'economicon.devtools:plot-add'
$plotted = 'economicon.devtools:plots-plotted'
$firstPlot = 'economicon.devtools:plot-1'
$profilerSystemsButton = 'economicon.devtools:profiler-systems-button'
$profilerSystems = 'economicon.devtools:profiler-systems'
$profilerFramePasses = 'economicon.devtools:profiler-frame-passes'

# What the tools are asked for over the scene's own world: a store of it with rows to show, a def of its
# content whose fields each name the pack they came from, and a metric series the engine publishes every tick.
$storeAsked = 'sample:things'
$defAsked = 'def/sample:thing-001'
$seriesAsked = 'engine:publications.rows'

# The line the sample's own module registered a command for, and the method of this run's control API the
# console runs beside it: the tick, which the host answers off its own counters inside the frame the console
# is drawn in.
$theModulesCommand = 'recolour'
$theRunsOwnMethod = 'world:tick'

# The tools this script drives, so one of them left out is a failure with a name rather than a silence. The
# three that change the run - the tunables panel, the time controls and the replay scrubber - are not in this
# list yet; they join it with the step that drives them.
$theToolsDriven = @('the console', 'the inspector', 'the plots', 'the profiler view')

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()

$null = New-Item -ItemType Directory -Force -Path $Into
$intoPath = (Get-Item -LiteralPath $Into).FullName
$null = New-Item -ItemType Directory -Force -Path $RunFolder
$runsPath = (Get-Item -LiteralPath $RunFolder).FullName

$problems = [System.Collections.Generic.List[string]]::new()
$drove = [System.Collections.Generic.List[string]]::new()

# The run being driven now: its name, where it serves, and everything it has been asked and has shown. Set by
# Start-TheRun and read by every function below, so a reply and a tree are always filed under the run they
# came from.
$script:runName = ''
$script:runFolderPath = ''
$script:requests = $null
$script:trees = $null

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

function Get-RunPath {
    param([string]$Name)

    return Join-Path $intoPath "ui-$system-$architecture-$Name"
}

# One request of the run being driven, through the client that ships. Every request and its reply is kept,
# whatever it answered, so a failed run reads as the sequence it got through and not as one message.
function Invoke-ServedMethod {
    param([string]$Method, [string[]]$Takes = @(), [switch]$Quietly)

    $line = @()
    if ($EconAssembly) { $line += $EconAssembly }
    $line += @('call', $Method, '--run', $script:runFolderPath) + $Takes

    $client = Start-Redirected -FileName $Econ -Line $line
    $printing = $client.StandardOutput.ReadToEndAsync()
    $complaining = $client.StandardError.ReadToEndAsync()
    if (-not $client.WaitForExit($TimeoutSeconds * 1000)) {
        $client.Kill($true)
        $problems.Add("$($script:runName): '$Method' was not answered within $TimeoutSeconds seconds.")
    }

    $client.WaitForExit()
    $printed = $printing.GetAwaiter().GetResult()
    $complained = $complaining.GetAwaiter().GetResult()

    $answer = $null
    try { $answer = $printed | ConvertFrom-Json } catch { $answer = $null }

    # A read taken while waiting for a tool to show something is asked over and over; keeping every one of
    # them would bury the drives it was waiting for. The drives themselves are always kept.
    if (-not $Quietly) {
        $script:requests.Add([ordered]@{
                method = $Method
                takes = $Takes
                exitCode = $client.ExitCode
                reply = $answer
                complained = $complained
            })
    }

    if ($client.ExitCode -ne 0) {
        $problems.Add("$($script:runName): '$Method' was refused with code $($client.ExitCode): $complained$printed")
    }

    if ($null -eq $answer -or $null -eq $answer.result) {
        $problems.Add("$($script:runName): '$Method' answered nothing that can be read as a result: $printed")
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

# The tree as it stands, kept under the step it belongs to so a download reads as the sequence that was
# driven. The limit is the whole of either screen: the tools' own tree is over a hundred widgets.
function Read-Tree {
    param([string]$After, [switch]$Quietly)

    $tree = Invoke-ServedMethod -Method 'ui:tree' -Takes @('--limit', '400') -Quietly:$Quietly
    if (-not $Quietly) {
        $script:trees.Add([ordered]@{ after = $After; tree = $tree })
    }

    return $tree
}

# What one widget of the screen being driven says now, read off the tree the frame the request was served at
# laid out.
function Get-WidgetText {
    param([string]$Id, [switch]$Quietly)

    $widget = Get-Widget -Tree (Read-Tree -After "the text of $Id" -Quietly:$Quietly) -Id $Id
    if ($null -eq $widget) { return $null }
    if ($null -eq $widget.text) { return '' }
    return "$($widget.text)"
}

# Reads frames until a tool says what the step is waiting for, or names it as a failure: a click never waits
# for the answer it asked for, so this is what a developer watching the panel does.
function Wait-ForTheTool {
    param([string]$Widget, [scriptblock]$Until, [string]$What)

    $waited = [System.Diagnostics.Stopwatch]::StartNew()
    $said = ''
    while ($waited.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $said = Get-WidgetText -Id $Widget -Quietly
        if ($null -eq $said) { $said = '' }
        if (& $Until $said) {
            return $said
        }
    }

    $problems.Add("$($script:runName): $What within $TimeoutSeconds seconds. It says: '$said'.")
    return $said
}

# What every drive of either screen is held to: the input reached the widget, and the tree read after it comes
# from a later frame than the one the input's own answer named.
function Test-LandedAfterTheFrameItNamed {
    param($Answer, $Tree, [string]$What)

    if ($null -eq $Answer -or $null -eq $Tree) { return }

    if ($null -ne $Answer.refusal -and $Answer.refusal -ne 'none') {
        $problems.Add("$($script:runName): $What was refused as '$($Answer.refusal)'.")
    }

    if ($Answer.frame -le 0) {
        $problems.Add("$($script:runName): $What was answered at frame $($Answer.frame), which is no frame of a run.")
    }

    if ($Tree.frame -le $Answer.frame) {
        $problems.Add(
            "$($script:runName): $What was applied at frame $($Answer.frame) and the tree after it was taken " +
            "at frame $($Tree.frame), which is not a later frame.")
    }
}

# One input by widget ID with the tree read after it, held to the frame its answer named. Answers the tree, so
# a step reads the effect off the frame the check was made on.
function Invoke-Input {
    param([string]$Method, [string[]]$Takes, [string]$What)

    $answer = Invoke-ServedMethod -Method $Method -Takes $Takes
    $tree = Read-Tree -After $What
    Test-LandedAfterTheFrameItNamed -Answer $answer -Tree $tree -What $What
    return $tree
}

# Empties one of the tools' fields with no keyboard: the field is given the keyboard, which a click on the
# button beside it took away, and the two editing actions a person would press then take all of what stood in
# it. Nothing else can clear a field an earlier step typed into.
function Clear-Field {
    param([string]$Widget)

    $null = Invoke-ServedMethod -Method 'ui:focus' -Takes @('--widget', $Widget)
    $null = Invoke-ServedMethod -Method 'ui:edit' -Takes @('--action', 'economicon.ui:select-all')
    $null = Invoke-ServedMethod -Method 'ui:edit' -Takes @('--action', 'economicon.ui:delete-back')
}

# Starts one of the samples and waits until a client could find it through its run folder.
function Start-TheRun {
    param([string]$Name, [string]$Program, [string]$Assembly, [string[]]$Line)

    $script:runName = $Name
    $script:runFolderPath = Join-Path $runsPath $Name
    $script:requests = [System.Collections.Generic.List[object]]::new()
    $script:trees = [System.Collections.Generic.List[object]]::new()

    # A run folder holding an earlier run's connection file would send this run's client to a world that is
    # gone.
    if (Test-Path -LiteralPath $script:runFolderPath) {
        Remove-Item -LiteralPath $script:runFolderPath -Recurse -Force
    }

    $null = New-Item -ItemType Directory -Force -Path $script:runFolderPath

    $started = @()
    if ($Assembly) { $started += $Assembly }
    $started += @('--control', $script:runFolderPath) + $Line

    $run = Start-Redirected -FileName $Program -Line $started
    $printing = $run.StandardOutput.ReadToEndAsync()
    $complaining = $run.StandardError.ReadToEndAsync()

    $connection = Join-Path $script:runFolderPath 'control.json'
    $waited = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path -LiteralPath $connection) -and -not $run.HasExited -and
        $waited.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Milliseconds 200
    }

    if (-not (Test-Path -LiteralPath $connection)) {
        $problems.Add("$Name served nothing out of '$($script:runFolderPath)' within $TimeoutSeconds seconds.")
        return [ordered]@{ process = $run; printing = $printing; complaining = $complaining; served = $false }
    }

    return [ordered]@{ process = $run; printing = $printing; complaining = $complaining; served = $true }
}

# Stops the run, waits for it to leave, writes everything it printed and everything the client asked it, and
# answers the report it printed, or null where it printed none that can be read.
function Stop-TheRun {
    param($Run, [int]$Width, [int]$Height)

    if ($Run.served) {
        $null = Invoke-ServedMethod -Method 'host:stop'
    }

    $name = $script:runName
    $process = $Run.process
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        $process.Kill($true)
        $problems.Add("$name was stopped but had not left within $TimeoutSeconds seconds.")
    }

    # Waits for the streams to close as well as the process to leave, which is what flushes the last of them.
    $process.WaitForExit()
    $printed = $Run.printing.GetAwaiter().GetResult()
    $complained = $Run.complaining.GetAwaiter().GetResult()

    $path = Get-RunPath -Name $name
    Set-Content -LiteralPath "$path.stdout.txt" -Value $printed -NoNewline
    Set-Content -LiteralPath "$path.stderr.txt" -Value $complained -NoNewline
    Set-Content -LiteralPath "$path.replies.json" `
        -Value (ConvertTo-Json -Depth 12 -InputObject @($script:requests)) -NoNewline
    Set-Content -LiteralPath "$path.trees.json" `
        -Value (ConvertTo-Json -Depth 12 -InputObject @($script:trees)) -NoNewline

    if ($process.ExitCode -ne 0) {
        # The samples' own codes: 3 is a machine that cannot render, 2 a command line one would not take, and
        # anything else a run that started and did not finish.
        $problems.Add($(switch ($process.ExitCode) {
                    3 { "$name cannot render on this machine (the sample exited 3)." }
                    2 { "$name refused the command line (the sample exited 2)." }
                    default { "$name exited $($process.ExitCode)." }
                }))
    }

    $report = $null
    try { $report = $printed | ConvertFrom-Json } catch { $report = $null }

    if ($null -eq $report) {
        if ($Run.served) { $problems.Add("$name printed no report that can be read.") }
    }
    else {
        Set-Content -LiteralPath "$path.json" -Value $printed -NoNewline
        if ($report.width -ne $Width) {
            $problems.Add("$name reported width $($report.width), not the $Width asked for.")
        }

        if ($report.height -ne $Height) {
            $problems.Add("$name reported height $($report.height), not the $Height asked for.")
        }
    }

    if ($complained) {
        "  $name complained: $complained"
        $problems.Add("$name complained on its error stream; a run a client drove and stopped complains about nothing.")
    }

    "  $name  $($script:requests.Count) requests answered, $($script:trees.Count) trees read"
    return $report
}

# ----------------------------------------------------------------------------------------------------------
# The sample screen: the five inputs the epic names, each by widget ID, with the run held at a tick. Held
# because the arrow key's own check compares two reads of the same table: a tick between them republishes its
# rows and re-sorts them, which moves the selected row with no key pressed.
# ----------------------------------------------------------------------------------------------------------
$screenRun = Start-TheRun -Name 'screen' -Program $Screen -Assembly $ScreenAssembly -Line @(
    '--tick', "$ScreenTick"
    '--size', "${ScreenWidth}x${ScreenHeight}"
)

if ($screenRun.served) {
    $paused = Invoke-ServedMethod -Method 'world:pause'
    $before = Read-Tree -After 'nothing'
    $textBefore = (Get-Widget -Tree $before -Id $field).text
    if ($null -eq $textBefore) { $textBefore = '' }

    $afterClick = Invoke-Input -Method 'ui:click' -Takes @('--widget', $stepButton) -What 'the click on the button'
    $button = Get-Widget -Tree $afterClick -Id $stepButton
    if ($null -ne $button -and -not $button.state.pressed) {
        $problems.Add("screen: the button the click landed on does not read as pressed in the tree after it.")
    }

    $afterSort = Invoke-Input -Method 'ui:sort' -Takes @('--widget', $table, '--column', "$readingColumn") `
        -What 'the press on the table header'
    $sortedTable = Get-Widget -Tree $afterSort -Id $table
    if ($null -ne $sortedTable -and $sortedTable.state.sortedColumn -ne $readingColumn) {
        $problems.Add(
            "screen: the table is sorted by column $($sortedTable.state.sortedColumn), " +
            "not the $readingColumn its header was pressed on.")
    }

    $tabbed = Invoke-ServedMethod -Method 'ui:navigate' -Takes @('--action', 'economicon.ui:focus-the-next')
    $afterTab = Read-Tree -After 'the focus moved on'
    Test-LandedAfterTheFrameItNamed -Answer $tabbed -Tree $afterTab -What 'the focus moved on'
    if ($null -ne $tabbed) {
        if ([string]::IsNullOrEmpty($tabbed.widget)) {
            $problems.Add("screen: the focus moved onto no widget of a screen full of them.")
        }
        else {
            $took = Get-Widget -Tree $afterTab -Id $tabbed.widget
            if ($null -ne $took -and -not $took.focused) {
                $problems.Add(
                    "screen: the focus was answered by '$($tabbed.widget)' and the tree after it does not " +
                    "show it holding the keyboard.")
            }
        }
    }

    # The keyboard goes to the table before the arrow key: an arrow is the focused widget's own move, and the
    # step above left the keyboard wherever the screen's order put it.
    $null = Invoke-ServedMethod -Method 'ui:focus' -Takes @('--widget', $table)
    $onTheTable = Read-Tree -After 'the keyboard given to the table'
    $rowBefore = (Get-Widget -Tree $onTheTable -Id $table).state.selectedRow

    $arrowed = Invoke-ServedMethod -Method 'ui:navigate' -Takes @('--action', 'economicon.ui:move-down')
    $afterArrow = Read-Tree -After 'the arrow key'
    Test-LandedAfterTheFrameItNamed -Answer $arrowed -Tree $afterArrow -What 'the arrow key'
    if ($null -ne $arrowed -and $arrowed.widget -ne $table) {
        $problems.Add(
            "screen: the arrow key was answered by '$($arrowed.widget)' and not by the table holding the " +
            "keyboard; an arrow key is the focused widget's own move.")
    }

    $movedTable = Get-Widget -Tree $afterArrow -Id $table
    if ($null -ne $movedTable -and $null -ne $rowBefore -and $movedTable.state.selectedRow -eq $rowBefore) {
        $problems.Add("screen: the arrow key left the table on row $rowBefore, which it was already on.")
    }

    $afterTyping = Invoke-Input -Method 'ui:type' -Takes @('--widget', $field, '--text', $typed) `
        -What 'the typed text'
    $typedField = Get-Widget -Tree $afterTyping -Id $field
    if ($null -ne $typedField -and $typedField.text -ne "$textBefore$typed") {
        $problems.Add(
            "screen: the field holds '$($typedField.text)' and not the '$textBefore$typed' typed into it.")
    }

    # A held run answers an input with no tick of the simulation behind it, which is what the tick either side
    # of the five says.
    $stillAt = Invoke-ServedMethod -Method 'world:tick'
    if ($null -ne $paused -and $null -ne $stillAt -and $stillAt.tick -ne $paused.tick) {
        $problems.Add(
            "screen: the run was held at tick $($paused.tick) and the five inputs left it at tick " +
            "$($stillAt.tick); a held run runs no tick for an input.")
    }

    $drove.Add('the sample screen: a button, a table header, the focus, an arrow key and typed text')
}

$screenReport = Stop-TheRun -Run $screenRun -Width $ScreenWidth -Height $ScreenHeight
if ($null -ne $screenReport) {
    "  screen  $($screenReport.width)x$($screenReport.height) screen $($screenReport.screen), " +
    "$($screenReport.widgets) widgets, $($screenReport.frames) frames on $($screenReport.gpuBackend)"
}

# ----------------------------------------------------------------------------------------------------------
# The sample scene with the development tools opened by the key their own pack binds to them: the four tools
# that read the run, each driven by widget ID and read back off the tools' own widget tree.
# ----------------------------------------------------------------------------------------------------------
$toolsRun = Start-TheRun -Name 'tools' -Program $Scene -Assembly $SceneAssembly -Line @(
    '--seed', '1'
    '--tick', "$SceneTick"
    '--size', "${SceneWidth}x${SceneHeight}"
    '--variant', 'base'
    '--mod-development'
    '--open-the-tools'
)

if ($toolsRun.served) {
    # The tools answer a read only while they are open, so a tree at all is the bound key having landed.
    $opened = Read-Tree -After 'the tools opened by their bound key'
    if ($null -eq $opened -or $opened.total -le 1) {
        $problems.Add("tools: the key the tools' pack binds opened no screen of theirs to read.")
    }

    # The console: the command the sample's own module registered, and a method of this run's control API.
    Clear-Field -Widget $consoleEntry
    $null = Invoke-Input -Method 'ui:type' -Takes @('--widget', $consoleEntry, '--text', $theModulesCommand) `
        -What "the module's own command typed into the console"
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $consoleRun) `
        -What "the console run of '$theModulesCommand'"
    # The transcript keeps every line the session ran, so a line that was run shows in it and not at its start.
    $ranTheCommand = Wait-ForTheTool -Widget $consoleTranscript `
        -Until { param($said) $said.Contains("> $theModulesCommand`n") } `
        -What "the console showed what '$theModulesCommand' answered"
    if (-not $ranTheCommand.Contains("> $theModulesCommand`n")) {
        $problems.Add("tools: the console's transcript does not show '$theModulesCommand' and an answer.")
    }

    Clear-Field -Widget $consoleEntry
    $null = Invoke-Input -Method 'ui:type' -Takes @('--widget', $consoleEntry, '--text', $theRunsOwnMethod) `
        -What 'a method of this run typed into the console'
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $consoleRun) `
        -What "the console run of '$theRunsOwnMethod'"
    $ranTheMethod = Wait-ForTheTool -Widget $consoleTranscript `
        -Until { param($said) $said.Contains("> $theRunsOwnMethod`n") } `
        -What "the console showed what '$theRunsOwnMethod' answered"
    $answeredTheMethod = $ranTheMethod.Substring(
        $ranTheMethod.IndexOf("> $theRunsOwnMethod`n", [System.StringComparison]::Ordinal) + $theRunsOwnMethod.Length + 3)
    if ($answeredTheMethod -notmatch '"tick"') {
        $problems.Add(
            "tools: the console answered '$theRunsOwnMethod' with '$answeredTheMethod', which is not the " +
            'JSON the same method answers a client.')
    }

    $drove.Add("the console: '$theModulesCommand', the command the sample's module registered, and " +
        "'$theRunsOwnMethod', a method of this run's own control API")

    # The inspector: a store of the world opened and its rows shown.
    Clear-Field -Widget $inspectorQuery
    $null = Invoke-Input -Method 'ui:type' -Takes @('--widget', $inspectorQuery, '--text', $storeAsked) `
        -What 'the store typed into the inspector'
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $inspectorOpen) -What 'the inspector opened it'
    $storePage = Wait-ForTheTool -Widget $inspectorPage `
        -Until { param($said) $said.StartsWith("${storeAsked}: ") } `
        -What "the inspector showed a page of '$storeAsked'"
    $storeRows = Get-WidgetText -Id $inspectorRows
    if ([string]::IsNullOrWhiteSpace($storeRows) -or $storeRows -eq 'Nothing shown yet.') {
        $problems.Add("tools: the inspector opened '$storeAsked' and shows none of its rows.")
    }

    # And the world's own listing, paged forward and back: a page a glance holds, with the rest behind the
    # two buttons, is what every answer of the tools is bounded to (.claude/rules/visibility.md).
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $inspectorHolds) `
        -What 'the inspector listed what the world holds'
    $firstPage = Wait-ForTheTool -Widget $inspectorPage `
        -Until { param($said) $said -match ' of (\d+)' -and [int]$Matches[1] -gt 16 } `
        -What 'the inspector listed more of the world than one page holds'
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $inspectorForward) `
        -What 'the inspector paged forward'
    $nextPage = Wait-ForTheTool -Widget $inspectorPage `
        -Until { param($said) $said -ne $firstPage } -What 'the inspector moved onto the next page'
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $inspectorBack) `
        -What 'the inspector paged back'
    $backAgain = Wait-ForTheTool -Widget $inspectorPage `
        -Until { param($said) $said -eq $firstPage } -What 'the inspector came back to the page it was on'
    if ($nextPage -eq $firstPage -or $backAgain -ne $firstPage) {
        $problems.Add(
            "tools: the inspector's pages read '$firstPage' then '$nextPage' then '$backAgain'; paging " +
            'forward and back does not move it off and onto the page it was showing.')
    }

    # And a def of the run's content, every field of it naming the pack it came from.
    Clear-Field -Widget $inspectorQuery
    $null = Invoke-Input -Method 'ui:type' -Takes @('--widget', $inspectorQuery, '--text', $defAsked) `
        -What 'the def typed into the inspector'
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $inspectorOpen) -What 'the inspector opened the def'
    $null = Wait-ForTheTool -Widget $inspectorPage `
        -Until { param($said) $said.StartsWith("${defAsked}: ") } `
        -What "the inspector showed the fields of '$defAsked'"
    $defShown = Get-WidgetText -Id $inspectorDef
    $fieldsWithNoPack = @(
        $defShown -split "`n" | Where-Object { $_.Trim() -and $_ -notmatch '\[[^\]]+\]$' })
    if ($fieldsWithNoPack.Count -gt 0) {
        $problems.Add(
            "tools: the inspector shows $($fieldsWithNoPack.Count) field(s) of '$defAsked' with no pack " +
            "named: '$($fieldsWithNoPack -join "', '")'.")
    }

    $drove.Add("the inspector: the store '$storeAsked' ($storePage), the world's listing paged forward and " +
        "back, and '$defAsked' with the pack of every field")

    # The plots: a metric series this run publishes, plotted as a chart with points on it.
    Clear-Field -Widget $plotSeries
    $null = Invoke-Input -Method 'ui:type' -Takes @('--widget', $plotSeries, '--text', $seriesAsked) `
        -What 'the series typed into the plots panel'
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $plotAdd) -What 'the plot added'
    $null = Wait-ForTheTool -Widget $plotted -Until { param($said) $said.Contains($seriesAsked) } `
        -What "the plots panel said it is plotting '$seriesAsked'"
    $chart = Get-Widget -Tree (Read-Tree -After 'the plot drawn') -Id $firstPlot
    if ($null -eq $chart) {
        $problems.Add("tools: the plots panel holds no chart '$firstPlot' to have plotted into.")
    }
    elseif ($chart.state.series -lt 1 -or $chart.state.points -lt 1) {
        $problems.Add(
            "tools: the chart of '$seriesAsked' draws $($chart.state.series) series and " +
            "$($chart.state.points) points; a plot of a series the run publishes draws at least one of each.")
    }
    else {
        $drove.Add("the plots: '$seriesAsked' drawn as $($chart.state.series) series of " +
            "$($chart.state.points) points")
    }

    # The profiler view: the world's systems by module with their tick times, and the frame's own passes.
    $null = Invoke-Input -Method 'ui:click' -Takes @('--widget', $profilerSystemsButton) `
        -What 'the profiler asked for the systems'
    $systems = Wait-ForTheTool -Widget $profilerSystems `
        -Until { param($said) $said -and $said -ne 'Nothing shown yet.' } `
        -What 'the profiler listed the systems of the world'
    $modules = @($systems -split "`n" | Where-Object { $_ -and -not $_.StartsWith(' ') })
    $timed = @($systems -split "`n" | Where-Object { $_ -match '^\s+\S+ \S+( [\d.]+){3}$' })
    if ($modules.Count -lt 1 -or $timed.Count -lt 1) {
        $problems.Add(
            "tools: the profiler lists $($modules.Count) module(s) and $($timed.Count) timed system(s); " +
            'a run of this world has systems of its own and of the engine, each with its tick times.')
    }

    $passes = Get-WidgetText -Id $profilerFramePasses
    $passesTimed = @($passes -split "`n" | Where-Object { $_ -match '^\S+ [\d.]+$' })
    if ($passesTimed.Count -lt 1) {
        $problems.Add(
            "tools: the profiler shows the frame's passes as '$passes', which names no pass with a time.")
    }

    $drove.Add("the profiler view: $($timed.Count) systems under $($modules.Count) modules with their tick " +
        "times, and $($passesTimed.Count) passes of the frame with theirs")
}

$toolsReport = Stop-TheRun -Run $toolsRun -Width $SceneWidth -Height $SceneHeight
if ($null -ne $toolsReport) {
    "  tools   $($toolsReport.width)x$($toolsReport.height), the tools drew $($toolsReport.toolsQuadsDrawn) " +
    "shapes and $($toolsReport.toolsGlyphsDrawn) characters over $($toolsReport.figuresDrawn) figures"
    if ($toolsReport.toolsQuadsDrawn -le 0 -or $toolsReport.toolsGlyphsDrawn -le 0) {
        $problems.Add('tools: the run drew none of the tools, so the key their pack binds opened nothing.')
    }
}

# Which tool of the epic's list was driven, and which was not: a tool left undriven is a failure with a name
# rather than a silence a reader of a CI log has to notice.
''
'Driven by widget ID over the control API:'
$drove | ForEach-Object { "  $_" }
$undriven = @($theToolsDriven | Where-Object {
        $tool = $_
        -not ($drove | Where-Object { $_.StartsWith("${tool}:") })
    })
if ($undriven.Count -gt 0) {
    $problems.Add("these tools of the milestone's list were not driven at all: $($undriven -join ', ').")
}

if ($problems.Count -eq 0) {
    "  every step held, and every one of them landed in a later frame than the one its answer named"
    "  the trees both runs read are beside their replies in $intoPath"
    exit 0
}

''
'The driven run of the screens and the tools does not hold:'
$problems | ForEach-Object { "  $_" }
"  what each run printed is in $intoPath, beside what it complained about"
exit 1
