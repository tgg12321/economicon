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

## 2026-12-15 - T1 + T5: a world whose tick failed is faulted, and a restore is the way off it

A tick that throws now leaves the world faulted: `World.Fault` names the tick, the system, its module and what
it threw, a second `Advance` is refused with `WorldFaultedException`, and a restore clears the fault. T1 and
T5 were done in one session because they cannot be separated: the refusal takes away the "the next `Advance`
runs the failed tick over" behaviour that eleven existing tests pin, and T5's restore is what gives those
tests a way to run the tick again. Committing T1 alone would have been committing red, which the workflow
forbids.

**What changed**

- `src/Economicon.Sim/WorldFault.cs` (new): the public read - `Tick`, `Source`, `Module`, `ErrorType`,
  `ErrorMessage`, and the original exception kept internally for the refusal's inner exception.
- `src/Economicon.Sim/WorldFaultedException.cs` (new): `InvalidOperationException` carrying `Fault` and
  `RefusedCall`, with the message the refusal gives.
- `src/Economicon.Sim/World.Fault.cs` (new): `Fault`, the exception filter `TheFaultOf` that records which
  system was running, and `RefuseAFaultedWorld(call)`.
- `src/Economicon.Sim/World.Tick.cs`: `Advance` refuses a faulted world before it runs anything, and wraps
  `RunTick` in `catch (Exception failure) when (TheFaultOf(tick, failure)) { throw; }`.
- `src/Economicon.Sim/World.Restore.cs`: `_fault = null` as the last statement, after every refusal, so a
  refused restore leaves the fault as it was.
- `tests/Economicon.Sim.Tests/WorldFaultTests.cs` (new, 5 tests), `tests/Economicon.Persistence.Tests/
  RestoredFaultTests.cs` + `FaultingModule.cs` (new, 4 cases).
- The eleven tests that retried a failed tick by advancing again now take a snapshot before the failure and
  restore from it first (`WorldFailedTickTests`, `WorldPublicationTests`, `WorldEntityPublicationTests`,
  `WorldAllocationTests.FailedTicks`), through a new `SavedWorldState.SnapshotOf` that copies the queue too.
- `src/Economicon.Sim/EntityCommands.cs`: one doc line corrected - the dropped records are the ones a
  *restored* world's tick records again, not the next `Advance`'s.

### Decision: the shape of the fault, the exception and the recording (T1, 2026-12-15)

**Options:**
- *One nullable record, `World.Fault`*, against *a flag plus five fields on `World`*: the record is one field
  check on the healthy path (`_fault is not null`), keeps the five values together for the serialisers
  m2-queries-watches and m2-control-api will write, and costs one allocation only on the path that is already
  throwing. A struct was rejected: two `NamespacedId`s plus a tick and two strings is far more than a field
  check to copy, and the healthy world has nothing to put in it.
- *`WorldFaultedException` exposing `Fault`*, against *an exception repeating the five values*: one object
  means the exception and the read can never disagree, which is what T8's "the run report agrees with the
  fault read" needs. The engine's existing `InvariantFailedException` / `InvariantThrewException` /
  `StoreAccessException` are all about one failure each; a faulted world is a state, not a failure, so it
  reads as a noun (`WorldFault`) with the refusal named separately (`RefusedCall`).
- *Recording in an exception filter* (`catch (Exception failure) when (TheFaultOf(tick, failure))`), against
  *a `catch` body* or *the `finally` that already knows the tick failed*: a filter runs in the first pass,
  before any inner `finally`, so `_running` still names the system that threw. A `catch` body runs after
  `RunSystem`'s `finally` has cleared `_running`, and a `finally` cannot see the exception at all. The filter
  returns false, so the original exception propagates untouched - criterion 3.
- *`engine:tick` for a step outside any system*: T1 gives both `Source` and `Module` that ID when `_running`
  is `NoSystem`; T2 refines it per engine step. Chosen over inventing per-step IDs here, because T2's tests
  are what name them.

**Sources:** the runtime's two-pass exception handling (filters run before inner `finally` blocks) was
confirmed by the test `Fault_OfAWorldWhoseSystemThrew_NamesTheTickTheSystemItsModuleAndWhatItThrew`, which
reads the system ID off the fault: it is `null` if the filter is turned into a `catch` body.

**Chosen:** all four above.

**The verdict criterion 1 asks for: no step can throw once the tick number has moved.** `RunTick` sets
`Tick = tick + 1` as its last statement; the only code that runs after it is `Advance`'s `finally`, whose
`_events.NoPublishing()` is a single field assignment and whose two drop calls are skipped because
`Tick != tick`. So `Tick == tick` in the filter means the tick really did fail, and the fault's tick is always
the tick that failed.

### Decision: does a restore have to clear the per-tick buffers too? (T5, 2026-12-15)

No, and it does not. `Advance`'s `finally` already empties the failed tick's events and entity-command records
(`_events.DropTheFailedTicksEvents`, `_entityCommands.DropTheFailedTicksRecords`) before the exception leaves
`Advance`, so a faulted world holds no half-tick buffer for `Restore` to clear. What `Restore` does clear is
the command queue, which it refills from the saved state - the queue is saved state, the buffers are not. A
successful tick's buffers are consumed within the tick, so there is nothing to clear on the healthy path
either.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: green in 51.6s (build 29.6s, fast tests 20.2s, guard scan 1.7s).
- `dotnet test tests/Economicon.Persistence.Tests --filter RestoredFaultTests`: 4 passed. With `_fault = null`
  commented out of `World.Restore`, both cases of
  `RestoreInto_AWorldWhoseTickFailed_ClearsTheFaultAndTheWorldRunsOn` fail and the refusal case still passes,
  so the test fails when the fix is reverted.
- The affected classes together (`WorldFailedTickTests`, `WorldPublicationTests`,
  `WorldEntityPublicationTests`, `WorldFaultTests`, `WorldRestoreTests`, `WorldAllocationTests`,
  `WorldOverflowTests`): 83 passed.
- Looked at it running, not only in tests: `econ run scenarios/autosave-load.json --json` - a scenario that
  loads a world from an autosave, which is the restore path this task changed - exits 0 with
  `"ticksRun":200`, `"errors":{"total":0}` and `"pass":true`. `econ` has no fault output yet; that is T8.
- The allocation test is unaffected: `World.Advance`'s filter is inner to the test's own filter, so the
  `WorldFault` is built before the counted interval starts, and the per-run restore is outside it.

**Notes for review (each line the guard scan prints)**

- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed (the declared public API)`: the task's fifth criterion
  is that the read and the exception are declared. Eleven lines, all new public members
  (`World.Fault`, `WorldFault` and its five getters, `WorldFaultedException` with `Fault`, `RefusedCall` and
  the constructor Roslynator's RCS1194 requires on a public exception type). Nothing was removed.
- `tests : test removed or renamed: Advance_AfterATickThatFailedOnTheEventCapacity_RunsTheTickAgainAndReadsItsEvents`:
  renamed to `Advance_AfterARestoreFollowingATickThatFailedOnTheEventCapacity_RunsTheTickAndReadsItsEvents`,
  because the behaviour it pins is now a restore followed by the tick, not a bare second `Advance`. It still
  proves the tick's events are read once. The other ten rewritten tests kept their names and their assertions;
  only the restore was added.

**Follow-ups**

- `WorldFault.Source` and `Module` are both `engine:tick` for a failure outside any system; T2 gives the
  engine steps their own IDs.
- `FaultingModule` in the persistence tests keeps a `bool` so its system throws only the first time: a test
  module, not sim-tier code, but worth replacing with a tick-aware throw if a later task needs two failures.

## 2026-12-15 - T2: every kind of failed tick faults the world, named where it failed

`WorldFaultSourceTests` is the kind-by-kind test: an action that threw applying a command names
`engine:apply-commands` of `engine:commands`; spawning past the world's live-ID bound names
`engine:apply-structural-changes` of `engine:entities` and no system, in the read and in the refusal message;
publishing past the event capacity names the publishing system and its pack; an invariant that reported and
one that threw name the invariant and its module while a system of the world really ran; overflow names the
system it overflowed in (three sources as cases) or the invariant that checked; and a world refused twice
still reads the first failure with its own type and message. Each test asserts the failing call still throws
its own exception type, so `InvariantFailedException` and `InvariantThrewException` reach a host unchanged.

Two changes make that true. `World.NewFault` reads the source off the failure when no system was running:
`InvariantThrewException` carries its invariant and module, and `InvariantFailedException.Failures[0].Source`
carries the invariant that reported or the system that overflowed. And `World.ApplyTheStructuralChanges` wraps
the one call site of the entity-command apply step in a filter of its own, which names that step; `TheFaultOf`
now keeps the first fault (`??=`) because the runtime runs that inner filter first.

Evidence: `GREEN in 46.2s` (build, fast tests, guard scan). Red first: the four invariant and engine-step
tests failed with `engine:tick` as both source and module; the six others passed before the change, which is
how the two paths that needed work were told from the five that already worked.

Looked at it through the CLI: a copy of the core-load scenario with the entity bound set to 8 still exits 3
and still prints and writes its one engine error, so nothing about a failing run changed shape
(`econ run --json`, 0 of 5 ticks, `errors.total` 1).

Notes:
- There is no entity-command buffer capacity to overrun: the key and command arrays grow by `Array.Resize`.
  The capacity a tick's recorded spawns can overrun is the world's live-ID bound (`EntityIdAllocator`), which
  fails inside the apply step, so one test covers both that kind and "an engine step outside any system".
- `Watches.StructuralChangeStep` and `EntitiesModule` went from private to internal so the fault and the watch
  error name the step from one place rather than two copies of the string.
- The three system-overflow cases pass without a line of engine code: an exception filter runs in the first
  pass, so `Advance`'s filter sees `_running` still set even when `RunSystem`'s catch replaced the exception
  and its `finally` is about to clear it. Measured, not assumed: the cases were red only for the invariant.

Follow-ups:
- T3's refusals of `Submit` and the snapshot calls must each assert the fault is still the first failure;
  T2 could only prove that through a refused `Advance`, because those calls do not refuse yet.
- `econ run` reports the entity-bound failure as `engine:core-load-churn` of `engine:core-load`, the last
  system that ran, where the fault now says `engine:apply-structural-changes`. T8 makes the report read the
  fault, which closes that disagreement.

## 2026-12-15 — T3: Refuse Submit and every snapshot of a faulted world

Both `Submit` overloads and all three ways to a copy of a world now refuse a faulted one with
`WorldFaultedException`, each naming the call it refused: `Submit`, `WorldSnapshot.Of`,
`WorldSnapshot.TakeAgain`, `SnapshotWriter.TrySave`. The refusal is one new public call,
`World.ThrowIfFaulted(string refusedCall)`, which every engine call that refuses now begins with.

`WorldFaultedSubmitTests` covers the command half: both overloads refused with the fault, the world's tick,
store hashes, final hash, hash trail, queue and rejected-command count unchanged, the first fault still the
world's, and a submit taken again after a restore. One case submits a payload over the world's byte limit to
prove the host is told about the fault and not about the byte format. `FaultedWorldSaveTests` covers the save
half: `Of` refused and the world unchanged, `TakeAgain` refused with the snapshot still holding the tick it
took (its stores' bytes, written marks and queue compared before and after), `TrySave` refused with no bytes
on the stream and `SavesWritten`/`SavesRefused` both left at zero, the same with every pooled copy still
unwritten, and a world restored from a snapshot taken before the failure snapshotted and submitted to again.

Evidence: `GREEN in 171.6s` (build, fast tests, guard scan) on a busy PC. Red first both times: 3 of 4 submit
tests failed before the engine change (the restore case already passed), then 4 of 5 save tests, including
`TrySave` taking a save of the broken world without a word.

Looked at it through the CLI: `econ run scenarios/autosave-load.json --json` still passes all 200 ticks with
`errors.total` 0 and its four assertions met, so the autosave path a healthy world goes through is unchanged
by the check now in front of it.

### Decision: where the fault check sits in `SnapshotWriter.TrySave` (T3, 2026-12-15)
**Options:** Before the full-pool refusal, or after it. After it, a faulted world whose pool happened to be
busy would be answered `false` with `SavesRefused` counted up, which is the writer's word for "an autosave was
skipped, carry on" - so what a host is told about a broken world would depend on how busy its writer was.
Before it, a faulted world is always the exception and the counts never move.
**Sources:** The writer's own contract (`SnapshotWriter.SavesRefused`: saves "asked for while every pooled
copy was still being written"), and the goal's acceptance that `SavesWritten` and `SavesRefused` are left as
they were.
**Chosen:** Before, with a test for the busy-pool case (`TrySave_OfAFaultedWorldWithEveryPooledCopyUnwritten_`
`IsRefusedWithTheFaultAndNotCounted`) that fails if the order is swapped.

Notes (one line each, for the guard's "Notes for review"):
- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed` - declares `World.ThrowIfFaulted`, the one call that
  refuses a faulted world; `Economicon.Sim` does not show its internals to `Economicon.Persistence`, and a
  game's or mod's own save path needs the same refusal (assumption A4).
- `test removed or renamed: Submit_BetweenTicksAfterASystemThrew_IsTaken` - renamed to
  `Submit_AfterARestoreFollowingASystemThatThrew_IsTaken` and restores first, because this goal is what makes
  a faulted world refuse a submit; it still proves the host may submit once the world is back.

Notes:
- The refused-call names are constants (`nameof(WorldSnapshot) + "." + nameof(Of)`), not interpolated: a save
  of a healthy world allocates nothing and the allocation tests of the save path stay exact.
- The fault check in the generic `Submit<TInput>` runs before the payload is written, so a faulted world with
  an over-sized payload tells the host about the fault rather than about the byte limit.
