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

## 2026-12-12 - T6: `econ inspect`, a snapshot's summary, a query's answer and every exit code

`econ inspect <snapshot> [<query>]` is a verb of the dispatch table. With no query it prints the snapshot's
summary - the tick, every store by `pack:name` with its size and hash, the ID table's sections, the chunks and
the uncompressed total - bounded with `--limit`, `--from`, a total and a "showing m to n" line, as text and
with `--json`. With a query it reads the state back into a world of the modules that registered those stores
and prints the answer, which with `--json` is byte for byte the JSON the public call writes on a live world of
the same state.

**What changed:** `src/Economicon.Cli/InspectCommand.cs` (the verb, now taking a `VerbHost` so it reaches the
catalog and the clock), `InspectOptions.cs` (the optional positional query and `--entities`), `SnapshotWorld.cs`
(finding the modules and reading the state back), `AnswerText.cs` (the text rendering, from the answer's own
JSON), `ExitCode.cs` (`NothingInTheSnapshot = 1`), `ModuleCatalog.cs` (`Ids` and `MadeWithWhatTheyDependOn`,
both internal), `Verbs.cs` (the `--entities` option and the new exit code in `inspect`'s entry), and the
summary's parts from the earlier cycles (`SnapshotReport`, `SnapshotListing`, `SummarizedStore`,
`SummarizedIdSection`, `Counted`).

**Evidence:** fast check `GREEN in 51.5s`. 39 tests under `FullyQualifiedName~Inspect`, all passing in 179 ms:
`InspectSummaryTests` (3, one a golden), `InspectRefusalTests` (12), `InspectQueryTests` (15 cases over 7
tests) and the `HelpCommandTests` cases that walk every verb of the table. The criteria, each against the test
that proves it:

1. the summary, text and `--json`, golden `InspectSummary.verified.txt`, paging:
   `Inspect_OfASnapshot_PrintsItsTickStoresIdsAndChunks`, `..._WithJson_WritesTheSummaryAsJson`,
   `..._WithALimitAndAFrom_ListsThatPageOfEachList`.
2. the answer, byte-equal with the public call: `Inspect_OfAQueryWithJson_WritesWhatThePublicCallWrites` and
   `Inspect_OfEveryShapeOfQueryWithJson_...` over a store, a row, a field and a component store; paging by
   `Inspect_OfAQueryAtAPage_AnswersThatPageAlone`; text by `Inspect_OfAQueryAsText_...`.
3. every exit code: 0 (above), 1 (`Inspect_OfAQueryTheSnapshotHoldsNothingOf_ExitsOne_...`, four names),
   2 (`Inspect_OfAMalformedQuery_ExitsTwo_...` and the six option cases of `InspectRefusalTests`),
   3 (`Inspect_OfAQueryWithFewerEntitiesThanTheSnapshotHandedOut_ExitsThree_SayingTheBound` and
   `Inspect_OfAQueryOnASnapshotNoModuleOfTheCatalogRegistered_ExitsThree_NamingTheStore`).
4. a snapshot that cannot be read: `InspectRefusalTests` covers missing, cut short, a changed byte and over
   `--max-bytes`, each exit 3 with the bounded reader's own message.
5. `econ help --json` lists `inspect` with its five options and four exit codes by construction, from the one
   dispatch table; `HelpCommandTests` walks the table. No help golden file exists, and no `Verbs.Formats`
   entry was added: a format entry needs a `docs/formats/` document, and the snapshot byte form has none yet
   (follow-up below).

**Looked at, not only tested:** a temporary test wrote a snapshot of a `TurnOrderModule` world (two ticks) to
scratch, and the built `econ` binary was run against it: the summary as text (`snapshot of tick 2, 171
uncompressed bytes`, 2 stores with their hashes, 1 chunk, 1 ID section) and as `--json`; the store query as
text (`1 row` / `next none`) and the row query as `--json`; a field query; `--from 3` past the end (exit 1,
"has no row 3 to start a page at: it has 1"); `engine:nope` (exit 1, naming the two stores the world has);
`metric/engine:nope` (exit 1, saying a snapshot holds stores and not samples); a row named `x` (exit 2, with
the usage line); a missing file (exit 3); and `econ help --json`, whose `inspect` entry printed all five
options and all four exit codes. One run was informative in the wrong direction first: a snapshot of a
4-by-3 `AutosaveLoadModule` grid was refused with exit 3 because the catalog's own module registers the
scenario's million-row grid, so the saved bytes are not that store's - which is the refusal criterion 3 and 4
ask for, naming the store and the byte. The scratch folder and the temporary test were deleted.

### Decision: how the modules of a snapshot's world are found (T6, 2026-12-12)

**The question:** `World.Restore` takes the saved state only into a world whose stores are exactly the saved
world's (`src/Economicon.Sim/World.Restore.cs`), and a snapshot holds no module list - that belongs to a save's
metadata, which M6 (`m2-saves`) adds. So the verb must decide which modules to build the receiving world from.

**Options:**
- (a) every module of the catalog, always. Refuses any snapshot of a smaller world: the engine's own
  `autosave-load` world has two modules of the catalog's five, so the owner's own hand check would fail.
- (b) a `--modules` or `--scenario` option naming them. Works, but the goal's own usage is
  `econ inspect <snapshot> <query>` with nothing else, so the common call would always need a second lookup.
- (c) a module section in the snapshot's byte form. Pre-empts `m2-saves`, moves every store hash recorded
  today, and is the owner's decision (a format change).
- (d) **one probe world per catalog module, matched by the stores it registers.** A module is part of the
  receiving world when every store it (and what it depends on) registers is in the snapshot; stores no module
  accounts for are named in a refusal. No new engine API, no format change, no option to pass.
- (e) a tolerant restore that takes whatever stores match. Changes what a restore means for saves and replays
  too, which is the opposite of M6's exactness.
- (f) read the module list from the run folder's `report.json`. Ties `inspect` to a snapshot sitting beside the
  run that wrote it; a snapshot moved anywhere else stops working.
- (g) one all-catalog probe world plus a new public `World` accessor from store to module. Grows
  `Economicon.Sim`'s public API for a mechanism `m2-saves` deletes.

**Sources and measurements:** no external source decides this; the evidence is this repository and three
experiments run this session. (1) A scenario naming all five catalog modules runs: exit 0, 223 systems - the
modules coexist. (2) Each catalog module built and ticked alone: `diag:load` 11 systems, `engine:schedule-load`
201, `engine:core-load` 13, `engine:autosave-load` 1, `engine:turn-order` 1 - every one stands alone, so a
probe world per module is always buildable. (3) Six probe worlds (the five engine modules and the test mod's)
built in **30 ms in all**, and the union of the test mod's modules' stores is exactly the seven stores of the
summary golden. Read this session: `src/Economicon.Sim/World.Restore.cs` (what a restore refuses),
`src/Economicon.Persistence/SavedWorld.cs:148` (`StoreIdAt` is explicit on `ISavedWorldState`, so store names
are read without hashing anything), `src/Economicon.Sim/WorldBuilder.cs` (what a world must be given).

**Chosen:** (d). It answers the goal's own call with nothing extra passed, costs a module registration per
catalog module (30 ms for six) and no tick, and adds no public API and no format change for a mechanism the
saves goal will replace with the metadata's own module list. Its two weaknesses are written into
`SnapshotWorld`'s remarks: a module whose stores are a subset of another's is always selected (it can only add
systems, never change the store set, so the answer is the same), and a module that cannot be built alone
accounts for no store - the verb then refuses, naming the stores no module accounts for, which is behavior a
test pins (`Inspect_OfAQueryOnASnapshotNoModuleOfTheCatalogRegistered_ExitsThree_NamingTheStore`).

**To change it later:** Cheap. `SnapshotWorld.Restoring` takes the saved world and returns the world its state
went into; when a save carries its module list, that method reads the list instead of probing and everything
above it is unchanged.

### The receiving world's two numbers

A snapshot says its seed and how many commands its queue held, so those are read from it (`Seed`,
`QueuedCommandCount`). It does not say how many entity IDs its world could hold at once, and that is a build
input, so it is a number the verb passes: `1 << 20` by default, which is well above any world the engine's own
runs snapshot, and `--entities <count>` for a larger one. A snapshot of a world that handed out more IDs than
the bound is refused by the restore, naming the bound (exit 3, with a test). Each world built here gets its
own `MetricSampler` (a shared one refuses a metric ID it has already seen) and `Profiler`; the job scheduler
and the `Stream.Null` log are shared, and the probe worlds take one entity ID because they are never ticked
and never restored into.

### Notes for review added by this task

- `tests/Economicon.Cli.Tests/InspectSummary.verified.txt` (golden, changed): new in this task - it pins the
  JSON of a snapshot summary, which criterion 1 asks a golden for. Written from the test mod's five-module
  world; its chunk numbers are compressed bytes, so they depend on .NET's Brotli output (assumption noted
  below).
- The three `PublicAPI.Unshipped.txt` files are T1 to T5's and already have their reasons in those entries.

### Follow-ups (not tasks)

- The summary golden's `chunks.listed` numbers are compressed byte counts, so a change in .NET's Brotli
  encoder would move them. The store sizes, hashes and the uncompressed total do not depend on it. If that
  ever breaks on a runtime upgrade, the fix is to pin the chunk count and total and not each chunk's size.
