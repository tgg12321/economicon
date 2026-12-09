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

## A15 (T4, 2026-12-09): A pack says what it is in one file called pack.json
**Question:** What is the manifest's file name, and what are its fields called?
**Options:** (a) `pack.json`, with the fields `id`, `version`, `gameVersions`, `dependencies` and
`carriesCode`. The name says what the file describes in the engine's own word for it, and the fields are the
five things goal.md asks a manifest to give, each named after the thing it holds. (b) Factorio's `info.json`
with its field names (`name`, `version`, `factorio_version`, `dependencies`): read in this session at
lua-api.factorio.com/latest/auxiliary/mod-structure.html. `info` says nothing about what the file is for;
`name` is this engine's word for the other half of an ID, so a field called `name` holding a pack ID would
read wrong beside every `pack:name` in the engine; and a field named after one game cannot be in an engine
many games are built on. (c) Minecraft's `pack.mcmeta` (minecraft.wiki/w/Pack.mcmeta, read in this session),
which has no ID, no version and no dependencies at all - it declares compatibility as a format number - so it
settles none of what this goal needs.
**Chosen:** (a). `id`, `version` and `gameVersions` are required; `dependencies` (none) and `carriesCode`
(false) have defaults. Multi-word field names are camelCase, which is the shape of every multi-word key the
engine already writes in its own JSON output. `gameVersions` is required rather than defaulted: a pack that
said nothing would be taken to work with every version of the game, which is exactly how a mod breaks
silently after an update, so a pack has to say.
**To change it later:** A pack already written would have to be renamed or its fields re-spelled, so this is
the costliest of T4's choices to reverse once packs exist outside the repo. Nothing in the repo depends on the
spelling beyond one constant each.

## A16 (T4, 2026-12-09): A version is three numbers, and nothing else
**Question:** What may a pack's version look like?
**Options:** (a) Semantic Versioning's version core and nothing more: `major.minor.patch`, three
non-negative numbers, no leading zeroes, no `v`, no pre-release and no build metadata. The grammar is read in
this session from semver.org/spec/v2.0.0.html (the `version core` production is major, minor and patch
separated by dots, and a numeric identifier is either a single zero or a non-zero digit followed by any
digits, which is what forbids `01`). (b) Whole semver, pre-release and build metadata included. Its clause 11
orders pre-release identifiers by a rule of its own, and nothing in this engine orders packs by version -
load order follows dependencies and pack ID. Worse, the same clause says build metadata "MUST be ignored when
determining version precedence", so two packs could carry versions whose texts differ and which compare
equal, and the content fingerprint that a later child builds from the pack list would not know which it had.
(c) NuGet's version, which allows a fourth part, allows `1` and `1.0` to mean `1.0.0`, and compares
pre-release text without case (learn.microsoft.com/en-us/nuget/concepts/package-versioning, read in this
session): several spellings of one version, which is the opposite of what a fingerprint needs.
**Chosen:** (a), with each part at most nine digits so reading one can never overflow. One version has
exactly one spelling, and two versions that compare equal are the same text.
**To change it later:** Accepting more would refuse nothing that is accepted today, so a pack already written
stays valid; the comparison would have to grow the pre-release rule, and the fingerprint would need to say
what it does with metadata it must ignore.

## A17 (T4, 2026-12-09): A pack names the packs it needs, not which versions of them
**Question:** Does a dependency carry a version range, or only a pack ID?
**Options:** (a) A pack ID alone, which is goal.md's own default. Nothing in M3 resolves a version: the packs
are the ones the player has, there is no place to fetch another from, and the load order this goal builds
needs only to know which pack comes first. (b) Factorio's dependency syntax, which does carry one (an
optional-dependency prefix, one of five comparison operators and a version, read in this session at
lua-api.factorio.com/latest/auxiliary/mod-structure.html). It is a real design and it is the thing to copy if
ranges are ever wanted, but every part of it needs something this goal does not have - a pack source to
resolve against, and the optional and incompatible declarations goal.md puts out of scope.
**Chosen:** (a). A dependency is a pack ID in a list. NuGet's own guidance points the same way for the case
where you cannot see the other side: "Avoid specifying an upper bound to version ranges to packages you don't
own unless you know of a compatibility problem."
**To change it later:** Adding a range is additive the way Factorio's bare mod name is still valid beside one
carrying an operator: every pack already written keeps working, and the load order gains a check it does not
have today.

## A18 (T4, 2026-12-09): A pack says which game versions it works with using brackets
**Question:** How is a range of compatible game versions written?
**Options:** (a) NuGet's bracket notation, read in this session from
learn.microsoft.com/en-us/nuget/concepts/package-versioning: `[1.0.0,2.0.0]` includes both ends,
`(1.0.0,2.0.0)` excludes both, `[1.0.0,2.0.0)` mixes them, `[1.2.0,)` and `(,2.0.0]` leave one end open,
`[1.2.3]` pins one version and `(,)` allows every version. One small grammar, and inclusive or exclusive is
never a guess. (b) Factorio's single `factorio_version`, which the same page says can name only one major
version ("Mods can only be compatible with one major version, not multiple") and which rejects a third
number. A game on this engine versions itself, so a pack that works across two of its major versions must be
able to say so. (c) Minecraft's format numbers in `min_format` and `max_format`
(minecraft.wiki/w/Pack.mcmeta): two fields, and a format number is not a game version, so a modder cannot
tell from a pack which game it is for.
**Chosen:** (a). Two departures from NuGet's table, both deliberate: a bare version is refused, because
NuGet reads `1.0` as "at least 1.0" while a modder writing it almost certainly means that one version, and
the two readings are far apart; and a range no version at all could match (`[2.0.0,1.0.0]`, `[1.0.0,1.0.0)`)
is refused where it is written, so a pack cannot be declared today and refused by every game that loads it.
**To change it later:** Accepting the bare form would refuse nothing accepted today. Changing what a bracket
means would change which games every pack already written runs on, which is not a change that can be made.

