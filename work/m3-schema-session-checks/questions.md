# Questions for the owner

## A1 (plan, 2026-12-10): Proof that needs your PC or GitHub is recorded output, not a test
**Question:** Three *Done when* claims cannot be proven by a test in the suite: the gate in
`../tradegame-game` with nothing changed there, the three OS jobs and the NativeAOT job on the goal branch,
and the multi-peer job running the sample content scenario. What counts as proof?
**Options:** (a) Run the command or read the CI run and record the output in progress.md (T4, T5, T9), as
every M0, M1 and M3 goal so far has done. (b) Tests that reach into the sibling repo or call GitHub: they
fail on a CI runner and for anyone without that checkout.
**Chosen:** (a). The owner repeats each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-10): The four mod-mismatch steps wait on work that has not been built yet
**Question:** Four of the nine steps need `m3-inheritance-patching`, `m3-fingerprint`, `m3-world-content`,
`m2-multi-peer-checks` or `m2-replays`, and none of those is on `main` - the last four have no goal.md at
all. Does the goal stop, or does it plan them blocked?
**Options:** (a) Plan all nine, with the four marked blocked "waits on `<child>` reaching main", and work the
five that can start now (the schema, the verb, the golden copy). goal.md, *Dependencies and blocked work*,
says exactly this, and that it is not an owner question. (b) Park a question and stop: but there is nothing
for the owner to decide, only work to finish elsewhere.
**Chosen:** (a). The five schema and command-line steps are a useful, shippable half on their own: a modder's
editor gets field suggestions from them with none of the session or replay work in place.
**To change it later:** Nothing to redo. Each blocked step starts when its dependency lands.

## A3 (plan, 2026-12-10): One schema file per kind of content, in the current JSON Schema draft
**Question:** What layout do modders point their editors at - how many files, named how, in which draft?
**Options:** (a) goal.md's own default: one file per def type, plus one schema for a def file (a list whose
items pick their def type's schema by `type`, since one file mixes def types), in draft 2020-12, which is
what `System.Text.Json`'s exporter emits and what Visual Studio Code and the JetBrains IDEs read. (b) One
combined file: fewer files, but a modder cannot point at just the kind of content they are editing, and the
whole base game's schema is reloaded on every keystroke. (c) An older draft (draft-07): more editors read it,
but it cannot state a constant without a one-item enum and the exporter does not emit it.
**Chosen:** (a), as the plan's assumption. T1 confirms or changes the draft and the `$schema` and `$id` form
with the evidence of what the exporter actually emits, and T4 confirms the file layout; either may land a
different choice, recorded there.
**To change it later:** A modder's editor configuration would point at different files. Nothing in the repo
beyond the writer and the golden copy.

## A4 (plan, 2026-12-10): Starting together with the same mods in a different order is refused
**Question:** Two players load the same mods at the same versions but in a different order. Refuse the start,
or let it through?
**Options:** (a) Refuse, naming the packs that are out of place. The fingerprint's pack list is in load
order, and load order decides which mod's version of a shared value wins, so a different order is different
content and the two would drift apart on the first tick. (b) Let it through and compare only the set of
packs: nothing to explain to the players, but the game desynchronises silently later, which is the failure
the whole check exists to prevent.
**Chosen:** (a), under the owner's delegation of 2026-12-09, proven in T7.
**To change it later:** The comparison would ignore order and the order-mismatch refusal and its test would
go. Cheap while nothing else reads the refusal.

## A5 (plan, 2026-12-10): A replay refused over a mod's version keeps the exit code it has today
**Question:** A replay was recorded with a different version of a mod. Does the command line exit with the
code it already uses for a mod-list mismatch, or a new one?
**Options:** (a) Keep it. A script that already treats that code as "these are not the mods this recording
needs" keeps working, and the message names the mod and both versions, which is what a person reads.
(b) A new code for a content mismatch: scripts could tell the two apart, but every existing script would
have to learn it, and a missing pack already has its own code from the design.
**Chosen:** (a), under the owner's delegation of 2026-12-09, proven in T8.
**To change it later:** One constant and its tests, plus any script outside the repo that reads the code.

