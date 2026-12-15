# Questions for the owner

## A1 (planning, 2026-12-12): The way a value is named grows out of the one the scenario files already use
**Question:** Should the query form be a new grammar of its own, or the existing scenario assertion selector
(`pack:name/row/field`, with the entity form `pack:name/entity/field`) widened to the shapes this goal needs?
**Options:** A new grammar could be shaped freely (a path with filters, a small expression language), but it
would leave two ways to name state in the repo until every committed scenario was rewritten, against the
epic's *Decisions* ("one way to name state"), and goal.md's *Done when* requires every committed scenario file
to keep reporting the same thing. Widening the selector follows the growth path `m2-run-reports` wrote down
when it chose that form (`work/m2-run-reports/progress.md`: "a row becomes a range or a star, a field becomes
a list ... without the scenarios written against this form having to change"), keeps one parser and one set of
refusal messages, and is the smaller change; it constrains the form to segments separated by `/` rather than
anything richer.
**Chosen:** Widen the selector into the query form, with JSONPath-style segments as the growth path already
recorded. T1's first criterion is the full decision record with the sources and the two options priced; this
assumption is the plan's starting point, not the record.
**To change it later:** T1's parser and its refusal tests, the scenario file's selector texts and the form's
documentation. Everything downstream (T2 to T10) takes a parsed query, so a different surface syntax would not
reach them.

## A2 (planning, 2026-12-12): The naming form sits in the shared basics so live and saved worlds both read it
**Question:** Which project hosts the query form, the live query and the snapshot query? goal.md leaves it to
the agents.
**Options:** The dependency rule is Core, then Content, then Sim, then Persistence (design doc, section 3). A
form that `Economicon.Sim` (live) and `Economicon.Persistence` (snapshot) must both parse can only live in
`Economicon.Core`, beside `NamespacedId`, `EntityId`, `Fixed64` and the metric series names it has to name;
putting it in `Economicon.Sim` would force the snapshot query to depend on the live world for the parser
alone, and putting it in `Economicon.Cli` would keep it out of the public API a mod uses. The answering call
has to live where the data is: the live answer in `Economicon.Sim`, over `World` and `TableStore`; the
snapshot answer in `Economicon.Persistence`, over `SavedWorld`.
**Chosen:** The form in `Economicon.Core`, the live answer in `Economicon.Sim`, the snapshot answer in
`Economicon.Persistence`, and the value printer in `Economicon.Core` so both print identically (the byte-equal
test depends on there being one printer). `Economicon.Cli` only dispatches.
**To change it later:** Moving a public type between assemblies is a break in the declared public API files and
in every game and mod that names it, so this is cheapest to settle now and dear afterwards.

## A3 (planning, 2026-12-12): A listing answers one page at a time, in row order, with a marker for the next page
**Question:** What is a listing's default page size, what does a next-page marker look like, and in what order
do rows come back? goal.md leaves all three to the agents and requires only that the default size is passed in
by the host and that walking the pages gives each row once in a documented order.
**Options:** For order, a store's own row order (0 upward, and for a grid store the row index the grid shape
maps) is the only order that is free, stable across machines and already how a store is read; sorting by a
value would need a comparison the store does not define and would differ with ties. For the marker, an opaque
token and a plain next-row index are the two usual shapes; the index is readable in JSON and in a CLI argument,
checkable, and cannot drift from the order, while an opaque token hides its meaning but allows the order to
change later without breaking callers.
**Chosen:** Row order, 0 upward; the next-page marker is the next row index (absent when the page ended the
store); the default page size and the read limit come from whoever builds the world or the host, as goal.md
requires, with the scenario setting that already carries a page size (`ScenarioSettings.PageSize`) as the run's
source. T2's criteria pin the order and the marker in the public XML docs.
**To change it later:** The marker is in the public JSON and in `econ inspect`'s arguments, so changing its
shape changes a documented format and the goldens that pin it; the order is harder still, because the
byte-equal live-and-snapshot test reads both in it.

## A4 (planning, 2026-12-12): A watch spots a change by comparing the watched values after each step that may write
**Question:** How does a watch notice that a value changed, and how does it name the system that changed it?
**Options:** A write hook inside the store's own write path would catch every write exactly, but it puts a
check on the hottest path in the engine, where nothing may allocate and the 5 % tick budget is measured, and
`TableStore.Write<T>` returns a span the caller writes through, so there is no single write to hook. Comparing
the watched values after each system that declared the store to write needs no change to the write path at
all: `SystemStoreAccess` already knows which systems declared which stores to write and is granted and revoked
around each system in `World.Tick.cs`, which is also where the system's ID and module are already in hand for
the log, and the cost scales with the watches set, not with the writes made.
**Chosen:** Compare after each writing system, at the point the access grant is revoked. T4's first criterion
is the decision record with the measurements that either confirm this or overturn it before the code is
written.
**To change it later:** T4's detection code and its tests; the watch's public surface, its log shape and
everything in T7 take a change as given and would not move.

