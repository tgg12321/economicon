# SPDX-License-Identifier: AGPL-3.0-only
#
# CI's live edit of a data mod over the running sample scene: the sample started in mod-development mode with
# the engine's own development tools open and its packs read out of a copy of them, then one file of the data
# mod that patches those tools saved over while the run draws, and what the tools' own screen says afterwards
# read over the control API (work/m5-mod-dev-mode/goal.md, *Done when*, "A data mod's layout edited live").
# Nothing here draws or reloads anything itself: the run does that and `econ call` does the asking, so this
# holds on every machine the sample runs on, including the one where a device can be made on the main thread
# alone and the suite's own case cannot run.
#
# It is one documented line anybody can run by hand, in this checkout, on any machine:
#
#   pwsh -NoProfile -File .github/sample-reload.ps1 -Sample dotnet -Assembly <SampleScene.Run.dll>
#     -Econ dotnet -EconAssembly <econ.dll> -Into <folder> -RunFolder <folder>
#
# What it asks for, in order: the heading of the tools' console as the mod ships it, the same heading after
# the mod's layout file was saved with other words in it, the message after a mistake was saved into that same
# file, the heading again (which still says what is in use), the message after the file was saved fixed, and
# the stop.
#
# What it leaves in -Into, named for the system and architecture it came from, so the downloads of several
# machines can sit in one place:
#
#   sample-<system>-<arch>-reload.json          the report the run printed when it was stopped
#   sample-<system>-<arch>-reload.replies.json  every request and the reply it got
#   sample-<system>-<arch>-reload.stdout.txt    everything the run printed
#   sample-<system>-<arch>-reload.stderr.txt    everything the run complained about
#
# How long each save took to reach the screen is printed and not held to a limit: the one-second budget is
# measured on the owner's own PC with every other timing of this goal (goal.md, *Performance*), and a build
# server reads a saved file through whatever file system and virtual disk it was given. What is held here is
# that the save arrives at all, that a mistake is named in the mod's own pack, file and line, and that a file
# saved fixed clears it.
#
# Exit code 0 = the live edit holds, 1 = it does not, with every reason named.

[CmdletBinding()]
param(
    # The sample to run: the runtime for a regular build, with -Assembly naming its SampleScene.Run.dll, or
    # the published binary on its own.
    [Parameter(Mandatory)][string]$Sample,
    [string]$Assembly,

    # The engine CLI the client requests go through, the same way.
    [Parameter(Mandatory)][string]$Econ,
    [string]$EconAssembly,

    # Where the report, the replies and the two streams are left.
    [Parameter(Mandatory)][string]$Into,

    # The folder the run serves control out of.
    [Parameter(Mandatory)][string]$RunFolder,

    # Room for the tools' own panel and the scene behind it, as the suite's own case runs them.
    [int]$Width = 1024,
    [int]$Height = 768,
    [int]$Seed = 1,
    [long]$Tick = 5,

    # How long any one request, and the whole wait for a save to arrive, may take.
    [int]$TimeoutSeconds = 120,

    # A shown window, for a run made by hand on a machine with a screen.
    [switch]$Visible
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

# The mod the sample ships for this: a data mod of its own, which patches one widget of the tools' console
# and carries no code. These are its pack id, the file a modder edits and the widget it patches.
$theMod = 'SampleToolsModPack'
$theModsId = 'sample.tools.mod'
$theLayoutFile = 'defs/tools.json'
$theHeading = 'economicon.devtools:console-heading'
$theFaultStrip = 'economicon.devtools:reload-fault'
$whatTheModShips = "Console, from the sample's mod"

$system = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
$architecture = "$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)".ToLowerInvariant()
$name = "sample-$system-$architecture-reload"

$null = New-Item -ItemType Directory -Force -Path $Into
$reportedTo = Join-Path $Into "$name.json"
$repliedTo = Join-Path $Into "$name.replies.json"
$printedTo = Join-Path $Into "$name.stdout.txt"
$complainedTo = Join-Path $Into "$name.stderr.txt"
foreach ($stale in @($reportedTo, $repliedTo, $printedTo, $complainedTo)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Force }
}

if (Test-Path -LiteralPath $RunFolder) { Remove-Item -LiteralPath $RunFolder -Recurse -Force }
$null = New-Item -ItemType Directory -Force -Path $RunFolder
$runFolderPath = (Get-Item -LiteralPath $RunFolder).FullName

