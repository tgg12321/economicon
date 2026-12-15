# A broken world stops instead of going on

## For the owner
**What changed for you:**
- A failed step stops the world instead of going on half-done
- Every later attempt says where it broke and what to do
- Loading a save makes it healthy, and looking around still works

**Before you merge:**
- Check a run that breaks still ends in failure naming where it broke
- One choice is marked for your review: how games and mods refuse a broken world
- The shared check's Apple run flaked twice on old speed tests; it needs re-running

## Details

**The check:** `pwsh -NoProfile -File scripts/check.ps1 -Full` on this head came back **GREEN in 675.6s**
(build 30.8s, all tests 642.2s, guard scan 2.6s), with the three notes listed below and nothing else. Its
first run on the same head was red on one unrelated render timing test, which passes in isolation at three
times its bar; progress.md has the numbers.

**CI, and the one thing that needs owner:** on the two runs of this branch's head
(`gh run view 49608710414`, head `9939d9ba`; `gh run view 49618577279`, head `51a1104d`) the Windows, Linux
and NativeAOT legs are green and the three hash trails they produce are byte-identical, but the
`check (macos-latest)` leg went red both times, each time on a **different pre-existing timing test** from
earlier work and never on anything this goal touches:

- run `49608710414`: `SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`,
  233.6 ms against its 100 ms budget. Not in this goal's diff; macOS passed it on main at `56411cb9`, the very
  commit that last changed it.
- run `49618577279`: `DefSetFuzzTests.Of_AnyDefFileAtAll_BindsItOrReportsEveryFaultWithPackFileAndLine`,
  a 1.24 s case against its 1 s per-case budget. Last touched 2026-12-10 by `5057a9c4`, not in this goal's
  diff, and its own comment already records a 1.44 s case under another build.

The macOS gate takes 2,071-2,289 s on this branch against 1,695.6 s for the same gate on main, and main's own
most recent macOS leg (`49558977586`) was cancelled outright with `compare-trails` failing the same way, so
that leg is chronically slow in this repo. `compare-trails` fails only because the macOS trail never arrives
("Expected 4 trail files, 3 arrived"); the three that do arrive agree byte for byte, sha256 `D7589B6F...6EF4`.
Nothing was loosened: a budget or baseline is the owner's call, and `gh run rerun` is outside the gh commands
an agent may run, so this session could not re-run the leg. Per the finish-goal skill after a second review
round, no task was added; this is listed for the owner instead. Status: **needs owner** - re-run the macOS
leg, or merge knowing the two tests it stumbles on are pre-existing and load-sensitive.

### What was built

