# Questions for the owner

## A1 (plan, 2026-12-10): The engine's own tool gains the drawing code, with a new check that it loads no graphics
**Question:** `econ bench` must run the `sprites-load` scene, so `Economicon.Cli` has to reference
`Economicon.Render`. Today `PresentationArchitectureTests` asserts that `Economicon.Cli` reaches no
presentation project. Which gives way?
**Options:** (a) Drop the `Economicon.Cli` case of that test and replace it with the check goal.md asks for:
`econ` verbs that do not render run without loading SDL (outcome 7). (b) Keep the reference ban and put the
scene in a separate rendering program, so `econ bench` cannot run it and `econ bench --json` cannot carry the
frame report, against outcome 7 and goal.md *Visibility*. (c) Keep both by loading `Economicon.Render`
dynamically by name, which NativeAOT and the trimmer cannot follow (principle 8).
**Chosen:** (a). goal.md's own reference rule (outcome 8) names the headless projects as `Economicon.Core`,
`Economicon.Sim` and `Economicon.Testing`, and leaves `Economicon.Cli` out; the SDL-not-loaded test is the
guarantee that replaces the reference ban for it, and it is a stronger one, since it checks what the process
actually loads rather than what a project file says. The other cases of the test (`Economicon.Core`,
`Economicon.Sim`, `Economicon.Testing` and the benchmarks project) do not move.
**To change it later:** The reference and the one test case; the scene itself would have to move to its own
program, and `econ bench --json` would lose the frame report.

## A2 (plan, 2026-12-10): In the measuring tool, one frame is counted the way one simulation step is
**Question:** `econ bench` measures a scenario in ticks (`BenchmarkScenario`: warm-up ticks, measured ticks,
a tick budget), timed with the host's clock around each tick. The epic defines frame time as the interval
between consecutive frames, taken where the GPU finishes each frame. How does `sprites-load` report the
epic's frame time through a tick-shaped scenario?
**Options:** (a) A measured tick is one frame, and the frame ends where the GPU reports it finished, so the
clock interval the bench records is the epic's frame time. (b) Add a frame-shaped scenario kind beside the
tick-shaped one, with its own budget type and report fields: more surface for a mod to learn, and every
report consumer changes. (c) Report the CPU submit time as the scenario's tick time and the GPU frame time
only as a side number, which goal.md and the epic forbid ("a scene can never pass on CPU time alone").
**Chosen:** (a). It needs no change to `BenchmarkScenario`, the report or the baseline format, a mod declares
a rendering scene exactly as it declares a simulation one, and the number judged against the budget is the one
the epic defines. T5's decision record states how the frame's end is taken and T8 proves the reported time is
not CPU time.
**To change it later:** The scenario and its baseline; the baselines recorded under this shape would be
re-recorded, which is the owner's call.

## Q1 (T3, 2026-12-10): A memory check elsewhere in the engine fails on about 1 random input in 100,000
**Decision:** Should reading saved data use a little more memory than its check allows, or be made leaner?
**Why it matters:** The automated check on every push is red because of it, so this work cannot show a clean
run on all three systems until it is settled, even though nothing here caused it.
**Choices:**
- **Make reading leaner** (recommended): find the 32 bytes and remove them, so the check stays as strict as
  it is. Costs a little work in the part of the engine that reads saved data, which no current work touches.
- **Allow the extra memory**: raise the check's allowance by a few per cent. Takes minutes, and the engine
  then promises a little less about how lean reading is.
- **Leave it and judge this work on the other two systems**: nothing to do now, but every push stays red and
  a real problem could hide behind it later.
