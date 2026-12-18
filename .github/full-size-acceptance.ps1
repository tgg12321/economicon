# SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
    Runs the full-size M2 acceptance cases and judges their results.

.DESCRIPTION
    goal.md ("CI runs the full acceptance cases") asks CI to run the M2 proofs at the scenario's own size -
    100,000-entity core-load, the million-row autosave and query stores, the full-sized save round trip - with
    their tick, seed, thread and allocation counts whole, and to be red when a case or its evidence is
    missing rather than green with nothing proved.

    The rest of the workflow runs the core-load proofs at a tenth of the size through ECONOMICON_CI_ENTITIES.
    This script refuses to run the cases while that variable is set, so the job that undoes it cannot quietly
    stop undoing it. Judging written results is independent of it: the gate jobs keep the reduced count and
    still read a results folder.

    Each case leaves a .trx of its results and a line of runner-timings.json beside it. The judgement is over
    those files: a case whose results never arrived, a test that failed, or a proof that ran fewer of its
    cases than it must is a failed proof. The timings are recorded as the runner's own and judge nothing: the
    PC timing budgets are the owner's PC's to judge (the proofs that hold one carry the PcBudget category and
    the filters below leave them out).

    -JudgeOnly judges a results folder that is already there, which is how the judgement itself is tested.

.OUTPUTS
    Exit code 0 when every case ran its whole proof, 1 otherwise.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Results,
    [switch]$JudgeOnly
)

$ErrorActionPreference = 'Stop'
# dotnet test reports a failed run as a non-zero exit code, which is a verdict here and not a script error.
$PSNativeCommandUseErrorActionPreference = $false

$timingsName = 'runner-timings.json'

# Each case: the proofs it runs, and for each the fewest of its tests that must have passed. The counts keep
# the goal's tick, seed, thread and fuzz counts whole - a sweep cut to one thread count leaves the same green
# tick as the whole sweep - while a test added to one of these classes does not turn CI red.
$cases = @(
    @{
        Name = 'core-load'
        Project = 'tests/Economicon.Sim.Tests'
        Filter = '(FullyQualifiedName~CoreLoadManyWorldsTests|FullyQualifiedName~CoreLoadThreadSweepTests)&TestCategory!=PcBudget'
        Required = [ordered]@{ CoreLoadManyWorldsTests = 2; CoreLoadThreadSweepTests = 4 }
    },
    @{
        Name = 'stores'
        Project = 'tests/Economicon.Cli.Tests'
        Filter = '(FullyQualifiedName~AutosaveLoadScenarioTests|FullyQualifiedName~FullSizeAutosaveRestoreTests|FullyQualifiedName~AutosaveLoadAllocationTests|FullyQualifiedName~SnapshotQueryCostTests)&TestCategory!=PcBudget'
        Required = [ordered]@{ AutosaveLoadScenarioTests = 3; FullSizeAutosaveRestoreTests = 1; AutosaveLoadAllocationTests = 1; SnapshotQueryCostTests = 1 }
    },
    @{
        Name = 'save-round-trip'
        Project = 'tests/Economicon.Persistence.Tests'
        Filter = '(FullyQualifiedName~FullSizeSaveRoundTripTests)&TestCategory!=PcBudget'
        Required = [ordered]@{ FullSizeSaveRoundTripTests = 1 }
    }
)

function Invoke-Cases {
    param([string]$Folder)

    $timings = [System.Collections.Generic.List[string]]::new()
    foreach ($case in $cases) {
        Write-Host "== $($case.Name): $($case.Project)"
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        dotnet test $case.Project -c Release --filter $case.Filter `
            --logger "trx;LogFileName=$($case.Name).trx" --results-directory $Folder
        $clock.Stop()
        $seconds = [math]::Round($clock.Elapsed.TotalSeconds, 1)
        $timings.Add("{ ""case"": ""$($case.Name)"", ""seconds"": $seconds }")
    }

    Set-Content -Path (Join-Path $Folder $timingsName) `
        -Value ("{ ""cases"": [ " + ($timings -join ', ') + " ] }")
}

<# The passed tests of a results file, counted per proof class. #>
function Measure-Results {
    param([string]$File)

    $document = [xml](Get-Content -Path $File -Raw)
    $classes = @{}
    foreach ($definition in $document.TestRun.TestDefinitions.UnitTest) {
        $name = $definition.TestMethod.className.Split('.')[-1]
        $classes[$definition.id] = $name
    }

    $passed = @{}
    $failed = [System.Collections.Generic.List[string]]::new()
    foreach ($result in $document.TestRun.Results.UnitTestResult) {
        $owner = $classes[$result.testId]
        if ($result.outcome -eq 'Passed') {
            $passed[$owner] = 1 + ($passed[$owner] ?? 0)
        }
        else {
            $failed.Add("$owner.$($result.testName) is $($result.outcome)")
        }
    }

    return @{ Passed = $passed; Failed = $failed }
}

function Test-Results {
    param([string]$Folder)

    $problems = [System.Collections.Generic.List[string]]::new()
    foreach ($case in $cases) {
        $file = Join-Path $Folder "$($case.Name).trx"
        if (-not (Test-Path -Path $file)) {
            $problems.Add("$($case.Name): no results - the case did not run or did not finish.")
            continue
        }

        $counted = Measure-Results -File $file
        foreach ($problem in $counted.Failed) {
            $problems.Add("$($case.Name): $problem")
        }

        foreach ($proof in $case.Required.Keys) {
            $passed = $counted.Passed[$proof] ?? 0
            if ($passed -lt $case.Required[$proof]) {
                $problems.Add(
                    "$($case.Name): $proof passed $passed of the $($case.Required[$proof]) cases it must run.")
            }
        }

        Write-Host "$($case.Name): every proof ran."
    }

    $timings = Join-Path $Folder $timingsName
    if (Test-Path -Path $timings) {
        Write-Host 'Runner timings, recorded and not a budget - no budget is judged on a shared runner:'
        Write-Host (Get-Content -Path $timings -Raw)
    }
    else {
        $problems.Add("$timingsName is missing: the run left no timings to record.")
    }

    return ,$problems
}

if (-not (Test-Path -Path $Results)) {
    New-Item -ItemType Directory -Path $Results | Out-Null
}

if (-not $JudgeOnly) {
    # Only running the cases cares about the size; judging reads whatever the run wrote, wherever it runs.
    $reduced = $env:ECONOMICON_CI_ENTITIES
    if (-not [string]::IsNullOrEmpty($reduced)) {
        Write-Output "ECONOMICON_CI_ENTITIES is ${reduced}: these cases only mean anything at the full size."
        Write-Output 'Clear it for this job (ECONOMICON_CI_ENTITIES: '''') and run again.'
        exit 1
    }

    Invoke-Cases -Folder $Results
}

$found = Test-Results -Folder $Results
if ($found.Count -gt 0) {
    Write-Output 'The full-size acceptance run did not prove what it must:'
    $found | ForEach-Object { Write-Output "  - $_" }
    exit 1
}

Write-Output 'Full-size acceptance: every case ran its whole proof.'
exit 0
