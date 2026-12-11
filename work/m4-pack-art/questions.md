# Questions for the owner

## A1 (plan, 2026-12-11): Proof that needs your PC, your eyes or the build server is recorded output
**Question:** Several *Done when* items cannot be proven by a test in the suite: the spike's decode numbers
and the scene's times on the owner's PC, the committed baseline, what the agent saw in a saved picture, the
gate in `../tradegame-game`, and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run in progress.md (T1, T5, T7,
T8), as `m1-fixed-math`, `m1-measurement`, `m2-field-images` and `m3-content-packs` did (their A1).
(b) Tests that reach into the sibling repo, call GitHub, open an image viewer or assert a real time: they fail
on CI runners and for anyone without that checkout, and the epic says CI never judges a time on a shared
runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.
