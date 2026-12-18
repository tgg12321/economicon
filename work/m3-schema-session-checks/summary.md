# Editor help and mod-mismatch refusals

## For the owner
**What changed for you:**
- Modders' editors suggest and check content fields as they type
- Players whose mods differ are stopped at the start, the mod named
- A replay without the mods it was recorded with is refused

**Before you merge:**

## Details

### What was built

Three things, over twelve tasks.

**A description of every kind of content, written from the engine's own reading of it.** `DefSchema` walks
`DefFieldType.Of` — the one reading both the registry and the loader's binder go through — and produces one
draft-07 JSON Schema per registered def type: `type` as a constant, `id` and every reference under
`NamespacedId`'s `pack:name` pattern with its length limit, every field under the exact camel-case name a
file writes, with its kind (whole number, `Fixed64`, boolean, text, reference, list of its item kind, nested
record), required where the loader requires it, `null` nowhere, and no unknown field at any depth. `parent`
and the four patch operations are accepted exactly where the loader accepts them, as a `oneOf` of five forms.
A test compares every sample and TestMod schema's fields, kinds and required list against the registry's own,
so a field the loader gains or loses without the schema following fails the suite.

**A content fingerprint compared at multi-peer session start.** `PeerGroupBuilder` now collects a whole
`ContentFingerprint` per peer instead of a module list, and `ContentFingerprint.FirstDifferenceFrom` finds one
difference at a time: a pack one peer has and the other has not (with its version and "missing"), packs out of
place, the same packs at the same versions with different content, or a module at two versions. Each refusal
carries both fingerprints and their parts in its message and in its JSON form, and the content check replaces
M2's module-list check so one difference refuses once.

**The fingerprint in replay files, and refusals from the command line.** A replay head is at format version 3
with the fingerprint and its parts in it. A replay recorded with the sample data mod and played back without
it is refused through the public call and by `econ replay`, which exits 3 naming the pack; a different TestMod
version is refused naming the module and both versions, once. The fingerprint section is untrusted input:
truncated, oversized, duplicate-pack and CsCheck-fuzzed sections are refused with a clear error and never a
crash. The sample content scenario ships and runs as 2 and as 4 in-process peers in CI on all three operating
systems.

### How to see it working

```
dotnet run --project src/Economicon.Cli -- content schema <folder>          # writes one file per def type
dotnet run --project src/Economicon.Cli -- content schema <folder> --json   # lists each kind with its file
dotnet run --project src/Economicon.Cli -- content fingerprint --pack <pack>
dotnet run --project src/Economicon.Cli -- run pack-mod-load.json --threads 1
dotnet run --project src/Economicon.Cli -- replay <file> --pack <pack>      # exit 3 naming the pack it has not
pwsh -NoProfile -File scripts/check.ps1 -Full
```

`econ content schema` writes 20 schema files and exits 0; run into two folders and `diff -r` reports no
difference, under `tr-TR` as well. TestMod's def type is among them from its registration alone:
`git grep -in "schema" -- testmods/ samples/` prints nothing, and `git diff main...HEAD -- testmods/ samples/`
is empty, so no mod or sample file was touched for the schema.

### The final adversary verdict

**Round 2: SHIP, no findings.** Round 1 (commit `311590d7`) was FIX FIRST with three findings, which became
tasks T11 and T12; round 2 confirmed all three fixes, each with a probe test that fails when only that fix is
reverted, and swept nothing new. The round-2 probes went past the two cases round 1 named: all 225 ordered
pairs of pack lists of up to three packs over two pack IDs answer without throwing and without a silent
accept; a claim of 256 packs whose last repeats the first is refused while 256 named apart still reads back;
and three further merging forms (`add` and `replace` beside a parent, and a list whose second item is
incomplete) are refused by the schema and the loader together, while the forms T10 established are still
accepted by both. No disagreements with either round: every finding was accepted and fixed or recorded as a
follow-up.

### Assumptions made (any can be reversed)