## A5 (planning, 2026-12-12): A kept world state is the one at the end of the run; no earlier moment can be asked for
**Question:** goal.md leaves it to the agents whether the run option that keeps a snapshot can be told to keep
one at a tick other than the end of the run.
**Options:** Keeping only the end needs one option with no argument and one snapshot per run, which is what the
*Done when* item asks for ("writes a snapshot of the world at the end of the run"). Allowing a tick would mean
an argument, a refusal for a tick the run never reaches, a second file name in the run folder and a decision
about keeping several - all for a case nothing in the repo reaches today, since a scenario's own autosave
already writes snapshots during a run when that is what is wanted.
**Chosen:** The end of the run only. T7 records it, and the option takes no tick.
**To change it later:** Cheap: the option would gain an optional argument and `report.json` a field, both
additions to a documented format rather than changes to one.

## A6 (planning, 2026-12-12): Asking for something a saved world does not hold counts as a failed check
**Question:** Which exit code does `econ inspect` give when a query names a store, row, entity or field the
snapshot does not have? goal.md leaves the code to the agents; the design doc fixes the four it may choose
from (0 ok, 1 an assertion or check failure, 2 a usage error, 3 an engine error).
**Options:** 2 (usage) would say the command line was wrong, but the command line was well formed and the
snapshot's contents are not something the caller can know in advance. 3 (engine error) would say the engine
failed, which it did not. 1 (a check that failed) is what an agent asking "is this store in this snapshot?"
means, and matches how a scenario's own failed claim exits today, so a script can tell "not there" (1) from
"you typed it wrong" (2) from "it broke" (3).
**Chosen:** 1, with 2 kept for a malformed query or an unknown option and 3 for a snapshot that cannot be
read. T6 records it and tests every code.
**To change it later:** Cheap but visible: the verb's documented exit codes, its help entry and the tests that
pin them.

## A7 (T1, 2026-12-12): A scenario claim still names exactly one field, and wider queries are refused
**Question:** The query form now names six things, but a scenario claim compares one value with one number.
Should a claim accept a wider query (a whole store, a row, an entity, a metric series) and read some first
value, or be refused?
**Options:** Accepting one would need a rule for which value a wider query compares, which is an invention
nothing in goal.md asks for, and it would make a typo (`diag:widgets` for `diag:widgets/0/0`) pass quietly.
Refusing it when the file is read keeps the claim exactly as narrow as it is today, and the refusal names the
field, the text and the two forms a claim may use. The wider shapes still exist; they are for inspecting
state (T2, T6), where a bounded listing is the answer.
**Chosen:** Refused when the scenario file is read, with the file name and `assertions[n].select` in the
message, and three tests, one per wider shape.
**To change it later:** Cheap and additive: `ScenarioFile.AQuery` is where the shape is checked, and a claim
over a listing would need a comparison rule first.

## A8 (T1, 2026-12-12): The same reports are proved by the texts and shapes, not by running every file again
**Question:** Criterion 4 asks for a test over all the committed scenario files showing each still reports
what it did before. Should that test run every file, or check that every claim means the same state?
**Options:** Running all six in one test is not possible as one fast test: the two test-mod scenarios need a
mod-specific module catalog and `autosave-load.json` builds a 32 MB world in the slow tier. Checking meaning
is exact and fast: every claim parses, lands in the one-field shape, and reads back as the byte-identical text
committed in the file, which is also the text `report.json` prints, so no report can differ. The six existing
per-scenario tests already run each file and pin its report.
**Chosen:** `CommittedScenarioTests` sweeps every committed file for text and shape; the six existing run
tests keep proving the reports. A scenario added without joining the sweep fails a test.
**To change it later:** Cheap: one test gains a run, if a shared catalog for the test mod's scenarios appears.

## A9 (T1, 2026-12-12): The forms are listed in help on their own, not as a file format
**Question:** `econ help --json` lists verbs and file formats. Where does the query form go?
**Options:** A file format entry carries a format version, which a query form does not have; a query is not a
file. A separate `stateQuery` entry carries what an agent needs - every form it may write and where they are
described - and nothing it does not.
**Chosen:** A `stateQuery` object with `forms` and `documented`, built from `StateQuery.Forms`, so the listing
cannot drift from the parser. The plain help prints the same list.
**To change it later:** Cheap: one record and one test; the listing is already generated from the parser.

## A10 (T2, 2026-12-12): A live answer names a content value by its number in this run
**Question:** a table column can hold a reference to content. A live query cannot turn that into a `pack:name`
string, because a `World` holds no content database (`src/Economicon.Sim/World.cs` has no such property).
What does the answer print?
**Options:** (a) print the dense number the run assigned, as the hash trail and the snapshot bytes already do,
and say in the API docs that it means nothing outside the run and that a snapshot's ID table is the mapping.
(b) Give the query call a content database parameter so it can print `pack:name`: every caller - the control
API, `econ inspect`, a watch - would have to carry one, and a world built without content could not be
queried at all.
**Chosen:** (a). The number is what the world holds, the moddability rule is met by the snapshot's ID table
(T5), and `StoredValueKind.ContentReference` documents it. No content is missing: `-1` is no content.
**To change it later:** Moderate: the answer gains an optional content database and the `ContentRef` column
prints the string ID; the JSON field would change from a number to a string, so any reader of it changes too.

