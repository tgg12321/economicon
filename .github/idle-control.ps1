# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's driven game of the idle sample: the game started with --control behind the hidden window every run of it
# draws into, and played from a new game to a saved game carried on, by widget ID alone, over the control API with the client that ships
# (work/m7-idle-game/goal.md, *Agents can play it*). Nothing here renders, ticks or decides anything itself:
# the game does the playing and `econ call` does the asking.
#
#   pwsh -NoProfile -File .github/idle-control.ps1 -Game dotnet -Assembly <IdleGame.Run.dll>
#     -Econ dotnet -EconAssembly <econ.dll> -Into <folder> -RunFolder <folder> -Saves <folder>
#     -PlayerFolder <folder>
#
# Three runs of the game, one after another, each a program of its own with its own window and its own run
# folder:
#
#   played      a new game: switch selling on its own on, build a workshop, buy an upgrade, save the game,
#               and stop. Every one of those is a click on a widget by the ID the base pack's layout gave it.
#   carried on  the same slot loaded again: the game runs the ticks it missed while it was put down, is held
#               still, hashes its state, and goes on being played by another click.
#   live        the same slot loaded with no time away carried on at all, sent to the tick the carried-on run
#               was held at, and hashed there. The two hashes must be equal: a game carried on for the ticks
#               it missed stands in the same state as the same game played those ticks.
#
# The world is held still for all of it (`world:pause`), and the coins a purchase needs are earned by sending
# the run on to a tick (`world:run-to`) rather than by waiting in real time: what the game earns over a stretch
# of ticks is the same on every machine, and a test that waited for a clock would take minutes and read
# differently on a slow one. A click's command runs at the next tick, so a step follows every click that gives
# one.
#
# What it leaves in -Into, named for the system and architecture it came from, so the downloads of several
# machines can sit in one place:
#
#   idle-<system>-<arch>-<run>.png            a picture of the frame the run was last holding
#   idle-<system>-<arch>-<run>.json           the report the run printed when it was stopped
#   idle-<system>-<arch>-<run>.replies.json   every request of that run and the reply it got
#   idle-<system>-<arch>-<run>.stdout.txt     everything the run printed
#   idle-<system>-<arch>-<run>.stderr.txt     everything the run complained about
#
# The stream files are always written, including when a run served nothing: they are what a failure is read
# from. Anything of these names an earlier run left behind is removed before this one, so nothing old can be
# read as this run's.
#
# Every way this could go green having played nothing is a failure with a reason of its own: a run that never
# served, a request that was not answered, a machine that cannot render, a save that never reached its slot,
# a report that cannot be read, a purchase that changed nothing, and two hashes that differ.
#
# Exit code 0 = the game was played and carried on, 1 = it was not, with every reason named.