| | What was chosen |
|---|---|
| A1 | Proof that needs this PC or GitHub is recorded output, not a test |
| A2 | The four mod-mismatch steps wait on work that had not been built yet |
| A3 | One schema file per kind of content, in the current JSON Schema draft |
| A4 | Starting together with the same mods in a different order is refused |
| A5 | A replay refused over a mod's version keeps the exit code it has today |
| A6 | The editor help is built from the engine's own reading of a field |
| A7 | The descriptions are written in the form editors fully support |
| A8 | Other people's tools can write the editor help too, not only ours |
| A9 | The editor help is built as one description a tool can then name and save |
| A10 | One description file per kind of content, named after the kind itself |
| A11 | Writing the descriptions replaces its own files and leaves anything else alone |
| A12 | What the command line prints is the list of kinds with the file each went to |
| A13 | The editor help judges one entry at a time, not whether what it changes exists |
| A14 | The content check at the start of a game replaces the module check, so one difference refuses once |
| A15 | A refusal carries both fingerprints and their parts as text, not as nested data |
| A16 | A test shows two versions of one module by building the module twice with the second version |
| A17 | A replay keeps the fingerprint's packs and hash in its head, and its file version goes up |
| A18 | A playback is told which packs are present by the command line that starts it |
| A19 | Each reader of untrusted bytes scans for a repeated pack name itself |

No `Q` entry is still parked: every question this goal raised was answered or recorded as an assumption.

### Decision records (progress.md)

- T1: build each def type's schema with .NET's `JsonSchemaExporter` or a walk of our own → **a walk of our
  own over `DefFieldType.Of`**; the exporter emits nothing for the kinds an engine converter reads, so it
  answers one of the five points the goal asks about.
- T1: which JSON Schema draft, and what `$schema` and `$id` each file carries → **draft-07**; every keyword
  these schemas use is in it and editors support it fully.
- T2: how the schema states `NamespacedId`'s `pack:name` rule → **`pattern` plus `maxLength`**, the same pair
  for a def's `id` and for every reference.
- T3: which limits the schema states and which it cannot → **`maxLength: 8192`**, the loader's byte limit
  stated as characters, with the reason in `DefSchema`.
- T4: how a def type's ID becomes a file name on all three operating systems → **the ID with `~` where the
  colon was, under `.schema.json`**; one-to-one by the ID rule rather than by escaping.
- T4: the written bytes → **one fixed field order and `\n`**, so two runs and other cultures agree.
- T5: how a golden schema is compared → **`Golden.Verify` on the text with a UTF-8 assertion beside it**, the
  comparison the repo already uses.
- T6: how one written description covers five shapes of entry → **`oneOf` of five forms with `anyOf` inside**.
- T7: how the fingerprint's parts are compared, and where this check sits next to M2's module check →
  **`PeerGroupBuilder.Modules` becomes `Fingerprints`**, the claim carries a whole fingerprint, and the
  content check replaces the module check.
- T7: how a peer's fingerprint reaches the group → **in the claim**; the alternative would hold the module
  list twice.
- T8: how a replay file stores the fingerprint and its parts → **the head section, at format version 3**,
  written the way the session claim writes it.
- T8: how `econ replay` learns which packs are present → **`--packs`, unchanged**; the load returns the
  fingerprint of what it read.
- T11: a repeated pack name is caught by **a ten-line scan in each reader** rather than a shared helper: each
  reader needs its own wording, offset and subject, and a new public API wants a stronger reason.
- T12: **dropping the `items` recursion** rather than re-stating a list item's required fields; the loader has
  one rule here (a list is replaced whole), so the schema needs one shape.

### Notes for review, with their reasons

The gate's guard scan lists 19 lines; none is new in the last two tasks.

- Six tests removed or renamed. Three are T7's: `SessionStartClaimTests` was rewritten around the fingerprint
  claim, so `Read_AClaimCutShortOfItsLastModule_...`, `Read_AClaimWhoseVersionIsNegative_...` and
  `Read_TheLargestClaimAPeerCanSend_ReadsEveryModuleBack...` could not keep their names; the behaviour each
  pinned is pinned by its rewritten counterpart. Three are T9's: a missing pack is now refused on the pack
  list rather than on the def count, so `Replay_OfARunOverAPack_WithNoContent_RefusesNamingBothCounts`,
  `Replay_OfARunOverAPack_GivenNoPack_RefusesNamingBothCounts` and
  `Bisect_OfTwoRunsOverAPack_GivenNoPack_RefusesNamingBothCounts` became `..._RefusesNamingThePackItHasNot`.
  The def-count refusal is still covered by the "other way round" test.
