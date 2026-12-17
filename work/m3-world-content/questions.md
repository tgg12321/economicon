# Questions for the owner

None parked. Every choice this goal leaves open falls under goal.md's *Agents decide*, and each is the first
acceptance criterion of the task that makes it, recorded in progress.md. Three choices were already made at
planning time, from the code read this session:

## A1 (T2, 2026-12-12): The defs database is optional on the world builder, so existing worlds build unchanged
**Question:** Must every caller that builds a world hand in a defs database, or may it stay optional?
**Options:** Required would change about 38 `new WorldBuilder` sites (13 in `src/` and `testmods/`, 25 across
24 test files) in one task, and goal.md's risk list says no committed hash trail may move; optional leaves
every world that needs no content building exactly as today, with the database added where it is used.
**Chosen:** Optional, with T2 deciding and recording what a world does when it is given none. The *Done when*
item asks that the builder take a database, not that every caller supply one.
**To change it later:** Making it required is a mechanical change across those sites plus whatever hash trails
and goldens it moves.

## A2 (T3, 2026-12-12): The new scenario format still reads the files written for the old one
**Question:** Does the scenario reader accept the previous format version once packs are added to the format?
**Options:** `ScenarioFile.CheckTheFormat` refuses anything but the current number today, so a new version
would refuse every committed scenario and every recording that holds one; goal.md's risk list requires older
files to keep reading as before, and `m2-replays` and `m2-snapshots` read scenario files.
**Chosen:** The reader accepts both the previous version and the new one, with a test on a previous-version
file, and a scenario that names no packs runs as today.
**To change it later:** Dropping the old version means every committed scenario, golden and recording that
holds one is rewritten.

## A3 (T8, 2026-12-12): The nightly benchmark job is left alone unless the evidence says otherwise
**Question:** Does the new bench scenario need a change to the nightly CI benchmark job to run there?
**Options:** The job runs `econ bench engine --against "$AGAINST" --json`, the whole suite, so a scenario added
to `EngineSuite` joins it with no workflow edit; editing `nightly.yml` anyway would be a change to an owner
file for no gain.
**Chosen:** T8 confirms the scenario appears in the job's output and changes `nightly.yml` only if it does
not, with the evidence either way in progress.md.
**To change it later:** Adding a step to the workflow is a one-line change with a reason in progress.md.

## A4 (T2, 2026-12-14): A world given no content gets its own empty database, not one shared copy
**Question:** What does a world built without a content database read from, and where does that empty
database come from?
**Options:** A single shared empty database held in a static field reads best and costs nothing, but the
determinism rule forbids changeable static state in a simulation assembly and the analyzer rejects a static
field of a class type outright (ECON0102: it cannot prove the object behind it never changes). A method that
makes a fresh empty database per world costs one small object at build time, never per tick, and matches how
the rules database already does it (`CompiledRules.None()`). Throwing instead would force all 38 existing
world-building sites to hand one in, which A1 already ruled out.
**Chosen:** `DefDatabase.None()`, a method that returns a new empty database, as the builder's default. A
world given no content reads a database with no defs in it: `Count` is 0 and any lookup by name fails, so a
system that expects content fails loudly at registration rather than silently reading nothing per tick.
**To change it later:** If the analyzer ever gains a way to prove an instance frozen, the method can return
one shared instance with no change to any caller.

## A5 (T3, 2026-12-14): A run is refused over content its modules cannot read, never quietly ticked without it
**Question:** When a scenario names a pack whose defs name a def type no module of the scenario registers,
should the run be refused, or should it run on whatever the loader could bind?
**Options:** `econ content` skips def binding entirely when no def type was handed in and reports
`defsChecked: false` (`src/Economicon.Cli/ContentCommand.cs:62`), because that verb runs no game and has no
modules to ask. A run does have modules, so the same stance there would mean a world ticking with none of the
pack's content in it, silently - which the moddability rule forbids ("never silently ignored"). Refusing means
`econ run` over the sample base pack with only the engine's own modules is refused with one fault per def
(seen in progress.md), until a module registers those def types.
**Chosen:** A run always binds: `ScenarioContent.LoadedFor` calls `ContentLoad.Of` with the def types the
scenario's modules registered, and any fault refuses the run, naming the pack, the file and the line. Loud at
load, never a quiet world.
**To change it later:** One condition in `ScenarioContent.LoadedFor` plus a test; the faults it reports are
the loader's own, so nothing else moves.

