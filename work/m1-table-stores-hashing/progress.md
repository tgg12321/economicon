# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the eight *Done when* items of goal.md as outcomes, and 9 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* step 1 and *Risks* ask for, as its own task: the package from
   tier L `Economicon.Sim`, reached by `econ` through a first `hash-load`, so the NativeAOT job and the three
   OS jobs judge it on day one (item 8's NativeAOT clause); and the byte-form decision record, measured on
   `hash-load`'s shape, before any public surface is built on it (item 2's record). The record also settles
   the column type list, the seed and how a store's own write calls mark it written (items 1 and 3).
2. **T2** builds the store interface and the table store (item 1). **T3** adds the byte form and the hash to
   the interface with the fixed-input constants, so CI compares the three machines from the first hash on
   (item 2).
3. **T4** holds items 3 and 4 together: the hash count and the skip are a few lines whose proof at size is
   `hash-load`'s unwritten store, so the scenario's final shape, its budget and its first baseline land with
   them.
4. **T5 to T9** need `m1-world-schedule` on `main` and are planned last, in goal.md's order. They start out
   blocked with "waits on `m1-world-schedule` reaching main" (it is not on `main` today; questions.md, A4).
   **T5** registers stores and **T6** adds declared reads and writes, the access check, written marks and
   the guard against a write outside a system's run (item 5). **T7** builds the trail and **T8** the final
   state hash, the `econ bench --json` fields and the `schedule-load` check (item 6). **T9** is the mod
   (item 7) and carries the sibling-repo gate and the gate times (item 8).

**Why 9 tasks and not 8.** Items 5 and 6 are each too large for one session of five criteria: item 5 is
registration plus a mechanism choice with three parts (declaring, switching the check, writes outside a
run), and item 6 is the trail with six test groups plus the report fields and a budget check. Each is split
in two. Items 3 and 4 share a task to pay for it.

**Item 8 has no task of its own** (plan-goal: no task that only re-runs gates). Its parts: the NativeAOT
proof is T1's; CI on the three machines is T1's and T3's and is confirmed once more by `finish-goal`, as is
`check.ps1 -Full` here; the `../tradegame-game` gate, the gate times and the `m1-determinism-analyzers`
clause are T9's. Whichever session's merge of `origin/main` first brings `m1-determinism-analyzers` in fixes
what its rules find (goal.md, *Waiting on other lanes*).

**Settings and declared files the tasks change, each with a reason in its own entry:**
`quality/Packages.props` (the granted package, T1), `src/Economicon.Sim/Economicon.Sim.csproj` and
`src/Economicon.Cli/Economicon.Cli.csproj` (references, T1), `src/Economicon.Sim/PublicAPI.Unshipped.txt`
(T2 to T8), and whatever public API, JSON context or golden file the new report fields touch (T4, T8).
No task needs a process file.

Lanes at planning time: `origin/main` has the empty `Economicon.Sim` (d06abd0), so T1 can start.
`origin/goal/m1-world-schedule` holds only its goal.md so far.

## T1: the hashing spike and the byte form (2026-12-09)

**What changed.** `origin/main` was already merged (the empty `Economicon.Sim` is there, d06abd0).
`System.IO.Hashing` 10.0.15 is in `quality/Packages.props` and referenced by `Economicon.Sim` alone.
`Economicon.Sim` has its first public type, `StateHash.Of(ReadOnlySpan<byte>)`: xxHash3, 64 bits, seed 0.
`econ` references `Economicon.Sim`, and `EngineSuite` has a first `engine:hash-load` (`HashLoad`): every tick
it writes every cell of 1,000,000 rows × 4 columns × 8 bytes (one 32 MB block for now) and hashes them
through `StateHash.Of`. Its `Produced` text is the last tick's hash as `0x` and 16 hex digits. No baseline
is recorded for this first version (questions.md, A2); T4 gives the scenario its final shape, budget and
baseline.

