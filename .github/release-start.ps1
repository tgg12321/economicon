# SPDX-License-Identifier: AGPL-3.0-only
#
# Starts an unpacked release build the way a player's machine does: from the folder the archive was expanded
# into, with no .NET SDK anywhere on the path (work/m7-release-build/goal.md, *Each one runs*). Every other
# job of this workflow runs the game where the SDK that built it is still on the path and the project's own
# build folders are still beside it, so this is the only thing that says anything about the download.
#
#   pwsh -NoProfile -File .github/release-start.ps1 -Build <unpacked folder>
#     -Program <the file a player starts> -Into <folder> -Saves <folder> -PlayerFolder <folder>
#     [-Mods <pack ID>,<pack ID>...]
#
# What it prints, and writes into -Into as release-<system>.json so an agent reads it without the log:
#
#   system, version, files, bytes   what the packing step left in the folder, read from its own report
#   startupSeconds                  from starting the program to the frame it drew, measured here
#   frames, tick                    what that run came to, read from the run's own report
#
# A run of one tick is what is timed: the game draws its first frame before its world can reach tick one, so
# that run is the program started, its content loaded, its device made and a frame drawn, and nothing else.
# The run's own report is kept beside the numbers as release-<system>-startup.json.
#
# -Mods names the packs the run must report having loaded, which is how a build started with mods installed
# beside it (.github/release-mods.ps1) is told from one that quietly played the game alone.
#
# Every way this could go green having started nothing is a failure with a reason of its own: an SDK within
# reach of the program, a folder with no build in it, a program that is not there, a run that refused, a run
# that drew no frame, and a run that did not load a pack it was told to.
#
# Exit code 0 = the build started where a player would start it, 1 = it did not.

[CmdletBinding()]
param(
    # The folder the archive was expanded into, which holds the program and the packing step's own report.
    [Parameter(Mandatory)][string]$Build,

    # The file a player starts, as the packing step named it: the program of the build and not a path.
    [Parameter(Mandatory)][string]$Program,

    # Where the numbers and the run's own report are left.
    [Parameter(Mandatory)][string]$Into,

    # The folder the save slots live in, and the folder the player's own settings live in. Both the run's own,
    # so nothing of the machine's player folder is read or written (.github/idle-control.ps1 does the same).
    [Parameter(Mandatory)][string]$Saves,
    [Parameter(Mandatory)][string]$PlayerFolder,

    # The packs the run must report having loaded, as each pack's own ID: left out, nothing is required of
    # what the run loaded, which is a build with no mods installed beside it. A caller running this script
    # with -File separates them with commas, which is how such a call hands a list over at all.
    [string[]]$Mods = @(),

    # The window the run draws into, the size the base pack's own panel fits in.
    [int]$Width = 480,
    [int]$Height = 700,

    # How long the run is given. It loads packs and makes a device first, which a busy hosted runner can take
    # a minute over; five minutes is the point at which it is not slow but stuck.
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

# pwsh turns a non-zero exit from a native command into a terminating error under that preference. What a run
# did with its exit code and everything it printed is more use in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The report the packing step leaves beside the program, which says what was packed.
$packReport = 'release.json'

function Stop-WithReason {
    param([string]$Reason)

    Write-Host "The release build did not start: $Reason"
    exit 1
}

# An SDK within reach is what makes this whole job prove nothing: a framework-dependent build, or one missing
# a native library, starts perfectly well beside one. Loudly, and before anything else, because the alternative
# is a green job and a download nobody can run.
$sdk = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
if ($sdk) {
    Stop-WithReason "a .NET SDK is on the path at '$($sdk.Source)', so a run here would say nothing about a player's machine."
}

if ($env:DOTNET_ROOT) {
    Stop-WithReason "DOTNET_ROOT names '$env:DOTNET_ROOT', so the program would be handed a runtime of the machine's."
}

if (-not (Test-Path -LiteralPath $Build -PathType Container)) {
    Stop-WithReason "there is no folder at '$Build' to start a build from."
}

$buildPath = (Get-Item -LiteralPath $Build).FullName
$reportFile = Join-Path $buildPath $packReport
if (-not (Test-Path -LiteralPath $reportFile -PathType Leaf)) {
    Stop-WithReason "'$buildPath' holds no $packReport, so nothing there was packed as a release build."
}

$packed = Get-Content -LiteralPath $reportFile -Raw | ConvertFrom-Json
$programFile = Join-Path $buildPath $Program
if (-not (Test-Path -LiteralPath $programFile -PathType Leaf)) {
    Stop-WithReason "'$buildPath' holds no program named '$Program' for a player to start."
}

foreach ($stale in @($Into, $Saves, $PlayerFolder)) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Recurse -Force }
    $null = New-Item -ItemType Directory -Force -Path $stale
}

