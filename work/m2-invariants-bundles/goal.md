# Broken rules caught and packaged: invariants registered by modules and checked in debug runs, overflow reported as an invariant failure, and failure bundles that `econ replay` reproduces

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 11). No choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Broken rules caught and packaged
**Summary:** Lets the engine and mods state rules a world must always keep, and checks them while testing. A broken rule, or a number too big to hold, stops the run with a clear message, and any failed run leaves a package that replays the failure with one command.
**You'll get:**
- Rules a world must keep, checked whenever you or Claude test
- A number too big to hold stops as a broken rule, never a wrong total
- Every failed run packaged, so one command replays the failure
- Mods add their own rules the same way the engine does

## Why
Design §9 asks that modules register invariants, checked every N ticks in debug and test runs, and that a
failure produce a failure bundle. Design §5 says overflow is an invariant failure in debug and test runs, never
a silent wrap. Neither exists today. A module has no way to state a rule a world must keep. An
`OverflowException` from `Fixed64` arithmetic or a `DMath` money helper escapes `World.Advance` like any other
exception. The drafted `m2-run-reports` will report it as an engine error (exit 3) until this goal lands.
Nothing packages a failed run so that it can be reproduced.

The epic lets this child start its invariant and overflow tasks once `m1-world-schedule` is on `main`, and it
is. Those tasks need none of the `Economicon.Persistence`, `Economicon.Net` or `Economicon.Session` projects. The
rest waits on other children and is planned last (*Approach*, step 0). `m2-tooling-acceptance` relies on the
bundles for the epic's **Visibility** item: "any failed run writes a failure bundle, and `econ replay <bundle>`
reproduces the failure with that one command".

## Done when
Items marked **[waits: `<child>`]** need work that is not on `main` when this goal starts. They come last here
and their tasks are planned after every task not marked [waits] (*Approach*, step 0, has the blocking rule).

- [ ] **Registering and checking invariants.**
      - **Registering.** A module registers invariants through `ModuleBuilder`, with the same public call for
        engine and mod code. Each invariant has a `pack:name` ID (`NamespacedId`). Registering two invariants
        under one ID fails the world build with a `WorldLoadException` that names the ID and both modules,
        with a test.
      - **Listing.** A public read on `World` lists its invariants (ID and module) in check order. That order
        is ordinal by ID: a test registers them in two different orders and reads the same list.
      - **Interval.** Whoever builds the world may pass in the check interval N, as an optional `WorldBuilder`
        property. N = 0 means never. "Checks on" means N > 0. Until the *On in debug runs* item lands, a world
        built without an interval does not check. That item sets the default.
      - **When checks run.** Tests with N = 1 and N = 7 over 30 ticks show that each invariant runs on exactly
        the documented ticks and on no others. It runs at the documented point of the tick. A test's invariant
        reads a value a system wrote earlier in the same tick.
      - **Cost of a passing check.** A passing check allocates exactly 0 bytes after warm-up, measured with
        `Economicon.Testing`'s `Allocation`.
      - **A failed check.** `Advance` throws one public exception. It lists every invariant that failed in that
        check, in check order, each with its ID, its module, the tick and its message. A test with two failing
        invariants reads both. The text is the same in two runs and under the culture-neutral, `en-US` and
        `tr-TR` cultures. An invariant that throws anything other than an overflow escapes `Advance` as an
        engine error, not an invariant failure, with a message naming the invariant and its module.
      - **Checks off.** With N = 0, a test shows that no invariant runs over 100 ticks. The tick reaches the
        invariants through one flag check, and progress.md cites the line.