## A11 (T3, 2026-12-12): An entity a field points at is written as text, not as a number
**Question:** a component field may hold another entity's ID. An answer prints every other value as a JSON
number. What does an entity ID print as?
**Options:** (a) the 64 bits as a number, which is compact but means nothing to a reader and invites arithmetic
on a value that is a slot and a reuse counter packed together. (b) The `slot#reuse` text an entity is already
written as everywhere else in the engine - in a query itself, in an error message, in the entity shape's own
`entity` field - so the same entity reads the same way wherever it appears, and a reader can paste it straight
back as a query.
**Chosen:** (b), as the JSON string `"0#1"`, with the column's type given as `EntityId` so a reader knows the
string is an entity and not free text. A fourth value kind (`StoredValueKind.EntityReference`) carries it
through the one printer, so a table store column of entity IDs prints the same way if one is ever declared.
**To change it later:** Cheap but not free: one printer and its tests, and any reader of the JSON that treats
the field as a string.

## A12 (T3, 2026-12-12): A scenario claim about a content value is refused rather than guessed at
**Question:** a scenario claim names a field and an expected number. A column or field holding a reference to
content held a number the run itself assigned, which T2 printed as a fixed-point fraction by mistake. Assert
it, or refuse it?
**Options:** (a) let a claim assert the dense number: the number changes when the content packs change, so a
committed scenario would pass today and fail next month for a reason that is not a bug. (b) Refuse the claim
naming the field and why, as a claim on a field holding an entity ID is already refused, and let a state
answer (which is read now, not committed) print the number.
**Chosen:** (b). One helper decides which kinds a claim may assert, so both refusals share their words. A
scenario that wants to pin content needs a different kind of claim, which no goal item asks for.
**To change it later:** Moderate: the claim pipeline gains a kind for it, the run report prints it, and the
engine would have to expose how a component's raw field bits become a content reference.


