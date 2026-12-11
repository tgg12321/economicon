# Copies of the world without a stall

## For the owner
**What changed for you:**
- A large world copies itself without the game ever running slow
- A loaded copy carries on exactly as the world it came from
- Mods' own data rides in every copy with nothing extra for them

**Before you merge:**
- Two things wait for your answer: the one-second check limit, and the memory-pause rule
- The last review found one problem that only you can settle, so this comes to you unfinished

## Details

**Status: needs owner.** Two adversary rounds ran. Round 1's blocking finding was fixed (T12) and round 2
confirmed it closed; round 2's own blocking finding is a check only the owner may change, parked as Q2. The
finish-goal rule adds no task after a second round, so the goal comes over with that one question open.

### What was built

`Economicon.Persistence` is new: `WorldSnapshot` copies every store of a running world at a tick boundary
into buffers it keeps for its life (each store through `IStateStore.WriteBytes`, which is the only way that
also works for a store a mod registered), plus the state outside the stores (the entity ID allocator, the
world's time and tick, the queued commands for later ticks, the ID table of every dense integer the bytes
use); `SnapshotChunks` and `SnapshotWriter` frame that copy into Brotli-compressed 256 KiB chunks, each with
its own hash, on a background thread of the host's with progress a host can read; `SavedWorld` reads them
back, and `RestoreInto` refuses a world that does not match the snapshot (a different store set, a different
registration of a store, a different seed, bytes cut short or left over, a damaged chunk) before it writes
anything into it. `Economicon.Content` gained the two types M3 was waiting on, `ContentRef` (eight bytes, the
dense ID plus one, so zero bytes mean "no content") and `IdTable` with its builder. Every store can now read
its own bytes back (`TableStore.ReadBytes`, `Component.ReadBytes`), which `main` could not do.