- The state fingerprint the save tests compare leaves the stores' combined hash out: taking a store's hash
  clears its written-since-its-last-hash mark, and the marks are in the fingerprint already.

Follow-ups:
- `WorldSnapshot.WriteTo` and the replay writer were not touched: they write buffers a snapshot already holds,
  and a faulted world cannot get into one. T4's sweep of the public surface confirms that.

## 2026-12-15 — T4: Refuse a session advance, and review every public member

`PlaySession.TryAdvance` refuses a faulted world as its first statement, before `ReceiveUpToATurn`, so nothing
is taken off the transport and no command is recorded: the turn for the broken tick is still waiting and a
restored session plays it. The review of every public member of `World`, `WorldSnapshot`, `SnapshotWriter`,
`SavedWorld` and `PlaySession` (below) found one more writer, `World.Entities`, whose `Allocate`, `Remove` and
`Restore` mark the entity-ID store written; all three now refuse too.

Evidence: `GREEN in 51.2s` (build, fast tests, guard scan). Red first: `TryAdvance` of a faulted world threw
with `RefusedCall` `Submit` - from `World.Submit`, *after* the turn had been taken off the session - and
`TryAdvance_AfterARestoreOfAFaultedWorld_PlaysTheTurnTheRefusalKept` failed on all four assertions, the
restored session running the tick with no commands at all. Then 3 of the 4 entity-ID tests failed. Tests:
`FaultedWorldSessionTests` (2), `WorldFaultedEntityIdsTests` (4), and
`FaultedWorldSaveTests.Constructor_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing`.

Looked at it through the CLI: `econ run scenarios/turn-order.json --json` - the session scenario, the one that
drives `TryAdvance` - still passes, 6 of 6 ticks, 10 commands submitted and 9 applied, `errors.total` 0, so the
refusal in front of the poll costs a healthy session nothing.

### The review: every public member of the five types, with its verdict

Read from each assembly's `PublicAPI.*.txt`, so nothing public is missed. "Refused" means it throws
`WorldFaultedException`; "allowed" means a faulted world still does it.

