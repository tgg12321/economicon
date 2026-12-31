# SPDX-License-Identifier: AGPL-3.0-only
#
# The single pass/fail gate for this repo (and for game repos built on Mercator).
# Fast by default: build + fast tests + guard scan. -Full adds slow tests and builds Release.
# Exit code 0 = green, 1 = red. Prints what failed, then changes a reviewer should look at as notes (never a failure).
#
#   pwsh scripts/check.ps1            # fast tier: once at the end of a step, and the Stop hook. Builds and tests what
#                                     # changed since the last green check here (affected-projects.ps1)
#   pwsh scripts/check.ps1 -Whole     # fast tier over every project
#   pwsh scripts/check.ps1 -Full      # CI runs this on every pull request and on main; locally once, when a goal finishes
#   ... -Tests Engine | Quality       # one half of the tests, so that CI can run the halves on two machines
#
# Run from anywhere inside the repo to check. The repo is found with git; the quality settings come from the
# engine checkout this script lives in.

[CmdletBinding()]
param(
    [switch]$Full,
    [switch]$Whole,
    [string]$Solution,
    # Engine is every test outside the quality tests, Quality is the quality tests; All runs both, one after the other.
    [ValidateSet('All', 'Engine', 'Quality')]
    [string]$Tests = 'All'
)

$ErrorActionPreference = 'Stop'
# git and dotnet write UTF-8; decode it as such whatever the console code page is.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$FastTestLimitSeconds = 3.0
# A gate that another gate's tests run (the full check runs this one in copies of the repo) shares a machine
# the outer run is already loading, so a test's time there says nothing about the test. The outer gate marks
# the tests it runs, and a gate they start judges everything except the time limit.
$NestedGateVariable = 'ECON_GATE_NESTED'
$nested = [Environment]::GetEnvironmentVariable($NestedGateVariable) -eq '1'
# On a PC that other programs load (the owner's game, other agents' builds) a test's time says as little. When
# they use more than this share of all processors while the tests run, everything is judged except the time
# limit. Owner decision, 2026-12-21. Where the load cannot be measured the limit is judged as always.
$BusyPcShare = 0.10
. (Join-Path $PSScriptRoot 'machine-load.ps1')
# The gate starts every test program at once, so a test over the limit is run again by itself and that time is the
# one judged. The limit is the same for both. Owner decision, 2026-12-29.
. (Join-Path $PSScriptRoot 'timed-alone.ps1')
. (Join-Path $PSScriptRoot 'affected-projects.ps1')
$FastHangTimeout = '5m'
# How many programs MSBuild may build with or run test projects in at once. Its default is one per processor, 32 on
# the owner's PC, and each holds about 40 MB until the command ends: with six agents working the PC ran out of
# memory. Owner decision, 2026-12-24.
$BuildHelpers = [math]::Min(8, [Environment]::ProcessorCount)
$MaxSourceFileLines = 400
. (Join-Path $PSScriptRoot 'comment-limits.ps1')

