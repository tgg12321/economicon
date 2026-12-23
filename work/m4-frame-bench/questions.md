# Questions for the owner

None parked at planning. Nothing in goal.md needs a creative or game-design choice, and no task has to weaken
a check, loosen a budget, replace an existing baseline or touch a process file to be done. Technical
decisions and their trade-offs are logged here as assumptions by the task that makes them, with an
`A<n> (<task>, <date>): Owner review:` heading where the trade-off would be costly to reverse.

## A1 (T1, 2026-12-23): Reports name the slowest frame of a run, not every frame

**Question:** which completed frames does a measuring pass report, now that each one's evidence is kept
until its completion is observed?

**Options:**
- *The slowest completed frame and the count of completions* (chosen). The report answers the question a
  reader of a frame benchmark has - which frame was the worst, what it drew, which published tick it showed
  and how its CPU time compares with its whole interval - in a fixed amount of memory, and the count proves
  every measured completion was consumed. The measured host row in progress.md shows the slowest frame's
  interval equal to the run's own maximum, so the two cannot drift apart unnoticed.
- *Every measured frame's evidence.* Would also give CPU statistics (median, 99th percentile, maximum of the
  CPU frame) and a full timeline, at about 400 KB a scene. Nothing in this goal reads it yet, and `econ bench`
  prints one object per scene rather than a per-frame table.

**Chosen:** the slowest frame and the count. The goal's timing item asks for the CPU frame reported
separately from the GPU-inclusive interval, which this does, and the visibility list asks for the tick each
measured frame showed, which the slowest frame and the last frame together cover for a reader.

**To change it later:** T9 needs CPU statistics against runner baselines. Adding them means sizing the pass's
records to the measured count and summarizing them the way tick times are summarized; the consumption rules
and their tests do not change.

## A2 (T2, 2026-12-23): Reports name the window's first and last shown tick, not every frame's

**Question:** the goal asks the report to say the publication tick each measured frame showed. Tens of
thousands of frames show a tick each; which of them does the report carry?

**Options:**
- *The window's first and last shown tick, the count of frames that showed none, and the slowest completed
  frame's own* (chosen). A reader sees the span of ticks the measured frames drew, that every one of them
  drew one, and which tick the worst frame was showing - in a fixed amount of memory, with nothing to page.
  The measured passes in progress.md show this span running from tick 104 to tick 200 with none missing,
  which is what says the frames really covered the ticks the heavy tick and the snapshot fell on.
- *Every measured frame's shown tick.* A table of 25,000 to 38,000 numbers a pass, which `econ bench` prints
  as one object per scene rather than a per-frame table, and which nothing in this goal reads.

**Chosen:** the span and the count. It answers what a reader of a frame benchmark asks - did every frame draw
a published tick, and which ticks did the window cover - and it is the same shape as A1's choice for the
slowest frame.

**To change it later:** a goal that wants a per-frame table sizes the frame pass's records to the measured
count, as A1 says, and prints the shown tick beside each; nothing about the consumption rules changes.

## A3 (T3, 2026-12-23): The measured combined frame composes the base packs; a check covers the mod too
**Question:** goal.md asks the combined frame to preserve the sample's base and data-mod startup variants
through the same composition and to record the selected variant in each report. Does the acceptance measure
both, or one of them with a check over both?

**Options:**
- *Two measured scenarios, one a variant.* Everything the report says of one it says of the other, measured.
  It doubles a 10,000-frame acceptance row for a difference the sample's own proofs already cover: the mod
  replaces a picture, a font and a material, none of which changes how many sprites, instances or glyphs a
  frame draws, so the second row's numbers would be the first row's with a different picture behind them.
- *One measured scenario over the base packs, with the variant named in its report, and a focused check that
  runs the composition both ways* (chosen). goal.md's own words are "record the selected variant in each
  report and exercise both in a focused composition check", which reads as one selected variant a pass. The
  check runs the whole composition at a quarter of the target on a side, drives frames by hand and asserts
  both variants load their own packs in order and draw the whole scene.

**Chosen:** the second. It is what goal.md asks for in words, it keeps the acceptance one row a scene, and
the variant is a constructor argument of the composition, so a pass of the other is one line away. The
sample's four mod-replacement proofs and its per-machine pictures stay the sample's own, which the same goal
item asks for.

**To change it later:** the suite registers a second scenario with the other variant and T8 gives it a
baseline identity of its own; nothing in the composition changes, because it already takes the variant.

## A4 (T4, 2026-12-23): The measured window's font load is a face the readouts do not draw
**Question:** goal.md asks the measured frames to contain "a real-font load". The readouts' two faces are
read before the first frame, because a frame that finds a face missing draws without it and the whole scene
has to be drawn in every measured frame (T3). Which font, then, is the one read while the frames draw?

**Options:**
- *A third face of the readouts' own font file, registered on the first measured frame* (chosen). The glyph
  thread reads and parses a real TrueType file inside the window, which is the work the budget is a promise
  about, and nothing a frame draws changes, so every measured frame still holds the whole scene.
