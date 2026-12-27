# Progress

## 2026-12-26 - Planned 8 tasks

Read goal.md, the bench verb (`BenchCommand`, `BenchCommand.Baselines`, `BenchCommand.Scenarios`,
`BenchOptions`, `BenchSuites`, `BenchReport`, `ScenarioReport`), what already runs a child
(`ChildProcess`, `BenchPass`, `BenchComparison`, `PassTimeLimit`), the baseline files
(`BaselineFile`, `BaselineEntry`), `benchmarks/README.md`, `docs/status/follow-ups.md` item 38 and the two
workflows that run the verb (`.github/workflows/nightly.yml`).

What the reading settled, and why the tasks are shaped as they are:

- **The parent can assemble its report out of its children's.** A child already prints the whole report under
  `--json`, and `BenchPass` already reads one back; what a child says about a scenario (`ScenarioReport`) is
  everything the parent has to print and to count. So the parent measures nothing itself and judges nothing
  itself: the judging, the baseline lookup and `--record` all stay on the one path they are on today, in the
  child. The risk that carries the design is whether a `ScenarioReport` survives the round trip through JSON
  (its last-tick `JsonElement`, its counts, its systems, what it was judged by), so T1 proves that before
  anything is built on it.
- **Two things a child cannot see by itself**, both planned as tasks of their own: a limit that names another
  scenario is read against what that scenario measured earlier in the same pass (ten-odd scenarios of the
  engine and presentation suites declare one), and the acceptance suite refuses a line that would leave a
  drawn scene out, which is exactly what a child's `--only` looks like. T5 and T3's second criterion.
- **The in-process path is the one the tests are already on.** Scenarios handed in through
  `Program.Run(..., Func<BenchmarkHost>, scenarios)` have no program of their own to start, which is both the
  mod's case the goal names and the whole bench test rig (`TestBench`). Keeping that path in-process is what
  keeps the existing bench tests green unchanged, so it is in T2 rather than left to a later task.
- **Old baselines stay readable only if a child-measured pass keeps the plain identity.** The `measuredUnder`
  shape is already part of a baseline's identity, so marking every row with "measured in a child" would make
  all 82 committed rows unreachable - against *Done when* item 5. T4 decides and records it; the expected
  shape of the answer is that the new way is unmarked and a pass measured in the process it was started in is
  what says so.
- **`--against` needs a decision, not a code change.** A comparison's pass is `econ bench <suite> --json`,
  which after T2 is a parent that starts children. The base build is an older commit that measures in one
  process, so for a while the two sides of a comparison measure different ways. T3 decides what to do about
  that and logs it for the owner.

Eight tasks because the goal carries three mechanisms that each stand alone and each need their own tests
(reading a child back, stopping a stuck or dead child, tying a child to its parent) on top of the
orchestration, the options, the baseline identity and the cross-scenario limits, and the owner-PC measurement
can only be done last. T8 is blocked on the quiet window the orchestrator arranges; everything before it can
be worked now.

No question is parked for the owner: every decision the plan names is an agent's, with the trade-offs logged
in questions.md as assumptions.

## 2026-12-26 - The guard scan is red on the goal statement, parked as Q1

`check.ps1` is red on this branch for a reason no session caused and no agent may fix: the guard scan's
`Test-OwnGoalStatement` allows a goal branch to hold goal.md only when the branch's commits hold one version
of it, and this branch holds two (`42176fd1` added it, `087dfd37` revised it), both already pushed. The three
ways out are the owner's: the statement on `main` and merged in, a line in `quality/approved-exceptions.txt`,
or a force push. Parked as Q1 with the first recommended, because it keeps the guard watching the statement.

The build and the fast tests are green; the guard scan is the only red step. Work on T1 to T7 is not blocked
by it, but no session of this goal can end green until it is answered.

## 2026-12-26 - T1 Read one scenario's whole report back out of a child pass

Two new types in `src/Economicon.Cli`, neither wired into the verb yet (T2 does that):

- `EconLaunch`: how econ starts another econ of the same build. `Of(processPath, assemblyName,
  besideTheBuild)` answers the launch, or none when there is no `<assembly>.dll` beside the build - which is
  how a single-file or ahead-of-time published econ is told apart before anything is measured, so such a
  build can fall back to measuring in the process it was started in. `OfThisBuild()` reads the three off this
  process; it is the entry point T2 calls.
- `ScenarioPass`: one scenario asked of a child (`bench <suite> --json --only <scenario>`), whose whole
  `ScenarioReport` is read back out of the child's standard output. A child that exits with neither 0 nor 1,
  prints nothing on standard output, prints something that is not a report, or reports anything but the one
  scenario it was asked for becomes one failed scenario naming that scenario, carrying the reason, the
  command line and what the child printed on both streams. Exit 1 is read and not obeyed: a scenario that
  failed its own check is the child's verdict on the scenario and comes back as the child reported it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build and fast tests green in 124.5 s; the guard scan
is red on Q1 alone (the goal statement in two commits), which no session may fix. New tests, all green:
`ScenarioPassTests` (10 cases, fast) and `EconLaunchTests` (5 cases, fast) in `tests/Economicon.Cli.Tests`,
`ScenarioPassProcessTests` (slow) in `tests/Economicon.Quality.Tests`.

- `ReportIn_AChildThatReportedTheScenario_AnswersEveryFieldTheChildPrinted` fills every field of a
  `ScenarioReport` - its last tick's own JSON, counts, systems, store hashes, baseline, what it was judged by,
  parallel work, median limit, added cost, saves, publications, frame hitches and GPU-inclusive frames - and
  compares the report read back with the report printed as JSON, so a field the generated reader drops fails
  it. The second test reads the non-numeric fields back by name as well, because a field written on neither
  side would compare equal in the first.
- The red step: dropping `LastTick` and `Judged` from what the reader answers fails exactly those two tests.
- `ScenarioPassProcessTests` starts a real child econ and asks it for a scenario no suite has. The child
  refuses the command line (exit 2) before it reads its host, so the case runs in any configuration, and the
  parent answers one failed scenario carrying `Unknown scenario '...'` and the child's command line.

**Looked at, not only tested.** `econ.exe bench engine --json --only engine:schedule-load` from the Release
build printed a 27,669-character report; read back through `ScenarioPass.ReportIn` it carries all of it:
median 14,700 ns, 201 systems, 1 store hash, the final state hash `0xE4F564B215F1AB88`, the judged window
(100 warm-up and 10,001 measured ticks, budgets 22,000 / 35,000 / 1,000,000 ns) with its baseline identity
naming this PC, and the one failure the missing baseline left.

### Decision: how a child that measures a scenario is started (T1, 2026-12-26)
**Options:** (a) the same launch econ itself was started with - this build's own launcher where the parent was
started as `econ.exe`, and the same `dotnet` pointed at the same assembly where it was started as
`dotnet econ.dll`; (b) one fixed launch for every child, `dotnet econ.dll`, as `BenchPass` uses for a
comparison. The two launches do not measure the same: `benchmarks/README.md` records `engine:core-load` at
2.0 ms through the launcher against 1.75 ms through `dotnet econ.dll` on the same code, and 10 to 15 % on
most tick loads, which is why every stored baseline of this PC is recorded through the launcher.
**Sources:** `benchmarks/README.md`, "How a 16-processor row for this PC is measured" and the re-recording of
2026-12-22, which re-recorded eight rows for no other reason than that they had been measured through
`dotnet econ.dll`.
**Chosen:** (a). Under (b) every child-measured number would be 10 to 15 % off the baselines this machine
holds, so every one of the 82 committed rows would read as a change the goal did not make - against *Done
when* item 5, which keeps the old baselines readable. (a) also keeps `--only` meaning what it means today: a
run of one scenario stays in the process it was started in, and a run of the suite measures that scenario in a
child started the same way, so the two agree. A comparison keeps its fixed `dotnet econ.dll` launch
(`BenchPass`), because there both builds are launched the same way and neither is this process.

**Routine choices.** The reading of what a child printed (exit code, whitespace, a parse, a report with no
scenarios) is written out in `ScenarioPass` rather than shared with `BenchPass.MeasurementsIn`: the two wrap
the same four facts in different answers - a comparison that ends with an exception against one failed
scenario among the rest - and about fifteen lines of reading are not worth a shared type that would have to
hand back either a report or a reason. `BenchPass`'s messages are the ones its own tests assert, and nothing
of it changed.

**Follow-ups noticed.** `ScenarioPass.Report()` does not yet answer for a child that cannot be started or that
outstays its timeout; that is T6, which owns both. `EconLaunch.OfThisBuild()` has no caller until T2.

## 2026-12-26 - The session cannot end green, for Q1's reason alone

After T1 the fast check is green on the build and the fast tests and red on the guard scan alone, on the one
line it was red on before this session started: `work/speed-test-isolation/goal.md : owner-controlled file
changed`. `Test-OwnGoalStatement` (`scripts/check.ps1:324`) allows a goal branch to hold the owner's goal.md
only while the branch's commits hold one version of it, and `42176fd1` and `087dfd37` hold two. Nothing of
this session touched the file (`git log 42176fd1..HEAD -- work/speed-test-isolation/goal.md` names only
`087dfd37`), the working tree is clean, and all three ways out are the owner's: a commit of the statement onto
`main`, a line in `quality/approved-exceptions.txt`, or a force push, which is blocked outright. So there is
nothing to revert and nothing an agent may do. status.md now says `stuck` rather than `slowed`, because the
repo cannot be made green until Q1 is answered; T2 to T7 can still be built and committed meanwhile.

## 2026-12-26 - T2 Measure a suite one scenario per child, in the suite's order

`econ bench <suite>` now starts one child econ per scenario, one after another, and puts what each child
reported where that scenario's own pass used to be:

