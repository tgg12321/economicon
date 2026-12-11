# Progress

## Planned 10 tasks, 2026-12-10

Planned from `goal.md` (approved), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 4.1, 4.3, 4.7 and 6,
and the code the goal touches (`IStateStore`, `IWorldStore`, `TableStore`, `ByteForm`, `EntityIdStore`,
`EntityIdAllocator`, `WorldStores`, `World`, `World.Commands`, `ByteWriter`/`ByteReader`,
`Economicon.Content`, `src/Economicon.Cli`'s `EngineSuite`, `benchmarks/baselines.jsonl`).

**Why 10 and not 6 to 8.** `goal.md` has 10 *Done when* items (it estimates "about 8 tasks"). Its *Risks and
unknowns* asks in so many words for the measurement, the two types, the compression spike and each
implementation to be separate tasks, for context size. Three items are too large for one session each and are
split: reading every store's byte form back (T3) from the snapshot that uses it (T4); the snapshot (T4) from
restore and the continuation check (T5). The mod proof (T9) and the scenario file (T10) stay separate because
the first is the moddability gate for the whole goal and the second waits on another lane. No task is only a
test, a doc record or a gate re-run.

**The dependency state at planning time** (`git fetch` in this session):
- `origin/main` is at `f7ad2dc`, which already carries the empty `Economicon.Persistence` project (tier L,
  referencing `Economicon.Core` and `Economicon.Sim`, so it reaches `Economicon.Content` transitively) and its
  test project. **Every "[waits] ... needs the empty `Economicon.Persistence` project on `main`" clause of
  goal.md is therefore already satisfied**; T4 to T9 are not blocked.
- `m2-run-reports` is **not** on `main` (no scenario-file work in its history). T10 is the only task that
  waits; its first acceptance criterion carries the wait, which is not an owner question (goal.md, *Approach*,
  step 0).
- `Economicon.Content` is on `main`, as are all of M1, `m2-binary-format` (`ByteWriter`, `ByteReader`,
  `ByteFormatException`, `[ByteFormat]` and the generator, `ByteLimits`) and `m2-commands-events`
  (`World.QueuedCommandCount`, `World.GetQueuedCommand`, `World.EventQueueIsEmpty`, tunables in an engine
  table store).

**Numbers the plan was sized against.** `benchmarks/baselines.jsonl` has `engine:core-load` at a 2.06 ms
median and a 2.42 ms maximum on the owner's PC, so the slack to 13.9 ms is about 11.5 ms for a copy of
`core-load`'s stores plus the 32 MB large grid table. `TableStore.WriteBytes` already writes a header and then
each column as a blittable block (`ByteForm` aligns blocks to 8 bytes), so a direct block copy is available to
T1 as its second way of copying.

**Task order.** T1 (the measurement, the goal's named unknown) and T2 (the two types, which need no world and
unblock `m3-defs-database` T7 and T8) first. T2 has no dependency, so it can run before or beside T1. Then the
vertical slices in the order *Approach* gives: read-back (T3), snapshot (T4), restore and continuation (T5),
compression (T6), the background worker (T7), `autosave-load` in `econ bench` (T8), the mod proof and the two
gates (T9), the scenario file (T10, waiting).

**Owner files these tasks may change** (all marked `open` in `quality/protected-paths.txt`, each with its
one-line reason in this file when it happens): `src/**/PublicAPI.Unshipped.txt` (T2, T3, T4, T6, T7),
`benchmarks/baselines.jsonl` (T8, the first `autosave-load` baseline only) and `.verified.*` goldens (T2, and
T3 if a store's byte form must change to be read back). No task needs a process file.

**The "Gates" outcome** is confirmed by `finish-goal` (the full check and CI once, at the end); T9 carries the
local full gate and the `../tradegame-game` gate, since no task may exist only to re-run gates.
