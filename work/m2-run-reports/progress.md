# Progress

## 2026-12-09: Planned 10 tasks

Planned from `goal.md` (approved), `docs/design/2026-12-04-engine-design.md` §9 (the `econ` verbs, exit codes,
run artifacts, hitch capture, bounded output) and §4.5 (many worlds on one pool), against the code that is on
`main` today: `Economicon.Cli` (`Program.Run` with its in-process overloads, `ExitCode`, `EconJsonContext`,
`DiagRun`'s run folder and `CreateNew` rule, `BenchCommand` and its baselines), `Economicon.Sim`
(`IModule`, `ModuleVersion`, `WorldBuilder`, `World` with per-system times, `WorldSystemTimes`) and
`Economicon.Core` (`JsonLinesLog`, `MetricSampler`, `MetricJson`, `Profiler`, `ZoneRecord`, `ChromeTrace`).

**Ten tasks, not eight.** The goal has nine *Done when* items across two formats, four verbs and three M1
lanes it waits on. Three of the ten (T8, T9, T10) exist only because the goal splits waiting work out and
*Approach* step 6 plans it last; the hitch spike is its own task because *Risks and unknowns* says so
("Plan each spike and its implementation as separate tasks", for context size). The seven unblocked tasks
each carry at most five acceptance criteria.

**Trace from tasks to outcomes** (every outcome is covered, and every task traces back):

| Outcome | Tasks |
|---------|-------|
| Module catalog and scenario files | T1 |
| Assertions by one selector | T3, T8 (entity components) |
| Run folders and the report | T2 |
| Verbs, exit codes and help | T4, T9 (sweep's codes) |
| Hitch capture | T5 (spike), T6, T9 (a zone's thread) |
| A mod can use it | T7, T9 (TestMod's sweep) |
| [waits] Sweeps | T9 |
| [waits] Benchmarks and the shipped scenario | T10 |
| Gates | no task: `finish-goal` runs the full check, the `../tradegame-game` check and CI once at the end (the plan-goal rule against tasks that only re-run gates) |

**What the lanes owe this goal** (*Approach* step 0's blocking rule, state at planning time, 2026-12-09):

- `m1-world-schedule`: **on `main`** (merged, `d844294`). The world, its per-system times, modules and the
  metric sample per tick are there.
- `m1-table-stores-hashing`: **not on `main`** yet - in flight on `goal/m1-table-stores-hashing`. The goal's
  own precondition (*Approach* step 0) is that this child and `m1-world-schedule` are both on `main` before
  work starts, so no task is pre-marked blocked for it; T1 can be built without stores, and T2 (the hash
  trail in `report.json`) and T3 (store selectors) need it. The first session of each merges `origin/main`
  first and, if the stores are still not there, marks its task blocked with "waits on
  `m1-table-stores-hashing` reaching main" per that rule.
- `m1-entities`, `m1-jobs`, `m1-acceptance`: **not on `main`**. T8, T9 and T10 carry that wait in
  `blocked_by` already, which is why `status.md` says `slowed`.

**Known API additions the tasks will need** (allowed with a reason, `quality/protected-paths.txt` marks the
declared API files `open`): `World` exposes each system's ID and phase but not its module, which
`report.json` has to attribute time by - T2 adds that accessor to `Economicon.Sim` and declares it in
`PublicAPI.Unshipped.txt`. T10 changes `.github/` for the NativeAOT `econ run` check.

**Follow-ups found while planning** (not tasks, per *Keep the goal the size it was approved at*): none yet.
