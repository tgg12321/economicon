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
