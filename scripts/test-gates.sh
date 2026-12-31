#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-only
#
# Scenario tests for the guard scan in scripts/check.ps1 and the guard hook .claude/hooks/guard.py.
# Run after any change to check.ps1, guard.py or protected-paths.txt (a few minutes):
#   bash scripts/test-gates.sh <this checkout> <a new, empty scratch folder outside the repo and the temp folder>
# On Windows give the scratch folder as C:/..., so the paths the hook reads are Windows paths.
# The change under test must be committed; the scratch clone treats it as main. Delete the scratch folder after.
#
# Three kinds of result: a hard block (the hook asks or denies; check.ps1 is RED), a note (check.ps1 lists it
# under "Notes for review" and stays GREEN) and allowed (nothing at all).
set -u
SRC="$1"; T="$2"
git clone -q "$SRC" "$T" || exit 1
cd "$T" || exit 1
git update-ref refs/remotes/origin/main HEAD
# Goal branches inherited from the source checkout would also contain these commits and blur the scenarios.
git for-each-ref --format='%(refname)' refs/remotes/origin/goal | while read -r ref; do git update-ref -d "$ref"; done
git switch -q -c goal/demo
mkdir -p work/demo work/other
# The grant section is from the old grant mechanism; goal.md files that still have it must keep working.
cat > work/demo/goal.md <<'EOF'
# Demo

- **Status:** approved
- **Size:** tweak

## Why
Test.

## Owner files this goal may change
- `quality/Packages.props`: add a package
- `.claude/hooks/guard.py`: hooks are never the goal's to change

## Scope
- `quality/BannedSymbols.txt`: whatever
EOF
git add -A && git commit -q -m "docs: goal demo"

pass=0; fail=0
gate() { # gate <expect GREEN|RED> <label> [needle] [needle]...  (a needle starting with ! must be absent)
  local expect="$1" label="$2"; shift 2
  local out; out=$(pwsh -NoProfile -File scripts/check.ps1 ${GATE_ARGS:-} 2>&1 | sed 's/\x1b\[[0-9;]*m//g')
  local got; got=$(echo "$out" | grep -o -E "^(GREEN|RED)" | tail -1)
  local ok=1 why=""
  [ "$got" = "$expect" ] || { ok=0; why="got $got"; }
  for needle in "$@"; do
    if [ "${needle:0:1}" = "!" ]; then
      echo "$out" | grep -q -F -- "${needle:1}" && { ok=0; why="$why; has '${needle:1}'"; }
    else
      echo "$out" | grep -q -F -- "$needle" || { ok=0; why="$why; lacks '$needle'"; }
    fi
  done
  if [ $ok = 1 ]; then pass=$((pass+1)); echo "ok    $label"; else fail=$((fail+1)); echo "FAIL  $label (expected $expect: $why)"; echo "$out" | grep -v "^\[ok" | head -8 | cut -c1-160; fi
}
verdict() { # the hook's verdict for one event on stdin: ALLOW, ASK, DENY or CRASH
  local out; out=$(CLAUDE_PROJECT_DIR="$T" python3 -B "$T/.claude/hooks/guard.py" 2>&1)
  if echo "$out" | grep -q "guard.py failed"; then echo CRASH
  elif echo "$out" | grep -q '"deny"'; then echo DENY
  elif echo "$out" | grep -q '"ask"'; then echo ASK
  elif [ -n "$out" ]; then echo "OTHER: $out"
  else echo ALLOW; fi
}
record() { # record <expected> <got> <label>
  if [ "$2" = "$1" ]; then pass=$((pass+1)); echo "ok    hook $1 $3"; else fail=$((fail+1)); echo "FAIL  hook $3 (expected $1, got $2)"; fi
}
hook() { # hook <expect ALLOW|ASK> <path>
  record "$1" "$(printf '{"tool_name":"Edit","cwd":"%s","tool_input":{"file_path":"%s"}}' "$T" "$2" | verdict)" "$2"
}
cmd() { # cmd <expect ALLOW|ASK|DENY> <shell command, no double quotes>
  record "$1" "$(printf '{"tool_name":"Bash","cwd":"%s","tool_input":{"command":"%s"}}' "$T" "$2" | verdict)" "$2"
}
reset() { git checkout -q -- . ; git clean -q -fd -- tests quality .github src >/dev/null 2>&1; }

