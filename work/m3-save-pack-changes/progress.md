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

## 2026-12-19 — T3: a load refused for content that is gone, with the whole missing list

**What changed.** A load now finds everything its saved state needs and the content loaded here has not, and
says so instead of restoring. `ContentRemap` counts the references that name content that is gone rather than
refusing at the first one, and `ContentRemap.WhatIsMissing()` turns those counts into a `MissingContent`: the
packs that are gone, every `pack:name` with how many references of the saved state name it, and a `Reason`
sentence that holds both totals. `World.RemapWhatWasChecked()` and `SaveLoad.ReadTheSave()` return
`MissingContent?` — null when there is nothing missing — and on a list nothing of the world has changed:
`RestoreWhatWasChecked()` and `SaveLoad.RestoreTheWorld()` refuse until another save is checked. The void
convenience `World.Restore(saved, versions)` still throws, with `Reason` as its message.

A pack counts as gone only when not one name the save held under it is content loaded here. A pack that is
still loaded and only dropped a def gives the name in `Ids` and no pack in `Packs`: telling a player to go and
find a pack he already has would be worse than telling him nothing.

**Evidence.** `GREEN in 61.1s` (build 34.4s, tests (fast) 23.2s, guard scan 3.6s). The behavior tests:
`SampleDataModRestoreRemapTests` (10) covers every missing pack and name with its counts, a def whose own pack
is still loaded, a save that names a gone pack but refers to none of its content and so still loads, the
refusal leaving the world untouched, and 100,000 references allocating nothing per reference;
`SampleDataModLoadMissingContentTests` (2) covers the same through the public `SaveLoad` call and a restore
refused after it.

**Looked at.** `econ content ids --json` over the base pack alone and over the base pack with the data mod:
with the mod, `sample.mod:thing-added` is numbered and `sample:thing-spare` is not; without it, neither
`sample.mod` name is there. That is exactly the difference the missing list reports, and it is the content
side of the refusal. The refusal itself is not reachable from a verb yet — `econ run` has no save to load into
a world — which is T7's work; T3's visible surface is the returned list and the ID tables above.

### Decision: the shape and ordering of the public missing list (T3, 2026-12-19)
**Options:**
- *A list returned from the load call.* `MissingContent` with `Packs`, `Ids` (`pack:name` and a reference
  count each) and a `Reason` sentence, returned as `MissingContent?`. The repo already reports expected bad
  input this way rather than by throwing: `ContentReadResult` and `PackManifestResult`
  (`src/Economicon.Content/ContentReadResult.cs:11`, `PackManifestResult.cs:11`) each carry a
  `ContentError?` beside their value, and the code-quality rule forbids exceptions for control flow. A
  removed mod is an expected outcome a game acts on, not malformed bytes.
- *An exception carrying the list.* Fewer call sites change and `World.Restore`'s existing refusal test stays
  as it was, but every host that wants to offer "install the missing packs" must catch to get the data, and a
  save with no missing content would be the only non-throwing path through the same code.
- *Only a count, or only the first missing name.* Cheapest, and what the walk had after T2. A game cannot
  name the packs a player must fetch from it, which is the whole point of the goal item.
**Sources:** the repo's own result-type precedent above, opened this session; `FaultListing`
(`src/Economicon.Cli/FaultListing.cs:18`), which is how every verb bounds a fault list for output
(.claude/rules/visibility.md); the goal item itself, which says the load *returns* the list.
**Chosen:** the returned list. `Ids` is ordered by `pack:name` (ordinal) and `Packs` is ordinal and
de-duplicated, so the same save missing the same content gives the same list on every machine
(.claude/rules/determinism.md). `Reason` spells at most eight entries of each list and then says how many more
there are, with both totals, so a message never grows with the save. The counting array is allocated once per
load and only when something is gone, so the per-reference walk still allocates nothing.
**To change it later:** adding a field to `MissingContent` or `MissingContentId` is additive and costs a line
in the public API file; turning the refusal back into an exception would change two public signatures and the
tests that read them. Neither reaches the save format: nothing of this is written to bytes.

**Other choices made.** `Chose to count every reference that names content that is gone over refusing at the
first one: the whole list is what a game needs, and both end the load.` The store name was dropped from the
refusal message, because one `pack:name` can be referenced from several stores and a message that names one of
them says less than the count of all of them; that is why two T2 tests now assert the name and its count
instead of the store. `MissingContent` lives in `Economicon.Sim` so that `Economicon.Persistence` can return
the same type from `ReadTheSave()`. The command log's references are counted by T4, not here, so
`MissingContentId` ships with one count and no field without a producer.

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `MissingContent`,
`MissingContentId` and the new return type of `World.RemapWhatWasChecked()` are this task's public surface,
and the sim API is all unshipped. `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed for the one
return type `SaveLoad.ReadTheSave()` now has. The renamed test note is T2's, answered in the entry above.
`tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj` now links
`tests/Economicon.Sim.Tests/RegisteringModule.cs` and copies the sample packs that are not the base pack, so a
persistence test can save a world over the base pack and the data mod and read it back over the base pack
alone; both are test fixtures the goal's own case needs.

**Follow-ups.** `MissingContent.Reason` names no world or tick, where other engine errors do
(.claude/rules/visibility.md, "errors say where"); the load call knows both, so the sentence could carry them
once T7 prints it. `PacksGoneOf` walks the saved names once per load to find which packs still resolve; the
remap already knows that while it builds `_currentOfSaved`, so it could be recorded there if a save is ever
seen with a very large ID table.
`SubscribeAndUnsubscribe_FromTheReadersThreadWhileTheWorldAdvances_StartAndStopTheCopy` failed once in a gate
run here (it expected at most one copy and saw two) and passes on its own and in the next two gate runs; it
times a reader thread against the tick, so it is flaky on a busy PC rather than wrong about this task, and it
predates this goal.

## 2026-12-19 — T4: the commands of a save put on this run's numbering

**What changed.** A command is kept as the bytes its type wrote, so a save that renumbers content has to find
the references inside those bytes. `CommandPayloadLayout` (`src/Economicon.Sim/CommandPayloadLayout.cs:31`)
walks a command input's declared fields once, when the command type is registered, and gives the first byte of
each `ContentRef` in the payload; `CommandType` keeps them (`src/Economicon.Sim/CommandType.cs:22`) and
`CommandType<TInput>` refuses a registration whose payload the walk cannot read. `ContentRemap` gained
`RewriteCommandPayload` beside the store `Rewrite`, sharing one `RewriteOne`, and `MissingContentId` gained
`CommandReferences` beside `StateReferences` so a missing name's command references are counted apart (A1).
`World.RemapWhatWasChecked` now rewrites both command sources: the snapshot's queue, through
`ISavedWorldState.QueuedCommandCount`/`GetQueuedCommand`, and the save session's commands for ticks that have
not come, through the new `ISavedCommandsToCome` that `SaveSession` implements and `SaveLoad` hands it
(`src/Economicon.Persistence/SaveLoad.cs:85`). Both are rewritten into copies first and written back only
after `WhatIsMissing()` comes back empty, so a refused load leaves every byte of the save alone.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 56.7s` (build 32.2 s, fast tests 21.6 s,
guard scan 3.0 s). `SampleDataModRestoreRemapTests` (15 tests) covers the queue, the missing count and the
byte-for-byte case: `Restore_OfASaveWhoseQueuedCommandRefersToContentThatMoved_ActsOnTheSameContent`,
`RemapWhatWasChecked_OfASaveWhoseQueuedCommandNeedsContentThatIsGone_CountsItApartFromTheState`,
`Restore_OfASaveWhoseQueuedCommandCarriesNoContentReference_ReplaysItByteForByte` and the two direct
`RewriteCommandPayload_OfAType...` tests, which are what catch a remap that rewrites a payload with no
reference declared.
`CommandPayloadLayoutTests` (6) pins the walk and its two refusals. `SampleDataModLoadRemapTests` (2, new)
covers the session's commands end to end through `SaveLoad`: one replays on this run's numbering after the
content moved, the other refuses the load and lists the gone content as `1 in commands` with no state
reference counted. Before the fix the first failed with `Expected: content 10 / But was: content 8` — the
command replayed on the saving run's number — and the second got no missing list at all.

