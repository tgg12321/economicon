# Questions for the owner

## A1 (plan, 2026-12-10): Proof that needs your PC, the build server or the game repo is recorded output
**Question:** Parts of three *Done when* items cannot be proven by a test in the suite: the two bench
scenarios against their budgets and first baselines on the owner's PC (item 6, re-run in item 7), and the
gates in `../tradegame-game` and on CI (item 9). What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T4
and T5 for the baselines, T7 for the re-run, `finish-goal` for the gates), as `m3-rules-compile` (its A1),
`m1-fixed-math` and `m1-determinism-analyzers` did. (b) Tests in the suite that shell out to the owner's
hardware or to the CI API: they would fail or be skipped on any other machine, and a skipped test fails the
check.
**Chosen:** (a). The recorded command, machine and numbers are exactly what the owner's own check reads
(goal.md, *How the owner will check it*, steps 4 and 6). The `../tradegame-game` gate is already a slow
quality test the full check runs, so it needs no separate recording.
**To change it later:** nothing in the engine; the evidence would move from progress.md into a test project
that needs the owner's hardware.

## A2 (plan, 2026-12-10): Speed trials are throwaway code; each baseline is recorded once, when the check is new
**Question:** goal.md's *Approach* starts with a spike that times two database layouts, two indexes and three
slot orders before any of them exists in the engine. Is the spike's code committed, and when is each
scenario's baseline recorded?
**Options:** (a) The prototype lives under a git-ignored scratch folder and is not committed; T1's record in
progress.md carries the measured loop's source and every number T2, T4 and T5 need. Each scenario joins
`econ bench` built on the real database (T4, T5) and its first baseline is recorded there; T7 re-runs both and
records the numbers without touching the baselines. (b) Commit the spike as the scenario and record a baseline
in T1: the real database would later replace what the baseline measured, and re-recording a baseline is the
owner's decision. (c) Commit the spike as real types in `Economicon.Content`: that builds the read path before
the slot order and index that decide its shape, and T2 would rewrite it.
**Chosen:** (a), as `m3-rules-compile` (its A2) and `m1-fixed-math` did. Nothing is re-recorded, and no
scenario sits in `econ bench` without a baseline.
**To change it later:** the spike would have to be rewritten; the baselines would stand as recorded.

## A3 (plan, 2026-12-10): Checking links between content items is a step of its own, added after the existing steps
**Question:** The epic calls the reference checks "stage (c)", but `m3-defs-binding` shipped the loading
stages as reading, ordering, binding and rules, numbered in that order, with their names written into the
output `econ content --json` produces and a tool matches on. Does the reference stage take the number (c)
would imply, renumbering rules, or a new number after it?
**Options:** (a) A new stage of its own after rules, so the existing stage names and numbers - declared public
API and matched-on output - do not move. goal.md's only ordering requirement is that a binding fault beats a
broken reference, which holds either way. (b) Insert it before rules, renumbering rules: every shipped stage
value and the declared public API change, and a saved or scripted comparison of the output breaks, for an
ordering nothing in goal.md asks for.
**Chosen:** (a). T3 revisits it only if an ordering requirement turns up that (a) cannot meet.
**To change it later:** cheap while nothing outside the repo reads the output; after that it changes a public
enum and the text of every fault report.

