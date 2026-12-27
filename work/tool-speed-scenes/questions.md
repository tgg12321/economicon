# Questions for the owner

Nothing is parked. No task is blocked on an answer: planning raised no creative or game-design choice and no
guardrail, and the one timing task waits on a quiet window rather than on a decision.

Assumptions taken on the way are recorded here as the work reaches them.

## A1 (T1, 2026-12-26): The screen can now tell a game whether somebody is waiting to read it

**Question:** How should the screen-reading scene count the frames an input waited, when the frames it draws
are many times faster than a game's and the agent's own thread takes a moment to wake?

**Options:** Count from the moment the agent decides to ask, which measures this PC's thread scheduling
alongside the screen and read 4 frames of wait where the screen answers at the next one; or have the frame
loop wait, between frames, until the input has actually reached the screen, and count from the frame that
then runs; or give up the frame count and hold the wait in time against a frame of 144 fps.

**Chosen:** The second. It needed one new public reading on the screen-reading mechanism,
`Economicon.UI.ScreenReads.AnAskIsWaitingForAFrame`, which is the pair of flags the frame thread already
reads without a lock, and one line in that assembly's declared public API. The same Release pass then read 0
frames of wait instead of 4. A game's own frame loop gains the same reading, which is what a loop needs if it
has to know the screen owes an answer before it runs the frame that gives it.

**To change it later:** Remove the reading and the one line of declared API, and the scene goes back to
counting the agent's wake-up with the screen's own answer; nothing else uses it.

## A2 (T2, 2026-12-26): The 0.05 ms the tools may add is read between the open and the closed run

**Question:** The tools' goal allows 0.05 ms "added to the median" on the row with them closed. Added over
what: the same scene with them open, or the drawn table with no tools composed at all?

**Options:** (a) Read it between this scene's own two runs, the one with the tools open over the one with them
closed, which is what this goal's own task asks for ("the difference between the two medians"). (b) Read the
closed run against the existing bare drawn-table row.

**Chosen:** (a). (b) cannot be measured: the bare table row draws into an offscreen target of its own, while
these two runs draw through a host window, because the tools read the host's frame report and queue its
commands, and only one app may exist in a process at a time. Comparing a median across the two mechanisms
would measure the mechanisms. The evidence that (a) is the number the goal meant: the tools' own frame step
was measured at a median of 0.004 ms over 5,000 open frames (work/m5-devtools-console/summary.md), which is a
fiftieth of the allowance, where drawing the whole tools screen over a bare table could not be. The Release
pass of this task read 0.0279 ms of the 0.05 ms allowed.

**To change it later:** Move the allowance onto the closed row and name the row it is over; the scene itself
does not change, only which row carries the limit.

## A3 (T3, 2026-12-26): "The heaviest tick" of the tools' scene is the big table's own re-sort

**Question:** The tools' budget is written "over `table-load` with the heaviest tick". Which tick: the table
scene's own heaviest frame, or the engine's heaviest simulation tick (one tick in a hundred held open for
50 ms, as the frame goals define it)?

**Options:** (a) The table's own: the task's wording in this goal's plan is "the `table-load` table with its
heaviest tick", and the table's heaviest frames are its re-sorts, which the measured window already holds, as
the drawn table's and the console's rows hold them. (b) The engine's heaviest simulation tick, by holding one
tick in a hundred of the inspected world open for 50 ms with the engine's own heavy-tick fixture.

**Chosen:** (a). The possessive in the task's own wording points at the table, and the table's re-sort is
really its heaviest frame: the Release pass measured a sorting frame at a median of 0.392 ms against 0.010 ms
for the frames between sorts, and the slowest frame of the whole pass, 1.709 ms, was a sorting one. (b) would
also have added two systems to a world the budget names two hundred systems for, and the engine's heaviest
tick is already measured beside a drawn frame by its own row.

**To change it later:** Add the heavy-tick fixture to the inspected world's modules and let the tick hold
start once the world is filled, as the heaviest-world scene does; the rest of the scene is unchanged, and the
systems the profiler reads would go from 202 to 203.

## A4 (T3, 2026-12-26): The tools' scene reports its frame bytes instead of being held to none

**Question:** Every other drawn row fails on a single byte allocated by a measured frame. Should this one?

**Options:** (a) Report the bytes and let the frame times be what judges the row, as the theme-switch row
does. (b) Hold the row to zero bytes a frame.