**Looked at.** `econ bench engine --only engine:save-load --json`: `passed:1`, nine loads of a 7,461,422-byte
save all reaching the save's own state hash `0xF0CA63AB8486FB84` at tick 100, the remap stage 3,500 ns for
all nine together and `bytesAllowed:0` held. That is the real read-check-remap-restore path through the
changed signature, on a save whose commands carry no references, and it shows the added arm costs a save
without session commands nothing. The refusal itself still has no verb (T7).

### Decision: how the content references in a command payload are found (T4, 2026-12-19)
**Options:**
- *A byte-format layout walk at registration.* Read the input type's declared fields once when the command
  type is registered, add up what each is in the byte format, and keep the offsets on `CommandType`. The
  engine already does exactly this for a component's columns: `ComponentLayout.WhyNotHeld`
  (`src/Economicon.Sim/ComponentLayout.cs:33`) walks declared fields in order, refuses what it cannot read,
  and hands back where each field is "so what a caller reads one field by is worked out here once and never
  by reflection again". Declaration order being the format is the `[ByteFormat]` generator's own rule
  (`src/Economicon.Analyzers/ByteFormatSource.cs:124` and `:162`, "Declaration order is the format"), which
  is what makes the walk's offsets the payload's offsets.
- *Have the generator emit the offsets.* Exact by construction for every `[ByteFormat]` input, with no
  reflection and no trimmer annotation. But a payload is not required to be a `[ByteFormat]` struct: two
  command types are built outside `ModuleBuilder` (`src/Economicon.Sim/WorldContent.cs:49`,
  `WorldTunables.cs:173`) and a mod may write a payload by hand with its own writer, so the generator would
  cover some payloads and leave the rest silently unremapped — the worst outcome of the three.
- *Let the module declare the offsets, or a delegate find them.* Nothing to infer and a hand-written writer
  could say where its references are. It puts the one thing a module cannot get wrong without corrupting
  saves into every module's hands, and a modder who forgets it gets a save that loads and acts on the wrong
  content. Rejected for the same reason the engine does not ask a module where its component fields are.
- *Read the payload back into the input, remap the typed value, write it out again.* No layout knowledge at
  all. It needs a writer as well as the reader a command type already has, allocates or boxes per command,
  and turns a byte-for-byte payload into one that merely round-trips; the goal item asks for the opposite.
**Sources:** `ComponentLayout` and the `[ByteFormat]` generator above, both opened this session; the two
out-of-builder `CommandType<T>` constructions above, which is the evidence that a generator-only answer has
holes; `src/Economicon.Sim/CommandPayloadLayout.cs:83` for what each kind is in the format, read off
`ByteWriter`'s sized kinds.
**Chosen:** the walk at registration. It needs no new public surface a module must use correctly, it costs
nothing per load (the offsets are an `int[]` on the command type, and a payload with none returns before it
touches a byte), and the payloads it cannot read are refused loudly at registration rather than silently
mis-remapped at load (A7).
**To change it later:** the offsets are internal to `CommandType` and never written to a save, so swapping
the walk for generator-emitted offsets later changes `CommandType<TInput>`'s constructor and nothing on disk.
What would be costly is the opposite direction: if the engine ever lets a payload be something other than a
flat struct of fixed-size fields, every save written before that still has to be readable, so the walk's
refusal is the boundary that keeps that door shut (A7).

**Other choices made.** `Chose to rewrite the save session's commands where they lie over copying the session
first: the session this load gives a host is the save's own, and nothing a running game holds is reachable
from it, so a copy would be one per load for no reader.` `Chose an interface for the session seam over a
delegate: the remap needs three operations on it (how many, read one, write one back), and
ISavedWorldState is the same shape — one real implementation plus the sim tests' fake (A8).`

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `ISavedCommandsToCome` and the
new parameter of `World.RemapWhatWasChecked` are this task's public surface, and the sim API is all unshipped.
`src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed for the one method `SaveSession` gained with it.
The renamed-test note is T2's, answered in that entry.
`tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj` now links the sim tests' `Stocking`
payload and `StockingAction` as well as `RegisteringModule`, so the persistence test saves and loads the same
command a sim test does rather than a second payload type that could drift from it.

**Follow-ups.** `RewriteCommandPayload` has no allocation test of its own: a load copies one array per command
that carries references, which is loading work and not per-tick work, and the per-reference walk it shares
with the stores is covered by the existing `Rewrite_OverManyReferences*` tests. A command type whose payload
is written by a hand-rolled writer in a different order from its declared fields *and* carries a content
reference would have its reference mis-located; nothing in the engine or the sample packs is such a type
(`NamedPosting` is hand-written and carries none), and A7 records the boundary.

## 2026-12-19 — T5: a snapshot diff that compares content by pack and name

**What changed.** The diff no longer reads a content reference as the number it holds. `RestoredContentNames`
(`src/Economicon.Sim/RestoredContentNames.cs`) turns one state's saved ID table into the names the world it was
restored into knows that content by, and says whether the restore put a number of this run's in a saved one's
place. `WorldStateDiff.Between` gained an overload taking both states' names
(`src/Economicon.Sim/WorldStateDiff.cs:38`); where a column or field is a `ContentRef` it compares the two
`pack:name`s instead of the two integers and reports both sides as names (`StoredValue.OfTheContentNamed`,
`src/Economicon.Core/StoredValue.cs:72`, which prints as a JSON string). It returns whether the walk met a
reference the two sides number differently, and `SavedWorldStateDiff.Between`
(`src/Economicon.Persistence/SavedWorldStateDiff.cs:74`) uses that to hold back the "held in another form"
fallback it would otherwise add for a store whose bytes differ only in those numbers. The two name sources are
built once per diff and carried with the two worlds in a private `Restored` record. `StoredFields` gained
`ContentAt`/`ContentOf` so the `ContentRef` decoding stays in one place.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 31.9s` (build 8.1 s, fast tests 20.6 s,
guard scan 3.1 s). `SampleDataModSnapshotDiffTests` (5 tests, new) is one per acceptance item:
`Between_TwoSnapshotsNamingOneThingUnderTwoNumbers_ListsNothing` (the mod's load gives `sample:thing-swap` a
different dense ID, asserted in the test so it cannot silently stop proving anything),
`Between_ASnapshotRestoredOntoTheOthersNumbering_ListsNothing` (both restored onto the same live numbering, so
the saved bytes differ and the worlds do not),
`Between_TwoSnapshotsNamingDifferentThings_ListsBothByPackAndName` (`remap:stock row 1 field 0:
sample:thing-swap and sample:thing-spare`),
`Between_TwoSnapshotsHoldingAReferenceNeitherIdTableNames_ListsItAsADifference` (a dense ID past every def
either pack loads is listed, not treated as equal) and
`Between_TwoSnapshotsNamingDifferentThings_WritesBothNamesAsJsonStrings` (the visibility rule: the report
writes `{"first":"sample:thing-swap","second":"sample:thing-spare"}`). Before the fix the first read
`row 1 field 0: 8 and 10`, the third `8 and 7`, the fourth listed only row 1, the second said `held in another
form`, and the fifth wrote `{"first":0,"second":0}`. No diff golden changed: the one that exists
(`tests/Economicon.Cli.Tests/DiffJson.verified.txt`) compares a `long` crate count, and `ModStoreDiffTests`,
`DiffCommandTests` and `SnapshotDiffTests` all still pass untouched.