[CmdletBinding()]
param(
    # The game to run: the runtime for a regular build, with -Assembly naming its IdleGame.Run.dll, or the
    # published binary on its own.
    [Parameter(Mandatory)][string]$Game,
    [string]$Assembly,

    # The engine CLI the client requests go through, the same way: the runtime with -EconAssembly naming its
    # econ.dll, or the published binary on its own.
    [Parameter(Mandatory)][string]$Econ,
    [string]$EconAssembly,

    # Where the pictures, the reports, the replies and the streams are left.
    [Parameter(Mandatory)][string]$Into,

    # The folder the three runs serve control out of, one folder of its own under it each. Its own, not -Into:
    # a run's pictures are named for the request that asked for them, and only the ones kept are copied out
    # under names a machine can be read from.
    [Parameter(Mandatory)][string]$RunFolder,

    # The folder the save slots live in. Its own, so nothing of the machine's own player folder is read or
    # written: a game that named none would save into the folder of whoever is logged in.
    [Parameter(Mandatory)][string]$Saves,

    # The folder the player's own settings live in, for the same reason: a run handed one never reaches the
    # place the system keeps them (work/m7-idle-game/plan.json, T8).
    [Parameter(Mandatory)][string]$PlayerFolder,

    # The game played. The window is the size the base pack's own panel fits in (420 by 620 pixels), and the
    # seed is what makes two runs of this line play the same game.
    [int]$Seed = 1,
    [int]$Width = 480,
    [int]$Height = 700,

    # How many ticks the run is sent on at a time while it earns the coins a purchase needs, and how many
    # times over. A new game earns about half a coin a tick, the first workshop costs 17 and the upgrade a
    # click picks costs 500, so one stretch buys the workshop and two or three buy the upgrade.
    [int]$EarningTicks = 700,
    [int]$MostStretches = 8,

    # How far past the tick the carried-on run was held at the two runs are compared, which is room for the
    # ticks the live run plays while it is starting: it carries no time away on, so its world runs at the
    # game's own twenty a second from the moment it loads until a pause holds it. A minute of that.
    [int]$HeadroomTicks = 1200,

    # How long a run is given to serve, each request to be answered, and a save to reach its slot. A run loads
    # packs and makes a device first, which a busy hosted runner can take a minute over; five minutes is the
    # point at which it is not slow but stuck, and a stuck run must be stopped rather than hang the job.
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says what a run did with its exit code and everything it kept, which is more use in
# a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The widgets the base pack's layout gives the screens of this game, which is all this script knows of it.
$toTheMarket = 'idle.screens:workshops-to-market'
$toTheUpgrades = 'idle.screens:market-to-upgrades'
$fromTheUpgrades = 'idle.screens:upgrades-to-workshops'
$switchSelling = 'idle.screens:switch-auto-sell'
$buyAWorkshop = 'idle.screens:buy-workshop'
$buyAnUpgrade = 'idle.screens:buy-upgrade'
$saveTheGame = 'idle.screens:save-game'
$theKinds = 'idle.screens:kinds'
$theUpgrades = 'idle.screens:upgrades-table'
$theWorkshopsPurse = 'idle.screens:workshops-purse'
$theUpgradesPurse = 'idle.screens:upgrades-purse'

# The columns those two tables show each number in, which is the order the rows the game publishes declare
# their fields in (IdleGame.Presentation, KindRow and UpgradeRow): the name content gave the row comes first,
# so its numbers start at the column after. Named here because a column read one place along asks for a whole
# number and is handed a name, which ends this script in its first seconds
# (Economicon.Quality.Tests, IdleControlColumnsTests).
$standingColumn = 1
$nextCostColumn = 2
$upgradeCostColumn = 1
$upgradeBoughtColumn = 2

# The slot the game is saved into and loaded from, which is the first a player chooses: the game's own timer
# writes slot 0, and these runs have the timer off anyway.
$slot = 1

# How long the run is left running between a pause and the reading that proves the pause held. The game plays
# at twenty ticks a second, so a tick would arrive within this if anything were still advancing it.
$settleMilliseconds = 400

# The most ticks stepped while measuring what one tick of play earns, which is a second of play at the game's
# twenty ticks a second. A game holding coins enough to buy a workshop has been earning for hundreds of ticks,
# so a second of it with nothing to show is a game that stopped earning, not a slow one.
$mostStepsToACoin = 20

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()

$null = New-Item -ItemType Directory -Force -Path $Into
$intoPath = (Get-Item -LiteralPath $Into).FullName

# A run folder holding an earlier run's connection file would send this run's client to a world that is gone,
# and a slot an earlier run saved would be loaded as this run's own save.
foreach ($stale in @($RunFolder, $Saves, $PlayerFolder)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Recurse -Force }
}

$null = New-Item -ItemType Directory -Force -Path $RunFolder
$null = New-Item -ItemType Directory -Force -Path $Saves
$null = New-Item -ItemType Directory -Force -Path $PlayerFolder
$runRoot = (Get-Item -LiteralPath $RunFolder).FullName
$savesPath = (Get-Item -LiteralPath $Saves).FullName
$playerPath = (Get-Item -LiteralPath $PlayerFolder).FullName
$slotFile = Join-Path $savesPath "slot-$slot.esav"

$problems = [System.Collections.Generic.List[string]]::new()

# What each run came to, printed when the verdict is. The lines are collected rather than written where they
# are found because a function that both writes a line and answers a value answers both of them together.
$notes = [System.Collections.Generic.List[string]]::new()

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

