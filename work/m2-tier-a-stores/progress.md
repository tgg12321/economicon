# Progress

## 2026-12-16 — Planned 10 tasks

Ten tasks, over the usual eight, because the goal's eight *Done when* items each hold behavior in a different
part of the engine and none of them collapses into another: the two storage kinds (T2, T3) are separate code
with separate byte forms, and the world read, the field image, the printing and refusals, the saves, the tier A
module and mod, and the cost budget (T5 to T10) each touch a different assembly and a different set of tests.
The small items were folded in where they belong rather than given their own task: the special-value and
snapshot round trips sit together in T4; the assertion and publication refusals ride with the printing in T7;
the bench measurement and the first baseline ride with the allocation tests in T10.

T1 is a spike of its own, which the planning rules allow only when the risk could stop the goal. It is exactly
that here: goal.md's *Approach* step 1 calls for the experiment first and says to stop and park if either half
fails, and *Risks and unknowns* names the float rule in tier L engine code as the top risk. T1 keeps nothing in
`src/`; it answers three questions the later tasks build on (holding decimal bits in a tier L assembly, tier A
arithmetic repeating across runs and thread counts, and which untiered assembly the formatting and colour
arithmetic will live in).

**The three `[waits]` goals are already on `main`.** goal.md's *Dependencies* text was written before they
landed. Checked this session: `m2-multi-peer-checks` finished at `b74a253e`, `m2-queries-watches` at
`22d6d6e3`, `m2-saves` at `cef2a311`, and this branch sits exactly at `origin/main` (`5e3982d7`), with
`git merge-base --is-ancestor HEAD origin/main` true. So goal.md's blocking rule is satisfied for every item,
no task carries a `blocked_by`, and the session-start refusal (T5), the `econ inspect` printing (T7) and the
saves and migration (T8) are planned as ordinary tasks.

Files outside `src/` and `tests/` the tasks will change, each named in the task with its reason to be written
here when it happens: a project's public API file (T5), a new table byte-form golden (T2), the report.json
golden and format doc (T5), the field image golden and format doc (T6), the state query format doc (T7), and
`benchmarks/baselines.jsonl` only if T10 adds a bench scenario. No task needs a process file.

No questions parked; nothing in the goal is left to the owner that he has not already answered (the decimal
math question went to its own goal on 2026-12-14).

## 2026-12-16 — T1: Prove tier A arithmetic repeats and that tier L can hold decimal bits

A spike. Nothing is kept in `src/`: the throwaway code built here is deleted in this same session and is not
committed. Both halves passed, so the goal continues; nothing is parked for the owner.

### Decision: how the engine holds, copies and hashes decimal values inside a tier L assembly (T1, 2026-12-16)

**The question.** `Economicon.Sim` and `Economicon.Core` are tier L (`<EconomiconSimTier>L</EconomiconSimTier>`),
where ECON0100 (`FloatingPointInTierLAnalyzer`) is an error on any *source mention* of `float`, `double` or
`Half`: a declaration, a cast, a literal, a type argument, `typeof(double)`, an array creation, or a struct
holding one. Its only exception is an explicit conversion operator out to a floating-point type. The rule may
not be suppressed or loosened (goal.md, *Owner decides*). So a tier L table store has to allocate a column, hand
it out as typed memory, say which type it holds and hash its bytes without naming the two banned types.

**Options.**

- **A — type-code dispatch over `Array.CreateInstance` plus raw byte spans.** The column stays a typed array,
  made by reflection from a `Type` resolved from the column's code, with `MemoryMarshal.GetArrayDataReference`
  giving the bytes. Nothing names a float, so ECON0100 is clean. *Measured: this does not build.*
  `dotnet build src/Economicon.Sim` fails with `error IL3050: Using member
  'System.Array.CreateInstance(System.Type, System.Int32)' which has 'RequiresDynamicCodeAttribute' can break
  functionality when AOT compiling`, because `quality/Economicon.props:14` sets `IsAotCompatible=true`
  repo-wide, making the AOT analyzer an error. Ruled out by the repo's own rules, not by taste.
- **B — one `byte[]` per column, handed out reinterpreted, with the type code read off `T`.** A column is a
  flat `byte[]` of `rows * width`; callers get `MemoryMarshal.Cast<byte, T>(bytes.AsSpan())`; the engine names
  the column's type with a code of its own derived from the caller's `T` by
  `(Type.GetTypeCode(typeof(T)), Unsafe.SizeOf<T>())`, guarded by `!typeof(T).IsEnum` because
  `Type.GetTypeCode` of an enum reports its underlying type. No floating-point type is written anywhere, no
  reflection is used, and the column block *is* the array, so `WriteBytes`, `Hash` and `MutableBlock` lose
  their per-type casts and a new column type costs no new case. *Measured: builds clean, no ECON0100, no
  AOT or trim diagnostic, fast check green.*
- **C — a generic `new T[rowCount]` column factory.** Also clean in tier L and also AOT-safe. *Ruled out by
  where the code has to run:* `TableStore.ReadBack.cs:219` rebuilds a store from bytes, where only the
  per-column type **codes** exist, never a `T`. A generic factory cannot be reached from there, so this option
  still needs A's reflection on the read-back path and collapses into it.
- **D — carry the bits in an existing whole-number column type** (a `long` column a game reinterprets). Clean
  under ECON0100 too, since nothing names a float. Ruled out because the engine then cannot know a column is
  decimal, which is exactly what four later tasks need: the single-machine read and construction refusal (T5),
  the field image's drawable type (T6), exact printing and the tool refusals (T7), and the save's column types
  (T8). It also pushes the reinterpretation into every game and mod.

**Sources.** The analyzer's own source, read this session:
`src/Economicon.Analyzers/FloatingPointInTierLAnalyzer.cs` with `FloatingPointInSource.cs` and
`FloatingPointType.cs` (the `_ when this.SymbolOf(expression) is ITypeSymbol` branch is what makes
`typeof(double)` a report). The AOT setting: `quality/Economicon.props:14`. The read-back constraint:
`src/Economicon.Sim/TableStore.ReadBack.cs:219` and `TableStore.cs` (`NewColumn`, `CodeOf`, `MutableBlock`,
`Column<T>`). The rest is the two experiments below; no link is cited from memory.

**Chosen: B.** It is the only option that builds under this repo's AOT setting, reaches the read-back path
where only codes exist, and lets the engine answer "is this column decimal" for T5 to T8. The cost is that a
column's typed view comes from a reinterpret rather than a typed array, which is what `Read<T>`/`Write<T>`
already give callers today, so no public shape changes.

### Experiment 1 — the chosen mechanism compiled inside `Economicon.Sim` (tier L)

A throwaway `internal static class T1SpikeHolding` in `src/Economicon.Sim/T1SpikeHolding.cs` implemented B
(`NewColumn`, `Column<T>`, `CodeOf<T>`, `WidthOfCode`, `HoldCopyAndHash<T>`), with a throwaway NUnit fixture in
`tests/Economicon.Sim.Tests/T1SpikeHoldingTests.cs`. No suppression anywhere, no analyzer configuration
touched, no rule changed. The fast check with that code in the assembly:

```
[ok] build                 27.7s
[ok] tests (fast)          22.3s
[ok] guard scan             2.3s
green in 52.3s
```

No ECON0100 report. `dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~T1Spike"` gave
`Passed! Failed: 0, Passed: 2, Skipped: 0, Total: 2`:

- `ATierLColumnHoldsDoubleBitsUnchanged` — `0`, `-0`, quiet NaN, a NaN with payload `0x7FF8_0000_DEAD_BEEF`,
  signalling `0xFFF0_0000_0000_0001`, both infinities, `Epsilon` (subnormal) and `MaxValue`, and the 32-bit
  equivalents, round-trip bit for bit through the tier L `byte[]` column.
- `TheEngineNamesTheColumnTypesWithoutNamingThem` — the tier L code returns its own code and width for 64-bit
  decimal, 32-bit decimal, 64-bit whole and 32-bit whole columns, and refuses an enum.

An earlier step of the same experiment is what produced the IL3050 above, and a second throwaway file tried two
code-to-type inverses (`Type.GetType("System.Double", throwOnError: false)` and the generic `CodeOf<T>`): both
compile clean in tier L with no trim or AOT warning, so the inverse needed by `ReadBack` has a clean form
either way. B needs no `Type` at all.

### Experiment 2 — tier A arithmetic repeats across runs and thread counts

`tmp/t1-spike/` (throwaway, deleted): a tier A project (`<EconomiconSimTier>A</EconomiconSimTier>`, referencing
`Economicon.Core`) with a `ChunkJob` doing 16 steps of Newton-style relaxation per cell over 1,048,576 cells in
`double` and in `float`, and an untiered runner that hashes the result bits with xxHash3 seed 0. Each
configuration builds a fresh `JobScheduler(threads)`; the work is element-wise, so chunking cannot reorder a
result. Two separate processes per build, so the hashes also cover process start.

JIT (`dotnet build -c Release`), both processes identical:

```
runtime=.NET 10.0.16 arch=X64 aot=False cores=16
threads=1 run=1 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
threads=1 run=2 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
threads=8 run=1 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
threads=8 run=2 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
specials double=0x2E5FEA6E0DEAF172 float=0x98F26D9FBC537B4B
```

NativeAOT, the build games ship as (`dotnet publish -c Release -r win-x64 -p:PublishAot=true`), both processes
identical and **equal to the JIT hashes, every line**:

```
runtime=.NET 10.0.16 arch=X64 aot=True cores=16
threads=1 run=1 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
threads=1 run=2 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
threads=8 run=1 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
threads=8 run=2 double=0x37976338B7276CE1 float=0xC5D03FCF0F7B03AA
specials double=0x2E5FEA6E0DEAF172 float=0x98F26D9FBC537B4B
```

Tier A's promise is only "the same result across runs, thread counts and record/replay on the same binary and
CPU family", which the JIT table alone satisfies. The AOT agreement is recorded as a fact, not a gate: it is
one machine, one architecture and this .NET version, and nothing in this goal asserts it. T9's determinism
tests hold the tier A promise, not this.

### Where the decimal text and the field image's colour arithmetic will live (T6, T7)

Measured this session. `NumberText`, `FieldRamp`, `FieldRasterizer`, `FieldElementType` and `FieldImageJson`
are all in `src/Economicon.Core`, which is tier L and today references **no other project**. `GridStoreImage`
is in `src/Economicon.Sim`, also tier L. So neither the exact decimal text of T7 nor the value-space arithmetic
behind the colour scale of T6 — both of which must divide and compare in the value's own space — can be written
where its callers sit.

