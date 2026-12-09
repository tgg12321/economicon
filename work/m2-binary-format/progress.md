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

## T3: the variable-length kinds, their limits and their refusals (2026-12-09)

`origin/main` was already merged (`git merge-base --is-ancestor origin/main HEAD`). CI's three runs of T2's
pushes are green (runs 48269591757, 48270168409, 48270509374); this task's two were in progress when it ended.

**What changed.**
- `ByteWriter`: `WriteText`, `WriteNamespacedId`, `WriteBlock`, `WriteRawBytes`, `WriteCount`. A text, an ID
  and a block are an unsigned 32-bit length, low byte first, then the bytes; the length and the bytes are
  reserved together, so a write that does not fit leaves neither. A count is the same 32-bit number alone;
  raw bytes are the bytes alone.
- `ByteReader`: `ReadText(name, maxBytes)`, `ReadNamespacedId(name)`, `ReadBlock(name, maxBytes)`,
  `ReadRawBytes(name, length)`, `ReadCount(name, limit, smallestElementSize)`. A block and raw bytes come
  back as a view of the input (`ReadOnlySpan<byte>`), not a copy.
- `ByteLimits`: the default limits, in one place (record below).
- `ByteFormatRefusal`: four more wordings. Messages, as the tests assert them:
  `At byte 4, reading Save.Name (Text): length 5 is over the limit of 4.` ·
  `At byte 0, reading Save.Name (Text): needs 100 bytes after its length, 5 left.` ·
  `At byte 0, reading Save.Name (Text): its bytes are not valid UTF-8.` ·
  `At byte 0, reading Order.Good (NamespacedId): 'grain' is not an ID: it has no colon.` ·
  `At byte 0, reading Market.Orders (Count): count 5 is over the limit of 4.` ·
  `At byte 0, reading Market.Orders (Count): 3 elements need at least 24 bytes, 16 left.` ·
  `At byte 1, reading Save.Checksum (RawBytes): needs 32 bytes, 5 left.` ·
  `At byte 0, writing Text: needs 9 bytes, the limit is 8.`
- `tests/Economicon.Core.Tests/ByteFormat.VariableSizeKinds.verified.txt`: 17 values of the new kinds. The
  golden sample that is read back, written again and cut at every byte is now both files' values together.

**Bound checks.** A length or count is compared while still a `uint`, first with the caller's limit and then
with the bytes left (`length > (uint)Remaining`), and becomes an `int` only after both; a count is compared
with `Remaining / smallestElementSize`, never multiplied (the product is formed only for the message, in 64
bits, where `uint` times `int` always fits). The writer adds a length and its 4-byte prefix as a `long`.

### Decision: the length prefix of text and byte blocks, and the count kind's form (T3, 2026-12-09)
**Options:**
- **An unsigned 32-bit integer, low byte first, counting bytes**, for a text's length, a block's length and
  a count alike. Borsh does exactly this ("sizes of dynamic containers are written before values as u32",
  "integers are little endian", a string is `utf8_encoding(x)` behind `repr(encoded.len() as u32)`). Every
  bit pattern is a length, so there is no second form to refuse; values above `int.MaxValue` can never be
  accepted (a .NET span holds at most `int.MaxValue` bytes) and are refused by the limit check.
- **A variable-length integer**, as Protocol Buffers ("The `LEN` wire type has a dynamic length, specified by
  a varint", "The int32 varint means that the max length of a string is 2GB") and .NET's own
  `BinaryReader.ReadString` ("prefixed with the length, encoded as an integer seven bits at a time") do. One
  to five bytes instead of four, but T1 already ruled a second integer encoding out (one encoding for the
  whole format), and a varint brings back overlong forms to refuse.
- **A signed 32-bit integer**, MemoryPack's form, where negative lengths carry meaning (null, the text
  encoding). Not verbatim: the fetch cut the README before its payload section, so this rests on the tool's
  summary; nothing here depends on it. Our format has no null, so a negative length would only be one more
  thing to refuse.
- **16 or 64 bits.** 16 caps a block at 65,535 bytes, too small for a block inside a save; 64 spends four
  bytes on values no .NET span can hold.