$repo = [System.IO.Path]::GetFullPath((git rev-parse --show-toplevel).Trim())
$engineQuality = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..' 'quality'))
$solutionNamed = [bool]$Solution
if (-not $Solution) {
    $Solution = Get-ChildItem -LiteralPath $repo -Filter *.slnx | Select-Object -First 1 -ExpandProperty FullName
}
$configuration = if ($Full) { 'Release' } else { 'Debug' }
$branch = "$(git -C $repo branch --show-current)"
$onMain = $branch -eq 'main'
# A pull request build checks out a detached merge commit; GitHub names the branch under review. The name is
# used only to find the goal, never to decide that this is main, and only for a pull request from this repo:
# a fork chooses its own branch name and goal.md, so it gets no goal.
function Get-PullRequestBranch {
    if (-not $env:GITHUB_HEAD_REF -or -not $env:GITHUB_EVENT_PATH -or -not (Test-Path -LiteralPath $env:GITHUB_EVENT_PATH)) { return '' }
    try { $head = (Get-Content -LiteralPath $env:GITHUB_EVENT_PATH -Raw | ConvertFrom-Json).pull_request.head }
    catch { return '' }
    if ($head.repo.full_name -and $head.repo.full_name -eq $env:GITHUB_REPOSITORY) { $env:GITHUB_HEAD_REF } else { '' }
}
if (-not $branch) { $branch = Get-PullRequestBranch }
# A review worktree (the adversary's) is detached at a commit of the goal it reviews. When exactly one goal
# branch, local or on origin, contains that commit, the checkout is that goal's work and its goal.md is the
# goal's own. A commit made while detached is on no branch, and a commit that is already part of main is
# nobody's goal work. Never on a CI runner or for a pull request: those name their branch above.
function Get-ReviewedGoalBranch {
    if ($env:GITHUB_ACTIONS -or $env:GITHUB_HEAD_REF) { return '' }
    foreach ($main in 'refs/remotes/origin/main', 'refs/heads/main') {
        git -C $repo merge-base --is-ancestor HEAD $main 2>$null
        if ($LASTEXITCODE -eq 0) { return '' }
    }
    # Names are compared byte for byte, as guard.py does: a culture-aware sort would merge look-alike names.
    $names = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    git -C $repo for-each-ref --contains HEAD --format='%(refname)' refs/heads/goal refs/remotes/origin/goal 2>$null |
        ForEach-Object { [void]$names.Add(($_ -replace '^refs/(heads|remotes/origin)/', '')) }
    if ($names.Count -eq 1) { @($names)[0] } else { '' }
}
if (-not $branch) { $branch = Get-ReviewedGoalBranch }

function Write-Step([string]$Name, [bool]$Ok, [System.Diagnostics.Stopwatch]$Timer) {
    $mark = if ($Ok) { 'ok  ' } else { 'FAIL' }
    Write-Host ('[{0}] {1,-14} {2,6:N1}s' -f $mark, $Name, $Timer.Elapsed.TotalSeconds)
}

function Invoke-Git([string[]]$Arguments) {
    # Paths stay unquoted (core.quotepath=off) so names with spaces or accents parse as written.
    git -C $repo -c core.quotepath=off @Arguments
}