The untiered assemblies that exist are `Cli`, `Render`, `Platform`, `Testing`, `Net`, `UI` and `Analyzers`.
`Render` and `UI` pull in `Platform` (SDL), so a tier L assembly cannot reference them; `Cli` already
references everything and is the top of the graph; `Net` is persistence-facing. None is a home for engine
arithmetic that `Core` must call.

**The answer T6 and T7 will build on:** a new, small untiered assembly (no `<EconomiconSimTier>`), holding only
the decimal-value helpers — exact text for a decimal value, and the ramp's value-space arithmetic — referenced
by `Economicon.Core`. What that costs `Economicon.Core`: its first project reference ever, so `Core` stops
being a leaf and the new assembly must itself reference nothing; and because no sim tier covers it, no analyzer
guards what goes in, so it stays deliberately tiny and every addition to it is a reviewed decision. The
alternative — giving these helpers to `Cli` and leaving `Core` without them — was rejected because
`GridStoreImage` and the state-query printing both run below `Cli` and a game must reach them without a CLI.
T6 and T7 will name the assembly and record it; the reference direction and the no-tier decision are settled
here.

### Follow-up noticed

`TableStore.ColumnTypeAt` returns a `Type`, so every caller compares with `typeof(...)`
(`ScenarioAssertions.cs:137`, `GridStoreImage.cs:68`, `StoredFields.cs:18`, `Watches.cs:186`,
`WorldPublications.cs:154`, `WorldStateJson.cs:357`). A tier L caller cannot write `typeof(double)`, so T2 will
have to expose the column's identity as a code or kind alongside `ColumnTypeAt` rather than ask tier L callers
to compare types. Not a new task: T2's own acceptance covers how the byte form and the API mark a column's
type.

## 2026-12-16 — T2: decimal and narrow whole-number columns

A table store column now holds an IEEE 754 binary64 or binary32 value and `int`, `uint`, `short`, `ushort`,
`sbyte` and `byte` beside `long`, `Fixed64` and `ContentRef`, plain and grid-shaped alike, through the same
`Read<T>`/`Write<T>`. A column is a `byte[]` reinterpreted at its own width with `MemoryMarshal.Cast` (T1's
option B), so a new column type costs no new array type and no reflection; the per-type `MemoryMarshal.AsBytes`
casts in `MutableBlock` collapsed to returning the block itself. `Read<T>` still refuses a wrong `T`, now for a
sharper reason: bytes read as any type of the same width, which would hand a fractional column out as whole
numbers or a signed one as unsigned.

The construction refusal names every type a column may hold, built from the code table itself
(`TheTypesAColumnHolds`), so it can never drift from what `CodeOf` accepts. `TableStore.cs` passed the
400-line guard limit, so the code table, `CodeOf`, `WidthOf`, `TypeOf` and `TheTypesAColumnHolds` moved to a
third partial, `TableStore.ColumnTypes.cs` — one responsibility: what a column may hold and how wide it is.

### Decision: how the byte form marks each column's type and width (T2, 2026-12-16)

**Options:**
- *A widened type code table, one byte per column (chosen).* The header already holds one type code per column
  at offset 16; codes 1 to 3 are `long`, `Fixed64` and `ContentRef`. Adding codes 4 to 11 spends no new byte,
  leaves codes 1 to 3 and therefore every existing table's bytes and hash untouched, and makes the code say
  both what a column holds and how long its block is (width is a pure function of the code, `WidthOf`). Cost: a
  code is the form's forever, so the order of codes 4 to 11 is fixed by this task.
- *A parallel width table beside the codes.* A second byte (or two) per column holding the width. Spends one
  more byte per column in every table, including the lockstep tables that need none, so a table of today's
  three types would no longer write the bytes it used to — the goal forbids that. It also makes code and width
  independently wrong: nothing stops a header naming binary64 with a width of 4, so reading would need a
  consistency check the widened table cannot fail.
- *A per-column flags byte (type in the low bits, width in the high bits).* Same byte cost as the chosen
  option, but it splits one fact across two fields of one byte and leaves the same inconsistency to check.
  Nothing today needs a width the type does not imply.

**Blocks are packed, no padding between them.** The header is still padded to a multiple of 8 (`BlockAlignment`),
so the first block starts where a widest-type value wants to be, but a 2-byte column's block is followed
straight away by the next column's. Nothing maps a block in place out of the form: `WriteBytes` copies out and
`ReadRowsOfBytes` copies in, and in memory each column is its own array, which the runtime aligns. Padding
between blocks would buy no read and would put bytes in the hash that mean nothing.

**Sources and evidence:** the repo's own form (`TableStore.cs` remarks, `tests/Economicon.Sim.Tests/
TableStoreByteFormTests.cs`, whose hand-laid bytes and hash `0x9B5BFBB9D00BCE89` are the committed proof that
today's tables are untouched — unedited and passing); T1's own spike for `MemoryMarshal.Cast` over a
`byte[]`'s span, which measured identical hashes for binary64 and binary32 columns across runs, 1 and 8
threads, JIT and NativeAOT (no source opened for it in this session; the numbers are T1's entry above). `Type.GetTypeCode` matches the IEEE 754 types without naming
them, which is what lets this live in tier L (`TypeCode.Double` is an enum member, so ECON0100 is silent);
enums are refused before it, because `GetTypeCode` gives an enum the code of the whole number under it.

**Chosen:** the widened code table with packed blocks.

### Boundary: a column's bytes, not its rows

The per-column cap moved from `Array.MaxLength` rows to `Array.MaxLength` bytes, since a 4-byte column fits
twice the rows an 8-byte one does. `NewColumn` refuses with the row count, the width, the bytes that column
would be and the limit (`Construct_WithMoreRowsThanOneColumnsBytesFitIn_IsRefusedNamingTheRows`).

`OfTheFormIn` counts the rows these bytes hold by dividing, not by multiplying the row count by the row width:
crafted bytes can name enough wide columns and enough rows for that product to overflow a `long` and land on
the form's length by chance. (The old two-comparison guard did the same job for one fixed width; the first
version of this change dropped it, and reading the diff found it.) The overflow half of the guard needs a
header naming over 500 million columns, so an input that reaches it is over 500 MB; the ordinary quotient
mismatch is reached by a 48-byte input and is tested by T11.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 49.4s (build, fast tests, guard scan).
- `dotnet test tests/Economicon.Sim.Tests`: 1062 passed, 0 failed.
- New: `tests/Economicon.Sim.Tests/TableStoreColumnTypeTests.cs`, 24 cases — every type read and written
  (`ReadAndWrite_AColumnOfEveryTypeAColumnHolds_KeepEveryValueWritten`), a column read as another type of the
  same width refused (`Read_AColumnAsAnotherTypeOfTheSameWidth_IsRefusedNamingBothTypes`), the refusal naming
  all eleven types, an enum of a held type refused, the byte form of a narrow column beside a wide one
  asserted byte for byte, the form read back and `OfTheFormIn` round-tripped, a bad type code refused, and
  page reads asking for each column's row at its own width
  (`ReadRowsOfBytes_OneRowOfATableOfEveryColumnType_AsksForEachColumnsRowAtItsOwnWidth`).
- `TableStoreByteFormTests` (today's bytes and hash) and every snapshot, hash-trail and determinism test pass
  unedited.

### Notes for review

- `tests/Economicon.Sim.Tests/TableStore.EveryColumnType.Bytes.verified.txt` (new golden): freezes the 132
  bytes of a table of one column of each of the eleven types — the acceptance item asks for it, and it is the
  only test that would catch a reordering of codes 4 to 11. Its bytes were checked by hand against the
  layout before they were committed (header 32, then blocks of 16, 16, 16, 16, 8, 8, 8, 4, 4, 2, 2).
- Two tests changed because T2 changes the behavior they asserted: `TableStoreTests.
  Constructor_AColumnOfATypeOffTheList_ThrowsNamingTheTypeAndTheStore` and `WorldStoreTests.
  Build_WithATableStoreOfAColumnTypeNotOnTheList_FailsNamingTheModuleTheStoreAndTheType` named `int` and
  `double` as types off the list; they now name `ulong`, `decimal` and `string`, which still are.

### Looked at

`econ run scenarios/core-load.json --snapshot` then `econ inspect <snapshot> --json`: all six stores of the
load scenario still restore and report (`engine:core-load-total` 32 bytes, `0x67F53076C540C78A`), and
`econ inspect <snapshot> engine:core-load-field --json --limit 3` prints its `Fixed64` column as before — the
whole snapshot path now runs through the per-column width code and today's worlds are unchanged by it. A
decimal column cannot be looked at from the CLI yet: no engine module declares one (T5 registers tier A
stores) and the printer calls a decimal column a whole number (T7's first acceptance item).

### Follow-ups noticed

- T1's follow-up (a code or kind beside `ColumnTypeAt` for tier L callers) turned out not to be needed: a
  tier L caller asks `Type.GetTypeCode(store.ColumnTypeAt(c))` and compares `TypeCode.Double`, naming no
  banned type, exactly as `CodeOf` does. No public API changed in T2.
- `StoredFields.KindOf` still falls through to `WholeNumber` for a binary64 column and `GridStoreImage.
  DrawableTypeOf` still refuses one; T7 and T6 own those.

## 2026-12-16 — T3: decimal fields in a component

An entity component now holds an IEEE 754 binary64 or binary32 value, alone or as a field of a sequential
struct with no padding, under the layout rules it always had: declared order, no gap, every byte set by the
value. `ComponentLayout.BytesOf` matches the two through `Type.GetTypeCode`, the way `TableStore.CodeOf` does
(T2), because `Economicon.Sim` is tier L and may not name them (ECON0100). An enum is now refused inside
`BytesOf` and the enum check moved above it in `WhyNotHeld`: `GetTypeCode` gives an enum the code of the whole
number under it, so matching by code without that would have let an enum in as the number it is built on. A
binary32 field widens by zero, not by sign (`Signed` is unchanged, which is what makes it so): the four bytes
are the value's own, sign bit and all, and sign-widening would carry that bit into the bytes above and hand
back another number.

The field refusal now names every type a field may hold from one place (`TheTypesAFieldHolds`), so a caller
whose struct holds the wrong thing reads what to write instead.

Chose a plain list in `TheTypesAFieldHolds` over deriving it from `BytesOf`: a component has no type-code
table of its own to derive from (unlike `TableStore`, where the codes are the byte form's), and a test pins
the message against every type a field holds, so the two cannot drift unseen.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 63.5s (build, fast tests, guard scan). One run before it
  went red on `NoTestFileButTheSampleDataPacksOwn_NamesOne` taking 3.4s of its 3s limit - a Cli test this task
  does not touch, green on the two runs around it; the PC was building at the time.
- `dotnet test tests/Economicon.Sim.Tests --filter "...ComponentRegistrationTests|...ComponentFieldTests"`:
  39 passed, 0 failed (7 of them red before the change).
- New: `ComponentRegistrationTests.Build_WithAComponentOfDecimalNumbers_Loads` (a lone binary64, a lone
  binary32, and `Velocity`, a sequential struct of three binary32 fields),
  `Build_WithAComponentFieldOfATypeStorageCannotHold_NamesEveryTypeAFieldHolds`,
  `ComponentFieldTests.TryReadField_OfAFieldOfBinary64_GivesTheBitsItHolds` and
  `TryReadField_OfEachFieldOfAVectorOfBinary32_GivesThatFieldsBitsWidenedByZero` (each field read at its own
  offset and width, one of them negative, so a sign-widened read gives another number).
- `ComponentStoreTests` keeps its hand-laid byte string and its recorded hash `0xD57DEB0FE5D626FA` for a
  component of today's field types, unedited and passing: a component of whole numbers has the byte form and
  hash it always had.

### Notes for review

- Two cases of `ComponentRegistrationTests.Build_WithAComponentTypeStorageCannotHold_...` changed because T3
  changes the behavior they asserted: the case whose struct held a `double` is gone (it loads now), replaced
  by one holding a `decimal`, which is still refused; a second padding case was added for a struct whose
  binary32 field leaves a gap before a binary64 one, so padding is still caught over decimal fields.

### Looked at

`econ run scenarios/core-load.json --snapshot` then `econ inspect <snapshot> --json`: all six stores restore
with the hashes T2 recorded (`engine:core-load-total` `0x67F53076C540C78A`), the two components among them
(`engine:core-load-extent`, `engine:core-load-level`) included, so today's components are untouched by the
layout change. `econ inspect <snapshot> engine:core-load-level/1#1/0 --json` prints
`"type":"Fixed64","value":0.8425477617`, so a component field's type still reaches the CLI by the same path a
decimal field will.

