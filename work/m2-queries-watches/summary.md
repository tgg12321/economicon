# Looking inside a world

## For the owner
**What changed for you:**
- Ask about any part of a running or saved world, in short pages
- Save a world at the end of a run, then look inside it later
- Watch one value and see each change, when, and what did it
**Before you merge:**
- Decide if one speed check should allow one slow result when your PC is busy
- Open the picture a saved world gives, to see a grid for yourself
- Saved worlds are stored a new way, so files saved before will not open

## Details

### What was built

Seven pieces, in the order the goal's *Approach* lists them.

1. **The query form.** One public form names a piece of state, at most three `/`-separated parts, the kind read
   from the shape of the parts: `pack:name` (a store's rows), `pack:name/7` (one row), `pack:name/7/2` (one
   field of a row), `pack:name/12#3` (an entity), `pack:name/12#3/2` (one field of an entity), and
   `metric/<name>` (a metric series). It lives in `Economicon.Core` so the live world, the snapshot reader and
   the scenario files all read the same text. The scenario assertion selector is gone: every committed scenario
   file's `select` text now parses through this form, and the old fixed three-part check was removed, not left
   beside it. Documented in `docs/formats/state-query.md` and listed by `econ help --json` under `stateQuery`.
2. **Bounded live queries.** `WorldStateJson.Write` (in `Economicon.Sim`) answers a query on a live world between
   ticks as JSON with `columns`, `total`, `from`, `rows` and `next`. The default page size and the read limits
   come from `StateLimits`, passed in by whoever builds the world or the host; a caller's own limit is honoured
   and bounded by the host's, and a limit or a page start the call cannot take is refused naming it. Rows come
   in row order, so walking the pages gives each row exactly once. Values print through `StoredValue`, the same
   printer the scenario report uses, fixed-point included, and the JSON is byte-equal under the
   culture-neutral, `en-US` and `tr-TR` cultures.
3. **Entities and metric series.** A whole-entity answer lists the entity's components by `pack:name` with their
   fields, in the world's store order, bounded with a total and paging; a series answers the ticks its sampler
   still holds. A query naming a store, row, entity, field or series a world lacks is refused naming it, and a
   shape a store cannot answer (a row of an entity component, an entity of a table store, an entity whose reuse
   counter can never be alive) is refused saying which kind of store it is.
4. **Watches.** `World.Watch` takes a query and logs each change with the tick, the system that made it by its ID
   and its module, the old value and the new one, printed by the query's own printer. A change is spotted by
   comparing the watched values after each system that declared the store to write, which is the only way that
   yields the old value, the new value and the system at once. A field written with its own value is no change.
   A watch on a removed entity logs the removal and then goes silent. Watches need the world's debug checks
   (`WorldBuilder.ChecksStoreAccess`); asking for one with them off is refused saying why, and with them off the
   whole watch path is one flag check per system - `src/Economicon.Sim/World.Tick.cs:214`.
5. **Snapshot queries.** `SavedWorldStateJson.WriteFrom` answers the same queries from a snapshot file through
   the bounded reader under limits passed in. The snapshot form moved to version 2, where each chunk is
   compressed on its own and the opening carries a store directory, so a page read touches only the one or two
   chunks its rows sit in instead of decompressing the whole file. A test takes a snapshot, queries the live
   world at that tick and then the snapshot, and gets byte-equal JSON for a table store, an entity and a grid
   store.
6. **`econ inspect`.** With no query it prints a snapshot's summary - the tick, every store by `pack:name` with
   its bytes and hash, the ID table's sections and the chunks - bounded with a limit, a total and paging, as
   text and with `--json`, pinned by a golden. With a query it prints the bounded answer, byte-equal with the
   public call's JSON. With `--image <file.png>` and `--column` it writes a grid store's column as a PNG through
   the field-image rasterizer, and `--json` describes the store, column, size, value range and colour stops.
   Exit codes 0, 1 (a query naming something the snapshot lacks), 2 (usage) and 3 (engine), each with a test;
   an unreadable, truncated, corrupt or over-limit snapshot is refused with the bounded reader's own error
   naming where.
7. **The run option and the budgets.** `econ run --snapshot` writes the world's snapshot file into the run folder
   at the end of the run, named in `report.json` and `econ run --json`. `econ run --watch <query>` sends each
   change to `log.jsonl` with its tick, system and values, with the count in `report.json` and the changes paged
   like any listing. `econ bench engine` gained four scenarios - `engine:live-query`, `engine:snapshot-query`,
   `engine:watch-load` and `engine:watch-load-no-watch` - each with its first baseline for this PC.

