# Copies of the world without a stall: the content-reference and ID-table types, snapshots of every store and the state outside stores, chunked compression on a background worker, restore, and `autosave-load`

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-10, drafted by Claude under the owner's go-ahead of 2026-12-10 (he reviews decisions after the fact), from the approved epic's Breakdown (child 7). The epic names one choice for the owner in advance (a different state layout, if copying the stores at the tick boundary cannot meet `autosave-load`'s budget); no other choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds that choice and the guardrails
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Copies of the world without a stall
**Summary:** Lets the engine take a full copy of a running world without the game stuttering. The copy is packed and written in the background, and loading it back carries on exactly the same world, mods' parts included.
**You'll get:**
- Autosaves of a large world that never make a moment run slow
- A loaded copy carries on exactly as if the world had never stopped
- Mods' own data kept in every copy with no extra work for them
- Groundwork for saves that still load after mods are added

## Why
Design §6 says a snapshot copies the stores at a tick boundary, each store as the same canonical bytes M1
hashes (blittable blocks copied as they are, everything else through our own source-generated writers), and
that compression and writing happen off the sim thread "so an autosave does not stall a large world". Design
§4.3 says every snapshot carries the table that maps dense integer IDs back to `pack:name`, and §4.2 says
autosaves run as background jobs with progress reporting. Today nothing on `main` can copy a world or restore
one: `IStateStore` can write its bytes and hash them but not read them back, the entity ID allocator can be read
but not restored (`m1-rng-ids` summary, epic *Risks*), and there is no ID table, no compression and no
`Economicon.Persistence` project. `m2-binary-format` gave the byte form and left compression, chunking, files
and streams, and copying blittable store blocks as they are to this child; `m2-commands-events` gave a public
read of the commands queued for later ticks and a check that the event queue is empty at a tick boundary, both
"what `m2-snapshots` keeps".

The M3 epic (*Decisions already made*, "Who builds what across M2 and M3") gives this child's early task the
content-reference type and the ID-table type in `Economicon.Content`, which need no world. `m3-defs-database`
has two tasks blocked on them now. This child unblocks those, then `m2-saves` (a save is a snapshot plus
metadata), `m2-replays` (the initial snapshot), `m2-diff-bisect`'s `diff`, `m2-queries-watches`' snapshot
queries and `econ inspect`, and `m2-control-api`'s snapshot method.

## Done when
Items and clauses marked **[waits]** need work that is not on `main` when this goal starts. Their tasks are
planned after every task not marked [waits] (see *Approach*, step 0, for the blocking rule). Everything else this
goal uses is on `main`: all of M1, `m2-binary-format`, `m2-commands-events` and `Economicon.Content`.
- [ ] **The boundary copy, measured first.** Before any snapshot code is kept, throwaway code copies every
      store of a world shaped like `autosave-load` (see *Performance*) at a tick boundary into reused buffers,
      in Release on the owner's PC. progress.md records, over at least 100 copies: the copy's median and
      maximum time, the bytes copied, the bytes allocated on the copying thread, and the slack between
      `core-load`'s measured tick and 13.9 ms. It also records at least two ways of copying (for example each
      store's `WriteBytes` into a pooled buffer against a direct block copy of a blittable store). If the
      measured copy leaves no way to meet the budget without a different state layout, that is the owner's
      question named in *Owner decides*, parked with these numbers, and the tasks that do not depend on it go on.
- [ ] **The content-reference and ID-table types.** Public types in `Economicon.Content`, as the M3 epic
      places them; nothing here needs a world, a store or `Economicon.Persistence`.
      - **Content reference.** A fixed-size value type holding one dense integer content ID, so it can sit in a
        table store column, an entity component and a `[ByteFormat]` struct. One content reference is one
        integer with nothing beside it naming its kind (`m3-defs-database` A5: one dense-ID space over every
        def). Its byte form is fixed, little-endian, and frozen in a golden file. A test shows it round-trips
        through a table store's bytes, a component's bytes and a generated `[ByteFormat]` writer and reader.
      - **ID table.** It maps dense integer IDs back to `pack:name`, in sections: a content section that this
        goal leaves empty and `m3-defs-database` fills, and the section or sections the snapshot itself needs
        for every dense integer its bytes use in place of a `pack:name` (at least the stores, in the order the
        world registered them). Each section maps dense ID to `pack:name` and back. It is built through a
        builder and has no member that changes it once built. A duplicate dense ID or a duplicate `pack:name`
        within a section is refused at build, naming both, with a test.
      - **Its bytes.** It is written and read with `m2-binary-format`'s writer and reader, under limits passed in.
        Tests show a round trip, golden bytes, and a truncated or corrupted table refused with
        `ByteFormatException`, never another exception. A CsCheck fuzz run of its reader (at least 100,000 cases
        in the slow tier, a sample in the fast tier) raises only that exception and never hangs.
      - **Handed over.** progress.md records the public shape as built, so `m3-defs-database`'s waiting tasks
        use it as defined. These tasks are committed on their own (see *Dependencies and blocked work*).
- [ ] **[waits] A snapshot of the whole world.** Needs the empty `Economicon.Persistence` project on `main`.
      A public call in `Economicon.Persistence` takes a snapshot of a world between ticks.
      - **What it holds.** Every store's byte form, as M1 and `m2-commands-events` define it: table stores,
        grid stores, entity component stores, the entity ID store and the tunables store. With it, the ID
        table and the world state that lives outside stores: the tick, the random root (the world seed), the
        commands queued for later ticks with their payload bytes, and each store's written-since-last-hash
        mark.
      - **Same bytes as the hash.** A test shows that for every store, the bytes the snapshot holds hash, with
        M1's hash, to that store's hash in the trail at the snapshot's tick.
      - **Checked, not saved.** The sim event queue and the entity command buffers are empty at a tick boundary.
        The snapshot checks both instead of saving them, and fails with an error naming which one is not
        empty, with a test for each. A snapshot asked for while a tick runs is refused naming the system, with
        a test.
      - **The state outside stores, listed.** A test lists each piece of world state that lives outside stores
        and shows it survives a snapshot and a restore: the tick; the entity ID allocator's free slots, their
        order and every reuse counter; the world seed; the queued commands in apply order with their bytes;
        each store's written mark. A piece of state found later joins this list and this test. The session's
        per-slot sequence numbers and turn are `m2-saves`' part of the epic's list.
      - **The allocator.** The entity ID allocator gains a public way to restore the state it can already be
        read for. A test restores it and shows the next IDs handed out, and the reuse of removed slots, match
        the original's.
- [ ] **[waits] Restore and carrying on without a session.** Needs the empty `Economicon.Persistence` project on
      `main`. A world built from the same modules and inputs and restored from a snapshot has the same state
      hash as the world the snapshot was taken from, and carries on identically.
      - **Continuation.** A world restored from a snapshot taken at tick 300 and run to tick 600, with the same
        commands submitted directly to its queue, gives the same hash trail for ticks 301 to 600 as the
        uninterrupted run. This holds with 1 and with 8 worker threads, in both directions (taken with one
        count, restored with the other). Two worlds are checked: `command-load`'s world at a fast-test size
        (commands from more than one player slot, some rejected) and a world of TestMod's modules (see "A mod
        can use it").
      - **Commands already received.** One case takes the snapshot while commands for tick 301 or later are
        already in the world's queue; they apply at their ticks after the restore.
      - **Refusals.** Restoring into a world whose stores do not match the snapshot's is refused before any
        state changes, naming the store and what differs: a store missing, an extra store, and a store whose
        byte form or size differs. One test each. Remapping a snapshot into a world that registered the same
        stores in another order, migrations, and refusal by missing module are `m2-saves`'.
- [ ] **[waits] Chunks and compression.** Needs the empty `Economicon.Persistence` project on `main`.
      - **Chosen by measurement.** A benchmark compares Brotli and Deflate from .NET's own compression, at
        more than one level each, on `autosave-load`'s snapshot bytes: compressed size, compression time and
        decompression time per save, and managed bytes allocated per save. The decision record in progress.md
        carries the numbers and the choice (design §6: "picked by benchmark in M2").
      - **Chunked.** The snapshot is written as chunks of a size passed in, so no single buffer has to hold a
        whole large store compressed.
      - **Reading is bounded.** Reading a snapshot is bounds-checked and size-limited: a chunk whose stated or
        actual decompressed size passes its limit is refused before the memory is taken. A truncated snapshot,
        one with a corrupted chunk, and one with bytes after its end are each refused with
        `ByteFormatException` naming where, one test each. A CsCheck fuzz run of random and mutated snapshots
        (at least 100,000 cases in the slow tier, a sample in the fast tier) raises only that exception, never
        hangs, and allocates no more than a bound stated in the test.
      - **Compressed bytes are not compared.** Nothing hashes or compares compressed bytes; equality is checked
        on the uncompressed store bytes, so a different compressor build on another machine changes nothing.
- [ ] **[waits] The background worker.** Needs the empty `Economicon.Persistence` project on `main`.
      - **Handed in by the host.** A public background-worker interface lets the host hand in the thread that
        compresses and writes snapshots. `econ` creates it. Compression and writing never run on the sim thread
        or the M1 tick pool, and `Economicon.Persistence` starts no thread of its own.
      - **Progress.** The worker reports progress (done and total) that the host can read while a save is
        written, and that `econ bench --json` reports. A test reads progress during a save and sees it rise to
        the total.
      - **The world keeps going.** A test advances the world at least 10 ticks while a snapshot is still being
        compressed and written, and shows that the written snapshot restores to the state at its own tick, not a
        later one.
      - **Pooled buffers.** The copy at the boundary goes into reused buffers. After warm-up, taking a snapshot
        allocates exactly 0 bytes on the sim thread and the tick workers, checked with `Economicon.Testing`'s
        `Allocation.Measure`. A snapshot asked for while the previous one is still being written is handled the
        way the agents choose and record (*Agents decide*), with a test, and never allocates on the sim thread.
- [ ] **[waits] `autosave-load`.** Needs the empty `Economicon.Persistence` project on `main`. `econ bench` has
      the `autosave-load` scenario in *Performance*: 1,000 measured ticks on 8 worker threads with an autosave
      every 100 ticks, the snapshot copy counted in the tick it is taken in.
      - **Ticks.** No tick, autosave ticks included, is over 13.9 ms. Ticks without a save keep `core-load`'s
        median and 99th-percentile budgets (all provisional, see *Performance*).
      - **Allocation.** The sim thread and the tick workers allocate exactly 0 bytes on every tick, autosave
        ticks included.
      - **Background cost.** Compression and writing run on the background worker and report progress. The
        background worker's managed allocation per save is reported. A test takes snapshots of the same shape
        at two sizes of the large store, one at least four times the other, and shows the allocation per save
        does not grow with the size.
      - **Collections.** The garbage collections during the 1,000 ticks are reported (count and total pause),
        and none is a full (generation 2) collection.
      - **Loads back.** Each of the 10 snapshots restores to a world whose state hash equals the run's hash at
        the tick it was taken.
      - **Report.** `econ bench --json` reports all of these numbers. On the owner's PC in Release it exits 0
        within budget, with a newly committed baseline for that PC; the numbers are in progress.md.
- [ ] **[waits] `autosave-load` as a scenario file.** Needs `m2-run-reports` on `main`. The epic lists
      `autosave-load` among the sample scenarios every shipped scenario file belongs to. Its module joins the
      `econ` binary's catalog and its scenario file ships, so `econ run` on it exits 0 and later children
      (`m2-multi-peer-checks`, `m2-queries-watches`) run it like any other.
- [ ] **[waits] A mod can use it.** Needs the empty `Economicon.Persistence` project on `main`. TestMod's
      stores (its table stores, its grid store, its component and its tunable) are kept in snapshots with no
      registration beyond the stores themselves. A test runs a world of TestMod's modules through the public API
      alone and shows:
      - its stores' snapshot bytes hash to their trail hashes;
      - a TestMod command queued for a later tick survives the snapshot and applies after the restore;
      - the continuation check of "Restore and carrying on" holds;
      - restoring into a world without TestMod is refused naming TestMod's missing store.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job (which must also pass with compression in the native build) and the hash comparison job.

## Scope
**In:**
- The boundary-copy measurement, as throwaway code with its numbers kept.
- The content-reference type and the ID-table type in `Economicon.Content`, with their byte forms, golden files
  and fuzzed reader, and their declared public API.
- In `Economicon.Persistence`:
  - the snapshot of every store and the world state outside stores, with the ID table;
  - the checks that the event queue and entity command buffers are empty;
  - restore into a world built from the same modules, and its refusals;
  - chunked compression, the Brotli or Deflate benchmark, and the bounded, fuzzed snapshot reader;
  - the background-worker interface and progress reporting.
- The public additions to `Economicon.Sim` and `Economicon.Core` that restore needs: reading a store's bytes
  back, restoring the entity ID allocator, setting the tick, the queued commands and the written marks.
- `econ` creating the background worker; the `autosave-load` bench scenario and its baseline; its module and
  scenario file [waits: `m2-run-reports`].
- TestMod's stores in snapshots.
- Decision records for every choice under *Agents decide*.

**Out:**
- The save file: metadata, format version, per-store versions and migrations, refusal listing missing modules,
  remapping through the ID table on load, the session's per-slot sequence numbers and turn, loading on the
  background worker, and the load budget (`m2-saves`).
- Filling the ID table's content section and giving defs dense IDs (`m3-defs-database`); remapping content IDs
  and the command log after a pack-list change (`m3-save-pack-changes`).
- Marking content fields in command payloads with the content-reference type. The M3 epic gives that to M2's
  command work, and `m2-commands-events` has shipped; this goal defines the type and does not change payloads.
- Replays, the per-store hash interval and `econ replay` (`m2-replays`).
- `econ diff` and `econ bisect` (`m2-diff-bisect`).
- Queries of a snapshot, `econ inspect`, and the run option that keeps a snapshot in the run folder
  (`m2-queries-watches`).
- The control API's snapshot method (`m2-control-api`).
- Incremental snapshots, snapshots kept at checkpoints inside replays, and rolling snapshots kept during runs.
  Each snapshot copies every store in full (epic *Out* and *Decisions*).
- Undoing a tick that failed (rolling a world back). `m2-commands-events`' summary lists it as a follow-up for
  this child, but the epic does not ask for it; it stays a follow-up.
- Join-in-progress and resync downloads (design §8, built when a game needs them).
- Any change to `tradegame-game`.

## Decisions already made
- **Snapshots** (design §6, epic): blittable store blocks are copied as they are; everything else goes through
  our own source-generated binary writers; chunked and compressed with .NET's built-in compression, Brotli or
  Deflate picked by benchmark in M2; the same bytes M1 hashes; copied at a tick boundary, compressed and
  written off the sim thread. Each snapshot copies every store in full. No reflection-based serializer.
- **Background work** (epic, Claude 2026-12-09): compression and writing run on a worker thread the host hands
  in (`econ` creates it), never on the M1 tick pool, so a save never takes workers from a tick. The worker
  reports progress (done and total) that the host and `--json` output can read (design §4.2).
- **Every snapshot carries the ID table** mapping dense integer IDs back to `pack:name` (design §4.3, §6).
- **The content-reference and ID-table types are M2's, defined in `Economicon.Content` as this child's early
  task; M3 fills the content entries** (M3 epic, *Who builds what across M2 and M3*). Until M3 the content
  section is empty.
- **The world state outside stores** that a snapshot keeps (epic, *Continuing a loaded world*): the tick, the
  entity ID allocator (free slots and reuse counters), the random root, the commands queued for later ticks,
  and each store's written-since-last-hash mark. Tunable values live in a store. Command buffers and the sim
  event queue are empty at a tick boundary; the snapshot checks that instead of saving them.
- **Byte form**: `m1-table-stores-hashing` fixes the store byte form and makes it little-endian; snapshots reuse
  it as it is. `m2-binary-format`'s integers are fixed-width little-endian with unsigned 32-bit length prefixes
  (its A4, A10).
- **Tiers and the dependency rule**: `Economicon.Persistence` and `Economicon.Content` are tier L. The
  dependency rule is Core → Content → Sim → Persistence → Net → Session (design §3), and code goes only into
  projects the diagram names. The orchestrating session puts the empty `Economicon.Persistence` project on
  `main`; this goal does not create it.
- **No static mutable state; Core, Content, Sim and Persistence read no wall clock and start no thread**
  (design §5). Times are measured by `econ bench` and the host.
- **Engine numbers a game or mod would tune** are passed in by whoever builds the world or the host: the
  autosave interval, chunk size, buffer pool size, and read limits (epic *Moddability*).
- **Untrusted input**: anything read back from bytes is bounds-checked, size-limited and fuzzed (design §8).
- **No new package.** Compression is part of .NET (`System.IO.Compression`, design §11).
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.**
   - The first two tasks (the copy measurement and the two types) need only what is on `main` now.
   - Every task that adds code to `Economicon.Persistence` needs the empty project. If it is not on `main`, the
     task is blocked "waits on the empty `Economicon.Persistence` project reaching main".
   - The scenario-file task needs `m2-run-reports`. If it is not on `main`, the task is blocked "waits on
     `m2-run-reports` reaching main".
   - A task that needs other work merges `origin/main` first. A blocked task is not an owner question; the
     orchestrating session restarts the autopilot when the work lands.
   - Waiting work is planned after every task that needs nothing new: first the `Economicon.Persistence` tasks
     in the order below, then the scenario file.
1. **The boundary copy, measured** on the owner's PC, with throwaway code. The numbers decide whether the rest
   goes on as planned or the owner's question is parked (*Owner decides*).
2. **The content-reference and ID-table types** in `Economicon.Content`, committed on their own, so
   `m3-defs-database`'s two waiting tasks can use them as soon as they reach `main`.
3. **[waits] The snapshot and restore**: reading store bytes back, the allocator restore, the state outside
   stores, the empty-queue checks, the continuation check on a test world and on `command-load`'s world.
4. **[waits] Compression**: a research spike and the Brotli or Deflate benchmark, then chunked writing and the
   bounded, fuzzed reader.
5. **[waits] The background worker** with progress, pooled buffers and the "world keeps going" test.
6. **[waits] `autosave-load`** in `econ bench`, its allocation and collection report and its baseline; TestMod.
7. **[waits] The scenario file** (`m2-run-reports`).

About 8 tasks.

**Rejected:**
- **Copy-on-write stores, double-buffered state or incremental snapshots** before the measurement shows the
  plain copy cannot fit. They cost memory or change how every store is written, and the epic makes that the
  owner's choice, brought with measurements.
- **Compressing on the sim thread or the tick pool.** It would take time or workers from a tick (epic,
  *Background work*).
- **Defining the two types inside `Economicon.Persistence`.** `Economicon.Content` sits below it and needs them
  (M3 epic), so `m3-defs-database` could not reach them.
- **Waiting for the empty project before the types.** The types need no world, and two M3 tasks wait on them.

## Performance
Measured on the owner's PC by `econ bench`, Release build, exactly 0 bytes per tick after warm-up on the sim
thread and the tick workers, autosave ticks included.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 7 `m2-snapshots` | `autosave-load` (below) | every tick ≤ 13.9 ms, autosave ticks included; ticks without a save: median ≤ 4 ms, 99th percentile ≤ 6.9 ms; 0 bytes per tick on the sim thread and tick workers; background allocation per save reported and not growing with world size; garbage collections reported, no generation 2 collection | provisional: `core-load`'s M1 provisional budget (median ≤ 4, 99th percentile ≤ 6.9, maximum ≤ 13.9 ms) |

**`autosave-load`** (shape provisional, from the epic): `core-load` on 8 worker threads, plus one table store of
1,000,000 rows × 4 columns of 8 bytes registered as a 1,000 × 1,000 grid; an autosave every 100 ticks; 1,000
measured ticks. The large store is filled at setup and not written during the measured ticks, like design §6's
large slow-changing grids, so M1's rule does not rehash it. As it is, the snapshot copy of all its 32 MB plus
`core-load`'s state has only the slack between `core-load`'s tick time and 13.9 ms; this goal measures that copy
as its first task.

**How it is measured.** The autosave tick's time includes the boundary copy. Compression and writing are not in
any tick: they run on the background worker, and their time, progress, compressed size and managed allocation
per save are reported beside the tick numbers. Collections are counted over the 1,000 ticks, by generation, with
their total pause.

**Provisional budgets** follow the epic's rule:
- measure early (the first task);
- a budget that is met stands;
- agents may tighten one, never loosen it;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**No budget here.** Restoring a snapshot is part of loading, whose budget is `m2-saves`' (≤ 2 s for one
`autosave-load` save); this goal reports its restore time in progress.md. The compression benchmark has no
budget; its numbers choose the compressor.