- *The heading face registered late, as the refilling text row does it.* The headings would be missing from
  every frame until it arrived, so the frames before it draw 1,000 glyphs short of the scene and the
  composition the other goal item asks for is no longer whole in each of them.
- *The sample's own scene font registered late.* Same, and it would also leave the sample's tick number
  undrawn, which is the proof that the views follow the session's publications.

**Chosen:** the first. The font read is the file read and parsed on the thread that reads fonts, and the
report states how many fonts the window read (`fontsRead`, three where the readouts own two). The refill
that happens beside it does re-rasterize every glyph the readouts draw from a real face, so a face the
window reads and a face the window rasterizes from are both covered.

**To change it later:** the registration is one line in the resource work; a variant that draws the late face
would need the whole-scene rule to know which glyphs are not there yet, which is the second option's cost.

## A5 (T4, 2026-12-23): A refill's frames are counted, not called frames short of the scene
**Question:** a refill empties the glyph atlas while the frames draw, so the frames until its glyphs are back
draw fewer than the 20,000 the screen holds. Is such a frame a frame short of the whole scene?

**Options:**
- *Counted as the refill's own, bounded, and reported apart* (chosen). A measured frame whose atlas reports
  glyphs still coming back is counted in `framesWhileTheGlyphsCameBack` and its glyph count kept as
  `leastGlyphsWhileTheAtlasRefilled`; the scene's own `glyphs` is the least any frame with a whole atlas drew.
  More than 64 such frames, or none at all, is a fault: a refill that never happened and a refill that never
  ends are both failures.
- *A frame short of the whole scene.* Every run would then fail, because goal.md asks for the refill inside
  the measured window and for the composition whole in each frame, and no atlas can be both emptied and full.
- *No refill inside the window.* It is what goal.md's own *Done when* asks for, so this is not open.

**Chosen:** the first. What the refill may not do is cost a frame its 13.9 ms or a byte on the frame thread,
and both of those are still judged over every measured frame, the refill's among them. The bound of 64 frames
comes from the work itself: about 150 distinct glyphs at two sizes against a 65,536-pixel rasterizing budget
is a pass or two, and the pages reach the GPU a frame or two after that.

**To change it later:** the bound is one constant and the rule one branch; a stricter rule would need the
screen to keep drawing from the old places through a refill, which the engine's atlas does not offer.

## A6 (T5, 2026-12-23): The acceptance run cannot be narrowed to fewer scenes than the whole inventory
**Question:** Should `econ bench presentation-acceptance --only <scene>` measure that one scene, as `--only`
does for every other suite?
**Options:** Let `--only` narrow it, as the other suites allow, which makes iterating on one acceptance row
cheap but means a run that measured one scene of eight still exits zero and reads as an acceptance; or refuse
any run that would leave a required scene out, naming every one that would be missing, which is what the
goal's "runs the complete inventory without omissions" asks and leaves iteration to the scene's own suite,
where its own command and its own shorter window already live.
**Chosen:** refuse it. The suite declares its required inventory and the verb checks what a run would measure
against it before anything is measured, so a scene dropped from either suite's registration is caught the same
way as one left out by `--only`. Iterating on one scene is `econ bench presentation --only presentation:<scene>`
or `econ bench engine-render --only engine-render:<scene>`, unchanged.
**To change it later:** delete the check in `BenchSuites.BenchTheAcceptance` and
`PresentationAcceptance.ScenesItWouldMiss`, and the two tests that cover them. Nothing else depends on it.

## A7 (T6, 2026-12-23): Frame zones are recorded whenever `econ bench` measures, not behind a build switch
**Question:** The goal asks that "in a dev build" an over-budget frame write its zones. What makes a build a
dev build here: a compile-time switch, a run-time option, or the verb itself?
**Options:** A `#if DEBUG` or an MSBuild constant, which keeps every byte of the capture out of a shipped
game but also out of every Release measurement this epic takes, so the acceptance would prove the capture in a
build nobody measures; a run-time option that switches the capture on, which leaves every default run with no
diagnosis of its own hitches and one more thing to remember; or the verb, because `econ bench` is a developer
tool that exists only to measure - no game ships it - and a game that wants the same thing hands its host a
profiler itself (`GameHost.Profiler`), which is off by default.
**Chosen:** the verb. Every `econ bench` pass of a drawn scenario records the frame's zones and keeps the
frames over its budget; a game host records nothing until a game sets its profiler. Measured on the owner's
PC: a frame that opens the host's three stages costs 199.4 ns of bookkeeping against 43.8 ns with nothing
recorded, 0.003 % of a 6.9 ms frame, and `presentation:mesh-load` kept its 3 ms median budget and its zero
bytes a frame with the capture on throughout.
**To change it later:** gate `FramePass.CaptureHitchesOver` on whatever says the build is a dev build. The
capture is one call from `ScenarioMeasurement.PassOf` and nothing else reaches it.

