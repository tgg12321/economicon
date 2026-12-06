#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-only
#
# Scenario tests for the goal-grant mechanism in scripts/check.ps1 and .claude/hooks/guard.py.
# Run after any change to check.ps1, guard.py or protected-paths.txt (about two minutes):
#   bash scripts/test-gates.sh <this checkout> <a new, empty scratch folder path outside the repo>
# The change under test must be committed; the scratch clone treats it as main. Delete the scratch folder after.
set -u
SRC="$1"; T="$2"
git clone -q "$SRC" "$T" || exit 1
cd "$T" || exit 1
git update-ref refs/remotes/origin/main HEAD
# Goal branches inherited from the source checkout would also contain these commits and blur the scenarios.
git for-each-ref --format='%(refname)' refs/remotes/origin/goal | while read -r ref; do git update-ref -d "$ref"; done
git switch -q -c goal/demo
mkdir -p work/demo work/other
cat > work/demo/goal.md <<'EOF'
# Demo

- **Status:** approved
- **Size:** tweak

## Why
Test.

## Owner files this goal may change
- `quality/Packages.props`: add a package
- `quality/Economicon.globalconfig`: test only
- `.github/workflows/ci.yml`: add a job
- `**/*.verified.txt`: record API
- `.claude/hooks/guard.py`: must be ignored, hooks are never grantable
  - `quality/Economicon.props`: nested bullet, not a grant

### Never
- `global.json`: under a subsection, not a grant

## Scope
- `quality/BannedSymbols.txt`: wrong section, not a grant
EOF
git add -A && git commit -q -m "docs: goal demo"

pass=0; fail=0
gate() { # gate <expect GREEN|RED> <label> [needle]
  local out; out=$(pwsh -NoProfile -File scripts/check.ps1 2>&1 | sed 's/\x1b\[[0-9;]*m//g')
  local got; got=$(echo "$out" | grep -o -E "^(GREEN|RED)" | tail -1)
  local ok=1
  [ "$got" = "$1" ] || ok=0
  if [ -n "${3:-}" ] && ! echo "$out" | grep -q -F -- "$3"; then ok=0; fi
  if [ $ok = 1 ]; then pass=$((pass+1)); echo "ok    $2"; else fail=$((fail+1)); echo "FAIL  $2 (expected $1 '${3:-}', got $got)"; echo "$out" | grep -v "^\[ok" | head -6 | cut -c1-160; fi
}
hook() { # hook <expect ALLOW|ASK> <path>
  local out; out=$(printf '{"tool_name":"Edit","cwd":"%s","tool_input":{"file_path":"%s"}}' "$T" "$2" | CLAUDE_PROJECT_DIR="$T" python3 -B "$T/.claude/hooks/guard.py" 2>&1)
  local got=ALLOW; [ -n "$out" ] && got=ASK
  echo "$out" | grep -q "guard.py failed" && got=CRASH
  if [ "$got" = "$1" ]; then pass=$((pass+1)); echo "ok    hook $1 $2"; else fail=$((fail+1)); echo "FAIL  hook $2 (expected $1, got $got)"; fi
}
reset() { git checkout -q -- . ; git clean -q -fd -- tests quality .github src >/dev/null 2>&1; }

echo "== hook"
hook ALLOW quality/Packages.props
hook ALLOW .github/workflows/ci.yml
hook ALLOW tests/Economicon.Core.Tests/Api.verified.txt
hook ALLOW Root.verified.txt
hook ASK   quality/Economicon.props
hook ASK   global.json
hook ASK   quality/BannedSymbols.txt
hook ASK   .claude/hooks/guard.py
hook ASK   quality/protected-paths.txt
hook ASK   work/demo/goal.md
hook ASK   scripts/check.ps1
hook ALLOW src/Economicon.Core/EngineInfo.cs
hook ASK   tests/x.verified.json
hook ASK   src/Economicon.Core/PublicAPI.Unshipped.txt
hook ASK   src/Economicon.Core/Economicon.Core.csproj.user
printf '(^|/)onecolumn/\n' >> quality/protected-paths.txt
hook ALLOW src/Economicon.Core/EngineInfo.cs
hook ASK   onecolumn/file.txt
git checkout -q -- quality/protected-paths.txt

