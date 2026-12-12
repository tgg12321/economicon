# Progress

## 2026-12-12 - Planned 10 tasks

`work/m2-queries-watches/goal.md` (approved, size feature, parent `m2-commands-persistence`) planned into ten
tasks in `plan.json`, with its eight *Done when* items copied verbatim as the outcomes.

**Why ten and not eight.** goal.md's *Risks and unknowns* ends with *Context size*: "Plan the query form, live
queries, watches, snapshot queries, `inspect`, `--image` and the budgets as separate tasks." That is seven
pieces before the budget runs on the owner's PC and before the mod proof, which the sibling goals
(`m2-field-images` T9, `m2-snapshots` T9) each kept as their own session because they end in by-hand CLI runs
and a game-repo gate. Live queries also split in two along the shape of the thing queried (a table store's
rows in T2, an entity and a metric series in T3), because one session cannot both build the paging machinery
with its 1,000,000-row test and add the entity and series answers with their refusals inside five criteria.
Ten is the skill's ceiling.

**Order and risk.** The three things goal.md flags as risky are each proved inside the first task that needs
the answer, as the planning skill asks:

- *The snapshot query budget* (a ~36 MB compressed `autosave-load` snapshot against 100 ms) - T5's first
  criterion is the decision record for how a snapshot query learns each store's columns and grid shape, priced
  against that budget, and its last is the measured time plus how much of the file was read. `SavedWorld.ReadFrom`
  reads every chunk into one array today, so T5 is where that either changes or is shown to be fast enough.
- *Attributing a change to a system* - T4's first criterion is the detection decision record with the
  measurements for the 5 % tick budget and the off path.
- *The selector is used by committed scenarios* - T1 proves every committed scenario file still reports the
  same thing, in the task that changes the grammar.
- *Byte-equal JSON live and from a snapshot* - T2 fixes one printer shared with the scenario report and the
  culture equality; T5 then has one test comparing the two JSONs for a table store, an entity and a grid store.

**Files the owner lets this goal change** (goal.md, *Owner files this goal may change*), and where:

