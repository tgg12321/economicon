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

## A7 (T2, 2026-12-09): Golden files are plain text you can read, one value and its bytes a line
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