- [ ] **Overflow is an invariant failure.**
      - **What is reported.** While checks are on, an `OverflowException` thrown by a system or an invariant
        on any tick is reported through the same exception as a failed invariant. This includes ticks that are
        not check ticks: a test with N = 7 overflows at tick 3. The report carries the engine's overflow ID,
        the tick, the ID of the system or invariant that overflowed, its module, and the overflow's own message
        naming the operation. The original exception is kept as the inner exception.
      - **One test per source:** `Fixed64` arithmetic in a system, a `DMath` money helper in a system, `checked`
        `long` arithmetic in a system, and an invariant.
      - **Checks off.** With checks off, the same overflow still throws (it never wraps) and escapes `Advance`
        as it does today. Other exceptions are never turned into invariant failures, with a test.
      - **Speed.** `econ bench engine --against <main's commit>` exits 0 on the owner's PC, so catching
        overflow and the off-path flag check cost no world scenario its budget. progress.md records the
        numbers.
- [ ] **A mod can use it (in-process).** `testmods/TestMod` registers an invariant through the public API alone.
      An in-process test makes it fail at a tick the test picks, and reads a failure naming its `testmod:` ID
      and TestMod's module. An overflow in a TestMod system is reported naming that system. No engine file
      names the mod.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is also green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs, the NativeAOT job and the hash comparison.
- [ ] **On in debug runs, and never changing state.** [waits: `m1-table-stores-hashing`]
      - **One switch.** Invariant checks and overflow reporting use the switch that M1's access check uses.
        There is no second switch.
      - **Default.** A world built without a check interval checks at the default interval in Debug builds and
        in every test run, whatever the build configuration. It does not check in `econ bench`'s Release runs
        unless a scenario turns checks on. A test shows each case.
      - **Read-only.** An invariant declares the stores it reads, as a system does. The access check fails an
        invariant that reads a store it did not declare or writes any store, naming the invariant and the
        store, with a test of each.
      - **Same result.** A world with stores and invariants runs 100 ticks with checks on and with checks off
        and gets the same hash trail.
- [ ] **Overflow on worker threads.** [waits: `m1-jobs`] An overflow inside a chunk that the job scheduler runs
      on a worker thread is reported as an invariant failure while checks are on, naming the system that
      scheduled the job, with a test.
- [ ] **Speed budget.** [waits: `m1-acceptance`] `econ bench` has the *Performance* scenario. On the owner's PC
      in Release it exits 0 within its budget, at exactly 0 bytes per tick on the tick thread and on every
      worker thread. It has a committed baseline for that PC, and the numbers are in progress.md.
- [ ] **Failures in the run report.** [waits: `m2-run-reports`]
      - **Scenario settings.** The scenario file sets the check interval and the number of log lines a bundle
        keeps, each with a default.
      - **A failed invariant.** `econ run` of a scenario whose invariant fails at tick N exits 1, design §9's
        code for an assertion or check failure. `report.json` says fail and lists each failed invariant with
        its ID, module, tick and message, plus the system for an overflow. `log.jsonl` holds every line written
        before the failure (the log is flushed on this path too, not only on engine errors).
      - **Overflow.** An overflow exits 1 as an invariant failure in a run with checks on. With checks off it
        stays an engine error (exit 3).
      - **What the report lists.** `report.json` lists the world's invariants (ID and module) and how many
        checks ran.
      - **Sweeps.** `econ sweep` counts a world with a failed invariant as a failed check: it exits 1 unless
        another world has an engine error (exit 3), as `m2-run-reports` orders them.
      - **Bounded output.** Every list has a default limit, a total and a way to page.
      - **Tests.** There is a test for every exit code this item adds.
- [ ] **Failure bundles.** [waits: `m2-replays`, `m2-run-reports`] (`m2-replays` brings `m2-snapshots` and
      `m2-binary-format` with it.)
      - **When a bundle is written.** Any `econ run` that fails in a tick writes a failure bundle into its run
        folder. A failure in a tick is a failed invariant (overflow included), a failed assertion, or an engine
        error. The bundle is for the run's first failure (lowest tick, then report order). The report lists the
        rest.
      - **What a bundle holds:**
        - the run's replay;
        - the snapshot before the failure. It is made when the bundle is written, by re-simulating a fresh world
          from the run's start to the end of the tick before the failure;
        - the last log lines, up to the limit, with the total;
        - the hash trail.
      - **Tests show:**
        - the re-simulated world's hashes equal the run's at every checkpoint the run recorded up to the
          failure, and its state hash equals the run's at the tick before the failure in a test run (hashed
          every tick);
        - a failure at tick 0 (the first tick) bundles the world as built;
        - a run that passes writes no bundle and re-simulates nothing (the test reads a counter);
        - a failing run re-simulates exactly once;
        - if the re-simulated world's hash differs from the run's, the bundle says so and gives both hashes, and
          the run's own exit code is unchanged. A test-only module that behaves differently on its second run
          shows this.
      - **Report.** `report.json` names the bundle and how long it took to write.
      - **Sweeps.** Each failed world of `econ sweep` writes its own bundle, and the sweep report lists the
        bundles with a default limit, a total and paging.
