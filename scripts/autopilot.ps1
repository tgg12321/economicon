# SPDX-License-Identifier: AGPL-3.0-only
#
# Works a goal from start to finish without the owner: plans it, runs one Claude session per task in the goal's
# own worktree, verifies between sessions, and finishes with the adversarial review and a pull request.
#
#   pwsh scripts/autopilot.ps1 <goal>                                       # goal.md must exist (see work/README.md)
#   pwsh scripts/autopilot.ps1 <goal> -PermissionMode bypassPermissions     # isolated machines only (the VPS)
#
# Stops when the goal is finished, when every remaining task is blocked on an owner question, or when two
# sessions in a row make no progress. Session transcripts go to <worktree>/.autopilot/.

[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][string]$Goal,
    [ValidateSet('auto', 'acceptEdits', 'bypassPermissions')][string]$PermissionMode = 'auto'
)

$ErrorActionPreference = 'Stop'
$repo = (git rev-parse --show-toplevel).Trim()
$worktree = & (Join-Path $PSScriptRoot 'worktree.ps1') new $Goal
$goalDir = Join-Path $worktree 'work' $Goal
$logDir = Join-Path $worktree '.autopilot'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

function Write-Status([string]$Message) {
    Write-Host ('[{0:HH:mm:ss}] {1}' -f (Get-Date), $Message)
}

# The owner's goal statement may have been written in the main checkout; bring it onto the goal branch.
if (-not (Test-Path (Join-Path $goalDir 'goal.md'))) {
    $source = Join-Path $repo 'work' $Goal 'goal.md'
    if (-not (Test-Path $source)) { throw "Write work/$Goal/goal.md first (see work/README.md)." }
    New-Item -ItemType Directory -Force -Path $goalDir | Out-Null
    Copy-Item $source $goalDir
    git -C $worktree add "work/$Goal/goal.md"
    git -C $worktree commit --quiet -m "docs: goal $Goal"
}

function Invoke-Session([string]$Prompt) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $log = Join-Path $logDir "$stamp.log"
    Write-Status "session: $Prompt (log: $log)"
    Push-Location $worktree
    try {
        claude -p $Prompt --permission-mode $PermissionMode *> $log
    }
    finally {
        Pop-Location
    }
}

function Get-Plan {
    Get-Content (Join-Path $goalDir 'plan.json') -Raw | ConvertFrom-Json
}

function Get-ProgressMarker {
    # Anything that counts as progress: new commits, tasks passing, questions parked.
    $plan = Get-Plan
    $passed = @($plan.tasks | Where-Object passes).Count
    $blocked = @($plan.tasks | Where-Object blocked_by).Count
    "$(git -C $worktree rev-parse HEAD)|$passed|$blocked"
}

if (-not (Test-Path (Join-Path $goalDir 'plan.json'))) {
    Invoke-Session "/plan-goal $Goal"
    if (-not (Test-Path (Join-Path $goalDir 'plan.json'))) { throw 'Planning produced no plan.json; see the log.' }
}

$idle = 0
while ($true) {
    $plan = Get-Plan
    $open = @($plan.tasks | Where-Object { -not $_.passes })
    $workable = @($open | Where-Object { -not $_.blocked_by })
    Write-Status ("{0} of {1} tasks pass, {2} blocked on questions" -f
        ($plan.tasks.Count - $open.Count), $plan.tasks.Count, ($open.Count - $workable.Count))

    if ($open.Count -eq 0) { break }
    if ($workable.Count -eq 0) {
        Write-Status "Every remaining task waits on the owner: see work/$Goal/questions.md in $worktree"
        exit 2
    }

    $before = Get-ProgressMarker
    Invoke-Session "/work-task $Goal"
    $after = Get-ProgressMarker
    $idle = if ($after -eq $before) { $idle + 1 } else { 0 }
    if ($idle -ge 2) {
        Write-Status 'Two sessions in a row made no progress; stopping for the owner. See the latest logs.'
        exit 3
    }
}

Invoke-Session "/finish-goal $Goal"
Write-Status "Finished. Summary: $goalDir/summary.md"