**Developer loop.** No new limit. Each fast test stays within the gate's 1 s; the large fuzz runs, the
full-size continuation runs and the two-size allocation test go in the slow tier. The summary states the full
gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Stores:** a mod's table stores, grid stores and entity components are snapshotted, restored and checked
  exactly like the engine's, with no registration beyond the store itself.
- **Commands and tunables:** a mod's commands queued for later ticks and its tunables' values survive a
  snapshot.
- **Content references:** the content-reference type is public, so a mod's stores and components hold content
  IDs the same way the engine's do, and the ID table will map them back once M3 fills it.
- **The worker:** the background-worker interface is public, so a game host or a mod's own host hands in its
  thread through the same API `econ` uses.
- Engine numbers a game or mod would tune (autosave interval, chunk size, pool size, read limits) are passed in,
  never constants.
- No hooks, callbacks or options are added for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
- `econ bench --json` reports, for `autosave-load`: each autosave tick's time with the copy in it, the
  background time, progress, uncompressed and compressed bytes, managed allocation per save, and the
  collections by generation with their total pause.
- A snapshot read back gives a summary through the public API: its tick, every store by `pack:name` with its
  byte size and hash, the ID table's sections and entry counts, and its chunk count and sizes. `econ inspect`
  (`m2-queries-watches`) prints it as JSON later; here tests and the bench use it.