## A4 (T1, 2026-12-10): Content items are numbered mod by mod in load order, and by name inside a mod
**Question:** Every loaded def gets a dense integer, and the order they are given in decides which of them
change when content is added or removed - which is what every save made before the change has to remap. Which
order?
**Options:** (a) Pack by pack in load order, then by the def's own `pack:name` inside the pack. (b) By
`pack:name` across the whole load. (c) By def type, then by `pack:name` inside the type (the only order that
gives one contiguous run of slots per def type, which the fastest read layout needs). Measured on the
`content-read` shape (20,000 defs of 4 types), how many dense IDs move when a mod loading after the base pack
adds one def: (a) 0, (b) 0 or 20,000 depending on how the mod's pack ID happens to sort, (c) 15,000. Every
layout met the 2 ms read budget, so the read path does not decide this: (a) with the chosen layout reads a
field in 0.69 ns against (c)'s 0.44 ns, both against a 2 ns budget.
**Chosen:** (a). A mod added to a game changes no existing content ID at all, so a save made before it needs
no remapping of content the mod did not touch; 0.25 ns a read on a 2 ns budget is a small price. The epic's
save proof still holds: the sample mod removes a def of the base pack, which moves every base def after it.
Measurements and the full table are in progress.md (T1, the slot-order decision).
**To change it later:** the builder's sort and its tests; nothing else reads the order. Costly only once saves
exist in the wild, because a save's dense IDs were assigned under the old order and the remap reads them
through the save's own ID table - which is what makes the remap work across a change of order too.

## A5 (T1, 2026-12-10): One number space for every content item, not one per kind of item
**Question:** Is a def's dense integer unique across the whole load, or only within its def type?
**Options:** (a) One number space over every def of every pack and every def type: a dense ID names a def on
its own. (b) One space per def type: a reference in the state is a pair, the def type and the number within
it, and the ID table has a section per def type.
**Chosen:** (a). The ID table M2 defines maps one dense ID to one `pack:name`, and the state holds one
integer per content reference with nothing beside it saying which kind of content it is; (b) would widen every
content reference in every store and every snapshot to a pair for no gain. The chosen layout indexes one array
of every def by that one number, and asking for a def through the wrong def type throws rather than returning
another def's data.
**To change it later:** the content-reference type, the ID table's shape, every store holding a content
reference and the whole remap. Expensive once saves exist.

## A6 (T1, 2026-12-10): A link between content items may point at any item, and is checked when it is read
**Question:** Does a reference field say which kind of def it points to, so that pointing at the wrong kind is
a fault at load?
**Options:** (a) No: a reference holds a def's `pack:name`, the load checks only that a def of that name is
loaded, and reading the def through the wrong def type throws then and there, naming the position and both
kinds. (b) Yes: each reference field declares the def type it points to, the load checks it and reports a
pointer to another kind with the pack, file and line.
**Chosen:** (a). Nothing in the engine, the sample pack or the mod has a reference that needs it, and the type
M2 defines for a content reference may not be able to carry a target type; building (b) now would be guessing
at M2's shape and adding a feature with no caller (`.claude/rules/code-quality.md`). goal.md makes it the
agents' choice and asks for the boundary error only if reference fields do name their target type.
**To change it later:** each def type's reference fields would declare their target, the registry and binder
would read it, the reference stage would gain the check and a boundary error, and a pack that today points a
reference at another kind of def would start failing. Cheap while no def type declares one.

## A7 (T1, 2026-12-10): Content from any mod can link to content from any other, whichever loads first
**Question:** May a reference point to a def of another pack, including one that loads later?
**Options:** (a) Any loaded def, whichever pack it is in and whichever of the two packs loads first: the check
runs once over every def of every pack, after all of them are bound. (b) Only defs of the same pack or of a
pack it depends on, which would make a reference from the base game to a mod's def a fault.
**Chosen:** (a), which goal.md names as the agents' under the delegation and which the epic's Mods proof
needs: base defs refer to a mod's defs there. One check over the whole load is also the only shape that fits
the stage pipeline, where a stage sees every bound def at once.
**To change it later:** the reference stage would have to know each pack's dependencies and would report a new
fault kind; packs that cross-reference freely today would start failing.