## A19 (T4, 2026-12-09): A pack ID may be 48 characters, which leaves 79 for a name
**Question:** How long may a pack ID be, given that it has to leave room for a name inside an ID?
**Options:** (a) 48, so an ID's 128 characters hold a 48-character pack, the colon and a 79-character name.
Forty-eight is past every mod name the largest mod ecosystem's own portal accepts: Factorio's game takes 100
characters but its portal "only accepts mods with names that are longer than 3 characters and shorter than 50
characters" (lua-api.factorio.com/latest/auxiliary/mod-structure.html, read in this session), which is the
practical ceiling for a mod anyone shares. (b) Half of 128, which would give the name less room than the
pack, when a name is the part that gets long: a def name may well be `recipe.iron_plate.smelting` under a
pack called `tradegame`. (c) No limit of its own beyond the ID's 128, which would let a pack claim so much of
an ID that its own defs could not be named.
**Chosen:** (a) 48, as a limit on the pack ID a manifest declares. The character rule itself is the one
`NamespacedId` already applies to that part of an ID, shared now rather than written twice; only the length
is tighter, so a pack ID the manifest accepts can always stand before the colon of a real ID.
**To change it later:** One constant and two tests. Raising it would refuse nothing already written; lowering
it would refuse packs that exist.

## A20 (T4, 2026-12-09): No pack may call itself the engine
**Question:** May a content pack use the pack ID `engine`?
**Options:** (a) No, refused where the manifest declares it, as its own fault kind. The engine already names
its own systems, metrics and benchmark scenarios `engine:...` and checks each of those names through the very
same rule, so once defs exist a pack with this ID could declare a def whose whole ID is one of them, and the
`econ` tool's output would show two different things under one name. (b) Yes, and sort it out later, which
means a pack already shipped with that ID and every name under it - the one case where this cannot be fixed
without breaking someone's pack. (c) Keep a longer list of reserved IDs now, which guesses at names nothing
has yet claimed.
**Chosen:** (a), one reserved ID and no more. It costs a pack author nothing - any other ID will do - and it
is the only one of these three that stays available later.
**To change it later:** Allowing it would refuse nothing already written. Adding another reserved ID later
would break a pack that had claimed it, which is the whole reason for doing this now.

## A21 (T5, 2026-12-09): A pack's limits come with the engine, and a game may tighten them

**Question:** Are the limits on a pack (one file's size, everything an archive unpacks to, how many entries
it holds, how well a file may compress) fixed constants, or a value the caller hands in?

**Options:**

- **Fixed constants**, as T3 left them. Nothing to pass, nothing to get wrong - but a test can only reach a
  limit by actually moving that many bytes, and half a gigabyte of test data would cost every run of the
  full check on every machine seconds of disk work for one assertion.
- **A value with the usual limits as its defaults.** A game writes nothing and gets the limits the engine
  chose; a host reading a pack from somewhere it trusts even less may tighten them; and every hostile-archive
  test uses a small set, which drives exactly the same counting code in microseconds. Apache POI, which
  reads untrusted office documents, has had this shape for years (its own guard is a global minimum inflate
  ratio and maximum entry size a caller may set).

**Chosen:** the second. `ContentLimits` is a record whose five defaults are the engine's limits: 64 MB for
one file, 512 MB for everything an archive unpacks to, 20,000 entries, 100 bytes unpacked for each byte
read, and the first megabyte of a file not judged on that ratio at all. The hostile-archive tests run with
4 kB, 10 kB, 8 entries and 10:1, so the same code refuses the same way in a test that costs nothing.

**To change it later:** Making the limits constants again would change the signature of opening a pack,
which only this engine's own code and the tests call so far. The values themselves can change freely: no
pack file records them.

## A22 (T5, 2026-12-09): A folder inside a zip is not a file, and is passed over

**Question:** A zip archive carries an entry for each folder as well as each file. Does a pack refuse those
entries, or pass over them?

**Options:**

- **Pass over them** (any entry whose name ends in a slash). A folder pack lists folders nowhere, so an
  archive must not either, or the folder and zip forms of one pack would differ on every pack ever zipped -
  7-Zip, Windows Explorer and most other tools write those entries. Nothing is hidden by it: a name ending
  in a slash is not a path a pack can be asked for in the first place.
- **Refuse the pack.** The rule for a path would then be one rule with no exception, but almost every
  archive a modder makes with an ordinary tool would be refused, which no modder could be expected to guess.

**Chosen:** the first, with a test that an archive holding `defs/` and `art/` lists only the files, and the
same list as the folder.

**To change it later:** Nothing recorded anywhere depends on it; the one test would change.

## A23 (T5, 2026-12-09): Two files at one path is a fault of its own, named as what it is

**Question:** An archive can hold the same path twice, which no folder can. Is that the fault about two
paths differing only in case, or its own kind?

