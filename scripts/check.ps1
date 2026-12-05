# SPDX-License-Identifier: AGPL-3.0-only
#
# The single pass/fail gate for this repo (and for game repos built on Economicon).
# Fast by default: build + fast tests + guard scan. -Full adds slow tests and builds Release.
# Exit code 0 = green, 1 = red. Prints only what failed.
#
#   pwsh scripts/check.ps1            # fast tier: between TDD steps, and the Stop hook
#   pwsh scripts/check.ps1 -Full      # before finishing a task or pushing; CI runs this
#
# Run from anywhere inside the repo to check. The repo is found with git; the quality settings come from the
# engine checkout this script lives in.

[CmdletBinding()]
param(
    [switch]$Full,
    [string]$Solution
)

$ErrorActionPreference = 'Stop'
# git and dotnet write UTF-8; decode it as such whatever the console code page is.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$FastTestLimitSeconds = 1.0
$FastHangTimeout = '5m'
$MaxSourceFileLines = 400

$repo = [System.IO.Path]::GetFullPath((git rev-parse --show-toplevel).Trim())
$engineQuality = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..' 'quality'))
if (-not $Solution) {
    $Solution = Get-ChildItem -LiteralPath $repo -Filter *.slnx | Select-Object -First 1 -ExpandProperty FullName
}
$configuration = if ($Full) { 'Release' } else { 'Debug' }
$branch = "$(git -C $repo branch --show-current)"
$onMain = $branch -eq 'main'
# A pull request build checks out a detached merge commit; GitHub names the branch under review. It is used
# only to find the goal, never to decide that this is main.
if (-not $branch -and $env:GITHUB_HEAD_REF) { $branch = $env:GITHUB_HEAD_REF }

function Write-Step([string]$Name, [bool]$Ok, [System.Diagnostics.Stopwatch]$Timer) {
    $mark = if ($Ok) { 'ok  ' } else { 'FAIL' }
    Write-Host ('[{0}] {1,-14} {2,6:N1}s' -f $mark, $Name, $Timer.Elapsed.TotalSeconds)
}

function Invoke-Git([string[]]$Arguments) {
    # Paths stay unquoted (core.quotepath=off) so names with spaces or accents parse as written.
    git -C $repo -c core.quotepath=off @Arguments
}

