# Runs that leave a full report

## For the owner
**What changed for you:**
- One command runs a test world and leaves a report of every part's time
- Slow moments are recorded with what was running when they happened
- Many worlds run at once, each with the same result as alone

**Before you merge:**
- A build-timing step can fail on a busy machine; running it again passes
- Fifteen choices made along the way are below; you can reverse any of them

## Details

### What was built

`econ` grew the layer design §9 defines. One entry point (`Program.Run`) takes a **module catalog** - module
ID and version to the factory that registers it - and a command line, so the binary and the tests drive the
same code: the binary's catalog holds the engine's own synthetic modules, a test's catalog adds
`testmods/TestMod` and test-only modules, and `git grep -i testmod -- src` is empty. A **scenario file**
(`docs/formats/scenario-file.md`) carries a format version, names its modules by ID and exact version, and
gives the seed, the tick count, settings and assertions; it parses through `EconJsonContext` with
`JsonUnmappedMemberHandling.Disallow`, so no reflection and no unknown field. Every refusal - an unreadable
file, bad JSON, an unknown format version, a missing or unknown field, a value of the wrong type or out of
range, a module the catalog lacks or holds at another version, a selector naming a store, row, entity or
field that does not exist, an assertion tick past the run - happens before tick 0 and exits 2 naming the file
and the part.

`econ run <scenario>` writes a fresh `runs/<id>/` (never over an existing folder or file) holding
`report.json` (`docs/formats/report-file.md`): its format version, the engine version, the scenario and its
modules with versions, the seed, pass or fail, every assertion with its selector, tick, expected and actual
value, the whole tick's and each system's median, 99th percentile and maximum with each system attributed to
its module, a summary of every metric series, the hash trail at every checkpoint tick and at the last tick,
captured hitches with their zones, and errors with tick and system. Beside it `log.jsonl`, where every line
written in a tick carries `tick` and `system`, and `trace.json` only when asked. **Assertions** use one
selector, `pack:name/row-or-entity/field`, for table rows and entity components alike. **Hitch capture** is
on by default, off with one word: a tick over the budget (13.9 ms by default) is in the report with its
duration and its profiler zones, the zones it lost to the ring, and a limit on how many are kept in full past
which they are only counted. `econ sweep <scenario> --seeds a..b` runs one world per seed on one shared pool
and writes an aggregated report plus each world's own; every world runs even when another fails.
`econ help --json` is printed from the same table `Program.Dispatch` dispatches by, so a verb without an
entry or an entry without a verb fails a test. Exit codes are §9's: 0, 1 a failed assertion, 2 a usage error,
3 an engine error, each with its own test for `run`, `sweep` and `help`.

The repo ships `scenarios/core-load.json` and `scenarios/diag-load.json`; `econ bench` gained
`core-load-run-report` and `sweep-load` with committed baselines for this PC; CI's NativeAOT job runs
`core-load` through `econ run` and a `compare-trails` job proves the four trails are the same bytes.

### How to see it working

```
dotnet run --project src/Economicon.Cli -- run scenarios/core-load.json --runs tmp/runs --json
dotnet run --project src/Economicon.Cli -- sweep scenarios/diag-load.json --seeds 1..4 --runs tmp/runs --json
dotnet run --project src/Economicon.Cli -- help --json
dotnet run --project src/Economicon.Cli -- bench engine --json
```

### The adversary

**Round 1 (branch head `e8b4640`): FIX FIRST**, one blocking finding - the hash trail's last-tick branch was
covered by no test (deleting it left all 907 CLI tests green). Taken as T11, which also folded in three of
round 1's follow-ups. **Round 2 (branch head `dcf908b`): SHIP, no findings.** It proved by mutation that
deleting the last-tick branch is now red in two tests, that a wrong hash in it is red in a third, that the
swept world's `finalHash` comparison bites rather than resting on the trail's shape, that each of the three
documented defaults is red when changed on its own, that the hitch comparison is caught loosened both ways,
and that T11 changed nothing under `src/` and weakened no expectation. **No disagreements** were recorded in
either round: every finding was accepted, as a task or as a follow-up.

### Assumptions (questions.md; reverse any of them)

- **A1** Three steps that waited on other lanes were planned now and marked waiting, not left out.
- **A2** A test world is a short file in the data format the engine already writes, refused whole when
  anything in it is wrong.
