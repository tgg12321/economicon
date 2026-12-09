# A safe binary format: our own bounds-checked reader and writer, and a source generator for marked structs

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09 by Claude from the approved epic's Breakdown (child 1), drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact). The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** A safe file format for saved data
**Summary:** Gives the engine one way to turn its data into bytes and back. Saves, replays and multiplayer orders will all use it later. Damaged or hostile files are turned away with a clear message, never a crash, and the bytes come out the same on every machine.
**You'll get:**
- Damaged or tampered files refused with a clear message, never a crash
- The same result on Windows, Linux and Mac, checked automatically
- A thousand orders written and read back in a tenth of a millisecond
- Mods mark their own data and get the same safe format for free

## Why
The engine has no way yet to turn state into bytes. Every later M2 child needs one: command payloads
(`m2-commands-events`), the parts of a snapshot that are not copied as raw store blocks (`m2-snapshots`), saves,
replays and failure bundles. Design §6 says those bytes come from "our own source-generated binary writers",
and design §11 lists binary serialization under *Our own*. Design §8 says everything a peer sends, and every
save and replay a player shares, is untrusted input: "parsed by bounds-checked readers, size-limited, and
fuzz-tested". Principle 8 rules out a reflection-based serializer. This child builds that reader and writer
and the generator once, so every later child uses one tested path instead of writing its own.

## Done when
- [ ] **Reader and writer.** Public types in `Economicon.Core` write and read: signed and unsigned 8, 16, 32
      and 64-bit integers; `bool`; `Fixed64` (its raw bits, through `Fixed64.Raw` and `Fixed64.FromRaw`);
      `EntityId` (its slot and reuse counter); `NamespacedId` (as its text, checked against the ID rule and
      `NamespacedId.MaxLength` on read); UTF-8 text with a byte-length limit; a length-prefixed byte block
      with a length limit; a raw byte span of a length the caller knows; and an element count for hand-written
      collections, bounded by a limit the caller passes and by the bytes left divided by the smallest element
      size the caller passes. Multi-byte values are little-endian, written explicitly, not taken from the
      machine's byte order. CsCheck property tests show every kind round-trips over generated values, edges
      included (zero, minimum, maximum, `-1`, `Fixed64.MinValue`/`MaxValue`/`Epsilon`, the default `EntityId`,
      empty text, text at its limit, multi-byte UTF-8 characters, a `NamespacedId` at `MaxLength`).
- [ ] **One encoding per value.** Every value has exactly one byte form: a property test shows that for every
      input the reader accepts, writing back what it read gives the identical bytes. The reader refuses every
      non-canonical form the chosen encoding could have, with a test per form: a `bool` byte other than 0 or 1;
      invalid UTF-8; a `NamespacedId` the rule rejects; an `EntityId` with a negative slot; and, if integers are
      variable-length, an overlong or out-of-range encoding. Writing the default (empty) `NamespacedId` either
      is refused or has one documented byte form that reads back as the default; the agents choose, with a
      test.
- [ ] **Bad input refused, with where and why.** Each of these is refused with one public exception type whose
      message names the byte offset, what was being read, and the bytes needed and left (or the limit passed);
      a test per reason: input cut at every byte position of a golden sample; a length or count above the
      caller's limit; a length or count that cannot fit in the bytes left; bytes left over when the caller asks
      for the end of input; a write past the writer's size limit; length and count prefixes at and around the
      largest values their encoding can hold (for 32-bit prefixes `int.MaxValue` and `uint.MaxValue`, for any
      64-bit prefix `long.MaxValue` and `ulong.MaxValue`), with no arithmetic that wraps into a wrong bound
      check or throws an overflow exception instead of the format exception. A length is checked before
      anything is allocated for it: a 16-byte input claiming a 2 GB text or block is refused, and the read
      allocates under 16 KB on the thread, the thrown exception included (measured with `Economicon.Testing`'s
      `Allocation.Measure`), so nothing is sized by the claim.