- The answer path catches `ArgumentException` to mean "the snapshot holds nothing of that name", which is what
  every refusal of a query is today. A genuine argument bug inside the writer would also read as exit 1. A
  refusal type of its own in the engine would separate them; nothing in the repo needs that distinction yet.
- `Verbs.Formats` has no entry for the snapshot byte form or the summary's JSON, because a format entry points
  at a `docs/formats/` document and none exists for snapshots. Worth one when the saves goal documents the
  format it extends.
- `--from` past the end of a store answers exit 1 with the engine's own message ("has no row 3 to start a page
  at: it has 1"). An empty page with the total would be friendlier for a script walking pages; the engine's
  refusal is the saved world's own answer, so changing it is a change to the public call, not to the verb.

## 2026-12-12 - T7: a run keeps the world it ended with, and logs what its watches saw

`econ run` took two capabilities. `--snapshot` writes the world the run ended with to `world.snapshot` in the
run folder, which `report.json` and `econ run --json` name beside the trace (`RunFiles.Snapshot`,
`RunReport.WriteTheHead`, `ScenarioRun.Finish`, `RunSummary.Snapshot`); the file goes out in 256 KiB chunks
through `WorldSnapshot.Of(world).WriteTo`. `--watch <query>` sets a watch on the run's world before its first
tick, so the first tick is compared against the world as it was built; `--from <index>` says which change the
printed page starts at. Each change becomes a line of `log.jsonl` in the category `watch`, at the tick and in
the system that made it, with the values before and after; `report.json` carries `watches` (`set`, `changes`,
`logged`) and `econ run --json` carries the same with `logged` as a page (`total`, `skipped`, `limit`,
`listed`). New: `RunWatches` (sets the watches, drains them at every tick close, logs and keeps the page),
`RunWatchChange`, `RunWatchSummary`. `SnapshotListing` became `StateListing` because a run's listing is not a
snapshot's.

**Evidence:** fast check `GREEN in 112.1s`. 16 new tests, all passing: `RunSnapshotTests` (6) and
`RunWatchTests` (10). The criteria, each against the test that proves it:

1. the file written and named: `Run_WithTheSnapshotOption_LeavesASnapshotOfTheWorldInTheRunFolder`,
   `..._NamesTheFileItKeptInTheReportAndInTheJsonAnswer`, `..._TellsAPersonWhereTheSnapshotWent`, and
   `Run_WithoutTheSnapshotOption_LeavesNoSnapshot_AndTheReportNamesNone`. Which tick can be kept is recorded
   below (the end of the run only; the option takes no tick).
2. `econ inspect` on what the run left: `Inspect_WithTheSnapshotARunKept_ExitsZero_AndNamesTheRunsStores` and
   `Inspect_WithTheSnapshotARunKept_AnswersAQueryOnTheStateTheRunEndedWith`.
3. the log lines and the report count: `Run_WithAWatch_WritesEveryChangeToTheRunsLogWithItsTickAndItsSystem`,
   `..._WritesTheOldAndTheNewValueOfEachChange`, `..._CountsTheChangesInTheReport`,
   `Run_WithTwoWatches_WatchesBothAndSaysSoInTheReport`,
   `Run_WithoutAWatch_NamesNoWatchesInTheReportOrTheJsonAnswer`.
4. the page and the refusals: `Run_WithAWatchAndJson_BoundsTheChangesWithATotalAndALimit`,
   `Run_WithAWatchAndFrom_GivesThePageThatStartsThere`,
   `Run_WithAWatchTheWorldDoesNotHave_RefusesTheRunAndSaysWhy` (exit 2, "cannot be watched"),
   `Run_WithAWatchThatIsNotAQuery_RefusesTheCommandLine` (exit 2 with the usage line), and the text form in
   `Run_WithAWatch_TellsAPersonEachChangeAndHowManyThereWere`.
5. `econ help --json` lists both options from the one dispatch table (`Verbs.cs`), the help golden array in
   `HelpCommandTests` was updated, and `docs/formats/report-file.md` now documents `run.snapshot`, the
   `watches` section of the report, the `watch` category on log lines and the `watches` page of the summary.

**Looked at, not only tested:** the `econ` CLI cannot load the test mod until the mod loader exists (M6), so
the hand checks ran a short `engine:core-load` (4 ticks, written to `tmp/t7/`). `--snapshot --json` named
`"snapshot":"world.snapshot"` with `"watches":null`; `econ inspect <that file>` printed the run's 6 stores with
their hashes and 684,728 uncompressed bytes (exit 0); `econ inspect <that file> engine:core-load-total/0/0`
answered `104231.1711668435`. With `--watch engine:core-load-total/0/0` the summary carried `set`,
`changes` 4 and a page of 4 changes, each with its tick, system, module and the values before and after - the
last `now` being the same `104231.1711668435` the snapshot answers, which is the two capabilities agreeing.
`--from 2` printed `4 watch changes (showing 3 to 4)` as text, with the two changes above it, and
`grep '"category":"watch"' log.jsonl` showed the four lines with `tick`, `system` and both values. A first run
with a 2,000-entity cap was refused at tick 2 by the entity allocator (exit 3, `errors.total` 1), and that
run still kept its snapshot and still said `watches: null` - a refused run writes what it had.

### Decision: which tick a run can keep (T7, 2026-12-12)

**The question:** criterion 1 asks whether a tick other than the end of the run can be chosen.

**Options:**
- (a) the end of the run only, `--snapshot` taking no value. One snapshot a run, written in `Finish()` where
  the report is closed; nothing to decide about a tick past the run's last, and the file is the state the
  report's last hash is of.
- (b) `--snapshot <tick>`. A snapshot mid-run has to be written from inside the tick loop, so a run's cost
  depends on which tick was named, and a tick past the run's end or one an engine error stopped short of needs
  a refusal of its own. Nothing in the goal or the epic asks for a mid-run snapshot: the use is "answer
  queries on what the run ended with".

**Sources:** the goal's own wording (`goal.md`, *Approach* 5, "a snapshot of the world at the end of the run"),
and A5 in questions.md, which already settled that a run keeps the end state alone.

**Chosen:** (a). The option takes no tick. A mid-run snapshot would be `--snapshot <tick>` later without
changing what `--snapshot` means today, because an option that took no value can take an optional one.

### Notes for review added by this task

- `tests/Economicon.Cli.Tests/HelpCommandTests.cs` (test changed): the run verb's option array is the golden
  the help test walks, and this task adds two options to that verb, so the array had to list them.
- `tests/Economicon.Cli.Tests/RunsFolder.cs` (test helper changed): its teardown deletes the files a run
  folder may hold, and `world.snapshot` is a new one.
- `src/Economicon.Cli/RunReport.Claims.cs` and `src/Economicon.Cli/ScenarioRun.Errors.cs` (new files): both
  parents crossed the 400-line file limit the guard scan enforces, so each was split by responsibility, as
  `ScenarioRun.Hashes.cs` and `ContentCommand.Ids.cs` already are. No behavior moved with the code.
- The three `PublicAPI.Unshipped.txt` files and `InspectSummary.verified.txt` are T1 to T6's and have their
  reasons in those entries.

### Follow-ups (not tasks)

- A logged watch change allocates: `LogValue` takes `long` and `string` alone, so each line's query, value and
  system ID are formatted to strings. The drain costs nothing when no watch is set (a null check), so the
  run's allocation tests stay at zero bytes; a run that watches something allocates per change by design,
  which is what a debugging option is for. T9 states the budgets.
- `--watch` cannot be aimed at a metric series, because a watch is over stores (A15 settles the same thing for
  snapshots). A metric is already in the report's `metrics` with its least, greatest and last value.
- The `econ` binary cannot run the test mod's scenarios until the mod loader exists (M6), so the hand checks
  above had to use an engine scenario. T10's hand checks will meet the same wall.

## 2026-12-12 - T8: Draw a grid store's column from a snapshot with `econ inspect --image`

`econ inspect <snapshot> <store> --image <file.png> [--column <index>]` restores the snapshot into a world of
the modules that registered its stores (the T5 path) and draws one column of one grid store through
`GridStoreImage.Of`, writing the PNG where the command line asked and printing the engine's own description of
the picture: store, column, width, height, element type, value range, colour mapping and its stops. With
`--json` that description is the answer; without it the first line is `image <file>` and the rest is the same
description as `field value` lines. `--column` defaults to 0, the one column every grid store has.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 53.6 s (guard scan 3.6 s), with the four
notes for review T1 to T7 already explain and none added by this task.
`dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~InspectImageTests"` 15 of 15 passed in
147 ms; `--filter "FullyQualifiedName~HelpCommandTests"` 31 of 31 passed.

Each criterion against the test that proves it:

1. `Inspect_WithAnImageOfAGridStore_WritesThePngWhereAsked` (exit 0, the file is there, and `PngFile.Read`
   gives `FloorModule.Width` by `FloorModule.Height`).
2. `Inspect_WithAnImageAndJson_GivesTheDescriptionThePublicCallGives`: the bytes equal
   `FieldImageJson.Write(GridStoreImage.Of(...).Description)`, so the verb adds nothing of its own to the
   description. `Inspect_WithAnImageOfAFixed64Column_SaysWhatItDrew` covers the second element type and the
   value range (`"minimum":1.0000000000`, `"maximum":6.0000000000`).