**Options:**

- **Its own kind** (`path-twice-in-pack`), beside the case fault. Both say "which file this path means would
  not be decided here", but the sentence a modder reads has to match what is wrong: being told two paths
  "differ only in case" when they are identical would send them looking for a capital letter.
- **Reuse the case fault**, with a message covering both. One kind fewer; one misleading message.

**Chosen:** its own kind. The one rule that decides both lives in the shared pack type, so a folder pack and
an archive refuse the same things the same way.

**To change it later:** A tool that matched on the kind name would have to learn one fewer name. Nothing
else.

## A24 (T6, 2026-12-09): Asking for a file no pack has gets an answer, not a crash

**Question:** A game asks the packs for a file none of them holds - a mod's optional art, a text file an
older pack never had. Is that an exception, an empty answer, or a fault?

**Options:**

- **A fault of the same kind a pack gives for one of its own missing files**, with no pack named, since the
  path was looked for across every pack and belongs to none of them. The caller reads it and decides: a game
  showing a missing icon treats it as nothing, a loader naming a file in a def treats it as a broken pack.
  It also costs nothing: there is no extra kind, and the same wording works wherever it is printed.
- **An empty answer with no reason.** The caller has to work out why for itself, and cannot tell "no pack has
  this" from "this path is not a path a pack could hold" - two different mistakes a modder makes.
- **An exception.** A mod that does not carry an optional file would then crash a game, which is the one
  thing a mod must never do.

**Chosen:** the fault, with the path named and no pack. The two reasons stay apart: a path no pack holds and
a path no pack could hold are different kinds, and a probe printed both.

**To change it later:** nothing has been built on it yet. Turning it into an empty answer later would mean
changing every caller that reads the reason.

## A25 (T6, 2026-12-09): A file says which earlier packs it replaced, named oldest first

**Question:** When a mod's file replaces a file of earlier packs, what does the engine say about the ones it
replaced?

**Options:**

- **Their names, oldest loaded first**, beside the file that won. That is the order a player sees their mod
  list in, so the last name before the winner is the one it took the file from, and a game can show "this
  icon comes from the icon mod, over the base game". It is worked out when asked rather than kept for every
  file, because keeping it for every file costs nearly six times the memory for an answer printed once.
- **Only how many were replaced.** Smaller, but a player cannot see which mod lost, which is exactly what
  they want to know when two mods fight over one file.
- **Nothing.** The engine knows and will not say; a modder has to guess.

**Chosen:** the names, oldest first. Nothing in the engine reads them; they exist so a game and the engine's
own printing can show a player what a mod replaced.

**To change it later:** the names come back with every lookup, so dropping them would change that answer's
shape. Keeping them for every file instead is a change inside the lookup alone.

## A26 (T7, 2026-12-09): A player's own order must list every pack exactly once, and is refused if it does not
**Question:** How is a player-chosen order given, and what happens when it is not a usable order?
**Options:** (a) The full list of pack IDs, every pack named exactly once, checked before anything else is
done with it: a list naming a pack that is not there, leaving one out or naming one twice is refused as a
mistake in the code that asked for it, not reported as a fault of any pack. A list that names every pack but
puts one before a pack it depends on *is* a pack fault, because the packs are what make it wrong.
(b) A partial list - say, only the packs the player moved - with the rest filled in by ID. It reads as less
to type, but then there is no such thing as a wrong list: anything can be made to mean something, so a player
who dragged a mod to a place it cannot be would be shown a different order with no explanation of why.
(c) Accept any list and report everything about it as a content fault, which would tell a player his packs
are broken when what went wrong was the game asking for an order that is not one.
**Chosen:** (a). The two halves answer to different people: a list that is not an order at all is the game's
own mistake and is thrown, while an order that breaks a dependency is the player's and is reported with both
pack names and the line of the manifest that asks for it, so a mod screen can show it next to the mod.
**To change it later:** Accepting a partial list would refuse nothing that is accepted today, and the full
list stays the thing the engine works from, so a game could fill one in before calling. The three refusals
each name what is wrong with the list.

## A27 (T7, 2026-12-09): A pack's place is explained by the pack loaded just before it
**Question:** goal.md asks that every pack's position record why it sits there. What decides which of the
three reasons a pack gets?
**Options:** (a) The pack loaded just before it, which is the constraint that binds at that place: when that
pack is one this pack depends on, this pack is there because it follows it, and otherwise nothing held this
pack back and its ID decided. With a player order the reason is always the player's order. (b) "It has a
dependency" against "it has none", which is simpler to compute and wrong in the common case: a mod whose ID
sorts last would be told it follows the pack it depends on, when in truth it would be last anyway.
(c) The moment the ordering could first have placed it, which is the same answer as (a) for packs that follow
something, but reports a tie-break for a pack that was the only one free - where there was no tie to win.
**Chosen:** (a). Measured on the probe's sets: 1 of 6 packs follows a dependency on a small set and 192 of
200 on a dependency-heavy one, so the reason tells a player something either way rather than reading the
same for everything.
**To change it later:** One function and the four tests that hold it. The reason is read off the finished
order, so no other choice in the ordering depends on it.

