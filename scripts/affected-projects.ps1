# SPDX-License-Identifier: AGPL-3.0-only
#
# Which projects the fast check has to build and test: those a change can reach since the last state this
# checkout was green in, or since the branch left main where it never was. Dot-sourced by check.ps1. Owner
# decision, 2026-12-25: the fast check had grown to minutes and is run several times a session. The full check,
# which runs before every merge, never uses this.
#
# What is not understood is not guessed at: Get-AffectedProjects answers $null, and the check covers everything.

# Files no project is built from. The tests that read the checkout itself still run for them.
$NotBuilt = '^(work|docs|\.claude|\.github)/|^[^/]+\.md$|^LICENSE$|^\.gitignore$'

# The working tree as a git tree, new files included, without touching the index anybody else is using.
function Get-WorkingTree([string]$Repo) {
    $index = [System.IO.Path]::GetTempFileName()
    $before = $env:GIT_INDEX_FILE
    try {
        Copy-Item -LiteralPath (git -C $Repo rev-parse --path-format=absolute --git-path index) -Destination $index -Force
        $env:GIT_INDEX_FILE = $index
        git -C $Repo add -A 2>$null
        if ($LASTEXITCODE -ne 0) { return '' }
        $tree = "$(git -C $Repo write-tree 2>$null)"
        if ($LASTEXITCODE -eq 0) { $tree } else { '' }
    }
    finally {
        $env:GIT_INDEX_FILE = $before
        Remove-Item -LiteralPath $index -Force -ErrorAction SilentlyContinue
    }
}

function Get-GreenTreeFile([string]$Repo) { git -C $Repo rev-parse --path-format=absolute --git-path econ-green-tree }

# The tree the change is counted from: the last green one while git still holds it, else where the branch left main.
function Get-TreeCheckedBefore([string]$Repo) {
    $file = Get-GreenTreeFile $Repo
    if (Test-Path -LiteralPath $file) {
        $tree = "$(Get-Content -LiteralPath $file -Raw)".Trim()
        if ($tree -match '^[0-9a-f]{40,64}$') {
            git -C $Repo cat-file -e "$tree^{tree}" 2>$null
            if ($LASTEXITCODE -eq 0) { return @{ Tree = $tree; Since = 'the last green check here' } }
        }
    }
    $base = git -C $Repo merge-base HEAD refs/remotes/origin/main 2>$null
    if ($base) { return @{ Tree = "$base"; Since = 'this branch left main' } }
    $null
}

# A path a project file names, from the repo's root, as a regex over repo paths.
function ConvertTo-PathPattern([string]$ProjectFolder, [string]$Written) {
    $parts = [System.Collections.Generic.List[string]]::new()
    foreach ($part in ("$ProjectFolder/$Written" -replace '\\', '/') -split '/') {
        if ($part -eq '..' -and $parts.Count) { $parts.RemoveAt($parts.Count - 1) }
        elseif ($part -notin '', '.') { $parts.Add($part) }
    }
    $pattern = [regex]::Escape($parts -join '/') -replace '\\\$\\\(.*?\\?\)', '.*'
    '^' + $pattern.Replace('\*\*/', '(.*/)?').Replace('\*\*', '.*').Replace('\*', '[^/]*').Replace('\?', '.') + '$'
}

# Every project of the checkout: its folder, the projects it is built from and the files outside its folder it takes in.
function Get-Projects([string]$Repo) {
    $projects = @{}
    foreach ($path in git -C $Repo -c core.quotepath=off ls-files --cached --others --exclude-standard -- '*.csproj') {
        $full = Join-Path $Repo $path
        if (-not (Test-Path -LiteralPath $full)) { continue }
        $folder = $path.Substring(0, $path.LastIndexOf('/'))
        $outside = [regex]::Matches((Get-Content -LiteralPath $full -Raw), '\bInclude="([^"]*)"') |
            ForEach-Object { $_.Groups[1].Value -split ';' } | Where-Object { $_ -match '\.\.[\\/]|\$\(' } |
            ForEach-Object { ConvertTo-PathPattern $folder $_.Trim() }
        $projects[$path] = @{ Folder = "$folder/"; Outside = @($outside) }
    }
    $projects
}

# The projects a change reaches, as paths from the repo's root, or $null where that cannot be told.
function Get-AffectedProjects([string]$Repo, [string]$Before, [string]$Now) {
    $projects = Get-Projects $Repo
    $reached = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    $waiting = [System.Collections.Generic.Queue[string]]::new()
    foreach ($change in git -C $Repo -c core.quotepath=off diff --no-renames --name-status $Before $Now) {
        $status, $file = $change -split "`t", 2
        # A project that came or went changes what refers to what.
        if ($file -match '\.csproj$' -and $status -ne 'M') { return $null }
        # Its rules are run over every project, by the build and not by a reference.
        if ($file -match '^src/Economicon\.Analyzers/') { return $null }
        if ($file -match '^scripts/') {
            if ($file -match '^scripts/(check|affected-projects|machine-load)\.ps1$') { return $null }
            continue
        }
        # The longest folder: a project may sit inside another's.
        $owner = $projects.Keys | Where-Object { $file.StartsWith($projects[$_].Folder, [System.StringComparison]::Ordinal) } |
            Sort-Object { $projects[$_].Folder.Length } -Descending | Select-Object -First 1
        $takers = @($projects.Keys | Where-Object { $projects[$_].Outside | Where-Object { $file -match $_ } })
        if (-not $owner -and -not $takers -and $file -notmatch $NotBuilt) { return $null }
        foreach ($project in @($owner) + $takers) { if ($project -and $reached.Add($project)) { $waiting.Enqueue($project) } }
    }
    while ($waiting.Count) {
        $changed = $waiting.Dequeue()
        foreach ($project in $projects.Keys) {
            if (($projects[$project].Outside | Where-Object { $changed -match $_ }) -and $reached.Add($project)) { $waiting.Enqueue($project) }
        }
    }
    # The comma keeps an empty list a list: nothing reached is not the same as not known.
    , @($reached)
}

# Test projects that read the checkout's own files (sources, docs, workflows), which no project reference shows.
function Get-ProjectsReadingTheCheckout([string]$Repo) {
    $folders = git -C $Repo grep -lE --untracked '\.slnx|CallerFilePath|"docs", "formats"' -- 'tests/*.cs' |
        ForEach-Object { ($_ -split '/')[1] } | Sort-Object -Unique
    @($folders | ForEach-Object { "tests/$_/$_.csproj" } | Where-Object { Test-Path -LiteralPath (Join-Path $Repo $_) })
}

# A solution filter over these projects of the solution, written where git ignores it.
function New-SolutionFilter([string]$Repo, [string]$Solution, [string[]]$Projects, [string]$Name) {
    $folder = Join-Path $Repo 'artifacts' 'check'
    [void](New-Item -ItemType Directory -Force $folder)
    $path = Join-Path $folder "$Name.slnf"
    $from = [System.IO.Path]::GetRelativePath($folder, $Solution)
    @{ solution = @{ path = $from; projects = @($Projects | Sort-Object) } } | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath $path -Encoding utf8NoBOM
    $path
}

function Get-SolutionProjects([string]$Solution) {
    [xml]$read = Get-Content -LiteralPath $Solution -Raw
    @($read.SelectNodes('//Project') | ForEach-Object { $_.Path -replace '\\', '/' })
}
