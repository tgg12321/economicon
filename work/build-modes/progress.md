# Progress

## 2026-12-06 - Planned 8 tasks

`work/build-modes/plan.json` holds the six *Done when* items of `goal.md` as outcomes and eight tasks.

Order and why:

- **T1** first: whether the NativeAOT toolchain is on the owner's PC decides the shape of outcome 4 (goal.md,
  *Risks and unknowns*), and the same spike settles which program is "the `diag-load` benchmark" for AOT.
- **T2** then **T3** split outcome 1 in two: T2 builds the fixture-game harness (its own `.slnx`, its own
  `Directory.Build.props`, an engine `ProjectReference` by path) and proves it builds in Release; T3 adds the
  assertion that the engine it copied is optimised, researches the MSBuild property and makes it pass. The
  split keeps the MSBuild research out of the session that fights the fixture layout.
- **T4** then **T5** split outcome 3 the same way: T4 measures `TieredCompilation=false` against
  `TieredCompilationQuickJitForLoops=false` and chooses; T5 puts the choice in `quality/Economicon.props`,
  deletes the two per-project copies and covers it with a slow-tier test.
- **T6** adds the CI step (and the way of running the benchmark that outcome 5's exit code needs), **T7**
  takes the six measured runs, **T8** closes the gates.

Research the tasks need is listed in each task's `notes`, with the sources `goal.md` already cites.