- **A3** A file naming a part at another version than the program has is refused, naming both versions.
- **A4** The list of commands is built from the one list the program dispatches by, so the two cannot disagree.
- **A5** The many-worlds command and its entry in that list arrive together; the list holds all eight commands.
- **A6** Slow moments are recorded on every run you start, and one word turns it off.
- **A7** A slow moment's parts are timed from the start of that moment, not from the start of the run.
- **A8** One thing in a test world is named one way, whether it is a row or a thing that comes and goes.
- **A9** A claim about a thing the run never made is a run that did not hold, not a bad file; a name no world
  could ever hand out is still refused before anything runs.
- **A10** How many things a test world may hold at once is a number the file gives, echoed in the report.
- **A11** Running many worlds always asks you which numbers to start them from; asked without them it says
  what to type and runs nothing.
- **A12** What you type beats what the file says, and the report records the number really used.
- **A13** The shipped test world runs twice as long as it takes to fill, and records what it holds after every
  single turn.
- **A14** What recording costs a turn is read against the same world with nothing recorded, both numbers from
  one measuring run: 11 microseconds of 1.7 milliseconds here, about a fifteenth of what it is allowed.
- **A15** The no-memory-per-turn check is made on the world at its full size, not while it is filling up;
  filling does use memory, and the measuring run's report shows it.

### Decision records (progress.md)

- **T1** The catalog is factories, not built worlds, so a sweep's many worlds share one process.
- **T1** `Economicon.Cli` hosts the runner and the catalog: a run reads a file, writes files and reads a clock.
- **T1** The scenario file is JSON through `EconJsonContext` with unmapped members disallowed - no reflection,
  no unknown field accepted.
- **T1** Shipped scenario files live in `scenarios/`, copied by an MSBuild `Content` item; both formats carry
  a `formatVersion` read before anything else.
- **T2** Median, 99th percentile and maximum come from a 128-bucket histogram, a power of two, with readings
  under 128 ns kept exactly: no allocation per tick and memory that does not grow with the run.
- **T2** The run folder's rule was lifted out of `DiagRun` into `RunFolder`, so `run`, `sweep` and `diag`
  share one rule.
- **T2** The report writer buffers at most 4 KiB - the size a `FileStream` writes - so a flush is one full
  write and the bound does not depend on how much there is to say.
- **T3** A selector is `pack:name/row-or-entity/field`, with JSON Pointer's rule for a value that is not
  there rather than JSONPath's.
- **T3** A claim's expected value is read as the type of the field it names; equality is the only kind this
  goal's scenarios need.
- **T4** A static array of `CommandVerb` in ordinal name order is both what `Program.Dispatch` dispatches by
  and what `help --json` prints.
- **T5** The profiler's ring is 2,048 zones a thread: the busiest world this branch can build fits with room.
- **T5** A hitch is written on the thread that ran the tick, because what a reader wants is *when* in the
  tick the time went.
- **T5** The hitches go in `report.json` beside the hash trail, the only shape that holds the goal's bound on
  the bytes the writer buffers.
- **T6** No new records: T5's spike settled the three that mattered; T6's two choices are A6 and A7.
- **T7** A mod's scenario file lives in the mod's own project, copied as content - five lines, and the shape
  the pack system will use.
- **T7** The mod's scenario names its stockroom module, with `testmod:crates` added as its one metric series.
- **T8** An entity is named by its own printed name, already unambiguous against a row number.
- **T8** A component's field is read through the one table of component types, in the place that owns it: no
  new allocation and no second table.
- **T9** A sweep runs one world at a time on the whole shared pool, which is how a swept world is comparable
  to the same world run alone.
- **T9** The aggregated report holds totals *and* rows, as JUnit does.
- **T9** A swept world's own ID is the sweep's ID and its seed folder together, so it is still findable alone.
- **T10** `scenarios/core-load.json` is the one file both `run` and `sweep` are handed and the bench
  scenarios read.
- **T10** What recording costs a tick is judged by an `AddedCostLimit` that gained a
  `PercentOfItsPercentile99`, applied only where it means something.
- **T10** One measured tick of the sweep pair keeps one world alive at a time, the unit the goal's budget is
  stated in.
- **T10** CI shows the native build reaches the same trail at the file's own size with `--threads 2`, since a
  hosted runner has four logical CPUs.

### Notes for review (not failures)