### Follow-ups noticed

- A component with a decimal field would print through `econ inspect` as a whole number (the field's bits),
  because `StoredFields.KindOf` falls through to `WholeNumber` for one: T7's first acceptance item, for
  components as much as for columns.
- The fast tier's 3s per-test limit trips on a loaded PC. With nothing uncommitted, one run went red on four
  tests at once (`UseCamera_FrameAfterFrameWithACameraThatMoves_AllocatesNothing`,
  `Call_CarryingATokenThatIsNotThisRuns_...`, `FieldImage_OfAGridStoresColumn_...`,
  `Draw_AFontAModReplaces_...`) across Cli, Render and Grid, none of them T3's, taking 124.4s in total where
  the run after it took 36.3s. Four unrelated tests failing together, and the build itself going from 11s to
  76s, is the machine, not the tests. Nothing was changed for it. If it keeps happening, the fix is to look at
  what those four do at startup rather than at the limit, which is the owner's anyway.

## 2026-12-16 - T4: Round-trip the special values through hashes and snapshots, bit for bit

T4 added tests only: T2 and T3 already keep a decimal value's bits in the byte form of a table store and of a
component, so nothing in `src/` changed. The tests pin that down over the values nothing may normalise - both
zeros, both infinities, a NaN with a payload (`0x7FF8_0000_DEAD_BEEF`, `0x7FC0_BEEF`) and a subnormal
(`double.Epsilon`, `float.Epsilon`) - for both storage kinds and both widths.

`SpecialDecimals` holds that list once, with the hex each width's run of values writes, and is linked into
`Economicon.Persistence.Tests` as well (its csproj gained the `<Compile Include>` line; a test-project change,
so that the snapshot tests write exactly the values the store tests do rather than a second list that could
drift).

A snapshot world of decimal state is new: `DriftModule` registers a table store of a wide and a narrow
decimal column and a component of each width on one archetype, and `DriftingSystem` writes the special values
into both columns every tick and spawns one entity per value in the first tick, so both storage kinds carry
them through a save.

Chose three decimal tests on their own (`DecimalSnapshotTests`) over adding cases to `WorldRestoreTests`:
that fixture's world is `TradeModule`, whose stores are whole numbers and `Fixed64`, and its tests compare
every piece of state outside the stores too; a decimal world needs its own module, not another parameter on
that one.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 61.3s (build 36.9s, fast tests 22.1s, guard scan 2.2s).
- New in `Economicon.Sim.Tests`: `TableStoreDecimalBitsTests` (5) and `ComponentDecimalBitsTests` (5) - read
  and write give back the same bits, the byte form is those bits little-endian, reading the form back gives
  the same bits and the same hash, and two tables (two components) differing only in a zero's sign, or only in
  a NaN's payload, hash differently.
- New in `Economicon.Persistence.Tests`: `DecimalSnapshotTests` (3) - a snapshot restored in memory and one
  written to bytes and read back both leave every store at the hash and the bytes it was saved with, and a
  snapshot of that world holds the values' own bits (its three store lines end in the expected hex).
- Each test was seen failing first, against a normalisation put into the production path and then reverted
  (`git checkout --`, no `src/` change is in the commits):
  - writing: `TableStore.Block` and `Column<T>`, and `Component<T>.Bytes(table, rows)`, collapsing +-0 to +0
    and any NaN to the canonical quiet NaN - all 10 Sim tests red, and the bits test of the snapshot fixture;
  - restoring: `TableStore.ReadBytes` and `Component<T>.RestoreColumn`, the same collapse - both snapshot
    round-trip tests red. Writing alone leaves them green, because then the saved world and the restored one
    are normalised alike: that is why the bits test is in the fixture.

### Notes for review

- No new note. The one `check.ps1` still lists
  (`tests/Economicon.Sim.Tests/TableStore.EveryColumnType.Bytes.verified.txt : changed (golden files)`) is
  T2's, with its reason in that entry.

### Looked at

`econ run scenarios/core-load.json --snapshot` then `econ inspect <snapshot> --json`: all six stores restore
with the hashes T2 recorded (`engine:core-load-total` `0x67F53076C540C78A`,
`engine:core-load-extent` `0xB64A5150E88553C0`), so the save path this task tests over decimal state is
unchanged for the stores a scenario already runs. No scenario holds decimal stores yet, so the decimal half of
the path is seen in the tests; a scenario that does is T9's.

### Follow-ups noticed

- `DriftModule` is the first world in the repo whose state is all decimal. T5 to T9 will want one too; if a
  second copy appears, move it beside `TradeModule` as the shared decimal world rather than per-fixture.
- The loaded-PC timing flake logged under T3 came back once at the end of this task:
  `NoTestFileButTheSampleDataPacksOwn_NamesOne` (a Cli test T4 does not touch) took 3.9s of its 3s limit on a
  run whose build took 57.3s; the run right after it was GREEN in 30.6s with an 8.2s build. Nothing changed
  for it.

## 2026-12-16 - T5: A world says which stores hold decimal numbers

### What changed

- `IWorldStore.HoldsDecimalNumbers`: `TableStore` answers it from its column codes (`Binary64`, `Binary32`),
  `Component<T>` from its field types through the new `DecimalNumber.Is`, and `EntityIdStore` is always false.
  `Economicon.Sim` is tier L and may not name `double` or `float` in source, so the test is
  `!type.IsEnum && Type.GetTypeCode(type) is TypeCode.Double or TypeCode.Single` (an enum reports its
  underlying numeric code, hence the guard).
- `WorldStores` collects the IDs of those stores once, at world build, into an array (empty when there are
  none), and `World.StoresOfDecimalNumbers` hands it out as a `ReadOnlySpan<NamespacedId>`: the read allocates
  nothing and cannot be written through. The order is the ordinal order of the stores' names, the order
  `World.GetStore(int)` walks them.
- The session start refuses a lockstep group over such a world the way it already refuses one running a tier A
  system: `PeerGroup.RefuseWorldsHoldingDecimalNumbers` throws
  `SessionStartRefusedException.OfAStoreOfDecimalNumbers`, which names the peer, the store and why, with its
  peer, what and found fields reaching `econ`'s JSON unchanged through the refusal's existing fields.
- `econ run`'s report carries `storesOfDecimalNumbers`, written after `invariants` by
  `RunReport.StoresOfDecimalNumbers`, for every run: an empty array for a world of whole numbers, so a reader
  never has to tell such a world from a report that predates the field. The report format doc gains the field
  in its example, in the field table, and in the list of what two runs may not differ in - with the note that
  where it names a store, the run's state and its hash trail hold on one machine and build alone.
  `formatVersion` stays 1: the field is an addition, and nothing in the format is written differently.

Chose `StoresOfDecimalNumbers` (and the report's `storesOfDecimalNumbers`) over `SingleMachineStores`,
`TierAStores` and `DecimalStores`: the read says what it finds, not what a host should conclude from it, and
"decimal numbers" cannot be read as C#'s `decimal` the way a bare `decimal` in a name can. `TierAStores` would
have been wrong besides - a world holds such stores whatever tier its systems are stamped with, which is what
the session test registers.

Chose a `ReadOnlySpan<NamespacedId>` over an `IReadOnlyList<NamespacedId>`: the engine hands out spans for
exactly this kind of fixed, built-once list (`WorldEntityIds.ReuseCounters`), and a span cannot be cast back
to the array behind it. Callers that want a list call `ToArray`, which is a host-side cost, not a per-tick one.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 66.0s (build 37.0s, fast tests 26.3s, guard scan 2.6s).
- New in `Economicon.Sim.Tests`: `WorldDecimalStoreTests` (2) - a world of decimal tables and components
  lists exactly those three stores in the order its stores are held, and a world of `long`, `Fixed64` and
  content references lists none.
- New in `Economicon.Session.Tests`:
  `SessionStartCheckTests.Build_AWorldWhoseStoreHoldsDecimalNumbers_RefusesTheGroupNamingTheStore` - seen red
  first (the group built), green after the check, with the message naming the tide-heights store and the
  refusal's fields readable as JSON. Its world is `TideModule`, in an assembly stamped with no tier, so it is
  single-machine by what it holds and not by a system's tier.
- `TryAdvance_PeersOfWholeNumberStoresAndNoAuthorityTierSystem_RunsEveryTickOnEveryPeer` (renamed) is the
  evidence that a world with no decimal state still starts: its stores are `long`, and it goes red if the new
  check over-refuses.
- New in `Economicon.Cli.Tests`: `RunReportTests.Report_OfARunOfAWorldOfDecimalStores_...InTheWorldsOrder` and
  `..._OfAWorldOfWholeNumbersOnly_NamesNoStoreOfDecimalNumbers`, both seen red first (the field was missing
  altogether, then listed in the wrong order), over the new `WarmthModule` - a decimal table column and a
  decimal component field, so both kinds of store are in the list.
- There is no `report.json` golden in the repo (the goldens are the byte formats, the inspect and replay
  summaries, the run-peers JSON and the pictures), so the task's "the report golden is re-recorded" has
  nothing to re-record: the report is covered by the JSON assertions above instead.

### Notes for review

- The declared public API file changed by one line, `World.StoresOfDecimalNumbers.get`, the read this task's
  first *Done when* item asks for.
- `tests : test removed or renamed: TryAdvance_PeersOfOneModuleListAndNoAuthorityTierSystem_...`: renamed to
  `TryAdvance_PeersOfWholeNumberStoresAndNoAuthorityTierSystem_...`, because the condition it stands for is
  now both halves of the session-start check, not the tier half alone. Same world, same assertions.
- The golden note on the every-column-type byte file is still T2's, with its reason in that entry.

### Looked at

`econ run scenarios/diag-load.json --threads 1 --json` into a scratch runs folder, then the report it left: it
carries `"storesOfDecimalNumbers": []` between `invariants` and `brokenRules`, which is what a world of whole
numbers should say, and the field is where the format doc now describes it. No committed scenario holds a
decimal store (the first is T9's), so the non-empty case is seen in the Cli test over `WarmthModule`.

### Follow-ups noticed

- `--json` does not print the list: the summary is a bounded page of a run's claims and rules, and a host that
  cares about single-machine state reads the report or asks the world. Worth a line in the summary if a later
  goal has `econ` compare two machines' runs.
- The loaded-PC timing flake logged at T3 and T4 tripped once more at the end of this task:
  `Bench_AScenarioWhoseChunksAllocateOnItsWorkers_FailsOnThoseBytes_AndExitsOne` took 3.3s of its 3s limit on
  a run whose build took 34.7s; the run right after it was GREEN in 31.4s. Nothing changed for it.

## 2026-12-16 - T6: Draw a decimal grid column as a field image

A `double` or `float` grid column now draws to a picture. The colour scale over its values is mixed in
`Economicon.Cli`, which carries no tier, and reaches the engine's drawing through a one-method seam; cells
that are no number or endless are painted white, outside the ramp, and counted apart in the description.

### Decision: how a decimal grid column is coloured, and where that arithmetic runs (T6, 2026-12-16)

**Options:**

1. *Order the IEEE bits as integers and reuse today's integer ramp.* No float arithmetic at all, so it could
   live in tier L beside the whole-number path. Measured on the range [0, 100]: the ordered bits of `1.0` are
   99.36 % of the way to the bits of `100.0`, and those of `50.0` are 99.90 %. A grid of values from 1 to 100
   would therefore spend about 0.64 % of the ramp on everything below 100 - the picture is a log-ish scale
   whose shape changes with where the range sits, which is not a scale anybody can read off a legend.
2. *Normalise exactly in tier L with `Int128` bit arithmetic.* Keeps the drawing in the engine and gives a
   true linear scale, at the cost of roughly 80 to 100 lines of mantissa/exponent code to maintain, which
   tier L bans floats precisely to avoid.
3. *Mix in value space in an assembly with no tier (chosen).* `(value - lowest) / (highest - lowest)` in
   `double`, scaled to a fixed 1,000,000 positions and handed to the existing `FieldRamp.ColourOf(position,
   0, 1_000_000)`, so the ramp's integer mixing - and every colour it can produce - is unchanged. The grid's
   range is taken over finite cells only; when `highest - lowest` would overflow to infinity, both ends and
   each cell are halved first, which is exact in binary floating point.
   `GridStoreImage.Of` takes an optional `DecimalFieldDrawing` and refuses a decimal column when none is
   given, so the engine never does the arithmetic itself.

**Sources:** matplotlib's colormap API
(https://matplotlib.org/3.11.0/api/_as_gen/matplotlib.colors.Colormap.html): `bad` is "the color for invalid
values (NaN or masked)", set through `with_extremes(*, bad=None, under=None, over=None)` - a dedicated
off-ramp colour, separate from the scale, is the convention; its default is transparent, which an opaque
three-byte PNG cannot use. A search for the QGIS NoData convention turned up only old bug reports, so it is
not cited. The two percentages in option 1 are from an experiment run in this session over the IEEE bit
patterns of the range. The off-ramp colour was chosen by a second experiment: every one of the 2,041 colours
the ramp can produce was compared with each candidate, by RGB distance and by the gap in WCAG relative
luminance (the ramp spans 0.019 to 0.782). Magenta is far in colour (230.5) but sits inside that lightness
band (gap 0.0013), as do red (205.0 / 0.0002) and light grey (132.2 / 0.0022); mid grey and black are close
on both. White is 217.6 away in colour and 0.2183 clear of the band at the same time, so it is the one
candidate that cannot be mistaken for a ramp colour either in print or in greyscale.

**Chosen:** option 3, with white (`FieldRamp.OffScale`) for cells that are no number and for both infinities,
counted in the description as `notANumberCells` and `infiniteCells`. goal.md leaves the scale and the
assembly to agents (`Agents decide`) and points at "an assembly with no tier"; option 1's picture is the one
thing a colour scale must not be, and option 2 buys the same picture for bit code tier L exists to avoid.

### What changed

- `Economicon.Core`: `FieldElementType.Binary64` and `Binary32`; `FieldImageDescription` gained
  `MinimumText`, `MaximumText`, `NotANumberCells` and `InfiniteCells`; `FieldRamp.OffScale` and
  `FieldRamp.DescriptionOf`; `FieldRasterizer.Canvas`. `FieldImageJson` writes a decimal grid's range from
  the text fields and its two counts.
- `Economicon.Sim`: the public `DecimalFieldDrawing` delegate, and `GridStoreImage.Of` taking one; a decimal
  column with no drawing is refused by name.
- `Economicon.Cli`: `DecimalFieldImage`, the drawing itself, wired into both ways a picture is asked for -
  `econ inspect --image` and the control API's `world:field-image`.

### Why the range travels as text

`FieldImageJson` is tier L, so it cannot hold a `double` to format one. The drawing formats both ends with
`ToString(null, InvariantCulture)` - the shortest text that reads back as the same value, and a valid JSON
number - and the description carries the two strings. `Minimum` and `Maximum` stay zero for a decimal grid
(their doc says so now); they are not the bits. The cost is two short strings per decimal picture, on a tool
path that already allocates a pixel buffer, and never per tick.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` GREEN in 53.5s (build 28.2s, fast tests 22.1s, guard scan 3.2s).

- `FieldImageJsonTests` 19/19, `FieldRampTests` + `FieldRasterizerTests` 56/56, `GridStoreImageTests` 17/17,
  `DecimalFieldImageTests` 8/8 - each seen red first.
- `InspectImageTests.Inspect_OfAColumnOfDecimalNumbers_DrawsThatColumnAndSaysItsDecimalRange` and
  `ServeCommandTests.FieldImage_OfAColumnOfDecimalNumbers_DrawsItsCells_AndAnswersTheirDecimalRange`: both
  seen red before the two call sites were wired (the first failed every range assertion, the second was
  refused outright), green after. The fixture `PriceMapModule` grew a decimal column of half-degree warmths,
  so no cell of it is a whole number a `long` column could have held.
- `DecimalFieldImageGoldenTests.DecimalBowl_ReDrawn_IsTheCommittedPicture`: a 97x61 bowl of hundredths with a
  five-by-five block of cells that are no number and one of endless cells in its top corners.
- `GridStoreImageTests` covers the refusal of a decimal column with no drawing; `InspectImageTests` covers
  the refusal of an undrawable type, naming the store, the column and the four types a picture is drawn from.

### Notes for review

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: the four description fields, `FieldRamp.OffScale`,
  `FieldRamp.DescriptionOf` and `FieldRasterizer.Canvas`, all of them this task's drawing surface.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: the `DecimalFieldDrawing` delegate and the
  `GridStoreImage.Of` overloads that take one.
- `tests/Economicon.Core.Tests/goldens/decimal-bowl.verified.png` is **new**, not a re-recorded golden: no
  committed picture held decimal cells, so nothing of the three existing ones changed. It lands in the Core
  tests' goldens folder because `PngGolden` resolves that folder from its own source path, and the four
  pictures are meant to be opened side by side; `PngGolden.cs` is linked into `Economicon.Cli.Tests` for the
  same reason the PNG reader already was.
- The earlier notes (the renamed session-start test, the Sim public API, the every-column-type byte golden)
  are T2's and T5's, reasoned in those entries.
- `InspectImageTests` has one changed `[TestCase]`: "a column the store has not" moved from column 3 to
  column 4, because the fixture's store now has a column 3. Same behaviour, same assertions.

### Looked at

Through `econ inspect <snapshot> pricemap:cells --image <file> --column 3`, in a throwaway run over the test
fixture (no committed scenario holds a decimal store yet; the first arrives with T9):

```
exit 0
store pricemap:cells
column 3
width 3
height 2
elementType double
minimum 0.5
maximum 3
notANumberCells 0
infiniteCells 0
mapping viridis-9
stops #440154 #472D7B #3B528B #2C728E #21918C #28AE80 #5EC962 #ADDC30 #FDE725
```

`--json` says the same in one line, with `"minimum":0.5` and `"maximum":3` as JSON numbers rather than
strings. Asking for column 2 of the same store exits 1 with "Table store 'pricemap:cells' holds
Economicon.Content.ContentRef in column 2: a picture is drawn from a column of System.Int64,
Economicon.Core.Fixed64, System.Double or System.Single." The committed bowl was opened as an image: the
scale runs from dark purple in the middle out to yellow at the corners, with the two five-by-five blocks
plainly white and clearly not part of the ramp. The control API's half is covered in-process over the same
fixture.

### Follow-ups noticed

- Nothing the engine ships writes a decimal grid column yet, so neither the CLI nor the control API can be
  pointed at one from a committed scenario. T9's tier A mod is the first; worth drawing its grid then.
- `float` columns go through the same generic drawing but have no golden picture of their own; the JSON and
  unit tests cover them.

## 2026-12-16 - T7: Print decimal values exactly, and refuse them where a tool cannot take them

### Decision: how a decimal value becomes text when the formatting may not run in tier L (T7, 2026-12-16)

**Question:** A state answer must print a decimal cell as the shortest text that reads back to the same bits.
`StoredValue` and `WorldStateJson` live in tier L assemblies, where any floating-point declaration or
expression is a build error (`ECON0100`, `.claude/rules/determinism.md`). Where can the formatting run, and how
does the engine's one stored-value printer reach it?

**Options:**
- **Format in tier L with integer arithmetic.** Shortest-round-trip formatting is Ryu/Grisu: Microsoft's
  managed implementation is `Number.Dragon4Double`/`Grisu` plus the `Ryu`-style tables in
  `Number.Formatting.cs`, well over a thousand lines of long arithmetic and lookup tables, and every digit of
  it would have to be right or saves and answers would disagree with what a tool reads back. Rejected on size
  and on risk: a formatting bug here looks like a corrupt save.
- **Use the existing `explicit operator double` exemption.** Reading the analyzer (`src/Economicon.Analyzers/`,
  `ECON0100`) shows it flags any floating-point type in a declaration or expression, with no exemption to
  abuse: a conversion operator in a tier L assembly is itself the error. Not available.
- **A seam the caller fills (chosen).** `StoredValueKind` gained `Binary64` and `Binary32`; `StoredValue`
  keeps the IEEE bits in its existing `long _raw` and the caller's formatted text in a new `string? _text`.
  `Economicon.Core.DecimalNumberText` is a public delegate `(StoredValueKind, long bits) => string`;
  `StoredFields.ValueAt`/`ValueOf` and `WorldStateJson.Write` take one as an optional parameter and refuse a
  decimal field without it, naming the store and the field. `Economicon.Cli.DecimalNumberPrinter.Text` is the
  one implementation, from `value.ToString(null, CultureInfo.InvariantCulture)` (shortest round-trip since
  .NET Core 3.0, documented under "standard numeric format strings", the `R` and default behaviour change).
  NaN and the infinities are classified in tier L with integer masks only (`(_raw >>> 52) & 0x7FF`), so the
  JSON writer picks a string without ever looking at a float.

**Sources:** the analyzer's own source in this repo (`ECON0100`), .NET's `Number.Formatting.cs` shortest
round-trip path, and the repo's existing seam of the same shape from T6 (`DecimalFieldDrawing`, A2).

**Chosen:** the seam. It matches what T6 already settled for drawing, keeps every float out of tier L, costs
one string per printed decimal on a path that already allocates and is not per-tick, and the refusal means a
tool that cannot print a decimal says so instead of printing a wrong number.

### What changed

- `StoredValueKind` gained `Binary64 = 5` and `Binary32 = 6`; `StoredValue` gained a private `string? _text`,
  the factories `OfAWiderDecimalNumber` and `OfANarrowerDecimalNumber`, `TextOf` cases `double` and `float`,
  and a `WriteTheDecimalTo` that writes `"NaN"`, `"Infinity"` or `"-Infinity"` as JSON strings and the
  caller's text as a raw JSON number otherwise.
- `StoredFields.KindOf` had no case for the two decimal types or the six narrow whole-number widths, so a
  state query over a column of either threw. It now maps all eight; narrow whole numbers report `long`.
  `StoredFields.Widened` is now one helper shared with `Component` (whose private copy is deleted), and
  `TableStore` exposes `BitsAt` so a decimal cell's bits reach the printer unconverted.
- `WorldStateJson.Write` takes an optional printer and threads it through every writer; a store whose fields
  include a decimal one is refused when no printer is given. `Watches` refuses a watch over a decimal field at
  watch-set time, naming the store and the field. `SavedWorldStateJson.Write`/`WriteFrom` pass a printer
  through to the same writer.
- `econ inspect`, the control API's `world:query`, the snapshot query path and the live-query path all hand in
  `DecimalNumberPrinter.Text`, a static method group the compiler caches, so nothing allocates per call.
- Two pre-existing refusals found while reading and fixed with their own tests: a publication of a decimal
  column is refused at world build (`WorldPublications.TableOf`), and a scenario claim over a decimal field now
  names what the field holds instead of an empty label.
- `docs/formats/state-query.md` says how a decimal value is written (shortest text, both signed zeros, the
  three special values as strings, a NaN payload only readable from a field image or a save) and which tools
  print one.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 42.5s (build 19.4s, fast tests 20.1s, guard scan 2.9s).
- `DecimalQueryTests.Query_OfAStoreOfDecimalNumbers_AnswersTheShortestTextThatReadsBackToItsBits` drives a real
  `econ serve` with a test catalog, runs it two ticks and asserts the whole answer byte for byte, including
  `5E-324`, `1E-45`, both zeros signed and the three special values quoted.
- `DecimalQueryTests.Inspect_OfASnapshotOfDecimalState_PrintsWhatTheLiveQueryPrinted` takes a snapshot of that
  same world and asserts `econ inspect --json` prints exactly what the live query printed.
- `DecimalStateQueryTests` (13 tests) covers the Sim half: both widths, the refusals for a query and a watch
  with no printer, paging, and a store of whole numbers beside decimal ones still answering.
- `StoredValueTests` (8 new tests) covers the printer itself; `DecimalPublicationTests` (4) the build-time
  refusal; one new case in `ScenarioAssertionTests` the claim label.

### Notes for review

- `src/Economicon.Core/PublicAPI.Unshipped.txt`, `src/Economicon.Sim/PublicAPI.Unshipped.txt` and
  `src/Economicon.Persistence/PublicAPI.Unshipped.txt` changed: the two new `StoredValueKind` members, the
  public `DecimalNumberText` delegate and its `Invoke`, and the optional printer parameter on the four public
  write entry points. A game or a mod's own tool needs all of them to print a decimal itself.
- `src/Economicon.Sim/WorldStateJson.cs` reached 425 lines, over the guard's 400-line limit, so the series
  writers moved verbatim into `WorldStateJson.Series.cs` beside it, the repo's usual partial-class split.
- `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj` links `SpecialDecimals.cs`, `DriftModule.cs` and
  `DriftingSystem.cs` from the Sim and Persistence test projects rather than copying them, as `PngFile.cs` and
  `PngGolden.cs` already are: one fixture holds the values a decimal store must keep as they lie, so a tool
  that drifts from it fails here too.
- The byte order marks on four files committed earlier on this branch came from my own edits, not from `main`
  (`.editorconfig` says `charset = utf-8`); dropped in their own commit.

### Looked at

The text answer from a real `econ inspect` over a snapshot of the drifting world:

```
 query a:drift
 shape store
 store a:drift
 columns double float
 6 rows
   0 0 0
   1 -0 -0
   2 Infinity Infinity
   3 -Infinity -Infinity
   4 NaN NaN
   5 5E-324 1E-45
 next none
```

Both zeros keep their sign, the smallest subnormal of each width prints in the shortest text that reads back
to its bits, and the three special values print as words rather than as numbers that would not parse.

Chose a real `econ serve` with a test module catalog over building a served world in process: `Serving.Start`
and `Program.Run` already take a catalog, so the live answer and the snapshot answer are compared in one test
without the engine shipping a decimal module.

### Follow-ups noticed

- A watch over a decimal field is refused rather than printed; printing one belongs to whatever goal gives
  watches their own formatting.
- No module in the shipped binary's catalog holds decimal state, so these tests supply their own; T9's tier A
  module is the first that will not need to.

## 2026-12-16 - T8: Load a save holding decimal state and migrate a decimal store

### What changed

Three tests in `tests/Economicon.Persistence.Tests/DecimalSaveTests.cs`, and the drift module the decimal
persistence tests share (`DriftModule`) now takes a store version and the step that brings a store saved at
version 1 up to it, so one module can stand for the same module in a later build (the same shape
`VersionedLedgerModule` uses for the whole-number case).

- A save of the drifting world (six rows of `double` and `float` holding both zeros, both infinities, a NaN
  with a payload and the smallest subnormal of each width, plus the decimal components) loads into a freshly
  built world of the same module at every store's saved hash and every store's saved bytes.
- A save written at store version 1, loaded by a build whose module is at version 2, comes back with the
  wide column turned around by the module's own step, the narrow column untouched, the migrated store at the
  hash a world written to directly comes to, and the head still naming version 1.
- A save written by the build before this goal's byte-form change loads into today's build at the state hash
  that build recorded. The save is `PreDecimalColumns.save.txt` beside the tests: 566 bytes of hex and the
  hash, taken from a throwaway worktree at `5e3982d7` (the commit this branch left `main` at) by writing a
  save of the world the save tests share, then removed.

### Whether an older save loads or is refused: it loads

The goal's third item asks which the format's rules call for. It loads, and the rules leave no choice: this
branch widened `TableStore`'s one-byte-per-column type codes (A1) without moving the codes a lockstep store
writes (`LongCode` 1, `Fixed64Code` 2, `ContentRefCode` 3) and without changing the header, the per-column
code bytes or the block layout. A store of only eight-byte columns therefore has byte-identical bytes before
and after, so neither the save format version (still 1) nor any store's version changed, and a reader has
nothing to refuse: refusing such a save would throw away a player's game over a change that did not reach it.
Only a store whose module actually changes shape gets a version step, which is the second test above.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 55.8s (build 29.9s, fast tests 22.5s, guard scan 3.3s).

Tests: `Load_OfASaveOfDecimalColumnsAndComponents_GivesEveryStoreTheSavedWorldsHash`,
`Load_OfASaveWhoseDecimalStoreIsAVersionBehind_RunsTheModulesMigrationOverItsDecimalValues`,
`Load_OfASaveWrittenBeforeTheColumnTypeCodesWidened_GivesTheStateHashThatBuildRecorded` (3 passed, 177 ms).

The first and third tests pass without any production change, which is what the goal item claims: they are
guards, and both bite: flipping one byte of the committed save makes the third test fail where the head
is read. The first would fail on a save path that read a decimal column back through a whole-number reader or
normalised a signed zero or a NaN payload; the third on any later change to a column's code or width that
nothing else notices, which would turn every save a player already has into bytes this build misreads.

The committed golden `tests/Economicon.Persistence.Tests/Save.Bytes.verified.txt` is unedited on this branch
and still passes, which says the same thing from the writing side: this build writes a whole-number world's
save byte for byte as the old build did.

### Notes for review

This task added no new "Notes for review" line; the six the check lists are the earlier tasks' and have their
reasons in those entries.

### Looked at

`econ info --json` says `"simulationVersion":1`, and the committed save's head reads
`45 53 41 56 | 01 | 01 00 00 00`: the same format version and the same simulation version the pre-change
build wrote, which is why today's build loads it rather than refusing it as another build's save.

`econ inspect` over the save written out as a file refuses a save file ("a snapshot's version is 2, found 1447121733" - the
`ESAV` opening read as a version), since `inspect` takes a snapshot. No verb reads a save file, so a save is
only visible through the control API or a test; follow-up below.

### Follow-ups noticed

- No `econ` verb reads a save file: its head (format, simulation version, modules, store versions) and the
  world inside it cannot be looked at from the command line, only through a test or a served world. A verb
  that prints a save's head as JSON belongs with whatever goal gives saves their own tooling.
- The `engine:autosave-load` scenario's report holds no save or load figures, so a CLI run of it does not
  show a save round-trip; the save measurements live in the module's own code rather than the report.

## 2026-12-16 - T9: the engine itself holds the tier A line

Three commits: `734a9a2f` (tier L pinned on the engine's lockstep projects), `06c64d22` (an authority mod's
decimal state through saves and replays), `d74c9efe` (a tier A scenario `econ run` can play), plus `b9b700c1`
which raises the scenario's field into a hill so the field image shows a map rather than a gradient.

### What changed

- `tests/Economicon.Quality.Tests/TierLEngineKeepsTheFloatingPointRuleTests.cs` (6 tests) reads the engine's
  lockstep project files and asserts each declares tier L, references Core, and neither silences ECON0100 with
  `<NoWarn>` nor lowers its severity in `.editorconfig`. `EngineSources.Of(project)` was added beside it.
- `testmods/TestMod.Authority/ThawModule.cs` and `MeltingSystem.cs`: a mod's tier A module with a decimal
  grid column and a float component, used by `tests/Economicon.Persistence.Tests/AuthorityModDecimalTests.cs`
  (7 tests) to carry decimal state through a save, a load and a replay and back to the same hashes.
- `src/Economicon.Authority`: a new tier A engine assembly holding `DecimalLoadModule` (a 32x32 `double` grid
  store, a `float` rate component and the `engine:decimal-step` erosion system). Wired into `Economicon.slnx`,
  the macOS gate's project list, the presentation-architecture pin, the CLI's project references and
  `ModuleCatalog.OfTheEngine`.
- `scenarios/single-machine/decimal-load.json` with a README saying why the folder exists; the CLI copies it
  to its output. `tests/Economicon.Cli.Tests/DecimalLoadTests.cs` (4 tests) runs it, compares one thread with
  eight, replays its run, and asserts the peers refusal.

### Decisions

Both are recorded in questions.md as assumptions for the owner's review: **A4**, the engine gets its own tier A
project rather than hosting the module in the untiered CLI (a module in an untiered assembly carries no tier
stamp and no determinism analysis; ECON0100 forbids `double` in the tier L projects, so Core and Sim were out),
and **A5**, the scenario ships under `scenarios/single-machine/` because the root folder is swept as peers and
as a JIT-record/AOT-replay pair, neither of which a decimal tier A world can promise.

Chose a paraboloid over a linear ramp for the field's starting shape: the ramp drew a legal but featureless
vertical gradient, and the owner's check is that the image shows a map. Squared distance only, no square root.

The peers test was written expecting the decimal-store refusal and got the tier refusal, because
`PeerGroup.RefuseWorldsRunningAnAuthorityTierSystem` (src/Economicon.Session/PeerGroup.cs:285) runs before
`RefuseWorldsHoldingDecimalNumbers`. The engine is right and the test now asserts the tier message; the world
is single-machine twice over and the stricter reason wins.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1` - **GREEN in 47.5s** (build 22.7s, fast tests 21.3s, guard scan 3.4s).

- `TierLEngineKeepsTheFloatingPointRuleTests` - Passed! 6 tests, 45 ms. Bite check: flipping a project to tier
  A, adding `<NoWarn>ECON0100`, and setting the rule to `none` and to `Warning` each turned tests red (4 of 6
  failed); all four edits reverted.
- `AuthorityModDecimalTests` - Passed! 7 tests, 113 ms. Bite check: changing the mod's ice column to
  `typeof(long)` failed the store-listing test; restored, Passed! 7 tests, 133 ms.
- `DecimalLoadTests` - Passed! 4 tests, 151 ms:
  `Run_OfTheShippedDecimalScenario_PassesAndNamesEveryStoreOfDecimalNumbers`,
  `Run_OfTheShippedDecimalScenario_OnOneThreadAndOnEight_ReachesTheSameHashes`,
  `Replay_OfTheShippedDecimalScenariosRun_ReachesEveryHashTheRunRecorded`,
  `Run_OfTheShippedDecimalScenario_AsPeers_IsRefusedNamingItsAuthorityTierSystem`.

### Looked at

```
dotnet run --project src/Economicon.Cli -- run scenarios/single-machine/decimal-load.json --threads 1 --snapshot --runs runs/decimal-final
Ran 'engine:decimal-load': 8 of 8 ticks of 2 systems, seed 1. Pass.
Run 20261216-164356-fd9c3d written to runs/decimal-final/20261216-164356-fd9c3d
World kept as world.snapshot, which econ inspect answers queries on
```

Its `report.json`: `pass` true, `storesOfDecimalNumbers` `["engine:decimal-field", "engine:decimal-rate"]`,
`hashTrail` ticks 0, 2, 4, 6, 7 = `a2b0ad535ac877cf`, `c0207f3a15288a04`, `930326c86feb5c7a`,
`14f998f75859aae4`, `2ad92393972d8953`.

```
dotnet run --project src/Economicon.Cli -- inspect runs/decimal-final/20261216-164356-fd9c3d/world.snapshot engine:decimal-field --image runs/decimal-final/20261216-164356-fd9c3d/decimal-field.png
notANumberCells 0, infiniteCells 0, mapping viridis-9
```

Opened the PNG: a 32x32 hill, bright at the middle and falling to dark corners, which is the eroded dome the
scenario builds. (The query is the bare store ID; `store:engine:decimal-field` is refused for having two
colons.) `runs/` is ignored, so the summary will give the owner the command and the path rather than a
committed image.

### Notes for review

- `tests/Economicon.Quality.Tests/TierLEngineKeepsTheFloatingPointRuleTests.cs:21` (two lines, "suppresses a
  warning" and "suppresses an analyzer rule"): the literal array of markers the test searches the engine's
  project files for. Nothing is suppressed; the line exists to catch a suppression.
- `.github/macos-gate.slnf : changed (CI)`: the new `Economicon.Authority` project added to the gate's project
  list, so the macOS gate builds it like every other engine project.
- `src/Economicon.Authority/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt : changed`: the new project's
  declared public API files, holding `DecimalLoadModule` and its members.

The other notes the check lists are earlier tasks' and have their reasons in those entries.

### Follow-ups noticed

- There is no `tests/Economicon.Authority.Tests` project: the module is covered from `tests/Economicon.Cli.Tests`,
  as `DiagModule` is. If `Economicon.Authority` grows past this one demo module it should get its own test project.
- No repo test pins the module list of `ModuleCatalog.OfTheEngine`, so a module can be added or dropped from the
  engine's catalog without a test noticing.

## 2026-12-16 - T10: Hold decimal columns to the allocation and hashing-speed budget

### What changed

- `tests/Economicon.Sim.Tests/DecimalColumnAllocationTests.cs`: a `[NonParallelizable]` fixture over a 64-row
  table with a `double` and a `float` column, measuring 10,000 runs after 100 warm-up runs with
  `Allocation.Measure`. `Read_OfADecimalColumnAfterWarmUp_AllocatesNothing`,
  `Write_OfADecimalColumnAfterWarmUp_AllocatesNothing` and
  `Hash_OfADecimalColumnWrittenEveryRun_AllocatesNothing`. The hash test writes one cell per run and asserts
  `HashCount == 10_100`, so no run was served the cached hash and every run really hashed the form.
- `tests/Economicon.Sim.Tests/DecimalColumnHashPathTests.cs`:
  `Hash_OfADecimalColumn_TakesTheSamePathAsAWholeNumberColumn`. It builds a 1,000-row, 4-column `double` table
  and a `long` table holding the same bits, and asserts the two byte forms are the same length, differ at
  exactly the four type-code bytes (form offsets 16 to 19) and nowhere else, and that each table's `Hash()`
  equals `XxHash3.HashToUInt64` over its own form. That is the test acceptance item 3 asks for.
- `tests/Economicon.Persistence.Tests/BackgroundSaveAllocationTests.cs`:
  `TrySave_OfAWorldHoldingDecimalStores_AllocatesNothingOnTheSimThreadOrTheTickWorkers`, over the existing
  `DriftModule` world (a `double` and a `float` column plus two decimal components, refreshed every tick, one
  cell holding a value that is not a number). `Allocation.MeasureEveryThread` over 20 copies after 4 warm-up
  copies, asserting zero bytes on the ticking thread and on the eight tick workers, no refused save, and that
  the saving thread wrote all 24.

### Decisions

### Decision: does a decimal column need its own bench scenario? (T10, 2026-12-16)

**Options:**
- **No new scenario; `engine:hash-load` covers decimal columns.** Nothing in `TableStore.HashOfTheForm` looks
  at what a column holds: the hasher is reset, the header is appended, then each column's block is appended as
  raw bytes. A column's type reaches the form only as one byte in the header and as the block's width, so an
  8-byte-wide `double` column and an 8-byte-wide `long` column of the same row count produce forms of
  identical length that are hashed by the same call. ECON0100 makes the alternative impossible to write in the
  first place: an attempt to normalise decimal values inside the hash path failed to compile on every mention
  of `double` in a tier L assembly, which is itself evidence that no decimal-specific path can exist there.
  Measured below: within 1% of a whole-number column of the same width.
- **Add `engine:decimal-hash-load`, a 1,000,000-row `double` copy of `hash-load`.** It would measure the same
  code over the same number of bytes, add about 25 seconds to every engine-suite run and a second baseline to
  keep on every machine, and would go stale in exactly the ways `hash-load` already catches.

**Sources:** the hash path itself (`src/Economicon.Sim/TableStore.cs`, `HashOfTheForm`); the compile failure of
the decimal-aware variant (ECON0100 on every `double` mention in a tier L assembly); and the experiment below,
run in this session.

**Chosen:** no new scenario. `hash-load`'s per-byte time is the budget for a decimal column, and the new
hash-path test is what keeps that true: it fails the moment the hash stops treating a decimal column as bytes.
Acceptance item 3 asks for the answer and the test, and records a new scenario's baseline only if one is added,
so no baseline was recorded. Written up as A6.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 62.7s` (build 38.1s, tests (fast) 21.1s, guard scan 3.5s).
`DecimalColumnHashPath` 1/1, `DecimalColumnAllocation` 3/3, `BackgroundSaveAllocation` 3/3. CI's full check on
the branch's last push: success, 45m26s.

Each new test was seen failing before it passed (every bite reverted afterwards, `git status` clean each time):

- hash path: appending every decimal column's block twice changed the decimal table's hash only
  (`Expected: 6735300926091924782  But was: 3942915615027448004`).
- the three allocation tests: `GC.KeepAlive(new object());` inserted into `Read`, `Write` and ahead of
  `_hasher.Reset()` failed all three.
- the save test: the same line after `_world.ThrowIfFaulted(TrySaveCall)` in `SnapshotWriter.TrySave` failed it.

**Hashing a 1,000,000-row decimal column (acceptance item 2).** Owner's PC, `AMD Ryzen 9 9950X3D 16-Core
Processor`, x64, Windows, 16 logical processors; Release; 4 columns of 1,000,000 rows = 32,000,024 bytes of
form; 5 warm-up and 101 measured hashes, one cell written before each so no run is served the cached hash:

| what | median | p99 | max | ns per byte |
|------|--------|-----|-----|-------------|
| 4 decimal columns, hash only | 613,000 ns | 871,200 ns | 881,200 ns | 0.019156 |
| 4 whole-number columns, hash only | 628,100 ns | 707,700 ns | 769,500 ns | 0.019628 |
| 4 decimal columns, hash only (repeat) | 614,900 ns | 670,300 ns | 676,500 ns | 0.019216 |
| 4 whole-number columns, hash only (repeat) | 620,200 ns | 660,500 ns | 662,700 ns | 0.019381 |
| 4 decimal columns, write then hash | 633,500 ns | 840,800 ns | 854,200 ns | 0.019797 |
| 4 whole-number columns, write then hash | 629,600 ns | 812,100 ns | 835,900 ns | 0.019675 |

The comparison: hashing the decimal table is 2.4% faster than the whole-number table on the first pair and
0.9% faster on the repeat, well inside the 5% `econ bench` judges a pair of builds by, and the orderings across
the three pairs show the difference is noise rather than a cost. `engine:hash-load`'s whole measured tick in
the same session was 1,521,800 ns, 0.04756 ns per byte over the same 32,000,024 bytes, because it also writes
every row through a system and carries the tick's own cost; the hash itself is the 0.0192 ns per byte above
either way.

`econ bench engine --json` (Release): 41 passed, 1 failed. `engine:hash-load` passed, median 1,521,800 ns
(9.2% under its stored baseline), p99 1,798,900 ns, maximum 1,822,500 ns, 0 bytes allocated, hash
`0xDB34E59C3CEE6BE5`. The failure was `engine:publish-load`, which is not this goal's (see below).

`econ bench engine --json --against 5e3982d778a36db2cb09433c5e9323f29cce5862` (the merge base with
`origin/main`), twice, about 25 and 35 minutes each. Run 2: 42 passed, 0 failed. `engine:hash-load` base
1,504,700 ns against head 1,499,300 ns, ratio 0.9964, 0 bytes allocated; `engine:publish-load` ratio 1.0036;
`engine:live-query` base 4,400 ns against head 4,800 ns, ratio 1.0909, inside its budget. Run 1 reported
`engine:live-query` over the paired tolerance (base 2,100 ns, head 2,400 ns, ratio 1.1429) and run 2 did not;
the scenario's own base median moved from 2,100 ns to 4,400 ns between the two runs, so at 100 ns timer
granularity with two bench builds on the machine it is measuring noise, not the branch. Nothing this goal
changed shows a regression against main.

### Looked at

```
dotnet run --project src/Economicon.Cli -c Release -- run scenarios/single-machine/decimal-load.json --snapshot --json --runs tmp/t10/runs
{"scenario":"engine:decimal-load","pass":true,"ticksRun":8,"assertions":{"total":0,"failed":0},"errors":{"total":0},"invariants":{"checks":8,"total":0},"brokenRules":{"total":0}}

dotnet run --project src/Economicon.Cli -c Release -- inspect [that run]/world.snapshot --json --limit 4
{"tick":8,"uncompressedBytes":8504,"stores":{"total":3,"listed":[
  {"store":"engine:decimal-field","bytes":8216,"hash":"0x2C5BB805D44DDD76"},
  {"store":"engine:decimal-rate","bytes":72,"hash":"0xADD8A0E1D4E8131F"},
  {"store":"engine:entity-ids","bytes":32,"hash":"0x8977F2EFED501404"}]}}

dotnet run --project src/Economicon.Cli -c Release -- inspect [that run]/world.snapshot engine:decimal-field --json --limit 6
{"columns":["double"],"total":1024,"rows":[[4.0274396375],[7.614666387500003],[10.962744687500004]]}
```

The saved world really does hold the decimal stores, each with the hash this task measures the cost of, and the
column reads back as decimal values, so what the allocation and hashing tests cover is what the CLI sees.
(`econ inspect` wants a snapshot path, not a scenario; a decimal component is queried per entity, not per row.)

### Notes for review

This task added none: the 11 notes `check.ps1` lists are earlier tasks' and have their reasons in those entries.
No test was removed, renamed or skipped, and no setting, golden file or baseline was touched.

### For the owner

`engine:publish-load` is over its stored baseline on this machine and over the extra cost it may add over
`engine:publish-load-no-view` (median 1,032,100 ns against a 626,700 ns baseline; 773,700 ns added where
500,000 ns is the limit). It is **not** this goal's: at the merge base with main the same scenario measures
954,900 ns and adds 705,400 ns over its own no-view median, and head against base is ratio 1.0046. Re-recording
a baseline or loosening that budget is the owner's call, so nothing was changed; it wants its own look.

### Follow-ups noticed

- `engine:live-query` measures 2 to 5 microseconds, a handful of 100 ns timer ticks, so its paired comparison
  flags noise as a regression about as often as not. It wants more iterations per run or a larger world.
- Under two concurrent bench builds, one of `engine:hash-load`'s 12 head runs broke its own p99 and maximum
  budgets (5,749,600 ns against 4,800,000 ns; 11,557,200 ns against 6,900,000 ns) while the suite still
  reported 0 failures. A paired run reports broken budgets without failing on them; whether a budget broken
  during an `--against` run should fail is worth deciding.

## 2026-12-16 - Adversary round 1

**Verdict:** FIX FIRST — one finding, everything else held.

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `76132a53`: GREEN in 1,072.4s (build 42.0s, tests 1,026.2s,
guard scan 4.2s), 11 notes for review, each with a reason in an earlier entry. The adversary's own full check in
a detached worktree agreed and traced every note to its reason.

### The finding (becomes T11)

**Untested:** the whole-form-length check in `TableStore.OfTheFormIn`
(`src/Economicon.Sim/TableStore.ReadBack.cs:200-208`), which this goal rewrote, has no test. Mutating `||` to
`&&` on line 204 leaves the fast check green. The reason this entry gave for having no test (below, *Boundary: a
column's bytes, not its rows*) was wrong: the overflow half of the guard does need a header naming over 500
million columns, but the ordinary quotient mismatch — bytes whose value block divides evenly by the row width
while naming a different row count — is reached by a 48-byte input. With the mutation, such bytes fall through
to `new TableStore(id, (int)rows, types)`, so a crafted 48-byte save naming 2,000,000,000 rows of one `long`
column allocates about 16 GB before `ReadBytes` can refuse. `OfTheFormIn` is reached from the public store
migration path (`src/Economicon.Sim/StoreVersions.cs:187`) on untrusted save bytes, which the *Saves* item uses,
so this is a task, not a follow-up. The wrong sentence in the T2 entry is corrected in this session; the test
itself is T11.

### Follow-ups the adversary noticed (not tasks)

- `world:watch` refuses any field holding decimal numbers ("a watch cannot print"), already a follow-up at the
  T7 entry. A visible gap in the goal's own visibility story, but no *Done when* item asks for it.
- `DecimalFieldImage` (114 lines) and `DecimalNumberPrinter` (21 lines) are `internal` to `Economicon.Cli`, so a
  game repo on the public API alone reimplements both seams to picture or print its own decimal state (A2, A3).
- Both tier A systems (`DecimalLoadModule`, `ErosionSystem`) do their decimal arithmetic in plain single-threaded
  loops, so no committed test runs decimal arithmetic through chunked or parallel jobs. The *Done when* wording
  is met by `AuthorityModDecimalTests` at 8 threads; decimal work inside a chunked job is worth its own test
  when a real tier A system needs one.
- The engine decimal-load module's grid size (32x32) and its five rate constants are `internal const` C#, not
  data a pack can patch. Fine for a demonstration module — a mod adds its own module rather than retuning this
  one — but it is not the moddability rule's "content lives in data".
- `StoredValue.OfAWiderDecimalNumber`/`OfANarrowerDecimalNumber` emit the caller's text with
  `WriteRawValue(..., skipInputValidation: true)`, so a host printer returning e.g. `ToString("N2")` would
  silently produce malformed JSON. Nothing in the repo reaches it (the CLI printer is correct).
- Tier A equality between JIT and the build games ship as is deliberately untested: the single-machine scenario
  folder is excluded from the record-then-replay-under-AOT sweep (design-sanctioned), so an AOT-only divergence
  in the new tier A code would not be caught here.

### Probes that held

Every `[waits: ...]` dependency is an ancestor of head on `origin/main` and each dependent item is really
exercised. No existing golden, recorded hash or baseline changed (the two goldens are new files); no package
version, process file, `quality/` list or `goal.md` touched. Twelve other targeted mutations were all caught
(signed type codes, `MustPrintWhatItReads`, `Component.HoldsDecimalNumbers`, shortest round-trip text, per-column
byte widths, NaN in the image range, the single-machine refusal, the `Array.MaxLength` column bound, quoting of
NaN and the infinities, NaN against infinite cell counts). `econ bench engine --against 5e3982d7` on an idle
machine: 42 passed, 0 failed, `engine:hash-load` medianRatio 0.970 and 0 bytes allocated. At four times the
tested size (4 columns x 4,000,000 rows, Release, 60 passes) hashing stays linear in bytes with max/median 1.23
and 0 bytes allocated, decimal about 3% faster than the same bytes of `long`. `econ run` at 1, 2, 8 and 15
threads gave one identical hash trail, and replaying the 8-thread recording compared 5 checkpoints with no
differing tick.

## 2026-12-16 - T11: Test the whole-form-length refusal

The adversary's round 1 finding: the whole-form-length check in `TableStore.OfTheFormIn`
(`src/Economicon.Sim/TableStore.ReadBack.cs:200-208`) had no test. Two cases now cover it, beside the other
`OfTheFormIn` refusals in `tests/Economicon.Sim.Tests/TableStoreColumnTypeTests.cs`:

- `OfTheFormIn_BytesNamingFewerRowsThanTheyHold_IsRefusedNamingTheRowCount`: the form of one `long` column of
  2 rows with its row count overwritten with 1. The value block still divides evenly by the row width, so only
  the quotient comparison catches it.
- `OfTheFormIn_BytesNamingFarMoreRowsThanTheyHold_IsRefusedNamingTheRowCount`: the same bytes naming
  2,000,000,000 rows, which on the header's word alone would be 16 GB of columns.

Both assert `What` is `TableStore.RowCount` and that the message names the count and the length, so the refusal
is the length guard's and not a later one.

### What the guard protects

`OfTheFormIn` is reached from the public store migration path, `StoreVersions.Migrated`
(`src/Economicon.Sim/StoreVersions.cs:187`), on save bytes the engine did not write: a save several versions
behind is read back as a table of the shape its own bytes name, with nothing else to check that shape against.
That is what makes the row count untrusted input and the guard load-bearing rather than defensive.

### The mutation and its failures

Changing the `||` on `src/Economicon.Sim/TableStore.ReadBack.cs:204` to `&&`, so the line reads
`valueBytes % rowBytes != 0 && (ulong)(valueBytes` divided by `rowBytes) != rows`, then running `dotnet test
tests/Economicon.Sim.Tests --filter "FullyQualifiedName~OfTheFormIn_BytesNaming"`: 2 failed, 1 passed.

- The fewer-rows case falls through to a table of the count the bytes claim and is refused much later by
  `ReadBytes`, with `What` of `TableStore` instead of `TableStore.RowCount`. Expected `"TableStore.RowCount"`,
  but was `"TableStore"`, message `At byte 0 of store 'test:prices', reading TableStore: store 'test:prices'
  writes 32 bytes for its 1 columns of 1 rows, and these bytes are 40.` A one-row table was built and filled
  from a two-row block.
- The far-more case reaches the constructor and dies in `NewColumn`. Expected a `ByteFormatException`, but was
  `System.ArgumentOutOfRangeException: Table store 'test:prices' cannot have 2000000000 rows of 8-byte values:
  that column would be 16000000000 bytes and no column holds more than 2147483591.` A count between two rows
  and that bound is not refused at all: it is allocated.

The guard was put back with `git checkout --` before the commit; the committed `||` is unchanged.

### A correction to the T2 entry

Its figure for the crafted input was wrong in the other direction too: the form of one `long` column of 2 rows
is 40 bytes, not 48 (24 bytes of header, padded to a multiple of 8, and 16 of values). The entry's claim that
the quotient mismatch is unreachable had already been corrected in the round 1 session.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 32.9s (build, fast tests, guard scan). The same eleven
  notes for review as before, each with its reason in an earlier entry; this change adds none.
- `dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~OfTheFormIn"`: 4 passed, 0 failed.
- Looked at: `econ run scenarios/autosave-load.json --snapshot` then `econ inspect` on that snapshot with
  `--json --limit 3` listed all eight stores with their bytes and hashes, and `econ inspect` on a snapshot cut
  to 4,096 bytes printed `At byte 20 of the snapshot, reading a chunk's compressed bytes: needs 51014 bytes,
  4076 left: the snapshot is cut short.` with exit code 3. That is the route a row-count refusal takes out of a
  save read: `InspectCommand` catches `ByteFormatException` and prints the byte, what was being read and the
  reason. The scratch run folder was removed afterwards.

Chose to extend `TableStoreColumnTypeTests` over a new file: the other two `OfTheFormIn` refusals already live
there and the guard sums the row width from the per-type widths this goal added.

No follow-ups. The overflow half of the guard (a header naming over 500 million columns, so an input over
500 MB) stays untested on purpose, as the T2 entry records.

## 2026-12-16 - Adversary round 2

**Verdict:** SHIP — no findings. Round 2 was narrow: it only confirmed round 1's fix (T11), as the workflow
says a second round must.

The adversary re-applied round 1's mutation on `src/Economicon.Sim/TableStore.ReadBack.cs:204` (`||` to `&&`)
in its own detached worktree and ran `dotnet test tests/Economicon.Sim.Tests --filter
"FullyQualifiedName~OfTheFormIn_BytesNaming"`: 2 failed, 1 passed, both failures on the length guard's own
refusal (`What` of `TableStore.RowCount` expected, `TableStore` or an `ArgumentOutOfRangeException` from
`NewColumn` seen), so the tests catch the mutation for the right reason. A second, independent mutation that
drops the quotient clause entirely (the pre-goal guard) is caught by the same two tests. Unmutated,
`FullyQualifiedName~OfTheFormIn` is 4 passed, 0 failed, and the fast check is GREEN in 35.4s on `5a8730d8`
with the same eleven notes for review as round 1 and no new ones.

It also confirmed: the wrong sentence in the T2 entry is corrected; `git diff 76132a53..5a8730d8` touches only
the one test file and the goal folder (no `src/`, `quality/`, `.claude/`, `scripts/`, `docs/`, CI file,
golden, baseline or recorded hash); the test diff is additions only, with no suppression, skip or slow
category; and status.md reads for the owner.

### Its two non-blocking notes

- Round 1's "allocates about 16 GB" was overstated: under the mutation the 2,000,000,000-row case dies in
  `NewColumn`'s per-column byte bound instead of allocating, as the T11 entry already records. A row count
  between 3 and about 268 million is still allocated without the guard, so the guard is load-bearing and the
  finding stands; only the size in round 1's sentence was too large.
- On the adversary's first run in a cold worktree, under this session's concurrent `-Full` build, the fast
  test `NoTestFileButTheSampleDataPacksOwn_NamesOne` took 4.3s against the 3s fast-test budget and went red;
  it passed on the immediate re-run. The test is not this goal's and the goal does not touch it, so it is a
  follow-up, not a task: that budget has no headroom for a busy machine, which the workflow says a check must
  tolerate.

## 2026-12-16 - Finish: the full check on head

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `5a8730d8`: **GREEN in 739.0s** (build 18.6s, tests 716.3s,
guard scan 4.0s), the same 11 notes for review, each reasoned in an earlier entry.

The run before it, started at the same time as the adversary's own build, went **RED in 788.9s** on one slow
test this goal does not touch: `EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
(`tests/Economicon.Render.Tests/FrameReportTests.cs:284`, m4-render-core's). It asserts the frame time is at
least 8 times the CPU's own submit time; it measured 15.3154 ms against a 2.5595 ms submit, a factor of 6. Its
own comment records 0.14 ms of submit on an idle PC, so the load inflated the divisor about 18-fold rather than
slowing the frame. Run alone, `dotnet test tests/Economicon.Render.Tests -c Release --filter
"FullyQualifiedName~EndFrame_OfAFrameWhoseGpuWorkIsHeavy"` passed in 17 ms, and the full run above is green.
Nothing was changed for it: loosening a timing budget is the owner's call, and the test is not this goal's. It
is listed as a follow-up in the summary, beside the fast tier's own loaded-PC flakes.

## 2026-12-16 - Finish: CI on the branch head

Run 49895249577 on `5a8730d8` came back **failure**, but not for this branch's code. `check (macos-latest)` was
**cancelled** by the hosted runner queue, so it never uploaded its hash trail, and `compare-trails` then failed
on arithmetic alone: "Expected 4 trail files, 3 arrived". The three that did arrive - linux-x64, linux-x64-aot
and windows-x64 - are byte-identical, 458,945 bytes each, sha256 `D7589B6F...F43E6EF4`, so every build that ran
agreed. Every other job succeeded: both other `check` jobs, all three `multi-peer` jobs and `native-aot`.

`gh run rerun` is outside the set of `gh` commands an agent may run (workflow doc, *Stop for the owner*), so the
cancelled job could not be re-run from here. Pushing this finish commit starts a fresh run on the new head
instead, and that run is the authority for the pull request.

## 2026-12-16 - Finish: CI, second run

Run 49903495391 on `1b070470` (the finish commit) came back failure again, and again not for the code:

- Both macOS jobs, `check (macos-latest)` and `multi-peer (macos-latest)`, started at 20:59:44 and were
  cancelled at 21:14:44 having run **no step at all**: GitHub's 15-minute runner-pickup timeout, so no machine
  was ever given to them. `compare-trails` failed on the missing trail count as before.
- `check (windows-latest)` failed on `CallCommandTests.Call_OfAMethodItLists_IsAnsweredByAServedWorld
  ("world:step")`: `econ serve` wrote no connection file inside `Serving.Patience`, followed by a TearDown
  IOException on `commands.ecmd` still held by the subprocess. That job spent 2,199.6s on the test suite
  against 716.3s locally, three times as long, and this branch's diff against main touches neither
  `tests/Economicon.Cli.Tests/Serving.cs` nor `tests/Economicon.Cli.Tests/CallCommandTests.cs` (empty
  `git diff --stat origin/main...HEAD` for both).

**The evidence that the code is CI-green:** run 49870112824 on `76132a53` was green on all eight jobs, macOS and
`compare-trails` included. `git diff --stat 76132a53..HEAD` is the T11 test file (+67 lines, additions only) and
this goal folder. Nothing in `src/` has changed since the last fully green CI run.

Nothing was changed for either flake, and neither becomes a task: a test this goal does not touch, failing on a
hosted machine three times slower than the local one while the same test passes locally and on the other two
`check` jobs, is not a defect this goal introduced. Both are in the summary for the owner, with the one thing
he has to do: re-run the jobs, which `gh run rerun` will not let an agent do.