- Five `PublicAPI.Unshipped.txt` files changed, each because this goal adds public API the analyzer requires to
  be declared: `ContentDifference` and the new `ContentFingerprint` members (Sim), `PeerGroupBuilder.Fingerprints`
  and the refusal's two fingerprint properties (Session), `ReplayWorldHost.Content`, the exception's fingerprint
  properties and `OverOtherContent` (Persistence), and the schema API (Content, Core).
- Eight golden files changed. The four `DefSchema.*` goldens record the schemas themselves (T5 committed them,
  T6 and T12 re-recorded them for `parent` and the patch operations and for the list-item fix, which only adds
  `"required": ["weight", "limit"]`). `ReplayJson`, `ReplayRefusedJson`, `Replay.Bytes` and
  `Replay.SnapshotBytes` were re-recorded because the replay format is version 3 with a fingerprint in its head
  and every refusal now prints both fingerprints.
- `src/Economicon.Cli/Economicon.Cli.csproj` gained a `samples/*/pack/**/*.json` content glob excluding
  `SampleBasePack`, so the data mod sits beside the binary for the shipped scenario without any file under
  `src/` naming a sample data pack.

### Follow-ups (not tasks)

- `ReplayedRun.TheContentHere` builds the "content here" fingerprint with the *recorded* module list, so a
  module-version refusal prints a module list that is not the playback's. Deliberate and commented (it is what
  keeps one refusal per difference), but a narrower shape would be better.
- `tests/Economicon.Content.Tests/SchemaFit.cs` is a partial draft-07 reader in the test project. It now
  descends into `items` (T12), but a keyword it still does not model would pass silently. One test against a
  real validator package would close the class; no validator package is granted (goal.md, *Out*), so this is
  for the epic.
- `SchemaFit` now reads any written array through `Schemas.ItemsOf`, so a future test writing an array where
  the schema states a scalar gets a `NullReferenceException` instead of a refusal. Test-helper only: no
  committed test reaches it and it fails loudly. Two lines to fix.
- `Replays.FirstPackIdAt` and `FirstPackVersionAt` derive their offsets from `PacksRecorded`, so they measure
  the wrong place for a head whose pack list is not that list; T11's test anchors on `ContentHashAt` instead.
- `ContentFingerprint.WithItsParts()` prints up to 256 packs and 256 modules in one message: bounded, but a
  refusal over a large modlist is very long.
- `RefuseAPackNamedTwice` and `RefuseAPackClaimedTwice` scan the pack list pairwise, bounded at 256 a side.
  Fine as it stands; worth knowing if a game ever raises `ReplayReadLimits.MaxPacks` a long way.
- No CLI path gives two peers different *packs*: a scenario run opens one load and every peer reads it. The
  pack and content-hash refusals are reached through the Session API and tested there; a CLI case would need a
  peered run that loads per peer, which is a joining client — the network's work.
- `ScenarioContent.LoadedFrom(folders, defTypes)` still returns a `ContentRead` with no fingerprint, for
  callers that do not need one.
- The "no engine file names the sample packs" guard scans `.cs` only, so the project-file glob above is
  disclosed rather than caught; a guard over project files would close it.
- The session-start fingerprint crosses only the in-process loopback today, so behaviour at a true network
  edge is unproven. Network handshakes beyond in-process peers are out of scope (goal.md, *Out*).

### The checks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on the branch head: **GREEN in 887.9s** (build 40.9s, tests
(all) 843.0s, guard scan 4.0s), with the 19 "Notes for review" lines above and no failure. An earlier run at
the same head went red on one render timing test (`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_...`)
while the adversary was using the machine; this goal changes nothing under `Economicon.Render`, that test has
gone red under load in five earlier goals and `m4-frame-pacing`'s goal.md already holds it, and it passed in
20 ms when re-run alone.

CI on the branch head: run 50204568836 on `5c516bf3`, **green on all eight jobs** — `check` on
ubuntu-latest (41m2s), windows-latest (44m20s) and macos-latest (48m16s), `native-aot` (3m24s), and
`multi-peer` on all three operating systems (1m44s, 2m5s, 1m37s), each playing the sample content scenario as
2 and as 4 peers.

The game repo's gate, built against this worktree with nothing in that repo changed, was re-run at the branch
head after T7 and T8 renamed public Session API: `GREEN in 13.8s` (build 8.6s, tests (fast) 4.9s, guard scan
0.2s), and `git status --porcelain` there printed nothing afterwards.