- [ ] **Fuzzed.** CsCheck runs random byte arrays and mutated valid encodings (bit flips, truncations,
      inserted and deleted bytes, length and count prefixes set to edge values) through every read kind, and,
      once the generator exists, through a generated reader. At least 100,000 cases run in the slow tier
      (`[Category("Slow")]`) and a smaller sample in the fast tier. The only exception that ever escapes is the
      format exception above; no case throws anything else or hangs (each case runs under a time limit stated
      in the test), and no case allocates more than a fixed constant plus a fixed multiple of its input's
      length (both stated in the test).
- [ ] **Same bytes everywhere.** Committed `.verified.*` golden files hold the encoding of a fixed list of
      values of every kind (edges included) and, once the generator exists, of the generated structs in the
      tests and TestMod. A test compares against them through the repo's own small golden helper (Verify is
      not used; `.claude/rules/tests.md`); CI runs it in the Windows x64, Linux x64 and macOS ARM64 jobs, all
      green with the same files. progress.md shows the test turning red when one kind's encoding is changed by
      one byte. No `float`, `double`, `decimal`, `System.Math`, `System.Random` or reflection call is in the
      reader, the writer or the generated code (`git grep` in the summary shows it). After warm-up, writing and
      reading every kind with a fixed size in memory (the integers, `bool`, `Fixed64`, `EntityId`) allocates
      exactly 0 bytes (checked with `Allocation.Measure`).
- [ ] **Generator** *(waits on `m1-determinism-analyzers` reaching main)*. A struct marked with the engine's
      attribute, in any project the analyzers reach, gets a generated writer and reader from a generator in
      `Economicon.Analyzers`. Supported members: every kind with a fixed size in memory (above) and nested
      marked structs. Tests show: a struct with every supported member type and a nested struct round-trips
      (CsCheck property test); its bytes equal the hand-written writer calls in the documented member order
      (golden file); a truncated input names the struct and the member being read; writing and reading
      allocate exactly 0 bytes after warm-up. Each shape the generator refuses (an unsupported member type, and
      any other shape the chosen design cannot handle, such as a class or a non-partial type) is a compile
      error whose message names the struct, the member and its type, with a test per diagnostic and an entry in
      `Economicon.Analyzers`' analyzer release-tracking files. A generator test shows an edit that touches no
      marked struct leaves the generator's output steps cached. The generated code for a test struct is
      committed as a `.verified.*` golden file, so a reader can see it.
- [ ] **Native build** *(waits on the generator)*. The NativeAOT CI job, where trim and AOT warnings are errors,
      runs a generated struct's writer and reader in the native build: every value read back equals what was
      written, and the bytes of a fixed value equal its golden file (the summary names how, for example
      `serialize-load` published natively as the job already does for `diag-load`).
- [ ] **Benchmark** *(waits on the generator, so on `m1-determinism-analyzers` reaching main)*. `econ bench`
      has `serialize-load` (see *Performance*), on the generated record; on the owner's PC in Release it exits
      0 within its budget at exactly 0 bytes per record, with a first baseline for that PC committed. The early
      hand-written measurement and the final number are in progress.md.
- [ ] **A mod can use it** *(waits on the generator, so on `m1-determinism-analyzers` reaching main)*.
      `testmods/TestMod` marks a struct of its own and gets its writer and reader from the generator the same
      way the engine does, through the public API alone. A test of TestMod's code round-trips one value, checks
      its golden bytes, and shows a truncated input refused naming TestMod's struct and member. No engine file
      names the mod.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green in every job `ci.yml`
      has after the branch's last merge of `origin/main`: the three OS jobs and the NativeAOT job today, and the
      cross-machine hash comparison once `m1-ci-hash-compare` has reached main.

## Scope
**In:**
- The binary reader and writer in `Economicon.Core` with their declared public API: the kinds above, size
  limits passed in by the caller, the one format exception type, explicit little-endian.