A tick that throws now leaves the world faulted instead of leaving a half-written world that a second
`Advance` would run over. `World.Fault` is a public read naming the tick that failed, the system, invariant or
engine step that was running, its module, and the original exception's type and message; it is `null` on a
healthy world. The failing call itself still throws its own exception, type and message unchanged, so every
host that reads it today is unaffected. Every later call that would tick or write world state throws the new
public `WorldFaultedException` (derived from `InvalidOperationException`, the fault on it, the original as its
inner exception, the refused call named in its message together with "restore the world from a save or
snapshot"): `World.Advance`, both `World.Submit` overloads, `World.Entities.Allocate`/`Remove`/`Restore`,
`WorldSnapshot.Of`, `WorldSnapshot.TakeAgain`, the `SnapshotWriter` constructor, `SnapshotWriter.TrySave` and
`PlaySession.TryAdvance` (refused before it takes a turn off the transport or records a command, so a restored
session still plays that turn). Every read, diagnostic, subscription and restore keeps working; `World.Restore`,
`WorldSnapshot.RestoreInto` and `SavedWorld.RestoreInto` clear the fault, and a restore the world refuses
leaves the same fault in place. The fault is not state: no store, hash, snapshot, save, replay or command log
holds it, a failed tick adds no hash trail entry, and a healthy tick pays one null check and no allocation.
`econ run` of a scenario whose tick fails still exits 3 and its report's error now reads off the world's own
fault, so the two can no longer disagree; a run asked to keep a snapshot of a faulted world keeps none and
says why in the report.

**How to see it working** (the fault has no `econ inspect` or control-API view yet — that is the follow-up
below, so the CLI view is the run report):

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run --project src/Economicon.Cli -- run scenarios/core-load.json --runs tmp/see
```

For the faulted path, copy `scenarios/core-load.json` with `maximumEntities` set to `16` (it spawns 100,000)
and run that copy with `--snapshot`: the verb prints `0 of 5 ticks ... Fail.` then `Engine error at tick 0 in
system 'engine:apply-structural-changes' of module 'engine:entities': ...`, exits 3, writes no
`world.snapshot`, and `report.json` holds that same tick, step and module in `errors[0]` with
`snapshot: { "file": null, "why": "The world faulted on tick 0 in 'engine:apply-structural-changes', so there
was no world to keep" }`. `tests/Economicon.Cli.Tests/RunFaultTests.cs` and `ModFaultTests.cs` (a mod's own
system faulting the world through the public API) pin both.

### Review

**Adversary round 1: FIX FIRST**, one finding — `PlaySession.TryAdvance`'s refusal was correct but not pinned:
moving the check below the transport read left all 66 session tests green. Accepted as task T9, which extended
the existing test to assert the ordering peer still holds the turn.

**Adversary round 2: SHIP**, no findings. It re-ran round 1's exact mutation (66 passed unmodified, 1 failed /
65 passed mutated, 66 again reverted, the only failing assertion the new one) and a stronger one (the check
moved past the command recording: 2 failed / 64 passed), so both halves of the claim are pinned. It confirmed
the fix is test-only and additive, with no test removed, skipped, loosened or renamed and no budget or
baseline touched.

No disagreements with either round: every finding was accepted or recorded as a follow-up both sides agree on.
Round 1 also filed one risk, which we agree with and list under follow-ups.

### Assumptions, each reversible

- **A1** — Should `econ run --keep-snapshot` of a faulted world skip the snapshot or let the refusal out?
  Chosen: skip it, keep exit 3 and a complete report, and say why in the report.
- **A2** — Should a refused call throw its own exception type or the original again? Chosen: its own,
  `WorldFaultedException`, derived from `InvalidOperationException` and carrying the original as its inner
  exception, so a host can tell "this tick broke" from "this world was already broken".
- **A3** — Eleven tests retried a failed tick, which is now refused: rewrite them around a restore or keep a
  retry path? Chosen: rewritten around a restore, so there is exactly one way off a fault.
- **A4 (marked for the owner's review)** — Should the refusal be a public call on the world or the world's
  internals opened to the save code? Chosen: public `World.ThrowIfFaulted(string refusedCall)`, so a game or
  mod refuses a broken world in the same words; it is the one line this goal adds to the declared public API.
- **A5** — Should the failed tick be closed on the metrics sampler so it becomes a sample? Chosen: no — the
  metrics hold only ticks that finished, as the hash trail does; the log, the profiler and the fault read hold
  the failed tick.

### Decisions recorded in progress.md

- The fault's shape: one nullable `WorldFault` record over a flag plus five fields (one field check on the
  healthy path, one object the serialisers of the coming query and control goals can write), recorded in an
  exception filter rather than a `catch` body so the system that threw is still named, with the original
  exception left untouched.
