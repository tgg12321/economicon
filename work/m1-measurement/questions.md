# Questions for the owner

## A1 (plan, 2026-12-06): assumed
**Question:** The design defines a hitch for frames only (a frame over twice the frame budget). goal.md asks
`econ bench` to print a hitch count for a sim scenario. What is a hitch there?
**Options:** (a) A measured tick longer than the scenario's own maximum budget, as goal.md's *Performance*
proposes. It needs no new number, and a count above zero always comes with a failed maximum, so it says how
often the budget was broken and not only that it was. (b) A tick over twice the scenario's median budget, by
analogy with frames: a second limit nobody approved, which for `diag-load` (400 µs) would count ticks the
approved maximum (2 ms) allows. (c) A tick over the 13.9 ms frame limit: no scenario of this goal comes near
it, so the count would say nothing.
**Chosen:** (a), in T9 (the count) and T12 (the judgement). goal.md itself calls this an assumption to log.
**To change it later:** One comparison where the count is taken, and its tests; the report's field stays.

## A2 (plan, 2026-12-06): assumed
**Question:** Several things in *Done when* cannot be proven by a test in the suite: `diag-load`'s numbers,
its committed baseline, the 20 runs and the comparison with the old benchmark on the owner's PC; the 60
fast-tier runs; `tradegame-game`'s gate (a sibling repo CI does not have); CI green on the goal branch. What
counts as proof?
**Options:** (a) Run the commands and record their output, the machine and the CI run URL in progress.md
(T1, T3, T19, T20), as both M0 goals did (their A2). (b) Tests that reach into the sibling repo, call GitHub
or assert a real time: they fail on CI runners and for anyone without that checkout, and goal.md says CI
never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-06): assumed
**Question:** goal.md asks for each research spike and its implementation as separate tasks. What does a
spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed, as in M0 (its A3). (b) Commit the prototypes: code nobody asked
for, kept green from then on, and replaced within a few tasks by the helper's and the verb's own tests.
**Chosen:** (a), for T1, T2, T7 and T8.
**To change it later:** Nothing to redo; a prototype can be re-created from its record.

## A4 (plan, 2026-12-06): assumed
**Question:** *Done when* asks for tests that run the verb for each exit code, against a baseline whose
stored median is half the measured one (exit 1) and "against the real baseline" (exit 0). The suite runs in
a Debug build in the fast gate, in Release in the full gate, and on three CI runners, and goal.md says CI
never judges a time on a shared runner. Which clock, machine and baseline do those tests use?
**Options:** (a) The tests hand the verb a fake clock, a machine of their own and a baseline file in a
temporary folder, the way `Program.Run` is handed a clock today. Every tick then has an exact time on every
machine, "half the measured median" is exact, and "the real baseline" is the one the test wrote with the
measured numbers. The committed baseline for the owner's PC, the real clock and the real machine identity
are proven by the recorded runs on that PC (T19) and by the owner's own steps. (b) The tests run against the
committed baseline with the real clock: green only on the owner's PC, red on every CI runner (no entry for
that machine, or a time that is not the PC's). (c) Real clock with very wide budgets in the tests: still a
time judged on a shared runner, and the 10 % rule cannot be tested exactly.
**Chosen:** (a), in T9 and T12 to T18.
**To change it later:** A slow-tier test that runs the built `econ` against the committed file could be
added for the owner's PC only; it would need a way to skip elsewhere, which is the owner's to allow.

## A5 (T1, 2026-12-06): assumed
**Question:** How is a baseline taken from runs that differ, and do the provisional tolerances (median 10 %
over the baseline, 99th percentile 25 % over) hold?
**Options:** One run; the median of several runs' numbers; the lowest of several. Replayed over 150 quiet
runs of the old benchmark on your PC, none of them fails any quiet run at 10 % and 25 %. One run and the
lowest are the widest and the most fragile; the median of 5 is steady and costs five runs once (20 runs
would catch a 12.4 % slowdown for certain where 5 catch 15.5 %). The tolerances could be as tight as about
6 % and 12 % on today's runs, measured in one sitting only (progress.md, *T1*).
**Chosen:** A baseline is the median of 5 runs, each number on its own, recorded on a quiet PC. The
tolerances stay at 10 % and 25 %. So a slowdown is certain to be caught only from about 15 % on the median
and 32 % on the 99th percentile.
**To change it later:** Two constants (the tolerances) and one (the number of runs); a tighter tolerance
wants spread measured across days first. Committed baselines stay valid.

## A6 (T1, 2026-12-06): assumed
**Question:** goal.md asks that the report say when a run was disturbed "if that can be known". Can it,
and does this goal build it?
**Options:** (a) Report nothing. (b) Report the tick thread's or process's processor time against elapsed
time: measured, it misses 7 of 8 failing runs beside the full gate, because on 32 processors a build
rarely takes the tick's processor away. (c) Report how often the tick thread changed processor: it flagged
97 of 108 disturbed runs and 1 of 150 quiet ones, but the count does not follow the harm (a saturated PC
moved the thread less than a rebuild did) and one quiet run moved more than any saturated one. (d) Report
the machine-wide busy share during the measured ticks: it flagged all 108 disturbed runs and 1 of 150
quiet ones, but needs a separate read per OS, no *Done when* item asks for it, and it can only inform,
never excuse a failure.
**Chosen:** (a) for this goal; (d) is written down as the follow-up worth building. A run that fails on a
busy PC is run again on a quiet one.
**To change it later:** One per-OS read beside the machine identity (T10's boundary), one field in the
text and JSON reports.

## A7 (T2, 2026-12-06): assumed
**Question:** The byte counter the helper reads can rise with no allocation in two ways: a background
collection ending (up to 8 KB), and a table the runtime shares between threads, charged to whichever thread
is calling when it grows (12,360 B). goal.md asks the helper to fail in a host that collects in the
background. What does it do about the second, and does `Economicon.Testing` depend on NUnit?
**Options:** (a) Two checks before anything runs. The collector's latency mode must be `Batch` (measured:
75 to 114 of 2,000 passes read wrong with background collection on, 0 in 20 of 20 processes with it off).
And NUnit must not be running the test on a worker that serves parallel fixtures (measured: the fault
appeared in 21 of 140 processes beside other threads and 0 of 140 apart, and once in 123 runs of a test
host, in the fixture without the attribute; the worker told the two apart in 387 of 387 tests). Each fails
with a message naming the remedy. The second needs `Economicon.Testing` to reference NUnit, an approved
package every test project already has. (b) The first check only, and the rule "mark the fixture
`[NonParallelizable]`" left to a documentation comment, as in M0: no NUnit reference, and a forgotten
attribute shows up as a red run in a few hundred. (c) Detect the table growing by reflection into the
runtime, or fill it beforehand: both rest on the runtime's private parts. The evidence is in progress.md
(*T2*).
**Chosen:** (a). The helper returns a number and asserts nothing; the tests keep `[NonParallelizable]`,
their project setting and their own exact-zero assertion. Used from a test NUnit does not run, the second
check has nothing to read and the helper measures without it.
**To change it later:** Remove one check and the NUnit reference from `Economicon.Testing` (T4) and its
test; nothing in the five moved tests changes.