$problems = [System.Collections.Generic.List[string]]::new()
$requests = [System.Collections.Generic.List[object]]::new()

# The packs this run reads: a copy of the ones the build left beside the program, because this script saves
# over one of their files. Nothing of the build output is written, so the captures and fingerprints of the
# same machine read exactly the content their own steps were given.
$ranFrom = if ($Assembly) { $Assembly } else { $Sample }
$beside = Split-Path -Parent (Resolve-Path -LiteralPath $ranFrom)
$shipped = Join-Path $beside 'samples'
if (-not (Test-Path -LiteralPath (Join-Path $shipped $theMod))) {
    "No content to edit: '$shipped' holds no '$theMod'."
    exit 1
}

$content = Join-Path $RunFolder 'content'
Copy-Item -LiteralPath $shipped -Destination $content -Recurse -Force
$theFile = Join-Path (Join-Path $content $theMod) `
    ($theLayoutFile -replace '/', [System.IO.Path]::DirectorySeparatorChar)

# Start-Process is not used: its argument list is joined into one string, and ProcessStartInfo.ArgumentList
# escapes each argument for the platform it is on, which a folder path has to rely on.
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

# One request of the served run, through the client that ships. Every request and its reply is kept, so a
# failed run reads as the sequence it got through and not as one message. Polls are not kept: a wait of a
# hundred readings of the same screen would bury the run in its own log.
function Invoke-ServedMethod {
    param([string]$Method, [switch]$Polling)

    $line = @()
    if ($EconAssembly) { $line += $EconAssembly }
    $line += @('call', $Method, '--run', $runFolderPath)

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

    if (-not $Polling) {
        $requests.Add([ordered]@{
                method = $Method
                exitCode = $client.ExitCode
                reply = $answer
                complained = $complained
            })
    }

    if ($client.ExitCode -ne 0 -and -not $Polling) {
        $problems.Add("'$Method' was refused with code $($client.ExitCode): $complained$printed")
    }

    if ($null -eq $answer -or $null -eq $answer.result) {
        if (-not $Polling) { $problems.Add("'$Method' answered nothing that can be read as a result: $printed") }
        return $null
    }

    return $answer.result
}

# What one widget of the tools' screen says, out of the widget tree the frame that served the reading had
# laid out. Empty for a widget that is not there, which a wait reads as 'not yet'.
function Get-WidgetText {
    param([string]$Widget, [switch]$Polling)

    $tree = Invoke-ServedMethod -Method 'ui:tree' -Polling:$Polling
    if ($null -eq $tree) { return '' }

    foreach ($each in $tree.widgets) {
        if ($each.id -eq $Widget) { return "$($each.text)" }
    }

    return ''
}

# The mod's whole layout file, as an editor saves it: one patch of the tools' console heading.
function Save-TheHeadingSaying {
    param([string]$Text, [switch]$AsANumber)

    $said = if ($AsANumber) { $Text } else { "`"$Text`"" }
    Set-Content -LiteralPath $theFile -NoNewline -Value @"
[
  {
    "type": "engine:widget",
    "id": "$theHeading",
    "patch": { "text": $said }
  }
]
"@
}

# A save waited out by reading the screen over and over, and how long the wait took. A reading is a whole
# client process, so the number printed is the save's own time plus however long one more reading takes.
function Wait-ForTheScreen {
    param([scriptblock]$Until, [string]$What)

    $waited = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (& $Until) -and $waited.Elapsed.TotalSeconds -lt $TimeoutSeconds) { }
    $waited.Stop()
    if ($waited.Elapsed.TotalSeconds -ge $TimeoutSeconds) {
        $problems.Add("$What never reached the screen within $TimeoutSeconds seconds.")
        return
    }

    "  $What  reached the running screen in $([math]::Round($waited.Elapsed.TotalMilliseconds)) ms"
}

$line = @()
if ($Assembly) { $line += $Assembly }
$line += @(
    '--control', $runFolderPath
    '--seed', "$Seed"
    '--tick', "$Tick"
    '--size', "${Width}x${Height}"
    '--variant', 'modded'
    '--open-the-tools'
    '--mod-development'
    '--content', (Get-Item -LiteralPath $content).FullName
)

