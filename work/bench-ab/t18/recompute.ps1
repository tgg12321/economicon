# T18: recompute every figure T10's record quotes, from T10's own committed run files.
# The verdict reads the interval's LOWER bound (src/Economicon.Cli/PairedComparison.cs:53),
# so the pass-side margin is measured from the highest lower bound of the 20, not the upper.
#   pwsh -NoProfile -File work/bench-ab/t18/recompute.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$tolerance = 1.05

# The interval's bounds are the 3rd and 10th of 12 sorted pair ratios: PairedComparison.BoundOf(12) returns
# rank 3 at 961 per mille, which is what every report under t10/ and t11/ prints as coveragePerMille.
$boundRank = 3

function Get-Median([double[]] $values) {
    $sorted = $values | Sort-Object
    $n = $sorted.Count
    if ($n % 2 -eq 0) { ($sorted[$n / 2 - 1] + $sorted[$n / 2]) / 2 } else { $sorted[[int][Math]::Floor($n / 2)] }
}

function Get-Scenarios([string] $glob) {
    Get-ChildItem (Join-Path $root $glob) | Sort-Object Name | ForEach-Object {
        $report = Get-Content $_.FullName -Raw | ConvertFrom-Json
        foreach ($scenario in $report.scenarios) {
            if ($null -ne $scenario.lowerBoundRatio) {
                [pscustomobject]@{ Run = $_.BaseName; Scenario = $scenario }
            }
        }
    }
}

# A quiet set's bounds, derived from the pair ratios themselves rather than quoted from the record.
function Get-Bounds([double[]] $ratios) {
    $sorted = $ratios | Sort-Object
    [pscustomobject]@{
        Lower = $sorted[$boundRank - 1]
        Upper = $sorted[$sorted.Count - $boundRank]
        Width = $sorted[$sorted.Count - $boundRank] - $sorted[$boundRank - 1]
    }
}

$ten = @(Get-Scenarios 'work/bench-ab/t10/run-*.json')
$lower = [double[]] ($ten | ForEach-Object { $_.Scenario.lowerBoundRatio })
$upper = [double[]] ($ten | ForEach-Object { $_.Scenario.upperBoundRatio })
$median = [double[]] ($ten | ForEach-Object { $_.Scenario.medianRatio })
$width = [double[]] (0..($ten.Count - 1) | ForEach-Object { $upper[$_] - $lower[$_] })
$worstPass = ($lower | Measure-Object -Maximum).Maximum
$atWorst = @($ten | Where-Object { $_.Scenario.lowerBoundRatio -eq $worstPass } | ForEach-Object { $_.Run })

'T10, {0} runs of the same commit' -f $ten.Count
'  median ratio  min {0:F4}  median {1:F4}  max {2:F4}' -f ($median | Measure-Object -Minimum).Minimum, (Get-Median $median), ($median | Measure-Object -Maximum).Maximum
'  lower bound   min {0:F4}  median {1:F4}  max {2:F4}   <- the verdict reads this' -f ($lower | Measure-Object -Minimum).Minimum, (Get-Median $lower), $worstPass
'  upper bound   min {0:F4}  median {1:F4}  max {2:F4}' -f ($upper | Measure-Object -Minimum).Minimum, (Get-Median $upper), ($upper | Measure-Object -Maximum).Maximum
'  width         min {0:F4}  median {1:F4}  max {2:F4}' -f ($width | Measure-Object -Minimum).Minimum, (Get-Median $width), ($width | Measure-Object -Maximum).Maximum
'  at the worst lower bound {0:F4}: {1}' -f $worstPass, ($atWorst -join ', ')
'  runs whose lower bound is above {0:F4}: {1}' -f $worstPass, @($lower | Where-Object { $_ -gt $worstPass }).Count
'  margin to the 5 % tolerance from the worst lower bound: {0:F2} points' -f (($tolerance - $worstPass) * 100)
'  margin to the 5 % tolerance from the worst upper bound: {0:F2} points   (what the record used to quote)' -f (($tolerance - ($upper | Measure-Object -Maximum).Maximum) * 100)
''

# T1's quiet unchanged set, from its own committed pairs; T3's from the twelve base/head medians its entry
# records inline (progress.md, T3, "12 pairs, 24 real child processes"), which is the only copy of them.
$t1Pairs = Get-Content (Join-Path $root 'work/bench-ab/t1-spike/pairs-unchanged.json') -Raw | ConvertFrom-Json
$t1ByPair = $t1Pairs | Group-Object pair
$t1 = Get-Bounds ([double[]] ($t1ByPair | ForEach-Object {
    $head = ($_.Group | Where-Object { $_.build -eq 'head' }).medianNs
    $base = ($_.Group | Where-Object { $_.build -eq 'base' }).medianNs
    $head / $base
}))
$t3BaseHead = @(
    @(57700, 57500), @(57400, 57600), @(57600, 57600), @(57600, 57500),
    @(57600, 57600), @(57600, 57800), @(57800, 57600), @(57600, 57500),
    @(57600, 57600), @(57900, 57500), @(57700, 57600), @(57500, 57600))
$t3 = Get-Bounds ([double[]] ($t3BaseHead | ForEach-Object { $_[1] / $_[0] }))

'The quiet sets this is compared with, derived the same way'
'  T1 unchanged, {0} pairs: lower {1:F4}  upper {2:F4}  width {3:F4}' -f $t1ByPair.Count, $t1.Lower, $t1.Upper, $t1.Width
'  T3 randomized, {0} pairs: lower {1:F4}  upper {2:F4}  width {3:F4}' -f $t3BaseHead.Count, $t3.Lower, $t3.Upper, $t3.Width
'  worst T10 lower bound against T1''s quiet lower bound:  {0:+0.00;-0.00} points' -f (($worstPass - $t1.Lower) * 100)
'  median T10 lower bound against T1''s quiet lower bound: {0:+0.00;-0.00} points' -f (((Get-Median $lower) - $t1.Lower) * 100)
'  T10 runs whose lower bound is above the quiet {0:F4}: {1} of {2}' -f $t1.Lower, @($lower | Where-Object { $_ -gt $t1.Lower }).Count, $ten.Count
''

$eleven = @(Get-Scenarios 'work/bench-ab/t11/slowed-*.json')
$slowedLower = [double[]] ($eleven | ForEach-Object { $_.Scenario.lowerBoundRatio })
$worstFail = ($slowedLower | Measure-Object -Minimum).Minimum
'T11, {0} runs of the slowed build' -f $eleven.Count
'  lower bound   min {0:F4}  max {1:F4}' -f $worstFail, ($slowedLower | Measure-Object -Maximum).Maximum
''
'The bracket, both sides on the bound the verdict reads'
'  T10 worst (highest) lower bound {0:F4}; T11 worst (lowest) lower bound {1:F4}' -f $worstPass, $worstFail
'  they are {0:F4} points apart, so any tolerance from 0 % up to just under {1:F4} % gives 20 of 20 both ways' -f (($worstFail - $worstPass) * 100), (($worstFail - 1) * 100)
'  the chosen 5 % leaves {0:F2} points unspent on T10''s side and {1:F2} on T11''s' -f (($tolerance - $worstPass) * 100), (($worstFail - $tolerance) * 100)