## A6 (T1, 2026-12-10): The editor help is built from the engine's own reading of a field
**Question:** Build each kind of content's description with the schema writer that comes with .NET, or with a
walk of our own over the engine's own reading of a field?
**Options:** (a) Our own walk. It describes the file a modder actually writes, and it states every point the
goal asks for: each kind of field, which fields are needed, that nothing may be left empty, and that a field
nobody declared is a mistake. (b) .NET's own writer, two lines of code: but it describes the shape the engine
hands itself after it has already read the file, not the file; it says nothing at all about half the kinds of
field, because the engine reads those itself; and it allows a field to be left empty and a field nobody
declared, both of which loading refuses. (c) .NET's writer with our corrections patched over it: still leaves
a list of references accepting anything, and still allows an optional field to be left empty.
**Chosen:** (a), with the full evidence and the output of all three in progress.md.
**To change it later:** The writer and the committed expected copies would be redone. Nothing outside them.

## A7 (T1, 2026-12-10): The descriptions are written in the form editors fully support
**Question:** Which version of the description format do the files declare?
**Options:** (a) The 2019 version, which Visual Studio Code says it fully supports and the JetBrains editors
also read. Everything these files use means the same in both versions, so nothing is given up. (b) The 2020
version, which is the newest: the JetBrains editors read it, but Visual Studio Code's own documentation calls
its support for it limited, and field suggestions as a modder types are exactly the part that is limited.
**Chosen:** (a), reversing the plan's third assumption, which had picked the newest version because that is
what .NET's own writer emits - and the spike showed it emits no version at all. Each file also names itself,
so the one description covering a whole content file can point at the others by name alone.
**To change it later:** One line per file and the committed expected copies. Nothing else reads it.

## A8 (T1, 2026-12-10): Other people's tools can write the editor help too, not only ours
**Question:** Is the schema builder public, or internal to `Economicon.Content` with the command line let in?
**Options:** (a) Public. `econ content schema` lives in `Economicon.Cli`, a separate assembly, so a public
member is what it reads anyway; and a game or a mod's own tooling can then write the schemas for the def
types it registered, which is what makes the editor help reach a mod at all
(.claude/rules/moddability.md). The engine's loading API is already public this way
(`DefTypeRegistry`, `ContentLoad.Of`, `DefSet.Of` in `PublicAPI.Unshipped.txt`). (b) Internal, with
`InternalsVisibleTo` for `econ`: a smaller surface, but then the only way to get a schema is the engine's own
command line, and a modder's build cannot.
**Chosen:** (a). T2 declares it in `src/Economicon.Content/PublicAPI.Unshipped.txt` and gives the one-line
reason in progress.md. The member names are T2's (goal.md, *Agents decide*).
**To change it later:** Removing a public member is a change the owner sees in the declared API file, and the
command line would need `InternalsVisibleTo`. Cheap while nothing outside the repo uses it.

## A9 (T2, 2026-12-10): The editor help is built as one description a tool can then name and save
**Question:** Does the builder hand back a finished file, or a description the caller writes out itself?
**Options:** (a) A description the caller writes out: the command line that saves the files decides their
names and their exact bytes, and the same description can be handed to a game's or a mod's own tool that
saves them somewhere else. The one thing a file carries that depends on where it is saved - its own name -
is added where it is saved. (b) A finished file, bytes and name together: nothing else could ever write the
help anywhere else, and the builder would have to know how files are named before that is settled.
**Chosen:** (a). The version of the format is in the description, since it does not depend on where the file
goes; the file's own name is added by the step that saves it.
**To change it later:** One member of the builder and the step that saves the files. Nothing outside them.

## A10 (T4, 2026-12-11): One description file per kind of content, named after the kind itself
**Question:** Which files does the command line write, and what is each called?
**Options:** (a) One file per kind of content, named after that kind, plus one file covering a whole content
file, which points at the others by name. A modder points their editor at the one covering a content file and
gets suggestions for every kind in it; or at a single kind's file while editing only that kind.
(b) One file holding every kind: the editor reloads the whole base game's description on every keystroke, and
a modder cannot point at just the kind they are editing. (c) One folder per mod, a file per kind inside it:
the same files one level deeper, with a folder named after the mod, which is a name some computers keep for
themselves and would then have to be worked around.
**Chosen:** (a). A kind's name has two parts and the character that joins them cannot be written in a file
name, so its place is taken by one that can and that no name may hold: two kinds whose names differ only in
where the join sits still get two files. Every file name also ends the same way, which is what keeps it clear
of the names Windows keeps for its devices and of a name ending in a dot, which Windows trims.
**To change it later:** A modder's editor setting would point at different files, and the committed expected
copies would be rewritten. Nothing else reads them.