## A28 (T7, 2026-12-09): A circle of packs is named as the whole group that depends on itself
**Question:** A dependency circle must be reported as one fault naming every pack in the circle. Which packs
is that, when several circles share packs?
**Options:** (a) The whole group of packs that can each reach the others through dependencies, named in
ordinal ID order, reported at the dependency entry of the first of them that points back into the group - the
one line a pack author can change to break it. A pack that merely depends on such a group is in no group, so
it is silent. (b) One lap of one circle, traced from the first pack: it reads as the arrows a modder drew,
but a group with two overlapping laps would leave the packs off the traced lap unnamed and unexplained.
(c) Every pack the ordering could not place, which is what the usual algorithm leaves behind: that is the
circle plus everything that depends on it, so every pack downstream of one bad mod would be reported as
broken - the follow-on errors goal.md forbids.
**Chosen:** (a). For every circle a pack author can write by hand (a) and (b) are the same packs, and (a) is
what keeps the no-follow-on rule true by construction rather than by filtering a list afterwards.
**To change it later:** The group is found once and used for both the fault and for passing over a circle's
own dependencies when a player order is checked; tracing one lap instead would need the group anyway.

## A29 (T8, 2026-12-09): The tool shows a pack set, or answers about one file in it
**Question:** What shape does the first `econ content` take: which things can be asked, and how are the packs
and the options given?
**Options:** (a) Two things to ask, each with the packs as plain arguments and everything else as an option:
`econ content validate <packs>... [--json] [--game <v>] [--player-order <ids>] [--limit <n>] [--skip <n>]`
and `econ content file --path <path> <packs>... [the same]`. The path is an option rather than an argument so
that the packs stay the only arguments in both, which is what keeps a command line readable when a game
passes twenty of them. (b) One thing to ask, with `--path` switching what is printed: fewer words, but the
output would change shape under an option rather than under what was asked for. (c) A path as a second
argument (`econ content file <path> <packs>...`): shorter to type, but then the first argument means
something different from the rest, which is what a reader trips over.
**Chosen:** (a). The later stages of `m3-defs-binding` each add a thing to ask of the same verb, and the
option names and bounds carry over unchanged.
**To change it later:** The option reading (`ContentOptions`) and its 11 usage tests. No engine code: the
verb is a thin print over `PackSet`.

## A30 (T8, 2026-12-09): A pack is known by the folder it came in only until it says its own name
**Question:** A pack is opened under the ID that names everything it holds, but the ID is in the manifest,
which can only be read through an open pack. What names a pack before then?
**Options:** (a) The folder or archive it was found in, until its manifest has been read; then the pack is
opened again under the ID it declares. A fault in the manifest names the folder, which is what the person has
to go and fix, and everything after names the pack as the player knows it. Costs a second open: 12 ms of a
38 ms load of 200 packs (progress.md, T8). (b) The folder name throughout, which would make renaming a
download change a load's output. (c) Letting a pack be renamed in place, which makes a pack's identity
mutable for one step of one caller.
**Chosen:** (a). Moddability rests on a renamed mod folder changing nothing, and the measurement leaves the
cost inside the scenario's provisional budget.
**To change it later:** `PackSet` alone, and the two naming tests. No caller sees which it does.

## A31 (T8, 2026-12-09): A fault that needs a link or a case-blind disk is proven where it is found
**Question:** Stage (a) has fault kinds a pack set can only be seeded with by making a symbolic link, a pair
of paths differing only in case, or an archive of gigabytes. Does each also get a test through the tool?
**Options:** (a) Seed the tool's tests with every fault a manifest or a missing pack can carry (12 kinds) and
leave the link, case and size faults to the tests of the readers that find them (`FolderPackTests`,
`ZipPackTests`), since every fault reaches the output through one path and the tool cannot tell them apart.
(b) Seed all of them through the tool as well: the link and case ones behave differently on Windows, Linux
and macOS and would need the same per-machine staging the reader tests already carry, and the size ones would
add seconds of writing bytes to the fast tier for no new behavior.
**Chosen:** (a), with the boundary written down beside the list in the test.
**To change it later:** Adding a case to the seeded-fault test; the staging helpers exist in the content
tests already.

## A32 (T8, 2026-12-09): Fifty packs or faults at a time, and it always says how many there are
**Question:** How much does the tool print by default, and how is the rest reached?
**Options:** (a) 50 of each list, `--limit <n>` for another size and `--skip <n>` for the rest, with the
total, the limit and what was passed over always in the output. 50 fills a terminal screen once and is about
as many mods as a player runs. (b) Everything, with paging left to the shell: breaks the bounded-output rule
the moment a game has 200 packs. (c) A page size the verb works out from the terminal: nothing an agent or a
script reads has a terminal, so the size would differ between a person's run and a test's.
**Chosen:** (a). One pair of numbers pages both lists, because a reader with a long load order and a reader
with a long fault list is the same reader asking twice.
**To change it later:** One constant and the two paging tests.

## A33 (T8, 2026-12-09): Without the game's version, the version check is reported as not run
**Question:** A pack says which game versions it works with, and the engine has no version of its own. What
does the tool do when it is not told the game's version?
**Options:** (a) Check nothing and say so: the output carries the version it checked against, or null, and a
flag saying whether the check ran. (b) Check against the engine's own version, which would be a made-up
answer: the compatible versions a pack declares are the game's, not the engine's. (c) Refuse to run without
one, which would make looking at a pack set impossible before a game exists - the state this whole goal is
built in.
**Chosen:** (a), which is the default goal.md names.
**To change it later:** Two fields of the report and the test that reads them.

