# Every goal can prove its speed: an allocation-test helper and `econ bench` with stored baselines

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-06 by Claude from the draft M1 epic, approved under the owner's delegation of 2026-12-05 (continue through the plan without him). The epic itself is still a draft awaiting the owner
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Tools that prove the engine stays fast
**Summary:** Every part of the engine has to prove it is fast and wastes no memory. This gives agents a speed check that compares with earlier runs to catch slowdowns, and a memory check for their tests. Every later part of the engine uses both.
**You'll get:**
- A speed check that flags when the engine gets slower
- A memory check that proves code wastes nothing while a game runs
- Mods can add their own speed checks the same way

## Why
Every M1 goal must state a performance budget and prove it (design §9, principle 11). The tools for that
are thin today. Each M0 allocation test reads the runtime's byte counter by hand, and the rules that keep
that reading exact live only in a past goal's notes. The one benchmark is a stand-alone program with its
budget written in code. It has no baseline (the stored numbers of an earlier good run on the same machine),
so nothing can say "this got slower". This goal builds the two tools design §9 names: the allocation-test
helper in `Economicon.Testing`, and `econ bench`. It comes first because every later child uses both
(principle 10: build the debugging tools before the features).

## Done when
- [ ] **The helper.** A new project `Economicon.Testing` gives a test one call that runs a piece of code a
      stated number of times after a stated warm-up and returns the bytes allocated on the calling thread.
      Its own tests show: code that allocates nothing returns exactly 0; code that allocates one small
      object in one of 10,000 runs returns more than 0; an empty piece of code returns exactly 0 (the
      helper adds nothing of its own).
- [ ] **The helper is never quietly wrong.** In a test host where background garbage collection is on, it
      fails with a message that names the setting to change; a test proves it. The five M0 tests that read
      the byte counter themselves now use the helper, with the same names and the same exact-zero
      assertion: `git grep -n GetAllocatedBytes -- tests` prints nothing. The fast test tier, run 60 times
      in a row on the owner's PC, shows no allocation-test failure (the count is in progress.md).
- [ ] **The verb.** `econ bench <suite>` runs every scenario in the suite and prints, per scenario: median,
      99th percentile and maximum tick time, the hitch count, and the bytes allocated on the tick's
      thread. With `--json` it prints one JSON object with the same numbers, the machine it ran on and the
      baseline it compared with. Exit codes follow design §9: 0 all scenarios pass, 1 a scenario fails, 2
      a usage error (an unknown suite or argument), 3 an engine error (for example a baseline file that
      cannot be read). A test runs the verb for each exit code and parses the JSON.
- [ ] **Baselines.** A baseline is stored in a committed file, per machine and per scenario: median, 99th
      percentile and maximum. Tests show: with no baseline for this machine and scenario, the verb reports
      the numbers, says the baseline is missing and exits 1; asked to record, it writes a baseline only
      where none exists; asked to record over an existing one, it changes no file and exits 2 naming the
      entry.
- [ ] **Regressions.** A scenario fails when its median is more than 10 % over its baseline, its 99th
      percentile more than 25 % over (both provisional, see *Performance*), its median, 99th percentile or
      maximum is over the scenario's own budget, or it allocates any byte. A test runs the verb against a
      baseline whose stored median is half the measured one and gets exit code 1 with the scenario and the
      word `median` in the output; against the real baseline it gets 0.
- [ ] **`diag-load` through the verb.** On the owner's PC, in a Release build, `econ bench` on the suite
      that holds `diag-load` exits 0 against the budget in *Performance*, its baseline for that PC is
      committed, and 20 runs in a row on unchanged code all exit 0. Run back to back with the old benchmark
      program, the two medians differ by at most 10 % (provisional). All numbers are in
      progress.md.
- [ ] **A mod can use both.** `testmods/TestMod` references only the engine's public API (no
      `InternalsVisibleTo`). It adds its own scenario, `testmod:workshop`; a test hands it to the verb the
      way a mod is handed to `econ diag` today, and the scenario is in the report with its own numbers,
      judged against its own baseline. A test of TestMod's code uses the helper through
      `Economicon.Testing`'s public API alone.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three
      OS jobs, and the NativeAOT job, which still publishes `econ` with the new verb in it.

## Scope
**In:**
- The project `Economicon.Testing` with the allocation-test helper, its tests, and its declared public API.
- Moving the five M0 allocation tests onto the helper (in `ProfilerTests`, `MetricSamplerTests`,
  `JsonLinesLogTests` twice, `DiagLoadTests`), names and assertions unchanged.
