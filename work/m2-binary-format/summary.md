# A safe file format for saved data

## For the owner
**What changed for you:**
- Damaged or tampered data is refused with a clear message, never a crash
- The same bytes on Windows, Linux and Mac; mods get the same format for free
- A thousand orders save and load about six times faster than the target

**Before you merge:**
- 31 choices I made are listed below; how numbers are stored is costly to change after this
- The speed check can fail while you play or other work builds; that is the PC, not the code
- The last catch-up with newer work came after the final review; the automatic checks cover it

## Details

### What was built

`Economicon.Core` has the engine's one binary format. `ByteWriter` (a sealed class that owns a buffer which
doubles up to a limit the caller passes and is reused by `Clear`) and `ByteReader` (a `ref struct` over any
`ReadOnlySpan<byte>`) write and read: signed and unsigned 8, 16, 32 and 64-bit integers, `bool`, `Fixed64`
(its raw bits), `EntityId` (slot, then reuse counter), `NamespacedId`, UTF-8 text, a length-prefixed byte
block, raw bytes of a known length, and an element count. Every integer is fixed-width little-endian, written
explicitly; lengths and counts are an unsigned 32-bit prefix. Every value has one byte form: a `bool` byte
other than 0 or 1, a negative slot, bytes that are not strict UTF-8 and an ID the rule rejects are refused.
Every read takes the name of what it reads and a limit where it has a length; `ByteLimits` holds the default
limits in one place. Every refusal is one exception, `ByteFormatException`, with `Offset` and `What`, for
example `At byte 16, reading WidgetSale.Price (Fixed64): needs 8 bytes, 3 left.` A length is checked while
still unsigned against the limit and the bytes left before anything is sized by it: 16 bytes claiming a 2 GB
text are refused at about 1.2 KB allocated.

`Economicon.Analyzers` has `ByteFormatGenerator`. A `partial struct` marked `[ByteFormat]` gets
`Write(ByteWriter, in T)` and `Read(ref ByteReader)` generated into it, one call a member in declaration
order, for every fixed-size kind and nested marked structs. Shapes it cannot write are compile errors naming
the struct, the member and its type (ECON0120 a member with no fixed size, ECON0121 a member the reader cannot
set, ECON0122 a declaration it cannot write into), each in the release-tracking file. An edit that touches no
marked struct leaves its outputs cached (tested). The generated code of two test structs is committed
(`tests/Economicon.Analyzers.Tests/ByteFormatGenerator.Order.verified.txt`, `...Crate.verified.txt`).

`Economicon.Testing` has `Golden.Verify`, the repo's own helper for `.verified.txt` files (hex text, one value
a line, compared exactly, never written by a test). Seven golden files freeze the bytes.

`econ bench engine` has `serialize-load`: 1,000 records of a generated struct shaped like a command (header
plus a 32-byte payload, 52 bytes) written into a reused buffer and read back, every record compared. Budget
50 / 100 / 300 µs (median / 99th percentile / slowest tick), tightened from the provisional 100 µs median;
measured 14.5 to 16 µs on a quiet PC, 0 bytes; first baseline committed. `testmods/TestMod` marks a struct of
its own (`WidgetSale`) and gets the same generated code through the public API alone.

**How to see it working:**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0 on a quiet PC,
  `engine:serialize-load` with its numbers, its baseline, `allocatedBytes` 0 and `produced` `10101000`.
- The golden files: `tests/Economicon.Core.Tests/ByteFormat.FixedSizeKinds.verified.txt`,
  `ByteFormat.VariableSizeKinds.verified.txt`, `ByteFormat.MarkedStructs.verified.txt`.
- progress.md: T1's table (twelve encodings and shapes timed), T5's generator shapes, T2's golden test turning
  red on a one-byte change (`Line 32 is 'Bool true: 01' but the test produced 'Bool true: 02'`).

**The evidence goal.md asks the summary to carry:**

- *No float, `System.Math`, `System.Random` or reflection.* `git grep -n -E
  '\b(float|double|decimal|Single|Double|Decimal)\b|System\.Math|\bMath(F)?\.|System\.Random|\bRandom\b|System\.Reflection|\btypeof\b|GetType\(|\bActivator\b|\bdynamic\b'`
  over `ByteReader.cs`, `ByteWriter.cs`, `ByteFormatException.cs`, `ByteFormatRefusal.cs`, `ByteLimits.cs`,
  `ByteFormatAttribute.cs`, the two committed generated-code files, `testmods/TestMod/WidgetSale.cs`,
  `SerializeLoadRecord.cs` and `SerializeLoadPayload.cs` prints nothing (exit 1), re-run on the head in the
  finish session. T9 ran it over the five `*.ByteFormat.g.cs` files the real builds emit too: nothing; the
  same pattern finds 6 lines in System.Text.Json's generated code, so it does find what it looks for.
- *No engine file names the mod.* `git grep -n -i -E "TestMod|WidgetSale|testmods" -- src` prints nothing
  (exit 1), re-run on the head.
