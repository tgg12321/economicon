# SPDX-License-Identifier: AGPL-3.0-only
#
# The multi-peer job's verdict: every scenario file in -Folder, played as each count in -Peers peers of one
# game in one process, must exit 0 (work/m2-multi-peer-checks/goal.md, Done when, "The multi-peer CI job").
# Red as soon as one run exits non-zero - a peer whose state differed at a checkpoint, a claim no peer held,
# a refused start - and red on a folder with no scenario file in it, which would otherwise pass as an empty
# sweep that compared nothing.
#
# It holds no list of scenarios: it walks -Folder itself, so a scenario file the engine ships later is played
# with no change here. Every run's scenario, peer count and elapsed time is printed, so the job's growth with
# each scenario shipped can be read off a push (goal.md, Risks). No time is judged: CI proves the peers
# agree, not how fast they are.
#
# Called in command mode and not with -File, which cannot bind a list to -Peers:
#
#   pwsh -NoProfile -Command "./.github/peered-scenarios.ps1 -Econ <econ.dll> -Folder scenarios -Peers 2,4 -Threads 2"
#
# Exit code 0 = every peered run passed, 1 = a run failed, or the folder held no scenario file.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Econ,
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][int[]]$Peers,
    [Parameter(Mandatory)][int]$Threads
)

$ErrorActionPreference = 'Stop'
# PowerShell 7.4 turned a non-zero native exit under Stop into a terminating error, and the runners do not
# all run the same version. Off, so one failed run does not abort the sweep: every file is played and the
# list at the end names each peer count that drifted.
$PSNativeCommandUseErrorActionPreference = $false

$scenarios = @(Get-ChildItem -LiteralPath $Folder -File -Filter *.json | Sort-Object -Property Name -CaseSensitive)

if ($scenarios.Count -eq 0) {
    "No scenario file under $Folder. A multi-peer job that found none would pass having compared nothing."
    exit 1
}

"Playing $($scenarios.Count) scenario files as $($Peers -join ' and ') peers, $Threads worker threads each:"

$problems = [System.Collections.Generic.List[string]]::new()

foreach ($scenario in $scenarios) {
    foreach ($count in $Peers) {
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        # No pipe after the program: its own exit code is the verdict on the run.
        dotnet $Econ run $scenario.FullName --peers $count --threads $Threads
        $code = $LASTEXITCODE
        $clock.Stop()
        "  {0} as {1} peers: exit {2} in {3:0.0} s" -f $scenario.Name, $count, $code, $clock.Elapsed.TotalSeconds
        if ($code -ne 0) {
            $problems.Add("$($scenario.Name) as $count peers exited $code")
        }
    }
}

if ($problems.Count -eq 0) {
    "Every peered run passed."
    exit 0
}

''
'Peered runs that failed:'
$problems | ForEach-Object { "  $_" }
exit 1
