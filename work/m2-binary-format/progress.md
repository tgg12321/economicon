# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the ten *Done when* items of goal.md as outcomes, copied verbatim, and 9 tasks
whose acceptance criteria trace back to them.

**Why 9 and not 6 to 8.** goal.md asks for two spikes and asks that each be a task apart from its
implementation (*Risks and unknowns*, "Context size"). Folding either into the work it decides would put a
measurement, three decision records and a public surface in one session.

Order and why (goal.md, *Approach*):

1. **T1** is the spike of step 1: two integer encodings and two reader and writer shapes timed on the
   `serialize-load` shape with hand-written record code, before any public surface exists. It also settles
   the format exception, since every later task throws it. Risk "canonical bytes against speed" is answered
   here.
2. **T2** builds the fixed-size kinds, the exception and the first golden file. It merges `origin/main` first:
   no golden helper is on `main` today (`git grep -i verified` finds only rules and docs), but another lane
   may land one. Risks "bound checks that overflow" and "making IDs from bytes" start here.
3. **T3** adds the variable-length kinds, the limits and a refusal per reason, including the prefix edge
   values and the 2 GB claim.
4. **T4** is the fuzz run, and records the first CI run with the golden test green on the three systems.
5. **T5 to T9 wait on `m1-determinism-analyzers` reaching main** (goal.md, *Approach*, step 0). On 2026-12-09
   that branch has its project, five analyzers' worth of files and tasks T1 to T3 passing; its generator
   (its T6) is not built and nothing of it is on `main`. T5 is the generator spike, T6 the generator, T7 its
   compile errors, caching proof and the fuzz run over a generated reader, T8 `serialize-load` with its first
   baseline and the native run in CI, T9 TestMod's struct and the last recorded evidence.

**How the wait works.** The waiting tasks are planned with `blocked_by: null`, so nothing has to be cleared
if the analyzers land while T1 to T4 are built. T5 merges `origin/main` first; if `src/Economicon.Analyzers`
is not there, its session sets `blocked_by` to "waits on `m1-determinism-analyzers` reaching main" and stops
(T6 to T9 depend on T5, so none of them can start). A later session that finds that reason on T5 runs
`git fetch origin` and, if `src/Economicon.Analyzers` is on `origin/main`, clears it and does the task. This
is not an owner question. The cross-machine hash comparison counts for the *Gates* item only once
`m1-ci-hash-compare` is on main; its absence blocks nothing.

**Settings and owner files the tasks expect to change, each with a one-line reason when it happens:**
`src/Economicon.Core/PublicAPI.Unshipped.txt` (T2, T3, T6), new `.verified.*` files (T2, T3, T6, T7, T9),
`src/Economicon.Analyzers`' release-tracking files (T7), `.github/workflows/ci.yml` (T8),
`benchmarks/baselines.jsonl` (T8, a first baseline only), and `quality/Economicon.props` only if T5 finds the
generator does not reach the projects that declare marked structs. No task needs a process file.

**Notes for whoever works the tasks.**
- goal.md, *How the owner will check it*, step 3 names `work/binary-format/progress.md`; this file,
  `work/m2-binary-format/progress.md`, is the one meant.
- `EntityId`'s constructor is internal and takes `(int slot, uint reuse)`; the reader lives in
  `Economicon.Core` and uses it as it is (`src/Economicon.Core/EntityId.cs:21`).
- `NamespacedId.ReasonItIsNotAnId` is internal and returns the reason as text without throwing
  (`src/Economicon.Core/NamespacedId.cs:125`), so a read can refuse a bad ID with the format exception and
  not by catching `ArgumentException`.
- `.gitattributes` sets `* text=auto eol=lf` and marks `*.bin` binary; the golden format's record (T2) says
  how its files keep the same bytes on all three systems.
- The engine's bench scenarios are declared in `src/Economicon.Cli/EngineSuite.cs`; the NativeAOT job
  publishes `benchmarks/Economicon.Benchmarks` for `diag-load` (`.github/workflows/ci.yml:70`).

## T1: spike, the integer encoding, the reader and writer shape, the format exception (2026-12-09)

A throwaway Release prototype (`tmp/t1-spike/`, git-ignored, never committed; nothing added to `src/`) timed
hand-written record code on the `serialize-load` shape and settled three decisions. No baseline committed.

