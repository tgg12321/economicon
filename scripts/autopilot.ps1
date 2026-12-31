# SPDX-License-Identifier: AGPL-3.0-only
#
# Works a goal from start to finish without the owner: plans it, runs one Claude session per task in the goal's
# own worktree, runs the fast check after every session, and finishes with the adversarial review and a pull
# request. Each adversarial review is one session: it either writes summary.md or adds tasks, which go back to
# one session per task before the next review.
#
#   pwsh scripts/autopilot.ps1 <goal>                                       # goal.md must exist (see work/README.md)
#   pwsh scripts/autopilot.ps1 <goal> -PermissionMode bypassPermissions     # isolated machines only
#
# Only goals the owner approved (Status: approved, written with the new-goal skill) are worked; epics are
# worked through their child goals.
# Exit codes: 0 finished (pull request opened), 2 every remaining task waits on an owner question,
# 3 no progress in two sessions in a row or no summary after the reviews, 4 the plan's existing tasks were edited, 5 setup failed or the goal
# is not approved.
# Session logs go to <worktree>/.autopilot/, with each session's size in sessions.jsonl there.

[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][string]$Goal,
    [ValidateSet('auto', 'acceptEdits', 'bypassPermissions')][string]$PermissionMode = 'auto',
    # How large a session may grow before it is summed up and goes on from the summary. Every step reads the whole
    # session again, so its size is most of what a goal costs: summed up at 367,000 a step read about 170,000 tokens,
    # at 128,000 about 90,000. Raise it for a goal whose sessions repeat work or forget decisions.
    [ValidateRange(100000, 400000)][int]$SessionTokens = 120000,
    # High for a goal of hard physics or engine work; medium is worth trying where the way to do it is known.
    # The owner leaves both defaults to the agents (2026-12-30).
    [ValidateSet('low', 'medium', 'high', 'xhigh', 'max')][string]$Effort = 'high'
)

$ErrorActionPreference = 'Stop'

# Agents share the PC with the owner's games: this run and everything it starts stay off the game's cores and
# below its priority (scripts/agent-job.ps1 says why and how).
. (Join-Path $PSScriptRoot 'agent-job.ps1')
Enter-AgentJob
Enter-RunJob

function Write-Status([string]$Message) {
    Write-Host ('[{0:HH:mm:ss}] {1}' -f (Get-Date), $Message)
}

function Stop-Autopilot([int]$Code, [string]$Message) {
    Write-Status $Message
    exit $Code
}

$repo = (git rev-parse --show-toplevel).Trim()
$worktree = & (Join-Path $PSScriptRoot 'worktree.ps1') new $Goal
if ($LASTEXITCODE -ne 0 -or -not $worktree) { Stop-Autopilot 5 'Could not create the goal worktree.' }
$goalDir = Join-Path $worktree 'work' $Goal
$planFile = Join-Path $goalDir 'plan.json'
$stateDir = Join-Path $worktree '.autopilot'
New-Item -ItemType Directory -Force -Path $stateDir | Out-Null

# One autopilot per goal: a second one would share the checkout.
$lockFile = Join-Path $stateDir 'lock'
if (Test-Path $lockFile) {
    $owner = Get-Content $lockFile
    if (Get-Process -Id $owner -ErrorAction SilentlyContinue) { Stop-Autopilot 5 "Autopilot $owner is already running this goal." }
}
Set-Content -Path $lockFile -Value $PID

# A game repo's sessions also need to read the engine checkout beside it.
$engineRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$extraDirs = @()
if ([System.IO.Path]::GetFullPath($worktree) -ne $engineRoot) { $extraDirs = @('--add-dir', $engineRoot) }

# About 33,000 tokens of the window are held back for the summing up. Given as settings because the owner's own settings
# carry a window, and those win over the --autocompact option.
$SessionSettings = @{ env = @{ CLAUDE_CODE_AUTO_COMPACT_WINDOW = "$($SessionTokens + 35000)" } } | ConvertTo-Json -Compress

function Invoke-Session([string]$Prompt) {
    $log = Join-Path $stateDir ('{0:yyyyMMdd-HHmmss-fff}.log' -f (Get-Date))
    Write-Status "session: $Prompt (log: $log)"
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    Push-Location $worktree
    try {
        claude -p $Prompt --permission-mode $PermissionMode --output-format json --settings $SessionSettings --effort $Effort @extraDirs *> $log
        if ($LASTEXITCODE -ne 0) { Write-Status "session exited with code $LASTEXITCODE; see the log" }
    }
    finally {
        Pop-Location
    }
    $left = @(Stop-RunLeftovers)
    if ($left) { Write-Status "ended $($left.Count) processes the session left running: $(($left | Sort-Object -Unique) -join ', ')" }
    Write-SessionSize $Prompt $log $clock.Elapsed.TotalMinutes
}