**Evidence.**
- Fast check: `GREEN in 16.4s`.
- Tests, each seen red first against a stub (`Expected: 3244421341483603138 But was: 0` for the empty
  input; `Expected: 4802910498390149376 But was: 1` for the load's first tick; `Expected: String containing
  "produced 0x7C00E362237A29D5"` for the report):
  - `StateHashTests.Of_APublishedInput_IsXxHash3In64BitsWithSeedZero`: four of xxHash3's published seed-0
    values (the empty input, `Z`, `fCiJ`, `uOnyD2tQQ7v`), read in this session from the package's own test
    table (dotnet/runtime, `XxHash3Tests.cs`).
  - `StateHashTests.Of_AnInputPastTheShortPaths_IsTheSameNumberOnEveryMachine`, `Of_OneByteChanged_IsAnotherHash`,
    `Of_AfterWarmUp_AllocatesNothing` (exactly 0 bytes over 100 calls on 4,096 bytes).
  - `HashLoadTests`: the hash after ticks 0 and 1 at 1,000 rows and at the scenario's million (slow), the
    constructor's refusal of no rows, and `RunTick_AfterWarmUp_AllocatesNothing` (exactly 0 bytes).
  - `EngineSuiteTests`: the scenario list with `engine:hash-load` sixth,
    `Scenarios_TheEnginesSuite_HoldHashLoadAtAMillionRowsOfFourColumnsAndTheFramesBudget`,
    `Scenarios_HashLoadBeforeAPass_ProducesTheLastHashAsSixteenHexDigits`, and (slow)
    `Bench_TheEnginesSuite_RunsEveryTickOfHashLoad_AndReportsItWithNoByteAllocated`: 106 ticks, 0 bytes, the
    last tick's hash `0x7C00E362237A29D5`.
  - The hash constants of the load were computed outside the loop under test: a scratch program
    (git-ignored `tmp/t1/ByteForms`) lays each cell out as eight little-endian bytes with
    `BinaryPrimitives` and hands them to the package.
- Looked at it: `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json` (Release, the
  owner's PC, Ryzen 9 9950X3D, agent cores 16-31, other lanes running). `engine:hash-load`: median
  1,630,200 ns, 99th percentile 1,929,000 ns, maximum 1,957,800 ns, 0 hitches, `allocatedBytes` 0,
  `produced` `0x7C00E362237A29D5` (the reference's number), against the provisional 6.9 ms median. The
  verb exits 1 for it for one reason only, as planned (A2): "the baseline for this machine is missing". The
  five scenarios with baselines pass.
- CI on the pushed commit 8e46e47, green on all four jobs (Windows x64, Linux x64, macOS ARM64 and
  NativeAOT): https://github.com/tgg12321/economicon/actions/runs/48255600534. The three OS jobs ran the
  full check, so the fixed hash constants above (xxHash3's published values, the 4,096-byte input, the
  load's ticks at 1,000 and 1,000,000 rows and the pass's last hash) are the same on the three machines.
  The NativeAOT job publishes `econ` with trim and AOT warnings as errors, and that publish reaches the
  hashing code only through `engine:hash-load`: `EngineSuite` → `HashLoad.RunTick` → `StateHash.Of` →
  `XxHash3.HashToUInt64`. The trimmer keeps code something reaches, so the job passing is the proof that
  `System.IO.Hashing` passes the build games ship as (item 8).

**Settings and declared files changed, with reasons** (the gate's "Notes for review"):
- `quality/Packages.props`: adds `System.IO.Hashing` 10.0.15, the package the owner granted for xxHash3
  (goal.md, *Decisions already made*). 10.0.15 is the runtime the pinned SDK brings on this PC
  (`dotnet --list-runtimes`: Microsoft.NETCore.App 10.0.15) and the logging package's version.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `StateHash` and `StateHash.Of`, the task's new
  public API. Neither line names a `System.IO.Hashing` type.
- `src/Economicon.Sim/Economicon.Sim.csproj`: the package reference. `src/Economicon.Cli/Economicon.Cli.csproj`:
  the reference to `Economicon.Sim`, so the NativeAOT publish of `econ` holds the hashing code.
- `tests/Economicon.Sim.Tests/Economicon.Sim.Tests.csproj`: references `Economicon.Testing` and switches
  background collection off, as every project with an allocation test does.
- `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget` expects the new scenario
  name in the list, and the whole-suite slow test gives it a baseline in its own temporary file: the task
  adds a scenario.
- `econ info --json` is unchanged. Its assembly list is two anchors in `EngineDescription`
  (`Economicon.Core` and `econ`); referencing `Economicon.Sim` does not add to it, so the NativeAOT job's
  byte-for-byte comparison is untouched.

### Decision: the byte form of a table store, and how it is hashed (T1, 2026-12-09)

**The question.** Which bytes does a table store write, so that the same values give the same bytes on
every machine, the hash of a million-row store fits the tick, and M2's snapshots can reuse the bytes as
they are?

**Options, each measured** on `hash-load`'s shape (1,000,000 rows × 4 `long` columns, every row written
and the form hashed each tick; 5 warm-up and 101 measured ticks; Release, TieredCompilation off, server GC,
as `econ` runs; the owner's PC, Ryzen 9 9950X3D, agent cores, other lanes running; three passes, lowest to
highest median). Budget: median ≤ 6.9 ms.

| Option | Median (ms) | 99th pct (ms) | Max (ms) | Bytes/tick |
|--------|-------------|---------------|----------|------------|
| Write only, no hash (the floor) | 0.917 - 1.256 | 0.951 - 1.683 | 1.005 - 1.762 | 0 |
| **A. Design §6: a small header, then each column's block as it is in memory, fed to the hash in place (no copy)** | **1.559 - 1.740** | 1.660 - 2.374 | 1.804 - 2.736 | 0 |
| A1. The same bytes, copied into one 32 MB buffer first, hashed in one call | 3.911 - 4.394 | 5.023 - 6.070 | 5.414 - 12.055 | 0 |
| B. Every value encoded little-endian one by one into a buffer, column by column, hashed in one call | 5.128 - 6.084 | 6.905 - 8.414 | 7.463 - 8.900 | 0 |
| C. Every value encoded little-endian, row by row (row 0's four values, row 1's, ...) | 6.539 - 7.569 | 8.146 - 13.508 | 8.439 - 19.496 | 0 |
| D. Every value as a zigzag varint (the compact form protobuf-style formats use), column by column | 7.350 - 7.777 | 8.547 - 10.544 | 8.873 - 11.594 | 0 |
| Hash only, 32 MB in one call | 0.536 - 0.554 | | | 0 |
| Hash only, 32 MB as four blocks fed in turn | 0.627 - 0.839 | | | 0 |

What the numbers say:
- A, A1 and B gave the **same hash** (`0x4DC91BFBD74DCEED`) in every pass. So on a little-endian machine
  the in-memory blocks are exactly the bytes an explicit little-endian encoder writes, and feeding the hash
  the header and the four blocks in turn gives exactly the hash of the concatenated bytes. C and D are
  other bytes and other hashes.
- Only A leaves the tick room: about 0.6 ms of hashing on top of 0.9 to 1.3 ms of writing. A copy (A1)
  costs more than the hash itself and needs a second 32 MB. B is within 15 % of the budget on a busy PC
  with nothing else in the tick, and C and D are over it.
- Every option allocates 0 bytes per tick; the difference is time and the scratch buffer (32 MB for A1, B
  and C, up to 40 MB for D, none for A).

**Sources** (all opened in this session):
- xxHash3 in the package: https://learn.microsoft.com/en-us/dotnet/api/system.io.hashing.xxhash3?view=net-10.0-pp
  ("an implementation of the XXH3 hash algorithm for generating a 64-bit hash"; `XxHash3()`,
  `XxHash3(Int64)`, `Append(ReadOnlySpan<Byte>)`, `GetCurrentHashAsUInt64()`, `Reset()`, static
  `HashToUInt64(ReadOnlySpan<Byte>, Int64)`).
- The package: https://www.nuget.org/packages/System.IO.Hashing (MIT; net10.0, "No dependencies"; 10.0.x
  up to 10.0.16). `dotnet package search` listed 10.0.0 to 10.0.16.
- Its source: https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.IO.Hashing/src/System/IO/Hashing/XxHash3.cs
  and .../XxHashShared.cs. Input words are read little-endian whatever the host
  (`BitConverter.IsLittleEndian ? Unsafe.ReadUnaligned<ulong>(data) : BinaryPrimitives.ReverseEndianness(...)`);
  `Append` copies a short tail into a 256-byte buffer inside the hasher's own state and consumes whole
  stripes straight from the caller's span, with no heap allocation; the loop is `Vector256`, then
  `Vector128`, then scalar; a seed other than 0 derives a custom secret on every one-shot call.
- The algorithm: https://raw.githubusercontent.com/Cyan4973/xxHash/dev/doc/xxhash_spec.md ("it reads it
  using little-endian convention"; "a given variant shall produce exactly the same output, irrespective of
  the cpu / os used"; "The default seed is 0") and https://raw.githubusercontent.com/Cyan4973/xxHash/dev/README.md
  ("produces identical hashes on all platforms, including little- and big-endian systems"; XXH3 59.4 GB/s
  with AVX2 against XXH64's 19.4 GB/s on an i7-9700K, the same order as the 32 MB in 0.55 ms measured here).
- Published values used as test constants: https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.IO.Hashing/tests/XxHash3Tests.cs
  (seed 0: `""` → `0x2d06800538d394c2`, `"Z"` → `0x2753d05a8f320003`, `"fCiJ"` → `0x4d5538d13e22c840`,
  `"uOnyD2tQQ7v"` → `0xaf35b06df6c0deb4`).
- Raw bytes of a span: https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.memorymarshal.asbytes
  ("`T` cannot contain managed object references"; "a raw binary projection over the original span,
  including over any private instance fields").
- Struct layout and blittable types: https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.structlayoutattribute
  ("compilers apply the Sequential layout value to structures by default") and
  https://learn.microsoft.com/en-us/dotnet/standard/native-interop/best-practices (blittable: "byte, sbyte,
  short, ushort, int, uint, long, ulong, single, double, nint, nuint"; "NOT blittable: bool"; "SOMETIMES
  blittable: char").
- Byte order of the host: https://learn.microsoft.com/en-us/dotnet/api/system.bitconverter.islittleendian.
- Prior art for "little-endian, fixed width, aligned, readable in place": https://capnproto.org/encoding.html
  ("Integers: Encoded in little-endian format"; "Primitive types must always be aligned to a multiple of
  their size") and https://flatbuffers.dev/internals/ ("Each scalar is also always represented in
  little-endian format, as this corresponds to all commonly used CPUs today"; big-endian machines work "but
  will be slightly slower because of additional byte-swap intrinsics").
- Hashing state to compare machines: https://gafferongames.com/post/deterministic_lockstep/ ("you could
  take a checksum of your entire physics state at the end of each frame and it would be identical").

**Chosen: A, design §6's form.** The evidence points at the design's own form, so nothing is parked. It is
the only option that leaves the tick room, it needs no scratch memory, and on every supported machine its
bytes are exactly what the portable encoder (B) writes.

**The form, version 1** (frozen by T3's fixed-input tests; all integers little-endian):

| Offset | Size | Field |
|--------|------|-------|
| 0 | 4 | Form version, unsigned, `1` |
| 4 | 4 | Column count `C`, unsigned |
| 8 | 8 | Row count `R`, unsigned |
| 16 | `C` | One element type code per column, in column order: `1` = `long`, `2` = `Fixed64` |
| 16 + `C` | 0 to 7 | Zero bytes, up to the next multiple of 8 |
| then | `R` × 8 each | Column 0's values in row order, then column 1's, and so on: each value's 8 bytes as they are in memory |

- **Row count and column layout are part of it** (the count, and each column's type in order), so a table
  with another row count, another number of columns, or a `long` column where a `Fixed64` was, writes other
  bytes and gets another hash even when the values agree.
- **A version is in it.** The form outlives this goal (saves, replays), and a version is what lets a later
  form (column names, a new store kind) be told apart from this one instead of misread.
- **Alignment.** The header is padded to a multiple of 8, so every column block starts at an offset that is
  a multiple of 8 and a reader can copy or map a block straight into an array. Both listed types are 8
  bytes, so no block needs padding of its own. A later, smaller type would pad its block to a multiple of 8
  with zero bytes; that is a rule for whoever adds one, and changes no table that exists.
- **Nothing else is in it**: not the store's ID (the trail and a snapshot key the bytes by ID), no spare
  capacity (a table's arrays are exactly `R` long), no written mark, no hash count. Two tables that reach
  the same values by different write histories write the same bytes.
- **Byte order: little-endian, with a loud failure elsewhere.** Every supported target (x64, ARM64) is
  little-endian, so the blocks are copied as they are. On a big-endian host (`BitConverter.IsLittleEndian`
  false) writing the form throws, naming the reason, instead of writing other bytes; the check is a JIT
  constant and costs nothing. T3 places it and says where.
- **The hash** is xxHash3, 64 bits, **seed 0**, over exactly these bytes, fed in pieces (the header, then
  each column block in place), which the measurements show equals the one-call hash of the concatenated
  bytes. Seed 0 is the algorithm's default: any xxHash3 tool reproduces a store's hash from its bytes with
  no parameter to pass, and the one-call path does not derive a secret per call. Finding a desync is not a
  security job, so a secret seed buys nothing. The hasher that takes pieces is one object made at setup
  (per store or per world, T3's choice), never a static: the world owns its state.
- **Column element types: `long` and `Fixed64`.** Why each one's bytes are the same on every machine:
  - `long` is a 64-bit two's-complement integer on every .NET target, 8 bytes with no padding; only the
    byte order could differ, and that is the big-endian failure above.
  - `Fixed64` is a struct with exactly one instance field, the `long` behind `Raw`
    (`src/Economicon.Core/Fixed64.cs:18`; the other five files of the partial type add none), so it is that
    `long`'s 8 bytes and nothing else, and holds no reference.
  - Left out on purpose: `float` and `double` (tier L), `bool` and `char` (not always blittable, and a
    `bool` byte has more than one "true"), `nint` (its size varies), and any struct with more than one
    field (padding). `int`, `EntityId` and other IDs are follow-ups for the goal that first needs them;
    adding a type adds a code and changes no existing table's bytes or hash.
  - The three-OS fixed-input tests of T3 are the check on all of this.
- **How M2's snapshots reuse it.** A snapshot writes, for each store, the store's ID and then exactly the
  bytes the store writes through the store interface, so the hash in the trail is the hash of that block
  of the snapshot and a snapshot can be checked against a trail by hashing its blocks. Loading reads the
  header, refuses a version, column count, type code or row count that does not match the table the
  modules registered, and copies each block back into its column array. Compression and chunking sit
  outside, over these bytes. Nothing in the form is a pointer, a capacity or a machine-sized number.

**How a store knows it was written** (for T2 and T4; item 3):
- Options: (a) each call that hands out write access to a column sets a written mark on the store, and
  read calls hand out read-only spans and set nothing; (b) a set call per value that marks each time: a
  check per element in the hot loop, and no column handed out as a span (item 1); (c) no mark in the store,
  only the world's declared writes: item 3 asks for the store's own write calls to do it, and a store used
  outside a world would never be hashed again; (d) always hash and compare: that is the cost the skip
  exists to avoid (0.55 ms per 32 MB, measured above).
- Chosen: (a). Every one of a store's own write calls sets the mark before it returns; asking for the hash
  hashes only when the mark is set or the store was never hashed, counts that hash, and clears the mark.
  The cost is one flag set per column handed out, never per value. Inside a world T6 adds the marks from
  declared writes (design §6).
- **The rule for a caller outside a world.** A write span is good until the next request for the store's
  hash. A caller that wants to write after asking for the hash takes the span again from the write call; a
  write through a span taken before the hash is not seen, and the store returns its old hash. A span
  cannot be kept in a field or on the heap (the compiler refuses), so this can only happen within one
  method that holds a span across a hash request. How such a write is prevented or caught inside a world
  is T6's.

**What T2 and T3 take from this.** T2: the type list and codes, exact-length arrays, write calls that mark
and read calls that do not. T3: the form above byte for byte, the piecewise hash with seed 0, and where the
big-endian check sits. `StateHash.Of` is the one-call hash this task needed; T3 either grows `StateHash`
the piecewise path or removes `Of` once nothing calls it (it is unshipped API).

**Follow-ups noticed.**
- `econ info --json` does not list `Economicon.Sim`; adding an anchor changes the bytes the NativeAOT job
  compares and two tests, and `m1-world-schedule` may add it too.
- `SimAssemblyStampTests` still loads the assembly by name because "the project defines no type yet"; it
  could reach it through `StateHash` now.
- Column types beyond `long` and `Fixed64` (`int`, `EntityId`), each with its own code.

## T2: the store interface and the table store (2026-12-09)

**What changed.** `origin/main` merged at orientation (docs only; `m1-world-schedule` is not on it, so T5
to T9 still wait). `Economicon.Sim` has `IStateStore` (design §4.3's name) with one member so far, `Id`;
the byte form and the hash join it in T3. `TableStore` is a public sealed class that implements it:

```csharp
new TableStore(NamespacedId id, int rowCount, params ReadOnlySpan<Type> columnTypes)
NamespacedId Id { get; }
int RowCount { get; }
ReadOnlySpan<T> Read<T>(int column) where T : unmanaged
Span<T> Write<T>(int column) where T : unmanaged
```

One plain array per column (`long[]` or `Fixed64[]`), each exactly `rowCount` long, made in the
constructor and never replaced, so the row count cannot change. Columns are numbered from 0 in the order
their types were given. `Read` and `Write` hand out a span over the column's own array.

**Evidence.**
- Fast check: `GREEN in 26.1s` (the PC was busy; build 15.0 s, fast tests 9.8 s).
- `TableStoreTests`, 20 cases, all seen red first against a stub that compiled but kept nothing
  (`Failed: 20, Passed: 0`; e.g. `Expected: test:prices But was:` (empty) for the ID, `Expected: True But
  was: False` for the same-memory test, `Expected: 0 But was: 62400` for the allocation test, `But was: no
  exception thrown` for each refusal), then `Passed: 20`:
  - `Id_OfATableReadAsAnyStore_IsTheIdItWasMadeWith` (through a helper that knows only `IStateStore`).
  - `RowCount_OfATable_IsTheCountItWasMadeWith_AndTheLengthOfEveryColumn` (0 and 8 rows).
  - A test per listed type: `Write_AValueInALongColumn_IsReadBackFromThatColumn`,
    `Write_AValueInAFixed64Column_IsReadBackFromThatColumn`.
  - No copy: `ReadAndWrite_OfOneColumn_AreTheSameMemoryEveryTime` (span equality is same address and
    length). No overlap: `Write_ToOneColumn_LeavesTheTablesOtherColumnsAlone` (`Overlaps` is false and
    each column keeps its own values).
  - `Constructor_AColumnOfATypeOffTheList_ThrowsNamingTheTypeAndTheStore` (`int`, `ulong`, `double`,
    `string`), `Constructor_ANegativeRowCount_ThrowsNamingTheStore`.
  - `Read_`/`Write_AColumnTheTableDoesNotHave_ThrowsNamingTheColumnAndTheStore` (-1 and past the end),
    `Read_AFixed64ColumnAsLongs_...`, `Write_ALongColumnAsFixed64_...`, `Read_ALongColumnAsUnsignedLongs_Throws`.
  - `ReadAndWrite_AfterWarmUp_AllocateNothing`: exactly 0 bytes over 100 runs that write and read every row
    of both columns, with the summed values checked so the calls cannot have been elided.
- Looked at it: nothing in `econ` reaches a table yet (`hash-load` moves onto one in T4), so a scratch
  program outside the engine (git-ignored `tmp/t2/Look`, referencing `Economicon.Sim` as a mod would) built
  a `look:market` table, wrote and read a `long` and a `Fixed64` column (`stock: 100, 200, 300, 400`,
  `price: 0.5000000000, 1.0000000000, ...`), and printed each refusal:
  `Table store 'look:market' cannot have a column of System.Int32 (column 1): a column holds System.Int64
  or Economicon.Core.Fixed64.`; `... cannot have -1 rows.`; `... has no column 2: it has 2.`;
  `... holds Economicon.Core.Fixed64 in column 1, not System.Int64.`;
  `... holds System.Int64 in column 0, not System.UInt64.`

**Settings and declared files changed, with reasons.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `IStateStore`, `IStateStore.Id` and
  `TableStore`'s constructor, `Id`, `RowCount`, `Read<T>` and `Write<T>`: the task's new public API.

### Decision: how a table's columns are declared, read and written (T2, 2026-12-09)

**The question.** T1 fixed what a table holds (columns of `long` or `Fixed64`, write calls that mark, read
calls that do not). What does the caller write to declare a column and to get at it?

**Options, each measured** (scratch program, git-ignored `tmp/t2/ColumnAccess`; Release, the settings
`econ` runs with; the owner's PC, Ryzen 9 9950X3D, other lanes running; 100,000,000 columns handed out,
then `hash-load`'s shape, every row of 1,000,000 rows × 4 columns written, 101 ticks after 5):

| Option | Per column handed out | One tick (median / max) | Bytes |
|--------|-----------------------|-------------------------|-------|
| **A. Columns declared as a list of types and reached by number: `Read<T>(column)`, `Write<T>(column)`, with the column's type compared with `T` exactly** | 0.50 ns | 1.022 / 1.103 ms | 0 |
| B. A typed handle per column (`Column<T>`), passed to `Read(handle)`, `Write(handle)` | 0.49 ns | 1.037 / 1.221 ms | 0 |
| C. One pair of calls per element type (`ReadLongs`, `WriteLongs`, `ReadFixed64s`, ...) | 0.26 ns | 1.030 / 1.137 ms | 0 |

What the numbers and the sources say:
- The cost of handing out a column is under a nanosecond in every shape and is paid per column, never per
  value; over a tick the three are the same within noise. Speed does not choose between them.
- B is how Unity's Entities does it (`GetNativeArray<T>(ref ComponentTypeHandle<T>)`, with read-only
  chosen when the handle is made). It buys a compile-time element type, but a handle is only a number with
  a type on it: one made for another table still has to be checked at run time, so the check stays and a
  second public type, and a way to hand handles from registration to a system, are added. Nothing in this
  goal needs that yet; it can be layered over A later without changing a byte.
- C keeps the list closed in the signatures, but every element type added later adds two public members,
  and the constructor still needs a way to be told a type so it can refuse one.
- A is Bevy's and Arrow's shape made safe: Bevy's table keeps type-erased columns and hands out a typed
  slice with the caller naming `T` (unsafe there: "`T` must match the type of data that's stored in this
  Column"); Arrow's record batch is "an ordered collection of arrays ... each having the same length as one
  another but potentially different data types". Here the match is checked instead of trusted.
- The check is a comparison of types, not a cast. The scratch program printed `a long[] 'is ulong[]':
  True`: the runtime lets a `long[]` pass a cast to `ulong[]`, and `Span<T>(T[])` only refuses a wrong
  array when "`T` is a reference type", so a cast alone would hand a `long` column out as a type that is
  not on the list. `Read_ALongColumnAsUnsignedLongs_Throws` holds this.

**Sources** (opened in this session):
- https://docs.unity3d.com/Packages/com.unity.entities@1.3/api/Unity.Entities.ArchetypeChunk.html
  ("GetNativeArray<T>(ref ComponentTypeHandle<T>)": "Provides a native array interface to components stored
  in this chunk") and https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/iterating-data-ijobchunk-implement.html
  ("Always set the `isReadOnly` argument of the GetComponentTypeHandle method").
- https://docs.rs/bevy_ecs/latest/bevy_ecs/storage/struct.Table.html ("Conceptually, a `Table` can be
  thought of as a `HashMap<ComponentId, Column>`") and https://docs.rs/bevy_ecs/latest/bevy_ecs/storage/struct.Column.html
  ("A type-erased contiguous container for data of a homogeneous type"; `unsafe fn get_data_slice<T>`).
- https://arrow.apache.org/docs/format/Columnar.html (the record batch quote above; "A schema consists of
  an ordered sequence of fields, each having a name and type"; fixed-width arrays hold "a contiguous memory
  buffer").
- https://learn.microsoft.com/en-us/dotnet/api/system.span-1.-ctor?view=net-10.0 ("Creates a new Span<T>
  object over the entirety of a specified array"; `ArrayTypeMismatchException`: "`T` is a reference type,
  and `array` is not an array of type `T`").
- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/unmanaged-types ("Any
  user-defined struct type that contains fields of unmanaged types only", which is why `Fixed64` meets the
  `unmanaged` constraint on `Read<T>` and `Write<T>`).
- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/method-parameters (`params`
  on `ReadOnlySpan<T>` from C# 13).
- https://learn.microsoft.com/en-us/dotnet/api/system.memoryextensions.overlaps?view=net-10.0 ("Determines
  whether two read-only sequences overlap in memory", used by the no-overlap test).

**Chosen: A.** The smallest surface that does the job: one read call and one write call whatever the
element type, so T4 marks a store written in one place and T6's access check sits in two calls; a mod
declares a table in one line with no new type to learn; and adding an element type later adds no public
member. Details:
- **Declared** by position: `new TableStore(id, rowCount, typeof(long), typeof(Fixed64))`. A type off the
  list throws `ArgumentException` naming the type, the column and the store. Columns have no names, as the
  byte form has none (T1); a caller names its column numbers with constants.
- **Read and written** through `Read<T>(column)` (a `ReadOnlySpan<T>`) and `Write<T>(column)` (a
  `Span<T>`). A column number the table does not have throws `ArgumentOutOfRangeException`; a `T` other
  than the column's type throws `ArgumentException`; both name the store. A `Fixed64` column is not handed
  out as `long`: a caller that wants the raw count reads `Fixed64.Raw`.
- **Zero rows and zero columns are allowed** (the byte form writes both); a negative row count throws.
- **The written mark is not in this task.** T1's record gives it to the write call, but nothing can observe
  it until a store has a hash and a hash count, so it lands with its tests in T4 (T3 if the hash needs it).
- **`typeof` is not reflection** in the sense of principle 8: the types are compared by identity and named
  in messages; no member is looked up.

**Follow-ups noticed.**
- A store made with the default `NamespacedId` (no text) is not refused here; T5's registration is where a
  store's ID first matters and can refuse it.
- Typed column handles (option B) over this API, if game code later wants the element type checked at
  compile time.
- `TableStore` has no public column count yet; T3's byte form or M2's `inspect` is the first thing that
  would need one.

## T3: the fixed byte form and the hash (2026-12-09)

**What changed.** `origin/main` fetched at orientation: nothing new, `m1-world-schedule` is not on it, so
T5 to T9 still wait. `IStateStore` gains two members and `TableStore` implements them:

```csharp
void WriteBytes(IBufferWriter<byte> writer)   // the fixed byte form, version 1, exactly as T1's record defines it
ulong Hash()                                  // xxHash3, 64 bits, seed 0, over exactly those bytes
```

- The header (version, column count, row count, one type code per column, zero bytes up to a multiple of
  8) is built once in the constructor: the row count and the columns never change, so neither does it.
- `WriteBytes` writes the header, then each column's block as it is in memory (`MemoryMarshal.AsBytes` over
  the column's own array). `Hash` feeds the same header and the same blocks, in the same order, to one
  `XxHash3` the table made at creation (one per store, never static or shared), so nothing is copied.
- **Where the big-endian check sits:** in `TableStore`'s constructor, before anything else. On a
  big-endian host (`BitConverter.IsLittleEndian` false) no table can be made, and the constructor throws
  `PlatformNotSupportedException`: "Table store '<id>' cannot be made on a big-endian machine: a table's
  byte form is its columns as they are in memory, and that form is little-endian." So no table exists that
  could write other bytes, and the tick pays nothing for the check. It has no test: no machine the tests
  run on is big-endian, and the repo gives tests no way into internals (no `InternalsVisibleTo`), which a
  seam for it would need. The header's own numbers are written with `BinaryPrimitives...LittleEndian`.
- The written mark, the hash count and the skip are T4's: here `Hash` hashes every time it is asked.
- `StateHash.Of` stays: `engine:hash-load` still calls it until T4 moves the scenario onto a table.

**Evidence.**
- Fast check: `GREEN in 11.3s`.
- `TableStoreByteFormTests`, 20 cases, all seen red first against a stub that compiled but wrote nothing
  and returned the column count (`Failed: 20`; e.g. `Expected string length 144 but was 0` for the small
  table's bytes, `Expected: 11194818074237456009 But was: 2` for its hash, `Expected: not equal to 3 But
  was: 3` for a changed value), then `Passed: 20` (48 in the project):
  - Fixed input, constants in the test: `WriteBytes_OfASmallTable_AreTheFormsBytesOnEveryMachine` (3 rows,
    a `long` and a `Fixed64` column: 72 bytes written out by hand from the form's table) and
    `Hash_OfASmallTable_IsTheSameNumberOnEveryMachine` (`0x9B5BFBB9D00BCE89`), both through a helper that
    knows only `IStateStore`. The hash constant was computed outside the code under test: a scratch program
    (git-ignored `tmp/t3/WriteForms`) laid the same values out with `BinaryPrimitives` and handed the bytes
    to the package; its bytes printed equal to the hand-written constant.
  - The header: `WriteBytes_OfATableWithNoRows_IsTheHeaderPaddedWithZerosToAMultipleOfEight` (0, 1, 8 and 9
    columns: 16, 24, 24 and 32 bytes).
  - Write history is not in it: `WriteBytes_OfATableThatReachedTheSameValuesByOtherWrites_AreTheSameBytes`
    (filled with other values, written out and hashed, then given the small table's values).
    `WriteBytes_ToAWriterThatHoldsBytesAlready_AddsTheFormAfterThem` (a snapshot writes the ID first).
  - The hash is the package's over the written bytes: `Hash_OfATable_IsXxHash3OfExactlyTheBytesItWrites`
    (0, 3 and 1,000 rows of three columns, hashed with `XxHash3.HashToUInt64` directly);
    `Hash_AskedForAgain_IsTheSameNumber`; `Hash_OfTheSameTableUnderAnotherId_IsTheSameNumber`.
  - It changes with a value, the row count and the layout: `Hash_OneValueChangedInALongColumn_IsAnotherHash`
    (each `long` column), `Hash_OneValueChangedInAFixed64Column_IsAnotherHash`,
    `Hash_OfTheSameValuesInMoreRows_IsAnotherHash`, `Hash_OfTheSameCellsInMoreColumnsOfFewerRows_IsAnotherHash`
    (six zero cells either way, only the header's counts differ),
    `Hash_OfAFixed64ColumnWhereALongColumnWas_IsAnotherHash` (only the type codes differ).
  - `Hash_AfterWarmUp_AllocatesNothing`: exactly 0 bytes over 100 runs that write a value and hash 1,000
    rows × 3 columns, with the last hash checked against the package's hash of the written bytes.
- **The hash test turning red on one byte of one column.** The change: in the test's small table, row 0
  of the `long` column `1` → `2` (one byte, offset 24 of the form: `01` → `02`). What the tests printed:
  `Hash_OfASmallTable_IsTheSameNumberOnEveryMachine`: `Expected: 11194818074237456009 But was:
  16338290357543126293`; `WriteBytes_OfASmallTable_AreTheFormsBytesOnEveryMachine`: `String lengths are
  both 144. Strings differ at index 49. Expected: "0100000002000000030000000000000001020000000000000100000000000..."
  But was: "0100000002000000030000000000000001020000000000000200000000000..."`. Six of the 20 cases went
  red (every one holding the small table's constants); the value was put back and all are green.
- `HashingPackageOutOfThePublicApiTests` (`Economicon.Quality.Tests`, fast):
  `DeclaredPublicApi_OfEveryEngineProject_NamesNoTypeOfTheHashingPackage` reads every
  `PublicAPI.*.txt` beside a project under `src/`. Seen red with a public `StateHash.Hasher()` returning
  `XxHash3` added and declared for the purpose: `Expected: <empty> But was: < "Economicon.Sim: static
  Economicon.Sim.StateHash.Hasher() -> System.IO.Hashing.XxHash3!" >`; the member was removed again.
  `DeclaredPublicApi_OfTheProjectThatHashes_IsAmongTheLinesSearched` keeps the first from passing on a
  search that finds no file.
- CI on the pushed commit 7a4041f, green on all four jobs with the same constants (Windows x64, Linux x64,
  macOS ARM64, NativeAOT): https://github.com/tgg12321/economicon/actions/runs/48260057802
- Looked at it: nothing in `econ` reaches a table until T4 moves `hash-load` onto one, so a scratch
  program outside the engine (git-ignored `tmp/t3/Look`, referencing `Economicon.Sim` as a mod would, the
  store seen through `IStateStore` only; Release, the settings `econ` runs with; the owner's PC, other
  lanes running):
  - `look:market` (3 rows; stock 100, 200, 300; price one, the smallest step, the lowest value): 72 bytes
    `0100000002000000` `0300000000000000` `0102000000000000` `6400000000000000` `C800000000000000`
    `2C01000000000000` `0000000001000000` `0100000000000000` `0000000000000080`, hash `0xEDF95C6540E68BBF`.
    After `stock[2] = 301`: the one byte `2C` → `2D`, hash `0x80481717014BC218`.
  - `hash-load`'s shape, 1,000,000 rows × 4 `long` columns, `Hash()` alone over three passes: median 0.701
    to 0.826 ms, 99th percentile 0.780 to 1.430 ms, maximum 0.783 to 1.433 ms, 0 bytes, hash
    `0xA6BF7230617442BA`: the same number `tmp/t3/WriteForms` got for the same values from a header built
    with `BinaryPrimitives` and the blocks copied into a buffer and hashed in one call. T1 measured 0.63 to
    0.84 ms for 32 MB fed as four blocks.

**Settings and declared files changed, with reasons.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `IStateStore.WriteBytes`, `IStateStore.Hash`,
  `TableStore.WriteBytes` and `TableStore.Hash`: the task's new public API. `WriteBytes` names
  `System.Buffers.IBufferWriter<byte>`, part of .NET itself; no line names a `System.IO.Hashing` type.

### Decision: how a store hands over its byte form (T3, 2026-12-09)

**The question.** T1 fixed the bytes. Through which call does a store give them to a snapshot, a test or
a tool, so that M2 can reuse it as it is?

**Options, each measured** (scratch program, git-ignored `tmp/t3/WriteForms`; Release, the settings `econ`
runs with; the owner's PC, Ryzen 9 9950X3D, other lanes running; `hash-load`'s shape, 32,000,024 bytes
written per tick, 101 ticks after 5, three passes):

| Option | Median (ms) | Max (ms) | Bytes/tick |
|--------|-------------|----------|------------|
| **A. `WriteBytes(IBufferWriter<byte>)`, into one array-backed writer** | 1.338 - 1.367 | 1.607 - 1.681 | 0 |
| A'. The same call, into a writer that hands out 64 KB at a time (and hashes what it is given) | 1.282 - 1.311 | 1.562 - 1.840 | 0 |
| B. A byte count, then `WriteBytes(Span<byte> destination)` | 1.352 - 1.492 | 1.847 - 2.233 | 0 |
| C. `WriteBytes(Stream)`, into a `MemoryStream` | 1.339 - 1.402 | 1.643 - 2.391 | 0 |

All four wrote the same bytes (hash `0xA6BF7230617442BA`). What the numbers and the sources say:
- Speed and allocation do not choose: every shape is one copy of 32 MB, about 1.3 to 1.5 ms, at 0 bytes.
- A is .NET's "contract for synchronous buffered writing" and what its serializers write to:
  `Utf8JsonWriter` takes an `IBufferWriter<byte>` or a `Stream`, and MemoryPack says "For performance,
  the recommended API uses `BufferWriter`. This serializes directly into the buffer." The `Write`
  extension "does the work of calling GetSpan/Advance as appropriate"; its source copies in one go when
  the value fits the span it was given and otherwise loops, asking for a new span each time, so a writer
  that hands out little at a time (A') and a form larger than any one span both work.
- B needs a second member (the byte count), a caller that holds the whole form in one span (at most 2 GB)
  and gives no way to write to a file or a compressor without that buffer.
- C puts an I/O type on a tier L store's interface, with reading, seeking and async that a store never
  uses. A snapshot that wants a stream wraps it in a writer; a writer cannot be had from B.
- The hash does not go through `WriteBytes`: a writer is copied into, and the copy is what T1 measured as
  too slow (A1, 3.9 to 4.4 ms). `Hash` feeds the same pieces to the hasher in place, and
  `Hash_OfATable_IsXxHash3OfExactlyTheBytesItWrites` holds the two together.

**Sources** (opened in this session):
- https://learn.microsoft.com/en-us/dotnet/api/system.buffers.ibufferwriter-1?view=net-10.0 ("Represents
  an output sink into which `T` data can be written"; `GetSpan`: "Returns a Span<T> to write to that is at
  least the requested size").
- https://learn.microsoft.com/en-us/dotnet/standard/io/buffers ("a contract for synchronous buffered
  writing"; "Write does the work of calling GetSpan/Advance as appropriate"; "Don't assume exact buffer
  sizes").
- https://learn.microsoft.com/en-us/dotnet/api/system.buffers.buffersextensions.write?view=net-10.0 and
  its source, https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Memory/src/System/Buffers/BuffersExtensions.cs
  (the fast path `if (value.Length <= destination.Length)`, otherwise `WriteMultiSegment`, which throws
  only when the writer returns an empty span).
- https://learn.microsoft.com/en-us/dotnet/api/system.io.stream.write?view=net-10.0 (the span overload).
- https://learn.microsoft.com/en-us/dotnet/api/system.text.json.utf8jsonwriter.-ctor?view=net-10.0 (the
  two constructors: `IBufferWriter<byte>` and `Stream`).
- https://raw.githubusercontent.com/Cysharp/MemoryPack/main/README.md (the quote above; "`Serialize`
  method supports a return type of `byte[]` as well as it can serialize to `IBufferWriter<byte>` or
  `Stream`").
- https://learn.microsoft.com/en-us/dotnet/api/system.io.hashing.noncryptographichashalgorithm?view=net-10.0-pp
  (`Append`: "appends the contents of `source` to the data already processed for the current hash
  computation"; `Reset`: "resets the hash computation to the initial state"; `GetCurrentHash`: "without
  modifying accumulated state").
- https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraybufferwriter-1?view=net-10.0 (the
  writer the tests use: "a heap-based, array-backed output sink").

**Chosen: A**, `void WriteBytes(IBufferWriter<byte> writer)` and `ulong Hash()` on `IStateStore`. One
member each, nothing to size first, and M2's snapshot writes a store's ID and then calls `WriteBytes` on
whatever it is filling (a pooled buffer, a pipe to a file, a compressor). `Hash` is a method, not a
property: it does work, and from T4 it counts.

**Follow-ups noticed.**
- A column of more than 268,435,455 rows (2 GB of bytes) cannot be handed to the hash or a writer as one
  span: `Hash` and `WriteBytes` would throw `OverflowException`. Nothing in the repo reaches it (the load
  is 1,000,000 rows); a clear refusal when the table is made is the fix when something does.
- The big-endian refusal has no test (see above).
- `TableStore` and `StateHash` each name the package's `XxHash3`. When entity storage (`m1-entities`)
  hashes too, the hasher that takes pieces wants one home. T4 removes `StateHash.Of` or keeps it, once
  `hash-load` runs on a table.
- `WriteBytes` has no allocation test: nothing calls it per tick until M2's snapshots.

## T4: the skip for an unwritten store, and `hash-load` in its final shape (2026-12-09)

**What changed.** `origin/main` fetched at orientation: nothing new, `m1-world-schedule` is not on it, so
T5 to T9 still wait.

- **The hash count and the skip.** `IStateStore` gains `long HashCount { get; }`: how many times the store
  was really hashed. It is on the interface, not only on the table, because the skip is design §6's rule
  for every store and the trail (T7) holds stores through the interface. `TableStore.Write<T>` marks the
  table written before it returns the span (after the column and type checks, so a refused call marks
  nothing). `TableStore.Hash()` hashes only a marked table (a new table starts marked: it has no hash to
  give), counts that hash, clears the mark, and otherwise returns the hash it has. `Read<T>` and
  `WriteBytes` neither mark nor count. The cost is one flag per column handed out, as T1's record chose.
- **`engine:hash-load` in its final shape.** `HashLoad` now holds two table stores of 1,000,000 rows × 4
  `long` columns, `engine:hash-load-written` and `engine:hash-load-unwritten`, reached through
  `Economicon.Sim`'s public API alone. Every tick takes each column of the written store with `Write<long>`,
  writes every row (the tick number plus the cell's own number, so no two ticks and no two columns hash the
  same bytes) and hashes the store; then it asks the unwritten store for its hash. The unwritten store's
  one hash is taken in the constructor, which is setup, as a world takes every store's hash on its first
  hash tick; `UnwrittenStoreHashCount` is the count since then, so it is the hashes the ticks caused.
  `Produced` is still the last tick's hash of the written store as `0x` and 16 uppercase hex digits.
- **The report field.** `BenchmarkScenario` gains `Counts`, a `Func<IReadOnlyDictionary<string, long>>?`:
  whole numbers a pass left behind, each under the scenario's own name for it. `econ bench --json` carries
  them per scenario as `"counts": { "<name>": <number> }` (names in ordinal order; `null` for a scenario
  that counts nothing, as `produced` is), and the text report prints `counted <name> <number>` under the
  `produced` line. `hash-load` reports **`counts.unwrittenStoreHashCount`**, a JSON number, which is 0.
- **The budget**, from the measurements below: median 3.3 ms (from the provisional 6.9 ms), 99th percentile
  4.8 ms, slowest tick 6.9 ms.
- **The first baseline** for this PC is committed: one new line in `benchmarks/baselines.jsonl`.
- `StateHash.Of` stays (T3 left the choice here): nothing in `src/` calls it now, but removing it removes
  the four tests that hold the hash to xxHash3's published values, and entity storage (`m1-entities`) is
  the next thing that hashes and wants one home for it. A follow-up, below.

**Evidence.**
- Fast check: `GREEN in 11.5s`.
- `TableStoreHashSkipTests` (7 cases, `Economicon.Sim.Tests`, fast). Red three ways before green: against
  a count that never moved, 5 failed (`Expected: 2 But was: 0`, `Expected: 1 But was: 0`); counting every
  hash with no skip, `Hash_OfAStoreNotWrittenSinceItsLastHash_...`: `Expected: 1 But was: 101` and
  `Hash_AfterReadsAndAfterItsBytesWereWrittenOut_IsNotHashedAgain`: `Expected: 1 But was: 2`; the skip
  with no mark in `Write`, a stale hash in seven tests of the project (`Expected: 7312154508572302372 But
  was: 8715414019578335196`; T3's `Hash_OneValueChanged...` cases: `Expected: not equal to
  17867394111807680044 But was: 17867394111807680044`). Then `Passed: 55` in the project.
  - `HashCount_OfAStoreNobodyAskedForAHashOf_IsZero`, `HashCount_AfterOnlyItsBytesWereWrittenOut_IsStillZero`.
  - `Hash_OfAStoreNotWrittenSinceItsLastHash_IsThatHashAHundredTimesMore_AndItIsNotHashedAgain`: 100 more
    requests through `IStateStore`, all the first hash, the count still 1.
  - One case per write call (`Write<T>` is the table's one write call, with one case per element type):
    `Hash_AfterAWriteToALongColumn_IsHashedOnceMore_AndIsTheHashOfANewStoreOfTheSameValues` and
    `Hash_AfterAWriteToAFixed64Column_...`: the count goes from 1 to 2 and the hash equals that of a newly
    built table holding the same values.
  - `Hash_AfterAColumnWasHandedOutToWriteAndNoValueChanged_IsHashedOnceMore_AndIsTheSameHash` (the mark is
    the access handed out, not a comparison) and `Hash_AfterReadsAndAfterItsBytesWereWrittenOut_IsNotHashedAgain`.
- `HashLoadTests` (8 cases; one slow). The hash constants were computed outside the code under test: a
  scratch program (git-ignored `tmp/t4/Reference`) lays the table's byte form out itself (the header by
  hand, every value with `BinaryPrimitives`) and hands the bytes to the package. The loop reached all of
  them on its first run. Red for the count: before the unwritten store was hashed in setup,
  `RunTick_EveryTick_IsGivenTheHashOfTheStoreNoTickWrites_AndNeverHashesThatStore`: `Expected: 0 But was: 1`.
  - Ticks 0, 1 and 2 at 1,000 rows (`0x93B71E0D7957EA58`, `0xC6326EDBCEF26F15`, `0x7464B76375F3EBC7`), the
    unwritten store's hash (`0xC8CC42D234F4BAFB`) with a count of 0 after three ticks, and (slow) ticks 0
    and 1 at the scenario's million rows (`0xFCA69FA6E4A7B6D0`, `0x6D902E527911B67B`; unwritten
    `0xE5FA2825BD257B67`, count 0).
  - `RunTick_AfterWarmUp_AllocatesNothing`: exactly 0 bytes, fast, at 1,000 rows (the loop is the same at
    any size); the slow suite tests below hold 0 bytes at the million.
- `BenchJsonReportTests`: `BenchJson_AScenarioThatCountsWhatItsPassDid_CarriesEachCountInAFieldOfItsOwn_AndSoDoesTheTextReport`
  (two counts handed in against the order of their names, one `long.MaxValue`: numbers in the JSON, ordinal
  order, and the two `counted` lines) and `BenchJson_AScenarioThatCountsNothing_CarriesNoCounts`. Red first:
  `KeyNotFoundException` for `counts` in both.
- `EngineSuiteTests`: `Scenarios_HashLoadBeforeAPass_CountsNoHashOfTheStoreNoTickWrites` (red: `Expected:
  < ["unwrittenStoreHashCount", 0] > But was: null`), `Scenarios_TheOtherFive_CountNothing`,
  `Scenarios_TheEnginesSuite_HoldHashLoadAtAMillionRowsOfFourColumnsAndItsMeasuredBudget` (red: `Expected:
  TickBudget { Median = 00:00:00.0033000, ... } But was: TickBudget { Median = 00:00:00.0069000, ... }`),
  and slow: `Bench_TheEnginesSuite_RunsEveryTickOfHashLoad_AndReportsItWithNoByteAllocated` (106 ticks, 0
  bytes, `produced 0xDB34E59C3CEE6BE5`, `counted unwrittenStoreHashCount 0`; red: `Expected: String
  containing "counted unwrittenStoreHashCount 0"`) and
  `BenchJson_TheEnginesSuite_CarriesHashLoadsLastHash_AndTheUnwrittenStoresHashCountOfZero` (the same pass
  as JSON: `produced`, `counts.unwrittenStoreHashCount` 0, `allocatedBytes` 0). The slow tests of the three
  fixtures were run here: `Passed: 39`.

**The measurements** (Release, the owner's PC, Ryzen 9 9950X3D, this session confined to processors 16-31,
other lanes running; each run a new process; `engine:hash-load`, 5 warm-up and 101 measured ticks).

Five runs of `src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine`, before a budget or a baseline
was set (each failed only on "the baseline for this machine is missing"):

| Run | Median (ns) | 99th percentile (ns) | Maximum (ns) | Hitches | Bytes | Produced | Unwritten store hashed |
|-----|-------------|----------------------|--------------|---------|-------|----------|------------------------|
| 1 | 1,681,600 | 1,742,900 | 1,768,900 | 0 | 0 | `0xDB34E59C3CEE6BE5` | 0 |
| 2 | 1,582,800 | 1,836,600 | 1,925,700 | 0 | 0 | `0xDB34E59C3CEE6BE5` | 0 |
| 3 | 1,738,100 | 1,900,000 | 1,943,600 | 0 | 0 | `0xDB34E59C3CEE6BE5` | 0 |
| 4 | 1,695,800 | 1,836,100 | 1,968,200 | 0 | 0 | `0xDB34E59C3CEE6BE5` | 0 |
| 5 | 1,642,300 | 1,764,400 | 1,790,200 | 0 | 0 | `0xDB34E59C3CEE6BE5` | 0 |

**The budget, and why.** The same rule as `fixed-math` and `rng-draws`: the median at 1.9x the slowest
median measured (1.9 × 1.738 = 3.30 ms → **3.3 ms**), the 99th percentile at 2.5x the worst (2.5 × 1.900 =
4.75 ms → **4.8 ms**), and the slowest tick keeps the frame, **6.9 ms** (the worst tick measured in fifteen
runs was 2.562 ms). The median is tightened from the provisional 6.9 ms and nothing is loosened. 3.3 ms is
also under what the same bytes cost when they are copied before they are hashed (3.9 to 4.4 ms, T1's
option A1), so a copy that crept into the hash fails the budget instead of hiding in it. The scenario
moves 32 MB a tick and so shares memory bandwidth with whatever else runs; these runs were taken with
other lanes running, and the epic's rule (a miss under load is measured again on a quieter PC) covers the
rest.

**The baseline.** Five runs of `src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine --record --json`
(the five engine scenarios that already have a baseline were measured and left alone; a stored baseline is
never written over):

| Run | Median (ns) | 99th percentile (ns) | Maximum (ns) |
|-----|-------------|----------------------|--------------|
| 1 | 1,685,800 | 1,813,200 | 1,844,600 |
| 2 | 1,636,900 | 1,720,000 | 1,723,700 |
| 3 | 1,615,000 | 1,836,200 | 2,561,900 |
| 4 | 1,675,700 | 1,817,300 | 1,829,400 |
| 5 | 1,698,100 | 2,085,700 | 2,328,300 |

The fifth run wrote the median of each number: `{"scenario":"engine:hash-load","cpu":"AMD Ryzen 9 9950X3D
16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":1675700,
"percentile99Nanoseconds":1817300,"maximumNanoseconds":1844600}`. `git diff` of `benchmarks/baselines.jsonl`
is that one added line; no existing entry changed and no recording file is left. It was recorded on a busy
PC, which the epic's amendment allows for a first baseline; re-recording it in a quiet window is the
owner's.

**Looked at it.** `src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine --json`, run from the
worktree's root after the baseline was committed: exit 0, `"passed": 6, "failed": 0`, processors
`16-31 (mask 0xFFFF0000)`. The scenario's object, whole:

```json
{"scenario": "engine:hash-load", "passes": true, "medianNanoseconds": 1772000, "percentile99Nanoseconds": 1951300,
 "maximumNanoseconds": 1957700, "hitches": 0, "allocatedBytes": 0,
 "baseline": {"medianNanoseconds": 1675700, "percentile99Nanoseconds": 1817300, "maximumNanoseconds": 1844600},
 "failures": [],
 "againstTheBaseline": ["engine:hash-load: the median of 1772000 ns is +5.7 % against its baseline of 1675700 ns.",
                        "engine:hash-load: the 99th percentile of 1951300 ns is +7.4 % against its baseline of 1817300 ns."],
 "recorded": null, "produced": "0xDB34E59C3CEE6BE5", "counts": {"unwrittenStoreHashCount": 0}}
```

The other five in the same report, all passing at 0 bytes with `"counts": null`: `diag-load` median
59,400 ns, `fixed-math` 1,384,200 ns, `dmath` 4,273,900 ns, `rng-draws` 2,466,000 ns, `entity-ids`
7,700 ns. The text report of a further run (`... bench engine`):

```
ok      engine:hash-load: median 1636200 ns, 99th percentile 1782200 ns, maximum 1790000 ns, hitches 0, bytes 0
        engine:hash-load: the median of 1636200 ns is -2.4 % against its baseline of 1675700 ns.
        engine:hash-load: the 99th percentile of 1782200 ns is -1.9 % against its baseline of 1817300 ns.
        produced 0xDB34E59C3CEE6BE5
        counted unwrittenStoreHashCount 0

6 scenarios: 6 passed, 0 failed.
```

`0xDB34E59C3CEE6BE5` is the number `tmp/t4/Reference` computed for tick 105 from bytes it laid out itself.
A second 32 MB store sits beside the written one and is asked for its hash 106 times; the tick costs what
T1 measured for one store (1.56 to 1.74 ms), which is the skip seen at size.

**Settings, declared files and tests changed, with reasons.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `IStateStore.HashCount` and `TableStore.HashCount`,
  the count item 3 asks to be readable through the public API.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `BenchmarkScenario.Counts` (get and init), the
  way a scenario, the engine's or a mod's, hands the report a number in a field of its own (item 4).
- `econ bench --json`: every scenario object gains `counts` (`null` unless the scenario counts something).
  No golden file holds the report; `EconJsonContext` needed no new line (the generator follows
  `ScenarioReport`'s property types).
- `benchmarks/baselines.jsonl`: one added line, `hash-load`'s first baseline (goal.md allows recording it).
- `HashLoadTests`: the four hash constants change and two tests are renamed
  (`RunTick_OneTick_HashesEveryCellItWroteAsLittleEndianBytes` → `..._HashesTheTableStoreOfEveryRowItWrote`,
  `LastHash_BeforeAnyTick_IsZero` → `LastHashAndUnwrittenStoreHash_BeforeAnyTick_AreZero`) because the task
  changes what the scenario hashes: a table's byte form (a header, then four column blocks), not one bare
  block. `EngineSuiteTests`: the pass's last hash changes for the same reason, and the budget test is
  renamed (`...AndTheFramesBudget` → `...AndItsMeasuredBudget`) with the budget it now pins.

### Decision: how a scenario's extra number reaches the report (T4, 2026-12-09)

**The question.** Item 4 wants the unwritten store's hash count "in a report field of its own" under
`econ bench --json`. A scenario could so far say one thing beyond its times, the text `Produced`. How does
it hand the report a number, and where does the number sit?

**Options.**
- **A. Named counts in an object of their own**: the scenario declares `Counts`, a function giving a
  dictionary of name to whole number; the report carries `"counts": {"unwrittenStoreHashCount": 0}` per
  scenario. .NET's JSON serializer lists `IReadOnlyDictionary<TKey,TValue>` and `Dictionary<TKey,TValue>`
  as supported with string keys, so the generated (reflection-free) serializer writes it with no extra
  code. A name a mod picks cannot collide with one of the report's own fields (`passes`, `hitches`).
- B. The counts flattened onto the scenario's object, beside `medianNanoseconds`. This is what Google
  Benchmark does: a benchmark sets `state.counters["Foo"] = numFoos;` and "user counters ... are emitted
  as additional numeric fields on the benchmark object". In .NET it needs an extension-data member, which
  must be `IDictionary<string, object>`, `IDictionary<string, JsonElement>` or `JsonObject` ("the
  extension data key value pairs become JSON properties"): boxed or pre-built JSON values in a report type
  that is otherwise plain numbers, and the page says nothing protects a declared property from a counter
  of the same name, so names would have to be checked against the report's own.
- C. A field `unwrittenStoreHashCount` on the report, filled from a property of that name on
  `BenchmarkScenario`: a public engine type naming one scenario's number, and nothing a mod's scenario
  could use for its own.
- (Criterion, the other tool looked at, has no such mechanism: "only timing measurements are supported,
  and only a single measurement can be used for one benchmark".)

**Sources** (opened in this session):
- https://raw.githubusercontent.com/google/benchmark/main/docs/user_guide.md (Custom Counters; the page
  was read up to about two thirds, which holds that section).
- https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/handle-overflow
- https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/supported-types
- https://bheisler.github.io/criterion.rs/book/user_guide/custom_measurements.html

**Chosen: A.** One public member, usable by a mod's scenario exactly as by the engine's, written by the
generated serializer the NativeAOT build already uses, and with no way for a scenario's name to shadow a
field of the report. The count is a JSON number at `scenarios[i].counts.unwrittenStoreHashCount`. The
names are written in ordinal order whatever order the scenario's dictionary keeps, so two runs print the
same report. It is read once, after the pass, like `Produced`, so nothing it does is measured. T8's fields
(the final state hash and each store's last hash) are hashes of a world, not counts; that task decides
their shape and may sit beside `counts` without changing it.

**Follow-ups noticed.**
- `StateHash.Of` has no caller in `src/` now. `m1-entities` either uses it or the piecewise hasher gets
  one home and `Of` goes, with its tests moved to whatever replaces it.
- `econ bench --against` (the comparison report) carries neither `produced` nor `counts`; it never
  carried `produced`.
- The guard scan lists a changed `PublicAPI` file but not the added baseline line; the adversary may want
  to look at `benchmarks/baselines.jsonl` in the goal's diff (one added line).
- `hash-load`'s baseline was recorded with other lanes running; a quiet-window re-record is the owner's.
- CI on the pushed commit 0bc7dd4 (the table-store `hash-load`, the new hash constants and `counts` in the
  report), green on all four jobs (Windows x64, Linux x64, macOS ARM64, NativeAOT):
  https://github.com/tgg12321/economicon/actions/runs/48263393947. The runs of the two commits after it
  (the budget and baseline, then these notes) were still queued when the session ended.

## T5: stores in a world (2026-12-09)

**What changed.** `origin/main` was already merged at orientation (commit 5650230), with
`m1-world-schedule` on it under the names it shipped: `World`, `WorldBuilder`, `IModule`, `ModuleBuilder`
(`AddSystem`, `AddPart`), `IWorldPart`, `WorldPartBuilder`, `WorldLoadException`.

- **What `m1-world-schedule` had shipped of this:** no store, no registration call and nothing on `World`
  for one. It shipped the part path (`ModuleBuilder.AddPart(IWorldPart)`), its T1 record expecting this
  lane to bring stores as a part its module owns, with no member added to `World` or `ModuleBuilder`
  unless a reason is given. The reason is in the decision record below.
- **What this task added.** `ModuleBuilder.AddTableStore(NamespacedId id, int rowCount, params
  ReadOnlySpan<Type> columnTypes) -> TableStore`: the builder makes the table for the world being built,
  records it with the registering module's ID and hands it back, so the module gives it to its systems.
  It is the one call, on the public `ModuleBuilder`, for engine and mod code. `World.GetStore(NamespacedId
  id) -> IStateStore` gives a store by its ID and throws `ArgumentException` naming the ID when no module
  registered one. Internally, `WorldStores` (new) holds the world's stores in ordinal ID order in two
  arrays and finds one by binary search (no dictionary); `WorldStores.Of` runs once in
  `WorldBuilder.Build`, after every module has registered and before the parts are built, and throws
  `WorldLoadException` for two stores under one ID: `Two stores have the store ID 'x:same': one from
  module 'a:mint' and one from module 'b:bank'.` (the two modules in ID order, as the system and module
  duplicate errors do). `StoreRegistration` (new, internal) is a store and the module that registered it.
- A column type off the list, or a negative row count, thrown by `TableStore`'s constructor inside
  `Register`, is already wrapped by `WorldBuilder`'s load boundary: `Module 'b:bank' failed while it
  registered: Table store 'b:ledger' cannot have a column of System.Int32 (column 0): ...`. Tested.
- Nothing was added to `World.Advance`: a tick does no store work of its own yet (hashing and the trail
  are T7).

**Evidence.**
- Fast check: `GREEN in 26.5s`.
- `WorldStoreTests` (6 cases, `Economicon.Sim.Tests`, fast). Red first with the registrations not handed
  to the world: 4 failed, three with `System.ArgumentException : The world has no store 'a:ledger'.` and
  `Build_WithTwoStoresOfTheSameId_...` with `Expected: <Economicon.Sim.WorldLoadException> But was: null`;
  the duplicate case stayed red on its own until `WorldStores.Of` checked for it. Then `Passed: 164` in
  the project.
  - `GetStore_WithTheIdAModuleRegisteredATableStoreUnder_GivesTheStoreTheModuleWasHandedBack`,
    `GetStore_AmongTheStoresOfSeveralModules_GivesEachByItsOwnId` (three modules, IDs out of order),
    `GetStore_WithAnIdNoModuleRegistered_ThrowsNamingTheId`.
  - `Build_TwiceFromTheSameModules_GivesEachWorldAStoreTheOtherWorldsTicksDoNotWrite`: two worlds from
    the same module objects; one advances a tick; its store holds the tick's values and a new hash, the
    other world's store is a different object, all zeros, with the hash it had.
  - `Build_WithTwoStoresOfTheSameId_FailsNamingThatIdAndBothModules`.
  - `Build_WithATableStoreOfAColumnTypeNotOnTheList_FailsNamingTheModuleTheStoreAndTheType`.
- `WorldAllocationTests.Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing`: two modules,
  each with a 64-row table its system writes every tick; 0 bytes over 10,000 ticks after 100 warm-up, and
  the store holds the last tick's value. It passed when written, so it was seen red against a mutation
  (one array allocated in `TableStore.Write`): `Expected: 0 But was: 800000`; restored by editing the
  line back, `git diff` of `TableStore.cs` empty.
- **Looked at, not only tests:** a throwaway console under git-ignored `tmp/t5/Look/`, public API only:
  ```
  first world after 2 ticks:
    b:ledger: rows 4, first value 2, hash 0xCD1792309E6851E0, hashed 2 time(s)
    c:coins: rows 4, first value 2, hash 0xCD1792309E6851E0, hashed 2 time(s)
  second world, never advanced:
    b:ledger: rows 4, first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
    c:coins: rows 4, first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
  asking for a store nobody registered: The world has no store 'a:absent'. (Parameter 'id')
  two stores under one ID: Two stores have the store ID 'x:same': one from module 'a:mint' and one from module 'b:bank'.
  a column type off the list: Module 'b:bank' failed while it registered: Table store 'b:ledger' cannot have a column of System.Int32 (column 0): a column holds System.Int64 or Economicon.Core.Fixed64. (Parameter 'columnTypes')
  ```
  Two stores of the same layout and values under different IDs have the same hash: the ID is not in the
  bytes (T1's record). `econ` shows a world's stores from T8 on (`econ bench --json`).

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt`: two added lines,
`ModuleBuilder.AddTableStore` and `World.GetStore`, the members this task adds. No other settings, golden
or baseline file changed.

### Decision: how a module registers a table store, and who makes it (T5, 2026-12-09)
**Question.** Through which call does a store reach the world, so the world owns it, two worlds share
none, and two stores under one ID are caught whichever modules brought them?

**Options.**
- (a) **The builder makes it:** `ModuleBuilder.AddTableStore(id, rowCount, columnTypes)` returns the new
  `TableStore`. Every `Register` call gets a fresh table, so two worlds built from the same module objects
  cannot share one, by construction. One world-wide list, so a shared ID is found across modules. This is
  the shape of Bevy's `init_resource`, where the app makes the value ("Inserts the Resource, initialized
  with its default value, into the app"), and of Factorio's `storage`, which the game hands each mod and
  persists ("Each mod has access to its own instance of this table").
- (b) **The module makes it and hands it in:** `ModuleBuilder.AddStore(IStateStore)`, the shape of Bevy's
  `insert_resource` ("Inserts the Resource into the app, overwriting any existing resource of the same
  type"). It would take entity storage too, but a module that keeps a store in a field and registers it in
  two worlds shares state between them, and nothing at the call can tell. Bevy's call also overwrites
  silently on a second insert, which goal.md rules out: a shared ID is a load error here.
- (c) **The part path `m1-world-schedule` shipped:** the module makes a part that owns its stores and adds
  it with `AddPart`. No member on `World` or `ModuleBuilder`, but a part is one module's object and sees
  no other module's part, so two modules registering one ID are not caught, the world does not own or
  give the stores, and T7's trail has no one list of every store to walk.

**Sources** (opened in this session): Bevy `App`,
https://docs.rs/bevy_app/latest/bevy_app/struct.App.html (`insert_resource`, `init_resource`); Factorio's
`storage`, https://lua-api.factorio.com/latest/auxiliary/storage.html. The flecs module page was fetched
but its module section did not load in full, so it is not cited. Measurement: the allocation test above
(0 bytes a tick); registration is world build, which has no budget.

**Chosen:** (a). It is the only one that makes "two worlds share no store" true without trusting the
module, and it gives the one list the duplicate check, `World.GetStore` and T7's trail need. That is the
reason `ModuleBuilder` and `World` each gain a member where `m1-world-schedule`'s record hoped for none.
The stores are kept in ordinal ID order, independent of registration order, which is the order goal.md
gives the trail by default. `GetStore` returns `IStateStore`, not `TableStore`: the world holds every
kind of store through the interface, and a module already has its table from `AddTableStore`.

**Follow-ups noticed.**
- `m1-entities` needs a way to register entity storage as an `IStateStore`; `WorldStores` already holds
  stores through the interface, so that lane adds its own registration call beside `AddTableStore`.
- A part cannot register a store (`WorldPartBuilder` has no such call); nothing in the repo needs it.
- `World` gives a store by ID only. Counting and walking the stores in order comes with the trail and the
  report fields (T7, T8), which are the first callers.
- A module that keeps its `ModuleBuilder` and calls it after `Register` returned could add a system or a
  store to a list the world no longer reads; true of `AddSystem` before this task as well.

## T6: declared reads and writes, the access check, written marks (2026-12-09)

**What changed.**
- `SystemDeclaration.Reads` and `SystemDeclaration.Writes`: two lists of store IDs beside `After` and
  `Before`, empty by default. A store named in `Writes` may be read too. An ID no module registered fails
  the world's load: `System 'a:posting' of module 'a:bank' declares that it reads store 'a:absent', which
  no module registered.` A part's step is a `SystemDeclaration` too, so it declares the same way.
- `WorldBuilder.ChecksStoreAccess` (init, on unless the host says off) and `World.ChecksStoreAccess`.
- `StoreAccessException` (public, sealed, message only, like `WorldLoadException`). In a checking world:
  - `System 'a:posting' reads store 'a:vault' without declaring it: ...` (`Read`, `WriteBytes` and `Hash`
    all count as reading);
  - `System 'a:posting' writes store 'a:ledger', which it declared only to read.`;
  - `System 'a:posting' writes store 'a:ledger' without declaring it: ...`;
  - `Something writes store 'a:ledger' while no system is running: a world's store is written only by a
    system that declared the write, during its own run.` A read while no system runs is allowed.
- `SystemStoreAccess` (new, internal), one per world, built last in `WorldBuilder.Build`: for each system
  in run order, the stores it declared to read and to write, resolved once. `World.Advance` calls
  `Grant(order)` before a system's run and `Revoke(order)` after it, in a `finally`, so a world whose
  system threw can still be read by its host. `Revoke` marks every store the system declared to write as
  written, with the check on or off. With the check on, `Grant` sets what the running system declared on
  each of its stores (`TableStore.Declared`: none, read or write) and `Revoke` clears it.
- `TableStore`: `Read`, `Write`, `WriteBytes` and `Hash` begin with `_check?.Reading(...)` or
  `_check?.Writing(...)`. `_check` is set only when a checking world takes the store, so a store outside
  a world, or in a world that does not check, pays one comparison with nothing per access.
- `WorldStores` and `StoreRegistration` hold `TableStore`, not `IStateStore`: the grant and the mark are
  internal members of the one kind of store there is. `World.GetStore` still returns `IStateStore`.
- `Schedule.RegistrationAt(order)`: each system's registration in run order, read at world build only.
- `EngineSuite` builds both its worlds (`diag-load`, `schedule-load`) with `ChecksStoreAccess = false`,
  and says so through `DiagLoadChecksStoreAccess` and `ScheduleLoadChecksStoreAccess` (nothing until the
  scenario has started).
- Tests' `LedgerModule` now declares the write its system makes (`Writes = [_store]`); without it every
  T5 test of a world with a ledger fails under the check, which is the check working.

**Evidence.**
- Fast check: `GREEN in 16.5s`. The new tests also pass in a Release test run: `dotnet test
  tests/Economicon.Sim.Tests -c Release --filter ...WorldStoreAccessTests|WorldAllocationTests|
  WorldStoreTests` gave `Passed: 26`, and `Scenarios_ThatRunAWorld...` in `Economicon.Cli.Tests -c
  Release` `Passed: 1`. No test sets the configuration, so the check is on in both.
- `WorldStoreAccessTests` (17 cases, fast). Red first against stubs with no behaviour: 13 failed, the
  access cases with `Expected: <Economicon.Sim.StoreAccessException> But was: null`, the load cases with
  `Expected: <Economicon.Sim.WorldLoadException> But was: null`, the marks with `Expected: 2 But was: 1`
  and the span case with `Expected: 16732940041360321071 But was: 4785925187445472867` (an old hash).
  - `Advance_WhenASystemReadsAStoreItDidNotDeclare_FailsNamingTheSystemTheStoreAndTheRead` (three cases:
    a column, the bytes, the hash).
  - `Advance_WhenASystemWritesAStoreItDeclaredOnlyToRead_FailsNamingTheSystemTheStoreAndTheWrite`.
  - `Advance_WhenASystemWritesAStoreOnlyAnotherSystemDeclared_FailsNamingTheSystemTheStoreAndTheWrite`:
    the store is granted to one system, which runs and writes; a second system holding the same store
    writes after it and is refused; the first write stands and the host can read it. This test stayed
    red on its own after the rest went green, and passed once `Revoke` moved into a `finally`.
  - `Advance_WhenASystemReadsAndWritesOnlyWhatItDeclared_RunsAndAWriteLetsItReadToo`.
  - `Write_ToAWorldsStoreWhileNoSystemIsRunning_FailsNamingTheStoreAndThatNoSystemRuns`.
  - `Advance_OfAWorldBuiltNotToCheck_LetsAnUndeclaredWriteThroughAndTheStoreIsHashedAgain`.
  - `Hash_AfterASystemThatDeclaredTheStoreToWriteRan_HashesTheStoreAgain` (check on and off): the system
    never asks for a column, so the mark is the declaration's alone.
  - `Hash_OfAStoreNoSystemDeclaredToWrite_IsNotHashedAgainHoweverManyTicksReadIt` (on and off).
  - `Hash_AfterASystemHashedItsStoreAndThenWroteThroughTheSpanItHeld_IsTheHashOfWhatItWrote` (on and off).
  - `Build_WithASystemDeclaringAStoreNoModuleRegistered_FailsNamingTheSystemItsModuleAndTheStore` (a read
    and a write).
  - `ChecksStoreAccess_OfAWorldWhoseHostSaidNothingAboutIt_IsOn`.
- `WorldAllocationTests.Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing` now runs with
  the check on and with it off: 0 bytes over 10,000 ticks both ways.
- `EngineSuiteTests.Scenarios_ThatRunAWorld_BuildItNotToCheckStoreAccess`. Red first: `Expected: False
  But was: True`.
- **Speed** (owner's PC, Ryzen 9 9950X3D, Release, agent cores 16-31, other lanes running).
  - `dotnet run -c Release --project src/Economicon.Cli -- bench engine`: `7 scenarios: 7 passed, 0
    failed.` `engine:schedule-load: median 12200 ns, 99th percentile 14500 ns, maximum 114400 ns, hitches
    0, bytes 0` (budget 22 / 35 / 1000 us; baseline 11500 / 13700). `engine:hash-load: median 1634100 ns,
    99th percentile 1782200 ns, maximum 1819100 ns, hitches 0, bytes 0`, `produced 0xDB34E59C3CEE6BE5`,
    `counted unwrittenStoreHashCount 0`.
  - The same with `--json`, minutes later: 6 passed, 1 failed. The failure was `engine:fixed-math` (99th
    percentile 7.73 ms over 3.5 ms, 2 hitches), a scenario this task does not touch, on a run where
    `dmath` and `rng-draws` were 40 to 50 % over their baselines' 99th percentiles too: the PC was busy.
    `schedule-load` passed at 12600 / 14800 / 18500 ns and `hash-load` at 1680000 / 1794000 / 2075700
    ns, both at 0 bytes. By the epic's rule a miss on a busy PC is measured again before it counts; the
    run above and the paired run below both pass `fixed-math`.
  - `dotnet run -c Release --project src/Economicon.Cli -- bench engine --against 4ad7bb5` (this build
    against the commit before the task, 12 pairs a scenario): `7 scenarios: 7 passed, 0 failed.`
    `engine:schedule-load: ratio 1.037, interval 1.008 to 1.092 at 961 per mille, base median 10800 ns,
    head median 11200 ns`. `engine:hash-load: ratio 1.002, interval 0.884 to 1.091, base median 1705500
    ns, head median 1708900 ns`. `engine:diag-load: ratio 1.002`. All at 0 bytes.
  - So the grant, the revoke and the `finally` cost a world about 2 ns per system per tick with the
    check off (400 ns over 200 systems), and a store access costs nothing measurable. `schedule-load` is
    at half its budget; its baseline is not re-recorded. T8 holds it to the budget once the trail is in.
- **Looked at, not only tests:** a throwaway console under git-ignored `tmp/t6/Look/`, public API only:
  ```
  a system that declared what it touches, before any tick (checks store access: True)
    a:ledger: first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
    a:vault: first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
  after 3 ticks (checks store access: True)
    a:ledger: first value 3, hash 0xE338D3BC9CE3118D, hashed 2 time(s)
    a:vault: first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
  reads a store it did not declare: StoreAccessException: System 'a:posting' reads store 'a:vault' without declaring it: a system names every store it reads or writes when it is declared.
  writes a store it declared only to read: StoreAccessException: System 'a:posting' writes store 'a:ledger', which it declared only to read.
  writes a store it never declared: StoreAccessException: System 'a:posting' writes store 'a:ledger' without declaring it: a system names every store it reads or writes when it is declared.
  a host writes between two ticks: StoreAccessException: Something writes store 'a:ledger' while no system is running: a world's store is written only by a system that declared the write, during its own run.
  a host reads between two ticks: ran
  declares a store nobody registered: WorldLoadException: System 'a:posting' of module 'a:bank' declares that it reads store 'a:absent', which no module registered.
  a world built not to check, whose system declared nothing, before any tick (checks store access: False)
    a:ledger: first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
    a:vault: first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
  after 1 tick (checks store access: False)
    a:ledger: first value 1, hash 0xA16516D01F47E8A9, hashed 2 time(s)
    a:vault: first value 0, hash 0x426B0599DF483E63, hashed 1 time(s)
  ```
  The store only read stays at one hash through three ticks; the written one is hashed once more when
  asked. `econ` shows a world's stores from T8 on.

**Notes for review.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: nine added lines, the members this task adds
  (`StoreAccessException` and its constructor, `SystemDeclaration.Reads` and `Writes`,
  `World.ChecksStoreAccess`, `WorldBuilder.ChecksStoreAccess`).
- `WorldAllocationTests.Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing` became two
  cases (check on, check off); nothing it asserted was removed.
- No settings, golden or baseline file changed.

### Decision: how a system declares the stores it reads and writes (T6, 2026-12-09)
**Question.** How does a system say which stores it reads and writes, so the world can check it, mark
stores from the declared writes, and later tell which systems could run side by side? Does a write imply
a read?

**Options.**
- (a) **Two lists of store IDs on `SystemDeclaration`** (`Reads`, `Writes`), the shape `After` and
  `Before` already have: a mod names a store by its `pack:name` ID, the world resolves the IDs once at
  build, and an ID no module registered is a load error naming the pack. flecs declares access per term
  the same explicit way: "Access modifiers specify which components of a query can be read and/or
  written."
- (b) **Worked out from the system's parameter types**, as Bevy does: a system is a function whose
  signature is the declaration (`mut query: Query<(&Player, &mut Score)>, mut round: ResMut<Round>`),
  and "if a system mutably accesses data, no other system that reads or writes that data can be run at
  the same time." Here a system is `Run(in SystemContext)`, one fixed shape (design 4.4), and reading a
  signature at load is reflection (principle 8) or a source generator this goal does not have.
- (c) **Attributes on the system's fields**, as Unity's jobs have: "By default, when a job has access to
  a NativeContainer instance, it has both read and write access", narrowed with `[ReadOnly]public
  NativeArray<int> input;`. Reading attributes is reflection again.
- (d) **No declaration; access asked for at each use** (`context.Write(store)`): nothing is known before
  a system runs, so there are no declared writes to mark from (design 6) and nothing to schedule by.
- Levels of access. flecs has three: In "Component is readonly", Out "Component is write only", InOut
  "Component can be read/written". Unity has two: read-write by default, read-only when marked; in
  Unity Entities a read-write reference reads as well ("`RefRW<T>.ValueRW`, `RefRW<T>.ValueRO`, and
  `RefRO<T>.ValueRO` all return a reference to the component").

**Sources** (opened in this session): flecs queries, https://www.flecs.dev/flecs/Queries.html (the
access modifier table; the row for `None` did not load and is not cited); Bevy systems,
https://docs.rs/bevy_ecs/latest/bevy_ecs/system/index.html (its `ResMut` page returned 404 and is not
cited); Unity's NativeContainer page,
https://docs.unity.com/en-us/engine/current/manual/scripting/programming-distribute-work-threads/job-system/thread-safe-types/native-container;
Unity Entities `SystemAPI.Query`,
https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/systems-systemapi-query.html.

**Chosen:** (a), with two levels: a store in `Reads` may be read, a store in `Writes` may be read and
written. A write-only level buys nothing here: a write already conflicts with every other access in any
later side-by-side schedule, the written mark is the same, and a system that adds to a column reads it.
It can be added later without changing these two lists. A store may be named in both; it is then the
system's to write.

### Decision: how the access check is switched on and off (T6, 2026-12-09)
**Question.** The check must run in Debug builds and in every test run, whatever the configuration, and
be off in `econ bench`'s Release runs at no more than one check per store access and no allocation.
Tests and `econ bench` run the same Release-compiled `Economicon.Sim`. Where does the switch live?

**Options.**
- (a) **A property of the world, set by whoever builds it, on by default:**
  `WorldBuilder.ChecksStoreAccess { get; init; } = true`. A world that checks hands each of its stores
  the check; a store that was handed none compares one field with nothing per access. A host turns it
  off for the runs players get; `EngineSuite` does for the worlds `econ bench` measures.
- (b) **A compile switch in `Economicon.Sim`** (`#if DEBUG`, or `[Conditional("DEBUG")]`: "a call to
  the method should not be compiled into Microsoft intermediate language (MSIL) unless" the symbol is
  defined). Zero cost when off, but the Release tests of the full gate would run with no check, which
  goal.md rules out.
- (c) **A process-wide switch** (an `AppContext` switch set for test projects through the shared test
  settings). "Because AppContext is a static class, it is available on a per-application domain basis":
  static state the sim would read, against the rule that everything belongs to a world; off wherever
  nobody set it, so a forgotten setting silently loses the check; and one process could not hold a
  checking world beside one that does not, which T7's allocation test (check on and off) needs.
- (d) **A property every host must state** (`required`, as the builder's other properties are):
  forgetting becomes a build error, but nothing stops a test from stating "off", and every existing
  host and test changes for it.

**Sources** (opened in this session): `ConditionalAttribute`,
https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.conditionalattribute; `AppContext`,
https://learn.microsoft.com/en-us/dotnet/api/system.appcontext. Measurements: the speed section above
(`schedule-load` ratio 1.037 and `hash-load` ratio 1.002 against the commit before, check off, 0 bytes;
the allocation test at 0 bytes with the check on and off).

**Chosen:** (a). A host that forgets pays a little speed and never loses the check; the switch is world
state, so two worlds in one process can differ. How each clause of goal.md is met:
- *Every test run, whatever the configuration:* no test host states the property, so every test's world
  checks, in Debug and in Release (shown by the Release test run above). Turning it off in a test is the
  owner's (goal.md); the tests that do are the ones this goal asks for (the check-off cases here and
  T7's allocation test).
- *Debug builds:* every world checks unless its host says off, in any configuration. The one host that
  says off is `EngineSuite`, and `econ bench` refuses to measure a Debug build at all.
- *Off in `econ bench`'s Release runs, budgets measured with it off:* `EngineSuite` builds its worlds
  with it off, always, shown by `Scenarios_ThatRunAWorld_BuildItNotToCheckStoreAccess`. `hash-load`
  uses stores outside a world, which no check is ever handed to.
- *Cost when off:* per store access, `_check?.` (one comparison); per system per tick, a `Grant` that
  returns at once and a `Revoke` that marks the declared writes. Measured: about 2 ns per system.

### Decision: a write outside the run of the system that was granted it (T6, 2026-12-09)
**Question.** Inside a world, is a write that reaches a store outside the run of the system granted it
made impossible, or caught?

**Options.**
- (a) **Both, by route.** The compiler makes a kept span impossible; the check catches a write asked for
  outside a granted run; and the mark from the declared write, set when the run ends, covers whatever a
  system did with its span during its run.
- (b) **Check every value written** (a write call per value, or a span wrapper that asks the store at
  each element): a check per element in the hot loop, and no column handed out as a span (goal.md,
  item 1).
- (c) **Hash every store at every hash tick, no skip:** nothing can be stale, but it gives up the skip
  design 6 asks for; 32 MB costs about 0.55 ms to hash (T1).
- (d) **Hand out a copy and commit it when the run ends:** a 32 MB copy a tick on `hash-load`'s shape
  (T1 measured a copy at more than the hash itself).

**Sources** (opened in this session): ref struct types,
https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/ref-struct ("You can't
declare a `ref struct` as the type of a field in a class or a non-`ref struct`."; "You can't capture a
`ref struct` variable in a lambda expression or a local function."; "a `ref struct` type can't be
converted to the interface type because that requires a boxing conversion."); `Span<T>`,
https://learn.microsoft.com/en-us/dotnet/api/system.span-1 ("The Span<T> type is a ref struct that is
allocated on the stack rather than on the managed heap."); the compiler's ref struct errors,
https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-messages/ref-struct-errors.
The experiment: `tmp/t6/SpanKept/Program.cs`, six ways a system could try to keep its write span, each
built alone against this branch's `Economicon.Sim`. The compiler error each one gets:

| The attempt | The compiler's answer |
|-------------|-----------------------|
| A `Span<long>` field on the system class | `error CS8345: Field or auto-implemented property cannot be of type 'Span<long>' unless it is an instance member of a ref struct.` |
| Captured by a lambda the system keeps | `error CS8175: Cannot use ref local 'column' inside an anonymous method, lambda expression, or query expression` |
| An element of an array on the heap | `error CS0611: Array elements cannot be of type 'Span<long>'` |
| Boxed into an `object` field | `error CS0029: Cannot implicitly convert type 'System.Span<long>' to 'object'` |
| The system itself a `ref struct`, so a span may be its field | `error CS1503: Argument 3: cannot convert from 'IsARefStruct' to 'Economicon.Sim.ISystem'` (a `SystemDeclaration` cannot take it) |
| Held across an `await` | `error CS4007: Instance of type 'System.Span<long>' cannot be preserved across 'await' or 'yield' boundary.` |

**Chosen:** (a). Route by route:
- **A span kept past the system's run: impossible.** A span lives on the stack of the `Run` call that
  took it; the table above is every way to move it off, and none compiles.
- **Write access asked for outside a granted run: caught**, in every checking world. Another system that
  holds the same store and did not declare it, and a host between two ticks, both get a
  `StoreAccessException` at the `Write` call (the two tests named above). A host method that wants to
  hold a span across `Advance` has to take it between ticks first, which is that same refused call.
- **Anything during the run: marked.** The world marks a system's declared writes when its run ends, not
  when a column is handed out, so a system that asks for a hash in the middle of its run and then writes
  through the span it already held still gets the store hashed again (the span test above).
- **With the check off** (the runs players get): the store's own write call still marks it (T1), so an
  undeclared or between-ticks write is hashed all the same. What is left unseen is one pattern, a host
  method that takes a write span between ticks and writes through it after a later hash; the same code
  throws in any checking run.
- **Not covered: unsafe code.** Engine projects allow unsafe blocks (`quality/Economicon.props:9`), and a
  raw pointer taken from a span can be kept in a field. Writing through it after the run is outside what
  the compiler or the check sees. Nothing in the repo does it.
- **A host may read between ticks**, and may not write: a module fills its stores while it registers,
  before the world owns them; after that, state changes inside a tick, by a system that declared it.

**Follow-ups noticed.**
- `m1-entities` brings a second kind of store: `WorldStores`, `StoreRegistration` and
  `SystemStoreAccess` hold `TableStore` today, and that lane gives the grant and the mark a seam both
  kinds share (and decides how component access is declared).
- A rule against unsafe code that keeps a pointer into a store, for mods (`m1-determinism-analyzers`, or
  M6 with the mod loader).
- `Grant` and `Revoke` cost about 2 ns per system when a system declared nothing; skipping both calls
  for such a system is a small change if a budget ever needs it.
- `benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs` (the old BenchmarkDotNet program) still builds
  its world with the check on; its world has no stores and no budget is judged by it.
- `econ bench --json` does not say whether a scenario's world checks; T8 adds the world's fields to the
  report and could carry it.

## T7: the hash trail (2026-12-09)

**What changed.** `origin/main` was already merged at orientation (nothing new on it).

- `HashTrail` (new, public, sealed): every store's hash at each of the world's latest hash ticks, in a
  ring. `TickCapacity` (hash ticks kept), `Count` (entries held: one per store for every hash tick held)
  and an indexer giving entry `index` as a `HashTrailEntry`. Index out of range throws
  `ArgumentOutOfRangeException`.
- `HashTrailEntry` (new, public): `readonly record struct (long Tick, NamespacedId Store, ulong Hash)`.
- **The one fixed order:** the oldest hash tick held first; within a tick, the stores in ordinal ID order
  (the order `WorldStores` already keeps), whatever order the modules registered them in.
- `World.HashTrail` and `World.HashInterval`. `World.Advance` records at the close of the tick, after the
  last system and before the metric sample, when `tick % HashInterval == 0`: tick 0 is the first hash
  tick. An entry's tick is the number of the tick that just ran.
- `WorldBuilder.HashInterval` (default 1: every tick) and `WorldBuilder.HashTickCapacity` (default 256).
  Three new load errors, all `WorldLoadException`, the first two before any module runs:
  `A world must take its stores' hashes every 1 or more ticks, not 0.`,
  `A world's hash trail must keep at least one hash tick, not 0.` and
  `A world of 2 stores cannot keep 2147483647 hash ticks of their hashes: one array holds 2147483591
  numbers.`
- `WorldBuilder.Build`'s checks of the host's own settings moved into `RefuseSettingsNoWorldCanHave`
  (the method had passed the 50-line rule); the systems' time check is unchanged.
- Recording asks each store for `Hash()`, so the skip is the store's own: a store nothing wrote answers
  with the hash it has. It runs while no system is running, which the access check allows for a read.
- A tick whose system threw records nothing and does not advance the tick, as before.

**Evidence.**
- Fast check: `GREEN in 17.4s`. In Release: `dotnet test tests/Economicon.Sim.Tests -c Release --filter
  "FullyQualifiedName~WorldHashTrailTests|FullyQualifiedName~WorldAllocationTests"` gave `Passed: 22`.
- `WorldHashTrailTests` (19 cases, fast). Red first against stubs with no behaviour (a trail that holds
  nothing, no load checks): 15 failed, the entry cases with `Expected is <HashTrailEntry[4]>, actual is
  <HashTrailEntry[0]>`, the first difference with `Expected: 19 But was: -1`, the load cases with
  `Expected: <Economicon.Sim.WorldLoadException> But was: null`. Expected hashes are of a table built in
  the test holding the same values, never a constant copied from the code.
  - `Advance_AtEveryTick_RecordsEveryStoresHashOldestTickFirstAndInStoreIdOrder` (two cases: the same two
    stores registered ledger first and vault first give the same four entries).
  - `Advance_OfWorldsBuiltFromTheSameInputs_LeavesTheSameTrailRunOneAfterAnotherOrInTurn`: four worlds of
    three stores, one of them drawn from the world's seed every tick, 100 ticks; one alone, one after it,
    two interleaved tick by tick; four identical trails of 300 entries.
  - `Advance_OfAWorldBuiltFromAnotherSeed_LeavesAnotherTrailFromTheFirstTickOn`.
  - `Advance_WhenOneStoreGetsOneOtherValueAtOneTick_FirstDiffersInTheTrailAtThatTickOnThatStore`: three
    stores, one other value in the middle store at tick 6 of 10; the first differing entry is index 19,
    tick 6, `a:ledger`.
  - `Advance_WithAStoreNoSystemWrites_RecordsItsOneHashAtEveryTickAndHashesItOnce`: 10 entries with one
    hash, hash count 1, while the written store's count is 10.
  - `Advance_WithAHashIntervalOfFour_RecordsOnlyEveryFourthTickAndHashesWhatWasWrittenInBetween`: 9
    ticks give entries at ticks 0, 4 and 8, each the hash of what the ticks up to it wrote, and the
    store was hashed 3 times, not 9.
  - `Advance_PastTheHashTicksTheTrailKeeps_DropsTheOldestTickAndStaysOldestFirstInStoreIdOrder`: keeps
    2, 5 ticks run, holds ticks 3 and 4.
  - `Advance_OfAWorldWithNoStores_LeavesTheTrailEmpty`, `HashTrail_ReadAtAnEntryItDoesNotHold_Throws`
    (two cases), the two default tests (`...NamedNoHashInterval...`, `...NamedNoHashTickCapacity...`,
    through a builder that sets neither), `Build_WithAHashIntervalAndCapacity_GivesAWorldThatSaysBoth`,
    and the three load errors (five cases).
- `WorldAllocationTests.Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing` (check on and
  off) now has the trail in its tick: it keeps 16 hash ticks, so every measured tick records into a full
  ring; 0 bytes over 10,000 ticks, both stores hashed 10,100 times, the trail holding 32 entries ending
  at tick 10,099. Seen red against a mutation (one array allocated in `HashTrail.Record`): `Expected: 0
  But was: 320000` in all three allocation tests; restored by editing the line back.
- **Speed** (owner's PC, Ryzen 9 9950X3D, Release, agent cores 16-31, other lanes running). `dotnet run -c
  Release --project src/Economicon.Cli -- bench engine --against 9bf44c8` (this build against the commit
  before the task, 12 pairs a scenario): `7 scenarios: 7 passed, 0 failed.` `engine:schedule-load: ratio
  1.009, interval 0.991 to 1.018 at 961 per mille, base median 11100 ns, head median 11200 ns ... bytes
  0`. `engine:hash-load: ratio 0.998`. `engine:diag-load: ratio 0.994`. Those worlds have no stores, so
  the trail costs them one remainder and an empty loop a tick. T8 holds `schedule-load` to its budget
  against its stored baseline; no baseline was touched.
- **Looked at, not only tests:** a throwaway console under git-ignored `tmp/t7/Look/`, public API only:
  ```
  defaults, 4 ticks, the vault registered before the ledger (hash interval 1, keeps 256 hash ticks, holds 8 entries)
    tick 0  a:ledger  0xA16516D01F47E8A9
    tick 0  a:vault  0x426B0599DF483E63
    tick 1  a:ledger  0x3380000E0B1D810B
    tick 1  a:vault  0x426B0599DF483E63
    tick 2  a:ledger  0xE338D3BC9CE3118D
    tick 2  a:vault  0x426B0599DF483E63
    tick 3  a:ledger  0xDCBAA260344B566F
    tick 3  a:vault  0x426B0599DF483E63
    a:ledger hashed 4 time(s), a:vault hashed 1 time(s)
  a world given one other value at tick 2 first differs at entry 4: tick 2, store a:ledger
  interval 3, keeps 2 hash ticks, 10 ticks (hash interval 3, keeps 2 hash ticks, holds 4 entries)
    tick 6  a:ledger  0xC806EDAA75857AC9
    tick 6  a:vault  0x426B0599DF483E63
    tick 9  a:ledger  0xD775615FC1B26DFD
    tick 9  a:vault  0x426B0599DF483E63
    a:ledger hashed 4 time(s) over 10 ticks
  interval 0: A world must take its stores' hashes every 1 or more ticks, not 0.
  capacity 0: A world's hash trail must keep at least one hash tick, not 0.
  capacity 2147483647: A world of 2 stores cannot keep 2147483647 hash ticks of their hashes: one array holds 2147483591 numbers.
  ```
  The ledger's hashes at ticks 0 and 2 are the ones T6's look printed for the same values after 1 and 3
  ticks. `econ` shows a world's hashes from T8 on (`econ bench --json`).

**Notes for review.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: 26 added lines, the members this task adds (`HashTrail`
  and its three members, `HashTrailEntry` and what a record struct declares, `World.HashInterval`,
  `World.HashTrail`, `WorldBuilder.HashInterval` and `WorldBuilder.HashTickCapacity`).
- `WorldAllocationTests.Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing` gained three
  assertions and a smaller trail; nothing it asserted was removed.
- No settings, golden or baseline file changed.

### Decision: the trail's layout, read, order and default capacity (T7, 2026-12-09)
**Question.** How does the world keep every store's hash at every hash tick so that a tick allocates
nothing, the read is in one fixed order, and how many hash ticks does it keep when the host names none?

**Options (layout).** Measured in `tmp/t7/Layout/Program.cs` (Release, the owner's PC, other lanes
running; best of 7 runs of 200,000 hash ticks; 256 hash ticks kept), time to record one hash tick and
the memory the ring takes:

| Stores | (a) tick-major arrays | (b) one array of whole entries | (c) a ring per store |
|--------|-----------------------|--------------------------------|----------------------|
| 4      | 2.2 ns, 10 KB         | 52.4 ns, 49 KB                 | 16.8 ns, 16 KB       |
| 32     | 13.1 ns, 68 KB        | 275.5 ns, 393 KB               | 28.0 ns, 131 KB      |
| 256    | 101.6 ns, 526 KB      | 2119.7 ns, 3,146 KB            | 353.7 ns, 1,049 KB   |

- (a) **Tick-major arrays:** one `long` per hash tick for its number and one `ulong` per store per hash
  tick, the stores' IDs kept once (by the world's store list). 8 bytes an entry. The layout the world's
  ring of system times already has.
- (b) **One array of `HashTrailEntry`:** the read could hand out the array's own entries, but an entry
  is 48 bytes (the ID holds three references and its key), six times the memory, with a reference
  written per entry per tick, and a ring that has wrapped is still not one span.
- (c) **A ring per store:** what per-store intervals (design section 6, out of this goal) would use; twice
  the memory, and a read in tick order has to merge the rings.
- (d) **A map keyed by tick**, as GGRS keeps its checksums (`local_checksum_history: HashMap<Frame,
  u128>`, pruned with `retain` once it is over its limit): allocates as it grows and has no order of its
  own, both ruled out for a tick here. Not measured.

**Options (read).** (i) `Count` and an indexer returning a `HashTrailEntry` value: no allocation, any
entry in one call, and the order is the index. (ii) Getters by hash tick and store number on `World`, as
the system times have: the caller rebuilds (tick, store ID, hash) from three calls. (iii) A span of
entries: needs layout (b).

**Options (order).** (i) Oldest hash tick first, stores by ordinal ID within a tick (goal.md's default):
the same for the same stores whatever the modules' order, and the first difference between two trails is
the earliest tick. (ii) Registration order within a tick: changes when a module list is reordered or a
module registers its stores in another order, so two builds of the same world could not be compared
entry by entry.

**Options (default capacity).** GGRS, which compares with a live peer a few frames behind, keeps 32
("Number of old checksums to keep in memory", `pub const MAX_CHECKSUM_HISTORY_SIZE: usize = 32;`).
OpenTTD keeps no history of its checksum and says of the comparison "It does not give any indication on
when the Desync happened"; it falls back on recorded commands and "regular savegames at defined spots in
network time". Here the trail is what says when: (i) 32 hash ticks: less than the 100 ticks this goal's
own two-world comparison runs. (ii) 256: 2 KB a store (526 KB for 256 stores), over twice that
comparison. (iii) 4,096: 32 KB a store, 8 MB for 256 stores, for every world in a process that holds
many.

**Sources** (fetched in this session through the fetch agent; only lines it gave as verbatim are quoted):
GGRS `DesyncDetection`, https://docs.rs/ggrs/latest/ggrs/enum.DesyncDetection.html; GGRS
`src/network/protocol.rs`, https://raw.githubusercontent.com/gschup/ggrs/main/src/network/protocol.rs;
GGRS `src/sessions/p2p_session.rs`,
https://raw.githubusercontent.com/gschup/ggrs/main/src/sessions/p2p_session.rs (the fetch was cut short;
only the field declaration is quoted); OpenTTD `docs/desync.md`,
https://raw.githubusercontent.com/OpenTTD/OpenTTD/master/docs/desync.md. The experiment and its numbers
above.

**Chosen:** layout (a), read (i), order (i), default 256 hash ticks. (a) is the cheapest to record and
to keep by a wide margin and is the layout already in `World`; the read builds an entry from it on
request, so nothing about the layout is public. The capacity is the host's number
(`WorldBuilder.HashTickCapacity`); 256 is only what a host that says nothing gets.

### Decision: which ticks are hash ticks, and where in the tick the hashes are taken (T7, 2026-12-09)
**Question.** With an interval above 1, which ticks are hash ticks, and at what point of a tick does
`Publish` take the hashes?

**Options (which ticks).**
- (a) **The tick's number is a multiple of the interval** (`tick % interval == 0`), tick 0 first. 0 A.D.
  decides its full hash the same way, from the turn's number: `if (turn % 20 == 0)`, with its first turn
  hashed as well (`if (turn == 1)`, "The hash is computed after the first sim update, so we start at turn
  == 1"). Nothing to keep: a world loaded from a save at any tick has the same hash ticks.
- (b) **A count since the last hash**, as GGRS sends its checksums (the last frame sent plus the
  interval, `last_sent_checksum_frame`, "The last frame we sent a checksum for"): one more piece of world
  state a save has to hold, and two worlds that started counting at different ticks have different hash
  ticks.
- (c) **After every N ticks run** (`(tick + 1) % interval == 0`): stateless too, but the first tick is
  not hashed, so a world that was built differently shows only N ticks later.

**Options (where in the tick).**
- (a) **At the close of the tick, after the last system**, beside the metric sample `m1-world-schedule`
  already takes there for `Publish`: a hash is of everything the tick did, a module's own `Publish`
  system included.
- (b) **An engine system registered in the `Publish` phase:** it would be ordered among the modules'
  `Publish` systems by ID and constraints, so a module's system could write after the hashes were taken,
  and it would have to be granted every store by the access check.

**Sources** (fetched in this session through the fetch agent): 0 A.D. `TurnManager.cpp`,
https://raw.githubusercontent.com/0ad/0ad/master/source/simulation2/system/TurnManager.cpp; GGRS
`p2p_session.rs` (above; the struct field and its comment are the verbatim part, the send rule is the
agent's summary). Measurement: the paired run above (`schedule-load` ratio 1.009 with the remainder in
every tick).

**Chosen:** (a) and (a). The entry's tick is the number of the tick that just ran, as the metric sample's
is.

**Follow-ups noticed.**
- Per-store hash intervals, and a Release default interval other than every tick (goal.md, *Out*):
  layout (a) holds one row of hashes per world-wide hash tick, so per-store intervals would change the
  ring, not the entries or any hash.
- The time hashing takes at the close of a tick is in no system's time and no profiler zone, so a report
  cannot yet say what a tick's hashing cost; `hash-load` measures it outside a world.
- `HashTrail` does not say how many stores a hash tick has; T8 (the last tick's hashes and the final
  state hash) is the first caller that needs it.
- The trail is not part of any store's bytes and is not saved; M2 writes it into reports.

## T8: the final state hash, and a world's hashes in `econ bench --json` (2026-12-09)

**What changed.** `origin/main` was already merged at orientation (nothing new on it).

- `World.FinalStateHash()` (new, public): the hashes the world's stores had when its latest hash tick
  closed, combined in the trail's order into one number. Between hash ticks it stays the latest hash
  tick's. Before the first hash tick it throws `InvalidOperationException`: `The world has closed no hash
  tick yet, so it has no state hash: advance it first.`
- **How they are combined:** xxHash3, 64 bits, seed 0 (`StateHash.Of`, which now has a caller in `src/`),
  over the store hashes of that tick as eight little-endian bytes each, in the trail's order (ordinal
  store ID). The trail keeps a hash tick's hashes as one run of its ring, so they are hashed where they
  lie: no copy, 0 bytes. As they are in memory is little-endian wherever a store exists (a table refuses
  to be made on a big-endian machine, T3), and a world with no stores hashes no bytes
  (`0x2D06800538D394C2`, xxHash3's published value for the empty input).
- `HashTrail.StoreCount` (new, public): how many stores each hash tick has an entry for, so the last that
  many entries are the latest hash tick's (T7's follow-up).
- `ScenarioStateHashes` and `ScenarioStoreHash` (new, public, `Economicon.Core`): the final state hash and
  each store's (ID, hash), in the order they are combined. `BenchmarkScenario.StateHashes` (new): a
  `Func<ScenarioStateHashes>?` a scenario that runs a world sets, read once after the pass like `Systems`.
- `WorldStateHashes.Of(world)` (new, public, `Economicon.Sim`): fills it from the world's final state hash
  and the trail's latest entries. The one path for the engine's scenarios and a mod's, as
  `WorldSystemTimes.Of` is for system times.
- **The report fields.** Every scenario object of `econ bench --json` gains, after `systems`:
  `"finalStateHash": "0x2D06800538D394C2"` (a string, `0x` and 16 uppercase hex digits) and
  `"storeHashes": [{"store": "test:ledger", "hash": "0x19E1C383FCA7372A"}, ...]` (an array in the trail's
  order). Both are `null` for a scenario that runs no world. The text report prints one bounded line under
  the systems line: `final state hash 0x..., stores <count>`.
- `EngineSuite`: `diag-load` and `schedule-load`, the two scenarios that run a world, set `StateHashes`.
  Neither world has a store, so both report the hash of no bytes and an empty array; a world with stores
  is covered by the report tests below and by TestMod in T9.

**Evidence.**
- Fast check: `GREEN in 15.8s`.
- `WorldFinalStateHashTests` (10 cases, `Economicon.Sim.Tests`, fast). Red first against stubs with no
  behaviour: 9 failed (`Expected: 9605694341226718516 But was: 0`, `Expected:
  <System.InvalidOperationException> But was: null`, `Expected: not equal to 0 But was: 0`, `Expected: 2
  But was: 0`). The expected number is worked out in the test: the package's `XxHash3.HashToUInt64` over
  the hashes the trail's public read gives, each written with `BinaryPrimitives.WriteUInt64LittleEndian`.
  - `FinalStateHash_AfterSomeTicks_IsXxHash3OfTheLatestHashTicksStoreHashesInTheTrailsOrder` (three cases:
    a trail that is not full, and one that keeps 2 hash ticks after 4 and after 5 ticks, so the newest
    tick is in the ring's last place and in its first).
  - `FinalStateHash_OfTwoWorldsWithTheSameTrail_IsTheSame`, `FinalStateHash_WhenOneStoresHashDiffers_Differs`.
  - `FinalStateHash_WhenTwoStoresHoldEachOthersValues_Differs`: the two store hashes swapped give another
    number, which a sum or an exclusive-or would not.
  - `FinalStateHash_AfterATickThatIsNoHashTick_IsStillTheLatestHashTicks` (interval 4, ticks 4 and 5).
  - `FinalStateHash_OfAWorldThatHasClosedNoHashTick_FailsSayingSo`,
    `FinalStateHash_OfAWorldWithNoStores_IsTheHashOfNoBytes`,
    `StoreCount_OfAWorldsTrail_IsHowManyStoresEachHashTickHasAnEntryFor`.
- `WorldAllocationTests.FinalStateHash_AfterWarmUp_AllocatesNothing`: 0 bytes over 10,000 calls, every
  call made and answered. Seen red against a mutation (the hashes copied to an array before they are
  hashed): `Expected: 0 But was: 400000`; restored.
- `WorldStateHashesTests` (3 cases) and, in `Economicon.Cli.Tests`, `BenchStateHashesTests` (3 cases) and
  three new `EngineSuiteTests`. Red first against stubs (the fields declared, nothing filling them): 3 and
  6 failed (`Expected: 1707168672598163056 But was: 0`; `Expected: "[{"store":"test:ledger","hash":
  "0x19E1C383FCA7372A"},{"store"..." But was: "null"`; `Expected: String containing "        final state
  hash 0x71EAC338324B7228, stores 2`).
  - `Of_AWorldThatHasRun_GivesItsFinalStateHashAndEveryStoresLatestHashInIdOrder` (the vault registered
    first, a trail of 2 hash ticks after 3 ticks), `Of_AWorldWithNoStores_...`,
    `Of_AWorldThatHasClosedNoHashTick_FailsSayingSo`.
  - `BenchJson_AScenarioThatRunsAWorld_CarriesItsFinalStateHashAndEveryStoresLastHashByItsId`: a world of
    two stores declared through the public API, as a mod's scenario is; `storeHashes` compared as raw
    text, with each hash that of a table built in the test and the final one the package's hash of the two.
  - `Bench_AScenarioThatRunsAWorld_SaysItsFinalStateHashAndHowManyStoresItHad` (the text line) and
    `BenchJson_AScenarioThatRunsNoWorld_CarriesNoStateHashes_AndTheTextReportSaysNothingOfThem`.
  - `Scenarios_ThatRunAWorld_GiveItsStateHashesOnceATickHasRun` (`diag-load` and `schedule-load`),
    `Scenarios_ThatRunAWorld_HaveNoStateHashesToGiveBeforeAPass`, `Scenarios_ThatRunNoWorld_GiveNoStateHashes`.
  - `ScenarioStateHashesTests` (2 cases, `Economicon.Core.Tests`).
- The slow tests of the fixtures the task touched were run: `dotnet test tests/Economicon.Cli.Tests
  --filter "FullyQualifiedName~EngineSuiteTests|FullyQualifiedName~Bench"` gave `Passed: 109`.
  `Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_AndReportsEverySystemWithNoByteAllocated` gained one
  assertion (the new text line); nothing it asserted was removed.

**Speed: `engine:schedule-load` against its stored baseline** (owner's PC, Ryzen 9 9950X3D, Release,
processors 16-31, other lanes and the owner's own use running). Budget: median 22,000 ns, 99th percentile
35,000 ns, maximum 1,000,000 ns. Baseline: 11,500 / 13,700 / 59,700 ns. The command, twice:
`dotnet run -c Release --no-build --project src/Economicon.Cli -- bench engine --json` (after `dotnet build
src/Economicon.Cli -c Release`): exit 0, `"passed": 7, "failed": 0` both times. The scenario's object of
the first run, whole but for its 200 `systems`:

```json
{"scenario":"engine:schedule-load","passes":true,"medianNanoseconds":12600,"percentile99Nanoseconds":14900,
 "maximumNanoseconds":20100,"hitches":0,"allocatedBytes":0,
 "baseline":{"medianNanoseconds":11500,"percentile99Nanoseconds":13700,"maximumNanoseconds":59700},
 "failures":[],
 "againstTheBaseline":["engine:schedule-load: the median of 12600 ns is +9.6 % against its baseline of 11500 ns.",
                       "engine:schedule-load: the 99th percentile of 14900 ns is +8.8 % against its baseline of 13700 ns."],
 "recorded":null,"produced":null,"counts":null,"finalStateHash":"0x2D06800538D394C2","storeHashes":[]}
```

| Run | Report | Median (ns) | 99th percentile (ns) | Maximum (ns) | Hitches | Bytes | Verdict | Suite |
|-----|--------|-------------|----------------------|--------------|---------|-------|---------|-------|
| 1 | JSON | 12,600 | 14,900 | 20,100 | 0 | 0 | passes | 7 passed |
| 2 | JSON | 12,200 | 14,200 | 29,200 | 0 | 0 | passes | 7 passed |
| 3 | text | 13,400 | 19,700 | 527,900 | 0 | 0 | ok | 5 passed, 2 failed |
| 4 | text | 15,800 | 21,200 | 580,300 | 0 | 0 | ok | 1 passed, 6 failed |
| 5 | text | 15,900 | 21,700 | 590,100 | 0 | 0 | ok | 6 passed, 1 failed |

`schedule-load` is within its budget at 0 bytes in all five. Runs 3 to 5 were taken minutes later, when
the PC had become busy: scenarios this goal's last two tasks did not touch failed their own budgets in
them (run 4: `fixed-math` median 2,134,600 ns against 1,355,100, `dmath` 6,487,000 against 4,235,800,
`rng-draws` ten hitches; `diag-load` a 33 ms tick in run 3), and `hash-load` in run 4 (median 3,024,100
ns, maximum 9,773,000 ns, against 1,900,800 and 2,351,300 in run 1). By the epic's rule those are misses
under load, to be measured again on a quieter PC before they count; the full check at finish does that.
The task added nothing to a tick: the final state hash is worked out when it is asked for, and the report
asks once, after the pass.
### Decision: how the store hashes are combined into the final state hash (T8, 2026-12-09)
**Question.** goal.md fixes what goes in ("the store hashes of the last tick combined in the trail's
order"). How are they combined, at 0 bytes, into a number that is the same on every machine?

**Options.**
- (a) **xxHash3, seed 0, over the hashes as eight little-endian bytes each, in the trail's order.** The
  hash the stores already use, so one algorithm and one seed in the engine; the xxHash README says it
  "produces identical hashes on all platforms, including little- and big-endian systems", and its
  specification that "a given variant shall produce exactly the same output, irrespective of the cpu / os
  used". The trail's layout (T7) keeps a hash tick's hashes as one run, so it is one call over memory
  that is already there. The length of the input is part of an xxHash3 hash, so a world with one more
  store gives another number. Order matters, which Boost's documentation states for the ordered kind of
  combining ("when using `boost::hash_combine` the order of the calls matters") and which is what a fixed
  trail order is for.
- (b) **A sum or an exclusive-or of the hashes**, the order-independent kind (Boost's
  `hash_unordered_range`, "such that the order of elements does not affect the final result"): nothing to
  order, but two stores holding each other's values give the same number, and a store's ID is not in its
  hash (T5), so that is a real case here. `FinalStateHash_WhenTwoStoresHoldEachOthersValues_Differs`
  builds it.
- (c) **The store IDs hashed in with the hashes**, as a Git tree does ("each of which is the SHA-1 hash of
  a blob or subtree with its associated mode, type, and filename") and as 0 A.D. feeds its component type
  and entity IDs into the stream (`serializer.NumberI32_Unbounded("component type id", cit->first);`): a
  world whose stores are named differently gives another number. The IDs' bytes would have to be encoded
  on every call or kept beside the trail, and goal.md asks for the store hashes combined, not the IDs.
  Which stores a world has is fixed by its module list, which the design puts in the content fingerprint.
- (d) **One hash stream over every store's bytes**, which is what 0 A.D.'s `ComputeStateHash` does (one
  `CHashSerializer` fed every component's state): every store is hashed again whether written or not, and
  goal.md's *Rejected* rules a whole-world hash out.

**Sources** (fetched in this session through the fetch agent; the quotes are the lines it gave as
verbatim): 0 A.D. `ComponentManagerSerialization.cpp`,
https://raw.githubusercontent.com/0ad/0ad/master/source/simulation2/system/ComponentManagerSerialization.cpp;
Boost.ContainerHash 1.86, https://www.boost.org/doc/libs/1_86_0/libs/container_hash/doc/html/hash.html
(the page was cut at about two thirds; the quotes are from the part read); Pro Git, "Git Objects",
https://git-scm.com/book/en/v2/Git-Internals-Git-Objects; xxHash `README.md`,
https://raw.githubusercontent.com/Cyan4973/xxHash/dev/README.md; xxHash `doc/xxhash_spec.md`,
https://raw.githubusercontent.com/Cyan4973/xxHash/dev/doc/xxhash_spec.md. Experiment: the allocation test
(0 bytes over 10,000 calls; 400,000 with a copy first) and the throwaway look below, where the package
reaches the engine's number from the listed store hashes.

**Chosen:** (a). It is computed when asked for, not at every hash tick: nothing in this goal reads it per
tick, and a tick that stored it would pay for it in every world. A caller that wants it per tick calls it
after `Advance`; it allocates nothing.

### Decision: the report fields for a world's hashes (T8, 2026-12-09)
**Question.** What are the names and shape of the fields `econ bench --json` carries for a scenario that
runs a world, and how does a scenario hand the numbers over?

**Options (shape).**
- (a) `finalStateHash`, a string, and `storeHashes`, an array of `{"store", "hash"}` objects in the
  trail's order. The same shape `systems` has (an array of objects, each naming its system, in run
  order). RFC 8259: "An array is an ordered sequence of zero or more values."
- (b) `storeHashes` as an object keyed by store ID, the shape `counts` has: a lookup by ID with no search.
  RFC 8259: "An object is an unordered collection of zero or more name/value pairs", and "JSON parsing
  libraries have been observed to differ as to whether or not they make the ordering of object members
  visible". The order is the order the final state hash is combined in, so a reader that wants to check
  the final hash from the store hashes needs it; `counts` has no such order to lose.
- (c) One `stateHashes` object holding both: goal.md asks for "report fields of their own", and a reader
  gains nothing from the extra level.

**Options (hand-over).**
- (a) A new `BenchmarkScenario.StateHashes` returning a small Core type, filled by `WorldStateHashes.Of`
  in `Economicon.Sim`: the pattern `Systems` and `WorldSystemTimes.Of` set, one line per world scenario,
  the engine's or a mod's. `Economicon.Core` cannot name `World` (the reference runs the other way).
- (b) The hashes as text in `Produced`, or as numbers in `Counts`: `Produced` is one text and belongs to
  the scenario; `Counts` holds `long`, and a hash is 64 unsigned bits written as hex everywhere else.

**Sources** (fetched in this session through the fetch agent): RFC 8259,
https://www.rfc-editor.org/rfc/rfc8259.txt (sections 1 and 4). In the repo: `ScenarioReport`,
`SystemReport`, `WorldSystemTimes` and T4's record on `counts`.

**Chosen:** shape (a), hand-over (a). Hashes are written as `0x` and 16 uppercase hex digits by one
function (`StoreHashReport.Text`), culture-invariant. A scenario that runs no world carries `null` in
both fields, as it does in `produced`, `counts` and `systems`.
**Speed: this build against the commit before the task** (same PC, by then busier still: single ticks
of 20 to 47 ms in every scenario of both builds). `dotnet run -c Release --no-build --project
src/Economicon.Cli -- bench engine --against 91625ba` (12 pairs a scenario, each pair's order drawn at
random, so load falls on both builds): `7 scenarios: 7 passed, 0 failed.`
`engine:schedule-load: ratio 0.993, interval 0.955 to 1.084 at 961 per mille, base median 14100 ns, head
median 14000 ns, 12 pairs ... bytes 0`. `engine:diag-load: ratio 1.009`. `engine:hash-load: ratio 0.989`.
The other four: 1.006, 1.018, 0.989, 1.070 (`rng-draws`, interval 0.998 to 1.326, which the task does
not touch). In that run six of `schedule-load`'s twelve head runs had one tick over its 1 ms maximum
(the worst 5,748,600 ns), as every scenario of both builds had ticks over its own; the mode reports
those and does not fail on them. They are misses under load by the epic's rule, set against the five
runs above and to be measured again in the full check at finish. `git diff main -- benchmarks/` is the
one line T4 added (`hash-load`'s first baseline); no existing baseline entry changed and nothing was
recorded.

**Looked at, not only tests.**
- `econ bench engine --json` (runs 1 and 2 above): the two world scenarios carry
  `"finalStateHash":"0x2D06800538D394C2","storeHashes":[]`, the five others `null` in both fields. The
  text report (runs 3 to 5) prints under each of the two: `final state hash 0x2D06800538D394C2, stores 0`.
- A throwaway console under git-ignored `tmp/t8/Look/`, public API only, a bank of a vault and a ledger:
  ```
  before any tick: The world has closed no hash tick yet, so it has no state hash: advance it first.
  4 ticks: tick 4, 2 stores
    final state hash 0x1D15C3B9FA539C4C (handed to a report: 0x1D15C3B9FA539C4C; the package over the store hashes below: 0x1D15C3B9FA539C4C)
    a:ledger  0xDCBAA260344B566F
    a:vault  0x426B0599DF483E63
  the same world built again, 4 ticks: tick 4, 2 stores
    final state hash 0x1D15C3B9FA539C4C (...)
  one other value at tick 2, 4 ticks: tick 4, 2 stores
    final state hash 0xB5E88EEF7F835CC1 (handed to a report: 0xB5E88EEF7F835CC1; the package over the store hashes below: 0xB5E88EEF7F835CC1)
    a:ledger  0x1E4FC2913EFEAB33
    a:vault  0x426B0599DF483E63
  interval 3, keeps 2 hash ticks, after tick 5 (latest hash tick 3): tick 6, 2 stores
    final state hash 0x1D15C3B9FA539C4C (...)
    a:ledger  0xDCBAA260344B566F
    a:vault  0x426B0599DF483E63
  the same after tick 6 (a hash tick): tick 7, 2 stores
    final state hash 0x5A8432334A33E7B1 (...)
    a:ledger  0xC806EDAA75857AC9
    a:vault  0x426B0599DF483E63
  a world with no stores, 1 tick: tick 1, 0 stores
    final state hash 0x2D06800538D394C2 (...)
  ```
  The ledger's hashes at ticks 3 and 6 are the ones T7's look printed for those ticks. `(...)` stands
  for the same two numbers repeated: in every line the three agreed.

**Notes for review.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: 4 added lines (`World.FinalStateHash()`,
  `HashTrail.StoreCount`, `WorldStateHashes` and its `Of`), the members items 6 and this task ask for.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: 20 added lines (`BenchmarkScenario.StateHashes`,
  `ScenarioStateHashes`, and `ScenarioStoreHash` with what a record struct declares): how any scenario,
  the engine's or a mod's, hands a world's hashes to the report.
- `econ bench --json`: every scenario object gains `finalStateHash` and `storeHashes` after `systems`.
  No golden file holds the report, and `EconJsonContext` needed no new line.
- `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_...` gained one assertion.
- No settings, golden or baseline file changed.

**Follow-ups noticed.**
- No engine scenario's world has a store, so `econ bench engine` shows a world's store hashes only as an
  empty list; TestMod's store (T9) is the first a real suite can show. T9 decides whether TestMod's
  scenarios run a world and report it.
- The final state hash is not kept per hash tick. M2's replay comparison may want one number per tick;
  the trail's layout would take one more `ulong` per hash tick.
- Three scenarios in `EngineSuite` write a hash as `0x` and 16 hex digits with their own copy of the
  format; `StoreHashReport.Text` could serve them.
- `econ bench --against` carries no state hashes, as it carries neither `produced` nor `counts`.
- CI: the runs of this branch's last pushes were queued or cancelled by the hosted queue at orientation;
  none had failed.

## T9: a mod's own table store and system, and the sibling game repo (2026-12-09)

**What changed.** `origin/main` merged first (one docs commit, `bdeed76`; no code).
- `testmods/TestMod/StockroomModule.cs`: a second module of the stand-in mod, `testmod:stockroom`, with no
  dependency. It registers the table store `testmod:stock` (4 rows, one `long` column) through
  `ModuleBuilder.AddTableStore` and adds the system `testmod:delivery` (`Update`), which declares
  `Writes = [testmod:stock]` and writes the store every third tick, tick 0 first. Built with
  `declaresItsWrite: false` the same system is registered with no declared write: the mistake the access
  check exists for. Public API of `Economicon.Core` and `Economicon.Sim` alone: TestMod's project file is
  unchanged (it already referenced both), and `TestMod_ReferencesTheTwoEngineAssembliesAModSeesAndNoOther`,
  `TestMod_DeclaresAReferenceToEconomiconCoreAndEconomiconSimAlone` and
  `TheEngineAssembliesAModSees_ShowTestModNoInternals` still hold. No project reference was added.
- `tests/Economicon.Cli.Tests/StockroomTests.cs` (the project that already tests TestMod), five tests over a
  world built with `WorldBuilder` from the mod's module alone, the access check on (the default).
- `tests/Economicon.Quality.Tests/EngineSourcesNameNoModTests.cs`: no existing test held "no file under
  `src/` names the mod", so this one does: every file under `src/` outside `bin` and `obj`, any casing of
  `testmod`, with a companion test that the search really reads the engine's sources.
- No engine file changed in this task.

**Evidence.**
- Fast check: `GREEN in 32.4s`. Full check here (`pwsh -NoProfile -File scripts/check.ps1 -Full`, at
  `a59569d`): `[ok] build 23.1s`, `[ok] tests (all) 187.3s`, `[ok] guard scan 3.5s`, `GREEN in 214.0s`.
- Criterion 1 and 2: `World_OfTheModsStockroom_RecordsTheModsStoreInItsHashTrailAtEveryTick` (an entry for
  `testmod:stock` at each of ticks 0 to 6), `..._ChangesTheStoresHashOnTheTicksTheModsSystemWritesAndOnNoOther`
  (the hash differs from the entry before it at ticks 0, 3 and 6 only; tick 0 against the store's hash read
  before any tick), `..._HoldsWhatTheModsSystemWrote` (`[3, 6, 9, 12]` after three deliveries),
  `Advance_OfAWorldWithTheModsStockroom_AfterWarmUp_AllocatesNothing` (0 bytes over 1,000 ticks).
- Criterion 3: `Advance_WhenTheModsSystemWritesItsStoreWithoutDeclaringIt_FailsNamingTheSystemTheStoreAndTheWrite`:
  `StoreAccessException`, the type and the message parts `WorldStoreAccessTests` asserts for an engine
  system. The message, from the look below: `System 'testmod:delivery' writes store 'testmod:stock' without
  declaring it: a system names every store it reads or writes when it is declared.`
- Criterion 4: `EngineSources_NameTheStandInModNowhere`, `EngineSources_OfTheTableStore_AreAmongTheLinesSearched`.
- **Seen red.** With the delivery made every tick: the hash test failed (`Expected: 3 But was: 1`, the
  ticks that changed) and the values test (`Expected: 3 But was: 7`). With the declared write and the
  undeclared one swapped: all five failed, the access test with `Expected:
  <Economicon.Sim.StoreAccessException> But was: null`. With a file `src/Economicon.Sim/Probe.md` holding "A
  note that names TestMod.": `Expected: <empty> But was: < "Economicon.Sim\Probe.md: A note that names
  TestMod." >`. Each probe was removed again.

**Looked at, not only tests.** A throwaway console under git-ignored `tmp/t9/Look/`, referencing TestMod,
public API only:
```
before any tick: testmod:stock rows 4 hash 0x426B0599DF483E63 crates [0, 0, 0, 0]
trail: tick 0 testmod:stock 0xE656B0945E1AAEEE crates [1, 2, 3, 4] hashed 2 times
trail: tick 1 testmod:stock 0xE656B0945E1AAEEE crates [1, 2, 3, 4] hashed 3 times
trail: tick 2 testmod:stock 0xE656B0945E1AAEEE crates [1, 2, 3, 4] hashed 4 times
trail: tick 3 testmod:stock 0xA55E1070C7483167 crates [2, 4, 6, 8] hashed 5 times
trail: tick 4 testmod:stock 0xA55E1070C7483167 crates [2, 4, 6, 8] hashed 6 times
trail: tick 5 testmod:stock 0xA55E1070C7483167 crates [2, 4, 6, 8] hashed 7 times
trail: tick 6 testmod:stock 0xAA1D0101B8A6BE2B crates [3, 6, 9, 12] hashed 8 times
report: final 0x9FE19BA88CABC43A; testmod:stock 0xAA1D0101B8A6BE2B
undeclared write: StoreAccessException: System 'testmod:delivery' writes store 'testmod:stock' without declaring it: a system names every store it reads or writes when it is declared.
```
The `report:` line is `WorldStateHashes.Of(world)`, what a mod's bench scenario hands `econ bench --json`.
The store is hashed again at every tick, though its hash stands still on five of the seven: its system
declared the write and ran (design section 6, T6's record marks from declared writes, not from values).
The unwritten hash equals the one T8's look printed for a 4-row, one-column store under another ID: a
store's ID is not in its hash (T5).

**The game repo's gate against this worktree.** `../tradegame-game` on `main` at `89dfc51`,
`git status --porcelain` empty before. With the environment variable `EngineRoot` set to this worktree's
path with its trailing slash and the working directory in that repo, `pwsh -NoProfile -File
scripts/check.ps1 -Full`: `[ok] build 8.0s`, `[ok] tests (all) 2.4s`, `[ok] guard scan 0.2s`, `GREEN in
10.6s`, exit 0; `git status --porcelain` empty after, no file changed and no commit there. That it was
this worktree's engine: the game's `src/Game/bin/Release/net10.0/Economicon.Core.dll` and this worktree's
`src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` are both MD5
`B841C9829C19A060F8661682ACE1BFE6`; the main checkout's is `953D2B473BE81033161B1BF000B85640`. The game
references `Economicon.Core` alone, so its gate builds none of `Economicon.Sim`. Side effect, as earlier
goals recorded: that repo's git-ignored `bin/Release` now holds an engine built from this worktree until
its next build.

**The full gate's time, before and after the goal** (this PC, other lanes running both times):
- Before: `origin/main` at `bdeed76` in a scratch worktree under `tmp/t9/` (removed afterwards):
  `[ok] build 25.9s`, `[ok] tests (all) 168.1s`, `GREEN in 194.8s`. This task's own test builds ran beside
  it. That `main` already holds `m1-world-schedule` and the analyzers, so it is the gate without this
  goal, not the gate of the day the goal started.
- After: this branch at `a59569d`: `[ok] build 23.1s`, `[ok] tests (all) 187.3s`, `GREEN in 214.0s`.
- About 19 s more of tests, on a machine whose load differed between the two runs.

**`m1-determinism-analyzers` is on `main`** (its `work/` folder has a `summary.md` there) and was already
in this branch before this task. `Economicon.Sim` and TestMod are tier L projects and build clean under
its six rules (ECON0100 to ECON0105) in the Debug and Release builds above. No suppression: no `#pragma
warning`, `[SuppressMessage]` or `NoWarn` in either project (searched), and nothing for the rules in
`quality/` or `.editorconfig`. That the rules really run there: a probe file with `internal static double
Half(double whole) => whole / 2;` put in each project in turn failed each build with `error ECON0100: The
return type of 'Half' is a double, which tier L state must not be ...` (three errors a project); both
probes were removed and the builds are clean again.

**Decisions.** One assumption, A24 in questions.md: the store lives in a module of its own beside the
workshop's, and the undeclared write is the same system registered without its declaration. No mechanism
was chosen in this task (the module, store, system and check are T5 to T7's), so there is no decision
record.

**Notes for review.** This task added none: no settings, public API, golden or baseline file changed, and
no test was removed or renamed. The four notes the check prints are T1's to T8's, each with its reason in
its own entry.

**Follow-ups noticed.**
- No TestMod bench scenario runs a world, so `econ bench --json` still shows a store's hash only for
  scenarios with no store (T8's follow-up). A scenario over the stockroom's world would show
  `testmod:stock` there; it needs a budget and a place in the mod's suite, and no *Done when* item asks
  for it.
- `../tradegame-game`'s `Directory.Packages.props` imports the main checkout's `quality/Packages.props`
  whatever `EngineRoot` says, and its `scripts/check.ps1` runs the main checkout's script. Harmless today
  (the game references `Economicon.Core` alone); once a game references `Economicon.Sim`, a gate run
  against a worktree whose package list differs from `main`'s will not see that worktree's versions.
- A module cannot reach a store another module registered (goal.md leaves that out); the stand-in's
  undeclared writer is therefore a system of the module that owns the store.
- CI: at the end of this task the run for `a59569d` was still queued by the hosted queue; the three before
  it were cancelled by the queue, none failed. `finish-goal` confirms the four jobs.

## Adversary round 1 (finish, 2026-12-09)

Reviewed at `ca599e6`. Before it ran: all nine tasks passing, `check.ps1 -Full` here `GREEN in 211.1s`
(build 30.1s, tests (all) 179.2s, guard scan 1.8s) with the four known notes. The adversary's own run in its
worktree: `GREEN in 291.0s`. CI run 48360432201 on `ca599e6` finished with success while the review ran.

**Verdict: FIX FIRST**, one finding.

1. **[untested] `src/Economicon.Sim/SystemStoreAccess.cs`, `Grant`.** A store a system names in both
   `Reads` and `Writes` is the system's to write (the public summary of `SystemDeclaration.Writes`, A15, and
   the comment in `Grant`), and no test holds it. Surviving mutation: with the two loops in `Grant` swapped
   (writes granted before reads), `tests/Economicon.Sim.Tests` stayed at 215 passed and the fast gate stayed
   green. Checked here: no test in `tests/Economicon.Sim.Tests` passes the same store to `reads:` and
   `writes:`. The adversary's probe, which fails on the mutation and passes on the real code:

   ```csharp
   [Test]
   public void Advance_WhenASystemDeclaredAStoreBothToReadAndToWrite_MayWriteIt()
   {
       using var host = new WorldHost();
       var module = new StoresModule("a:bank", ["a:ledger"], stores =>
       [
           StoresModule.System(
               "a:posting",
               _ => stores[0].Write<long>(StoresModule.Column)[0]++,
               reads: ["a:ledger"],
               writes: ["a:ledger"]),
       ]);
       var world = host.Build([module]);

       world.Advance();

       Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(1));
   }
   ```

   **Agreed; task T10.** Item 5's declared reads and writes are the goal's own use, and a mod that reads and
   writes one store will name it in both lists. The code is right today, so T10 adds the test and shows it
   red on the swap; no change under `src/` is expected.

**Notes (none blocks).** One fixed here, the rest are follow-ups for the summary.
- Recorded here (it had no entry): `src/Economicon.Cli/BenchOptions.cs` is the option parsing moved out of
  `BenchCommand.cs`; the adversary read it as unchanged in behaviour. It is not on `main` and no task
  commit touches it: it first appears in the merge of `origin/main` (commit 5650230, the one T5 names),
  so it was made while that merge was resolved, where this lane's and `m1-world-schedule`'s changes to
  `BenchCommand.cs` met. Why it was split out was not written down at the time. For the summary's Details.
- For the summary's owner lines: inside a world the skip follows declared writes, not values (TestMod's
  stockroom is hashed on all 7 ticks though its values change on 3), so say "data no step changes", not
  "data that has not changed". goal.md's own summary line is the owner's file and stays as approved.
- Follow-up: no engine or TestMod scenario's world registers a store, so a real `econ bench --json` shows
  `"storeHashes": []`, and the trail is readable from code only until M2's `inspect` (T8's and T9's
  follow-ups; goal.md chose no new verb).
- Follow-up: `storeHashes` in `econ bench --json` has no limit or paging (as `systems` already has none).
- Follow-up: a system may declare reads or writes on a store another module registered; a declared write
  then marks that store written every tick and defeats its skip. goal.md leaves cross-module access out
  rather than forbidding it. This corrects T9's follow-up line "a module cannot reach a store another
  module registered": it cannot get the `TableStore` object, but its systems' declarations do resolve.
- Follow-up: `ModuleBuilder.AddTableStore` accepts the default `NamespacedId` and an ID whose pack differs
  from the registering module's (as `AddSystem` does; T2's follow-up).
- Follow-up: the big-endian refusal has no test (A10 gives the reason).
- Follow-up: `IStateStore` has no column count, and `HashCount` is an unbounded `long` (recorded earlier).
- Scale numbers from the adversary (Release, busy PC, 0 bytes per tick throughout): `hash-load`'s shape at
  1M rows median 1.83 ms / p99 2.19 / max 2.27; 4M 10.99 / 12.92 / 13.15; 8M 24.15 / 50.08 / 55.11. A world
  of 64-row stores, half written each tick: 16 stores 1.6 us median, 64 stores 5.9 us, 256 stores 23.6 us.

**Probes that held** (the adversary's, summarised): ring wrap at capacities 1 to 16; interval 1000; module
order reversed gives the same final state hash; 0-column and 0-row stores; a host hashing a store between
ticks leaves the trail unchanged; two worlds on two threads match a one-thread run; a NativeAOT publish of
`econ` with no warning and the same `hash-load` hash (`0xDB34E59C3CEE6BE5`) and final state hash as the JIT
build; `econ bench engine --json` three times with `hash-load` and `schedule-load` in budget at 0 bytes
(one of the three runs missed `diag-load` and `fixed-math` on single ticks of 13.9 ms and 15.8 ms, which
this goal does not touch: a miss under load by the epic's rule); six mutations killed by the suite; no
process file, budget constant, existing baseline or test removed.

**Risks it named.** The Linux and macOS jobs on the head were unconfirmed when it reported (since green:
run 48360432201). `hash-load`'s first baseline was recorded on a busy PC; re-recording it in a quiet window
is the owner's and goes under the summary's *Before you merge*. It did not re-run `../tradegame-game`'s
gate; T9's record stands for that half of item 8.

**Next.** One round is recorded, so this session ends without a summary. T10 is done by `work-task`, then
`finish-goal` runs again (round 2 re-checks only the finding above).

## T10: a store named in both lists is the system's to write (2026-12-09)

Adversary round 1's one finding. Added the adversary's probe to `tests/Economicon.Sim.Tests/WorldStoreAccessTests.cs`
as `Advance_WhenASystemDeclaredAStoreBothToReadAndToWrite_MayWriteIt`: a world with the access check on
(`WorldHost`'s default), one system naming `a:ledger` in both `reads:` and `writes:`, one `Advance`, and the
system's increment is read back as 1. Commit `2098888`. No change under `src/`: the code was right.

**Red on the mutation, green without it.** With the two loops in `SystemStoreAccess.Grant` swapped (writes
granted first, reads after, so the read grant overwrites the write grant), `dotnet test tests/Economicon.Sim.Tests`:

```
  Failed Advance_WhenASystemDeclaredAStoreBothToReadAndToWrite_MayWriteIt [23 ms]
  Error Message:
   Economicon.Sim.StoreAccessException : System 'a:posting' writes store 'a:ledger', which it declared only to read.
Failed!  - Failed:     1, Passed:   215, Skipped:     0, Total:   216, Duration: 113 ms - Economicon.Sim.Tests.dll (net10.0)
```

The swap was reverted with `git checkout -- src/Economicon.Sim/SystemStoreAccess.cs` and never committed
(`git status` then showed only the test file changed). On the real code:
`Passed!  - Failed:     0, Passed:   216, Skipped:     0, Total:   216`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 10.6s` (build 2.7s, tests (fast) 6.3s,
guard scan 1.6s), the same four notes as before (the package line and settings file, and the two declared
public API files; reasons under T1 to T8). This task adds no note.

**Looked at.** Nothing new to see through `econ`: the task adds a test and no behaviour. The exception text
above is what a mod author would get from the mutated engine, and the passing test is the look at the real one.

**Decisions.** None; the test is the adversary's probe with the file's own constants.

**Follow-ups.** None new.

**Next.** Every task passes; `finish-goal` runs again (round 2 re-checks only this finding).

## Adversary round 2 (finish, 2026-12-09)

Reviewed at `9b40de7`. Before it ran: all ten tasks passing. `check.ps1 -Full` here, started at `30e78f1`
(the head but for the status line): `GREEN in 206.8s` (build 17.0s, tests (all) 183.0s, guard scan 6.7s),
with the same four notes. The adversary's own runs in its worktree at `9b40de7`: `-Full` `GREEN in 179.0s`,
the fast gate `GREEN in 50.8s`.

**Verdict: SHIP.** Round 1's one finding is resolved.

1. **[untested] `SystemStoreAccess.Grant`: resolved.** The adversary applied the swap again in its own
   worktree (writes granted before reads): `dotnet test tests/Economicon.Sim.Tests` gave `Failed: 1, Passed:
   215, Total: 216`, the one failure being `Advance_WhenASystemDeclaredAStoreBothToReadAndToWrite_MayWriteIt`
   with `StoreAccessException : System 'a:posting' writes store 'a:ledger', which it declared only to read.`,
   thrown on the live path (`TableStore.Write<T>` inside `World.Advance`, the check on by `WorldHost`'s
   default). Reverted: 216 passed. `git diff ca599e6..9b40de7 --stat` is four files: the test file (+21,
   nothing removed, no existing test touched) and this goal's `plan.json`, `progress.md` and `status.md`.
   Nothing under `src/`, no process file, budget, baseline, golden or declared public API file.

**Notes (none blocks, none needs a change).** `status.md` meets the owner-layer rules. The summary was not
written yet when it reviewed (this session writes it). It spot-checked two of round 1's follow-up
dispositions (`storeHashes` with no paging; cross-module declarations) against the code and found them right.

**Risks it named.** CI on the head was not confirmed by it (this session waits for it before the summary).
`hash-load`'s first baseline was recorded on a busy PC; re-recording it in a quiet window is the owner's and
goes under the summary's *Before you merge*. It did not re-run `../tradegame-game`'s gate; T9's record stands.

**Disagreements.** None.