- `src/**/PublicAPI.*.txt` - T1 (the query form), and each later task that adds public surface.
- `benchmarks/baselines.jsonl` - T9 only, first baselines for the new scenarios; no existing baseline is
  re-recorded (that is the owner's).
- `.verified.*` goldens - T1, T6, T7, T8 (the `econ help --json` listing) and T6 (the snapshot summary JSON).
- `.github/workflows/nightly.yml` - T9, **only if** needed: the nightly bench job runs
  `econ bench engine --against "$AGAINST" --json` over the whole suite, so a scenario added to `EngineSuite`
  should join it with no file changed. T9 states that evidence rather than assuming it.

No task needs a process file. Six open technical choices are recorded as assumptions A1-A6 in `questions.md`;
none reaches the *Stop for the owner* bar, so no task starts blocked.

### Follow-ups (not tasks)

- `EngineSuite.Scenarios()` is already near the length the build's complexity rule allows; T9 will likely have
  to split it, which is inside T9 rather than a task of its own.

## 2026-12-12 - T1: the query form replaces the selector

`Economicon.Core` now holds `StateQuery`, one public form that names a store, a row, a field of a row, an
entity, a field of an entity's component, and a metric series. `src/Economicon.Cli/StateSelector.cs` is
deleted and the CLI reads every scenario claim through the new form; the form is documented in
`docs/formats/state-query.md` and listed by `econ help` and `econ help --json`.

**What changed**

- `src/Economicon.Core/StateQuery.cs`, `StateQueryShape.cs`: the parser, the five shapes, seven form
  templates in `StateQuery.Forms`, and the refusal messages. Parsing is the only way to make one (private
  constructor), so a `StateQuery` that exists is well formed, and `ToString()` rebuilds its source text.
- `src/Economicon.Cli/`: `ScenarioFile`, `ScenarioAssertion`, `ScenarioAssertions`, `JudgedAssertion`,
  `FailedClaim`, `RunCommand`, `RunReport` moved from `StateSelector` to `StateQuery`. A claim must still name
  one field, so `ScenarioFile.AQuery` refuses the wider shapes when the file is read. `report.json` keeps its
  `select` key, so the reports are byte-identical.
- The even-reuse refusal in `ScenarioAssertions.OfAComponent` is gone because the parser refuses `0#0` before
  a claim is built; its wording and its test moved to the form.
- `src/Economicon.Cli/StateQueryForms.cs` + `HelpReport`: a `stateQuery` entry with the seven forms and where
  they are documented.
- Docs: `docs/formats/state-query.md` (new), and `docs/formats/scenario-file.md`'s selector section now points
  at it.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: green in 38.9s (build 18.7s, fast tests 18.5s, guard scan 1.7s).
- `StateQueryTests` (41 tests): a shape test and a `ToString` round-trip per shape, the round-trip under the
  culture-neutral, `en-US` and `tr-TR` cultures, a 19-case refusal table (criterion 3's seven kinds of mistake
  among them), and `Forms_AreTheShapesTheFormHas`.
- `CommittedScenarioTests` (criterion 4's test over all of them): every committed scenario file's claims parse
  to the `Field` shape and read back as the exact text committed in the file, so no report's `select` can
  change; `TheCommittedScenarios_AreTheOnesTheEngineAndTheTestModShip` fails if a scenario is added without
  joining the sweep. The six existing per-scenario run tests still pin each report.
- `RunCommandTests`: three new refusal cases (`diag:widgets`, `0#1`, `metric/engine:tick-count`) exit 2 naming
  `assertions[0].select` and "more than one value".
- `HelpCommandTests`: `Help_WithJson_ListsEveryFormAStateQueryTakesAndWhereTheyAreDocumented` and
  `Help_WithoutJson_PrintsEveryFormAStateQueryTakes` (red first, then green).

**Looked at through the CLI** (criterion 5 and the visibility rule):

- `econ help` prints the seven forms under "State query forms, described in docs/formats/state-query.md"; and
  `econ help --json` ends with
  `"stateQuery":{"forms":["pack:name","pack:name/row","pack:name/row/field","slot#reuse","pack:name/slot#reuse","pack:name/slot#reuse/field","metric/pack:name"],"documented":"docs/formats/state-query.md"}`.
- `econ run scenarios/turn-order.json`: `Ran 'engine:turn-order': 6 of 6 ticks of 1 systems, seed 1. Pass.`,
  and its `report.json` claims still carry `engine:turn-order-trail/0/0` and the same expected and actual
  values as before.
- Two scratch scenario files, to read the refusals as a user sees them:
  `metric/engine:tick-count` gives "which names more than one value, and a claim names one field of one row,
  'pack:name/row/field', or of one entity's component, 'pack:name/slot#reuse/field'"; `diag:widgets/0#0/0`
  gives "its entity '0#0' can never be alive in any world: a live entity's reuse counter is odd, and 0 is
  even".

**Notes for review**

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: the goal's public query form (`StateQuery`,
  `StateQueryShape` and their members) is engine API, which goal.md lists as a file this goal may change.

### Decision: how a query names a piece of state (T1, 2026-12-12)

**Question:** The selector was a fixed three parts, `pack:name/row/field`. The form now has to name six things
(a store, a row, a field of a row, an entity, a field of an entity, a metric series), stay readable in a
committed scenario file, keep every committed selector text meaning what it means today, and have room for
ranges and lists later. What grammar?

**Options:**

- *A path of `/`-separated segments, with the kind read from the shape of each segment* (chosen). RFC 9535
  describes JSONPath the same way: a query is "a root identifier (`$`), which stands for a nodelist that
  contains the root node of the query argument, followed by a possibly empty sequence of segments" (§2.1.1),
  with "two kinds of segments: child segments and descendant segments" (§2.5), and a child segment is
  `bracketed-selection / ("." (wildcard-selector / member-name-shorthand))` (§2.5.1.1). The costly parts of
  JSONPath for this project are the parts this form does not need yet: its `selector` alternative is
  `name-selector / wildcard-selector / slice-selector / index-selector / filter-selector` (§2.3), and a filter
  needs an expression language. Two of its properties are worth copying: "There is precisely one Normalized
  Path identifying any particular node in a value" (§2.7), which is what lets a query be read back as the text
  it was written in; and "A JSONPath implementation MUST raise an error for any query that is not well-formed
  and valid" (§2.1), which is the opposite of its own out-of-range rule, where "Nothing is selected, and it is
  not an error, if the index lies outside the range of the array" (§2.3.3.2). This project wants the error:
  a scenario claim naming a row the store does not have is a bug in the file, not an empty result.
- *An opaque handle a caller asks for and then reads, as a debugger does.* The Debug Adapter Protocol names
  state this way: "An object reference is an integer in the open interval (0, 2³¹) assigned to objects by the
  debug adapter"; "To simplify the management of object references in debug adapters, their lifetime is
  limited to the current suspended state"; "Once execution resumes, object references become invalid and DAP
  clients must not use them"; "When execution is paused again, object references no longer refer to the same
  objects." That is a good fit for a live debugger, and it is why DAP can page a variable list cheaply
  (`supportsVariablePaging`, "Client supports the paging of variables"). It cannot work here: a scenario file
  is committed to git and must name the same state in every later run, on every machine, and `econ inspect`
  must name state in a snapshot read from disk months later. A handle has no meaning outside the session that
  issued it.
- *A typed prefix per kind, `store:`, `metric:`, `entity:`.* Rejected on a hard constraint of the existing
  IDs: a metric series is named `pack:name` exactly as a store is (`MetricSampler.CreateSeries` enforces
  `NamespacedId`), so a second colon-separated kind word would make `metric:engine:tick-count` ambiguous
  against a pack named `metric`. JSONPath has no typed prefix either; it has one root identifier and reads the
  kind from the segment.

**Sources:** RFC 9535, JSONPath: Query Expressions for JSON, https://www.rfc-editor.org/rfc/rfc9535.html
(§2.1, §2.1.1, §2.3, §2.3.3.2, §2.5, §2.5.1.1, §2.7); Debug Adapter Protocol specification,
https://microsoft.github.io/debug-adapter-protocol/ (object references and their lifetime, `variables` request
paging). In the repo: `NamespacedId` (one colon, lowercase letters, digits, `_`, `-`, `.`, so neither `/` nor
`#` can appear in an ID), `EntityId.Form` (`slot#reuse`), `MetricSampler.CreateSeries`, and the six committed
scenario files, every one of whose `select` texts is `pack:name/row/field`.

**Chosen:** `/`-separated segments, at most three, the kind read from the shape of the segments:
`pack:name`, `pack:name/row`, `pack:name/row/field`, `slot#reuse`, `pack:name/slot#reuse`,
`pack:name/slot#reuse/field`, `metric/pack:name`. It fits this project because the grammar is unambiguous by
construction (`/` and `#` can never appear inside a `pack:name`, and `#` appears only inside an entity ID), it
keeps every committed selector text meaning exactly what it meant (a bare first `pack:name` segment is still a
store, as the committed files need), a mod names its own store with no engine change, parsing is
culture-invariant integer and ID parsing with no allocation beyond the refusal message, and every shape has
exactly one text, so a query read back is the text it was written in. `metric` is a colon-free kind word
rather than a `metric:` prefix because a colon would collide with `pack:name`. Ranges and lists grow inside a
segment later (`pack:name/0-9/field`), which is where JSONPath puts them too.