## A13 (T4, 2026-12-12): A watch on a whole entity follows the components it holds when the watch is set
**Question:** a watch may name a bare entity. An entity can gain or lose a component later in the run. Which
fields does such a watch compare?
**Options:** (a) resolve the entity's components once, when the watch is set, and compare those: the watch
holds a fixed array of values and which systems write them, so a tick costs nothing but the comparisons, and
a component the entity gains later is not reported. (b) Re-resolve every component of the entity after every
writing system, so a component gained later is picked up: that walks every store of the world per system per
tick (the world's store count times its system count), which the tick budget does not have room for, and
nothing in the repo adds a component to a live entity today (`EntityTables` stages whole archetypes).
**Chosen:** (a). The watch takes a field of every component the entity holds at the moment it is set, in the
world's store order, plus the entity's removal, which it always reports. A removal is reported because the
engine's own step applies it and the watch has something to compare against; a gained component is not.
**To change it later:** Cheap for the caller (set the watch again), moderate in the engine: the watch would
need the entity's archetype version to know when to re-resolve, which no store exposes yet.

## A14 (T4, 2026-12-12): Only a system's change is logged, and the engine names its own removal step
**Question:** a watch compares after each system that declared the store to write. What about a value that
moves outside a system - a snapshot restored, a command applied, an entity removed by the tick's own
structural-change step?
**Options:** (a) compare only where a change can be attributed: after each writing system, and once per tick
after the structural-change step, which the engine names `engine:apply-structural-changes` in the module
`engine:entities` the way the command step names itself. Anything else (a snapshot restored between ticks, a
host writing a store directly) is folded silently into the next comparison, which then reports the move
against whatever system next writes that store. (b) Compare at every engine boundary as well (restore,
publish, command apply), each with a name of its own: more comparisons per tick for moments no goal item
asks about, and a watch set before a restore would report the whole world as changed.
**Chosen:** (a). A watch answers "which system moved this value", which is what the goal asks for, and the
removal a tick applies is reported as the engine's own step rather than blamed on a game's system.
**To change it later:** Cheap: each boundary that wants its own name calls the same comparison with that name.

## A15 (T5, 2026-12-12): A metric series is refused on a snapshot; it is read on a running world
**Question:** a snapshot carries each store's bytes and no samples of the run it was taken from. What should
`metric/pack:name` answer when it is asked of a snapshot?
**Options:** (a) refuse it naming the query and saying why, so a caller asking for a series on a file is told
to ask a running world. (b) Answer from the receiving world's own sampler, which holds the series the modules
registered and none of the saved run's samples: the caller gets an empty series that looks like the
snapshot's own answer. (c) Save the samples in the snapshot: more bytes in every save and a changed byte form
(new store hashes, the hash-comparison job), for data the run's own metrics file already holds.
**Chosen:** (a). The refusal names the query and says a snapshot holds stores and not samples, with a test
(`Write_AQueryOfAMetricSeriesOfASnapshot_IsRefusedSayingASnapshotHoldsNoSamples`). The other six query forms all answer.
**To change it later:** (b) is one line and still wrong. (c) is a snapshot format change, which is the
owner's: the saved samples would need their own section and the series' own bounds, and every store hash
recorded today would move.

## A16 (T6, 2026-12-12): A query naming nothing the snapshot holds exits with the code a failed claim uses
**Question:** which of the CLI's exit codes should `econ inspect <snapshot> <query>` give when the query names
a store, row, field, entity or series the snapshot does not hold?
**Options:** (a) 1, the code a scenario whose claim failed gives: the command line is a command line and the
file is a snapshot, so neither is wrong; the asking simply has that answer. (b) 2, a usage error: the query is
part of the command line, so a name nothing answers is a bad command line. Against it: whether a name answers
depends on the file, not the command line, so the same command line would be a usage error for one file and
fine for another, and a script could not tell a typo from a world that lacks the store. (c) 3, an engine
error: nothing went wrong in the engine, so a script watching for real failures would see them everywhere.
(d) 4, the code `econ content` gives for a name it does not have: closest in meaning, but it is the code for a
name no *content* database has, and a caller testing for 4 today means content.
**Chosen:** (a) 1, declared in the dispatch table as "the snapshot holds no store, row, field, entity or
series of the name the query gives", so `econ help --json` lists it. A malformed query - one that is not a
query at all, like a row that is not a number - stays 2, and an unreadable snapshot stays 3. Five tests pin
it: `Inspect_OfAQueryTheSnapshotHoldsNothingOf_ExitsOne_SayingWhatItHasNot` with four names (a store, a row,
a field, a metric series) and `Inspect_OfAMalformedQuery_ExitsTwo_SayingWhatAQueryLooksLike` with three.
**To change it later:** One constant and the dispatch table's one line; the tests name the code once each.

## A17 (T6, 2026-12-12): The page an answer starts at is given as "from", the same word the answer prints
**Question:** `econ content` skips entries with `--skip <count>`. What should the option be called that says
which entry of a snapshot's list or a query's page to start at?
**Options:** (a) `--from <index>`, matching the `from` an answer's JSON prints and the `next` it hands back,
so paging is "pass back what next said". (b) `--skip <count>`, matching `econ content`: one word across the
CLI, but an answer's own JSON says `from` and `next`, so a reader would hold two words for one number.
**Chosen:** (a). The number a caller passes is the number the previous answer printed, under the same name.
**To change it later:** One case of the option switch and the usage line; `--skip` could be added beside it.

## A18 (T6, 2026-12-12): The text form of an answer is written from the JSON the engine produced
**Question:** should the text form of a query's answer read the saved state itself, or the JSON the engine
already wrote?
**Options:** (a) parse the answer's JSON and print a line per field (`AnswerText`): text and `--json` cannot
disagree, and an answer shape the engine grows next prints without a change here. (b) A second renderer
reading the world's stores: no JSON parse per command, and two paths that can drift - a field added to the
JSON would silently go missing from the text.
**Chosen:** (a). One answer, two renderings of it. The parse is of an answer already bounded to a page, so it
costs a page and never the store. Pinned by
`Inspect_OfAQueryAsText_PrintsTheAnswerWithItsTotalAndNextPage`.
**To change it later:** (b) is a new file and the tests that each shape prints; nothing else moves.

## A19 (T6, 2026-12-12): A page of a thousand rows is the most one command prints
**Question:** what is the largest page `econ inspect` will print for an answer or a list?
**Options:** (a) 1,000, which is what T4 measured a query of the engine's largest scenario world at and what
the suite's own cost test already uses. (b) The engine's own largest page, whatever a caller asks for: a
command could print a store of a million rows to a terminal, which the bounded-output rule forbids.
**Chosen:** (a). A limit over it is a usage error naming the bound.
**To change it later:** One constant, and the two tests that name 1,000.

## A20 (T7, 2026-12-12): The page of watch changes starts where the saved-world answers start, at "from"

**Question:** which word says where the printed page of a run's watch changes starts, and is there a limit
option beside it?

**Options:** `econ sweep` pages with `--skip <count>`; `econ inspect` pages with `--from <index>` and
`--limit <count>` (A17). Both precedents exist in this CLI, so the run verb had to pick one.

**Chosen:** `--from <index>`, the word `econ inspect` uses and the word the printed line uses ("showing 3 to
4"), because a watch change is state a run saw and reads like an answer, not like a sweep's row. No `--limit`:
the page is the scenario's own `pageSize`, which is what bounds every other listing of a run (its claims, its
errors, its refused orders), and a run's options are not the place to override a scenario's setting.

**To change it later:** one case in `RunCommand.TheCommandLine`, the option entry in `Verbs.cs`, the help
golden array and the format doc.

## A21 (T7, 2026-12-12): A run's world always checks store access, so no run can refuse a watch for that

**Question:** criterion 4 names two refusals a world may give a watch: a query the world has not got, and a
world whose debug checks are off. Does `econ run` need a way to reach the second?

**Options:** (a) leave it: `ScenarioRun.BuildTheWorld` never sets `ChecksStoreAccess`, which defaults to true,
so every world a run builds can hold watches and the refusal is unreachable from the verb. (b) add a
`--no-checks` option so a run can build a world without them, only to be refused a watch. (b) invents a run
option the goal does not name, for the sake of reaching an error message.

**Chosen:** (a). The refusal is the engine's, tested on the engine's own call in T4
(`WatchTests`), and the verb's refusal test uses the reachable one, a query the world has not got (exit 2 with
the engine's message, `Run_WithAWatchTheWorldDoesNotHave_RefusesTheRunAndSaysWhy`). If a later goal gives
`econ run` a way to turn the debug checks off, that refusal reaches the verb through the same catch, with no
new code.

## A22 (T8, 2026-12-12): A picture names its store on the command line and picks its column with an option

**Question:** criterion 1 says the command line gives "a grid store and column". The query grammar has no
shape for a column of a store (`StateQueryShape` is store, row, field, entity or series), so how do the two
reach the verb?

**Options:**
- (a) the positional query is the store (`engine:autosave-grid`) and a new `--column <index>` option picks the
  column, 0 where it is not given. Uses the grammar as it stands; `--image`'s argument is the file, which is
  the one thing nothing else on the command line can be. goal.md's own hand check (*How the owner will check
  it*) passes the store alone, so the default has to be a column, and the first is the only one every grid
  store has.
