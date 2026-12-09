# SPDX-License-Identifier: AGPL-3.0-only
#
# Which commit the nightly benchmark judges the head commit against: the newest commit of -Branch whose own
# commit date is at least -HoursOld hours before now, read out of history.
#
# Read out of history and never out of a ref's log. `main@{24 hours ago}` "specifies the value of the ref at
# a prior point in time" and "the ref must have an existing log ($GIT_DIR/logs/<ref>)" (git's gitrevisions),
# and a CI checkout's log holds one entry, the clone itself: measured in a fresh clone of this repository,
# `git rev-parse main@{24.hours.ago}` answered the clone's own head commit with a warning, and
# `origin/main@{24.hours.ago}` was a fatal error (work/m1-ci-hash-compare/progress.md, T8). Either way the
# nightly benchmark would judge the main line against itself and never go red.
#
#   pwsh -NoProfile -File .github/comparison-commit.ps1 -Repository . -Branch origin/main -HoursOld 24 `
#       -Head <sha> [-SkipWhenItIsTheHead]
#
# Writes `against=<sha>` and `skip=true|false` to -Outputs, which is $GITHUB_OUTPUT in the job.
#
# Exit code 0 = a commit was resolved, 1 = the branch has no commit that old, so there is nothing to compare
# against: the checkout fetched too little history, or the branch itself is younger than that.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$Branch,
    [Parameter(Mandatory)][int]$HoursOld,
    [Parameter(Mandatory)][string]$Head,
    # A scheduled run of a main line that has gained nothing in -HoursOld hours would measure one commit
    # twice, which says nothing about a slowdown. A run started by hand, or on a branch the job is being
    # tried on, was asked for and goes on.
    [switch]$SkipWhenItIsTheHead,
    [string]$Outputs = $env:GITHUB_OUTPUT
)

$ErrorActionPreference = 'Stop'

# git writes warnings on its error stream, and a warning is not a failure of the command: its exit code is
# what says whether it worked.
$PSNativeCommandUseErrorActionPreference = $false

function Invoke-Git {
    param([string[]]$Arguments)

    $standardOutput = & git -C $Repository @Arguments
    return @{
        ExitCode = $LASTEXITCODE
        Text     = ($standardOutput -join "`n").Trim()
    }
}

# git's output is external data like any other: a sha becomes a command line the benchmark is run with.
function Test-Sha {
    param([string]$Text)

    return $Text -cmatch '^[0-9a-f]{40}$'
}

$cutoff = [DateTimeOffset]::UtcNow.AddHours(-$HoursOld).ToString('yyyy-MM-ddTHH:mm:ssZ')

# --before=<date>: "Show commits older than <date>" (git-rev-list), which is each commit's own date in the
# history this checkout fetched. --max-count=1 then leaves the newest of them, because rev-list walks from
# the branch's tip backwards.
$resolved = Invoke-Git @('rev-list', '--max-count=1', "--before=$cutoff", $Branch)
if ($resolved.ExitCode -ne 0 -or -not (Test-Sha $resolved.Text)) {
    "No commit of '$Branch' is at least $HoursOld hours old (nothing dated before $cutoff), so the nightly"
    "benchmark has nothing to judge this build against. Either the checkout fetched too little history"
    "(fetch-depth) or '$Branch' is younger than that. git exited $($resolved.ExitCode) and said:"
    "  $($resolved.Text)"
    exit 1
}

$against = $resolved.Text

# The head is resolved too, so what the two are compared as is a sha and not a name one of them is reached
# by: ^{commit} makes git refuse anything that is not one.
$resolvedHead = Invoke-Git @('rev-parse', '--verify', '--end-of-options', "$Head^{commit}")
if ($resolvedHead.ExitCode -ne 0 -or -not (Test-Sha $resolvedHead.Text)) {
    "'$Head' is not a commit that the repository at '$Repository' knows, so there is nothing to judge."
    "git exited $($resolvedHead.ExitCode) and said:"
    "  $($resolvedHead.Text)"
    exit 1
}

$headSha = $resolvedHead.Text
$itIsTheHead = $against -ceq $headSha
$skip = $itIsTheHead -and $SkipWhenItIsTheHead

"The newest commit of '$Branch' dated before $cutoff ($HoursOld hours before now):"
"  against : $against  $((Invoke-Git @('show', '--no-patch', '--format=%cI  %s', $against)).Text)"
"  head    : $headSha  $((Invoke-Git @('show', '--no-patch', '--format=%cI  %s', $headSha)).Text)"

if ($skip) {
    "Nothing new: '$Branch' has gained nothing in $HoursOld hours, so the commit to judge against is this"
    "run's own head commit. Skipping the benchmark - measuring one commit twice says nothing about a"
    "slowdown."
}
elseif ($itIsTheHead) {
    "This run's own head commit is the commit it judges against, so the benchmark measures one commit twice."
    "That is what a run started by hand, or on a branch the job is being tried on, asks for: the pairs' own"
    "ratio is then what the runner's noise looks like."
}

if ($Outputs) {
    @("against=$against", "skip=$($skip.ToString().ToLowerInvariant())") |
        Add-Content -LiteralPath $Outputs -Encoding utf8
}

exit 0
