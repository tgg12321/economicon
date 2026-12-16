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
