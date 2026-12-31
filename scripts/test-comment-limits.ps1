# SPDX-License-Identifier: AGPL-3.0-only
#
# Tests of comment-limits.ps1, in a scratch repository (a few seconds). Run after any change to it:
#   pwsh -NoProfile -File scripts/test-comment-limits.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comment-limits.ps1')
$script:failed = 0

function Assert-Problems([string]$Name, [string[]]$Expected, $Problems) {
    $got = @($Problems | Where-Object { $_ } | ForEach-Object { ($_.Key -split ':')[0] + '@' + $_.Line })
    $same = ($got -join ' ') -eq ($Expected -join ' ')
    if (-not $same) { $script:failed++ }
    Write-Host ('{0} {1}{2}' -f $(if ($same) { 'ok   ' } else { 'FAIL ' }), $Name, $(if ($same) { '' } else { ": expected '$Expected', got '$got'" }))
}
function Test-Lines([string]$Text, [switch]$PublicApi) {
    $lines = $Text -split "`r?`n"
    Get-CommentProblems $lines ([bool[]](, $true * $lines.Count)) -PublicApi:$PublicApi
}
function Get-Commented([int]$Count) { (1..$Count | ForEach-Object { "// a`nvar b$_ = 1;" }) -join "`n" }
function Get-Code([int]$Count) { (1..$Count | ForEach-Object { "var a$_ = $_;" }) -join "`n" }

