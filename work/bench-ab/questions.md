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