**Looked at.** `econ run scenarios/pack-load.json --snapshot` and `econ run scenarios/pack-mod-load.json
--snapshot` (one pack, then that pack plus the data mod), then `econ diff <base> <mod> --json`: `total`
4,000,002 differences, the first page twenty rows of `engine:autosave-grid` numbers, `next:20`, exit 0 — the
verb still reads two snapshots written under different pack lists end to end through the changed
`SavedWorldStateDiff.Between`, and no store is reported as `held in another form`. `econ inspect <base> ids
--json` shows why that is the regression half of the check and not the feature half: both snapshots carry
`engine:stores` alone and no content section, so `ContentNames` is null, `NamesNothing` holds and every
reference compares exactly as before. No shipped scenario's stores hold a content reference
(`src/Economicon.Cli/ContentReadModule.cs` registers def types and no store), so the named-reference JSON
itself is shown by the fifth test through the same `StoredValue.WriteTo` the CLI's diff report calls, not by a
verb; a scenario whose world stocks content is T7's or a game's, not this task's.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt` changed for the one factory
`StoredValue.OfTheContentNamed`, which is how a difference carries a name rather than a number.
`src/Economicon.Sim/PublicAPI.Unshipped.txt` changed for `RestoredContentNames` and the six-argument
`WorldStateDiff.Between`, this task's public surface. The `src/Economicon.Persistence` note and the
renamed-test note are T2's and T4's, answered in those entries. The new test file is named
`SampleDataModSnapshotDiffTests.cs` because `SamplePackNamesTests` only lets a test file name a sample data
pack when the file name itself carries the pack name.

**Other choices made.** `Chose to leave a reference no ID table names printing as its bare dense ID (99 and 99)
over inventing an "unnamed content 99" form: every other reader in the engine prints a nameless reference that
way, and the signal the task asks for is that the row is listed at all.` `Chose to let two states that name no
content at all compare their references as numbers, rather than calling every reference a difference: a world
with no defs has no ID table, and its numbers are all a reader has to go by.`

**Follow-ups.** The "held in another form" fallback is held back per diff, not per reference: `Renumbered` is
true for the whole walk as soon as either restore renumbered anything, so a component that both holds a
renumbered reference and differs in row order or dead-slot bookkeeping would have that form difference hidden
for that diff. Per-reference precision needs the saved numbers threaded through the walk, which the restored
worlds no longer carry. Nothing in the repo reaches it: the stores that can differ in form alone
(`Component`, `EntityIdStore`) hold no content references in any shipped content.

### Decision: how the diff reads each side's pack:name when the dense IDs differ (T5, 2026-12-19)
**Options:** (a) read each state's own saved ID table into a dense-ID-to-name lookup and compare names, which
needs no new remap machinery and leaves the snapshot bytes untouched, but has to be told when a restore
renumbered so the bytes-differ fallback does not fire on the numbering alone; (b) remap one snapshot's bytes
onto the other's numbering before comparing, which would make the existing byte comparison the whole answer,
but needs a `ContentRemap` keyed on an ID table rather than a `DefDatabase`, has to turn "content gone" into a
difference instead of T3's refusal, mutates the bytes being compared, and lives on the wrong side of the
assembly line (`ContentRemap` is internal to Sim, `SavedWorldStateDiff` is in Persistence); (c) compare against
the live content database of each world, which needs nothing new at all but is wrong (below).
**Sources:** the repo's own staged restore, read this session — `World.CheckARestoreFrom` →
`RemapWhatWasChecked` → `RestoreWhatWasChecked` (`src/Economicon.Sim/World.Restore.cs`) — which since T2 puts
every restored reference on the restoring world's live numbering, so the integers the diff reads back from the
two worlds are each world's own and not either save's; `ContentRemap.RewriteOne`
(`src/Economicon.Sim/ContentRemap.cs`), which throws `ByteFormatException` on a dense ID past the saved table,
so option (b) would have to grow a second failure mode; the moddability rule, "a dense integer means nothing
outside the run that assigned it: whatever is written out carries the string ID, or the table that maps the
integers back"; and the experiment that settled the renumbering clause — with the fallback rule keyed on
`held != there` alone, `Between_ASnapshotRestoredOntoTheOthersNumbering_ListsNothing` reported
`remap:stock: held in another form`, because both states restore onto the same live numbering (10 and 10) while
their saved bytes hold 8 and 10.
**Chosen:** (a), with each side's own saved ID table as the source. The table is what the state was written
under, so it is the only thing that can say what a number in those bytes meant; the live database names content
this run loaded that the state never held, so under (c) a number outside the state's own table would pick up a
live name and two states could be called equal over content neither of them held. A number the state's own
table does not name is reported as a difference for the same reason: it stands for content no reader can match.
(a) also keeps the diff read-only, which is what lets `econ diff` compare two saves without a world of its own.

## 2026-12-19 — T6: a save of the base pack played on with the data mod added

The goal's "Save after a mod is added" item, proved end to end as one demo instead of a unit at a time:
`tests/Economicon.Persistence.Tests/SampleDataModAddedSaveTests.cs` (4 tests, 253 ms). A world over
`samples/SampleBasePack` alone is saved — state references in a stock store, plus two commands its save session
holds for a tick that had not come — and loaded into a world whose content came from `SampleBasePack` **and**
`samples/SampleDataMod`, both opened through the public pack path (`SampleContent.Of` → `PackSet.Open` →
`ContentLoad.Of`), the mod reaching the load as one pack source among the others. No engine change was needed:
the demo is tests only, over T1 to T5.