- (b) a new `store/column` shape in the grammar, e.g. `engine:autosave-grid#0`. A column index is not a name,
  so it would be the first part of a query that is not one; the shape would then have to be refused by every
  other reader of a query (live answers, snapshot answers, watches, scenario claims), each with its own
  message, for one verb's sake.
- (c) `--image <file> <column>`, two arguments to one option. No other option in this CLI takes two, and a
  missing second argument reads as the next option.

**Chosen:** (a). A row query with `--image`, `--image` with no query at all, and `--column` without `--image`
are all usage errors (exit 2) saying what a picture is of; the four refusals of a picture the snapshot cannot
give (no such store, not a table store, no grid shape, a column that is missing or of a kind nothing draws)
exit 1, the code a query naming nothing the snapshot holds already uses (A16).

**To change it later:** the two option entries in `Verbs.cs`, the `--image`/`--column` cases and
`WhyItIsNoPicture` in `InspectOptions`, and the usage-error tests in `InspectImageTests`. The grammar itself
is untouched, so (b) stays open.

## Q23 (T9, 2026-12-12): Answering from a saved game is slower than the limit, so what gives?

**Decision:** Should a question about a saved game fetch only the part it asks for, or should the limit rise?
**Why it matters:** One question about a saved game takes about an eighth of a second now, and one in twenty
takes a third of one. Its speed check fails, so every speed run reports a failure until this is settled.
**Choices:**
- **Fetch only the part asked for** (recommended): more work to build, and afterwards an answer comes back in
  a few thousandths of a second, well inside the limit you set, with no stutter.
- **Raise the limit for saved games only**: nothing more to build, and a question about a saved game stays at
  about an eighth of a second, with one in twenty taking three times that.
- **Leave it failing**: nothing to build and no limit moved, but every speed run reports this failure, so a
  real slowdown here later would be lost among it.
**Recommendation:** The whole saved game is unpacked to answer one twenty-row question, which is also what
makes it stutter. Fetching only the part asked for is the way out the goal itself names, and it needs no
limit moved.

**Question:** `engine:snapshot-query`'s median is over the goal's 100 ms query budget in three of five quiet
Release runs on the owner's PC, and its slowest query is over it in all five. Does the query get a chunk-wise
read of the snapshot (a new task), does the budget for a snapshot query rise, or does the scenario stay in
the suite failing?

**Context:** Five `econ bench engine --record --json` runs on a quiet PC (`AMD Ryzen 9 9950X3D`, x64, Release,
processors 16-31), 5 warm-up and 21 measured queries each
(`src/Economicon.Cli/EngineSuite.SnapshotQuery.cs:25`):

| run | median | 99th percentile = maximum | hitches |
|-----|--------|---------------------------|---------|
| 1 | 122.6 ms | 318.0 ms | 21 |
| 2 | 95.5 ms | 105.4 ms | 2 |
| 3 | 94.8 ms | 111.0 ms | 2 |
| 4 | 123.9 ms | 173.7 ms | 20 |
| 5 | 125.4 ms | 342.3 ms | 21 |

