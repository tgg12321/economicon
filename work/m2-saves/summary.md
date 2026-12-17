# Saves that load after updates

## For the owner
**What changed for you:**
- Saves carry on exactly as if the game had never stopped
- Old saves still load after the engine or a mod changes
- A save that cannot load lists exactly what is missing
**Before you merge:**
- Answer the parked question about the speed check that fails only when your PC is busy
- A save whose world grouped things differently is refused, not converted; say if you want that

## Details

**What was built.** A save is the world snapshot plus a head: the engine version, the module list with
versions, a pack list and content-fingerprint slot that stay empty until M3, the ID table, the format version
and every store's version, with the session's per-slot sequence numbers, its turn and the commands it already
holds for later ticks in a session chunk. `Economicon.Persistence` writes one at a tick boundary on the
worker the host hands in (`SaveWriter`), reads a save's metadata without restoring anything
(`SaveReader.ReadMetadata`), and loads one in two halves (`SaveLoad.ReadTheSave` on the host's worker,
`SaveLoad.RestoreTheWorld` between two ticks) with progress in bytes and chunks. Stores carry versions and
migrations registered through the public module API (`builder.VersionStore`, `builder.MigrateStore`), chained
one step per version. A load is judged before a byte is restored: every missing module at once with both
versions, a newer format version, a module the save lacks, a store at an unreachable version, stores that
disagree with each other, and a save whose entities were grouped into other archetypes. Stores are matched
through the save's ID table by name, so a world that registers them in another order loads to the same hashes.
Reading is bounded by the limits the caller passes in, down to the ID table, and two CsCheck fuzz runs (the
file as written and the uncompressed payload, 100,000 cases each in the slow tier) raise only
`ByteFormatException`. `docs/formats/save-file.md` documents the layout and the exit code 3 a verb gives for a
refused save; `econ help --json` lists the format with its version; the byte form is frozen in a golden.

**How to see it working.**

- `dotnet run --project src/Economicon.Cli -- help --json` — the save format and its version among the file
  formats.
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` — the `engine:save-load`
  scenario: each stage's time, the load's allocation and collections, and every loaded world's state hash
  against the saved one.
- `dotnet test tests/Economicon.Persistence.Tests` and `tests/Economicon.Cli.Tests` — the refusals, the
  migrations, the remap, the fuzz samples and the 300/600 continuations.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` — the whole gate.

**The load budget.** On the owner's PC in Release, per load of the 36,524,528-byte `autosave-load` world
(7,461,422 bytes on disk): read 2.4 ms, decompress 87.8 ms, check 3.4 ms, remap 0.6 ms, restore 6.3 ms;
median 95.3 ms, 99th percentile 121.4 ms, against a 2 s budget — 21 times inside it. Building the empty world
beside it 9.8 ms, writing the save once 127.1 ms. Each load allocates 151.9 MB of managed memory with no
collection inside the measured window. First baseline for this PC committed; the scenario joins the nightly
benchmark job through the suite it already runs.

**Adversary verdict.** Round 1 (commit 5b005f23): FIX FIRST, two findings, both became tasks (T11, T12) and
both are done. Round 2 (commit 4df116a5): **SHIP**, no findings; each fix is guarded by a test that fails when
the fix is reverted, and nothing — no bound, budget, baseline, package or process file — was weakened to get
there. No disagreements with either round.

**Mod reach.** TestMod versions and migrates its own store through the public API alone, is named in the
refusal when it is missing from the catalog, and continues its scenario from a save. `git grep TestMod -- src/`
returns nothing: no engine file names it.

**Assumptions (questions.md `A` entries) — reversible, one line each.**

- A1: the tick is written in the save's head as well as inside the world it holds, so a refusal needs only the head.
- A2: reading a save's metadata and loading one are `SaveReader.ReadMetadata` and `SaveReader.Load`.
- A3: a load gives back the session's state as well as the save's head.
- A4: the read limits a save is read under, and the numbers they default to.
- A5: reading a save's metadata does not look at the world the save holds.
- A6: a module declares a store's version and registers one step per version it migrates.
- A7: a migration step takes the saved table and gives back the next version's table.
- A8: migrations run inside the world's restore, behind a new restore call.
- A9: a save's head is checked against the stores of the world it holds.
- A10 (**Owner review**): a save whose world grouped its entities differently is refused, not remapped.
- A11: matching stores by name is proven with a stand-in save, not a hand-built file.
- A12: the world itself says which modules it was built from, and a load judges the save against it.
- A13: the session's list test extends the snapshot tests' list rather than copying it.
- A14: a session that has gathered the turn of a tick it has not run refuses to save.
- A15: the saved turn is always empty today, and the format still carries it.
- A16: a fuzz case over its memory bound is measured a second time before it fails.

**Decision records (progress.md), one line each.**

- T1: how a save is laid out, versioned and migrated — a positional head followed by typed length-prefixed
  chunks, the third copy of the shape a replay already uses.
- T2: how a reader gives a save's tick without restoring anything — the tick in the head.
- T3: how a store declares its version and how migrations are registered and run — two calls beside
  `HashEvery`: `VersionStore(store, version)` and `MigrateStore(...)`, Room's shape.