- **The count: the same 32-bit prefix, or a kind of its own shape.** A count differs from a length only in
  its unit, so it has the same form and its own check: against the caller's limit, then against the bytes
  left divided by the smallest element size the caller passes, which must be at least 1 (an element of no
  bytes would let any count fit in no input; Cap'n Proto names that attack: "A list of `Void` values or
  zero-size structs can have a very large element count while taking constant space on the wire").
**Sources (opened this session):** https://borsh.io/ · https://protobuf.dev/programming-guides/encoding/ ·
https://learn.microsoft.com/en-us/dotnet/api/system.io.binaryreader.readstring?view=net-10.0 ·
https://learn.microsoft.com/en-us/dotnet/api/system.io.binarywriter.write?view=net-10.0 ·
https://github.com/Cysharp/MemoryPack (first 40k characters) · https://capnproto.org/encoding.html ·
https://github.com/bincode-org/bincode/blob/trunk/docs/spec.md returned 404 and is not used.
**Chosen:** an unsigned 32-bit prefix, low byte first, for lengths (in bytes) and counts (in elements).

### Decision: how text is checked, and what a block read returns (T3, 2026-12-09)
**Options, reading text:**
- **Check the bytes are well-formed UTF-8, then decode** (`Utf8.IsValid`, "Validates that the value is
  well-formed UTF-8"). RFC 3629: "Implementations of the decoding algorithm above MUST protect against
  decoding invalid sequences"; its example is "the overlong UTF-8 sequence C0 80" read as U+0000, and the
  definition "prohibits encoding character numbers between U+D800 and U+DFFF". Strict UTF-8 is what gives a
  text one byte form.
- **Decode with `Encoding.UTF8`**, which "uses replacement fallback to replace each string that it can't
  encode and each byte that it can't decode": two different inputs would read as one text, and writing it
  back would give other bytes. Microsoft's own caution on `UTF8Encoding`: "For security reasons, we recommend
  that you enable error detection".
**Options, writing text .NET can hold but UTF-8 cannot** (half of a surrogate pair): refuse it
(`Utf8.FromUtf16` with `replaceInvalidSequences: false`, which returns `InvalidData` "if it encounters any
ill-formed sequences") or write the stand-in character. Refused, with `ArgumentException`: the value is the
caller's own, not input, and a stand-in would save a different text from the one in memory.
**Options, a block read:** a view of the input (`ReadOnlySpan<byte>`; nothing allocated, the caller copies
what it keeps) or a new `byte[]` (always a copy, even for a caller that only hashes or forwards the bytes).
The reader is already a view over bytes in memory, so the view costs nothing and cannot outlive the input
(the compiler keeps a span on the stack).
**Sources (opened this session):**
https://learn.microsoft.com/en-us/dotnet/api/system.text.unicode.utf8.isvalid?view=net-10.0 ·
https://learn.microsoft.com/en-us/dotnet/api/system.text.unicode.utf8.fromutf16?view=net-10.0 ·
https://learn.microsoft.com/en-us/dotnet/api/system.text.utf8encoding.-ctor?view=net-10.0 ·
https://learn.microsoft.com/en-us/dotnet/api/system.text.encoding.utf8?view=net-10.0 ·
https://www.rfc-editor.org/rfc/rfc3629 · the experiment: the seven refusal cases of
`ReadText_OfBytesThatAreNotUtf8_IsRefused` (a continuation byte alone, `C0 80`, `E0 80 AF`, `ED A0 80`, a
character cut off, `F4 90 80 80`, `FF`) and the two of `WriteText_OfTextThatIsNotUnicode`.
**Chosen:** strict UTF-8 both ways; a block and raw bytes are read as views.

### Decision: the default limits (T3, 2026-12-09)
**Options:**
- **No defaults; every caller invents a number.** goal.md asks for "a default limit [as] a constant in one
  place".
- **An optional parameter that falls back to the default.** A read with no limit in sight is how a limit
  gets forgotten; goal.md says "every limit is passed in by whoever reads".
- **Public constants a caller passes explicitly** (`ByteLimits`). What others ship: gRPC for .NET accepts 4
  MB by default (`MaxReceiveMessageSize` | 4 MB; send is unlimited); Cap'n Proto's C++ reader "currently
  defaults to a limit of 64MiB" of traversal; Protocol Buffers has only its ceiling ("Any proto in serialized
  form must be <2GiB") and the advice "It's recommended to bound request and response sizes";
  `BinaryReader.ReadString` and `ReadBytes` document no limit at all. None gives a default for one text or
  for a count: Cap'n Proto bounds counts by the bytes they stand for, which is what `ReadCount`'s second
  check does.
**Sources (opened this session):**
https://learn.microsoft.com/en-us/aspnet/core/grpc/configuration?view=aspnetcore-10.0 ·
https://capnproto.org/encoding.html · https://protobuf.dev/programming-guides/proto-limits/ ·
https://learn.microsoft.com/en-us/dotnet/api/system.io.binaryreader.readbytes?view=net-10.0 ·
https://github.com/MessagePack-CSharp/MessagePack-CSharp (first 40k characters: "Secure by default. The
default configuration is the one for untrusted data"; its limits table was past the cut and is not used).
**Chosen:** `ByteLimits.DefaultTextBytes` = 4,096 (a name, a label, a line someone typed),
`DefaultBlockBytes` = 4,194,304 (one message, gRPC's default), `DefaultCount` = 65,536 (at 64 bytes an
element in memory, a list the size of the default block). Only the block's number has a precedent; the other
two are judgment, cheap to change (one constant each, no bytes change), and no reader in the repo passes
them yet. They are engine numbers, not game content: a game sets its own in content in M3.

### Decision: the default (empty) `NamespacedId` (T3, 2026-12-09)
**Options:**
- **One byte form: a length of zero, no bytes, which reads back as the default.** The empty text is not an
  ID under the rule, so a zero length can mean nothing else, and it is the only form the default has. The
  type already gives its default a meaning (`Key`: "The default value's key is 0"), and a struct cannot
  forbid its own default, so stores will hold "no ID" fields.
- **Refused on write.** A reader could then trust every ID it reads to be a real one, but every writer of a
  field that may be unset would need a flag byte of its own (a second place for the two to disagree), and an
  unset field would fail the save that holds it instead of being saved as unset.
**Sources:** `src/Economicon.Core/NamespacedId.cs` (the rule, `MaxLength`, the default's key); the tests
`WriteNamespacedId_OfTheDefault_WritesALengthOfZeroThatReadsBackAsTheDefault`, the golden line
`NamespacedId default: 00 00 00 00`, and the one-byte-form property over IDs.
**Chosen:** a length of zero. A reader that needs a real ID compares with `default`, as it would for any ID
it was handed.

**Evidence.**
- Fast check: `GREEN in 16.5s` (build, fast tests, guard scan ok). 173 byte-format tests pass in
  `Economicon.Core.Tests`.
- Round trips, CsCheck (`ByteFormatRoundTripTests`): `Text_AnyText_ReadsBackAsWritten` (edges: empty, 64
  bytes exactly, two-, three- and four-byte characters, sixteen four-byte characters filling the limit,
  U+0000), `NamespacedId_AnyId_` (the default, `a:b`, one of 128 characters), `Block_AnyBytes_`,
  `RawBytes_AnyBytes_`, `Count_OfElementsThatAreAllThere_`.
- Refusals (`ByteReaderVariableSizeRefusalTests`, `ByteWriterTests`): a length or count over the limit
  (text, block, count, an ID of 129 bytes); one that does not fit the bytes left (text, block, count, raw
  bytes); bytes that are not UTF-8 (7 cases); an ID the rule rejects (3 cases) and one that is not ASCII (3
  cases); one step past each default limit, and a text of exactly the default limit accepted; a negative
  limit, element size of 0 or length (`ArgumentOutOfRangeException`: the caller's own number); writes past
  the writer's limit leaving nothing behind; text that is not Unicode refused on write.
- Prefix edges (`Read_WithALengthOrCountAroundTheLargestItsPrefixHolds_IsRefusedNamingThatNumber`, 50
  cases): `int.MaxValue - 1`, `int.MaxValue`, `int.MaxValue + 1`, `uint.MaxValue - 1`, `uint.MaxValue`, for
  text, block and counts of 1-byte, 8-byte and 2 GB elements, under a limit of 256 and of `int.MaxValue`.
  Each is the format exception (`Assert.Throws` matches the exact type, so an `OverflowException` fails) and
  its message holds the number unwrapped. Exact messages for the two reasons under the widest limit, and
  `2147483647 elements need at least 4611686014132420609 bytes, 12 left.`
- 2 GB claims (`ByteFormatAllocationTests`): 16 bytes claiming `0x7FFFFFFF` and `0x80000000` bytes of text
  and of block are refused under 16,384 B allocated; measured about 1.2 KB, the exception and its message
  (2,098,376 B with a 2 MB buffer added by mutation, less that buffer). Blocks, raw bytes and counts write
  and read at 0 B over 100,000 runs.
- One byte form (`Read_OfAnyChangedEncodingTheReaderAccepts_WritesBackAsTheSameBytes`, 5,000 cases a kind):
  what the writer gives, with one byte replaced, the end cut off or a byte added; over a quarter of the
  cases must be accepted, or the test fails as vacuous.
- Golden: the new file; both files' values read and written again are the same bytes; the sample cut at
  every byte is refused at the start of the value the cut falls in.
- **Seen red.** Against do-nothing stubs: 15 text tests, 58 block, raw-byte and count tests, 10 ID tests
  (`Expected: <ByteFormatException> But was: null`, `Expected is <System.Byte[10]>, actual is
  <System.Byte[0]>`); the default limits against constants of 0 (`length 4097 is over the limit of 0`); the
  golden test with no file. By mutation afterwards, each reverted: bad UTF-8 accepted in short texts fails
  the one-byte-form property (`Set seed: "3vJQqmwRCi7a"`) and the seven refusals; a count written high byte
  first gives `Line 17 is 'Count 3, then its elements 01 02 03: 03 00 00 00 01 02 03' but the test produced
  '...: 00 00 00 03 01 02 03'`; a buffer sized by the claimed length gives `Expected: less than 16384 But
  was: 2098376`.
- **A test input that lied.** `[TestCase("a\uD83Db")]` reached the test with the surrogate half already
  replaced: an attribute's text is stored as UTF-8. The halves are now passed as characters.
- **Looked at:** the new golden file, all 17 lines by hand (`c3 a9`, `e2 82 ac`, `f0 9f 98 80`, `f4 8f bf
  bf`; a length of 258 as `02 01 00 00`; the longest ID as `80 00 00 00` and 128 bytes), and the refusal
  messages above as the tests print them. There is no `econ` verb for this goal to show (goal.md,
  *Visibility*).

**Notes for review, one reason each.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares the five new reads, the five new writes and
  `ByteLimits`, the public surface goal.md asks for.
- `tests/Economicon.Core.Tests/ByteFormat.VariableSizeKinds.verified.txt`: the golden file of this task's
  kinds, new. `ByteFormat.FixedSizeKinds.verified.txt` is as T2 left it.
- Not listed by the gate: `GoldenSample_CutShortAtAnyByte_IsRefusedInsideTheValueTheCutFallsIn` now asks
  that the refusal point at the start of the value that was cut (it asked for "within eight bytes before the
  cut", which a text longer than eight bytes cannot meet). Tighter, not looser.

**Decisions logged as assumptions:** A10 (32-bit lengths and counts), A11 (strict UTF-8), A12 (the empty
ID), A13 (the default limits), A14 (a block is read as a view).

**Follow-ups noticed.**
- T4: `ByteFormatGens` and `ChangedALittle` (in `ByteFormatOneByteFormTests`) are a start for the fuzz
  inputs; the share of changed encodings the reader accepts is what its record asks for.
- A text of more than about 715 million characters would fail in `Encoding.UTF8.GetByteCount` with the
  runtime's own exception before the writer's limit is looked at. Nothing reaches it: such a text is over
  every limit a writer can have.
- After a refusal the reader's position is not defined (past the prefix for a length over the limit); no
  caller reads on after one.
- `ByteReader` still has no public `Position`; nothing needed it.

## T4: fuzz every read kind with random bytes and damaged encodings (2026-12-09)

`origin/main` was already merged (`git merge-base --is-ancestor origin/main HEAD`). CI's runs of T3's three
pushes are green.

**What changed** (tests only; nothing under `src/`).
- `tests/Economicon.Core.Tests/ByteFormatFuzzTests.cs`: two tests over 18 reads each.
  `Read_OfRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory` runs 500 cases a read at every check
  (9,000 in all); `Read_OfManyRandomAndDamagedBytes_...` (`[Category("Slow")]`) runs 100,000 a read
  (1,800,000 in all). A case passes when the read gives a value or refuses with `ByteFormatException`, ends
  within 10 s, and allocates at most 4,096 B plus 4 B for each byte of its input.
- `FuzzedRead.cs`: the reads. Each of the 11 fixed-size kinds, text, `NamespacedId`, block, raw bytes (16,
  the length its caller knows), a count with one-byte elements, a count read as a loader reads a list (the
  widest limit, a `long[]` made for the count before any element is read), and a record of all 17 one after
  another, ended by `ExpectEnd`.
- `FuzzInputs.cs`, `WrittenSample.cs`: the inputs (record below). A written sample carries where its lengths
  and counts stand, so exactly those four bytes can be set.

### Decision: the fuzz inputs, the case counts, and the time and allocation bounds (T4, 2026-12-09)
**Options, inputs:**
- **Random byte arrays alone.** Measured, 20,000 arrays of 0 to 96 random bytes a read: none got past the
  length of a text, a block, a count or an ID (0 read whole, 20,000 refused at the length: three of a
  length's four bytes must be zero), and a record got no further than its first length (19,767) or, for the
  empty input, its first byte (233). They do reach the fixed-size kinds (a bool: 156 read, 19,844 refused).
  goal.md's risk, confirmed: "Random bytes rarely get past the first length check".
- **What the writer gave, damaged**, three inputs in four, the fourth a random array. A valid encoding of
  generated values gets at most one of its lengths or counts set to an edge (half the time) and then at most
  one piece of damage (four times in five): a bit flipped, the end cut off, 1 to 4 bytes added, 1 to 4 bytes
  lost. The prefix is set first, so the damage cannot move the place it is written to. Edges: the true value
  less one and plus one; the bytes that follow it less one, exactly, and plus one; the eight-byte elements
  that follow it, and one more; 0, 1, 0x7F, 0x80, 0xFF, 0x100, 0xFFFF, 0x10000, `int.MaxValue - 1`,
  `int.MaxValue`, 0x80000000, `uint.MaxValue - 1`, `uint.MaxValue`; and each default limit and the ID's
  longest length, with one more of each. Measured over 20,000 mixed cases a read (Release, before the list
  read joined):

  | Read | read whole | refused after its length | refused at a length |
  |------|-----------:|-------------------------:|--------------------:|
  | Text | 2,773 | 1,889 (bytes not UTF-8) | 15,338 |
  | NamespacedId | 2,755 | 2,283 (the ID rule) | 14,962 |
  | Block | 5,159 | 0 | 14,841 |
  | Count | 5,179 | 0 | 14,821 |
  | Record | 2,685 | 3,203 | 14,112 |

  So about a third of the damaged inputs get past the first length check (4,662 of some 15,000 for a text),
  against none of the random ones. Over 100,000 cases a read the share read whole was 13.6% (record), 13.8%
  (ID), 15.0% (text), 22.9% to 27.1% (the counts, block, bool), 52.9% (entity ID), 65.9% to 69.8% (the rest).
  Each test fails unless more than one case in twenty is read whole, so a generator that stopped getting
  inputs through would not pass unnoticed: at 500 cases the lowest share expects 68 and needs 26.
- **A coverage-guided fuzzer in its own process.** A new package and a second harness; goal.md names CsCheck
  as the fuzz tool and a package is the owner's. Not pursued, no source opened.

**Options, the time limit:**
- **Time each case and fail a slow one.** A read that never returns never reaches the comparison.
- **A limit on the whole test** (the gate's `--blame-hang-timeout`, an NUnit timeout). It ends the run but
  names neither the case nor its input.
- **Each case handed to another thread and awaited for 10 s** (`Task.Run`, `Task.WaitAny`). Built first, and
  it failed on CI: run 48276902969, macOS, `Read_OfRandomAndDamagedBytes_...(UInt16): took 2.0s; fast tests
  must take <= 1s`, inside a test that runs the gate on a copy of the repo while other tests build. 500
  hand-overs are 500 waits for a turn on a busy machine (4 ms each there; about 20 µs on this PC). A check
  that only holds on an idle machine is wrong (workflow doc).
- **The whole sample on one thread of its own, and the test thread looking every 100 ms at how long the
  case in hand has run** (`TaskCreationOptions.LongRunning`, so not a thread the pool may be slow to give).
  No hand-over per case: 100,000 record cases take about 1 s, 500 take 5 ms. A read that does not end fails
  the test after 10 s with its input printed; it stays blocked on its thread until the test process ends.

**Options, the allocation bound:** measured per case with `Allocation.Measure(1, 1, ...)` on the thread that
reads, one warm-up read so a first refusal's one-off work is not charged to its input; the sample runs on one
thread (`threads: 1`) in a `[NonParallelizable]` fixture, as `Allocation.Measure` asks. Measured maximum over
20,000 cases a read, Release: 936 to 1,032 B for a refusal of most kinds, 1,888 B for a refused ID (its
message quotes the text), 3,112 B for a record of 284 bytes. The bound is 4,096 B + 4 B a byte of input: a
text is two bytes a character, an ID holds its text, its pack and its name, a list of eight-byte elements is
no larger than the bytes they were read from.

**What CsCheck's documentation says** (the `README.md` and `lib/net10.0/CsCheck.xml` inside the 5.0.2 package
in the NuGet cache, opened this session; the README is the project's own, https://github.com/AnthonyLloyd/CsCheck):
- Sizing: "The default sample size is 100 iterations. Set iter: to change this or time: to run for a number
  of seconds." "threads - The number of threads to run the sample on (default number logical CPUs)."
- Reproducing: a failing sample throws with `Set seed: "0000018ab..." or -e CsCheck_Seed=0000018ab... to
  reproduce (12 shrinks, 3,456 skipped, 4,000 total).`; "seed - paste into `seed:` (or set environment
  variable `CsCheck_Seed`) to replay this exact failure"; "seed - The seed to use for the first iteration";
  "Sample will aggressively shrink any failure down to the simplest example"; "print - A function to convert
  the state to a string for error reporting".
- Experiment: with `CsCheck_Seed=5TqBsy-6oMB1` set, the `Int16` test under the first mutation below failed
  again at once, then shrank on to another one-byte input. The variable seeds every sample in the run, so a
  replay is filtered to one test.
- Why 100 cases are too few here (T2's follow-up): a rule on one value of one byte is drawn in 100 random
  bytes about one run in three (1 - (255/256)^100 = 32%). The planted hang on the bool byte 0x37 was found
  at 500 cases in one run and missed in the next (a bool's first byte is random in about one input in four);
  at 100,000 it cannot be missed.

**Chosen:** one random array to three damaged encodings; 500 cases a read fast, 100,000 slow; 10 s a case,
watched from the test thread; 4,096 B + 4 B a byte. A failure prints the seed, the shrunk input as hex (`5 bytes: 339B00D685`) and what
went wrong, which is enough to make a fixed-input test of it.

**Evidence.**
- Fast check: `GREEN` at the end of the task (build, fast tests, guard scan ok). The 18 fast fuzz tests take
  at most 5 ms each on this PC; all 36 pass in Debug and in Release (5.5 s for the slow 18 together).
- **No defect found.** Over the runs of this task (more than 8 million cases, the statistics runs included)
  no case threw anything but the format exception, overran its time or its memory. So no fixed-input test
  was added.
- **Seen red, by mutation, each reverted** (`git checkout -- src/Economicon.Core/ByteReader.cs`):
  - `Take` skipping its bound check for two-byte values: `Int16`, `UInt16` and `Record` fail with `Set seed:
    "5TqBsy-6oMB1" ... (5 shrinks, 364 skipped, 500 total). 1 bytes: 63 ----> System.ArgumentOutOfRangeException`.
  - A buffer sized by the claimed length before the limit check: `Text`, `Block`, `NamespacedId`, `Record`
    fail with `5 bytes: 339B00D685 ----> Reading Block from 5 bytes allocated 2098352 B, over its bound of
    4116 B.`
  - `ReadBool` never returning for the byte 0x37: `Reading Bool did not end within 10 s. Its input: 73
    bytes: 3775E63C...` The test took 10 s and failed; the run did not hang.
  - `ReadCount` multiplying the count by the element size, wrapping: `8 bytes: 000000606AB36500 ---->
    Reading CountOfInt64s from 8 bytes allocated 12884903144 B, over its bound of 4128 B.` Only the list read
    catches this one: under the default limit of 65,536 a count times eight cannot wrap, and with one-byte
    elements there is nothing to multiply.
  - Inputs that are all random: `Text`, `Block`, `Count`, `NamespacedId` (and the rest with a length) fail
    with `Expected: greater than 25 But was: 0`.
- **A first version that reported badly.** The bounds were NUnit assertions inside the sample; a failure was
  recorded again for each smaller input CsCheck tried ("Multiple failures or warnings in test: 1) ... 7)").
  A case now throws once, and the report is the seed, the input and one reason.
- **A first version that was red on CI** (the hand-over per case, above): run 48276902969 failed in
  `check (macos-latest)` only; Windows, Linux and the native build were green. Fixed by the one-thread
  sample, and the three mutations above were run again against it (same reports).
  https://github.com/tgg12321/economicon/actions/runs/48279066011 (commit `26bf450`, the fuzz tests as they
  now are) is green in all four jobs; 48276482666 (the first fuzz commit) had failed the same way on macOS
  and Linux (`(Byte): took 2.0s`, `(SByte): took 2.0s`).
- **Golden files on three systems.** https://github.com/tgg12321/economicon/actions/runs/48273805972 (commit
  `4d52c39`, both golden files as committed): `check (windows-latest)`, `check (ubuntu-latest)` and
  `check (macos-latest)` are green, each with `[ok  ] tests (all)` (a failed, skipped or missing test makes
  that step red), and `native-aot` is green. The run before it, 48273397385 (`01c8324`), is green too.
- **Looked at:** the failure reports above as a developer would get them, and the share of inputs read whole
  for each read. There is no `econ` verb for this goal to show (goal.md, *Visibility*).

**Notes for review.** None added: the gate lists the same four as after T3.

**Decisions logged as assumptions:** A15 (the fuzz inputs, counts and bounds).

**Follow-ups noticed.**
- T7: a generated reader joins as one more `FuzzedRead` (its copy and its written samples); nothing else in
  the tests changes.
- `ByteFormat.VariableSizeKinds.received.txt` from a T3 mutation run is still in the working folder (ignored
  by git); `Golden.Verify` does not remove it on a pass (T2's follow-up).
- The fuzzed reads pass the default limits (and the widest, for the list). A limit is the caller's own
  number, not input, so it is not fuzzed; T3's fixed tests cover the limits' edges.

## T5: blocked, waits on `m1-determinism-analyzers` reaching main (2026-12-09)

Nothing was built. T5's first criterion: merge `origin/main`, and if `src/Economicon.Analyzers` is not on
`main`, mark the task blocked with this reason and do nothing else. This is not an owner question
(goal.md, *Approach*, step 0), so nothing was added to questions.md.

**Evidence** (after `git fetch origin`, 2026-12-09T10:34Z).
- `origin/main` is at `80a2784` and already merged: `git rev-list --left-right --count HEAD...origin/main`
  gives `13 0`, and `git merge-base --is-ancestor origin/main HEAD` exits 0.
- `git ls-tree --name-only origin/main src/` lists `Economicon.Cli`, `Economicon.Core`, `Economicon.Sim` and
  `Economicon.Testing`: no `Economicon.Analyzers`.
- The project exists on `origin/goal/m1-determinism-analyzers` (head `af31279`, "record T7's numbers, the
  gates and the move to the generator"), and `gh pr list --state open` shows no open pull request, so that
  goal has not been handed over yet.
- Fast check here: `GREEN in 6.8s` (build, fast tests, guard scan ok), with the same four notes for review
  as after T3. CI: run 48279066011 (`26bf450`) green in all four jobs; 48282272296 (the docs commit after it)
  was in progress.

**State.** `plan.json`: T5's `blocked_by` is "waits on `m1-determinism-analyzers` reaching main". T6 to T9
depend on T5, so no task is workable; T1 to T4 pass. `status.md`: `stuck`.

**To pick it up again** (as planned, top of this file): a later session runs `git fetch origin`; if
`git ls-tree --name-only origin/main src/` lists `Economicon.Analyzers`, it sets T5's `blocked_by` back to
`null`, merges `origin/main`, and does T5. The autopilot is restarted by the orchestrating session when
that goal lands.

## T5: spike, the generator's shape (2026-12-09)

`origin/main` (`dbd9eae`) was already merged (`git merge-base --is-ancestor origin/main HEAD` exits 0) and
`src/Economicon.Analyzers` is on it. A throwaway prototype (`tmp/t5-spike/`, git-ignored, never committed;
nothing added to `src/`) holds a real incremental generator built against `Microsoft.CodeAnalysis.CSharp`
5.0.0, an app that times what it generates on the `serialize-load` shape over the shipped `ByteWriter` and
`ByteReader`, and a small program that asks the compiler what the generator's steps did after an edit. No
baseline committed.

### Measurements

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D, Windows 11, .NET 10.0.15 x64 (SDK 10.0.404), Release,
`TieredCompilation=false`; inside the agent job (16 of 32 logical processors, below normal priority), the PC
in use. As in T1 the machine has a quiet and a busy state about 1.8 times apart, every variant alike; the
ranges below span both.

**Scenario:** T1's harness and values unchanged (1,000 records a tick written into a reused writer and read
back, a checksum of every field compared each tick, 200 warm-up and 5,001 measured ticks a round, five rounds
a process, variants interleaved), three JIT processes and three NativeAOT processes (`dotnet publish -r
win-x64 -p:PublishAot=true`), run alternately. The record is a marked `partial struct Command` (command type
`int`, player `int`, target tick `long`, sequence `int`) holding a nested marked `readonly partial record
struct Payload(EntityId, Fixed64, long, int, int)`: 52 bytes. Before timing, each run checked that every
generated shape writes exactly the hand-written bytes, round-trips, and refuses a record cut at every byte
with `ByteFormatException` naming the struct and member (`At byte 28, reading Payload.Price (Fixed64): needs
8 bytes, 2 left.`), and that a struct of every fixed-size kind round-trips and refuses a `bool` byte of 2.

Medians of 1,000 records in µs, lowest to highest round median over the three processes; every variant
allocated 0 bytes:

| Variant | JIT | NativeAOT |
|---------|-----|-----------|
| Hand-written calls, read into locals (T1's variant 7, now on the shipped types) | 14.3 to 27.2 | 12.1 to 24.9 |
| Hand-written calls, read into the struct | 16.2 to 32.7 | 14.0 to 28.9 |
| A: generated static methods, plain | 25.3 to 47.6 | 33.9 to 53.2 |
| A: generated static methods, only the nested struct's asked to inline | 16.6 to 32.9 | 28.9 to 48.9 |
| A: generated static methods, all asked to inline (`AggressiveInlining`) | 15.8 to 29.8 | 13.4 to 24.8 |
| B: the same methods called through a static abstract interface, plain | 25.3 to 43.1 | 33.9 to 54.9 |
| B: through the interface, all asked to inline | 15.8 to 29.3 | 13.4 to 24.9 |
| Block: one size check a struct, members at constant offsets, inlined (needs new public entries) | 5.6 to 10.4 | 6.6 to 11.1 |

T1's hand-written number beside them: variant 7 on the prototype's own types, 20.2 to 25.8 µs (JIT).

What the numbers say. (1) A and B cost the same: a call through a type parameter constrained to a struct
is the direct call. (2) Generated code that is not inlined is 1.5 to 1.6 times hand-written under the JIT
and 2.1 to 2.4 times in the native build, the build games ship as; asked to inline, it is hand-written code
(15.8 against 16.2 µs quiet, 13.4 against 14.0 native). A split run showed where the plain shape loses it:
writing 12.1 to 13.2 µs against 7.3 to 8.1 by hand, reading 13.2 to 19.5 against 8.8 to 9.7. (3) The block
shape is 2.8 times faster again, as T1's variant 6 predicted. **Against the provisional budget (median <=
100 µs, 0 bytes):** the chosen shape (A, inlined) has a margin of 3.4 to 7.5 times; tightening to 50 µs
still holds 1.7 times over its slowest median. T8 sets the number from the real scenario.

### Decision: the generator's shape (T5, 2026-12-09)

**Options, the generated API:**
- **A. Static methods generated into the marked partial struct**: `public static void Write(ByteWriter
  writer, in T value)` and `public static T Read(ref ByteReader reader)`. Nothing else is added to the public
  surface; a nested marked struct is written and read by calling its own pair. Timed above.
- **B. The same two methods as the implementation of a public interface with static abstract members**
  (`IByteFormatted<TSelf>`), so generic code can write or read any marked struct. This is how MemoryPack is
  built ("Serialization code is generated by the C# source generator feature which implements the
  `IMemoryPackable<T>` interface"; its net7.0 build "uses static abstract members"). Microsoft's interface
  page: "The compiler must resolve calls to `static virtual` and `static abstract` methods at compile time";
  they "don't have a runtime dispatch mechanism". Measured: the same time as A, JIT and native, and it
  publishes with NativeAOT with no warning. Its cost is one more public type that nothing in this goal
  calls: the fuzz tests, the benchmark and TestMod all name a concrete struct.
- **C. A generated static class of extension methods beside the struct** (no `partial` needed). It can only
  reach members visible from outside, so it cannot promise that everything a value holds is written. Not
  timed.
- **How the bodies are written:** one call a member on the public writer and reader, or one size check a
  struct with members at constant offsets (the block row). The block form needs a reserve entry on
  `ByteWriter`, a take entry on `ByteReader`, a public span-level codec for each of the eleven kinds (a mod's
  generated code has to call them, and only `Economicon.Core` can make an `EntityId`), and a second,
  per-member body to fall back to so a cut input still names the member. The prototype built `EntityId` with
  `MemoryMarshal.Read`, which the engine could not ship.

**Options, the member order rule:**
- **Declaration order.** Borsh: "structs are serialized in the order of fields in the struct". MemoryPack's
  default: "serializing fields in the order they are declared"; "The order of members can not change for the
  deserialization." Nothing for an author to write, nothing to get wrong, and the generated file shows the
  order.
- **Explicit numbers on every member.** MessagePack for C# (`[Key(n)]`; "Do not reuse the index of a removed
  member") and Protocol Buffers ("This number cannot be changed once your message type is in use because it
  identifies the field in the message wire format") use them because their bytes carry the number or the
  position, which is what lets an old reader skip a new member. This format carries neither (A4, A10: fixed
  width, no tags), so numbers would only stop a move in the source from changing the bytes; adding, removing
  or retyping a member would change them all the same. MemoryPack's numbered, version-tolerant mode "is
  slower" and its "payload size will be slightly larger". Cost here: an attribute on every member, and
  diagnostics for a missing, repeated or skipped number.

**Options, which members and how the reader sets them:**
- **Every instance field, the backing field of an auto-property included**, so the bytes hold all of a
  value's state and equal values have equal bytes; against MemoryPack's "public instance properties or
  fields" with attributes to include and ignore. No opt-out means no attribute and no way to save half a
  value.
- **The reader builds the value with an object initializer** (`new T { A = ..., B = ... }`) inside the
  struct, which sets private members, `init` properties and the properties of a positional record
  ("Init-only property ... can only be assigned in an object initializer"; a positional `record struct` has
  "a read-write property", a `readonly record struct` "an init-only property" per parameter). It cannot set a
  `readonly` field or a get-only property. The alternative, a generated constructor, can, but a struct with a
  primary constructor needs every other constructor to call it, so a positional record would need its
  parameters matched to members. Experiment: the prototype's `Payload` is a positional `readonly record
  struct`, read through its backing fields; its bytes equal the hand-written calls in parameter order.

**What the compiler's guidance says, and what the prototype does about it** (Roslyn's
`incremental-generators.md` and its cookbook):
- "We highly recommend that all generator authors that need to inspect syntax do so by using a marker
  attribute"; `ForAttributeWithMetadataName` "is at least 99x more efficient than
  `SyntaxProvider.CreateSyntaxProvider`". The prototype is driven by it, as `LogMessageGenerator` is.
- "source generator pipelines need to pass along models that are _value equatable_"; "Use `record`s, rather
  than `class`es"; symbols "are never equatable, and including them in your model can potentially root old
  compilations"; "Arrays, `ImmutableArray<T>` and `List<T>`, for example, use reference equality". The
  prototype's model is two records of strings and an array wrapper with value equality; **no symbol, syntax
  node or location leaves the first step.** A record in a netstandard2.0 project needs the `IsExternalInit`
  type declared in the project (twelve characters of code, no package).
- "because semantics can change on basically any edit, the generator driver _must_ rerun your generator":
  the first step re-runs on every edit and an equal model stops the rest. Measured with
  `trackIncrementalGeneratorSteps` (the pages do not describe testing it; this is the experiment): editing
  another file, and adding a comment above the marked structs, gave model `Unchanged` and source output
  `Cached` for both structs; adding a member to the nested struct gave `Modified` for it and `Cached` for
  the struct that holds it. One output per struct, not collected, is what keeps the second cached.
- "If you are also providing a library to your users ... simply have that library include the attribute
  definition": the attribute lives in `Economicon.Core`, as goal.md decided.
- "We do not recommend issuing diagnostics within generators. It is possible, but doing so without breaking
  incrementality is advanced". `LogMessageGenerator` reports from the generator and so will this one, so a
  struct is either written or refused in one place; a refusal is carried in the model as plain values (file
  path and spans), never a `Location`, so the model stays equatable.
- "Require the user to make the class you want to augment be a `partial class`".

**Sources (opened this session):**
https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.md and
https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md (the fetch
returned the first 40,000 characters of each word for word; nothing here rests on the rest) ·
https://github.com/Cysharp/MemoryPack (README, whole) ·
https://github.com/MessagePack-CSharp/MessagePack-CSharp (README, first 40,000 characters) · https://borsh.io/ ·
https://protobuf.dev/programming-guides/proto3/ ·
https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/interface ·
https://learn.microsoft.com/en-us/dotnet/csharp/advanced-topics/interface-implementation/static-virtual-interface-members ·
https://learn.microsoft.com/en-us/dotnet/csharp/misc/cs0282 (CS0282: "There is no defined ordering between
fields in multiple declarations of partial class or struct") ·
https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/classes-and-structs/object-and-collection-initializers ·
https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/record ·
https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.inamespaceortypesymbol.getmembers (does
not state an order; the prototype's bytes matching the hand-written order for a plain struct and a
positional record are the evidence, and T6's golden file freezes it) · the measurements above.

**Chosen:**
- **The marker attribute:** `[ByteFormat]` (`Economicon.Core.ByteFormatAttribute`, public, on structs only),
  beside `ByteReader`, `ByteWriter` and `ByteFormatException`.
- **The generated API: shape A.** Into each marked `partial struct T` the generator writes
  `public static void Write(ByteWriter writer, in T value)` and `public static T Read(ref ByteReader reader)`,
  both `[MethodImpl(MethodImplOptions.AggressiveInlining)]`, one file a struct. Each member is one call on
  the public writer or reader, the same calls a mod writes by hand; a read is handed the constant
  `"T.Member"`, so a refusal reads `At byte 28, reading Payload.Price (Fixed64): ...`. A nested marked struct
  is written and read through its own pair and reports its own name and member; the offset places it in the
  outer value. Inlining is what makes generated code cost what hand-written code costs, most of all in the
  native build; a method the compiler declines to inline is still correct.
- **Not B, not the block form, for now.** No code in this goal would call the interface, and the repo's rule
  is no interface before two callers need it. Either can be added later without changing a byte or the two
  generated signatures: B is a base list on the generated part and one public interface (the first generic
  caller will be `m2-commands-events`' command registry, if it wants one); the block form changes only the
  generated bodies and adds entries to `Economicon.Core`. T1's follow-up asked for the block form to be
  decided here: it is 2.8 times faster and not needed by a budget the per-member form meets 3.4 to 7.5 times
  over.
- **The member order rule: declaration order**, over every instance field (auto-property backing fields
  included, named by their property), statics and constants left out. **What it means for a mod:** moving,
  adding, removing or retyping a member of a marked struct changes the bytes of every value of that type
  already saved. Most such changes make old bytes fail to read; swapping two members of the same size does
  not, and old values then read back swapped. The engine's structs are guarded by golden files; a mod guards
  its own the same way (T9's TestMod test is the pattern), and changes after a save format ships go through
  `m2-saves`' migrations. Explicit numbers can be added later as an optional attribute if moves in the
  source prove to be a real hazard.
- **Refused shapes and diagnostic IDs** (errors, category `ByteFormat`, after the log generator's ECON0110
  to ECON0112; T7 writes the messages, tests and release-tracking entries):
  - `ECON0120`, a member's type is not supported: anything but the eleven fixed-size kinds and a struct
    marked `[ByteFormat]` (so text, `NamespacedId`, arrays, enums, nullable values, tuples, pointers and
    fixed buffers). The message names the struct, the member and its type.
  - `ECON0121`, a member the generated reader cannot set: a `readonly` field or a get-only auto-property.
    The message names the struct, the member and its type, and says to make it settable or `init`.
  - `ECON0122`, a declaration the build cannot write into: not `partial`; nested in a type that is not
    `partial`; generic; a `ref struct`; or instance fields declared in more than one part (CS0282: no
    defined order).
  - A class, or anything else that is not a struct, is refused by the compiler itself (CS0592, from the
    attribute's `AttributeUsage`); T7 tests that it is an error.

**From what `m1-determinism-analyzers` shipped:**
- **Reach.** `quality/Economicon.props` hands `Economicon.Analyzers` to the compiler of every project it
  reaches, tier or none, except the projects named `Economicon.Analyzers*`. A generator added to that
  assembly reaches the three projects that will declare marked structs with no change: a detailed build of
  each shows `/analyzer:...\artifacts\Economicon.Analyzers.dll` on the compiler's command line for
  `src/Economicon.Core`, `tests/Economicon.Core.Tests` and `testmods/TestMod`. **`quality/Economicon.props`
  does not change.** Generator tests (driver-based) go in `tests/Economicon.Analyzers.Tests`, which
  references the assembly as a library; structs that are run go in `tests/Economicon.Core.Tests`.
- **Compiler package.** `Microsoft.CodeAnalysis.CSharp` 5.0.0 (`quality/Packages.props`) carries every API
  the shape needs: the prototype generator is built against exactly that version and uses
  `ForAttributeWithMetadataName`, `WithTrackingName`, `RegisterSourceOutput` and step tracking. No version
  change, no new package.
- **No symbols between steps:** by construction and by the caching run above.
- **NativeAOT.** `dotnet publish App -c Release -r win-x64 -p:PublishAot=true` of the prototype app
  (`IsAotCompatible`, warnings as errors, referencing the Release `Economicon.Core.dll`) finished with no
  trim or AOT warning, and the native binary passed the same checks and gave the NativeAOT column above.

**Evidence.** The prototype's output per run: `sanity: every shape writes the hand-written bytes,
round-trips, and refuses a cut record`, `sizes: Command 52 bytes, Payload 32, EveryKind 79`, the table's
rows, 0 bytes allocated in every row. The caching program's four lines (`New, New` / `Unchanged, Unchanged`
with `Cached, Cached` twice / `Unchanged, Modified` with `Cached, Modified`). Looked at: the generated file
for `Command` (the two methods as described, 5 member lines each) and the messages of the refusals; there
is no engine code for `econ` to show in a spike. Fast check after the task: `GREEN in 36.6s` (build, fast
tests, guard scan ok), with the same four notes for review as after T3 (this task changed no noted file).
CI before the task: run 48301956287 green.

**Decisions logged as assumptions:** A16 (member order), A17 (every field is saved; fields must be
settable), A18 (static methods, no interface yet), A19 (inlined per-member code, no block form yet).

**Follow-ups noticed.**
- T6: the generated `Write` and `Read` are public members of the marked struct. A public marked struct in
  `Economicon.Core` would need them declared in `PublicAPI.Unshipped.txt` if the public API check reads
  generated code; none is planned in `src/` in this goal.
- T6: `LogMethod` already works out the declarations of containing types (`Types`); share that code for
  nested marked structs, do not copy it.
- T8: plain (not inlined) generated code is 34 to 53 µs in the native build, so the benchmark is worth
  running natively once; the budget can still be tightened to about 50 µs on these numbers.
- Later children: a `ByteSize` constant on a marked struct (for `ReadCount`'s smallest element size when a
  list of them is read), the interface (shape B) and the block form are each additive when a caller needs
  them. `m2-commands-events` is the likely first.
- `LogMessageGenerator`'s model is a class holding `ImmutableArray`s, so by the cookbook's rule its output
  is never cached; not this goal's to change.
- `tmp/t5-spike/` and `tmp/t1-spike/` stay in this worktree, ignored by git; they may be deleted at any time.

## T6: the generator, a marked struct gets its writer and reader (2026-12-09)

`origin/main` (`dbd9eae`) merged first (`43f7a39`; it brought one CI setting, no source). Built test-first:
the public attribute `Economicon.Core.ByteFormatAttribute` (structs only) and `ByteFormatGenerator` in
`Economicon.Analyzers`, in the shape T5 chose (A16 to A19): into each marked `partial struct T` the build
writes `public static void Write(ByteWriter writer, in T value)` and `public static T Read(ref ByteReader
reader)`, both asked to inline, one file a struct, one call a member in declaration order, each read handed
the constant `"T.Member"`. Members are every instance field (an auto-property's backing field under its
property's name; statics and constants left out); a member is one of the eleven fixed-size kinds or another
marked struct, which is written and read through its own pair.

**What changed.**
- `src/Economicon.Core/ByteFormatAttribute.cs`, declared in `PublicAPI.Unshipped.txt`.
- `src/Economicon.Analyzers/ByteFormatGenerator.cs` (the pipeline) and `ByteFormatSource.cs` (one marked
  struct read down to its file name and text).
- `src/Economicon.Analyzers/PartialTypeSource.cs`: the header, namespace and enclosing-type wrapping the log
  generator had, moved out so both generators share it (T5's follow-up), with `LogMessageGenerator` and
  `LogMethod` now calling it. Its text ends lines with `\n` on every machine (A21).
- Tests: `tests/Economicon.Analyzers.Tests/ByteFormatGeneratorTests.cs` (the generator driven by the
  compiler), `GeneratorRun.cs` (the run helper `GeneratedByLogMessages` had, now shared by both generators),
  `CompilerWarmUp.cs` (the new generator's first run); `tests/Economicon.Core.Tests/Order.cs`, `Crate.cs`
  (the marked structs the engine's own build generates for), `ByteFormatMarkedStructTests.cs`, and one test
  each added to `ByteFormatRoundTripTests`, `ByteFormatGoldenTests` and `ByteFormatAllocationTests`.

**Acceptance, each against its test.**
- *Attribute and generator, supported members:*
  `Generate_AMarkedStructOfEveryKindAndANestedStruct_WritesAFileAStructThatCompiles` (all eleven kinds and a
  nested positional record; a caller of `Write` and `Read` compiles against what was written),
  `Generate_PrivateFieldsPropertiesAndAKeywordName_WritesCodeThatCompiles`,
  `Generate_AMarkedStructInsidePartialTypesAndNoNamespace_WritesCodeThatCompiles`,
  `Generate_WhatItWritesInATierLAssembly_BreaksNoneOfTheSixDeterminismRules`.
- *Round trip:* `MarkedStruct_AnyValue_ReadsBackAsWritten` (CsCheck; every member drawn at its kind's edges
  as often as anywhere else, `ByteFormatGens.AnyOrder`).
- *Bytes equal the hand-written calls in the documented order:*
  `Write_OfAnyValue_GivesTheBytesOfHandWrittenCallsInDeclarationOrder` (CsCheck) and the golden file
  `tests/Economicon.Core.Tests/ByteFormat.MarkedStructs.verified.txt`
  (`MarkedStructs_WrittenOneValueALine_AreTheBytesOfTheGoldenFile`): an `Order` whose bytes count up from 01
  reads `01 02 ... 1e 01 20 ... 3f`, checked by hand before it was committed. `Order` mixes fields with
  `init` and `set` properties, so the file also shows a property's bytes sit where the property is declared.
- *A truncated input names the struct and member:*
  `Read_OfAValueCutShortAtAnyByte_IsRefusedNamingTheStructAndMemberTheCutFallsIn` (all 63 cuts, the offset
  and `What` of each), `Read_OfAValueCutShortInsideAMember_SaysWhereWhatAndHowManyBytes` (`At byte 31,
  reading Order.Price (Fixed64): needs 8 bytes, 4 left.`),
  `Read_OfAValueCutShortInsideANestedStruct_NamesTheNestedStructAndItsMember` (`At byte 55, reading
  Crate.Weight (Int64): needs 8 bytes, 5 left.`).
- *0 bytes after warm-up:* `WriteAndRead_OfAMarkedStruct_AfterWarmUpAllocateNothing` (1,000 warm-up and
  100,000 measured runs, each read back and compared), green in Debug and in Release.
- *The generated code is committed and holds nothing it must not:*
  `Generate_AMarkedStructOfEveryKindAndANestedStruct_WritesTheCodeOfTheGoldenFiles`
  (`tests/Economicon.Analyzers.Tests/ByteFormatGenerator.Order.verified.txt` and `.Crate.verified.txt`) and
  `..._WritesNoFloatingPointMathRandomOrReflection`.

**Red first.** The first test failed on the empty generator with `error CS0117: 'Order' does not contain a
definition for 'Write'` (and `'Read'`). The three golden tests were red for want of their files, which were
read by hand before being committed. The run-time tests were written after the generator, so each was seen
red under a mutation of it, then the generator restored (`git status` clean for `src/`):
- the writer emitting members in reverse order: 6 of 7 red (the round trip, the hand-written bytes, the
  golden bytes at line 2, the every-byte cut test, the nested-struct cut test, and the allocation test's
  read-back count);
- each read named by a string built per call, without the member: 4 of 7 red (the three cut tests and the
  allocation test).

### Decision: what the generator's pipeline carries, and where the committed generated code comes from (T6, 2026-12-09)

**Options, what leaves the first step:**
- **Records of strings with an array wrapper that compares by value** (T5's prototype, the cookbook's
  advice as T5 quoted it: "pass along models that are value equatable"). Needs an `EquatableArray` type and
  an `IsExternalInit` declaration in the netstandard2.0 project, about 40 lines that exist only to make the
  model compare equal; the text is then built only when the model changes.
- **The file itself: its name and its text, a pair of strings.** A pair of strings compares by value with
  nothing added, and holds no symbol, node or location. The text is rebuilt whenever the compiler re-runs
  the first step (any edit), which is a few dozen short strings a marked struct.
**Experiment (a throwaway test over the shipped generator, deleted after):** with step tracking on, two
marked structs gave output reasons `New; New` on the first run, `Cached; Cached` after another file was
added, `Cached; Cached` after a comment was added above the structs, and `Cached; Modified` after a member
was added to the nested struct. So the pair caches exactly as the prototype's records did.
**Chosen:** the pair of strings. Same caching, no supporting types. If T7's refusals need more than one
value a struct, they are carried the same way, as plain values.

**Options, the committed generated code:**
- **Run the generator through the compiler over a source string in `Economicon.Analyzers.Tests`** and
  compare what it wrote with the golden files. No build setting, and the same test project already drives
  the log generator this way.
- **Have the real build of `Economicon.Core.Tests` emit its generated files** (`EmitCompilerGeneratedFiles`)
  and compare those. The files would be the ones that run, but a build setting would be writing into the
  test folder on every build, and a stale file could pass.
**Chosen:** the first. To see that the real build writes the same thing, `Economicon.Core.Tests` was built
once with `-p:EmitCompilerGeneratedFiles=true` into a scratch folder: its `Order.ByteFormat.g.cs` is the
golden file's text with the test project's namespace and member shapes. The scratch folder was deleted.

**Sources:** T5's record above (the compiler's guidance, quoted there from pages opened in that session; no
page was opened in this one), `LogMessageGenerator` and its tests in this repo, and the two experiments
described here.

**Looked at.** The generated file of the real build (above); the two golden files of generated code, read
line by line; the golden bytes; the messages of the two cut refusals. There is no `econ` verb for this
child (goal.md, *Visibility*): what it adds is seen through these errors and the committed generated code.

**Evidence.** Fast check after the task: `GREEN in 17.8s` (build, fast tests, guard scan ok).
`Economicon.Analyzers.Tests`: 275 passed; `Economicon.Core.Tests` byte format tests: 88 passed. The new
tests also pass in Release. CI before the task: run 48301956287 green. Run 48310257547 (the generator's commit, with the merge of
`origin/main`) is green in all four jobs; 48311263121 was in progress when this was written. Run
48308493846 (T5's notes commit, no code of this task) failed on Windows alone in
`ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`, a timing test of
`Economicon.Quality.Tests` that this goal does not touch; it passed here 3 times of 3 in Release and the
newer run is green, so nothing was changed for it.

**Notes for review, one reason each.**
- `src/Economicon.Analyzers/PartialTypeSource.cs:15` and `:17`: the `// <auto-generated/>` header constant
  and its comment, moved unchanged from `LogMessageGenerator.cs`; nothing new is switched off.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `ByteFormatAttribute` and its constructor.
- `tests/Economicon.Analyzers.Tests/ByteFormatGenerator.Order.verified.txt`, `.Crate.verified.txt`: new, the
  generated code of a test struct (a *Done when* item).
- `tests/Economicon.Core.Tests/ByteFormat.MarkedStructs.verified.txt`: new, the bytes of the marked structs.
- The other noted files (`Economicon.Testing`'s public API, the two golden files of T2 and T3) were not
  touched by this task.
- Not in the notes, for completeness: `tests/Economicon.Analyzers.Tests/Economicon.Analyzers.Tests.csproj`
  now references `Economicon.Testing`, for the golden helper. `GeneratedByLogMessages.Run` became
  `GeneratorRun`; no test was removed, renamed or loosened.

**Decisions logged as assumptions:** A20 (the pipeline carries the file's name and text), A21 (generated
files use one line end everywhere), A22 (the committed generated code is of a struct in a test's source
string).

**Follow-ups noticed.**
- T7: a marked struct with a member of no fixed-size kind gets nothing written today
  (`Generate_AStructHoldingAMemberWithNoFixedSize_WritesNothing`), so a call to its `Write` fails with the
  compiler's CS0117; ECON0120 replaces that silence, and that test then asserts the diagnostic. The other
  refused shapes (not `partial`, generic, a `ref struct`, a `readonly` field, fields in two parts) fail
  today with the compiler's own errors or are written wrongly; T7 refuses each.
- T7: check a struct with a primary constructor that is not a record: a captured parameter is state no
  field symbol shows, so it must be refused or shown to be written. Also a member named `Write` or `Read`
  (the compiler's CS0102 today).
- T7: `ByteFormatGens.AnyOrder` and `ByteFormatGoldenTests.CopyOrder` are there for the generated reader's
  `FuzzedRead`. The caching experiment above is the shape of T7's caching test.
- A marked struct named after a C# keyword (`@event`) is written with the bare name and does not compile;
  the shared `PartialTypeSource.Header` has done so for log methods' types since M1. Nothing reaches it.
- The repo's own analyzers ask a struct for `[StructLayout]` (MA0008) and refuse `in` on a struct that is
  not `readonly` (RCS1242) in hand-written code; the generated `Write(ByteWriter, in T)` is exempt as
  generated code. T9: TestMod's struct needs the layout attribute too.

## T7: the generator's compile errors, its caching proof, and fuzzing a generated reader (2026-12-09)

`origin/main` first: nothing new on it since T6's merge (`git log HEAD..origin/main` is empty). Built
test-first.

**What changed.**
- `src/Economicon.Analyzers/ByteFormatRefusal.cs`: the three build errors T5 named, category `ByteFormat`.
  `ECON0120` a member of a type with no fixed size; `ECON0121` a member the generated reader cannot set (a
  `readonly` field, a property with no setter); `ECON0122` a declaration the build cannot write into (not
  `partial`, inside a type that is not `partial`, generic or inside a generic type, a `ref struct`, members
  in more than one part, a primary constructor on a struct that is not a record). Each has its line in
  `AnalyzerReleases.Unshipped.md`.
- `ByteFormatSource.Of` now gives the file or the refusals; `ByteFormatGenerator` has a second output that
  reports them. A struct with a refusal gets no file.
- Tests: `ByteFormatRefusalTests.cs` (32), `ByteFormatGeneratorCachingTests.cs` (3) and
  `GeneratorRun.OutputsOfASecondRun` in `tests/Economicon.Analyzers.Tests`; a refused struct added to
  `CompilerWarmUp`; `FuzzedRead.OfAMarkedStruct` in `tests/Economicon.Core.Tests`, also placed inside the
  record of every kind.

**Acceptance, each against its test.**
- *Each refused shape is a compile error naming the struct, the member and its type, a test per diagnostic:*
  `Generate_AMemberOfATypeWithNoFixedSize_NamesTheStructTheMemberAndItsTypeWhereItIsDeclared` and eleven
  cases of `Generate_AMemberTheByteFormatHasNoKindFor_IsRefusedNamingItsType` (ECON0120: text, `NamespacedId`,
  array, enum, nullable, tuple, `char`, `double`, pointer, fixed buffer, an unmarked struct, a property);
  `Generate_AReadonlyField_...`, `Generate_APropertyWithNoSetter_...`, `Generate_AFieldOfAReadonlyStruct_IsRefused`
  (ECON0121); `Generate_AStructThatIsNotPartial_...`, `..._InsideATypeThatIsNotPartial_...`,
  `Generate_AGenericStruct_IsRefused`, `..._InsideAGenericType_...`, `Generate_ARefStruct_IsRefused`,
  `Generate_MembersDeclaredInTwoParts_IsRefused`, `Generate_AStructWithAPrimaryConstructorThatIsNotARecord_IsRefused`
  (ECON0122). `Generate_EveryBadMemberOfOneStruct_IsReportedRatherThanOnlyTheFirst`. A class:
  `Generate_AMarkedClass_IsTheCompilersOwnError` (CS0592). What is not refused, so the rules are not wider
  than they say: `Generate_AMemberTheGeneratedReaderCanSet_IsWritten` (5 cases) and
  `Generate_ASecondPartThatHoldsNoMember_IsWritten`.
- *Release tracking:* the three lines in `AnalyzerReleases.Unshipped.md`. The build is the test: without
  them it stopped with `error RS2000: Rule 'ECON0120' is not part of any analyzer release` (and 0121, 0122).
- *An edit that touches no marked struct leaves the output steps cached:*
  `Generate_AgainAfterAnotherFileIsAdded_LeavesEveryOutputCached`,
  `Generate_AgainAfterAnEditBelowTheMarkedStructsInTheirFile_LeavesEveryOutputCached` (both with a refused
  struct: 4 outputs, all `Cached`), `Generate_AgainAfterACommentIsAddedAboveTheMarkedStructs_LeavesEveryFileCached`,
  and the other side, `Generate_AgainAfterAMemberIsAddedToOneStruct_WritesThatStructAgainAndNoOther`
  (`Cached, Modified`).
- *T4's fuzz inputs through a generated reader:* `Read_OfRandomAndDamagedBytes_...(MarkedStruct)` (500 cases,
  fast) and `Read_OfManyRandomAndDamagedBytes_...(MarkedStruct)` (100,000 cases, slow), same rules and bounds
  as every other read; `Order` is also read inside `(Record)` now, after a count and an ID that move it.
  Slow tier, Release: `Passed: 19` in 4 s (1,900,000 cases). No defect found.
- *Golden files hold the encoding of the generated structs the tests declare:* `Order` and `Crate` are the
  only marked structs any test project declares; `ByteFormat.MarkedStructs.verified.txt` holds them
  (`MarkedStructs_WrittenOneValueALine_AreTheBytesOfTheGoldenFile`, T6). This task declared none.

**Red first.** The refusal tests: 28 of 32 red on T6's generator (nothing reported), the 4 green being the
compiler's own errors. The caching tests passed as soon as they were written, so each was seen red under a
mutation, then `src/` restored:
- the refusal keeping the compiler's `Location` beside its plain values: the edit-below test red (the
  refusal was made again);
- the generated text carrying its struct's line number: the comment-above test red.
The fuzz case, under a generator mutated to write a bool read that throws `InvalidOperationException` on a
byte that is neither 0 nor 1: `(MarkedStruct)` and `(Record)` red, each printing the input and
`Set seed: "faIZG8f91p5e"` to run it again.

### Decision: how a refusal is reported and carried through the generator (T7, 2026-12-09)

**Options, where the errors come from:**
- **A separate analyzer.** The cookbook, *Issue Diagnostics*: "We do not recommend issuing diagnostics
  within generators. It is possible, but doing so without breaking incrementality is advanced topic beyond
  the scope of this cookbook. Instead, we suggest writing a separate analyzer for reporting diagnostics."
  Here the rule for what is refused would then live twice, in the analyzer and in the generator that must
  write nothing for the same struct, and the two could disagree.
- **The generator, with the compiler's `Location` in what it hands on.** The cookbook, *Pipeline model
  design*: symbols "are never equatable", and of syntax nodes, "The previous bullet applies to `Location`s as
  well." Experiment: the first mutation above; an edit elsewhere in the file made the refusal again.
- **The generator, with the location as plain values** (the file path, a `TextSpan`, a `LinePositionSpan`),
  rebuilt with `Location.Create` when the error is reported. Neither page mentions it; the evidence is the
  tests (every output `Cached` after another file is added and after an edit below the structs) and a real
  build, which prints `ThrowawayLabel.cs(11,25): error ECON0120: ...` at the member.
**Options, how several refusals of one struct pass on:**
- **An array wrapper that compares by value.** The cookbook: "Arrays, `ImmutableArray<T>` and `List<T>`, for
  example, use reference equality"; "We suggest that most generator authors use a wrapper type around
  arrays". About 30 lines that exist only for this.
- **`SelectMany` over the array, one refusal an item.** The design page, *Comparing Items*: "By default the
  host will use `EqualityComparer<T>` to determine equivalence." It does not say how the items of a
  `SelectMany` are compared; the caching tests are the evidence that each refusal is kept. The file goes
  down its own branch as the pair of strings A20 chose.
**Testing it:** the cookbook recommends the `Microsoft.CodeAnalysis.Testing` packages, which this repo does
not have (a new package is the owner's). Neither page mentions step tracking; the compiler package already
here gives `GeneratorDriverOptions(trackIncrementalGeneratorSteps: true)` and `TrackedOutputSteps`, as T5's
and T6's experiments used.
**Sources (opened this session):**
https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md ·
https://raw.githubusercontent.com/dotnet/roslyn/main/docs/features/incremental-generators.md · the
experiments above.
**Chosen:** the generator reports, as `LogMessageGenerator` does, so a struct is written or refused in one
place; a refusal is a record of plain values (no `IsExternalInit` needed: it has no `init` member), passed
on by `SelectMany`. A20 holds: nothing was added to make the model compare equal.

**Looked at.** The three errors as a real build prints them, from a throwaway file in
`tests/Economicon.Core.Tests` (deleted after): `ThrowawayLabel.cs(11,25): error ECON0120: Struct
'ThrowawayLabel' holds 'Good' of type 'Economicon.Core.NamespacedId', which the byte format has no fixed-size
kind for: ...`, `(12,26): error ECON0121: ... which the generated Read cannot set ...`, `(17,17): error
ECON0122: The byte format of struct 'ThrowawayPlain' cannot be written: it is not partial ...`. The members
the compiler lists for a struct with a primary constructor: `Field:<quantity>P` is among them, a field no
source can name, which is why that shape is refused rather than written. There is no `econ` verb for this
child (goal.md, *Visibility*): the generator's errors are its visible surface.

**Evidence.** Fast check after the task: `GREEN in 21.3s` (build, fast tests, guard scan ok).
`Economicon.Analyzers.Tests`: 310 passed; `Economicon.Core.Tests` byte format tests, fast: 71 passed. CI
before the task: run 48311263121 green in all four jobs; the runs of this task's two pushes (48313523313,
48313867778) were queued when this was written.

**Notes for review, one reason each.** The check's list is T6's, unchanged: this task touched none of the
noted files. Not in the list, for completeness:
`ByteFormatGeneratorTests.Generate_AStructHoldingAMemberWithNoFixedSize_WritesNothing` was removed because
the task changes that behavior from silence to ECON0120;
`Generate_AMemberOfATypeWithNoFixedSize_NamesTheStructTheMemberAndItsTypeWhereItIsDeclared` asserts the same
"nothing written" and the error.

**Decisions logged as assumptions:** A23 (errors come from the generator, carried as plain values), A24 (a
primary constructor is refused unless the struct is a record), A25 (a member named `Write` or `Read` is left
to the compiler's own error).

**Follow-ups noticed.**
- A marked struct that holds a refused marked struct is still written, so the compiler adds CS0117 ("does
  not contain a definition for 'Write'") in the generated file beside the inner struct's ECON error. The
  build fails either way and the ECON error says why.
- A member whose type does not bind (a typo) gets ECON0120 beside the compiler's CS0246.
- T9: TestMod's struct needs `[StructLayout]` (T6's note) and is the mod-side proof of these errors' reach.

## T8: `serialize-load` on the generated record, its first baseline, the generated code run natively in CI (2026-12-09)

`origin/main` first: nothing new on it (`git log HEAD..origin/main` is empty after a fetch). Built test-first.

**What changed.**
- `src/Economicon.Cli/SerializeLoadRecord.cs`, `SerializeLoadPayload.cs`: two marked structs, a positional
  record each. The record is design 4.7's header (command type `int`, player `int`, target tick `long`,
  sequence `int`) holding the 32-byte payload (an `EntityId`, a `Fixed64`, a `long`, two `int`): 52 bytes. It
  is the scenario's own record, not the engine's command, which is `m2-commands-events`'s.
- `src/Economicon.Cli/SerializeLoad.cs`: the tick. It stamps the tick number into 1,000 records made in the
  constructor, writes them through the generated `Write` into a `ByteWriter` it keeps (limit exactly 52,000
  bytes), reads each back through the generated `Read`, compares it with the record written (`!=`, every
  member) and throws on the first that differs, then asks for the end of input.
- `src/Economicon.Cli/EngineSuite.cs`: `engine:serialize-load`, the suite's sixth scenario, 100 warm-up and
  10,001 measured ticks, its budget, and what it produced (the count of records read back as written).
- `benchmarks/Economicon.Benchmarks/SerializeLoadCheck.cs` and `Program.cs`: the flag `--serialize-load`.
- `.github/workflows/ci.yml`: one step in the NativeAOT job.
- `benchmarks/baselines.jsonl`: one line added.
- Tests: `tests/Economicon.Cli.Tests/SerializeLoadTests.cs` (5), three in `EngineSuiteTests.cs`,
  `tests/Economicon.Benchmarks.Tests/SerializeLoadCheckTests.cs` (4), two in `ProgramTests.cs`, and the golden
  file `tests/Economicon.Benchmarks.Tests/SerializeLoad.Sample.verified.txt`.

### Measurements

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D, Windows 11, .NET 10.0.15 x64, Release,
`TieredCompilation=false`; inside the agent job (processors 16-31, below normal priority), other agents'
builds and the owner's own programs running on and off. `src\Economicon.Cli\bin\Release\net10.0\econ.exe bench
engine --json`, each run its own process; 1,000 records a tick, 10,001 measured ticks; every run allocated 0
bytes and produced `10101000`. Times in µs.

| Runs | Median | 99th percentile | Maximum |
|------|--------|-----------------|---------|
| Five, PC quiet | 14.5 in all five | 14.7 to 16.7 | 20.9 to 67.5 |
| Five, with 16 busy loops started on the 16 processors the run may use | 28.4 to 30.7 | 35.0 to 55.6 | 2,071 to 31,584 |
| Five stored by `--record` (one beside other work, four quiet) | 14.5 to 15.8 | 14.9 to 28.3 | 25.3 to 166.8 |
| Three after the baseline, exit 0, `6 passed, 0 failed` | 14.5 to 14.7 | 15.6 to 28.2 | 36.9 to 201.1 |
| Three of `econ` published with NativeAOT (`-r win-x64 -p:PublishAot=true`) | 17.3 to 18.0 | 19.0 to 21.9 | 23.5 to 60.5 |

Between the first and the second `--record` run the PC was busy with other work (other agents' `dotnet`
processes): four runs measured medians of 16.0 to 26.2 µs and worst ticks of 3.2 to 39.2 ms, were over budget,
and were not stored, which is what `--record` does with a run outside its budget. In the same minutes three
plain runs of the suite had `diag-load`, `fixed-math`, `dmath`, `rng-draws` and `entity-ids` over their budgets
too, so it was the machine and not this scenario.

**T1's hand-written number beside the final one.** T1, hand-written record code on the prototype's own types
(variant 7: the class writer, the `ref struct` reader, each read named): 20.2 to 25.8 µs. T5, hand-written
calls on the shipped types: 14.3 to 27.2 µs; T5's generated prototype, inlined: 15.8 to 29.8 µs. Final, the
generated record in `econ bench`: **14.5 µs** on the quiet PC (14.3 to 14.8 in every quiet run), to 30.7 µs
with every allowed processor kept busy, 17.3 to 18.0 µs in the native build; 0 bytes a record everywhere.
Against the provisional 100 µs: 6.9 times inside it when quiet, 3.3 times when loaded.

**The baseline:** `{"scenario":"engine:serialize-load", ... "logicalProcessors":16,"medianNanoseconds":14600,
"percentile99Nanoseconds":16700,"maximumNanoseconds":64100}`, the median of the five stored runs, written by
the fifth `--record` run. `git diff` of `benchmarks/baselines.jsonl` showed that one added line and nothing
else: no stored baseline was touched.

### Decision: where `serialize-load` lives, its suite, and how the NativeAOT job runs the generated code (T8, 2026-12-09)

**Where and which suite.** In `src/Economicon.Cli` beside the five loads the engine already has, in the suite
`engine`: `econ bench engine` is the command the owner already runs, `--against` and the baseline file cover
it with nothing new, and the generator reaches `Economicon.Cli` as it reaches every project (T5's record).
The alternative, a suite of its own, would be a second command to remember for one scenario.
**Options, the native run:**
- **`econ bench engine` in the natively published `econ`** the job already has. It judges times, and a
  hosted runner has no baseline (a missing baseline is exit 1) and ticks too noisy to judge (the job's own
  comment on `diag-load`). It also prints no bytes to compare. Measured here on the owner's PC instead: the
  table's last row.
- **A new `econ` verb** that writes and reads a value. goal.md's *Out* excludes a verb that decodes bytes,
  and a verb only CI calls is surface nothing else needs.
- **The benchmark program the job already publishes natively** (`benchmarks/Economicon.Benchmarks`), with a
  flag of its own, as `--allocation-only` is for `diag-load`. It needs no new project and no new publish
  step. With `--serialize-load` it runs 110 ticks of the scenario (110,000 records, each compared with
  what was written; the tick's exception ends the process), fails on a byte allocated on the tick's thread
  over the last 100 ticks, and prints the bytes of two fixed records (the default, and one whose bytes
  count up from 01) on standard output and nothing else there.
**The golden file.** Two ways to hold the native bytes to it: the program reads the file (a path argument,
file reading in the benchmark program), or the job compares the program's output with the committed file
(`cmp`, as the job already compares `info --json`, `log.jsonl` and `metrics.json` between the two builds).
The second needs no code, and the same text is held to the same file by a test in the regular build
(`Golden.Verify`), which CI runs on Windows, Linux and macOS.
**Sources (opened this session):**
https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax (the unspecified shell on
a non-Windows runner is `bash -e {0}`: "fail-fast behavior is enforced using `set -e`", and `-o pipefail` is
applied only "when `shell: bash` is specified", so the step has no pipe after the binary and a redirect, which
keeps the program's exit code) · `.github/workflows/ci.yml` as it was · the experiment: `dotnet publish
benchmarks/Economicon.Benchmarks -c Release -r win-x64 -p:PublishAot=true` with no warning, then
`Economicon.Benchmarks.exe --serialize-load`: exit 0, `serialize-load: 1100000 records read back as written;
0 B allocated on the tick's thread over the last 1000 ticks` on standard error, and 427 bytes on standard
output identical to the golden file's 427. (That was the first version, at 1,100 ticks; see *CI found* below.)
**Chosen:** the scenario in `Economicon.Cli` and the suite `engine`; the native run through the benchmark
program's `--serialize-load` and a `cmp` with `tests/Economicon.Benchmarks.Tests/SerializeLoad.Sample.verified.txt`.

### Decision: the budget of `serialize-load` (T8, 2026-12-09)

**Options, the median:** (a) the provisional 100 µs; (b) 1.9 times the slowest quiet median, the multiplier
`fixed-math`, `rng-draws` and `entity-ids` were tightened by: 28 µs, which the loaded runs (28.4 to 30.7 µs)
break, and the owner games on this PC; (c) 50 µs, half the provisional, the number T1 and T5 both expected:
3.4 times the quiet median and 1.6 times the slowest median of any run.
**Options, the 99th percentile:** (a) 2.5 times the worst quiet one, 42 µs, which a loaded run (55.6 µs)
breaks; (b) 100 µs, what the goal allowed the median: 1.8 times the worst measured.
**Options, the maximum** (the provisional named none): (a) 2.5 times the worst tick of the first five quiet
runs, 170 µs: the first stored `--record` run had 166.8 µs and a later run inside every other number had
201.1 µs; (b) `entity-ids`' 300 µs, the suite's other microsecond scenario, whose record says why its
maximum is not the frame: at this size the worst tick is the operating system taking the core away; (c)
`diag-load`'s 2 ms.
**Sources:** the measurements above; `EngineSuite.cs`' records of the other budgets.
**Chosen:** median 50 µs, 99th percentile 100 µs, maximum 300 µs. Tightened, not loosened: the provisional
was a median of 100 µs. With every allowed processor kept busy the maximum is milliseconds whatever the
budget (the scheduler), as it is for `entity-ids` and `diag-load`; `docs/handoff/2026-12-07-bench-ab-merged.md`
already tells the owner a red plain `econ bench engine` while he plays may be load, not code.

**Acceptance, each against its test.**
- *Decision record, two options for the native run:* above.
- *`econ bench` has `serialize-load`, each read checked:* `RunTick_OneTick_WritesAThousandRecordsOfAHeaderAndAThirtyTwoBytePayload`
  (52,000 bytes), `RunTick_ATick_WritesRecordsInTheirSequenceEachStampedWithThatTick`,
  `RunTick_ATick_WritesNoTwoRecordsAlikeAndNoPayloadAlike`, `RecordsReadBack_AfterEveryTick_IsAThousandMore`;
  `Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget` (the six names),
  `Scenarios_SerializeLoadBeforeAPass_HasEntityIdsTickCountsAndNoRecordReadBack`.
- *A measured tick allocates exactly 0 bytes; `--json` reports the scenario with its numbers and baseline:*
  `RunTick_AfterWarmUp_AllocatesNothing` (fast) and
  `BenchJson_TheEnginesSuite_RunsEveryTickOfSerializeLoad_AndReportsItsNumbersAndItsBaseline` (slow: 10,101
  ticks through the verb, `allocatedBytes` 0, the three numbers, the baseline handed in, `produced`
  `10101000`).
- *Within its budget on the owner's PC, baseline committed:*
  `Scenarios_TheEnginesSuite_HoldSerializeLoadAtAThousandRecordsATickAndItsMeasuredBudget` pins the budget;
  the runs are the table above (A1: recorded output is the proof of a time).
- *The native run:* `SampleBytes_OfTheDefaultRecordAndOneCountingUp_AreTheBytesOfTheGoldenFile`,
  `BytesAllocatedBy_TheMeasuredTicks_IsNone`, `Run_PrintsTheSampleBytesAndNothingElseOnStandardOutput_AndExitsZero`,
  `ExitCodeFor_AByteAllocatedOnTheTicksThread_IsNotZero`, `RunsTheSerializeLoadCheck_OnlyWithItsFlagAlone`;
  the CI step and its run are under *Evidence*.

**Red first.** The load's tests failed to compile (`CS0246: 'SerializeLoadRecord' could not be found`), the
check's likewise (`CS0103: 'SerializeLoadCheck'`). The budget test was red against the provisional budget
(`Expected: ... Median = 00:00:00.0000500 ... But was: ... 00:00:00.0001000`). The golden test was red for
want of its file, which was read by hand before it was committed: 52 bytes of `00`, then `01` to `34` in
order, so each member sits where the declaration puts it, low byte first. The tick's own check was seen
working under a mutation (the tick number stamped after the record is written, then restored): `Record 0 of
tick 1 was written as SerializeLoadRecord { ... TargetTick = 1 ... } and read back as ... TargetTick = 0`.

**CI found.** The first version of the check ran 1,100 ticks. Runs 48317127859 and 48317408154 were red in
the Windows and Linux check jobs (the NativeAOT job green in both): the tests that run the fast check on a
scratch copy of the repo (`Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_...`, three cases) reported
`Run_PrintsTheSampleBytesAndNothingElseOnStandardOutput_AndExitsZero: took 1.0s` to `2.2s; fast tests must
take <= 1s` in their Debug builds on the hosted runners. Here the same test took 0.56 s in Debug, so the
local fast and full checks were green. Fix: the check runs 10 warm-up and 100 measured ticks (110,000 records
compared); every tick runs the same code, so a byte a tick allocates still shows. The test takes 40 ms here.
A fresh clone of the branch built and passed every test (`[ok  ] tests (all) 120.4s`), which ruled out a
stale local build before the CI log could be read.

The run of that fix (48321967046) was green on Windows and in the NativeAOT job and red on Linux, for a
test of T7's and the same rule: in one of the three scratch-copy checks,
`Generate_AgainAfterACommentIsAddedAboveTheMarkedStructs_LeavesEveryFileCached: took 1.5s`. It is the first
caching test to run, and it paid for the compiler's first second run with step tracking: 150 ms here
against a few for the runs after it. `CompilerWarmUp` pays every other first run for the same reason
(its own summary names the CI runs that taught it), so it now makes one tracked second run over an edited
file too. The test takes 52 to 55 ms here, three runs. macOS in that run was cancelled by the hosted queue.

**Evidence.** Fast check after the task: `GREEN` (build, fast tests, guard scan ok). Full check here, before
the two CI fixes: `GREEN in 130.7s` (`tests (all) 113.7s`). `Economicon.Cli.Tests`, the suite's and the
load's tests, slow ones included: 20 passed. `Economicon.Benchmarks.Tests`: 29 passed. CI:
https://github.com/tgg12321/economicon/actions/runs/48329132583 (the last push of this task's code, `d0107a9`)
is green in the NativeAOT job, with the step *Run the byte format's generated code as a native binary*, and
in the Windows and Linux check jobs; its macOS job was still running when this was written. The NativeAOT
job was green in every run of this task that had the step (48317127859, 48317408154, 48321967046,
48329132583). Run 48316390272 (the scenario's commit) is green in all four jobs.

**Looked at.** `econ.exe bench engine` in Release: `ok      engine:serialize-load: median 14300 ns, 99th
percentile 20000 ns, maximum 58300 ns, hitches 0, bytes 0`, its two lines against the baseline, `produced
10101000`, `6 scenarios: 6 passed, 0 failed.` `--json`: `{"scenario":"engine:serialize-load","passes":true,
"medianNanoseconds":14500,...,"allocatedBytes":0,"baseline":{"medianNanoseconds":14600,
"percentile99Nanoseconds":16700,"maximumNanoseconds":64100},"failures":[],...,"produced":"10101000"}`, exit 0.
The native binary's two streams, as above.

**Notes for review, one reason each.**
- `.github/workflows/ci.yml`: one step added to the NativeAOT job, to run the generated writer and reader
  in the native build and compare a fixed value's bytes with the golden file (goal.md, *Native build*).
  Nothing removed, nothing allowed to fail.
- `tests/Economicon.Benchmarks.Tests/SerializeLoad.Sample.verified.txt`: new golden file, the bytes of the
  scenario's record.
- `benchmarks/baselines.jsonl`: the first `serialize-load` baseline for the owner's PC; one line added.
- Not in the check's list: `EngineSuiteTests` now expects six scenario names and records a sixth baseline in
  its whole-suite test, because the task adds the scenario; `Economicon.Benchmarks.Tests.csproj` references
  `Economicon.Testing` for the golden helper.

**Decisions logged as assumptions:** A26 (the budget), A27 (the native run through the benchmark program).

**Follow-ups noticed.**
- Not this goal's: `econ` published with NativeAOT on the owner's PC runs `fixed-math` at a median of 4.36 ms
  (budget 2.5 ms; 1.4 ms on the regular runtime) and `dmath` at 11.3 ms (budget 6.9 ms; 4.3 ms), so `econ
  bench engine` exits 1 in the native build. `diag-load`, `rng-draws`, `entity-ids` and `serialize-load` are
  inside their budgets there. Nothing in `work/` mentions it; the build games ship as is the native one.
- `serialize-load` in the native build is 17.3 to 18.0 µs against 14.5 µs on the regular runtime.
- T9's `git grep` over the generated code can use the scenario's two structs as well as the tests'.

## T9: TestMod marks a struct of its own; the gate's time and the game repo's gate (2026-12-09)

`origin/main` first: nothing new on it (`dbd9eae`, already an ancestor of the branch after a fetch). Built
test-first. No mechanism was chosen in this task, so it has no decision record; A28 and A29 record its two
choices.

**What changed.**
- `testmods/TestMod/WidgetSale.cs`: `[ByteFormat] public readonly partial record struct WidgetSale(EntityId
  Buyer, long Widgets, Fixed64 Price, long Earned)`, 32 bytes. TestMod's project file is unchanged: it
  references `Economicon.Core` alone, and the generator reaches it the way the log generator already did
  (T5's record), so `quality/Economicon.props` did not change either.
- `tests/Economicon.Cli.Tests/WidgetSaleTests.cs` (3 tests) and the golden file
  `tests/Economicon.Cli.Tests/WidgetSale.verified.txt`.
- `tests/Economicon.Cli.Tests/TestModTests.cs`: `WhatAModReferences` gained `System.Collections`.

**Acceptance, each against its test.**
- *TestMod marks a struct of its own, through the public API alone:* the struct above, and the three tests
  that were already there: `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` (the assembly's own
  references, read from its metadata), `TestMod_DeclaresAReferenceToEconomiconCoreAlone`,
  `EconomiconCore_ShowsTestModNoInternals`.
- *Round trip, golden bytes, a truncated input naming the mod's struct and member:*
  `Read_OfASaleTheModWrote_IsTheSaleWithNothingLeftOver` (a sale priced by `WidgetPricing.PriceOf`, read back
  equal, then `ExpectEnd`), `Write_OfASale_GivesTheBytesOfTheGoldenFile` (the default sale, 32 bytes of `00`,
  and one whose bytes count up `01` to `20`, read by hand before the file was committed),
  `Read_OfASaleCutShortInsideAMember_IsRefusedNamingTheModsStructAndMember` (`At byte 16, reading
  WidgetSale.Price (Fixed64): needs 8 bytes, 3 left.`).
- *No file under `src/` names the mod:* `git grep -n -i -E "TestMod|WidgetSale|testmods" -- src` prints
  nothing (exit 1).
- *The recorded evidence:* the three sections below.

**Red first.** The three tests failed to compile (`CS0246: The type or namespace name 'WidgetSale' could not
be found`). With the struct in place the golden test was red for want of its file. Then
`TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` was red: `Extra (1): < "System.Collections" >`
(see *Notes for review*). A mutation found a weak test: with `Widgets` and `Earned` swapped in the
declaration all three tests stayed green, because the test built its value by position and the values moved
with the members. The test now names each member, and the same swap is red: `Line 2 is '... 09 0a 0b 0c 0d
0e 0f 10 11 ... 18 19 1a 1b 1c 1d 1e 1f 20' but the test produced '... 19 1a 1b 1c 1d 1e 1f 20 11 ... 18 09
0a 0b 0c 0d 0e 0f 10'`. That is A16's warning for a mod (two members of one size swapped read old values
back swapped), caught by the mod's own golden file. The struct was restored (`git status` clean for it).

### No float, `System.Math`, `System.Random` or reflection in the reader, the writer or generated code

The pattern, for `git grep -n -E`:
`\b(float|double|decimal|Single|Double|Decimal)\b|System\.Math|\bMath(F)?\.|System\.Random|\bRandom\b|System\.Reflection|\btypeof\b|GetType\(|\bActivator\b|\bdynamic\b`.
Each of these printed nothing (exit 1):
- the reader, the writer and what they throw and take: `src/Economicon.Core/ByteReader.cs`, `ByteWriter.cs`,
  `ByteFormatException.cs`, `ByteFormatRefusal.cs`, `ByteLimits.cs`, `ByteFormatAttribute.cs`;
- the committed generated code and the marked structs outside the tests:
  `tests/Economicon.Analyzers.Tests/ByteFormatGenerator.Order.verified.txt`, `...Crate.verified.txt`,
  `testmods/TestMod/WidgetSale.cs`, `src/Economicon.Cli/SerializeLoadRecord.cs`, `SerializeLoadPayload.cs`;
- the generated code the real builds write, emitted once into a scratch folder (`dotnet build <project>
  -p:EmitCompilerGeneratedFiles=true -p:CompilerGeneratedFilesOutputPath=tmp/t9-generated/<project>` for
  `testmods/TestMod`, `tests/Economicon.Core.Tests` and `src/Economicon.Cli`; `git grep --no-index`): all five
  `*.ByteFormat.g.cs` files (`WidgetSale`, `Order`, `Crate`, `SerializeLoadRecord`, `SerializeLoadPayload`).
The pattern does find what it looks for: the same command over `EconJsonContext.Double.g.cs` (System.Text.Json's
generated code in the same scratch folder) counts 6 lines.

### The full gate's time before the generator and after it

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D, Windows 11, .NET 10.0.15 x64, other agents' builds and
the owner's own programs running on and off. **Before:** `43f7a39`, the merge of `origin/main` just ahead of
T6's first commit (the analyzers and the log generator, no byte-format generator). **After:** `38a6260`, this
task's code. Each in a fresh worktree of its own (`git worktree add --detach tmp/t9-before|t9-after`,
removed afterwards), so both start with nothing built; `pwsh -NoProfile -File scripts/check.ps1 -Full` run
before, after, before, after, one at a time. All four `GREEN`.

| Run | Build | Tests (all) | Guard scan | Whole gate |
|-----|-------|-------------|------------|------------|
| Before, nothing built | 15.7 s | 105.6 s | 1.1 s | 122.4 s |
| After, nothing built | 16.7 s | 145.8 s | 1.6 s | 164.1 s |
| Before, again | 2.7 s | 148.9 s | 1.8 s | 153.4 s |
| After, again | 7.4 s | 147.0 s | 1.6 s | 156.1 s |

The test step of the same tree moved by 43 s between its two runs (105.6 s and 148.9 s before the
generator), so the whole gate's time on this PC says more about what else the PC is doing than about the
generator; T8's full check of nearly the same code took 130.7 s. What the generator can cost is the build,
so the build alone was timed, the gate's own command (`dotnet build Economicon.slnx -c Release --nologo -v q
-clp:NoSummary`), three times each, alternating:

| Build | Before | After |
|-------|--------|-------|
| Everything recompiled (`--no-incremental`) | 15.6, 16.1, 14.7 s | 22.6, 20.6, 15.3 s |
| Nothing changed | 2.9, 3.2, 2.5 s | 2.6, 2.6, 2.5 s |

A build with nothing changed costs the same, so the 7.4 s above was the machine. A full recompile is 0.6 to
7 s slower after, and "after" compiles more than the generator's output: the generator itself, the reader's
and writer's later kinds' tests, the fuzz tests, `serialize-load` and its check, and TestMod's struct. The
generator writes five files in the whole solution. Seconds, not minutes (workflow doc, *Keep the goal the
size it was approved at*): no task and no question.

### `../tradegame-game` built against this worktree

That repo on `main` at `89dfc51`, `git -C ../tradegame-game status --porcelain` empty before and after. With
the environment variable `EngineRoot` set to `C:/Users/Trenton/source/repos/economicon--m2-binary-format/`
and the working directory in that repo, its own `pwsh -NoProfile -File scripts/check.ps1 -Full`, run at
`38a6260`:

```
[ok  ] build             7.3s
[ok  ] tests (all)       1.8s
[ok  ] guard scan        0.2s
GREEN in 9.2s
```

exit 0. The engine it built is this worktree's: `tradegame-game/src/Game/bin/Release/net10.0/Economicon.Core.dll`
has the same SHA-256 (`217E8CD7...`) as `src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` here,
written in the same second, and holds the name `ByteFormatAttribute`, which `main` does not have. No file in
that repo changed and no commit was made there.

**Looked at.** The code the build wrote into the mod, `TestMod.WidgetSale.ByteFormat.g.cs` from the scratch
folder: `Write` makes four calls in the declaration's order (`WriteEntityId(value.Buyer)`,
`WriteInt64(value.Widgets)`, `WriteFixed64(value.Price)`, `WriteInt64(value.Earned)`), `Read` sets the four
members from reads named `"WidgetSale.Buyer"` to `"WidgetSale.Earned"`, both asked to inline, the same shape
as the engine's `Order` in its golden file. The golden file's two lines. This task adds no state and no verb,
so there is nothing new for `econ` to show (goal.md, *Visibility*).

**Notes for review, one reason each.**
- `tests/Economicon.Cli.Tests/WidgetSale.verified.txt`: new golden file, the bytes of the mod's struct
  (goal.md, *A mod can use it*).
- Not in the check's list: `TestModTests.WhatAModReferences` gained `System.Collections`. A record's
  compiler-written equality compares members through `EqualityComparer<T>`, which lives in that runtime
  library; the list's own comment says a runtime library the stand-in comes to use is added and an engine
  assembly never is. The test still fails on any engine assembly other than `Economicon.Core`.

**Decisions logged as assumptions:** A28 (which struct, where its test lives), A29 (how the gate's time was
measured).

**Evidence.** Fast check after the task: `GREEN in 16.6s` (build, fast tests, guard scan ok).
`Economicon.Cli.Tests`, `WidgetSaleTests` and `TestModTests`: 10 passed. The full check was green four times
in this task, twice on this task's code (`38a6260`, the fresh worktree in the table above: `GREEN in 164.1s`
and `GREEN in 156.1s`). CI run https://github.com/tgg12321/economicon/actions/runs/48331965814 (`38a6260`)
was still in the hosted queue when this was written, as was T8's last (48331087338); the last finished run,
48329132583 (`d0107a9`), is green. `finish-goal` reads the runs of the branch's last push for the *Gates*
item.

**Follow-ups noticed.**
- None new. The scratch worktrees and the emitted files under `tmp/` were removed; `tmp/t1-spike`,
  `tmp/t5-spike` and `tmp/quality-tests` are earlier sessions' and were left.

## Adversary round 1 (finish, 2026-12-09)

**Verdict: SHIP.** No findings. Its own `check.ps1 -Full` in a fresh detached worktree at `568c608`:
`GREEN in 222.8s`, with the same 12 notes for review as this session's run (`GREEN in 133.7s`), each with a
reason above. All nine tasks pass; no task was added.

**Probes that held:** `econ bench engine --json` three times (`serialize-load` median 14.5 to 15.4 µs, 0
bytes, exit 0; a fourth run straight after the full check was over its maximum together with `diag-load` and
`entity-ids`, the machine); the scenario's record at 10,000, 100,000 and 1,000,000 a tick (25 to 28 ns a
record, 0 bytes); prefixes and counts at `int.MaxValue` (the format exception, nothing wrapped); the writer
after a refusal; a text prefix cutting a character in half; a second marked struct and a hand-written text
member in TestMod through the public API alone; generator shapes the suite does not cover (no members, a
marked struct nested in a marked struct, members named after keywords); line endings of the seven golden
files; eight planted mutations, each caught by the fast check; the guardrails.

**Notes, and what was done with each.**
1. `serialize-load`'s maximum (300 µs) is about 20 times its median, so a 10 times hitch would pass. Recorded
   choice (A26, T8's budget record: at this size the worst tick is the operating system). No change.
2. A generated reader cannot be handed a length limit, so a variable-length member in a marked struct needs
   a per-member attribute or a change to `Read(ref ByteReader)` (A18). Agreed; out of this goal's scope
   (goal.md, *Out*). Follow-up for the child that first needs one.
3. `ByteWriter` cannot reserve a prefix and fill it in later; `m2-saves`' headers and `m2-snapshots`' chunk
   lengths will want it. Agreed; follow-up for those children (additive).
4. `ByteReader` has no public `Position`. Already a follow-up (T2, T3).
5. A7's heading said "Golden files", test jargon in the owner layer. Fixed in this session: "Reference files".
6. `Golden.Verify` leaves a `.received.txt` behind after a failure. Already a follow-up (T2).
7. A marked struct with no members gets a `Write` with unused parameters and a `Read` that reads nothing; no
   test or diagnostic. Nothing in the repo reaches it. Follow-up.
8. Not this goal's (T8's follow-up): `econ bench engine` exits 1 in the native build because `fixed-math` and
   `dmath` are over budget there. Goes to the owner in the summary.
9. summary.md did not exist yet; it carries the `git grep` and the native run from T9 and T8.
10. status.md matches the owner layer.

**Risks it named.** CI on the head still queued (macOS hosted queue): this session waits for it before the
summary. The fuzz run reaches what its generators make, nothing coverage-guided (T4's record, A15). A modder
who reorders two members of equal size changes saved bytes with only their own golden file to warn them
(A16; migrations are `m2-saves`').

**Follow-ups added by the round:** notes 2, 3 and 7.

## Finish, 2026-12-09: CI green on the head, then main moved (T10 added)

**CI.** Run https://github.com/tgg12321/economicon/actions/runs/48340700493 on `61c7da4` (round 1's commit
plus a merge of `origin/main` at `cb2ec8b`, six lines in `ci.yml` that cancel a branch's superseded runs) is
green in all four jobs: Windows, Linux, macOS and NativeAOT. 48340522360 (`1a5b3e7`) is green in all four
too. The fast check was green on the merge (`GREEN in 22.3s`) and the full check on its parent's code
(`GREEN in 133.7s`). Two older runs are not green and neither is this goal's code:
- 48331965814 (`38a6260`): `check (windows-latest)` failed in
  `ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`, the Windows timing
  flake `m1-fixed-math`, `m1-rng-ids`, `build-modes` and `bench-ab` each recorded; this goal does not touch
  the test, and the same job is green on the three later commits. Its other three jobs are green.
- 48331087338 (`d4291d5`): the macOS job was cancelled by the hosted queue after more than an hour; the
  commit is superseded, so it was not re-run.
The macOS queue held the head's job for about 65 minutes.

**Main moved while CI ran.** `m1-world-schedule` reached `main` (`db22fe4`, 37 commits, 92 files). It and
this goal both add a scenario to the `engine` suite, so the branch no longer merges: five conflicts
(`benchmarks/baselines.jsonl`, `src/Economicon.Cli/EngineSuite.cs`, `src/Economicon.Core/PublicAPI.Unshipped.txt`,
`tests/Economicon.Cli.Tests/EngineSuiteTests.cs`, `tests/Economicon.Cli.Tests/TestModTests.cs`). A pull
request the owner cannot merge is not finished work, so the merge was tried in this session:
- Every conflict is "both sides added here"; keeping both resolves the text. In `EngineSuite.cs` the
  scenario list's hunk needs a closing `},` between the two entries; main renamed the constant `World` to
  `WorldId` (there is a type `World` now), so this side's `private const long World = 1;` goes; main's
  `WhatAModReferences` already names `System.Collections`, so this side's line is a duplicate.
- With both kept (schedule-load, then serialize-load) the build is green and `check.ps1 -Full` is **red**:
  `Scenarios_SerializeLoadBeforeAPass_HasEntityIdsTickCountsAndNoRecordReadBack`,
  `Scenarios_TheEnginesSuite_HoldSerializeLoadAtAThousandRecordsATickAndItsMeasuredBudget` and
  `BenchJson_TheEnginesSuite_RunsEveryTickOfSerializeLoad_AndReportsItsNumbersAndItsBaseline` find the
  scenario by its position and now read `schedule-load` (main's tests of schedule-load would fail the same
  way in the other order); the three `PublicApiGateTests` cases fail only because the fast check they run
  inside is red for those reasons; and the guard scan refuses `src/Economicon.Cli/EngineSuite.cs : 420 lines
  (limit 400); split it by responsibility` (371 lines on main, 310 here).
That is building, not a merge to wave through: tests to re-point and a file to split, on code the adversary
has not seen together. finish-goal does not build in a review session, so the merge was backed out
(`git merge --abort`, nothing committed, the branch is at `61c7da4`) and **T10** was added with those
findings as its acceptance. The goal was planned with nine tasks; this is the tenth and the only one added.

**For the next finish session.** Round 1 found nothing, so round 2 has no findings to re-check; give it
T10's merge to look at instead (the two scenarios side by side, the split of `EngineSuite.cs`, the baselines
file), which round 1 could not see.

## T10, 2026-12-09: merged `origin/main` (`m1-world-schedule`), both scenarios side by side

**What changed.** `origin/main` at `bdeed76` (38 commits) is merged as `f883751`. The five conflicts keep both
sides:
- `benchmarks/baselines.jsonl`: both stored lines, as each side recorded them. `git diff origin/main --
  benchmarks/baselines.jsonl` is one added line, `engine:serialize-load`. Nothing re-recorded.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: this goal's entries, then main's seven.
- `src/Economicon.Cli/EngineSuite.cs`: `schedule-load`, then `serialize-load` (A30). This side's
  `private const long World = 1;` is gone: main renamed it `WorldId` (there is a type `World` now) and it was
  this side's copy of the same constant. The file was 420 lines with both, over the gate's 400, so the tick
  counts and budgets of all seven scenarios moved, text unchanged, to `EngineSuite.Budgets.cs`, a second file
  of the same class (A30; `DMath` is split the same way). 271 and 159 lines. A line-by-line comparison shows
  every line main's file had is in one of the two files, bar the class line that gained `partial`; the limit
  and `scripts/` are untouched.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: 18 tests, the union of this side's 16 and main's 15 by
  name. The suite's list of names expects seven, `ScheduleLoad` then `SerializeLoad`. This goal's three
  tests that found `serialize-load` at position 5 find it at 6; main's stay at 5. No assertion removed or
  loosened: the only lines of either side that are gone are the two six-name lists and the three `[5]`.
- `tests/Economicon.Cli.Tests/TestModTests.cs`: main's file, byte for byte (`git diff origin/main` empty). Its
  list already names `Economicon.Sim` and `System.Collections`, so this side's added line was a duplicate.

No budget, tick count or baseline changed. Nothing else in the tree needed a hand: the rest merged clean.

**Evidence.**
- Fast check on the merge commit: `GREEN in 41.8s`, the same 12 notes for review as before the merge (each
  has its reason under T2 to T9; the merge added none).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 156.3s`.
- `EngineSuiteTests`, `TestModTests` and `WidgetSaleTests` in Release: 33 passed, 0 failed (TestMod is a
  module of the world on main now; its sale still round-trips).
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` on the owner's PC (Ryzen 9
  9950X3D, cores 16-31): exit 0, `"passed":7,"failed":0`, every scenario 0 bytes and 0 hitches.

  | Scenario | Median | 99th | Maximum | Baseline median | Budget (median / 99th / maximum) |
  |----------|--------|------|---------|-----------------|----------------------------------|
  | `engine:schedule-load` | 11.8 us | 13.9 us | 48.7 us | 11.5 us | 22 us / 35 us / 1 ms (main's, unchanged) |
  | `engine:serialize-load` | 14.6 us | 16.2 us | 58.9 us | 14.6 us | 50 us / 100 us / 300 us (T8's, unchanged) |

  `serialize-load` produced `10101000`: 10,101 ticks of a thousand records, every one read back.
- `../tradegame-game` (`main` at `89dfc51`) with `EngineRoot` set to this worktree, its own
  `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 8.3s`, exit 0; `git status --porcelain` there
  empty before and after; its `Economicon.Core.dll` has the same SHA-256 (`C8E5C825...`) as this worktree's
  Release build.

**Looked at.** The bench report above, as JSON: seven scenarios in the order diag-load, fixed-math, dmath,
rng-draws, entity-ids, schedule-load, serialize-load, each beside its own baseline. This task adds no state
and no verb.

**A wrinkle, no change made.** With the merge staged and not yet committed the guard scan is red on eleven
`goal.md` files main brought: it compares against the merge base, which is still the old one until the merge
is a commit. Build and fast tests were green on that tree; the merge was committed and the fast check, guard
scan included, is green on it.

**Decisions logged as assumptions:** A30 (the order of the two scenarios, how the file is split).

**Notes for review.** None added by this task.

**Follow-ups noticed.** None new.

**CI on the merge.** Run https://github.com/tgg12321/economicon/actions/runs/48356224405 (`f883751`):
`check (windows-latest)`, `check (ubuntu-latest)` and `native-aot` green. `check (macos-latest)` sat in the
hosted queue from 17:00:55Z and was cancelled there at 17:33:34Z with no step run; nothing was pushed to the
branch meanwhile (`git ls-remote` still showed `f883751`). Not a failure of the code, and not green either:
the commit that holds this entry starts a new run of the same code, and T10 stays open until that one is
read.

### T10, later the same day: main moved again (`m1-ci-hash-compare`), merged too

While the Mac job of the first merge sat in the queue, `m1-ci-hash-compare` reached `main` (`0cc5f2c`, 46
commits). Run https://github.com/tgg12321/economicon/actions/runs/48363361111 (`be15145`, the records
above) went the way of the one before it: Windows, Linux and NativeAOT green, the Mac job cancelled in the
hosted queue at 18:01:00Z after 26 minutes with no step run. Six other goal branches were pushing at the time.

`origin/main` at `0cc5f2c` is merged as `aa6f9c5`. Two conflicts, both "each side added here", both kept
whole (no line of either side is missing from the result: `git diff origin/main` and `git diff be15145` of
the two files remove nothing):
- `.github/workflows/ci.yml`: this goal's step that runs the generated code natively, then main's two
  steps that write and upload the native build's hash trail, then main's new job `compare-trails`. The file
  now has five jobs: the three systems, `native-aot` and `compare-trails`.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: this goal's entries, then main's six for `HashTrail`.

**Evidence on `aa6f9c5`.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 160.5s`, the same 12 notes for review.
- `econ bench engine --json` in Release on the owner's PC: exit 0, `"passed":7,"failed":0`;
  `schedule-load` median 11.7 us, 99th 14.0 us, maximum 43.2 us; `serialize-load` median 14.4 us, 99th
  18.0 us, maximum 115.3 us (budget 50 / 100 / 300 us), `10101000` records read back; 0 bytes and 0 hitches
  on both. The run was straight after the full check, with other lanes building.
- `../tradegame-game` (`main` at `89dfc51`) against this worktree, its own full check: `GREEN in 7.5s`, exit
  0, `git status --porcelain` empty, its `Economicon.Core.dll` the same SHA-256 (`E5820F96...`) as this
  worktree's Release build.
- CI run https://github.com/tgg12321/economicon/actions/runs/48369456624 on `aa6f9c5`: green in all five
  jobs `ci.yml` now has: `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`,
  `native-aot` (with this goal's native run of the generated code) and `compare-trails` (the four machines'
  hash trails equal). The Mac job waited 18 minutes for a runner this time.

**T10 passes.** Every acceptance item holds on `aa6f9c5`. `origin/main` was at `0cc5f2c` when this was
written; `finish-goal` checks again whether it has moved. For its second review round: the two merges are
what round 1 could not see (the two scenarios side by side, `EngineSuite.Budgets.cs`, the baselines file,
the five-job `ci.yml`).

## Finish, second session, 2026-12-09: main moved a third time (`m4-gpu-spike`), merged

`origin/main` was at `c0ad5ab` when this session started (`m4-gpu-spike`, 43 commits, 67 files: the
Platform, Render and RenderSmoke projects, their tests, CI steps). One conflict, `.github/workflows/ci.yml`,
"each side added here" in the `native-aot` job: this goal's step that runs the generated code natively, then
main's five render smoke steps, both kept whole (`git diff origin/main -- .github/workflows/ci.yml` shows
only this goal's eleven added lines; against the old head only lines main itself changed are gone). No code
of this goal's touches a file main changed, so this is a merge and not building: no task added. Merged as
`a5300f5`.

**Evidence on `a5300f5`.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 181.7s` (build 26.5s,
all tests 153.3s, guard scan 1.9s), the same 12 notes for review as before.

## Adversary round 2 (finish, 2026-12-09)

**Verdict: SHIP.** No findings. Round 1 left none to re-check, so the round looked at what round 1 could
not see: T10 and the three merges of `origin/main`. Its own `check.ps1 -Full` in a fresh detached worktree at
`0a27ebb`: `GREEN in 184.2s`, the same 12 notes for review, each with a reason above. No task was added.

**Probes that held:** `git diff origin/main` of `ci.yml` (this goal's native step alone; main's render smoke
steps, both hash trail steps and `compare-trails` intact), of `baselines.jsonl` (one added line, nothing
re-recorded), of `PublicAPI.Unshipped.txt`, `TestModTests.cs` (empty) and the benchmark program (additive);
`EngineSuite.cs` (271 lines) with `EngineSuite.Budgets.cs` (159) against main's file, line for line; no
process file, `quality/` file or `goal.md` differs from main; `econ bench engine` in Release on a loaded
machine (`serialize-load` 15.8 / 30.7 / 56.8 us, `schedule-load` 13.2 / 18.6 / 61.5 us, 0 bytes and 0
hitches on both); the benchmark program's `--serialize-load` against its golden file; `serialize-load` at
10,000 and 100,000 records a tick (0 bytes); five planted mutations, each caught (scenario order, a budget,
the measured tick count, `ByteReader.Take`'s bound, the generator's member order); 14 unsupported member
types each refused with ECON0120 (`nint`, `nuint`, `char`, `float`, `double`, `decimal`, `IntPtr`, `UIntPtr`,
`DateTime`, `Guid`, `string`, `int[]`, an enum, an unmarked struct); the generator reaching projects outside
the engine through `quality/Economicon.props`.

**Notes, and what was done with each.**
1. The three `serialize-load` tests in `EngineSuiteTests.cs` still find the scenario by position (`[6]`), and
   one does not assert the name it got. The order itself is protected (the swapped-order mutation fails six
   tests). Follow-up: find it by name, so the next scenario added needs no re-point.
2. summary.md did not exist yet: the finish session after T11 writes it (see the next entry), with the
   `git grep`, T8's native run and T9's times.
3. The third merge's entry had the full check alone. Done in this session: the game repo's gate (below) and
   CI on the head (the next entry).
4. `econ bench engine` exited 1 in its run: `diag-load`, `fixed-math`, `dmath`, `rng-draws` and `entity-ids`
   over budget with six lanes building and the owner's game running. Not this goal's scenarios, which both
   passed. The machine; no change.
5. status.md said "main". Fixed in this session: "the newest work that has landed".
6. `Golden.Verify` leaves a `.received.txt` behind after a failure. Already a follow-up (T2).
7. `bench engine --json` is about 31 KB, nearly all of it `schedule-load`'s 200 per-system entries (main's).
8. Round 1's note 1 again (A26): `serialize-load`'s maximum is about 20 times its median. No change.
9. Round 1's follow-ups 2, 3, 4 and 7 stay open.

**Risks it named.** CI on the head unread and the game repo's gate not re-run on the head (both done in this
session, below and in the next entry); the fuzz run is not coverage-guided (A15); a modder who reorders two
members of equal size changes saved bytes with only their own golden file to warn them (A16).

**Follow-ups added by the round:** note 1; and its probe of the 14 refused member types is worth keeping as
a `[TestCase]` list in `ByteFormatRefusalTests`.

**The game repo's gate on the head.** `../tradegame-game` (`main` at `89dfc51`) with `EngineRoot` set to
this worktree at `0a27ebb`, its own `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 13.3s`, exit
0; `git status --porcelain` there empty before and after.

## Finish, second session, 2026-12-09: CI green on the head, then main moved a fourth time (T11 added)

**CI.** Run https://github.com/tgg12321/economicon/actions/runs/48376025047 on `0a27ebb` (the merge of
`m4-gpu-spike`, `a5300f5`, plus its record) is green in all five jobs: `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` (this goal's native run of the generated code
beside main's render smoke steps) and `compare-trails`. The run of `3024f42` (48375001590) was cancelled as
superseded by that push. Round 2's record (`ee26159`) was committed and held back from the push until the
run finished, so the Mac job was not sent to the back of the hosted queue again.

**Main moved while the review and CI ran.** `m1-table-stores-hashing` reached `main` (`f706ea8`, 41 commits,
67 files). It adds a third scenario, `hash-load`, to the `engine` suite, and it split `EngineSuite.cs` on its
own into a file with the same name this goal's T10 chose, so the branch no longer merges. A first attempt
(`git merge --no-commit --no-ff origin/main`) found four conflicted files and fourteen conflict hunks:
- `src/Economicon.Cli/EngineSuite.Budgets.cs`: added by both sides (2 hunks);
- `src/Economicon.Cli/EngineSuite.cs` (4 hunks);
- `src/Economicon.Core/PublicAPI.Unshipped.txt` (1 hunk, each side's entries);
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs` (7 hunks; the three `serialize-load` tests find their
  scenario at position `[6]`, round 2's note 1, and main's suite now has a scenario of its own there).
`benchmarks/baselines.jsonl` merged by itself, with `engine:hash-load` and `engine:serialize-load` both in it.
That is building on code the adversary has not seen together, as T10 was, and finish-goal does not build in
a review session: the merge was backed out (`git merge --abort`, nothing committed, the branch's code is
`a5300f5`'s) and **T11** was added with those findings as its acceptance. No summary was written.

**The goal's size.** Planned with nine tasks; T10 and T11 are the two added, both merges of `main` that the
Gates item (*CI green after the branch's last merge of `origin/main`*) needs and neither a new feature. Six
other goal branches are landing on `main` the same day; each one that adds a scenario to the `engine` suite
collides with this goal in the same files.

**For the next finish session.** Both review rounds are used (round 1 SHIP, round 2 SHIP, no findings in
either), so it runs no adversary: it confirms the tasks and the full check, waits for CI on the head, writes
the summary and opens the pull request. If `main` has moved again and the merge is clean or a plain "each
side added here", merge it there (as `a5300f5` was); the summary should then be written and the pull request
opened without waiting for another quiet moment on `main`.

## T11: merge `origin/main` again (`m1-table-stores-hashing`, `hash-load`) (2026-12-09)

`origin/main` at `f706ea8` is merged as `b9a9b5e`. The four conflicts the last session listed, both sides
kept in each:
- `src/Economicon.Cli/EngineSuite.cs`: main's `hash-load` (its field, its two read-outs, its start) and this
  goal's `serialize-load` (the same three), `hash-load` first. With eight scenarios written in place
  `Scenarios()` was 58 lines and the build allows 50 (MA0051; main alone is exactly 50, so any scenario added
  there fails), so the two newest are each made by a private method, `HashLoadScenario()` and
  `SerializeLoadScenario()`, their bodies moved as they were. `Scenarios()` is now 41 lines and the next
  scenario costs it one. The limit is untouched.
- `src/Economicon.Cli/EngineSuite.Budgets.cs` (added by both sides): main's header comment, then every
  scenario's tick counts and budget in the order a pass runs them, `serialize-load`'s last. No number changed.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: this goal's two `ByteFormatAttribute` entries, then main's
  twenty; no line twice.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: main's 25 tests as they are (`hash-load` at `[6]`), then
  this goal's three, which now find `serialize-load` by its name (`SerializeLoadOf`; round 2's note 1) and
  not at `[6]`. The first test's list of names has all eight in order, so the order is still held.
`benchmarks/baselines.jsonl` merged by itself.

**Nothing dropped** (checked on `b9a9b5e`): every `public void` of `EngineSuiteTests` on `origin/main` (25)
and on the old head (18) is in the merged file (28 = 25 + this goal's 3); `Assert.` lines are 119 = main's 99
+ the 20 of this goal's three tests. `git diff origin/main` of the test file removes one line (the seven-name
list, replaced by the eight-name one) and of `EngineSuite.cs` only moves `hash-load`'s scenario into its
method. `git diff origin/main -- benchmarks/baselines.jsonl`: one added line, `engine:serialize-load`.
Lines: `EngineSuite.cs` 350, `EngineSuite.Budgets.cs` 182 (limit 400).

**Evidence on `b9a9b5e`.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 320.5s` (build 26.9s, all tests 285.4s, guard
  scan 8.2s; other lanes were building), the same 12 notes for review as before, none added by this task.
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~EngineSuiteTests"`: 30 passed (28
  methods, two with two cases), slow ones included.
- Looked at through the CLI: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` on
  the owner's PC (Ryzen 9 9950X3D), five runs while other lanes built. All eight scenarios are listed,
  `schedule-load`, `hash-load`, `serialize-load` last and in that order; `serialize-load` allocated 0 bytes
  and produced `10101000` in every run.

  | Run | Exit | Passed | `serialize-load` median / 99th / max | Hitches | Others over budget |
  |-----|------|--------|--------------------------------------|---------|--------------------|
  | 1 | 1 | 1 of 8 | 29.2 / 79.2 / 4,206.7 us | 38 | all but `rng-draws` (`hash-load` max 79 ms: the PC was at 46%, `csc` on two cores) |
  | 2 | 1 | 0 of 8 | 28.7 / 50.5 / 1,545.2 us | 2 | all |
  | 3 | 1 | 6 of 8 | 22.4 / 38.3 / 157.0 us | 0 | `dmath`, `hash-load` |
  | 4 | 1 | 5 of 8 | 16.3 / 19.7 / 37.1 us | 0 | `diag-load`, `fixed-math`, `dmath` |
  | 5 | 0 | 8 of 8 | 16.1 / 27.9 / 62.4 us | 0 | none (`schedule-load` 14.0 / 17.7 / 115.5 us, `hash-load` 2.110 / 2.871 / 3.058 ms) |

  Runs 1 and 2 are the machine: every scenario of every goal was over at once, and `serialize-load`'s median
  and 99th percentile stayed inside 50 / 100 us even then; only its worst tick (the operating system taking
  the core, A26) was over 300 us. No budget or baseline was touched.
- `../tradegame-game` (`main` at `89dfc51`) with `EngineRoot` set to this worktree at `b9a9b5e`, its own
  `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 25.5s`, exit 0; `git status --porcelain` there
  empty before and after.

**A gate note for whoever merges next.** `check.ps1` run before the merge is committed is red in its guard
scan (`work/m1-table-stores-hashing/goal.md : owner-controlled file changed`): the scan's base is the merge
base, which only moves to main's head once the merge commit exists. Build and fast tests were green on the
staged tree, the engine suite's 30 tests passed, and the merge was committed on that; the full check above
is on the commit.

**Follow-ups.** Main's `Scenarios_TheOtherSix_CountNothing` and `Scenarios_ThatRunNoWorld_GiveNoStateHashes`
do not look at `serialize-load` (now at `[7]`); left as main wrote them so the next lane's merge of this file
has less to collide with. `HashLoadCounts`' comment still says why it was moved out of `Scenarios()`, which
`HashLoadScenario()` now makes unnecessary; folding it back is main's goal's code.

**CI on `b9a9b5e`, first run.** https://github.com/tgg12321/economicon/actions/runs/48384487716:
`check (windows-latest)`, `check (ubuntu-latest)` and `native-aot` green (this goal's native run of the
generated code included). `check (macos-latest)` never started: after 15 minutes in the hosted queue GitHub
cancelled it ("The job was not acquired by Runner of type hosted even after multiple attempts"; its own
notice: "Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer queue times").
`compare-trails` then failed on the count alone ("Expected 4 trail files, 3 arrived"); the three that arrived
(Linux, Linux native, Windows) are the same bytes, sha256 `2B960EDE...`. Nothing of the code failed. Re-running
a job is outside the `gh` commands an agent has, so the push of this record starts the run again.

**CI on the head, second run.** https://github.com/tgg12321/economicon/actions/runs/48387795900 on `500718b`
(the merge `b9a9b5e` plus its record; no code differs) is green in all five jobs `ci.yml` has:
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`
(the four machines' hash trails the same bytes).

**T11 passes.** Every acceptance item holds: the merge keeps both sides; `econ bench engine` lists
`schedule-load`, `hash-load` and `serialize-load` with budgets and tick counts unchanged; the baselines file
differs from main's by the one `engine:serialize-load` line; `EngineSuite.cs` is 350 lines and
`EngineSuite.Budgets.cs` 182; the full check is green here and in `../tradegame-game`; the Release run exits
0 with `serialize-load` at 16.1 / 27.9 / 62.4 us and 0 bytes; CI is green on the head. `origin/main` was
still at `f706ea8` when this was written. Every task now passes; the next session is `finish-goal`, which
runs no adversary (both rounds are used; see the entry before this task's) and whose push of this record
starts one more CI run to wait for.

## Finish, third session, 2026-12-09: summary written, pull request opened

No adversary ran: both rounds are used (round 1 SHIP, round 2 SHIP, no findings in either). T11's merge came
after round 2 and was not seen by it; the summary says so, under *Review* and in the owner's *Before you
merge*.

- Every task in plan.json passes (T1 to T11). `origin/main` is still at `f706ea8`, an ancestor of the branch
  (`git rev-list --left-right --count HEAD...origin/main`: `48 0`), so there was nothing to merge.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on `a1cbd2f`: `GREEN in 196.0s` (build 37.9s, all tests
  156.0s, guard scan 2.0s), the same 12 notes for review.
- CI on `a1cbd2f`: https://github.com/tgg12321/economicon/actions/runs/48390408862, green in all five jobs
  (`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `compare-trails`).
  Nothing was pushed while it ran.
- The two `git grep`s the summary carries were run again on the head: both print nothing (exit 1).
- `work/m2-commands-persistence/status.md` did not exist; it is written now, as finish-goal asks for a goal
  with a parent epic.