## A8 (T6, 2026-12-23): A hitch is demonstrated by lowering what the capture keeps, not by delaying a frame
**Question:** How does a run show the frame capture working on a machine whose frames all keep their budget,
without changing the workload the acceptance measures?
**Options:** A hook that makes a chosen frame slow - a sleep or a stall on the frame path - which produces a
real over-budget frame but puts test-only code in the path every measured frame runs, which the repo's rules
forbid; a scenario of its own whose budget is tiny, which would then fail its own suite for doing what it was
built to do; or `--hitch-over <microseconds>`, which lowers only the line the capture keeps a frame at and
leaves the scenario's own budget, and so its hitch count and its verdict, exactly as they were.
**Chosen:** `--hitch-over`. The frame it captures really did pass the threshold it was given, the threshold is
reported on every captured frame so no reader can mistake it for the budget, and the demonstration is a
separate command from any acceptance run. Both numbers appear side by side in the report: a
`presentation:mesh-load` pass with `--hitch-over 500` held 16 of 1,001 frames over 0.5 ms while reporting 0
hitches against its own 13.9 ms maximum, and passed.
**To change it later:** remove the option from `BenchOptions` and `Verbs`, and the threshold parameter from
`ScenarioMeasurement.Of`; the capture then always reads the scenario's maximum.

## A9 (T7, 2026-12-23): Owner review: the mod's drawn scene is timed on the frame's own CPU time
**Question:** The engine's drawn scenes are measured by the interval between GPU completions. A mod declares
its scene through the public `BenchmarkScenario` contract alone. Which clock measures the mod's scene?
**Options:**
- *The frame's own CPU time, which the measurement already takes around any tick.* `ScenarioMeasurement`
  builds the completion-interval pass for a scene only by recognising `FramePass` as the target of the tick
  delegate the scene returns (`src/Economicon.Cli/ScenarioMeasurement.cs:84`), and `FramePass`,
  `FrameEvidence` and `FrameHitches` are internal to `Economicon.Cli`, which no mod references. A mod's scene
  therefore returns a plain frame and the measurement times it on the clock it is handed: that is the whole
  CPU frame, pump to submit, and not the interval between completions. Everything else is identical - the
  same host, renderer, publication, report, budget and baseline path. Nothing moves in the engine.
- *Make the completion-interval pass reachable by a mod.* `FramePass` would move from `Economicon.Cli` to
  `Economicon.Host` and become public, with `FrameEvidence` and `FrameHitches` beside it, and
  `ScenarioMeasurement` would read the public type. The mod's row would then be the same metric as the
  engine's rows. It costs three types of benchmark bookkeeping in the shipped host API, and it touches the
  hitch capture T1 and T6 built; the goal's scope asks for neither.
**Chosen:** the frame's own CPU time, and the scene says so. Its report carries
`"measuredFrameTime": "CPU frame: the interval between GPU completions is the engine's own measurement of its
own scenes and is not inferred from this."`, and the renderer's own GPU-inclusive `frameTimeMilliseconds` sits
in the `frame` object of the same report, so both numbers are there and neither stands for the other
(goal.md, *Visibility*: unavailable GPU timing is labelled, never inferred from CPU time). The mod's scene
exists to prove a mod reaches the benchmark path, and it does: the same host, the same renderer, the same
publication, the same report, the same baseline file, measured and judged beside the engine's own rows.
**To change it later:** move `FramePass`, `FrameEvidence` and `FrameHitches` into `Economicon.Host`, declare
them public, and have `FloorBenchmark.Start` build one; `ScenarioMeasurement` then finds it as it finds the
engine's. Nothing of the scene itself changes.

## A10 (T8, 2026-12-23): Owner review: a speed record is kept per picture setup, written as one line
**Question:** A stored record of a scene's speed was kept per scenario and machine. Two runs of one scene can
measure quite different work - another graphics backend, another picture size, another number of pictures in
flight, another clock. How do those facts enter the record's identity, so that unlike runs never share one?
**Options:**
- *One line of text the scene declares, stored as one field of the entry.* The scene composes it from what
  only it knows (backend, size, queue depth) and the run appends the clock it timed on. Nothing is a closed
  set, so an add-on's scene can name a fact the engine never heard of, and a reader of the committed file sees
  the whole shape on the line. A line that differs in any part is a new identity: the run then reports that
  nothing comparable is stored rather than quietly comparing unlike work.
- *A named field per fact: backend, width, height, pictures in flight, clock.* Reads tidily for the engine's
  own scenes and for nothing else: an add-on's scene, a plain numeric scenario and a hosted runner each have
  facts outside those five and nowhere to put them, and adding a sixth later changes the format of a file that
  is already committed.
- *Put the facts in the scene's name instead.* Costs nothing and is what the repository already does for a
  setting fixed in code. It cannot carry a setting the command line gives: a run asked for a different number
  of pictures in flight keeps the same name and would be read against the default's record, which is the
  concealment this goal forbids.
**Chosen:** the one line. Every record already in the file was written before shapes existed and is left
exactly as it is, found exactly as it was; only the scenes this goal adds carry a line. A run whose line the
file does not hold is told which lines it does hold, that this run is not comparable with them, and that they
are never written over - and a first record for the new line is taken beside them, never over them.
**To change it later:** every record written under a line would have to be measured again, because a line is
not a set of fields and cannot be split back into ones it was never built from. That is why one place composes
the line for every engine scene and the run appends the clock, so each record the engine writes has the same
parts in the same order.