## A8 (T2, 2026-12-10): A mod declaring a content item the base game already has replaces it
**Question:** The loader lets two packs declare a def of the same ID - that is how a data mod changes the
base game - and leaves resolving it to the database. The named operations (`parent`, add, replace, patch,
remove) are `m3-inheritance-patching`'s, so what does the database itself do with a repeated ID today?
**Options:** (a) The last def of that ID in load order gets the slot and the earlier one gets none, which is
the replace the epic already read design section 7 as ("a def declared again by ID in a later pack replaces
the earlier one"; epic, *Decisions already made*). (b) Give both a slot: the ID table would then map one
`pack:name` to two dense IDs and the round trip the ID table owes (T8) could not hold. (c) Report it as a
fault: a pack set that `m3-inheritance-patching` will load would be refused today, and the fault kind would
have to be withdrawn when it lands.
**Chosen:** (a), in about five lines of the builder, with a test. It is the epic's decision implemented where
the loader left it, not a new one, and it is the only option the ID table's round trip holds under. Nothing
about `parent`, add, patch or remove is built here, and an explicit replace operation still belongs to
`m3-inheritance-patching`.
**To change it later:** the builder's "last of an ID wins" and its test. `m3-inheritance-patching` extends it
rather than replacing it: the operations decide what a def's final value is, and the database still numbers
one def per ID.

## A9 (T5, 2026-12-10): The whole-load speed check measures the same work as the reading check beside it
**Question:** The goal defines the `content-load` scenario as `content-read` plus resolving the references and
building the database. T2 and T3 put both of those stages inside the one public call a game makes to load its
content (`ContentLoad.Of`), which `content-read`'s own tick already makes, so the two scenarios measure the
same work. Keep both?
**Options:** (a) Keep both as the goal names them: `content-load` is the goal's own budget (400 ms) and
baseline for the whole load, and it reports what no other scenario reports - how many references the load
resolved and that it built a database, throwing rather than measuring a load that reported a fault. It costs
one pass about 4.5 s of bench time, and the two numbers beside each other are the evidence that the whole load
costs what reading and binding cost (measured: 258 ms and 275 ms in the same green pass). (b) Split
`ContentLoad.Of` so the database and the reference stage are optional, leaving `content-read` the narrower
measurement it was defined as: it would make the load a game runs configurable to get two different numbers,
and goal.md says a load builds the database after stage (b) finds no faults, not that it may skip it.
(c) Leave `content-load` out and judge the whole load by `content-read`'s number: the goal names the scenario,
the owner checks for it, and its 300 ms budget was set before the two stages existed.
**Chosen:** (a). Nothing of the engine changes to get a second number, the goal's budget and baseline exist
where the goal asks for them, and the cost is seconds of a bench pass, which the workflow doc says is not
worth a question of its own.
**To change it later:** the scenario, its load and its baseline line come out together, and `content-read`
carries the whole load's budget alone. Nothing outside the bench suite would move.

## A10 (T6, 2026-12-10): The check for an item whose values come from two files reads the printed values, not the printed text
**Question:** goal.md asks for a test that prints a def assembled from two files and reads each field's own
file and line back out of the JSON. A def whose fields come from two files cannot be loaded from disk yet -
assembling one is `m3-inheritance-patching`'s work - so it has to be built in a test, and only
`Economicon.Content.Tests` can build one (the loader's assembly hands its internals to that project alone).
That project cannot run the command-line verb. Where does the test live and what does it read?
**Options:** (a) The merged def is built and printed in `Economicon.Content.Tests`, which reads each field's
own pack, file and line out of the engine's printed fields - the very values the verb's JSON is built from,
one for one - while the JSON shape itself is read out of the verb's own output by the command-line tests over
loaded packs, `TestMod`'s def included. (b) Make the loader hand its internals to the command-line test
project as well, so one test can build a merged def and run the verb: a second assembly would see every
internal type of the loader, and a test already checks which assemblies do. (c) Give `BoundDef` a public
constructor so any test can assemble one: a public member with no caller outside tests
(`.claude/rules/code-quality.md`), and it would let anyone build a def the loader never checked.
**Chosen:** (a). Nothing of the printed def is left unproven: the two-file case proves each field keeps the
file it came from, and the verb's JSON is proven to carry a field's path, kind, value, pack, file and line
over real packs. (b) and (c) both widen what the engine exposes to get one test into one project.
**To change it later:** when `m3-inheritance-patching` can assemble a merged def from real packs on disk, the
same case becomes a command-line test over a pack set, reading the JSON; the test built by hand then goes.

## A11 (T7, 2026-12-11): A reference sits in the def record itself, filled in by a second pass over the def's own text
**Question:** goal.md leaves it to the agents how the content-reference type "sits in records or beside
them". A reference can only be turned into a dense ID once every def of the set has a slot, and slots can
only be numbered once every def has been read. Where does the resolved reference live, and when is it
written?
**Options:** (a) The field is the content-reference type in the def's own record, and the load reads each def
twice: once to check it and keep the text it was written with, then - the slots now numbered - once more to
build the record, with the reference text turned into the target's slot as it is read. Game code then
follows a reference straight off the record it already holds, with no lookup and nothing allocated; the cost
is the def's checked text held in memory through the load (about 300 bytes a def, 6 MB over the 20,000-def
scenario, and the load is not a tick path). The bench scenarios came in faster than their baselines, so the
second read costs less than the first pass saved. (b) A table beside the database, from (slot, which
reference of the def) to the target's slot: the record keeps the written name. Rejected - which reference of
a def a field is is not the same number for two def types, so game code would have to look up a field path
on every read, which a zero-byte read path with no hashing cannot do. (c) Fill the reference into the record
after it is built, through the record's own property setters. Rejected - a record's `init` property throws
when it is set after the record exists, by design.
**Chosen:** (a). It is the only one of the three where following a reference is free, which is what the
goal's own lookup budget (a million reads under 2 ms at 0 bytes) asks for, and the only one that keeps the
reference where a modder's def type declares it.
**To change it later:** the two passes are inside the loader (the checked def and the slot table it hands
on); nothing outside the loader would move. A def type's record would keep the same field either way.

## A12 (T7, 2026-12-11): The names a reference was written with are interned as they are read
**Question:** every reference the loader checks needs its target's `pack:name` kept, so the slot can be
found later and so a printed def can show the name. Checking a def must still allocate nothing (T2's test).
How is the name kept?
**Options:** (a) One entry per distinct name, looked up by the text in the file without turning it into a
string first, so a name written a thousand times is one object. Checking a def over and over then allocates
nothing once its names are known. (b) A string per reference, as the first version did: 6,800 bytes per
checked def, which fails the test outright. (c) Keep a pointer into the file's bytes instead of the name.
Rejected - the file's bytes are gone by the time a def is printed, and the printed def has to show the name.
**Chosen:** (a).
**To change it later:** the table is one field of the binder; the names it hands out are the same either way.

## A13 (T8, 2026-12-12): The table is printed by a sub-verb of its own, `econ content ids`
**Question:** goal.md leaves the `econ content` sub-options and JSON shapes to the agents. Where does the ID
table get printed: as a list of its own, or as part of what `validate` already prints?
**Options:** (a) A sub-verb, `econ content ids <pack>...`, whose list is the content section and whose
`--skip` and `--limit` page it exactly as they page the packs, the rules and the faults. Every other list the
command prints already belongs to one verb, and a table of 20,000 entries printed under `validate` would
bury the load order and the faults that verb exists for. (b) A section of `validate`'s output, printed when
asked for with a flag such as `--ids`. Rejected: `--limit` and `--skip` would then have to mean two lists at
once, and the flag would be the only one of the command's options that changes what the verb prints rather
than how much of it. (c) A field on each def that `econ content def` prints. Rejected: that is already there
- a printed def carries its slot (T6) - and it answers the other direction, one name to its number, not the
numbers to their names.
**Chosen:** (a). The verb reads the way the other three do, and the table is bounded on its own terms.
**To change it later:** the printing is one file (`src/Economicon.Cli/ContentCommand.Ids.cs`) and three lines
of hooks in `ContentCommand.cs`; the engine side does not move, and a tool reading the JSON would see the
same `ids` object under a different verb.
