# Questions for the owner

## A1 (plan, 2026-12-05): assumed
**Question:** goal.md asks for a fast-tier test that shows zero bytes per tick of `diag-load` after its warm-up
ticks. The scenario is 10,000 ticks after 100 warm-up ticks, and a fast test must finish in 1 s in a Debug
build. How many ticks does the fast-tier test run?
**Options:** (a) The fast-tier test runs the full per-tick shape (1,000 zones, 1,000 metric values across 100
series, 100 log lines) for 100 warm-up ticks and then as many measured ticks as fit the 1 s limit, and the
benchmark's full 10,000-tick run also reports bytes allocated, which must be zero. (b) All 10,000 ticks in the
fast tier: at the budgeted 200 µs a tick that is 2 s in Release and more in Debug, over the limit `check.ps1`
enforces. (c) Only in the slow tier: goal.md says fast tier. No measurement yet; the tick count is set in T7
from what a Debug tick costs.
**Chosen:** (a), in T7 and T8. Allocation per tick is exact and does not depend on how many ticks are run;
anything that only shows up late (a buffer that grows) is caught by the benchmark's full run.
**To change it later:** One constant in the fast-tier test, or its category.

## A2 (plan, 2026-12-05): assumed
**Question:** Four things in *Done when* cannot be proven by a test in the suite: the benchmark's numbers on the
owner's PC, `tradegame-game`'s gate (a sibling repo CI does not have), CI green on the goal branch, and the 6 s
fast gate. What counts as proof?
**Options:** (a) Run the goal's commands and record their output, the machine and the CI run URL in
progress.md (T6, T8, T14, T15), as `m0-build-guarantees` did (its A2). (b) Tests that reach into the sibling
repo, call GitHub or assert times on any machine: they fail on CI runners and for anyone without that
checkout, and a time asserted on a shared runner flakes.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-05): assumed
**Question:** goal.md asks for the research spike and the implementation of each mechanism as separate tasks.
What does a spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed (T3 may add the chosen package's one version line to
`quality/Packages.props`, which goal.md grants). (b) Commit the prototypes as benchmarks or tests: code nobody
asked for, kept green from then on, and each mechanism's own allocation test and the `diag-load` benchmark
replace them within a few tasks.
**Chosen:** (a). The numbers that last come from T4 to T8.
**To change it later:** Nothing to redo; a prototype can be re-created from its record.