## A6 (T3, 2026-12-14): A run checks no game version and registers no rule values when it loads its packs
**Question:** What game version and what rule-value catalogue does a run's content load use?
**Options:** The game version is the game's to pass in and the engine does not know it
(`PackOrder.Of`), and no scenario field names one, so a run cannot check a pack's compatible game versions
without inventing a value; the values a rule may name are a game's modules' to register, and no module API
registers them yet, which is the same stance `econ content` takes and what goal.md's risk list expects.
**Chosen:** No game version (so compatible-game-version checks do not run) and an empty rule-value catalogue,
exactly as `econ content` does, so a pack whose rules name only their own def's fields loads and one naming a
registered value is reported as naming a value nothing registered.
**To change it later:** Both are arguments of the same call; a scenario field for the game version, or a
module API for rule values (T6 touches tunables), would fill them in with no change to the load path.

## A7 (T5, 2026-12-14): The module that brings the engine's def types is named for all of them, not one
**Question:** T4 added `WorldSettingsModule` for the one def type the engine brings. T5 brings two more. Does
each def type get a module, or do they share one?
**Options:** A module per def type means every host and test that loads engine content grows another entry in
its module list for each type the engine ever adds, and two of them would register overlapping concerns. One
module named for the job (`engine:defs`) keeps the host's list the same size however many types arrive.
Renaming it costs a rename across 19 files once; leaving it named after one def type costs a misleading name
forever, or the same rename later with more callers.
**Chosen:** `WorldSettingsModule` became `EngineDefsModule`, its `DefType` became `WorldSettingsType`, and the
module ID `engine:world-settings-defs` became `engine:defs`. The def type ID `engine:world-settings` is
deliberately unchanged: it is written in pack files, so moving it would break every pack that names it.
**To change it later:** A rename, mechanical; the def type IDs it registers are the stable surface and none
of them moved.

## A8 (T5, 2026-12-14): A default for a tunable no loaded module registered is ignored, not refused
**Question:** A pack gives a starting value to a tunable that no module of this world registered. Refuse the
build, or build the world and leave the def unused?
**Options:** Refusing makes every pack that touches a tunable depend on the module that declares it, so a
world loaded without that module cannot build at all - and the modules a world builds from are the host's
choice, not the pack's. The engine's own `econ` runs hand different module sets to the same packs, so this
is reached by the repo's own use and not only in theory. Ignoring risks a mistyped tunable name doing nothing
quietly; that is covered instead by refusing a name that is not a `pack:name` at all, which is the typo a
modder actually makes.
**Chosen:** The default is read, kept and never asked for. A world starts every tunable it registered, and a
def for a tunable it did not register changes nothing.
**To change it later:** The check would have to run after the last module registers rather than during
registration, because only then is the set of registered tunables known; that is a new pass over the
defaults plus a test, and it would turn a pack into a thing that names module requirements.

## A9 (T6, 2026-12-14): A broken reference now names the def that holds it, not just the field
**Question:** When a pack removes a def another def still refers to, should the fault message name the
referring def, or only the field whose value dangles?
**Options:** Leave it as it was - `The field 'needs' refers to 'sample:thing-002', and the pack 'cutter'
removed it.` - and rely on the `Where` prefix (`sample/defs/things.json:12:14`) that the CLI prints in front of
every fault to say which def that field belongs to. Or name the def in the message itself, the shape
`DefParents.cs:198` already uses for a missing parent (`'x' names 'y' as its parent, and ...`). The fault
carries the referring def in its `Ids` list either way, but `econ run` and `econ content validate` print only
`Where` plus the message, never `Ids`, so with the old wording the only way a person or an agent learns which
def is broken is to open the file at that line.
**Chosen:** Name the def: `'sample:thing-001' refers to 'sample:thing-002' in its field 'needs', and the pack
'cutter' removed it.` A modder who removes a def wants the list of defs he broke, and that list is now the
message itself. It also makes the two reference faults read the same way as the parent fault, which is the
nearest neighbour in the same loader.
**To change it later:** One string in `DefReferences.NamesNothing` and the expectation in the CLI test that
asserts the referring def. No format, file or ID depends on the wording.