## A34 (T8, 2026-12-09): Asking about a file in a broken pack set gets the faults, not an answer
**Question:** `econ content file` asks which pack a path comes from. What does it answer when the pack set
has a fault?
**Options:** (a) Nothing: a pack set with a fault has no load order, so there is no layered view to answer
over. The faults are printed, the answer is left out of the output altogether, and the exit code is the
content-faults one. (b) Answer over the packs that did read, which would be an answer about a load order that
will never exist. (c) A null answer beside the faults, which a script would have to tell apart from "no pack
has it" anyway.
**Chosen:** (a).
**To change it later:** One line of the report builder and its test.

## A35 (T8, 2026-12-09): A file no pack has is an answer, not a fault
**Question:** What does the tool exit with when the packs are sound and the path simply is not in any of
them?
**Options:** (a) 0, with the answer saying it was not found: nothing is wrong with the packs, and the
question has an answer. (b) 1, as for a content fault, which would make a script treat a missing optional
file as a broken mod.
**Chosen:** (a), which matches what the lookup itself does (questions.md A24).
**To change it later:** One line, and the test that reads the exit code beside the answer.

## A36 (T8, 2026-12-09): The tool writes a fault exactly the way the engine writes it
**Question:** The tool's JSON is written by code generated at build time (design principle 8). A fault
already knows how to write itself. Which writes the faults?
**Options:** (a) The engine's own form, reached from the generated code through a small converter: one form
for `econ` and for a game, at this stage and every later one, and no reflection anywhere. (b) A copy of the
fault's fields as a shape of the tool's own, which the generator would write directly - and which would drift
from the engine's form the first time a stage adds a field. (c) Writing the whole report by hand with a JSON
writer: no generated code at all, and every later stage's report written twice.
**Chosen:** (a).
**To change it later:** One converter class; the report's other shapes are untouched.

## A37 (T10, 2026-12-09): The benchmark's 200 packs each need three of the packs written before them
**Question:** What should the 200 generated manifests of the `engine:pack-order` scenario declare as their
dependencies? A set where every pack needs three others cannot be ordered at all unless some pack needs none,
so "three dependencies each" (goal.md, *Performance*) cannot hold for all 200.
**Options:** (a) Three packs drawn from a generator of the scenario's own among those written before it: the
first three declare none, one and two, every other declares three, and because the draws spread, many packs
have nothing depending on them and are placed by the ID tie-break while the rest follow a dependency, so the
tick times both halves of the ordering. (b) The three written immediately before it: no generator and a flat
rule, but a 200-deep chain in which every pack after the third follows a dependency and the tie-break is
never reached. (c) Three drawn from the whole set rather than from the packs before it: circles, which are a
fault and have no load order, so the tick would time the fault path.
**Chosen:** (a). The scenario is meant to measure the load a player's mod folder is, where most mods are
independent and some follow others, and a tick that never reaches the tie-break would leave half the ordering
untimed. The generator is the engine's own benchmark generator, with a seed of its own, so every machine
writes the same 200 manifests and two measurements are of the same work (`PackOrderLoadTests`:
`Constructor_AnotherLoad_WritesTheSameManifests`,
`Open_TheLoadsPacks_AreOrderedByBothDependenciesAndTheIdTieBreak`).
**To change it later:** The generator is one method of `PackOrderLoad`; the scenario's budget and its
baseline would both be measured again, because the graph is what the tick times.

## A38 (T10, 2026-12-09): The loading scenario measures 21 ticks, where the tick scenarios measure 101
**Question:** How many ticks should `engine:pack-order` measure? A tick of it costs about a tenth of a
second, where every other scenario of the suite costs microseconds or a few milliseconds.
**Options:** (a) 21 measured ticks after 5 warm-up: two seconds of a pass, and six runs measured medians
within 6 ms of each other (39.2 to 45.3 ms), so the median is steady at that count. Under 101 ticks the 99th
percentile is the slowest measured tick (`ScenarioMeasurement.AtPercent`), so the scenario's 99th percentile
and maximum are the same number, and its budget holds them to the same number. (b) 101 measured ticks, the
count every other scenario uses, which is where a 99th percentile first falls below the slowest tick: ten
seconds of every pass. A pass is run twice per pair by every A/B comparison and in a child process by five
tests of `Economicon.Quality.Tests`, whose 30-second limits it came within a few seconds of - one of them
timed out on a loaded PC at that count.
**Chosen:** (a). The two numbers a reader of a loading scenario wants are the typical load and the worst one,
and over an I/O-bound tick the 99th percentile was 1.2 to 3 times the median in every run measured, which is
Windows and the disk rather than a tail of the work; paying eight seconds of every pass of the suite to tell
that number from the slowest tick buys nothing. The hitch count still reads the maximum, so a slow load is
still counted.
**To change it later:** Two constants in `EngineSuite.cs` and the test that pins them; the budget's 99th
percentile would then be set apart from its maximum, and the baseline measured again.

## Q1 (T10, 2026-12-09): Reading 200 mods takes about as long as the time you approved, sometimes longer
**Decision:** Reading 200 mods measures a twentieth of a second, give or take. Change the promise?
**Why it matters:** It is the speed promise the rest of loading is held to, and the check for it goes red
whenever a reading lands on the wrong side of the line.
**Choices:**
- **Take the measured time** (recommended): the promise becomes about a fifteenth of a second for 200 mods,
  so a reading has room either side. Nothing to build, and it can be tightened whenever loading gets faster.