**Chosen:** (a). The task's acceptance asks this scene for frame times and counts and not for a byte count,
unlike the console row's, and (b) cannot hold: the engine's own inspector and profiler read a state answer
with a JSON document on the thread that draws, so every page a developer turns costs bytes there. Measured:
723,632 bytes over 10,000 frames, which is the 643 pages that run turned at about 1,125 bytes each; a fast
test holds the frames that neither ask for a page nor are answered one to not one byte, so nothing is
allocated per plot, per point, per system or per pass. Making the panels read an answer without a document is
out of this goal's scope.

**To change it later:** Have the inspector and the profiler read their answers with a reader over the bytes,
as the plots already do, and then hold the row to zero like the others.

## A5 (T4, 2026-12-26): The reload scene runs a screen of its own, shaped like the sample screen

**Question:** The measurement is written "while the sample screen runs". Which screen should the bench row
draw: a copy of the sample screen's pack, a copy of the engine tools' pack, or a pack of the scene's own?

**Options:** (a) A pack of the scene's own, generated by the scene as the other bench scenes generate theirs
(`ScreenOpenPack`, `economicon.switch-load`), shaped like the sample screen: a panel of readouts, a theme file
and a text file. (b) A copy of `samples/SampleScreenPack` watched in a temporary folder. (c) A copy of
`packs/economicon.devtools` watched the same way, which is the screen the mode's own goal reloaded.

**Chosen:** (a). The measurement names three files - a layout, a theme and a text - and the change each one
makes has to be visible on the screen for the time to the screen to mean anything. Neither of the other two
packs has a wording at all: `samples/SampleScreenPack/pack/defs` holds `look.json` and `screens.json` and no
text file, and `packs/economicon.devtools/defs/texts.json` declares a language and not one
`engine:ui-text` def, so a text edit to either could not reach a screen. A pass also saves over these files,
and nothing the repo ships may be saved over. The engine path measured is the same either way: the same
watcher, the same read into the same libraries, the same switch and the same screen built again.

**To change it later:** Point the scene's fixture at a copy of another pack and name that pack's screen,
theme and wording in `ModDevModePack`; the wiring, the saves and the timing are unchanged. A pack with no
wording would leave the text edit with nothing to show, so it would need one added.

## A6 (T8, 2026-12-26): One command measures the scenes by running a benchmark pass per group of them

**Question:** How does one command measure scenes that live in two different benchmark suites, when
`econ bench` builds one suite per run?

**Options:**
- (a) A run that measures each group of scenes as an `econ bench` of its own, in a process of its own, and
  gathers what each pass reported. Keeps every scene's own name, so the baselines this machine is about to
  record stay the scenes' own; a pass that crashes takes only its own scenes with it; costs three process
  starts and a little over 300 lines.
- (b) An aggregating suite like `presentation-acceptance`, measured in one process and one pass. Least code,
  but `econ bench` matches a row to a suite by the pack in its name, so every scene would be measured under a
  second name and would need a second baseline beside the one it is about to get - exactly what the next task
  records.
- (c) Two documented `econ bench` lines, one per suite. No code at all, but it is two commands, nothing
  reports the scenes together, and nothing keeps a scene added to a suite from being left out of the run.

**Chosen:** (a), as `econ bench speed-scenes`. The scenes are grouped into passes rather than measured one by
one because `presentation:devtools-console` is held to 0.05 ms over `presentation:devtools-console-closed`
and that limit says nothing unless the closed row ran before it in the same pass, and because the report
flow's pass asks for a visible window, which is a word of the whole pass.

**To change it later:** The inventory and the gathering are three new files of their own
(`SpeedScenes`, `SpeedScenePass`, `SpeedScenesRun`); `econ bench` itself gained six lines that answer to the
name. Moving to (b) would mean an aggregating suite and a second baseline per scene.

## A7 (T8, 2026-12-26): Owner review: the report flow is measured in the visible window its task asks for

**Question:** Should the one command measure the report flow in a visible window, as `report-hotkey` T10
asks, or hidden like every other scene?

**Options:**
- (a) Visible, as that task's acceptance states ("the visible 2560x1440 sample"). The first visible
  measurement of it, taken this session on a PC another lane was using in full, read a frame median of
  13.9 ms and a 99th percentile of 15.5 ms, against 43 us and 131 us measured hidden (progress.md, T6). A
  second run, with the machine busier still and every other scene three times slower, read the same median to
  within a hundredth of a millisecond - 13.8702 ms against 13.8609 ms, 72.1 Hz both times - so those frames
  are being paced by the screen and not by the work.
- (b) Hidden, like the other thirteen scenes, with the visible run left as a second documented command.

**Chosen:** (a). The task names a visible sample and the goal says to measure what each task names; a miss is
reported with its evidence and its suspected cause, not fixed here (goal.md, *Out of scope*). The hidden
numbers for the same flow are already recorded under T6, so both readings exist.

