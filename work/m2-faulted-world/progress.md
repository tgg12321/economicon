# Progress

## 2026-12-15 - Planned 8 tasks

Planned `work/m2-faulted-world/plan.json` from the approved goal.md: 8 outcomes copied verbatim from
*Done when*, 8 tasks, each a vertical slice that leaves the repo green.

**The blocking rule is satisfied.** goal.md's *Approach* step 0 says no task is worked until
`m2-invariants-bundles` is on `main`. `git merge-base --is-ancestor 50cb6295 HEAD` holds on this worktree
(`docs: finish m2-invariants-bundles`), and the invariant files this goal builds on are present
(`src/Economicon.Sim/World.Invariants.cs`, `InvariantFailedException.cs`, `InvariantThrewException.cs`,
`src/Economicon.Cli/ScenarioRun.Failures.cs` with its `InvariantThrewException` branch). No task is blocked; no
rebase is needed.

**`m2-saves` is not on `main`.** `src/Economicon.Persistence` holds `SnapshotWriter` and no save writer, so the
refusal list in T3 is the snapshot calls and `SnapshotWriter.TrySave` only, as goal.md's *Dependencies* allows.
If `m2-saves` lands during this goal, its writer inherits the refusal through `WorldSnapshot.Take`.

### What the plan read, and why the tasks fall where they do

- `World.Advance` already has the one `finally` that knows a tick failed (`Tick == tick`), so the fault is
  recorded there and nothing new is needed in the hot path. T1 puts the record, the read and the exception type
  in together with the first refusal (`Advance`), because an exception type with no refused call cannot be
  tested on its own.
- `RunTick` sets `Tick = tick + 1` as its last statement, so on the face of it nothing can throw once the tick
  number has moved (goal.md, *Risks and unknowns*). T1's first criterion makes an agent confirm that by
  reading the method rather than taking this note for the answer.
- Every engine step of the tick (`_entityCommands.Apply`, the watch passes, `CheckTheRulesAt`,
  `HashTheStoresAt`, `_events.CloseTick`, `Metrics.EndTick`) runs outside any system, so the read needs a name
  for "the step that was running" as well as a system - T1's decision record, T2's tests.
- `WorldSnapshot.Of` and `TakeAgain` both go through one private `Take`, which already holds
  `RefuseAWorldThatIsNotAtATickBoundary`; `SnapshotWriter.TrySave` calls `TakeAgain`. One refusal in `Take`
  covers all three, which is why T3 is one task.
- `PlaySession.TryAdvance` takes the turn off the session (`_turnByteCount = 0`), submits it and records the
  commands before it calls `_world.Advance()`, so the refusal has to come first or the turn is lost. T4 pairs
  that with the review of every public member, since the review is what finds any other writer.
- `ScenarioRun.Finish` calls `WorldSnapshot.Of(_world)` when the run keeps a snapshot, on whatever world the
  run ended with - a faulted one included. That is the one place in a verb where this goal's refusal would
  change `econ run`'s behaviour, so it is T8's own criterion and A1 in questions.md.
- `tests/Economicon.Cli.Tests/RunReportTests.cs` already proves `econ run` of a throwing module exits 3 with
  the tick, system and module in report.json (`ThrowingModule`), so T8 adds the agreement with the fault read
  rather than that path from scratch.
- TestMod has no throw hook of its own (`testmods/TestMod/*.cs` holds none), so T8's mod test adds a test-only
  module in the test project beside TestMod's pack, as goal.md's *Moddability* allows.
- Ordering: T1 first, then the refusals (T2, T3, T4) and the restore (T5) off it; T6 needs a restored world to
  show a read still works either side of the fault; T7 needs the restore for the run-on hash test; T8 needs
  both the snapshot refusal and the restore.