- **Keep your number and make reading faster**: each mod's folder gets read once instead of twice, worth about
  a third of the time by measurement. Another session's work, and it changes how a broken mod is named.
- **Keep your number as it is**: nothing is built, and the speed check for this one goes red on about half the
  readings until someone gets it under.
**Recommendation:** The twentieth of a second was a guess with no measurement behind it, and the readings sit
right on it. Most of the time is Windows opening about a thousand files rather than engine work, and either of
the first two choices leaves a check that means something.
**Question:** `engine:pack-order`'s provisional budget is a median of 50 ms for 200 folder packs (goal.md,
*Performance*). On a quiet PC it measured medians of 39.2 to 45.3 ms before `origin/main` brought
`engine:schedule-load` into the same pass and 44.7 to 52.6 ms after it, two of those four over the budget;
while the owner was playing, 52.5 to 145.0 ms (progress.md, T10). A provisional budget may be tightened and
never loosened, so: keep 50 ms, or set the budget from the measurement?
**Context:** The 22 runs, with what else was running, and the baseline this machine now holds (median
39,994,600 ns) are in progress.md under T10. Where the time goes, measured in Release over 11 repeats of each
step: reading the 200 manifest files 10.9 ms; opening the 200 folder packs 22.6 ms; opening them and reading
their manifests 46.6 ms; the whole of `PackSet.Open` 118.1 ms, on a loaded PC. The gap is the rest of what the
one call does, and about a third of the tick is the second open of every pack: reading opens each pack under
the name it was found on disk under and closes it again (`src/Economicon.Content/PackSet.cs:152`), then,
ordering done, `Loaded` opens every pack again under the ID it declares
(`src/Economicon.Content/PackSet.cs:167`), which is what makes every later fault name the pack a modder knows
(T8, A30). Each open is a folder enumeration and a `Directory.Exists`, so the second pass is about 400 of the
tick's thousand file-system calls. Nothing in the ordering is heavy: Tarjan plus Kahn over 200 packs and 594
dependency entries (`PackOrder.cs`). The tick allocates 14.5 MB, 64 KB of it per file read
(`ContentPack.cs:128`), which is a follow-up rather than a cost of this size.
**Options:** (a) Set the median budget from a quiet measurement with the margin the other scenarios use
(`m1-fixed-math` and `m1-rng-ids` took 1.9x the slowest median measured, which would be about 100 ms here;
anything from 60 ms up leaves the readings room). Costs nothing, keeps the scenario green, and the budget can
only be tightened from then on. (b) Keep 50 ms and make loading open each pack once - open it under its folder
name, read the manifest, rename the open pack to the ID it declares instead of opening it again - then
re-measure and re-record the baseline. Worth about a third of the tick by the numbers above, so the median
would land near 30-35 ms: real margin, another session's work, and it touches the rule T8 rests on. (c) Keep
50 ms and leave the scenario failing its own budget about half the time: `econ bench engine` exits 1 on those
runs, which is the one check in the suite a reader would learn to ignore.
**Answer:** Option (b), decided 2026-12-09 by the orchestrating session under the owner's overnight delegation ("dont wait for my feedback, just proceed and i will review your decisions after the fact"). Loosening a budget stays the owner's, so keep 50 ms and remove the measured waste: open each pack once (open under its folder name, read the manifest, then name the open pack by the ID it declares instead of opening it again), keeping every later fault named by the declared ID as T8 requires. Add this as a new task before T10, then re-measure; record the baseline from that measurement. If the median still sits over 50 ms after that, park it again with the new numbers.

## A39 (T10, 2026-12-09): The worst reading of 200 mods must now stay under a seventh of a second
**Question:** The goal named one number for the loading scenario, a median of 50 ms, and a scenario's budget
holds three (`TickBudget`: median, 99th percentile, maximum). T10 set the other two to 300 ms from the
measurement it had then, when a pass still allocated 300 MB. T11 and T12 took the second open of every pack
and the chunk buffer per read out of the load, which halved both the time and its spread (progress.md, T11,
T12). What should the three numbers be now, given a budget may be tightened and never loosened (goal.md,
*Performance*)?
**Options:** (a) Keep the median at 50 ms and bring the 99th percentile and the maximum down to 150 ms: 2.3x
the slowest tick of the 22 quiet passes measured (64.4 ms), which is the same rule the 300 ms came from
applied to the new measurement. For the median, the convention the other scenarios' budgets use - 1.9x the
slowest median measured, as `m1-fixed-math` and `m1-rng-ids` took theirs - gives 65 ms from the slowest quiet
median of 34.0 ms, which is looser than the goal's own 50 ms, so 50 ms is the tighter of the two and stands.
(b) Tighten all three harder: median 50 ms, tail 2x the slowest quiet tick, about 130 ms. A little more sensitive, but the tail is Windows taking the disk away rather than the work growing,
and the maximum is also what counts a hitch, so a number the owner's own game trips would report hitches that
are nothing of the sort. (c) Leave all three where T10 put them. Nothing to change, but the tail budget would
be twelve times the typical reading and a reading could get five times slower before anything went red.
**Chosen:** (a). Of the 22 quiet passes measured in this session twenty have medians of 22.0 to 26.6 ms and
the slowest tick is 64.4 ms; 150 ms is the rule that set the old number, read against the new measurement, and it
halves the room a regression has to hide in without putting the engine's own disk tail inside the budget. The
median was left at the goal's approved number because the convention would have loosened it, which is not
allowed and is not wanted. The 99th percentile and the maximum are the same tick over 21 measured ticks
(A38), so they are one number.
**To change it later:** One `TickBudget` in `EngineSuite.PackOrder.cs` and the three constants that pin it in
`EngineSuiteTests.cs`. Tightening it further needs no baseline change; the baseline is read against the
tolerance, not the budget.