# ---------------------------------------------------------------------------------------------------------
# 0. What to check. Everything, unless this is the fast check of a branch of the engine itself: CI, main, a gate
# another gate runs, a named solution, half of the tests and a game's repo (which builds on engine sources this
# cannot see) are all checked whole.
# ---------------------------------------------------------------------------------------------------------
$qualityProject = 'tests/Mercator.Quality.Tests/Mercator.Quality.Tests.csproj'
$ownRepo = $repo -eq [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$plain = -not ($Full -or $solutionNamed -or $nested -or $Tests -ne 'All') -and $ownRepo
$workingTree = if ($plain) { Get-WorkingTree $repo } else { '' }
$checkedProjects = $null
if ($plain -and -not $Whole -and -not $onMain -and -not $env:GITHUB_ACTIONS -and $workingTree) {
    $before = Get-TreeCheckedBefore $repo
    if ($before) {
        $affected = Get-AffectedProjects $repo $before.Tree $workingTree
        $all = Get-SolutionProjects $Solution
        if ($null -eq $affected) { Write-Host "Checking every project: what changed since $($before.Since) can reach all of them." }
        else {
            # A goal's own notes are read by the quality tests alone.
            $changed = @(git -C $repo diff --name-only $before.Tree $workingTree)
            $reading = if ($changed -notmatch '^work/') { Get-ProjectsReadingTheCheckout $repo }
                elseif ($changed) { @($qualityProject) }
                else { @() }
            $checkedProjects = @($all | Where-Object { $_ -in $affected -or $_ -in $reading })
            $count = @($checkedProjects | Where-Object { $_ -like 'tests/*' }).Count
            $of = @($all | Where-Object { $_ -like 'tests/*' }).Count
            Write-Host "Checking what changed since $($before.Since): $count of $of test projects (-Whole checks all)."
        }
    }
}
# The quality tests run on their own, so the other projects' test hosts are not started a second time for them.
$qualityApart = $plain -and (Test-Path -LiteralPath (Join-Path $repo $qualityProject))
$engineSolution = $Solution
if ($qualityApart) {
    $toCheck = if ($null -ne $checkedProjects) { $checkedProjects } else { Get-SolutionProjects $Solution }
    $engineProjects = @($toCheck | Where-Object { $_ -ne $qualityProject })
    $engineSolution = if ($engineProjects) { New-SolutionFilter $repo $Solution $engineProjects 'engine' } else { '' }
    if ($checkedProjects) { $Solution = New-SolutionFilter $repo $Solution $checkedProjects 'changed' }
}

# ---------------------------------------------------------------------------------------------------------
# 1. Build: analyzers, formatting and style rules are build errors.
# ---------------------------------------------------------------------------------------------------------
function Test-Build {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $output = dotnet build $Solution "-m:$BuildHelpers" -c $configuration --nologo -v q -clp:NoSummary 2>&1
    $ok = $LASTEXITCODE -eq 0
    Write-Step 'build' $ok $timer
    if (-not $ok) {
        $output | Where-Object { $_ -match ': (error|warning) ' } |
            ForEach-Object { ($_ -replace '\s*\[[^\]]+\]$', '' -replace '\s*\(https?://[^)]+\)', '').Replace($repo, '').TrimStart('\', '/') } |
            Sort-Object -Unique | Select-Object -First 40 | ForEach-Object { Write-Host "  $_" }
    }
    $ok
}

# ---------------------------------------------------------------------------------------------------------
# 2. Tests: results come from TRX files, so failures and slow fast-tier tests are reported precisely.
# ---------------------------------------------------------------------------------------------------------
function Get-TestProblems([string]$ResultsDir, [bool]$JudgeTime) {
    $problems = @()
    $slowInTheCrowd = @()
    $executed = 0
    foreach ($trx in Get-ChildItem -LiteralPath $ResultsDir -Filter *.trx -Recurse -ErrorAction SilentlyContinue) {
        [xml]$doc = Get-Content -LiteralPath $trx.FullName -Raw
        foreach ($result in $doc.TestRun.Results.UnitTestResult) {
            $seconds = [TimeSpan]::Parse($result.duration).TotalSeconds
            switch ($result.outcome) {
                'Passed' {
                    $executed++
                    if ($JudgeTime -and $seconds -gt $FastTestLimitSeconds) {
                        $alone = Measure-TestAlone $doc $result $FastHangTimeout
                        if ($null -ne $alone.Seconds -and $alone.Seconds -le $FastTestLimitSeconds) {
                            $slowInTheCrowd += "$($result.testName): $($seconds.ToString('N1'))s beside the other tests, $($alone.Seconds.ToString('N1'))s by itself."
                        }
                        else {
                            $again = if ($null -ne $alone.Seconds) { "$($alone.Seconds.ToString('N1'))s by itself" } else { $alone.Problem }
                            $problems += "$($result.testName): took $($seconds.ToString('N1'))s, and $again; fast tests must take <= ${FastTestLimitSeconds}s. Speed it up or mark it [Category(`"Slow`")]."
                        }
                    }
                }
                'Failed' {
                    $executed++
                    $message = ($result.Output.ErrorInfo.Message -replace '\s+', ' ').Trim()
                    $where = ($result.Output.ErrorInfo.StackTrace -split "`n" | Where-Object { $_ -match ':line \d+' } |
                        Select-Object -First 1) -replace '^\s*at\s+', ''
                    $problems += "$($result.testName): $message"
                    if ($where) { $problems += "    at $($where.Trim().Replace($repo, ''))" }
                }
                default {
                    $problems += "$($result.testName): $($result.outcome) (tests must pass, not be skipped or inconclusive)"
                }
            }
        }
    }
    @{ Problems = $problems; SlowInTheCrowd = $slowInTheCrowd; Executed = $executed }
}

function Test-Suite {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $resultsDir = Join-Path ([System.IO.Path]::GetTempPath()) "econ-check-$([guid]::NewGuid().ToString('N'))"
    # The quality tests build and run whole copies of the repo against fixed time limits. Run beside every other
    # test project they starve for cores (a 4-core CI runner timed them out at 60 s on a 7 s build), so they run
    # second, on their own. Owner decision, 2026-12-10.
    $qualityTests = 'FullyQualifiedName~Mercator.Quality.Tests.'
    # The control API's round-trip test holds a wait to a budget, and beside other test projects a small CI runner
    # makes it wait for a core instead: 7 ms and 86 ms there against 0.35 ms alone, on a 5 ms budget. It is a slow
    # test, so only the full gate has it to run, last and on its own. Owner decision, 2026-12-22.
    $roundTripTest = 'FullyQualifiedName~Mercator.Cli.Tests.ServedRoundTripTests.'
    # Tests marked [Category("Timed")] hold work to a budget in milliseconds, and beside other tests they time the
    # crowd: a step of 41 ms was seen to take 47 beside ten minutes of heavy tests. The full gate runs them last, one
    # test program after another and one test at a time. The fast gate runs them with the rest, and a repo that marks
    # none is not started a second time. Owner decision, 2026-12-30.
    $timedTests = 'TestCategory=Timed'
    $marked = @(git -C $repo grep --untracked -l -F '[Category("Timed")]' -- 'tests/*.cs')
    $timedApart = $Full -and $Tests -ne 'Quality' -and $marked.Count -gt 0
    $passes = @()
    if ($Tests -ne 'Quality' -and $engineSolution) {
        $rest = "FullyQualifiedName!~Mercator.Quality.Tests.&$($roundTripTest.Replace('~', '!~'))"
        $passes += @{ In = $engineSolution; Filter = $(if ($timedApart) { "$rest&$($timedTests.Replace('=', '!='))" } else { $rest }) }
    }
    if ($Tests -ne 'Engine' -and ($null -eq $checkedProjects -or $qualityProject -in $checkedProjects)) {
        $passes += @{ In = $(if ($qualityApart) { Join-Path $repo $qualityProject } else { $Solution }); Filter = $qualityTests }
    }
    if ($Full -and $Tests -ne 'Quality') { $passes += @{ In = $Solution; Filter = $roundTripTest } }
    if ($timedApart) {
        $passes += @{ In = $Solution; Filter = "$timedTests&FullyQualifiedName!~Mercator.Quality.Tests.&$($roundTripTest.Replace('~', '!~'))"; Alone = $true }
    }
    # Put back afterwards: a caller who dot-sources the gate keeps its own environment.
    $nestedBefore = [Environment]::GetEnvironmentVariable($NestedGateVariable)
    $nodeReuseBefore = $env:MSBUILDDISABLENODEREUSE
    $judgeTime = -not $Full -and -not $nested
    $othersLoad = $null
    $report = $null
    try {
        [Environment]::SetEnvironmentVariable($NestedGateVariable, '1')
        # A build node left over from an earlier command would start our test hosts outside our own count, and
        # they would look like another program's load.
        $env:MSBUILDDISABLENODEREUSE = '1'
        $loadStart = if ($judgeTime) { Start-LoadMeasure }
        $output = @()
        $runOk = $true
        foreach ($pass in $passes) {
            $filter = if ($Full) { $pass.Filter } else { "TestCategory!=Slow&$($pass.Filter)" }
            $atOnce = if ($pass.Alone) { 1 } else { $BuildHelpers }
            $testArgs = @('test', $pass.In, "-m:$atOnce", '-c', $configuration, '--no-build', '--nologo', '-v', 'q',
                '--logger', 'trx', '--results-directory', $resultsDir, '--filter', $filter)
            if (-not $Full) { $testArgs += @('--blame-hang-timeout', $FastHangTimeout) }
            if ($pass.Alone) { $testArgs += @('--', 'NUnit.NumberOfTestWorkers=1') }
            $output += & dotnet @testArgs 2>&1
            $runOk = $runOk -and $LASTEXITCODE -eq 0
        }
        if ($judgeTime) { $othersLoad = Get-OtherProgramsLoad $loadStart }
        $pcBusy = $null -ne $othersLoad -and $othersLoad -gt $BusyPcShare
        $report = Get-TestProblems $resultsDir ($judgeTime -and -not $pcBusy)
    }
    finally {
        [Environment]::SetEnvironmentVariable($NestedGateVariable, $nestedBefore)
        $env:MSBUILDDISABLENODEREUSE = $nodeReuseBefore
        # A gate that was stopped or broke on the way judged nothing, so what it recorded says nothing.
        if ($null -eq $report) { Remove-Item -LiteralPath $resultsDir -Recurse -Force -ErrorAction SilentlyContinue }
    }
    $problems = $report.Problems
    $crashes = $output | Where-Object { $_ -match 'crashed|aborted|exited with error|Testhost process' }
    if ($crashes) { $problems += $crashes | ForEach-Object { "test host: $_" } }
    if (-not $runOk -and $problems.Count -eq 0) { $problems += $output | Select-Object -Last 30 }
    $testProjects = Get-ChildItem -LiteralPath (Join-Path $repo 'tests') -Recurse -Filter *.csproj -ErrorAction SilentlyContinue
    if ($testProjects -and $report.Executed -eq 0) { $problems += 'No tests ran.' }

    $ok = $problems.Count -eq 0
    # Red tests leave their results behind, in one folder of this checkout: a crashed test host is named there and
    # nowhere else. The next run's take their place, and a green one clears them. Owner decision, 2026-12-26.
    $kept = Join-Path $repo 'artifacts/failed-check'
    Remove-Item -LiteralPath $kept -Recurse -Force -ErrorAction SilentlyContinue
    if ($ok) { Remove-Item -LiteralPath $resultsDir -Recurse -Force -ErrorAction SilentlyContinue }
    else {
        # Never a reason to lose the verdict: a folder that cannot be moved stays where it was written.
        try {
            $null = New-Item -ItemType Directory -Force -Path $resultsDir, (Split-Path $kept)
            Set-Content -LiteralPath (Join-Path $resultsDir 'output.txt') -Value ($output | Out-String)
            Move-Item -LiteralPath $resultsDir -Destination $kept -ErrorAction Stop
        }
        catch { $kept = $resultsDir }
        $problems += "What the tests recorded is kept until the tests are green again: $kept"
    }
    $half = if ($Tests -eq 'All') { '' } else { ", $Tests half only" }
    Write-Step ($(if ($Full) { "tests (all$half)" } else { "tests (fast$half)" })) $ok $timer
    if ($nested -and -not $Full) {
        Write-Host "  The ${FastTestLimitSeconds}s fast-test time limit is not judged: this gate runs nested inside another gate."
    }
    if ($null -ne $othersLoad) {
        $share = "other programs used $([Math]::Round($othersLoad * 100))% of this PC during the tests"
        if ($pcBusy) { Write-Host "  The ${FastTestLimitSeconds}s fast-test time limit is not judged: $share." }
        else { Write-Host "  The ${FastTestLimitSeconds}s fast-test time limit is judged: $share." }
    }
    $report.SlowInTheCrowd | ForEach-Object { Write-Host "  $_" }
    $problems | ForEach-Object { Write-Host "  $_" }
    $ok
}

# ---------------------------------------------------------------------------------------------------------
# 3. Guard scan: changes to the owner's process files fail the check; changes a reviewer should look at (a
# suppressed warning, a skipped or removed test, a changed setting or golden file) are listed as notes.
# Compares the working tree (including new files) with where this branch left main.
# ---------------------------------------------------------------------------------------------------------
$codeGuards = @(
    @{ Pattern = '#\s*pragma\s+warning\s+disable'; Why = 'suppresses a warning' }
    @{ Pattern = 'SuppressMessage'; Why = 'suppresses an analyzer rule' }
    @{ Pattern = '<auto-?generated|GeneratedCode|#\s*nullable\s+disable'; Why = 'switches off analysis or nullability' }
    @{ Pattern = '\[.*\b(Ignore|Explicit|Platform|Retry)\b'; Why = 'skips or retries a test' }
    @{ Pattern = '\b(Assert\.(Pass|Inconclusive|Ignore|Warn)|Assume\.That)\s*\('; Why = 'short-circuits a test' }
)
$buildGuards = @(
    @{ Pattern = 'NoWarn|WarningsNotAsErrors|TreatWarningsAsErrors|RunAnalyzers|EnforceCodeStyleInBuild|AnalysisLevel|AnalysisMode|GlobalAnalyzerConfigFiles|MercatorQualityDir|GenerateDocumentationFile|<Nullable|IsAotCompatible|IsTrimmable|Enable(Trim|Aot|SingleFile)Analyzer|SuppressTrimAnalysisWarnings|WarningLevel|_RequiresILLinkPack|EditorConfigFiles|<Analyzer\s+Remove'; Why = 'changes analysis settings' }
    @{ Pattern = 'VersionOverride|CentralPackage|PackageVersion'; Why = 'changes package versions' }
    @{ Pattern = '<Compile\s+Remove|<Import\b'; Why = 'changes what gets compiled or imported' }
    @{ Pattern = 'severity\s*=\s*(none|silent|suggestion)'; Why = 'lowers an analyzer rule' }
)

function Get-ScanBase {
    # Full ref names: a local branch called origin/main must not stand in for the real one.
    $base = git -C $repo merge-base HEAD refs/remotes/origin/main 2>$null
    if (-not $base -and -not $onMain) { $base = git -C $repo merge-base HEAD refs/heads/main 2>$null }
    if (-not $base -and -not $onMain) { $base = git -C $repo rev-list --max-parents=0 HEAD | Select-Object -First 1 }
    if (-not $base -or $onMain) { $base = 'HEAD' }
    $base
}

function Get-AddedAndRemovedLines([string]$Base) {
    # Yields @{ File; Line; Sign; Text } for every added/removed line in watched files, new untracked files
    # included. Line is the line number in the new file for an added line, in the old file for a removed one.
    $watched = @('*.cs', '*.csproj', '*.props', '*.targets', '*.rsp', '*.slnx', '*.globalconfig', '*.editorconfig', '*.yml', '*.yaml')
    # One diff per file, so the file name never comes from diff text (a content line can look like a header).
    foreach ($file in (Invoke-Git (@('diff', '--name-only', '-z', $Base, '--') + $watched)) -split "`0") {
        if (-not $file) { continue }
        $inHunk = $false; $old = 0; $new = 0
        foreach ($line in Invoke-Git @('diff', $Base, '--unified=0', '--no-color', '--no-ext-diff', '--', $file)) {
            # With --unified=0 every hunk is only + and - lines, so a hunk header is the only line starting @@.
            if ($line -match '^@@ -(\d+)(?:,\d+)? \+(\d+)(?:,\d+)? @@') { $inHunk = $true; $old = [int]$Matches[1]; $new = [int]$Matches[2]; continue }
            if (-not $inHunk) { continue }
            if ($line -match '^\+(.*)$') { @{ File = $file; Line = $new; Sign = '+'; Text = $Matches[1] }; $new++ }
            elseif ($line -match '^-(.*)$') { @{ File = $file; Line = $old; Sign = '-'; Text = $Matches[1] }; $old++ }
        }
    }
    foreach ($untracked in (Invoke-Git (@('ls-files', '--others', '--exclude-standard', '-z', '--') + $watched)) -split "`0") {
        if (-not $untracked) { continue }
        $number = 0
        foreach ($text in Get-Content -LiteralPath (Join-Path $repo $untracked)) { $number++; @{ File = $untracked; Line = $number; Sign = '+'; Text = $text } }
    }
}

function Get-TestNames([string[]]$GrepOutput) {
    $text = $GrepOutput -join "`n"
    [regex]::Matches($text, '\[\s*(?:Test|TestCase|TestCaseSource|Theory)\b[\s\S]{0,400}?\b(?:void|Task)\s+(\w+)\s*\(') |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
}

function Get-ChangedFiles([string]$Base) {
    $tracked = Invoke-Git @('diff', '--name-only', $Base)
    $untracked = (Invoke-Git @('ls-files', '--others', '--exclude-standard', '-z')) -split "`0"
    @($tracked) + @($untracked) | Where-Object { $_ } | Sort-Object -Unique
}

function Get-ProtectedRules {
    Get-Content -LiteralPath (Join-Path $engineQuality 'protected-paths.txt') |
        Where-Object { $_ -and -not $_.StartsWith('#') } |
        ForEach-Object { $parts = $_ -split "`t"; @{ Pattern = $parts[0]; Why = "$($parts[1])"; Open = "$($parts[2])".Trim() -eq 'open' } }
}

function Test-OwnGoalStatement([string]$File, [string]$Base) {
    # The autopilot commits the owner's goal.md onto goal/<name> once; it must never change after that.
    if ($branch -notmatch '^goal/(.+)$' -or $File -ne "work/$($Matches[1])/goal.md") { return $false }
    # Where main already has the statement the goal did not write it, so any difference from main is a change
    # (the owner amends a goal on main; the branch takes that copy by merging).
    git -C $repo cat-file -e "${Base}:$File" 2>$null
    if ($LASTEXITCODE -eq 0) { return $false }
    # Otherwise the goal's own commits may only ever have held one version of it, the one at HEAD. This looks
    # at content, not at the shape of history: merging main is fine, while an edit, a delete followed by a new
    # file, or another copy merged in from a side branch each leave a second version behind.
    $versions = @(Invoke-Git @('rev-list', "$Base..HEAD") | ForEach-Object { "${_}:$File" } |
        git -C $repo cat-file --batch-check='%(objectname)' | Where-Object { $_ -notmatch ' missing$' } | Sort-Object -Unique)
    $atHead = "$(git -C $repo rev-parse -q --verify "HEAD:$File" 2>$null)"
    $uncommitted = Invoke-Git @('diff', '--name-only', 'HEAD', '--', $File)
    ($versions.Count -eq 0 -or ($versions.Count -eq 1 -and $atHead -eq $versions[0])) -and -not $uncommitted
}

function Test-GuardScan {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $base = Get-ScanBase
    $approvedFile = Join-Path $repo 'quality' 'approved-exceptions.txt'
    $approved = @()
    if (Test-Path -LiteralPath $approvedFile) {
        $approved = Get-Content -LiteralPath $approvedFile | Where-Object { $_ -and -not $_.StartsWith('#') }
    }
    # Violations make the check red: process files only the owner changes, and settings that can switch the
    # hooks or the build off unseen. Notes never fail it: a reviewer reads them, and the agent who made the
    # change gives its reason in progress.md. A line the owner approved gives neither.
    $violations = [System.Collections.Generic.List[string]]::new()
    $notes = [System.Collections.Generic.List[string]]::new()
    function Add-Violation([string]$File, [string]$Key, [string]$Message) {
        if ("$File|$Key" -notin $approved) { $violations.Add("$File : $Message") }
    }
    function Add-Note([string]$File, [string]$Key, [string]$Message, [string]$Where = $File) {
        if ("$File|$Key" -notin $approved) { $notes.Add("$Where : $Message") }
    }

    $protectedRules = @(Get-ProtectedRules)
    function Test-Protected([string]$File) {
        foreach ($rule in $protectedRules) { if ($File -match "(?i)$($rule.Pattern)") { return $rule } }
        $null
    }

    foreach ($change in Get-AddedAndRemovedLines $base) {
        # Process files are judged as a whole below. Every other file, open ones included, is read line by
        # line, added and removed (a setting is switched off by adding a line as easily as by removing one).
        $rule = Test-Protected $change.File
        if ($rule -and -not $rule.Open) { continue }
        $key = "$($change.Sign)$($change.Text.Trim())"
        $where = "$($change.File):$($change.Line)"
        if ($change.File -match '\.ya?ml$') {
            # Only CI workflows are read: losing or disarming a job or step is worth a look.
            if ($change.File -notmatch '(^|/)\.github/') { continue }
            if ($change.Sign -eq '-' -and $change.Text.Trim()) {
                Add-Note $change.File $key "removes a line from a CI workflow: $key" $where
            }
            elseif ($change.Text -match 'continue-on-error|^\s*if:\s*(false|\$\{\{\s*false)') {
                Add-Note $change.File $key "lets a CI step fail or skips it: $key" $where
            }
            continue
        }
        if ($change.File -like '*.cs' -and $change.Sign -eq '+') {
            foreach ($guard in $codeGuards) {
                if ($change.Text -match $guard.Pattern) { Add-Note $change.File $key "$($guard.Why): $key" $where }
            }
        }
        elseif ($change.File -like '*.slnx') {
            if ($change.Sign -eq '-' -and $change.Text -match '<Project\b') { Add-Note $change.File $key "removes a project: $key" $where }
        }
        elseif ($change.File -notlike '*.cs') {
            foreach ($guard in $buildGuards) {
                if ($change.Text -match $guard.Pattern) { Add-Note $change.File $key "$($guard.Why): $key" $where }
            }
            if ($change.Sign -eq '-' -and $change.Text -match 'MercatorSimTier') { Add-Note $change.File $key "removes a determinism tier: $key" $where }
        }
    }

    # Tests that existed at the base and are gone (renames count: say why).
    $before = Get-TestNames (git -C $repo grep -h -E -A8 '\[\s*(Test|TestCase|TestCaseSource|Theory)\b' $base -- 'tests' 2>$null)
    $now = Get-TestNames (git -C $repo grep --untracked -h -E -A8 '\[\s*(Test|TestCase|TestCaseSource|Theory)\b' -- 'tests' 2>$null)
    foreach ($missing in $before | Where-Object { $_ -notin $now }) {
        Add-Note 'tests' "removed:$missing" "test removed or renamed: $missing"
    }

    foreach ($file in Get-ChangedFiles $base) {
        if ($file -match '\.(g|generated|designer)\.cs$') { Add-Note $file 'generated' 'generated-code files skip the analyzers' }
        $rule = Test-Protected $file
        if (-not $rule -or $onMain) { continue }
        if ($rule.Open) { Add-Note $file 'changed' "changed ($($rule.Why))" }
        elseif (-not (Test-OwnGoalStatement $file $base)) { Add-Violation $file 'changed' "owner-controlled file changed ($($rule.Why))" }
    }
    if (-not $onMain -and (Test-Path -LiteralPath (Join-Path $repo '.claude' 'settings.local.json'))) {
        Add-Violation '.claude/settings.local.json' 'exists' 'local Claude settings can disable the hooks; not allowed in goal worktrees'
    }
    if (-not $onMain) {
        # MSBuild imports <project>.user by itself and git ignores it, so it could change any build setting unseen.
        Get-ChildItem -LiteralPath $repo -Recurse -File -Filter '*proj.user' -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '[\\/](obj|bin|\.git)[\\/]' } |
            ForEach-Object {
                $relative = [System.IO.Path]::GetRelativePath($repo, $_.FullName) -replace '\\', '/'
                Add-Violation $relative 'exists' 'a .user project file changes build settings unseen; not allowed in goal worktrees'
            }
    }

    Get-ChildItem -LiteralPath (Join-Path $repo 'src') -Recurse -Filter *.cs -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' } |
        ForEach-Object {
            $lineCount = (Get-Content -LiteralPath $_.FullName).Count
            if ($lineCount -gt $MaxSourceFileLines) {
                $rel = [System.IO.Path]::GetRelativePath($repo, $_.FullName).Replace('\', '/')
                Add-Violation $rel 'long-file' "$lineCount lines (limit $MaxSourceFileLines); split it by responsibility"
            }
        }

    foreach ($problem in Get-NewCommentProblems $repo $base) {
        Add-Violation $problem.File $problem.Key "line $($problem.Line): $($problem.Message)"
    }

    $ok = $violations.Count -eq 0
    Write-Step 'guard scan' $ok $timer
    if (-not $ok) {
        $violations | ForEach-Object { Write-Host "  $_" }
        Write-Host '  Shorten what is too long. The rest need the owner: revert them, or park the question in questions.md.'
    }
    if ($notes.Count -gt 0) {
        Write-Host 'Notes for review (not failures): give each a one-line reason in progress.md; the adversary reads them.'
        $notes | ForEach-Object { Write-Host "  $_" }
    }
    $ok
}

$total = [System.Diagnostics.Stopwatch]::StartNew()
# Nothing changed since a green check: there is nothing to build or test again.
$unchanged = $null -ne $checkedProjects -and $checkedProjects.Count -eq 0
$green = $unchanged -or (Test-Build)
if ($green) {
    $testsOk = $unchanged -or (Test-Suite)
    $guardOk = Test-GuardScan
    $green = $testsOk -and $guardOk
}
# The tree as it was before the build: an edit made while this ran is still a change to the next check.
if ($green -and $workingTree) { Set-Content -LiteralPath (Get-GreenTreeFile $repo) -Value $workingTree }
Write-Host ('{0} in {1:N1}s' -f $(if ($green) { 'GREEN' } else { 'RED' }), $total.Elapsed.TotalSeconds)
exit ([int](-not $green))