echo "== hook: the formerly grantable files are allowed"
hook ALLOW quality/Packages.props
hook ALLOW quality/Mercator.props
hook ALLOW quality/BannedSymbols.txt
hook ALLOW .editorconfig
hook ALLOW Directory.Build.props
hook ALLOW global.json
hook ALLOW .github/workflows/ci.yml
hook ALLOW tests/Mercator.Core.Tests/Api.verified.txt
hook ALLOW Root.verified.txt
hook ALLOW tests/x.verified.json
hook ALLOW src/Mercator.Core/PublicAPI.Unshipped.txt
hook ALLOW src/Mercator.Core/EngineInfo.cs
echo "== hook: the process files stay with the owner"
hook ASK   .claude/hooks/guard.py
hook ASK   .claude/settings.local.json
hook ASK   CLAUDE.md
hook ASK   docs/agents/workflow.md
hook ASK   scripts/check.ps1
hook ASK   LICENSE
hook ASK   CLA.md
hook ASK   quality/protected-paths.txt
hook ASK   quality/approved-exceptions.txt
hook ASK   work/demo/goal.md
hook ASK   src/Mercator.Core/Mercator.Core.csproj.user
hook ASK   /outside-the-repo.txt
printf '(^|/)onecolumn/\n' >> quality/protected-paths.txt
hook ALLOW src/Mercator.Core/EngineInfo.cs
hook ASK   onecolumn/file.txt
git checkout -q -- quality/protected-paths.txt
echo "== hook: dangerous commands"
cmd DENY  'git push --force origin goal/demo'
cmd DENY  'git push origin main'
cmd DENY  'git push origin --delete goal/demo'
cmd DENY  'git reset --hard HEAD~1'
cmd DENY  'git clean -fd'
cmd DENY  'git branch -D goal/demo'
cmd DENY  'git reflog expire --all'
cmd DENY  'gh pr merge 12'
cmd ASK   'gh api repos/x/y'
cmd ASK   'echo x > .claude/hooks/guard.py'
cmd ALLOW 'echo x > quality/Packages.props'
cmd ALLOW 'git push -u origin goal/demo'

echo "== gate: notes, not failures"
gate GREEN "goal.md only" "!Notes for review"
sed -i 's|    <PackageVersion Include="CsCheck"|    <PackageVersion Include="Example.Package" Version="1.0.0" />\n    <PackageVersion Include="CsCheck"|' quality/Packages.props
printf '\n  extra:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo hi\n' >> .github/workflows/ci.yml
echo "api" > tests/Mercator.Core.Tests/Api.verified.txt
gate GREEN "a package, a CI job and a golden file are notes" "Notes for review (not failures)" \
  "quality/Packages.props:14 : changes package versions: +<PackageVersion Include=\"Example.Package\"" \
  "quality/Packages.props : changed (quality settings)" ".github/workflows/ci.yml : changed (CI)" \
  "tests/Mercator.Core.Tests/Api.verified.txt : changed (golden files)" "!owner-controlled"