- Every refusal (a non-empty queue, a mismatched store, a bad chunk) names what and where.
- The background worker's progress is readable by the host while a save is written.

Agents run `econ bench` on `autosave-load` and quote its JSON in progress.md, not only the tests.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- how the boundary copy is made (each store's `WriteBytes` into pooled buffers, a direct block copy for
  blittable stores, or another way the measurement favours);
- the content-reference type's width, its name, and whether it has a "no content" value;
- the ID table's shape: its sections, which dense integers beyond the stores the snapshot numbers, its builder,
  and its byte layout;
- Brotli or Deflate and the level, by the benchmark; the chunk size; the pool size;
- the snapshot's byte layout and how its parts are ordered;
- how restore is exposed (on each store, on the world, or both) and what it refuses, within the tests above;
- the background-worker interface's shape and which project in the dependency rule holds it;
- what happens when a snapshot is asked for while the previous one is still being written (wait, skip, or
  refuse), as long as the sim thread never allocates or blocks for it;
- whether each snapshot also writes a log line;
- the two store sizes of the allocation test;
- `econ bench` field names; internal naming and file layout.

**Owner decides (park in questions.md):**
- if `autosave-load` cannot meet its budget by copying stores at the tick boundary, and the fix needs a
  different state layout (for example copy-on-write stores, double-buffered state or incremental snapshots,
  which cost memory or change how every store is written), that is his choice, brought with measurements
  (epic, *Owner decides*);
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check;
- any departure from the design or from the M3 epic's split of the two types to M2, including a project the
  design §3 diagram does not have.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the content-reference and ID-table types (`Economicon.Content`), the
  snapshot, restore, reader, background-worker and progress types (`Economicon.Persistence`), and the restore
  members added to `Economicon.Sim` and `Economicon.Core` (store bytes read back, the allocator restore).
