# Questions for the owner

## A1 (plan, 2026-12-10): Proof that needs your PC is recorded output, not a test
**Question:** Two *Done when* items cannot be proven by a test in the suite: the scenario's numbers and the
new form's cost on the owner's PC, and the gate in `../tradegame-game` with CI on the goal branch. What
counts as proof?
**Options:** (a) Run the command and record its output, the machine and what else was running in progress.md
(T6, T7), as `m3-content-packs` did (its A1) and every M0 and M1 goal before it. (b) Tests that reach into the
sibling repo, call GitHub or assert a real time: they fail on a CI runner and for anyone without that
checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.
