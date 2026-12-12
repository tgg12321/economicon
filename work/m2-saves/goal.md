# Saves that load after updates: the save file and its metadata, the session's state, remapping through the ID table, per-store migrations, refusals, and bounded loading on the background worker

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-12, drafted by Claude under the owner's approval of 2026-12-12 (he reviews decisions after the fact), from the approved epic's Breakdown (child 8). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Saves that load after updates
**Summary:** A save keeps the whole world and every player's orders still on their way, and loads in the background while showing progress. Saves still load after the engine or a mod changes how it stores things. A save that needs something missing is refused, listing exactly what.
**You'll get:**
- Saves that carry on exactly as if the game never stopped
- Old saves that still load after the engine or a mod changes
- A clear list of what is missing when a save cannot load
- Damaged or oversized save files refused, never a crash

## Why
Design §6 says a save is a snapshot plus metadata (engine version, content fingerprint, pack list, module list
with versions, the ID table, the format version), that each store has its own version with migration
functions, that saves outlive updates through those migrations, and that a load refuses with an exact list of
what is missing. Design §4.7 says "save = snapshot + log since": the commands already received for later
ticks travel with it. Design §8 makes saves untrusted input. The epic's **Saves** item asks for all of it, and
its **Continuing a loaded world** item asks that a loaded world, inside a session, carries on exactly.

`m2-snapshots` (on `main`) gives the world snapshot, its background writer, the read-back form that refuses a
world whose stores do not match, and the ID table every snapshot carries. It left to this goal the save file,
the metadata, versions and migrations, remapping through the ID table, the session's per-slot sequence numbers
and turn, loading on the background worker, untrusted bytes, and the load budget (its *Out* list and its
summary's follow-ups). `m2-play-sessions` (on `main`) gives the session whose state the save must keep.

M3 builds on this goal: it fills the content fingerprint and pack list, loads a save after packs change, and
counts on "M2's load path and its exit codes" (M3 epic).

## Done when
Everything this goal uses is on `main`: all of M1, `m2-binary-format`, `m2-commands-events`, `m2-run-reports`,
`m2-play-sessions`, `m2-snapshots` and `m2-field-images`. No item waits on another goal.
- [ ] **The save file.** A public call in `Economicon.Persistence` writes a save of a world and its session at a
      tick boundary, on the background worker the host hands in, the way `m2-snapshots` writes a snapshot.
      - **What it holds:** the world snapshot; the metadata of design §6 (the engine version, the module list
        with versions, a pack list that is empty until M3, a content fingerprint slot that is empty until M3,
        the ID table and the format version); each store's version; the commands already received for later
        ticks; and the session's per-slot sequence numbers and turn.
      - **Its format.** It has a format version, its layout is documented in `docs/formats/` beside the command
        log's, and `econ help --json` lists it among the file formats with its version. Its byte form is
        frozen in a golden file. The document also states the exit code a verb gives for a refused save: 3,
        as the M3 epic already relies on.
      - **Readable without loading.** A public call reads a save's metadata (engine version, modules with
        versions, pack list, format version, tick, stores with their versions) without restoring anything,
        under the same limits as a load.
- [ ] **Remapping through the ID table.** A test-only module that registers the same stores in a different order
      gives a world whose dense IDs differ. A save loads into it through the save's ID table with every
      store's hash unchanged, checked right after the load and before any tick (the `m2-snapshots` follow-up:
      a restored, unticked world must give a state hash). A save whose stores are grouped into tables
      differently from the running world's (the `m2-snapshots` follow-up on archetype grouping) either loads
      to equal hashes through the remap or is refused naming the store; it is never accepted silently. One
      test each.
- [ ] **Per-store versions and migrations.** A store carries a version, set when it is registered, and a mod or
      the engine registers a migration from one version to the next with the store, through the public API.
      - A save holding TestMod's table store at version 1 loads under version 2 through that store's
        migration, and the migrated store holds the values the migration defines.
      - Migrations chain: a store two versions behind runs both steps in order, with a test.
      - A save holding a store at a newer version than the running code, or at an older one with no
        migration path, is refused naming the store and both versions.