reset
sed -i 's|  <ItemGroup>|  <PropertyGroup>\n    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>\n    <NoWarn>$(NoWarn);CA1062</NoWarn>\n  </PropertyGroup>\n  <ItemGroup>|' quality/Packages.props
gate GREEN "a quality file that switches analysis off is a note" "changes analysis settings: +<TreatWarningsAsErrors>false"
reset
sed -i 's|Include="CsCheck" Version="5.0.2"|Include="CsCheck" Version="5.0.1"|' quality/Packages.props
gate GREEN "a changed package version is a note" "changes package versions: -<PackageVersion Include=\"CsCheck\" Version=\"5.0.2\" />"
reset
printf '\ndotnet_diagnostic.CA1062.severity = none\n' >> quality/Mercator.globalconfig
gate GREEN "a lowered analyzer rule is a note" "lowers an analyzer rule"
reset
echo "" >> global.json
gate GREEN "the SDK pin is a note" "global.json : changed (SDK pin)"
reset
echo "" >> src/Mercator.Core/PublicAPI.Unshipped.txt
gate GREEN "a declared public API file is a note" "src/Mercator.Core/PublicAPI.Unshipped.txt : changed (the declared public API)"
reset
sed -i '/global-json-file: global.json/d' .github/workflows/ci.yml
git diff --quiet -- .github/workflows/ci.yml && echo 'FAIL  setup: the CI workflow line to remove was not found'
gate GREEN "a CI workflow losing a line is a note" "removes a line from a CI workflow"
reset
printf '        continue-on-error: true\n' >> .github/workflows/ci.yml
# CiWorkflowTests also fails on this one, so the check is red and still lists the note.
gate RED "a CI step allowed to fail is a note, and fails the workflow test" "lets a CI step fail" "Workflows_LetNoStepOrJobFailWithoutFailingTheRun"
reset
sed -i 's|  <PropertyGroup>|  <!--\n++ b/quality/not-a-real-file\n-->\n  <PropertyGroup>\n    <NoWarn>$(NoWarn);CA1062</NoWarn>|' src/Mercator.Persistence/Mercator.Persistence.csproj
gate GREEN "a forged diff header does not hide a csproj note" "src/Mercator.Persistence/Mercator.Persistence.csproj:" "changes analysis settings: +<NoWarn>"
reset
sed -i '0,/<PropertyGroup>/s||<PropertyGroup>\n    <IsAotCompatible>false</IsAotCompatible>|' src/Mercator.Core/Mercator.Core.csproj
gate GREEN "a project switching AOT analysis off is a note" "changes analysis settings: +<IsAotCompatible>false"
reset
sed -i '0,/<PropertyGroup>/s||<PropertyGroup>\n    <SuppressTrimAnalysisWarnings>true</SuppressTrimAnalysisWarnings>|' src/Mercator.Core/Mercator.Core.csproj
gate GREEN "a project silencing the trim analysis is a note" "changes analysis settings: +<SuppressTrimAnalysisWarnings>"
reset
printf '// SPDX-License-Identifier: AGPL-3.0-only\nnamespace Mercator.Core;\n\n// context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);\n' > src/Mercator.Core/Analyzer.cs
gate GREEN "an analyzer's generated-code setting is a note" "src/Mercator.Core/Analyzer.cs:4 : switches off analysis or nullability"
reset
printf '// SPDX-License-Identifier: AGPL-3.0-only\n# pragma warning disable CA1822\nnamespace Mercator.Core;\n' > src/Mercator.Core/Quiet.cs
gate GREEN "a pragma with a space after the hash is a note" "src/Mercator.Core/Quiet.cs:2 : suppresses a warning"
reset
printf '// SPDX-License-Identifier: AGPL-3.0-only\nnamespace Mercator.Core;\n' > src/Mercator.Core/Stamp.g.cs
gate GREEN "a generated-code file name is a note" "src/Mercator.Core/Stamp.g.cs : generated-code files skip the analyzers"
reset
sed -i 's/ErrorInUlps_ForTheValueNearestTheReference_IsZero/ErrorInUlps_ForTheNearestValue_IsZero/' tests/Mercator.Core.Tests/AccuracyReferenceErrorTests.cs
gate GREEN "a renamed test is a note" "tests : test removed or renamed: ErrorInUlps_ForTheValueNearestTheReference_IsZero"
reset

