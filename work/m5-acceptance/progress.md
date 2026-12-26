# Progress

## 2026-12-26 - Planned 8 tasks

Planned `work/m5-acceptance/goal.md` into eight tasks against its seven *Done when* items, in the order
goal.md's *Approach* asks for: the evidence record first (T1), so the gaps are named before anything is built;
then `ui-frame-load` (T2) and its place in the bench suites and the nightly rows (T3); the end-to-end drive by
widget ID (T4, T5); the mod end to end (T6); the accounting and the game's gate (T7); and the held run on the
owner's PC last and blocked (T8).

Why eight and not fewer: six of the seven *Done when* items need a proof of their own that no other item's work
produces, the record has to come first to be of any use, and the held timings must sit in one task that is
blocked from the start (goal.md, *Performance*). T4 and T5 are one piece of behavior - one script driving the
samples by widget ID - split where the tools stop reading and start changing the run, because driving seven
tools and adding the CI step is more than one session.

### What the repository already has, read this session

- `src/Economicon.Cli/PresentationAcceptance.cs`: the `presentation-acceptance` suite from `m4-frame-bench`,
  with the 10 % / 25 % regression rule, the `--nightly` policy (GPU times reported and unjudged, every row
  against the runner's own baseline) and a required inventory that refuses a partial pass. Its
  `TheDrawnInventory` holds the eight M4 scenes and **no UI scene** - that is T3's work.
- `src/Economicon.Cli/PresentationSuite.*.cs`: the UI scenes the M5 children registered (`drawn-table-load`,
  `layout-load`, `widgets-load`, `typing-load`, `theme-switch`, `chart-load`, `bind-load`) and
  `PresentationSuite.FrameLoad.cs`, which is M4's combined `frame-load` and not this goal's `ui-frame-load`.
  `HeaviestSimulation` already turns beside an acceptance scene.
- `benchmarks/runner-baselines.jsonl` holds eight rows, all M4's; `benchmarks/baselines.jsonl` holds none for
  the acceptance scenes planned for the owner's PC (`CommittedBaselinesTests` asserts that).
- `.github/workflows/nightly.yml` already runs `bench presentation-acceptance --nightly` on the three systems
  against the runner baselines, and records them on a `record-presentation-baselines` dispatch.
- `.github/sample-screen-control.ps1` drives the sample screen's five inputs by widget ID over the control API
  in the check job on all three systems; `samples/SampleScene.Run/SampleSceneRun.cs:1259` registers
  `ScreenControl.MethodsFor` over the developer tools' own tree, so the tools are already reachable by widget
  ID - what is missing is a run that drives each of them.
- `work/m3-acceptance/acceptance.md` with `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs` is the
  milestone-record mechanism T1 reuses.
- No file under `src/` names `TestMod`, which T6's architecture test is to keep true.
- Every other M5 child is merged: its goal folder and summary are on `main` at `b0755bcc`, and each child's
  only unfinished task is its own held measurement on the owner's PC.

### Decisions recorded at planning time

- Chose the record-file-read-by-a-test form for the evidence table over a prose summary alone: the repo
  already accepts a milestone that way (`m3-acceptance`) and a prose table cannot go red when a proof it names
  leaves the repository. Recorded fully in T1's first acceptance criterion.
- The nightly runner baselines for the new UI rows need a dispatch only the owner can run; logged as
  assumption A1 in questions.md rather than parked, since it weakens no check and loosens no budget.