- [ ] **Refusals.** Each is refused before any store is written, with one public exception whose message names
      what differs, one test each:
      - a save that needs modules the running program lacks lists every missing module with its version, in
        one message, not only the first; a module present at another version than the save needs counts as
        missing and is listed with both versions;
      - a save from a newer format version is refused naming both versions;
      - a running world with a module the save does not have is refused naming it (loading a save after a
        module is added is M3's).
- [ ] **Untrusted bytes.** Loading is bounds-checked and size-limited under limits passed in, the ID table
      included (the `m2-snapshots` follow-up: it is read under default limits today).
      - A truncated save, an oversized one, one with a corrupted section and one with bytes after its end are
        each refused with `ByteFormatException` naming where, one test each, never a crash or an allocation
        beyond the limits.
      - A save whose stores disagree with each other (the `m2-snapshots` follow-up: two components of one
        table claiming different row counts; an entity allocator free list that disagrees with the rows) is
        refused naming the store, never restored into an inconsistent world.
      - CsCheck fuzz runs of random and mutated saves (at least 100,000 cases in the slow tier, a sample in the
        fast tier) raise only that exception and never hang: one over the file as written, and one over the
        uncompressed payload, since mutating compressed bytes nearly always dies on the chunk hash (the
        `m2-snapshots` follow-up).
- [ ] **Loading in the background.** Reading, decompressing, checking and remapping run on the background worker
      the host hands in, never on the tick workers, and report progress (bytes and chunks done out of the
      total) as the snapshot writer does. A test reads the progress reports of one load in order. Whatever
      must run on the sim thread (the restore at a tick boundary) is recorded as a decision with its time.
- [ ] **Continuing a loaded world.** For the multi-slot scenario (`scenarios/turn-order.json`, commands from more
      than one player slot) and for TestMod's scenario, a world loaded from a snapshot and from a save taken at
      tick 300, run to tick 600 inside its session with the same scripted commands, gives the same hash trail
      for ticks 301 to 600 as the uninterrupted run, with 1 and with 8 worker threads (taken with one count,
      loaded with the other).
      - One case takes the save while commands for tick 301 or later have already been received by the
        session; they apply at their ticks after the load.
      - A test lists the state that lives outside stores and shows each piece survives the save and the load:
        the tick, the entity ID allocator (free slots and reuse counters), the random root, the commands
        queued for later ticks, the session's per-slot sequence numbers and turn, and each store's
        written-since-last-hash mark. `m2-snapshots`' list test is extended, not copied.
      - A save loaded into a world that has already run ticks carries on the same way, with a test (the
        `m2-snapshots` follow-up).
      - The full-size `autosave-load` save (about 36 MB, many chunks) is round-tripped by a slow-tier test to an
        equal state hash (the `m2-snapshots` follow-up: done only by hand so far).
- [ ] **The load budget.** `econ bench` has the load scenario in *Performance*. On the owner's PC in Release it
      exits 0 within budget, with a newly committed baseline for that PC; the numbers, split by stage, are in
      progress.md. The scenario joins the nightly CI benchmark job.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API
      alone, and show:
      - a save holding TestMod's version 1 table store loads under version 2 through TestMod's own migration;
      - a save made with TestMod is refused when TestMod is missing from the catalog, naming TestMod and its
        version;
      - TestMod's scenario continues from a save as in "Continuing a loaded world".

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the hash comparison job.

## Scope
**In:**
- In `Economicon.Persistence`: the save writer, the bounded and fuzzed save reader, the metadata reader, the
  load call that remaps and restores, and the refusals.
- In `Economicon.Sim`: store versions and the registration of migrations; whatever the restore needs to give a
  state hash before the first tick.
- In `Economicon.Session` (or wherever the dependency rule puts it): reading and restoring the session's
  per-slot sequence numbers, turn and received commands.
- The save format's documentation, golden file and listing in `econ help --json`.
- The load bench scenario, its baseline and its place in the nightly job.
- TestMod's table store at version 2 with its migration from version 1.
- Decision records for every choice under *Agents decide*.

**Out:**
- The world snapshot itself and the autosave budget (`m2-snapshots`, on `main`).
- Filling the content fingerprint and pack list, loading a save after packs or modules are added, and a save's
  remap of content IDs (`m3-save-pack-changes` and the M3 epic).
- Queries of a save's or a snapshot's contents and `econ inspect` (`m2-queries-watches`).
- `econ diff` of a saved world against a loaded one (`m2-diff-bisect`).
- A new `econ` verb, or `econ run` starting from a save. The epic's Breakdown lists neither for this child; see
  *Risks and unknowns*.
- Saves taken during a multi-peer session (`m2-multi-peer-checks`), and saving or loading over the control API
  (`m2-control-api`).
- A mod removing or replacing another module's migration (epic *Out*).
- Any change to `tradegame-game`.

## Decisions already made
- **Save = snapshot + metadata + the commands received since** (design §6, §4.7): engine version, module list
  with versions, an empty pack list until M3, the ID table, the format version.
- **Saves outlive updates through migration functions** per store and per format version; replays are valid
  only on the engine version and module list that recorded them (epic). A save's engine version is recorded,
  not a reason to refuse it.
- **Every snapshot carries the ID table; a load remaps through it and refuses with an exact list** of what is
  missing (design §6, epic).
- **Untrusted input:** saves are bounds-checked, size-limited and fuzzed (design §8).
- **How a run finds its modules** (epic): files name modules by ID and version; every verb runs through one entry
  point that takes a module catalog; every TestMod proof runs in-process.
- **CLI** (design §9): exit codes 0, 1, 2, 3. A refused save exits 3 (M3 epic, *Decisions*).
- **Byte form:** `m2-binary-format`'s writer and reader, fixed-width little-endian; `m2-snapshots`' chunked,
  compressed snapshot as it shipped.
- **Tiers and the dependency rule:** `Economicon.Persistence` and `Economicon.Session` are tier L; Core → Content
  → Sim → Persistence → Net → Session (design §3). Persistence holds "snapshots, saves, replays, hash trail,
  versioning".
- **No static mutable state; Core, Content, Sim and Persistence read no wall clock and start no thread**
  (design §5). The host hands in the background worker.
- **Engine numbers a game or mod would tune** (read limits, chunk sizes) are passed in by whoever builds the
  world or the host (epic *Moddability*).
- **No new package.** CsCheck is already a listed test tool (design §11).
- **Performance is measured on the owner's PC** in Release by `econ bench`; M2's bench scenarios join the nightly
  CI benchmark job.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.** Nothing this goal needs is missing from `main`. A task that later finds it needs other
   work merges `origin/main` first; a blocked task is not an owner question.
1. **The save format**: a short research spike (how established engines and libraries lay out save files,
   version them, and migrate old data), then the decision record, the writer, its documentation and golden
   file, and the metadata reader.
2. **Store versions and migrations**, with TestMod's version 1 to 2 store.
3. **Remapping** through the ID table, the test-only reordering module, the table-grouping case, and a state
   hash right after a load.
4. **Refusals**: missing modules listed, newer format, newer store, extra module.
5. **Untrusted bytes**: limits passed in, cross-store consistency, both fuzzers.
6. **Loading in the background** with progress.
7. **The session's part** and the continuation check, in-session, from a snapshot and from a save.
8. **The load budget** in `econ bench`, its baseline and the nightly job; the full-size round trip.

About 9 tasks.

**Rejected:**
- **A save as a separate file beside a snapshot file.** One file is what a player copies and what a size limit
  bounds; two invite a mismatched pair.
- **Refusing every save from another engine version.** The design promises saves outlive updates; that refusal
  is for replays.
- **Guessing past a missing module** (loading the rest and dropping its stores). The design asks for refusal
  with an exact list; loading after module changes is M3's.

## Performance
Measured on the owner's PC by `econ bench`, Release build.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 8 `m2-saves` | loading one `autosave-load` save (read, decompress, check, remap, restore) | ≤ 2 s | provisional (epic *Performance*) |

**How it is measured.** `econ bench` writes one save of `autosave-load`'s world (about 36 MB: `core-load` plus the
1,000,000-row × 4-column grid store) to a file once, outside the timing, then times loading it into a freshly
built world from that file: read, decompress, check (chunk hashes, limits, consistency), remap through the ID
table, and restore. All five count in the 2 s. Building the empty world is reported beside it. The report gives
each stage's time, the managed allocation of the load, and the collections it caused. A loaded world's state
hash is compared to the saved one in the same run, so a fast but wrong load fails.

