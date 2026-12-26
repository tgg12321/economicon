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
line and in `econ help bench`, so a reader of a child's failure can run the same line by hand.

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