**To change it later:** the parser, `docs/formats/state-query.md`, the help entry and the parser's tests are
one file each; what is expensive is any change that alters what an existing text means, because the committed
scenario files and every scenario a game repo has written would have to be rewritten. Adding a shape is cheap;
redefining one is not.

### Follow-up (not a task)

- `Run_WithAGpuDriverSdlDoesNotHave_ExitsThree_SayingSoAndNamingTheDriver` (from `m4-platform-input`) took
  3.2 s once under load and failed the fast gate's 3 s rule, then passed on the next run with nothing changed.
  It is a fast test whose time depends on how busy the PC is, which the owner's own machine always is. Worth
  moving to the slow tier or making it not start a real SDL subsystem.
- `econ help` has no `.verified.*` golden; `HelpCommandTests` is the committed expectation for both the plain
  and the JSON listing, so criterion 5's "golden for that listing updated" is met by those two tests rather
  than by a golden file.

## 2026-12-12 - T2: a live query answered as bounded JSON

`WorldStateJson.Write(world, query, page, output)` in `Economicon.Sim` answers the three table-store shapes
of a `StateQuery` on a running world: a page of rows, one row, one field. Four new public values in
`Economicon.Core` carry it: `StoredValue` and `StoredValueKind` (the one printer), `StateLimits` (the host's
default page size and read limit) and `StatePage` (where a page starts and how many rows it may hold).
`src/Economicon.Cli/AssertedValue.cs` now prints a scenario claim through `StoredValue`, so the report and a
query answer cannot print the same value differently.

**Evidence:** fast gate GREEN; `WorldStateJsonTests` 22 tests, `StoredValueTests` 15, `StatePageTests` 12.
The million-row page: `Write_AStoreOfAMillionRows_GivesOneDefaultPageAndTheTotalInsideTheBudget` on the
owner's PC in Release, a 1,000,000-row by 4-column store, default page of 20 after one warm-up call:
**0.025 ms against the 100 ms budget**, the whole test 94 ms. It stays in the fast tier: no `[Category("Slow")]`
is needed, because a page is bounded work and only building the store costs anything.

**Looked at:** `econ run scenarios/turn-order.json` after the printer swap - its `report.json` prints every
claim's `actual` through the shared printer and the scenario passes, so the report path is unchanged. The
query answer itself is pinned byte for byte in the tests (`TheFirstPage`, the row and field cases); `econ
inspect`, which prints it from the CLI, is T6.

**Notes for review (reasons):**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares the new public values (`StoredValue`,
  `StoredValueKind`, `StateLimits`, `StatePage`), which the task adds.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `WorldStateJson.Write`, the task's public call.
- `tests/Economicon.Sim.Tests/Economicon.Sim.Tests.csproj`: `PredefinedCulturesOnly=false` and a `Compile`
  link to `tests/Economicon.Core.Tests/WhileTheCultureIs.cs`, so the culture-equality test can make an
  `en-US` and a `tr-TR` culture under invariant globalization. `Economicon.Cli.Tests` and
  `Economicon.Content.Tests` already share that file the same way.

**Transitional:** an entity or a metric-series query is refused here naming the query. T3 answers both. The
branch ships as one pull request, so no released API carries the refusal.

### Decision: where the live answer lives and what its JSON holds (T2, 2026-12-12)

**Question:** which project answers a live query, and what does the JSON object carry?

**Options:** (a) answer it in `Economicon.Cli`, where `ScenarioAssertions` already reads a store by query:
nothing new is public, but a host, a watch and the snapshot answer (T5) could not use it, and the CLI is not
where the engine's API lives. (b) A public call in `Economicon.Sim` beside `GridStoreImage`, written with
`Utf8JsonWriter` and no reflection as `FieldImageJson` is (`src/Economicon.Sim/GridStoreImage.cs`,
`src/Economicon.Core/FieldImageJson.cs:51-96`): the control API, `econ inspect` and a watch all call the one
answer. For the JSON itself: a row as an array of values with one `columns` list for the page, or an object
per row repeating the column names. The arrays are what a million-row store can afford and what the paging
fields already describe; the names are in `columns` once.

**Sources:** the repo's own precedents, read this session: `src/Economicon.Core/FieldImageJson.cs` (validate
everything, then one `Utf8JsonWriter`, numbers written as raw digits for `Fixed64`),
`src/Economicon.Sim/TableStore.cs:126-129` (a column holds exactly `long`, `Fixed64` or `ContentRef`),
`src/Economicon.Sim/World.cs:155-180` (stores by ID and in ordinal order) and
`src/Economicon.Cli/ScenarioAssertions.cs:143-145` (how a claim read a value before this). The measurement
above is the evidence for the shape: 0.025 ms for a default page of a million-row store.

**Chosen:** (b), in `Economicon.Sim`, rows as arrays with `columns`, `total`, `from`, `rows` and `next`.
`next` is the row number the next page starts at and is `null` when the page reached the end of the store, so
a reader walks a store by following it and needs no cursor of its own.

### Follow-up (not a task)

- A scenario claim about a `ContentRef` column still prints as a fixed-point fraction:
  `src/Economicon.Cli/ScenarioAssertions.cs:143-145` maps a column that is not `long` to `ExactFraction`.
  Nothing committed claims a `ContentRef` value, so no test fails today. T3 touches that code and should map
  the third kind through `StoredValueKind` too.

## 2026-12-12 - T3: an entity, a metric series, and a refusal for what a world has not got

`WorldStateJson.Write` now answers the two shapes T2 left refused, and every refusal a query can earn comes
from one place.

- `src/Economicon.Sim/WorldState.cs` (new, public `WhatAnswers`): which store answers a query, and in plain
  words why none does. The CLI's claim pipeline (`ScenarioAssertions.Resolved`) had those three messages; they
  moved here, so a claim, a state answer and (T4) a watch refuse a query in the same words. The list of what
  the world does have is bounded by the caller's page size (`NamesOnAPage`), as the visibility rule asks.