Every query reads all 7,458,384 bytes of the snapshot and allocates 134.6 MB (2,827,240,000 bytes over 21
queries), which is the whole saved state decompressed to answer a page of 20 rows of 1,000,000. The hitches
are that allocation's collections: the two runs with 2 hitches are the two whose median is under budget. T5
measured the same query standalone at 71-92 ms (progress.md, T5), so a suite process - whose heap the earlier
scenarios have already grown - is the slower half of the spread, and the budget is not met either way.
The budget's shape is not the cause: all three of its numbers are 100 ms
(`src/Economicon.Cli/EngineSuite.QueriesAndWatches.cs:19`), and a median-only budget would still fail in runs
1, 4 and 5.

T5's standalone test of the same query,
`SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`,
also misses the 100 ms ceiling on every CI runner, by far more than on the owner's PC: 360.4 ms on
windows-latest, 603.0 ms on macos-latest, 808.2 ms on ubuntu-latest (run 49011170404). So the branch's
full check is red on this budget on all three platforms, not only in the bench suite, and a budget raised
to fit the owner's PC would still not fit CI.

**Options:**
- (a) **A chunk-wise read**, a new task: read the chunks the page needs rather than the whole file. The format
  is already chunked with an index (`src/Economicon.Persistence/SnapshotChunks.cs`,
  `SnapshotChunkReader.cs`), and `SavedWorldStateJson.Write` takes a `SavedWorld` the reader has already read
  whole, so the work is a bounded read of one store's chunks plus the page off it. A page of 20 rows of a
  four-column grid is some hundreds of bytes of state, so the read would be thousandths of the 7.5 MB and the
  134.6 MB of allocation would go with it, taking the hitches with it. Keeps the 100 ms budget the goal
  states, and makes `econ inspect --from` on a save cheap for every later goal.
- (b) **Raise the snapshot query's budget**, e.g. median 150 ms and 400 ms for the slowest. Nothing to build.
  The owner's to decide (goal.md, *Owner decides*: "loosening any budget, provisional or not"), and it fixes
  the ceiling above a cost that is 1,000 times what the page needs, so a later chunk-wise read would have no
  check holding it to account.
- (c) **Leave the scenario failing.** `econ bench engine` exits 1 for as long as it stands, which hides any
  other scenario's failure in a run; the nightly A/B job is unaffected, because budgets do not fail there
  (`src/Economicon.Cli/ComparisonReport.cs:141`).

**Answer:** (a), decided by the orchestrator on 2026-12-12 under the owner's standing order to take the recommended option on technical questions. Build the chunk-wise read as part of T9: read only the chunks the requested page needs (one store's chunks via the existing index in `SnapshotChunks`/`SnapshotChunkReader`), test-first, so `engine:snapshot-query` and `SnapshotQueryCostTests` meet the goal's unchanged 100 ms budget on this PC and on CI. No budget, tolerance or baseline is loosened; if the measured result after the chunk-wise read still misses 100 ms, park it again as a new question with the numbers.

## A24 (T9, 2026-12-12): A query scenario is allowed the bytes it was measured at, not the zero a tick gets

**Question:** the zero-byte rule is for a tick of a world, and a query is not one: `WorldStateJson.Write` makes
its own `Utf8JsonWriter` per call and the public query API takes no writer, so a query cannot reuse one. Does a
query scenario fail the zero-byte rule, get an allowance, or get `MayAllocate`?

**Options:**
- (a) `BytesAllowedPerTick` set to the measured cost rounded up to the next kibibyte, as field-image's
  allowance already is. The live query measured 5,376 bytes a query in Release and 5,408 in Debug, so the
  allowance is 6 KiB (`EngineSuite.LiveQuery.cs`): a query that allocated anything else fails here instead of
  being read as normal, and the number in the file says what the path costs today.
- (b) `MayAllocate = true`, which turns the check off. Nothing to measure and nothing kept honest: a query that
  grew ten times its allocation would pass. The snapshot query needs it anyway, because reading a 7.5 MB
  snapshot whole allocates 134.6 MB a query and no fixed allowance is meaningful for a cost the question Q23
  is about; its scenario says so in a comment.
- (c) hold the query to zero bytes. It cannot pass without a public API that takes a caller's writer, which is
  not in this goal.

**Chosen:** (a) for the live query, (b) for the snapshot query while Q23 is open. The live query's allowance is
a real check: it caught the query's own 5,376 bytes during the task, which is why the number is measured in
both configurations rather than guessed.

**To change it later:** one constant in `EngineSuite.LiveQuery.cs` and the test that asserts it
(`Scenarios_TheEnginesSuite_AllowTheImageAndTheQueryTheBytesTheyWereMeasuredAt`). If Q23's chunk-wise read
lands, the snapshot query's allocation drops to a page's worth and it can take a measured allowance too.

## A25 (T9, 2026-12-12): The watch overhead is two scenarios in one run, the watched one judged against the other