echo "== gate"
gate GREEN "goal.md only"
sed -i 's|    <PackageVersion Include="CsCheck"|    <PackageVersion Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.0" />\n    <PackageVersion Include="CsCheck"|' quality/Packages.props
printf '\n  extra:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo hi\n' >> .github/workflows/ci.yml
echo "api" > tests/Economicon.Core.Tests/Api.verified.txt
gate GREEN "granted files gain a package, a job and a golden file"
reset
sed -i 's|  <ItemGroup>|  <PropertyGroup>\n    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>\n    <NoWarn>$(NoWarn);CA1062</NoWarn>\n  </PropertyGroup>\n  <ItemGroup>|' quality/Packages.props
gate RED "granted file adds lines that switch analysis off" "changes analysis settings"
reset
sed -i 's|Include="CsCheck" Version="5.0.2"|Include="CsCheck" Version="5.0.3"|' quality/Packages.props
gate RED "granted file changes an existing version" "changes package versions"
reset
printf '\ndotnet_diagnostic.CA1062.severity = none\n' >> quality/Economicon.globalconfig
gate RED "granted globalconfig lowers a rule" "lowers an analyzer rule"
reset
echo "<!-- x -->" >> quality/Economicon.props
gate RED "ungranted quality file (nested bullet is not a grant)" "quality/Economicon.props : owner-controlled"
reset
echo "" >> global.json
gate RED "file listed under a subsection is not granted" "global.json : owner-controlled"
reset
echo "// x" >> quality/BannedSymbols.txt
gate RED "file listed in another section is not granted" "quality/BannedSymbols.txt : owner-controlled"
reset
echo "# x" >> .claude/hooks/guard.py
gate RED "hook listed in goal.md is never grantable" ".claude/hooks/guard.py : owner-controlled"
reset
echo "#nullable enable" > src/Economicon.Core/PublicAPI.Unshipped.txt
gate RED "a declared public API file needs a grant" "src/Economicon.Core/PublicAPI.Unshipped.txt : owner-controlled"
reset
sed -i '/global-json-file: global.json/d' .github/workflows/ci.yml
git diff --quiet -- .github/workflows/ci.yml && echo 'FAIL  setup: the CI workflow line to remove was not found'
gate RED "granted CI workflow loses a line" "removes a line from a CI workflow"
reset
printf '        continue-on-error: true\n' >> .github/workflows/ci.yml
gate RED "granted CI workflow lets a step fail" "lets a CI step fail"
reset
sed -i 's|  <PropertyGroup>|  <!--\n++ b/quality/not-a-real-file\n-->\n  <PropertyGroup>\n    <NoWarn>$(NoWarn);CA1062</NoWarn>|' src/Economicon.Core/Economicon.Core.csproj
gate RED "forged diff header does not hide a csproj change" "changes analysis settings"
reset
sed -i '0,/<PropertyGroup>/s||<PropertyGroup>\n    <IsAotCompatible>false</IsAotCompatible>|' src/Economicon.Core/Economicon.Core.csproj
gate RED "a project switches AOT analysis off" "changes analysis settings: +<IsAotCompatible>false"
reset
sed -i '0,/<PropertyGroup>/s||<PropertyGroup>\n    <SuppressTrimAnalysisWarnings>true</SuppressTrimAnalysisWarnings>|' src/Economicon.Core/Economicon.Core.csproj
gate RED "a project silences the trim analysis" "changes analysis settings: +<SuppressTrimAnalysisWarnings>"
reset
printf '<Project><PropertyGroup><IsAotCompatible>false</IsAotCompatible></PropertyGroup></Project>\n' > src/Economicon.Core/Economicon.Core.csproj.user
gate RED "a git-ignored .user project file" "src/Economicon.Core/Economicon.Core.csproj.user : a .user project file"
rm -f src/Economicon.Core/Economicon.Core.csproj.user
sed -i 's/approved/draft/' work/demo/goal.md
gate RED "goal.md edited after its first commit" "work/demo/goal.md : owner-controlled"
reset
cp work/demo/goal.md "$T/../goal-demo.md"
git rm -q work/demo/goal.md && git commit -q -m "chore: tidy"
mkdir -p work/demo
sed 's|^- `quality/Packages.props`: add a package|- `quality/Packages.props`: add a package\n- `global.json`: slipped in|' "$T/../goal-demo.md" > work/demo/goal.md
git add -A && git commit -q -m "docs: goal demo again"
echo "" >> global.json
gate RED "goal.md deleted and written again with a wider grant" "work/demo/goal.md : owner-controlled"
reset
git reset -q --hard HEAD~2
demo=$(git rev-parse HEAD)
wider() { sed 's|^- `quality/Packages.props`: add a package|- `quality/Packages.props`: add a package\n- `global.json`: slipped in|' "$T/../goal-demo.md"; }
git switch -q --detach refs/remotes/origin/main
mkdir -p work/demo && wider > work/demo/goal.md
git add -A && git commit -q -m "docs: goal demo, on the side" && git branch -q side HEAD
git switch -q goal/demo && git merge -q -X theirs -m "merge side" side
echo "" >> global.json
gate RED "goal.md replaced by merging in another copy" "work/demo/goal.md : owner-controlled"
reset
git reset -q --hard "$demo" && git branch -q -D side
mainline=$(git rev-parse refs/remotes/origin/main)
git switch -q --detach refs/remotes/origin/main
mkdir -p work/demo && grep -v 'workflows/ci.yml' "$T/../goal-demo.md" > work/demo/goal.md
git add -A && git commit -q -m "docs: the owner amends goal demo on main" && git update-ref refs/remotes/origin/main HEAD
git switch -q goal/demo && git merge -q -X ours -m "merge main, keeping the old statement" refs/remotes/origin/main
gate RED "the owner's amended goal.md is discarded in a merge" "work/demo/goal.md : owner-controlled"
git reset -q --hard "$demo"
git merge -q -X theirs -m "merge main, taking the owner's statement" refs/remotes/origin/main
echo "" >> .github/workflows/ci.yml
gate RED "a grant the owner's amendment removed no longer applies" ".github/workflows/ci.yml : owner-controlled"
reset
sed -i 's|    <PackageVersion Include="CsCheck"|    <PackageVersion Include="Example.Package" Version="1.0.0" />\n    <PackageVersion Include="CsCheck"|' quality/Packages.props
gate GREEN "the owner's amended goal.md, merged from main, still grants what it lists"
reset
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
printf '// SPDX-License-Identifier: AGPL-3.0-only\n# pragma warning disable CA1822\nnamespace Economicon.Core;\n' > src/Economicon.Core/Quiet.cs
gate RED "a pragma with a space after the hash" "suppresses a warning"
reset