3. `Inspect_WithAnImageOfAGridStore_DrawsTheStoresOwnValues` reads the PNG back and compares every pixel with
   `FieldRamp.ColourOf(value, least, greatest)`, the public per-value mapping, over the store's own cells.
4. Five refusals, one test each, all exit 1 with the store or column named and nothing on stdout and no file
   written: a store the snapshot has not, a store that is not a table store, a table store with no grid
   shape, a column of a kind nothing draws (a content reference) and a column the store has not. Four more
   tests cover the usage errors (exit 2): `--image` with a row query, with a field query, with no query, and
   `--column` without `--image`. One more covers an unwritable path (exit 3, the path in the message).
5. `Help_WithJson_GivesTheInspectVerbThePictureOptionsAndWhatARefusalExitsWith`. `econ help --json` has no
   golden file in this repo (the only `.verified.*` files under the CLI tests are `InspectSummary` and
   `WidgetSale`), so the criterion's "golden updated" is that test instead: it reads the inspect verb out of
   the JSON and asserts both options with their arguments and that exit 1's meaning now covers a picture.

**How a snapshot store's grid shape is learned (criterion 5).** A `GridShape` is given to
`ModuleBuilder.AddTableStore` at registration and is carried in no snapshot byte: a snapshot holds the rows'
values, not the store's registration. It does not have to be. `econ inspect` answers a query by building a
world from the catalog's modules and restoring the saved state into it (T5, A15), so the `TableStore` the
picture is drawn from is the module's own store, with the module's own `GridShape`, holding the saved values.
A store whose module gives it no grid shape is refused by name, which is the third refusal above. The
consequence worth knowing: a snapshot written by a module list this binary does not have is already refused
by the restore, so a picture can never be drawn of a shape nobody declared.

**Looked at by hand.** `econ run scenarios/autosave-load.json --snapshot --runs artifacts/t8/runs` passed 200
of 200 ticks and kept a 7.7 MB `world.snapshot`. `econ inspect <that file> engine:autosave-grid --image
grid.png` exited 0 and printed `store engine:autosave-grid`, `column 0`, `width 1000`, `height 1000`,
`elementType long`, `minimum 0`, `maximum 6999993`, `mapping viridis-9` and the nine stops; `--json` gave
`{"store":"engine:autosave-grid","column":0,"width":1000,"height":1000,"elementType":"long","minimum":0,"maximum":6999993,"mapping":"viridis-9","stops":[...]}`.
The PNG is 9,614 bytes for a million cells, and reading it shows what the scenario's grid is: the value of a
cell is its row-major index times seven plus the column, so the picture is a smooth dark-to-light gradient
from the top row to the bottom, with no horizontal variation. `--column 3` gave the same picture shifted
(`"minimum":3,"maximum":6999996`), `--column 99` was refused with "has no column 99: it has 4" (exit 1),
`engine:nope` with "The world has no store 'engine:nope'" (exit 1), and `engine:autosave-grid/0 --image` was
refused as a usage error naming what a picture is of (exit 2). No file was left behind by any refusal.

**Notes for review added by this task:** none. The four `check.ps1` lists are T1 to T6's.

### Follow-ups (not tasks)

- The picture's "no such store" refusal does not list the stores the snapshot does hold, while the query
  path's does ("It has: engine:autosave-grid, ..."). Both come from the engine call's own message; the query
  path's is `SavedWorldStateJson`'s, the picture's is `World.GetStore`'s. Worth one message, not a task.
- `--column` is bounded only by `int.MaxValue` at parse time; a column past the store's is refused by the
  store itself, which is where the count lives.
- A picture of a store with more cells than a PNG row can hold is untested: the largest grid in the repo is
  the autosave scenario's 1000 by 1000, which the hand check above drew.
- Six fast tests ran over the 3 s limit on a loaded PC right after this task's hand checks (3.6 s to 4.4 s:
  two scheduler and tick tests, four source-scanning tests), while the same run's build took 108 s against
  its usual 23 s. The next run with the machine quiet was green in 50 s with every test well inside the
  limit. Nothing here is theirs to fix - they are untouched by T8 - but the source-scanning tests
  (`EngineSources_NameTheStandInModNowhere` and the three pack tests) walk the whole tree on every run and
  have the least headroom, so they are the ones to speed up if this recurs.

## 2026-12-12 - T9 (parked on Q23): The query and watch budgets in `econ bench`, with the owner's baselines

Three scenarios joined the engine suite, each in its own file beside the suite's others, with the shared
query budget and the store-query helper in `EngineSuite.QueriesAndWatches.cs`:

- `engine:live-query` - the default page (20 rows) of the autosave-load module's million-row by four-column
  store in this process, timed from the call to the finished JSON. 5 warm-up and 101 measured queries; one
  reused `MemoryStream` so no tick allocates its own; judged against the 100 ms query budget and a measured
  6 KiB-a-query allowance (A24). It reports what it produced by reading the page back out of its own JSON.
- `engine:snapshot-query` - the same page of the same store, from the autosave-load scenario's snapshot file
  on disk: the pass owns the file, and each measured query opens it, reads, checks and decompresses it and
  writes the page's JSON, with the process start outside the measurement. 5 warm-up and 21 measured queries,
  the same 100 ms budget. It reports the page and how much of the file it read. **This is what Q23 parks: its
  median is over budget on the owner's PC and its slowest query is over it in every run.**
- `engine:watch-load-no-watch` and `engine:watch-load` - the core load's 300 warm-up and 1,001 measured ticks
  at its own world size with the debug-run checks on, once with no watch and once with one watch on a field a
  system writes every tick. Both in the same bench run; the watched one carries
  `AddedCostLimit(WatchLoadNoWatchName, PercentOfItsMedian: 5)`, so the suite fails it when its median is
  more than 5 per cent above the unwatched median (A25). Its counts report the watch's own numbers.

`ACoreLoadWorldFilledToSize` gained a `checksStoreAccess` parameter (a watch is refused without the checks),
which is the only change to an existing scenario.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 31.4 s (build 8.5 s, fast tests 19.3 s, guard
scan 3.5 s). `dotnet test tests/Economicon.Cli.Tests -c Release --filter "FullyQualifiedName~WatchLoad"` 3 of
3 passed. `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~UnknownVerb"` 1 of 1
passed in 76 ms (the CI fix below).

Each criterion against the test that proves it:

1. `Scenarios_TheEnginesSuite_HoldLiveQueryAtAMillionRowsAndTheQueryBudget` and
   `Scenarios_TheEnginesSuite_HoldSnapshotQueryAtAutosaveLoadsWorldAndTheQueryBudget` assert each scenario's
   world size, tick counts and that all three parts of its budget are the goal's 100 ms;
   `Bench_TheEnginesSuite_RunsEveryTickOfLiveQuery_AndReportsThePageItAnswered` and
   `Bench_TheEnginesSuite_RunsEveryTickOfSnapshotQuery_AndReadsTheWholeFileForItsPage` run each scenario
   through `econ bench --json` and assert what it produced. The snapshot scenario's own
   `SnapshotQueryFileBytes` and `SnapshotQueryBytesRead` are what the produced line reports, so "how much of
   the file the query read" is measured, not assumed.
2. `Scenarios_TheWatchPair_RunCoreLoadsTicksAndHoldTheWatchToFivePerCentOfTheUnwatchedMedian` asserts the
   pair's shape and the 5 per cent limit against the unwatched scenario by name;
   `BenchJson_TheWatchPair_LogsOneChangeATickWatchedAndNoneUnwatchedWithTheChecksOn` runs both in one bench
   run and asserts exit 0, 1,301 changes logged watched and none unwatched, a ring-wrapped change count, the
   watched scenario's `addedCost.overScenario` naming the unwatched one, the unwatched scenario's `addedCost`
   being null, the checks being on, the live entity count, and zero bytes allocated by either.
3. Measured below. **Not met for `engine:snapshot-query`**, which is Q23; met for the other three, whose
   baselines for this PC are committed in `benchmarks/baselines.jsonl` (commit `48547b0`), nothing
   re-recorded.
4. Measured below.
5. The nightly job needs no change, proved rather than assumed: `.github/workflows/nightly.yml` runs
   `econ bench engine --against "$AGAINST" --json` over the whole suite and names no scenario, so the three
   new scenarios are in that job as of this commit. `econ bench engine --json` reports each query's median,
   99th percentile and maximum beside its budget, and the watch's overhead as the watched scenario's
   `addedCost` block with the allowance beside it (excerpt below).

**The numbers, on the owner's PC (`AMD Ryzen 9 9950X3D`, x64, Windows, 16 logical processors, Release, the
suite's processors 16-31), five `econ bench engine --record --json` runs with the machine quiet (3.0 to 4.1
per cent CPU, `Get-Counter '\Processor(_Total)\% Processor Time'`):**

| scenario | median | 99th percentile | maximum | allocated |
|---|---|---|---|---|
| `engine:live-query` | 3.8 to 4.3 us | 5.6 to 10.1 us | 6.9 to 55.1 us | 5,376 B a query, allowance 6,144 B |
| `engine:snapshot-query` | 94.8 to 125.4 ms | 105.4 to 342.3 ms | same as the 99th | 134.6 MB a query |
| `engine:watch-load-no-watch` | 1.689 to 2.338 ms | 1.850 to 14.146 ms | 2.105 to 44.317 ms | 0 B |
| `engine:watch-load` | 1.691 to 2.323 ms | 1.839 to 36.316 ms | 1.940 to 56.165 ms | 0 B |

