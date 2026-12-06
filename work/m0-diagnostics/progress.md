# Progress

## 2026-12-05: Planned 15 tasks

Read goal.md, the parent epic, design sections 2 to 5, 9, 11 and 12, the rules in `.claude/rules/`,
`quality/`, `scripts/check.ps1`, the CI workflow, both source projects, the test harness in
`tests/Economicon.Quality.Tests`, `m0-build-guarantees`' summary and plan, and `../tradegame-game`'s build files.

- **Order.** Three spikes first, one per mechanism, each ending in the decision record goal.md asks for and
  in measured numbers: profiler time without a clock in Core (T1, goal.md's first risk), the metrics listener
  path (T2), the logging path and the logging package under NativeAOT (T3). T3 adds the three measured shares
  into the first estimate of a `diag-load` tick. Then the three mechanisms (T4 zones, T5 metrics, T6 logging),
  and straight after them the scenario's allocation test (T7) and the benchmark (T8), so the real number
  arrives before the verb is built on it. Then the two file writers (T9 trace, T10 metric file), the verb
  (T11), run-to-run identity and the process test (T12), the mod stand-in (T13), the CI comparison (T14) and
  the final proof (T15).
- **Spikes and implementations are separate tasks**, as goal.md asks after two tasks of the last goal outgrew
  their sessions. A spike commits its record, not its prototype (A3).
- **Owner files.** T3 or T6 adds one version line to `quality/Packages.props`; T4, T5, T6, T9, T10 and
  possibly T13 add lines to `src/Economicon.Core/PublicAPI.Unshipped.txt`; T14 adds steps to
  `.github/workflows/ci.yml`. Nothing else owner-controlled is touched.
- **Found while planning.**
  - `../tradegame-game/Directory.Packages.props` imports `quality/Packages.props` from the main `economicon`
    checkout whatever `EngineRoot` says. The last goal added no package, so it did not matter; this one adds
    the logging package, which main will not have until the merge. T6 proves the sibling repo still builds
    as soon as the package is referenced, not at the end.
  - `../tradegame-game/scripts/check.ps1` forwards to the main checkout's gate script, which has no parameter
    for `EngineRoot`. MSBuild reads environment variables as properties, so setting `EngineRoot` in the
    environment may be how "its gate takes it"; untried, T6 tries it.
  - `System.Diagnostics.Metrics` is part of the shared framework; the logging API is not, so a package is
    needed, and goal.md grants exactly one.
  - `TimeProvider.System` is not in `quality/BannedSymbols.Sim.txt` but reads the clock; Core must not call
    it (goal.md: Core never reads a wall clock itself). Noted in T1.
  - The unknown-verb message lists the commands, so two existing tests' expected text changes when the verb
    is added (T11 says so).
- **Baseline at `7eb04f0`, owner's PC, before any change:** `check.ps1 -Full`: `build 1.3s`,
  `tests (all) 17.5s`, `guard scan 0.2s`, `GREEN in 19.1s`. `check.ps1`, warm, twice: `build 0.9s`,
  `tests (fast) 1.4s`, `guard scan 0.2s`, `GREEN in 2.5s`. The slow tier may grow by at most 60 s over this
  (goal.md, *Performance*); the fast gate must stay at or under 6 s.
- **plan.json has a `notes` field per task** (the outcome it serves, granted owner files, traps), as in the
  last goal; it is guidance, not part of the contract.
- Three planning assumptions are logged in questions.md (A1 to A3). Nothing is parked for the owner.