- Canonical encoding and its checks; the refusal tests; the CsCheck fuzz tests.
- Golden byte files and the repo's small golden helper for `.verified.*` files, if none has reached `main`
  from another child by then (if one has, use it).
- *(waits on `m1-determinism-analyzers` reaching main)* A generator spike, then the generator in
  `Economicon.Analyzers`: the marker attribute (public, in `Economicon.Core`), the generated writer and reader,
  its diagnostics and their release-tracking entries, the incremental-caching test, the golden file of
  generated code, the NativeAOT round trip.
- *(waits on the generator)* The `serialize-load` bench scenario and its first baseline; TestMod's marked
  struct.
- Decision records for: the integer encoding, the reader and writer shape (span-based or not, how the writer's
  buffer grows), the text encoding and default limits, the exception type, the generator's shape (attribute,
  member order rule, what the generated API looks like), and the fuzz inputs.

**Out:**
- Compression, chunking, files and streams, and copying blittable store blocks as they are (`m2-snapshots`).
- File headers, magic numbers, format versions, per-store versions and migrations (`m2-saves`, `m2-replays`).
- The command struct, command types and their registry (`m2-commands-events`); this child gives them a payload
  format, nothing more.
- Variable-length members in generated structs (text, `NamespacedId`, arrays, lists, dictionaries).
  Hand-written code reads them through the reader's text, `NamespacedId`, block and count kinds; a later child
  adds a generated kind only when its own work needs one.
- Versioning or schema evolution inside the generator (renaming, adding or removing members of a struct whose
  bytes were saved): migrations are `m2-saves`'s.
- An `econ` verb that decodes bytes. Saved state becomes inspectable through `inspect` in `m2-queries-watches`.
- JSON (System.Text.Json is used where JSON is needed).
- Big-endian machines: none is a target; writing little-endian explicitly keeps the bytes right anyway.
- Any change to `tradegame-game`.

## Decisions already made
- **Our own code** (design §11, *Our own*: binary serialization) on .NET's built-in pieces (for example
  `System.Buffers.Binary.BinaryPrimitives`). No serializer package, and no reflection-based serializer
  (principle 8; the NativeAOT job must pass).
- **Where it lives:** the reader, writer, format exception and marker attribute in `Economicon.Core` (tier L:
  integer-only, overflow throws, no static mutable state); the generator in `Economicon.Analyzers`, beside
  M1's typed log generator (epic, Breakdown).
- **Little-endian** (epic, *Byte form*), like M1's store byte form.
- **One integer encoding** for the whole format (epic, Breakdown); which one is the agents' choice, by
  measurement.
- **Untrusted input** (design §8): bounds-checked reads, size limits, fuzz tests. Every limit is passed in by
  whoever reads (a save loader, a command decoder, a peer), so each caller sets its own and they can move to
  content later. A default limit is a constant in one place.
- **CsCheck** is the fuzz and property-test tool (design §11, build and test tools; already in
  `quality/Packages.props`). **Golden files** are `.verified.*` files compared through our own small helper,
  not Verify (`.claude/rules/tests.md`).
- **What this goal assumes from `m1-determinism-analyzers`** (approved, being built, not merged when this was
  written): only what its goal.md promises: an `Economicon.Analyzers` project targeting netstandard2.0, built
  against the compiler packages that child adds, reaching every project that sets a tier (TestMod and
  `Economicon.Core` are tier L) through `quality/Economicon.props`, and carrying a generator for typed log
  calls. Use what it ships, not the names guessed here.
- **Public API files** change with a one-line reason in progress.md, as the workflow doc allows.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Established serializers'
  generators are evidence for trade-offs, never copied.