**The fixture's renumbering, confirmed from the CLI** (`econ content ids`, this session):

```
samples/SampleBasePack/pack              samples/SampleBasePack/pack samples/SampleDataMod/pack
  6 sample:thing-parent                    6 sample:thing-parent
  7 sample:thing-spare                     7 sample:world
  8 sample:thing-swap                      8 sample.mod:thing-added
  9 sample:world                           9 sample.mod:thing-gated
                                          10 sample:thing-swap
10 content ids                            11 content ids
```

This is the sharp case, not a nudged number: `sample:thing-swap` moves 8 → 10, and the mod's own
`sample.mod:thing-added` takes 8 — the very number the save wrote for `sample:thing-swap`. A load that restores
the saved bytes as they lie therefore does not fail loudly; it silently renames the save's content to the mod's.
The fixture stocks `sample:thing-swap` and `sample:thing-parent` in state and has the session's two commands
stock `sample:thing-swap` and `sample:thing-001`. It deliberately does not stock `sample:thing-spare`, which the
mod removes: that is T3's refusal, not this demo.

**What each test pins, and the bug it catches** (acceptance items 1 to 3):
- `ReadAndRestore_OfABaseWorldsSaveWithTheDataModAdded_LeavesEveryReferenceOnTheContentItNamed` — state comes
  back naming the same content, not the same numbers; it asserts in the same test that the two runs do number
  `sample:thing-swap` differently, so it cannot pass by the mod happening to leave the numbering alone. Catches
  a restore that writes the saved bytes through.
- `Between_ABaseWorldsSaveAndTheWorldItLoadedIntoWithTheModAdded_ListsNoDifference` — the same state read as
  content: the diff by `pack:name` between the save's snapshot and a snapshot of the loaded world lists nothing
  (acceptance item 2). Catches a remap that leaves a reference naming something else.
- `Advance_AfterReplayingTheSessionsCommandsWithTheModAdded_StocksTheContentTheyNamed` — the session's two
  commands replay, nothing is rejected, and the two rows hold the content the commands named under this run's
  numbering. Catches a load that remaps the stores and hands the commands back as written.
- `Advance_OfALoadedWorldCommandedToStockTheModsOwnContent_HoldsThatContent` — the loaded world then ticks with
  the mod's own content in use (acceptance item 3), holding `sample.mod:thing-added` and `sample:thing-swap` at
  once as two different things. Catches a load that leaves the world on the saved run's content.

**Red proof.** Every one of the four was run against a break: line 189 of `src/Economicon.Sim/World.Restore.cs`
replaced with `ContentRemap? remap = null;`, which disables every remap the load does. First pass: 2 failed, 2
passed, so two of the four were not pulling their weight. The diff test passed because both snapshots then hold
the same number (8) in the stocked row, the stores' bytes are equal, and the diff short-circuits on equal bytes
without ever walking a field by name — a vacuous test, not a working remap. The mod's-own-content test passed
because the command it submits names dense 8 and the broken restore also puts 8 in the stocked row, so the row
it asserted on was right for the wrong reason. Both were strengthened: the diff test now asserts the loaded
world no longer holds the saving run's number for `sample:thing-swap` before it reads the diff, and the
mod's-content test now asserts the save's content and the mod's are two distinct references in the one world.
Second pass: all 4 failed. The experiment was reverted with `git checkout --`; `sed -n 189p` confirms the line
is back.

**No engine file, test helper or base-pack file names the mod** (acceptance item 4):

```
$ git grep -niE "sampledatamod|sample\.mod|thing-added|thing-gated" -- src samples/SampleBasePack
(no output, exit 1)
$ git grep -lniE "sampledatamod|sample\.mod|thing-added|thing-gated" -- tests | grep -viE "SampleDataMod"
(no output, exit 1)
```

The only files naming the mod are the four `SampleDataMod*Tests.cs` files, whose own names carry the mod's
folder name — which is exactly the rule `SamplePackNamesTests` enforces, and why the new file is named
`SampleDataModAddedSaveTests.cs`.

**Looked at, not only tested:** `econ content ids` over each pack list (output above), which is the same public
pack path the tests load through and shows the renumbering the whole demo rests on. The save path's own CLI
view — the pack lists and the refusal through `econ run` — is T7.

**Chose** one test file of four scenario tests over spreading the demo across the T2 to T5 files: the goal asks
for one reproducible demo of a save surviving a changed pack list, and a reader following it wants the whole
story in one place. Cheap to split later if it grows.

**Check:** `GREEN in 32.8s` (build 8.2s, fast tests 21.5s, guard scan 3.1s). The three "Notes for review" lines
are unchanged from T5 and already have their reasons in the T2, T4 and T5 entries; T6 added none.

**Follow-ups:** none new.

## 2026-12-19 — T7: the pack lists and the refusal through `econ run`

`econ run` can now be handed a save: `--load <file>` restores one into the world the scenario's packs build
before the run's first tick, and `--save <file>` writes the world the last tick left. Both lists of packs
reach both answers, and a save whose state needs content that is gone is refused whole, with the missing
list.

**What changed**

- `ScenarioRun` reads the save inside `Opened`, right after `builder.Build()` (`ScenarioRun.Start.cs:93`), and
  exposes what came of it: `Loaded`, `MissingFromTheSave` and the content `Fingerprint` a save of the world
  records (`ScenarioRun.cs:120-139`). No new exception type: `TheRunStarted` already catches
  `InvalidOperationException` to turn a bad scenario into exit 2, so a refusal thrown from the same place
  would be swallowed by it.
- `RunCommand.TheMissingSaveContentOf` prints the refusal and exits 3 (`ExitCode.SaveContentMissing`), with
  nothing on stdout but the JSON refusal when `--json` is given, mirroring `TheContentFaultsOf`. The refusal
  is `SaveRefusal` (`pass`, `what`, `message`, `packs`, `ids`), each listing bounded the repo's way
  (`Total`, `Skipped`, `Limit`, `Shown`) through `MissingPackListing` and `MissingIdListing`, and paged by
  `--from`, so a page never hides part of the result: the total counts every missing pack and name whichever
  page you read.
- `RunSummary` gained `savedWith` (the packs the save was made with, `SavedPackListing`, null where the run
  loaded none) and `saved` (the file it wrote, null where it was not asked for one); the text report gained
  the matching `Save made with N packs: ...` line beside `World built from N packs: ...`.
- A missing file or bytes that are not a save stay exit 2 with the path in the message: that is a wrong
  command line, not an answer about a world. Only missing content is exit 3.
- `--load` with `--peers` is refused: peers each play the world their own packs build.
- `RunCommand.cs` was split, its printing moved to `RunCommand.Say.cs` (the `RunCommand.Peers.cs` precedent);
  the file had passed the guard's 400-line limit.

