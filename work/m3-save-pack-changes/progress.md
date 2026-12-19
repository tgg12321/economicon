# Progress

## 2026-12-18 — Planned 8 tasks

Planned `m3-save-pack-changes` from the approved goal.md, in the order the goal's *Approach* gives.

**Prerequisite check (Approach step 0).** Each named prerequisite has a `summary.md` on `main`:
`m3-world-content` (7610856c), `m3-fingerprint` (aca37246), `m3-inheritance-patching` (fa419d47),
`m2-saves` (cef2a311), `m2-snapshots` (0f70b480), `m2-diff-bisect` (fd727568). `m2-commands-persistence`
has no summary on `main` and is not built; it is not a prerequisite the epic names, and the command
persistence this goal needs (the command log, a snapshot's queued commands, a save's session commands)
is already on `main` from `m2-saves` and `m2-snapshots`. This worktree's branch is level with `main`.

**Public surfaces the tasks build on**, read while planning:

- `SaveMetadata`/`SaveFormat` keep the two reserved head slots this goal fills: the content fingerprint
  block (empty until M3) and a pack count read with `limit: 0`, so a count above zero is refused today.
- `IdTable` (sections `engine:stores`, `engine:content`) is the saved dense ID to `pack:name` map every
  snapshot already carries, and `DefDatabase.TryGetSlot` maps a name to the current dense ID.
- `StoredFields.KindOf` over `TableStore.ColumnTypeAt` and `Component.FieldTypeAt` finds content
  references in store and component bytes without reflection — this answers the goal's first risk for
  state. Command payloads have no such mechanism yet (the `[ByteFormat]` generator emits only
  `Write`/`Read`), which is why T4 opens with that decision; `CommandEntityTarget<TInput>` is the
  existing precedent for a module declaring where a field sits in an input.
- `SaveLoad.ReadTheSave()` is the existing refusal boundary — everything a load refuses is refused there,
  off the sim thread, world unchanged — and it already opens the `save:remap` profiler zone around
  `CheckARestoreFrom`. `SavedWorldLoad` already reports `remapNanoseconds` apart from the other stages,
  which answers the measurement-separation risk.
- `WorldStateDiff` has no content-by-name comparison today, so T5 is real work, not a test.
- `econ run` has no way to take a save (no `--load`, no scenario field), so T7 adds one.

**Why 8 tasks.** One per *Approach* step, with step 2 split into the remap itself (T2) and the refusal
result it needs (T3), and step 5's two proofs split by what they exercise (T6 adds a mod, T7 removes one
and is where the CLI and reports land). Eight is inside the 6-to-8 range; no extra reason is owed.

**Risky parts first.** The two risks that could change the shape of the work are proved inside the first
task that needs them: reference discovery in state bytes in T2, reference discovery in command payloads
in T4 (its first acceptance criterion). Restore ordering is T2's fourth criterion and T3's second;
measurement separation is T2's last criterion, before the full benchmark in T8.

**Files outside src/tests the tasks may touch**, each with its reason:

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` (T1, T3) and `src/Economicon.Cli/PublicAPI.Unshipped.txt`
  (T7): the goal's own *Done when* requires new public surface — the saved pack list and the missing list a
  game reads.
- `.verified.*` goldens for the save head (T1), the diff (T5) and the CLI output (T7): the goal changes
  what those outputs contain, so the recorded text changes with them.
- `benchmarks/baselines.jsonl` (T8): the first baseline for the new scenario only, as goal.md allows. No
  existing line is re-recorded.

No process file is needed by any task.

**Assumptions logged** (questions.md): A1 on how command-only missing content is reported, A2 on how a
save reaches `econ run`, A3 on the save head keeping its format version. No question is parked.