- *The native build.* The NativeAOT CI job already publishes `benchmarks/Economicon.Benchmarks` natively; its
  new step runs that binary with `--serialize-load`: 110,000 records through the generated writer and reader,
  each compared with what was written, a non-zero exit on a mismatch or a byte allocated, and the bytes of two
  fixed records printed and compared (`cmp`) with `tests/Economicon.Benchmarks.Tests/SerializeLoad.Sample.verified.txt`,
  the same file a test checks in the regular build on all three systems.
- *The full gate's time before and after the generator* (two fresh worktrees, runs alternated): 122 to 153 s
  before, 156 to 164 s after, inside the PC's own noise (the test step of one tree moved by 43 s between two
  runs). A build with nothing changed: 2.5 to 3.2 s either way. A full recompile: 14.7 to 16.1 s before, 15.3
  to 22.6 s after, with everything else the goal added compiled too.
- *The game repo.* `../tradegame-game` built against this worktree at the merge of T11: its own
  `check.ps1 -Full` `GREEN in 25.5s`, no file changed there.

### Review

- **Adversary round 1: SHIP**, no findings. **Round 2: SHIP**, no findings (it looked at T10 and the first
  three merges of `main`). No disagreements. Thirteen planted mutations across the two rounds were each caught.
- **Not seen by the adversary:** T11, the fourth merge of `main` (`m1-table-stores-hashing`, the `hash-load`
  scenario), came after round 2 and both rounds were used. It keeps both sides of four conflicted files and
  changes no budget, tick count or baseline; its record in progress.md counts what was kept (28 test methods =
  main's 25 + this goal's 3; 119 assertions = 99 + 20). The full check, the game repo's check and CI are green
  on it.
- **The goal's size:** planned with nine tasks; T10 and T11 were added, both merges of `main` after other
  goals landed in the same benchmark files, neither a feature.

### Assumptions (questions.md), each reversible

- A1: proof that needs the owner's PC or CI is recorded output in progress.md, not a test.
- A2: "no engine file names the mod" covers `src/`; the mod's tests stay in the engine's test projects.
- A3: the tasks that waited on the analyzers were left open and the first one checked for them.
- A4: integers are fixed-width little-endian, not varint (52 against 22.6 bytes a record; 4 to 10 times
  faster; no second byte form). **Costly to change once later goals save data with it.**
- A5: the writer is a class owning a growing buffer under the caller's limit; the reader is a `ref struct`
  over a span.
- A6: our own sealed `ByteFormatException`; every read takes the name of what it reads.
- A7: golden files are hex text beside the test's source file, through `Golden.Verify`.
- A8: `ByteFormatException` has a public constructor, so a mod's reader can refuse with it.
- A9: a writer limit below 0 or above `Array.MaxLength` is refused when the writer is made.
- A10: lengths and counts are an unsigned 32-bit prefix. **Costly to change once later goals save data.**
- A11: text is strict UTF-8 on read and on write; nothing is replaced with a stand-in character.
- A12: the default `NamespacedId` is written as a length of zero and reads back as the default.
- A13: default limits are 4,096 bytes of text, 4 MiB a block, 65,536 elements; a caller passes them
  explicitly.
- A14: a block and raw bytes are read as a view of the input, not a copy.
- A15: fuzzing is one random input to three damaged valid ones; 100,000 cases a read slow, 500 fast; 10 s
  and 4 KB + 4 B a byte of input a case.
