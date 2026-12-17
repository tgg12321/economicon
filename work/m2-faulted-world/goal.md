# A world whose tick failed stops: it refuses further ticks, orders and saves until it is restored, and still answers every question about the failure

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-14, drafted by Claude under the owner's approval that day of the 2026-12-13 engine audit's
  finding 2: when a tick fails partway, the world is marked faulted; a faulted world refuses ordinary ticks and
  saves/snapshots until it is restored from a save or snapshot; reads and diagnostics that help debug the
  failure still work. The owner's decision supersedes the out-of-scope notes on this in
  `m2-invariants-bundles` (see *Decisions already made*); no choice here clears the owner's bar, so *Owner
  decides* holds the guardrails only
- **Repo:** economicon

## For the owner
**Name:** A broken world stops instead of going on
**Summary:** When a step of the game fails partway, the world now stops and says so instead of carrying on half-done. It refuses to run on or be saved until you load a save, and everything about the failure can still be looked at.
**You'll get:**
- A failed step can never be run twice or saved half-done
- A clear message naming where it failed, every time you try
- Loading a save makes the world healthy again
- All the usual looking around still works after a failure

## Why
The 2026-12-13 audit (finding 2) showed that a tick that throws partway leaves the world in a state no tick
produced: the systems that ran have written their stores, the tick number has not moved, `WorldSnapshot.Of`
accepts the world, and calling `Advance` again runs the tick over on top of its own partial writes, so its
commands and writes apply twice. `src/Economicon.Sim/World.Tick.cs` says so in a comment ("nothing short of a
snapshot takes a failed tick's writes back"), and `tests/Economicon.Sim.Tests/WorldFailedTickTests.cs` even
tests that a retry runs. A save or snapshot taken then holds a state no replay can reach, and a retry hides the
first failure behind a second, different one.

The owner decided on 2026-12-14 that such a world is marked faulted: it refuses ordinary ticks and
saves/snapshots until it is restored from a save or snapshot, and the reads that help debug the failure keep
working. The design doc has no failed-tick policy (it only rules out rollback for netcode), so this departs
from nothing in it.

## Done when
Everything this goal uses is on `main` except `m2-invariants-bundles`, which must merge first (see
*Dependencies and blocked work*). No item is worked until it has.
- [ ] **A failed tick faults the world.** Any exception that leaves `World.Advance` after the tick began (a
      system's, an action's or command's, an entity-command or event capacity failure, an invariant failure or
      an invariant that threw from `m2-invariants-bundles`, a failure in the engine's own steps of the tick)
      marks the world faulted. That first exception still leaves `Advance` unchanged, as its callers rely on
      today. The first fault is kept: nothing a faulted world refuses replaces it. A test per kind of failure
      above (one test may cover several kinds with cases).
- [ ] **How the fault is reported.** One public exception type in `Economicon.Sim`, derived from
      `InvalidOperationException` so existing handlers still catch it, is what every refused operation throws.
      Its message and its properties name the tick that failed, the system, invariant or engine step that was
      running, its module, and the original exception's type and message; the original exception is its inner
      exception. A public read on `World` says whether the world is faulted and gives the same fields (none
      when it is healthy). The read is in `PublicAPI.Unshipped.txt`. Tests check every field for a system
      failure and for an engine-step failure.
- [ ] **What a faulted world refuses**, each with its own test that the call throws the fault exception and
      changes nothing (the stores' hashes, the tick, the queues and the trail are as they were before the call):
      - `World.Advance`;
      - `World.Submit` (both overloads), since a restore replaces the queue and a command queued now would be
        lost without a word;
      - `WorldSnapshot.Of` and `WorldSnapshot.TakeAgain`, and so `SnapshotWriter.TrySave` and every save or
        autosave built on them (the save writer of `m2-saves` too, if it is on `main` by then);
      - `PlaySession.TryAdvance`, refused before it takes a turn off the session or records a command, so a
        restored session still has the turn;
      - anything else that ticks or writes world state, found by the plan's review of every public member of
        `World`, `WorldSnapshot`, `SnapshotWriter`, `SavedWorld` and `PlaySession`, recorded in progress.md
        with the verdict for each.
- [ ] **What a faulted world still does**, each with a test on a faulted world: every read of world state and
      diagnostics (`Tick`, each store through `GetStore` with its bytes and hash, `StateHashNow` of the partial
      state, `FinalStateHash` and the hash trail ending at the last finished tick, the systems, phases and
      modules, the system times, the log, metrics and profiler, the queued and rejected commands, tunables,
      the publication last handed over); `Subscribe` and `Unsubscribe`; and restoring. Reads are documented as
      showing the partial state of the failed tick.
- [ ] **A restore clears the fault.** `World.Restore`, and so `WorldSnapshot.RestoreInto` and
      `SavedWorld.RestoreInto`, clears the fault once it has restored; a restore it refuses (a saved state of
      another world) leaves the world faulted with the same fault. Tests: restore from a snapshot taken before
      the failure, restore from a snapshot read back from bytes, and a refused restore. The tests in
      `WorldFailedTickTests.cs` that retry a failed tick are rewritten to restore before running on, keeping
      what they check (each command applied once, a spawn spawned once, events read once), with the reason in
      progress.md.
- [ ] **Same result on every machine.** The fault is not world state: no store, state hash, snapshot, save,
      replay or command log holds it, and a failed tick adds no hash trail entry. Tests: two worlds failing
      the same way report the same fault at 1 and 8 worker threads; a world whose test system throws on its
      first attempt only, restored from a snapshot taken before the failure and run on for at least 10 ticks,
      gives the same hash for each of those ticks and the same `StateHashNow` as a world that never failed,
      at 1 and 8 threads.
- [ ] **No new cost per tick.** A healthy world's tick pays one field check. The existing zero-allocation tests
      (`Advance`, `TrySave` and the others under `tests/`) stay at 0 bytes, and a new one shows ticks after a
      fault and a restore allocate 0 bytes. `core-load` stays within `econ bench`'s regression tolerance of its
      baseline on the owner's PC (numbers in progress.md).
- [ ] **Hosts and the CLI agree with the world.** `econ run` of a scenario whose system throws still exits 3, and
      report.json's error names the same tick, system and module as the world's fault read (a test). The
      invariant failure path of `m2-invariants-bundles` (its exit code, its report and its failure bundle,
      which rebuilds a fresh world rather than snapshotting the failed one) is unchanged, shown by its own tests
      still passing unedited. TestMod's in-process test: a TestMod system made to throw faults the world, the
      world refuses to tick, and a restore lets it run on (see *Moddability*).

## Scope
**In:**
- In `Economicon.Sim`: the fault, its exception type and read, the refusals and the clearing on restore; the
  rewritten `Advance` XML docs and the `World.Tick.cs` comment about failed ticks.
- In `Economicon.Persistence`: the snapshot refusals (and the save writer's, if `m2-saves` is on `main`).
- In `Economicon.Session`: `PlaySession.TryAdvance`'s refusal before it takes a turn.
- In `Economicon.Cli`: whatever makes the run report and the fault read agree; nothing else changes in a verb.
- The rewritten retry tests and the tests above.

**Out:**
- Rolling a failed tick back in memory, or a ready-made "last good state" kept by the engine. A host that wants
  one keeps its own snapshot (an autosave does). The owner's decision is restore-from-a-save.
- Showing the fault through `econ inspect` and the control API. That belongs with `m2-queries-watches` and
  `m2-control-api`, which read it from the public read this goal adds; a follow-up line in the summary.
- Stale hash trail entries left by restoring into a world that had already run past the snapshot (audit
  finding 1: `FinalStateHash` can give a later state's hash). No goal owns it yet; this goal's tests compare
  only ticks after the restore, and the summary lists it as an unowned follow-up for the owner.
- Faulting a world on anything other than a failed tick (a refused command, a rejected payload, a host error
  between ticks). Those already refuse without writing world state.
- Recovering a multi-peer session after one peer's world faulted. That peer's session stops; the others see
  it as a peer that stopped sending, as today.

## Decisions already made
- **Faulted until restored** (owner, 2026-12-14): a world whose tick failed refuses ordinary ticks and
  saves/snapshots until it is restored from a save or snapshot, and the restore clears the fault. Reads and
  diagnostics keep working.
- **This supersedes `m2-invariants-bundles`' notes** that put "what a world does after a failed tick beyond
  reporting it (for example refusing further ticks)" out of scope and rejected "a world that refuses to advance
  after a failure". That goal's file is not edited; this one replaces those two notes, and lands after it.
- **The failing call's own exception is unchanged.** Hosts (`ScenarioRun`, the invariant reporting, the
  failure bundle) depend on its type and message; only later calls get the fault exception.
- **The fault is not state** (design §5, §6): a run is a function of content, parameters, seed, command log and
  engine version. A world faults the same way on every machine because the scheduler already hands the caller
  the lowest-numbered chunk's exception (`JobSchedulerFailureTests`).
- **Zero allocation per tick** (performance rule): allocation only when the fault is recorded and when a refused
  call throws, neither of which is steady state.

## Approach
0. **Blocking rule.** Planning may start now; no task is worked until `m2-invariants-bundles` is on `main`,
   since both change `World.Tick.cs` and the CLI's failure handling. The plan rebases on it first.
1. **The fault and its read**, test first: the record kept on the world, set in `Advance`'s failure path when
   the tick did not finish, and the public read.
2. **The refusals**, one at a time with their tests: `Advance`, `Submit`, the snapshot calls, `TryAdvance`, then
   the review of every public member, recorded in progress.md.
3. **Restore clears it**, and the retry tests rewritten through a restore.
4. **Determinism and allocation**: the twin and restore-and-run-on hash tests at 1 and 8 threads, the allocation
   test after a restore, then `econ bench` `core-load`.
5. **Hosts**: the run report against the fault read, and the TestMod test.

**Rejected:**
- **Rolling back in memory** (keep a copy of each store written this tick, or a whole-world snapshot before every
  tick). It costs a copy or a write log every tick, against the zero-cost tick, and the owner chose restore from
  a save.
- **Letting a retry run but refusing only saves.** The audit's double-apply comes from the retry itself.
- **A `Faulted` world state saved with the world.** A save of a faulted world is exactly what is refused, so
  there is nothing to save it in, and putting it in state would change every hash.
- **Blocking reads as well.** The owner asked for diagnostics to keep working, and the CLI's run report reads
  the failed world to say where it failed.

## Performance
- **Per tick:** one field check in `Advance` on a healthy world; 0 bytes allocated per tick, proven by the
  existing allocation tests staying at 0 and the new after-restore test.
- **`core-load`** (`econ bench`, the owner's PC): within the bench's regression tolerance of the current
  baseline. No new budget and no new baseline.
- **Snapshots:** `TrySave` stays at 0 bytes and its timing is unchanged apart from one check.
- **Developer loop.** No new limit; each fast test stays within the gate's 3 s.

## Moddability
A mod's systems run through the same `Advance` as the game's, so a mod system that throws faults the world the
same way, and the fault names the mod's module by its `pack:name` ID. TestMod's in-process test proves it
through the public API: a TestMod system made to throw on a chosen tick (through its existing test hooks, or a
test-only module in the test project; no engine file names TestMod) faults the world, `Advance` is refused
naming TestMod's system and module, and a restore from a snapshot taken before lets the world run on. Nothing
here is data.

## Visibility
- The fault is a public read on `World` (tick, system or step, module, original type and message), structured,
  not only text, so `m2-queries-watches` and `m2-control-api` can show it as JSON without parsing a message.
- The fault exception's message says where it failed and what to do next ("restore the world from a save or
  snapshot"), and every refusal says which call was refused.
- `econ run`'s report.json error agrees with the fault read (a *Done when* item).

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the exception type's and the read's names and shape, within "public, derived from
  `InvalidOperationException`, structured fields";
- what text names an engine step that failed outside any system;
- whether `Restore` also clears per-tick buffers the failure path already empties;
- whether the fault read is one nullable record or a flag plus fields;
- the verdict on each public member the review covers, with a reason for each;
- test structure, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget or re-recording an existing baseline;
- any package;
- anything that weakens a check (skipping, deleting or loosening a test, beyond rewriting the retry tests whose
  behaviour this goal changes, with reasons);
- any departure from the owner's decision above (for example letting a faulted world be snapshotted for
  debugging) or from the design.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: the fault exception and read (`Economicon.Sim`); nothing else should need one.
- `.verified.*` golden files, only if an existing golden of a report or message records the fault's wording.

## Dependencies and blocked work
- **Must land after:** `m2-invariants-bundles` (in progress on `goal/m2-invariants-bundles`). It adds invariant
  checks inside the tick, the invariant failure exceptions and the CLI's failure reporting that this goal
  builds on, and it changes the same `World.Tick.cs`.
- **On `main` now:** all of M1, `m2-commands-events`, `m2-play-sessions`, `m2-snapshots`, `m2-run-reports`,
  `m2-replays`.
- **Not needed:** `m2-saves`. If it lands first, its save writer is among the refused calls; if this goal lands
  first, `m2-saves` inherits the refusal through the snapshot it is built on.
- **Waiting on this goal:** `m2-queries-watches` and `m2-control-api` showing the fault (follow-up, not a
  blocker).

## Risks and unknowns
- **Hosts that retry today.** Every caller of `Advance` (CLI load scenarios, `ReplayedRun`, `PlaySession`) is
  checked for a catch that runs on after a failure; the review lists each.
- **Failures after the tick number moved.** If any step can still throw once `Tick` has advanced, it is not a
  failed tick by this definition; the plan checks `RunTick`'s order and records it.
- **Context size.** Plan the fault and read, the refusals, the restore, determinism and the hosts as separate
  tasks.

## How the owner will check it
1. `pwsh -NoProfile -File scripts/check.ps1 -Full` is green, and CI is green on all jobs.
2. `econ run` of the throwing test scenario named in the summary exits 3, and its report.json names the failing
   tick, system and module.
3. The summary lists every refused call and every call still allowed, one line each.