**Question:** criterion 2 asks for the core load with one watch and with none, in the same run, failing when the
watched median is more than 5 per cent above the other. One scenario timing both halves itself, or two
scenarios compared by the suite?

**Options:**
- (a) two scenarios, `engine:watch-load-no-watch` and `engine:watch-load`, the watched one carrying
  `AddedCostLimit(WatchLoadNoWatchName, PercentOfItsMedian: 5)`. The suite's added-cost mechanism already does
  exactly this judging (it is how `engine:publish-load` is held against its own base), reports
  `addedCost` in `--json` with the allowance beside it, and gives each half its own baseline, so a drift in
  either half is visible on its own.
- (b) one scenario that runs 1,001 watched and 1,001 unwatched ticks and compares them inside itself. A new
  comparison path beside the one the suite has, nothing in `--json` to read, and one baseline covering two
  different worlds.

**Chosen:** (a). Both halves run the core load's own world builder at the same size with the debug-run checks
on (`ACoreLoadWorldFilledToSize` gained a `checksStoreAccess` parameter, since a watch is refused without
them), so the only difference between them is the one watch.

**To change it later:** the pair comes from `WatchLoadPair()` in `EngineSuite.WatchLoad.cs`; the limit is one
field. The two baselines in `benchmarks/baselines.jsonl` would be replaced by one.

## Q26 (T9, 2026-12-12): Fast page reads from a saved game cost a little memory churn per save

**Decision:** Make saved games open one page fast, at the cost of a little more memory churn per save as worlds grow?

**Why it matters:** Reading one page out of a saved game costs a tenth of a second here and close to a second on the machines that check every change, and it gets worse on bigger worlds.

**Choices:**
- **Pack saves in independent pieces** (recommended): a page opens in about a thousandth of a second on any world, and saves stay the same size. Saving churns a little memory, more on bigger worlds.
- **Let the page read stay slow**: nothing to build. A page keeps costing a tenth of a second here, close to a second on the checking machines, and grows with the world.
- **Fewer, bigger pieces**: memory churn while saving stays flat, but a page read still grows with the world and is already slow on the checking machines.
- **Keep the biggest tables uncompressed**: a page opens instantly; saved games get about five times bigger.

**Recommendation:** Cheap page reads are what make looking inside a saved game usable in every later goal. The memory churn is small, happens only while a save is written, and never touches the game's own pace.

**Question:** reading a page of one store out of a snapshot needs that store's bytes without decompressing the
whole save. `SnapshotChunkWriter` drives one `BrotliEncoder` across every chunk with only `Flush()` between
them, so a mid-stream chunk cannot be decoded on its own; making chunks independent needs one encoder per
chunk, whose 32 bytes per chunk per save reverses m2-snapshots' A3 and the test that guards it. Which way?

**Context:**

Q23 chose "read only the chunks the page needs (one store's chunks via the existing index)" on the premise
that the chunked format already allows it. Three throwaway harnesses this session show it does not, and what
each alternative costs. Scenario throughout: `autosave-load`'s snapshot, 7,458,384 bytes on disk,
36,524,845 bytes of state in 140 chunks of 256 KiB, Release, AMD Ryzen 9 9950X3D, processors 16-31.

| Measurement | Number |
|---|---|
| `SavedWorld.ReadFrom`, warm | 70.4 to 71.0 ms |
| of which Brotli decompression | 59.5 to 59.9 ms |
| of which chunk hashing | 0.6 ms |
| restore into a world plus the JSON of the page | 5.2 to 6.9 ms |
| decoding chunk 3 or chunk 50 on its own | `InvalidData`, 0 of 50,585 bytes taken |

So the page itself is ~6 ms and the decompression of 36 MB it does not need is ~60 ms, and the existing index
cannot skip it: `SnapshotChunkWriter` (`src/Economicon.Persistence/SnapshotChunks.cs`) finishes no chunk, it
flushes, so every chunk depends on the stream before it.

Independently compressed chunks, same state, same quality 1 and window 22:

| Chunk size | Chunks | Save bytes | Compress | Managed bytes per save | One chunk back |
|---|---|---|---|---|---|
| one stream, 256 KiB (today) | 140 | 7,456,123 | 84 ms | 256 | not possible |
| independent 64 KiB | 558 | 7,475,275 | 86 ms | 17,856 | 0.102 ms |
| independent 256 KiB | 140 | 7,456,125 | 105 ms | 4,480 | 0.407 ms |
| independent 1 MiB | 35 | 7,460,153 | 103 ms | 1,120 | 1.781 ms |
| independent 4 MiB | 9 | 7,454,800 | 98 ms | 288 | 7.541 ms |

At 256 KiB independence costs **+2 bytes on 7.46 MB** and +25 % compression time (on the background worker,
and no baseline measures compression). The 32 bytes per chunk is irreducible: a finished `BrotliEncoder`
returns `InvalidData` when handed the next chunk, and a `BrotliDecoder` reused across two independently
compressed chunks returns `Done` with the wrong bytes, so each chunk needs its own instance (140 encoders
4,480 B, 140 decoders 4,480 B, 32 B each).

