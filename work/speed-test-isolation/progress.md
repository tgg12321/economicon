# Progress

## 2026-12-26 - Planned 8 tasks

Read goal.md, the bench verb (`BenchCommand`, `BenchCommand.Baselines`, `BenchCommand.Scenarios`,
`BenchOptions`, `BenchSuites`, `BenchReport`, `ScenarioReport`), what already runs a child
(`ChildProcess`, `BenchPass`, `BenchComparison`, `PassTimeLimit`), the baseline files
(`BaselineFile`, `BaselineEntry`), `benchmarks/README.md`, `docs/status/follow-ups.md` item 38 and the two
workflows that run the verb (`.github/workflows/nightly.yml`).

What the reading settled, and why the tasks are shaped as they are:

- **The parent can assemble its report out of its children's.** A child already prints the whole report under
  `--json`, and `BenchPass` already reads one back; what a child says about a scenario (`ScenarioReport`) is
  everything the parent has to print and to count. So the parent measures nothing itself and judges nothing
  itself: the judging, the baseline lookup and `--record` all stay on the one path they are on today, in the
  child. The risk that carries the design is whether a `ScenarioReport` survives the round trip through JSON
  (its last-tick `JsonElement`, its counts, its systems, what it was judged by), so T1 proves that before
  anything is built on it.
- **Two things a child cannot see by itself**, both planned as tasks of their own: a limit that names another
  scenario is read against what that scenario measured earlier in the same pass (ten-odd scenarios of the
  engine and presentation suites declare one), and the acceptance suite refuses a line that would leave a
  drawn scene out, which is exactly what a child's `--only` looks like. T5 and T3's second criterion.
- **The in-process path is the one the tests are already on.** Scenarios handed in through
  `Program.Run(..., Func<BenchmarkHost>, scenarios)` have no program of their own to start, which is both the
  mod's case the goal names and the whole bench test rig (`TestBench`). Keeping that path in-process is what
  keeps the existing bench tests green unchanged, so it is in T2 rather than left to a later task.
- **Old baselines stay readable only if a child-measured pass keeps the plain identity.** The `measuredUnder`
  shape is already part of a baseline's identity, so marking every row with "measured in a child" would make
  all 82 committed rows unreachable - against *Done when* item 5. T4 decides and records it; the expected
  shape of the answer is that the new way is unmarked and a pass measured in the process it was started in is
  what says so.
- **`--against` needs a decision, not a code change.** A comparison's pass is `econ bench <suite> --json`,
  which after T2 is a parent that starts children. The base build is an older commit that measures in one
  process, so for a while the two sides of a comparison measure different ways. T3 decides what to do about
  that and logs it for the owner.

Eight tasks because the goal carries three mechanisms that each stand alone and each need their own tests
(reading a child back, stopping a stuck or dead child, tying a child to its parent) on top of the
orchestration, the options, the baseline identity and the cross-scenario limits, and the owner-PC measurement
can only be done last. T8 is blocked on the quiet window the orchestrator arranges; everything before it can
be worked now.

No question is parked for the owner: every decision the plan names is an agent's, with the trade-offs logged
in questions.md as assumptions.

## 2026-12-26 - The guard scan is red on the goal statement, parked as Q1

`check.ps1` is red on this branch for a reason no session caused and no agent may fix: the guard scan's
`Test-OwnGoalStatement` allows a goal branch to hold goal.md only when the branch's commits hold one version
of it, and this branch holds two (`42176fd1` added it, `087dfd37` revised it), both already pushed. The three
ways out are the owner's: the statement on `main` and merged in, a line in `quality/approved-exceptions.txt`,
or a force push. Parked as Q1 with the first recommended, because it keeps the guard watching the statement.

The build and the fast tests are green; the guard scan is the only red step. Work on T1 to T7 is not blocked
by it, but no session of this goal can end green until it is answered.