- [ ] **One command reproduces a failure.** [waits: `m2-replays`, `m2-run-reports`]
      - **Replaying a bundle.** `econ replay <bundle> --json` runs the bundle and reports the same failure as the
        run: kind, tick, invariant or assertion, system, module and message, with a field saying it matched the
        bundle. It exits as the run did: 1 for a failed check, 3 for an engine error. There is a test per
        failure kind.
      - **No match.** A bundle whose failure does not recur, or recurs differently, makes the replay exit 1 and
        say what differed.
      - **Untrusted input.** Bundles are untrusted input, read with `m2-binary-format`'s bounds-checked reader.
        Truncated, oversized and fuzzed (CsCheck) bundles are refused with a clear error and the documented
        exit code, never with a crash or an unbounded allocation.
      - **Other versions and modules.** A bundle recorded by a different engine version or module list is
        refused the way `m2-replays` refuses a replay. A bundle naming a module the catalog lacks is refused,
        naming it and its version.
      - **Help.** `econ help --json` lists the bundle form of `econ replay` with its exit codes, and the bundle
        format with its format version.
- [ ] **A mod's failure through the CLI.** [waits: `m2-replays`, `m2-run-reports`] A test runs TestMod's
      failing scenario through the CLI's entry point with TestMod in the module catalog. Its failure exits 1
      and writes a bundle, and `econ replay` on that bundle reproduces the failure at the same tick.

## Scope
**In:**
- Invariant registration through `ModuleBuilder`, the world's list of invariants, the check interval passed in
  by whoever builds the world, checking every N ticks, and the public failure exception.
- Reporting overflow from systems, invariants and (once `m1-jobs` lands) job chunks as invariant failures
  while checks are on.
- Wiring checks to M1's debug-run switch, and keeping invariants read-only under the access check.
- Invariant failures in `econ run`'s and `econ sweep`'s reports and exit codes. The scenario settings for the
  check interval and the bundle's log-line limit. Flushing the log on the exit-1 failure path.
- Failure bundles from `econ run` and `econ sweep`, re-simulated at bundle time. The bundle form of
  `econ replay`, with fuzzed, size-limited reading.
- The budget scenario and its baseline on the owner's PC.
- TestMod's invariant, in-process and through the CLI's entry point.
- Decision records for every choice under *Agents decide*.

**Out:**
- Snapshots, the replay file, `econ replay` itself and the per-store hash interval (`m2-snapshots`,
  `m2-replays`). This goal adds only the bundle form to `econ replay`.
- The run folder, `report.json`, the scenario file format, exit-3 handling and the log flush on engine errors
  (`m2-run-reports`). This goal adds fields and settings to them.
- Keeping rolling snapshots during a run, or snapshots inside replays. Bundles re-simulate instead (epic,
  *Decisions*).
- Diffing or bisecting a bundle against its run (`m2-diff-bisect`), and watches (`m2-queries-watches`).
- What a world does after a failed tick beyond reporting it (for example refusing further ticks). The epic does
  not ask for it.
- A separate interval for each invariant, running invariants in parallel on the job pool, and invariant checks
  in `econ bench`'s Release runs other than the budget scenario.
- Turning on overflow checks for all `long` arithmetic in tier L projects. That is a `quality/` setting
  `m1-fixed-math` left to the owner as a follow-up.
