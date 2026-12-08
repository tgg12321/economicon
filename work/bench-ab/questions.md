# Questions for the owner

## A1 (plan, 2026-12-07): Proof that needs your PC or the build server is recorded run output, not a test
**Question:** Several things in *Done when* cannot be proven by a test in the suite: the 20-of-20 runs on a busy
PC, the 5-minute budget, the ratio against the baseline-recording commit, `tradegame-game`'s gate (a sibling
repo CI does not have) and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the commands and record their output, the machine, what was running on it and the CI run
URL in progress.md (T1, T9, T10, T11, T12, T14), as `m0-foundations`, `m1-measurement` and `build-modes` all
did (their A2). (b) Tests that assert a real time or reach into the sibling repo: they are red on every CI
runner and for anyone without that checkout, and goal.md's *Scope* keeps timing off shared runners.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-07): The side-by-side check ignores stored numbers from earlier runs
**Question:** In `--against` mode, is the stored baseline still consulted, and does a missing baseline still
fail the run?
**Options:** (a) No to both: with `--against`, the comparison with the base commit is the judgement of whether
the code got slower, and the stored baseline says nothing about it. A machine that has never recorded a
baseline can then judge a slowdown, which is the point of the mode. (b) Yes: then every machine without an
entry in `benchmarks/baselines.jsonl` exits 1 on an A/B run that measured perfectly well, and the base build -
older code, measured on a PC whose stored 99th percentile already reads 15 % high (`m1-measurement`'s Q1) -
would fail on its own baseline check inside a comparison that has nothing to do with it.
**Chosen:** (a), in T6. Without `--against` nothing changes here: the baseline is still read, still shown, and
a missing one still fails the run (T8 only stops the *difference* from failing it, which is what *Done when*
item 4 grants).
**To change it later:** One branch in the verb and its tests; no stored baseline and no measured number
changes.
**Corrected at T17 (2026-12-07):** T6 made this true of the *verb* and not of the passes it runs. Each pass
was `econ bench <suite> --json` in the folder econ was run in, so each one read and judged this machine's
`benchmarks/baselines.jsonl` after all, and one junk line in that file ended a whole A/B run at exit 3 in
pair 1 (adversary round 1, finding 4). Since T17 every pass is given `--baselines` at a path nothing is at,
which is what makes (a) true of the whole mode; see T17's decision record in progress.md.

## A3 (plan, 2026-12-07): The side-by-side check reads each run's report and makes the verdict itself
**Question:** A pair's two runs are separate processes of two builds. What does the driver take from a child
run, and when is a child's exit code fatal?
**Options:** (a) The numbers come from the child's `--json` report and the verdict is the driver's: an exit 1
with a readable report is not fatal (the base build is older code and may fail its own stored baseline or, in
T11, its own budget), while a child that measured nothing - no report, unreadable output, or exit 2 or 3 - is
an engine error naming the build and the command line. (b) Trust the child's exit code: then the base build's
own stale-baseline failure, which this goal exists to stop treating as a verdict, would abort every comparison
on this PC.
**Chosen:** (a), in T4 and T6. Design section 9's codes still stand for the `--against` run itself.
**To change it later:** One boundary in the child-run type and its tests.

## A4 (plan, 2026-12-07): The statistics are built here; they are small enough to need no outside package
**Question:** The statistic is a job established packages do (BenchmarkDotNet's perfolizer, MathNet.Numerics).
A package is the owner's to approve. Build or adopt (workflow doc, *Build or adopt*)?
**Options:** (a) Build it here: the inputs can be listed exactly - N pairs of two whole-nanosecond medians -
and the whole job is a median of ratios with an interval, which is well under the 150-line mark the rule draws,
so it is a small closed piece of work and not a reason to wait for the owner. (b) Park a package: it would
block outcome 1 behind an answer, and a general statistics library is far more surface than this needs.
**Chosen:** (a). T2's decision record confirms it against the statistic it actually chooses; if the choice
turns out to need a bootstrap engine or a distribution table that is not a small closed piece of work, T2
parks the package as a question with the evidence and a recommendation and the goal carries on with the rest.
**To change it later:** The statistic sits behind one type (T2), so swapping it for a package's is that type
and its tests.

## A5 (plan, 2026-12-07): The deliberately slowed copy lives on a throwaway branch, never in the engine
**Question:** Outcome 2 needs a build that is deliberately about 20 % slower. Where does that code live?
**Options:** (a) On a throwaway branch off the goal branch, never merged, named with its commit in progress.md
(T11), the way `m1-measurement` took its disturbed runs. (b) A switch in `src/` (an environment variable or a
flag) that makes `diag-load` spin: production code that knows it is being tested, which
`.claude/rules/tests.md` forbids, and a slowdown anyone could turn on by accident.
**Chosen:** (a). `Thread.Sleep` is banned anyway (`quality/BannedSymbols.txt`), so the slowdown is a spin, as
goal.md says.
**To change it later:** Nothing to redo; the branch is named in progress.md and can be re-created from the
record.

## A6 (T1, 2026-12-07): Busy-PC tests used made-up background load on the agent's own cores
**Question:** Outcome 2 and the spike want the ratio's spread "on the owner's PC, with whatever is running".
The owner was not playing while T1 measured (machine-wide busy share 0-9.5 %, median about 3 %), and a game
cannot be started or reached from inside the agent job, whose affinity limit is a hard cap. What stands in for
game load?
**Options:** (a) Measure the PC as it was *and* add a second regime - eight cache-hungry threads on the
agent's own processors 16-31, taking the busy share to 25-44 % - and read the game case off the owner's own
measurement already in the repo (`scripts/agent-job.ps1`, header, 2026-12-06): work on the *other* CCD costs a
cache-hungry thread about 1 %, against about 7x when it shares the CCD. The quiet sets then model "a game runs
and the agent is alone on its own cores" and the contended sets model "another agent builds while the bench
measures", which is the harsher of the two and the one the tolerance must survive. (b) Wait for a session in
which the owner is playing: the goal stalls on the owner's leisure, and the spike is what every later task
rests on.
**Chosen:** (a), recorded in progress.md with both regimes side by side. It turned up the finding the spike
existed to find - a per-run bimodal ±18 % step under co-tenancy that pairing cannot cancel - which a quiet
measurement alone would have missed entirely.
**To change it later:** T10 and T11 run their 20-of-20 on the PC as it is on that day and record the busy
share; if the owner is playing then, those runs confirm or correct the 1 % figure directly and nothing in T2's
choice has to move unless they disagree with it.

## A7 (T4, 2026-12-07): A stuck speed run is force-stopped; on Mac and Linux only that one program
**Question:** A pass that never ends has to be stopped "with everything it started" (T4's third criterion).
`Process.Kill(entireProcessTree: true)` is the one call that does that, and it is the call that took CI's macOS
job down once already: on Unix the runtime sends SIGSTOP before SIGKILL, and when a process group with a
stopped member is orphaned macOS signals SIGHUP and SIGCONT to every process in that group - which, for a
child started from a shell, is the shell and its ancestors (`work/m0-build-guarantees/progress.md`, *The macOS
hang*). What stops a stuck pass?
**Options:** (a) The tree kill on Windows, the child alone on Unix. A bench pass is `dotnet econ.dll bench
<suite> --json`, which starts no process of its own, so on Unix there is nothing under it to leave behind
today; and nothing econ does can reach a user's shell. (b) The tree kill everywhere: one call, and the known
way to hang a macOS run from inside a test - `tests/Economicon.Quality.Tests/Command.cs` exists because of it.
(c) The process-group trick `Command.cs` uses (`perl -e 'setpgrp(0, 0); exec @ARGV'`): correct on Unix, but it
makes a shipped engine binary need perl on the machine it measures on, which is not a dependency a game's
engine may take for a benchmark.
**Chosen:** (a), in `src/Economicon.Cli/BenchPass.cs` (`Stop`). Both halves are tested, on every operating
system and with no `[Platform]` gate, which `check.ps1`'s guard scan reserves for the owner ("skips or retries
a test", `scripts/check.ps1:157`): the child is gone after a stuck pass
(`Measure_ABuildThatNeverEnds_StopsItAndThrowsNamingTheBuildAndTheCommandLine`), and what the pass started is
gone exactly where this choice says it is -
`Measure_ABuildThatNeverEndsAfterStartingAnother_StopsTheOneItStartedOnWindows` asserts
`IsRunning(...) == !OperatingSystem.IsWindows()`. A first attempt did gate the test to Windows, which the guard
scan refused; this form says the same thing without a skip and catches more, because a later change to the
tree kill on Unix - the very thing that hangs macOS - fails it. Whatever is left running is stopped by
`FixtureEcon.Dispose`, with a plain `Kill()` for the same reason.
**To change it later:** One line, its comment, and that one assertion. If a pass ever does start processes of
its own on Unix - a base build that shells out, or a mod's scenario under T13 - the choice has to be
revisited, and option (c) is what it would cost.

## Q1 (T8, 2026-12-07): May four tests be renamed to match the new behaviour?
**Decision:** May four tests be renamed so their names match what they now check?
**Why it matters:** This goal stops old stored numbers from failing a run, so four tests still described the old rule. Renaming them needs four lines from you in the safety checker's exception list.
**Choices:**
- **Add the four lines** (recommended): Test names match what they check; it costs you four lines.
- **Keep the old names**: Nothing from you, but four names would say the opposite of what they check.
- **Drop that part of the goal**: Old stored numbers keep failing runs on your busy PC, the false alarm this goal ends.
**Recommendation:** It is the only route the rules allow, and you had already approved the change in behaviour.
**Question:** Four tests that exist at `main` assert that a difference from the stored baseline fails the run,
which this goal's fourth *Done when* item says it must stop doing. Updating them means renaming them, and
`check.ps1`'s guard scan reports a renamed test as needing you ("test removed or renamed"). May the four
renames below go in, by your adding these four lines to `quality/approved-exceptions.txt` (the guard's own
list, which no goal may grant - workflow doc, *Stop for the owner*)?

```
tests|removed:Of_ATimeOverTheRegressionBudgetOfItsBaseline_FailsNamingTheScenarioAndTheTime
tests|removed:Bench_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_ExitsOne_NamingTheScenarioAndItsMedian
tests|removed:BenchJson_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_HoldsItAndTheMedianThatFailed_AndExitsOne
tests|removed:Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_FailsItOnMedian_AndTheOtherOnePasses
```

**Context:** The work is built and was green but for this one gate, and is saved as
`work/bench-ab/T8-the-stored-baseline-as-information.patch` (`git apply` it on this branch) so an answer costs
nothing but the four lines. With it applied, `pwsh scripts/check.ps1 -Full` reported `build 7.0s`,
`tests (all) 51.3s` - every test green, the slow child-process comparisons included - and `guard scan` red on
those four names alone. The real Release `econ` in this worktree, against a hand-made baseline of 40,000 ns
for this machine, printed

```
ok      engine:diag-load: median 60100 ns, 99th percentile 63000 ns, maximum 179300 ns, hitches 0, bytes 0
        engine:diag-load: the median of 60100 ns is +50.3 % against its baseline of 40000 ns, more than the 10 % tolerance.
        engine:diag-load: the 99th percentile of 63000 ns is -47.3 % against its baseline of 119500 ns.
```

and exited 0, where the same run exits 1 today. Each rename is forced by the result half of the name, which
the goal reverses; `Of_ATimeExactlyAtTheRegressionBudgetOfItsBaseline_Passes` is still true of the new
behaviour and keeps its name, which is why the list is four and not five. The new names are
`Of_ATimeOverTheToleranceOfItsBaseline_Passes_AndSaysSoAgainstTheBaseline`,
`Bench_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_ExitsZero_SayingTheDifferenceAndItsTolerance`,
`BenchJson_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_HoldsItAgainstTheBaseline_AndExitsZero` and
`Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass`; each keeps its
scenario's numbers and gains assertions (the difference line, its tolerance clause, an empty `failures`), so
no case is dropped. Nothing else in the patch touches a protected path.

**Options:**
- *Add the four lines (recommended).* It is the only route the rules leave: a goal.md may not grant the
  guard's own lists, and the behaviour change itself is already yours - goal.md, *Done when*, item 4, says in
  your words that a difference beyond the tolerance "no longer fails the run by itself". The tests that say
  otherwise are the old behaviour written down, and a test named `..._ExitsOne_...` that asserts exit 0 would
  be worse than either keeping the old behaviour or renaming it.
- *Keep the four old names on the updated tests.* The gate stays quiet with no line from you, and four test
  names then describe the opposite of what they assert - the names future sessions and you read first.
- *Drop the fourth *Done when* item.* The stored baseline keeps failing the run on this PC, which is the
  misfire `work/m1-measurement/questions.md` Q1 describes and this goal exists to end. `--against` already
  works, so the misfire would be reachable only by not using the plain verb.

**Answer:** Add the four lines, by the owner on 2026-12-07 ("Approved that question"). The orchestrating session added them to `quality/approved-exceptions.txt` on this branch. Apply `work/bench-ab/T8-the-stored-baseline-as-information.patch` and carry on with T8.

## Q2 (T11, 2026-12-07): How should your four approved lines reach this branch?
**Decision:** How should your four approved lines reach this goal's branch so its checks can pass?
**Why it matters:** The safety checker fails any change to its own list made outside the main branch, so every check on this branch failed. Only you could move the lines.
**Choices:**
- **Put them on the main branch** (recommended): Checks pass and the safety rule stays exactly as it is.
- **Exempt the list itself**: One line and checks pass, but later changes to the checker's own list here go unnoticed.
- **Undo the lines here**: Checks pass at once, but the renames you approved are blocked again.
**Recommendation:** The lines belong on the main branch anyway, and nothing about the safety rule has to change.
**Question:** Your four approved lines are committed on this branch (`75c1847`), and the guard scan now reports
`quality/approved-exceptions.txt : owner-controlled file changed (the guard's own lists)` on every run, so the
branch is red whatever a task does. The lines are not on `main`. How should they reach the branch so the gate
is green - may they be committed to `main` (yours to do or to tell a session to do) and merged in?

**Context:** Found by T11's gate run, not caused by T11: my own full check was GREEN at `5b1c2ad` and at
`7ed6041`, and the reviewer's own run at `7ed6041` was GREEN, all before `75c1847` arrived in this worktree at
09:17. The violation is the file being different from the scan base at all, not anything in its contents:
`scripts/check.ps1:328-333` reports every changed file that `quality/protected-paths.txt:6` matches, and that
rule is not grantable, which is what Q1 already said about these lines. The scan base is
`merge-base HEAD origin/main` (`scripts/check.ps1:170`), so the file counts as changed until the branch's copy
and `main`'s are the same. Everything else is green: `build 1.7s`, `tests (all) 50.6s`, and the guard scan
reports this one line and nothing else. The four `tests|removed:` lines themselves work as intended - the
guard reads the approved list from the working tree, so T8's four renames will pass once its patch is applied.

**Neither way out is an agent's to take.** The gate's message offers two ("Revert them, or park the question"),
and I tried the first: `git checkout 75c1847^ -- quality/approved-exceptions.txt`, to put the file back to the
content `main` still has and leave your answer in questions.md untouched. The guard hook refused the command -
*"quality/approved-exceptions.txt is owner-controlled (the guard's own lists)"* - which is right, and means an
agent can neither add those lines nor take them away. So the branch stays red until you choose below; this
turn ends red with everything else green and nothing uncommitted, which is what the stop gate allows for a
session that cannot reach green. Nothing is lost either way: `75c1847` keeps the four lines in history, and
Q1 above holds their exact text.

**Options:**
- *Commit the four lines on `main` and merge `main` into this branch (recommended).* The branch's copy then
  equals the scan base's, the file stops counting as changed, and the guard's own rule is left exactly as it
  is. The lines belong on `main` in any case: they describe four renames that reach `main` with this goal's
  pull request, and the next goal that renames a test reads them there. Nothing in the goal has to be redone -
  one merge commit and the gate is green again.
- *Add `quality/approved-exceptions.txt|changed` to that same file on the branch.* One line from you and the
  gate goes green, but it silences the guard's own-list check for this branch for good: any later change to
  either list on `goal/bench-ab`, by any agent, would then pass unreported. That is the one check the rules
  say may never be granted, so I would not do this.
- *Revert `75c1847` on the branch.* Green at once, but T8 is blocked again on the question you have already
  answered, and the fourth *Done when* item with it.

**Still true at T12 (2026-12-07).** T12 ran its measurements, its record and its review with the branch red on
this one line and nothing else (`build 2.0s`, `tests (all) 57.3s`), and tried the revert again before reporting:
`git checkout 75c1847^ -- quality/approved-exceptions.txt` is still refused by the guard hook - *"quality/approved-exceptions.txt
is owner-controlled (the guard's own lists)"*. Every task from here ends red on this line until you choose, and
the stop gate blocks each session's end with it; nothing else in the goal is affected.

**Answer:** Owner, 2026-12-07: commit the four lines on `main` (done, `7c3c631`) and merge `main` into this branch (done). The file now equals the scan base's copy; the guard rule is unchanged.

## A8 (T14, 2026-12-07): Three timing allowances in the tests were widened so the build server stops failing
**Question:** Closing CI needed three numbers in the test suite to change, each of them a tolerance rather
than a budget or an expectation. How wide should each be?
**Options:** (a) *A fixture run's start time is matched to the second* (`FixtureEcon.StartTimesAgreeWithin`),
not exactly. On Linux the runtime derives `Process.StartTime` from each reading process's own estimate of the
boot time, so a run's reading of itself and the test host's reading of the run differ by a fraction of a
millisecond - 0.55 ms and 1.34 ms measured. Exactly therefore matched nothing on Linux at all: the check was
dead, not strict, and `FixtureEcon.Dispose` stopped nothing there either. A second is three orders of
magnitude above the disagreement and far below the time an id takes to come round to another process. Tighter
(a tenth of a second) would also work on the numbers measured but leaves one order of magnitude for a loaded
runner; wider (a minute) starts to reach processes of the owner's that merely reused the id.
(b) *A pass that ends by itself is given 30 s* instead of 2 s, which a cold start of the runtime on CI's
Windows runner outstayed. Only a stuck pass costs this time, and a stuck pass has its own number, so the cost
of being generous is nothing; 30 s is what the two fixtures that measure a real `econ` already allowed.
(c) *A stuck pass is given 10 s* instead of 4 s, because the test that waits on it needs **two** cold starts
of the runtime and one alone had just outstayed two seconds. This one does cost: the two tests wait it out, so
the slow tier is 12 s longer.
**Chosen:** all three, with the measurements in progress.md, T14. None is a performance budget, a golden file
or an assertion: no test expects a different result than before. The start-time tolerance is pinned from the
side that matters - how far it reaches - by
`IsRunning_AProcessIdFileNamingARunningProcessThatStartedThatManySecondsOff_IsFalse`, three seconds either way
off this host's own start time: widen it and a process of yours that merely reused an id comes within reach.
The other side, that a reading a fraction of a millisecond out is still the run, is **not** pinned by a unit
test and cannot be: a test that admits a millisecond admits this very process, and `FixtureEcon.Dispose` then
kills the test host - which is what a first attempt did (`Reason: Test host process crashed`). It is held on
Unix instead, where the disagreement is real, by
`Measure_ABuildThatNeverEndsAfterStartingAnother_StopsTheOneItStartedOnWindows`, which CI's own history shows
discriminating: ubuntu failed it on "start time" at `e87c30c` and has been green since the push after
`7cca0b2`.
**To change it later:** three constants and that one `[TestCase]` list. Narrowing (c) again would want the
two stuck-pass tests to stop waiting on a fixed time, which is a different test and not a number.

## Q3 (adversary round 2, 2026-12-07): Should a side-by-side check fail on one slow tick?
**Decision:** When comparing old and new code, should one slow run on a busy PC be allowed to fail the check?
**Why it matters:** On unchanged code, about 1 comparison in 60 failed because one moment, during a game, ran over the worst-case speed limit. Any fix touches a speed limit, which is yours.
**Choices:**
- **Judge only "did it get slower"** (recommended): Comparisons stop failing at random. The everyday speed check still catches a single slow run.
- **Ignore the slowest run, keep the rest**: Fewer random failures, but a real stutter could slip past the comparison.
- **Loosen the speed limit**: Fixes it, but the everyday speed check gets weaker on your PC.
- **Leave it as it is**: About 1 comparison in 60 keeps failing for no real reason.
**Recommendation:** A comparison should answer whether a change made things slower; the everyday speed check keeps enforcing the limits on every run.
**Question:** A same-commit `--against` run can fail on unchanged code through a route no tolerance reaches:
one unlucky maximum in the twelve runs of the judged build fails the scenario. The maximum is your budget
(goal.md, *Owner decides*: "any budget"), and goal.md's third *Done when* item says absolute budgets stay, so
an agent may not touch either side. Which way do you want *Done when* item 2's 20-of-20 to be reached?

**What happens.** `ScenarioComparison.Passes` is `WithinTheTolerance && WithinItsOwnBudget`
(`src/Economicon.Cli/ScenarioComparison.cs:44`), and `JudgedRuns` applies `engine:diag-load`'s own budget to
**every** one of the twelve head runs a comparison measures, failing the scenario on any one of them
(`src/Economicon.Cli/JudgedRuns.cs:16-30`, T7's decision record, which is right that the zero-byte rule and a
budget want every run). The tolerance this goal tuned governs only the first half. So the A/B verdict inherits
a once-per-twelve-runs dice roll on an absolute number that the mode's own alternation makes worse.

**The numbers** (the adversary's, at `3007602`, inside the agent job on processors 16-31 with the owner's game
running; T19 re-measures and records them properly, since T16 is what made them readable at all):
- 63 real `--against HEAD` runs: **1 exited 1**, with interval 0.9711..1.0000 - far inside the 5 % tolerance,
  so the tolerance half passed and only a budget failure is left. Median 53.5 µs against a 200 µs budget and
  worst p99 107 µs against 400 µs over 150 plain passes, bytes always 0, so the budget that broke is the 2 ms
  **maximum**.
- Worst-of-12 maximum over 50 instrumented runs: median ≈ 300,000 ns, **5 of 50 over 1,000,000 ns, highest
  1,628,100 ns = 81 % of the 2 ms budget**.
- The alternation is what moves it: twelve plain passes back to back give a worst-of-12 maximum of median
  309,900 and highest 926,800 ns with none over 1 ms, against the A/B runs' median 537,650 and highest
  1,628,100. Two `dotnet` processes started and torn down alternately on the same sixteen processors roughly
  doubles it.
- Why no record saw it: T7's headroom claim ("3.3-3.9x on all three") is read off T1's spike files, whose 192
  **single** passes top out at 479,100 ns with none over 1 ms; T10's and T11's twenty run files each predate
  T16 and carry only `withinItsOwnBudget: true`, with no maximum in them at all.

**Why this is yours.** goal.md's *Performance* clause says that if no tolerance makes the same-commit check
pass 20 of 20 while still catching the 20 % slowdown, park it with the numbers - and no tolerance can, because
this route does not go through the tolerance. Every fix touches something an agent may not decide: the budget,
the rule that absolute budgets stay, or the count of runs a budget judges.

**Options:**
- *Judge the comparison on the tolerance alone, and report the budget without failing on it in `--against`
  (recommended).* The plain verb keeps failing on its budget exactly as today, so nothing about absolute
  budgets is lost on the path that exists to check them; an A/B run then answers the question it was built for
  ("did this change make it slower?") and prints the judged build's four numbers, which it has done since T16,
  for a reader to see. It does mean a `--against` run stops being a budget gate, which is a change to *Done
  when* item 3 as written ("still applied to the new build's runs") - item 3 says *applied*, and reporting is
  arguably not applying, so I will not read it that way without you.
- *Hold only the median and the zero-byte rule on every run, and the maximum on none.* Narrower, but it
  singles out the one statistic that a loaded PC moves most, which is also the statistic a real hitch would
  show up in; I would rather not have the mode blind to a hitch.
- *Raise `engine:diag-load`'s maximum budget.* Your call alone, and it would have to roughly double to clear
  the measured distribution with the margin the other budgets have, which weakens the plain verb's gate on the
  one PC that reports hitches honestly.
- *Accept it and restate item 2.* Record that the same-commit check passes about 62 of 63 under game load and
  that the residual failure is an absolute-budget spike, not a false slowdown verdict, with the exit code and
  the message distinguishing the two. Cheapest, and the mode is still fit for its purpose, but the owner's own
  check ("a ratio near 1.0 and exit 0") then fails about once in sixty.

**T19's numbers, which correct one premise above** (2026-12-07, at `f605b65`, inside the agent job on
processors 16-31 with the owner's game running at 2.0 cores of other work; full record in progress.md, raw
data under `work/bench-ab/t19/`):

- **25 of 25 `--against HEAD` runs exited 0**, 0 failing the tolerance and 0 failing their own budget. With
  the adversary's 63 runs at `3007602` that is **87 of 88** same-commit comparisons passing, the one failure
  on the absolute maximum.
- The route is live and thin: the worst-of-12 maximum ran **114,000 to 1,068,500 ns against the 2 ms budget**
  (median 218,600; 2 of 25 over 1 ms), so **1.87x of headroom at the worst**, where T7's record claimed 3.3x.
  The 99th percentile (4.17x) and the median (3.77x) are not close to their budgets.
- **The alternation is not what moves the maximum.** 300 head passes under alternation and 300 plain passes
  back to back, interleaved in one window: median worst-of-12 maximum 218,600 ns against 186,500 ns (1.17x,
  not the 2x the paragraph above says), the same 2 of 25 over 1 ms either way, and **the one pass in the whole
  measurement that broke the 2 ms budget was a plain one** (`plain-09.jsonl` pass 9, 3,163,200 ns, failed by
  the plain verb on its own), with two more plain passes over 1.5 ms and none of the 300 head passes above
  1,068,500 ns.

**What that changes for the options.** The exposure is `engine:diag-load`'s maximum budget against this PC
under game load, not anything `--against` adds, so:

- the first option (judge a comparison on the tolerance, report the budget) loses less than its own text
  feared: the plain verb's gate is demonstrably still firing on this PC, so "nothing about absolute budgets is
  lost on the path that exists to check them" is now measured rather than argued;
- the third option (raise the budget) is about the **plain** verb's gate at least as much as the A/B mode's,
  and the number to raise it against is 3,163,200 ns from a single plain pass, not the 1,628,100 ns the
  paragraph above quotes;
- the fourth option's "fails about once in sixty" becomes **once in eighty-eight** over everything this goal
  has measured.

Nothing here was changed in the code, and no budget was touched.

**Answer:** Owner, 2026-12-07: the first option. A `--against` comparison is judged on the tolerance alone (and the zero-byte rule); it reports the judged build's budget numbers without failing on them. The plain verb keeps failing on its own budget exactly as today. This is the owner's reading of *Done when* item 3 for this goal; no budget changes.