- `BenchCommand.Run` is handed how a child of this run is started (`EconLaunch?`), which it carries in
  `BenchOptions.ChildLaunch`. `BenchSuites` hands in `EconLaunch.OfThisBuild()` for every suite econ itself
  brings (`engine`, `engine-render`, `presentation`, `idle-game`), because a child of this build knows each of
  their scenarios by name. The two callers whose scenarios no child could be asked for hand in none: a suite
  handed in by code (`VerbHost.BenchScenarios`, how a mod's scenario takes part until the mod loader exists)
  and, for now, `presentation-acceptance`.
- `MeasureSuite` measures a scenario in a child when the run selected more than one: a run of exactly one is
  the run a child itself is, so it measures where it was started and a child never starts a child of its own.
  The child measures, judges, looks its baseline up and records it on the one path a single-scenario run is
  already on; the parent reads its report back (`ScenarioPass`, T1), keeps the suite's order, and writes each
  scenario's lines as its child comes back. `--json` still writes the text nowhere and prints one object at
  the end.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build and fast tests green in 90.9 s (2,298 fast tests
in `Economicon.Cli.Tests` alone); the guard scan is red on Q1 alone, which no session may fix. New tests:
`BenchChildPerScenarioTests` (3 cases, fast) in `tests/Economicon.Cli.Tests` and
`BenchChildPerScenarioProcessTests` (2 tests, slow, 0.55 s) in `tests/Economicon.Quality.Tests`.

- The red step: with the condition that keeps a single selection in this process widened to every run, both
  fast cases fail - a run of one scenario handed a launch no machine can start reaches for a child instead of
  measuring.
- The slow pair drives three scenarios of a suite no econ has through real children of the Debug build: each
  child refuses the command line before it reads its host, which is the one answer a child of any
  configuration gives, so what is read off it is that there was a child for each scenario, asked for that
  scenario alone, in the suite's order. One test reads the text report (three lines, each child's command
  line, `3 scenarios: 0 passed, 3 failed.`), the other the one object `--json` prints.

**Looked at, not only tested.** The Release build, `econ bench engine --only engine:fixed-math --only
engine:dmath`: both scenarios reported in the suite's order, medians 1,348,700 and 4,256,700 ns, against
1,352,900 and 4,219,200 ns when each is asked for alone - 0.3 % and 0.9 % apart, which is the point of the
goal. `--json` on the same pair printed one object of 2,676 characters and nothing on standard error.
`econ bench engine --only engine:jobs-load-1-thread --only engine:jobs-load-8-threads` is the proof that the
children are real: the 8-thread scenario says its median is limited to 50 % of the 1-thread scenario's,
"which did not run before it in this pass", because it no longer runs in the same process. That is the gap T5
closes, and it fails loudly rather than quietly reading as a limit that held.

**Known gaps between here and the tasks that own them.** All three are the plan's own order, not discoveries:

- A scenario whose limit or allowance names another scenario now fails with "did not run before it in this
  pass" in a suite run (about twelve of the engine suite's, and one of the presentation suite's). T5 owns it.
  Until it lands, `econ bench engine` reports those scenarios as failed, so the branch's own full check is
  not green on a bench job; nothing merges before T5.
- No option of the parent's command line reaches a child yet: `--record`, `--baselines`, `--pictures`,
  `--hitch-over`, `--nightly`, `--frames-in-flight` and `--trace-fences`. A recording run of a suite now
  measures and records nothing. T3 owns it.
- A child that cannot be started, or that outstays its limit, still throws out of the verb rather than
  becoming one failed scenario. T6 owns it, and `ScenarioPass.Report()` is where it lands.

**Routine choices.** The launch is carried in `BenchOptions` rather than threaded through the four methods
between the verb and the pass: it is what the run measures with, as the baseline file and the hitch line are,
and the alternative adds a ninth parameter to a method that already has eight. `BenchSuites` gained
`BenchTheBuildsOwn` because naming `EconLaunch.OfThisBuild()` at four branches pushed `Bench` one line over
the length the analyzer allows. Each child is given the time limit of a pass of its one scenario
(`PassTimeLimit.OfAPassOf`), which is the limit production already derives for a pass; what happens when it is
reached is T6's.

**`presentation-acceptance` is left measuring in the process it was started in.** A child is asked for one
scenario with `--only`, and that suite refuses such a line: it is an acceptance run only while it measures the
whole drawn inventory, which is checked before anything is measured. Measuring its scenes in children would
have turned every acceptance run into a suite of refused children. T3's second item owns what a child of that
suite is asked for instead, so the suite waits for it rather than being broken in between.

**Follow-ups noticed.** None beyond the three gaps above, each of which already has its task.

## 2026-12-26 - T6 Make a child that dies or sticks one failed scenario

Taken on in the same session as T2 because the session cannot end while Q1 keeps the check red, and this is
the gap T2 opened: a child that never reported threw out of the middle of the suite.

`ScenarioPass.Report()` now answers for every way a child can leave no report, not only for a child that
printed the wrong thing:

- A child that cannot be started at all - no program of that name on this machine, or no folder to run it in
  (`ChildProcess.Started`) - is one failed scenario carrying why and the command line.
- A child that outstays the limit its pass was given is stopped with everything it started
  (`ChildProcess.Run`, which kills the whole tree on Windows) and is one failed scenario saying it did not
  finish within that limit.
- A child that exits with anything but 0 or 1, which is what a child that crashed leaves behind, was already
  one failed scenario (T1) and still is.

The one failure is composed in one place now: `OneFailedScenario(why)` makes the report, and
`ItMeasuredNothing(why, printed)` is what a child that ran and printed something adds the command line and
both streams to. A child that never ran has no streams to quote, so its reason is the message of what it
threw, which already names the command line.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build and fast tests green in 215.4 s; the guard scan
red on Q1 alone. Tests, all green:

- `ScenarioPassTests.Report_AChildWhoseProgramIsOnNoMachine_IsOneFailedScenarioSayingSo` (fast). The red step:
  before the catch, it threw `InvalidOperationException` out of the test.
- `ScenarioPassProcessTests.Report_AChildThatOutstaysItsLimit_IsOneFailedScenarioSayingItWasStopped` (slow):
  a real child econ asked for `engine:core-load` with a one-millisecond limit, which no runtime starts in. It
  comes back as one failed scenario naming the limit and the command line; `ps` after the run shows no econ
  left behind.
- `BenchChildPerScenarioProcessTests.Run_ASuiteWhoseMiddleScenarioDies_ReportsThreeWithTheOtherTwoMeasured`
  (slow, 32 s with the build): three scenarios of the engine suite measured by children of an optimised econ
  of this commit (`BaseBuildCache`, as `PassBaselinesTests` builds one), the middle one a name no suite has.
  All three are reported in order, the middle one carrying `Unknown scenario`, and the other two with medians
  of their own - `engine:entity-ids` and `engine:fixed-math`, the suite's two cheapest at 335 ms and 399 ms a
  pass. The run exits 1.
- The text half of acceptance item 1 is `Run_ASuiteOfThreeScenarios_WritesEachChildsLinesAsItComesBack`
  (T2): each child's name and command line are in the text report as well as in the JSON.

**By construction, not by test.** That a child's limit is read off its one scenario is
`PassTimeLimit.OfAPassOf([scenario])` at the one place a child is made (`BenchCommand.MeasureSuite`). Nothing
observable tells one derived limit from another without a program that hangs on any command line, which no
cross-platform program is; the stuck-child test proves a limit is applied, honoured and reported.

**Follow-ups noticed.** None. T7 (no child left behind when the parent is stopped) is the remaining half of
the same *Done when* item and has its own task.

## 2026-12-26 - T3 Give each child the run's own options, and settle what a comparison does

Three parts, each committed as it went green.

**The run's options reach every child.** `BenchOptions.WhatAChildIsGiven(recording)` composes what a child is
given between the suite and `--only`: `--for-a-suite-run`, the baseline file as the absolute path the parent
resolved (never the child's own default, which is read under the folder econ was run in), and then
`--record`, `--pictures`, `--hitch-over`, `--nightly`, `--frames-in-flight` and `--trace-fences` as the line
asked for them. The two drawn-suite options are left off where the run asked for neither, so a child's command
line holds what was asked for rather than what it would have defaulted to.

`--record` is decided per scenario, not per run: a suite where some scenarios already have a baseline records
only the rest, and a child asked to record a scenario that already has one would refuse the whole line and
measure nothing (`BenchCommand.MeasureOnTheHost`). The condition is the one the parent already used to decide
whether a recording run is worth starting, now named `NoBaselineIsStoredFor`.

**A child measures one scene of an acceptance run.** `presentation-acceptance` refuses a line that would leave
a drawn scene out, which is every line a child is given. `--for-a-suite-run` says the run measures one
scenario on behalf of a run of the whole suite that has already been held to the whole inventory, and the rule
stands down for it. The suite's scenes are measured in children again (T2 had left it measuring in one
process until this was settled); a run that hands drawn scenes in by code still measures them all in the
process it was started in, because no econ declares them.

**A comparison measures both builds whole.** Recorded as assumption A2 with `Owner review:`. `BenchPass` now
starts every pass with `ECONOMICON_BENCH_IN_ONE_PROCESS=1`, and `EconLaunch.OfThisBuild()` answers no launch
when it is set, so a comparison measures each build's suite as one pass. Without it, this build's pass would
have measured one child per scenario while a base build of an older commit measured the suite in one pass, and
`benchmarks/README.md` records 10 to 15 % between ways of measuring: that difference would have gone into
every ratio the comparison judges. A variable rather than an option, because an econ of an older commit
refuses an option it does not know and would measure nothing at all.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build and fast tests green in 178.2 s; the guard scan
red on Q1 alone. 2,303 fast tests in `Economicon.Cli.Tests`, and the comparison fixtures
(`BenchPassTests`, `BenchComparisonTests`, `ComparedBuildsTests`, 47 tests) green and unweakened. New tests:

- `BenchChildOptionsTests` (2, fast): every option of a run reaches every child, with the baseline file as the
  absolute path, `--record` only on the scenario this machine has nowhere to record yet; and a run that asked
  for nothing gives its children the baseline file alone. Read off the command line each child was started
  with, which a child that cannot be started carries into its one failure - so no process is started.
- `PresentationAcceptanceTests.Bench_TheAcceptanceForASuiteRunWithOneScene_IsNotRefusedAndGoesOnToReadTheHost`
  (fast). The red step: with the rule's `ForASuiteRun` guard removed it fails on all three assertions. The four
  tests that hold the refusal for a line a person typed stay green and unchanged
  (`PresentationAcceptanceTests`, two of them, plus the caller's-scene one, plus
  `TestModPresentationBenchTests`).
- `EconLaunchTests.OfThisBuild_AProcessAskedToMeasureInOneProcess_IsNone` (fast): a launch is found for this
  build, and none once the variable is set. It restores whatever it found.
