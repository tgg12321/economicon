# Looking inside a world: the query form, bounded state queries on a live world and a snapshot, `econ inspect` with `--image`, the run option that keeps a snapshot, and watches in debug runs

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-12, drafted by Claude under the owner's approval of 2026-12-12 (he reviews decisions after the fact), from the approved epic's Breakdown (child 12). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Looking inside a world
**Summary:** Claude can ask about any part of a running or saved world and get short pages of answers with totals, even for huge tables. Grids come out as pictures. Claude can also watch one value and see each time it changes, when, and what changed it.
**You'll get:**
- Any part of a world read as short pages, even huge tables
- The same answers from a running world and from its saved copy
- A picture of any grid in a saved world, one command away
- Each change to a watched value, with when and what changed it

## Why
Principle 7 and design §9 ask that Claude can query and see a world without a human: state queries (stores,
entities, defs, metric series) from a snapshot or a live world, field images, and watches that log each change
of a chosen entity or field with tick and system in debug runs, with every output bounded (a compact default, a
limit, a total, paging). Design §9 gives `econ inspect <snapshot> <query>`, and `--image` for a field image. The
epic's **Visibility** item asks for bounded listings with a test on a 1,000,000-row store, and its **Mods** item
asks that TestMod's stores appear in queries and field images by `pack:name`.

Today a scenario assertion can name one value with the selector (`pack:name`, row or entity, field) from
`m2-run-reports`; `m2-snapshots` writes and reads back snapshots; `m2-field-images` turns a grid store's column
into a PNG. Nothing lists a world's stores (`m2-run-reports` follow-up: "`econ inspect` is where that belongs"),
nothing reads a page of a store, nothing opens a snapshot from the command line, and nothing watches a value.

This child unblocks `m2-control-api` (whose query, watch and field image methods expose these), M3's
`m3-world-content` (defs reached through these queries) and M5's game UI tools.

## Done when
Everything this goal uses is on `main`: all of M1 (with `hash-load` and `core-load`), `m2-binary-format`,
`m2-run-reports` (the selector, run folders, `report.json`), `m2-snapshots` (the snapshot and its read-back
form) and `m2-field-images` (the rasterizer and `GridStoreImage`). No item waits on another goal.
- [ ] **The query form.** One public form names what to read, extending the scenario assertion selector so there
      is one way to name state (epic *Decisions*): a store (its rows, paged), one row, one field of a row, an
      entity (its components and their fields), one field of an entity, and a metric series. Every store is
      named by `pack:name`.
      - Scenario assertions keep working unchanged: every committed scenario file runs with the same results.
        The selector's fixed three parts (`m2-run-reports` follow-up) give way to the query form's grammar.
      - A malformed query is refused with a message naming the part that is wrong and the form expected, one
        test per kind of mistake; a query naming a store, row, entity or field the world lacks is refused
        naming it.
      - The form is documented beside the scenario file format and listed by `econ help --json`.
- [ ] **Bounded live queries.** A public call answers a query on a live world, between ticks, as JSON.
      - **Every listing is bounded.** It has a default page size passed in by whoever builds the world or host,
        a limit the caller may set, the total, and a way to ask for the next page. A test queries a
        1,000,000-row store and gets exactly one default page plus the total (epic **Visibility**).
      - **Paging is complete and stable.** Walking every page of a store gives each row once, in a documented
        order, with a test.
      - **Values read as they are stored.** Each column's values are printed exactly (fixed-point numbers
        included), in the same way the scenario report prints them, documented; the JSON is the same on every
        machine and under the culture-neutral, `en-US` and `tr-TR` cultures.
      - **Metric series** are queried live (a snapshot does not hold them); a series is bounded the same way.