function Write-SessionSize([string]$Prompt, [string]$Log, [double]$Minutes) {
    # Records how large the session grew, so tasks that outgrow one context get planned smaller (plan-goal).
    # The session prints one JSON result line; the log keeps its text and sessions.jsonl keeps its size.
    # Minutes are measured here: a session that is woken again by its own background work reports only
    # its last stretch in duration_ms (seen 2026-12-05: 0.7 min reported for a 14 min session).
    $lines = @(Get-Content $Log)
    $resultLine = $lines | Where-Object { $_ -match '^\s*\{.*"type"\s*:\s*"result"' } | Select-Object -Last 1
    if (-not $resultLine) { return }
    try { $result = $resultLine | ConvertFrom-Json } catch { return }

    $finalRequest = @($result.usage.iterations) | Select-Object -Last 1
    $size = [ordered]@{
        log           = Split-Path $Log -Leaf
        session       = $Prompt
        turns         = $result.num_turns
        minutes       = [math]::Round($Minutes, 1)
        contextTokens = $finalRequest.input_tokens + $finalRequest.cache_read_input_tokens + $finalRequest.cache_creation_input_tokens
    }
    $size | ConvertTo-Json -Compress | Add-Content (Join-Path $stateDir 'sessions.jsonl')
    @($lines | Where-Object { $_ -ne $resultLine }) + $result.result | Set-Content $Log
    Write-Status ('session size: {0} turns, {1} min, {2:N0} context tokens at the end' -f $size.turns, $size.minutes, $size.contextTokens)
}

function Test-Green {
    Push-Location $worktree
    try {
        # The fast check between sessions; the full check runs in finish-goal and on CI on the pull request.
        pwsh -NoProfile -File (Join-Path 'scripts' 'check.ps1') | Out-Null
        $LASTEXITCODE -eq 0
    }
    finally {
        Pop-Location
    }
}

function Get-Plan {
    try { Get-Content $planFile -Raw | ConvertFrom-Json }
    catch { $null }
}

function Get-TaskContract($Plan) {
    # What agents may not change once planned: each task's id, title, acceptance criteria and dependencies.
    $Plan.tasks | ForEach-Object { $_ | Select-Object id, title, acceptance, depends } | ConvertTo-Json -Depth 10 -Compress
}

function Test-TaskContract($Planned, $Current) {
    # Each planned task keeps its id, title, acceptance criteria and dependencies, in its place. It may
    # gain a dependency on a task added since planning: a final proof that must wait for a fix it found.
    $plannedIds = @($Planned | ForEach-Object id)
    for ($i = 0; $i -lt $Planned.Count; $i++) {
        $was = $Planned[$i]
        $now = if ($i -lt $Current.Count) { $Current[$i] } else { $null }
        if (-not $now) { return $false }
        foreach ($field in 'id', 'title', 'acceptance') {
            if (($was.$field | ConvertTo-Json -Depth 10 -Compress) -cne ($now.$field | ConvertTo-Json -Depth 10 -Compress)) { return $false }
        }
        $before = @($was.depends | Where-Object { $_ })
        $after = @($now.depends | Where-Object { $_ })
        if (@($before | Where-Object { $_ -cnotin $after }).Count) { return $false }
        if (@($after | Where-Object { $_ -cnotin $before -and $_ -cin $plannedIds }).Count) { return $false }
    }
    $true
}