- The verdict criterion 1 asked for: no step can throw once the tick number has moved, so a fault's tick is
  always the tick that failed (read off `RunTick`'s order).
- A restore does not have to clear the per-tick buffers: the failure path already empties them; what it clears
  is the command queue, which is saved state.
- `engine:tick` names a failure outside any system in T1; T2 gave the engine steps their own IDs.
- `SnapshotWriter.TrySave` checks the fault *before* its full-pool refusal, so what a host is told does not
  depend on how busy the writer was.
- Refused-call names are compile-time constants, so no refusal path costs a healthy world an allocation.
- `report.json` gained a tail `snapshot` object rather than changing the head's field, which is written before
  the first tick.
- The review of every public member of `World`, `WorldSnapshot`, `SnapshotWriter`, `SavedWorld` and
  `PlaySession`, with a verdict and reason for each (it found one more writer, `World.Entities`), and the check
  of every caller of `Advance` for a catch that runs on after a failure: no caller advances a broken world
  again.
- Performance: `engine:core-load` on the owner's PC (Ryzen 9 9950X3D, 16 logical processors in the agent job),
  median 1,684,400 ns quiet and 2,260,400 ns loaded against a 2,056,900 ns baseline — inside the bench's 110 %
  median tolerance both times, 0 bytes allocated, identical state hashes. No baseline re-recorded.

### Notes for review (not failures), with their reasons

- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed` — eleven lines in T1 (`World.Fault`, `WorldFault` and
  its getters, `WorldFaultedException`) and one in T3 (`World.ThrowIfFaulted`, assumption A4). Nothing removed.
- `test removed or renamed: Advance_AfterATickThatFailedOnTheEventCapacity_RunsTheTickAgainAndReadsItsEvents`
  — renamed to say it restores first, because this goal is what makes the bare retry refuse. It still proves
  the tick's events are read once.
- `test removed or renamed: Submit_BetweenTicksAfterASystemThrew_IsTaken` — renamed for the same reason; it
  still proves a host may submit once the world is back.

### Parked questions

None. Nothing is waiting on the owner.

### Follow-ups (none blocks the merge)

- **A session cannot yet carry on after its own world faults inside `TryAdvance`**: the turn for that tick is
  already gathered, so later polls return false. Nothing in the repo reaches it and goal.md puts multi-peer
  recovery out of scope, but "restore and carry on" is not yet true at the session layer. Round 1 filed it; the
  next session goal should close it.
- Showing the fault through `econ inspect` and the control API belongs to `m2-queries-watches` and
  `m2-control-api`, which read it off `World.Fault` (goal.md put it out of scope).
- Stale hash trail entries left by restoring into a world that had already run past the snapshot (the audit's
  finding 1): no goal owns it yet.
- `report.json`'s head still says `"run": { "snapshot": "world.snapshot" }` on a faulted run whose tail says
  there is none, and `econ run --json` answers `"snapshot": null` with no `why`.
- `WorldFaultedException`'s public constructor (required by an analyzer) leaves `Fault` null, and
  `WorldFault.Cause` is internal, so a tool outside the assembly gets no stack trace off `World.Fault` alone.
  Worth opening when the control API needs it.
- A watch that throws is named `engine:tick` for both source and module rather than the watch step.
- `WorldFault.ErrorMessage` carries framework exception text, which the CLR localizes, so a report's error text
  differs on a non-English machine. Not state and not hashed, so no run diverges.
- Five timing-sensitive tests outside this goal flaked while the goal was finishing, on this busy PC and on
  the macOS runner: a render frame-time ratio (it reddened the first finishing gate and passes in isolation at
  three times its bar), a render picture-write allocation test (it reddened one CI run), the snapshot query
  budget (100 ms budget, 233.6 ms on macOS), the def-set fuzz per-case budget (1 s budget, 1.24 s on macOS)
  and a sample-pack naming test. Each wants a quieter measurement, a median rather than the slowest case, or
  the slow category, in a goal that owns its area. The macOS leg of CI is the worst place for them: it runs
  20-35 % slower than the same gate on main and has gone red or been cancelled on three runs in a row.
- No shipped module throws on purpose, so the only fault a published scenario can reach is an engine bound; a
  scenario meant to fail would make the faulted paths demonstrable without a hand-edited file.
- The engine bench suite fails 10 to 11 scenarios on their tail budgets on this PC under load, a different set
  each run; the paired mode (`econ bench engine --against main`) is the designed way to tell load from a real
  slowdown, worth one quiet run.