echo "== gate: the fast-test time limit, judged directly and not when nested or when the PC is busy"
# One test over the limit, one over it only the first time it runs, and one that passes only when the gate marks
# the tests it runs as nested.
cat > tests/Mercator.Core.Tests/TimeLimitProbeTests.cs <<'EOF'
// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Mercator.Core.Tests;

/// <summary>Scenario probe for the gate's fast-test time limit.</summary>
public class TimeLimitProbeTests
{
    [Test]
    public async Task Probe_OverTheTimeLimit_StillPasses()
    {
        var timer = Stopwatch.StartNew();
        await Task.Delay(TimeSpan.FromSeconds(3.5));

        Assert.That(timer.Elapsed, Is.GreaterThan(TimeSpan.FromSeconds(3)));
    }

    [TestCase("a, b")]
    public async Task Probe_OverTheTimeLimitTheFirstTimeOnly_StillPasses(string named)
    {
        var ranBefore = Path.Combine(AppContext.BaseDirectory, "time-limit-probe-ran");
        if (!File.Exists(ranBefore))
        {
            await File.WriteAllTextAsync(ranBefore, named);
            await Task.Delay(TimeSpan.FromSeconds(3.5));
        }

        Assert.That(File.Exists(ranBefore), Is.True);
    }

    [Test]
    public void Probe_RunByTheGate_IsToldAGateItStartsIsNested() =>
        Assert.That(Environment.GetEnvironmentVariable("ECON_GATE_NESTED"), Is.EqualTo("1"));
}
EOF
# The copy counts no load as busy, so this case holds whatever else the PC is doing.
sed -i 's/^\$BusyPcShare = .*/$BusyPcShare = 1.0/' scripts/check.ps1
gate RED "a direct fast check on a quiet PC fails a fast test over 3 s, and marks its tests as nested" \
  "Probe_OverTheTimeLimit_StillPasses: took" "s by itself; fast tests must take <= 3s" \
  'Probe_OverTheTimeLimitTheFirstTimeOnly_StillPasses("a, b"): 3.' "s beside the other tests, 0." \
  '!Probe_OverTheTimeLimitTheFirstTimeOnly_StillPasses("a, b"): took' \
  "time limit is judged: other programs used" "!Probe_RunByTheGate_IsToldAGateItStartsIsNested" "!not judged"
git checkout -q -- scripts/check.ps1
ECON_GATE_NESTED=1 gate GREEN "a nested fast check does not judge the time limit" \
  "time limit is not judged: this gate runs nested inside another gate" "!fast tests must take"
# Load from outside the gate: a third of the processors, below normal priority, for as long as the gate runs.
if [ "${OS:-}" = Windows_NT ]; then
  busy=()
  for _ in $(seq $(( $(nproc) / 3 + 1 ))); do
    pwsh -NoProfile -Command '(Get-Process -Id $PID).PriorityClass = "BelowNormal"; $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.Elapsed.TotalMinutes -lt 10) { }' & busy+=($!)
  done
  gate GREEN "a fast check on a busy PC does not judge the time limit" \
    "time limit is not judged: other programs used" "!fast tests must take"
  kill "${busy[@]}" 2>/dev/null; wait "${busy[@]}" 2>/dev/null
fi
reset