- Invariants with game meaning (the design's examples, such as money conserved or no negative stock). Games and
  mods write their own. The engine's invariants here are synthetic test and bench ones.
- Invariants written in content data or the rules layer (M3).
- A mod removing or replacing another module's invariant (the design does not describe it).
- Bundles for failures outside a tick, such as load errors and bad scenario files. These are usage or engine
  errors before any tick, and get no bundle.
- Reproducing bundles from tier A worlds on other machines (design §5). The engine's samples are tier L, and the
  summary says so.
- Any change to `tradegame-game`.

## Decisions already made
- **Invariants** are registered by modules and checked every N ticks in debug and test runs; a failure produces
  a failure bundle (design §9).
- **Overflow** is an invariant failure in debug and test runs, never a silent wrap (design §5). Outside them it
  still fails in every build (`m1-fixed-math`: overflow always fails, never wraps).
- **Debug runs** mean what M1's access check means: on in Debug builds and in every test run whatever the build
  configuration, and off in `econ bench`'s Release runs unless a scenario turns a feature on (epic,
  *Decisions*). Invariant checks and overflow reporting share that one switch.
- **Failure bundles** (epic, *Decisions*):
  - A bundle holds a replay, the snapshot before the failure, the last log lines and the hash trail, and it is
    reproducible with one command (design §9).
  - The snapshot is made when the bundle is written, by re-simulating a fresh world from the run's start to the
    tick before the failure. Runs keep no rolling snapshots, so a run that does not fail pays nothing.
  - The log is flushed on failure (M0 follow-up; `m2-run-reports` builds the flush).
  - A bundle names its modules by ID and version, and runs through the CLI's one entry point and its module
    catalog.
  - A bundle is written and read with `m2-binary-format`'s reader and writer.
- **Exit codes**: 0 ok, 1 assertion or check failure, 2 usage error, 3 engine error (design §9). Every listing
  has a default limit, a total and paging.
- **Engine numbers a game or mod would tune** are passed in by whoever builds the world or run: the check
  interval, the number of log lines a bundle keeps, and the default page size. They can move into content in M3
  without a rewrite.
- **Bundles are untrusted input**: bounds-checked readers, size limits, fuzz tests (design §8).
- **Where code goes**:
  - Registration, checks and overflow reporting go in `Economicon.Sim` (tier L).
  - The bundle format goes beside the replay format, in the project `m2-replays` puts it in.
  - Run-folder wiring goes where `m2-run-reports` put the scenario runner.
  - The dependency rule holds (design §3). Code goes only into projects the diagram names.
- **What already exists and is used as shipped:** `World` (`Advance`, `Tick`), `WorldBuilder` (its `required`
  init properties let this goal add an optional one without changing existing members), `ModuleBuilder`,
  `IModule`, `ISystem`, `SystemContext`, `WorldLoadException`, `Fixed64`, `DMath`, `NamespacedId`, and
  `Economicon.Testing`'s `Allocation`. For children not yet on `main`, use the names and shapes they ship, not
  the ones guessed here.
- **Determinism rules**:
  - No static mutable state.
  - Core and Sim read no wall clock.
  - Background threads come from the host (design §5).
  - No reflection-based serialization (principle 8).
- **No new package** (design §11). CsCheck is already a listed test tool.
- **Performance** is measured on the owner's PC in Release by `econ bench`, and allocation tests are exact.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Starting point.** This branch starts from `main`, which has `m1-world-schedule`.
   - **Blocking rule.** A task that needs another child's work merges `origin/main` first. If that work is not
     on `main` yet, the task is marked blocked with the reason "waits on `<child>` reaching main". This is not an
     owner question. The orchestrating session restarts the autopilot when the work lands.
   - **Waiting work.** It is planned after every task that needs nothing new, in the order its children can
     land:
     - the debug-run default, read-only invariants and overflow in job chunks (`m1-table-stores-hashing`,
       `m1-jobs`);
     - the budget scenario (`m1-acceptance`);
     - report fields, settings and exit codes (`m2-run-reports`, which needs `m1-acceptance` on `main` to
       finish);
     - bundles from `econ run` and `econ sweep` (`m2-replays` and `m2-run-reports`);
     - the bundle form of `econ replay`, fuzzed reading, and TestMod's bundle through the CLI (`m2-replays` and
       `m2-run-reports`).