**To change it later:** Drop `--visible-window` from the report flow's pass in `SpeedScenes`, which puts that
scene in the same pass as the other seven presentation scenes. If the quiet-window run confirms the frames are
paced by the screen, the frame-time part of that task's acceptance cannot be read from a visible window at
all, and what it should be read from instead is the owner's call.

**Confirmed in the quiet window (T9, 2026-12-26):** five runs on the idle PC read medians of 13.8635, 13.8646,
13.8641, 13.8643 and 13.8649 ms - 72.1 Hz every time, within a thousandth of a millisecond of the two
busy-machine runs above - while every other scene of the command got measurably faster. The frames are paced
by the screen. So the frame-time part of `report-hotkey` T10 cannot be read from a visible window, and what it
should be read from instead (the hidden run, a window with its pacing off, or the flow's own stage times) is
the owner's call. The scene is recorded as a miss with that cause and has no baseline.

## A8 (T10, 2026-12-26): The release's own tests judge it by what it threw, never by a wall clock

**Question:** How does a fast test hold that releasing the tree-read scene ends, when the thing it is about is
a race between the frame thread and the agent's, and the release's own patience is 30 s?

**Options:**
- *A wall-clock bound on the release.* The first attempt: load every core, lodge an ask, release, and hold
  that the release took less than 5 s. It read 6.19 s on this PC with sixteen cores spinning and nothing
  yielding, and nothing was wrong: the release was simply starved. A bound like that is a number about the
  machine, which is the same fault the review found in this scene's other tests (finding 2).
- *A clock the test runs forward.* The scene times its patience by the `TimeProvider` its caller hands it, so a
  test clock that jumps a minute at every reading puts the release past its patience at once, whatever the
  machine is doing. The release then has to give up on the agent and still let SDL go, and the scene the test
  starts after it says whether it did.
- *Judge the probe by what it threw.* The release throws a `TimeoutException` when it waits out its patience,
  so "threw nothing" is the whole signal of the busy-core probe, with no elapsed time in it. A release that
  hangs fails the test by throwing, and takes 30 s doing it, which is its own report.

**Chosen:** the last two together. The busy-core probe (the review's own) holds that the release threw
nothing, and a second scene on a clock run past the patience holds the give-up path: the release throws there,
and the scene built after it starts, which it could not if SDL had been left behind. No test of the release
reads a wall clock.

**To change it later:** the test clock is nine lines in the fixture; dropping it would leave the give-up path
covered only by whatever the machine happens to do.

## A9 (T11, 2026-12-26): The scene's fast tests wait for the answer and leave its 100 ms to the measured row

**Question:** How do the tree-read scene's fast tests hold what it answers and drives, when the answering runs
on a thread of its own and the one limit the goal states for it, 100 ms, is a span of wall clock?

**Options:**
- *Run a window of frames and read the counts afterwards.* What the two fixtures did: twenty and twenty-eight
  frames, then "an answer was written" and "an input was applied". Both are really assertions that this PC
  scheduled the agent's thread inside those frames, which a PC whose every core is busy need not do; that is
  the review's finding 2.
- *Wait for each answer.* The scene already serves frames until the answer in flight is written - its own
  warm-up waits that way, and the wait gives up after the 30 s patience the scene waits for its agent with, so
  an agent that stopped asking fails the test rather than hanging it. A frame followed by that wait is a frame
  whose answer is in, however long the thread took to be scheduled, and the counts after it are facts rather
  than hopes. The waits cost nothing on a quiet PC, because the answer is already in by the time they are
  reached.
- *Keep the 100 ms in the fast tests.* An answer's span is as much the agent's thread being scheduled as it is
  the screen being copied: this fixture read 2.28 ms for it on a quiet PC and the review's own check went red
  on the same assertion. No wait fixes that, because the span is what is being judged.

**Chosen:** the second and third together. Every frame of `TreeReadLoadTests` waits for its answer, and the
scenario fixture runs a round of answered frames after its measured window, so neither rests on scheduling.
The 100 ms stays where it is measured: the scene still times every answer, still faults a pass that went past
it and still reports the span, the limit and the verdict, and the measured row judges that fault on a quiet
PC. The two fast tests that used to judge it now leave that one fault out, as `FrameLoadScenarioTests` already
does with the atlas refill, and a fixture of its own holds that the fault and the verdict are still there, on a
clock sent past the limit while one answer was in flight.

**To change it later:** the waits are two calls in a test helper and the left-out fault is one `Where` in each
of two tests; judging the span in the fast tier again would mean accepting a red check whenever the owner's
game, or another agent, is using the PC.