echo "== pull request builds"
sed -i 's|    <PackageVersion Include="CsCheck"|    <PackageVersion Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.0" />\n    <PackageVersion Include="CsCheck"|' quality/Packages.props
git add -A && git commit -q -m "test: granted change"
git checkout -q --detach
printf '{"pull_request":{"head":{"repo":{"full_name":"owner/repo"}}}}' > "$T/../event-same.json"
printf '{"pull_request":{"head":{"repo":{"full_name":"stranger/repo"}}}}' > "$T/../event-fork.json"
gate GREEN "a review worktree detached at a goal's commit gets that goal's grants"
hook ALLOW quality/Packages.props
hook ASK   quality/Economicon.props
GITHUB_ACTIONS=true gate RED "a detached checkout on a CI runner infers no goal" "quality/Packages.props : owner-controlled"
GITHUB_ACTIONS=true hook ASK quality/Packages.props
GITHUB_HEAD_REF=goal/demo hook ASK quality/Packages.props
tip=$(git rev-parse HEAD)
git update-ref refs/remotes/origin/goal/demo "$tip"
gate GREEN "a goal that is local and on origin counts once"
hook ALLOW quality/Packages.props
git branch -q -m goal/demo keep/demo
gate GREEN "a goal known only from origin"
hook ALLOW quality/Packages.props
git branch -q -m keep/demo goal/demo
git update-ref -d refs/remotes/origin/goal/demo
git checkout -q --detach HEAD~1
echo "" >> .github/workflows/ci.yml
gate GREEN "a commit behind the goal's tip is still that goal's work"
hook ALLOW .github/workflows/ci.yml
reset
git checkout -q --detach origin/main
mkdir -p work/demo && cp "$T/../goal-demo.md" work/demo/goal.md
echo "" >> .github/workflows/ci.yml
gate RED "a detached checkout of a main commit infers no goal" ".github/workflows/ci.yml : owner-controlled"
hook ASK   .github/workflows/ci.yml
reset
rm -f work/demo/goal.md
git checkout -q --detach "$tip"
git branch -q "$(printf 'goal/demo\xe2\x80\x8b')" HEAD
gate RED "a look-alike branch name is a second goal" "quality/Packages.props : owner-controlled"
hook ASK   quality/Packages.props
git branch -q -D "$(printf 'goal/demo\xe2\x80\x8b')"
git branch -q goal/twin HEAD
gate RED "a commit two goal branches contain gets no grants" "quality/Packages.props : owner-controlled"
mkdir -p work/twin && cp work/demo/goal.md work/twin/goal.md
hook ASK   quality/Packages.props
rm -f work/twin/goal.md
git branch -q -D goal/twin
git commit -q --allow-empty -m "test: made while detached"
gate RED "a commit made while detached is on no goal branch" "quality/Packages.props : owner-controlled"
hook ASK   quality/Packages.props
git branch -q "$(printf 'goal/demo\xc2\xa0refs/remotes/origin/goal/demo')" HEAD
PYTHONUTF8=1 hook ASK quality/Packages.props
git branch -q -D "$(printf 'goal/demo\xc2\xa0refs/remotes/origin/goal/demo')"
git checkout -q --detach goal/demo
GITHUB_HEAD_REF=goal/demo GITHUB_REPOSITORY=owner/repo GITHUB_EVENT_PATH="$T/../event-same.json" gate GREEN "pull request from this repo gets its goal's grants"
GITHUB_HEAD_REF=goal/demo GITHUB_REPOSITORY=owner/repo GITHUB_EVENT_PATH="$T/../event-fork.json" gate RED "pull request from a fork gets no grants" "quality/Packages.props : owner-controlled"
GITHUB_HEAD_REF=main GITHUB_REPOSITORY=owner/repo GITHUB_EVENT_PATH="$T/../event-same.json" gate RED "a pull request branch named main is not treated as main" "quality/Packages.props : owner-controlled"
git switch -q goal/demo

echo "== $pass passed, $fail failed"
[ $fail = 0 ]
