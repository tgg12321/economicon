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

## 2026-12-19 — T1: the loaded packs and the content hash in the save head

The head's two reserved slots now carry the content fingerprint. `SaveContents.Content` and
`SaveMetadata.Content` are a `ContentFingerprint?`, replacing the raw `ContentFingerprint` bytes and
`PackCount` the metadata exposed before. `SaveWriter.WriteTheContent` writes the 8-byte content hash in the
reserved block and then one entry per pack — its ID and its three version parts — in load order;
`SaveMetadata.ContentHashIn`, `PacksIn` and `FingerprintOf` read them back and rebuild the fingerprint from
the packs, the hash and the module list the head already names. A host that fingerprints nothing writes an
empty block and a count of zero, which is byte-for-byte what every save written before this change holds, so
`Save.Bytes.verified.txt` and the 151-byte head of such a save are unchanged.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 48.8s — build 25.0s, fast tests 21.4s, guard
scan 2.5s. `dotnet test tests/Economicon.Persistence.Tests` — 348 passed, 0 failed. New tests, all in
`SaveContentTests`: `ReadMetadata_OfASaveWrittenOverPacks_NamesEveryPackInLoadOrderWithTheFingerprintTheWorldHad`,
`ReadMetadata_OfASaveWrittenOverNoPack_ReadsBackTheFingerprintOfALoadWithNoPack`,
`ReadMetadata_OfASaveThatNamesNoContent_ReadsBackNoFingerprintAndAHeadOfTheSameBytes`,
`Load_OfASaveFingerprintedOverOtherContent_LoadsTheWorldAndOnlyReportsTheDifference`,
`Write_OfMorePacksThanAHeadHolds_IsRefusedNamingTheLimitAndWritesNothing`,
`ReadMetadata_OfASaveNamingAPackTwice_IsRefusedSayingWhereBothAre`,
`ReadMetadata_OfASaveWhoseFingerprintIsNotAHash_IsRefusedNamingTheBytesItHolds`, and
`Load_MorePacksThanTheLimit_IsRefusedNamingTheLimitAndTheSection` in `SaveLimitTests`.

**What I looked at besides the tests.** `econ content fingerprint samples/SampleBasePack/pack
samples/SampleDataMod/pack --json` on a real load: packs `sample 1.0.0` then `sample.mod 1.0.0` in load
order, `contentHash 0xED10FB0BFDDE17DB`, `value 0x7953B6FB1281BA6F`. That is exactly the shape the head now
stores — pack IDs with a dot in them, an 8-byte hash and a load order that matters — and it is the fingerprint
a world built from those packs would be saved with. The save head itself is not reachable from the CLI yet;
T7 adds that, and this task's acceptance is proved through `SaveReader.ReadMetadata` in the tests above.

### Decision: how do the pack list and the fingerprint fill the reserved head slots (T1, 2026-12-19)
**Options:**
- *The packs as head bytes of their own, the hash in the reserved block, the fingerprint rebuilt from them
  and the head's module list* — chosen. This is what a replay already does: `ReplayWriter.cs:136-146` writes
  a pack count, then each pack's ID and three version parts, then the content hash, and `Replay.cs:173-199`
  reads them and calls `ContentFingerprint.Of` with the module list the head holds, so a file carries one
  module list and not two that could disagree. A save browser reads the pack list from the head alone, which
  is the second acceptance criterion, and the hash is 8 bytes inside the 256 the block already allows.
- *The whole serialized fingerprint inside the reserved block* — the block would carry a second module list
  beside the head's, which can disagree with it, and `SaveReadLimits.MaxFingerprintBytes` of 256 would have
  to grow to hold a real pack list. Rejected for the disagreeing list above all.
- *Only `ContentFingerprint.Value`, one `ulong`* — the smallest write, but a value cannot be taken apart, so
  no save browser could name the packs and `ReasonItDiffersFrom` could never say which pack differs. It
  fails acceptance criteria 2 and 4 outright.
**Sources:** `src/Economicon.Persistence/ReplayWriter.cs:125-147` and `src/Economicon.Persistence/Replay.cs:173-219`
for the layout and the pack-named-twice refusal this follows; `src/Economicon.Sim/ContentFingerprint.cs` for
`Of` recomputing the value from the parts and for `ReasonItDiffersFrom` needing them; the `econ content
fingerprint` run above for what a real fingerprint holds.
**Chosen:** The replay's layout, with the save's own order — the fingerprint block comes before the module
list in a save head, so the reader holds the hash and the packs until the modules are read and then composes
the three. `SaveFormat.Version` stays 1 as A3 says; a save that names no content writes the same bytes as
before, so nothing needs converting.

**Other choices made, each cheap to reverse.**

- An empty fingerprint block means "this save names no content" and `Content` is null, rather than a save
  always carrying a fingerprint: every save written before this change is exactly that, and
  `SavedWorldLoad` and `PlaySession` build `SaveContents` without one. A block of any length but 8 is
  refused, since this build fingerprints content as a `ulong`.
- Packs with no hash is refused as a contradiction: the two are written together, so a head with one and not
  the other was not written by any save.
- `SaveReadLimits.MaxPacks` is 256, the same number as `ReplayReadLimits.MaxPacks` and
  `SessionStartClaim.MostPacks`, so one number says how many packs a run may have wherever a file records it.
- No writer-side check that `Content.Modules` matches `Modules`: `ReplayWriter` sets the precedent of writing
  only the packs and the hash, and the invariant is stated on `SaveContents.Content` instead. A follow-up if
  a host is ever seen to hand in a fingerprint from another world.

**Notes for review.** `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed: the metadata's
`ContentFingerprint` bytes and `PackCount` became one `Content` property, and `SaveContents.Content` and
`SaveReadLimits.MaxPacks` are new — the goal's *Done when* asks for the saved pack list as public surface,
and the save API is all unshipped, so nothing shipped changed.

**Follow-ups.** None blocking. The save head is not in the `econ` CLI until T7.