- `econ bench <suite> [--json]`: scenarios, suites, the report, the exit codes.
- The baseline file: reading, recording where none exists, comparing.
- The regression check and each scenario's own budget.
- `diag-load` as the first scenario, and its baseline for the owner's PC.
- A public way for a game or mod to add a scenario, and TestMod's `testmod:workshop`.
- The decision records the workflow asks for (how bytes are counted exactly, how a scenario is timed and
  kept apart from the others, what identifies a machine, how a baseline is taken from noisy runs).

**Out:**
- Any scenario that needs a world, a system or a store. Each later M1 child adds its own.
- Counting allocation on worker threads. There are none until `m1-jobs`, which extends the helper.
- Running `econ bench` in CI, and the nightly benchmark job (`m1-acceptance`). In this goal CI builds the
  verb and runs its tests, and never judges a time on a shared runner.
- Frame benchmarks and offscreen scenes (M4). Hitch capture (M2).
- Removing `benchmarks/Economicon.Benchmarks` or its tests. The gate flags a removed project and removed
  tests, so that is the owner's call afterwards. The program stays and keeps working.
- Moving the background-collection setting into `quality/Economicon.Tests.props`. Each test project that
  measures allocation keeps setting it itself, as today.
- Guarding the baseline file as an owner-controlled path. Only the owner can add that line to
  `quality/protected-paths.txt`.
- The other verbs of design §9 (`run`, `sweep`, `inspect`, `help --json`, ...). `econ diag`'s error path.
- Changing `.claude/rules/performance.md` or `tests.md`, which still say "until `econ bench` exists".
  Agents cannot edit them; the summary reminds the owner.
- Any commit in `tradegame-game`.

## Decisions already made
- **The two tools and their homes**: the helper is in `Economicon.Testing`; the benchmark verb is
  `econ bench <suite>` (design §9, §3).
- **What a scenario reports**: median, 99th percentile and maximum tick time and the hitch count, compared
  with the stored baseline for the same machine, failing beyond a regression budget (design §9).
- **Allocation is exact**: zero bytes, no tolerance, in the fast test tier (design §9).
- **Exit codes** 0, 1, 2, 3 as design §9 defines them, and `--json` on the verb (principle 7).
- **`Economicon.Core` reads no clock** and takes no exception to `quality/BannedSymbols.Sim.txt` (M0 epic).
  Timing is taken outside simulation assemblies, or through a `TimeProvider` the host hands in.
- **`diag-load` keeps its M0 definition and budget**: 10,000 ticks after 100 warm-up ticks; each tick opens
  1,000 profiler zones, records 1,000 metric values across 100 series and writes 100 log lines
  (`work/m0-diagnostics/goal.md`).
- **Scenario names are namespaced `pack:name`**, as metric names have been since M0.
- **A machine is identified by hardware and system facts only** (for example the CPU model), never by a
  host name or user name: the repo is public.
- **No new package.** The helper and the verb are our own code (design §11; M0 chose its own benchmark
  program over BenchmarkDotNet, `work/m0-diagnostics/summary.md` A6).
- **No static mutable state** (principle 4) and **no reflection-based serialization** (principle 8): JSON
  is written with source-generated `System.Text.Json` or by hand.
- **Formats are held by tests that parse them**, as in M0. No golden file is granted.
- **A baseline is never re-recorded by an agent** (workflow doc, *Stop for the owner*). The owner
  re-records by removing the stored entry and recording again.
- **Developer-loop time is judged in minutes, not seconds** (owner, 2026-12-05).
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence
  for trade-offs, never something to copy.

## Approach
Turn what M0 learned by hand into two small tools, and prove them on the one scenario that already has
trusted numbers. `diag-load` has an approved budget and some thirty recorded runs, so a new harness that
disagrees with them is wrong, and we will know at once. Measure the run-to-run spread before building the
regression check, because the check is only as good as the noise allows. Rejected: adopting BenchmarkDotNet
for the verb (M0 found it reports neither the bytes over the measured ticks nor a per-tick 99th percentile
in a new process); waiting until a world exists (every child before that would have no common way to prove
a budget); a helper that tolerates a few bytes (that weakens an exact check).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D), Release build.
- **The helper** adds exactly zero bytes inside the measured region (a *Done when* test).
- **Scenario `diag-load`, run by `econ bench`**, at its M0 size: median at most 200 µs, 99th percentile at
  most 400 µs, maximum at most 2 ms, zero bytes on the tick's thread. These are the approved M0 numbers
  (3 % of the 6.9 ms frame for the median); the design gives none for this scenario.
- **The new harness measures the same thing**: its `diag-load` median is within 10 % of the old benchmark
  program's, run back to back (provisional).
- **Regression budget**, one for all scenarios: median at most 10 % over baseline, 99th percentile at most
  25 % over (provisional). The maximum is held to the scenario's own budget, not to the
  baseline: in M0 it swung between 487 and 992 µs on unchanged code.
