# World data you can check for a match: table stores, their fixed byte form, xxHash3 per store and the hash trail

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09 by Claude from the approved epic's Breakdown (item 6), drafted under the owner's delegation: on 2026-12-08 he said "work through the rest of m1 and we will reconvene", and children that follow the approved epic count as approved. On 2026-12-09 he approved the parallel lanes and said "just proceed and i will review your decisions after the fact". The epic reserves no choice for this child beyond its guardrails and the `System.IO.Hashing` grant, so *Owner decides* holds only the guardrails and one conditional trade-off.
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** World data you can check for a match
**Summary:** Gives the world one way to keep its data, and a short fingerprint of that data at every step. When two PCs show the same fingerprints they hold the same world, and a mismatch shows when and where they split. Data that has not changed is not fingerprinted again.
**You'll get:**
- A fingerprint of every piece of world data at every step
- Fingerprints made the same way on Windows, Linux and Mac
- Unchanged data skipped; a million-row table done in one frame's time
- Mods add their own world data, fingerprinted like the engine's

## Why
Every equality check in M1 and later compares world state: the thread-count sweep, many worlds in one process,
the cross-machine check, and in M2 record-and-replay, desync detection and bisect. All of them compare hashes.
A hash is a short fingerprint of a store's bytes. Today the engine has no state storage and no hash. Design
§4.3 gives the world two kinds of storage behind one interface (`IStateStore`): entity tables (`m1-entities`)
and dense struct-of-arrays tables. Design §6 hashes each store with xxHash3 over the same canonical bytes a
snapshot writes. It skips a store no system has written since its last hash, and keeps the hashes in a trail.
Design §4.4 has systems declare which stores they read and write, and debug and test runs fail a system that
touches a store it did not declare. This child builds the interface, the tables, the byte form, the hashing, the
trail and that check. The byte form is fixed early on purpose: M2's snapshots reuse it, so a wrong choice costs
M2 (epic, *Risks*).

## Done when
Items 1 to 4 need only the empty `Economicon.Sim` project on `main`. Items 5 to 7 need `m1-world-schedule` on
`main` (see *Waiting on other lanes*). Item 8 closes the goal.

