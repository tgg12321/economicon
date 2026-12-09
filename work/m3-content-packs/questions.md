# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the reader's and the
scenario's numbers on the owner's PC, the committed baseline, the gate in `../tradegame-game`, and CI green on
the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run in progress.md (T1, T2,
T8, T10), as `m1-fixed-math`, `m1-rng-ids`, `m1-measurement` and both M0 goals did (their A1 and A2).
(b) Tests that reach into the sibling repo, call GitHub or assert a real time: they fail on CI runners and for
anyone without that checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): Research prototypes keep their notes and numbers; the throwaway code is not kept
**Question:** goal.md asks for the reader spike as its own task, before any public surface. What does a spike
leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed, as in `m1-fixed-math`, `m1-rng-ids`, `m1-measurement` and M0.
(b) Commit the prototypes: code nobody asked for, kept green from then on, and replaced within a task or two
by the real type's own tests.
**Chosen:** (a). The spike's value is the numbers and the reasoning, and T2 builds the chosen reader with
tests of its own. The generated `content-read`-size file is made by a throwaway generator too: committing a
file of 20,000 defs would weigh on every clone, and T10's bench scenario generates its own packs.
**To change it later:** Re-run the spike's measurements; nothing in `src/` or `tests/` depends on the
prototypes.