- An entity answers in the `entity` shape: `total`, `from`, `components` and `next`, each component an object
  with its `pack:name`, its `columns` and its `values`. One component of one entity answers the same way
  without paging, and one field of it as `field`, `type`, `value`.
- A metric series answers `samples`, each `{"tick":...,"value":...}`, with the same `total`, `from` and `next`.
- `src/Economicon.Sim/StoredFields.cs` (new): the kind of a column or a field, and the value read out. Split
  out of `WorldStateJson.cs`, which the guard scan failed at 448 lines (limit 400). `WorldStateJson.cs` is now
  373 lines and holds only the writing.
- `Component.Holds` (internal): whether an entity is alive and its archetype has the component, so "nothing
  holds this entity" is told apart from "its field is zero".
- `StoredValue.OfAnEntity` with `StoredValueKind.EntityReference`, printed as the JSON string `"slot#reuse"`:
  a component field may hold an entity ID, and T2's printer had no kind for it.

**Evidence.** `scripts/check.ps1` GREEN in 32.1s (build 10.2s, tests (fast) 20.0s, guard scan 1.9s).
`WorldStateJsonTests` 44 tests, 567 ms: `Write_AnEntity_WritesEveryComponentItIsInWithItsFields`,
`Write_ACallersOwnLimitOnAnEntity_WritesThatManyComponentsAndTheOneToAskNextFor`,
`Write_AMetricSeries_WritesItsSamplesWithTheTicksTheyAreOf`,
`Write_AFieldOfAnEntitysComponent_WritesTheOneValueAndTheKindItIs` (four cases, one of them the `EntityId`
field printing as `"0#1"`), the refusals one per kind
(`Write_AnEntityTheWorldDoesNotHave_IsRefusedNamingItAndHowManyAreAlive`,
`Write_AnEntityThatIsNotInTheComponentNamed_IsRefusedNamingBoth`,
`Write_AMetricSeriesTheWorldDoesNotHave_IsRefusedNamingItAndTheOnesItHas`,
`Write_APageStartingPastTheLastSample_IsRefusedNamingIt`), the wrong-shape ones
(`Write_ARowOfAnEntityComponent_IsRefusedSayingItIsAComponent`,
`Write_AnEntityOfATableStore_IsRefusedSayingItIsATableStore`,
`Write_ARowOrAnEntityOfTheWorldsStoreOfEntityIds_IsRefusedSayingItIsNeitherKind` in two cases) and the culture
pairs `Write_AnEntity_WritesTheSameBytesWhateverTheCulture` and
`Write_AMetricSeries_WritesTheSameBytesWhateverTheCulture` (invariant, `en-US`, `tr-TR`).
Acceptance 4's fourth kind, an entity whose reuse counter can never be alive, is refused before a world is
reached and is already tested in `tests/Economicon.Core.Tests/StateQueryTests.cs`
(`ReasonItIsNotAQuery_OfAnEntityThatCanNeverBeAlive_SaysWhy` and its lone-entity case); no new test for it.
`Economicon.Cli.Tests`: `ScenarioAssertionTests` 21 passed, `EntitySelectorTests` 17 passed.