That is what makes it the owner's: `tests/Economicon.Cli.Tests/AutosaveLoadAllocationTests.cs:50` asserts a
world 16 times the size allocates no more per save, and its comment names this exact change as the bug it
catches, citing m2-snapshots' A3; m2-snapshots' goal.md asks for "background allocation per save reported and
not growing with world size". Rewriting that test is loosening a check to get green.

The budget as it stands is missed on this PC as well as on CI. Five quiet Release runs of
`engine:snapshot-query`: medians 122.6 / 95.5 / 94.8 / 123.9 / 125.4 ms, slowest 318.0 / 105.4 / 111.0 /
173.7 / 342.3 ms against a 100 ms ceiling on all three numbers; `SnapshotQueryCostTests` measured 360.4 ms on
windows-latest, 603.0 ms on macos-latest and 808.2 ms on ubuntu-latest (run 49011170404).

**Options:**

- (a) **Independently compressed chunks**, snapshot form version 1 to 2, plus a seam that restores one store
  from its own chunks (`TableStore.ReadBytes` refuses anything but the store's whole form today, and
  `SavedWorldStateJson.Write` restores the whole world). A page read becomes one or two chunks: 0.4 ms here,
  and under 15 ms even at the 36x slower rate CI showed, on a world of any size. Saves grow by 2 bytes,
  compression goes 84 to 105 ms on the background worker, and each save allocates 32 bytes per chunk
  (4,480 B here, ~72 KB for a world 16 times this one). That last number is what reverses A3 and needs
  `AutosaveLoadAllocationTests.cs:50` rewritten to assert a per-chunk bound instead of a flat one.
- (b) **Leave the format and raise the snapshot query's budget** to fit the whole-file read: 150 ms median
  would hold here but not on CI, where fitting ubuntu-latest needs roughly 900 ms. Nothing to build, and
  nothing afterwards holding a page read to anything near what a page costs.
- (c) **A fixed number of independent pieces per store** instead of per chunk: allocation per save stays flat
  (32 B times stores times pieces), but a piece grows with the world. With 16 pieces the large store's piece
  is 2 MB today: ~3.3 ms here and ~44 ms at CI's rate (arithmetic off the two measured rates, not a run), so
  it passes now and fails on a world four times this one. It also leaves the page-read cost proportional to
  the world, which is the thing the goal's budget exists to stop.
- (d) **Write large stores uncompressed.** A page read is a seek and a copy, sub-millisecond, with no
  allocation change at all; this save would go from 7.5 MB to about 36.5 MB, ~4.9x, and so would every
  autosave the owner keeps.

**Answer:** (a), by the owner on 2026-12-14. Independently compressed chunks (snapshot form version 2) plus the seam that restores one store from its own chunks, so a page read touches one or two chunks. The owner accepts the per-save background allocation of 32 bytes per chunk: m2-snapshots' A3 ('per-save allocation flat') is reversed for this, and `AutosaveLoadAllocationTests.cs:50` is rewritten to assert a per-chunk bound (allocation per save no more than a fixed amount plus 32 bytes per chunk) instead of a flat one, still failing on any other growth. No other budget moves: the 100 ms query budget stays, and the sim thread and tick workers stay at 0 bytes. Build it inside T9.

## A27 (T9, 2026-12-15): The pieces a saved game is stored in stay the size they already were

**Question:** Now that every chunk of a snapshot is compressed on its own, the chunk size sets both what a
page read costs and what a save allocates. Should it change from the 256 KiB it has been since m2-snapshots
(`ReplayFormat.SnapshotChunkSizeBytes`)?

**Options:**
- *256 KiB, unchanged.* 140 chunks on the autosave world's 36.5 MB of state: one chunk back in 0.407 ms,
  4,480 bytes a save (32 B a chunk), and a measured page read of 3.8 ms against the 100 ms budget. No format
  churn beyond the version bump the owner already approved.
- *64 KiB.* One chunk back in 0.102 ms, but 558 chunks and 17,856 bytes a save, and the save grows 7,456,125
  to 7,475,275 bytes because each chunk compresses with less context.
- *1 MiB.* 1,120 bytes a save, but one chunk back in 1.781 ms and growing with any world whose stores are
  larger, which is the trap the park entry's "fixed number of pieces" option fell into.

(The measurements are the 2026-12-12 harnesses', in that entry's table.)

**Chosen:** 256 KiB, unchanged. The page read is already 25 times inside its budget at this size, so a smaller
chunk buys speed nothing needs at four times the per-save allocation the owner accepted; a larger one saves
allocation the owner has already said he will pay and makes the page read grow with the world. Leaving it
alone also keeps the format change to what Q26 approved.

**To change it later:** one constant, and re-recording the two snapshot goldens plus the
`engine:snapshot-query` and `engine:autosave-load` baselines. No reader or writer code depends on the number.