# One run of the game, started and waited for until a client could find it through its run folder. The streams
# are read from the moment it starts: a run that fills a pipe while nothing drains it stops there.
function Start-Game {
    param([string]$Named, [string[]]$Takes)

    $folder = Join-Path $runRoot $Named
    $null = New-Item -ItemType Directory -Force -Path $folder
    $line = @()
    if ($Assembly) { $line += $Assembly }
    $line += @(
        '--control', $folder
        '--saves', $savesPath
        '--player-folder', $playerPath
        '--seed', "$Seed"
        '--size', "${Width}x${Height}"
        # The game's own timer never writes a slot in these runs: every save here is one a click asked for.
        '--autosave-seconds', '0'
    ) + $Takes

    $process = Start-Redirected -FileName $Game -Line $line
    $run = [ordered]@{
        name = $Named
        folder = $folder
        process = $process
        printing = $process.StandardOutput.ReadToEndAsync()
        complaining = $process.StandardError.ReadToEndAsync()
        requests = [System.Collections.Generic.List[object]]::new()
        served = $false
    }

    $connection = Join-Path $folder 'control.json'
    $waited = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path -LiteralPath $connection) -and -not $process.HasExited -and
        $waited.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Milliseconds 200
    }

    $run.served = Test-Path -LiteralPath $connection
    if (-not $run.served) {
        $problems.Add("the $Named run served nothing out of '$folder' within $TimeoutSeconds seconds.")
    }

    return $run
}

# One request of a served run, through the client that ships. Every request and its reply is kept, whatever it
# answered, so a run that failed reads as the sequence it got through and not as one message.
function Invoke-ServedMethod {
    param($Run, [string]$Method, [string[]]$Takes = @())

    if (-not $Run.served) { return $null }

    $line = @()
    if ($EconAssembly) { $line += $EconAssembly }
    $line += @('call', $Method, '--run', $Run.folder) + $Takes

    $client = Start-Redirected -FileName $Econ -Line $line
    $printing = $client.StandardOutput.ReadToEndAsync()
    $complaining = $client.StandardError.ReadToEndAsync()
    if (-not $client.WaitForExit($TimeoutSeconds * 1000)) {
        $client.Kill($true)
        $problems.Add("'$Method' of the $($Run.name) run was not answered within $TimeoutSeconds seconds.")
    }

    $client.WaitForExit()
    $printed = $printing.GetAwaiter().GetResult()
    $complained = $complaining.GetAwaiter().GetResult()

    $answer = $null
    try { $answer = $printed | ConvertFrom-Json } catch { $answer = $null }

    $Run.requests.Add([ordered]@{
            method = $Method
            takes = $Takes
            exitCode = $client.ExitCode
            reply = $answer
            complained = $complained
        })

    if ($client.ExitCode -ne 0) {
        $problems.Add("'$Method' of the $($Run.name) run was refused with code $($client.ExitCode): $complained$printed")
    }

    if ($null -eq $answer -or $null -eq $answer.result) {
        $problems.Add("'$Method' of the $($Run.name) run answered nothing that can be read as a result: $printed")
        return $null
    }

    return $answer.result
}

# The widgets of the screen a run is showing, by their IDs, as `ui:tree` answers them.
function Get-Screen {
    param($Run)

    $tree = Invoke-ServedMethod -Run $Run -Method 'ui:tree'
    if ($null -eq $tree) { return $null }

    $widgets = @{}
    foreach ($widget in $tree.widgets) { $widgets[$widget.id] = $widget }
    return $widgets
}

# The coins the purse of a screen says the player has, read off the widget's own wording rather than from
# anything the run was asked for separately: what the player sees is what this script holds the game to.
function Get-Purse {
    param($Widgets, [string]$Named)

    if ($null -eq $Widgets -or -not $Widgets.ContainsKey($Named)) {
        $problems.Add("the screen on view holds no purse called '$Named'.")
        return $null
    }

    $said = $Widgets[$Named].text
    if ($said -match '(\d+)') { return [long]$Matches[1] }

    $problems.Add("the purse says '$said', which holds no number of coins.")
    return $null
}

# One cell of one row of a table of the screen, as a whole number.
function Get-Cell {
    param($Widgets, [string]$Table, [int]$Row, [int]$Column)

    if ($null -eq $Widgets -or -not $Widgets.ContainsKey($Table)) {
        $problems.Add("the screen on view holds no table called '$Table'.")
        return $null
    }

    $rows = @($Widgets[$Table].rows.rows)
    if ($rows.Count -le $Row) {
        $problems.Add("the table '$Table' holds $($rows.Count) rows, so it has no row $Row.")
        return $null
    }

    return [long]$rows[$Row].cells[$Column]
}