Both queries answer `20 rows of 1000000, 458 bytes of JSON`; the snapshot query adds `read 7458384 of 7458384
bytes of the snapshot` - every query reads the whole file, which is Q23's cause.

The watch's own overhead, from the run where the PC was quietest (run 3, in which only `engine:publish-load`,
a pre-existing miss, and `engine:snapshot-query` failed): unwatched median 1,689,400 ns, watched median
1,691,100 ns, so the watch adds **1,700 ns a tick against the 84,470 ns the 5 per cent limit allows - 0.1 per
cent of a tick, 2 per cent of the allowance.** Across the five runs the added median was +377,200 (run 1),
-3,200, +1,700, -46,800 and -555,900 ns: three of five are negative, i.e. the watch is inside the run-to-run
noise of the same world. Run 1 is the one failure, and it is a hitch storm, not the watch: that run had 56
hitches on the watched scenario and an unwatched 99th percentile of 8.5 ms against the core load's 6.9 ms
budget, so 11 of the suite's 34 scenarios failed in it. goal.md (*Provisional budgets*) says a miss is
re-measured once the PC is quieter; the four quieter runs are -3,200 to +1,700 ns on the two clean ones. This
matches T4's standalone experiment (80 to 110 ns a tick, 0.005 per cent of the core load's median): the
mechanism costs one flag check a system, and the suite cannot resolve it above its own noise.

Baselines written on the fifth stored run of each scenario (`econ bench --record` stores one run an
invocation and writes the median of five):

| scenario | median | 99th percentile | maximum |
|---|---|---|---|
| `engine:live-query` | 4,300 ns | 6,600 ns | 7,700 ns |
| `engine:watch-load` | 1,903,600 ns | 2,175,700 ns | 2,444,300 ns |
| `engine:watch-load-no-watch` | 1,892,600 ns | 2,220,800 ns | 2,373,900 ns |

`engine:snapshot-query` has no baseline, and this is by design rather than by omission: `BenchCommand` stores
a run only when the only thing wrong with it is the missing baseline, so a scenario that fails its budget
records nothing. The `presentation:input-frame` line in the committed diff moved because the file is re-sorted
by name; its numbers are byte-identical.

The earlier five runs, taken while the owner was gaming (24 to 26 per cent CPU), are consistent and are why
the quiet ones were taken: live query 4.2 to 4.4 us, watch pair 1.89 to 2.25 ms, snapshot query 98.1 to 99.7
ms median with a 118.7 to 134.9 ms slowest query - the budget's maximum was missed in all five even there.

