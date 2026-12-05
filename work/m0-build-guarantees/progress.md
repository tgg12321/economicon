# Progress

## 2026-12-05: Planned 9 tasks

Read goal.md, the parent epic, design sections 5, 9 and 12, `quality/`, `scripts/check.ps1`, the CI workflow, the
two source projects and `../tradegame-game`'s build files.

- **Order.** The stamp first (T1), because everything else reads it and tier L fixture projects need it to
  compile. Then `econ info --json` (T2) and straight after it the NativeAOT spike (T3), the goal's main
  unknown. The banned-call builds (T4, T5), the API golden test and its gate proof (T6, T7), the CI job (T8)
  and the final measurements (T9) follow.
- **Risks to early tasks.** The stamp under NativeAOT is T3. `tradegame-game` is checked in T1, as soon as
  `quality/Economicon.props` changes, and again in T9. Build timeouts are a criterion of T4.
- **Owner files.** T1 edits `quality/Economicon.props`, T6 adds the golden file, T3 (only if the spike has to
  run in CI) and T8 edit `.github/workflows/ci.yml`. Nothing else owner-controlled is touched.
- **Found while planning.** `tradegame-game` sets no `<EconomiconSimTier>` today, so the stamp reaches it only
  through the shared props file. Its `Directory.Packages.props` reads `Packages.props` from the main
  `economicon` checkout whatever `EngineRoot` says; that is harmless here because this goal adds no package.
- **plan.json has a `notes` field per task** (the outcome it serves, granted owner files, traps). The
  autopilot's contract check covers `id`, `title`, `acceptance` and `depends`; `notes` is guidance only.
- Two planning assumptions are logged in questions.md (A1, A2). Nothing is parked for the owner.
- **Workflow shakedown.** This is the first real autopilot run: any misbehaviour of the workflow itself is
  written up here, not worked around.