Assert-Problems 'two lines pass' @() (Test-Lines "// a`n// b`nvar x = 1;")
Assert-Problems 'three lines fail' @('long-comment@2') (Test-Lines "var y = 1;`n// a`n// b`n// c`nvar x = 1;")
Assert-Problems 'summary tags are no lines of text' @() (Test-Lines "/// <summary>`n/// a`n/// b`n/// </summary>`nint X() => 1;")
Assert-Problems 'three doc lines on a member fail' @('long-comment@1') (Test-Lines "/// <summary>`n/// a`n/// b`n/// c`n/// </summary>`npublic int X() => 1;")
Assert-Problems 'a type may have three, attributes between' @() (Test-Lines "/// <summary>`n/// a`n/// b`n/// c`n/// </summary>`n[Serializable]`npublic sealed partial class X")
Assert-Problems 'four on a type fail' @('long-comment@1') (Test-Lines "/// a`n/// b`n/// c`n/// d`ninternal readonly record struct X")
Assert-Problems 'a method returning a class name is no type' @('long-comment@1') (Test-Lines "/// a`n/// b`n/// c`npublic Recorder class1() => null;")
Assert-Problems 'parameter and exception docs do not make a comment long' @() (Test-Lines "/// <summary>a</summary>`n/// <param name=`"x`">b`n/// c`n/// d</param>`n/// <exception cref=`"E`">`n/// e`n/// f`n/// </exception>`nint X(int x) => x;")
Assert-Problems 'text after a parameter is counted again' @('long-comment@1') (Test-Lines "/// <param name=`"x`">b</param>`n/// a`n/// b`n/// c`nint X(int x) => x;")
Assert-Problems 'one in ten passes' @() (Test-Lines ((Get-Commented 4) + "`n" + (Get-Code 32)))
Assert-Problems 'more than one in ten fails' @('many-comments@1') (Test-Lines ((Get-Commented 5) + "`n" + (Get-Code 32)))
Assert-Problems 'a small change is not judged by its share' @() (Test-Lines (Get-Commented 3))
$documented = ((1..8 | ForEach-Object { "/// <summary>a</summary>`npublic int B$_ => 1;" }) -join "`n") + "`n" + (Get-Code 40)
Assert-Problems 'docs of a public member count in a game' @('many-comments@1') (Test-Lines $documented)
Assert-Problems 'and not in the engine' @() (Test-Lines $documented -PublicApi)
Assert-Problems 'docs of a private member count in the engine' @('many-comments@1') (Test-Lines $documented.Replace('public', 'private') -PublicApi)
foreach ($told in 'see progress.md', 'Measured 2026-12-10', 'Owner decision', 'fixed here (T9)', 'the record for task T7', 'questions Q3') {
    Assert-Problems "history is refused: $told" @('history@1') (Test-Lines "// $told`nvar x = 1;")
}
foreach ($fine in 'the owner of the market', 'T1 is the first tide', 'a cell has six sides, a pole five') {
    Assert-Problems "ordinary words pass: $fine" @() (Test-Lines "// $fine`nvar x = 1;")
}

$scratch = Join-Path ([System.IO.Path]::GetTempPath()) "comment-limits-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path (Join-Path $scratch 'src')
try {
    $before = $CommentRuleSince.AddDays(-1).ToString('o'); $after = $CommentRuleSince.AddDays(1).ToString('o')
    $long = "// a`n// b`n// c`n// d`nvar x = 1;`n"
    function Invoke-ScratchGit { git -C $scratch -c user.name=t -c user.email=t@example.invalid -c commit.gpgsign=false @args | Out-Null; if ($LASTEXITCODE) { throw "git $args" } }
    function Save-Commit([string]$When) {
        $env:GIT_AUTHOR_DATE = $When; $env:GIT_COMMITTER_DATE = $When
        Invoke-ScratchGit add -A; Invoke-ScratchGit commit -q -m change
        $env:GIT_AUTHOR_DATE = $null; $env:GIT_COMMITTER_DATE = $null
    }
    function Set-Source([string]$File, [string]$Text) { [System.IO.File]::WriteAllText((Join-Path $scratch 'src' $File), $Text) }
    function Get-Found { @(Get-NewCommentProblems $scratch $base) | ForEach-Object { "$($_.File)@$($_.Line)" } }
    function Assert-Found([string]$Name, [string[]]$Expected) {
        $got = @(Get-Found); $same = ($got -join ' ') -eq ($Expected -join ' ')
        if (-not $same) { $script:failed++ }
        Write-Host ('{0} {1}{2}' -f $(if ($same) { 'ok   ' } else { 'FAIL ' }), $Name, $(if ($same) { '' } else { ": expected '$Expected', got '$got'" }))
    }

    Invoke-ScratchGit init -q -b main
    Invoke-ScratchGit config core.autocrlf false
    Set-Source 'Main.cs' $long; Save-Commit $before
    Set-Source 'Unasked.cs' $long
    $base = "$(git -C $scratch rev-parse HEAD)"
    Assert-Found 'a game that has not asked for the limits is not judged' @()
    Remove-Item -LiteralPath (Join-Path $scratch 'src/Unasked.cs')
    $null = New-Item -ItemType File -Path (Join-Path $scratch 'quality/comment-limits.txt') -Force; Save-Commit $before
    $base = "$(git -C $scratch rev-parse HEAD)"
    Invoke-ScratchGit switch -q -c goal/old
    Set-Source 'Old.cs' $long; Save-Commit $before
    Assert-Found 'work finished before the rule is left alone' @()
    Set-Source 'Old.cs' ($long + "var z = 2;`n"); Save-Commit $after
    Assert-Found 'new code beside an old comment leaves the comment alone' @()
    Set-Source 'Old.cs' ($long.Replace('// b', '// changed') + "var z = 2;`n")
    Assert-Found 'an old comment that is changed is judged' @('src/Old.cs@1')
    Save-Commit $after
    Assert-Found 'and still is once committed' @('src/Old.cs@1')
    Set-Source 'New.cs' $long
    Assert-Found 'a file git does not know yet is judged' @('src/New.cs@1', 'src/Old.cs@1')
    Remove-Item -LiteralPath (Join-Path $scratch 'src/New.cs')
    Invoke-ScratchGit switch -q --discard-changes -c goal/joins main
    Set-Source 'Other.cs' "var q = 1;`n"; Save-Commit $after
    $env:GIT_COMMITTER_DATE = $after; Invoke-ScratchGit merge -q --no-ff -m merge goal/old~2; $env:GIT_COMMITTER_DATE = $null
    Assert-Found 'old work merged in after the rule is left alone' @()
}
finally { Remove-Item -LiteralPath $scratch -Recurse -Force }

if ($script:failed) { Write-Host "$script:failed failed"; exit 1 }
Write-Host 'all passed'
