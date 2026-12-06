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