1. **Research first.** One task studies how established engines and test frameworks register invariant checks,
   where in a tick they run, and how a failure carries its context. It also measures what one exception handler
   around the tick's system loop costs on `engine:schedule-load`. The decision records come out of this task.
2. **Registration and checking.** Registration, the load error, the world's list of invariants, the interval,
   checking every N ticks, the failure exception, the 0-byte proof, and TestMod's invariant in-process.
3. **Overflow.** Overflow reporting from systems and invariants, TestMod's overflow, then the `--against` bench
   check.
4. **[waits] work**, five tasks in the order of step 0.

About 8 tasks.

**Rejected:**
- **Invariants as ordinary systems in `Publish`.** They would run in release play, shift other systems' order
  and timing, and be able to write state.
- **Checking only at the end of a run.** The failing tick would be lost.
- **Rolling snapshots for bundles.** The epic rules them out: a passing run would pay for them.
- **A switch of this goal's own.** Two debug switches drift apart.
- **A world that refuses to advance after a failure.** Not asked for by the epic, and it would overlap with how
  `m2-run-reports` treats a world after an engine error.

## Performance
Measured on the owner's PC by `econ bench`, Release build. Exactly 0 bytes per tick after warm-up on the tick
thread and every worker thread.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 11 `m2-invariants-bundles` | `core-load` with 10 invariants checked every tick in a debug run | adds ≤ 10 % to the median tick; checks off add one flag check per tick | provisional |

**How it is measured.** This is its own bench scenario (the name is the agents' choice). It runs `core-load`
with 10 invariants checked every tick and the debug-run checks turned on, as "a scenario turns a feature on"
allows. In the same bench run, `core-load` runs with the same debug-run setting and no invariants. The median
tick of the first may be at most 10 % above the second's. The scenario has its own baseline.

**Checks off.** "Checks off add one flag check per tick" is proven three ways:
- the test in *Done when* showing that no invariant runs at N = 0;
- the cited line in progress.md;
- `core-load` with the 10 invariants registered and checks off, which stays within `econ bench`'s regression
  tolerances (`m1-measurement`: 10 % median, 25 % 99th percentile) of plain `core-load` in the same run.

The task waits on `m1-acceptance`, which ships `core-load`.

**Provisional budgets** follow the epic's rule:
- measure early;
- a budget that is met stands;
- agents may tighten one, never loosen it;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**No budget here.** Writing a bundle happens once, after a failure and outside any tick, so it has no budget.
Its time grows with the failing tick (*Risks*), and `report.json` reports it.

**Developer loop.** No new limit. Each fast test stays within the gate's 1 s, and bundle round trips go in the
slow tier if they need to. The summary states the full gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Invariants:** a mod registers its own invariants under its own `pack:name` IDs, with the same call the
  engine uses. They are checked with the same ordering rule and at the same interval as the engine's.
- **Failures:** a mod's failed invariant, or an overflow in one of its systems, names the mod's IDs and module.
  It produces a report entry and a failure bundle exactly like the engine's, and `econ replay` reproduces it.
- **State:** a mod's invariants read the mod's own state, and, once stores land, any store they declare. They
  can never write it.
- **Numbers:** the check interval and the bundle's log-line limit are passed in by whoever builds the world or
  run, never constants a mod cannot reach.
- **Limits:** no hooks, callbacks or options are added for modders. A mod cannot remove or replace another
  module's invariant (*Scope*, Out).

Proof: the *Done when* items "A mod can use it (in-process)" and "A mod's failure through the CLI".

## Visibility
A failure is something an agent reads, not something it digs for:
- the failure exception names the invariant, module, tick and, for an overflow, the system;
- `report.json` lists the world's invariants, the number of checks, every failure and the bundle;
- `econ replay <bundle> --json` says whether the failure recurred and what differed;
- `econ help --json` lists the bundle form of `econ replay` and the bundle format.

Agents use `econ run` and `econ replay` on TestMod's failing scenario (in-process, through the CLI's entry
point), not only the tests, and quote the report and the replay's JSON in progress.md.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- **Registration.** The form of the call (default: an add-invariant call on `ModuleBuilder`, the same for engine
  and mod code), the invariant's shape, what it is handed (at least the tick and its own ID), and how it reports
  a failure without allocating when it passes.