$intoPath = (Get-Item -LiteralPath $Into).FullName
$savesPath = (Get-Item -LiteralPath $Saves).FullName
$playerPath = (Get-Item -LiteralPath $PlayerFolder).FullName
$runReport = Join-Path $intoPath "release-$($packed.system)-startup.json"

$start = [System.Diagnostics.ProcessStartInfo]::new()
$start.FileName = $programFile

# ProcessStartInfo.ArgumentList escapes each argument for the platform it is on, which the folder paths here
# have to rely on. The game's own timer never writes a slot: this run saves nothing at all.
foreach ($argument in @(
        '--ticks', '1'
        '--size', "${Width}x${Height}"
        '--saves', $savesPath
        '--player-folder', $playerPath
        '--autosave-seconds', '0'
        '--report', $runReport
    )) {
    $start.ArgumentList.Add("$argument")
}

$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.UseShellExecute = $false

# The folder the program is in, so a build that looks for its content beside itself finds it wherever the
# archive was expanded, and nothing of the folder this script was started from is in reach.
$start.WorkingDirectory = $buildPath

$timed = [System.Diagnostics.Stopwatch]::StartNew()
$run = [System.Diagnostics.Process]::Start($start)

# Read from the moment it starts: a run that fills a pipe while nothing drains it stops there.
$printing = $run.StandardOutput.ReadToEndAsync()
$complaining = $run.StandardError.ReadToEndAsync()
if (-not $run.WaitForExit($TimeoutSeconds * 1000)) {
    $run.Kill($true)
    Stop-WithReason "the program was still running $TimeoutSeconds seconds after it was started."
}

$timed.Stop()
$startupSeconds = [math]::Round($timed.Elapsed.TotalSeconds, 2)
$printed = $printing.GetAwaiter().GetResult()
$complained = $complaining.GetAwaiter().GetResult()

# The report the run printed is a screen's whole widget tree and every number the host counted, which is a
# wall of JSON in a log and is kept as a file either way. It is written out only when the run went wrong,
# where it is the only thing there is to read.
if ($run.ExitCode -ne 0) {
    Write-Host $printed
    if ($complained) { Write-Host $complained }
    Stop-WithReason "the program exited with $($run.ExitCode)."
}

if ($complained) { Write-Host $complained }

if (-not (Test-Path -LiteralPath $runReport -PathType Leaf)) {
    Write-Host $printed
    Stop-WithReason "the program wrote no report, so what it played cannot be read."
}

$played = Get-Content -LiteralPath $runReport -Raw | ConvertFrom-Json
if (-not $played.played) {
    Stop-WithReason "the program drew $($played.frames) frames and its world reached tick $($played.tick)."
}

# The mods the run was started with, read back out of what it says it loaded and what it says it would not
# load: a mod installed beside the program that the run left out is this job's failure, not a player's.
foreach ($refused in @($played.refusedMods)) {
    Write-Host "The run would not load a mod beside it: $refused"
}

$loaded = @($played.packs)
$required = @($Mods | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$notLoaded = @($required | Where-Object { $_ -notin $loaded })
if ($notLoaded.Count -gt 0) {
    Stop-WithReason "the run loaded $($loaded -join ', ') and not $($notLoaded -join ', ')."
}

$numbers = [ordered]@{
    system = $packed.system
    version = $packed.version
    files = $packed.files
    bytes = $packed.bytes
    startupSeconds = $startupSeconds
    frames = $played.frames
    tick = $played.tick
}

$numbersFile = Join-Path $intoPath "release-$($packed.system).json"
$numbers | ConvertTo-Json -Compress | Set-Content -LiteralPath $numbersFile -NoNewline

$megabytes = [math]::Round($packed.bytes / 1MB, 1)
Write-Host "The $($packed.system) build of version $($packed.version) is $megabytes MB in $($packed.files) files."
Write-Host "It took $startupSeconds seconds from being started to the frame it drew, on $($played.gpuBackend)."
exit 0