## A11 (T4, 2026-12-11): Writing the descriptions replaces its own files and leaves anything else alone
**Question:** The folder the command line writes into may already hold files. Empty it, refuse, or write over?
**Options:** (a) Make the folder if it is not there, replace a file of the same name, and touch nothing else.
The folder is whoever ran it's: it may hold a modder's own descriptions, or notes beside them, and a tool that
deletes what it did not write is one nobody can point at a folder they care about. (b) Empty the folder
first: every run then holds exactly what this content set has, and a description of a kind of content that has
since been removed cannot linger - but a mistyped folder name would delete whatever was there. (c) Refuse
unless the folder is empty: nothing is lost, but running it twice in a row needs a deletion by hand first.
**Chosen:** (a). A run that cannot destroy anything is worth more than one that leaves no stale file; a stale
one is named after a kind of content that no longer exists, so it describes nothing and nothing points at it.
**To change it later:** One call in the writer and its test.

## A12 (T4, 2026-12-11): What the command line prints is the list of kinds with the file each went to
**Question:** What does the machine-readable output of the writing step hold?
**Options:** (a) The folder, the file covering a whole content file, how many kinds there are in all, and a
page of them, each kind's name beside its file - the same shape of page every other listing this tool prints
has, so a tool that reads one reads them all. (b) The contents of each description as well: the same bytes
twice over, once in the files and once in the output, and output that grows without limit.
**Chosen:** (a), with the same page, total and passed-over count the other listings carry.
**To change it later:** One record and its test.

## A13 (T6, 2026-12-12): The editor help judges one entry at a time, not whether what it changes exists
**Question:** An entry that patches, replaces or removes names a def that lives in another file, often in
another pack. Should the written description say that def must exist?
**Options:** (a) No: the description covers the entry in front of the editor, and the loader is what refuses a
change to a def nothing declares, with the pack and file in the message. A description can only reach what one
file holds; reaching across packs would mean writing one description per installed pack set and rewriting it
whenever a pack is enabled, and it would still be wrong for a def a pack later in the order declares.
(b) Pin each operation's ID to the defs the current content set holds: the editor would flag a typo in an ID
at once, but the description would be true only of that one set of packs, and an entry that patches a def a
mod adds later would be flagged wrongly.
**Chosen:** (a). The description states the shape of an entry; existence stays the loader's to check, which it
already does for every pack in order.
**To change it later:** The writer would gain the set of known IDs as an input, and the four operation forms
an enumeration of them. Every committed copy would change.

## A14 (T7, 2026-12-17): The content check at the start of a game replaces the module check, so one difference refuses once
**Question:** Where does the content check sit next to the module-list check two peers already run at the
start of a game: beside it, or in its place?
**Options:** (a) In its place. The claim a peer sends carries its whole fingerprint, whose module part is the
module list the claim already carried, and the ordering peer compares packs, then modules, then the content
hash, stopping at the first difference. One difference gives one refusal because one check gives it, and the
module wording stays what it was, so a module drift still reads the same. (b) Beside it. Every module
difference would then be found twice - the module list is part of the number - and the group would either
refuse twice for one difference or the second check would have to skip what the first covered.
**Chosen:** (a). `PeerGroupBuilder.Modules` becomes a required `Fingerprints`, one per peer;
`SessionStartClaim` carries a fingerprint; `ContentFingerprint.FirstDifferenceFrom` is the single comparison,
used by the refusal, its JSON fields and `ReasonItDiffersFrom` alike.
**To change it later:** the claim's reader and writer, the builder's property and its callers (two in the
command line, the session tests), and the refusal factory. The wire format is in-process only, so nothing
stored has to be migrated.