## Approach
0. This branch starts from `main` before `m1-determinism-analyzers` merges. Reader and writer work needs
   nothing new and goes first. Each generator task (and every task after it: the native-build check, the
   benchmark, TestMod) merges `origin/main` first; if `m1-determinism-analyzers` is not on `main`, the task is
   marked blocked with the reason "waits on `m1-determinism-analyzers` reaching main" (not an owner question),
   and the orchestrating session restarts the autopilot when it lands. The Gates item counts the cross-machine
   hash comparison only once `m1-ci-hash-compare` is on main; its absence blocks nothing.
1. Measure first: a spike times at least two integer encodings (for example fixed-width and a variable-length
   form with canonical checks) and the reader and writer shapes on the `serialize-load` shape, with
   hand-written record code. The numbers go in progress.md; no baseline is committed from it.
2. The reader and writer, kind by kind, each test-first, the golden file growing with each kind; then the
   variable-length kinds, the limits and a refusal test per reason.
3. The fuzz tests.
4. *(waits)* The generator spike: at least two shapes compared (for example generated static methods against
   an interface with static members), checked against the compiler's guidance on incremental generators and
   against how an established source-generated serializer is built.
5. *(waits)* The generator, its diagnostics, the caching test, the golden file of generated code and the
   NativeAOT round trip.
6. *(waits)* `serialize-load` on the generated record and its baseline; then TestMod.

Rejected: a reflection serializer (principle 8, NativeAOT); a serializer package (design §11 lists binary
serialization as our own); `System.IO.BinaryReader`/`BinaryWriter` as the public surface (bound to streams, no
limits set by the caller, errors that do not say where); hand-written readers and writers per struct with no
generator (design §6 names source-generated writers, and every hand-written pair is a place for a reader and a
writer to drift apart).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, one thread, exactly 0 bytes after
warm-up.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 1 `m2-binary-format` | `serialize-load`: write and read back 1,000 command-sized records (32-byte payload) | median ≤ 100 µs; 0 bytes per record | provisional |

The record is a generated struct shaped like a command: the header fields of design §4.7 (command type,
player, target tick, sequence) and a 32-byte payload, written into a reused buffer and read back, each read
checked so none is skipped. Provisional budgets follow the epic's rule: agents may tighten one from their
measurements, never loosen it; one that cannot be met is parked as a question with the measurements, and tasks
that do not depend on it go on. Text, `NamespacedId` and byte-block reads allocate by nature and are used at
load and registration, never per tick, so they have no speed budget; their allocation is bounded by their
limits (see *Done when*). Developer loop: no new limit; each fast test stays within the gate's 1 s (the large
fuzz runs go in the slow tier). The generator runs in every build, so the summary states the full gate's time
before and after.

## Moddability
No content until M3, no mod loader until M6, so a mod is a C# assembly that sees only the public API. A mod
marks its own structs and gets generated writers and readers from the same generator, through the analyzers
it already builds with (`m1-determinism-analyzers` makes them reach a project that sets a tier). It reads and
writes anything else through the same public reader and writer, under the same limits and refusals, so its
command payloads and store data (later children) get the same protection as the engine's. The size limits are
passed in by the caller, so a game can set them in content in M3 without a rewrite. No hooks, callbacks or
options for modders. Proof: the *Done when* item "A mod can use it".

## Visibility
This child adds no world state and no verb. What it adds is seen through:
- Its errors: every refusal names the byte offset, what was being read (for generated code, the struct and
  member), and the bytes needed and left or the limit, so a later `econ` verb that loads a bad file reports
  where, in its `--json` error.
- The generator's diagnostics, which name the struct, the member and its type, and the committed golden file
  of generated code.