- A16: a marked struct's members are written in declaration order; moving a member changes its bytes.
- A17: every instance field is written; a member the reader cannot set is a compile error.
- A18: the generator writes two static methods into the struct behind `[ByteFormat]`; no interface yet.
- A19: generated bodies are one call a member, asked to inline; the "one check a struct" form is not built.
- A20: the generator's pipeline carries the file's name and text, which is what keeps it cached.
- A21: generated files use `\n` on every system (the log generator's files changed line ends on Windows).
- A22: the committed generated code is of a struct in an analyzer test, checked once against a real build.
- A23: the generator reports its own compile errors, carried as plain values.
- A24: a marked struct with a primary constructor is refused unless it is a record.
- A25: a member named `Write` or `Read` is left to the compiler's own error (CS0102).
- A26: `serialize-load`'s budget is 50 / 100 / 300 µs, tightened from the provisional 100 µs median.
- A27: the native run goes through the benchmark program's `--serialize-load` flag and a `cmp`.
- A28: TestMod's struct is one sale of widgets, tested in `tests/Economicon.Cli.Tests`.
- A29: the gate's time was compared in two fresh worktrees, and the build timed alone.
- A30: `schedule-load` runs before `serialize-load`; budgets and tick counts live in `EngineSuite.Budgets.cs`.
- A31: `serialize-load` runs last of eight; the two newest scenarios are each made by a private method; this
  goal's three suite tests find their scenario by name.

### Decision records (progress.md)

- T1, the integer encoding: fixed-width little-endian over LEB128 with canonical checks (measured).
- T1, the reader and writer shape: an owning class writer, a `ref struct` reader (five shapes measured).
- T1, the format exception: our own sealed type; each read handed the name of what it reads.
- T2, the golden file format and helper: hex text, `[CallerFilePath]`, in `Economicon.Testing`.
- T2, how CsCheck is used: 100 cases for round trips, 5,000 a kind for the one-byte-form property.
- T3, the length prefix and the count: an unsigned 32-bit prefix; a count checked by division, never
  multiplied.
- T3, text and blocks: strict UTF-8 both ways; a block is a view.
- T3, the default limits: public constants passed explicitly.
- T3, the default `NamespacedId`: a length of zero.
- T4, the fuzz inputs, counts and bounds: damaged valid encodings beside random bytes; a watched 10 s limit.
- T5, the generator's shape: `[ByteFormat]`, generated static methods, declaration order, ECON0120 to 0122.
- T6, what the pipeline carries and where the committed generated code comes from.
- T7, how a refusal is reported and carried through the generator.
- T8, where `serialize-load` lives (`Economicon.Cli`, suite `engine`) and how the native job runs it.
- T8, the budget of `serialize-load`: 50 / 100 / 300 µs.

### Notes for review (`check.ps1 -Full`), with reasons

- `src/Economicon.Analyzers/PartialTypeSource.cs:15` and `:17`: the `// <auto-generated/>` header constant
  and its comment, moved unchanged from `LogMessageGenerator.cs` so both generators share it; nothing new is
  switched off.
- `.github/workflows/ci.yml`: one step added to the NativeAOT job (the native run above); nothing removed,
  nothing allowed to fail.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `ByteReader`, `ByteWriter`, `ByteFormatException`,
  `ByteLimits` and `ByteFormatAttribute`.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt`: declares `Golden.Verify`.
- Seven new golden files, none changed after another goal relied on it: `ByteFormat.FixedSizeKinds`,
  `ByteFormat.VariableSizeKinds`, `ByteFormat.MarkedStructs` (the bytes), `ByteFormatGenerator.Order` and
  `.Crate` (generated code), `SerializeLoad.Sample` (the scenario's record), `WidgetSale` (the mod's struct).
- Not listed by the check, for completeness: `benchmarks/baselines.jsonl` gained one line
  (`engine:serialize-load`, a first baseline, nothing re-recorded);
  `Generate_AStructHoldingAMemberWithNoFixedSize_WritesNothing` was replaced by a test that asserts ECON0120,
  because T7 changed that behavior from silence to an error; `TestModTests`' list of what a mod references
  names the runtime library `System.Collections` (a record's equality uses it; main's list has it too).

### Questions still parked

None.

### Follow-ups

- **Not this goal's, for the owner:** `econ bench engine` exits 1 when `econ` is published with NativeAOT on
  the owner's PC: `fixed-math` (median 4.36 ms, budget 2.5 ms) and `dmath` (11.3 ms, budget 6.9 ms) are over
  budget there; `serialize-load` is inside its budget (17.3 to 18.0 µs).
- On a loaded PC a plain `econ bench engine` goes red on the slowest tick of several scenarios at once (five
  runs in T11: 1, 0, 6, 5 and 8 of 8 passed). `serialize-load`'s median and 99th percentile stayed inside
  budget in all five.
- A generated reader cannot be handed a length limit, so a variable-length member in a marked struct needs a
  per-member attribute or a change to `Read(ref ByteReader)`; for the child that first needs one.
- `ByteWriter` cannot reserve a prefix and fill it in later (`m2-saves`' headers, `m2-snapshots`' chunk
  lengths); additive.
- `ByteReader` has no public `Position`; nothing needed it.
- A `ByteSize` constant on a marked struct, an interface over marked structs, and the "one check a struct"
  generated form (6 to 11 µs against 16 to 30 µs) are each additive when a caller needs them.
- A marked struct with no members gets a `Write` and `Read` that do nothing; no test, no diagnostic.
- Keep the adversary's probe of 14 refused member types as a `[TestCase]` list.
- A marked struct holding a refused marked struct gets the compiler's CS0117 beside the ECON error; a marked
  struct named after a C# keyword does not compile (shared with the log generator since M1).
- `Golden.Verify` leaves a `.received.txt` behind after a failure (git-ignored).
- `m2-snapshots`: fixed width is 2.3 times varint's size on the test record before compression.
- Main's `Scenarios_TheOtherSix_CountNothing` and `Scenarios_ThatRunNoWorld_GiveNoStateHashes` do not look at
  `serialize-load`; left as main wrote them.
- `LogMessageGenerator`'s model holds `ImmutableArray`s, so its output is never cached; not this goal's.
- The fuzz run is not coverage-guided: it reaches what its generators make (A15).

### Checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` on `a1cbd2f`, finish session: `GREEN in 196.0s` (build
  37.9s, all tests 156.0s, guard scan 2.0s), the 12 notes above.
- CI on `a1cbd2f`: https://github.com/tgg12321/economicon/actions/runs/48390408862, green in all five jobs
  (`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `compare-trails`).
  `origin/main` (`f706ea8`) is an ancestor of the branch.
- Earlier runs that were not green and why (none the code): the macOS job cancelled in the hosted queue
  several times; one Windows run failed in `ScratchFolderTests`' known timing flake, which this goal does not touch.