# ---------------------------------------------------------------------------------------------------------
# 1. Build: analyzers, formatting and style rules are build errors.
# ---------------------------------------------------------------------------------------------------------
function Test-Build {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $output = dotnet build $Solution -c $configuration --nologo -v q -clp:NoSummary 2>&1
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
function Get-TestProblems([string]$ResultsDir) {
    $problems = @()
    $executed = 0
    foreach ($trx in Get-ChildItem -LiteralPath $ResultsDir -Filter *.trx -Recurse -ErrorAction SilentlyContinue) {
        [xml]$doc = Get-Content -LiteralPath $trx.FullName -Raw
        foreach ($result in $doc.TestRun.Results.UnitTestResult) {
            $seconds = [TimeSpan]::Parse($result.duration).TotalSeconds
            switch ($result.outcome) {
                'Passed' {
                    $executed++
                    if (-not $Full -and $seconds -gt $FastTestLimitSeconds) {
                        $problems += "$($result.testName): took $($seconds.ToString('N1'))s; fast tests must take <= ${FastTestLimitSeconds}s. Speed it up or mark it [Category(`"Slow`")]."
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
    @{ Problems = $problems; Executed = $executed }
}

function Test-Suite {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $resultsDir = Join-Path ([System.IO.Path]::GetTempPath()) "econ-check-$([guid]::NewGuid().ToString('N'))"
    $testArgs = @('test', $Solution, '-c', $configuration, '--no-build', '--nologo', '-v', 'q',
        '--logger', 'trx', '--results-directory', $resultsDir)
    if (-not $Full) { $testArgs += @('--filter', 'TestCategory!=Slow', '--blame-hang-timeout', $FastHangTimeout) }
    try {
        $output = & dotnet @testArgs 2>&1
        $runOk = $LASTEXITCODE -eq 0
        $report = Get-TestProblems $resultsDir
    }
    finally {
        Remove-Item -LiteralPath $resultsDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    $problems = $report.Problems
    $crashes = $output | Where-Object { $_ -match 'crashed|aborted|exited with error|Testhost process' }
    if ($crashes) { $problems += $crashes | ForEach-Object { "test host: $_" } }
    if (-not $runOk -and $problems.Count -eq 0) { $problems += $output | Select-Object -Last 30 }
    $testProjects = Get-ChildItem -LiteralPath (Join-Path $repo 'tests') -Recurse -Filter *.csproj -ErrorAction SilentlyContinue
    if ($testProjects -and $report.Executed -eq 0) { $problems += 'No tests ran.' }

    $ok = $problems.Count -eq 0
    Write-Step ($(if ($Full) { 'tests (all)' } else { 'tests (fast)' })) $ok $timer
    $problems | ForEach-Object { Write-Host "  $_" }
    $ok
}

# ---------------------------------------------------------------------------------------------------------
# 3. Guard scan: changes that need the owner's approval.
# Compares the working tree (including new files) with where this branch left main.
# ---------------------------------------------------------------------------------------------------------
$codeGuards = @(
    @{ Pattern = '#pragma\s+warning\s+disable'; Why = 'suppresses a warning' }
    @{ Pattern = 'SuppressMessage'; Why = 'suppresses an analyzer rule' }
    @{ Pattern = '<auto-generated|#nullable\s+disable'; Why = 'switches off analysis or nullability' }
    @{ Pattern = '\[.*\b(Ignore|Explicit|Platform|Retry)\b'; Why = 'skips or retries a test' }
    @{ Pattern = '\b(Assert\.(Pass|Inconclusive|Ignore|Warn)|Assume\.That)\s*\('; Why = 'short-circuits a test' }
)
$buildGuards = @(
    @{ Pattern = 'NoWarn|WarningsNotAsErrors|TreatWarningsAsErrors|RunAnalyzers|EnforceCodeStyleInBuild|AnalysisLevel|AnalysisMode|GlobalAnalyzerConfigFiles|EconomiconQualityDir|GenerateDocumentationFile|<Nullable'; Why = 'changes analysis settings' }
    @{ Pattern = 'VersionOverride|CentralPackage|PackageVersion'; Why = 'changes package versions' }
    @{ Pattern = '<Compile\s+Remove|<Import\b'; Why = 'changes what gets compiled or imported' }
)

function Get-ScanBase {
    $base = git -C $repo merge-base HEAD origin/main 2>$null
    if (-not $base -and -not $onMain) { $base = git -C $repo merge-base HEAD main 2>$null }
    if (-not $base -and -not $onMain) { $base = git -C $repo rev-list --max-parents=0 HEAD | Select-Object -First 1 }
    if (-not $base -or $onMain) { $base = 'HEAD' }
    $base
}

function Get-AddedAndRemovedLines([string]$Base) {
    # Yields @{ File; Sign; Text } for every added/removed line in watched files, new untracked files included.
    $watched = @('*.cs', '*.csproj', '*.props', '*.targets', '*.rsp', '*.slnx', '*.globalconfig')
    $file = ''
    foreach ($line in Invoke-Git (@('diff', $Base, '--unified=0', '--no-color', '--no-ext-diff', '--') + $watched)) {
        if ($line -match '^--- a/(.+?)\s*$') { $file = $Matches[1]; continue }
        if ($line -match '^\+\+\+ b/(.+?)\s*$') { $file = $Matches[1]; continue }
        if ($line -match '^(\+\+\+|---) ') { continue }
        if ($line -match '^([+-])(.*)$') { @{ File = $file; Sign = $Matches[1]; Text = $Matches[2] } }
    }
    foreach ($new in (Invoke-Git (@('ls-files', '--others', '--exclude-standard', '-z', '--') + $watched)) -split "`0") {
        if (-not $new) { continue }
        foreach ($text in Get-Content -LiteralPath (Join-Path $repo $new)) { @{ File = $new; Sign = '+'; Text = $text } }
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
        ForEach-Object { $parts = $_ -split "`t"; @{ Pattern = $parts[0]; Why = $parts[1]; Grantable = $parts[2] -eq 'grantable' } }
}

function Get-GoalGrants {
    # Owner files this goal's approved goal.md lets it change, as regexes. A granted path is literal except
    # `*` (within one folder) and `**` (across folders). guard.py reads the same section.
    if ($branch -notmatch '^goal/([a-z0-9][a-z0-9-]*)$') { return }
    $statement = Join-Path $repo 'work' $Matches[1] 'goal.md'
    if (-not (Test-Path -LiteralPath $statement)) { return }
    $text = Get-Content -LiteralPath $statement -Raw
    if ($text -notmatch '(?im)^\s*-\s*\*\*Status:\*\*\s*approved') { return }
    $section = ($text -split [regex]::Escape('## Owner files this goal may change'), 2)[1]
    if (-not $section) { return }
    foreach ($grant in [regex]::Matches(($section -split "`n## ", 2)[0], '(?m)^\s*-\s*`([^`]+)`')) {
        $parts = [regex]::Split($grant.Groups[1].Value.Trim().Replace('\', '/'), '(\*\*|\*)')
        $body = $parts | ForEach-Object { if ($_ -eq '**') { '.*' } elseif ($_ -eq '*') { '[^/]*' } else { [regex]::Escape($_) } }
        "^$(-join $body)$"
    }
}

function Test-OwnGoalStatement([string]$File, [string]$Base) {
    # The autopilot commits the owner's goal.md onto goal/<name> once; it must never change after that.
    if ($branch -notmatch '^goal/(.+)$' -or $File -ne "work/$($Matches[1])/goal.md") { return $false }
    $modified = Invoke-Git @('log', '--format=%H', '--diff-filter=M', "$Base..HEAD", '--', $File)
    $uncommitted = Invoke-Git @('diff', '--name-only', 'HEAD', '--', $File)
    -not $modified -and -not $uncommitted
}

function Test-GuardScan {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $base = Get-ScanBase
    $approvedFile = Join-Path $repo 'quality' 'approved-exceptions.txt'
    $approved = @()
    if (Test-Path -LiteralPath $approvedFile) {
        $approved = Get-Content -LiteralPath $approvedFile | Where-Object { $_ -and -not $_.StartsWith('#') }
    }
    $violations = [System.Collections.Generic.List[string]]::new()
    function Add-Violation([string]$File, [string]$Key, [string]$Message) {
        if ("$File|$Key" -notin $approved) { $violations.Add("$File : $Message") }
    }

    $protectedRules = @(Get-ProtectedRules)
    function Test-Protected([string]$File) {
        foreach ($rule in $protectedRules) { if ($File -match "(?i)$($rule.Pattern)") { return $rule } }
        $null
    }
    $grants = @(Get-GoalGrants)
    function Test-Granted([string]$File, $Rule) {
        if (-not $Rule.Grantable) { return $false }
        foreach ($grant in $grants) { if ($File -match "(?i)$grant") { return $true } }
        $false
    }

    foreach ($change in Get-AddedAndRemovedLines $base) {
        # Owner-controlled files are judged as a whole below. One the goal grants may gain lines, but a line it
        # loses is still held to the build guards, so a grant cannot be used to switch a setting off.
        $rule = Test-Protected $change.File
        if ($rule -and -not ($change.Sign -eq '-' -and (Test-Granted $change.File $rule))) { continue }
        $key = "$($change.Sign)$($change.Text.Trim())"
        if ($change.File -like '*.cs' -and $change.Sign -eq '+') {
            foreach ($guard in $codeGuards) {
                if ($change.Text -match $guard.Pattern) { Add-Violation $change.File $key "$($guard.Why): $key" }
            }
        }
        elseif ($change.File -like '*.slnx') {
            if ($change.Sign -eq '-' -and $change.Text -match '<Project\b') { Add-Violation $change.File $key "removes a project: $key" }
        }
        elseif ($change.File -notlike '*.cs') {
            foreach ($guard in $buildGuards) {
                if ($change.Text -match $guard.Pattern) { Add-Violation $change.File $key "$($guard.Why): $key" }
            }
            if ($change.Sign -eq '-' -and $change.Text -match 'EconomiconSimTier') { Add-Violation $change.File $key "removes a determinism tier: $key" }
        }
    }

    # Tests that existed at the base must still exist (renames count: say why to the owner).
    $before = Get-TestNames (git -C $repo grep -h -E -A8 '\[\s*(Test|TestCase|TestCaseSource|Theory)\b' $base -- 'tests' 2>$null)
    $now = Get-TestNames (git -C $repo grep --untracked -h -E -A8 '\[\s*(Test|TestCase|TestCaseSource|Theory)\b' -- 'tests' 2>$null)
    foreach ($missing in $before | Where-Object { $_ -notin $now }) {
        Add-Violation 'tests' "removed:$missing" "test removed or renamed: $missing"
    }

    foreach ($file in Get-ChangedFiles $base) {
        if ($file -match '\.(g|generated|designer)\.cs$') { Add-Violation $file 'generated' 'generated-code files skip the analyzers' }
        $rule = Test-Protected $file
        if ($rule -and -not $onMain -and -not (Test-OwnGoalStatement $file $base) -and -not (Test-Granted $file $rule)) {
            Add-Violation $file 'changed' "owner-controlled file changed ($($rule.Why))"
        }
    }
    if (-not $onMain -and (Test-Path -LiteralPath (Join-Path $repo '.claude' 'settings.local.json'))) {
        Add-Violation '.claude/settings.local.json' 'exists' 'local Claude settings can disable the hooks; not allowed in goal worktrees'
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

    $ok = $violations.Count -eq 0
    Write-Step 'guard scan' $ok $timer
    if (-not $ok) {
        $violations | ForEach-Object { Write-Host "  $_" }
        Write-Host '  These need the owner. Revert them, or park the question in the goal''s questions.md.'
    }
    $ok
}

$total = [System.Diagnostics.Stopwatch]::StartNew()
$green = Test-Build
if ($green) {
    $testsOk = Test-Suite
    $guardOk = Test-GuardScan
    $green = $testsOk -and $guardOk
}
Write-Host ('{0} in {1:N1}s' -f $(if ($green) { 'GREEN' } else { 'RED' }), $total.Elapsed.TotalSeconds)
exit ([int](-not $green))
