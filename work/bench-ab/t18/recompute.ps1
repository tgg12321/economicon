# T18: recompute every figure T10's record quotes, from T10's own committed run files.
# The verdict reads the interval's LOWER bound (src/Economicon.Cli/PairedComparison.cs:53),
# so the pass-side margin is measured from the highest lower bound of the 20, not the upper.
#   pwsh -NoProfile -File work/bench-ab/t18/recompute.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))

function Get-Median([double[]] $values) {
    $sorted = $values | Sort-Object
    $n = $sorted.Count
    if ($n % 2 -eq 0) { ($sorted[$n / 2 - 1] + $sorted[$n / 2]) / 2 } else { $sorted[[int][Math]::Floor($n / 2)] }
}

function Get-Scenarios([string] $glob) {
    Get-ChildItem (Join-Path $root $glob) | Sort-Object Name | ForEach-Object {
        $report = Get-Content $_.FullName -Raw | ConvertFrom-Json
        foreach ($scenario in $report.scenarios) {
            if ($null -ne $scenario.lowerBoundRatio) { $scenario }
        }
    }
}

$ten = @(Get-Scenarios 'work/bench-ab/t10/run-*.json')
$lower = [double[]] ($ten | ForEach-Object { $_.lowerBoundRatio })
$upper = [double[]] ($ten | ForEach-Object { $_.upperBoundRatio })
$median = [double[]] ($ten | ForEach-Object { $_.medianRatio })
$width = [double[]] (0..($ten.Count - 1) | ForEach-Object { $upper[$_] - $lower[$_] })
$tolerance = 1.05

'T10, {0} runs of the same commit' -f $ten.Count
'  median ratio  min {0:F4}  median {1:F4}  max {2:F4}' -f ($median | Measure-Object -Minimum).Minimum, (Get-Median $median), ($median | Measure-Object -Maximum).Maximum
'  lower bound   min {0:F4}  median {1:F4}  max {2:F4}   <- the verdict reads this' -f ($lower | Measure-Object -Minimum).Minimum, (Get-Median $lower), ($lower | Measure-Object -Maximum).Maximum
'  upper bound   min {0:F4}  median {1:F4}  max {2:F4}' -f ($upper | Measure-Object -Minimum).Minimum, (Get-Median $upper), ($upper | Measure-Object -Maximum).Maximum
'  width         min {0:F4}  median {1:F4}  max {2:F4}' -f ($width | Measure-Object -Minimum).Minimum, (Get-Median $width), ($width | Measure-Object -Maximum).Maximum
'  runs whose lower bound equals 1.0000: {0}; above it: {1}' -f @($lower | Where-Object { $_ -eq 1 }).Count, @($lower | Where-Object { $_ -gt 1 }).Count
'  margin to the 5 % tolerance from the worst lower bound: {0:F2} points' -f (($tolerance - ($lower | Measure-Object -Maximum).Maximum) * 100)
'  margin to the 5 % tolerance from the worst upper bound: {0:F2} points   (what the record used to quote)' -f (($tolerance - ($upper | Measure-Object -Maximum).Maximum) * 100)
'  worst lower bound against T1''s quiet 0.9965:  {0:+0.00;-0.00} points' -f ((($lower | Measure-Object -Maximum).Maximum - 0.9965) * 100)
'  median lower bound against T1''s quiet 0.9965: {0:+0.00;-0.00} points' -f (((Get-Median $lower) - 0.9965) * 100)
'  T1 quiet width {0:F4} (0.9965 to 1.0087); T3 quiet width {1:F4} (0.9965 to 1.0017)' -f (1.0087 - 0.9965), (1.0017 - 0.9965)
''
$eleven = @(Get-Scenarios 'work/bench-ab/t11/slowed-*.json')
$slowedLower = [double[]] ($eleven | ForEach-Object { $_.lowerBoundRatio })
$worstPass = ($lower | Measure-Object -Maximum).Maximum
$worstFail = ($slowedLower | Measure-Object -Minimum).Minimum
'T11, {0} runs of the slowed build' -f $eleven.Count
'  lower bound   min {0:F4}  max {1:F4}' -f $worstFail, ($slowedLower | Measure-Object -Maximum).Maximum
''
'The bracket, both sides on the bound the verdict reads'
'  T10 worst (highest) lower bound {0:F4}; T11 worst (lowest) lower bound {1:F4}' -f $worstPass, $worstFail
'  gap {0:F2} points, so any tolerance from 0 % up to just under {1:F2} % gives 20 of 20 both ways' -f (($worstFail - $worstPass) * 100), (($worstFail - 1) * 100)
'  the chosen 5 % leaves {0:F2} points unspent on T10''s side and {1:F2} on T11''s' -f (($tolerance - $worstPass) * 100), (($worstFail - $tolerance) * 100)