try {
    # The owner's goal statement may have been written in the main checkout; bring it onto the goal branch.
    if (-not (Test-Path (Join-Path $goalDir 'goal.md'))) {
        $source = Join-Path $repo 'work' $Goal 'goal.md'
        if (-not (Test-Path $source)) { Stop-Autopilot 5 "Write work/$Goal/goal.md first (see work/README.md)." }
        New-Item -ItemType Directory -Force -Path $goalDir | Out-Null
        Copy-Item $source $goalDir
        git -C $worktree add "work/$Goal/goal.md"
        git -C $worktree commit --quiet -m "docs: goal $Goal"
        if ($LASTEXITCODE -ne 0) { Stop-Autopilot 5 'Could not commit goal.md on the goal branch.' }
    }

    $statement = Get-Content (Join-Path $goalDir 'goal.md') -Raw
    # Status and size are read from the header above the first section, so text further down cannot set them.
    $header = ($statement -split '(?m)^##\s', 2)[0]
    if ($header -notmatch '(?im)^\s*-\s*\*\*Status:\*\*\s*approved\s*$') {
        Stop-Autopilot 5 "work/$Goal/goal.md is not approved. Create or finish it with the owner first (the new-goal skill)."
    }
    if ($header -match '(?im)^\s*-\s*\*\*Size:\*\*\s*epic') {
        Stop-Autopilot 5 "$Goal is an epic. Work its child goals (listed in its Breakdown) one at a time instead."
    }

    if (-not (Get-Plan)) {
        Invoke-Session "/plan-goal $Goal"
        if (-not (Get-Plan)) { Stop-Autopilot 5 'Planning produced no readable plan.json; see the log.' }
    }
    $contractFile = Join-Path $stateDir 'plan-contract.json'
    if (-not (Test-Path $contractFile)) { Get-TaskContract (Get-Plan) | Set-Content $contractFile }
    $contract = Get-Content $contractFile -Raw

    # The goal statement must stay exactly as it was approved.
    $goalFile = Join-Path $goalDir 'goal.md'
    $goalHash = (Get-FileHash -LiteralPath $goalFile).Hash

    $idle = 0
    $reviews = 0
    while ($true) {
        if (-not (Test-Path -LiteralPath $goalFile) -or (Get-FileHash -LiteralPath $goalFile).Hash -ne $goalHash) {
            Write-Status 'goal.md changed during the run (agents never edit it); stopping for the owner.'
            exit 4
        }
        $plan = Get-Plan
        if (-not $plan) { Write-Status 'plan.json is no longer valid JSON; stopping for the owner.'; exit 4 }
        $planned = @($contract | ConvertFrom-Json)
        $current = @(Get-TaskContract $plan | ConvertFrom-Json)
        if (-not (Test-TaskContract $planned $current)) {
            Write-Status 'Existing tasks in plan.json were edited (only passes, blocked_by and a dependency on a task added since planning may change); stopping for the owner.'
            exit 4
        }

        $passing = @($plan.tasks | Where-Object passes | ForEach-Object id)
        $open = @($plan.tasks | Where-Object { -not $_.passes })
        $workable = @($open | Where-Object { -not $_.blocked_by -and -not (@($_.depends) | Where-Object { $_ -and $_ -notin $passing }) })
        Write-Status ('{0} of {1} tasks pass, {2} open, {3} workable now' -f $passing.Count, $plan.tasks.Count, $open.Count, $workable.Count)

        if ($open.Count -eq 0) {
            # Every task passes: one adversary round, which ends in summary.md or in new tasks for the loop above.
            if ($reviews -ge 4) {
                Write-Status 'finish-goal ran four times without writing summary.md; stopping for the owner.'
                exit 3
            }
            $reviews++
            Invoke-Session "/finish-goal $Goal"
            if (Test-Path (Join-Path $goalDir 'summary.md')) {
                Write-Status "Finished. Summary: $goalDir/summary.md"
                exit 0
            }
            $reviewed = Get-Plan
            if ($reviewed -and @($reviewed.tasks | Where-Object { -not $_.passes }).Count -gt 0) {
                Write-Status 'The adversary round added tasks; working them before the next round.'
                continue
            }
            Write-Status 'finish-goal produced neither summary.md nor new tasks; see the latest log.'
            exit 3
        }
        if ($workable.Count -eq 0) {
            Write-Status "Every remaining task waits on the owner: see work/$Goal/questions.md in $worktree"
            exit 2
        }

        $before = '{0}|{1}' -f $passing.Count, @($plan.tasks | Where-Object blocked_by).Count
        Invoke-Session "/work-task $Goal"
        $after = Get-Plan
        $green = Test-Green
        $progress = $after -and $green -and ('{0}|{1}' -f @($after.tasks | Where-Object passes).Count,
            @($after.tasks | Where-Object blocked_by).Count) -ne $before
        if (-not $green) { Write-Status 'The repo is red after the session; the next session starts by fixing it.' }
        $idle = if ($progress) { 0 } else { $idle + 1 }
        if ($idle -ge 2) {
            Write-Status 'Two sessions in a row made no progress; stopping for the owner. See the latest logs.'
            exit 3
        }
    }
}
finally {
    Remove-Item -Path $lockFile -ErrorAction SilentlyContinue
}