**Provisional budgets** follow the epic's rule:
- measure early (the bench task follows the first working load);
- a budget that is met stands;
- agents may tighten one, never loosen it;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**Writing a save** has no budget of its own here: it is `m2-snapshots`' background write plus the metadata, and
the autosave tick budget already covers the copy. Its time is reported.

**Developer loop.** No new limit. Each fast test stays within the gate's 3 s; the large fuzz runs, the full-size
round trip and the in-session continuation runs at full length go in the slow tier. The summary states the
full gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Stores:** a mod's stores are saved, loaded, remapped and checked like the engine's, with no registration
  beyond the store itself.
- **Versions and migrations:** a mod gives its store a version and registers its own migrations through the
  same public call the engine uses.
- **Refusal:** a save names a mod's module by ID and version, so a missing or changed mod is refused by name.
- **The save and load calls** are public, so a game or a mod's tooling saves and loads through the same API.
- Engine numbers a game or mod would tune (read limits, chunk sizes) are passed in, never constants.
- No hooks, callbacks or options are added for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
- The save's metadata reader gives the engine version, modules with versions, pack list, format version, tick
  and every store with its version, without loading.
- Every refusal (a missing module, a version, a bad section, an inconsistent store) names what and where; the
  missing-module refusal lists all of them.
- Loading reports progress as it goes.
- `econ help --json` lists the save format and its version.
- `econ bench --json` reports the load's stages, its allocation, its collections and the hash comparison.