if ($Visible) { $line += '--window' }

$run = Start-Redirected -FileName $Sample -Line $line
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
    $shipping = Get-WidgetText -Widget $theHeading
    if ($shipping -ne $whatTheModShips) {
        $problems.Add("the run started on a heading saying '$shipping', not the mod's own '$whatTheModShips'.")
    }

    # One save of other words, waited out: the whole point, a modder's edit of a data mod reaching a running
    # screen with nothing restarted.
    $saidInstead = "Console, saved while it ran on $system"
    Save-TheHeadingSaying -Text $saidInstead
    Wait-ForTheScreen -What "the saved layout" -Until {
        (Get-WidgetText -Widget $theHeading -Polling) -eq $saidInstead
    }

    # A mistake saved into the same file: a number where the heading's words belong.
    Save-TheHeadingSaying -Text '7' -AsANumber
    Wait-ForTheScreen -What "the saved mistake" -Until {
        (Get-WidgetText -Widget $theFaultStrip -Polling).Length -gt 0
    }

    $fault = Get-WidgetText -Widget $theFaultStrip
    $keptShowing = Get-WidgetText -Widget $theHeading
    if (-not $fault.StartsWith("$theModsId/${theLayoutFile}:")) {
        $problems.Add(
            "the mistake is reported as '$fault', which does not name '$theModsId/$theLayoutFile' and a line.")
    }

    if ($fault -notmatch 'wrong-field-type') {
        $problems.Add("the mistake is reported as '$fault', which does not say what is wrong with it.")
    }

    if ($keptShowing -ne $saidInstead) {
        $problems.Add("the refused save left the heading saying '$keptShowing', not the '$saidInstead' in use.")
    }

    # And the file saved fixed, as a modder saves it once the message says what is wrong with it.
    $saidAfterwards = "Console, saved again on $system"
    Save-TheHeadingSaying -Text $saidAfterwards
    Wait-ForTheScreen -What "the file saved fixed" -Until {
        (Get-WidgetText -Widget $theHeading -Polling) -eq $saidAfterwards
    }

    $cleared = Get-WidgetText -Widget $theFaultStrip
    if ($cleared.Length -gt 0) {
        $problems.Add("the file saved fixed left the message '$cleared' on the screen.")
    }

    $null = Invoke-ServedMethod -Method 'host:stop'
}

if (-not $run.WaitForExit($TimeoutSeconds * 1000)) {
    $run.Kill($true)
    $problems.Add("$name was stopped but had not left within $TimeoutSeconds seconds.")
}

$run.WaitForExit()
$printed = $printing.GetAwaiter().GetResult()
$complained = $complaining.GetAwaiter().GetResult()
Set-Content -LiteralPath $printedTo -Value $printed -NoNewline
Set-Content -LiteralPath $complainedTo -Value $complained -NoNewline
Set-Content -LiteralPath $repliedTo -Value (ConvertTo-Json -Depth 10 -InputObject @($requests)) -NoNewline

if ($run.ExitCode -ne 0) {
    # The sample's own codes: 3 is a machine that cannot render, 2 a command line it would not take.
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
    if (-not $report.developmentTools) {
        $problems.Add("$name reports a build with no development tools in it, so nothing was watched.")
    }

    if ($report.packs -notcontains $theModsId) {
        $problems.Add("$name loaded no '$theModsId', so there was no data mod to edit.")
    }

    "$name  $($report.width)x$($report.height) variant $($report.variant), $($report.packs.Count) packs"
    "  $($report.frames) frames on $($report.gpuBackend), tools drawn in $($report.toolsQuadsDrawn) quads"
    if ($null -ne $report.presentationReloads) {
        $saves = $report.presentationReloads
        "  the run saw $($saves.savesSeen) saves, read the packs $($saves.reads) times, " +
        "and put $($saves.reloads) of those reads on the screen"
    }
}

if ($complained) {
    "  the run complained: $complained"
    $problems.Add("$name complained on its error stream; a run a client drove and stopped complains about nothing.")
}

if ($problems.Count -eq 0) {
    "  held: a data mod's layout edited live, with every reply in $repliedTo"
    exit 0
}

''
"The live edit of the sample's data mod does not hold:"
$problems | ForEach-Object { "  $_" }
"  what it printed is in $printedTo, what it complained about in $complainedTo"
exit 1