### Decision: how a save reaches `econ run` (T7, 2026-12-19)
**Options:**
- A `--load`/`--save` pair of options on the run verb (chosen). `RunOptions` and the verb table already carry
  per-run switches of exactly this shape (`Verbs.cs`, the run verb's `--snapshot`, `--watch`, `--from`), and
  `src/Economicon.Cli/ScenarioFile.Commands.cs:181` shows the scenario format's settings are parsed per
  field, so nothing in the format moves. Any save can be run against any scenario, which is what the owner's
  check 3 needs (save with the mod, load against a pack list without it).
- A scenario-file field. `ScenarioFile.Format` would go from 3 to 4 and every scenario fixture in
  `tests/` and `samples/` would be rewritten; it also ties a save to one scenario file, so the owner's check
  would need two scenarios written by hand instead of one command line.
**Sources:** the repo as it stands, opened this session: `src/Economicon.Cli/Verbs.cs` (the run verb's option
table), `src/Economicon.Cli/RunCommand.cs` (`TheCommandLine`), `src/Economicon.Cli/ScenarioFile.cs` (the
format number and its settings). No external source applies: this is the shape of our own CLI.
**Chosen:** the options, recorded as assumptions A2 (`--load`) and A9 (`--save`).
**To change it later:** a scenario field can be added on top without touching either option; the options keep
working beside it. The cost is one more field and a format bump, no behavior.

**Tests** (`tests/Economicon.Cli.Tests/RunSaveTests.cs`, `SampleDataModSaveTests.cs`, sharing `SaveRuns.cs`):

- `Run_WithNoSaveToLoad_LeavesThePacksItWasSavedWithOutOfItsAnswer` — `savedWith` is null, not an empty list.
- `Run_WithASaveMadeWithAPackNothingInItsStateNeeds_LoadsItAnyway` — goal.md's "Removing an unused pack
  permits loading". Catches a load that compares pack lists instead of the content the state names.
- `Run_WithASaveOfAWorldThatHasAlreadyTicked_CountsTheTicksThisRunPlayed` — see the tick fix below.
- `Run_WithASaveFileThatIsNotThere_ExitsWithTheUsageError`, `Run_WithAFileThatIsNotASave_ExitsWithTheUsageError`,
  `Run_AsPeersWithASaveToLoad_ExitsWithTheUsageError` — the three command lines that are not about a world.
- The mod's six: the refusal's text and exit 3 with nothing on stdout, the refusal JSON field for field, the
  same refusal paged at page size 1 over `--from 0` and `--from 1`, both pack lists in the text report,
  `savedWith` in the JSON, and `Start_WithASaveWhoseStateNeedsAPackThatIsGone_LeavesTheWorldItsPacksBuilt`
  (the world is at tick 0 and `Loaded` is null when the refusal stands: nothing of the save reached it).

**A tick count the demo caught.** Running the demo by hand showed the loaded run reporting `4 of 2 ticks` and
`"ticksRun":4` on a two-tick scenario: `TicksRun` is the world's tick, and a world restored at tick 2 that
plays 2 more stands at 4. Wrong on an input this goal's own use reaches, so it was fixed in this task:
`ScenarioRun.TicksPlayed` (world tick minus `StartedAtTick`, the tick a restore left the world at) is what the
report and the summary count, the same way `EngineSuite.ReplayLoad` already counts `ticksPlayed` past its
fill. `TicksRun` stays the world's own count, which is what the failure bundle bounds a failing tick with.

**The exit 3 demo, for the owner's summary.** All from the repo root, with the two scenarios in `tmp/t7-demo/`
(`with-mod.json` over `samples/SampleBasePack/pack` and `samples/SampleDataMod/pack`, `base-only.json` over the
base pack alone, both 2 ticks, seed 1; `base-only-page1.json` is `base-only.json` with `settings.pageSize` 1):

```
$ dotnet run --project src/Economicon.Cli -- run tmp/t7-demo/with-mod.json --runs tmp/t7-demo/runs \
    --save tmp/t7-demo/state.esav
Ran 'demo:with-mod': 2 of 2 ticks of 2 systems, seed 1. Pass.
World built from 2 packs: sample 1.0.0, sample.mod 1.0.0
(exit 0)

$ dotnet run --project src/Economicon.Cli -- run tmp/t7-demo/base-only.json --runs tmp/t7-demo/runs \
    --load tmp/t7-demo/state.esav
Restoring a world: its saved state refers to content the content loaded here has not. Packs that are gone: 1
(sample.mod). Content that is gone: 2 (sample.mod:thing-added (1 in state), sample.mod:thing-gated (1 in state)).
Nothing was loaded. 1 pack missing:
  sample.mod
2 names missing:
  sample.mod:thing-added: 1 in state, 0 in commands
  sample.mod:thing-gated: 1 in state, 0 in commands
(exit 3, nothing on stdout)

$ ... --load tmp/t7-demo/state.esav --json
{"pass":false,"what":"save-content","message":"...","packs":{"total":1,"skipped":0,"limit":20,
"shown":["sample.mod"]},"ids":{"total":2,"skipped":0,"limit":20,"shown":[{"name":"sample.mod:thing-added",
"stateReferences":1,"commandReferences":0},{"name":"sample.mod:thing-gated","stateReferences":1,
"commandReferences":0}]}}
(exit 3)

$ ... run tmp/t7-demo/base-only-page1.json ... --load tmp/t7-demo/state.esav --json --from 0   # and --from 1
page 1: ids.total 2, ids.skipped 0, shown [thing-added]; page 2: ids.total 2, ids.skipped 1, shown
[thing-gated] (and packs.shown empty, packs.skipped 1, packs.total 1)
(exit 3 on both: the pages together list every name once and the total counts them all)

$ dotnet run --project src/Economicon.Cli -- run tmp/t7-demo/with-mod.json --runs tmp/t7-demo/runs \
    --load tmp/t7-demo/state.esav
Ran 'demo:with-mod': 2 of 2 ticks of 2 systems, seed 1. Pass.
World built from 2 packs: sample 1.0.0, sample.mod 1.0.0
Save made with 2 packs: sample 1.0.0, sample.mod 1.0.0
(exit 0; with --json, "savedWith":{"total":2,...,"shown":[{"id":"sample","version":"1.0.0"},
{"id":"sample.mod","version":"1.0.0"}]} and "saved":null)
```

**Looked at, not only tested:** every command above, run by hand through the `econ` CLI, and the loaded run's
report after the tick fix (`2 of 2 ticks`).

**The sample data mod now gates content of its own.** For the refusal to have anything to refuse, a base+mod
world's state had to hold references to mod-only content: the base pack's `sample:things` store gained a
fifth column (the def each thing needs) and the mod's patch of `sample:thing-001` also sets
`sample.mod:thing-gated`, with `sample:thing-002` pointed at `sample.mod:thing-added`. That is why the three
`SampleDataMod` goldens under "Notes for review" were re-recorded again: the patch changed the pack's
canonical form and so its fingerprint (`0xB9D566F6FBC76A12` to `0x2E3C2E0D486B35BD`) and content hash.
`econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack` reports no faults. The same
patch moved two lines in `changes.json`, so three `[TestCase]` line numbers in
`SampleDataModDefPrintTests.cs` were bumped (77 to 84, 85 to 92): the test asserts where a def came from, and
it came from a line further down.

**Other notes for review this task added:** `HelpCommandTests.TheRunVerbsOptions` lists two more options
(`--load`, `--save`), which is the declared list of what the verb takes, not a loosened test. The other
"Notes for review" lines are unchanged from T2, T4 and T5 and have their reasons in those entries.

**Check:** `GREEN in 52.2s` (build 26.3s, fast tests 22.5s, guard scan 3.4s), and
`Economicon.Cli.Tests` 87/87 over the save, run-command and summary filters.

**Follow-ups:** none new.

## 2026-12-19 — T8: the remap measured in `econ bench`, with its first baseline

**What changed.** `econ bench engine` has a new scenario, `engine:save-remap`. It writes one save of
`autosave-load`'s world under one pack list and loads it back, once per measured tick, into a world built
under another pack list, so every content reference in the save has to be renumbered before restore writes
it. The world it loads into holds a 100,000-row content-reference store, so each load remaps 100,000
references. New: `SaveRemapContent` (the two databases and the reference rows), `SaveRemapModule` (the
store), `EngineSuite.SaveRemap.cs` (the scenario), `SavedWorldLoad.Faults.cs` (the fault lines, split off so
`SavedWorldLoad.cs` stays under the file-length limit). `SavedWorldLoad` took an optional content fixture
rather than being copied: with none it builds exactly the world `engine:save-load` built, so that scenario's
baseline is untouched.

### Decision: how the remap is measured and told apart from the load it sits inside (T8, 2026-12-19)
**Options:**
- *A pair of scenarios with an added-cost limit against `engine:save-load`.* The suite already has pair
  helpers, and the median difference reads as "what the pack change costs". But the two passes do not build
  the same world (the remap one carries a 20,000-def database and a 100,000-row store the other has not), so
  the difference is the world as much as the remap, and it needs two baselines where the goal asks for one.
- *One scenario, the remap stage judged on its own.* Save and load already run as five profiler stages (read,
  decompress, check, remap, restore) and the pass already reports each stage's nanoseconds, so the remap's
  cost comes out separated by construction, with no second pass and no second baseline. Judged per measured
  load (total remap nanoseconds / loads) against the 20 ms a load is allowed, so one slow remap cannot hide
  behind eight fast ones.
**Sources:** the repo's own stage timing (`SaveZones.Remap`, opened by `SaveLoad.ReadTheSave`, reported as
`remapNanoseconds`), and the five recorded runs below; no external source needed, the trade-off is between
two shapes this repo already has.
**Chosen:** one scenario. The stage timing is the measurement the goal asks for, exactly, and it cannot be
confused with the cost of the bigger world. The scenario's median is recorded beside `engine:save-load`'s for
context, but nothing is judged on the difference.

