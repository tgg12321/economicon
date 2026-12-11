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