**Looked at.** `econ run` on two scenario files written for this (in `tmp/`): a claim on a store the world has
not got prints "the world has no store 'engine:nothing'. It has: engine:entity-ids,
engine:turn-order-trail.", and one on the world's own store of entity IDs prints "store 'engine:entity-ids'
is neither a table store nor an entity component, so it has no row and no entity to name." Both are now the
engine's words, printed by the CLI. `econ run scenarios/turn-order.json` still reports "Pass." `econ
inspect`, which prints an answer itself, is T6.

**Notes for review (reasons):**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `StoredValue.OfAnEntity` and
  `StoredValueKind.EntityReference`, the kind a component field needs.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `WorldState` and `WorldState.WhatAnswers`, the one
  answer to "what reads this state".
- `tests/Economicon.Sim.Tests/WorldStateJsonTests.cs`: `Write_AStoreThatHoldsNoRowsAndColumns_IsRefusedNamingIt`
  renamed to `Write_EveryRowOfAStoreThatIsAnEntityComponent_IsRefusedSayingWhichKindItIs` and
  `Write_AQueryThatIsNotAboutATablesRows_IsRefusedNamingIt` removed: both pinned T2's transitional refusal of
  a component or an entity query, which this task answers instead. The behavior each covered is now covered by
  the wrong-shape tests above.

### Decision: what a whole-entity answer holds and in which order (T3, 2026-12-12)

**Question:** an entity is not one store. What does an answer about an entity hold, in which order, and how is
it bounded?

**Options:** (a) one object per component keyed by its `pack:name`, which reads well but makes the answer a map
whose keys are content IDs, so a reader cannot page it and no two answers have the same shape. (b) An array of
component objects, each with `store`, `columns` and `values`, paged by component with `total`, `from` and
`next` exactly as a table store's rows are: the same four fields every listing in this goal has, so one reader
walks either. Order: the order the world holds its stores, which is the order modules registered them
(`World.GetStore(int)`), the same order the hash trail and the snapshot write them in; the alternative,
sorting by `pack:name`, would put a page boundary in a different place than the snapshot's and would cost a
sort per answer.

**Sources:** read this session - `src/Economicon.Sim/World.cs:157-179` ("Whatever lists a world's state
walks them by GetStore(int)", the stores in ordinal registration order),
`src/Economicon.Sim/HashTrail.cs:33-113` (the hash trail indexes the same span of stores in the same order, so
one ordinal means the same store in an answer and in the trail) and
`src/Economicon.Persistence/SavedWorld.cs:55-65` (a snapshot names its stores through its ID table, so it
needs no order of its own). `Component.FieldCount`/`FieldTypeAt` are public, so a component's columns need no
new surface.

**Chosen:** (b), in the world's store order, with `total` counted by a first walk over the stores before
anything is written, so the total precedes `components` in the JSON and a reader knows how many pages there
are from the first one. The walk is over `StoreCount` (tens), not over entities, so it costs nothing worth
measuring. Documented in `docs/formats/state-query.md` under *The answers*.

### Decision: what a metric series can answer for (T3, 2026-12-12)

**Question:** a live series answer reads `MetricSampler`. Which ticks can it answer for, and what does a
caller need to be told?

**Options:** (a) answer only for the ticks the sampler still holds, and carry each sample's own tick, so a
reader never has to assume sample *n* is tick *n*. (b) Keep a longer history in the world so a live query can
answer for any past tick: the sampler's ring is deliberately fixed memory (`MetricSampler` comment: "once
full, each tick overwrites the oldest, so a long run keeps its latest ticks in fixed memory"), and the host
chooses both its capacity and how many ticks go into one sample, so a world would have to hold a second,
unbounded copy of every series to answer further back. A run's recorded metrics already hold the long history.

**Sources:** read this session - `src/Economicon.Core/MetricSampler.cs:25-57` (the ring, one slot per tick,
shared by every series; `SampleCount` is how many of `capacity` are filled; sample 0 is the oldest still
held), and the hosts that choose a capacity: `src/Economicon.Cli/ScenarioRun.cs:178` keeps the latest tick
alone, `src/Economicon.Cli/DiagRun.cs:62` keeps every tick of the run.

**Chosen:** (a). A series answers for the ticks the sampler still holds, sample 0 the oldest of them, each
sample carrying its tick, `total` the number held. Two answers a hundred ticks apart are therefore about
different ticks and agree only where they overlap; a tick that has fallen out of the ring is answered from a
run's recorded metrics, not from a live query. Written down for callers in
`docs/formats/state-query.md`.

### Decision: how a component field's bits become a value (T3, 2026-12-12)

**Question:** a component keeps every field as a raw `long`. An answer must print an entity ID and a content
reference from those bits. How?

**Options:** (a) decode each in `Economicon.Sim`: an entity ID is slot and reuse counter packed in 64 bits and
a content reference is "the dense ID plus one", so both rules would exist in a second place and a change to
either would silently print wrong numbers. (b) Hand the bits back to the type that owns the rule: a new
`internal EntityId.FromBits(ulong)` beside the existing `ToBits`, and for a content reference the eight bytes
written little-endian and read through the generated `ContentRef.Read(ref ByteReader)` the content pack format
already uses.

**Sources:** read this session - `src/Economicon.Core/EntityId.cs` (`ToBits`, and the `slot#reuse` text form),
`src/Economicon.Content/ContentRef.cs` (`[ByteFormat]`, `NoContent = -1`, the ID-plus-one byte form and the
generated `Read`), and `src/Economicon.Sim/Component.cs` (`TryReadField` gives the raw `long`).

**Chosen:** (b). `StoredFields.ValueOf` reads the raw long once and maps it by kind:
`EntityId.FromBits((ulong)raw)` for an entity, and eight little-endian bytes through `ContentRef.Read` for a
content reference. No format rule is written twice, and the round trip costs a stack buffer and no allocation.

### Decision: a claim about a content reference is refused, not printed (T3, 2026-12-12)

**Question:** T2 left a follow-up: a scenario claim about a `ContentRef` column was read as a fixed-point
fraction and printed a confidently wrong number. Should the claim pipeline gain a fourth kind, or refuse?

**Options:** (a) thread a fourth kind through `AssertedKind`, `AssertedValue.Stored`, `JudgedAssertion.Judge`,
`RunReport` and the raw-bits decode (which `Economicon.Cli` cannot reach: `Economicon.Sim` grants
`InternalsVisibleTo` only to its own tests), so a claim could assert a dense content number. (b) Refuse such a
claim, as a claim naming a field that holds an entity ID is already refused: a dense content number is one the
run itself handed out and means nothing in the next run, and a scenario file is committed and run again months
later (the moddability rule: "a dense integer means nothing outside the run that assigned it").

**Sources:** read this session - `src/Economicon.Cli/AssertedKind.cs`, `AssertedValue.cs`,
`JudgedAssertion.cs` and `RunReport.cs:340` (what a fourth kind would touch), and the existing entity-ID
refusal in `ScenarioAssertions`.

**Chosen:** (b). One helper, `KindClaimable`, maps a column or a field to the two kinds a claim may assert and
refuses the other two naming which it is, so the two refusals share their reasoning and their words. Tested by
`Run_WithAClaimOnAComponentFieldHoldingAContentReference_ExitsTwo` and
`Run_WithAClaimOnATableColumnHoldingAContentReference_ExitsTwo`. T2's follow-up is closed.

### Follow-ups (not tasks)

- A component field declared `ulong` above `long.MaxValue` prints as a negative whole number: a component
  keeps its fields as raw `long`s and `StoredFields.KindOf` maps anything unnamed to `WholeNumber`. Nothing in
  the repo declares such a field, and tier L state is `long`, `Fixed64`, `ContentRef` or `EntityId`.

## 2026-12-12 - T4: a watch on an entity, a row or a field, logging what each system changed

