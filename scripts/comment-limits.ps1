# SPDX-License-Identifier: AGPL-3.0-only
#
# The limits on comments in new C# code, read by check.ps1. The rule itself: .claude/rules/code-quality.md.
# They hold for the engine and for a game that has quality/comment-limits.txt. Lines written before this date are not
# judged.
$CommentRuleSince = [DateTimeOffset]'2027-01-01T00:00:00-06:00'
$MaxCommentLines = 2
$MaxTypeCommentLines = 3
$MaxCommentShare = 0.10
# A shorter change is not judged by its share.
$FewestLinesForShare = 40

# Pointers to notes, tasks and dated decisions.
$history = '\b[\w-]+\.md\b|\b20\d\d-\d\d-\d\d\b|(?i:\bowner(''s)? decision\b|\bdecision record\b)|\btasks? T\d+\b|\(T\d+[),]|\bquestions? Q\d+\b'
$typeDeclaration = '^((public|internal|private|protected|file|sealed|static|abstract|readonly|partial|ref|unsafe)\s+)*(class|struct|interface|record|enum|delegate)\s'

# The lines of a comment that say something: not the tags around them, nor what a parameter, a return value or an
# exception is, which a caller reads one at a time.
function Get-CommentProse([string[]]$Lines) {
    $inDetail = $false
    for ($at = 0; $at -lt $Lines.Count; $at++) {
        $text = $Lines[$at].TrimStart()
        if ($text.StartsWith('///')) {
            $text = $text.Substring(3)
            if ($text -match '<(param|typeparam|returns|exception|value)\b') { $inDetail = $true }
            $detail = $inDetail
            if ($text -match '</(param|typeparam|returns|exception|value)>|/>\s*$') { $inDetail = $false }
            if ($detail) { continue }
            $text = $text -replace '</?(summary|remarks|para|inheritdoc|list|item|code|example)\b[^>]*>', ''
        }
        else { $text = $text.Substring(2) }
        if ($text.Trim() -and $text -notmatch 'SPDX-License-Identifier') { $at }
    }
}

# What breaks the limits in one file: @{ Line; Key; Message }. IsNew says of each line whether the rule judges it.
# With -PublicApi, the docs of public and protected members are left out of the share.
function Get-CommentProblems([string[]]$Lines, [bool[]]$IsNew, [switch]$PublicApi) {
    $newLines = 0; $newProse = 0
    for ($at = 0; $at -lt $Lines.Count; $at++) {
        $line = $Lines[$at].TrimStart()
        if (-not $line.StartsWith('//')) { if ($line -and $IsNew[$at]) { $newLines++ }; continue }
        $first = $at; $isDoc = $line.StartsWith('///')
        while ($at + 1 -lt $Lines.Count) {
            $next = $Lines[$at + 1].TrimStart()
            if (-not $next.StartsWith('//') -or $next.StartsWith('///') -ne $isDoc) { break }
            $at++
        }
        $prose = @(Get-CommentProse $Lines[$first..$at])
        $new = @($prose | Where-Object { $IsNew[$first + $_] })
        $below = $at + 1
        while ($below -lt $Lines.Count -and $Lines[$below] -match '^\s*(\[|#|$)') { $below++ }
        $declared = if ($isDoc -and $below -lt $Lines.Count) { $Lines[$below].TrimStart() } else { '' }
        $counted = if ($PublicApi -and $declared -match '^(public|protected)\s') { @() } else {
            @($first..$at | Where-Object { $IsNew[$_] -and $Lines[$_] -notmatch 'SPDX-License-Identifier' })
        }
        $newLines += $counted.Count; $newProse += $counted.Count
        foreach ($told in $first..$at | Where-Object { $IsNew[$_] -and $Lines[$_] -cmatch $history }) {
            @{ Line = $told + 1; Key = "history:$($Lines[$told].Trim())"
               Message = 'a comment that points to notes, a task or a decision: leave it out, the commit message or a design document holds it' }
        }
        if ($new.Count -eq 0) { continue }
        $onType = $declared -match $typeDeclaration
        $limit = if ($onType) { $MaxTypeCommentLines } else { $MaxCommentLines }
        if ($prose.Count -gt $limit) {
            @{ Line = $first + 1; Key = "long-comment:$($Lines[$first + $prose[0]].Trim())"
               Message = "a comment of $($prose.Count) lines (limit $limit): make the code say it, and move any explanation to a design document or the commit message" }
        }
    }
    if ($newLines -ge $FewestLinesForShare -and $newProse / $newLines -gt $MaxCommentShare) {
        @{ Line = 1; Key = 'many-comments'
           Message = "$newProse of $newLines new lines are comments (limit one in ten): keep only those the code cannot do without" }
    }
}

# Whether each line of a file was written since the rule. A line not committed yet always was.
function Get-LinesSinceTheRule([string]$Repo, [string]$File) {
    $since = $CommentRuleSince.ToUnixTimeSeconds()
    $uncommitted = $false
    foreach ($line in git -C $Repo blame --line-porcelain -- $File) {
        if ($line -match '^[0-9a-f]{40,64} \d+ \d+') { $uncommitted = $line -match '^0+ ' }
        elseif ($line.StartsWith('author-time ')) { $uncommitted -or [long]$line.Substring(12) -ge $since }
    }
}

# The source files changed since the base that hold lines the rule judges, each with what breaks the limits.
function Get-NewCommentProblems([string]$Repo, [string]$Base) {
    $isEngine = Test-Path -LiteralPath (Join-Path $Repo 'Mercator.slnx')
    if (-not $isEngine -and -not (Test-Path -LiteralPath (Join-Path $Repo 'quality/comment-limits.txt'))) { return }
    $source = @('--', 'src/*.cs', 'tests/*.cs')
    $untracked = @(git -C $Repo ls-files --others --exclude-standard @source)
    $edited = @(git -C $Repo diff --name-only --diff-filter=d HEAD @source)
    $committed = @(git -C $Repo log --since=$($CommentRuleSince.ToString('o')) --name-only --format= --diff-filter=d "$Base..HEAD" @source)
    $differs = @(git -C $Repo diff --name-only --diff-filter=d $Base @source)
    foreach ($file in @($untracked + $edited + $committed) | Where-Object { $_ } | Sort-Object -Unique) {
        $isUntracked = $file -in $untracked
        if (-not $isUntracked -and $file -notin $differs) { continue }
        $path = Join-Path $Repo $file
        $lines = @(Get-Content -LiteralPath $path)
        if ($lines.Count -eq 0) { continue }
        $isNew = if ($isUntracked) { ,$true * $lines.Count } else { @(Get-LinesSinceTheRule $Repo $file) }
        foreach ($problem in Get-CommentProblems $lines $isNew -PublicApi:($isEngine -and $file -like 'src/*')) { @{ File = $file } + $problem }
    }
}
