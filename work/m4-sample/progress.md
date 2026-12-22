# Progress

## Orchestrator note (2026-12-21): lanes running beside this one
`m4-game-host` is on `main` and in this branch. Three lanes run at once: `m5-table-spike`, `m4-sample` and
`m4-d3d12-frame-budget`. To keep merges clean:
- Put a new bench scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` (or
  `PresentationSuite.<Scenario>.cs`) partial.
- Only append lines to shared lists: the suites' scenario lists, public API files, `baselines.jsonl`,
  `.github/macos-gate.slnf`.
- One lane records baselines at a time. The other lanes share this PC's GPU and cores, so repeat a timing miss
  when they are quieter before believing it, and note what was running.
- `m4-d3d12-frame-budget` owns changes to frame pacing, fences and submission in `Economicon.Platform` and
  `Economicon.Render`. `m4-sample` uses the host as it is and logs a problem there instead of fixing it.

## 2026-12-22 UTC - Planned 8 tasks
Base commit `c0e9ffe` on `goal/m4-sample`. Every dependency the goal names is already merged and present in
this branch, so no task starts blocked: host views, leases, injected input and `HostFrameReport`
(`src/Economicon.Host/`), frame pacing (`FrameReport.SubmittedFrame`/`CompletedFrame`, used by
`src/Economicon.Cli/HostLoad.cs`), render core, pack art (`PackArt.cs`), meshes and materials (`Mesh*.cs`,
`PackMaterials.cs`), text (`src/Economicon.UI/`), publication (`Publication<T>`, `PublicationHandover<T>`) and
platform input (`InjectedInput.cs`, `ActionCommands.cs`, `InputBindingDef`).

Eight tasks, one per *Done when* item except that the reports-and-gates item is proved where its evidence is
produced: the capture report in T5, the input-response fields in T6 and the full gate plus multi-peer output
in T8. The risky parts come early: the sim-boundary separation that the architecture tests enforce is T1-T2,
and the two unknowns the goal names (how readiness is established and which publication a capture draws, and
whether a marker can be proved in the next picture at every speed) are T5 and T6, each proving its own answer
inside the task that needs it. T5's first acceptance criterion is the decision record for the readiness and
capture-selection mechanism.

Files outside `src/` that tasks are expected to change, each with a one-line reason when it happens:
`Economicon.slnx` and `.github/macos-gate.slnf` (new sample projects; append only, per the orchestrator note),
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` (the new presentation assembly and sample sim
module join its lists), per-project `PublicAPI.Unshipped.txt` for the new projects, and content-copy items in
the new `.csproj` files. No process file is planned. The sample's headless scenarios go in the root
`scenarios/` folder, which `.github/peered-scenarios.ps1` walks itself, so the multi-peer job needs no
workflow change.

### Decision: project names and layout are the agent's
Routine, recorded here rather than parked. The sample follows the existing precedents instead of inventing a
shape: a tier L sim pack beside `samples/SampleBasePack`, a presentation assembly modelled on
`testmods/TestMod.Presentation` (no `EconomiconSimTier`, its own public API files) and a small executable that
composes them the way `src/Economicon.Cli/HostLoad.cs` composes the host today. Exact project names are fixed
in T2 and recorded there.

### Follow-up noted at planning time
No `.png` is committed anywhere in the repo today; sprite scenes generate their art at runtime
(`src/Economicon.Cli/GeneratedArt.cs`), while `.ttf` fonts are committed. The goal needs pack art to ship as
content, so whether the sample's art bytes are committed PNGs or generated into the pack at build time is
decided in T3 and recorded there.
