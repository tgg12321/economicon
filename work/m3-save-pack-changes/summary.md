# Saves that survive mod changes

## For the owner
**What changed for you:**
- Your saves keep working after you add a mod
- Removing a needed mod stops the load and names what is missing
- A removed mod nothing used still lets the save load

**Before you merge:**
- Your trade game needs no change for this; it uses none of the parts that moved
- Every check on GitHub is green on the final version

## Details

### What was built

A save now records which packs the world was running and a fingerprint of their content, beside the module
versions and content ID table M2 already wrote. On load, every content reference in the world's state — table
store columns, entity component fields — and every content reference in the commands the save still holds is
translated through the save's own ID table: saved number to `pack:name`, then `pack:name` to the number this
run gave it. State that was saved under one pack list comes back naming the same content under another.

When the loading run has no content for a name the save needs, the load is refused before anything is
restored: the world is untouched and keeps ticking. The refusal lists every missing pack and every missing
`pack:name` with the number of state references and command references to each, in a stable order, and the
public load call returns that same list so a game can decide what to do rather than only see an error. A pack
that is removed but that nothing in the state refers to does not block the load, and a changed fingerprint
alone never refuses a save. The snapshot diff compares content by `pack:name` through each side's own ID
table, so two snapshots that hold different numbers for the same content show no difference.

**How to see it working.** From the repo root, with two scenarios in `tmp/t7-demo/` (`with-mod.json` over
`samples/SampleBasePack/pack` and `samples/SampleDataMod/pack`, `base-only.json` over the base pack alone,
both 2 ticks, seed 1):

```
dotnet run --project src/Economicon.Cli -- run tmp/t7-demo/with-mod.json --runs tmp/t7-demo/runs \
    --save tmp/t7-demo/state.esav
  -> Ran 'demo:with-mod': 2 of 2 ticks of 2 systems, seed 1. Pass.
     World built from 2 packs: sample 1.0.0, sample.mod 1.0.0        (exit 0)

dotnet run --project src/Economicon.Cli -- run tmp/t7-demo/base-only.json --runs tmp/t7-demo/runs \
    --load tmp/t7-demo/state.esav --json
  -> {"pass":false,"what":"save-content", ... "packs":{"total":1,...,"shown":["sample.mod"]},
      "ids":{"total":2,...,"shown":[{"name":"sample.mod:thing-added","stateReferences":1,
      "commandReferences":0},{"name":"sample.mod:thing-gated","stateReferences":1,
      "commandReferences":0}]}}                                       (exit 3, nothing on stdout)

dotnet run --project src/Economicon.Cli -- run tmp/t7-demo/with-mod.json --runs tmp/t7-demo/runs \
    --load tmp/t7-demo/state.esav
  -> World built from 2 packs: sample 1.0.0, sample.mod 1.0.0
     Save made with 2 packs: sample 1.0.0, sample.mod 1.0.0          (exit 0)

dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:save-remap --json
  -> "passes":true, 100,000 references remapped per load, all back on this run's numbering  (exit 0)

dotnet run --project src/Economicon.Cli -- content ids samples/SampleBasePack/pack
dotnet run --project src/Economicon.Cli -- content ids samples/SampleBasePack/pack samples/SampleDataMod/pack
  -> the renumbering the whole demo rests on: sample:thing-swap moves 8 -> 10 and the mod's
     sample.mod:thing-added takes 8, the very number the save wrote for sample:thing-swap
```

The mod-added proof is `tests/Economicon.Persistence.Tests/SampleDataModAddedSaveTests.cs` (4 tests): a base-pack
world's save loaded into a base+mod world, every reference back on the content it named, the diff by
`pack:name` showing nothing, the save's two waiting commands replaying onto the right content, and the loaded
world then ticking with the mod's own content in use. The paging of the refusal, both pack lists in the report
and the exit 3 path are in `tests/Economicon.Cli.Tests/SampleDataModSaveTests.cs` and `RunSaveTests.cs`.