### How to see it working

```
dotnet run --project src/Economicon.Cli -- run scenarios/autosave-load.json --snapshot --json
dotnet run --project src/Economicon.Cli -- inspect <the run folder>/world.snapshot --json
dotnet run --project src/Economicon.Cli -- inspect <the run folder>/world.snapshot engine:autosave-grid --json
dotnet run --project src/Economicon.Cli -- inspect <the run folder>/world.snapshot engine:autosave-grid --column 0 --image out.png --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- help --json
```

All of these were run by hand this session and quoted in progress.md (T10), including the PNG described pixel by
pixel: 1000x1000, the value rising by 7 along a row and about 7,000 down a column, so the colour cycles a
thousand times faster down than across, which is exactly the store.

### The numbers

On the owner's PC (Ryzen 9 9950X3D, x64, Release, processors 16-31), `econ bench engine --json`: exit 0, 35
scenarios, 35 passed.

| scenario | median | 99th | maximum | budget |
|---|---|---|---|---|
| `engine:live-query` | 2,600 ns | 3,600 ns | 5,700 ns | query <= 100 ms |
| `engine:snapshot-query` | 3,701,700 ns | 3,732,800 ns | 3,732,800 ns | query <= 100 ms |
| `engine:watch-load-no-watch` | 1,581,500 ns | 1,761,400 ns | 2,041,600 ns | - |
| `engine:watch-load` | 1,581,500 ns | 1,802,200 ns | 1,948,100 ns | one watch <= 5 % |

A default page of a million-row store is 0.0026 ms live and 3.7 ms from the snapshot, each about 1/27 of the
100 ms budget. One watch costs nothing measurable: the two watch medians are the same 1,581,500 ns, 0.0 % of the
5 % allowed. The snapshot query reads 410,196 of the 7,459,683-byte snapshot, so the page read really is a
page's worth and not the file. `econ bench engine --against <main>` exits 0. No budget was loosened and no
existing baseline re-recorded; the four baselines above are new.

### A mod can use it

`TestModQueryAndWatchTests` runs in-process with TestMod in the module catalog, through the public API alone:
it queries TestMod's table store, its stockroom, its grid store and its entity components live and from a
snapshot by `pack:name` with byte-equal JSON, reads a PNG of TestMod's grid back and checks every pixel against
the public per-value mapping, and watches a TestMod field, reading the change TestMod's own system made with
that system's ID and module. `git grep -il testmod -- src/` finds no engine file. `check.ps1 -Full` is green in
`../tradegame-game` built against this worktree, with no file in that repo changed.

### The final review

**Adversary round 1: SHIP.** No goal item unmet, no wrong answer for an input the goal's use reaches, no broken
budget, no divergence between runs, nothing a mod cannot reach, nothing an agent cannot see, no crossed
guardrail. It ran `check.ps1 -Full` itself at `cc397412` in its own worktree: green in 557.8s. Beyond re-reading
the tests it proved for itself: the snapshot-query budget and how much of the file a page reads; the watch cost
in three alternating pairs of real `econ run core-load` runs; byte-identical watch logs across `--threads 1 / 4
/ 16` and an unchanged hash trail with a watch set; three mutations reverted one at a time, each killed by a
named test; all six committed scenario files still passing; the `econ inspect` bounds and thirteen malformed
queries each refused naming the wrong part; and a 300-watch overflow draining cleanly. Its nine notes and three
risks are recorded in progress.md as follow-ups. **No disagreements**: nothing it raised was rejected.

### Assumptions made (any can be reversed)