### Measurements

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D, Windows 11, .NET 10.0.15 x64, Release,
`TieredCompilation=false` as `quality/Economicon.props` sets. The session ran inside the agent job
(`scripts/agent-job.ps1`): BelowNormal priority, 16 of the 32 logical processors (the cores without the 3D
V-Cache), and the PC was in use (worst ticks of up to 38 ms in the last set).

**Scenario:** a tick writes 1,000 records into a reused buffer and reads them back, every read bound-checked,
with a checksum of all ten fields compared each tick so no read can be skipped. The record is design 4.7's
header (command type `int`, player `int`, target tick `long`, sequence `int`) and a 32-byte payload (an
`EntityId`'s slot `int` and reuse counter `uint`, a `Fixed64`'s raw `long`, a `long`, two `int`), 52 bytes at
fixed width, with values shaped like play (small types and players, ticks near 250,000, prices of a few
hundred units in Q32.32, one field sometimes negative). 200 warm-up and 5,001 measured ticks a round, five
rounds a process with the variants interleaved, three processes. Before timing, the prototype checked its own
refusals: a record cut at every byte, overlong and out-of-range varints, bytes left over, a full writer, a
writer growing under a limit of `int.MaxValue`.

Every process ran its first one or two rounds 1.5 to 1.9 times faster than the rest, every variant alike. The
cause was not established (the agent job's priority and cores, or the PC's other load); both are given,
because a budget has to hold in the slower one. Medians of 1,000 records, in µs, the range over the three
processes of the last set:

| # | Encoding | Writer | Reader | First rounds | Later rounds | Bytes a record | Allocated |
|---|----------|--------|--------|--------------|--------------|----------------|-----------|
| 1 | fixed | `ref struct` over the caller's span, no growth | `ref struct` over a span | 8.4 to 8.5 | 12.4 to 13.9 | 52.0 | 0 |
| 2 | fixed | class that owns and grows its buffer | `ref struct` over a span | 20.1 to 20.8 | 23.8 to 26.4 | 52.0 | 0 |
| 3 | fixed | class that owns and grows its buffer | class over an array | 22.8 to 23.8 | 28.7 to 32.6 | 52.0 | 0 |
| 4 | fixed | `ref struct` over an owning class, length handed back by `Commit` | `ref struct` over a span | 8.8 to 9.0 | 13.9 to 14.8 | 52.0 | 0 |
| 5 | fixed | `ref struct` over an owning class, position a `ref` to the owner's length | `ref struct` over a span | 9.3 | 13.0 to 15.9 | 52.0 | 0 |
| 6 | fixed | as 2, one size check a record (reserve 52 bytes, write at fixed offsets) | as 2, one check a record | 4.5 | 6.0 to 7.2 | 52.0 | 0 |
| 7 | fixed | as 2 | as 2, each read handed the name of what it reads | 20.2 to 20.5 | 23.9 to 25.8 | 52.0 | 0 |
| 8 | fixed | as 2 | as 2, in a `try`/`catch` per record with a member number kept up to date | 23.6 to 23.7 | 31.4 to 35.1 | 52.0 | 0 |
| 9 | varint | as 1 | as 1 | 80.5 to 83.1 | 145.2 to 161.8 | 22.6 | 0 |
| 10 | varint | as 2 | as 2 | 78.2 to 79.2 | 138.8 to 153.9 | 22.6 | 0 |
| 11 | varint | as 3 | as 3 | 81.7 to 81.9 | 141.1 to 158.5 | 22.6 | 0 |
| 12 | varint, one-byte values inlined at the call | as 1 | as 1 | 68.3 to 68.6 | 116.7 to 132.9 | 22.6 | 0 |

"varint" is LEB128 (seven bits a byte, low group first, high bit set on every byte but the last) with ZigZag
for signed values, and the canonical checks on read: a final zero byte after the first is refused (overlong),
and so are bits past the type's width (out of range). 99th percentiles in the later rounds: at most 28.5 µs
for variant 2 (one round of variant 7 at 41.8 µs), up to 213 µs for the varints.

**Against the provisional budget (median <= 100 µs, 0 bytes a record):** every variant allocates 0 bytes.
Fixed width has a margin of 3 to 22 times (variant 2, the shapes chosen below: 3.8 to 5 times; with one check
a record, 14 to 22 times). Varint is over the budget in the later rounds (117 to 162 µs) and inside it by 17
to 32% in the first. **Can the budget be tightened?** Yes: 50 µs is 1.9 times the slowest median variant 2
measured (26.4 µs), the multiplier the M1 scenarios were tightened by, and holds without the generator doing
anything better than hand-written per-field calls. T8 sets the number, from five `econ bench` runs of the
real scenario on the generated record.