Agents run `econ bench` with the load scenario and quote the JSON in progress.md, and quote the metadata and the
refusal messages from the tests' output.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the save's byte layout, file name and extension, and whether it embeds the snapshot's bytes as they are; how
  the header is written given that the byte writer cannot reserve a prefix (`m2-binary-format` follow-up);
- what identifies the engine version, sharing `m2-replays`' choice if it is on `main` by then, otherwise
  recorded so `m2-replays` reads the same value;
- how a store declares its version and how migrations are registered and run, within "public, the same for the
  engine and a mod";
- whether the table grouping case is solved by remapping or by refusal, and what the format records for it;
- what runs on the background worker and what at the tick boundary;
- how the session's state is read and restored, within the dependency rule;
- read limits, progress granularity, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check;
- any departure from the design (for example loading a save with modules missing), including a project the
  design §3 diagram does not have.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the save writer, reader and load call (`Economicon.Persistence`), store
  versions and migrations (`Economicon.Sim`), and the session's save members.
- `benchmarks/baselines.jsonl`: the first baseline of the load scenario for the owner's PC only. Re-recording any
  existing baseline is the owner's.
- `.verified.*` golden files for the save's byte form and the `econ help --json` listing.
- `.github/workflows/nightly.yml`: the load scenario in the nightly job. No existing step is removed or allowed
  to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1, `m2-binary-format`, `m2-commands-events`, `m2-run-reports`, `m2-play-sessions`
  (the session, its per-slot sequence numbers and turn, `scenarios/turn-order.json`) and `m2-snapshots` (the
  snapshot, its writer and read-back form, the ID table, `autosave-load`).
- **Not on `main`:** nothing this goal needs. `m2-replays` is in progress; only the engine-version choice is
  shared, as above.
- **Waiting on this goal:**
  - `m2-control-api` (saving and loading over the API, if it exposes them);
  - `m2-tooling-acceptance`;
  - M3's `m3-save-pack-changes` and the M3 epic's save checks, which fill the content fingerprint and pack list
    and remap content IDs on top of this load.

## Risks and unknowns
- **The 2 s budget is about 36 MB decompressed, checked and restored.** Brotli decompression and per-chunk hashing
  dominate; the bench splits the stages so a miss shows where.
- **Table grouping.** The snapshot records no table layout. Remapping may need the format to say more than the
  snapshot does today; the decision record says what and why.
- **Session state lives in a higher layer than the world.** The save writer is in Persistence, the session in
  Session; the save's session part must not make Persistence depend on Session. The decision record shows the
  layering.
- **No verb loads a save.** The M3 epic expects "`econ run` starting from that save (M2's load path) ... exits
  3", but the M2 Breakdown gives this child no verb. This goal provides the public load path and documents the
  exit code; who adds the verb is the parent's call, noted in the summary.
- **Queued-command buffers** can allocate past their high-water mark after a load with many received commands
  (`m2-snapshots` follow-up). The continuation tests watch for it; a fix belongs here only if a *Done when* item
  needs it.
- **Context size.** Plan the format, migrations, remap, refusals, fuzzing, session state and bench as separate
  tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- help --json`: exit code 0, listing the save format and its
   version.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the save-loading scenario listed with its time (2 s or under), its stages and its baseline.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
