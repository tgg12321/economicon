# Questions for the owner

## A1 (plan, 2026-12-11): Proof that needs your PC is recorded output, not a test
**Question:** Three *Done when* facts cannot be proven by a test in the suite: `publish-load`'s numbers and
its committed baseline on the owner's PC (item 7), the copy cost of a 100,000-row table store with previous
values (item 4, Approach step 3), and the full gate in `../tradegame-game` with CI green on the goal branch
(item 8). What counts as proof?
**Options:** (a) Run the command and record its output, the machine and what else was running, in
progress.md, as `m3-pack-dependency-versions` did (its A1) and every M0 and M1 goal before it. (b) Tests that
reach into the sibling repo, call GitHub or assert a wall-clock time: they fail on a CI runner and for anyone
without that checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). Every number in progress.md carries the machine and the scenario, and the owner can repeat
each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (T6/T8, 2026-12-11): The existing check on what headless code may reach is extended, not replaced
**Question:** Item 8 wants an architecture test that `Economicon.Sim` and every other headless project
reference no presentation assembly, and says `m4-render-core` may bring one. What does this goal do?
**Options:** (a) `Economicon.Quality.Tests/PresentationArchitectureTests.cs` is already on `main` and already
holds that test over `Economicon.Core`, `Economicon.Sim`, `Economicon.Testing`, `Economicon.Cli` and the
benchmarks. This goal adds no second test: it extends that one's lists to cover `testmods/TestMod` (tier L,
headless) and `testmods/TestMod.Presentation` (T6). (b) Add a test of this goal's own, which `m4-render-core`
would then have to merge with the one already on `main`.
**Chosen:** (a). Item 8's intent is met by the test that exists, and two tests over one rule is the
duplication the goal's "whichever lands second merges the two" is trying to avoid.
**To change it later:** Moving the mod projects out of that test's lists is one edit.
