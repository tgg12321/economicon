# SPDX-License-Identifier: AGPL-3.0-only
#
# The one place a run says how big every download is and how long each took to draw its first frame
# (work/m7-release-build/goal.md, *Performance*). Each packing job prints its own two numbers in a log of its
# own, so comparing three systems otherwise means reading three logs; this reads the numbers file
# .github/release-start.ps1 wrote on each machine and prints them as one table.
#
# Red unless -Expected numbers files arrived and every one of them carries a size and a start time: a system
# whose packing job uploaded nothing, or whose run reported neither, is exactly what a reader of this table
# would otherwise take for a build that worked.
#
#   pwsh -NoProfile -File .github/release-numbers.ps1 -Folder <downloads> -Expected 3
#
# Exit code 0 = every system reported its two numbers, 1 = one did not arrive or did not carry them.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][int]$Expected
)

$ErrorActionPreference = 'Stop'

# The numbers file of one build, and never the run report beside it: that one holds a whole screen's widget
# tree, and its name is the same but for this ending.
$runReportEnding = '-startup.json'

# Where every packing job failed before it uploaded, the download step's pattern matched nothing and left no
# folder at all. That is a report of no systems, not a reason to stop over the folder.
$arrived = @(
    Get-ChildItem -LiteralPath $Folder -File -Recurse -Filter 'release-*.json' -ErrorAction SilentlyContinue |
        Where-Object { -not $_.Name.EndsWith($runReportEnding, [System.StringComparison]::Ordinal) } |
        Sort-Object -Property Name -CaseSensitive
)

$problems = [System.Collections.Generic.List[string]]::new()
$reported = [System.Collections.Generic.List[object]]::new()

foreach ($file in $arrived) {
    $numbers = $null
    try { $numbers = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json }
    catch { $problems.Add("$($file.Name) is not the numbers of a build: $($_.Exception.Message)") ; continue }

    $system = if ($numbers.system) { $numbers.system } else { $file.Name }
    if (-not $numbers.bytes -or $numbers.bytes -le 0) {
        $problems.Add("The $system build reports no size, so there is nothing a player would download.")
        continue
    }

    # -eq $null and not a falsy test: a start time of zero seconds is a number nobody measured either, but a
    # missing one is the case this catches, and the message has to tell them apart for a reader of the log.
    if ($null -eq $numbers.startupSeconds) {
        $problems.Add("The $system build reports no time from being started to the frame it drew.")
        continue
    }

    $reported.Add($numbers)
}

if ($arrived.Count -ne $Expected) {
    $names = if ($arrived.Count -gt 0) { ($arrived | ForEach-Object Name) -join ', ' } else { 'none' }
    $problems.Add("Expected the numbers of $Expected builds, $($arrived.Count) arrived: $names")
}

"The downloads of this run:"
foreach ($numbers in $reported) {
    '  {0,-10} {1,-8} {2,6} MB in {3,4} files   {4,5} s to the frame it drew' -f
        $numbers.system,
        $numbers.version,
        [math]::Round($numbers.bytes / 1MB, 1),
        $numbers.files,
        $numbers.startupSeconds
}

if ($problems.Count -eq 0) {
    exit 0
}

''
'The downloads of this run do not hold up:'
$problems | ForEach-Object { "  $_" }
exit 1