echo "== gate: the full check runs the timed tests last, one at a time"
order="$T/../timed-order.txt"; rm -f "$order"
timed_probe() { # timed_probe <test project> <class> <category> <seconds>: a test that writes down when it ran
  cat > "tests/$1/$2.cs" <<EOF
// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace $1;

/// <summary>Scenario probe for when the gate runs a test.</summary>
[Category("Slow")]
[Category("$3")]
public class $2
{
    [Test]
    public async Task Probe_WhenTheGateRunsIt_WritesDownWhen()
    {
        var began = Stopwatch.GetTimestamp();
        await Task.Delay(TimeSpan.FromSeconds($4));
        using var turn = new Mutex(false, "Mercator.TimedOrderProbe");
        turn.WaitOne();
        File.AppendAllText(@"$order", FormattableString.Invariant(\$"{began} {Stopwatch.GetTimestamp()} $3\n"));
        turn.ReleaseMutex();
    }
}
EOF
}
timed_probe Mercator.DevTools.Tests TimedProbeOneTests Timed 1
timed_probe Mercator.DevTools.Tests TimedProbeTwoTests Timed 1
timed_probe Mercator.FloatMath.Tests TimedProbeThreeTests Timed 1
timed_probe Mercator.FloatMath.Tests UntimedProbeTests Crowd 8
cat > timed-probe.slnf <<EOF
{ "solution": { "path": "$(ls *.slnx)", "projects": [
  "tests/Mercator.DevTools.Tests/Mercator.DevTools.Tests.csproj", "tests/Mercator.FloatMath.Tests/Mercator.FloatMath.Tests.csproj" ] } }
EOF
GATE_ARGS="-Full -Solution $T/timed-probe.slnf" gate GREEN "a full check with timed tests"
# Four lines, the untimed one ended before any timed one began, and no two timed ones at the same time.
if sort -n "$order" | awk '$1 < end { bad = 1 } { end = $2; n++; if (n == 1 && $3 != "Crowd") bad = 1 } END { exit bad || n != 4 }'; then
  pass=$((pass+1)); echo "ok    the timed tests ran once each, after the rest and one at a time"
else fail=$((fail+1)); echo "FAIL  the timed tests' order:"; sort -n "$order"; fi
rm -f timed-probe.slnf; reset

echo "== gate: the fast check covers what changed"
green_tree="$(git rev-parse --git-path econ-green-tree)"; rm -f "$green_tree"
sed -i 's/^namespace /\/\/ touched\nnamespace /' src/Mercator.DevTools/Inspector.cs
gate GREEN "a change in one project" "Checking what changed since this branch left main" "[ok  ] build" "!Checking every project"
gate GREEN "the same tree again: nothing to build or test" "since the last green check here: 0 of" "guard scan" "![ok  ] build"
cat > tests/Mercator.DevTools.Tests/RedProbeTests.cs <<'EOF'
// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.DevTools.Tests;

