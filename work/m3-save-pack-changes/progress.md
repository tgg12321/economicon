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

## 2026-12-19 — T2: saved content references put on this run's numbering

A snapshot now names its content and a load rewrites the references that name it. `WorldSnapshot` fills the
ID table's `engine:content` section from the world's `DefDatabase` (every def's dense ID and its `pack:name`),
and `ISavedWorldState.ContentNames` hands that section to the loader. `ContentRemap.NeededFor` pairs the saved
numbers with this run's by name and returns null when nothing moved; `ContentRemap.Rewrite` walks one store's
references at a stride and writes this run's number in place of the saved one. `IWorldStore` gained
`HoldsContentReferences` and `RemapContentReferences`, which `TableStore` answers over its `ContentRef`
columns, `Component<T>` over its `ContentRef` fields, and `EntityIdStore` holds none. A load is now three
phases: `CheckARestoreFrom`, then the new `World.RemapWhatWasChecked` (both on the loading worker), then
`RestoreWhatWasChecked` between two ticks. `SaveLoad.ReadTheSave` opens `save:check` over the check (it was
wrongly inside `save:remap`) and `save:remap` over the remap, so each stage is timed on its own.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 58.4s — build 33.6s, fast tests 22.0s, guard
scan 2.9s. New tests in `SampleDataModRestoreRemapTests` (base pack saved, base pack + `SampleDataMod`
loaded, which moves `sample:thing-swap` from 8 to 10 and drops `sample:thing-spare`):
`Restore_OfASaveWhoseContentMoved_PutsATableColumnsReferenceOnTheSameName`,
`Restore_OfASaveWhoseContentMoved_PutsAComponentsReferenceFieldOnTheSameName`,
`Restore_OfASaveHoldingAReferenceToNoContent_LeavesItAtNoContent`,
`Restore_OfASaveHoldingAReferenceToContentThisRunHasNot_IsRefusedAndTheWorldKeepsTicking`,
`RestoreWhatWasChecked_AfterARefusedRemap_RefusesToRestoreAnything` and
`Rewrite_OverManyReferences_AllocatesNothingPerReference`; plus
`Ids_OfASnapshotOfAWorldBuiltOverAPack_NamesEveryDefTheWorldHoldsByItsPackAndName` in
`WorldSnapshotTests`. The two moved-content tests were red before the remap existed, reading `content 8`
where `content 10` was expected. The two atomicity tests were proved to pull their weight by mutation: marking the
remap done before it runs (`_checkedWasRemapped = true` moved above the work) makes
`RestoreWhatWasChecked_AfterARefusedRemap` fail with the world's own number overwritten, and letting a
reference to removed content through makes both refusal tests fail.

**What I looked at besides the tests.** `econ run scenarios/pack-load.json --snapshot` wrote a snapshot of a
world built over the sample base pack alone, and `econ inspect <snapshot> ids --pack
samples/SampleBasePack/pack --pack samples/SampleDataMod/pack --json` restored it into a world built over
base + mod: the load succeeds and the ID table it answers with is this run's — `sample:thing-swap` at 10,
`sample:thing-spare` gone, `sample.mod:thing-added` and `sample.mod:thing-gated` at 8 and 9. `econ bench
engine --only engine:save-load --json` reports the stages apart: `readNanoseconds 14747200`,
`decompressNanoseconds 608074200`, `checkNanoseconds 17037000`, `remapNanoseconds 3700`,
`restoreNanoseconds 37456800` over 9 loads (median load 72.5 ms, -34.2 % against its baseline). The 3,700 ns
is the skipped path: that scenario's world has no content, so `NeededFor` returns null and no store is
copied or walked. No engine or sample store holds a `ContentRef` column, so the CLI cannot yet print a
rewritten reference — a follow-up below.

### Decision: how a load puts saved content references on this run's numbering (T2, 2026-12-19)
**Options:**
- *Rewrite the saved bytes on the world's own copies, between the check and the restore* — chosen. The
  loading worker already holds the saved bytes store by store (`World.CheckARestoreFrom` pairs them and keeps
  `_checkedMigrated`), so the rewrite is one more pass over bytes that are about to be read anyway, and
  nothing the world holds is touched until `RestoreWhatWasChecked` runs. Measured below: 0.8 ns a reference
  and no allocation per reference.
- *Restore first, then walk the live stores* — the world would hold saved numbers for the length of the walk,
  and a reference to content this run lacks would be found after the state was already replaced, which breaks
  the task's "nothing is restored until the whole remap has succeeded". Rejected.
- *Leave the bytes alone and translate at every read* — every `ContentRef` read in the sim would pay an
  indirection for the life of the world, which the per-tick rules forbid, and `econ inspect` would print
  numbers no table maps. Rejected.
**Sources:** `src/Economicon.Sim/World.Restore.cs` for the two-phase load M2 built and for `_checkedMigrated`
holding migrated bytes the same way; `src/Economicon.Sim/StoreVersions.cs:85-111,184-197`, whose `Migrated`
hands back `ArrayBufferWriter.WrittenMemory` and so is read-only, which is why the remapped bytes are a third
array rather than a widened `BroughtUpToDate`; `src/Economicon.Sim/TableStore.ReadBack.cs:40-125` and
`src/Economicon.Sim/Component.ReadBytes.cs` for the column and field walks the remap mirrors;
`src/Economicon.Cli/SavedWorldLoad.cs:24-32`, which already maps all five save zones to its stage numbers.
**Measurements** (AMD Ryzen 9 9950X3D, Windows, Release, agent cores 16-31, the owner's PC not idle; a
throwaway `TimingProbe` test, 7 runs over 100,000 references in one store):
walk 821 us on the first run (JIT) then 79-83 us, so **about 0.8 ns a reference**; the `ToArray` of the same
800 KB cost 69-95 us in five runs and 1.2 ms and 4.6 ms in the two that collected. The walk allocates nothing
(`Rewrite_OverManyReferences_AllocatesNothingPerReference`, exactly 0 bytes over 5 measured runs of 100,000
references). So the per-reference work is far below the cost of the copy it walks, and the copy is one per
reference-holding store, never per reference.
**Chosen:** Rewrite copies of the saved bytes on the worker, store by store, before anything is restored.
The copy is what makes the load atomic and keeps the saved state re-readable (a `SavedWorld` can be loaded
twice, and `econ inspect` reads one twice), and the measurement says it costs about what the walk does.

**Other choices made.** `Chose to skip the whole remap when the save names no content, when the world holds
no content, or when every saved name still has its saved number, over always walking: a load with the same
packs then copies and walks nothing, which is the common case (A4).` Refusals name what a modder has to fix:
a live reference to content this run lacks names the store and the `pack:name` it wanted; a reference numbered
past the saved table, or a saved table with a hole in its numbering, names the number and the count. Content
that is gone is refused only when a live reference points at it, so a save over a pack whose content nothing
uses still loads.

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `ISavedWorldState.ContentNames`
and `World.RemapWhatWasChecked` are the saved content names and the new load phase this task adds — the sim
API is all unshipped. `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed in T1's entry above, for
the same reason. `Ids_OfASnapshotTakenBeforeTheContentDatabaseExists_HasTheStoreSectionAlone` was renamed to
`Ids_OfASnapshotOfAWorldBuiltOverNoPack_HasTheStoreSectionAlone`: the old name said a snapshot is taken
before a content database exists, which this task makes false, so it now says what it tests, and a second
test was added for a world built over a pack.
`tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj` now links
`tests/Economicon.Sim.Tests/SampleContent.cs` and references `SampleBasePack`, so a snapshot test can take a
world built over real content instead of a second copy of the loader.

**Follow-ups.** No engine or sample store holds a `ContentRef` column, so `econ inspect` cannot show a
remapped reference; giving the sample pack's `sample:things` store a reference column would make the whole
path visible from the CLI, but it changes that scenario's state hashes, so it is not this task's work. The
remap copies a reference-holding store's bytes even when the store's references all stay put; a cheaper pass
would scan first and copy only what it must rewrite, which is worth measuring if a save is ever seen with
many large reference-holding stores.