**Criterion 4, `econ bench engine --against 72192b2` (main's head), on the owner's PC in Release:** exit 0,
`34 scenarios: 34 passed, 0 failed, 4 of them not compared`. 12 pairs, each pair one pass of each build in its
own process, order drawn from seed 1285136380; the base build was built for the run.

The scenario criterion 4 is about is `engine:core-load`, which is the world the watch pair runs and which now
builds through the `checksStoreAccess` parameter this task added: **ratio 0.999, interval 0.994 to 1.075, base
median 1,685,500 ns against this build's 1,683,800 ns.** The suite judges a comparison by the median pair
ratio against a 5 per cent tolerance, which is stricter than the criterion's 10 per cent, and the watch
mechanism is not visible in it at all: 0.1 per cent faster, i.e. inside the noise. No other scenario moved
either; the widest ratio in the whole run is `engine:hash-load` at 1.032, and nothing failed.

The three new scenarios plus `engine:field-image` are the four "not compared": each is reported as `not
compared, 12 runs of this build measured`, because the base commit does not have them. A scenario only this
build has is still held to the zero-byte rule and its budget is reported, so `engine:snapshot-query` lists its
misses there (median over 100 ms in 4 of 12 runs, 99th percentile and maximum over it in all 12, 100.7 to
259.0 ms) without failing the comparison - which is what `ComparisonReport.cs` says in its own header line:
"this build's own runs are still held to the zero-byte rule; their times are reported against each scenario's
budget and do not fail a comparison". That is why the nightly A/B job stays green while Q23 is open, and why
the nightly job is not what will catch a snapshot-query regression: the recorded baseline will be, once there
is one.

Eight pre-existing scenarios also report budget misses in their own runs of this comparison
(`engine:command-load`, `engine:content-load`, `engine:content-read`, `engine:core-load`, `engine:diag-load`,
`engine:dmath`, `engine:fixed-math`, `engine:hash-load`, `engine:rng-draws` and others), all of them 99th
percentile and maximum hitches concentrated in runs 3, 4, 7 and 8 of 12 - two builds' child processes
competing for the same 16 processors is not a quiet machine, which is exactly why this mode reports budgets
and judges ratios instead.

**Looked at by hand (`econ bench engine --json`, the quietest run).** The report says both query times and the
watch's overhead without anything added for them, which is criterion 5's second half:

```json
{"scenario":"engine:live-query","passes":true,"medianNanoseconds":4300,"percentile99Nanoseconds":7700,
 "maximumNanoseconds":8000,"hitches":0,"allocatedBytes":542976,"bytesAllowed":620544,
 "produced":"20 rows of 1000000, 458 bytes of JSON","addedCost":null}
{"scenario":"engine:snapshot-query","passes":false,"medianNanoseconds":94831900,
 "percentile99Nanoseconds":111002800,"maximumNanoseconds":111002800,"hitches":2,
 "allocatedBytes":2827249504,
 "produced":"20 rows of 1000000, 458 bytes of JSON, read 7458384 of 7458384 bytes of the snapshot",
 "failures":["engine:snapshot-query: the 99th percentile of 111002800 ns is over its budget of 100000000 ns.",
  "engine:snapshot-query: the maximum of 111002800 ns is over its budget of 100000000 ns.",
  "engine:snapshot-query: the baseline for this machine is missing, so nothing says whether it got slower.
   Record it on a quiet machine."]}
{"scenario":"engine:watch-load-no-watch","passes":true,"medianNanoseconds":1689400,
 "counts":{"liveEntityCount":100000,"watchedChangeCount":0,"watchedChangesLogged":0},"addedCost":null}
{"scenario":"engine:watch-load","passes":true,"medianNanoseconds":1691100,"allocatedBytes":0,
 "counts":{"liveEntityCount":100000,"watchedChangeCount":256,"watchedChangesLogged":1301},
 "addedCost":{"overScenario":"engine:watch-load-no-watch","medianNanoseconds":1700,
  "percentile99Nanoseconds":-10800,"maximumNanoseconds":-134300,"allowedMedianNanoseconds":84470}}
```

Three things worth reading off it by eye. The watched scenario's 99th percentile and maximum are *below* the
unwatched one's (-10,800 and -134,300 ns), which is what one flag check a system looks like against run-to-run
noise. `watchedChangeCount` is 256 and `watchedChangesLogged` is 1,301: the log is the 256-entry ring, which
wrapped five times over the 1,001 measured ticks plus the 300 warm-up ticks' last entries, so the watch sees
one change a tick and keeps the newest 256 - exactly T4's design, seen from outside. And the unwatched
scenario's counts are the same three names with zeros, so the pair is comparable number by number.

**The CI fix this session.** `tests/Economicon.Quality.Tests/EconProcessTests.cs` had the usage line for an
unknown verb written out in full, without the `inspect` verb T7 added, so the branch's full check was red on
all three runners for a stale expectation (`fix: name the inspect verb in econ's usage test`, `6ab136f`). It
is a quality-tier test, which runs only in the full check, which is why the fast check never saw it. The test
still asserts the whole line, exit 2, and nothing on stdout; only the expected verb list changed.

**Notes for review added by this task:** one.

- `tests : test removed or renamed: Scenarios_TheEnginesSuite_AllowFieldImageAloneAnyByteAtAll` - renamed to
  `Scenarios_TheEnginesSuite_AllowTheImageAndTheQueryTheBytesTheyWereMeasuredAt` and widened, because the
  "only the field image gets a byte allowance" rule it asserted is now "the field image and the live query do,
  at the bytes they were measured at" (A24). It asserts both numbers and that no other scenario has an
  allowance, so it still catches an allowance added to a world tick.

The other four notes (`PublicAPI.Unshipped.txt` for Core, Persistence and Sim, and
`tests/Economicon.Cli.Tests/InspectSummary.verified.txt`) are T1 to T7's and are explained in their entries.

### Follow-ups (not tasks)

- **The branch's full check stays red until Q23 is answered.** T5's standalone
  `SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`
  misses the same 100 ms ceiling on every runner, and by much more than on the owner's PC: 360.4 ms on
  windows-latest, 603.0 ms on macos-latest, 808.2 ms on ubuntu-latest (run 49011170404). Whatever Q23 decides
  has to cover that test too, and a budget raised to fit the owner's PC would not fit CI.
- The `compare-trails` job's `digest-mismatch: error` on this branch is **not this branch's**: `main`'s own
  runs 49009102880 and 49001025670 fail the same job, along with unrelated render tests from the
  m4-render-core work. Nothing in T9 touches a hash trail.
- A Release build cannot run while `econ bench --against` is running: the comparison's child processes hold
  `src/Economicon.Cli/bin/Release/net10.0/*.dll` and the build fails with MSB3027. Debug builds, and so the
  fast check, are unaffected. Worth knowing before the next long comparison.
- The live query's maximum was 55.1 us in one of the five runs against a 6.9 to 8.0 us maximum in the other
  four. A query is tens of microseconds, so one collection anywhere in the process lands on it; a budget of
  100 ms absorbs it four thousand times over, which is why it needs no handling.
- `engine:publish-load` missed its added-cost allowance in all five quiet runs (608 to 647 us against 500 us)
  and `engine:content-read` in four of five loaded runs (257 to 388 ms against 300 ms). Both are pre-existing
  and untouched by this goal; they belong to whoever owns those budgets.

## 2026-12-12 - T9 parked again on Q26: the chunk-wise snapshot read needs a format change

Q23's answer told T9 to build the chunk-wise read "via the existing index in `SnapshotChunks`/
`SnapshotChunkReader`", on the premise that the format already allows reading one store's chunks. It does
not, and the change that would is one the owner has to make: it reverses m2-snapshots' A3 and the test that
guards it. T9 stays `passes: false` with `blocked_by: "Q26"`; no code changed, no budget or baseline moved.

### Decision: can a page of one store be read out of a snapshot without changing the format? (T9, 2026-12-12)

**Options:**
- *Read only the chunks the page needs, format unchanged* (Q23's (a)). Impossible as written.
  `SnapshotChunkWriter` drives one `BrotliEncoder` across every chunk and only `Flush()`es between them, so
  a chunk depends on the whole stream before it. Measured: decoding chunk 3 or chunk 50 on its own returns
  `InvalidData` with 0 of 50,585 bytes taken. The index can walk the 140 chunk headers, but not decode one.
- *Decompress the prefix and discard it.* The grid store's four column slices sit at +0, +8, +16 and +24 MB of
  its byte form, so the default page of the last column needs nearly the whole file anyway; decompression is
  59.5 to 59.9 ms of the 70.4 to 71.0 ms read, so there is nothing left to win.
- *Independently compressed chunks, form version 1 to 2.* One chunk comes back in 0.407 ms at 256 KiB and the
  save grows by 2 bytes (7,456,123 to 7,456,125 on 7.46 MB), but each chunk needs its own encoder (32 B) and
  its own decoder, and compression goes 84 to 105 ms. 32 B per chunk per save grows with the world, which is
  exactly what `AutosaveLoadAllocationTests.cs:50` forbids and what m2-snapshots' goal.md asked for.
- *A fixed number of independent pieces per store.* Allocation per save stays flat, but a piece's size grows
  with the world, so the page read does too: arithmetic off the two measured rates puts a 2 MB piece at
  ~3.3 ms here and ~44 ms at CI's rate, passing today and failing on a world four times this one.
- *Large stores uncompressed.* Sub-millisecond page read, no allocation change, and this save goes 7.5 MB to
  36.5 MB (~4.9x) - every autosave the owner keeps.

**Sources:** three throwaway harnesses run in Release on the owner's PC this session (deleted afterwards; the
numbers are the record). `autosave-load`'s snapshot: 7,458,384 bytes on disk, 36,524,845 bytes of state,
140 chunks of 256 KiB.

| Measurement | Number |
|---|---|
| `SavedWorld.ReadFrom`, warm | 70.4 / 70.8 / 71.0 ms |
| of which Brotli decompression | 59.5 / 59.8 / 59.9 ms |
| of which chunk hashing | 0.57 to 0.58 ms |
| restore into a world plus the page's JSON | 5.2 / 5.6 / 6.9 ms |
| chunk 3 and chunk 50 decoded alone | `InvalidData`, 0 of 50,585 bytes taken |
| one stream, 256 KiB (today) | 7,456,123 bytes, compress 84 ms, 256 B per save |
| independent 64 KiB | 558 chunks, 7,475,275 bytes, 86 ms, 17,856 B, one chunk back 0.102 ms |
| independent 256 KiB | 140 chunks, 7,456,125 bytes, 105 ms, 4,480 B, one chunk back 0.407 ms |
| independent 1 MiB | 35 chunks, 7,460,153 bytes, 103 ms, 1,120 B, one chunk back 1.781 ms |
| independent 4 MiB | 9 chunks, 7,454,800 bytes, 98 ms, 288 B, one chunk back 7.541 ms |
| a finished `BrotliEncoder` handed the next chunk | `InvalidData` |
| one `BrotliDecoder` over two independent chunks | second returns `Done` with the wrong bytes |
| 140 encoders / 140 decoders | 4,480 B each way, 32 B per instance |

**Chosen:** park it as Q26, recommending the independently compressed chunks. The per-chunk encoder is
irreducible (a finished encoder cannot be reused, and a decoder cannot be reused across independent chunks),
so the page read can only get cheap by letting allocation per save grow with the chunk count. That trade is
the owner's twice over: it reverses a decision he has (m2-snapshots A3, "background allocation per save
reported and not growing with world size") and it means rewriting
`AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave`,
whose comment names this exact change as the bug it catches. Rewriting a test so the work passes is the
owner's call (workflow doc, *Stop for the owner*), and Q23's own answer provides for coming back: "if the
measured result after the chunk-wise read still misses 100 ms, park it again as a new question with the
numbers."

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` green in 88.4 s (build 37.8 s, fast tests 33.1 s,
guard scan 17.5 s) before the harnesses, and green again after they were deleted (below). The five
"Notes for review" lines are T1 to T7's and already have their reasons in those entries; this session added
none. Nothing was looked at through `econ` this session because nothing was built: the last measured
`engine:snapshot-query` numbers stand as recorded in Q23 and in T9's earlier entry.

### Follow-ups (not tasks)

- The whole goal is now stuck: T10 depends on T9, and T9 waits on Q26. Nothing else is workable.
- If Q26 goes to independent chunks, the read side needs a partial-restore seam as well as the format change:
  `TableStore.ReadBytes` refuses anything but the store's whole byte form (`TableStore.ReadBack.cs`,
  `CheckedReaderOver`), and `SavedWorldStateJson.Write` restores the whole world before writing the page.
- A `BrotliDecoder` reused across two independently compressed streams returns `Done` with wrong bytes rather
  than an error. Whatever reads independent chunks must make a decoder per chunk; worth a test if that lands.

## 2026-12-15 - T9 done: a snapshot query reads the chunks its page sits in, and every budget is baselined

Q26's answer (a) built: a snapshot's chunks are compressed independently (form version 2), the snapshot opens
with a directory of where each store's bytes sit, and a query of a saved world restores one store's page out
of the one or two chunks that page's rows lie in. `engine:snapshot-query` is now **3.8 ms against the goal's
unchanged 100 ms budget**, 25 times faster than the 94.8 to 125.4 ms it was parked at, and it has a baseline
on the owner's PC. T9's five acceptance criteria are all met; nothing in the goal's budgets, tolerances or
stored baselines was loosened or re-recorded.

What changed, commit by commit (all pushed):

- `c66e07ad` **form version 1 to 2**: `SnapshotChunkWriter` gives every chunk its own `BrotliEncoder` and
  writes an uncompressed-count, compressed-count, `StateHash` header per chunk, so a chunk decodes without
  the stream before it; `SnapshotChunkReader` makes a decoder per chunk. A reader of a version 1 file is
  refused by version, as `SnapshotBytesRefusalTests` asserts.
- `c128b126` **the per-chunk allocation bound the owner approved**:
  `AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_AllocateOnTheWritingThreadOnlyForTheirChunks`
  asserts a save allocates no more on the writing thread than 32 bytes a chunk (the handle Brotli keeps its
  encoder state behind, measured), so a buffer, a copy of a chunk's bytes or a second object per chunk still
  fails it at the sixteen-times world.
- `57e06d39` **`SnapshotOpening`**: the uncompressed state begins with a store directory (count, then an
  offset and a length per store), so the bytes of one store are found without reading any other store's.
- `7d79b052` **`SnapshotChunkIndex` / `IndexedChunk` / `SnapshotChunkBytes`**: the chunk headers are walked
  from the file (16 bytes a chunk, no chunk body read) and a byte range of the uncompressed state is copied
  by decompressing only the chunks it crosses.
- `8064c4ef` **`TableStore.ReadRowsOfBytes` and the `StoreByteRange` seam**: a page of rows is restored from
  a table store's byte form by asking a delegate for the header and that page's slice of each column, so the
  caller fetches only those ranges.
- `7c958ddf` **`SavedWorldStateJson.WriteFrom`**: the query seam that puts the three together - open, find
  the store in the directory, read its page's chunks, answer. 17 tests in `SavedWorldPageQueryTests` and
  `SnapshotRangeTests`.
- `0e4e57ea` **the bench pass and the slow budget test use it**: `SnapshotQueryLoad.RunQuery` and
  `SnapshotQueryCostTests` go through `WriteFrom`, so what the scenario prices is the page, not the file.
- `d2ebd0e4` **the suite test holds it there**:
  `Bench_TheEnginesSuite_RunsEveryTickOfSnapshotQuery_AndReadsOnlyThePagesOwnChunks` asserts the query reads
  under a tenth of the file; before this round it asserted it read all of it.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 49.2 s (build 8.9 s, fast tests 32.0 s,
guard scan 8.3 s). The whole CLI project including its slow tier: `dotnet test tests/Economicon.Cli.Tests`
**1,308 passed, 0 failed, 0 skipped in 15 m 09 s**, which covers `SnapshotQueryCostTests`, the suite tests and
the per-chunk allocation bound. `dotnet test tests/Economicon.Cli.Tests --filter SnapshotQuery` 3 of 3 passed.

Each criterion against the test that proves it:

1 and 2 were met and recorded in the 2026-12-12 entry; neither scenario's shape changed this round, and
`Scenarios_TheEnginesSuite_HoldSnapshotQueryAtAutosaveLoadsWorldAndTheQueryBudget` still asserts the three
parts of its budget are the goal's 100 ms.

3. **Met for all four scenarios now.** `engine:snapshot-query`'s median, 99th percentile and maximum are all
   inside 100 ms (below), it has a baseline on this PC, and
   `SnapshotQueryCostTests.Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget`
   passes in Debug at 3.6 to 3.7 ms a query (it ran at 94 to 125 ms before), printing
   `Snapshot file 7459683 bytes, of which the query read 410196`. The cross-platform half of Q23's follow-up
   is answered by the same change: the test was 360 ms on windows-latest, 603 ms on macos-latest and 808 ms on
   ubuntu-latest because every runner decompressed 36.5 MB; it now decompresses the page's chunks, so the work
   CI does is a 400 KB read, not a 7.5 MB one.
4. Below: `econ bench engine --against f14737a8` (main's head).
5. Met and recorded on 2026-12-12; the nightly job names no scenario, so it carries all three.

**The numbers, on the owner's PC** (`AMD Ryzen 9 9950X3D`, x64, Windows, 16 logical processors, Release, the
suite's processors 16-31), five `econ bench engine --record --json` runs with the machine at 11 to 25 per cent
CPU, then one verification pass with it quiet (1 to 2 per cent):

| run | median | 99th percentile | maximum | hitches | allocated |
|---|---|---|---|---|---|
| 1 | 3.862 ms | 4.521 ms | 4.521 ms | 0 | 7,300,608 B |
| 2 | 3.816 ms | 4.105 ms | 4.105 ms | 0 | 7,300,608 B |
| 3 | 3.829 ms | 3.962 ms | 3.962 ms | 0 | 7,300,608 B |
| 4 | 3.834 ms | 4.357 ms | 4.357 ms | 0 | 7,300,608 B |
| 5 | 3.771 ms | 44.295 ms | 44.295 ms | 0 | 7,301,056 B |

Every run reports `20 rows of 1000000, 458 bytes of JSON, read 410196 of 7459683 bytes of the snapshot`: the
page costs **5.5 per cent of the file** where it used to cost 100 per cent. Against the parked numbers
(94.8 to 125.4 ms median, 105.4 to 342.3 ms 99th percentile, 134.6 MB a query, the whole 7,458,384 bytes
read): **25 times faster and 18 times less memory a query.** Run 5's 44.3 ms 99th percentile is one
collection landing on one of 21 queries - still well inside the 100 ms budget, and the only run of the six
with a hitch-sized maximum.

Baseline written on the fifth stored run (`econ bench --record` stores one run an invocation and writes the
median of five on the fifth); nothing else in `benchmarks/baselines.jsonl` moved, the diff is one added line:

| scenario | median | 99th percentile | maximum |
|---|---|---|---|
| `engine:snapshot-query` | 3,828,800 ns | 4,356,500 ns | 4,356,500 ns |

**Looked at by hand**, `econ bench engine --json` on the quiet PC: **exit 0, 35 scenarios, 35 passed, 0
failed** - the first clean run of the whole engine suite this goal has had. `engine:snapshot-query` came in at
3.763 ms median (-1.7 per cent against its new baseline) and 3.918 ms at the 99th (-10.1 per cent), with
`engine:live-query` at 2.7 us, the watch pair at 1.626 ms watched against 1.631 ms unwatched (the watch
**-4,400 ns a tick** against the 81,530 ns its 5 per cent limit allows, i.e. still inside the noise of the
same world) and `engine:autosave-load` at 1.694 ms, which is the scenario the format change could have slowed
and did not (-2.0 per cent against its baseline, 0 bytes a tick).

### Decision: how a saved world's page finds its bytes (T9, 2026-12-15)

The format change itself was the owner's (Q26 (a)); what it does not settle is where a snapshot says a store's
bytes are, and how a page gets from there to the chunks it needs. The park entry of 2026-12-12 holds the
measurements that ruled out the alternatives to independent chunks; these are the choices made inside (a).

**Options:**
- *A store directory in the opening of the uncompressed state* (count, then an offset and a length a store),
  written before the tick, the seed and the stores themselves. The directory is in the first chunk, so one
  chunk read finds every store, and offsets are into the uncompressed state, which is what a chunk index can
  turn into chunk numbers. Costs 4 bytes plus 12 a store (the seven-store replay world's uncompressed state went 956 to 1,044 bytes,
  which is the 88 of a directory of seven and nothing else).
- *A directory in a trailer*, the way a zip's central directory sits at the end. Finds the stores with one
  read too, but the last chunk has to be read before the first, and the writer cannot stream the opening
  before it knows every length, which is a second pass over the state it already holds in one buffer.
- *No directory: walk the stores*. Every store's mark and length is already in the stream, so a reader could
  skip store by store - but each skip needs that store's chunk, so finding the fourth store decompresses the
  first three. That is the prefix option the park entry measured at 59.5 to 59.9 ms, i.e. the thing being
  fixed.
- For the page itself: *a delegate asked for the ranges it needs* (`StoreByteRange`) against *handing the
  store reader the whole byte form*. The whole form is the 36.5 MB being avoided; the delegate lets
  `TableStore` name the header and the page's slice of each column and lets the snapshot side decide how to
  fetch them, which is one seam and no new interface (`.claude/rules/code-quality.md`).

**Sources:** the three Release harnesses of 2026-12-12 (numbers in that entry), plus this round's own
measurements: the snapshot grew 7,458,384 to 7,459,683 bytes (+1,299 bytes, 0.02 per cent) with the directory
and the per-chunk headers, a page read touches 410,196 of those bytes, and `engine:autosave-load` is -2.0 per
cent against its baseline, so neither the save nor the load path paid for it.

**Chosen:** the directory in the opening, offsets into the uncompressed state, and the range delegate. It
makes the page read two decompressions (the chunk the directory is in, then the one or two the rows are in),
it needs no second pass over the state at write time, and it keeps the store's own byte form unchanged - a
reader of a whole store reads exactly what it read before: in the re-recorded `InspectSummary` golden every
store's byte count and hash is unchanged, and what moved is the framing (form version 1 to 2, 4 chunks to 5)
and the directory.

**Criterion 4, `econ bench engine --against f14737a8` (main's head), on the owner's PC in Release: exit 0,
35 scenarios, 35 passed, 0 failed, 4 of them not compared.** 12 pairs a scenario, each pair one pass of each
build in its own process, order drawn from seed 459359434, the base build taken from the per-commit cache and
rebuilt for this run; 24 minutes end to end, with another session's test run on the machine for part of it.

The scenario the criterion is about is `engine:core-load`, the world the watch pair runs: **median ratio
0.979, interval 0.860 to 1.015, base median 1,351,600 ns against this build's 1,323,600 ns** - 2.1 per cent
*faster*, inside the criterion's 10 per cent and inside the suite's own stricter 5 per cent tolerance. The one
pre-existing scenario this goal's format change could have slowed is `engine:autosave-load`, which writes the
snapshots: **ratio 1.006, interval 0.912 to 1.091, 1,908,200 ns against 1,919,600 ns** - 0.6 per cent, i.e.
nothing, so compressing each chunk on its own costs the tick that triggers a save no measurable time. The
widest ratio in the run is `engine:content-read` at 1.291 with an interval of 0.690 to 1.761, which is a
scenario of a fifth of a second whose own budget it misses on a loaded PC whatever build runs it; nothing
failed the tolerance.

The four "not compared" are the goal's three new scenarios plus `engine:field-image`, which the base commit
does not have. Worth reading: **`engine:snapshot-query` reports no broken budget in any of its 12 runs of this
comparison**, where the 2026-12-12 comparison listed misses in all 12 (median over 100 ms in 4 of them, 99th
percentile and maximum over it in every one, 100.7 to 259.0 ms). `engine:live-query` is clean too. The watch
pair lists hitch-sized 99th percentiles and maximums in runs 1, 2, 3 and 5 - both halves of the pair, by
similar amounts, which is two builds' processes sharing 16 processors and not the watch.

**Notes for review added by this task:** two renames and four open files, each for the reason below.

- `tests : test removed or renamed: Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave`
  - rewritten as `..._AllocateOnTheWritingThreadOnlyForTheirChunks`, which is exactly what the owner's Q26
  answer directed: the flat bound becomes a fixed amount plus 32 bytes a chunk. It still fails on a buffer, a
  copy of a chunk's bytes, or a second object a chunk, all of which pass the bound at the sixteen-times world,
  and that is spelled out in the test's own comment.
- `tests : test removed or renamed: Bench_TheEnginesSuite_RunsEveryTickOfSnapshotQuery_AndReadsTheWholeFileForItsPage`
  - renamed to `..._AndReadsOnlyThePagesOwnChunks` and its assertion inverted, because the behavior it pins
  changed: it asserted the query read every byte of the file (`bytesRead == fileBytes`), which is the thing
  this task removed. It now asserts the query reads under a tenth of the file, so it fails if a page read ever
  goes back to the whole snapshot.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` - one line, `SavedWorldStateJson.WriteFrom`: the query
  seam a host or a mod uses to answer a page out of a snapshot file.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - three lines, `StoreByteRange` and
  `TableStore.ReadRowsOfBytes`: the seam that restores a page of rows from a store's byte form. The chunk
  framing and the chunk index stay internal and are reached by their tests through an `InternalsVisibleTo` in
  `Economicon.Persistence.csproj` (no note of its own), because what a page read costs is which chunks it
  takes, which the public API does not show.
- `tests/Economicon.Cli.Tests/InspectSummary.verified.txt` - re-recorded for form version 2: the uncompressed
  state grew 956 to 1,044 bytes (the store directory) and the chunk list went 4 chunks to 5. Every store's
  byte count and hash in it is unchanged, which is the point: the store byte forms did not move.
- `tests/Economicon.Persistence.Tests/Replay.SnapshotBytes.verified.txt` - re-recorded for the same reason:
  `form version 1` to `form version 2`, world chunk 425 to 489 bytes, and the two framing hashes with it.

### Follow-ups (not tasks)

- `engine:snapshot-query` still carries `MayAllocate = true`: a query decompresses the opening and its page's
  chunks into buffers of their own, so it cannot be held to a tick's zero bytes. Now that a query allocates
  7.30 MB instead of 134.6 MB, it could carry a measured byte allowance the way `engine:live-query` does
  (A24) instead, and then a regression in what a page decompresses would fail the suite. Not needed for any
  *Done when* item, so it is not a task.
- `econ inspect`'s query path still restores the whole world (`InspectCommand.cs:150-210`, through
  `SnapshotWorld.Restoring`), because unlike the bench pass it has no live world to read a page into. It is a
  one-off command at human speed, so nothing in the goal asks it to be fast, but the seam `WriteFrom` added is
  what it would use.