`World.Watch(StateQuery)` sets a watch on an entity, an entity's field, a row or a row's field, named with the
same query form a state answer uses; `World.WatchedChangeCount`, `World.WatchedChangesLogged` and
`World.GetWatchedChange(int)` read the changes back, and `WorldBuilder.WatchedChangeCapacity` (default 256)
sizes the ring they are kept in. Each `WatchedChange` carries the tick, the system that made it and its
module, the query of the value that moved, the old value and the new one, and prints through the one printer:
`tick 0 b:aging (b:keeper): a:age/0#1/0 10 -> 11`, or `... {entity} gone` for a removal. The mechanism is
`src/Economicon.Sim/Watches.cs` (the watches of one world, one per world, never static), hooked into the tick
in two lines of `World.Tick.cs`. `StateQuery.OfAField` is new in `Economicon.Core` so a caller can name a
field without building the text, and `SystemStoreAccess.Writes(order, store)` answers which systems a watch
must compare after.

**Evidence:** fast gate GREEN in 50.1s (build 30.0s, tests (fast) 18.1s, guard scan 2.0s). `WatchTests` 9
tests (two systems moving one field on different ticks, each naming its own system; a write of the same value
logging nothing; the refusals for a whole store, an unknown store, a row the store has not got, and a watch
asked for with the debug checks off), `WatchedEntityTests` 7 (a field of an entity, a field of every component
an entity holds, a removal logged once and then silence, an entity the world has not got, the ring past its
capacity, a capacity of zero refused at build, and no watch code reached with the checks off),
`WatchAllocationTests` 2 (a watched tick allocates zero bytes over 10,000 ticks, with a field watch and with a
row watch).

**The off path, in full:** `_watches?.AfterSystem(order, tick);` in `src/Economicon.Sim/World.Tick.cs`
(`RunSystems`, after the system's access grant is taken back and its time closed), plus
`_watches?.AfterStructuralChanges(tick);` once per tick in `RunTick`. `_watches` stays null unless `Watch` was
called, and `Watch` refuses while `ChecksStoreAccess` is off, so a release run pays one field test per system
and one per tick and reaches nothing else.

**Looked at:** the watch output itself, through the public calls `econ run` will log at T7: a two-system herd
world, one watch on a whole entity and one on another entity's age field, two ticks, printed with
`WatchedChange.ToString()`:

```
[0] watching 0#1 | tick 0 b:aging (b:keeper): a:age/0#1/0 10 -> 11
[1] watching a:age/1#1/0 | tick 0 b:aging (b:keeper): a:age/1#1/0 20 -> 21
[2] watching 0#1 | tick 0 b:herding (b:keeper): a:place/0#1/0 0 -> 2
[3] watching 0#1 | tick 0 b:herding (b:keeper): a:place/0#1/1 0 -> 7
[4] watching 0#1 | tick 1 b:aging (b:keeper): a:age/0#1/0 11 -> 12
[5] watching 0#1 | tick 1 b:herding (b:keeper): a:place/0#1/0 2 -> 4
logged 7 kept 7
```

Each change names the system that made it, the whole-entity watch reports both fields of the place component
separately, and the second tick logs only the field that moved (the place's Y stayed 7). `econ run --watch`
and `log.jsonl` are T7; nothing in the CLI can set a watch yet, because every bench and run world the CLI
builds has the debug checks on only where a scenario turns them on.

**Notes for review (reasons):**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `StateQuery.OfAField` (the row form and the entity
  form), which the task adds so a caller can name a field to watch.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `WatchedChange` and the world's and builder's watch
  members, the task's public calls.

### Decision: how a watch detects a change (T4, 2026-12-12)

**Question:** a watch must log every change of a chosen entity, row or field with the tick and the system that
made it. How is a change detected, and how is it attributed to a system?

**Options:** (a) compare the watched values after each system that declared the store to write. The engine
already resolves which systems declared which stores (`SystemStoreAccess`) and grants and revokes those stores
around every system (`World.Tick.cs` `RunSystems`), so attribution is exact, no store's write path changes,
and a write of the same value logs nothing because the values are compared, not the writes. The cost is one
comparison per watched value per writing system, and the off path is one field test per system.
(b) A write hook on the store's own path, as Bevy's change detection does: a component is flagged whenever it
is dereferenced mutably (`Mut<T>`/`ResMut<T>` through `DerefMut`), and a writer that must not flag has to call
`bypass_change_detection`. Every writer pays whether anything is watched or not, a write of the same value
counts as a change, and what the hook records is "this changed", not the old and new value, so the watch would
still have to read the value twice to print them. It also means the store's write path (spans handed to
systems, `Component.Write(rows)`) would have to stop handing out raw spans, which is the engine's fastest path.
(c) A version per store or per chunk, as Unity Entities does: cheapest of the three, but Unity's own docs say
the change version "is updated even when another job or system that has declared write access to a component
does not actually change the component value", and the version is per chunk, not per entity, so it reports
changes that did not happen and cannot say which value moved or what it was before - which is exactly what the
goal asks a watch to log.

**Sources:** read this session -
- https://docs.rs/bevy/0.13.0/bevy/ecs/component/struct.ComponentTicks.html and
  https://docs.rs/crate/bevy_ecs/latest/source/src/change_detection.rs (ticks per component, set on mutable
  deref, `bypass_change_detection` for writers that must not flag).
- https://docs.unity3d.com/Packages/com.unity.entities@1.3/api/Unity.Entities.ArchetypeChunk.DidChange.html and
  https://docs.unity3d.com/Packages/com.unity.entities@1.2/api/Unity.Entities.ArchetypeChunk.GetChangeVersion.html
  (per-chunk change version, bumped by declared write access alone).
- `src/Economicon.Sim/SystemStoreAccess.cs` and `World.Tick.cs` in this repo (the seam option (a) uses).
- the experiment below, run this session on the owner's PC.

