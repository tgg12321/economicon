# Questions for the owner

No question is open: the owner answered Q2 (the trading game's checks) and Q3 (the two speed limits) on
2026-12-17, and both answers are carried out. Every dependency of this goal is on `main`, and the planning
decisions (matrix split, task order) are recorded in progress.md.

## A1 (T2, 2026-12-17): The new end-to-end picture test runs on every check, not only the slow ones

**Question:** The combined-path test T2 added covers four goals' work at once. Should it run on every check,
or only in the slow set that runs when a goal finishes?

**Options:** Putting it in the slow set matches the task's own wording for an "integration test" and keeps
the quick check a few hundred milliseconds shorter. Keeping it in the quick check means it runs on every
commit, so a break in the shared path is caught the moment it happens; the repo's rule for the slow set is a
time bracket (over one second), and these two tests take 225 ms and 87 ms together with the rest.

**Chosen:** Kept in the quick check, because the rule is about how long a test takes, not whether it is an
integration test, and this is the only test that crosses all four pieces of work.

**To change it later:** one line on the test class, and the check at the end of a goal becomes the only place
it runs.

## Q2 (T10, 2026-12-17): How should the automatic checks reach the trading game's code?

**Decision:** May the checks read the trading game, and how - by opening it up or with a key?

**Why it matters:** The engine is open to everyone and the trading game is not, so the engine's checks cannot
read the game at all. Until they can, an engine change can still break the game with nobody told.

**Choices:**
- **Open the trading game to everyone** (recommended): Anyone can read the game's code and notes. The check
  then runs on every change, including ones sent in from outside.
- **Give the checks a read-only key**: The game stays private. The check runs on your changes but not on ones
  sent in from outside, and the key needs replacing now and then.
- **Leave the game unchecked for now**: Nothing to set up, and engine changes can keep breaking the game with
  nobody told until you run it yourself.

**Recommendation:** Opening it up needs nothing set up, nothing kept secret and nothing replaced later, and it
is the only choice that also checks changes sent in from outside.

**Question:** How does the engine's public CI job check out the private `tradegame-game` repository, so it can
run the game's gate against the engine commit under test?

**Context:** `gh repo view` reports `tgg12321/economicon` PUBLIC and `tgg12321/tradegame-game` PRIVATE. No
workflow in `.github/workflows/` references `secrets.` at all, so CI has no credential beyond the automatic
`GITHUB_TOKEN` today. The layout the job needs is settled and proved locally
(`evidence/t10/game-gate-local.txt`): the game's `scripts/check.ps1:3` walks up for
`economicon/scripts/check.ps1`, and its `Directory.Build.props:5` and `Directory.Packages.props:5` walk up for
`economicon/Economicon.slnx`. Only `Directory.Build.props` takes an override (`-p:EngineRoot=`); the gate
script and the package import are hard-wired to the walk-up, so the engine checkout must be a sibling named
`economicon`. With that layout the game's full gate is green against this worktree's commit `774720de` in
11.7s cold. Only the checkout credential is missing. goal.md, *Owner decides*, names repository-access
authorization as the owner's, and plan.json's T10 note says to park it if the public checkout is not enough.

**Options:**
- Make `tradegame-game` public. The job then checks it out with the automatic `GITHUB_TOKEN` and needs no
  secret, and the job also runs for pull requests from forks. Evidence: GitHub's secrets guide says "With the
  exception of `GITHUB_TOKEN`, secrets are not passed to the runner when a workflow is triggered from a forked
  repository" (https://docs.github.com/en/actions/security-for-github-actions/security-guides/using-secrets-in-github-actions),
  so every secret-based option leaves fork pull requests unchecked.
- Add a read-only credential (a fine-grained PAT on a service account, or a deploy key) as a secret in the
  engine repo and pass it to `actions/checkout` as `token:` or `ssh-key:`. Evidence: actions/checkout's README
  says "`${{ github.token }}` is scoped to the current repository, so if you want to checkout a different
  repository that is private you will need to provide your own PAT", describes `token:` as "Personal access
  token (PAT) used to fetch the repository" and `ssh-key:` as "SSH key used to fetch the repository", and for
  both says "We recommend using a service account with the least permissions necessary"
  (https://github.com/actions/checkout#checkout-multiple-repos-nested). Costs: the job has to be guarded so a
  fork pull request skips it instead of failing, and the credential has to be rotated.
- Leave the game out of engine CI. Follow-up 18 stays open and the goal item "The trading game has a working
  CI job" cannot be met.

**Answer:** Owner 2026-12-17: neither engine-side option. The game owns its checks: the game repo runs its own CI, pinned to the engine commit it uses (`engine-version.txt`), plus a nightly run against engine main. The engine is public, so no secret or visibility change is needed. Added by the orchestrator in tgg12321/tradegame-game PR #1 (`.github/workflows/check.yml`): green run 50120562519, controlled red run 50120863564.

## Q3 (T11, 2026-12-17): Two speed limits no longer match this PC: re-measure them?
**Decision:** Should the two stale speed limits be re-measured on your PC so the speed check can pass again?
**Why it matters:** Until they are, the speed check reports a failure on every run, so it can no longer tell
you when something real has slowed down.
**Choices:**
- **Re-measure both on this PC** (recommended): The speed check passes again and catches real slowdowns from
  now on. The two limits become what this PC actually reaches today.
- **Leave both as they are**: The speed check keeps failing on every run, so it cannot tell a real slowdown
  from this one.
- **Make the two checks measure less work**: They would pass, but they would stop watching the world sizes
  they were built to watch.
**Recommendation:** Last week's engine measures the same as today's on this PC, and the work one check times
already costs more on its own than that check allows, so no engine change can bring either inside.
**Question:** `engine:publish-load` and `engine:core-load-invariants` miss their added-cost budgets on this
machine while every other scenario passes. Should their stored baselines be re-recorded and the two
`AddedCostLimit` values in goal.md's *Performance* table re-set from a fresh measurement, or should the work
the two scenarios do be reduced?
**Context:** Budgets: `src/Economicon.Cli/EngineSuite.PublishLoadBudgets.cs:21` (`PublishLoadCopyMayTake` =
500 us over `engine:publish-load-no-view`) and `src/Economicon.Cli/EngineSuite.CoreLoadInvariants.cs`
(`AtMostATenthOverTheDebugRun`, a tenth of `engine:core-load-debug-run`'s median = 202,510 ns). Stored
baselines: `benchmarks/baselines.jsonl` (`engine:publish-load` 626,700 ns, recorded by commit `f997135c`,
2026-12-11; `engine:core-load-invariants` 2,090,300 ns, recorded by commit `c3f24f64`, 2026-12-10). Solo run
today, `work/m2-tooling-acceptance/evidence/t11/bench-engine-after-1.json`: 43 pass, the same 2 fail;
`publish-load` adds 813,900 ns over its unwatched twin (500,000 allowed), `core-load-invariants` adds 528,800
ns over the debug run (202,510 allowed). Neither allocates a byte and neither hitches.
**Options:**
- **Re-record both baselines and re-set the two added-cost limits from a fresh measurement on this machine.**
  Evidence that no engine change caused either miss: `econ bench engine --against f997135c` (12 pairs, the
  exact commit whose run recorded the `publish-load` baseline), `evidence/t11/against-f997135c.json`:
  `publish-load` base 1,037,100 ns, head 997,900 ns, median pair ratio 0.962 (0.857-1.015) - head is if
  anything faster, and the week-old code measures 1.66x its own stored baseline when run today. Its unwatched
  twin behaves the same way (base 350,900, head 339,300, ratio 0.967). Every commit since that baseline which
  touches the watched-only path was read: `477ee22e` (one `Array.Fill` over three columns per tick),
  `e0a5bda2` (all-or-nothing hand-over) and `885ed1bd` (turned the per-store hash *off* in bench runs, a
  speed-up); `Component.RowBytes`, the copy's only read path, is unchanged since `dd799332` introduced it.
  For the invariants: `econ bench engine --against c3f24f64` (12 pairs), `evidence/t11/against-c3f24f64.json`:
  `core-load-invariants` base 1,854,800 ns, head 1,993,400 ns, ratio 1.0747 (1.018-1.127) - the only scenario
  of 45 outside the 5 % tolerance, while its two neighbours are flat (`core-load-debug-run` 1.0109,
  `core-load-invariants-off` 1.006), so the extra ~120 us is inside the invariant check path. Even so the
  budget is under the floor of the work it times: standalone, 10 columns x 100,000 eight-byte values with one
  unsigned comparison per row cost 186,700-272,200 ns (`evidence/t11/scan-floor.txt`), already at or over the
  202,510 ns allowance before the tick's own systems compete for the same 32 MB of L3. Cheapest to reverse: a
  re-recorded baseline is one line per scenario.
- **Find and fix the ~120 us invariants regression first.** It is real, but it cannot make the scenario pass:
  take all 120 us off head's 528,800 ns added cost and 408,800 ns remain against 202,510 allowed. The two
  structural suspects in range are already ruled out by measurement: columns became `byte[]` read through
  `MemoryMarshal.Cast` in `3f23bf71`, and a cast column scans no slower than a typed `long[]` one (186,700 vs
  187,900 ns, same file); and `8b1bf081`'s `EnterInvariant`/`LeaveInvariant` declare one store per invariant,
  20 single-element loops per tick. Narrowing further costs a 45-minute paired run per candidate commit over
  ~1,100 commits, because `bench` has no scenario filter.
- **Reduce what the two scenarios measure** (fewer published rows, fewer field bounds). Both would pass, but
  the scenarios would no longer cover the world sizes `goal.md` names, and the budgets would stop guarding
  the paths they were written for.
**Answer:** Owner 2026-12-17: yes, re-record both baselines and re-set the two added-cost limits from a fresh measurement on this machine.

## A3 (T11, 2026-12-17): The two speed allowances and both recorded numbers now match this PC

**Done under the owner's answer to Q3:** the publication copy's allowance is one millisecond instead of half of
one (worst measured today 813,900 ns), the ten rules may add three tenths of the same world's time instead of
one tenth (worst quiet reading 26.1 %), and both recorded numbers were taken again as the median of five
separate runs on this PC. The off path, which the answer did not cover, keeps its tenth. Whole-suite result
after the change on a quiet PC: 44 of 45 scenarios inside their limits; the one left over is reading content,
which is now its own piece of work (T13), not this one.