`econ bench`'s `engine:autosave-load` is the proof: `core-load`'s world plus a large slow-changing grid,
8 worker threads, a save every 20 ticks, reporting each save's tick cost, background cost, bytes and
compressed bytes, the pass's collections by generation and the pause they cost, and failing itself if a save
was refused, missing or threw. A mod's stores, command and tunable ride through a snapshot and back
(TestMod's proof), and a snapshot of a modded world is refused by the unmodded game with a message naming
what is missing.

How to see it working:

- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` - the `engine:autosave-load`
  entry holds the numbers below. (The whole suite exits 1 on this PC because `diag-load`, `fixed-math` and
  `dmath`, all already on `main`, miss their budgets under load; `autosave-load` passes.)
- `dotnet run -c Release --project src/Economicon.Cli -- run scenarios/autosave-load.json --runs tmp/x --json`
  - the shipped scenario: the same world, its grid claimed, its hash trail per tick (A6: the saves stay in
  the bench, where the baseline and budgets live).
- `pwsh -NoProfile -File scripts/check.ps1 -Full` - the gate, including the slow-tier snapshot tests.

**The numbers** (this PC, Release, quiet pass, at the branch head): `engine:autosave-load` median
**1.4977 ms**, 99th **2.5099 ms**, maximum **3.9782 ms**, **0 bytes allocated on the sim thread**, 0 hitches,
**0 collections of any generation**, 0 ns paused, **13 saves written, 0 refused**, 36,524,845 bytes a save;
against its stored baseline, median -13.4 % and 99th -0.5 %. The boundary copy is memcpy-bound and linear
(32 MB 1.854 ms median, 128 MB 6.719 ms, 288 MB 14.698 ms), so the plain-copy design has about 4x headroom
over the approved world size before a 13.9 ms tick breaks - which is why *Owner decides*' "different state
layout" question was never parked.

### The final review

**Round 2's verdict: FIX FIRST**, on one finding of its own; round 1's blocking finding is closed, not moved.
Both rounds ran the full gate themselves and both came back green on the branch head.

- **Round 2's finding (parked as Q2, not fixed).** The `autosave-load` pass judges "no collection of the
  oldest generation" on **process-wide** GC counters, and the fast-tier test runs the pass inside the test
  host, so a collection any other test causes fails the pass and reddens the gate. That is what reddened
  macOS on `6397dec`: in the same job the outer run of that test passed and only the nested gate's run saw a
  collection. The probe reproduces it (41 collections counted from one unrelated allocating thread, while the
  pass's own allocated bytes stayed 0). Every way out changes what a check fails on, which the workflow puts
  with the owner; Q2 carries two options and a recommendation.
- **Round 1's finding (fixed, T12).** An archetype with no component at all was legal and a mod reached it in
  one line, but its entities had a row in no store, so no snapshot held them and a restore left the world
  saying they were alive with nowhere to find their rows. Such an archetype is now refused when the world
  loads, with the module named and the fix in the message. Round 2 attacked the fix: the refusal is at the
  only place an archetype can be made, deleting it turns exactly the two behaviour tests red, worlds whose
  archetypes have components build, run and hash as before (`autosave-load`'s final state hash is unchanged
  byte for byte), and the marker component the message advises works end to end.
- **Disagreements on record.** Round 1 read the shipped scenario taking no autosaves as plan.json's T10 not
  met; that is A6, decided with its reason, and goal.md's own *Done when* wording is met, so no task followed.
  Round 2 corrected two over-claims in the T12 record (the "holds by construction" wording, and one of three
  tests described as red before the change); both are fixed in progress.md.

### Assumptions, each reversible by the owner

- **A1:** the in-memory copy and the compressed file are two layers, built in that order.
- **A2:** a snapshot numbers the stores in the world's own store order.
- **A3:** copies are packed quickly rather than as small as they could be (Brotli quality 1).
- **A4:** a copy asked for while the last one is still being packed is turned down, and the asker is told.
- **A5:** a copy writes no line to the world's log; the run's report carries it.
- **A6:** the shipped scenario runs the world and claims its grid; the saves stay in the benchmark.
- **A7:** a kind of thing with nothing on it is turned down when the world loads (round 1's finding).

### Decisions on record (progress.md)

- **T1:** the boundary copy goes through each store's own byte writer into one pooled buffer a store - as
  fast as a raw block copy, allocates nothing, and the only way that works for a mod's store.
- **T2:** the content reference is eight bytes holding the dense ID plus one, so zero bytes mean no content.
- **T2:** the ID table has sections named by namespaced ID (two engine constants), a builder that refuses a
  clash as it arrives, and a frozen little-endian byte form, version 1.
- **T3:** reading bytes back is a `ReadBytes` of exactly one store's bytes on the store itself.
- **T3:** no store's byte form had to change to be read back, so no golden file or committed hash moved.
- **T3:** a restore replaces what a store holds, and no system may make one.
- **T4:** the snapshot's parts and their order, as `WorldSnapshot`'s remarks state and T6 writes.
- **T4:** the copy goes into buffers the snapshot keeps for its life; T7 pools snapshots over that.
- **T4:** a snapshot refuses a half-done world before it refuses the running tick.
- **T5:** how a world is restored from a snapshot it cannot name, and that every store is checked before any
  is read, so a refusal never leaves a half-restored world.
- **T5:** what a restore refuses, and what it leaves to `m2-saves` (migrations and changed modules).
- **T6:** Brotli, quality 1, window 22, one compressor a save flushed at each chunk boundary, 256 KiB chunks.
- **T6:** a chunk's damage is caught by its own hash, with the end marker's hash kept beside it.
- **T7:** the writer, the progress and their types live beside the snapshot; the thread is the host's.
- **T7:** a save asked for while the last is still being written is dropped and the asker told (A4).
- **T8:** the large grid is filled when the module registers, so no system declares a write to it.
- **T8:** the scenario reports its saves as a list and fails itself on the promises a number cannot keep.
- **T8:** the scenario's budget stays `core-load`'s three numbers.
- **T8:** the allocation test uses two store sizes, 200x200 and 800x800, driving the saves one at a time.
- **T9:** a snapshot of the mod's world is refused by the game's own pack - the case a player meets.
- **T11:** `autosave-load` keeps its ten saves with a pooled copy for every save (13 for the suite's run).
- **T12:** refuse an archetype with no component rather than record or derive its rows; nothing on disk
  depends on the refusal, so it can be dropped later without a format change.

### Notes for review from the gate (not failures)

All six were already there before the last task; none is T12's.

- `src/Economicon.Content/PublicAPI.Unshipped.txt` changed - the declared public API of the two new content
  types (T2).
- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed - the declared public API the snapshot needed from
  the core (the allocator's state, the byte reader's refusals).
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed - the new project's whole public API.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed - each store's `ReadBytes` and the restore surface
  (T3), plus T12's query of no components and the rows it visits.
- `tests/Economicon.Content.Tests/ContentRef.Bytes.verified.txt` changed - the content reference's frozen
  byte form, new in T2.
- `tests/Economicon.Content.Tests/IdTable.Bytes.verified.txt` changed - the ID table's frozen byte form, new
  in T2.

No budget was loosened, no baseline re-recorded, no test skipped, removed or renamed, and no analyzer,
package or CI setting touched anywhere in the goal.

### Still open

- **Q2 (this session):** should the no-collection rule be judged only while measuring? Round 2's blocking
  finding, with its probe and two options. Nothing can change what a check fails on without the owner.
- **Q1 (T6):** should a quick check allow more than a second for one check while the owner games? Six
  sessions of evidence now, including two reds in this session with nothing uncommitted and the full gate
  green on the same commit minutes before.

### Follow-ups (not tasks)

- Crafted snapshot bytes can hold two components of one archetype claiming different row counts, or an
  allocator free list that disagrees with the component rows; stores are checked one at a time, so such a
  snapshot restores into an inconsistent world rather than being refused. `m2-saves` owns untrusted bytes.
- The snapshot fuzzer mutates the compressed stream, so nearly every mutation dies on the per-chunk hash; a
  fuzzer over the plain chunk payload belongs with the above.
- Brotli's quality and window are constants in code; chunk size, interval, pool size and read limits are all
  passed in.
- A world whose queued-command count grows past a pooled copy's high-water mark allocates on the sim thread
  inside the tick (108 KB when first seen), and there is no public way to pre-size those buffers.
- `SavedWorld.Parsed` reads the ID table under the default byte limits rather than the limits passed in;
  harmless today because the bytes present bound it.
- `World.FinalStateHash()` throws on a world restored but not yet ticked; `m2-saves` and the control API will
  want a hash immediately after a load.
- Restoring into a world that has already run ticks holds (probed twice), but no committed test covers it.
- The full-size save (36 MB, 140 chunks) is round-tripped only by hand; committed chunk round trips use small
  worlds, so no test would catch a chunking defect that appears only at many chunks.
- The suite's `autosave-load` pools one copy a save (13 x 36.5 MB), so the bench's memory grows with the save
  count rather than with the world.
- A tick that records more spawns than the world's entity bound allows leaves live IDs with no row: the
  allocator is not rolled back when its allocation throws. Snapshots reproduce it exactly, so nothing
  diverges; the rollback belongs with the entity allocator (`m1-entities`).
- A restore into a world that registers the same stores but groups their components into different
  archetypes is accepted silently - the snapshot records no table layout anywhere. That is the case
  `m2-saves`' "refuse a save whose modules changed" has to cover, and it may need the format to say more.

### The check

- `pwsh -NoProfile -File scripts/check.ps1 -Full` on the branch head, this PC:
  `[ok] build 28.6s / [ok] tests (all) 426.2s / [ok] guard scan 12.8s` - **`GREEN in 467.7s`**, exit 0, the
  six notes above. The adversary's independent full run in its own worktree of the same commit:
  **`GREEN in 488.6s`**, exit 0, the same six notes.
- CI on the branch head (`2bc0585`, run 48840306809): **green on all five jobs** - Windows, Ubuntu, macOS,
  the AOT build, and the four hash trails the same bytes. The two commits before it were red for reasons
  outside this goal's code: once the Q2 collection counter on macOS, once a five-minute timeout inside a
  `main` test's nested gate on Windows plus a macOS runner that was never allocated. Both passed on the next
  run with nothing changed, which is Q2's and Q1's evidence rather than a defect here.