## A15 (T7, 2026-12-17): A refusal carries both fingerprints and their parts as text, not as nested data
**Question:** The refusal has to carry both fingerprints with their three parts in its machine-readable form.
As nested objects (a pack list, a module list, a hash), or as the one-line text the message already holds?
**Options:** (a) Two text fields, each the fingerprint and its parts in one line, the same text the message
reads. The command line's refusal record is serialized by the source generator for the ahead-of-time build
(`src/Economicon.Cli/EconJsonContext.cs`), and `ImmutableArray<FingerprintedPack>` and `NamespacedId` would
each need a converter written and kept in step to come out as anything but opaque. (b) Nested objects: a
reader could compare pack lists field by field without parsing text, at the cost of those converters, a wider
public surface on the exception, and a shape to keep stable from the first release.
**Chosen:** (a). What a reader needs is which part differs and what each side has, and the refusal already
carries the part and both sides in separate fields; the two fingerprint lines are the whole evidence beside
them. Cheap to reverse: the parts are on the fingerprint, so nested fields can be added later without taking
the text ones away.
**To change it later:** the two fields on the exception, the command line's refusal record, and converters for
the pack and module types.

## A16 (T7, 2026-12-17): A test shows two versions of one module by building the module twice with the second version
**Question:** Acceptance asks that a module be presented at two different versions without changing the
module itself. How?
**Options:** (a) Build the peers' module lists from a factory that hands one peer a module with the version
changed (`TheModsCatalogDriftingInItsVersion` in the command-line tests does exactly this for the sample mod,
and the session tests do it with a module whose version is a property). (b) A second module type in the test
assembly with the same ID and another version: a type per version, and the thing under test would be two
types rather than one module at two versions.
**Chosen:** (a), which is what both test projects already do.
**To change it later:** the helper in each test that builds the peers' lists.

## A17 (T8, 2026-12-17): A replay keeps the fingerprint's packs and hash in its head, and its file version goes up
**Question:** Where in a replay file do the content fingerprint and its parts go, under the format's own
version rules?
**Options:** A head section of the pack list and the content hash, with the module list already in the head
serving as the fingerprint's third part, which raises the format version from 2 to 3 because no earlier
reader survives extra head bytes; or a new chunk kind, which keeps the version at 2 because an unknown chunk
is stepped over - and which would let an earlier build play a recording of content it has not loaded and say
nothing, so the check would vanish exactly where it matters. Full record in progress.md.
**Chosen:** the head section, at format version 3, written in the same field order the session start claim
writes a fingerprint in. The fingerprint's number is derived from its parts rather than stored, so a file
cannot hold a number that disagrees with the parts beside it.
**To change it later:** replays recorded by this build would have to be read by a reader that also knows the
new place, or re-recorded. The format version is what makes that safe: a reader refuses what it does not know.

## A18 (T8, 2026-12-17): A playback is told which packs are present by the command line that starts it
**Question:** How does `econ replay` learn which packs the playback has?
**Options:** From `--packs`, which the verb already reads and already fingerprints internally; or from the
replay naming the folders its packs came from, which are one machine's paths and mean nothing on another.
**Chosen:** `--packs`, with the pack read now handing its fingerprint out beside its database so the playback
compares what was loaded against what the replay records.
**To change it later:** a replay would have to carry pack identities a host could resolve to folders itself,
which is a content-resolution feature well beyond this goal.

## A19 (T11, 2026-12-18): Each reader of untrusted bytes scans for a repeated pack name itself

**Question:** Should the check for a pack ID read twice live once in `Economicon.Sim`, next to
`FingerprintedPack`, or once in each reader of untrusted bytes?

**Options:**
- A shared helper (e.g. `FingerprintedPack.FirstRepeatedIdIn`) would hold the scan once, but it has to be
  `public` to be reachable from `Economicon.Session` and `Economicon.Persistence`, so it joins the engine's
  API and `PublicAPI.Unshipped.txt`, and it still cannot carry the refusal: each reader needs its own wording
  ("a peer's claim" against "a replay"), its own `What` and its own byte offset.
- A scan in each reader is about ten lines twice, with nothing added to the public API, and each refusal reads
  the way the refusals next to it do.

**Chosen:** The scan in each reader (`SessionStartClaim.ReadPacks`, `Replay.ContentIn`). What a shared helper
would save is the loop, not the part that differs, and a public API addition wants a stronger reason.

**To change it later:** Move the loop into a `public static` member on `FingerprintedPack` (or an internal one
plus `InternalsVisibleTo`), add the line to `src/Economicon.Sim/PublicAPI.Unshipped.txt`, and have each reader
turn the index it returns into its own `ByteFormatException`. The tests stay as they are.