## A3 (T1, 2026-12-09): The engine reads data files with its own reader, so the errors are ours to word
**Question:** Should the position-keeping reader be built on .NET's `Utf8JsonReader`, or as our own UTF-8
tokenizer?
**Options:** (a) `Utf8JsonReader` with a byte-offset-to-line table: correct on every line case once a UTF-8
validator is added, but every syntax fault arrives as one `JsonException` with no error code, so the fault
kinds goal.md lists (unclosed string, unclosed comment, missing comma, missing colon, stray character) can
only be separated by matching .NET's English message text, and its fault column is a byte count, not the
UTF-16 column every value reports. Median 61.6 ms at `content-read` size, or 24.9 ms with a walked cursor
instead of the table. (b) Our own tokenizer: 21.0 ms, every fault kind and its wording ours, lines and
columns in one unit for values and faults alike, and about 450 lines of grammar we own.
**Chosen:** (b), decided on the errors rather than the speed. The content error type this goal creates is the
one every later M3 stage adds its kinds to, and a kind recovered by searching another library's prose cannot
carry that. To make owning the grammar safe, `Utf8JsonReader` stays in the repo as the differential fuzz
oracle: 20,000 random, mutated and truncated inputs compared accept-for-accept gave 0 mismatches in the
spike, and T2 keeps that as a standing test target. This keeps design §7's JSON with comments and trailing
commas; it departs from the "(System.Text.Json source generation)" parenthetical in §7's *Defs* line for the
reading path only, which goal.md had already rejected for manifests because `JsonSerializer` errors give JSON
paths instead of lines. Source generation still covers `econ content schema` and the CLI's JSON output.
**To change it later:** The tokenizer sits behind the public reader API, so swapping it for the walked-cursor
`Utf8JsonReader` variant changes no caller, as long as the fault kinds stay ours (which would then mean
matching .NET's message text). Full details and measurements in progress.md, T1.

## A4 (T1, 2026-12-09): Lines and columns are counted the way a text editor shows them
**Question:** What unit is a column, where does a value's position point, and how are the different line ends
counted?
**Options:** (a) UTF-16 code units, 1-based, which is the caret column every editor and IDE shows, so a
modder reading an error can put the cursor on it. (b) Bytes, which is what `JsonException.BytePositionInLine`
reports and what the platform tracks internally: free to compute, but a line holding any non-ASCII character
gives a number that matches nothing the modder can see. (c) Unicode scalar values, which matches no common
editor.
**Chosen:** (a). Lines and columns are both 1-based. A value's position is its **first character**, which for
a string and for a member name is the opening quote; all three prototypes agreed on this and the spike's
first oracle was the thing that was wrong. `\n`, `\r\n` and a lone `\r` each end exactly one line, so the
same file saved with Windows or Unix line ends gives identical lines and columns - proven by a case that
compares every value of both. A 4-byte UTF-8 character counts as 2 columns, because that is the surrogate
pair an editor counts. Faults report in the same unit as values: `JsonException`'s byte count is converted
through the line table, so no error ever reports a column in a different unit from the values around it.
**To change it later:** A different unit would change the column in every content error and in every test
that asserts one; the line numbers would not move.

## A5 (T1, 2026-12-09): Data files may nest 64 levels deep, and deeper is an error naming the line
**Question:** What is the reader's nesting-depth limit?
**Options:** (a) 64, which is `JsonReaderOptions.MaxDepth`'s documented default and so the depth every other
.NET JSON tool already accepts; a pack far past any depth real def files use, and shallow enough that a
hostile file cannot drive the reader deep. (b) A larger limit such as 1,000: no content this engine loads
needs it, and it widens what an untrusted pack can do. (c) No limit: a crash on a deeply nested file, which
design §8 forbids for untrusted input.
**Chosen:** (a) 64. The limit is counted on objects and arrays only, not on member names, and tripping it is
one content error at the line where the 65th level opens - never an exception. The reader counts its own
depth rather than relying on the platform's, so the limit holds whatever the reader is built on. The
differential fuzz uses the same number on both sides, which is why a nesting rejection ours makes alone is
one of the three allowed stricter cases.
**To change it later:** One constant and the test that proves the fault; raising it would need a new
measurement of the deepest file the reader can take without a crash.

## A6 (T1, 2026-12-09): A file's values are kept in one compact table instead of an object each
**Question:** How does the tree carry pack, path, line and column on every value?
**Options:** (a) The file's bytes plus a flat table of 28-byte records, one per value, with pack and path held
once on the file and handed out through a small handle a caller holds by value: measured at 17.8 MB live for
20,000 defs. Text is decoded from the bytes on demand, so a number keeps its exact source text and nothing
parses it. (b) One object per value, each carrying pack, path, line and column itself: measured at 274.6 MB
for the same file, **15.5 times more**, and one allocation per value for the collector to walk.
**Chosen:** (a). Both give every value its pack, path, line and column; (b) simply pays an object header and
two references per value to repeat what the file already knows. Loading runs as a background job and may
allocate, but 275 MB for one content file would be felt by a game loading a full pack set, and the later
fingerprint, patching and binding stages all walk this tree. The nodes are trimmed to their exact length when
a file is finished, which is what keeps a 6.9 MB file's tree at 24.4 MB rather than 41.9 MB of array
capacity.
**To change it later:** The handle is what callers hold, so the table's own layout can change freely; moving
to one object per value would change every caller and cost the memory above.

## A7 (T1, 2026-12-09): A game or mod tool sees a reader, a file, a value and an error, and nothing else
**Question:** Which parts of the reader and its tree are public?
**Options:** (a) The smallest surface a caller outside the assembly needs: the reader's entry point, the
parsed file (its pack, path and root), the value handle (kind, pack, path, line, column, exact text, children
and members), the value-kind list, and the content error with its pack, path, line, column, stage, kind, the
IDs involved and its JSON form. The node record, the tokenizer, the tree builder, the line helpers, the UTF-8
validator and the name tables stay internal. (b) Also public: the node record and the builder, so a module
could build a tree itself. Nothing in M3 needs that, and it would freeze the layout A6 deliberately keeps
free to change.
**Chosen:** (a). goal.md asks for the smallest surface that callers outside the assembly need, and
`m3-defs-binding` reads values through the handle, which (a) gives it. A later child may make more public if
a module def type needs it; widening a public surface later breaks nothing, narrowing one does.
**To change it later:** Adding to the declared public API file is additive and breaks no caller; the exact
type and member names are T2's to settle when it writes them.

## A8 (T2, 2026-12-09): A broken data file is an ordinary answer, not a crash
**Question:** How does the reader hand back a fault, given that a bad pack must never throw?
**Options:** (a) One result that holds either the file that was read or the one fault that stopped it, with
nothing thrown for a broken file; the only exceptions left are for a caller that passes nothing at all for
the pack or path, which is a mistake in the game's own code, not in a pack. (b) Throw an exception carrying
the fault, which would make every caller wrap every read and would make a broken mod look like an engine
failure. (c) Collect every fault in one file and carry on reading past the first: a reader cannot know what
the rest of a file was meant to be once its structure is broken, so the extra faults would be guesses.
**Chosen:** (a), one fault per file, at the first thing that is wrong. The later stages are where many faults
are reported at once: this goal's own *Done when* asks for every reading fault of a pack set in one run,
which is one fault per file across many files, not many per file.
**To change it later:** Returning a list instead of one fault would change the result type every caller
reads, and each later stage would have to decide what to do with a half-read file.

## A9 (T2, 2026-12-09): A value's text is exactly what the file says, escapes and all
**Question:** Should the reader decode a string's backslash escapes, or hand back the source text?
**Options:** (a) Hand back the source text between the quotes, undecoded, the same way a number keeps its
digits. One rule for every value, nothing allocated or decoded that a caller may not want, and the text a
fault names is the text the modder sees in the file. (b) Decode escapes in the reader, which would make a
string's text differ from the file's own characters, decide a question the binding stage owns, and cost a
pass over every string whether or not anyone reads it.
**Chosen:** (a). The escapes are checked while reading, so what comes back is always decodable: an escape
JSON does not allow, and a half of a surrogate pair written on its own, are both faults at their line. So
the stage that binds a string to a field decodes a string it already knows is sound.
**To change it later:** A decoding step can be added beside the text without changing it; a caller that
already decodes would then be decoding twice, which is the only thing to check.

## A10 (T2, 2026-12-09): Half of a surrogate pair written on its own is a fault
**Question:** The listed faults do not name an escape for half of a surrogate pair. Is it a fault?
**Options:** (a) A fault at the escape's line. Half a pair is not a character, so it cannot be written as
text at all: anything that later turned that string into text would have no value to put there, and the
failure would surface far from the file that caused it. The platform's own reader accepts it while reading
and only fails later, when the value is turned into text - measured in this session. (b) Accept it and let a
later stage fail, which would report a fault with no line and no file to point at.
**Chosen:** (a), as its own fault kind so it is not confused with a mistyped escape. This is the engine being
stricter than the platform on purpose, which is why the fuzz target lists it among the three rules where a
rejection the engine alone makes is expected.
**To change it later:** One check and its three tests; files that were accepted would stay accepted, because
nothing valid is refused by it.

## A11 (T3, 2026-12-09): A file's path means exactly what it says, capital letters and all
**Question:** How are two paths in one pack compared, and what happens when two differ only in case?
**Options:** (a) Ordinal and case-sensitive, with two paths in one pack that differ only in case refused as a
fault of the pack. One rule on Windows, Linux and macOS, so a mod asking for `Defs/Goods.json` is told it is
not there everywhere rather than getting a file on Windows and nothing on Linux. (b) Case-insensitive, which
would make a mod written on Windows appear to work and then fail on a player's Linux machine, and would have
to pick a case-folding table that is the same on every machine (the file systems' own tables are not). (c)
Case-sensitive but allowing the pair, which would give the same pack two files on Linux and one on Windows
and so a different load on different machines - the thing design section 5 forbids.
**Chosen:** (a). Measured in this session: Windows folds the second name onto the first, so a folder there
cannot hold the pair at all; only Linux can, and there the pack is refused. The comparison that detects the
pair is .NET's ordinal case-insensitive one, which is a fixed table built into the runtime rather than the
file system's, so the answer does not change with the machine.
**To change it later:** The comparison used for the file list, the lookup and the clash check is one rule in
one place, but a mod that relied on case-insensitive lookup would be a change players would notice, and every
pack already written would have to be re-checked for clashes.

## A12 (T3, 2026-12-09): A pack's files come back in one order, whatever order the folder gives them in
**Question:** In what order are a pack's files listed, and which fault does a pack with several report?
**Options:** (a) Sorted by the whole path, ordinal, before anything else happens: both the list a caller sees
and the order the pack's own entries are judged in. The list is the same whatever order the file system
enumerated them, and the one fault a broken pack reports is the fault of its ordinally first bad entry - the
same fault on every machine. (b) The order the file system returns, which differs between Windows, Linux and
macOS and even between two folders on one machine, so def loading would read files in a different order on a
player's machine than on the author's. (c) Sorted for the caller but judged in enumeration order, which would
give the same broken pack different errors on different machines, and a modder a different thing to fix
depending on where the pack was opened.
**Chosen:** (a). Sorting first costs one sort of a list the pack has to build anyway, and it is what makes
both the file list and the error of a broken pack a function of the pack alone. Ordinal means a capital sorts
before a lower-case letter (`Zeta.json` before `alpha.json`), which is not how a person would read a list but
is the only order that needs no language or culture to define it.
**To change it later:** The order is one comparer in one place; a different one would change the order def
loading reads files in, which `m3-defs-binding` and the content fingerprint both depend on.

## A13 (T3, 2026-12-09): A pack holds files, never a shortcut to a file somewhere else
**Question:** How are symbolic links and junctions found in a folder pack, and are any of them allowed?
**Options:** (a) Any entry whose link target is set is refused, whether it points out of the pack or into it,
and the walk never follows one. .NET reports a link the same way on all three systems - a non-null link
target - so one check covers a symbolic link on Linux and macOS and both a symbolic link and a junction on
Windows. (b) Refuse only a link whose resolved target lies outside the pack. That is the smaller rule goal.md
asks for, but a link into the pack would list one file twice, and a zip pack cannot express a link at all, so
the folder and zip forms of one pack would stop giving the same file list. (c) Follow links and check nothing,
which is what .NET's own recursive enumeration does: measured in this session, `Directory.EnumerateFiles` with
`AllDirectories` walked straight through a junction and listed a file outside the pack.
**Chosen:** (a), refusing every link. It satisfies what goal.md asks for and keeps the folder and zip forms of
a pack identical, which goal.md also asks for; a pack author loses nothing, since the file can simply be put
in the pack.
**To change it later:** One check. Allowing links that stay inside the pack would need a target resolution, a
decision about the same file appearing under two paths, and a rule for what the zip form of that pack is.

## A14 (T3, 2026-12-09): One file of a pack may hold 64 MB, and its path 200 characters
**Question:** What are the limits on one file of a pack and on the length of a path inside it?
**Options:** (a) 64 MB a file and 200 characters a path. The largest content file measured for this engine is
6.5 MB (20,000 defs), so the file limit is ten times the real case and still comfortably past the largest
asset a pack carries - a music track or a 4096 by 4096 texture - while small enough that one file can never
exhaust a small PC's memory. Windows cannot open a path past 260 characters without long paths switched on,
and the pack's own folder takes the rest of that, so 200 keeps every pack readable on all three systems and
also bounds how deep a folder walk can go. (b) No path limit, which goal.md's list of limits does not name:
then a path too long for the file system reaches it and comes back as an exception, which design section 8
forbids for untrusted input. (c) A much larger file limit, say 1 GB, which no content needs and which lets one
pack file take a player's memory.
**Chosen:** (a). Both are enforced while reading: the file limit on the bytes that actually arrive, never on
the length the file system or an archive reports, and the path limit before a path reaches the file system at
all.
**To change it later:** Two constants and their tests. Raising the file limit would need a measurement of what
a pack file that size costs to read; raising the path limit would need long paths switched on, which is not
something the engine can ask of a player's Windows.