# Clicks one widget by ID and runs the one tick the command it gives is carried out at. A click that was
# refused reached no widget, which is a problem named here rather than a step that quietly did nothing.
function Invoke-Click {
    param($Run, [string]$Widget, [switch]$Gives)

    $clicked = Invoke-ServedMethod -Run $Run -Method 'ui:click' -Takes @('--widget', $Widget)
    if ($null -ne $clicked -and $clicked.refusal -ne 'none') {
        $problems.Add("the pointer could not reach '$Widget' of the $($Run.name) run: $($clicked.refusal).")
    }

    if ($Gives) { $null = Invoke-ServedMethod -Run $Run -Method 'world:step' }
    return $clicked
}

# Holds the run still and proves it: a pause whose tick the run has passed by the time it is read did not
# hold, which is what happens while the game is still running the ticks it missed. Answers the tick it stands
# at, or null where it never stood still.
function Wait-ForAStill {
    param($Run)

    for ($attempt = 0; $attempt -lt $MostStretches; $attempt++) {
        $paused = Invoke-ServedMethod -Run $Run -Method 'world:pause'
        if ($null -eq $paused) { return $null }

        Start-Sleep -Milliseconds $settleMilliseconds
        $now = Invoke-ServedMethod -Run $Run -Method 'world:tick'
        if ($null -eq $now) { return $null }

        if ($now.tick -eq $paused.tick) { return [long]$paused.tick }
    }

    $problems.Add("the $($Run.name) run never stood still: a pause left it still reaching new ticks.")
    return $null
}

# Sends the run on until the purse holds what something costs, a stretch of ticks at a time. Answers the coins
# the purse ended with, or null where the game never earned them.
function Wait-ForCoins {
    param($Run, [string]$Purse, [long]$Costing)

    for ($stretch = 0; $stretch -lt $MostStretches; $stretch++) {
        $coins = Get-Purse -Widgets (Get-Screen -Run $Run) -Named $Purse
        if ($null -eq $coins) { return $null }
        if ($coins -ge $Costing) { return $coins }

        $now = Invoke-ServedMethod -Run $Run -Method 'world:tick'
        if ($null -eq $now) { return $null }

        $null = Invoke-ServedMethod -Run $Run -Method 'world:run-to' -Takes @('--tick', "$($now.tick + $EarningTicks)")
    }

    $problems.Add(
        "the $($Run.name) run never earned the $Costing coins it needed over " +
        "$($MostStretches * $EarningTicks) ticks of playing.")
    return $null
}

# What one tick of play earns, measured in the run itself rather than guessed. A click's command runs at the
# next tick, and that tick is a tick of play like any other: the workshops' output reaches the market in it and
# the sale pays into the same purse a purchase takes its cost out of. The game earns in whole coins every few
# ticks rather than a little every tick, so one step can measure nothing and still be followed by a tick that
# earns: the run is stepped, with nothing bought, until a step earns, and what that step earned is what a tick
# of play earns here. Answers that with the purse the last step left, which is the purse a buy starts from.
function Measure-ATicksEarnings {
    param($Run, [string]$Purse)

    $was = Get-Purse -Widgets (Get-Screen -Run $Run) -Named $Purse
    if ($null -eq $was) { return $null }

    for ($step = 0; $step -lt $mostStepsToACoin; $step++) {
        $null = Invoke-ServedMethod -Run $Run -Method 'world:step'
        $now = Get-Purse -Widgets (Get-Screen -Run $Run) -Named $Purse
        if ($null -eq $now) { return $null }
        if ($now -gt $was) { return [ordered]@{ Earned = $now - $was; Purse = $now } }

        $was = $now
    }

    $problems.Add(
        "the $($Run.name) run earned nothing over $mostStepsToACoin ticks of playing, with the coins a " +
        'workshop costs already in its purse, so what one of its ticks earns cannot be measured.')
    return $null
}

# A picture of the frame the run is holding, written into the run's own folder and copied out under the name
# this machine is read by.
function Save-Picture {
    param($Run)

    $taken = Invoke-ServedMethod -Run $Run -Method 'world:screenshot'
    if ($null -eq $taken) { return }

    if (-not (Test-Path -LiteralPath $taken.path)) {
        $problems.Add("the picture of the $($Run.name) run was answered as '$($taken.path)', where there is none.")
        return
    }

    Copy-Item -LiteralPath $taken.path -Destination (Join-Path $intoPath "$(Get-Name $Run.name).png") -Force
}