### Decision: one integer encoding for the whole format (T1, 2026-12-09)
**Options:**
- **Fixed-width little-endian** (1, 2, 4 or 8 bytes, the type's own width). Bytes: 52.0 a record here. Checks
  on read: one bound check a value, or one a struct, since every fixed-size member then has a size known at
  compile time (variant 6). Ways one value could have two byte forms: none for integers; every bit pattern of
  the right length is a value. Borsh, built for hashing, takes this form ("integers are little endian", sizes
  "written before values as u32") for its stated first goal, "a bijective mapping between objects and their
  binary representations"; MemoryPack's "zero-encoding design" names varint encoding as work other
  serializers pay for.
- **LEB128 varint with ZigZag, canonical checks on read.** Bytes: 22.6 a record here (43% of fixed), 1 to 10
  a value. Checks on read: a bound check and a branch a byte, plus the two canonical checks. Ways one value
  could have two byte forms: overlong padding, which real formats allow (WebAssembly: "0x03 and 0x83 0x00
  both are well-formed encodings for the value 3 as a u8", within ceil(N/7) bytes) and which Protocol Buffers
  does not promise away ("the default serialization is not deterministic"); unused bits in the last byte; and
  the signed mapping (two's complement, where a negative takes "all ten bytes", or ZigZag), which a format has
  to pick and test. Each needs a refusal and a test, and the fuzz run has more to find. Time: 4 to 10 times
  fixed width, over the budget in the later rounds.
- CBOR's shortest-form rule (RFC 8949: the number 7 "might be encoded in multiple different ways" unless a
  protocol asks for the deterministic form) is a third variable-length form with the same cost: one value,
  several forms, a check to refuse all but one. Not timed.
**Sources (opened this session):** https://protobuf.dev/programming-guides/encoding/ ·
https://webassembly.github.io/spec/core/binary/values.html · https://borsh.io/ ·
https://www.rfc-editor.org/rfc/rfc8949.html (sections 1.1 and 3 read; the fetch cut the page before section
4.2, so nothing here rests on it) · https://github.com/Cysharp/MemoryPack (first half of the README read) ·
https://learn.microsoft.com/en-us/dotnet/api/system.io.binarywriter.write7bitencodedint · the measurements
above.
**Chosen:** fixed-width little-endian, for every integer, and so for `Fixed64`'s raw bits, `EntityId`'s two
parts, and (T3 decides their width) length and count prefixes. It is the only option inside the budget on a
busy machine, it has no second form to refuse, and it is what lets a generated struct's size be a constant.
Its cost is size: 2.3 times varint's bytes on this record before compression. Compression is `m2-snapshots`'
(design section 6 compresses chunks), and zero-heavy fixed-width bytes are what it is good at; a command log
of 52-byte records is small either way. T2's acceptance item for overlong and out-of-range varints does not
apply.

### Decision: the reader and writer shape (T1, 2026-12-09)
**Options, writer:**
- **A `ref struct` over a span the caller owns** (variant 1; 8.4 to 13.9 µs). The span is the limit; nothing
  grows. Every caller that does not know its size up front (a command log, a snapshot) has to size, catch
  "full" and retry itself, so each later child writes its own growth loop.
- **A sealed class that owns its buffer** (variant 2; 20.1 to 26.4 µs). The caller passes the size limit;
  the buffer doubles up to it and a write past it is refused; `Clear` keeps the buffer for the next use, so a
  reused writer allocates nothing once it has grown. It can be a field, and is passed to generated and mod
  code as a plain reference. Each call loads and stores the position in the object, which is the 2.4 times
  over variant 1.
- **A `ref struct` over an owning class**, with the length handed back by `Commit` (variant 4; 8.8 to 14.8
  µs) or held as a `ref` to the owner's field (variant 5; 9.3 to 15.9 µs): MemoryPack's shape (its formatters
  take `ref MemoryPackWriter<TBufferWriter>` over an `IBufferWriter<byte>`). As fast as variant 1 and it
  grows, but it is two public types, a forgotten `Commit` loses the bytes silently, and a second writer on
  the same owner keeps writing into the array the first one outgrew. `ArrayBufferWriter<T>` cannot be the
  owner as it is: its documentation shows no maximum size.
**Options, reader:**
- **A `ref struct` over a `ReadOnlySpan<byte>`** (variants 1, 2). Reads an array, a slice of a packet or a
  mapped file alike, lives on the stack, and is passed by `ref`. The limits on a `ref struct` (no field of a
  class, no boxing, no capture by a lambda, not across an `await`) do not bite: every read here is
  synchronous over bytes already in memory, and streams are out of scope.
- **A class over an array** (variant 3). 10 to 25% slower on the whole tick, cannot read a span, and has to
  be allocated or reset per input.
**Bound checks that cannot wrap or throw the wrong exception** (tier L, where a `checked` overflow throws):
every check compares the size wanted with the bytes left, `size > length - position`, where `position` never
passes `length`, so the subtraction cannot wrap; no check computes `position + size`. A length or count read
from input is compared, still unsigned, with the bytes left and the caller's limit before it is narrowed to
`int`. Growth asks `needed > limit - position` first, then doubles with `capacity > limit / 2 ? limit :
capacity * 2`; the prototype grew a writer under a limit of `int.MaxValue` without a wrap. The `TryRead` and
`TryWrite` methods of `BinaryPrimitives` are that same check in one call: the prototype's truncation at every
byte and its full writer were refused through their `false` return (the class page does not document it; the
experiment does).
**What generated code and a mod would call:** `Write(ByteWriter writer, in T value)` and
`Read(ref ByteReader reader)` over the same public methods a mod calls by hand (`writer.WriteInt64(x)`,
`reader.ReadInt64(...)`). Names are T2's; `ByteReader`, `ByteWriter` and `ByteFormatException` are suggested
because `BinaryReader` and `BinaryWriter` would collide with `System.IO` under the repo's implicit usings.
**Sources (opened this session):** https://github.com/Cysharp/MemoryPack ·
https://learn.microsoft.com/en-us/dotnet/api/system.buffers.binary.binaryprimitives ·
https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraybufferwriter-1 ·
https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/ref-struct · the
measurements above.
**Chosen:** the writer is a sealed class that owns its buffer under the caller's limit; the reader is a
`ref struct` over a `ReadOnlySpan<byte>`. The class writer is the one shape with nothing to forget and no
second writer to go stale, and it is inside the budget 3.8 to 5 times over. Its per-call cost is not a cost
the generated path has to pay: with fixed width a struct's size is a constant, so a generated writer can
reserve the struct's bytes once and a generated reader can take them once (variant 6: 4.5 to 7.2 µs, faster
than every per-field shape). Whether to add that entry to the public surface is T5's, with the generator's
shape; it is not built before then.

