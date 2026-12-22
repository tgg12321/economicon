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

### Gate at planning time: every test passes, the fast-tier time limit does not hold under game load
Planning changed no code, only this goal's folder. The fast gate was run seven times in a row after the
commit: build and guard scan green every time, no test ever failed an assertion, but each run reported a
different handful of passing tests over the 3 s fast-tier limit (10, then 4, 1, 2, 6, 6, 6 of them; never the
same set twice). The slow ones move around the whole suite - host, render mesh, hot-reload, CLI, peers - which
is load, not a regression. `Get-Process` showed the owner's game and launcher plus Chrome as the heaviest
processes, and two other lanes share this PC. The limit is a gate setting and the tests belong to other lanes,
so neither is touched here: no test was marked `[Category("Slow")]`, no limit was raised and
`ECON_GATE_NESTED` was not set. Recorded for the owner; T1 starts from the same code.

## 2026-12-22 - T1: a synthetic sample entity world publishes what a view draws

A new module `sample:scene` lives beside `sample:base` in `samples/SampleBasePack`, with the entity side in
`SampleScene.cs`, the registration in `SampleSceneModule.cs` and the one command payload in `SceneRecolour.cs`.
It is a separate module, not an addition to `SampleModule`: a host that does not register it builds the world
it built before, so the pack's defs, IDs, rules, scenarios, fingerprints and content tests are untouched.
`econ`'s own catalog is deliberately not changed - `ModuleCatalog.OfTheEngine.IdsWithVersions` feeds the
content fingerprint (`src/Economicon.Cli/ContentFingerprintLoad.cs:96`), so adding the scene there would move
the number T1 has to keep. The sample's own executable registers it from T2 on.

**What the scene holds.** 8 figures (`SampleSceneModule.DefaultFigures`), spawned once on tick 0 by a
`PreUpdate` system and never removed, so the published row count is fixed. 4 colours
(`DefaultTints`). Both are constructor parameters, not constants in the mechanism, so a pack can set them
later without a rewrite.

**Fixed-point fields.** `sample:scene-east` and `sample:scene-north` are `Fixed64` (Q32.32); `sample:scene-kind`
and `sample:scene-tint` are `long`. No float exists anywhere in the pack: the only conversion is in the
reader's writer, on the publication boundary. A place is a pure function of `(tick, kind)`:
`east = ((kind % 8) + (tick % 64) / 8 whole units) % 8 whole units`, north the same over a span of 4 - one lap
of 64 ticks, a step of 1/8 unit east and 1/16 north. The tick is reduced modulo the lap before the multiply,
so the product cannot overflow however long a world runs. Only the tint is accumulated state, which is what
the command changes.

**Publication row layout.** `sample:scene`, `PreviousValues = true`, four columns in declaration order:
0 east (`Fixed64`), 1 north (`Fixed64`), 2 kind (`long`), 3 tint (`long`), plus the entity identity every
publication carries. The reader's row is `PublishedSceneFigure` (entity, float east, float north, long kind,
long tint) and `PublishedSceneWriter` fills it; both live in `tests/Economicon.Session.Tests` until T2 gives
them a presentation assembly of their own.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 71.2s` (build 31.9s, fast tests 36.6s,
guard scan 2.7s); no "Notes for review" line. Five tests in
`tests/Economicon.Session.Tests/SampleScenePublicationTests.cs`, all green in 201 ms:
`SampleScene_PublishedOnTheFirstTick_HoldsEveryFigureItWasBuiltWith` (acceptance 2: the first publication
holds all 8 figures at their starting values),
`SampleScene_AdvancedThroughItsSession_PublishesEveryFigureWithItsPreviousValues` (acceptance 2: entity IDs,
values, tick and previous tick, with the previous-tick values checked against the tick before),
`SampleScene_RecolouredByACommand_ChangesEveryTintFromTheTickItTargets` (the tick-scheduled command takes
effect on the tick it targets and not before),
`SampleScene_WithAndWithoutASubscriber_HasTheSameHashTrail` and
`SampleScene_AtOneAndAtEightWorkers_HasTheSameHashTrail` (acceptance 3). Acceptance 1's "no presentation
assembly" is already pinned by `PresentationArchitectureTests`: it sweeps every project under `samples/`
carrying an `EconomiconSimTier` stamp, so the scene is held to that rule without a new test.

**Looked at it, not only the tests.** A throwaway fixture in the test project ran the scene through its
session with a recolour of 3 scheduled, printed every published row as a JSON line and was then deleted. Ticks
1 to 4 each showed 8 rows: entities `0#1` to `7#1`, kinds 0-7, tints shifted by 3 from the targeted tick on
(`3,0,1,2,3,0,1,2`), east advancing 0.125 a tick and north 0.0625, and each row's previous values exactly the
tick before's. `World.CopyCountOf("sample:scene")` read 5 copies for the 5 ticks run, and the hash trail held
25 entries. That is what a view will draw.

