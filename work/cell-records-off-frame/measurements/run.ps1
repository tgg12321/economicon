# SPDX-License-Identifier: AGPL-3.0-only
# One measured run of the lit planet with hitch capture on, with what else used the PC while it ran. The
# harness T1 measured with and T6 measures the new shape with; it writes run<n>.json beside itself, which is
# read by summarize.py and is not kept in the repository (progress.md, T1).
param([int]$Run, [int]$HitchOverMicroseconds)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../../../scripts/machine-load.ps1"
$into = "$PSScriptRoot/run$Run.json"
$before = Get-Process | Where-Object { $_.CPU } | Select-Object Name, CPU
$start = Start-LoadMeasure
$watch = [Diagnostics.Stopwatch]::StartNew()
& "$PSScriptRoot/../../../src/Mercator.Cli/bin/Release/net10.0/econ.exe" bench presentation `
    --only presentation:planet-load --hitch-over $HitchOverMicroseconds --json > $into
$exit = $LASTEXITCODE
$watch.Stop()
$share = Get-OtherProgramsLoad $start
$seconds = $watch.Elapsed.TotalSeconds
# One row per program, its processes added up, so a browser of twenty processes reads as one line.
$was = @{}
foreach ($p in $before) { $was[$p.Name] = [double]$was[$p.Name] + $p.CPU }
$now = @{}
foreach ($p in Get-Process | Where-Object { $_.CPU }) { $now[$p.Name] = [double]$now[$p.Name] + $p.CPU }
$busiest = foreach ($name in $now.Keys) {
    [pscustomobject]@{ Name = $name; Seconds = [Math]::Round($now[$name] - [double]$was[$name], 1) }
}

$busiest = $busiest | Where-Object { $_.Seconds -gt 0.5 } | Sort-Object Seconds -Descending |
    Select-Object -First 8
"run $Run exit $exit in $([Math]::Round($seconds)) s, other programs $([Math]::Round($share * 100, 1))% of this PC"
$busiest | ForEach-Object { "  $($_.Name) $($_.Seconds) s" }
