# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

Lanes run in parallel (`m4-sample`, and interface work beside it). To keep merges clean:
- Put a new bench scenario in its own `EngineSuite.<Scenario>.cs` or `PresentationSuite.<Scenario>.cs` partial.
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- `m4-d3d12-frame-budget` owns frame pacing, fences and submission; `m4-sample` owns `samples/`. Log a problem you
  find there instead of fixing it.
- Reference pictures wait on `m4-sample-ci` and timing on `m4-d3d12-frame-budget`, as goal.md says. Plan the
  control-server extraction, exact stepping and capture mechanics first.

## Planned 10 tasks (2026-12-22)
Ten tasks, above the usual six to eight, because the goal's ten *Done when* items cover four separable
mechanisms (the server extraction, live control of the session, the capture handoff, optional `econ serve`
rendering) plus two proof surfaces that cannot start yet. Folding any two of the mechanisms together would
make a session that cannot finish in one sitting; splitting the waits apart keeps the independent work
unblocked.

Coverage: T1 -> outcome 1; T2 -> outcome 2 (the host half); T3 -> outcome 3; T4 -> outcome 6; T5 -> outcome 4;
T6 -> outcome 5; T7 -> outcome 7; T8 -> outcome 8; T9 -> outcomes 2 (the sample's `--control` flag), 8 (the
sample's base and modded captures) and 9; T10 -> outcome 9's owner-PC half. Outcome 10's AOT-executable
criterion sits in T7; its full-gate, `../tradegame-game` and summary criteria are `finish-goal`'s work and
are deliberately not a task of their own.

What the planning session read: `src/Economicon.Cli/ServedWorld*.cs`, `ServeCommand.cs`, `ServedMethods.cs`,
`src/Economicon.Session/Control*.cs`, `src/Economicon.Net/ControlListener.cs`,
`src/Economicon.Host/GameHost.cs` and `SimulationDriver.cs`, `src/Economicon.Render/PictureWrites.cs` and
`OffscreenTarget.ReadPixels`, and `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`.

What that reading settled about the order:
- The server's reusable part is `ServedWorld`'s listener, client threads, arrival queue and handover
  (`ServedWorld.cs`); `ServedWorld.Methods.cs` and `.Queries.cs` are the `ScenarioRun` half that stays in the
  CLI behind an adapter. That is why T1 is the extraction and nothing else.
- `GameHost` already has `OpenView`, `NextFrame`, `StartSimulation`, `QueueSpeed`, `Tick`, `Size` and
  `ReadPixels`, and `SimulationDriver` already applies speed 0, 10, 20 or 40 at a recorded tick. What is
  missing for outcome 3 is a readable pause boundary and exact step/run-to permission, so T3 extends the
  driver rather than adding a control loop.
- `PictureWrites.Save` reads pixels on the caller and waits for the picture before it, and
  `OffscreenTarget.ReadPixels` waits on a fence. Both are unusable from a frame, which is why T4 (the
  initiation/completion split) comes before either screenshot method and is the task carrying the threading
  decision record.

Risks from goal.md and where each is proved: CLI coupling and the blocking accept loop in T1 and T2;
stepping racing an in-progress tick in T3; readback stalls, resize invalidation and stranded resources in T4
and T5; graphics leaking into headless serve and macOS starting-thread ownership in T7; late references and
the Windows timing correction as the explicit waits on T9 and T10.

Dependency waits at planning time: `m4-sample`, `m4-sample-ci` and `m4-d3d12-frame-budget` are approved but
not started (no `plan.json`, and `samples/` holds no executable project), so T9 and T10 are marked blocked.
`m4-game-host` and `m4-pack-art` have landed: `src/Economicon.Host` and `PictureWrites` are present on this
branch. T1 to T8 are independent of every wait.