### Decision: a place is a function of the tick, not a running sum (T1, 2026-12-22)
Routine, so one line rather than a research record. Chose a pure function of `(tick, kind)` over accumulating
a step each tick: it needs no wrap bookkeeping in the system, a view or a test that joins a run late sees the
same picture as one that watched from the start, and the test can restate the formula in its own numbers
instead of replaying the loop. Cheap to change later - it is four lines in one private method.

### Decision: the scene's tests live with the session, not with the sim (T1, 2026-12-22)
Acceptance 2 asks for the sample advanced "through its session", and `tests/Economicon.Session.Tests` already
owns the loopback network, the session builder and the hash-trail reader (`Plays.cs`).
`tests/Economicon.Sim.Tests` references the sample pack but not `Economicon.Session`, so putting the tests
there would mean duplicating that machinery. Chose one project reference over a second copy of `Plays`.

**Two wiring changes, each needed by that choice.** `tests/Economicon.Session.Tests` now references
`samples/SampleBasePack` (the module under test), and `WorldHost` takes a `threads` parameter defaulting to 1
so the 1-vs-8 worker sweep can build a world with 8 (every existing `new WorldHost()` call is unchanged).
Neither weakens a check; both are test-project wiring.

**The worker sweep is a guard, not a stress.** Publication copying is single-threaded today and the scene's
two systems run whole, so worker count can only reach this world through `context.Parallel`, which the scene
does not call. The test is there so that stops being true loudly rather than quietly.

### Follow-up: the scene is not in the engine CLI's catalog
`econ` cannot build a world of `sample:scene` yet, for the fingerprint reason above. The sample's own
executable is the entry point from T2 on, and T5 gives it the JSON report. If the scene should also be
reachable from `econ`, that is a separate change with a fingerprint move the owner sees.

### Gate note: the fast-tier time limit comes and goes with the PC's load
Six fast runs this session over the same code: `GREEN in 71.2s` (the run that gated the code commit),
`RED in 132.6s`, `GREEN in 50.5s`, then `RED in 142.4s`, `RED in 107.9s`, `RED in 81.0s` and `GREEN in 65.8s`.
Every red failed on the 3 s time rule alone, never on an assertion, and never on a test this task added: the
over-limit tests were other lanes' passing render, pump and host tests, a different set each run
(`PumpAndDrawDuringWaitAndTick` 6.6s, `ShutdownWhilePaused("close")` 3.6s, `SpeedControlsAtSlowTickBoundary`
3.4s, `FramesAlongsidePool(4)` 5.4s, `MappedOrder(0,False)` 5.6s and others). Build and guard scan were green
in all of them. Nothing was changed in response: no test marked `[Category("Slow")]`, no limit raised, no
setting touched. `Get-Process` during the red stretch showed the owner playing Elden Ring with a browser and
two more games' launchers up, which is the condition exactly: the planning entry recorded 7 of 7 runs red the
same way. Q1 is still open and still blocks no task.