- `benchmarks/baselines.jsonl`: the first baseline of `autosave-load` for the owner's PC only. Re-recording any
  existing baseline is the owner's.
- `.verified.*` golden files for the new byte forms. If a store's byte form must change so it can be read back,
  the changed goldens and any committed hash it moves are listed with the reason; no timing baseline is
  re-recorded for it.

## Dependencies and blocked work
- **On `main` now:** all of M1 (`m1-table-stores-hashing`, `m1-entities`, `m1-jobs`, `m1-acceptance` with
  `core-load`), `m2-binary-format`, `m2-commands-events` (the queued-command read and the empty-queue check), and
  `Economicon.Content`.
- **Not on `main`:** the empty `Economicon.Persistence` project (tier L, with its test project). `Economicon.Net`
  now references `Economicon.Sim` directly because Persistence did not exist when it was added; the
  orchestrating session puts Persistence between them and teaches the layer dependency test the new layer.
  Every task after the first two waits on it.
- **Not on `main`:** `m2-run-reports`, for the `autosave-load` scenario file only.
- **Waiting on this goal:**
  - `m3-defs-database` T7 (dense IDs through the content-reference type) and T8 (filling the ID table's content
    section), both blocked "waits on `m2-snapshots` reaching main". They need only the two types. Because the
    types are committed on their own and need nothing else, the orchestrating session can offer the owner an
    early pull request of them; whether to is the orchestrating session's and the owner's call, not this
    goal's.
  - `m2-saves` starts once this goal is on `main`; `m2-replays`, `m2-diff-bisect`'s `diff` tasks,
    `m2-queries-watches`' snapshot tasks and `m2-control-api` depend on it.
  - `m3-save-pack-changes` remaps through the ID table this goal defines.