- T4: how a save whose entities are grouped into other archetypes is handled — refuse, reading the layout off
  the entity IDs; no format change, no allocation, no new state.
- T6: how the counts inside a snapshot are bounded — each count by the bytes left, which removes a knob rather
  than adding three.
- T7: what runs on the background worker and what at the tick boundary — everything but the restore on the
  worker; the restore measured on this PC.
- T8: where the commands a session holds for later ticks live in a save — the session chunk carries the pile
  (its byte limit 64 KiB → 1 MiB).
- T9: the 300/600 continuations stay in the fast tier; they live in the CLI tests, the only project that sees
  the scenario reader, the catalog, the session, Persistence and TestMod together.
- T10: how each stage of a load is timed — the real load path opens five profiler zones, so the bench measures
  the path a game runs rather than a second code path; 2 warm-ups and 9 measured loads.
- T11: the suite's baseline list is checked one way (a scenario the suite runs but the list leaves out), since
  a stale name costs nothing and the missing direction is the failure.
- T12: a reading over the bound is taken a second time and only the second believed; settling the pool and
  forcing a collection were measured and do not work.

**Notes for review in `check.ps1 -Full`, with their reasons.**

- `tests : test removed or renamed: Progress_ReadWhileASaveIsWritten_RisesToTheSavesOwnByteCount` — renamed to
  `…RisesToTheSavesOwnBytesAndChunks` and extended, because a save's progress now carries a chunk count as well
  as a byte count (T7).
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` — the save writer, the metadata reader, `SaveLoad` and
  its three members, `SaveProgress`'s two new fields, `SaveSession`'s five members, `SaveZones` and
  `SavedModule.AllOf`: the public surface the goal asks for (T1, T2, T7, T8, T10).
- `src/Economicon.Session/PublicAPI.Unshipped.txt` — `PlaySession.StateToSave` and `RestoreFrom`, which
  acceptance asks be public (T8).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` — `VersionStore`, `MigrateStore`, and the two halves of a
  restore (`CheckARestoreFrom`, `RestoreWhatWasChecked`) a host drives a background load with (T3, T7).
- `tests/Economicon.Persistence.Tests/Save.Bytes.verified.txt` — the save's golden, re-recorded when the
  session chunk gained command records; the bytes were read against the documented layout field by field before
  it was accepted (T1, T8).
- `benchmarks/baselines.jsonl` — one new line, `engine:save-load`'s first baseline for this PC, the median of
  five record passes. No stored baseline was touched (T10).

**Parked for the owner (unanswered).**

- Q1: should the snapshot read's speed check judge the slowest of its nine readings or their median? It answers
  in 3.7 ms of the 100 ms allowed on an idle PC and was measured at 217 ms when a loaded gate run starved it.
  Agents may not loosen a budget, so the measurement is the owner's to change. It passed in this goal's final
  `-Full` run.

**Follow-ups (not tasks).**

- A host that saves on the same frame a player clicks drops that click: orders still in the transport, not yet
  received by the session, are in no save. Nothing in the repo saves without first advancing a tick.
- The fuzz retry halves rather than removes the pool-rent flake: a trim landing in both readings' windows could
  still charge a case 131 KB. Not provokable here.
- The fix's own guard rents one copy chunk, so it can go vacuous if another test leaves spare arrays in the
  pool; renting a handful would make it order-independent.
- A load allocates about 152 MB for a 36 MB world and copies the whole save into memory before parsing it. The
  time budget is met 21 times over; a load allocation budget is worth having before saves run during play.
- Several pre-existing fast tests brush the 3 s fast-tier ceiling while the owner games on this PC (most often
  `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne`, added before this goal). Worth making
  faster or moving to the slow tier.
- `econ bench` cannot run one scenario; a new baseline costs five whole-suite passes.
- Unknown chunk kinds are skipped silently by design, so a save from a later build loses state without a word.
- `MaxModules`, `MaxStores` and `MaxTurnBytes` have no dedicated "this exact number was passed in" test the way
  the other two limits do; the fuzzer's prefix edges reach them.
- Smaller ones recorded per task in progress.md: a shared module record between the save and the replay, a
  repeated session chunk refused rather than last-one-wins, a store-ownership check for migrations, a lookup by
  store ID in the metadata, `CommandLogReader`'s count bound, the ID table's reuse counters parsed twice, a
  per-stage progress report, and the 96 bytes the allocator's refusal message builds.

**The check.** `pwsh -NoProfile -File scripts/check.ps1 -Full` at 4df116a5: `GREEN in 1,030.9s` (build 72.3 s,
tests (all) 954.9 s, guard scan 3.7 s). The game repo's own full gate against this worktree
(`tradegame-game` on `main` at `89dfc51`, `EngineRoot` pointed here): `GREEN in 8.7s`, exit 0, with
`git status --porcelain` empty before and after - no file in that repo changed. CI on the branch head (run 49727465914): all eight jobs green - the
three `check` jobs (windows, ubuntu, macos), the three `multi-peer` jobs, `native-aot` and `compare-trails`.