**`World`** - refused: `Advance` (T1), `Submit` and `Submit<TInput>` (T3), `Entities` (the property is a read,
but see `WorldEntityIds` below). Allowed, each because it only reads or writes something that is not world
state: `Tick`, `Seed`, `Fault`, `RunningSystem`, `StateHashNow`, `FinalStateHash`, `HashTrail`, `GetStore`
(both), `StoreCount`, `StoreHashInterval`, `HashesEveryStoreEveryTick`, `GetQueuedCommand`,
`QueuedCommandCount`, `GetRejectedCommand`, `RejectedCommandCount`, `CommandPayloadReads`, `GetCommandType`,
`CommandTypeCount`, `GetSystem`, `SystemCount`, `GetPhase`, `GetModule`, `GetSystemTime`, `TimedTickCount`,
`TimedTickCapacity`, `TimestampFrequency`, `GetInvariant`, `InvariantCount`, `CheckInterval`,
`CheckpointInterval`, `ChecksRun`, `ChecksStoreAccess`, `ChunkSize`, `GetTunable`, `TunableCount`, `Log`,
`Metrics`, `Profiler`, `EventQueueIsEmpty`, `EntityCommandBufferIsEmpty`, `GetPublication`,
`PublicationCount`, `CopyCountOf`, `GetWatchedChange`, `WatchedChangeCount`, `WatchedChangeCapacity`,
`WatchedChangesLogged` - all reads of state or diagnostics, which goal.md's *What a faulted world still does*
requires. `GetStore` hands back `IStateStore`, whose whole surface is `Id`, `Hash`, `HashCount`,
`WrittenSinceItsLastHash` and `WriteBytes` (which writes the store's bytes *out*): a host that writes a store
has cast past the interface to `TableStore`, and a fault check per `TableStore.Write` would sit in the hottest
loop in the engine. `Watch` allowed: it writes the diagnostic watch configuration, not state - nothing hashed,
saved or ticked. `Subscribe` and `Unsubscribe` allowed: goal.md requires them. `Restore` allowed: it is the
only way off a fault (T5). `ThrowIfFaulted` allowed: it *is* the refusal.

**`World.Entities` (`WorldEntityIds`)** - refused: `Allocate`, `Remove`, `Restore`, each because it calls
`EntityIdStore.MarkWritten`, so it is world state that every peer's state hash is taken over; the restore a
host must do next replaces the allocator, making an ID handed out after the fault an ID the world then calls
dead. Allowed: `LiveCount`, `MaximumLiveIds`, `ReuseCounters`, `IsAlive`, `CopyFreeSlots`,
`ReasonItIsNotAState` - all reads. Nothing in `src/` calls the three refused ones (only tests do), and
`World.Restore` refills the entity-ID store through `IStateStore.ReadBytes`, not through this facade, so the
refusal cannot block the way back.

**`WorldSnapshot`** - refused: `Of` and `TakeAgain` (T3), both of which copy the world. Allowed: `WriteTo`,
because it writes buffers the snapshot already holds and a faulted world cannot get into one (this closes T3's
follow-up); `RestoreInto`, the way off a fault; and the reads `Tick`, `Seed`, `Ids`, `GetStore`, `StoreCount`,
`GetQueuedCommand`, `QueuedCommandCount`.

**`SnapshotWriter`** - refused: the constructor, which fills its pool with `WorldSnapshot.Of` per copy, and
`TrySave` (T3), which copies the world into a pooled snapshot. The constructor is refused transitively, so its
refused call reads `WorldSnapshot.Of`; the new test pins that and fails if the check leaves `Of`. Allowed:
`WriteOneSave`, `WriteTheSaveWaiting`, `WaitForASave`, `Stop`, `Dispose`, `Progress`, `SavesWritten`,
`SavesRefused` - every one of them works on copies already taken, and a save of the last good tick is exactly
what a host needs while the world is broken.

**`SavedWorld`** - nothing refused. `ReadFrom` reads a file, `RestoreInto` is the way off a fault, and
`Tick`, `Seed`, `Ids`, `StoreCount`, `GetQueuedCommand`, `QueuedCommandCount` and `Summary` are reads of the
save, not of the world.

**`PlaySession`** - refused: `TryAdvance` (this task). Allowed: `Submit`, because it writes no world state -
it sends a command message to the ordering peer and bumps that slot's sequence, and the turn carrying it only
reaches the world through `TryAdvance`, which refuses; a peer whose world broke must still be able to pass its
commands on so the other peers' turns are not held up. Allowed reads: `Tick`, `SlotCount`, `TurnDelay`,
`RecordsCommands`, `LastGatheredTurnTick`, `WaitingOnTurnForTick`, `NextSequenceFor`. `PlaySessionBuilder` is
not one of the five types, but it builds the session: allowed, because building reads the world's tick and
writes nothing of it, and a host must be able to build a session for a world it is about to restore.

Chose `Entities.Allocate` over `WorldEntityIds.Allocate` for the refused-call names: a host reads back the
call it wrote, `world.Entities.Allocate()`, and the facade type's name appears nowhere in its code.

Notes (one line each, for the guard's "Notes for review"): this task added none; the three notes the check
still lists are T2's and T3's, with their reasons in those entries.

Notes:
- The refused-call names stay compile-time constants (`nameof(World.Entities) + "." + nameof(Allocate)`), so a
  healthy world's allocations and the core-load allocation tests are untouched.
- `WorldEntityIds` now holds the `World` that made it, passed as `this` from the world's constructor. It is
  stored and never used there, so nothing reads a half-built world.
- The session test's state fingerprint leaves `FinalStateHash` out: its world faults on its first tick, so it
  has closed no hash tick and that read throws by design. The hash trail covers what it does hold.

Follow-ups:
- A host that casts a store from `GetStore` to `TableStore` can still write a faulted world's rows. Refusing
  that would put a fault check in the per-write path, which the performance rule forbids; the store access
  checks already refuse a write from outside a declared writer. Worth a line in the fault documentation T6
  writes.

## 2026-12-15 — T6: Every read of a faulted world answers, and the docs say what it shows

The refusals T1 to T5 put in are all in front of calls that would run a world on; nothing was in front of a
read. This task proves that, read by read, and writes down what each read shows once a tick has failed.

**Tests** (`tests/Economicon.Sim.Tests/WorldFaultedReadsTests.cs`, seven, all new): the world is a ledger
module whose Update system writes the ledger and then throws on tick 2, a places module with a publication and
a tunables module, with one command the failed tick refused and one queued for the tick it never reached.

- `Reads_OfAFaultedWorld_EachAnswerAndShowWhatTheFailedTickLeft`: `Tick`, the ledger through `GetStore` with
  its bytes and its hash, `StoreCount`/`GetStore(int)`, `StateHashNow` (not the last finished tick's hash),
  the schedule with its phases and modules, `TimedTickCount` and `GetSystemTime`, the queued and the refused
  commands, the tunables, the publication list, `CopyCountOf` and the rows the last finished tick handed the
  reader - all in one test, because a host reading one of them reads the rest in the same breath.
- `Log_OfAFaultedWorld_HoldsTheFailedTicksLinesAndStillFlushes`: the flushed log holds, in order, each tick's
  system line and both of the failed tick's - the engine's line about the command it refused and the system's
  own line before it threw.
- `Profiler_OfAFaultedWorld_HoldsTheClosedZoneOfTheSystemThatThrew`,
  `Metrics_OfAFaultedWorld_HoldASampleOfEveryFinishedTickAndNoneOfTheFailedOne` (see A5),
  `HashTrail_OfAFaultedWorld_EndsAtTheLastFinishedTickWhoseHashFinalStateHashGives`,
  `Subscribe_OfAFaultedWorld_IsTakenAndHandsOverNothingUntilARestoredWorldTicks`,
  `Unsubscribe_OfAFaultedWorld_IsTakenAndTheNextTickOfARestoredWorldHandsOverNothing`.

**No engine behavior changed.** Every criterion but the documentation one held already; the tests are what
pins it. The only engine edits are XML docs and one comment:

- `World.Fault.cs`, the file's summary: the paragraph that says only the calls that would run a world on are
  refused, that every read answers and shows the partial state of the failed tick, and that a host which casts
  a store from `GetStore` to its own type can still write its rows (T4's follow-up: a check per row is what the
  performance rule forbids).
- `World.Tick` (the tick that failed stays the next tick), `GetStore(NamespacedId)` (the partial state),
  `HashTrail` (a failed tick records nothing, so the trail ends at the last finished tick), `FinalStateHash`
  (the last finished tick's hash) and `StateHashNow` (the partial state), the two refused-command reads (the
  refusals are the failed tick's own), `QueuedCommandCount` (the ticks the failed one never reached) and
  `Subscribe` (taken, and hands over nothing until a restored world ticks).
- `PublishStep.Run`: the comment said `World.Advance` runs a failed tick over again. It does not any more; the
  reason the step copies everything before handing anything over is unchanged, so the comment now gives it as
  the restore that runs that tick's number again.

`Advance`'s own `<exception cref="WorldFaultedException">` and the failed tick's `finally` comment already said
the world is faulted and refuses to run on (T1), so criterion 5's second half needed nothing.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 29.7s (build 7.6s, fast tests 20.0s, guard
scan 2.0s). The three notes it lists are T2's and T3's, with their reasons in those entries; this task added
none.

**Looked at:** `econ run scenarios/diag-load.json --json --snapshot` then `econ inspect <snapshot> --json`,
which prints each store with its bytes and its hash - the same `IStateStore` reads the test makes of a faulted
world. The CLI has no view of a fault itself yet; that is T8, which makes the run report agree with the fault
read.

Chose one test over seven separate worlds for the reads: a host that reads a broken world reads its state, its
schedule, its commands and its publications together, and one `Assert.Multiple` reports every read that stopped
answering rather than the first.

Named `PostingsModule.Module` (it had the ID inline) so the test asserts on the module the schedule lists
against the module's own constant.

Follow-ups:
- `scripts/check.ps1` failed once on `NoTestFileButTheSampleDataPacksOwn_NamesOne` taking 3.4s of its 3s
  budget, then passed on the next run with the same code. Nothing in this task touches it; if it fails again on
  a busy machine it wants either less work or `[Category("Slow")]`.

## 2026-12-15 — T7: Prove the fault is not state, costs no allocation and holds core-load's baseline

Nothing in the engine changed: this task is three test files and nothing else (`git diff --stat HEAD~3..HEAD`:
305 lines, all under `tests/`). What T1 to T5 built had to be shown to cost a world nothing once it has broken
once - no state kept, no garbage, no slowdown - and each of the five criteria now has a test or a measurement.

**Two broken worlds report the same fault on any thread count**
(`tests/Economicon.Sim.Tests/WorldFaultDeterminismTests.cs`, four cases:
`Fault_OfTwoWorldsWhoseSystemThrewTheSameWay_NamesTheSameTickSourceModuleAndError` at 1 and 8 threads, with
the throw from the system itself and from a chunk job). A world of `FieldsModule(256)` (16 chunks at chunk
size 16, so the scheduler really has work to hand out) plus a system that throws on tick 3. The fault's tick,
source, module, error type and message are read into a record and compared three ways: the eight-thread run
against the one-thread run, a second identical run against the first, and both against the literal expected
fault. The chunk cases are the ones with something to prove - several chunks can throw at once - and
`ChunkCall` rethrows the lowest-numbered chunk's exception through `ExceptionDispatchInfo`, so the fault is
the same however the chunks were spread over the workers.

**A restored world is indistinguishable from one that never broke**
(`tests/Economicon.Persistence.Tests/FaultedWorldDeterminismTests.cs`, four cases at 1 and 8 threads).
`Advance_AfterRestoringAWorldThatFaulted_HashesEveryTickLikeAWorldThatNeverFailed`: a world of
`CoreLoadModule(16, 4, 256)` and `FaultingModule` is advanced to tick 6, snapshotted, broken, restored, and
run ten more ticks; every hash trail entry of those ten ticks (one per store per tick) and `StateHashNow`
equal those of a world built the same way that never broke, and of the same run at one thread.
`BytesOf_AWorldRestoredAfterAFault_AreTheBytesOfAWorldThatNeverFailed` is criterion 3: the snapshot bytes
taken before the failure, and the snapshot bytes of the world after the restore, are byte-identical to a
never-failed world's - so no store, state hash, snapshot, save or queued command carries the fault (the
command queue is in those bytes; `World.Restore` clears and refills it from the snapshot). The restored
world's bytes have to be taken after the restore, because T3 makes a snapshot of a faulted world refuse.

**Ticks after a fault and a restore allocate nothing**
(`tests/Economicon.Sim.Tests/WorldAllocationTests.cs`,
`Advance_OfAWorldFaultedOnceAndRestoredAfterWarmUp_AllocatesNothing`, 1 and 8 threads): a world whose system
throws the first time it runs tick 0 and never again is broken, restored from a state saved before the throw,
then warmed up 100 ticks and measured over 500 - exactly 0 bytes, with the tick count and the store's hash
count asserted afterwards so a skipped tick cannot pass as a quiet one. The existing zero-allocation tests are
unchanged and green in the check below.

Each of the three was checked for non-vacuity by breaking the code it covers and reverting: the fault's source
read (`World.Fault.cs`, `var running = NoSystem`) failed all four determinism cases; the restore's
`store.ReadBytes` failed all four restored-world cases; a `new object()` per tick failed both allocation
cases.

**core-load against its baseline** (criterion 5; `econ bench engine --json`, Release build of the CLI, inside
the agent job). Machine: AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors, allowed
processors 16-31 (mask 0xFFFF0000). Baseline `engine:core-load`: median 2,056,900 ns, 99th percentile
2,253,500 ns, maximum 2,424,100 ns. No baseline was re-recorded.

| run | median | 99th percentile | maximum | hitches | allocated |
|-----|--------|-----------------|---------|---------|-----------|
| 1 (15:41Z) | 1,684,400 ns (-18.1 %) | 1,937,900 ns (-14.0 %) | 2,083,000 ns | 0 | 0 bytes |
| 2 (15:49Z) | 2,260,400 ns (+9.9 %) | 2,973,600 ns (+32.0 %) | 3,207,200 ns | 0 | 0 bytes |

`engine:core-load` passes in both runs: it is inside the bench's median tolerance (110 % of baseline) both
times, and inside the 99th percentile tolerance (125 %) in the quiet run. The bench treats a time beyond
those tolerances as a line for a reader and not a failure by design, because background load alone moves the
99th percentile about 15 % on this PC (`ScenarioJudgement.cs:22-29`); run 2 was the loaded run. The final
state hash and all six store hashes of core-load are identical in the two runs
(`0x6CF0D71E08FB928E`), which is the same-result check the scenario carries.

The suite as a whole reported 27 passed / 11 failed in run 1 and 28 / 10 in run 2, and the failing sets are
not the same set: `engine:content-read` (+54 % median) and `engine:jobs-load-1-thread` (+80 %) fail only in
run 2, `engine:command-load`, `engine:core-load-in-session`, `engine:core-load-run-report` and
`engine:core-load-replay` only in run 1. Every failure is a 99th-percentile or maximum budget, or an
added-cost comparison against a scenario measured in the same run, and the hitch counts (up to 31 in a run)
say what moved them. None of them is `engine:core-load`, which is the scenario goal.md's *Performance*
section names, and none allocated a byte. Telling a real slowdown from the owner's games needs the paired
mode (`econ bench engine --against main`), which measures both builds alternately; see the follow-up.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 43.2s (build 12.5s, fast tests 27.9s, guard
scan 2.8s). Its three notes are T2's and T3's, with their reasons in those entries; this task added none.

**Looked at:** `econ bench engine --json` twice, reading `engine:core-load`'s own entry - its median, 99th
percentile, maximum, hitch count, allocated bytes against bytes allowed, the stored baseline and the lines
against it, and its final state hash and per-store hashes. That report is the CLI view of criterion 5 and of
the world's state after 1,000 benchmark ticks.

Chose the public `CoreLoadModule` beside `FaultingModule` for the restored-world tests over a hand-written
module: the thread-count dimension is only real when systems hand work to the scheduler, and core-load is the
engine's own scenario for that.

Follow-ups:
- The engine suite fails 10 to 11 scenarios on their 99th-percentile and maximum budgets on this PC under
  load, with a different set each run. Nothing in this goal touches most of them. A paired run
  (`econ bench engine --against main`, 12 pairs over the whole suite, roughly 45 minutes) is the designed way
  to tell a slowdown from the load; worth doing once when the PC is quiet, not per task.
- `econ bench` exits 0 on a run with failed scenarios; only the paired mode uses the exit codes design
  section 9 lists. Worth a look when the bench verb is next touched.

## 2026-12-15 — T8: The run report and the world agree on the fault, and a faulted world is kept nowhere

**What changed.** `ScenarioRun.TheErrorOf` now reads the error off `World.Fault` instead of rebuilding it from
the log's current system plus a system-to-module scan. The two disagreed: a tick that failed in an engine step
(the entity bound, the event capacity, a broken rule) faulted the world naming `engine:apply-structural-changes`
of `engine:entities`, while the report named whichever module's system the log had last entered -
`testmod:orders` of `testmod:workbench` in the red test. The old `ModuleOf` scan and the separate
`InvariantThrewException` branch are deleted: the world's own `NewFault` already names a broken rule's
invariant and its module, which `RunInvariantTests` proves by passing unedited.

A run asked to keep a snapshot of a world that faulted now keeps none and says why (questions.md, A1). Before,
`Finish` called `WorldSnapshot.Of(_world)`, which a faulted world refuses, so a `WorldFaultedException` escaped
`Program.Run` instead of the verb exiting 3 with its report. `ScenarioRun.KeptSnapshot` is null when the world
faulted, the snapshot write is gated on it, and `report.json` gained a tail `snapshot` object
(`{ "file", "why" }`, `RunReport.Snapshot.cs`) that names the file the run left or the reason there is none.
`RunCommand.Say` and the `--json` answer read `KeptSnapshot`, so the text, the JSON and the folder agree.
`docs/formats/report-file.md` documents the new section and the faulted case.

Test-only: `ThrowingModule.BreakingSystem` now throws once rather than on every visit to its tick, so a world
restored from before the failure can run that tick again (`ModFaultTests`); `ModWorld` takes an `alsoLoading`
module so a test can load a breaking module beside the mod's own the way a mod is loaded.

**Decisions.**
- Chose a tail `snapshot` object over moving the head's `run.snapshot` field: the head is written before the
  first tick, when nothing knows whether the run will fault, and two `RunSnapshotTests` assert it says what was
  asked for. The tail section is what the run actually left, which is the `bundle` section's precedent.
- `TheErrorOf` keeps a fallback for a failure with no fault on the world - the session's own gather, record and
  apply around the tick, where a replay the disk would not take leaves the world untouched. It names the tick
  and the message and no system. No test covers it: nothing in the repo reaches it, and faking it would mean a
  broken session rather than a broken world (boundary, not completeness).
- `--snapshot` on a run whose rule broke now also keeps no snapshot, because a broken rule faults the world
  too. No test combines the two; the invariant path's own tests (exit code, report, failure bundle) are
  unchanged and pass unedited.

**Every caller of `Advance`, checked for a catch that runs on after a failure (criterion 4).**

| Caller | Catches? | Verdict |
|--------|----------|---------|
| `ScenarioRun.AdvanceTick` (`ScenarioRun.cs`) | yes, `catch (Exception)` at the host boundary | Safe: records the error, flushes the watches and the log, returns false and never advances again. This is the caller criterion 1 fixed. |
| CLI load scenarios: `AutosaveLoad.cs:131,135,304,378`, `CoreLoadWorlds.cs:154`, `EngineSuite.CommandLoad.cs:88,159`, `EngineSuite.CoreLoad.cs:84,119`, `EngineSuite.CoreLoadInvariants.cs:107,182`, `EngineSuite.cs:309`, `EngineSuite.EntityLoad.cs:80,91`, `EngineSuite.PublishLoad.cs:139,151`, `EngineSuite.ScheduleLoad.cs:91`, `EngineSuite.WatchLoad.cs:118`, `SnapshotQueryLoad.cs:134` | no catch at all (`grep -n "catch"` finds none; the one hit in `AutosaveLoad.cs` is the word in a doc comment) | Safe: a failure leaves the measured body and reaches the bench host. |
| `ReplayedRun.cs:353` | no catch | Safe: the failure leaves `Replay` to its caller. |
| `PlaySession.cs:221` | no catch | Safe: `TryAdvance` lets the failure out, and T4 made a later advance of a faulted session refuse. |
| Bench hosts: `BenchCommand.Measured` (`BenchCommand.cs:296-307`) | yes, `catch (Exception)`, documented as the verb's own boundary | Safe: it abandons that scenario and prints it; each scenario builds its own world (`ACoreLoadWorldFilledToSize`), so no faulted world is ever advanced again. If one were reused, its first `Advance` would be refused loudly naming the fault. |
| `testmods/TestMod/NightShiftBenchmark.cs:147,158` | no catch | Safe: BenchmarkDotNet's own boundary ends the run. |

No caller advances a world again after a tick failed. The one caller that catches and continues the process -
`BenchCommand.Measured` - continues with a fresh world, not the broken one.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 47.2s (build 24.1s, fast tests 20.8s, guard
scan 2.3s). Its three notes are T2's and T3's, with their reasons in those entries; this task added none.
New tests: `RunFaultTests` (4) -
`Run_OfAScenarioWhoseSystemThrows_ReportsTheTickSystemAndModuleTheWorldsFaultNames`,
`Run_OfAScenarioWhoseTickOverranTheEntityBound_ReportsTheEngineStepTheWorldsFaultNames`,
`Run_WithTheSnapshotOption_OfAScenarioWhoseSystemThrows_ExitsThree_AndKeptNoSnapshot`,
`Run_WithTheSnapshotOption_OfAScenarioThatHeld_ReportsTheSnapshotItKept`; `ModFaultTests` (3) - the mod's
world faulting on its loaded system, `Advance` refused naming `failmod:breaking` of `failmod:mod`, and a
restore from before the failure running the tick on and writing the mod's stores. Unedited and green:
`RunSnapshotTests`, `RunInvariantTests`, `RunReportTests` (42 passed).

**Looked at.** The shipped module catalog has no module that throws on purpose, but it has one that can
overrun the entity bound: `engine:core-load` spawns 100,000 entities, so a copy of `scenarios/core-load.json`
with `maximumEntities` 16 faults the real world through the real verb. `econ run` on it printed
`Ran 'engine:core-load': 0 of 5 ticks of 13 systems, seed 1. Fail.` then
`Engine error at tick 0 in system 'engine:apply-structural-changes' of module 'engine:entities': Entity ID
allocator holds at most 16 live IDs at once...`, and exited 3 - with `--snapshot`, and no
`World kept as ...` line. Its folder held `commands.ecmd`, `failure.ebun`, `log.jsonl`, `replay.erpl` and
`report.json` and **no `world.snapshot`**; the report's `errors[0]` was
`{ tick 0, system "engine:apply-structural-changes", module "engine:entities", <the allocator's message> }`,
the same tick, step and module the world's own fault names, and its tail
`snapshot` was `{ "file": null, "why": "The world faulted on tick 0 in 'engine:apply-structural-changes', so
there was no world to keep" }`. The same verb on `scenarios/diag-load.json --snapshot` printed
`World kept as world.snapshot`, reported `snapshot: { "file": "world.snapshot", "why": null }`, and
`econ inspect <that file> --json` answered on it (tick 10, one store, `engine:entity-ids`
`0x26F2A1148CF52011`). The scratch scenario and both run folders were under `tmp/` and are deleted.

Follow-ups:
- No shipped module throws on purpose or breaks a rule, so the only fault an `econ run` of a published
  scenario can reach is an engine bound. A scenario that means to fail would make the faulted paths
  demonstrable without a hand-edited file; worth one if a later goal needs it.

## 2026-12-15 — Adversary round 1

**Verdict: FIX FIRST.** One finding, one risk the adversary itself filed as out of scope, seven notes.
Its own `check.ps1 -Full` came back GREEN in 712.3s with the same three notes; a first run of it was red on
`Economicon.Cli.Tests.SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`
(slowest query 116.6 ms against a 100 ms budget), a test this goal does not touch (last changed by `56411cb9`
on `goal/m2-queries-watches`) that passed twice in isolation in Release - a load-sensitive flake of the busy
PC, not this goal's. The gate on this head in this session was GREEN in 796.3s.

**Finding 1 (untested, accepted as task T9).** `src/Economicon.Session/PlaySession.cs:197` - goal.md's *Done
when* item that `PlaySession.TryAdvance` is "refused before it takes a turn off the session or records a
command" is not pinned. The adversary moved `_world.ThrowIfFaulted(nameof(TryAdvance))` to after
`ReceiveUpToATurn()` and `tests/Economicon.Session.Tests` stayed green, 66 passed, both `FaultedWorldSessionTests`
tests included: the existing assertions pass either way, because `WaitingOnTurnForTick` already names the
failing tick from the earlier refused poll and `_turnByteCount` keeps the turn inside the same session. The
file's own doc comment claims "before it has taken the turn off the transport" and nothing checks it. Its
probe (`TryAdvance_OfAFaultedWorld_LeavesTheTurnOnTheTransport`, asserting `Plays.TurnsSentTo(held)` still has
the one turn) fails under the mutation and passes on this head. The shipped code is correct; only the test is
missing. T9 adds it.

**Risk the adversary filed as a follow-up, not a finding, and we agree.** A session whose world faults inside
its own `TryAdvance` cannot be resumed after a restore: the turn for that tick is already consumed and the
ordering peer will not gather it again (`LastGatheredTurnTick == tick`), so every later poll returns false.
Proven in its worktree with a loopback one-player session and `FaultingModule(2)`. Nothing in the repo reaches
it (`econ run` keeps no snapshot of a faulted world and never restores one into a session), and goal.md puts
multi-peer recovery out of scope. A follow-up, not a task - but it means "restore and carry on" is not yet
true at the session layer, which the next session goal should close.

Follow-ups from round 1's notes (none block; none is worth a task of this goal):
- `report.json`'s head still says `"run": { "snapshot": "world.snapshot" }` on a faulted run where the tail
  says `"snapshot": { "file": null, ... }`. The split is documented (`docs/formats/report-file.md:19,149,166`)
  and decided in T8, but a reader of the head alone is told about a file that is not there.
- `econ run --json` answers `"snapshot": null` with no `why`; the reason is only in `report.json`.
- The public `WorldFaultedException(string, Exception?)` constructor (RCS1194 requires it) leaves `Fault` null
  and `RefusedCall` empty, so a host that catches the type must null-check `Fault` even though every engine
  throw sets it.
- `WorldFault.Cause` is internal: the thrown exception's inner exception still carries the original, but
  `World.Fault` alone gives a tool outside the assembly no stack trace. Worth opening when the control API
  needs it.
- A watch that throws in `_watches?.AfterSystem(order, tick)` is named `engine:tick` for both source and
  module rather than the watch step; T1's accepted fallback.
- `WorldFault.ErrorMessage` carries framework exception text, which the CLR localizes, so `report.json`'s
  error text differs on a non-English machine. Not state, not hashed, so no run diverges; a cross-machine
  report comparison would.
- `SnapshotQueryCostTests`' budget asserts the slowest of N queries under 100 ms, which a busy PC can miss.
  Pre-existing and untouched here; worth a median or a `[Category("Slow")]` when that goal's area is next open.

**CI on the round-1 head (`f0469c6f`), run 49594467821: failure, and not this goal's.** The windows job's
`-Full` went red on `Economicon.Quality.Tests.PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
which runs the gate nested inside the gate and asserts it exits 0 once the public-API edit is reverted. It
exited 1 because a different test failed inside that nested run:
`Economicon.Render.Tests.PictureWriteTests.Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread`
("the picture was written, so the frames measured nothing", `PicturesWritten` 1 against an expected 0) - a
timing-sensitive render test racing a picture write on a loaded hosted runner. This goal touches no file under
`Economicon.Render` (`git diff <merge-base>..HEAD --name-only | grep -i render` is empty) and the same gate is
GREEN twice locally on this head (796.3s here, 712.3s in the adversary's worktree). `compare-trails` then
failed only because the windows job never produced its trail. Re-run on the next head; a repeat makes it a
task. Follow-up: that render test is a flake under nested-gate load and wants either a quieter measurement or
`[Category("Slow")]`, in a goal that owns that area.

## 2026-12-15 — T9: pin that a faulted session's refusal takes nothing off the transport

Extended `TryAdvance_OfAFaultedWorld_IsRefusedWithTheFaultAndLeavesTheTurnWaiting`
(`tests/Economicon.Session.Tests/FaultedWorldSessionTests.cs:46`) with the assertion its own name promised and
nothing checked: after the refused poll, the world's failing `Advance` and the refused `TryAdvance`,
`Plays.TurnsSentTo(play.Held)` is still exactly `["turn for tick 0 with 1 commands in 49 bytes"]` — the one
turn the ordering peer gathered for the failing tick, unread on the transport. `FaultedPlay` exposes its
`HeldTransport` as `Held` for it. The test's other assertions (the fault read, `TheStateOf(play.World)` for
tick, stores, trail and queued commands, `RecordedCommandCount` zero, `WaitingOnTurnForTick`) are untouched,
so the *Done when* claim — refused before it takes a turn off the session or records a command — is now
pinned whole in one test.

Chose extending that test over a second one beside it: the arrangement (`FaultedPlay`) and the behavior are
the same single refusal, and a new test would have been a near-duplicate of it (tests rule).

**Evidence.** `dotnet test tests/Economicon.Session.Tests`: 66 passed. `scripts/check.ps1` GREEN in 31.1s,
with the same three pre-existing notes and none added by this change.

**The mutation, run both ways.** With `_world.ThrowIfFaulted(nameof(TryAdvance))` moved below
`ReceiveUpToATurn()` in `src/Economicon.Session/PlaySession.cs:197`, the suite is red on exactly this test and
nothing else — `Failed: 1, Passed: 65`, `Expected is <System.String[1]>, actual is <System.String[0]>`: the
poll had taken the turn off the transport before it refused. With the throw back where it is, `Passed: 66`.
That closes the round-1 finding: before this test the same mutation left all 66 green.

**Looked at.** The mutation run is the look: it shows the turn count on the wire going from one to zero the
moment the refusal moves after the receive, which is the behavior goal.md names and the only thing a
session's caller can observe about it. The faulted world's CLI-visible side (`econ run`, `report.json`) was
looked at in T8 and is unchanged here; `econ run` never restores a faulted world into a session, so this path
has no CLI surface of its own.

No follow-ups beyond those already listed under round 1.

## 2026-12-15 — Adversary round 2

**Verdict: SHIP.** No findings. Round 2 confirmed round 1's one finding is closed and swept nothing new, as the
round-2 rule says. Its own fast check came back GREEN in 35.4s with the same three pre-existing notes and none
added since round 1.

**The fix holds, proven both ways.** In its own detached worktree the adversary ran
`tests/Economicon.Session.Tests` unmodified (`Failed: 0, Passed: 66`), applied round 1's exact mutation —
`_world.ThrowIfFaulted(nameof(TryAdvance))` moved below `ReceiveUpToATurn()` in `src/Economicon.Session/PlaySession.cs` —
and got `Failed: 1, Passed: 65`, the one failure being
`TryAdvance_OfAFaultedWorld_IsRefusedWithTheFaultAndLeavesTheTurnWaiting` and the only failing assertion the new
line 49 (`Expected is <System.String[1]>, actual is <System.String[0]>`); reverting the mutation gave
`Passed: 66` again. The counts match T9's progress entry exactly, and no other test moved, so the assertion is
specific rather than a blanket trip-wire. It also checked the assertion is not vacuous: `Plays.TurnsSentTo`
drains the transport through `TryReceive` and `HeldTransport.HoldsTheTurn` is already `false` by then, so the
line really reads whether the session left the turn unread.

**The "records a command" half is pinned too.** A stronger mutation of its own — the throw moved all the way
down to just before `_world.Advance()`, past `SubmitTheTurn` and `RecordTheCommandsOf` — turns both
faulted-world tests red (`Failed: 2, Passed: 64`): `RefusedCall` comes back `"Submit"` because the world
refuses the submission itself, and the restore test loses the turn it kept. So the whole *Done when* claim,
refused before it takes a turn off the session **or** records a command, is covered.

**Nothing was weakened to get there.** `git diff f0469c6f..HEAD -- tests/` is additions only (one assertion, the
`TheTurnOfTheFailingTick` helper, the `Held` accessor, a reworded comment); every earlier assertion of that test
survives, no test was removed, skipped, loosened or renamed, and the diff adds no suppression, budget change or
re-recorded baseline. No source file changed since round 1, which is what round 1 asked for — it said the
shipped code was already correct and only the test was missing. status.md reads as the owner layer requires.

Round 2's own non-blocking notes, added to the follow-up list:
- Its first (cold-worktree) `check.ps1` was red on
  `Economicon.Quality.Tests.SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` at 4.3s against the
  3s fast-test budget; the test comes from `0c454aec`, already on `main`, and is not in this goal's diff. The
  immediate re-run was green. Cold-build and load sensitivity outside this goal, like the two flakes round 1 saw.
- `TheTurnOfFailingTick`'s expected line hard-codes `49 bytes`, so a peer wire-format change fails here first and
  may read as unrelated. That literal is also what catches a partially read turn, so it stays.
- Commit `7eb95f28`'s message says "second review round" while the `**Now:**` line it wrote still says the goal is
  in final review. Both true; not a finding.

## 2026-12-15 — The finishing gate's first run, and the render timing flake under it

`scripts/check.ps1 -Full` on the round-2 head (`4b03029d`) came back RED in 735.9s on one test,
`Economicon.Render.Tests.FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
("Expected: greater than 112.0072d But was: 27.9022d"), and nothing else; build and guard scan were fine and the
three notes were the usual ones. Not this goal's: the test is `[Category("Slow")]` from `m4-render-core`, last
touched by `27cd0349`, which is on `main`, and this goal's diff against the merge base touches no file under
`Economicon.Render` at all.

It is a load flake of the busy PC. The test asserts a GPU-heavy frame's frame time is at least 8 times the CPU
time it took to submit it; under the gate's parallel load the submit measured about 3.5 ms (112 / 8) against a
27.9 ms frame, so the CPU side was inflated far more than the GPU side and the factor collapsed to 3.5. Run
twice in isolation in Release on this head it passes, printing
`300 sprites over 1024x1024: frame 2.585 ms, CPU to submit 0.104 ms` — a factor of 25, three times the bar.
This is the third such test in two days (round 1 saw the picture-write allocation test redden CI and round 2
the sample-pack naming test redden a cold check), all of them timing-sensitive and outside this goal.

The gate was re-run on the same head for the green the skill asks for; the result is in the finishing entry
below. Follow-up, in a goal that owns the render area: this test's bar is a ratio between two measurements the
PC's load moves by different amounts, so it needs either the quieter measurement that goal's T5 used or a
median over several frames.

## 2026-12-15 — CI on 9939d9ba: the macOS gate's snapshot query budget, again

`gh run view 49608710414`: `check (windows-latest)`, `check (ubuntu-latest)` and `native-aot` green;
`check (macos-latest)` **RED in 2,289.3s** on one test,
`Economicon.Cli.Tests.SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`
("Expected: less than 100.0d But was: 233.6012d"); build 138.1s and the guard scan fine, one note (the
PublicAPI line this goal adds). `compare-trails` then failed only because macOS produced no trail
("Expected 4 trail files, 3 arrived"); the three that did arrive — linux-x64, linux-x64-aot, windows-x64 —
are byte-identical, sha256 `D7589B6F…6EF4`, so determinism is unaffected.

Not this goal's, and the same flake adversary round 1 already called out on this branch (it reddened the
adversary's own first `-Full` run and passed twice in isolation in Release):

- the test is not in this goal's diff; it was last changed by `56411cb9`, and macOS passed it at that very
  commit on main (`gh run view 49519150707`, `check (macos-latest)` GREEN in 1,695.6s);
- this goal's diff touches no part of what the test measures. The measured loop is the query of a snapshot
  file on disk; the world it reads into is built once outside the measurement. The only changed code it could
  reach is a nullable-field check in `WorldSnapshot.Of`, which cannot cost 130 ms;
- the macOS runner was plainly slower this time: 2,289.3s against 1,695.6s for the same gate on main, 35 %
  slower overall before any test ran. main's own most recent run (`49558977586`) had its macOS gate
  **cancelled** outright, with `compare-trails` failing the same way, so that leg is chronically slow here.

`gh run rerun` is outside the gh commands an agent may run, so this head cannot be re-run in place; the next
docs commit starts a fresh run, which is what this session watches. The budget was not loosened and no test
was touched. Follow-up, already listed in the summary: `SnapshotQueryCostTests` wants a median rather than
the slowest of nine, in a goal that owns the query area.

## 2026-12-15 — CI on 51a1104d: the macOS gate fails again, on a different pre-existing timing test

`gh run view 49618577279` (head `51a1104d`): `check (windows-latest)`, `check (ubuntu-latest)` and
`native-aot` green; `check (macos-latest)` **RED in 2,214.5s**, `compare-trails` failing after it only for the
missing macOS trail. The failing test this time is not the snapshot query budget but
`Economicon.Content.Tests.DefSetFuzzTests.Of_AnyDefFileAtAll_BindsItOrReportsEveryFaultWithPackFileAndLine`
(CsCheck, seed `4GV8rTh-D273`): "the load took 00:00:01.2400740" on a 226-byte file, against the test's
`PerCase = TimeSpan.FromSeconds(1)`.

That makes two runs of this branch's head in a row where the macOS leg went red on a *different*
load-sensitive timing test from earlier work, while every other leg stayed green:

- `DefSetFuzzTests.cs` was last touched on 2026-12-10 by `5057a9c4`, is not in this goal's diff, and its own
  comment already records a case taking 1.44 s under another build on a 719-byte file — it was known to be
  load-sensitive when it was written;
- `SnapshotQueryCostTests` (the previous run's failure) is likewise outside this goal's diff and passed on
  macOS at the very commit that last changed it;
- the macOS gate takes 2,071–2,289 s per run here against 1,695.6 s for the same gate on main, and main's own
  most recent macOS leg was cancelled outright;
- nothing in this goal's diff is on either test's measured path, and the three hash trails that do arrive are
  byte-identical, so determinism is unaffected.

Decision: this is not a failure of this goal's work, and nothing here may be loosened — a budget or baseline
is the owner's (CLAUDE.md, workflow doc). `gh run rerun` is outside the gh commands an agent may run, so the
macOS leg cannot be re-run from this session. Per the finish-goal skill after a second review round, no task
is added: the summary carries it to the owner as the one thing that **needs owner** before he merges, with a
follow-up that the macOS leg's timing tests want a median or the slow category in a goal that owns them.