- [ ] **1. One store interface, and table stores.** `Economicon.Sim` declares a public store interface (design
      §4.3's `IStateStore`, or the name recorded in progress.md). Every store has a `NamespacedId`, writes its
      fixed byte form and gives its 64-bit hash through it. `m1-entities` and M2's snapshots will use the same
      interface. A public table store type keeps dense columns as struct-of-arrays, one plain array per column.
      Its row count is set when it is created, and it hands out a column as a span without copying. Column
      element types come from a fixed list recorded in progress.md that holds at least `long` and `Fixed64`.
      Creating a table with any other element type throws an exception naming the type and the store's ID,
      with a test. After warm-up, reading and writing columns allocates exactly 0 bytes (`Allocation.Measure`
      from `Economicon.Testing`).
- [ ] **2. Fixed byte form and xxHash3.** progress.md has a decision record for the byte form, per the workflow
      doc's *Decide with evidence*. It compares at least two real options, including design §6's form
      (blittable column blocks copied as they are in memory), and measures each on `hash-load`'s shape. It
      cites sources opened in this goal and states how M2's snapshots reuse the form. The form's byte order is
      little-endian on every machine. Every supported target (x64 and ARM64) is little-endian, so design §6's
      copy-as-is form meets this; on a big-endian host the engine fails loudly instead of writing other bytes.
      The form depends only on the store's layout and row values, never on spare capacity or write history,
      and its row count and column layout are part of it. A store's hash is xxHash3 from
      `System.IO.Hashing`, computed over exactly the bytes the form writes, and a test shows the two agree.
      Fixed-input tests compare a small table's bytes and hash with constants in the test. CI runs them on
      Windows x64, Linux x64 and macOS ARM64, and all three are green with the same constants. Tests show that
      changing one value in any column, the row count, or the column layout changes the hash. progress.md
      shows the hash test turning red when one byte of one column changes. No `PublicAPI.*.txt` line names a
      `System.IO.Hashing` type (this goal's decision, so the hash can be replaced without changing the public
      API). After warm-up, hashing a store allocates exactly 0 bytes.
- [ ] **3. An unwritten store is not hashed again.** A store counts how many times it was actually hashed, and
      the count is readable through the public API. Tests show the following. A store with no write since its
      last hash returns that hash on 100 more requests, and its count does not move. A store written through
      each of the store's own write calls is hashed again, and the new hash equals the hash of a freshly built
      store holding the same values, so no stale hash is returned. Writes that outlive the call that granted
      them (for example, a span kept after its write was over) are item 5's subject, inside a world; the
      decision record says what a caller using a store outside a world must do.
- [ ] **4. `hash-load` and its budget.** `EngineSuite` has the `engine:hash-load` scenario from *Performance*.
      Every tick it writes every row of a table store of 1,000,000 rows × 4 columns of 8 bytes and hashes it,
      and it also asks for the hash of a second table store that no tick writes. On the owner's PC in Release,
      `econ bench` runs it within budget at exactly 0 bytes per tick against a committed baseline for that PC.
      The numbers are in progress.md. Under `econ bench --json`, the scenario's `Produced` text is the last
      tick's hash, written as `0x` and 16 uppercase hex digits like `rng-draws` and `entity-ids`. The
      unwritten store's hash count over the measured ticks, which is 0, is in a report field of its own.
- [ ] **5. Stores in a world, and declared reads and writes** *(needs `m1-world-schedule` on main)*. A module
      registers table stores by ID through the module builder `m1-world-schedule` ships (design §4.6, the same
      call for engine and mod code), and the built `World` owns them. Two worlds built from the same inputs
      share no store. Registering two stores under one ID fails the world build with an error naming the ID
      and both modules, with a test. Each system declares the stores it reads and writes. Tests show that a
      system fails, with an exception naming the system's ID, the store's ID and the access, when it reads a
      store it did not declare, writes a store it declared only for reading, or writes a store it never
      declared. The check runs in Debug builds and in every test run, whatever the build configuration
      (including the Release tests of `check.ps1 -Full`). It is off in `econ bench`'s Release runs, and every
      budget is measured with it off. A store is marked written from the declared writes of the systems that
      ran (design §6), so item 3's skip works inside a world. Inside a world, a write that reaches a store
      outside the run of the system that was granted it (for example, through a span kept past that system's
      run) is either impossible or caught. The decision record says which, and a test shows it (for a
      compile-time guarantee, progress.md records the compiler error the offending code gets).
- [ ] **6. The hash trail** *(needs `m1-world-schedule` on main)*. In `Publish` (design §4.4), the world
      records every store's hash at every hash tick in a trail. The trail is a ring whose capacity, like the
      hash interval, is passed in by whoever builds the world. The interval defaults to every tick. A public
      read gives the trail's entries (tick, store ID, hash) in one fixed order recorded in progress.md. Tests
      show the following:
      - Two worlds built from the same seed, modules and inputs give identical trails over 100 ticks, run one
        after the other and interleaved tick by tick on one thread.
      - In a world where one store gets one different value at tick k, the first difference in the trail is
        at tick k, on that store's entry.
      - A store no system writes appears in the trail at every tick with an unchanged hash while its hash
        count stays still.
      - With an interval above 1, entries are recorded only on hash ticks, and a write made between two hash
        ticks still makes the store hashed again at the next one.
      - A full ring drops its oldest entries first, and the read order stays the fixed order.
      - After warm-up, a tick with stores, hashing and the trail allocates exactly 0 bytes, with the access
        check on and with it off.

      `engine:schedule-load` still meets its budget against its stored baseline, which is not re-recorded.
      For each scenario that runs a world, `econ bench --json` reports, in report fields of their own, the
      final state hash (the store hashes of the last tick combined in the trail's order) and each store's
      last hash, in the same `0x` text form as item 4.
- [ ] **7. A mod can use it** *(needs `m1-world-schedule` on main)*. `testmods/TestMod` registers its own table
      store (`testmod:...`) through the public API alone, with a system of its own that declares and writes
      it. A test of TestMod's code shows three things. The store's entries appear in the world's hash trail.
      Its hash changes on the ticks the system writes. A TestMod system that writes a store it did not declare
      fails the same way an engine system does. No engine file names the mod.
- [ ] **8. Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is also green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs and the NativeAOT job. The NativeAOT job publishes only `econ`, and the trimmer drops code nothing
      reaches, so it proves that `System.IO.Hashing` passes the build games ship as only because `econ`
      references `Economicon.Sim` and `hash-load` in `EngineSuite` reaches the hashing code. Once
      `m1-determinism-analyzers` is on `main`, `Economicon.Sim` and TestMod build clean under its six rules,
      with no suppression.

## Waiting on other lanes
The epic's *Parallel lanes* rule (owner, 2026-12-09) applies. This child starts while `m1-world-schedule` is still
running.
- **Items 1 to 4** need only the empty tier L `Economicon.Sim` project and its test project on `main` (branch
  `goal/m1-sim-scaffold`). The first task merges `origin/main` first. If the project is not there yet, the task
  is marked blocked with "waits on the empty `Economicon.Sim` project reaching main".
- **Items 5, 6 and 7** need `m1-world-schedule` on `main` (`World`, `WorldBuilder`, modules, systems, the
  `Publish` phase). Plan those tasks last. Each one merges `origin/main` first. If `m1-world-schedule` is not
  there, the task is marked blocked with "waits on `m1-world-schedule` reaching main". That is not an owner
  question. Use the names that child shipped, not the ones the design or this goal guesses. This child owns
  systems' declared reads and writes, the access check and hashing in `Publish`. If `m1-world-schedule` shipped
  part of them, use what it shipped and add only what is missing.
- **Clearing a wait.** At orientation, a session merges `origin/main` and, for each task whose `blocked_by`
  starts with "waits on", clears `blocked_by` if the named work is now on `main` (plan.json allows changing
  `blocked_by`), then picks tasks as usual. The autopilot skips blocked tasks and exits without starting a
  session when no task is workable, so the orchestrating session does the same merge and clearing on the goal
  branch, and pushes it, before it restarts the autopilot.
- **Health while waiting.** When the only tasks left wait on another lane, status.md says Health `slowed`, not
  `stuck`, with a `**Now:**` line saying the work waits for another part of the engine to land. `stuck` is for
  waits on the owner.
- **`m1-determinism-analyzers`**: when it reaches `main`, the next session merges `main` in and fixes what the
  six rules find (item 8).

## Scope
**In:**
- The store interface and the table store type in `Economicon.Sim`, with their declared public API.
- The fixed byte form of a table store, and its decision record.
- The `System.IO.Hashing` package (granted), and xxHash3 per store over the byte form.
- The per-store hash count, and skipping a store that was not written since its last hash.
- Registering table stores through modules, and the duplicate-ID load error.
- Systems' declared reads and writes, the check in Debug and test runs, and written marks from declared writes.
- The hash trail: a ring with capacity from the world builder, a world-wide hash interval from the world builder
  (default every tick), a public read, and the final state hash.
- `engine:hash-load` with its committed baseline. The hash-related fields of `econ bench --json`.
- TestMod's table store and system.

**Out:**
- Entity storage, components, command buffers, and putting the entity ID allocator's state in the trail
  (`m1-entities`, which brings entity storage into the trail).
- Running a system's work in parallel chunks, hashing on worker threads, and any threads at all (`m1-jobs`).
- The thread-count sweep, many worlds on one pool, and `core-load` (`m1-jobs`, `m1-acceptance`).
- Comparing hashes between machines or between the regular and NativeAOT builds in CI (`m1-ci-hash-compare`).
  Item 2's fixed-input tests are the only cross-machine check here.
- Snapshots, saves, compression, writing the trail into reports or files, diff, bisect and `econ inspect` (M2).
  This child writes the byte form and hashes it. It writes nothing to disk.
- Source-generated serializers for stores that are not blittable (design §6, M2), and column element types
  beyond the recorded list.
- Per-store hash intervals, and a Release default interval other than every tick (design §6 names "every N ticks
  in release" without an N). Every M1 scenario hashes every tick. Each is a follow-up in progress.md.
- Resizing a table after the world is built. No M1 scenario needs it.
- Running non-conflicting systems at the same time (design §4.4 and the epic keep that for later).
- A new `econ` verb, and any change to `tradegame-game`.

## Decisions already made
- **One interface for every store** (design §4.3). Tables are struct-of-arrays over plain arrays. State holds IDs,
  never object references. No `Dictionary` or `HashSet` iteration in sim logic.
- **Hashes are xxHash3, one per store, over the same bytes a snapshot writes**. A store that no system wrote
  since its last hash is not hashed again (design §6; epic, *Decisions already made*).
- **One world-wide hash interval in M1.** Design §6 gives each store an interval; M1 passes one interval for the
  whole world. That narrows §6 rather than changing it: a per-store interval can be added later without changing
  the byte form, the trail or any hash.
- **Package granted:** `System.IO.Hashing` (Microsoft, MIT licence, compatible with AGPL-3.0-only), by the
  owner on 2026-12-09 (epic header), for xxHash3 only. It is added to `quality/Packages.props` at a 10.0.x
  version that matches the runtime the `global.json` SDK brings. The logging package's 10.0.15 is the
  precedent. Design §11 lists it as part of .NET, used directly. This goal still keeps its types out of every
  public engine API, so the hash can be replaced without a public change. No other package.
- **Declared reads and writes, checked in Debug and test runs** (design §4.4). With the check off, it costs at
  most one check per store access and allocates nothing. `hash-load` and `schedule-load` meeting their budgets
  with the check off is the proof. The tests and `econ bench` run the same Release-compiled `Economicon.Sim`,
  so a Debug-only compile switch cannot be how it is turned off.
- **Engine numbers a game or mod would tune** (here, the hash interval and the trail's capacity) are passed in by
  whoever builds the world (epic, *Moddability*).
- **Tier L** (design §5): `Economicon.Sim` is tier L, with no `float` or `double` in state or arithmetic. Overflow
  throws, never wraps. No static mutable state. The world owns its stores and trail (principle 4). No reflection
  (principle 8).
- **What already exists and is used as shipped:** `NamespacedId`, `EntityId`, `EntityIdAllocator`, `WorldSeed`,
  `RandomSource`, `Fixed64` and `DMath` in `Economicon.Core`. `BenchmarkScenario` and `TickBudget` for the
  scenario. `EngineSuite` in `Economicon.Cli` for the engine suite. `Allocation.Measure` in
  `Economicon.Testing`.
- **Hash text in JSON** follows what `EngineSuite` already writes for `rng-draws` and `entity-ids`: `0x` and 16
  uppercase hex digits.
- **Baselines** (epic amendment, 2026-12-09): `hash-load`'s first baseline may be recorded on a busy PC and is
  re-recorded later in a quiet window. A speed budget measured while other lanes run counts as measured: a
  pass stands, and a miss is measured again once the PC is quieter before it counts.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for
  trade-offs, never copied.

## Approach
0. Merge `origin/main` and confirm the empty `Economicon.Sim` is there (see *Waiting on other lanes*).
1. Spike first (epic risks): add the package and hash a 32 MB buffer from tier L `Economicon.Sim` at 0 bytes,
   called from a first version of `hash-load` in `EngineSuite`, so `econ` references `Economicon.Sim` and the
   NativeAOT publish really includes the hashing code. See it pass the NativeAOT job and the three OS jobs.
   Measure at least two byte-form options on `hash-load`'s shape, and write the decision record before the
   public surface is built. The record also says how the written mark is set by the store's own write calls
   (item 3); how a write outside a system's run is prevented or caught waits for item 5.
2. The store interface and the table store, test first.
3. The byte form and the hash, with the fixed-input tests landing in the same task so CI checks the three
   machines from the start.
4. The hash count and the unwritten-store skip.
5. `hash-load` and its baseline.
6. Last, in this order, each merging `origin/main` first: registration, the declared reads and writes and the
   check against writes outside a system's run; the trail and the `econ bench --json` fields; TestMod.

Rejected:
- One hash over the whole world. It would allow no per-store first difference for M2's bisect, and no skipping
  of unchanged stores.
- Hashing stores by walking their fields with reflection (principle 8).
- Our own xxHash3 (about 300 lines with a real risk of a subtle bug; the owner granted the package instead).
- A cryptographic hash. It is slower, and finding desyncs is not a security job (design §6 names xxHash3).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, one thread, with the access check
off, at exactly 0 bytes per tick after warm-up.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `hash-load`: one table store of 1,000,000 rows × 4 columns of 8 bytes, written and hashed | median ≤ 6.9 ms; an unwritten store is hashed 0 times (a count) | provisional (owner, 2026-12-06) |

Provisional budgets follow the epic's rule: agents may tighten one from their measurements, never loosen it. One
that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go on.
`TickBudget` also needs a 99th percentile and a maximum; the agent sets them from measurements, with a reason, as
`EngineSuite`'s `fixed-math`, `rng-draws` and `entity-ids` budgets were. Naming them is not loosening.
`engine:schedule-load` keeps `m1-world-schedule`'s budget after this child adds stores and the trail to the tick
(item 6). Registering stores and checking for duplicate IDs happen at world build, never per tick, so they have
no budget. Developer loop: no new limit. Each fast test stays within the gate's 1 s, and the million-row tests go
in the slow tier if they need to. The summary states the full gate's time before and after.

## Moddability
No content until M3, no mod loader until M6. A C# mod reaches exactly what engine code reaches:
- The store interface and the table store are public types in `Economicon.Sim`.
- A mod registers its own table stores under its own `pack:name` IDs through the same module call as the engine.
- A mod's system declares its reads and writes the same way and is checked the same way.
- A mod's stores are hashed and appear in the trail like any other. Adding a mod's store adds entries to the
  trail and never changes the hash of an existing store.

The hash interval and the trail's capacity are passed in by whoever builds the world, so they can move into
content in M3 without a rewrite. No hooks, callbacks or options are added for modders. Not here: a mod reading or
writing another module's store beyond what it declares, or replacing another module's store. The design
describes neither. Proof: item 7 of *Done when*.

## Visibility
`econ bench --json` shows the work: `hash-load`'s last hash and the unwritten store's hash count (item 4), and
for every scenario that runs a world, the final state hash and each store's last hash (item 6). The trail's
public read lets any test, and M2's `inspect`, `diff` and `bisect`, see every store's hash at every tick. No new
verb. World state becomes browsable with M2's `inspect`.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- The store interface's members, and the table store's API: how columns are declared, read and written.
- The list of column element types, at least `long` and `Fixed64`.
- The byte form's details: its header, how the layout is described, alignment, and whether a layout version is
  in it. These follow the decision record and the constraints in item 2 (byte order is little-endian).
- The xxHash3 seed, and the package's exact 10.0.x version.
- How a store is marked written (from declared writes, from write access handed out, or both), and how a write
  outside a system's run is prevented or caught.
- How systems declare reads and writes, and whether a write implies a read.
- How the access check is switched on in every test run and off in Release play, within the cost bar in
  *Decisions already made*.
- The trail's layout, its default capacity and its read API. The fixed order of stores in the trail (default:
  ordinal ID order, independent of registration order).
- How the final state hash combines the store hashes.
- The names and shape of the new `econ bench --json` fields, and what extra numbers `hash-load` reports.
- `hash-load`'s 99th percentile and maximum, set from measurements with a reason, as `EngineSuite`'s
  `fixed-math`, `rng-draws` and `entity-ids` budgets were.
- Exception types. Internal naming, namespaces and file layout.

**Owner decides (park in questions.md):**
- Loosening any budget, provisional or not.
- Re-recording an existing baseline (`schedule-load`, `diag-load` or any other). Recording `hash-load`'s first
  baseline is allowed (epic amendment).
- Any package beyond `System.IO.Hashing`.
- Anything that weakens a check: suppressing an analyzer rule, turning the access check off in a test, or
  skipping or loosening a test.
- Any process file.
- Any departure from the design doc: a hash other than xxHash3, a store hashed again when it was not written,
  or a byte form that M2's snapshots cannot reuse as it is.
- A design decision with a significant trade-off that is costly to change later. The one foreseen here: if the
  byte-form evidence points away from design §6's form (blittable column blocks copied as they are), park it with
  the measurements.

**The owner is unavailable overnight (2026-12-09).** Agents still write every such question in questions.md in
the normal format, with the recommended option first, and park the task as usual. Agents do not decide owner
questions themselves. For a design question (a departure from the design doc or a costly trade-off, such as the
byte form), the orchestrating session decides it with the recommended option, per the owner's 2026-12-09
instruction, records that in questions.md, and leaves it for his review after the fact. The guardrail questions
are excluded and stay parked for the owner, while tasks that do not depend on them go on: loosening a budget,
re-recording an existing baseline, a further package, weakening a check, and any process file.

## Risks and unknowns
- **The byte form outlives this goal** (epic risk). M2's snapshots, saves and replays reuse it, so changing it
  later changes every saved file and every recorded hash. Settle it in the spike with measurements, and freeze
  it with item 2's fixed-input tests.
- **Bytes that differ between machines.** Struct padding, auto layout, or reading memory in the machine's own
  byte order can make the same values give different bytes. Restrict the column types to the recorded list, and
  let the three-OS fixed-input tests catch anything left.
- **The package in the shipped build.** The epic found no `System.IO.Hashing` in the .NET 10.0.15 runtime
  folder, so it is a package line. It must pass the NativeAOT job with trim warnings as errors (design §11). The
  spike checks this on day one, through `econ` reaching the hashing code (item 8).
- **A stale hash.** If a write can reach a store without marking it written (a span kept past a system's run),
  the skip returns an old hash and an equality check passes when it should fail. Item 3 covers the store's own
  write calls; item 5 makes a write outside a system's run impossible or caught, with a test.
- **The access check and zero allocation.** Later allocation tests run in test runs, where the check is on, so
  the check itself must allocate nothing (item 6).
- **`m1-world-schedule` is being built in parallel.** Its module, system and phase APIs are not known yet, and it
  reaches `main` only when the owner merges it, so items 5 to 7 may stay blocked overnight. They adapt to what it
  ships. Items 1 to 4 do not wait on it.
- **Merge conflicts with `m1-world-schedule`.** Both lanes add a reference from `econ` to `Economicon.Sim` and
  scenarios to `EngineSuite`. Adding `Economicon.Sim` to `econ` may change `econ info --json`, which the
  NativeAOT job compares byte for byte between the two builds. Expected and routine: resolve on merge.
- **A busy PC.** `hash-load` moves 32 MB a tick, which is sensitive to memory bandwidth shared with other lanes
  and the owner's games. Apply the epic's rule for budgets measured under load.
- **Context size.** Plan the spike and the byte-form decision as their own task, apart from the
  implementation.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, with `engine:hash-load` listed with its numbers, its baseline, its hash and an unwritten-store hash
   count of 0.
3. Read in `work/m1-table-stores-hashing/progress.md`: the byte-form decision record with its measurements, and
   the hash test turning red on a one-byte change.
4. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