function Get-Name {
    param([string]$Run)

    return "idle-$system-$architecture-$Run"
}

# Stops the run, waits for it to leave, and answers the report it printed. Everything it printed, complained
# about and was asked is written out first, so a run that failed leaves its evidence either way.
function Stop-Game {
    param($Run)

    $null = Invoke-ServedMethod -Run $Run -Method 'host:stop'
    $process = $Run.process
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        $process.Kill($true)
        $problems.Add("the $($Run.name) run was stopped but had not left within $TimeoutSeconds seconds.")
    }

    # Waits for the streams to close as well as the process to leave, which is what flushes the last of them.
    $process.WaitForExit()
    $printed = $Run.printing.GetAwaiter().GetResult()
    $complained = $Run.complaining.GetAwaiter().GetResult()
    $name = Get-Name $Run.name
    Set-Content -LiteralPath (Join-Path $intoPath "$name.stdout.txt") -Value $printed -NoNewline
    Set-Content -LiteralPath (Join-Path $intoPath "$name.stderr.txt") -Value $complained -NoNewline
    Set-Content -LiteralPath (Join-Path $intoPath "$name.replies.json") -NoNewline `
        -Value (ConvertTo-Json -Depth 10 -InputObject @($Run.requests))

    if ($process.ExitCode -ne 0) {
        # The game's own codes: 3 is a machine that cannot render, 2 a command line it would not take, and
        # anything else a run that started and did not finish.
        $problems.Add($(switch ($process.ExitCode) {
                    3 { "the $($Run.name) run cannot render on this machine (the game exited 3)." }
                    2 { "the $($Run.name) run refused the command line (the game exited 2)." }
                    default { "the $($Run.name) run exited $($process.ExitCode)." }
                }))
    }

    if ($complained) {
        $notes.Add("the $($Run.name) run complained: $complained")
        $problems.Add("the $($Run.name) run complained on its error stream; a run a client stopped complains about nothing.")
    }

    $report = $null
    try { $report = $printed | ConvertFrom-Json } catch { $report = $null }

    if ($null -eq $report) {
        if ($Run.served) { $problems.Add("the $($Run.name) run printed no report that can be read.") }
        return $null
    }

    Set-Content -LiteralPath (Join-Path $intoPath "$name.json") -Value $printed -NoNewline
    $notes.Add(
        "the $($Run.name) run reached tick $($report.tick) over $($report.frames) frames on " +
        "$($report.gpuBackend), answering $($Run.requests.Count) requests")
    return $report
}

foreach ($stale in Get-ChildItem -LiteralPath $intoPath -Filter "idle-$system-$architecture-*" -ErrorAction SilentlyContinue) {
    Remove-Item -LiteralPath $stale.FullName -Force
}

# The new game: played by widget ID from nothing to a save of its own.
$played = Start-Game -Named 'played' -Takes @('--save-slot', "$slot")
$playedReport = $null
if ($played.served) {
    $null = Wait-ForAStill -Run $played

    # Selling on its own, so the workshops' output becomes coins: a new game sells nothing and earns nothing
    # until a player says so.
    $null = Invoke-Click -Run $played -Widget $toTheMarket
    $null = Invoke-Click -Run $played -Widget $switchSelling -Gives

    $null = Invoke-Click -Run $played -Widget 'idle.screens:market-to-workshops'
    $nextWorkshop = Get-Cell -Widgets (Get-Screen -Run $played) -Table $theKinds -Row 0 -Column $nextCostColumn
    $aTicksEarnings = $null
    if ($null -ne $nextWorkshop) {
        $null = Wait-ForCoins -Run $played -Purse $theWorkshopsPurse -Costing $nextWorkshop
        $aTicksEarnings = Measure-ATicksEarnings -Run $played -Purse $theWorkshopsPurse
    }

    $beforeTheWorkshop = if ($null -eq $aTicksEarnings) { $null } else { $aTicksEarnings.Purse }
    $standing = Get-Cell -Widgets (Get-Screen -Run $played) -Table $theKinds -Row 0 -Column $standingColumn
    $null = Invoke-Click -Run $played -Widget $buyAWorkshop -Gives
    $boughtAt = Invoke-ServedMethod -Run $played -Method 'world:tick'
    $builtWidgets = Get-Screen -Run $played
    $built = Get-Cell -Widgets $builtWidgets -Table $theKinds -Row 0 -Column $standingColumn
    $afterTheWorkshop = Get-Purse -Widgets $builtWidgets -Named $theWorkshopsPurse
    if ($null -ne $standing -and $null -ne $built -and $built -ne $standing + 1) {
        $problems.Add("a click on the build button left $built workshops of the first kind standing, not $($standing + 1).")
    }

    if ($null -ne $aTicksEarnings -and $null -ne $boughtAt) {
        $notes.Add(
            "the played run bought its workshop at tick $($boughtAt.tick), where a tick of play earns " +
            "$($aTicksEarnings.Earned) coins")
    }

    # What the buy charged, which is the cost the kinds table shows, with the earnings of the tick that carried
    # it allowed and nothing else: a buy that took less than the cost, or nothing at all, leaves the purse
    # holding more than its tick could have earned.
    if ($null -ne $beforeTheWorkshop -and $null -ne $afterTheWorkshop -and $null -ne $nextWorkshop -and
        $afterTheWorkshop -gt $beforeTheWorkshop - $nextWorkshop + $aTicksEarnings.Earned) {
        $problems.Add(
            "the purse went from $beforeTheWorkshop to $afterTheWorkshop over a workshop costing $nextWorkshop, " +
            "which is more than it was left with by a tick earning $($aTicksEarnings.Earned).")
    }

    # The upgrade a click on the table picks, which is the row the pointer lands on: a player picks a row and
    # presses the button beneath it, and what that costs is the table's to say.
    $null = Invoke-Click -Run $played -Widget 'idle.screens:workshops-to-upgrades'
    $null = Invoke-Click -Run $played -Widget $theUpgrades
    $onTheUpgrades = Get-Screen -Run $played
    $picked = if ($null -eq $onTheUpgrades) { 0 } else { [int]$onTheUpgrades[$theUpgrades].state.selectedRow }
    $upgradeCost = Get-Cell -Widgets $onTheUpgrades -Table $theUpgrades -Row $picked -Column $upgradeCostColumn
    if ($null -ne $upgradeCost) {
        $null = Wait-ForCoins -Run $played -Purse $theUpgradesPurse -Costing $upgradeCost
    }

    $null = Invoke-Click -Run $played -Widget $buyAnUpgrade -Gives
    $bought = Get-Cell -Widgets (Get-Screen -Run $played) -Table $theUpgrades -Row $picked -Column $upgradeBoughtColumn
    if ($null -ne $bought -and $bought -ne 1) {
        $problems.Add("a click on the buy button left the upgrade of row $picked unbought.")
    }

    # The save a player asks for by hand, taken at the next tick and written on a thread of the game's own, so
    # the file is waited for rather than assumed.
    $null = Invoke-Click -Run $played -Widget $fromTheUpgrades
    $null = Invoke-Click -Run $played -Widget $saveTheGame -Gives
    $waited = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path -LiteralPath $slotFile) -and $waited.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Milliseconds 200
    }

    if (-not (Test-Path -LiteralPath $slotFile)) {
        $problems.Add("no save reached slot $slot at '$slotFile' within $TimeoutSeconds seconds.")
    }

    Save-Picture -Run $played
}

# Stopped whatever it served, so a run that never served still leaves its streams to be read.
$playedReport = Stop-Game -Run $played

if ($null -ne $playedReport) {
    if ($playedReport.saves.written -ne 1) {
        $problems.Add("the played run wrote $($playedReport.saves.written) saves, not the one a click asked for.")
    }

    if ($null -eq $playedReport.saves.slots[$slot].tick) {
        $problems.Add("slot $slot holds no saved game: $($playedReport.saves.slots[$slot].refused)")
    }

    if ($playedReport.readings.bought -ne 1) {
        $problems.Add("the played run reports $($playedReport.readings.bought) upgrades bought, not the one it bought.")
    }
}

# The same slot loaded again: the game runs the ticks it missed, and is played on from where it was left.
$carriedOn = Start-Game -Named 'carried-on' -Takes @('--load', "$slot")
$carriedOnReport = $null
$carriedOnStill = $null
$carriedOnHash = $null
if ($carriedOn.served) {
    $heldAt = Wait-ForAStill -Run $carriedOn

    # Sent a little further than the pause left it, so the live run below has room to be held at the same tick
    # however many of its own it played while it was starting.
    if ($null -ne $heldAt) {
        $carriedOnStill = $heldAt + $HeadroomTicks
        $null = Invoke-ServedMethod -Run $carriedOn -Method 'world:run-to' -Takes @('--tick', "$carriedOnStill")
        $carriedOnHash = Invoke-ServedMethod -Run $carriedOn -Method 'world:state-hash'
    }

    # Playing on by hand from the loaded game, which is what a player comes back to.
    $standing = Get-Cell -Widgets (Get-Screen -Run $carriedOn) -Table $theKinds -Row 0 -Column $standingColumn
    $null = Invoke-Click -Run $carriedOn -Widget $buyAWorkshop -Gives
    $built = Get-Cell -Widgets (Get-Screen -Run $carriedOn) -Table $theKinds -Row 0 -Column $standingColumn
    if ($null -ne $standing -and $null -ne $built -and $built -ne $standing + 1) {
        $problems.Add(
            "a click on the build button of the carried-on game left $built workshops standing, not $($standing + 1).")
    }

    Save-Picture -Run $carriedOn
}

$carriedOnReport = Stop-Game -Run $carriedOn

if ($null -ne $carriedOnReport -and $null -ne $playedReport) {
    $away = $carriedOnReport.timeAway
    if ($away.slot -ne $slot) {
        $problems.Add("the carried-on run carried slot $($away.slot) on, not the $slot it was given.")
    }

    if ($away.refused) { $problems.Add("the carried-on run refused the save: $($away.refused)") }

    if ($away.ticksLeft -ne 0) {
        $problems.Add("the carried-on run left $($away.ticksLeft) of the ticks it missed unrun.")
    }

    $savedAt = $playedReport.saves.slots[$slot].tick
    if ($null -ne $savedAt -and $carriedOnReport.tick -le $savedAt) {
        $problems.Add(
            "the carried-on run reached tick $($carriedOnReport.tick), no further than the $savedAt the save holds.")
    }
}

# The same slot once more with no time away carried on, sent to the tick the carried-on run was held at: the
# state a game reaches by running the ticks it missed must be the state it reaches by playing them.
$live = Start-Game -Named 'live' -Takes @('--load', "$slot", '--away-cap-seconds', '0')
$liveHash = $null
if ($live.served) {
    $still = Wait-ForAStill -Run $live
    if ($null -ne $still -and $null -ne $carriedOnStill) {
        if ($still -gt $carriedOnStill) {
            $problems.Add(
                "the live run stands at tick $still, past the $carriedOnStill the carried-on run was held at, " +
                'so the two cannot be compared.')
        }
        else {
            $null = Invoke-ServedMethod -Run $live -Method 'world:run-to' -Takes @('--tick', "$carriedOnStill")
            $liveHash = Invoke-ServedMethod -Run $live -Method 'world:state-hash'
        }
    }

    Save-Picture -Run $live
}

$null = Stop-Game -Run $live

if ($null -ne $carriedOnHash -and $null -ne $liveHash) {
    $notes.Add(
        "the game carried on to tick $($carriedOnHash.tick) hashes $($carriedOnHash.stateHash), and played " +
        "live to tick $($liveHash.tick) it hashes $($liveHash.stateHash)")
    if ($carriedOnHash.tick -ne $liveHash.tick) {
        $problems.Add("the two runs were hashed at different ticks: $($carriedOnHash.tick) and $($liveHash.tick).")
    }
    elseif ($carriedOnHash.stateHash -ne $liveHash.stateHash) {
        $problems.Add(
            "the game carried on for the ticks it missed hashes $($carriedOnHash.stateHash), and the same game " +
            "played those ticks hashes $($liveHash.stateHash).")
    }
}

$notes | ForEach-Object { "  $_" }

if ($problems.Count -eq 0) {
    "  played, saved, carried on and hashed alike, with every reply in $intoPath"
    exit 0
}

''
'The driven game of the idle sample does not hold:'
$problems | ForEach-Object { "  $_" }
"  what each run printed is in $intoPath"
exit 1
