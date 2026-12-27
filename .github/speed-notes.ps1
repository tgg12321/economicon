# SPDX-License-Identifier: AGPL-3.0-only
# What a nightly benchmark found about speed, put where a reader of the run sees it: one warning on the run's page
# and every line in its summary. Speed fails nothing on a hosted runner, which is another processor from one night
# to the next, so a note nobody could see would be a slowdown nobody was told of (the owner, 2026-12-27).
#
#   ./.github/speed-notes.ps1 -Reports <report.json or a pattern of them> -Title <what was measured>
param(
    [Parameter(Mandatory)][string]$Reports,
    [Parameter(Mandatory)][string]$Title)

$ErrorActionPreference = 'Stop'
$lines = @(foreach ($file in Get-ChildItem $Reports -ErrorAction SilentlyContinue | Sort-Object Name) {
    # A run killed part way leaves a report that is not an object yet; the step that measured has failed already.
    $report = try { Get-Content $file -Raw | ConvertFrom-Json } catch { $null }
    foreach ($scenario in $report.scenarios) {
        foreach ($note in $scenario.notes) { $note }
        if ($scenario.aSlowdownIsANote -and -not $scenario.withinTheTolerance) {
            $ratio = ([double]$scenario.medianRatio).ToString('F2', [cultureinfo]::InvariantCulture)
            "$($scenario.scenario): $ratio times the median of the commit it was compared with."
        }
    }
})

if ($lines.Count -eq 0) {
    Write-Host "No notes about speed: $Title."
    exit 0
}

Write-Host "::warning title=Speed notes::$($lines.Count) for the $Title, none of which fails the run. See the summary."
$lines | ForEach-Object { Write-Host "  $_" }
if ($env:GITHUB_STEP_SUMMARY) {
    @("### Speed notes: $Title", '') + ($lines | ForEach-Object { "- $_" }) + '' |
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY
}