- `BenchPassTests.Measure_APass_IsAskedToMeasureTheWholeSuiteInOneProcess` (slow): the fixture econ writes
  down the variable it was given beside the arguments it was given, so what a pass asks a build for is read
  from the build's side. The red step: setting the flag to false fails it. It also holds the variable's name
  against the engine's own constant, because the fixture is another program and cannot share it.

**Looked at, not only tested.** The Release build, `econ bench engine --baselines <scratch> --record --only
engine:entity-ids --only engine:fixed-math`, five times: each child reported "recorded run n of 5 of the
baseline", the partial runs went to the scratch file's own recording sidecar, and the fifth run wrote both
rows into the scratch baseline file - the rows a recording run wrote before this change, from children.
Scenario order was the suite's own (`engine:fixed-math` before `engine:entity-ids`). No committed baseline was
read or written: the whole check ran against a scratch file, which was then removed.

**Routine choices.** `--for-a-suite-run` is given to every child and not only to an acceptance one: it states
a true fact about the run, and one shape of child command line is easier to read than two. It is in the usage
line and in the verb's options under `econ help` (and `econ help --json`), so a reader of a child's
failure can run the same line by hand. There is no `econ help <verb>`: the one help verb lists every verb.

**Still open from T2's list.** T5 (a limit that names another scenario, read across processes) is the one gap
left; T4 and T7 are untouched by this task.

## 2026-12-26 - T4 Say which way each scenario was measured, in the report and in a baseline

**What changed.** A baseline's identity now says which way the run that recorded it measured the scenario, and
every scenario of a report says it of itself.

- `BenchCommand.ShapeOf` takes whether the pass shared its process with the rest of its suite and appends
  `beside the rest of its suite` to the shape when it did, so such a pass is stored and looked up under an
  identity of its own (`BenchCommand.BesideTheRestOfItsSuite`). A pass measured in a process of its own - a
  child of a suite run, or a run that selects exactly one scenario - keeps the plain identity, which is what
  all 82 committed rows are stored under. `BesideTheRestOf` is the one place that decides it: more than one
  scenario in the pass and no way to start a child.
- The `--record` refusal and the per-scenario baseline list (`NoBaselineIsStoredFor`,
  `BaselinesOfEveryScenario`) now read the baseline under the same identity the pass is judged and stored
  under. They read the plain identity before, which was a bug this task's own first draft introduced: a suite
  run measured in one process would have been told its baseline was missing by one of them and found by the
  other.
- `ScenarioReport.MeasuredIn` carries `a process of its own` or `one process with the rest of its suite`, set
  in `PassLeft.Of` from the same fact. It is an added, optional field: an older report that does not carry it
  reads back as none. The text report prints it as one indented line under the scenario's numbers, first of
  the lines the pass says about itself, because it qualifies every number above it.
- `ScenarioPass.ReportIn` sets it on the row it reads back from a child whatever the child printed: the parent
  started that child for that one scenario, so the fact is the parent's own knowledge and does not depend on
  the child's build being new enough to report it. A child that left no report says it in the one reason it
  failed instead, and its row carries no number to qualify.
- `benchmarks/README.md` gained *Which process a row was measured in*, and the bullet about measuring the
  whole suite now says that every row below was recorded that way while a suite run no longer measures that
  way.

**The decision** is questions.md, A3 (`Owner review:`): the plain identity for a pass measured on its own,
against marking every row. Marking every row would have taken all 82 committed rows out of reach of the run
meant to read them, and re-recording them is the owner's alone, so it was rejected on that alone.

**Evidence.**
- `dotnet test tests/Economicon.Cli.Tests --filter "TestCategory!=Slow"`: 2306 passed, 0 failed, 8 s.
- `BenchMeasuredInTests` (new, 2 fast): a suite of several measured in one process says it of every row, in
  the JSON and as one line per scenario in the text; a run that selects one scenario says a process of its
  own. Red step: swapping the two phrases fails all four of these and the two report-text tests below.
- `ScenarioPassTests.ReportIn_AChildThatSaidNothingAboutTheProcessItMeasuredIn_IsARowSayingAProcessOfItsOwn`
  (new, fast): a child's report with the field absent still comes back as a row that says it. This is the one
  that catches an older base build's report, which `--against` starts.
- `BenchChildPerScenarioProcessTests.Run_ASuiteWhoseMiddleScenarioDies_ReportsThreeWithTheOtherTwoMeasured`
  (slow) now also reads the field off two rows measured by real children, and asserts the row of the child
  that measured nothing carries none: 1 passed, 41 s.
- The 22 fast tests that broke when the identity changed were the rig's own: they hand their scenarios in by
  code, so every suite of more than one is a pass measured in one process and records its rows under the new
  shape. `TestBench.BesideTheRestOfItsSuite` marks them, and `BenchRecordTests.WriteRuns` takes the shape to
  write. No expectation was loosened; two report-text tests gained the new line as the task changed that text.

**Looked at, not only tested.** The Release build, `econ bench engine --only engine:fixed-math --only
engine:entity-ids --baselines <scratch>`: both rows read `measured in a process of its own`, under real
children. The same line with `ECONOMICON_BENCH_IN_ONE_PROCESS=1`: both rows read `measured in one process with
the rest of its suite`, and the medians differ as expected - 1.60 ms against 1.39 ms on `engine:fixed-math`,
the isolated one the slower because it pays its own cold start. `--json` of one scenario carries
`"measuredIn"` as `a process of its own`. The scratch folder was removed afterwards; no committed baseline was
read or written.

**Follow-up noticed.** The README's *Known to differ* and *One possible small change* paragraphs describe rows
measured the old way; T8 is where they are measured again and the misfits are listed for the owner.

## 2026-12-26 - T5 Read a limit on another scenario across two processes

**What changed.** A scenario whose median limit or added-cost allowance names another scenario is read against
what that scenario measured earlier in the pass, whether the pair shared a process or was measured in two.

- `MeasuredEarlier` is the new value and the new word: `<pack:name>=<median>,<99th>,<maximum>` in nanoseconds,
  written by the parent and read by the child. It owns both directions of the format, so the two can never
  drift apart.
- `econ bench` takes `--measured-earlier <word>` (repeatable), documented in the usage line and in
  the verb's options under `econ help`, read back from `econ help --json` with its argument and meaning.
  A run seeds the pass's measurements with what it was handed before its first scenario
  runs (`WhatThePassHasMeasuredAlready`), so the judging code is the code a pass in one process uses, with
  nothing added to it.
- The parent keeps what each child measured (`WhatTheChildMeasured`, read off the row the child reported) and
  hands the scenarios a child's limits name over to it (`WhatItsLimitsAreReadAgainst`). A child that measured
  nothing - which says so by carrying no process it was measured in (T4) - leaves nothing to hand over.
- A word that is not a measurement is a usage error, which is the boundary this mechanism gets: the only
  writer of these words is this engine's own parent, so a malformed one comes from a person writing the line
  by hand, who gets the verb's usage.

**The regression this closes.** From T2 until now, every scenario of a suite run whose limit named another
failed with "which did not run before it in this pass". Ten places in the engine suite declare such a limit,
several of them for more than one scenario, and the presentation suite one. The branch judged nothing on
them.

**Evidence.**
- `dotnet test tests/Economicon.Cli.Tests --filter "TestCategory!=Slow"`: 2316 passed, 0 failed.
- `BenchLimitAcrossProcessesTests` (new, 10 fast cases): the median-limit reading and the added-cost
  difference a run handed the earlier numbers reports are the very objects the pair measured in one process
  reports; a limit whose scenario was neither measured nor handed over reports no reading and fails the
  scenario; seven malformed words are each a usage error. Red step: seeding the pass under a name no limit
  asks for fails the first two.
- `BenchChildPerScenarioProcessTests.Run_AScenarioLimitedToAShareOfAnotherMeasuredInItsOwnChild_ReadsItAgainstWhatThatChildMeasured`
  (new, slow): the engine's own jobs-load pair in two real children, asserting the reading is of the very
  number the first child reported: 1 passed, 41 s. The engine's pair and not a fabricated one, because the
  limit has to be declared on both sides - the parent reads it to know what to hand over, the child reads its
  own copy of the scenario to judge it - and in the engine both sides are the one declaration.
- `BenchParallelScenarioTests` and `BenchAddedCostTests` are unchanged and green.

**Looked at, not only tested.** The Release build, `econ bench engine --only engine:jobs-load-1-thread --only
engine:jobs-load-8-threads --baselines <scratch>`: the eight-thread row reads "the median of 514600 ns is
0.133 of engine:jobs-load-1-thread's median of 3874600 ns; its limit is 0.5", measured in two children. Before
this task the same line said that scenario did not run before it in this pass. The scratch folder was removed;
no committed baseline was read or written.

### Decision: how a limit that names another scenario is read across processes (T5, 2026-12-26)

**Options:**
- *Hand the child the three times the named scenario measured* (chosen). The parent already has them: it
  keeps every child's row, and a row carries the median, the 99th percentile and the maximum, which are the
  only numbers a limit reads (`AddedCost.Of` reads all three, `MedianLimitReading.Of` the median). The child
  seeds its pass with them and judges the limit with the code a pass in one process uses, so there is one
  judging place and the reading is the same object either way. Both halves of the pair are then measured in
  isolation, which is what the goal is for.
- *Measure the pair in one child.* Keeps the two in the same warmed process, which is how the stored numbers
  were taken. Rejected: it takes the isolation away from the scenarios that have a limit, which are the
  parallel ones a stale runtime hits hardest, and it spreads: four of the engine suite's allowances name
  `engine:core-load`, so the "pair" becomes a group measured together, which is the whole suite again for a
  good part of it. It also needs a child to report several scenarios and the parent to match each
  row to its scenario.
- *Let the parent read the limit after the child answers.* No new option and no new word. Rejected: the
  verdict is the child's - a limit over its share fails the scenario, and the exit code and the failure list
  are built where the judging is - so the parent would have to re-judge a row it was handed, which is the
  judging logic in two places and two ways for them to disagree.

