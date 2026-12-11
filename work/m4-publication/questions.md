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

## A3 (T2, 2026-12-11): The picture's own numbers are the smaller kind, and the picture decides
**Question:** Goal item 2 leaves the floating-point form to the agent. `float` or `double`?
**Options:** (a) `float`: half the bytes of a `double` in the reader's buffers, which is what the copy's cost
is made of at 100,000 rows, and the form a GPU takes, so nothing is converted twice. It loses precision above
2^24, so a world wider than 16 million units publishes a camera-relative or scaled value. (b) `double`: the
conversion already existed and no precision is lost that a `Fixed64` carries, at twice the bytes handed over
every tick.
**Chosen:** (a), and both. The row type belongs to the reader, so `Economicon.Core` carries an explicit
conversion to each and the engine forces neither: this goal's readers use `float`, and a game that needs more
precision declares a row of doubles and writes `(double)` in its own writer. Measurements and the rounding
are in progress.md, T2.
**To change it later:** Nothing in the engine changes; a reader that wants the other form changes its own row
type and writer.

## A4 (T2, 2026-12-11): The copy hands the picture one column at a time
**Question:** How does the sim's copy reach the reader's conversion without a call per row and without naming
a float?
**Options:** (a) One call per column over a span of values and a span of rows. Measured at publish-load's
size: 102.2 us median for 100,000 rows of two fixed-point columns and one count. (b) One call per row through
a struct type parameter so it can be inlined: 384.3 us median on the same payload, 3.8 times as much and 77%
of the budget before previous values or entities are added. (c) A delegate per column rather than an
interface: the same cost, but one delegate per column and per value kind instead of one object.
**Chosen:** (a). The sources, the full numbers and what ECON0100 admits are in progress.md, T2.
**To change it later:** The seam is one interface of two methods on the sim's public API; changing its shape
would change every publication writer with it.