### Decision: the one format exception and its message (T1, 2026-12-09)
**Options, the type:**
- **Our own sealed exception deriving from `Exception`**, carrying the byte offset and what was being read
  as properties beside the message, as `JsonException` does (`BytePositionInLine`, `LineNumber`, `Path`;
  "public class JsonException : Exception"). A `catch` names exactly this failure, the fuzz tests can tell it
  from every other exception, and a later `econ` verb puts the properties in its `--json` error.
- **Deriving from `FormatException`**, which `BinaryReader.Read7BitEncodedInt` throws for "The stream is
  corrupted". It is documented for "when the format of an argument is invalid", so a caller's
  `catch (FormatException)` around number parsing would take a damaged file for a bad argument.
- **Throwing `InvalidDataException`** ("thrown when a data stream is in an invalid format"). It is sealed, so
  it cannot carry the offset as a property, and .NET's own code throws it too, so "the only exception that
  escapes is ours" could not be tested.
**Options, how the struct and member get into the message:**
- **Each read is handed the name of what it reads** (variant 7): a generated reader passes a constant such
  as `"Command.TargetTick"`, a hand-written one its own name. Measured cost: none (20.2 to 25.8 µs against
  variant 2's 20.1 to 26.4 µs); the name is only touched on the path that throws.
- **Generated code catches and rethrows with the struct and a member number it keeps up to date** (variant
  8): 17 to 37% slower, a `try` in every generated reader, a second exception per failure, and hand-written
  code gets nothing.
- **One size check a struct, with a cold path that works out the member the cut falls in** (variant 6): the
  fastest, but it names a member only for truncation; a `bool` byte of 2 or a negative slot inside a struct
  still needs the name at the read.
**Sources (opened this session):** https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonexception ·
https://learn.microsoft.com/en-us/dotnet/api/system.io.invaliddataexception ·
https://learn.microsoft.com/en-us/dotnet/api/system.formatexception ·
https://learn.microsoft.com/en-us/dotnet/api/system.io.binaryreader.read7bitencodedint · the measurements
above.
**Chosen:** our own sealed exception deriving from `Exception`, thrown for every refusal of the reader and
for a write past the writer's limit, built in one non-inlined place so the read paths stay small. It carries
the byte offset and what was being read as properties. Every read method takes the name of what it reads;
the message adds the kind, so a generated read of a struct's member reports `Command.TargetTick (Int64)`.
Message forms (the prototype's): `At byte 16, reading Command.TargetTick (Int64): needs 8 bytes, 3 left.` ·
`At byte 4, reading Save.Name (Text): length 2147483647 is over the limit of 256.` ·
`At byte 52, expecting the end of input: 3 bytes left.` ·
`At byte 4096, writing Int64: needs 8 bytes, the limit is 4096.` A refusal for a bad value says what was
wrong in place of the byte counts (`a bool byte must be 0 or 1, found 2`). Writes take no name: a full writer
is the caller's own limit, not untrusted input.

**Evidence.** The three sets of prototype runs are summarised in the table; each run printed
`sanity: every refusal threw the format exception` and exited 0, with the checksum compared on every tick.
Fast check after the task: `GREEN in 17.6s` (build, fast tests, guard scan all ok; no notes for review).
Looked at: the prototype's own output (the table's
rows, the bytes a record, the 0 bytes allocated); there is no engine code yet for `econ` to show.

**Follow-ups noticed.**
- T2: a writer limit above `Array.MaxLength` would let growth fail with `OutOfMemoryException` and not the
  format exception; refuse or cap such a limit when the writer is made.
- T5: variant 6 (one check a struct) needs a reserve and a take entry on the public surface, and a cold path
  that names the member a cut falls in; decide it with the generator's shape.
- T8: the budget can be tightened to about 50 µs on these numbers; set it from the real scenario.
- `m2-snapshots`: fixed width is 2.3 times varint's size on this record before compression.
- `tmp/t1-spike/` stays in this worktree, ignored by git, for T5 to time generator shapes beside; it may be
  deleted at any time.

## T2: the reader and writer for the fixed-size kinds, the format exception, the first golden file (2026-12-09)

`git merge origin/main` first: already up to date, and no golden helper on `main` (`git grep -il verified`
finds only rules, a skill, the guard's list and a script), so the repo's own was built.

**What changed.**
- `src/Economicon.Core/ByteWriter.cs`: a sealed class owning a buffer that starts at 256 bytes (or the limit,
  if smaller), doubles up to the caller's limit and is kept by `Clear`. Writes `Byte`, `SByte`, `Int16`,
  `UInt16`, `Int32`, `UInt32`, `Int64`, `UInt64`, `Bool` (one byte, 0 or 1), `Fixed64` (its `Raw`, 8 bytes)
  and `EntityId` (slot as `Int32`, then reuse counter as `UInt32`, 8 bytes), each through
  `BinaryPrimitives.Write*LittleEndian`. A limit below 0 or above `Array.MaxLength` is an
  `ArgumentOutOfRangeException` when the writer is made (T1's follow-up).
- `src/Economicon.Core/ByteReader.cs`: a `ref struct` over a `ReadOnlySpan<byte>`; every read takes the name
  of what it reads; `Remaining`; `ExpectEnd()`. `EntityId` is built through its internal constructor, so its
  public API is as it was.
- `src/Economicon.Core/ByteFormatException.cs` and `ByteFormatRefusal.cs`: the one exception, with `Offset`
  and `What`, worded and thrown in one out-of-line place. Messages, as the tests assert them:
  `At byte 4, reading Order.Tick (Int64): needs 8 bytes, 3 left.` ·
  `At byte 1, reading Order.IsBuy (Bool): a bool byte must be 0 or 1, found 2.` ·
  `At byte 0, reading Order.Buyer (EntityId): a slot cannot be negative, found -1.` ·
  `At byte 4, expecting the end of input: 3 bytes left.` ·
  `At byte 8, writing Int32: needs 4 bytes, the limit is 10.`
- `src/Economicon.Testing/Golden.cs`: `Golden.Verify(actual, name)`, the golden helper (record below).
- `tests/Economicon.Core.Tests/ByteFormat.FixedSizeKinds.verified.txt`: 42 values, every fixed-size kind
  with its edges and one value whose bytes all differ.

**Bound checks.** Every check compares a size with room left (`size > Remaining`, `size > _limit - _length`,
`_buffer.Length > _limit / 2`); none adds a size to a position before it is known to fit.

### Decision: the golden file format and where the helper lives (T2, 2026-12-09)
**Options, format:**
- **Text, one line a value: the kind, the value, its bytes in hex** (`Int32 -1: ff ff ff ff`). A reviewer can
  check each line by hand and a diff shows which value changed; the failure names the line. Same bytes on
  every system rests on `.gitattributes`' `* text=auto eol=lf`: git's page says of `eol` "This setting uses
  the same line endings in the working directory as in the index when the file is checked out", that
  `core.autocrlf` and `core.eol` are consulted only "If the `eol` attribute is unspecified for a file", and
  that "Line endings are normalized to LF in the index every time the file is checked in". The helper writes
  `\n` itself and compares the file's text exactly, so a file that did arrive with other line ends fails
  loudly instead of being forgiven.
- **A raw binary file** (`.verified.bin`; `.gitattributes` already marks `*.bin` binary, so no conversion
  and no text diff). Byte-exact with nothing to normalise, but a change shows as "binary files differ": a
  reviewer cannot tell which value moved or check one by hand, and the test could only report an offset.
  Verify's own convention has both (`*.verified.txt text eol=lf working-tree-encoding=UTF-8`,
  `*.verified.bin binary`); its text files carry a byte order mark, ours do not need one (ASCII only).
**Options, how the helper finds the file:**
- **Beside the test's source file, from `[CallerFilePath]`.** Verify's default does the same ("The full path
  to the file that the test existed in at compile time"). Works wherever tests run from the checkout they
  were built in: the gate and CI both do (`ci.yml` builds and tests in one job; no `PathMap` or
  `ContinuousIntegrationBuild` is set). A received file lands beside the golden one, where it is looked at.
- **Copied to the output folder by the project file and read from `AppContext.BaseDirectory`.** Survives
  running tests from another place, which nothing here does; costs an item per test project and puts the
  received file under `bin/`.
**Sources (opened this session):** https://git-scm.com/docs/gitattributes (first 40k characters read; the
`binary` macro's expansion came from the part the fetch summarised, so nothing rests on it beyond the
repo's own `*.bin binary` line, which this format does not use) · https://github.com/VerifyTests/Verify ·
https://github.com/VerifyTests/Verify/blob/main/docs/naming.md ·
https://github.com/VerifyTests/Verify/blob/main/docs/build-server.md · this repo's `.gitattributes` and
`.github/workflows/ci.yml`.
**Chosen:** hex text in `<name>.verified.txt` beside the test's source file, found by `[CallerFilePath]`,
compared exactly through `Economicon.Testing.Golden.Verify`. On a difference or a missing file it fails,
names the first line that differs, and leaves what the test produced in `<name>.received.txt` (git-ignored);
it never writes the golden file. It lives in `Economicon.Testing` because the generator's tests, TestMod's
tests (T6, T9) and game repos need it too, and that project is the one every test project already shares.
Verify is not used; only its file naming is followed, since `quality/protected-paths.txt` already matches
`.verified.`.

### Decision: how CsCheck is used (T2, 2026-12-09)
`CsCheck` 5.0.2 was already in `quality/Packages.props`; `tests/Economicon.Core.Tests` now references it.
From its README (https://github.com/AnthonyLloyd/CsCheck, first 40k characters) and the package's own
`CsCheck.xml`: "The default sample size is 100 iterations. Set iter: to change this"; `Sample` runs "across
multiple threads"; a failure prints `Set seed: "..." or -e CsCheck_Seed=... to reproduce`. Round trips run
the default 100 cases with each kind's edges drawn half the time (`Gen.OneOf(edges, any)`); the one-byte-form
property runs 5,000 cases a kind, because a one-byte kind's bad forms are single byte values.

**Evidence.**
- Fast check: `GREEN in 20.3s` at the end of the task (build, fast tests, guard scan ok). The new tests also
  pass in Release, as CI builds them (57 in `Economicon.Core.Tests`, 5 in `Economicon.Testing.Tests`). CI's
  runs of this task's three pushes were still queued when it ended; T4 records the first green one.
- Round trips, CsCheck (`ByteFormatRoundTripTests`): `Byte_`, `SByte_`, `Int16_`, `UInt16_`, `Int32_`,
  `UInt32_`, `Int64_`, `UInt64_`, `Fixed64_`, `EntityId_AnyValue_ReadsBackAsWritten`,
  `Bool_EitherValue_ReadsBackAsWritten`, `WriteInt32_OfAKnownValue_PutsTheLowByteFirst`.
- Refusals (`ByteReaderRefusalTests`, `ByteWriterTests`): a value of each of the 11 kinds cut short; a cut
  inside a later value; bytes left over; a bool byte of 2, 0x80, 0xFF; a slot of -1 and `int.MinValue`; a
  write past the limit, to the limit exactly, under a limit of 0, under a limit doubling steps over.
- One byte form (`ByteFormatOneByteFormTests`): any bytes the reader accepts write back identical, per kind.
- Golden (`ByteFormatGoldenTests`): the file; the sample read and written again is the same bytes; the
  sample cut at every byte is refused in the value the cut falls in.
- Allocation (`ByteFormatAllocationTests`): 0 bytes over 100,000 runs writing and reading every kind after
  1,000 warm-up runs; a writer under a 64 MB limit allocates under 4 KB for one value.
- **The golden test turning red on a one-byte change.** With `WriteBool(true)` changed to write 2:
  `Line 32 is 'Bool true: 01' but the test produced 'Bool true: 02' in golden file
  tests\Economicon.Core.Tests\ByteFormat.FixedSizeKinds.verified.txt.` Reverted; green again.
- **Other tests seen red.** Before the refusals existed: `Expected: <ByteFormatException> But was:
  <System.ArgumentOutOfRangeException>` (cut input, full writer) and `But was: null` (bool byte, negative
  slot, bytes left over); a writer under a 64 MB limit allocated 67,108,920 B. By mutation afterwards: `Clear`
  dropping the buffer gave 28,000,000 B where 0 was expected; `ReadBool` taking 2, and then 0x37, as true
  failed the one-byte-form property (`Set seed: "9CmzG7UeJTYf"`, `"7-2obNZ9nkCg"`).
- **A weak test found and fixed.** The first one-byte-form property (100 cases, 2 not among its chosen
  bytes) passed with `ReadBool` taking 2 as true. It now runs 5,000 cases a kind with 2 among the chosen
  bytes, and catches both mutations above.
- **Looked at:** the golden file, all 42 lines by hand (low byte first, two's complement, `Fixed64.One` as
  `00 00 00 00 01 00 00 00`, an ID as slot then reuse counter), and the refusal messages above as the tests
  print them. There is no `econ` verb for this goal to show (goal.md, *Visibility*).

**Notes for review, one reason each.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `ByteReader`, `ByteWriter` and
  `ByteFormatException`, the public surface goal.md asks for.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt`: declares `Golden.Verify`, the golden helper.
- `tests/Economicon.Core.Tests/ByteFormat.FixedSizeKinds.verified.txt`: the goal's first golden file, new.
- Not listed by the gate: `tests/Economicon.Core.Tests/Economicon.Core.Tests.csproj` references `CsCheck`
  (pre-approved in `quality/Packages.props`, named by goal.md); `.gitignore` ignores `*.received.*`.

**Decisions logged as assumptions:** A7 (golden files are text), A8 (the exception's public constructor),
A9 (a writer's limit is checked when it is made).

**Follow-ups noticed.**
- T3: `ByteReader` has no public `Position`; the count and length kinds will need the offset internally
  only, so add it to the public surface only if a caller needs it.
- T5: time the real `ByteReader` and `ByteWriter` beside T1's prototype numbers; they take and reserve a
  slice per value (`Take`, `Reserve`) where the prototype called `TryRead`/`TryWrite`.
- T4: the fuzz record should say why 100 default cases are too few for single-byte rules (seen here).
- `Golden.Verify` leaves a `.received.txt` behind after a failure until someone deletes it; it is ignored by
  git and a passing run does not remove it.