**Sources:** the code of this repository, read in this session: `ScenarioJudgement.ReadItsMedianLimit`
(src/Economicon.Cli/ScenarioJudgement.cs:200), `AddedCost.Of` (src/Economicon.Cli/AddedCost.cs:37),
`BenchCommand.JudgementOf` (src/Economicon.Cli/BenchCommand.Baselines.cs:144), and the limits the engine suite
declares (`EngineSuite.JobsLoad`, `EngineSuite.CoreLoadBudgets`, `EngineSuite.PeersLoad`,
`EngineSuite.PublishLoad`, `EngineSuite.CommandLoad`, `EngineSuite.ReplayLoad`). Measurement: the Release run
above, 0.133 of the one-thread median against a limit of 0.5, where a suite run before this task read nothing
at all.

**Chosen:** the first. It is the only one that keeps both halves of a ratio isolated, keeps one place that
judges a limit, and needs nothing new of a child but one more word on its command line.

**The gate.** `scripts/check.ps1`: build ok, tests (fast) ok in 109.5 s, guard scan red on
`work/speed-test-isolation/goal.md` alone, which is Q1 and the owner's. The run before it failed three tests -
one audio decoder patience test and two `econ serve wrote no connection file` timeouts - on a run whose fast
tier took 1,502 s instead of about 100, the PC being saturated at the time. All three pass on their own
(`Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAndHoldsOnlyItsBuffers` 1 passed,
`Query_OfAViewTheRunningWorldDoesNotHold_IsRefusedWithWhatItHolds` and
`SetTunable_OfWhatTheWorldWouldRefuse_IsRefusedWithTheEnginesOwnReason` 4 passed), and none of them touches
`econ bench`. Noted as a follow-up rather than acted on: three patience-based tests give up quietly enough to
fail under load.

**One split this task needed.** `BenchCommand.cs` passed the 400-line guard at 419, so how a scenario is
measured in a child of its own moved into `BenchCommand.Children.cs`: starting the child, what it is handed of
the run it belongs to, and what the parent keeps of what it measured. `BenchCommand.cs` is 336 lines and
nothing changed but the file a method sits in.

## 2026-12-26 - T7 Leave no child behind when the parent is stopped

**What changed.** `ChildrenEndWithThisProcess` puts econ in a job object of its own the first time it starts a
child (`ChildProcess.Started`, before the child exists), with the one limit `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`
and no name, so the only handle to the job is econ's own. When econ ends for any reason - its own exit, Ctrl+C,
the task manager, a crash - Windows closes that handle and ends every process in the job with it. A process
started by a process in a job is in that job too and cannot leave it unless the job allows it, which this one
does not, so every child and every child of a child is in it and nothing econ did not start ever is. Off
Windows the call answers false and does nothing; a child there carries on measuring until its own pass ends.

**Evidence.**
- `ChildrenEndWithThisProcessTests` (new, 2 fast): the arrangement holds on Windows and nowhere else, and the
  calls after the one that made it say the same. The whole fast tier is green with the test host itself in
  such a job: 2318 passed, 0 failed.
- `ChildrenEndWithTheParentTests.ARunStoppedWhileAChildMeasured_LeavesBehindOnlyWhatEconDidNotStart` (new,
  slow): an optimised econ of this commit measures `engine:sweep-load` and `engine:core-load`, the first in a
  child of its own; as soon as that child exists the parent alone is stopped - not its tree - and the child is
  gone within a second. Beside the run the test holds a shell of its own, started by nothing of econ's, which
  is still running afterwards. 1 passed, 36 s.
- **The red step, and what it caught.** The same test run against the commit before the job
  (`BaseBuildCache.Of("HEAD~1")`) fails: "Expected: True, But was: False". It did not fail at first. An
  orphaned child dies on its own about two seconds after its parent, when it finishes its pass and writes its
  report into a pipe whose only reader is gone, and this session's shell sets
  `ECONOMICON_CI_TIMEOUT_SCALE=3`, which stretched the test's patience to three seconds and let that look like
  a child that had been stopped. The patience is now a fixed second and the one timeout here that no scale
  stretches: ending a process is the kernel's work and takes no longer on a slow machine, while the pass an
  untied child would carry on measuring takes longer there. Two seconds of a freed-up machine is the harm this
  task is about, so the test has to tell them apart.
- Nothing but `ChildProcess` starts a process on Windows (`CpuModel` starts `sysctl`, on macOS only), so there
  is no process of econ's that is meant to outlive it and would now be ended with it.

### Decision: how a child is tied to the parent that started it (T7, 2026-12-26)

**Options:**
- *A job object with kill-on-job-close* (chosen). The parent needs no cooperation from the child, so it covers
  every process econ starts and not only an econ: the `git` and `dotnet build` a base build is made with go
  too. It is immediate, it cannot be out of date (a child of any build, however old, is in the job), and it
  ends a child of a child as surely as a child. It is Windows only, and it is the first native call in
  `src/` - every other native dependency in this repository comes through a package. To reverse: delete one
  file and one call, and nothing else in the engine knows about it.
- *The child watching the parent it was started by.* econ would hand each child its own process id and the
  child would end itself when that process was gone. It works on every operating system and needs no native
  call. Rejected for this task: it only ever covers an econ, so a comparison's `git` and `dotnet build` stay
  behind; a child of an older build does not know the option, and `--against` starts exactly such builds; and
  it costs a thread and a poll in every child, which the measurement would then have to be shown not to see.
  To reverse: an option and a watcher thread to remove.
- *Nothing, and let a stopped run leave its child measuring.* The cheapest, and what the engine did until
  now. Rejected: a child measuring `engine:sweep-load` holds the machine for seconds after the run that wanted
  its numbers was gone, and a suite of forty scenarios stopped near its end leaves a child that is still
  loading a world.

**Sources** (read in this session):
- <https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects>: "After a process is associated
  with a job, by default any child processes it creates using CreateProcess are also associated with the job";
  "if the job has the JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE flag specified, closing the last job object handle
  terminates all associated processes and then destroys the job object itself"; "The ability to nest jobs was
  added in Windows 8 and Windows Server 2012." A child cannot break away unless the job carries
  `JOB_OBJECT_LIMIT_BREAKAWAY_OK` or `JOB_OBJECT_LIMIT_SILENT_BREAKAWAY_OK`, which this one does not.
- <https://learn.microsoft.com/en-us/windows/win32/api/jobapi2/nf-jobapi2-assignprocesstojobobject>: "If the
  process is already associated with a job, the job specified by hJob must be empty or it must be in the
  hierarchy of nested jobs to which the process already belongs, and it cannot have UI limits set." econ's job
  is made empty and given no UI limits, so a run inside the agent's own job (`scripts/agent-job.ps1`, which
  uses this same mechanism) nests inside it.
- The measurement above: an orphaned child of `engine:sweep-load` held the machine for about two seconds after
  its parent was stopped, and is gone in milliseconds with the job.

**Chosen:** the job object. The owner's PC is Windows and the engine is built for PC; the one thing the
cross-platform option buys is Unix, where no agent of this project measures, and it pays for it by covering
less of Windows than the job does.

**Follow-up noticed.** Off Windows nothing ties a child to its parent. If a Linux runner ever measures, the
child watching its parent is the way to cover it, and the two can live side by side.

**The gate.** Red on `work/speed-test-isolation/goal.md` alone, which is Q1 and the owner's. The run before
that was starved: another session held the PC at about 80 % while it ran, and six fast tests were listed over
the 3 s limit, two of them absurdly so (`ShutdownWhilePaused` and
`ChangeSpeedTo_OutsideTheSpeedsTheToolsOffer_IsRefusedAndChangesNothing`, 1,916 s each - both are in-process
waits on threads and neither touches a child process). Each fixture passes in 1 to 3 s on its own. The gate
normally leaves the 3 s limit unjudged on a busy PC; this run judged it anyway, which is a follow-up for
whoever owns that check, not a finding about this task.

## 2026-12-26 - Seven of eight tasks pass; the last waits for a quiet PC

T1 to T7 all pass. T8 - the comparison on the owner's PC of at least three scenarios, alone against in-suite,
before and after, with the whole-suite timings beside it - is the only task left, and it is blocked by the
quiet window the orchestrator arranges: another session held this PC at 80 to 83 % through the last two gate
runs, and a measurement taken against that would say nothing about what the change did.