## A10 (T7, 2026-12-14): The stand-in mod now also sees the stand-in base game, as a real mod does
**Question:** How does a mod read a def of the base game's own kind, which the engine knows nothing about?
**Options:**
- Let the stand-in mod reference the stand-in base game, the way a real mod references the game it is a mod
  of. The database hands out a def by its own type (`DefDatabase.Get<TDef>`), and `AllOf<TDef>()` is internal
  (`src/Economicon.Content/DefDatabase.cs:154`), so following a reference into the base game's content needs
  the assembly that declares that content's type.
- Keep the mod engine-only and read the referenced def through printed fields
  (`Economicon.Content.PrintedDefField`), which is the path `econ content show` takes. It answers strings for
  a reader outside the world; no game module would read its content that way on a tick.
- Keep the mod engine-only and have it refer only to its own def types, which proves nothing about a
  reference reaching content the mod did not bring - the thing this task is about.
**Chosen:** The first. `testmods/TestMod/TestMod.csproj` now also references `samples/SampleBasePack`, and the
two reference pins in `tests/Economicon.Cli.Tests/TestModTests.cs` (`WhatAModDeclares`, `WhatAModReferences`)
list it. Those pins still say a fourth *engine* assembly never appears, which is what they were guarding.
**To change it later:** Drop the project reference, take `SampleBasePack` back out of the two pins, and remove
`CatalogueModule`'s `MadeInCountColumn` with the assertions that read it.

## A11 (T8, 2026-12-14): Eight worlds built from content are held to eight times one world's time
**Question:** What time budget should `engine:core-load-8-worlds-from-content` be held to?
**Options:**
- Eight times the owner's per-world `core-load` budget (32 / 55.2 / 111.2 ms), the way the scenario is eight
  of those worlds. The three existing eight-worlds variants are held to the same multiple, so the four
  variants are judged alike and a per-world regression shows up in all of them at once.
- A budget tightened around what this machine measures, the way the suite tightens a new scenario (1.9x the
  measured median, 2.5x the 99th percentile). On the measured 17.4 ms median that is 33 ms and 45 ms: looser
  than the x8 median, tighter than the x8 99th percentile, so it would be a mixed loosening, and a budget
  taken from one machine's numbers is a budget other machines are judged by.
**Chosen:** eight times the per-world budget. The scenario measures the same world the per-world budget was
set for, eight of them in parallel, and is held with its three sibling variants to one rule the owner already
approved. The baseline, not the budget, is what catches a small regression: the budget catches a world that
got slower per tick, and the measured 17.4 ms leaves it well clear.
**To change it later:** one constant in `src/Economicon.Cli/EngineSuite.CoreLoadBudgets.cs` and the budget
assertion in `tests/Economicon.Cli.Tests/CoreLoadWorldsFromContentTests.cs`. Tightening it is free; loosening
it is the owner's call.

## A12 (T9, 2026-12-17): The whole ID table is asked for by one word, with no section named
**Question:** Should the ID table query take a section (`ids/engine:stores`, `ids/engine:content`) or be one
word that answers the whole table?
**Options:**
- `ids` on its own, answering stores then defs in one paged list, each entry carrying its section, its dense
  number and its `pack:name`. One form to learn, and the page window already bounds the output, so a large
  table is read a page at a time whichever section it falls in. An agent that wants one section filters on
  the `section` field it already gets back.
- `ids/<section>`, two forms, each answering one section. Shorter answers per call, but the section IDs are
  engine content IDs a caller has to know, a wrong one is a new refusal to word, and paging across two forms
  means an agent reading the whole table has to know there are exactly two and call twice.
