# SPDX-License-Identifier: AGPL-3.0-only
#
# One worktree per goal, so agents working in parallel never share a checkout.
# Worktrees are siblings of the repo (<repo>--<goal>), which keeps relative paths such as ../economicon valid.
#
#   pwsh scripts/worktree.ps1 new <goal>      # create (or reuse) ../<repo>--<goal> on branch goal/<goal>; prints its path
#   pwsh scripts/worktree.ps1 list
#   pwsh scripts/worktree.ps1 remove <goal>   # only when the worktree is clean and its branch is pushed

[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][ValidateSet('new', 'list', 'remove')][string]$Action,
    [Parameter(Position = 1)][string]$Goal
)

$ErrorActionPreference = 'Stop'
$repo = [System.IO.Path]::GetFullPath((git rev-parse --path-format=absolute --git-common-dir).Trim() + '/..')
$repoName = Split-Path $repo -Leaf
if ($Action -ne 'list' -and $Goal -notmatch '^[a-z0-9][a-z0-9-]*$') {
    throw "Goal names are lowercase words joined by hyphens, e.g. m0-foundations (got '$Goal')."
}
$path = Join-Path (Split-Path $repo -Parent) "$repoName--$Goal"
$branch = "goal/$Goal"

function Invoke-Git([string[]]$Arguments) {
    # Native commands don't throw on failure; every git call here must succeed or the script stops.
    $output = git -C $repo @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git $($Arguments -join ' ') failed: $output" }
    $output
}

function Assert-GoalWorktree {
    $current = git -C $path branch --show-current 2>$null
    if ($LASTEXITCODE -ne 0 -or $current -ne $branch) {
        throw "$path exists but is not a worktree on $branch. Move it aside and run again."
    }
}

function Set-ClaudeTrust([string]$Folder) {
    # Claude Code ignores a folder's hooks, permissions and imports from the engine until the folder is trusted.
    python3 (Join-Path $PSScriptRoot 'claude_trust.py') $Folder
    if ($LASTEXITCODE -ne 0) { throw "Could not mark $Folder as trusted for Claude Code." }
}

switch ($Action) {
    'list' {
        Invoke-Git @('worktree', 'list')
    }
    'new' {
        if (-not (Test-Path $path)) {
            git -C $repo fetch --quiet origin 2>$null   # offline is fine: fall back to local branches
            if (git -C $repo branch --list $branch) {
                Invoke-Git @('worktree', 'add', '--quiet', $path, $branch) | Out-Null
            }
            elseif (git -C $repo branch --remotes --list "origin/$branch") {
                Invoke-Git @('worktree', 'add', '--quiet', '--track', '-b', $branch, $path, "origin/$branch") | Out-Null
            }
            else {
                $start = if (git -C $repo branch --remotes --list 'origin/main') { 'origin/main' } else { 'main' }
                Invoke-Git @('worktree', 'add', '--quiet', '--no-track', '-b', $branch, $path, $start) | Out-Null
            }
        }
        Assert-GoalWorktree
        Set-ClaudeTrust $path
        Write-Output $path
    }
    'remove' {
        if (-not (Test-Path $path)) { throw "No worktree at $path." }
        Assert-GoalWorktree
        if (git -C $path status --porcelain) { throw "$path has uncommitted changes; not removing it." }
        $unpushed = git -C $path log --oneline "origin/$branch..$branch" 2>$null
        if ($LASTEXITCODE -ne 0 -or $unpushed) { throw "$branch has commits that are not on origin; push them first." }
        Invoke-Git @('worktree', 'remove', $path) | Out-Null
        Write-Output "Removed $path (branch $branch is kept)."
    }
}