**The fixture.** The save is written by a run built on the `contentread` pack alone (20,000 defs) and read
back by a run built on that pack plus a one-def pack `benchremap`, whose id sorts before `contentread` and
which depends on nothing, so it loads first and shifts every one of the 20,000 defs' dense ids up by one.
Its def is a `contentread:thing`, so the extra pack adds no def type. The fixture refuses to start if the two
loads give the first def the same dense id, so the scenario can never quietly measure a no-op remap.

**How a load is checked.** The two runs number content differently by design, so the state hash cannot be the
test here. Instead the world a tick loads into starts with every reference row unwritten, and after the load
all 100,000 rows must equal this run's reference for the def that row names. That proves the restore wrote
and the remap renumbered; a remap that skipped references is exactly how this measurement could flatter
itself. The pass fails the scenario if one row comes back on the saving run's numbering.

**Numbers (owner's PC, Release, AMD Ryzen 9 9950X3D, 16 logical processors).** Baseline recorded from five
runs, each a new process: median **80,877,100 ns**, 99th percentile **102,204,200 ns**, maximum
**102,204,200 ns** — that is 9 loads of a 7,670,496-byte save per pass. Beside it, in the same sitting:
`engine:core-load` median **1,435,500 ns**, 99th **1,754,000 ns**, maximum **2,057,900 ns** (goal.md asks for
4 ms / 6.9 ms / 13.9 ms, so it is well inside), and `engine:save-load` median **73,084,800 ns**. The remap
stage itself cost 18.7 to 29.5 ms per pass across the six runs, i.e. **2.1 to 3.3 ms of each load**, against
the 20 ms a load is allowed. The judged run after recording passed at median 88,905,100 ns (+9.9 % against
the baseline, inside the 2 s budget) and exited 0.

**Looked at, not only tested.**

```
$ dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:save-remap --json
"scenario":"engine:save-remap", "passes":true, median 81381800 ns, +0.6 % against its baseline
"produced":"loaded 7670496 bytes 9 times, 9 of them with all 100000 references on this run's numbering,
            0 of them not, from a save written at tick 100 over another pack list"
counts: loadsMeasured 9, loadsWhoseReferencesCameBackOnThisRun 9, referencesNotOnThisRunsNumbering 0,
        referencesRemapped 900000, remapNanoseconds 18678300, saveBytes 7670496
```

**Notes for review this task added:** none. `benchmarks/baselines.jsonl` gained exactly one line, the new
scenario's, and no existing line changed (`git diff --stat`: 1 insertion, 0 deletions) — the first baseline
for a new scenario, as goal.md allows.

**Check:** `GREEN in 44.2s` (build 19.7s, fast tests 21.0s, guard scan 3.5s). Tests proving the acceptance:
`BenchJson_TheSaveRemapScenario_ReportsTheRemapStageAndEveryReferenceBackOnThisRun` (slow),
`Scenarios_TheEnginesSuite_HoldSaveRemapAtSaveLoadsTicksAndTheSameLoadBudget`, the three `RemapFaults_*` and
the three `RemapCostFaults_*` tests, and the pinned scenario lists in `EngineSuiteTests` and
`EngineSuiteRegistrationTests`.

**Follow-ups:** none new.

## Adversary round 1 (2026-12-19, commit d235ccf9)

**Verdict: FIX FIRST.** The adversary's own clean `check.ps1 -Full` was GREEN in 823.6s (build 11.3s, all
tests 808.6s, guard scan 3.7s).