- [ ] **Queries on a snapshot and `econ inspect`.** The same queries answer on a snapshot read back from a file.
      - **The same JSON.** A test takes a snapshot of a world at a tick, queries the live world at that tick,
        then queries the snapshot, and gets byte-equal JSON for a table store, an entity and a grid store
        (the query half of the epic's **Claude at the controls** item).
      - **`econ inspect <snapshot> [<query>]`.** With no query it prints the snapshot's summary: tick, every
        store by `pack:name` with its size and hash, the ID table's sections and the chunks (promised by
        `m2-snapshots`). With a query it prints the bounded answer. `--json`, its exit codes and a test for
        every code it can give; listed in `econ help --json`. A snapshot that cannot be read is refused with
        `m2-snapshots`' bounded reader's error, naming where.
      - **The run option that keeps a snapshot.** `econ run` with that option writes a snapshot of the world at
        the end of the run into its run folder, named in `report.json` and `econ run --json`. A test runs a
        sample scenario with it and inspects the snapshot. Whether a tick other than the end can be chosen is
        the agents' call.
- [ ] **`econ inspect --image`.** `econ inspect <snapshot> <grid store and column> --image <file.png>` writes the
      grid store's column as a PNG through `m2-field-images`' rasterizer, and `--json` gives the image's
      description (store by `pack:name`, column, size, colour mapping and value range). A test reads the PNG
      back and checks its pixels against the store's values under the documented colour mapping. Asking for an
      image of a store that is not a grid, or a column that cannot be drawn, is refused naming why.
- [ ] **Watches.** In debug runs (the epic's meaning: on in Debug builds and in every test run, off in
      `econ bench`'s Release runs), a public call sets a watch on an entity, an entity's field, a row or a
      row's field, named with the query form.
      - **Each change is logged** with the tick, the system that made it (by its ID and module), the old value
        and the new one. A test makes two systems change one watched field on different ticks and reads both
        changes, each with its system. A field written with its own value is not a change.
      - **Visible from a run.** `econ run` can be given watches; their changes go to `log.jsonl` in the run
        folder, bounded and paged like any listing, and their count is in `report.json`.
      - **Off is cheap and loud.** With debug checks off, the tick reaches watches through one flag check per
        system, and progress.md cites the line. Asking for a watch while debug checks are off is refused with
        a message saying why, never ignored.
      - A watch on an entity that is removed logs the removal and then stays silent, with a test.
- [ ] **The query and watch budgets.** `econ bench` has the scenarios in *Performance*. On the owner's PC in
      Release each exits 0 within budget, with a newly committed baseline for that PC; the numbers are in
      progress.md. The scenarios join the nightly CI benchmark job.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API
      alone, and show:
      - TestMod's table store and entity components are queried live and from a snapshot by `pack:name`;
      - TestMod's grid store comes out of `econ inspect --image` as a PNG whose pixels match its values;
      - a watch on a TestMod field logs a change made by a TestMod system, naming that system.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the hash comparison job.

## Scope
**In:**
- The query form, extending the scenario assertion selector, and its documentation.
- Bounded live queries on stores, entities and metric series; the same queries on a snapshot.
- `econ inspect` with `--json`, its exit codes and `--image`; the run option that keeps a snapshot.
- Watches in debug runs, the public call that sets them, and their place in `econ run`'s log.
- The query and watch bench scenarios, their baselines and their place in the nightly job.
- TestMod's stores in queries, images and watches.
- Decision records for every choice under *Agents decide*.

**Out:**
- Def queries (M3: `m3-world-content` reaches defs through this query form once defs exist).
- Query, watch, field image and snapshot methods over the control API and `econ serve` (`m2-control-api`).
- Queries of a save's metadata and migrations (`m2-saves`); a save read as a snapshot by `econ inspect` only if
  `m2-saves` is on `main` and it needs no more than reading the snapshot inside it.
- `econ diff` (`m2-diff-bisect`).
- Watches in release runs. Design §9 puts them in debug runs only.
- Any change to `tradegame-game`.

## Decisions already made
- **Queries** (design §9): stores, entities, defs and metric series, from a snapshot or a live world; every
  output that lists things has a compact default, a limit, a total and paging (design §9, epic).
- **One selector** (epic *Decisions*): scenario assertions use `pack:name`, row or entity, field; this child
  extends it into the query form.
- **Watches** (design §9): in debug runs, logging each change of a chosen entity or field with tick and system.
- **Debug runs** mean what M1's access check means: on in Debug builds and in every test run whatever the build
  configuration, off in `econ bench`'s Release runs (epic).
- **Field images** (design §9, `m2-field-images`): a CPU rasterizer to PNG, no window or GPU, a documented data
  ramp with the value range in the JSON.
- **How a run finds its modules** (epic): every verb runs through one entry point that takes a module catalog;
  every TestMod proof runs in-process; every check the owner runs by hand uses only the binary's catalog.
- **CLI** (design §9): every verb has `--json` and exit codes 0 (ok), 1 (assertion or check failure), 2 (usage
  error), 3 (engine error); `econ help --json` lists every verb from the dispatch table.
- **Untrusted input:** snapshots are read through `m2-snapshots`' bounds-checked reader under limits passed in
  (design §8).
- **Tiers and the dependency rule:** Core → Content → Sim → Persistence → Net → Session (design §3); code goes
  only into projects the diagram names.
- **No static mutable state** (design §5).
- **Engine numbers a game or mod would tune** (the default page size, read limits) are passed in (epic
  *Moddability*).
- **No new package.**
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact. M2's
  bench scenarios join the nightly CI benchmark job.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.** Nothing this goal needs is missing from `main`. The epic orders live queries and watches
   first; that order is kept. A task that later finds it needs other work merges `origin/main` first; a blocked
   task is not an owner question.
1. **The query form**: a short research spike (how established engines, databases and debuggers name and page
   state), then the decision record, the grammar extending the selector, its refusals and documentation.
2. **Live queries** on stores and entities, bounded, with the 1,000,000-row test; metric series.
3. **Watches**: a short spike on how changes are detected (compare after each writing system, a write hook, or
   another way), the decision record, the log, `econ run`'s watches, the off-path flag check.
4. **Snapshot queries** and the equal-JSON test.
5. **`econ inspect`**: the summary, queries, exit codes; the run option that keeps a snapshot.
6. **`--image`.**
7. **The budgets** in `econ bench`, their baselines and the nightly job; TestMod.

About 8 tasks.

**Rejected:**
- **A second naming scheme for queries beside the selector.** The epic chose one way to name state.
- **Unbounded listings with a size warning.** Design §9 asks for a compact default and paging everywhere.
- **Watches in release runs.** The design keeps them in debug runs; release ticks pay one flag check.

## Performance
Measured on the owner's PC by `econ bench`, Release build.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 12 `m2-queries-watches` | a default-page query of a 1,000,000-row × 4-column store (`hash-load`'s shape) live, and of `autosave-load`'s large store from a snapshot; `core-load` with watches off and one watch on | query ≤ 100 ms; watches off add one flag check per system; one watch adds ≤ 5 % to the median tick | provisional (epic *Performance*) |