## Risks and unknowns
- **The copy may not fit in a tick.** Copying 32 MB plus `core-load`'s state at the boundary is the epic's named
  unknown. The first task measures it before anything is built on it.
- **Garbage collection from background work.** A collection pauses every thread, so background allocation can
  cause a hitch that a sim-thread allocation count misses. Buffers are pooled, the compressors' own allocation
  is measured in the benchmark, and collections are reported by generation.
- **Store byte forms were made for hashing.** Restoring needs each to be read back, including which archetype
  each entity sits in and the allocator's free-slot order. If a form lacks something restore needs, it changes
  with a version bump, and every golden and committed hash it moves is listed (*Owner files*).
- **The ID table is shared with M3.** `m3-defs-database` chose one dense-ID space over every def, numbered pack
  by pack in load order (its A4, A5), and must fill the content section without touching the snapshot's own
  sections. If that cannot be done cleanly, it is raised with that lane, not solved with a second type.
- **The M2 epic's Breakdown does not name the two types**; only the M3 epic does. This goal follows the M3 epic,
  which says both epics agreed it.
- **Fixed-width bytes are larger.** `m2-binary-format` found fixed-width integers 2.3 times varint's size before
  compression, so compression carries more of the size; the benchmark shows it.
- **`ByteWriter` cannot reserve a length and fill it in later** (`m2-binary-format` follow-up). Chunk lengths may
  need that; it is an additive change to `Economicon.Core`.
- **Compression in the native build.** .NET's compressors use a native library; the NativeAOT job must run them.
  Compressed bytes may differ between machines, so nothing compares them.
- **The background worker must not block the sim.** A slow disk or a busy PC must never make a tick wait; the
  "previous snapshot still being written" rule covers it.
- **Inputs still landing.** `m2-run-reports` is not on `main`; use the shapes that shipped and follow the blocking
  rule in *Approach*, step 0.
- **Context size.** Plan the measurement, the types, the compression spike and each implementation as separate
  tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with `autosave-load` listed with its tick numbers, its baseline, its bytes per tick (0), its
   collections (none of generation 2) and its background numbers.
3. Read in `work/m2-snapshots/progress.md`: the boundary-copy measurement and the compression decision record
   with their numbers.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
