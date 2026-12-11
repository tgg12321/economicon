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