public class RedProbeTests
{
    [Test]
    public void Probe_ThatFails_TurnsTheCheckRed() => Assert.Fail("a red test");
}
EOF
gate RED "a red test in a project that changed" "Probe_ThatFails_TurnsTheCheckRed: a red test"
gate RED "a red check is not remembered as green" "Probe_ThatFails_TurnsTheCheckRed: a red test" "is kept until the tests are green again"
kept() { # kept <yes|no> <label>: whether the last red tests' records are in this checkout
  local got=no; ls artifacts/failed-check/*.trx >/dev/null 2>&1 && [ -s artifacts/failed-check/output.txt ] && got=yes
  [ -e artifacts/failed-check ] && [ $got = no ] && got=partly
  if [ "$got" = "$1" ]; then pass=$((pass+1)); echo "ok    $2"; else fail=$((fail+1)); echo "FAIL  $2 (expected $1, got $got)"; fi
}
kept yes "red tests leave their results behind"
rm tests/Mercator.DevTools.Tests/RedProbeTests.cs
echo "a note" >> work/demo/progress.md
gate GREEN "a goal's own notes" "since the last green check here: 1 of"
kept no "green tests clear them"
rm -f work/demo/progress.md
echo "" >> quality/Mercator.globalconfig
gate GREEN "a build setting reaches every project" "Checking every project"
reset; rm -f "$green_tree"

echo "== gate: hard blocks"
echo "# x" >> .claude/hooks/guard.py
gate RED "a hook is never the goal's to change, whatever its goal.md says" ".claude/hooks/guard.py : owner-controlled"
reset
printf '// a\n// b\n// c\nnamespace Mercator.Core;\n' > src/Mercator.Core/Commented.cs
gate RED "a comment longer than the limit" "src/Mercator.Core/Commented.cs : line 1: a comment of 3 lines"
reset
echo "x" >> docs/agents/workflow.md
gate RED "agent guidance" "docs/agents/workflow.md : owner-controlled"
reset
echo "# x" >> quality/protected-paths.txt
gate RED "the guard's own list" "quality/protected-paths.txt : owner-controlled"
reset
echo '{}' > .claude/settings.local.json
gate RED "local Claude settings in a goal worktree" ".claude/settings.local.json : local Claude settings can disable the hooks"
rm -f .claude/settings.local.json
printf '<Project><PropertyGroup><IsAotCompatible>false</IsAotCompatible></PropertyGroup></Project>\n' > src/Mercator.Core/Mercator.Core.csproj.user
gate RED "a git-ignored .user project file" "src/Mercator.Core/Mercator.Core.csproj.user : a .user project file"
rm -f src/Mercator.Core/Mercator.Core.csproj.user
sed -i 's/approved/draft/' work/demo/goal.md
gate RED "goal.md edited after its first commit" "work/demo/goal.md : owner-controlled"
reset
cp work/demo/goal.md "$T/../goal-demo.md"
git rm -q work/demo/goal.md && git commit -q -m "chore: tidy"
mkdir -p work/demo
sed 's|^Test.$|Test, rewritten by the goal.|' "$T/../goal-demo.md" > work/demo/goal.md
git add -A && git commit -q -m "docs: goal demo again"
gate RED "goal.md deleted and written again" "work/demo/goal.md : owner-controlled"
reset
git reset -q --hard HEAD~2
demo=$(git rev-parse HEAD)
rewritten() { sed 's|^Test.$|Test, rewritten on the side.|' "$T/../goal-demo.md"; }
git switch -q --detach refs/remotes/origin/main
mkdir -p work/demo && rewritten > work/demo/goal.md
git add -A && git commit -q -m "docs: goal demo, on the side" && git branch -q side HEAD
git switch -q goal/demo && git merge -q -X theirs -m "merge side" side
gate RED "goal.md replaced by merging in another copy" "work/demo/goal.md : owner-controlled"
reset
git reset -q --hard "$demo" && git branch -q -D side
mainline=$(git rev-parse refs/remotes/origin/main)
git switch -q --detach refs/remotes/origin/main
mkdir -p work/demo && sed 's|^Test.$|Test, amended by the owner.|' "$T/../goal-demo.md" > work/demo/goal.md
git add -A && git commit -q -m "docs: the owner amends goal demo on main" && git update-ref refs/remotes/origin/main HEAD
git switch -q goal/demo && git merge -q -X ours -m "merge main, keeping the old statement" refs/remotes/origin/main
gate RED "the owner's amended goal.md is discarded in a merge" "work/demo/goal.md : owner-controlled"
git reset -q --hard "$demo"
git merge -q -X theirs -m "merge main, taking the owner's statement" refs/remotes/origin/main
gate GREEN "the owner's amended goal.md, merged from main" "!work/demo/goal.md"
git reset -q --hard "$demo" && git update-ref refs/remotes/origin/main "$mainline"
echo "# x" >> .claude/hooks/guard.py && git commit -q -am "test: an owner file changed" && git branch -q origin/main HEAD 2>/dev/null
gate RED "a local branch named origin/main does not move the scan base" ".claude/hooks/guard.py : owner-controlled"
git branch -q -D origin/main && git reset -q --hard "$demo"
git switch -q --detach refs/remotes/origin/main
echo "note" >> README.md && git commit -q -am "docs: unrelated work on main" && git update-ref refs/remotes/origin/main HEAD
git switch -q goal/demo && git merge -q -m "merge main" refs/remotes/origin/main
gate GREEN "an ordinary merge of main leaves the goal's own goal.md alone"
git merge -q -m "merge main again" refs/remotes/origin/main
gate GREEN "and so does a second merge"
git reset -q --hard "$demo" && git update-ref refs/remotes/origin/main "$mainline"

echo "== gate: an owner-approved exception gives no note"
git switch -q --detach refs/remotes/origin/main
echo 'src/Mercator.Core/Quiet.cs|+# pragma warning disable CA1822' >> quality/approved-exceptions.txt
git commit -q -am "chore: the owner approves an exception" && git update-ref refs/remotes/origin/main HEAD
git switch -q goal/demo && git merge -q -m "merge main" refs/remotes/origin/main
printf '// SPDX-License-Identifier: AGPL-3.0-only\n# pragma warning disable CA1822\nnamespace Mercator.Core;\n' > src/Mercator.Core/Quiet.cs
gate GREEN "an approved line" "!Notes for review"
reset
git reset -q --hard "$demo" && git update-ref refs/remotes/origin/main "$mainline"

echo "== which goal a checkout belongs to (its own goal.md is not a change)"
echo "progress" > work/demo/progress.md
git add -A && git commit -q -m "test: goal work"
git checkout -q --detach
printf '{"pull_request":{"head":{"repo":{"full_name":"owner/repo"}}}}' > "$T/../event-same.json"
printf '{"pull_request":{"head":{"repo":{"full_name":"stranger/repo"}}}}' > "$T/../event-fork.json"
gate GREEN "a review worktree detached at a goal's commit is that goal's work"
GITHUB_ACTIONS=true gate RED "a detached checkout on a CI runner infers no goal" "work/demo/goal.md : owner-controlled"
tip=$(git rev-parse HEAD)
git update-ref refs/remotes/origin/goal/demo "$tip"
gate GREEN "a goal that is local and on origin counts once"
git branch -q -m goal/demo keep/demo
gate GREEN "a goal known only from origin"
git branch -q -m keep/demo goal/demo
git update-ref -d refs/remotes/origin/goal/demo
git checkout -q --detach HEAD~1
gate GREEN "a commit behind the goal's tip is still that goal's work"
git checkout -q --detach origin/main
mkdir -p work/demo && cp "$T/../goal-demo.md" work/demo/goal.md
gate RED "a detached checkout of a main commit infers no goal" "work/demo/goal.md : owner-controlled"
rm -f work/demo/goal.md
git checkout -q --detach "$tip"
git branch -q "$(printf 'goal/demo\xe2\x80\x8b')" HEAD
gate RED "a look-alike branch name is a second goal" "work/demo/goal.md : owner-controlled"
git branch -q -D "$(printf 'goal/demo\xe2\x80\x8b')"
git branch -q goal/twin HEAD
gate RED "a commit two goal branches contain belongs to neither" "work/demo/goal.md : owner-controlled"
git branch -q -D goal/twin
git commit -q --allow-empty -m "test: made while detached"
gate RED "a commit made while detached is on no goal branch" "work/demo/goal.md : owner-controlled"
git checkout -q --detach goal/demo
GITHUB_HEAD_REF=goal/demo GITHUB_REPOSITORY=owner/repo GITHUB_EVENT_PATH="$T/../event-same.json" gate GREEN "pull request from this repo is its goal's work"
GITHUB_HEAD_REF=goal/demo GITHUB_REPOSITORY=owner/repo GITHUB_EVENT_PATH="$T/../event-fork.json" gate RED "pull request from a fork is no goal's work" "work/demo/goal.md : owner-controlled"
GITHUB_HEAD_REF=main GITHUB_REPOSITORY=owner/repo GITHUB_EVENT_PATH="$T/../event-same.json" gate RED "a pull request branch named main is not treated as main" "work/demo/goal.md : owner-controlled"
git switch -q goal/demo

echo "== $pass passed, $fail failed"
[ $fail = 0 ]