**Finding 1 (goal gap and bug, accepted — now T9).** `ContentRemap.NeededFor`
(`src/Economicon.Sim/ContentRemap.cs:67`) returns no remap when `defs.Count == 0`, so a world built over no
content at all skips the whole remap *including the missing-content check*. `World.CheckARestoreFrom`
(`src/Economicon.Sim/World.Restore.cs:188-195`) then treats the save as remapped and restores the saved dense
IDs verbatim: every `ContentRef` in stores, components and queued command payloads points at a number this run
never issued, with no missing list and exit 0. That breaks the *Done when* item "Save after a needed mod is
removed" for the case where the removed set is every pack. Reproduced through the goal's own path:
`econ run <scenario with "packs": []> --load <save naming sample and sample.mod> --json` exits 0 with
`"pass": true`, `packs.total 0` and `savedWith.total 2`, where removing only the mod correctly exits 3. The
adversary's probe `Restore_IntoAWorldOverNoContentAtAll_IsRefused` fails on this commit (restored reference =
content 8 for saved content 8, no refusal) and passes once `|| defs.Count == 0` is dropped, with
`tests/Economicon.Sim.Tests` still 1240/1240 green — nothing in the suite pins the current behaviour either
way. The branch is untested in both directions here. The A4 assumption text and the two doc comments present
the empty-world skip as intended but give no reason it is safe, so T9 corrects them with the fix.

**Local full gate, this session: RED once, then clean.** `check.ps1 -Full` here failed
`ServedOrdersTests.SubmitCommand_OfWhatTheWorldCannotApply_IsRefused_AndNothingIsQueued("testmod:no-such-order", …)`
with "Unable to read beyond the end of the stream" and exit 3 instead of 0, while the adversary's full gate
was running concurrently on the same PC. The four cases pass on their own re-run (184 ms), the adversary's own
full gate was green, and CI on the branch head (run 50473939982) is green. No serving or order file is in this
goal's diff (`git diff --name-only origin/main...HEAD | grep -iE "serv|order"` is empty), so this is a
pre-existing served-CLI test that flakes when the PC is loaded, not this goal's work. Follow-up, not a task.

**Follow-ups from the round's non-blocking notes (none of them reached by this goal's use):**
- `ServedOrdersTests` can read past the end of its stream when the PC is heavily loaded; the workflow doc
  asks for checks that hold on a busy machine. Pre-existing, in M2's serving code.
- Both ordinal sorts in the refusal path (`WhatIsMissing`'s `Array.Sort`, `PacksGoneOf`'s
  `gone.Sort(StringComparer.Ordinal)`) can be deleted with every test still green: the list's order is
  untested. It stays deterministic today (saved dense-ID order), but a later rewrite to a dictionary walk
  would not be caught. Worth a pinned-order test.
- `--from` offsets the missing-pack listing and the missing-id listing with one value; separate paging of the
  two listings is the natural next request.
- A table store's unused rows count as state references (the walk uses `RowCount`, not a live-row count), so
  a missing-content count can exceed the references a game actually uses.
- `CommandPayloadLayout` walks only top-level declared fields, so the first command input with a nested
  `[ByteFormat]` struct forces a recursive rewrite (today it is refused at registration, per A7). Content
  references carried by sim events or published views are not remapped at all.
- `PacksGoneOf` is O(missing ids × missing packs) through `List.Contains`; refusal path only, tiny lists.
- Remap cost is linear at ~22 ns a reference, so the 20 ms per-load budget holds to roughly 900k references;
  10M references in one world would cost ~222 ms per load (Debug). Fine for this goal's size.

**Probes that held:** the removed-mod refusal (exit 3, exactly the two missing ids with their counts, nothing
restored); paging with `pageSize: 1` and `--from 1` / `--from 5` never losing part of the refusal; identical
hash trails at worker thread counts 1, 2 and 4; two killed mutations (`RewriteOne`'s count, `NameTheContent`'s
`ReferenceEquals` guard); `core-load` median 1.4657 ms / p99 1.6844 ms / max 1.8154 ms at 0 allocated bytes and
`save-remap` at 2.36 ms of remap per load against the 20 ms budget; 100k / 1M / 10M references at 22.4 / 22.7 /
22.2 ns each with zero allocation per reference; `git grep -n "sample\.mod\|SampleDataMod" -- src
samples/SampleBasePack` empty, with the mod reached only through `ContentLoad.Of(...)`; no process-file,
`quality/`, `scripts/` or CI change in the diff and exactly one added baseline line.

**Risk the adversary raised, recorded not actioned:** `CommandType<TInput>` now throws at registration for an
input whose fields hold a struct of their own, or a `ContentRef` after a field of unknown size. That narrowing
of the public module API is A7's decided trade-off, documented on `AddCommandType`, with flattening the
payload as the workaround; no game repo in this goal's scope registers such a payload.

## 2026-12-19 — T9: a save loaded into a world over no content at all is refused

**The bug (adversary round 1, finding 1).** `ContentRemap.NeededFor` returned no remap when
`defs.Count == 0`, alongside the two genuine skips (a save that names no content, a save whose every name
still holds its saved dense ID). `World.CheckARestoreFrom` reads "no remap" as "nothing to rewrite", so a save
that names content loaded into a world with an empty content database was restored verbatim: the saved dense
IDs went straight into a world that never issued them, with no missing list and no refusal. `econ run
<scenario with no packs> --load <save> --json` exited 0 and reported `pass: true`.

**Why that skip was unsafe.** The other two skips are true statements about the references: there are none to
rewrite, or they already point where they point. An empty content database is the opposite — it is every pack
of the save gone at once, so *every* reference the save holds is missing. The work it needs is exactly the
walk that counts missing references and refuses the load. Treating "nothing to map to" as "nothing to map" let
a dense ID mean something outside the run that assigned it, which is the one thing the ID table exists to
prevent (design §4.3).

**The fix.** Dropped `|| defs.Count == 0` from `ContentRemap.NeededFor` (`src/Economicon.Sim/ContentRemap.cs`).
With an empty database every `TryGetSlot` misses, so every saved entry is `Gone`, `moved` is true, the remap is
built, the walk counts the references and `WhatIsMissing()` returns the full list — the ordinary gone-pack
path, with nothing special-cased. Summaries on `NeededFor` and `World.RemapWhatWasChecked` now say an empty
world is not one of the skip's cases. Nine lines of source; the behavior change is entirely in which path the
load takes.

**Tests (red first, then green).**
- `SampleDataModRestoreRemapTests.Restore_IntoAWorldOverNoContentAtAll_IsRefused` — the adversary's probe name,
  kept verbatim. Saves a base-pack world holding one `ContentRef`, restores into a world over
  `DefDatabase.None()`, and asserts the `ByteFormatException` names the def and "1 in state", the world's
  pre-load number is intact, the reference is still `ContentRef.None`, and the world ticks on. Fails with
  "Expected: <ByteFormatException> But was: null" when the fix is reverted.
- `RemapWhatWasChecked_IntoAWorldOverNoContentAtAll_ListsEveryPackAndNameWithItsReferences` — the full list:
  both packs (`sample`, `sample.mod`) and all three referenced names with their state and command counts, in
  ordinal `pack:name` order. Fails "Expected: not null But was: null" when reverted.
- `NeededFor_OfASaveThatNamedNoContent_IsNoRemap` and
  `NeededFor_OfASaveWhoseEveryNameStillHasItsSavedNumber_IsNoRemap` pin the two remaining skips, which were
  only covered indirectly before. (A save that names no content carries a null ID table, so that is what the
  first passes; `ContentNamesOf(DefDatabase.None())` throws by design and is not what such a save looks like.)