- `econ bench --json`, which reports `serialize-load` with its numbers and baseline.
Bytes in saves, replays and bundles become inspectable as state through `inspect` and the control API in
later M2 children, which read them with this reader.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the integer encoding (fixed-width or variable-length,
chosen by the spike's numbers; little-endian either way); the reader and writer types' shape (for example a
`ref struct` over spans) and how the writer's buffer grows and is reused; the text encoding's length prefix and
the default limits; the exception type and its message form; the count kind's form; the default
`NamespacedId`'s handling; the marker attribute's name, the member order rule (declaration order or explicit
numbers), and the generated API's shape; which shapes the generator refuses beyond the minimum, and the
diagnostic IDs; the fuzz generators, case counts above the minimum, and the fuzz time and allocation bounds;
the golden file format and where the golden helper lives; how the NativeAOT job runs the generated code; where
`serialize-load` lives and which suite it joins; internal naming, namespaces and file layout; whether the
scenario reports extra numbers.
**Owner decides (park in questions.md):** loosening the budget; re-recording a baseline; any package
(including a serializer library, a snapshot-testing library, or a compiler package beyond those
`m1-determinism-analyzers` adds); changing a `.verified.*` file once it is on `main`; anything that weakens a
check; any process file; any departure from the design doc (for example a reflection-based path).

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the reader, the writer, the format exception, the marker attribute, and
  any new public member the tests or TestMod need
- New `.verified.*` golden files for the encodings and the generated code (this goal's own files may change
  until it merges; changing one already on `main` is the owner's)
- `.github/workflows/ci.yml`: the NativeAOT job's step that runs the generated code natively
- `benchmarks/baselines.jsonl`: the first `serialize-load` baseline for the owner's PC
- `quality/Economicon.props`: only if what `m1-determinism-analyzers` ships does not let the new generator
  reach the projects that declare marked structs, with a one-line reason

## Risks and unknowns
- **The analyzer project is not on `main` yet.** The generator, the native-build check, the benchmark and
  TestMod's struct wait on `m1-determinism-analyzers`; see *Approach*, step 0. If it ships a different shape
  than its goal describes (how generators reach tier projects and mods, for example only projects that set a
  tier), follow what shipped and declare test structs where the generator reaches them.
- **A second generator** must be incremental, safe under NativeAOT and readable. A pipeline that carries
  compiler symbols between steps defeats caching and slows every build; the caching test catches that. If
  the compiler packages that child adds are too old for the incremental APIs the spike picks, a version change
  is a quality setting with a reason, and a new package is the owner's.
- **Canonical bytes against speed.** A variable-length integer saves space but needs overlong checks and costs
  time; 100 µs for 1,000 records is about 100 ns per record written and read. The spike measures both before
  the public surface is built.
- **Fuzzing finds only what it generates.** Random bytes rarely get past the first length check, so the fuzz
  tests also mutate valid encodings and set length prefixes to edge values.
- **Bound checks that overflow.** In tier L overflow throws, so a length near the largest prefix value added
  to an offset must be checked without arithmetic that throws the wrong exception or wraps; the edge-length
  tests cover it.
- **Making IDs from bytes.** `EntityId`'s constructor is internal ("made by an allocator, never from bits a
  caller chose"); the reader lives in `Economicon.Core`, so it can build one without widening that API. Keep
  it that way unless a later child needs more.
- **No golden helper exists yet.** Other M1 or M2 lanes may add one at the same time; merge `origin/main`
  before building it and use one that has landed.
- **The member order rule is a contract.** Under a declaration-order rule, moving a member changes the bytes of
  every saved struct of that type. The golden files catch it in the engine; the decision record states what it
  means for mods, and `m2-saves`' migrations handle changes after that.
- **These bytes enter every later hash and file.** Changing the encoding after `m2-commands-events`, `m2-snapshots`
  and `m2-replays` build on it changes every command log and snapshot. It is settled here and frozen by the golden
  files.
- **Context size.** Plan each spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `serialize-load` listed with its numbers and baseline.
3. Read in `work/binary-format/progress.md`: the spike's numbers per encoding and generator shape, the decision
   records, and the golden test turning red on a one-byte change.
4. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job green, and the hash comparison
   too once it is on main.