**Chosen:** the single word. It matches how the rest of the grammar reads a thing whole (`def/pack:name` reads
a def with every field), it keeps one paging story, and every entry says its own section, so nothing is lost.
**To change it later:** `StateQuery.TheIdTable` would take a second part and `WriteTheIdTable` would start its
flat index at the chosen section. The answer's shape would not change, so goldens and callers reading the
`section` field keep working; adding `ids/<section>` later is additive and does not break plain `ids`.

## A13 (T9, 2026-12-17): A def read through a state query carries its values, not where they were written
**Question:** Should a `def/pack:name` answer carry the pack, file and line each field came from, the way
`econ content def` does?
**Options:**
- Values only (path, kind, value, references resolved to the target's `pack:name`). The database keeps one
  reference to the reading options it was built with and walks the def on demand, so the run holds nothing
  per def; the 20,001-def bench pack costs nothing extra.
- Values with provenance. The loaded database would have to keep every `BoundDef` with its locations alive
  for the lifetime of the run, roughly 10 MB on that bench pack, to answer a question that is about content
  authoring rather than about the state of a running world.
**Chosen:** values only. A state query asks what the running world holds; where a number was written is a
content question and `econ content def` already answers it against the packs, with pack, file and line. The
answer does carry the dense slot, so a reference in a store column can be followed to the def it stands for.
**To change it later:** `DefDatabase` would have to retain the bound defs (or reopen the packs) and
`DefField` would grow its location; the walk is already shared with the printer, so the extra fields would
appear in both. Any answer gaining fields is additive for a reader, but the goldens would be re-recorded.

## A14 (T9, 2026-12-17): A pack that will not load stops the inspection and is said on the error stream
**Question:** When `econ inspect --json` is given a pack folder that holds a fault, should it refuse, or
answer from the content it could read?
**Options:**
- Refuse: name the fault on the error stream, print nothing on the output stream, exit 1. The packs are read
  once before anything is inspected, so the same refusal comes whether the query asks for a def, a store or a
  picture, and a tool reading JSON from the output stream never reads half an answer.
- Answer anyway from an empty or partial database. A query of a def would then say the world holds no def of
  that name, which is true of the world read back but hides the real fault, and a store query would quietly
  succeed while the ID table it prints was missing every def.
**Chosen:** refuse, on the error stream like this verb's every other refusal. The faults are listed one per
line with the pack, file and position the content loader gives.
**To change it later:** a flag would let a caller ask for the best-effort answer; the refusal text and exit
code would stay for the default. Nothing else reads these faults, so it is a local change.

## A15 (T10, 2026-12-17): Owner review: A replay now records the size of the content its run read
**Question:** A replay carries no pack, so a run over packs played back with no content would quietly
compute another run and report the difference as a failed comparison (pre-review finding 1). Should a
playback load the packs itself, or be held to the content it was handed?
**Options:**
- Hold it to the content, and let the host bring the database. The replay head gains one number, how many
  defs the run's world read; whoever plays it back hands a database in, and a playback whose number is not
  the recording's is refused before a world is built, as a recording of another engine version is. The
  failure-bundle re-run inside `econ run`, the one caller that already has the run's world, hands its own
  defs in and replays a pack-backed run clean. A tool that loads nothing but the file, `econ replay`, is
  refused with both numbers and exit code 2.
- Have the playback load the packs itself, from a pack list written into the replay. That is the content
  fingerprint and the refusals built on it, which goal.md puts out of this goal and into
  `m3-schema-session-checks`; building a smaller version of it here would be thrown away there.
**Chosen:** the first. It is the refusal the goal's own *Out* list leaves room for, and it makes the
pre-review's silent divergence impossible without deciding anything the fingerprint goal has to decide. The
head field raises the replay format version from 1 to 2 (see the decision record in progress.md); no replay
file is committed anywhere in the repo, so nothing stored has to be read at the old version.
**To change it later:** `m3-schema-session-checks` replaces the count with the fingerprint and may let
`econ replay` load the packs the recording names. The count then becomes redundant and either stays as a
cheap first check or is dropped with another version raise. The refusal's shape - `What`, `Recorded`,
`Here`, exit code 2 - is the one the engine-version and module-list refusals already use, so a reader of it
does not change.