## A40 (T10, 2026-12-09): A mod archive that reads slowly once is read again before it counts as too slow
**Question:** The archive fuzz target gives each case one second to be read, as a watchdog against a reader
that stops making progress on hostile bytes. On the hosted Windows runner two of its 10,000 cases took 2.4 s
and 8.3 s, on inputs of 115 and 65 bytes, and the full check went red
(`ZipPackFuzzTests.Open_AnyBytesAtAll_GivesAPackWithinTheLimitsOrOneContentError`, CI run 48352892423). The
same seed reads every case in under a millisecond here, so the bytes are not pathological: the machine
stalled. A case here, unlike the reader's and the manifest's targets, writes an archive and opens it again,
so its time is the file system's as much as the reader's. How should the watchdog tell one from the other?
**Options:** (a) Read a case that went over the limit a second time and fail only when the second read is
also over it. A stall - a virus scanner reaching a newly written archive, the runner's disk taken away - does
not repeat on bytes already read, where a reader doing too much work on them is slow every time. The one
second stays, and the cost is one extra read of about two cases in 10,000. (b) Raise the limit to 30 s, above
any stall seen and still a twentieth of the whole-run watchdog. One constant, but it is a check loosened
thirtyfold to pass on a busy machine, and it would no longer catch a case that took five seconds of real
work. (c) Leave it at one second. Nothing to change, and the Windows job goes red whenever the runner stalls
on one of 10,000 archive writes - a check that only holds on an idle machine.
**Chosen:** (a). It is the only one of the three that makes the watchdog measure what it is for. The evidence
that the stall is the machine's: the printed seed (`CsCheck_Seed=6S8-rHYOc8l3`) reads all 10,000 cases in 48 s
here with no case near the limit; the Linux and macOS jobs of the same run passed; and the two targets that
time one call over bytes already in memory, and so cannot be stalled by a file system, keep the one second
unchanged. The check still bites: with an artificial 1.1 s spin in both reads it fails and names both
timings ("took 00:00:01.17 and then 00:00:01.10"), a throwaway probe removed once it had answered (A2).
**To change it later:** One `if` and one helper in `ZipPackFuzzTests`; the other two targets are untouched.

## Q2 (T13, 2026-12-09): Reading 200 mods is three times slower when the files were just written
**Decision:** Should the mod-reading speed check measure the engine, or your virus scanner as well?
**Why it matters:** The check reports red on every reading today, and most of what it measures is your virus
scanner looking at files the check itself wrote a second earlier.
**Choices:**
- **Let the scanner skip the check's own folder** (recommended): you allow one folder once, and the reading
  measures the engine again, about a fiftieth of a second, the time you approved.
- **Take the measured time**: the promise becomes about a seventh of a second, so it holds either way, and
  the check stops noticing the reading getting twice as slow.
- **Make the reading cheaper first**: two wasted questions per mod come out, worth about a sixth of the
  reading, and you choose again; it still lands over the line while the scanner is there.
- **Leave the check failing**: nothing is built, and the reading reports red nearly every time, which is the
  one check in the set a reader would learn to ignore.
