# SPDX-License-Identifier: AGPL-3.0-only
#
# The single pass/fail gate for this repo (and for game repos built on Economicon).
# Fast by default: build + fast tests + guard scan. -Full adds slow tests and builds Release.
# Exit code 0 = green, 1 = red. Prints only what failed.
#
#   pwsh scripts/check.ps1            # fast tier: between TDD steps, and the Stop hook
#   pwsh scripts/check.ps1 -Full      # CI runs this at every push; locally once, when a goal finishes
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
# A pull request build checks out a detached merge commit; GitHub names the branch under review. The name is
# used only to find the goal, never to decide that this is main, and only for a pull request from this repo:
# a fork chooses its own branch name and goal.md, so it gets no goal and no grants.
function Get-PullRequestBranch {
    if (-not $env:GITHUB_HEAD_REF -or -not $env:GITHUB_EVENT_PATH -or -not (Test-Path -LiteralPath $env:GITHUB_EVENT_PATH)) { return '' }
    try { $head = (Get-Content -LiteralPath $env:GITHUB_EVENT_PATH -Raw | ConvertFrom-Json).pull_request.head }
    catch { return '' }
    if ($head.repo.full_name -and $head.repo.full_name -eq $env:GITHUB_REPOSITORY) { $env:GITHUB_HEAD_REF } else { '' }
}
if (-not $branch) { $branch = Get-PullRequestBranch }
# A review worktree (the adversary's) is detached at a commit of the goal it reviews. When exactly one goal
# branch, local or on origin, contains that commit, the checkout is that goal's work and gets its grants. A
# commit made while detached is on no branch, so it gets none, and a commit that is already part of main is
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
    @{ Pattern = '#\s*pragma\s+warning\s+disable'; Why = 'suppresses a warning' }
    @{ Pattern = 'SuppressMessage'; Why = 'suppresses an analyzer rule' }
    @{ Pattern = '<auto-?generated|GeneratedCode|#\s*nullable\s+disable'; Why = 'switches off analysis or nullability' }
    @{ Pattern = '\[.*\b(Ignore|Explicit|Platform|Retry)\b'; Why = 'skips or retries a test' }
    @{ Pattern = '\b(Assert\.(Pass|Inconclusive|Ignore|Warn)|Assume\.That)\s*\('; Why = 'short-circuits a test' }
)
$buildGuards = @(
    @{ Pattern = 'NoWarn|WarningsNotAsErrors|TreatWarningsAsErrors|RunAnalyzers|EnforceCodeStyleInBuild|AnalysisLevel|AnalysisMode|GlobalAnalyzerConfigFiles|EconomiconQualityDir|GenerateDocumentationFile|<Nullable|IsAotCompatible|IsTrimmable|Enable(Trim|Aot|SingleFile)Analyzer|SuppressTrimAnalysisWarnings|WarningLevel|_RequiresILLinkPack|EditorConfigFiles|<Analyzer\s+Remove'; Why = 'changes analysis settings' }
    @{ Pattern = 'VersionOverride|CentralPackage|PackageVersion'; Why = 'changes package versions' }
    @{ Pattern = '<Compile\s+Remove|<Import\b'; Why = 'changes what gets compiled or imported' }
    @{ Pattern = 'severity\s*=\s*(none|silent|suggestion)'; Why = 'lowers an analyzer rule' }
)
$addingPackages = 'changes package versions'

function Get-ScanBase {
    # Full ref names: a local branch called origin/main must not stand in for the real one.
    $base = git -C $repo merge-base HEAD refs/remotes/origin/main 2>$null
    if (-not $base -and -not $onMain) { $base = git -C $repo merge-base HEAD refs/heads/main 2>$null }
    if (-not $base -and -not $onMain) { $base = git -C $repo rev-list --max-parents=0 HEAD | Select-Object -First 1 }
    if (-not $base -or $onMain) { $base = 'HEAD' }
    $base
}

