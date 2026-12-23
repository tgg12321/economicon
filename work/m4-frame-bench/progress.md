# Progress

## 2026-12-22: Planned 10 tasks

goal.md has ten *Done when* items, each with four to six separate proofs (a composition, its evidence, its
controlled tests and its numbers), so the plan runs one task per item rather than the usual six to eight: an
item's proofs belong in one session, and splitting one across sessions would leave the repo with a scene that
measures but reports nothing, or evidence for a scene that does not exist. T2 is the one task that carries a
whole item's composition together with its saving, heavy ticks and concurrency proof, because the heaviest
world is one piece of behaviour; T10 carries the recording window, the acceptance run and the sibling game's
gate, which are one quiet-window sitting.

Order follows goal.md's *Approach*: the timing foundation first (T1), then the heaviest world (T2), the
combined scene over it (T3, T4), the acceptance entry point across the whole inventory (T5), the hitch
capture (T6), the mod's own scene (T7), the baseline identities and regression policy (T8), the nightly jobs
(T9), and the owner-PC recording and acceptance last (T10), when every scene that needs a baseline exists.

Risks are met inside the task that needs the answer, as goal.md's *Risks and unknowns* asks: repeating and
lagging completions in T1, a renderer outrunning the event schedule and snapshot writers falling behind in
T2, combined-scene capacity in T3, whole-process versus frame allocation in T4, zones overwritten before
completion is observed in T6, and runner identity and software drivers in T9. None of them can stop the goal
on its own, so no task is a spike.

Three tasks begin with a decision record (workflow doc, *Decide with evidence*): completion-history
retention (T1), the hitch-retention bound (T6) and baseline identity and storage (T8). T9's looser allowance
is a measurement taken before the gate is switched on, which is its first acceptance criterion.

### Starting state

Every start dependency's code is in this worktree. `m4-sample` is on `origin/main` (samples/SampleScene.Run,
samples/SampleScene.Presentation, samples/SampleDataMod); `m4-d3d12-frame-budget` is merged into this branch
at 0d97bbc5 and carries the fence trace, the queue-depth rows and the backend and device in every frame
report; the M1 children and the full-size `core-load` are on main. `../tradegame-game` is present for T10's
gate. No task is blocked on another lane.

Surfaces the tasks build on, read this session: `PresentationSuite.Scenarios()` (input-frame, two mesh rows,
two text rows, four host rows), `EngineSuite.SpritesLoad.cs` and `EngineSuite.ArtLoad.cs` under
`engine-render`, `FramePass.cs` with its one caller `ScenarioMeasurement.cs:82`,
`Renderer.CompletedFrameTime` and `CompletedTimestamp`, `HostLoad.cs` (GameHost, loopback session,
publication hand-over, a held tick, two workers today), `EngineSuite.CoreLoadInSession.cs` and
`EngineSuite.AutosaveLoad.cs`, `HitchCapture.cs` with `ScenarioRun.Zones.cs`, `ScenarioJudgement.cs` with
`BaselineEntry.cs` and the 66-entry `benchmarks/baselines.jsonl`, `testmods/TestMod/PricingBenchmark.cs` as
the in-process mod pattern, and `.github/workflows/nightly.yml` beside ci.yml's three-OS rendering jobs.

Files these tasks will change that the workflow's *Settings and test changes are yours* rule covers, each
with its reason when it happens: `benchmarks/baselines.jsonl` (first baselines for new identities, T8 and
T10), declared `PublicAPI.Unshipped.txt` files where a scene reaches a new public surface (T1, T3, T7), and
`.github/workflows/nightly.yml` with narrow `.github/` helpers (T9). No process file is needed.