- `SampleDataModSaveTests.Run_WithASaveLoadedOverNoPacksAtAll_LoadsNothingAndNamesTheContentThatIsGone` — the
  CLI criterion: exit `SaveContentMissing` (3), empty stdout, the gone pack and both names with their counts in
  the error. It asserts one gone pack, not two: `PacksGoneOf` names only the packs of *referenced* missing ids,
  and that scenario's saved state refers to the mod's defs alone, so the base pack is absent for the same
  reason it always was — a pack nothing needs never blocked a load.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` green in 33.9 s (build 8.0 s, fast tests 22.1 s, guard
scan 3.8 s). The remap fixture is 19/19 in 352 ms, `InspectContentQueryTests` 6/6 in 290 ms. Looked at it
through the CLI, not only the tests: `econ run tmp/t9/with-packs.json --save tmp/t9/state.esav` passed over one
pack, then `econ run tmp/t9/no-packs.json --load tmp/t9/state.esav --json` printed "Nothing was loaded. 1 pack
missing: sample / 2 names missing: sample:thing-001: 1 in state, 0 in commands; sample:thing-002: 1 in state,
0 in commands", gave `{"pass":false,"what":"save-content",…}` and exited 3, where the same two commands exited 0
with `pass: true` before the fix.

**The one rewritten test (reason for its "Notes for review" line).**
`InspectContentQueryTests.Inspect_OfADefWithNoPackNamed_SaysTheWorldItInspectsHoldsNoDefs` is renamed to
`Inspect_OfADefWithNoPackNamed_SaysWhichContentTheSnapshotNeeds`, because T9 changes exactly that behavior:
`econ inspect <snapshot> <def>` with no `--pack` builds a world over no content and restores the snapshot into
it, which is the bug's own path. It used to reach the def lookup and answer "this world holds no defs" (exit 1);
it now refuses the restore and names the pack and the content the snapshot needs (exit 3, via
`InspectCommand`'s `ByteFormatException` catch). The new expectation is the more useful one — it tells the
caller which `--pack` to pass — and the test still fails if the refusal stops naming the content.

**Checked, unchanged:** `src/Economicon.Cli/SavedWorldLoad.cs`. The `save-load` bench pass builds worlds over no
content on *both* sides, so its saves name no content and it still takes the `savedNames is null` skip; T8's
baseline is untouched.

Chose dropping the early return over special-casing an empty database in `World.CheckARestoreFrom`: the gone-pack
path already produces exactly the right refusal, so the fix is a deletion rather than a second code path to test.

## Adversary round 2 (2026-12-19, commit 7b8487af)

**Verdict: SHIP.** Round 2 confirmed round 1's single blocking finding (T9) and swept nothing new, as the
workflow doc asks of a second round. No findings.

**The fix is pinned.** The adversary reverted exactly the fix — re-added `|| defs.Count == 0` to
`ContentRemap.NeededFor` (`src/Economicon.Sim/ContentRemap.cs:68`), nothing else — and four tests across two
projects went red, green again with it restored:
`Restore_IntoAWorldOverNoContentAtAll_IsRefused` ("Expected: <ByteFormatException> But was: null"),
`RemapWhatWasChecked_IntoAWorldOverNoContentAtAll_ListsEveryPackAndNameWithItsReferences` ("Expected: not null
But was: null"), `Inspect_OfADefWithNoPackNamed_SaysWhichContentTheSnapshotNeeds` (exit 1, the old
"holds no defs" answer) and `Run_WithASaveLoadedOverNoPacksAtAll_LoadsNothingAndNamesTheContentThatIsGone`
(exit 0, "Pass.", empty error).

**Every T9 acceptance item confirmed**, the CLI criterion by hand rather than from the write-up: a save over
both packs then `econ run <scenario with "packs": []> --load <save> --json` printed the gone pack and both gone
names with their state and command counts and exited 3, where round 1 saw exit 0 with `pass: true`. A4 is
corrected in questions.md with the reason; the fix and its reason are in progress.md.

**Mutations and the other direction.** "Always build a remap" was killed by
`NeededFor_OfASaveWhoseEveryNameStillHasItsSavedNumber_IsNoRemap`, so the common-load skip is pinned by the
test T9 added. Dropping `savedNames.Count == 0` alone left the suite green, which is not a finding: with a
count of zero the loop body never runs, `moved` stays false and `NeededFor` returns null regardless — a
redundant fast-out, behaviour-equivalent. The adversary also probed that the fix does not *over*-refuse: a save
that names content but holds no live reference to any of it still loads over an empty content database, the
world ticks on. Suite 1243/1243 at HEAD.

**Adjacency.** `SavedWorldLoad.cs:93` builds the saving world with `content?.Saved ?? DefDatabase.None()` and
writes no content section, so a `save-load` bench pass still takes the `savedNames is null` skip and T8's
baseline is untouched; the slow `save-remap` budget scenarios passed. The only other content-less worlds in
`src/` never restore a content-naming save (`ReplayedRun` rebuilds and replays rather than restoring). The
inspect rename's new expectation is the better behavior: with no `--pack` the command now names the pack and
`pack:name` the snapshot needs instead of answering "this world holds no defs", which tells the caller which
`--pack` to pass. No process file, `quality/`, `scripts/`, CI or package change in the diff since round 1; the
guard notes are round 1's, each with its reason.

**The full gate on this PC, and why it was red once.** `check.ps1 -Full` was RED in 1,353.5 s in this session
with three full gates and a game sharing the PC, on
`BaseBuildCacheTests.Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree`: its setup shells
out to `dotnet build --configuration Release` under a hard 120 s timeout and got "Making a base build took
longer than 00:02:00 and was stopped" instead of the message it asserts. The adversary's own `-Full` was red on
the same cause in `EconsReleaseBuild_*`, which shares that setup. Re-run alone, `BaseBuildCacheTests` is 8/8 in
6 m 54 s — the build itself took minutes under that load, so the 120 s cap, not the code, is what failed. No
quality-test file is in this goal's diff (`git diff --name-only origin/main...HEAD | grep -iE
"quality.tests|BaseBuildCache"` is empty) and round 1's full gate was green. Re-ran `-Full` clean afterwards for
the summary's check line. Pre-existing; a follow-up, not a task.

**Follow-ups added by round 2 (none reached by this goal's use):**
- The adversary's over-refusal probe — a save that names content it does not reference still loads over no
  content at all — is worth keeping in `SampleDataModRestoreRemapTests`; nothing in the suite pins that side
  of the new branch.
- `WorldStateJson.Content.cs:88` ("this world is running on no content, so it holds no defs") lost its only
  coverage to the inspect rename. The branch is still reachable from a live content-less world's `def/` query
  and deleting it would only swap in the generic "holds no def 'x'" refusal at the same exit code, so nothing
  is hidden; worth one line of coverage.
- `BaseBuildCacheTests` and `EconsReleaseBuild_*` share a 120 s `dotnet build` timeout that only holds on a
  quiet PC, which the workflow doc asks against. Raising it or making it load-aware is pre-existing M2 work.