**A mod can reach it.** The sample data mod is loaded only through the public pack path
(`SampleContent.Of` -> `PackSet.Open` -> `ContentLoad.Of`). No engine file, test helper or base-pack file
names it: `git grep -niE "sampledatamod|sample\.mod|thing-added|thing-gated" -- src samples/SampleBasePack`
is empty (exit 1).

**The remap budget** (owner's PC, Release, AMD Ryzen 9 9950X3D). `engine:save-remap`: median
**80,877,100 ns**, 99th percentile **102,204,200 ns**, maximum **102,204,200 ns** for 9 loads of a
7,670,496-byte save per pass. The remap stage itself is **2.1 to 3.3 ms of each load** against the 20 ms a
load is allowed. Beside it, `engine:core-load` median **1,435,500 ns**, 99th **1,754,000 ns**, maximum
**2,057,900 ns** (goal.md allows 4 / 6.9 / 13.9 ms), and `engine:save-load` median **73,084,800 ns**. The
remap costs about 22 ns a reference and allocates nothing per reference. One line was appended to
`benchmarks/baselines.jsonl` and no existing baseline line changed. The full gate was around 820 s before this
goal and around 840 s after it, within the run-to-run spread on this PC.

### The adversarial review

**Round 1** (commit `d235ccf9`): **FIX FIRST**, one blocking finding. `ContentRemap.NeededFor` returned no
remap when the loading world's content database was empty, so a save that named content loaded into a world
over no content at all skipped the whole remap *including* the missing-content check and restored the saved
numbers verbatim, with no missing list and exit 0. That broke the goal's "Save after a needed mod is removed"
item for the case where every pack is the removed set. Fixed as T9 by dropping that one condition, so an empty
database takes the ordinary gone-pack path.

**Round 2** (commit `7b8487af`): **SHIP**, no findings. The adversary reverted exactly the fix and four tests
across two projects went red, green again with it restored; it re-ran the CLI criterion by hand (exit 3 with
the full missing list where round 1 saw exit 0 and `pass: true`); it killed a mutation that made the remap
unconditional; and it probed the other direction, that a save naming content it does not reference still loads
over an empty database, so the fix does not over-refuse. Adjacency confirmed: the benchmark's own save path
still takes the "names no content" shortcut, so the stored baseline is untouched.

**Disagreements:** none. One mutation the adversary tried left the suite green — dropping the
`savedNames.Count == 0` condition — and it agreed that is not a finding: with a count of zero the loop never
runs and the function returns the same answer either way.

### Assumptions made (each one reversible)

- **A1** — Content only a waiting order needs is listed on its own line. Chose two counts per missing name, so
  the state count stays exactly the state references the goal asks for and command references are counted apart.
- **A2** — You can point the engine at a save to load without editing a scenario: a command-line option rather
  than a new scenario field.
- **A3** — Saves made before this work still load: the save format version stays 1 and the reserved slots are
  filled, rather than raising the version.
- **A4** — A load with the same content as the save does no extra work: the walk is skipped only when the save
  names no content, or when every name it holds still has its saved number. (Corrected by T9: an empty content
  database is no longer one of those cases.)
- **A5** — A refused load hands the game the list instead of only an error: the public call returns the
  missing list.
- **A6** — A mod counts as missing only when none of its content is there, so what a player is told matches
  what has to be put back.
- **A7** — A waiting order the engine cannot read is refused when the game starts, not silently at load time.
  This narrows the module API: an order whose fields hold a struct of their own is refused when it is
  registered, with flattening the payload as the way round it.
- **A8** — The waiting orders of a save are fixed up in the save's own copy, never a running game's.
- **A9** — You can tell the engine to save the world a run ends with, through a command-line option.

### Decisions recorded along the way

- Save head layout: the replay's layout in the save's own order, fingerprint block before the module list, so
  the reader holds the hash and packs until the modules are read.
- The remap: rewrite copies of the saved bytes on the worker, store by store, before anything is restored —
  the copy is what makes the load atomic and keeps the saved state re-readable, and it costs about what the
  walk does.
- The missing list: returned to the caller, ordered by `pack:name` (ordinal) and de-duplicated, so the same
  save missing the same content gives the same list on every machine; the message spells at most eight of each
  and then says how many more.
- Finding content references in command payloads: a walk of the declared fields at registration, so there is
  no new public surface a module must use correctly and nothing is paid per load.
- The diff: each side's own saved ID table as the source for `pack:name`, not the live content, because the
  table is the only thing that can say what a number in those saved bytes meant.
- T9: dropped the early return rather than special-casing an empty database in the restore check, so the fix is
  a deletion and not a second code path to test.
- One test file of four scenario tests for the mod-added demo, rather than spreading it across the unit files.

### Notes for review from the gate (each with its reason)

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed — `StoredValue.OfTheContentNamed`, the stored value a
  remapped reference is written as. Additive.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed — `ISavedWorldState.ContentNames` and
  `World.RemapWhatWasChecked`, the saved content names and the new load phase. The sim API is all unshipped.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed — the save's content fingerprint and pack
  slots, the missing list a read returns, the pack limit, and the payload replacement a command fix-up needs.
  `SaveMetadata.ContentFingerprint` and `PackCount` were replaced by `Content`, and `SaveLoad.ReadTheSave()`
  now returns the missing list instead of nothing. All unshipped API, and nothing outside the engine uses it.
- Test renamed: `Ids_OfASnapshotTakenBeforeTheContentDatabaseExists_HasTheStoreSectionAlone` ->
  `Ids_OfASnapshotOfAWorldBuiltOverNoPack_HasTheStoreSectionAlone` — the old name claimed a snapshot is taken
  before a content database exists, which this work makes false; a second test was added for a world built
  over a pack.
- Test renamed: `Inspect_OfADefWithNoPackNamed_SaysTheWorldItInspectsHoldsNoDefs` ->
  `Inspect_OfADefWithNoPackNamed_SaysWhichContentTheSnapshotNeeds` — T9 changes exactly that behaviour. The
  command used to answer "this world holds no defs"; it now names the pack and the content the snapshot needs,
  which tells the caller which pack to pass.
- Three `SampleDataMod` golden files re-recorded (`SampleDataMod.Validate.verified.txt`,
  `SampleDataMod.ValidateJson.verified.txt`, `SampleDataMod.CanonicalForm.verified.txt`) — the mod now gates
  content of its own, so a base+mod world's state holds references to mod-only content for the refusal to have
  anything to refuse. That patch changed the pack's canonical form and so its fingerprint
  (`0xB9D566F6FBC76A12` to `0x2E3C2E0D486B35BD`).

### Still parked, and follow-ups

No question is waiting on the owner: every `Q` entry in questions.md has an answer, and the nine `A` entries
above are the assumptions he may reverse.

Follow-ups (none of them reached by this goal's own use, so none became a task):

- A test for the order of the two lists in the refusal. Both ordinal sorts can be deleted today with every
  test still green; the order is deterministic but unpinned.
- `--from` offsets both the missing-pack listing and the missing-name listing with one value; paging them
  separately is the natural next request.
- A table store's unused rows count as state references (the walk uses the row count, not a live-row count),
  so a missing-content count can exceed the references a game actually uses.
- Command payloads are walked one level deep, so the first order with a nested packed struct forces a
  recursive rewrite; today such an order is refused at registration (A7). Content references carried by sim
  events or published views are not remapped at all.
- The adversary's over-refusal probe — a save that names content it does not reference still loads over no
  content at all — is worth keeping in the remap fixture; nothing in the suite pins that side of the branch.
- `WorldStateJson.Content.cs`'s "this world is running on no content, so it holds no defs" lost its only
  coverage to the inspect rename. The branch is still reachable and deleting it would only swap in the generic
  refusal at the same exit code, so nothing is hidden; worth one line of coverage.
- Three timing-sensitive checks in older code fail when the PC or the CI runner is loaded, which the workflow
  doc asks against: `ServedOrdersTests` reading past its stream, the shared 120-second build timeout behind
  `BaseBuildCacheTests` and `EconsReleaseBuild_*`, and `FrameReportTests`'s GPU-versus-CPU frame comparison.
  All pre-existing M2 and M4 code, none in this goal's diff.

### The compatibility proof

`tradegame-game` needs no change for this goal. Its code references only `Economicon.Core`, whose change here
is additive (`StoredValue.OfTheContentNamed`), and none of the save, load, metadata or remap API this goal
moved: `git grep -rnE "ReadTheSave|ContentFingerprint|PackCount|SaveMetadata|SaveLoad|MissingContent"` over
that repo is empty. Per the owner's 2026-12-17 answer, the game owns its CI, so its own nightly run against
engine `main` supplies the epic's game-gate proof once this merges; the engine commit to record there is this
branch's merge commit.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `7b8487af`: **`GREEN in 834.6s`** (build 21.3 s, all tests
809.4 s, guard scan 3.8 s), with the eight notes above. The fast check is `GREEN in 33.9s`. 98 files changed,
6,398 insertions, 409 deletions against `main`.

The gate is green on the work itself; what reds on this PC is timing, and a different test each run, always
in code this goal does not touch. Across three full runs in this session: once
`BaseBuildCacheTests.Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree` ("Making a base
build took longer than 00:02:00 and was stopped" — that build takes minutes when the PC is busy; 8/8 on its own
re-run in 6 m 54 s), and once `FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_...` (9/9 on its own
re-run in 298 ms). The owner games on this PC and up to three full gates shared it. Neither test is in this
goal's diff.

### The checks on GitHub

Run **50473939982** on this branch, two hours before the final fix: **all jobs green** — `check` on Windows,
Linux and macOS, `native-aot`, `multi-peer` on all three, `full-size-acceptance` and `compare-trails`. That
run already carried the whole save-format and remap change; only T9's one-line load fix came after it.

Run **50483452190** on `7b8487af`: `check (windows-latest)`, `check (ubuntu-latest)`, `native-aot` and all
three `multi-peer` jobs green; two jobs red, both on timing and neither in this goal's diff:

- `check (macos-latest)`: `SequenceLock_AtPublishLoadsSize_MakesItsReaderReadAgain` asserted that a
  concurrent reader retried at least once and it did not. That is M4's publication code
  (`tests/Economicon.Sim.Tests/PublicationHandoverScaleTests.cs`); no publication file is in this diff.
- `full-size-acceptance`: `AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_...` reported
  "3 of 4 saves were written within 00:00:30" — a throughput timeout, not an allocation failure. The same job
  took 2 m 24 s in the green run and 17 m 48 s here for the same work, a seven-fold slowdown on the runner. No
  autosave file is in this diff, and the save path was byte-identical in the green run.

Run **50490814085** on the final head `ac1e6aa4` (the push that carries this summary): **all nine jobs green**
— `check` on Windows, Linux and macOS, `native-aot`, `multi-peer` on all three, `full-size-acceptance` and
`compare-trails`. `full-size-acceptance` passed here, confirming the red above was runner timing. This is the
run to read.

### Fixed after the review (orchestrator, 2026-12-19)
An outside review found three more problems, each now fixed with a test (full check green):
- The order a save was in the middle of applying (the saved turn) was not renumbered or checked for missing
  content; it now goes through the same remap and refusal as the other saved commands.
- `econ run --load` dropped the save's session orders; the loaded session is now restored, and CLI saves
  carry the session.
- The saved-state diff skipped stores with equal bytes even when the two saves name content differently; it
  now compares those by name.