- A page read decompresses the chunk the store directory is in and then the page's chunks. On this world that
  is 410,196 bytes of 7,459,683; on a world whose stores are many times larger the directory's chunk is the
  same 256 KiB, so the cost stays the page's own chunks plus one.
- `engine:content-read`, `engine:rules-load` and `engine:serialize-load` missed their own budgets in the
  loaded verification pass (1.133 s against 0.300 s, 3.07 ms against 2.90 ms, 28.5 ms maximum against 0.3 ms)
  and came back clean on the quiet one. Pre-existing and untouched by this goal.

## 2026-12-15 - T10 done: a mod reaches the queries, the image and the watches, looked at by hand

`tests/Economicon.Cli.Tests/TestModQueryAndWatchTests.cs` (new, 10 cases, 87 ms) proves on the stand-in mod
what the goal promises a mod, through the public API alone and with nothing of the engine's knowing the mod:

- **Criterion 1, the same bytes live and from a snapshot.** `Write_AQueryOfTheModsOwnState_GivesTheSameBytes
  LiveAndFromItsSnapshot` runs the mod's five modules two ticks, writes a snapshot in 256-byte chunks, reads
  it back under the bounded reader into a second world, and asserts `SavedWorldStateJson.Write` gives the same
  UTF-8 bytes as `WorldStateJson.Write` on the live world, for eight queries by `pack:name`: a page, a row and
  a field of the mod's table store (`testmod:desk`), a page of its stockroom (`testmod:stock`), a page of its
  grid store (`testmod:floor`), and every component, the mod's own component and one field of that component
  of the mod's first entity (`0#1`). `Write_AQueryOfTheModsStockroom_IsThePageOfItsShelvesWithItsTotalAndNext
  Page` pins the JSON itself, so the two sides cannot agree on something wrong: `{"query":"testmod:stock",
  "shape":"store","store":"testmod:stock","columns":["long"],"total":4,"from":0,"rows":[[1],[2]],"next":2}` -
  the mod's four shelves, its own page limit of two, and the next page's index.
- **Criterion 3, the watch names the mod's system and the mod's module.** `Watch_OfAFieldOfTheModsStore_Logs
  TheChangeItsOwnSystemMadeNamingTheSystemAndItsModule` watches `testmod:stock/0/0`, advances one tick, and
  reads one change: tick 0, system `StockroomModule.System`, module `StockroomModule.Named`, the watched query
  back unchanged, 0 before and 1 after - which is the mod's delivery system putting shelf+1 crates on shelf 0.
  `RunWatchTests` already proves the same through `econ run --watch`'s `log.jsonl`; this one is the in-process
  public API a game or a tool would use.
- **Criterion 2 was already proved and is not duplicated.** `InspectImageTests.cs:54` (T8) writes a snapshot
  holding the mod's grid store, runs `econ inspect testmod:floor --image`, reads the PNG back with the test
  side's own decoder and asserts every pixel equals what the public mapping gives that cell
  (`PixelsOf(FloorModule.WarmthAfter(FewTicks))`). A second test of the same thing would be the near-duplicate
  `.claude/rules/tests.md` forbids, so this criterion is met by citing it.

**The new tests catch a real bug, shown by breaking the code.** Two mutations, one in each half of what they
cover: in `src/Economicon.Sim/Watches.cs` the module handed to `Compare` became the entities module instead of
`_world.GetModule(order)`, and in `src/Economicon.Persistence/SavedWorldStateJson.cs:51` the restored world
took one extra tick before being queried. The filtered run went from `Passed: 10` to **`Failed: 8, Passed: 2`**
- every byte-equality case and the watch case - and came back to 10 green when both mutations were reverted
(`git checkout --`, no stash). So the file fails on a watch that names the wrong module and on a snapshot
query that answers from a world one tick off, which is exactly what it is for.

**Criterion 4, no engine file names the mod.** Both commands print nothing and exit 1 (no match):

```
$ git grep -In -i testmod -- src/
exit=1
$ git ls-files src/ | grep -i testmod
exit=1
```

The mod lives in `testmods/TestMod` and is reached only by the test projects and the CLI's test catalog;
`tests/Economicon.Quality.Tests/EngineSourcesNameNoModTests.cs` keeps it that way on every run.

**Criterion 4, the game repo's gate against this worktree.** Run from `../tradegame-game` with `EngineRoot`
pointed at this checkout (its `Directory.Build.props` is written for exactly that), so the game built against
this goal's engine and not against `main`'s:

```
$ EngineRoot=".../economicon--m2-queries-watches/" pwsh -NoProfile -File .../economicon--m2-queries-watches/scripts/check.ps1 -Full
[ok  ] build            12.3s
[ok  ] tests (all)       9.0s
[ok  ] guard scan        0.2s
GREEN in 21.4s
$ git -C ../tradegame-game status --porcelain      # prints nothing
```

Nothing in that repo changed: its only engine reference is `$(EngineRoot)src/Economicon.Core`, and this
goal's public API additions are all additive, so a game that never asked for a query, an image or a watch
still builds and passes untouched.

**Criterion 5, the owner's five check steps, run by hand on this PC (2026-12-15).**

1. `econ run scenarios/autosave-load.json --snapshot --json` - **exit 0**, run `20261215-082327-717ca3`,
   `"pass":true`, 200 ticks, 13 systems, 4 of 4 assertions, 0 errors, and the run folder names the file it
   kept: `"snapshot":"world.snapshot"` beside `report.json` and `replay.erpl`.
2. `econ inspect runs/20261215-082327-717ca3/world.snapshot --json` - **exit 0**: `"tick":200`,
   36,524,945 uncompressed bytes, 8 stores listed with their bytes and hashes (`engine:autosave-grid` is
   32,000,024 of them), 140 chunks and the `engine:stores` id section with its 8 names.
3. The same snapshot with a query, `... world.snapshot engine:autosave-grid --json` - **exit 0**:
   `"total":1000000`, four `long` columns, the default page of 20 rows (`[0,1,2,3]`, `[7,8,9,10]`, ... ) and
   `"next":20`. That is a page of a million-row store read out of a 36.5 MB snapshot at human speed.
4. The same store as a picture, `... engine:autosave-grid --image tmp/t10/out.png --json` - **exit 0**, and
   the description it printed: 1000x1000, `"elementType":"long"`, minimum 0, maximum 6,999,993, mapping
   `viridis-9` with its nine stops. **The PNG, opened and looked at:** a 1000x1000 image, 9,614 bytes, that is
   a smooth vertical ramp - deep purple at the top through blue, teal and green to yellow along the bottom
   edge - and flat from left to right. That is the store itself: its value rises by 7 along a row and by about
   7,000 down a column, so the colour has to change a thousand times faster down than across, and it does.
5. `econ bench engine --json` in Release on a quiet PC - **exit 0, 35 scenarios, 35 passed, 0 failed**, on the
   16-core Ryzen 9 9950X3D, processors 16-31. The four lines the goal's budgets are about:

   | scenario | median | 99th | maximum | bytes | budget |
   |---|---|---|---|---|---|
   | `engine:live-query` | 2,600 ns | 3,600 ns | 5,700 ns | 542,976 of 620,544 allowed | query <= 100 ms |
   | `engine:snapshot-query` | 3,701,700 ns | 3,732,800 ns | 3,732,800 ns | 7,300,608 | query <= 100 ms |
   | `engine:watch-load-no-watch` | 1,581,500 ns | 1,761,400 ns | 2,041,600 ns | 0 | - |
   | `engine:watch-load` | 1,581,500 ns | 1,802,200 ns | 1,948,100 ns | 0 | one watch <= 5 % |

   A default page of a million-row store is **0.0026 ms live and 3.7 ms from the snapshot**, both about 1/27
   of the 100 ms budget, and each is faster than its own baseline (-39.5 % and -3.3 %). **One watch costs
   nothing measurable: the two watch medians are the same 1,581,500 ns**, i.e. 0.0 % of the 5 % allowed, with
   the watch run's 99th percentile 2.3 % above the other's and its maximum 4.6 % below - the spread of two
   runs of the same world. `engine:core-load`, the world the watch pair is built on, is -30.1 % against its
   baseline in the same run.

**A benchmark run on a loaded PC is not evidence.** The first `econ bench engine --json` of this session ran
while the Stop hook's own `check.ps1` was building and testing on the same machine: it reported 16 of 35
scenarios failing their budgets, with `engine:core-load`'s 99th percentile at 34.6 ms against a 6.9 ms budget
(+1,434 % against its baseline) and `engine:defs-lookup`'s maximum at 179 ms. The goal's own four scenarios
passed even there (`snapshot-query` -0.9 %, `live-query` -37.2 %, the watch pair -17.1 % and -14.7 %), and the
quiet re-run above has all 35 green with nothing touched in between. Nothing was changed and no budget was
moved; the quiet run is the one quoted. Same with the fast check: the Stop hook's run during the benchmark
failed two unrelated tests on time only (`UseCamera_FrameAfterFrameWithACameraThatMoves_AllocatesNothing`
3.5 s, `Bench_AScenarioWhoseChunksAllocateOnItsWorkers_FailsOnThoseBytes_AndExitsOne` 3.3 s), and the quiet
run has them green. An earlier cold-start run failed
`Draw_AFontAModReplaces_LaysOutAndDrawsWithTheModsFileAndNotTheBasePacks` the same way (3.9 s, 111 ms when run
alone); it comes from commit `2153d8e3`, an ancestor of `main`, so it is not this goal's.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `[ok] build 7.8s`, `[ok] tests (fast) 21.1s`,
`[ok] guard scan 3.3s`, **GREEN in 32.1s**. `dotnet test tests/Economicon.Cli.Tests --filter
"FullyQualifiedName~TestModQueryAndWatchTests"` - `Passed: 10, Total: 10, Duration: 87 ms`.

**Notes for review added by this task:** none. The seven the check lists are T7 to T9's and each already has
its reason above.

### Follow-ups (not tasks)

- `RunWatchTests` checks the system id in `log.jsonl` but not the `module` field beside it; the new in-process
  test covers the module, so nothing is unproved, but the CLI's own line could assert both.
- The run this session left in `runs/` (`20261215-082327-717ca3`, 36.5 MB) and `tmp/t10/` are scratch; `runs/`
  and `tmp/` are ignored, so nothing of them is committed.

## Adversary round 1 (2026-12-15, commit cc397412)

**Verdict: SHIP.** No finding: no goal item unmet, no wrong answer for an input the goal's use reaches, no
broken budget, no divergence between runs, nothing a mod cannot reach, nothing an agent cannot see, no crossed
guardrail. It ran `check.ps1 -Full` itself in a detached worktree at `cc397412` on a quiet PC: **GREEN in
557.8s** (build 10.8s, tests (all) 543.6s, guard scan 3.4s).

What it proved for itself, beyond re-reading the tests: the snapshot-query budget (quiet median 3.9 ms,
slowest 5.6 ms against 100 ms, reading 410,196 of the 7,459,683-byte snapshot, so the per-chunk read really
is a page's worth and not the file); the watch cost in three alternating pairs of real `econ run core-load`
runs (medians 1.4418/1.4336, 1.4254/1.4254, 1.4172/1.4254 ms, within noise of each other); determinism of the
watch log across `--threads 1 / 4 / 16` (byte-identical, 400 lines, equal hashes) and an unchanged `hashTrail`
with a watch set; three mutations reverted one at a time, each killed by a named test; all six committed
scenario files still `pass:true`; the `econ inspect` bounds (`--limit 0`, `--limit 1001`, `--limit abc`,
`--from -1`, `--from 2147483648` exit 2; `--from 65536` exits 1 naming the row count); thirteen malformed
queries each exiting 2 naming the wrong part; the 300-watch overflow draining cleanly (51,200 lines, 256 a
tick, no crash, no duplicate); and `git grep -il testmod -- src/` finding no engine file.

**Its gate run under load, like ours.** Its first `check.ps1 -Full` - taken while its own Release build and
million-row CLI probes competed for the machine - was red on `SnapshotQueryCostTests` (108.76 ms) and the
pre-existing `BaseBuildCacheTests` child-build timeout; both passed alone on a quiet PC. This session saw the
same thing from the other side: our `-Full` ran at the same time as the adversary's and came back red on four
tests, every one of them a clock or a child process losing the machine - `SnapshotQueryCostTests` at 138.45 ms
(3.8 to 5.6 ms quiet), `PublicationAllocationTests.Advance_...AllocatesNothingOnTheSimThread` with its reader
thread never scheduled (`reader.Takes` 0), `Replace_OfTextTheFileDoesNotHold_Throws` with `git add --all`
stopped at 60 s, and `Of_ACommitWithTheCacheFolderReachedThroughALink_...` with its base build stopped at
120 s. None of the four is in code this goal touches except the snapshot-query assert, and the quiet re-run is
the one quoted under *Evidence* below. Nothing was changed and no budget was moved.

**Findings:** none to act on. Its nine non-blocking notes and three risks become follow-ups, below; no task is
added and no question is parked.

### Follow-ups from round 1 (not tasks)

- **The snapshot-query assert has no tolerance.** `SnapshotQueryCostTests` judges the *slowest* of nine
  file-backed queries against the flat 100 ms budget. Quiet it runs at 3.8 to 5.6 ms (a 25x margin), but both
  this session and the adversary pushed it over 100 ms purely by loading the PC, so it is the fast-gate assert
  most likely to go red while the engine is fine. The repo's own `hitchLimit` pattern tolerates outliers;
  judging the median, or allowing one outlier, would cost nothing. Not done here: judging a budget by a
  different statistic is the owner's call (workflow doc, *Stop for the owner*), and this session is a review
  session. Listed for him in the summary.
- **`econ run` cannot raise `WorldBuilder.WatchedChangeCapacity`** (256). With 300 watches on changing rows,
  `report.json` honestly reports `changes 60000, logged 51200`, but nothing says which 8,800 were dropped or
  on which ticks (the earliest 44 of each tick's 300). A host or mod sets the capacity through the public
  builder, so this is a CLI convenience only.
- **Change attribution assumes stores are written inside systems.** A watch's values are compared after each
  writing system, so a write between ticks would be blamed on the next tick's first writing system. Nothing in
  the engine or the CLI writes a store between ticks today, so nothing reaches it; `m2-control-api`, which may
  add such a path, should carry the test.
- **Zero-padded row indexes normalize**: `engine:autosave-grid/007` answers `"query":"engine:autosave-grid/7"`.
  Consistent, and worth knowing when answers are diffed as text.
- `econ inspect <snapshot> <query>` still restores the whole world before answering
  (`src/Economicon.Cli/InspectCommand.cs:150`); the cheap `SavedWorldStateJson.WriteFrom` seam is used by the
  bench scenario and the tests. Already recorded above as a follow-up; `inspect` is a human-speed command and
  no goal item asks it to be fast.

The adversary also confirmed what this goal already recorded: the guard notes each have their reason (lines
1097 and 1352-1358), no `quality/`, `.claude/`, `scripts/`, `.github/` or licensing file is touched anywhere
in the diff, four new baselines are added with no existing one re-recorded, and the owner-facing text in
goal.md and status.md carries no ids, paths, code identifiers or test jargon.

### The finishing gates (2026-12-15)

- `check.ps1 -Full` at `cc397412`, quiet PC: **GREEN in 669.0s** (build 35.9s, tests (all) 629.5s, guard scan
  3.5s), with the seven notes above. Its first run, taken while the adversary's own gate and probes held the
  machine, was red on four clock-and-child-process tests; see *Adversary round 1*.
- **Before and after** (goal.md, *Developer loop*): the same gate at the merge base with `main` (`113355a6`), in
  a detached worktree on the same quiet PC, had `tests (all)` at **629.1s** against this branch's **629.5s** -
  the goal's new tests cost the full gate nothing measurable. Its build was 50.8s cold against 35.9s warm, which
  is the cold worktree. That base run was itself red on
  `Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave` (256 bytes against 32), a
  pre-existing allocation measurement CI passes on `main` at that commit and that this branch rewrites under
  Q26; it does not touch the timing. The worktree was removed afterwards.
- **CI on the branch head** `cc397412`, run 49498465248: **success** - `check (windows-latest)`,
  `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`.
