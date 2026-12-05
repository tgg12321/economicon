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

function Set-ClaudeTrust([string]$Folder) {
    python3 (Join-Path $PSScriptRoot 'claude_trust.py') $Folder
}

switch ($Action) {
    'list' {
        git -C $repo worktree list
    }
    'new' {
        if (Test-Path $path) {
            Set-ClaudeTrust $path
            Write-Output $path
            return
        }
        git -C $repo fetch --quiet origin 2>$null
        $exists = git -C $repo branch --list $branch
        $remoteExists = git -C $repo branch --remotes --list "origin/$branch"
        if ($exists) {
            git -C $repo worktree add --quiet $path $branch
        }
        elseif ($remoteExists) {
            git -C $repo worktree add --quiet --track -b $branch $path "origin/$branch"
        }
        else {
            $start = if (git -C $repo branch --remotes --list 'origin/main') { 'origin/main' } else { 'main' }
            git -C $repo worktree add --quiet --no-track -b $branch $path $start
        }
        Set-ClaudeTrust $path
        Write-Output $path
    }
    'remove' {
        if (-not (Test-Path $path)) { throw "No worktree at $path." }
        if (git -C $path status --porcelain) { throw "$path has uncommitted changes; not removing it." }
        $unpushed = git -C $path log --oneline "origin/$branch..$branch" 2>$null
        if ($LASTEXITCODE -ne 0 -or $unpushed) { throw "$branch has commits that are not on origin; push them first." }
        git -C $repo worktree remove $path
        Write-Output "Removed $path (branch $branch is kept)."
    }
}