- **A1** The way a value is named grows out of the one the scenario files already use.
- **A2** The naming form sits in the shared basics so live and saved worlds both read it.
- **A3** A listing answers one page at a time, in row order, with a marker for the next page.
- **A4** A watch spots a change by comparing the watched values after each step that may write.
- **A5** A kept world state is the one at the end of the run; no earlier moment can be asked for.
- **A6** Asking for something a saved world does not hold counts as a failed check.
- **A7** A scenario claim still names exactly one field, and wider queries are refused.
- **A8** The same reports are proved by the texts and shapes, not by running every file again.
- **A9** The forms are listed in help on their own, not as a file format.
- **A10** A live answer names a content value by its number in this run.
- **A11** An entity a field points at is written as text, not as a number.
- **A12** A scenario claim about a content value is refused rather than guessed at.
- **A13** A watch on a whole entity follows the components it holds when the watch is set.
- **A14** Only a system's change is logged, and the engine names its own removal step.
- **A15** A metric series is refused on a snapshot; it is read on a running world.
- **A16** A query naming nothing the snapshot holds exits with the code a failed claim uses.
- **A17** The page an answer starts at is given as "from", the same word the answer prints.
- **A18** The text form of an answer is written from the JSON the engine produced.
- **A19** A page of a thousand rows is the most one command prints.
- **A20** The page of watch changes starts where the saved-world answers start, at "from".
- **A21** A run's world always checks store access, so no run can refuse a watch for that.
- **A22** A picture names its store on the command line and picks its column with an option.
- **A24** A query scenario is allowed the bytes it was measured at, not the zero a tick gets.
- **A25** The watch overhead is two scenarios in one run, the watched one judged against the other.
- **A27** The pieces a saved game is stored in stay the size they already were.

### Decision records (progress.md)

- **How a query names a piece of state** (T1): `/`-separated parts, at most three, the kind read from the shape
  of the parts, over a keyword grammar and a path-with-type-prefix form.
- **Where the live answer lives and what its JSON holds** (T2): `Economicon.Sim`, rows as arrays with `columns`,
  `total`, `from`, `rows` and `next`, over hosting it in `Economicon.Core`.
- **What a whole-entity answer holds and in which order** (T3): the world's store order, with the total counted
  by a first walk over the stores.
- **What a metric series can answer for** (T3): the ticks the sampler still holds, sample 0 the oldest.
- **How a component field's bits become a value** (T3): one `StoredFields.ValueOf` reading the raw long once and
  mapping it by kind.
- **A claim about a content reference is refused, not printed** (T3): one `KindClaimable` helper for both.
- **How a watch detects a change** (T4): compare the watched values after each system that declared the store to
  write, over a write hook on the store's hot path - the only option giving old value, new value and system.
- **How a snapshot query learns each store's columns and grid shape** (T5): build the world from the module
  catalog and restore it, over reading shapes out of the snapshot's own bytes.
- **How the modules of a snapshot's world are found** (T6): the verb's own entry-point catalog, nothing extra
  passed.
- **Which tick a run can keep** (T7): the end of the run only; the option takes no tick.
- **Can a page of one store be read out of a snapshot without changing the format?** (T9): no - parked as Q26,
  which the owner answered with independently compressed chunks.
- **How a saved world's page finds its bytes** (T9): a store directory in the opening, offsets into the
  uncompressed state, and a range delegate.

### Notes for review (each with its reason)

The `check.ps1 -Full` run lists seven, each with its reason here and in progress.md.

- `Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave` renamed and rewritten - exactly
  what the owner's Q26 answer directed: the flat per-save bound becomes a fixed amount plus 32 bytes a chunk. It
  still fails on a buffer, a copy of a chunk's bytes or a second object per chunk.