**Measurements** (Release, AMD Ryzen 9 9950X3D, the owner's PC in normal use and the agent job on its
restricted cores; 16 table stores of 256 rows, 16 systems writing every row every tick, every store hashed
every tick; one process, 15 passes of 2,000 ticks per case, the cases interleaved pass by pass so the
machine's drift falls on all of them alike, median pass):

| case | median |
|------|--------|
| debug checks off, no watch (the release shape) | 3,429 ns/tick |
| debug checks on, no watch | 3,497 ns/tick |
| debug checks on, one field watch | 3,577 ns/tick |
| debug checks on, one row watch (2 columns) | 3,588 ns/tick |

Over four such runs the field watch cost 80 to 110 ns per tick above the same world with no watch, on a tick
of 16 systems: about 5 to 7 ns per system plus the one change it logged. Against `core-load`'s recorded median
tick (2,056,900 ns, `benchmarks/baselines.jsonl`) one watch is **0.005 % of a tick**, far inside the 5 %
budget; T9 proves it on `core-load` itself, with its own baseline, as the goal's *Performance* section asks.

The off path was measured the same way from a temporary worktree of the commit before the watch code
(`8fc324a`, three runs): 3,314 / 3,349 / 3,331 ns with the checks off, against 3,362 to 3,452 ns on this
branch. The difference is about 2 % of a 3.4 us tick, which is **inside the spread between processes** on this
machine (the same pre-watch case measured 3,314 to 5,377 ns across runs), so at this tick size the two lines
cost less than the measurement can resolve; what is certain is the code, quoted above, and `econ bench engine
--against main` on `core-load` at T9 is what holds it there.

**Chosen:** (a). It is the only option that gives the old and the new value and the system that moved it,
which is what a watch is for; it leaves every store's write path untouched, so no cost falls on a run with no
watch beyond one field test per system; and the comparison is a loop over arrays the watch already holds, so a
watched tick allocates nothing (`WatchAllocationTests`).

**To change it later:** Moderate and contained. The watch's own file (`Watches.cs`) decides where it compares;
the hooks are two lines in `World.Tick.cs`. Moving to a write hook would change the stores' write paths and
every system's span handling - expensive - but adding a comparison point (a restore, a command apply) is one
call with a name, and nothing in the logged change's shape would move.

### Follow-ups (not tasks)

- A watch takes the components an entity holds at the moment it is set (questions.md A13): an entity that
  gains a component later is not watched for it. Nothing in the repo adds a component to a live entity.
- A value moved outside a system (a snapshot restored between ticks, a host writing a store directly) is
  reported against whichever system next writes that store (questions.md A14). T5's snapshot work does not
  restore into a watched world.

## 2026-12-12 - T5: the same queries answered on a snapshot, byte-equal with the live world

`SavedWorldStateJson.Write(saved, into, query, page, output)` in `Economicon.Persistence` answers a query on a
snapshot the bounded reader read back: it refuses a metric series (a snapshot holds stores, not the samples of
the run it was taken from), restores the saved state into a world built from the same modules, and writes the
answer through the one writer a live world's answer goes through (`WorldStateJson.Write`). Byte equality with
the live answer therefore holds by construction: one writer, one printer, one row order, the same column and
field types off the same registrations.

**Evidence:** fast gate GREEN in 40.5s (build 18.1s, fast tests 20.1s, guard scan 2.4s).
`SavedWorldStateJsonTests` 16 tests, 142 ms:
`Write_AQueryOfASnapshotReadBack_GivesTheSameBytesAsTheLiveWorld` runs eight query forms - a table store's
page, one of its rows, one field, a grid, a grid row, an entity, one of its components, one component field -
and compares the snapshot's JSON byte for byte with the live world's at the same tick (criterion 3 and
criterion 2's forms); `Write_APageOfATableStoreOfASnapshot_IsThePageWithItsTotalAndTheRowTheNextPageStartsAt`
and `Write_ASnapshotPageAtACallersLimit_HoldsThatManyRowsAndPointsAtTheRowAfterThem` pin the default page, a
caller's limit of 3, the total, `next`, and the page that starts where `next` points (criterion 2); the four
`Write_AQueryNaming...IsRefused...` tests pin a missing store, row, entity and field each refused naming what
was asked for, `Write_AQueryOfAMetricSeriesOfASnapshot_IsRefusedSayingASnapshotHoldsNoSamples` the series, and
`ReadFrom_BytesThatAreNotASnapshotOfThisForm_IsRefusedNamingWhereInTheBytes` the bounded reader's own
`ByteFormatException` with `Offset == 0` (criterion 4).

**The measurement (criterion 5),** owner's PC in Release, `SnapshotQueryCostTests`
(`Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`,
`[Category("Slow")]`): the `autosave-load` scenario's own world (a million-row by four-column grid, 32 MB of
stores, plus a hundred thousand entities) run for its 100 fill ticks and written to a file at the chunk size
that scenario's saves use (256 KiB). From the file on disk to the finished JSON of the grid's default page, one
warm-up query then nine measured, the receiving world built once outside the loop:

| run | queries (ms) | of which the reader | world built |
|-----|--------------|---------------------|-------------|
| quiet PC | 78.5, 70.9, 71.1, 71.6, 78.6, 73.2, 75.3, 75.3, 81.0 | 67.5 to 74.6 | 13.3 ms |
| quiet PC | 79.3, 73.0, 83.5, 76.4, 80.3, 73.3, 79.3, 85.0, 80.1 | 69.2 to 81.5 | 12.7 ms |
| quiet PC | 88.0, 71.4, 71.7, 83.0, 79.1, 72.8, 92.0, 81.8, 81.3 | 67.5 to 88.2 | 11.8 ms |
| busy PC | 79.7, 71.2, 81.2, 101.2, 108.5 (five measured) | 67.9 to 100.9 | 40.9 ms |

**Inside the 100 ms budget: 71 to 92 ms on a quiet PC, worst 92.0 ms.** The file is 7,458,384 bytes and the
query reads **all** of them: `SavedWorld.ReadFrom` reads chunk after chunk to the end of the stream and
decompresses them into one array (`src/Economicon.Persistence/SavedWorld.cs:82`, `:26`), which is 90 % of the
query (the reader's 67 to 88 ms of a 71 to 92 ms whole). The restore copy and the page itself are the rest;
the page's own work is the 0.025 ms T2 measured on a live world of that size. The run on a busy PC missed at
101 and 108 ms and was re-measured three times quiet, as the goal's *How it is measured* allows; its world
also took 40.9 ms to build against 12 ms quiet, which is the same busy machine showing in both numbers. The
test holds the **slowest** of the nine against the budget, not the middle, so nothing hides in the spread; if
it proves flaky on a PC the owner is gaming on, the answer is the cheaper read below, not a looser budget.

**Looked at:** the answer JSON the measurement prints, from the real scenario's snapshot file on disk:
`{"query":"engine:autosave-grid","shape":"store","store":"engine:autosave-grid","columns":["long","long","long","long"],"total":1000000,"from":0,"rows":[[0,1,2,3],[7,8,9,10],...,[133,134,135,136]],"next":20}`
- 20 rows of the million, the total, `next` 20, and the fill rule `(row * 7) + column` visible in the values,
which is the grid `AutosaveLoadModule` filled at registration. `econ help --json` lists the seven query forms
off this binary under `stateQuery.forms`; the snapshot answers all but `metric/pack:name`. `econ inspect`,
which will put a snapshot query on the command line, is T6.

**Notes for review (reasons):**
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `SavedWorldStateJson.Write`, the task's
  public call. (`src/Economicon.Core/...` and `src/Economicon.Sim/...` are T1-T4's, explained in those
  entries.)

### Decision: how a snapshot query learns each store's columns and grid shape (T5, 2026-12-12)

**Question:** a snapshot holds each store's bytes. To answer a query it must know each table store's column
types, each grid's width and height, and which component stores an entity is in. Where does that come from?

**Options:**

(a) **Read it from the snapshot's own bytes.** A table store's byte form starts with its version, column count
and a type code per column (`src/Economicon.Sim/TableStore.cs:36`, written at :292), so a page of a table
store could be answered from the bytes alone, with no world built: it would cost only the chunks the page needs. But a grid's width and height
and a component's field types are registration data that no byte of the snapshot carries, and the ID table
maps IDs to names, not to shapes. Criterion 2's grid, entity and field forms, and T8's grid images, could not
be answered without changing the snapshot's byte form - which changes every store hash and the
hash-comparison job that guards it, so it is the owner's call, not this task's.

(b) **Build the world from the module catalog and restore the saved state into it** (chosen). The world built
from the same modules has every column type, field type and grid shape off the same registrations the saved
run used, and `World.Restore` already refuses a world that is not of the saved world's stores before it
changes anything (`src/Economicon.Sim/World.Restore.cs`): a seed mismatch, a store either side lacks, a store
that cannot take the saved bytes, a command the queue cannot hold. Measured above: **71 to 92 ms of the
100 ms budget** at 32 MB of stores, nine tenths of it the reader decompressing the whole file. Byte equality
with the live answer is free, because the answer goes through the same writer on a world of the same shape.

(c) **A hybrid:** the catalog-built world as the shape source, but restoring only the stores a query names and
decompressing only the chunks those stores' bytes lie in. Cheaper in principle - a page of the grid needs
640 bytes of a 33 MB world - but the reader has no such seam: it decompresses to the end of the stream into
one array before any store is looked up (`SavedWorld.cs:82`), so this is a new per-chunk read path in the
reader plus a per-store restore in `World.Restore`, neither of which the goal's criteria ask for; criterion 2
says the snapshot is read back *through the bounded snapshot reader*, which is what (b) does.

**Sources and measurements:** no external source decides this; the evidence is this repository and the
experiment above. Read this session: `src/Economicon.Persistence/SavedWorld.cs` (`ReadFrom` at :82, the single
`byte[]` at :26, `StoreBytesAt` at :150), `src/Economicon.Sim/World.Restore.cs` (what a restore refuses and in
what order), `src/Economicon.Sim/WorldStateJson.cs` (the live answer's writer), `src/Economicon.Sim/TableStore.cs`
(what a store's bytes do and do not say about its shape), and
`src/Economicon.Cli/EngineSuite.AutosaveLoad.cs` (the chunk and size limits this measurement reuses, so the
file it prices is read the way that scenario's saves are). The numbers: the table above, and T2's 0.025 ms for
the same page on a live world, which is what isolates the cost to the read.

**Chosen:** (b). It is the only option that answers every form criterion 2 lists, it reuses the bounded reader
and the one writer rather than adding a second path that could print a snapshot differently from a live world,
and it is inside the budget at the size the epic measures. Its cost is that a reader paging through a large
store pays the whole-file decompression per page, which the public remarks on `SavedWorldStateJson` say out
loud.

**To change it later:** Cheap for callers, moderate in the engine. The call's shape (saved world, a world to
read into, query, page) does not change under (c): the reader would gain a way to decompress only named
chunks and `World.Restore` a way to restore named stores, behind the same call. (a) is not reachable without
changing the snapshot's byte form, which is the owner's.

### Follow-ups (not tasks)

- Paging through a large store costs a whole-file decompression per page (90 % of a 71 to 92 ms query). If
  `econ inspect` ever pages through a snapshot interactively, option (c) above - chunk-selective reads and a
  per-store restore - is the cheaper shape, and the call's signature already allows it.
- The query budget has 8 ms of headroom at 32 MB of stores on a quiet PC, and the cost is linear in the whole
  world's compressed size: a world several times larger will not answer a snapshot query inside 100 ms by this
  path. T9 records the number against a baseline so the trend is visible.
