# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the reader's and the
scenario's numbers on the owner's PC, the committed baseline, the gate in `../tradegame-game`, and CI green on
the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run in progress.md (T1, T2,
T8, T10), as `m1-fixed-math`, `m1-rng-ids`, `m1-measurement` and both M0 goals did (their A1 and A2).
(b) Tests that reach into the sibling repo, call GitHub or assert a real time: they fail on CI runners and for
anyone without that checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): Research prototypes keep their notes and numbers; the throwaway code is not kept
**Question:** goal.md asks for the reader spike as its own task, before any public surface. What does a spike
leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed, as in `m1-fixed-math`, `m1-rng-ids`, `m1-measurement` and M0.
(b) Commit the prototypes: code nobody asked for, kept green from then on, and replaced within a task or two
by the real type's own tests.
**Chosen:** (a). The spike's value is the numbers and the reasoning, and T2 builds the chosen reader with
tests of its own. The generated `content-read`-size file is made by a throwaway generator too: committing a
file of 20,000 defs would weigh on every clone, and T10's bench scenario generates its own packs.
**To change it later:** Re-run the spike's measurements; nothing in `src/` or `tests/` depends on the
prototypes.