**Recommendation:** Mods sit on a disk for weeks before a game reads them, so the extra cost the check pays
is one no player pays. Letting the scanner skip that one folder makes the number mean the engine again.
**Question:** `engine:pack-order` measures 56 to 64 ms against its 50 ms median budget in five passes out of
five on a quiet PC, and 2.5x its committed 22,673,000 ns baseline, while the other six scenarios and the
compute witness are all within tolerance (progress.md, T13). The cause is measured and is not the engine:
one `CreateFile` on a file this machine wrote a second earlier costs 128 to 140 µs where the same call on a
file that has been on the disk for hours costs 21 to 31 µs, on the same cores in the same minute, and the
tick makes 200 of them. Reading the manifests is the only step that grew (10.9 ms to 36.5 ms); ordering, what
the scenario is named after, is 0.17 ms of 58 ms. So: take the scanner out of the path for the scenario's own
folder, take the measured time as the budget, cut the load's avoidable calls first, or leave the check red?
**Context:** The full measurement, the five passes with their witnesses, what was ruled out (the code, the
processor half, the disk, memory, the temporary folder, cold caches, waiting for the files to settle) and the
two recorded commands that tell the two states apart are in progress.md under T13. The scenario writes its
200 packs in its start and measures 26 ticks over them within two seconds, so every tick it measures reads
files seconds old; 180 s of waiting and about 2,500 opens of each file do not reach the fast state, so the
scenario cannot warm its way out of this and neither can a fixture that outlives a pass.
**Options:** (a) A path exclusion on this PC for `%TEMP%\economicon-bench-pack-order-*`, the folder only ever
holding files `PackOrderLoad` wrote itself. It needs an administrator, which this session does not have, so
it could not be verified here; what predicts it is the 5x contrast above, measured twice an hour apart. The
budget stays at the 50 ms the owner approved, the committed baseline stays, nothing in `src/` changes, and
the check goes back to measuring the engine's load. The cost: one folder of this machine that the scanner no
longer watches, holding nothing but generated manifests, and a number that no longer includes a charge a
player's own mod folder would not pay either. (b) Loosen the median budget to about 150 ms and re-record the
baseline from the five passes. Costs nothing and holds in both states, but it is a budget loosened threefold
(goal.md, *Performance*, allows only tightening, which is why this is his), and a doubling of the engine's
own load would then hide inside it. (c) Take the two avoidable calls out of the load first: the
`Directory.Exists` the enumeration already answers (4.43 ms a tick) and the per-entry link-target question
that opens every file a second time where the `ReparsePoint` attribute already on the entry says the same
thing (5.7 ms a tick). About 10 ms of the 58, measured, and a real improvement worth doing whatever else is
chosen - but it leaves the median near 48 ms, over the line on about half the readings, and it makes the
committed baseline wrong, which only he may re-record. Reading the manifests on several threads, the one
change that would cut a latency-bound cost by much, is barred: `Economicon.Content` is tier L and
`Parallel` and `Task.Run` are banned there. (d) Leave the scenario failing its budget: `econ bench engine`
exits 1 on every pass, which is the outcome Q1 already rejected for this same scenario.
**Answer:** The owner, 2026-12-09 (in session): (c) now, and work around the scanner without an exclusion for now; he may add one later. So: (1) take out the two avoidable calls per pack (the redundant `Directory.Exists` and the per-entry link-target open). (2) Give the scenario ONE fixed fixture folder (a stable name, not a random one per run), written once and reused on later passes when its contents still match (check them, rewrite only when they do not), so a pass reads files that have sat on disk the way a player's mods have; this also lets the owner exclude that one path later. (3) Keep the 50 ms budget: loosening it stays the owner's and he did not choose it. A pass that had to (re)write the fixture says so in its report line. If the median of a reused-fixture pass is still over 50 ms after (1) and (2), park it again with the new numbers. Re-recording the committed baseline after (1) is approved, from passes that reuse the fixture.

## A41 (T13, 2026-12-09): The bench's packs are reused only when all 200 manifests are byte for byte right
**Question:** The owner's answer to Q2 gives the loading scenario one fixed folder, "written once and reused
on later passes when its contents still match (check them, rewrite only when they do not)". What counts as
matching, and how much may the check cost?
**Options:** (a) Read all 200 manifests and compare the bytes, and require the folder to hold the 200 pack
folders and nothing else, one file in each. The check costs about 5 ms of the start, which is not timed
(measured: a pass that reuses the fixture is 15 ms of tick against 35 to 40 s of whole-suite pass), and no
pass can measure a fixture that is not the 200 packs the scenario is defined as. (b) Trust the folder: 200
sub-folders with a `pack.json` in each is enough. Cheaper by the 200 reads, but a half-written fixture (a
killed pass, a changed generator, a file a tool dropped in) would be measured as if it were the scenario, and
the scenario is the thing every other number here is read against. (c) A stamp file holding a hash of what
was written, checked instead of the files. One read instead of 200, but it believes its own stamp: a fixture
edited after the stamp was written still passes, which is the case (b) already fails.
**Chosen:** (a). The measurement is only worth what the fixture is, and 5 ms of an untimed start buys
certainty that the 200 packs read are the 200 packs the baseline was recorded over. A mismatch rewrites the
whole folder rather than repairing the part that is wrong, so a fixture is always all of one generation.
**To change it later:** `PackOrderLoad.AlreadyWritten` and `Holds`, and the four tests that break a fixture
one way each (`PackOrderLoadTests`). Nothing else reads the folder.

## A42 (T13, 2026-12-09): A folder a caller has already found is opened without asking the disk again
**Question:** Reading a pack folder asked the file system two questions it did not need: `Directory.Exists`
in `FolderPack.Open` where `PackSet.OpenAs` had just asked the same question to tell a folder from an
archive, and the link target of every entry the walk enumerated. How should each come out without changing
what a broken pack reports?
**Options (the folder check):** (a) An internal `FolderPack.OpenTheFolderThatIsThere` the set calls, with
the public `Open` keeping its own check for every other caller. No behavior changes at all, and the public
fault for a missing folder stays exactly where it was. (b) Drop the check and let the enumeration report it:
measured this session, a missing folder throws `DirectoryNotFoundException` and a *file* given as the root
throws `IOException` ("The parameter is incorrect"), so it would take two catches, one of them of a type a
real disk error also throws - a genuine I/O fault would be reported to a modder as "there is no folder for
this pack to read". `EnumerationOptions.IgnoreInaccessible` does not help: measured, it throws just the same.
**Options (the link target):** (a) Ask only when the entry's `ReparsePoint` attribute, which the enumeration
already handed over, says there can be a link. The attribute decides nothing on its own: a reparse point that
is not a link (a cloud-storage placeholder, a de-duplicated file) has no link target and stays an ordinary
file, so a pack in a synced folder reads as it did. (b) Treat the attribute itself as "this is a link". One
condition less, but it would refuse a pack whose files are cloud placeholders, which is where a modder's
download folder often is.
**Chosen:** (a) and (a). Together they take 4.4 ms and 5.7 ms out of a tick that was 23 ms at the settled
price, measured in T13's step table, with no change to any fault any pack reports.
**To change it later:** One internal method in `FolderPack` and its one caller in `PackSet.OpenAs`; one
condition in `FolderPack.Gather`.
