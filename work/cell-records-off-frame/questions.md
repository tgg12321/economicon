# Questions for the owner

## A1 (T6, 2026-12-28): Owner review: the planet gets a second measured shape; the one you have is left alone
**Question:** Should the measured shape in which another thread prepares the records replace the planet
measurement this machine already has a stored baseline for, or stand beside it?
**Options:** Change the one scene so the records are prepared on another thread - its numbers then move, its
stored baseline no longer describes it, and recording it again is re-recording a baseline, which is the
owner's decision and never an agent's. Add the new shape beside it and leave the old one measured as it is -
the two rows read side by side are the evidence that moving the work helped, the old row keeps watching the
old path, which goal.md keeps working for existing callers, and the new row's first baseline is a new entry
rather than a changed one, as the planet's own row was when it was first recorded (work/lit-planets, T8).
**Chosen:** The new shape stands beside the old one, with a baseline of its own recorded from five runs. No
stored number is overwritten and no budget moves: the new shape is held to the same budget as the old.
**To change it later:** One scene and one baseline row to remove, and a line out of `benchmarks/speed-scenes.md`.
Nothing in the engine or its tests depends on which of the two shapes exists. If T6 finds that the new shape
cannot be measured without the old row's own numbers moving, that is a question parked for the owner instead.

## A2 (T2, 2026-12-29): A planet's records can be handed over without the frame waiting for them
**Question:** What is the hand-over called, and how does the caller learn when its own memory is free again
and when the replacement has arrived?
**Options:** One flag for both, as `Replace` has today - simplest, but the caller cannot refill its array
until the whole journey is over, which costs it four frames in five at the planet's measured pace. Two flags,
`IsPreparing` for the reading of the caller's memory and `IsReplacing` for the whole thing - the caller gets
its array back as soon as the engine has its own copy and can fill the next world while this one is carried;
one more member on the type. A task to await, as `Mesh.UpdateAsync` gives back - familiar, but a task a frame
allocates is the thing this goal exists to remove (measured: 442 bytes a replacement).
**Chosen:** `ReplaceOffTheFrame`, with `IsPreparing` and `IsReplacing` beside it and no task. The name says
the one thing that distinguishes it from `Replace`, and the two flags are what make the documented moment -
"your memory is yours again" - something the caller can act on rather than only read about.
**To change it later:** A rename reaches the declared public API file, the guide and whatever game code has
taken it up; the two flags could be collapsed into one without touching the mechanism, only the callers that
refill early.

## A3 (T2, 2026-12-29): A cell the planet cannot draw is reported back instead of stopping the game
**Question:** How does a bad record found off the frame's thread reach the caller, when there is no call left
to throw out of?
**Options:** Let the exception leave the pool thread - it would take the program down, which is never right.
Log it and carry on - an agent reading the log would see it, but the caller could not act on it and the set
would look as if nothing had happened. Hold the reason on the set as `Refusal`, cleared when the set next
takes a replacement - the caller reads it, the set goes on drawing what it holds, and the cell is named
exactly as `Replace` names it, because it is the same check that produces the message.
**Chosen:** `Refusal` on the set. The message comes from the same `CellRecord` check both paths use, so the
two ways of replacing refuse the same records with the same words.
**To change it later:** Were this to become a callback or an event instead, the property would stay as the
thing the callback carries; what would be redone is the waiting the tests do on it.

## Q4 (T5, 2026-12-29): Three quick tests now take longer than quick tests may; what should happen?
**Decision:** Should three tests that run too long for the quick set be moved to the slow set, or sped up?
**Why it matters:** Until one of the two happens, the quick check this PC runs after every piece of work
reports a failure that has nothing to do with the work, so no session can show you a clean run.
**Choices:**
- **Move the three to the slow set** (recommended): they run on the build service and before a goal is
  handed to you, just not after every small step. Nothing stops being tested.
- **Have an agent make them quicker first**: the quick check stays honest about them, but it is a piece of
  work of its own in parts of the engine this goal does not touch, and it may not be possible.
- **Leave them as they are**: every session on this goal and on anything else that touches drawing ends with
  a failing quick check, and a real failure could hide among the three.
**Recommendation:** The three are a first-time text drawing test, a test that opens every developer tool at
once and a screen-size test; all three do a lot of real work once, which is what the slow set is for.
**Question:** Three fast-tier tests exceed `check.ps1`'s 3 s fast-test limit on this PC whenever the check
runs the 29 test projects that a change to `src/Mercator.Render` pulls in and external load is under 10 %
(the share above which the limit is not judged, `scripts/check.ps1:38`). Should they be marked
`[Category("Slow")]`, sped up, or left failing?
**Context:** Measured this session, four runs:
- `Start_AtAnInterfaceSize_DrawsEveryButtonsWholeLabelInsideIt("idle.screens:workshops",50)`: 11.6-11.7 s
  (`tests/IdleGame.Rendering.Tests/ButtonsHoldTheirLabelsTests.cs`, seen in 2 of 4 runs)
- `RunTick_ThroughEverySortOfTheTable_DrawsNoCharacterForTheFirstTime`: 4.5-4.7 s
  (`tests/Mercator.Cli.Rendering.Tests/DevToolsConsoleGlyphTests.cs`)
- `AFrameWithEveryToolOpen_AfterItIsWarm_AllocatesNothingOnEitherThreadOfTheFrame`: 3.7-4.0 s
  (`tests/Mercator.DevTools.Tests/EveryToolOpenAllocationTests.cs`)

Each passes on its own in 2-3 s; they go over only under the check's own eight-way parallelism. **Not caused
by this goal:** with every one of this session's source changes reverted and only a comment line added to
`src/Mercator.Render/CellRecords.cs` - enough to pull the same 29 projects into the check - the same three
failed at the same times (run 4). `check.ps1 -Whole` on the pre-session tree was green only because external
load happened to be 14 %, which switches the time limit off.
**Options:** Mark the three `[Category("Slow")]`, which `.claude/rules/tests.md` names as the home for tests
that do a lot of real work; they then run in `check.ps1 -Full` and on CI, where they already run. Or speed
them up, which is work in the idle-game, dev-tools and CLI-rendering projects this goal does not touch and may not
be possible for a first-time glyph raster. Either is a weakening of a check or a change to tests outside this
goal, which is the owner's call, not an agent's.
**Answer:** _(owner)_

## A4 (T7, 2026-12-29): The page's example is a real file the gate builds, not a snippet compiled on its own
**Question:** How is the planet page's example "compiled by a test", as the goal asks?
**Options:** A test that pastes the page's block into a generated project and runs a build on it - literal,
but a build of its own costs minutes of gate and CI time, and the code would be compiled and never run. A
test that holds the page's block to a committed file the gate already builds, which is how the mod guide's
own blocks are held (`tests/Mercator.Quality.Tests/ModdingGuideTests.cs`,
`GuidesFiles_AreTheCommittedSampleAndThePackThatModsIt`) - milliseconds, and the file is not only compiled but
drawn with by the stand-in mod's own tests.
**Chosen:** the second. The page's example is `testmods/TestMod.Presentation/WidgetTower.OffTheFrame.cs`
character for character, and `PlanetGuideTests` fails when either side moves. The reader of the page sees the
real code the engine's tests draw a picture with, which is stronger evidence than compiling it alone.
**To change it later:** a test that builds the block in a project of its own would be new work beside this
one; nothing here would have to be undone.
