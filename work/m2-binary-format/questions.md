# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
first baseline on the owner's PC, the golden test green on three operating systems, the native run in CI,
the gate in `../tradegame-game`, and the full gate's time before and after. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T4, T5, T8, T9), as the M0 and M1 goals did (`work/m1-rng-ids/questions.md`, A1). (b) Tests that reach into
the sibling repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that
checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): "No engine file names the mod" means no file under the engine's source folder
**Question:** goal.md's "A mod can use it" item ends "No engine file names the mod", but the engine's test
projects already name TestMod (`tests/Economicon.Cli.Tests/TestModTests.cs` and five others) and must, to
test it. Which files does the rule cover?
**Options:** (a) Files under `src/`: the engine a game ships with never knows the mod, and tests are how the
mod is proven. (b) Every file outside `testmods/`: TestMod's tests would have to move into a new test project
inside `testmods/`, which no earlier goal did and which the gate would have to be taught to run.
**Chosen:** (a), checked by a `git grep` recorded in progress.md (T9).
**To change it later:** Move the tests that name TestMod into a project of its own; no engine code changes.

## A3 (plan, 2026-12-09): The tasks that wait on the build checks are left open, and the first one checks
**Question:** Five tasks (T5 to T9) need the `m1-determinism-analyzers` goal on `main`, which it is not yet.
Are they marked blocked now, or when they are reached?
**Options:** (a) Leave them open; T5 merges `origin/main` first and marks itself blocked with the reason
goal.md gives if the analyzers are not there, and the rest depend on T5. Nothing has to be cleared by hand if
the analyzers land while T1 to T4 are built. (b) Mark all five blocked now: someone has to clear five marks
later, and the autopilot would report the goal as waiting while four tasks are still workable.
**Chosen:** (a), as goal.md's *Approach*, step 0 describes. How a later session clears the mark is in
progress.md.
**To change it later:** Nothing to redo.

## A4 (T1, 2026-12-09): Numbers are stored at their full size, not packed smaller
**Question:** Which one integer encoding does the whole format use?
**Options:** (a) Fixed-width little-endian: 52 bytes for the test record, 8 to 26 µs for 1,000 records, no
second byte form for any integer. (b) LEB128 varint with ZigZag and canonical checks: 22.6 bytes for the same
record, 68 to 162 µs (over the 100 µs budget on a busy machine), and overlong and out-of-range forms to
refuse and test. Numbers and sources: progress.md, T1.
**Chosen:** (a). It is the only one inside the budget whatever else the PC is doing, and it leaves nothing
non-canonical to refuse. Files are larger before compression, which `m2-snapshots` adds.
**To change it later:** Every golden file, and after `m2-commands-events`, `m2-snapshots` and `m2-replays`
every command log, snapshot and replay written with it. Cheap until this goal merges, costly after.

## A5 (T1, 2026-12-09): Writing goes through a buffer that grows; reading works over any bytes in memory
**Question:** What shape do the writer and the reader have?
**Options:** Writer: (a) a sealed class owning a buffer that doubles up to the caller's limit and is reused
(20 to 26 µs); (b) a `ref struct` over the caller's span, which cannot grow (8 to 14 µs); (c) a `ref struct`
over an owning class (9 to 16 µs), where a forgotten commit or a second writer loses bytes silently. Reader:
(a) a `ref struct` over a `ReadOnlySpan<byte>`; (b) a class over an array, 10 to 25% slower and unable to
read a span.
**Chosen:** Writer (a), reader (a). The class writer is 3.8 to 5 times inside the budget and has nothing a
caller can get wrong; generated code can avoid its per-call cost by reserving a whole struct at once (4.5 to
7 µs measured), which T5 decides.
**To change it later:** The public API of the two types and every call to them: generated code changes with
the generator, hand-written callers by hand. The bytes do not change.

