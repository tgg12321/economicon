# Questions for the owner

## A1 (plan, 2026-12-07): assumed
**Question:** Several things in *Done when* cannot be proven by a test in the suite: the 20-of-20 runs on a busy
PC, the 5-minute budget, the ratio against the baseline-recording commit, `tradegame-game`'s gate (a sibling
repo CI does not have) and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the commands and record their output, the machine, what was running on it and the CI run
URL in progress.md (T1, T9, T10, T11, T12, T14), as `m0-foundations`, `m1-measurement` and `build-modes` all
did (their A2). (b) Tests that assert a real time or reach into the sibling repo: they are red on every CI
runner and for anyone without that checkout, and goal.md's *Scope* keeps timing off shared runners.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-07): assumed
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

## A3 (plan, 2026-12-07): assumed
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

## A4 (plan, 2026-12-07): assumed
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

## A5 (plan, 2026-12-07): assumed
**Question:** Outcome 2 needs a build that is deliberately about 20 % slower. Where does that code live?
**Options:** (a) On a throwaway branch off the goal branch, never merged, named with its commit in progress.md
(T11), the way `m1-measurement` took its disturbed runs. (b) A switch in `src/` (an environment variable or a
flag) that makes `diag-load` spin: production code that knows it is being tested, which
`.claude/rules/tests.md` forbids, and a slowdown anyone could turn on by accident.
**Chosen:** (a). `Thread.Sleep` is banned anyway (`quality/BannedSymbols.txt`), so the slowdown is a spin, as
goal.md says.
**To change it later:** Nothing to redo; the branch is named in progress.md and can be re-created from the
record.

## A6 (T1, 2026-12-07): assumed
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

## A7 (T4, 2026-12-07): assumed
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

## Q1 (T8, 2026-12-07)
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