- **Hitch count** for a sim scenario: the number of ticks longer than the scenario's maximum budget
  (an assumption, logged for the owner; the design defines a hitch for frames only).
- **No false alarms**: 20 runs in a row on unchanged code exit 0 (a *Done when* item).
- Developer loop: no new limit. Each fast test stays within the gate's existing 1 s. `econ bench` is never
  part of the gate. The summary states the full gate's time before and after.
The three provisional numbers (10 % and 25 % over baseline, and 10 % between the two harnesses) are measurement
tolerances, set under the owner's delegation and not by him. They are the agents' to settle from the measured
spread: if one cannot hold without false alarms, choose the tightest value that gives 20 clean runs in a row on
unchanged code, write the evidence in a decision record and log the value as an assumption for the owner. The
`diag-load` budget and the exact-zero allocation rule are the owner's and do not move.

## Moddability
No content yet (packs arrive in M3), so there are no defs or patch operations. What a C# mod or a game
reaches is the same public API the engine's own code uses:
- **Scenarios:** a mod adds its own benchmark scenario under a namespaced name (`testmod:workshop`), with
  its own budget. It is run, reported and compared with its own baseline exactly like `diag-load`.
- **Budgets are handed in** by whoever adds the scenario, not fixed inside the verb.
- **The helper:** a mod's or a game's own tests use it through `Economicon.Testing`'s public API.
- **Not reachable by a mod:** the regression budget. It is one engine rule, and loosening it is the owner's.
- Until the mod loader exists (M6), a mod's scenario is handed to `econ` in-process, as `econ diag` does.
- No hooks, callbacks or options are added for modders.
Proof: the *Done when* item "A mod can use both". TestMod stands in for a test pack until packs exist.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** internal naming and file layout; the public type and
member names; whether `Economicon.Testing` depends on NUnit; how bytes are counted and how the helper stays
exact beside fixtures that run in parallel; which assembly holds the scenario API; suite names and the name
`diag-load` takes inside the `pack:name` scheme; the shape of the JSON report beyond the fields listed;
where the baseline file lives and its format; what identifies a machine, within the rule above; how many
runs make a baseline and how they are combined; whether each scenario runs in a process of its own; how
recording is asked for on the command line; what the verb does in a Debug build (default: it says the build
is not optimised, measures nothing and exits 2); whether `econ info --json` lists `Economicon.Testing`
(default: no, `econ` does not load it).
**Owner decides (park in questions.md):** changing the `diag-load` budget or the exact-zero allocation rule; re-recording a baseline;
removing the old benchmark program or any existing test; any package; an owner-controlled file not granted
below; changing or removing an existing line in a granted file; anything that weakens a check; any
departure from the design doc.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the public API of the new `Economicon.Testing` and any new public member the scenario API needs in an existing assembly

## Risks and unknowns
- **Timing noise decides whether the regression check is worth anything.** In M0 the 99th percentile ran
  from 175 to 212 µs over twenty runs of one build. First task: measure the spread of `diag-load` over many
  runs, and test the proposed 10 % and 25 % against it.
- **What else runs on the PC.** Other agents and builds share the machine. A run during a build may look
  like a regression. Find out how much, early, and say in the report when a run was disturbed if that can
  be known.
- **Scenarios disturbing each other.** M0 needed a new process per run and a JIT setting to get stable
  numbers (`work/m0-diagnostics/summary.md`, A6 and A7). Several scenarios in one process may not measure
  the same as each alone. Spike it before choosing.
- **The helper beside parallel fixtures.** M0 found two ways the byte counter reads wrong: a background
  collection, and a runtime table charged to whichever thread is calling (assumption A9). The second cannot
  obviously be detected from inside the helper. Research it first.
- **Identifying a machine.** Too loose and two different PCs share a baseline; too strict and a system
  update orphans it. The same PC under Windows and under Linux is a case to decide.
- **Moving the five M0 tests.** The guard scan reads a renamed or removed test as a weakened check. Names
  and assertions must not change.
- **`Economicon.Testing` is the first engine assembly that is not Core or the CLI.** Check early that it
  builds under the shared settings (AOT analysis, declared public API) and that `tradegame-game` still
  builds.
- **Context size.** Plan each research spike and its implementation as separate tasks, as M0 learned.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary gives the
   suite's name): exit code 0, with `diag-load` and its numbers, the machine and the baseline.
3. Open the baseline file the summary points to: one entry for this PC and `diag-load`.
4. Halve the stored median in that file and run step 2 again: exit code 1, naming `diag-load` and `median`.
   Undo the edit.
5. Read in `work/m1-measurement/progress.md`: the spread measurement, the 20 runs, the 60 gate runs and the
   decision records.
6. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