- `Scenarios_TheEnginesSuite_AllowFieldImageAloneAnyByteAtAll` renamed and widened - the "only the field image
  gets a byte allowance" rule is now "the field image and the live query do, at the bytes they were measured
  at" (A24). It still catches an allowance added to a world tick.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` - the query form.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - the live query, the watch calls, `StoreByteRange` and
  `TableStore.ReadRowsOfBytes` (the seam that restores a page of rows from a store's byte form).
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` - `SavedWorldStateJson.WriteFrom`, the seam a host or mod
  uses to answer a page out of a snapshot file.
- `tests/Economicon.Cli.Tests/InspectSummary.verified.txt` - new in T6 (it pins the snapshot summary's JSON),
  re-recorded in T9 for snapshot form version 2: the uncompressed state grew 956 to 1,044 bytes and the chunk
  list 4 to 5. Every store's byte count and hash in it is unchanged, which is the point.
- `tests/Economicon.Persistence.Tests/Replay.SnapshotBytes.verified.txt` - re-recorded for the same reason:
  form version 1 to 2, world chunk 425 to 489 bytes, and the two framing hashes with it.

One more rename is recorded in progress.md but is not one of the seven the guard scan flags:
`Bench_TheEnginesSuite_RunsEveryTickOfSnapshotQuery_AndReadsTheWholeFileForItsPage` became
`..._AndReadsOnlyThePagesOwnChunks` with its assertion inverted - it pinned the behavior this goal removed (a
page read taking every byte of the file); it now asserts a page reads under a tenth of the file, so it fails if
a page read ever goes back to the whole snapshot.

No `quality/`, `.claude/`, `scripts/`, `.github/` or licensing file is touched anywhere in the diff. The
nightly benchmark job needed no change: it runs `bench engine --against` without naming scenarios, so the four
new ones joined it by construction - proved rather than assumed, with the job's own command line in progress.md.

### Questions

**None parked.** Two were answered during the work:
- **Q23**: answering from a saved game was slower than the 100 ms limit. Answered (a) - fetch only the part asked
  for - under the owner's standing order to take the recommended option. No budget was moved.
- **Q26**: fast page reads from a saved game cost a little memory churn per save. Answered by the owner on
  2026-12-14: independently compressed chunks, accepting 32 bytes per chunk per save; `m2-snapshots`' A3 (flat
  per-save allocation) is reversed for this and its test rewritten as a per-chunk bound.

### Follow-ups (not tasks)

- **The snapshot-query speed check has no tolerance.** It judges the slowest of nine file-backed queries against
  the flat 100 ms budget. Quiet it runs at 3.8 to 5.6 ms - a 25x margin - but both this session and the
  adversary pushed it over 100 ms purely by loading the PC, so it is the fast gate's most contention-sensitive
  assert. The repo's own hitch-limit pattern tolerates outliers; judging the median, or allowing one outlier,
  would cost nothing. Not done here because judging a budget by a different statistic is the owner's call.
- **`econ run` cannot raise the watch log's capacity** (256 changes a tick). With 300 watches on changing rows,
  `report.json` honestly reports `changes 60000, logged 51200`, but nothing says which were dropped. A host or
  mod sets the capacity through the public builder, so this is a CLI convenience only.
- **Change attribution assumes stores are written inside systems.** A write between ticks would be blamed on the
  next tick's first writing system. Nothing in the engine or the CLI writes a store between ticks, so nothing
  reaches it; `m2-control-api`, which may add such a path, should carry the test.
- `econ inspect <snapshot> <query>` still restores the whole world before answering; the cheap
  `SavedWorldStateJson.WriteFrom` seam is used by the bench scenario and the tests. `inspect` is a human-speed
  command and no goal item asks it to be fast.
- Zero-padded row indexes normalize (`engine:autosave-grid/007` answers as `.../7`): consistent, and worth
  knowing when answers are diffed as text.
- `RunWatchTests` checks the system ID in `log.jsonl` but not the `module` field beside it; the in-process test
  covers the module, so nothing is unproved.
- `engine:snapshot-query` carries `MayAllocate` with no measured byte allowance (A24's reason: a page read
  decompresses whole chunks into fresh buffers).

### The gates

- `pwsh -NoProfile -File scripts/check.ps1 -Full` on the goal branch at `cc397412`, on a quiet PC:
  **GREEN in 669.0s** (build 35.9s, tests (all) 629.5s, guard scan 3.5s). The adversary's own run of the same
  gate at the same commit in its own worktree: **GREEN in 557.8s**.
- **The full gate's time, before and after** (goal.md, *Developer loop*). The same gate at this branch's merge
  base with `main` (`113355a6`), in a detached worktree on the same quiet PC: `tests (all)` **629.1s** against
  this branch's **629.5s**, so the goal's new tests - the million-row page, the snapshot queries, the watch
  tests and the TestMod proofs - cost the full gate nothing measurable. (The base run's build was 50.8s cold
  against 35.9s warm, which is the cold worktree, not the goal.) That base run was itself red on one test,
  `Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave` (256 bytes against 32) - a
  pre-existing allocation measurement that CI passes on `main` at that commit and that this goal's branch
  rewrites under the owner's Q26 answer. It does not affect the timing comparison.
- **CI on the branch head** (`cc397412`, run 49498465248): **success**, all five required jobs - `check
  (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`.
- `pwsh scripts/check.ps1 -Full` in `../tradegame-game`, built against this worktree, with no file in that repo
  changed: green (T10).

The diff against `main` is 130 files, 12,316 insertions and 1,252 deletions.