## A6 (T1, 2026-12-09): A refused file says which field was being read, because each read names it
**Question:** What is the format exception, and how does a generated reader get the struct and member into
its message?
**Options:** Type: (a) our own sealed exception deriving from `Exception` with the offset and what was being
read as properties; (b) deriving from `FormatException`, which callers catch around number parsing; (c)
`InvalidDataException`, sealed and thrown by .NET's own code too. Naming the member: (a) every read takes the
name of what it reads (no measured cost); (b) generated code catches and rethrows (17 to 37% slower); (c) one
check a struct with a path that works the member out (truncation only).
**Chosen:** (a) and (a). Hand-written and mod code names its reads the same way generated code does.
**To change it later:** The exception's base type is a public API change with no effect on bytes. Dropping
the name argument touches every read call.

## A7 (T2, 2026-12-09): Reference files are plain text you can read, one value and its bytes a line
**Question:** What form do the committed golden files take, and how does a test find them?
**Options:** (a) Text, one line a value with its bytes in hex, in `<name>.verified.txt` beside the test's
source file; kept to the same bytes on every system by `.gitattributes`' `* text=auto eol=lf` and compared
exactly. (b) A raw binary file: nothing to normalise, but a change cannot be read or checked by hand.
Finding the file: (a) beside the source file through `[CallerFilePath]`; (b) copied to the output folder.
Sources: progress.md, T2.
**Chosen:** (a) and (a), through `Economicon.Testing.Golden.Verify`. A difference names the line and leaves
what the test produced in a `.received.txt` file git ignores; the golden file is never written by a test.
**To change it later:** Rewrite the helper and re-save every golden file in the new form; the bytes they
freeze do not change.

## A8 (T2, 2026-12-09): Mods can raise the same bad-file error the engine raises
**Question:** Who can construct `ByteFormatException`?
**Options:** (a) A public constructor taking the message, the offset and what was being read. (b) An
internal constructor only, which the build refuses unless the three standard public exception constructors
are added too (Roslynator RCS1194; its analyzer skips only a class with a primary constructor), and those
would let anyone make one with no offset at all.
**Chosen:** (a), as a primary constructor like the repo's other exception. A mod's hand-written reader can
refuse a value with the same exception a loader already catches. The engine's own refusals are all worded
in one place (`ByteFormatRefusal`).
**To change it later:** A public API change; no bytes change.

## A9 (T2, 2026-12-09): A writer's size limit is checked when it is made, not when memory runs out
**Question:** What happens with a writer limit no buffer can reach, and how large is a writer's first buffer?
**Options:** (a) Refuse a limit below 0 or above `Array.MaxLength` with `ArgumentOutOfRangeException` when
the writer is made. (b) Accept any `int` and cap it silently. (c) Accept it and let growth fail with the
runtime's out-of-memory error. First buffer: 256 bytes or the limit if smaller, doubling up to the limit.
**Chosen:** (a): a limit is the caller's own code, not untrusted input, so a wrong one is a bug to show at
once. A writer under a 64 MB limit allocates under 4 KB for its first value (tested).
**To change it later:** One constructor check and one constant; no bytes change.

