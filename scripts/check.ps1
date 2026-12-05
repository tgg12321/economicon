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
$FastTestLimitSeconds = 1.0
$HangTimeout = '5m'

$repo = [System.IO.Path]::GetFullPath((git rev-parse --show-toplevel).Trim())
if (-not $Solution) {
    $Solution = Get-ChildItem -Path $repo -Filter *.slnx | Select-Object -First 1 -ExpandProperty FullName
}
$configuration = if ($Full) { 'Release' } else { 'Debug' }
$failed = $false
$total = [System.Diagnostics.Stopwatch]::StartNew()

function Write-Step([string]$Name, [bool]$Ok, [System.Diagnostics.Stopwatch]$Timer) {
    $mark = if ($Ok) { 'ok  ' } else { 'FAIL' }
    Write-Host ('[{0}] {1,-14} {2,6:N1}s' -f $mark, $Name, $Timer.Elapsed.TotalSeconds)
}

function Get-RelativePath([string]$Path) {
    [System.IO.Path]::GetRelativePath($repo, $Path).Replace('\', '/')
}

# ---- 1. Build: analyzers, formatting and style rules are build errors ----
$timer = [System.Diagnostics.Stopwatch]::StartNew()
$buildOutput = dotnet build $Solution -c $configuration --nologo -v q -clp:NoSummary 2>&1
$buildOk = $LASTEXITCODE -eq 0
Write-Step 'build' $buildOk $timer
if (-not $buildOk) {
    $buildOutput | Where-Object { $_ -match ': (error|warning) ' } |
        ForEach-Object { ($_ -replace '\s*\[[^\]]+\]$', '' -replace '\s*\(https?://[^)]+\)', '').Replace($repo, '').TrimStart('\', '/') } |
        Sort-Object -Unique | Select-Object -First 40 | ForEach-Object { Write-Host "  $_" }
    Write-Host 'RED'
    exit 1
}

# ---- 2. Tests: results come from TRX files, so failures and slow fast-tier tests are reported precisely ----
$timer = [System.Diagnostics.Stopwatch]::StartNew()
$results = Join-Path ([System.IO.Path]::GetTempPath()) "econ-check-$PID"
$testArgs = @('test', $Solution, '-c', $configuration, '--no-build', '--nologo', '-v', 'q',
    '--logger', 'trx', '--results-directory', $results, '--blame-hang-timeout', $HangTimeout)
if (-not $Full) { $testArgs += @('--filter', 'TestCategory!=Slow') }
$testOutput = & dotnet @testArgs 2>&1
$runOk = $LASTEXITCODE -eq 0

$problems = @()
foreach ($trx in Get-ChildItem -Path $results -Filter *.trx -Recurse -ErrorAction SilentlyContinue) {
    [xml]$doc = Get-Content $trx.FullName -Raw
    foreach ($r in $doc.TestRun.Results.UnitTestResult) {
        if ($r.outcome -eq 'Failed') {
            $message = $r.Output.ErrorInfo.Message -replace '\s+', ' '
            $where = ($r.Output.ErrorInfo.StackTrace -split "`n" | Where-Object { $_ -match ':line \d+' } |
                Select-Object -First 1) -replace '^\s*at\s+', ''
            $problems += "$($r.testName): $($message.Trim())"
            if ($where) { $problems += "    at $($where.Trim().Replace($repo, ''))" }
        }
        elseif (-not $Full -and [TimeSpan]::Parse($r.duration).TotalSeconds -gt $FastTestLimitSeconds) {
            $problems += "$($r.testName): took $([TimeSpan]::Parse($r.duration).TotalSeconds.ToString('N1'))s; fast tests must take <= ${FastTestLimitSeconds}s. Speed it up or mark it [Category(`"Slow`")]."
        }
    }
}
Remove-Item -Recurse -Force -Path $results -ErrorAction SilentlyContinue
if (-not $runOk -and $problems.Count -eq 0) {
    $problems += ($testOutput | Select-Object -Last 30)   # crash, hang or a failure without a TRX entry
}
$testsOk = $problems.Count -eq 0
Write-Step ($(if ($Full) { 'tests (all)' } else { 'tests (fast)' })) $testsOk $timer
$problems | ForEach-Object { Write-Host "  $_" }
$failed = $failed -or -not $testsOk

# ---- 3. Guard scan: changes that need the owner's approval ----
# Compares the working tree (including new files) with where this branch left origin/main, or with HEAD on main.
$timer = [System.Diagnostics.Stopwatch]::StartNew()
$base = git -C $repo merge-base HEAD origin/main 2>$null
if (-not $base -or (git -C $repo branch --show-current) -eq 'main') { $base = 'HEAD' }
$approvedFile = Join-Path $repo 'quality' 'approved-exceptions.txt'
$approved = @()
if (Test-Path $approvedFile) {
    $approved = Get-Content $approvedFile | Where-Object { $_ -and -not $_.StartsWith('#') }
}

$guards = @(
    @{ Pattern = '^\+.*#pragma\s+warning\s+disable'; Why = 'suppresses a warning' }
    @{ Pattern = '^\+.*SuppressMessage'; Why = 'suppresses an analyzer rule' }
    @{ Pattern = '^\+.*\[.*\b(Ignore|Explicit)\b'; Why = 'skips a test' }
    @{ Pattern = '^\+.*Assert\.(Pass|Inconclusive|Ignore)\s*\('; Why = 'short-circuits a test' }
    @{ Pattern = '^-.*\[\s*(Test|TestCase|TestCaseSource|Theory)\b'; Why = 'removes a test' }
)

$diffLines = @(git -C $repo diff $base --unified=0 --no-color -- '*.cs' 2>$null)
foreach ($new in git -C $repo ls-files --others --exclude-standard -- '*.cs') {
    $diffLines += "+++ b/$new"
    $diffLines += Get-Content (Join-Path $repo $new) | ForEach-Object { "+$_" }
}

$violations = @()
$file = ''
foreach ($line in $diffLines) {
    if ($line -match '^\+\+\+ b/(.+)$') { $file = $Matches[1]; continue }
    if ($line -match '^(\+\+\+|---) ') { continue }
    foreach ($guard in $guards) {
        if ($line -match $guard.Pattern -and "$file|$($line.Trim())" -notin $approved) {
            $violations += "$file : $($guard.Why): $($line.Trim())"
        }
    }
}
foreach ($golden in git -C $repo diff $base --name-only -- '*.verified.*' 2>$null) {
    if ("$golden|golden" -notin $approved) { $violations += "$golden : golden file changed" }
}
Get-ChildItem -Path (Join-Path $repo 'src') -Recurse -Filter *.cs -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' -and $_.Name -notlike '*.g.cs' } |
    ForEach-Object {
        $lineCount = (Get-Content $_.FullName).Count
        $rel = Get-RelativePath $_.FullName
        if ($lineCount -gt 400 -and "$rel|long-file" -notin $approved) {
            $violations += "$rel : $lineCount lines (limit 400); split it by responsibility"
        }
    }

$guardOk = $violations.Count -eq 0
Write-Step 'guard scan' $guardOk $timer
if (-not $guardOk) {
    $violations | ForEach-Object { Write-Host "  $_" }
    Write-Host '  These need the owner. Revert them, or park the question in the goal''s questions.md.'
}
$failed = $failed -or -not $guardOk

Write-Host ('{0} in {1:N1}s' -f $(if ($failed) { 'RED' } else { 'GREEN' }), $total.Elapsed.TotalSeconds)
exit ([int]$failed)