**Recommendation:** The amount is tiny and the check has held since it was written, so it is likelier a real
leak of a few bytes on an odd input than a check that was always too strict. Finding it keeps the promise.
**Question:** `Economicon.Core.Tests.ByteFormatFuzzTests.Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory(Record)`
fails on the `check (windows-latest)` job: "Reading Record from 210 bytes allocated 4960 B, over its bound of
4936 B". Is the bound (`4 * 1024 + 4 bytes per input byte`, `tests/Economicon.Core.Tests/ByteFormatFuzzTests.cs:31-32`)
raised, or is the reader's allocation on that input brought under it?
**Context:** It is **not this goal's**: `git diff origin/main -- src/Economicon.Core tests/Economicon.Core.Tests
src/Economicon.Sim tests/Economicon.Sim.Tests` is empty, so the code and the test are `main`'s own. It
**reproduces here**: `CsCheck_Seed=6naibuTJYF3p dotnet test tests/Economicon.Core.Tests --filter
"FullyQualifiedName~Read_OfManyRandomAndDamagedBytes"` gives 1 failed, 18 passed, "allocated 4968 B, over its
bound of 4936 B" (the Windows runner saw 4960 B on the same shape of input). The test is
`[Category("Slow")]` and draws 100,000 random inputs a run, so a seed that reaches such an input makes it red
and the next seed may not: 21,975 of its cases were skipped and this one was found with 0 shrinks. It is the
job's nested "Check (full), with main's gate" step that goes red, which then fails `compare-trails` (that job
waits for Windows's trail file). The same job also reported
`Economicon.Sim.Tests.WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`
(Expected 0, was -240), which does **not** reproduce here (1 passed) and matches the loaded-runner flake
recorded at T2. `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` are green on this branch
(run 48661862530), so the sprite work of this goal draws right on Direct3D 12, Vulkan and Metal.
**Options:** (a) Fix the allocation: find what the `Record` reader allocates past the bound for an input of
this shape (the seed above reproduces it in 6 s) and remove it; the bound is untouched, which is what the
no-loosening rule wants. (b) Raise `BytesAllocatedWhateverTheInput` or `BytesAllocatedPerInputByte`: a
loosened budget, which is the owner's call and the reason this is parked rather than decided. (c) Leave it:
every push on every branch stays red at random, and this goal's *Gates* item ("CI on the goal branch is green:
the three OS jobs and the NativeAOT job") cannot be met as written.
**Answer:** (a), by the owner on 2026-12-14. Make reading leaner: find what the `Record` reader allocates past the bound on that input and remove it. The bound stays as it is. Done as a separate fix on main, since this goal has merged.

## A3 (T6, 2026-12-10): A picture carries one whole number that says what is drawn over what
**Question:** Sprites in a pass are drawn in sort-key order. How wide is that key, and what does a sprite
whose key is the same as another's do?
**Options:** (a) One 32-bit whole number per sprite, ties drawn in the order they were given: about two
billion layers, and the frame's sort takes 0.76 ms at 100,000 sprites on this PC. (b) A 64-bit number: the
same promise with room to pack a layer and a world height into one key, but the sort takes 1.64 ms at 100,000
sprites, because it is sorted one byte at a time and there are twice as many bytes. (c) A pair of numbers
(a layer and a depth) sorted one after the other: the same cost as (b) and a wider public type.
**Chosen:** (a). Measured in this session (the record in progress.md): 32 bits cost 0.76 ms a frame against
1.64 ms for 64, and 0.88 ms of the frame's 3 ms budget is worth having back. Two billion keys is more than a
game needs for layers and depth within a pass, and a game that wants two numbers packs them into one key
itself. A sprite that sets no key gets 0, so sprites with no key keep the order they were given.
**To change it later:** The key's type on the public sprite value, four more counting passes in the sort, and
the games and mods that already build keys. Nothing else: the sort and the batching read the key through one
method.

## A4 (T7, 2026-12-10): A picture's own memory stays the game's until the picture is on the card
**Question:** The thread that copies a texture's pixels is not the thread that asked for the texture, so the
renderer cannot take the pixels as a `ReadOnlySpan<byte>` (a span cannot outlive the call). What does
`IRenderer.CreateTexture` take instead, and who owns the pixels until the upload is done?
**Options:** (a) `ReadOnlyMemory<byte>`, with the caller promising to leave it unchanged until
`Texture.IsReady`: no copy of its own, so a 64 MB texture costs 64 MB once, and a caller may hand over a
slice of a bigger buffer, which is what `m4-pack-art` will decode into. (b) `ReadOnlySpan<byte>` with the
renderer copying it into a buffer of its own first: the caller is free at once, but the copy is on the
calling thread, which for a 64 MB texture is the 20 ms hitch design section 4.2 forbids, and the engine
holds the bytes twice. (c) A `byte[]` the renderer takes ownership of: no slices, and a caller that pooled
its buffers cannot reuse them.
**Chosen:** (a). The copy belongs on the upload thread, which is the whole point of the task, and the
engine never holds a texture's pixels twice. `Texture` lets the memory go as soon as the last row is on the
GPU, so a texture that is ready holds nothing of the caller's alive.
**To change it later:** the signature on `IRenderer` and `Renderer`, the declared public API entry, and
every caller (the smoke program, the test fixtures, and later the pack-art loader and `TestMod.Presentation`).
The upload thread itself does not change.

## A5 (T8, 2026-12-11): The picture test is measured on its own, apart from the engine's other speed tests
**Question:** `econ bench` runs a suite as a whole. The sprites-load scene needs a GPU and draws a thousand
frames of 2,560 by 1,440; every other scenario the engine brings is a simulation tick on the processor alone,
and three automated paths run the whole engine suite (the gate's own full-suite test, the Quality tests' two
real `econ bench engine` processes, and the nightly A/B job on a GPU-less hosted runner). Does the scene go
into the `engine` suite, or into a suite of its own?
**Options:** (a) **A suite of its own, `engine-render`.** `econ bench` runs the scenarios whose pack is the
suite asked for, so `econ bench engine` is untouched - no GPU, same seconds, nightly unaffected - and
`econ bench engine-render` runs the scene. goal.md's *How the owner will check it* already allows this: it
says `bench <suite>` and "the summary names the suite". (b) **In the `engine` suite**, which T8's acceptance
wording asks for. Then every pass of the engine suite needs a GPU driver and a thousand 2,560 by 1,440
frames: on a hosted runner's software rasterizer that is hours, three times over in CI, and the nightly job
(no GPU driver installed) would exit 3 on every run. (c) **In the `engine` suite, with each of those three
paths changed to run something else.** Each would need its own exception, and a fourth path added later would
be red before anyone noticed.
**Chosen:** (a). It is one line of difference to the owner's own command and it keeps the simulation suite
exactly as fast and as portable as it was, where (b) makes every CI gate depend on a GPU for a scene none of
them judges. A mod declares a rendering suite of its own the same way, through the same `pack:name`.
**To change it later:** the scenario's name and the suite name in the test that pins it; the baseline stored
under the old name would be re-recorded, which is the owner's call.

## A6 (T8, 2026-12-11): A frame's report reaches the measuring tool's output as an object, not as text
**Question:** `econ bench --json` has to carry the last frame's report (goal.md, *Zero allocation and
benchmark*). A scenario already says what its pass `Produced`, as text. Does the frame report go in there?
**Options:** (a) **A field of its own, `lastTick`, nested as the object it is.** `BenchmarkScenario` gains
`LastTickJson`, read once after the pass, and the report carries the parsed object, so every field comes back
as the number or string it is and a reader can take `frameTimeMilliseconds` without unescaping a string
first. The text report prints the same one line. (b) **In `Produced`.** No new field, but the object arrives
as an escaped string inside the JSON, so anything reading the report has to parse a string out of the object
it already parsed; and `produced` then means two different things depending on the scenario. (c) **As
`Counts`**, one number per field. The times are not whole numbers and the passes are a list, so the shape
would not fit without inventing names for each pass's fields.
**Chosen:** (a). The frame report is an object and reaches a reader as one; `Produced` keeps its one meaning
(a line of text that says which ticks really ran). It is also how `systems` and `storeHashes` already reach
the report.
**To change it later:** one field on `BenchmarkScenario`, one on the verb's scenario report, and whatever
reads `lastTick` out of the JSON.

## Q2 (T8, 2026-12-11): The hundred thousand moving pictures take a little longer than the guess allowed
**Decision:** Should the picture test keep its guessed speed target, get lighter, or take the measured time?
**Why it matters:** It is the speed promise for the heaviest scene the engine draws. The limits that decide
whether play feels smooth are met with room; only the typical-frame figure, guessed before anything was
measured, is missed.
**Choices:**
- **Take the measured time** (recommended): the typical frame becomes 4 milliseconds instead of 3. Play stays
  smooth: the worst frame measured is still well inside the limit that matters.
- **Make the scene lighter**: halve the pictures' size on screen, which measured faster. The figure holds, but
  the test then proves less about a heavy scene.
- **Keep the figure and keep working at it**: nothing is promised until it is met, and the rest of the drawing
  work waits on a number that may need a different approach to reach.
**Recommendation:** The two limits that decide whether a game feels smooth are met with room to spare, and the
figure that is missed was a guess written down before anything had been measured.
**Question:** `engine-render:sprites-load` measures a median of 3.65 to 3.80 ms on the owner's PC in Release
against goal.md *Performance*'s **provisional** median budget of 3 ms, while the 99th percentile (4.66 to
5.05 ms against 6.9) and the maximum (5.09 to 5.48 ms against 13.9) are met with room, at 0 hitches and 0
bytes per frame. Is the provisional median loosened (to 4 ms), is the scene's shape lightened within the same
budget, or does the work go on against 3 ms?
**Context:** The scene is T1's chosen shape, unchanged: 100,000 sprites of 32 by 32 pixels over 8 textures of
256 by 256, every sprite moving every frame, 102,400,000 covered pixels a frame (27.8x the target's own), on
a 2,560 by 1,440 offscreen target (progress.md, T1, *the `sprites-load` scene's shape*). The 6.9 ms and
13.9 ms figures are design section 9's own frame targets and are **not** provisional (goal.md, *Decisions
already made*); the 3 ms median is the provisional one, and T1 noted it was set "without a measurement" of
this loop. Where the frame goes, measured through the public render API with a throwaway under the git-ignored
`tmp/t8/phases` (minimums over 300 frames, so the fastest frame is the one least disturbed by the owner's own
programs): moving every sprite 0.11 ms, `BeginFrame` 0.00, the 100,000 `DrawSprite` calls 0.93, the rest of
`EndFrame` up to the submit 0.60 - 1.54 ms of CPU - and a frame minimum of 2.89 ms, so about 1.35 ms is the
GPU's own work after the submit. T8 cut 0.9 ms of CPU out of that figure first (progress.md, T8: texel
reciprocals, and sorting by keys of their own rather than by chasing records), from 2.44 ms to 1.54; a third
attempt, skipping the GPU render pass of a pass with nothing to draw, measured nothing and was reverted.
What is left on the CPU is 100,000 public-API validations and one 40-byte record a sprite, and the GPU's
1.35 ms is the fill of 102.4 million pixels: neither has another 0.7 ms in it that this session could find.
The PC is the owner's own and in use (a game, Steam, a QEMU virtual machine, Chrome, agents) and the agent job
confines a run to half its processors; the figures above are the quietest of eleven runs, taken with the GPU's
3D engines reading 0 %. Busier runs measured medians of 5.3 to 22.7 ms, which is the PC and not the scheme.
**Options:** (a) **Loosen the provisional median to 4 ms** (the owner's call: a budget is never loosened by an
agent). 1.3x the measured median, which leaves room for the busy PC the owner games on, and still a quarter
of design section 9's 13.9 ms ceiling. Nothing in the engine changes; the baseline is recorded and T8 closes.
(b) **Lighten the scene to T1's option (b)**, 16-pixel sprites: 25.6 million covered pixels instead of
102.4 million, measured at a median of 0.854 ms in T1's spike. The 3 ms median then holds with room, but T1
rejected that shape because "it leaves the frame so short that the machine's own noise is most of what the
99th percentile shows", and a budget that passes by being small is what T1 chose the heavy shape to avoid.
(c) **Keep 3 ms and keep working.** The two measured levers are gone; what is left is a different sprite
scheme (T1 measured three and chose this one) or fewer validations on the public path, neither of which looks
like 0.7 ms. T8 stays blocked meanwhile and no baseline is recorded for the scene.
**Answer:** _(owner)_

**Answer:** Take the measured time (the recommended choice). Owner, 2026-12-11: the provisional median for the sprites scene becomes 4 ms; the 99th percentile (6.9 ms) and maximum (13.9 ms) stay as they are, and the scene's shape is unchanged. Record the first baseline for this PC against the 4 ms median.

## A7 (T9, 2026-12-11): The pretend mod's drawing is checked by a test suite of its own
**Question:** Where does the test that reads the presentation mod's pixels back live?
**Options:** (a) A test project of its own, `tests/TestMod.Presentation.Tests`, as every other project in the
repo has. It is one more project in the solution and one more name in the macOS gate's filter, because it
creates a GPU device and that runner gives one only to a program's main thread. (b) In
`tests/Economicon.Render.Tests`, where the renderer's own pixel tests are. That project is held by
`PresentationArchitectureTests.ProjectReferences_ReachedFromATestProject_IncludeWhatItsProjectReferencesInTurn`
to reaching exactly `Economicon.Platform`, `Economicon.Render`, `Economicon.Core` and `Economicon.Testing`, so
a reference to the mod would have to loosen that test - which is the test proving the engine's own render
tests pull in nothing of a mod's. (c) In `tests/Economicon.Quality.Tests`, which already holds the reference
rules and now references the mod. It runs on the macOS gate, where no test can hold a GPU device, so a pixel
test there could not run on all three systems.
**Chosen: (a).** It is the repo's own layout rule (one test project per source project) and the only option
that keeps the engine's render tests provably free of the mod and keeps the pixel test running on every
system that has a GPU. The cost is two lines of bookkeeping: the project in `Economicon.slnx` and its name in
`GateSolutionTests.TestsThatNeedAGpuDevice` beside the four rendering test projects already there.
**To change it later:** moving the tests into another project, and loosening or re-stating the reference test
that option (b) would break. Nothing in the mod or the engine would change.

## Q3 (T9, 2026-12-11): The check on one system keeps failing on work from elsewhere
**Decision:** Should this work stop to steady that system's check, or carry on while it is fixed elsewhere?
**Why it matters:** Everything this work added is proved on all three systems, but the one check that must be
green before you see it keeps tripping over older faults, so the work cannot be handed over as finished.
**Choices:**
- **Fix them in their own piece of work** (recommended): this work carries on and reaches you as soon as the
  picture goes on screen; the check is steadied separately, and nothing here waits on it.
- **Fix them inside this work**: two older faults, in parts of the engine this work never touches, get fixed
  here. It adds time and widens what this work was approved to cover.
- **Hand it over with that one check red**: you see the work sooner, but one of the three systems stays red,
  so a real fault could hide behind the noise later.
**Recommendation:** Neither fault has anything to do with drawing and both are in older parts of the engine;
fixing them here would widen this work, and neither can be tried out on the machine where they happen.
**Question:** `check (windows-latest)` has failed three runs in a row on three different things. One was this
goal's and is fixed here. The other two are `main`'s own code, which this branch does not touch
(`git diff --stat origin/main...HEAD` is empty for both files). Does this goal fix them, or does the *Gates*
item wait on work of its own?
**Context:** The three runs, each with `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` green,
so the drawing this goal built works on Direct3D 12, Vulkan and Metal:
- [48690775665](https://github.com/tgg12321/economicon/actions/runs/48690775665) (`1a3cc40`):
  `Economicon.Render.Tests.FrameReportTests.EndFrame_WhenTheFrameBeforeItWasLongAgo_CountsTheWholeIntervalBetweenThemAsTheFrameTime`,
  **this goal's own test**, asserting an undelayed frame finishes inside 30 ms on a runner where a frame takes
  15 to 59 ms. Fixed here (progress.md, T9): the idle is 250 ms and the test is slow-tier. It passed in the
  third run.
- [48693721480](https://github.com/tgg12321/economicon/actions/runs/48693721480) (`009e686`): the same test,
  first fix not yet enough. Also fixed.
- [48696891125](https://github.com/tgg12321/economicon/actions/runs/48696891125) (`48a27e7`):
  `Economicon.Quality.Tests.BaseBuildCacheTests.Of_ACommit_LeavesNothingInTheWorktreeItRanIn`. `git worktree
  remove --force` exited 255 with "error: failed to delete '...': Invalid argument", and the teardown then hit
  "The process cannot access the file 'Economicon.Cli.sourcelink.json' because it is being used by another
  process". A build's own file handles are still open when `BaseBuildCache.Remove`
  (`src/Economicon.Cli/BaseBuildCache.cs:186-203`) asks git to delete the worktree. `main`'s code, from
  `bench-ab`; this branch changes neither that file nor its test.
- Earlier in this goal, run 48661862530 failed on
  `Economicon.Core.Tests.ByteFormatFuzzTests.Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory`,
  which is questions.md Q1 and also `main`'s own code.
- [48699837530](https://github.com/tgg12321/economicon/actions/runs/48699837530) (`50c8901`, pushed after this
  question was written):
  `Economicon.Quality.Tests.GameOutsideTheSolutionTests.ReleaseBuild_WithTheEngineRootGivenFromOutside_ShipsTheEngineBesideTheGame`
  timed out - `dotnet build ... -c Release` of a scratch game solution "was stopped after 00:01:00". Also
  `main`'s own test, also untouched by this branch, and a fourth different thing in four runs. That run's
  `tests (all)` took 846.9 s on Windows against 534.6 s in the run before it, so that runner's own speed
  varies by a factor approaching two, and a 60 s build timeout on it is thin.

So four runs have failed on four different things, three of them `main`'s own code and none of them drawing;
a fifth (the sim allocation reading -240 under load, seen at T2, T4 and once locally in this session) has
appeared on that runner before. The pattern is not one fault but a job whose slow tier is tuned tighter than
that runner's speed varies.
**Options:** (a) **Fix them as work of their own** (recommended). This goal's *Gates* item then waits on that
work rather than on the owner, and T10 already waits on `m4-platform-input` reaching `main`, so the goal
cannot finish before then anyway: nothing is lost by the wait. The fixes are small in shape - retry the
worktree removal the way `FolderRemoval.Delete` already waits out a held folder for the quality tests, give
the scratch-game build a timeout matched to the runner, and Q1's 32 bytes - but none of them can be
reproduced on this PC (they are that runner's timing, and Q1's needs a seed that reaches one input in
100,000), so none can be proved here. A piece of work that owns the Windows job can also measure what the
slow tier costs there and decide what belongs in it, which is the real question behind all four. (b) **Fix
them in this goal.** It is three more tasks in parts of the engine (the base-build cache, the game-outside
build, the byte reader) that this goal has no other business in, and the proof would be "CI went green once",
which a flaky job can give without any fault being gone. (c) **Leave the Windows job red** and judge the goal
on the other two systems and the ahead-of-time job. The *Gates* item as written is then not met, and a real
Windows-only fault in later drawing work would be invisible behind the noise.
**Answer:** _(owner)_

**Answer:** Fix them in their own piece of work (the recommended choice), orchestrator for the owner, 2026-12-11. Main now has the flaky-test fixes (`af59140`: the failed-tick allocation test and lighter fixture builds) and runs the quality tests on their own after the rest (`d9b99b6`). Merge `origin/main` and retry the gate; a Windows failure that is still `main`'s own code gets fixed on a side branch, not in this goal.

## A8 (T10, 2026-12-12): The on-screen check asks for the system's own screen, not the one a build server pretends with
**Question:** A frame can only be put on screen through a window the display itself owns. The engine's App
defaults its video driver to `cocoa,offscreen` so that work with no display still runs (`src/Economicon.Platform/App.cs:155-200`).
Which driver does the window-target test ask for?
**Options:** (a) The default. Measured on the owner's PC, `SDL_ClaimWindowForGPUDevice` then fails with an
empty SDL error on the Direct3D 12 backend and again with `SDL_GPU_DRIVER=vulkan`, so neither test can run at
all: the video driver is what decides it, not the GPU backend. (b) The system's own driver, which SDL lists
first and `App`'s own documentation names as what "a window a person is to look at needs". Two shapes of it:
(b) every driver SDL lists for the machine except `offscreen` and `dummy`, handed over as SDL's own
comma-separated list so SDL starts the first of them that works - `windows` on the owner's PC, `wayland,x11`
on the Linux build machine. (c) only the first driver SDL lists,
`new App(videoDriver: SDL_GetVideoDriver(0))`: what this assumption first chose, and wrong on the Linux build
machine, where the first is `wayland`, no compositor is running, and SDL's video subsystem would not start at
all (run 48972648050, "SDL could not start its video subsystem: wayland not available").
**Chosen:** (b). The test is the on-screen check; a driver that puts nothing on a screen cannot be the one it
asks for, and asking for it by name is how `m4-platform-input`'s visible-window test already describes the
owner's run. On the owner's PC that is `windows` with the `direct3d12` backend and all three tests pass with
no environment variable set by hand. Leaving `offscreen` and `dummy` out of the list matters: in it, a machine
with no display would quietly fall through to a window that is nowhere, and the failure would then look like a
window refused a swapchain instead of a machine with no display. Nothing is skipped or loosened: where a
runner has no display at all the fixture fails loudly and prints the drivers it asked for.
**To change it later:** one line in the fixture.