Nothing else is left to work. The gate is red on `work/speed-test-isolation/goal.md` alone (Q1, the owner's),
with build and the fast tests green.

**One defect found reading the diff back (T7, 2026-12-26).** `ChildrenEndWithThisProcess.Arranged` threw a
`Win32Exception` where Windows refused, and `ChildProcess.Started` calls it before its own `try`, so that
exception would have left the top of econ as a crash - exactly what that method's own doc comment says must
not happen ("an engine error a verb can report, rather than a Win32Exception out of the top of econ",
work/bench-ab/progress.md, T5, follow-ups). It now throws an `InvalidOperationException` naming what econ
could not do, with Windows's own message and the error code kept inside it, which `ScenarioPass` already turns
into one failed scenario with a reason. Covered by
`ChildrenEndWithThisProcessTests.WhatWindowsRefused_AnErrorWindowsAnswered_IsAnEngineErrorSayingWhatCouldNotBeDone`;
the refusal itself cannot be provoked on a working Windows, so the test pins the shape of the error rather
than the call that makes it. Fast tier after the fix: 2319 passed, 0 failed.

**T4 checked again on the real files (2026-12-26).** Five recording runs of `engine:entity-ids` and
`engine:fixed-math` through real children wrote five rows into a scratch recording sidecar, none of them
carrying `measuredUnder` - the plain identity, which is the identity all 82 committed rows are stored under,
so a child-measured pass records over none of them and is read against them. The same line with
`ECONOMICON_BENCH_IN_ONE_PROCESS=1`, which makes the run measure its whole suite in one process, wrote
`"measuredUnder":"beside the rest of its suite"` into a sidecar of its own. That is T4's whole claim, read off
the files rather than off a test.

No baseline row was written by either: this PC was at about 89 % while another session worked, so most passes
were over their own budgets, and a run over its budget may not become a baseline ("not recorded: it must be
within its own budget ... before a run of it may become its baseline"). Recording needs the same quiet window
T8 does. The scratch folder was removed afterwards; no committed baseline was read or written.

**Main has moved, and it does not clear the guard (2026-12-26).** Fetched: `origin/main` is now `80c637e2`
("docs: record the two scrubber tests made exact"), ahead of the base the guard scans from. It still carries
no file under `work/speed-test-isolation/`, so merging it into this branch would move the scan base without
putting the approved goal statement on either side of the comparison, and the guard would still see this
branch's two versions of `goal.md` as a change to an owner-controlled file. The parked question stands as
written; merging main in is not a fourth way out of it.

**The PC is still busy (2026-12-26).** 87 % across the processors, another session's `claude` the largest
share. T8 stays blocked: its comparison and any recording need a quiet machine, because a pass over its own
budget may not become a baseline.

## 2026-12-26 - T8: the owner's PC measured before and after

The quiet window came: this PC sat at 1 to 8 % for most of the afternoon, so the comparison the goal asks for
ran. Six rounds, each round measuring the same four scenarios three ways - alone (`--only`), in a suite
measured in one process (the old way, `ECONOMICON_BENCH_IN_ONE_PROCESS=1`), and in a suite that gives every
scenario a child of its own (the new way). Rounds 4 to 6 put an alone pass before each suite run and swapped
which suite ran first, so drift falls on both ways alike.

Measured the way `benchmarks/README.md` says the stored rows were: the Release `econ.exe`, processors 16-31,
BelowNormal priority. The session's agent job carries the priority limit but no affinity limit, and a child
does not inherit a plain affinity mask, so the measuring shell put itself in a nested job limited to those
processors and every econ it started joined it. Without that the run reports 32 logical processors, which is
a different machine identity and finds no baseline at all - worth knowing for the next measurement.

The four scenarios are the ones `benchmarks/README.md` names as reading differently in the suite:
`engine:jobs-load-8-threads`, `engine:snapshot-query`, `engine:core-load-served` and `engine:save-remap`.
Medians in microseconds; the three quiet rounds first, then the three with other work on the PC.

| scenario | baseline | round | alone | one process | a child each |
|---|---|---|---|---|---|
| jobs-load-8-threads | 437.0 | 2 | 535.9 | 526.9 | 465.3 |
| | | 3 | 470.3 | 881.9 | 467.8 |
| | | 6 | 450.1 | 450.4 | 476.9 |
| | | 1 busy | 738.0 | 550.3 | 531.0 |
| | | 4 busy | 517.7 | 941.5 | 823.8 |
| | | 5 busy | 840.7 | 452.5 | 659.5 |
| snapshot-query | 3828.8 | 2 | 4277.8 | 4403.4 | 4442.8 |
| | | 3 | 4173.7 | 5919.4 | 4457.1 |
| | | 6 | 4042.5 | 4156.9 | 4094.9 |
| | | 1 busy | 6441.2 | 4310.5 | 6178.2 |
| | | 4 busy | 4200.1 | 5286.9 | 4406.7 |
| | | 5 busy | 4338.9 | 4178.4 | 4188.0 |
| core-load-served | 1398.5 | 2 | 1713.1 | 1650.4 | 1763.8 |
| | | 3 | 1667.9 | 1661.8 | 1942.2 |
| | | 6 | 1448.7 | 1475.3 | 1473.9 |
| | | 1 busy | 1984.5 | 1758.8 | 1675.5 |
| | | 4 busy | 1602.1 | 2048.2 | 2418.2 |
| | | 5 busy | 1612.0 | 1483.4 | 2790.3 |
| save-remap | 80877.1 | 2 | 86225.8 | 90098.3 | 86339.1 |
| | | 3 | 84700.6 | 113121.8 | 94519.8 |
| | | 6 | 85222.1 | 82658.1 | 83490.3 |
| | | 1 busy | 97625.0 | 91215.4 | 145135.4 |
| | | 4 busy | 111442.6 | 94528.8 | 89432.7 |
| | | 5 busy | 83594.6 | 93945.3 | 83751.6 |

A whole suite of 53 scenarios, wall clock: one process 93.4 s, 94.3 s, 96.8 s, 112.9 s, 118.5 s, 120.1 s; a
child each 108.6 s, 119.0 s, 129.5 s, 135.3 s, 151.8 s, 155.2 s. Quietest round of each: 93.4 s against
108.6 s, so the isolation costs about 16 % of the suite's wall time, which is the 53 process starts.

**What it shows, and what it does not.** On a quiet PC the ordering effect this goal was built to remove is
not there to remove: in round 6 every one of the four reads within 9 % of its alone pass both ways
(one process 1.00, 1.03, 1.02, 0.97 of alone; a child each 1.06, 1.01, 1.02, 0.98). The large readings the
README records for these scenarios did reappear - one process, round 3: 881.9 us for jobs-load-8-threads,
2.02 times its baseline, and round 4: 941.5 us, 2.15 times - but both of those rounds had other work on the
PC, and the same rounds show the new way just as high (823.8 us in round 4, and core-load-served at 2790.3 us
in round 5, 2.0 times its baseline). Across the six rounds the spread of a scenario's reading tracks what else
ran on the machine, not which way the suite was measured. So the honest reading is: measuring each scenario in
a child of its own does not make a reading on this PC better or worse, and it costs 16 % of the suite's wall
time; the readings that looked like one scenario leaking into the next look like other programs on the PC.

What the isolation does buy, which the numbers do show: every row of a child-per-scenario suite run is stored
and read under the same identity as the rows recorded alone, so the 82 committed baselines stay the rows a
suite run is judged against. A quiet child-per-scenario run of the whole engine suite passed 52 of its 53
scenarios against those baselines (the 53rd was the defect below); the same suite measured in one process
passes none of them, because a pass that carries the rest of its suite is stored under a shape of its own and
the committed rows hold no such shape (A3). Follow-up 38 asked whether this change needs every baseline
recorded again: it does not.

**The scenarios whose numbers no longer fit their baselines** are in questions.md as Q2, with both numbers.
Most read faster than their stored rows (`engine:content-load` 0.53 of its baseline, `engine:defs-lookup`
0.53, `engine:core-load` 0.70), which is engine work on main since those rows were recorded, not this goal.
No baseline was recorded again here, and none was read from or written to outside a scratch folder.

**A defect this measurement found.** `engine:core-load-replay` could not be measured in a child at all: it
plays back the recording `engine:core-load-run-report` leaves open in the process that measured it, so in a
child of its own it threw and the suite reported one failed scenario in every run. It is a *Done when* item
("it means the same"), so it became T9 below rather than a follow-up.

Chose to measure four scenarios over three: the README names four as reading differently, and measuring all
four cost nothing beyond six seconds a round.

## 2026-12-26 - T9: the scenario that plays back another scenario's recording

`engine:core-load-replay` reads the recording of `engine:core-load-run-report` out of the run that scenario
left open in the process that measured it. A suite run now gives every scenario a child of its own, and a
child is asked for one scenario, so the replay found no recording and threw: `econ bench engine` reported
`measured in a process of its own, which measured nothing: it exited 3` for it in every run, and
`econ bench engine --only engine:core-load-replay` had never worked for the same reason.

The pass now makes the recording itself when nothing else was measured in its process: it starts the recorded
run exactly as `core-load-run-report` does and advances it over that run's own warm-up and measured ticks
before reading it back. When the run report *was* measured earlier in the same process - a one-process suite
run, or scenarios handed in by code - the pass uses what it left, as before, so nothing about that path
changed. Recording is the pass's setup, outside the ticks it measures, as reading the recording and rebuilding
its world already were. Its median limit against the recorded run is read from the three times the parent
hands the child (T5), so the pair is judged the same in either process.

Red first: the new test failed because the run printed no report at all (exit 3, nothing on standard output).
Green: `BenchJson_TheReplayScenarioAloneInItsProcess_RecordsTheRunItPlaysBackItself` hands the scenario in
alone, as a child is, and asserts no failures, every recorded tick played back, and exit 0. In a real
child-per-scenario run of the whole engine suite the row now carries times, 1,001 measured ticks and its
checkpoint counts, and the suite reports 53 rows that all say which process they were measured in.

**Slow tests the identity change had left red.** Running the slow tier of the CLI project turned up eight more
failures from T4, none of them visible to the fast tier: every slow test that hands several scenarios in by
code records their baselines, and a pass of several scenarios in one process is now stored under
`beside the rest of its suite`, so the plainly recorded rows were not comparable and the runs exited 1. Those
recordings now pass that shape (the one the run they describe measures under). That is the behaviour this
goal changed, so the expectations were not weakened; each test still asserts the same numbers and exit code.
Reason for the review note: a test that records a baseline must record it under the identity its own run is
judged against.

Evidence: slow tier of `tests/Economicon.Cli.Tests` 258 passed, 4 failed before these repairs and the replay
fix; after them the repaired tests pass (`TheFourWorldsAndTheSameFourAsPeers`, `TheModsSuite`,
`TheReplayScenario`, 5 passed in 1 m 39 s; `RunsEveryTickOfDiagLoad` 1 passed in 8 m 10 s). Fast tier of that
project 2,319 passed. Slow tier of `tests/Economicon.Cli.Rendering.Tests` 39 passed. The goal's own slow
tests (`BenchChildPerScenario*`, `ChildrenEndWithTheParent`) 5 passed.

`Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling` fails here at 46,971,720 bytes against a ceiling
of 33,400,000. It fails on `main` at the same byte count (checked in a detached worktree of
`refs/remotes/origin/main`, since removed), and nothing in this goal touches content loading, so it is not
this branch's. Listed for the owner in the summary.

**The owner's first check, run (2026-12-26).** `econ bench presentation --only presentation:layout-load` reads
24.7 us and the whole presentation suite reads 22.6 us for the same scenario, within a tenth of each other;
all 21 rows of the suite say `a process of its own`, so every drawn scenario was measured in a child that
opened its own hidden window, and the suite took 143 s. Every row of that run also reported "the baseline for
this machine is missing": the run was left on all 32 processors, which is not the machine the stored rows
were recorded for, and is the same trap the note in `benchmarks/README.md` now warns about.

**Not this branch's (2026-12-26).** One check run had two fast tests of the dev tools over the 3 s limit
(`Plots_AskedToPlotAModsOwnSeries_DrawItAsTheyDrawTheEnginesOwn` 3.1 s,
`Plots_AfterTheLayoutWasReadAgain_GoOnGainingPoints` 3.4 s) with the PC at 9 %. Both pass on their own
(2 passed in 6 s, host startup included) and the next whole check run was green; this branch changes nothing
under `src/Economicon.DevTools` or its tests (`git diff origin/main...HEAD` over both is empty). A borderline
pair that trips when the whole fast suite runs beside it, for the owner's list rather than for this goal.

## 2026-12-26 - Adversary round 1

**Verdict: FIX FIRST.** Three findings, all three real and all three reached by this goal's own use, so all
three become tasks (T10, T11, T12). The check the adversary ran itself in a throwaway worktree of `86c84449`
was `GREEN in 199.3s` with **no "Notes for review" entries at all**, and its slow-tier runs passed (31 of the
quality project's child and job-object tests, 39 of the CLI project's). Nothing in the diff touches a process
file, a golden file or a declared public API file.

**Finding 1 (bug) - a refilling text scene measured in a child of its own draws nothing, and passes.**
`presentation:text-load-refill` / `presentation-acceptance:text-load-refill` (`PresentationSuite.TextLoad.cs`,
`TextLoadRefillScenario`) very often draws **0 glyphs** over its whole pass when it is the only scenario in its
process, and the row still reports a median and passes. The scene does not wait for its atlas; it relied on
`presentation:text-load` having filled the atlas earlier in the same process. Measured on this PC (Release
`econ.exe`, scratch baselines), `presentation-acceptance --nightly` over three alternating rounds:

| round | one process (old way) | a child each (new way) |
|---|---|---|
| 1 | 1,415,500 ns, 3,064,525 glyphs | 24,600 ns, **0 glyphs** |
| 2 | 804,600 ns, 3,021,000 glyphs | 40,000 ns, **0 glyphs** |
| 3 | 1,704,700 ns, 2,993,336 glyphs | 1,268,800 ns, 3,048,379 glyphs |

Six runs of `--only presentation:text-load-refill` (the shape a child runs) drew nothing in four of six; the
same pair measured in one process drew ~3,000,000 glyphs in 3 of 3. In `presentation-acceptance` that row is
`JudgedAgainstItsBaseline`, and a 35-60x faster reading is far *under* the stored row, so it passes silently:
the acceptance stops proving the thing it exists for ("a full refill and a font load cause no frame over
13.9 ms"). The underlying defect is the scene's, and it reproduces on `main` through `--only`; what this goal
changed is that **every** suite run now takes that path, which is squarely *Done when* item 2 ("it means the
same"). Becomes T10.

**Finding 2 (goal gap) - a suite handed in by code can no longer find its committed baseline rows.**
`BenchCommand.Baselines.cs:87`, `BesideTheRestOf`, answers `ofTheSuite.Count > 1 && options.ChildLaunch is
null`. A pass of two or more scenarios **handed in by code** has no child launch by design (it is measured in
the process it was started in), so it is marked `..., beside the rest of its suite` and no longer finds the
row stored under the plain identity. Confirmed by reading the code and by the adversary's probe
(`Bench_TwoHandedInScenesWhoseRowsWereRecordedUnderTheirDeclaredShape_StillFindThoseRows`), which passes on
`main` at `4717ec27` and fails on `86c84449` with "this machine's baselines hold it measured under
direct3d12, 2560x1440, 2 frames in flight, which is not comparable with this run, measured under ...,
beside the rest of its suite". Reached in this repo by the committed rows `testmod:pricing`,
`testmod:sampling`, `testmod:workshop` and `presentation-acceptance:testmod-floor-frame`, and - whenever a
caller hands in one drawn scene - by all eight committed `presentation-acceptance:*` engine rows, seven of
which are `JudgedAgainstItsBaseline` and so **fail** that run. It also makes a mod's identity depend on how
many scenarios one command line selected: the suite run records the marked row and `--only <scenario>` reads
the unmarked one, so no mod can have a row readable both ways. That is *Done when* item 2 ("the baselines'
comparison ... behave as before", "a mod's scenario handed in by code ... still runs") and it falsifies A3's
premise that the shared-process runs are "the ones nothing is judged on": `TestModBenchTests` judges a mod's
rows, and the acceptance judges its engine rows. Becomes T11.

**Finding 3 (goal gap) - only one of five suites was read against its baselines.** *Done when* item 5 asks for
"every scenario whose numbers no longer fit its baseline, slower or faster". Q4 lists the `engine` suite
alone: 53 of the 88 committed rows. `presentation` (14 rows), `engine-render`, `idle` and
`presentation-acceptance` (9 rows) were never read against their baselines in the new mode - the owner's-check
`econ bench presentation` run reported "the baseline for this machine is missing" for every row because it
was left on all 32 processors, so no presentation row was ever compared. The drawn suites are where the two
ways differ most (finding 1), and the `presentation-acceptance` rows are the only ones whose baseline
difference *fails* a run. Becomes T12.

**Follow-ups from the round's notes** (true, but the goal's own use does not reach them; for the summary, not
tasks):
- Deleting `&& options.ChildLaunch is null` from `BesideTheRestOf` leaves all 2,361 fast `Economicon.Cli.Tests`
  green - a surviving mutation. Its only effect is that `--record` would stop refusing early when every
  selected scenario already has a baseline; the refusal does work today (exit 2, confirmed by CLI). T11 touches
  this line, so it gets the test there.
- T8's headline ("on a quiet PC the ordering effect this goal was built to remove is not there to remove") and
  the new follow-up 38 line rest on four `engine` scenarios only; the drawn suites were never A/B'd, and
  finding 1 shows they differ by 35-60x.
- `ECONOMICON_BENCH_IN_ONE_PROCESS` switches the whole feature off for any run under a shell that exports it,
  and is documented only in code comments and `benchmarks/README.md`.
- An `econ.exe` copied to another name beside `econ.dll` is read as a `dotnet` by `EconLaunch.Of`, so its
  children would be started as `<name> econ.dll bench ...` and fail. Nothing in the repo reaches it.
- The acceptance now builds the heaviest world and a GPU device once per scene, 8 of each instead of one:
  17 s to 45 s here on the nightly window.
- `ChildProcess` does not set `StandardOutputEncoding`, so a child's report is decoded with
  `Console.OutputEncoding`; it round-trips today only because both ends use the same code page.
- Splitting "which scenes can be childed" per scene (`BenchSuites.BenchTheAcceptance`) rather than per suite
  would be the rewrite that gives a caller-handed scene isolation for the engine's scenes beside it.

**For the summary, when it is written:** nothing the owner reads yet says the speed suite now takes about a
sixth longer, nor that follow-up 38 leaves "is that sixth worth keeping?" open. Both belong under *Before you
merge*.

**Risks the round recorded** (watch, no task):
- Added-cost allowances as tight as 5 % now compare two cold processes: over five alternating rounds
  `engine:watch-load` was over its allowance 1 of 5 the new way and 0 of 5 the old (new +21 us average, old
  -93 us, allowance ~75 us), on a PC at ~31 %. Suggestive, not proof; T8 also recorded added-cost limits among
  a quiet run's failures.
- Each child carries a per-scenario time limit (`PassTimeLimit.OfAPassOf([scenario])`, 120 s + 3x its declared
  ticks x budget) that a plain `econ bench` never had: ~141 s per scene for the nightly acceptance on a
  software-rasterizing runner that must also build a full-size world and a WARP device per scene. No machine
  of that kind was measured here.

**Size.** The goal was planned with 8 tasks; T9 and now T10 to T12 make 12, which is exactly half again and
not past the threshold. From here a new task needs a *Done when* item that is not met without it.

## 2026-12-27 - T10 The refilling text scene draws before it is timed

`presentation:text-load-refill` measured on its own drew **0 glyphs over its whole pass** and still reported a
median that passed (adversary round 1, finding 1). The scene never filled its own atlas: it relied on
`presentation:text-load` having read the font earlier in the same process, and a frame never waits for the
glyph work (design section 4.2), so a pass started on its own finished before its first font read did. An
empty frame is far cheaper than one that draws the scene, so the row sailed under its budget and under its
stored row - and `presentation-acceptance:text-load-refill`, the one row whose baseline difference *fails* a
run, passed while proving nothing.

**What changed.** `TextLoad.FillTheAtlas` now runs for both shapes of the scene, not only the cached one
(`TextLoad.cs`): frames and glyph passes in turn until the atlas holds what the run's page can hold and its
pages are on the GPU - every glyph of the scene for the cached run, one glyph for the refilling run, whose
128-pixel page cannot hold the scene by design. Those frames are drawn and thrown away, as the cached run's
always were, and the scenario's 60 warm-up frames absorb them, so no measured frame pays for the fill and
`FramesRun` still counts only the frames a pass ran. Beside it the refilling scenario now states a `Faults`
of its own (`PresentationSuite.TextLoad.cs`): a pass that drew no glyphs fails, naming what it drew. That is
the safety net - no rule above the scenario can tell a fast frame from an empty one.

Chose one glyph on the GPU as what the refilling atlas must hold first, over waiting for a fuller page: its
page holds about 50 distinct glyphs of the roughly 100 the screen asks for, so there is no "full" state to
wait for, and what the empty passes were missing was the first font read and the first page's round trip, both
of which that condition proves. Cheap to change later: one constant.

**Five runs of the scene alone** (Release `econ.exe`, `--only presentation:text-load-refill`, scratch
baselines, this PC):

| run | median | glyphs over 1,061 frames | fonts |
|---|---|---|---|
| 1 | 800.8 us | 3,091,224 | 2 |
| 2 | 799.3 us | 3,090,426 | 2 |
| 3 | 800.9 us | 3,090,540 | 2 |
| 4 | 802.2 us | 3,090,426 | 2 |
| 5 | 791.0 us | 3,090,540 | 2 |

Five of five draw about three million glyphs, where six runs of the old shape drew nothing in four
(adversary round 1). Each run reported `measured in a process of its own`.

**The acceptance, before and after.** The whole `presentation-acceptance` suite, a scene per child, Release
`econ.exe` on processors 16-31 in a nested job, read against the committed rows
(`benchmarks/baselines.jsonl`): before is this branch at `b715f35d` built in a throwaway worktree, after is
the fix.

| | glyphs over 10,300 frames | median | 99th | maximum | hitches | verdict |
|---|---|---|---|---|---|---|
| before | **0** | 785.6 us (+8.7 % of its row) | 1.35 ms (-32.9 %) | 11.99 ms | 0 | **ok** |
| after | **3,240,525** | 875.3 us (+21.1 % of its row) | 2.14 ms (+6.2 %) | 12.16 ms | 0 | fails on the median |

The row is judged against its stored row either way - it is found, compared and reported - but before the fix
it was 10,300 frames of an empty picture being timed. After it, the scene draws, keeps its maximum under the
13.9 ms the epic promises and hitches not once, and its median reads 21 % over the row recorded for it. That
21 % is a real difference to read, not a budget to loosen: the row was recorded in one process with the
cached scene before it, and the whole question of which stored rows still fit is T12's, which waits for a
quiet PC. **No baseline was re-recorded and no budget moved.**

`presentation:text-load` reads as it did: 206,000,000 glyphs over 10,300 frames (exactly 20,000 a frame) in
both runs, median -0.3 % of its row before and +5.5 % after, both inside the tenth the suite allows.

**What the rest of that pair does not show.** The after run was taken on a far busier PC than the before run
(the gate measured other programs at 67 % of this PC in the same hour; `sprites-load` read 184 hitches after
against 38 before, `art-load` 180). Every other row's difference between the two runs is that noise, not this
change, which touches only `TextLoad` and the refilling scenario: before, 5 of 8 rows passed; after, 0 of 8,
all on 99th percentiles, maximums and hitches. T12 is where those rows get read on a quiet machine.

Evidence: fast check `GREEN in 265.8s`, no "Notes for review" entries. New tests:
`TextLoadRefill_WhoseFramesDrewNoGlyphs_FailsThePassSayingWhatItDrew`
(`tests/Economicon.Cli.Tests/PresentationSuiteTests.cs`, fails without the `Faults`) and
`RunTick_TheFirstFrameOfARunStartedOnItsOwn_AlreadyDrawsFromItsAtlas`
(`tests/Economicon.Cli.Rendering.Tests/TextLoadRefillTests.cs`, 0 glyphs before the fix, over 0 after). All
18 `TextLoad*` rendering tests and all 13 `PresentationSuiteTests` pass. Looked at the work through
`econ bench` itself, not only the tests: the five runs above and both acceptance runs, reading
`produced ... glyphs`, `measured in a process of its own` and each row's line against its baseline.

**Follow-ups noticed** (not tasks):
- `econ bench` prints a baseline difference that fails a row twice - once in the failure list and once in the
  list against the baseline (both acceptance runs above, every failing row). Cosmetic, pre-existing.
- `econ bench presentation-acceptance --only <scene>` is refused outright ("A pass that measures fewer of
  them is not an acceptance"), so there is no way to read one acceptance row without paying for all eight.
  Correct for an acceptance; it does make a single-row measurement a ten-minute run.

## 2026-12-27 - T11 A suite handed in by code keeps the baseline identity its rows were recorded under

`BesideTheRestOf` answered `ofTheSuite.Count > 1 && options.ChildLaunch is null`, so **every** pass that
measured several scenarios in one process was marked `beside the rest of its suite` - including the two that
share a process because nothing could ever have isolated them: scenarios handed in by code, which no child of
any build knows the names of, and a build with no assembly beside it to start a child from. Those are the
passes that recorded this machine's history, so the mark put their own rows out of reach: `testmod:pricing`,
`testmod:sampling`, `testmod:workshop`, and every `presentation-acceptance:*` row whenever a caller hands in a
drawn scene (adversary round 1, finding 2). Seven of the acceptance's rows fail a run when their baseline is
not found, so the acceptance stopped being readable at all.

**What changed.** The one thing that marks a pass is now the one thing that asked for it:
`BenchOptions.AskedForOneProcess`, read off `ECONOMICON_BENCH_IN_ONE_PROCESS` where the verb is handed the
suites econ itself brings (`BenchSuites.BenchTheBuildsOwn`) and false everywhere else - scenarios handed in by
code (`Verbs.Worlds`) and an acceptance run holding a caller's scene (`BenchSuites.BenchTheAcceptance`).
`BesideTheRestOf` is `ofTheSuite.Count > 1 && options.AskedForOneProcess` (`BenchCommand.Baselines.cs`).

The old predicate did two jobs at once, and only one of them was wrong. A pass of several scenarios in one
process really did share that process, and each row of a report still says so: that is a fact about the pass,
and `SharedItsProcessWithTheRestOf` (the old condition, unchanged) is what the report's
`measured in one process with the rest of its suite` line and `measuredIn` are built from. What now turns on
the ask is only the identity a row is **stored and looked up under**. Splitting the two is why every existing
report test stays green untouched.

Chose the ask over "could a child have been started" as the mark's meaning: a build that cannot start children
measures exactly what a build that can measures in a child, so its rows belong with the rest of this machine's
history, while a run told to share one process is the one case where an earlier scenario's leavings really are
in the numbers. `questions.md` A3 is amended to say so - its premise that the shared-process runs were "the
ones nothing is judged on" was what the bug grew out of.

**Evidence.** Fast check `GREEN in 183.3s`, no "Notes for review" entries. New tests:

- `Bench_TwoScenariosHandedInByCode_IsJudgedAgainstTheRowsStoredUnderThePlainIdentity` and
  `Bench_TheModsSuiteOnTheMachineItsRowsWereRecordedOn_FindsEveryCommittedRow`
  (`tests/Economicon.Cli.Tests/BenchHandedInSuiteBaselineTests.cs`) - the adversary's probe, written here. Both
  fail before the fix (exit 1, "this machine's baselines hold it measured under ..., which is not comparable
  with this run"). The second is `econ bench testmod` run straight against `benchmarks/baselines.jsonl` on the
  machine the committed rows were recorded on, and reads the mod's own stored medians back.
- `Bench_TwoScenariosAskedToShareOneProcess_IsJudgedAgainstTheRowsStoredBesideTheRestOfItsSuite` (same file)
  and `Record_ASuiteAskedToShareOneProcess_CountsTheRunsStoredBesideTheRestOfItsSuite`
  (`BenchRecordTests`) - the other side: a pass that was asked to share one process still reads, counts and
  records under the mark, and finds nothing under the plain identity.
- The surviving mutation from round 1's notes is dead. Putting the old condition back
  (`ofTheSuite.Count > 1 && options.ChildLaunch is null`) fails 15 fast tests, among them
  `Record_ASuiteWhoseEveryScenarioAlreadyHasABaseline_ChangesNoFile_ExitsTwo_NamingTheEntries` (expected exit
  2, got 1), which is `--record`'s early refusal - exactly the test that line was missing. Deleting the clause
  outright no longer even compiles (`options` goes unused).
- `Bench_OnlySelectedScenarios_RunsAndReportsThoseScenariosAlone` now records one row per scenario under the
  plain identity and reads it both ways: a mod's row no longer depends on how many scenarios one command line
  selected.
- All 2,366 fast `Economicon.Cli.Tests` pass, and so do the slow tests this touches: 51 slow
  `Economicon.Cli.Tests` (24 m), 56 `Economicon.Quality.Tests` bench and compared-build tests (3 m 20 s).
- Baseline setups in 15 test files moved from the mark to the plain identity, because that is what the pass
  they set up is now judged against. No committed baseline row was rewritten.

**The acceptance with a caller-handed scene, read against the committed rows.** Release
`TestMod.Presentation.Bench` (econ's command line with the stand-in mod's floor handed in), the whole
`presentation-acceptance` suite, this PC, in a job limited to processors 16-31 at below-normal priority so the
run reports the 16-logical-processor machine the stored rows were recorded on. All nine rows were found and
compared - before the fix every one of them reported "not comparable with this run":

| row | median | its committed baseline | difference |
|---|---|---|---|
| heaviest-world | 62.7 us | 46.1 us | +36.0 % |
| sprites-load | 2,787.9 us | 3,040.4 us | -8.3 % |
| art-load | 3,820.9 us | 3,139.4 us | +21.7 % |
| mesh-load | 1,231.8 us | 1,003.2 us | +22.8 % |
| mesh-upload | 1,182.8 us | 968.6 us | +22.1 % |
| text-load | 2,014.2 us | 1,068.5 us | +88.5 % |
| text-load-refill | 1,454.6 us | 722.7 us | +101.3 % |
| frame-load | 5,914.7 us | 4,312.9 us | +37.1 % |
| testmod-floor-frame | 43.4 us | 44.9 us | -3.3 % |

Nine of nine read against their stored rows; nine of nine fail them, on a PC that was anything but quiet (206
hitches on `frame-load`, 104 on `art-load`) and in a mode that measures all nine scenes and the heaviest world
in one process. **Those differences are not evidence about speed and no baseline was re-recorded**: which
stored rows still fit is T12's question, and T12 waits for a quiet machine. What this run shows is the one
thing T11 is about - the rows are found, compared and reported instead of refused.

**Follow-ups noticed** (not tasks):
- Nothing in this repo hands the mod's tick scenarios (`testmod:pricing`, `:sampling`, `:workshop`) to the
  real `econ` command line; `TestMod.Presentation.Bench` hands in a drawn scene only, so `econ bench testmod`
  over several scenarios exists in tests alone. The new test runs it against the committed file, which is as
  close to a command line as the repo gets today.
- In that one-process acceptance, `text-load-refill` reported 912 MB and `frame-load` 432 MB allocated over
  their passes and neither failed the run on it. Pre-existing and not read by this task; worth a look when the
  acceptance is next measured.

## 2026-12-26 - T12: the four suites Q4 had not read (measured by the orchestrator)

Machine: AMD Ryzen 9 9950X3D, Windows x64, .NET 10.0.16; the agent job of `scripts/agent-job.ps1` (processors 16-31, mask
0xFFFF0000, BelowNormal), the other lanes frozen and the PC 7 % busy at the start. Release `econ.exe`, one suite after
another, 20:48 to 20:54: `econ bench engine-render --json` (exit 0), `econ bench idle --json` (exit 0),
`econ bench presentation --json` (exit 1) and `econ bench presentation-acceptance --json` (exit 0). `presentation` exits 1
only because `presentation:heaviest-world` and `presentation:frame-load` have no baseline on this machine; no limit was
missed. `--record` was not used and `benchmarks/baselines.jsonl` is unchanged. Every row:

| scenario | stored median | this run | share | stored 99th | this run | share | result |
|---|---|---|---|---|---|---|---|
| `engine-render:sprites-load` | 3,745.8 us | 2,095.0 us | 0.56 | 4,887.6 us | 2,180.4 us | 0.45 | passed |
| `engine-render:art-load` | 4,541.3 us | 2,262.4 us | 0.50 | 6,065.1 us | 2,657.9 us | 0.44 | passed |
| `idle:game-load` | 123.3 us | 121.9 us | 0.99 | 156.1 us | 154.8 us | 0.99 | passed |
| `presentation:input-frame` | 4.4 us | 2.8 us | 0.64 | 7.8 us | 4.4 us | 0.56 | passed |
| `presentation:mesh-load` | 981.0 us | 986.8 us | 1.01 | 2,351.0 us | 1,131.3 us | 0.48 | passed |
| `presentation:mesh-upload` | 946.2 us | 942.5 us | 1.00 | 2,076.0 us | 978.2 us | 0.47 | passed |
| `presentation:text-load` | 1,455.2 us | 1,031.5 us | 0.71 | 2,929.9 us | 1,073.5 us | 0.37 | passed |
| `presentation:text-load-refill` | 1,788.9 us | 780.7 us | 0.44 | 2,814.5 us | 997.5 us | 0.35 | passed |
| `presentation:host-10` | 61.3 us | 25.8 us | 0.42 | 387.9 us | 68.5 us | 0.18 | passed |
| `presentation:host-20` | 60.9 us | 27.0 us | 0.44 | 353.8 us | 97.0 us | 0.27 | passed |
| `presentation:host-40` | 61.3 us | 26.9 us | 0.44 | 355.2 us | 97.7 us | 0.28 | passed |
| `presentation:host-paused` | 61.3 us | 26.0 us | 0.42 | 359.0 us | 97.6 us | 0.27 | passed |
| `presentation:heaviest-world` | none | 34.2 us | | none | 77.1 us | | **failed** |
| `presentation:frame-load` | none | 3,739.0 us | | none | 3,938.2 us | | **failed** |
| `presentation:layout-load` | 21.8 us | 23.8 us | 1.09 | 41.3 us | 30.9 us | 0.75 | passed |
| `presentation:layout-load-frame` | 50.4 us | 49.0 us | 0.97 | 189.2 us | 191.7 us | 1.01 | passed |
| `presentation:drawn-table-load` | 174.1 us | 137.5 us | 0.79 | 277.6 us | 235.1 us | 0.85 | passed |
| `presentation:theme-switch` | 187.3 us | 185.8 us | 0.99 | 382.2 us | 268.9 us | 0.70 | passed |
| `presentation:bind-load-tick-no-view` | 20.4 us | 20.8 us | 1.02 | 22.2 us | 22.2 us | 1.00 | passed |
| `presentation:bind-load-tick` | 48.5 us | 47.6 us | 0.98 | 53.9 us | 51.2 us | 0.95 | passed |
| `presentation:bind-load` | 113.9 us | 108.5 us | 0.95 | 298.0 us | 285.3 us | 0.96 | passed |
| `presentation:widgets-load` | 788.0 us | 911.1 us | 1.16 | 843.1 us | 978.7 us | 1.16 | passed |
| `presentation:typing-load` | 943.8 us | 889.2 us | 0.94 | 1,010.9 us | 922.0 us | 0.91 | passed |
| `presentation:chart-load` | 802.0 us | 837.3 us | 1.04 | 842.7 us | 903.0 us | 1.07 | passed |
| `presentation-acceptance:heaviest-world` | 46.1 us | 34.1 us | 0.74 | 317.8 us | 77.6 us | 0.24 | passed |
| `presentation-acceptance:sprites-load` | 3,040.4 us | 2,159.0 us | 0.71 | 4,595.0 us | 3,020.2 us | 0.66 | passed |
| `presentation-acceptance:art-load` | 3,139.4 us | 2,187.2 us | 0.70 | 4,823.0 us | 3,024.3 us | 0.63 | passed |
| `presentation-acceptance:mesh-load` | 1,003.2 us | 993.4 us | 0.99 | 2,652.2 us | 999.7 us | 0.38 | passed |
| `presentation-acceptance:mesh-upload` | 968.6 us | 958.5 us | 0.99 | 2,981.3 us | 978.1 us | 0.33 | passed |
| `presentation-acceptance:text-load` | 1,068.5 us | 1,022.9 us | 0.96 | 2,459.2 us | 1,707.2 us | 0.69 | passed |
| `presentation-acceptance:text-load-refill` | 722.7 us | 773.2 us | 1.07 | 2,013.5 us | 1,295.6 us | 0.64 | passed |
| `presentation-acceptance:frame-load` | 4,312.9 us | 3,665.4 us | 0.85 | 5,273.0 us | 4,522.6 us | 0.86 | passed |


## 2026-12-26 - Adversary round 2

**Verdict: SHIP.** The second round confirmed round 1's three fixes and swept nothing new, as the rules for a
second round ask. Each fix was reverted in the adversary's own throwaway worktree of `86d7289e` and shown to
take a test down with it; no finding survived.

- **Finding 1 (the refilling text scene drew nothing) holds.** Putting the old atlas gate back
  (`if (!_refilling && !_atlasFilled)`) fails `RunTick_TheFirstFrameOfARunStartedOnItsOwn_AlreadyDrawsFromItsAtlas`
  in 3 of 3 consecutive runs ("Expected: greater than 0, But was: 0"), and 6 of 6 pass with the fix back.
  Mutating the scenario's fault condition (`TextLoadGlyphsDrawn > 0` to `>= 0`) fails
  `TextLoadRefill_WhoseFramesDrewNoGlyphs_FailsThePassSayingWhatItDrew`; deleting the `Faults` wiring does not
  compile. Five fresh Release `--only presentation:text-load-refill` runs drew 3,203,322 / 3,132,386 /
  3,199,822 / 3,112,012 / 3,085,342 glyphs, 5 of 5, where round 1 saw 0 glyphs in 4 of 6; the frame report
  still shows the refill itself (456 refills, ~19,782 glyphs evicted), so the scene is still the refill scene.
- **Finding 2 (a handed-in suite could not find its committed rows) holds.** Putting
  `&& options.ChildLaunch is null` back fails 9 fast CLI tests of 28 in the touched files, among them both
  probes of `BenchHandedInSuiteBaselineTests`, all three `TestModBenchTests` mod-suite tests and four
  `BenchRecordTests` - including `--record`'s early refusal, the test round 1 said that line was missing.
  Dropping the `AskedForOneProcess` conjunct outright no longer compiles (IDE0060, `options` unused), so round
  1's surviving mutation is dead both ways.
- **Finding 3 (only one of five suites read against its baselines) holds.**
  `git diff origin/main...HEAD -- benchmarks/baselines.jsonl` is empty, so no baseline was re-recorded; the
  only change under `benchmarks/` is `README.md`. Checked by script against the committed file: engine-render
  2 of 2 rows compared, idle 1 of 1, presentation 19 of 19 stored rows, presentation-acceptance 8 of 9. The
  one stored row not compared is `presentation-acceptance:testmod-floor-frame`, which Q4 names and explains
  (no `econ bench <suite>` run reaches it; only a caller handing the scene in by code does, and T11's entry
  reads it against its row anyway at 43.4 us against 44.9 us). Of the 30 rows compared, the set more than a
  tenth off on its median or its 99th percentile is exactly the 23 rows Q4 lists - nothing missing, nothing
  listed that fits.

The round's own gate in a throwaway worktree of `86d7289e` was `GREEN in 351.3s` with **no "Notes for review"
entries**, and the Release slow tiers of what the fixes touch passed whole: `Economicon.Quality.Tests` 583 of
583 (10 m 48 s) and `Economicon.Cli.Tests` 263 of 263 (10 m 34 s). No test was removed, skipped or loosened in
the round-2 diff: it adds 6 `[Test]` methods and no `Ignore` or `Explicit`, and the 15 test files whose
baseline setup moved from the mark to the plain identity are T11's behaviour change, not a weakening.

**Round 2's non-blocking notes** (for the summary, not tasks):
- A baseline's identity carries the machine's logical-processor count, so an `econ bench` run outside the
  16-processor agent job reports "the baseline for this machine is missing" for every row - the committed rows
  carry `logicalProcessors: 16`. Already warned about in `benchmarks/README.md`; worth a line to the owner.
- The acceptance fails every row whose stored baseline differs, so on a busy machine it still reports nine
  failures. Pre-existing, and the reason T12 had to wait for a quiet PC.
- `presentation-acceptance:testmod-floor-frame` and the `testmod:*` rows are reachable only through code that
  hands scenarios in, so their identity is guarded by tests rather than by any command line in this repo.

## 2026-12-26 - Finish: the gates, and a full check that was red on a crowded PC

Fast check on `86d7289e`: `GREEN in 71.0s`, no "Notes for review" entries. The goal changed a presentation
bench (`TextLoad.cs`, `PresentationSuite.TextLoad.cs`), so the full check ran here too, as the workflow doc
asks when a goal changes what the graphics card draws.

The first full run was **RED in 2,871.5s** with about sixteen failures, every one of them the same cause: a
`dotnet build ... was stopped after 00:06:00` in a test's own setup (`Economicon.Quality.Tests` release-build
tests, `BaseBuildCache`'s base-build tests, and the two slow tests of this goal that build a base econ). Three
other agent lanes (`economicon--m7-acceptance`, `economicon--m5-acceptance`, `economicon--tool-speed-scenes`)
were running Release test suites in their own worktrees at the time and the PC sat at 57 to 90 %; that run's
own build step took 604 s against 329 s on the re-run, so the 6-minute build timeout inside those tests could
not be met. Not one failure was in a drawing test - the thing the local full check exists to cover - and the
adversary's independent Release slow tiers passed whole at the same commit (`Economicon.Quality.Tests` 583 of
583, `Economicon.Cli.Tests` 263 of 263). Those lanes are not this session's processes and were left alone.

The re-run with the machine quieter: **`GREEN in 1,625.3s`** (build 329.4s, all tests 1,290.1s, guard scan
5.7s), no "Notes for review" entries. Nothing was changed between the two runs.

**Follow-up noticed** (not a task): the 6-minute build timeout those tests use is the whole margin on this PC -
a full check that happens to run beside two or three other lanes' Release suites fails in setup rather than
reporting slowness. Worth either a longer timeout or a clearer message that names contention.

No CI run exists on the branch: `gh run list --branch goal/speed-test-isolation` is empty, since a push without
a pull request starts nothing. The pull request this skill opens gets the first one.