- `.github/workflows/ci.yml` - T10's NativeAOT `econ run` of the shipped scenario and the `compare-trails`
  job that proves the four trails are the same bytes. Round 2 checked it: +20 lines of *added* check, no step
  removed, nothing allowed to fail.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` - the four `Profiler` members a hitch needs to read one
  thread's zones and `JobScheduler.ThreadCount` for the ring count (T6). Additions only.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - `World.GetModule`, `StoreCount`, `GetStore(int)` and
  `StateHashNow`, and the members a selector reads off a component (T6, T8, T9). Additions only.

No test was deleted, skipped, renamed or loosened; no suppression was added; no budget was loosened and no
baseline re-recorded. The two new bench baselines are newly committed, not re-recorded.

### Parked questions

None. Nothing in this goal cleared the *Stop for the owner* bar; all fifteen entries in questions.md are
assumptions, listed above.

### Follow-ups (not tasks; full text in progress.md)

- **A flaky allocation test, pre-existing.**
  `WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating` measured 240 bytes
  instead of 0 in one whole-suite pass; alone it passes in 46 ms, the file is byte-identical to `main`, and
  four of five full-gate passes on this code were green.
- **The fast tier's one-second per-test limit misses on a loaded or cold machine** (a different pair of tests
  each time, all on `main` already). A wall-clock limit on a PC the owner games on is the kind of check the
  workflow doc warns about; how it should be measured is the owner's call.
- **Windows CI can fail on a quality fixture's 60-second `dotnet build` timeout** on a slow hosted runner.
  The re-run was green; `gh run rerun` is outside an agent's allowed set, so the re-run came from a push.
- `--runs` pointing at an existing *file* escapes as an unhandled `IOException` and exit 127 rather than one
  of §9's four codes. `econ diag` on `main` does the same; one `catch` around `Dispatch` would map it.
- `settings.maximumEntities` has a lower bound but no upper one: a value near `int.MaxValue` crashes with
  exit 127 rather than exit 2 naming the field.
- `SweepTotals.Pass` is serialized twice (inside `totals` and at the root), as `CommandVerb.Usage` is in
  `help --json`: the same reader's-convenience duplication, one of each could go.
- A sweep over a very wide seed range is unbounded and would run until stopped; the bound is a number only
  the owner should pick.
- A duplicate field in a scenario file is accepted, the last value winning (System.Text.Json's behaviour);
  refusing it would mean a `Utf8JsonReader` pass first.
- A run's `log.jsonl` has no per-tick line limit where `econ diag`'s has one, so a mod that logs without
  limit writes a large file.
- A claim about a tick an engine error never reached reads as "did not hold" with a null actual; marking it
  "not reached" is still open.
- The profiler's ring is one capacity for every thread, so a 32-world sweep holds 62 MiB of rings where a
  per-thread capacity would need a few; bounded and small, and an engine API change.
- `core-load`'s systems open no zone inside their chunks, so a hitch there names the system and not the chunk.
- `econ bench` cannot be asked for one scenario, so measuring the sweep pair means a whole suite pass
  (31.9 s here); and the stuck-detector's limit is derived from frame budgets, which a world-sized unit
  cannot state.
- `ScenarioRun` sizes every archetype table for every entity the scenario may hold - four times the rows
  `core-load` takes - to keep a tick from ever growing a table.
- `_log.Flush()` on failure and `HitchCapture.BytesBeforeAFlush` within one hitch are unpinned; the
  observable clause either carries is tested.
- The default checkpoint interval is pinned by the report's echo of the settings plus a by-hand 150-tick run,
  not by a test that watches a trail longer than 100 ticks.
- `m2-queries-watches` friction: `StateSelector.ReasonItIsNotASelector` hard-codes "exactly three parts" and
  `ScenarioAssertions.Resolved` resolves every claim before tick 0, so a query over a *set* of entities grows
  both places.
- `econ help <verb>` for one verb does not exist; the full list is 60 lines.
- No verb lists a world's stores, though `World.StoreCount` now allows it; `econ inspect` (`m2-snapshots`) is
  where that belongs.

### The checks

**`pwsh -NoProfile -File scripts/check.ps1 -Full` here: GREEN in 310.1 s** (build 23.8 s, tests (all)
282.6 s, guard scan 3.7 s). **CI run 48673429140 on branch head `4125c34`: green on all five jobs** - `check`
on windows, macos and ubuntu, `native-aot`, and `compare-trails`. `git grep -i testmod -- src` is empty.