## A10 (T3, 2026-12-09): Text, blocks and lists say how long they are in four bytes up front
**Question:** What stands in front of a text, a byte block and a list to say how long it is?
**Options:** (a) An unsigned 32-bit number, low byte first: bytes for a text or block, elements for a list
(what Borsh does). (b) A variable-length number (Protocol Buffers, .NET's `BinaryReader`): one to five bytes,
but a second number encoding, which A4 ruled out, with overlong forms to refuse. (c) 16 bits (blocks capped
at 65,535 bytes) or 64 bits (four bytes spent on lengths nothing can hold). Sources: progress.md, T3.
**Chosen:** (a). Every prefix value is a length, so nothing non-canonical exists; anything above what the
caller allows or the input holds is refused before it is used.
**To change it later:** The golden file of these kinds, and every save, replay and order holding a text, a
block or a list once later goals write them. Cheap until this goal merges, costly after.

## A11 (T3, 2026-12-09): Text must be proper Unicode, both when saved and when loaded
**Question:** What happens to text whose bytes are not valid UTF-8 on read, or that holds half of a
surrogate pair on write?
**Options:** (a) Refuse both: bad bytes with the format exception, a bad string with `ArgumentException`.
(b) Replace the bad part with a stand-in character, as `Encoding.UTF8` does by default: two different files
would read as one text, and a text would be saved as something other than what was in memory.
**Chosen:** (a), as RFC 3629 requires of a decoder. It is what gives a text exactly one byte form.
**To change it later:** Two checks; files with malformed text that were refused would start loading.

## A12 (T3, 2026-12-09): A field with no ID set is saved as "no ID" and loads back the same
**Question:** What does writing the default (empty) `NamespacedId` do?
**Options:** (a) One byte form, a length of zero, which reads back as the default. (b) Refuse it on write:
every ID read is then a real one, but each field that may be unset needs its own flag, and an unset field
fails the save that holds it.
**Chosen:** (a). The empty text is not an ID, so a zero length means only "no ID". Code that needs a real
ID checks for the default after reading.
**To change it later:** One line in the writer and one in the reader, and one golden line; files holding an
unset ID would stop loading.

## A13 (T3, 2026-12-09): Default size limits: 4 KB of text, 4 MB per block, 65,536 list items
**Question:** What are the default limits, and how does a reader get them?
**Options:** (a) Public constants (`ByteLimits`) a caller passes explicitly on every read. (b) Optional
parameters that fall back to them, which is how a limit gets forgotten. Values: the block's 4 MiB is gRPC's
default message limit; the text's 4 KiB and the count's 65,536 have no precedent and are judgment.
**Chosen:** (a). Every read still names its limit; the constants are for callers with no number of their
own yet. Nothing in the repo passes them today.
**To change it later:** One constant each; no bytes change. A game sets its own limits in content later.

## A14 (T3, 2026-12-09): A byte block is read in place, not copied
**Question:** What does reading a byte block or raw bytes return?
**Options:** (a) A view of the input (`ReadOnlySpan<byte>`): nothing allocated; a caller that keeps the
bytes copies them. (b) A new array every time, even for a caller that only hashes or forwards them.
**Chosen:** (a). The compiler stops a view from outliving the input it points into.
**To change it later:** A public API change to two methods and their callers; no bytes change.

## A15 (T4, 2026-12-09): Each kind of read faces 100,000 damaged inputs per full check, 500 per quick one
**Question:** What inputs do the fuzz tests use, how many, and what may one input cost in time and memory?
**Options:** Inputs: (a) random bytes alone, none of which got past the length of a text, block, list or ID
in 20,000 tries; (b) one random input to three made from what the writer gives, with a length set to an edge
value, a bit flipped, the end cut off, bytes added or bytes lost: about a third get past the first length.
Time: (a) a limit on the whole run, which names no input; (b) the test watches the input being read and
fails if one takes over 10 s. Memory: 4 KB plus 4 bytes for each byte of input; the most measured was 3.1 KB. Numbers: progress.md, T4.
**Chosen:** (b) and (b), for each of 17 kinds of read and a record of all of them. A failure prints the
input and the seed that makes it again. No defect was found in over 8 million inputs.
**To change it later:** Constants in one test file; nothing else depends on them.

## A16 (T5, 2026-12-09): Data is saved in the order its fields are written in the code
**Question:** In what order does a marked struct's generated code write its members?
**Options:** (a) Declaration order, as Borsh and MemoryPack's default do: nothing to write, the generated
file shows the order. (b) A number on every member, as MessagePack and Protocol Buffers do: their bytes carry
the number, which lets an old reader skip a new member; these bytes carry none (A4, A10), so numbers would
only stop a move in the source from changing the bytes, at the cost of an attribute per member and
diagnostics for a missing or repeated number. Sources: progress.md, T5.
**Chosen:** (a). Moving, adding, removing or retyping a member changes the bytes of every saved value of
that type; swapping two members of one size reads old values back swapped. The engine's structs are guarded
by golden files, a mod guards its own the same way, and `m2-saves`' migrations handle changes after that.
**To change it later:** Numbers can be added as an optional attribute without changing existing bytes.
Changing the default order would change every golden file and every saved value of a marked struct.

## A17 (T5, 2026-12-09): Every field of marked data is saved; none can be left out
**Question:** Which members of a marked struct are written, and how does the generated reader set them?
**Options:** Members: (a) every instance field, the hidden field behind an auto-property included; (b)
public members only, with attributes to include and ignore others (MemoryPack). Setting them: (a) an object
initializer inside the struct, which sets private members, `init` properties and a positional record's, but
not a `readonly` field or a get-only property; (b) a generated constructor, which a struct with a primary
constructor does not allow without matching parameters to members.
**Chosen:** (a) and (a). The bytes hold all of a value, so equal values have equal bytes. A member the
reader cannot set, or of a type with no fixed size, is a compile error naming the struct, the member and
its type (ECON0120 to ECON0122).
**To change it later:** Generator changes only; an opt-out attribute or constructor support is additive.

## A18 (T5, 2026-12-09): Marked data gets its save and load code written into it, nothing to register
**Question:** What API does the generator give a marked struct?
**Options:** (a) Two static methods generated into the partial struct, `Write(ByteWriter, in T)` and
`Read(ref ByteReader)`. (b) The same two as the implementation of a public interface with static abstract
members, so generic code can handle any marked struct (how MemoryPack is built): the same speed, measured,
but a public type nothing in this goal would call. (c) Extension methods in a generated class, which
cannot reach private members.
**Chosen:** (a), behind the attribute `[ByteFormat]`. The interface is one public type and a base list on
the generated code, added when a caller needs it (the command registry of `m2-commands-events`, perhaps).
**To change it later:** Adding the interface changes no bytes and neither signature. Renaming the
attribute or the methods touches every marked struct and every call.

## A19 (T5, 2026-12-09): Generated save code is folded into its caller, so it costs what hand-written costs
**Question:** How are the generated bodies written, and is the faster "one check a struct" form built now?
**Options:** (a) One call a member, methods left plain: 25 to 48 µs for 1,000 records, 34 to 53 µs in the
build games ship as. (b) One call a member, methods asked to inline: 16 to 30 µs, and 13 to 25 µs in the
shipped build, the same as hand-written calls. (c) One size check a struct with members at fixed offsets: 6
to 11 µs, but it needs about two dozen new public entries in the engine and a second body to name the
member when input is cut. Numbers: progress.md, T5.
**Chosen:** (b). It is 3.4 to 7.5 times inside the 100 µs budget with nothing added to the public API.
**To change it later:** (c) changes only generated bodies and adds engine entries; no bytes and no
generated signature change.

## A20 (T6, 2026-12-09): The build step hands on finished text, so it needs no extra plumbing to stay fast
**Question:** What does the generator's first step pass on, so that an edit elsewhere re-uses its output?
**Options:** (a) The file's name and text, two strings, which compare by value as they are. (b) Records
describing the struct, as T5's prototype had, which need a value-comparing array type and a compiler shim
(about 40 lines) and build the text only when the description changes. Measured on the shipped generator:
(a) gives `Cached` for both structs after an unrelated edit and after a comment, and `Modified` only for
the struct whose member changed. Numbers: progress.md, T6.
**Chosen:** (a). The same caching with nothing added; building a few dozen short strings on an edit is
not a cost worth a model.
**To change it later:** Two files in the generator; no generated code and no bytes change.

## A21 (T6, 2026-12-09): Generated code is the same text on Windows, Linux and Mac, line ends included
**Question:** Which line end do generated files use?
**Options:** (a) `\n` everywhere. (b) The building machine's own, as the log generator wrote until now
(`\r\n` on Windows), so the same source gave different generated text on different systems.
**Chosen:** (a), in the code both generators share, so the log generator's files changed their line ends
on Windows and nothing else. A golden file of generated code is then one file for every system.
**To change it later:** One line; the golden files of generated code would need a per-system form.

## A22 (T6, 2026-12-09): The save code shown in the repo comes from a sample, checked against a real build
**Question:** Which struct's generated code is committed, and how is it produced?
**Options:** (a) The generator run by the compiler over a source string in the analyzer tests, compared
with two golden files. (b) The files the real build of the core tests writes, through a build setting that
emits them into the test folder on every build, where a stale file could pass.
**Chosen:** (a). The structs that are run (`Order`, `Crate` in the core tests) have the same shape, and a
one-off build with the files emitted showed the real build writes the same code.
**To change it later:** Move one test and its two golden files; nothing else depends on it.

## A23 (T7, 2026-12-09): A build error for marked data comes from the same step that writes its save code
**Question:** Where do the generator's compile errors come from, and how do they pass through it without
slowing every build?
**Options:** (a) The generator reports them, each held as plain values (the file, the position, the names)
and turned into an error at the end. (b) A separate analyzer, which the compiler's guidance suggests: the
rule for what is refused would live in two places that must agree. (c) The generator, holding the
compiler's own position object: measured, an edit elsewhere in the file made the error again. Sources:
progress.md, T7.
**Chosen:** (a). A struct is written or refused in one place, and tests show every output is kept as it is
after an edit that touches no marked struct.
**To change it later:** Move three rules into an analyzer; no bytes and no generated code change.

## A24 (T7, 2026-12-09): Marked data with a shorthand constructor is refused unless it is a record
**Question:** What happens to a marked struct with a primary constructor that is not a record?
**Options:** (a) Refuse it (ECON0122). A parameter a member uses is kept by the compiler in a field no
source can name (seen as `<quantity>P`), so generated code can neither write nor set it. (b) Work out which
parameters are captured and refuse only those structs: more code for a shape nothing in the repo uses.
**Chosen:** (a). A positional record is not affected: its parameters are properties and are written.
**To change it later:** One check in the generator; allowing more is additive.

## A25 (T7, 2026-12-09): A field named like the generated save or load code gets the compiler's own error
**Question:** What happens when a marked struct already has a member named `Write` or `Read`?
**Options:** (a) Leave it to the compiler, which refuses the pair with CS0102, naming the struct and the
name (tested). (b) A fourth diagnostic, or a wider ECON0122 that would also refuse a harmless overload such
as `Write(Stream)`.
**Chosen:** (a). It is already a build error that says which name clashes.
**To change it later:** One check and one message in the generator.

## A26 (T8, 2026-12-09): A thousand orders must save and load in half the time first allowed
**Question:** What budget does `serialize-load` get, now that the real scenario is measured?
**Options:** Median: (a) the provisional 100 µs; (b) 28 µs, 1.9 times the quiet median as the other scenarios
were tightened, which runs with every allowed processor busy (28.4 to 30.7 µs) break; (c) 50 µs. 99th
percentile: 42 µs (2.5 times the worst quiet one; a loaded run measured 55.6) or 100 µs. Maximum, which the
provisional did not name: 170 µs (2.5 times the worst tick of five quiet runs; later runs measured 166.8 and
201.1), `entity-ids`' 300 µs, or `diag-load`'s 2 ms. Numbers: progress.md, T8.
**Chosen:** 50 µs, 100 µs and 300 µs. The quiet PC measures 14.5 µs, the loaded one up to 30.7 µs, the
native build 17.3 to 18.0 µs; every run allocated nothing.
**To change it later:** Three numbers in `EngineSuite.cs` and the test that pins them. Tightening further
is free; loosening is the owner's.

## A27 (T8, 2026-12-09): The build games ship as is checked by running the save and load code in it
**Question:** How does the NativeAOT job run the generated writer and reader and hold their bytes to the
golden file?
**Options:** (a) The benchmark program the job already publishes natively, with a flag: it runs 110,000
records through the generated code, each compared with what was written, fails on a byte allocated, and
prints two fixed records' bytes, which the job compares with the committed golden file. (b) `econ bench` in
the native `econ`: it judges times, which a shared runner cannot, and prints no bytes. (c) A new `econ`
verb, which goal.md leaves out.
**Chosen:** (a). The same golden file is checked by a test in the regular build on all three systems.
**To change it later:** One class, one flag and one CI step; no bytes change.

## A28 (T9, 2026-12-09): The sample mod's saved data is one sale of widgets, tested beside its other tests
**Question:** Which struct does TestMod mark, and where is it tested?
**Options:** Struct: (a) a record of one sale (`WidgetSale`: the buyer, the widgets, the price of one, the
money earned), the mod's own domain and four members of three kinds; (b) a struct of every kind, which the
engine's own tests already have (`Order`). Test: (a) in `tests/Economicon.Cli.Tests`, where the mod's seven
other test files are and which already references the golden helper; (b) a test project inside `testmods/`,
which A2 ruled out. A record's own equality uses `EqualityComparer`, so the mod's assembly now references
the runtime library `System.Collections`; the test that lists what a mod references allows runtime
libraries by its own comment and gained that one name. No engine assembly was added.
**Chosen:** (a) and (a). The test names each member when it builds the value, so two members of one size
swapped in the declaration change the golden bytes (seen red under that swap).
**To change it later:** One struct, one test file and one golden file; nothing in the engine names them.

## A29 (T9, 2026-12-09): The full check's time was compared in two fresh copies, and the build timed alone
**Question:** How is "the full gate's time before the generator and after it" measured on a PC that is
never quiet?
**Options:** (a) One run of the full check at each commit: the test step of the same code moved by 43 s
between two runs, more than any difference to be found. (b) Both commits in fresh copies, the full check
run alternately, and the build step, the only one the generator runs in, timed three more times each way.
**Chosen:** (b). The whole check took 122 to 153 s before and 156 to 164 s after, inside the PC's own
noise; a build with nothing changed takes 2.5 to 3.2 s either way, and a full recompile 14.7 to 16.1 s
before and 15.3 to 22.6 s after, with everything else the goal added compiled too. Numbers: progress.md, T9.
**To change it later:** Nothing to redo.

## A30 (T10, 2026-12-09): The two new speed checks run one after the other, the one from main first
**Question:** In which order do `schedule-load` and `serialize-load` sit in the `engine` suite, and how is
`EngineSuite.cs` (420 lines with both, limit 400) split?
**Options:** Order: (a) main's `schedule-load` first, then this goal's `serialize-load`: what is already on
`main` keeps its place and its tests' positions, and only this goal's three tests move from position 5 to 6;
(b) the other way round, which re-points main's tests instead. Split: (a) a second file of the same class,
`EngineSuite.Budgets.cs`, holding every scenario's tick counts and budget with the measurement each was set
from, as `DMath` is split across `DMath.Exp.cs`, `DMath.Log.cs` and the rest; the constants stay private;
(b) a separate type for the budgets, which makes them at least internal and adds a name for no caller;
(c) moving the two world scenarios' starts out, which splits one list of scenarios across two types.
**Chosen:** (a) and (a). `EngineSuite.cs` is 271 lines and `EngineSuite.Budgets.cs` 159; no number, budget or
tick count changed, and each scenario's baseline is the line its own side recorded.
**To change it later:** The order is one list and three test positions; the split is two files of one class.

## A31 (T11, 2026-12-09): The save-and-load speed check now runs last, after the two that landed before it
**Question:** With main's `hash-load` in the `engine` suite too, where does `serialize-load` sit, and how do
eight scenarios fit a `Scenarios()` method the build holds to 50 lines (main alone is exactly 50)?
**Options:** Order: (a) main's order kept and `serialize-load` after it, as A30 chose; (b) `serialize-load`
before `hash-load`, which re-points the seven of main's tests that find `hash-load` at position 6. Length:
(a) the two newest scenarios each made by a private method, their bodies moved as they are, which leaves
`Scenarios()` at 41 lines; (b) only `serialize-load` moved out, which leaves it at 51; (c) the limit raised,
which is the owner's. Tests: this goal's three find `serialize-load` by name, so the next scenario another
goal adds does not move them; the list of all eight names in one test still holds the order.
**Chosen:** (a), (a) and by name. No budget, tick count or baseline changed.
**To change it later:** One list, two small methods and one test helper.
