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

## A5 (T4, 2026-12-11): A moving thing hands over where it was as well as where it is
**Question:** Goal item 4 leaves the format a blend reads to the agent. What does a publication hand over for
a frame between two ticks to blend from?
**Options:** (a) Both states of the row in the one buffer the hand-over gives the reader: this tick's values,
the tick before's row for row beside them, and the tick of each. One hand-over, so a reader can never see a
current row of one tick beside a previous row of another. It costs one copy of the rows a tick, about 20
microseconds at the size the budget is set on. (b) The reader's own row holds both, filled by its own code:
the sim would have to convert every value twice, once as current and once a tick later as previous, and every
reader's row would be twice as wide whether it blends or not. (c) The reader keeps the last publication
itself: a reader that skipped ticks would then blend across every tick it missed rather than across one,
because the hand-over keeps only the newest.
**Chosen:** (a), which is also what Godot, Defold and Unity hold for the same job. The sources, the
measurements and where the copy happens are in progress.md, T4.
**To change it later:** Two members of the hand-over's public surface and the copy at the end of each
publish; every reader that blends would change with them.

## A6 (T6, 2026-12-11): The mod's two halves share the name of what it publishes

**Question:** `testmods/TestMod.Presentation` has to name the publication it subscribes to and know how many
cells the floor has. Does it reference the mod's own simulation half for them, or repeat them?
**Options:** (a) Reference `testmods/TestMod`: the ID and the floor's width and height are declared once, in
the half that registers them, and the reference runs presentation -> simulation, which is the direction
design section 3 allows (the architecture test pins that `TestMod` reaches nothing of the presentation half).
A mod ships both halves in one pack, so they are versioned together anyway. (b) Repeat the `pack:name`
string and the floor's size in the presentation half: it would then build with no mod reference at all, at
the price of two copies of a stable ID that must not drift, with nothing but a test to hold them together.
**Chosen:** (a). One declaration of the mod's own names, and the reference direction is the one the engine's
rule is about.
**To change it later:** The presentation half declares the ID and the size itself; nothing of the engine
changes.

## A7 (T8, 2026-12-11): The speed test builds its own crowd of 100,000 things

**Question:** The goal says the speed test should hand over two positions of each of the engine's own
100,000-thing world, and that world has only one such number on every thing. What does the test measure?
**Options:** (a) Build a world of the test's own at the same size and churn - 100,000 things in four groups,
1,000 appearing and 1,000 going away every step, two position numbers on each - which is the shape the goal
itself names as the fallback and the shape the half-millisecond promise was written for. (b) Use the engine's
existing world and hand over its one number: half the data the promise was made about, and a number an
earlier step of this goal already measured, so it would settle nothing. (c) Add a second position number to
the engine's existing world: that would change a world whose speed is already recorded and make its recorded
numbers meaningless, which the goal forbids.
**Chosen:** (a). The promise is about handing over two positions of 100,000 moving things, so that is what
the test does. Every number is in progress.md, T8.
**To change it later:** The test names which world and which numbers it watches in one place; pointing it at
the engine's existing world is a few lines and a fresh recording of its speed.

## Q1 (T2, 2026-12-11): Should the quick check fail a step that runs long while you play?
**Decision:** The quick check fails any step that takes over a second. Keep that fixed, or let it stretch
while the machine is busy?
**Why it matters:** While you play or run a virtual machine, the check turns red on parts nobody touched, so
agents re-run it until it comes out green instead of building. It can also hide a real slowdown in the noise.
**Choices:**
- **Let the limit stretch when the machine is busy** (recommended): strict on a quiet machine, and it stops
  crying wolf while you play. A part that genuinely got slower is still caught.
- **Leave it as it is**: nothing to change. Agents keep re-running the check, a minute or two each time, and
  cannot finish a session until a run comes out clean.
- **Give every step more time**: simplest to do, but then a part that really did get slower passes unnoticed
  on a quiet machine too.
**Recommendation:** The limit is there to keep the quick check quick. Measuring it against how busy the
machine is keeps that promise without failing work that is fine.
**Question:** `scripts/check.ps1:22` sets `$FastTestLimitSeconds = 1.0` as a constant, and
`Get-TestProblems` (line 106) turns the gate red for any *passing* fast-tier test over it. On this PC under
the owner's own load a different random set of unrelated tests crosses it every run. Should that limit scale
with how loaded the machine is, or stay a constant?
**Context:** Three red runs in a row this session, each on a different set, none of them touched by this
goal: (1) nine tests in the worker pool and the logger at 1.1 to 1.5 s, with the build itself at 107.5 s
against its usual 10 s; (2) four - the sweep, the worker-thread default, the screenshot check and a two-world
advance - at 1.0 to 1.2 s; (3) one, `MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn`,
at 1.1 s. `Get-Counter '\Processor(_Total)\% Processor Time'` read 56 to 63% of 32 logical processors busy
(a QEMU virtual machine, Steam and Docker). Five runs in quieter minutes were green at 19.7 s to 58.6 s.
Every test that crossed the limit starts worker threads or a thread pool, so it needs several cores scheduled
at once, which is exactly what the agent job's below-normal priority does not get while the owner plays
(`scripts/agent-job.ps1`, goal.md *Risks*). `scripts/check.ps1` is a process file, so the limit is not an
agent's to change, and marking another lane's test slow to get green is forbidden outright.
**Options:**
- **(a, recommended) Scale the limit by how loaded the machine is.** Probe once at the start of a run (or
  read processor time) and multiply the limit by what the probe says, with the constant as the floor. Keeps
  the rule's meaning - a fast test is one that is fast on an idle machine - without failing on load.
- **(b) Leave it constant and re-run.** No change to any file; every session pays the re-runs, and the Stop
  hook cannot be satisfied deterministically on a busy PC.
- **(c) Raise the constant.** One number, but it loosens the rule on a quiet machine too, where it is doing
  real work.
**Answer:** Settled, recorded by the orchestrator with the owner's OK on 2026-12-14: a fast test gets 3 s before the gate fails it (332855f), and a gate nested inside another no longer judges the limit (b7c18ec). The limit does not scale with load; together these stopped the red runs.

No task is blocked by this: T3 to T8 need nothing from it, and the gate is green on a quiet minute.