function Get-AddedAndRemovedLines([string]$Base) {
    # Yields @{ File; Sign; Text } for every added/removed line in watched files, new untracked files included.
    $watched = @('*.cs', '*.csproj', '*.props', '*.targets', '*.rsp', '*.slnx', '*.globalconfig', '*.editorconfig', '*.yml', '*.yaml')
    # One diff per file, so the file name never comes from diff text (a content line can look like a header).
    foreach ($file in (Invoke-Git (@('diff', '--name-only', '-z', $Base, '--') + $watched)) -split "`0") {
        if (-not $file) { continue }
        $inHunk = $false
        foreach ($line in Invoke-Git @('diff', $Base, '--unified=0', '--no-color', '--no-ext-diff', '--', $file)) {
            if (-not $inHunk) { $inHunk = $line.StartsWith('@@'); continue }
            if ($line -match '^([+-])(.*)$') { @{ File = $file; Sign = $Matches[1]; Text = $Matches[2] } }
        }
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
        ForEach-Object { $parts = $_ -split "`t"; @{ Pattern = $parts[0]; Why = "$($parts[1])"; Grantable = "$($parts[2])".Trim() -eq 'grantable' } }
}

function Get-GoalGrants {
    # Owner files this goal's approved goal.md lets it change, as regexes. guard.py reads the same section by
    # the same rules: the status comes from the header above the first section; grants are the top-level
    # "- `path`" bullets directly under the heading "## Owner files this goal may change", up to the next
    # heading of any level, ignoring fenced code. A path is literal except `*` (within one folder), `**`
    # (across folders) and a leading `**/` (any folder, including none).
    if ($branch -cnotmatch '^goal/([a-z0-9][a-z0-9-]*)$') { return }
    $statement = Join-Path $repo 'work' $Matches[1] 'goal.md'
    if (-not (Test-Path -LiteralPath $statement)) { return }
    $lines = @(Get-Content -LiteralPath $statement)
    $approved = $false; $inside = $false; $fenced = $false; $sectionSeen = $false
    foreach ($line in $lines) {
        if ($line.TrimStart().StartsWith('```')) { $fenced = -not $fenced; continue }
        if ($fenced) { continue }
        if ($line -match '^#{1,6}\s') {
            if ($line.StartsWith('##')) { $sectionSeen = $true }
            $inside = $line.Trim() -ceq '## Owner files this goal may change'
            continue
        }
        if (-not $sectionSeen -and $line -match '^\s*-\s*\*\*Status:\*\*\s*approved\s*$') { $approved = $true }
        if ($inside -and $approved -and $line -cmatch '^- `([^`]+)`') {
            $grant = $Matches[1].Trim().Replace('\', '/')
            $prefix = ''
            if ($grant.StartsWith('**/')) { $prefix = '(?:.*/)?'; $grant = $grant.Substring(3) }
            $body = [regex]::Split($grant, '(\*\*|\*)') | ForEach-Object { if ($_ -eq '**') { '.*' } elseif ($_ -eq '*') { '[^/]*' } else { [regex]::Escape($_) } }
            "^$prefix$(-join $body)$"
        }
    }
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
        # Owner-controlled files are judged as a whole below, unless the goal grants them. A granted file is
        # held to the build guards line by line, added and removed (a setting is switched off by adding a
        # line as easily as by removing one); the one thing a grant adds is new package versions.
        $rule = Test-Protected $change.File
        $granted = $rule -and (Test-Granted $change.File $rule)
        if ($rule -and -not $granted) { continue }
        $key = "$($change.Sign)$($change.Text.Trim())"
        if ($change.File -match '\.ya?ml$') {
            # Only CI workflows are scanned: a granted one may gain jobs and steps, never lose or disarm one.
            if ($change.File -notmatch '(^|/)\.github/') { continue }
            if ($change.Sign -eq '-' -and $change.Text.Trim()) {
                Add-Violation $change.File $key "removes a line from a CI workflow: $key"
            }
            elseif ($change.Text -match 'continue-on-error|^\s*if:\s*(false|\$\{\{\s*false)') {
                Add-Violation $change.File $key "lets a CI step fail or skips it: $key"
            }
            continue
        }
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
                if ($granted -and $change.Sign -eq '+' -and $guard.Why -eq $addingPackages) { continue }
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