**How it is measured.**
- **Live query.** In-process, a world holding `hash-load`'s store (1,000,000 rows × 4 columns of 8 bytes) is
  queried for its default page as JSON, between ticks. The time from the call to the finished JSON is ≤ 100 ms.
- **Snapshot query.** In-process, from `autosave-load`'s snapshot file on disk to the finished JSON of the
  default page of its large store: reading, checking and decompressing whatever the page needs all count. The
  process start of `econ` does not. How much of the file the query reads is recorded with the numbers.
- **One watch.** `core-load` runs with the debug-run checks turned on, as "a scenario turns a feature on"
  allows, once with one watch on a field that changes and once with none, in the same bench run. The median
  tick of the first may be at most 5 % above the second's. The scenario has its own baseline.
- **Watches off.** "Watches off add one flag check per system" is proven three ways: the cited line in
  progress.md; a test showing no watch code runs with debug checks off; and `core-load` with watches built in
  and off staying within `econ bench`'s regression tolerances (`m1-measurement`: 10 % median, 25 % 99th
  percentile) of `main`'s `core-load` (`econ bench engine --against <main's commit>` exits 0).

**Provisional budgets** follow the epic's rule:
- measure early (the live query task measures as soon as it works);
- a budget that is met stands;
- agents may tighten one, never loosen it;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**Developer loop.** No new limit. Each fast test stays within the gate's 3 s; the 1,000,000-row test and the
full-size snapshot queries go in the slow tier if they do not fit. The summary states the full gate's time
before and after.

## Moddability
No packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Queries, images and watches** reach a mod's stores and entities by `pack:name`, with no registration beyond
  the store itself (and its grid shape, for images) (epic *Moddability*).
- **Watches** name the mod's system that made a change by its ID and module.
- **The query and watch calls** are public, so a game or a mod's tooling reads a world through the same API
  `econ` uses.
- The default page size and read limits are passed in, never constants.
- No hooks, callbacks or options are added for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
This goal is how agents see a world. In particular:
- `econ inspect --json` gives a snapshot's summary, any query's page with its total and next page, and an
  image's description.
- `econ run --json` and `report.json` name the kept snapshot and count the watch log's entries; `log.jsonl`
  holds each change with tick and system.
- `econ help --json` lists `inspect` with its options and exit codes, the run option that keeps a snapshot, the
  watch option, and the query form.
- `econ bench --json` reports the query times and the watch overhead.
- Every refusal (a malformed query, a missing store, a store that is not a grid, a watch in a release run)
  names what and why.

Agents run `econ run` with the kept snapshot on `autosave-load` and a sample scenario, then `econ inspect` with a
query and with `--image`, open the PNG, and quote the JSON in progress.md, not only the tests.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the query form's grammar, within "extends the selector, one way to name state";
- which project hosts the query form and the query call, within the dependency rule; it is public;
- the default page size, the paging token, the row order and how values are printed;
- how a snapshot query learns each store's columns (from the snapshot, or by building the world from the module
  catalog), weighed against the snapshot query budget;
- how watches detect changes (epic *Agents decide*), and what a watch on a whole entity reports;
- whether the run option that keeps a snapshot can name a tick;
- `econ inspect`'s exit code for a query naming something the snapshot lacks, from the documented set;
- CLI option names, `--json` field names, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check;
- any departure from the design (for example watches in release runs), including a project the design §3
  diagram does not have.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the query form, the query and watch calls, and anything the snapshot query
  adds to `Economicon.Persistence`.
- `benchmarks/baselines.jsonl`: the first baselines of the query and watch scenarios for the owner's PC only.
  Re-recording any existing baseline is the owner's.
- `.verified.*` golden files for query JSON, `econ inspect --json` and the `econ help --json` listing.
- `.github/workflows/nightly.yml`: the new scenarios in the nightly job. No existing step is removed or allowed
  to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1 (`m1-table-stores-hashing` for live store queries and the 1,000,000-row budget,
  `m1-entities`, `m1-acceptance` with `core-load` for the watch budget), `m2-run-reports` (the selector, run
  folders, the verb dispatch), `m2-snapshots` (snapshot queries, `inspect`, the snapshot query budget) and
  `m2-field-images` (`--image`).
- **Not on `main`:** nothing this goal needs.
- **Waiting on this goal:**
  - `m2-control-api`, whose query, watch, field image and snapshot methods expose these;
  - `m2-tooling-acceptance`;
  - M3's `m3-world-content` (def queries through this form) and M5's game UI tools.

## Risks and unknowns
- **The snapshot query budget.** `autosave-load`'s snapshot is about 36 MB compressed in chunks; reading and
  decompressing all of it may not fit in 100 ms. Reading only the chunks a page needs may; the decision record
  and the numbers show which.
- **Attributing a change to a system.** Watching after each system that may write the store is simple but costs
  per system; a write hook is cheaper but touches the store's hot path. The 5 % budget decides with numbers.
- **The selector is used by committed scenarios.** Extending it must not change any scenario's results; every
  committed scenario file is run before and after.
- **Equal JSON live and from a snapshot** needs one printer for both and an identical row order; the test is
  byte equality.
- **Context size.** Plan the query form, live queries, watches, snapshot queries, `inspect`, `--image` and the
  budgets as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run scenarios/autosave-load.json <the option that keeps a snapshot, named in the summary> --json`:
   exit code 0, naming the snapshot in `runs/<id>/`.
3. `dotnet run --project src/Economicon.Cli -- inspect runs/<id>/<snapshot> --json`: exit code 0, listing the
   stores; then `-- inspect runs/<id>/<snapshot> <the large store, named in the summary> --image out.png`: exit
   code 0; open `out.png` and see the grid's picture.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the query scenarios (100 ms or under) and the watch scenario (5 % or under) listed with their
   baselines.
5. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