- **Where and when checks run.** The point in the tick (default: after the tick's last system and before the
  tick's metrics sample). Which ticks a check runs on for interval N (default: after each tick whose number is a
  multiple of N). The default interval in debug runs (default: 1).
- **The failure exception.** Its type and fields, and the engine's overflow ID (default: `engine:overflow`).
- **Overflow in a job chunk.** How an overflow rethrown by the job scheduler is recognized and traced to its
  system.
- **The bundle.** Its file layout and name, the default number of log lines it keeps (default: 100), and whether
  `econ replay <bundle>` starts from the bundled snapshot or from the replay's start. The default is the
  snapshot, with a test showing that both give the same failure.
- **Exit codes.** The code for a refused bundle (default: whatever `m2-replays` uses for a refused replay).
- **The bench invariants.** The shape of the 10 invariants in the bench scenario. Default: each reads every row
  of one column of `core-load`'s 65,536-row table store and checks a bound. None reads less.
- **Names.** The bench scenario's name, scenario setting names and report field names.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check, including making overflow anything other than a failure (a wrap or a clamp);
- any departure from the design, including a project the design §3 diagram does not have.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the invariant registration call, the invariant's shape, the world's list of
  invariants, the check interval property, the failure exception, the bundle reader and writer, and any new
  public member the tests or TestMod need.
- `benchmarks/baselines.jsonl`: the first baseline of this goal's bench scenario for the owner's PC only.
  Re-recording any existing baseline is the owner's.

## Risks and unknowns
- **Upstream work is still landing.**
  - The debug-run switch and the access check come from `m1-table-stores-hashing`, and the job scheduler from
    `m1-jobs`.
  - The run folder, report, scenario file and sweep come from `m2-run-reports`. The replay file, `econ replay`
    and snapshot writing come from `m2-replays` and `m2-snapshots`.
  - Use the shapes that shipped and follow the blocking rule in *Approach*, step 0.
- **An invariant that changes state** would make debug runs and release play give different results. Before
  stores are on `main`, a review rule covers it. After that, the access check and the on/off hash-trail test
  prove it.
- **Catching overflow in the tick.** An exception handler around the system loop can block inlining or cost
  time on the path that does not throw. The research task measures it on `engine:schedule-load` before it is
  built, and the `--against` check proves it afterwards.
- **Overflow on worker threads.** The job scheduler rethrows the lowest-numbered failing chunk's exception to
  the caller (`m1-jobs`). Whether it arrives wrapped is found out by the [waits: `m1-jobs`] item.
- **Bundle time grows with the tick of the failure**, since a bundle re-simulates from the run's start. The epic
  accepts this for M2, and `report.json` reports the time.
- **A re-simulation that does not reproduce** is a determinism bug, not a bundle bug. The bundle records the
  mismatch rather than presenting a wrong snapshot as the state.
- **Bundles are untrusted input.** Readers are bounds-checked, size-limited and fuzzed.
- **Agent rules** (`.claude/rules/*.md`) may need a line saying invariants never write state. Agents cannot edit
  those files; the summary lists the suggestion for the owner.
- **Context size.** Plan the research task and each implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~<the TestMod bundle test named in the summary>"`:
   green. The summary quotes its run's `report.json` failure entry and its `econ replay <bundle> --json` output,
   both naming the same tick and invariant.
3. `dotnet run --project src/Economicon.Cli -- help --json`: `replay` lists the bundle form, and the file formats
   include the bundle format with its version.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the *Performance* scenario listed with its numbers and baseline.
5. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
