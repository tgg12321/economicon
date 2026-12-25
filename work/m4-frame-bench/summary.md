# Smooth frames under full load

## For the owner
**What changed for you:**
- Every drawn picture is proved smooth while the game works hardest
- One command measures all nine pictures and saves their pictures
- Slow frames report where their time went; nights catch slowdowns

**Before you merge:**
- One question is waiting for you: should the lightest picture be judged against its record?
- The nightly checks stay red until you run the record-taking job once and keep its file
- The combined picture has little spare time, so a browser on the same card can fail it

## Details

### What was built

Nine drawn scenes now run from one acceptance entry point, each at 2560x1440 offscreen for 10,240 measured
frames with the heaviest simulation (100,000 entities, 50 ms heavy ticks every 100 ticks, real background
saves) turning beside it in the same process, and each holding **0 bytes on its frame thread**. The inventory
is the eight the two engine suites register (`frame-load`, `heaviest-world`, `sprites-load`, `art-load`,
`mesh-load`, `mesh-upload`, `text-load`, `text-load-refill`) plus the presentation test mod's own
`testmod:floor-frame`, measured through the same public path a game's mod would use. `frame-load` is new: the
sample's scene drawn together with all three load shapes in one frame. Reports carry the CPU frame
(start-to-submit, host preparation included), the GPU-inclusive completion interval, the wait for a frame in
flight separately, drawing counts, shown ticks, the backend and device, and the slowest frame's own profiler
zones. Baselines have identities per picture setup, the presentation regression rule is declared per scenario,
and a nightly job measures every drawn scene under a looser allowance of its own against the runner's own
record.

**How to see it working:**

- The whole nine-row inventory, judged against the stored records:
  `dotnet testmods/TestMod.Presentation.Bench/bin/Release/net10.0/TestMod.Presentation.Bench.dll bench presentation-acceptance --json`
  (the engine binary's own `econ bench presentation-acceptance` is the eight engine rows).
- A picture of each scene: add `--pictures <folder>`.
- An over-budget frame's zones: `econ bench presentation --only presentation:mesh-load --hitch-over 500 --json`.
- A night's shape, short windows and the looser allowance: `econ bench presentation-acceptance --nightly --json`.
- One scene alone, by its own existing command, e.g. `econ bench presentation --only presentation:frame-load`.

### Review

**Adversary round 1 (2026-12-24, at `ef710384`): FIX FIRST**, two findings, both *Done when* items and so both
tasks: the mod's scene was not in the acceptance inventory (T15), and the three host-driven scenes judged the
GPU wait as CPU work (T14). Both were built and pushed.

**Adversary round 2 (2026-12-25, at `567b03b7`): SHIP**, no findings. Both round 1 findings closed, each
confirmed by reverting the fix in the reviewer's own worktree and watching a committed test go red
(`Scenarios_TheAcceptanceHandedTheModsScene_MeasureTheModsFloorBesideTheHeaviestWorld` and four siblings;
`JudgedFrameWaitTests.MeasuredFrames_WithOneFrameInFlight_CarryTheRenderersWaitOntoTheirEvidence`, one case
per host-driven scene). The round also confirmed no check was weakened, no budget raised and no baseline
rewritten. **No disagreements** with either round.

### Assumptions made (each reversible; reverse any you dislike)

- A1 (T1): reports name the slowest frame of a run, not every frame.
- A2 (T2): reports name the window's first and last shown tick, not every frame's.
- A3 (T3): the measured combined frame composes the base packs; a check covers the mod too.
- A4 (T4): the measured window's font load is a face the readouts do not draw.
- A5 (T4): a refill's frames are counted, not called frames short of the scene.
- A6 (T5): the acceptance run cannot be narrowed to fewer scenes than the whole inventory.
- A7 (T6): frame zones are recorded whenever the bench measures, not behind a build switch.
- A8 (T6): a hitch is demonstrated by lowering what the capture keeps, not by delaying a frame.
- A9 (T7, owner review): the mod's drawn scene is timed on the frame's own CPU time, because the completion
  clock is engine-internal; a mod reaches it when that timing moves into the host.
- A10 (T8, owner review): a speed record is kept per picture setup, written as one line.
- A11 (T9, owner review): the nightly measures every drawn scene, not the host's rate scenes.
- A12 (T9, owner review): a nightly scene is measured over a twentieth of the owner's window.
- A13 (T9): every run of a runner's first record is measured in the one job that takes it.
- A14 (T9): a scene measured over a shorter window than it states is a separate record.
- A15 (T9, owner review): a night may be half over on the middle frame, double on the worst.
- A16 (T13, owner review): a font keeps its answers at four sizes and 8,192 code points.
- A17 (T17): the frame's map of glyph places is made as big as the atlas could ever fill it.
- A18 (T16, owner review): a view may hand the renderer a run of sprites of one texture at once.
- A19 (T18): the engine's own description now says how many processors the run may use.
- A20 (T19): a waiting control is bounded by the simulation's own loop, not by a span of clock.

### Decisions recorded with evidence (progress.md)

- T1: each submission's timing is held in a bounded ring keyed by frame number until its completion is seen.
- T2: the measured window is extended just enough to contain the simulation's own periodic events.
- T2: the heaviest tick reaches 50 ms by waiting, not by spending the frame's cores.
- T3: the combined frame reaches the sample's scene by drawing the scene a game ships, without a second program.
- T3: the three load scenes draw into someone else's frame through a split that keeps their standalone tests.
- T5: one entry point spans two suites by being a suite of its own.
- T5: the heaviest simulation runs beside every scene as a sidecar; `heaviest-world` plays its own.
- T6: a frame's zones survive to its completion in a slot per submission.
- T7: a mod's drawn scene is measured on the frame's own CPU clock, with the GPU-inclusive figure beside it.
- T8: a run's shape enters a baseline's identity as a free line, so a mod reaches the same path.
- T8: the regression rule is switched on by the scenario itself.
- T9: the nightly allows 150 % of the record at the median and 200 % at the 99th percentile.
- T11: the renderer holds a finished frame's fence until its next submission (the software-driver crash).
- T16: the frame's sprite sort got its counting hoisted; the drawing order is paid once, not four times.

### Measurements

- The eight engine records were taken in a quiet window on 2026-12-23 and the mod's on 2026-12-24; none has
  been written over since.
- The acceptance exits 0 on every scene, with the combined picture at 5.6 ms at the worst hundredth of frames
  against a 6.9 ms limit (quiet window 8, three passes; the build before T16's two savings read 6.5 to 6.9).
  T16 made the combined picture about 20 % faster at the median and `sprites-load` and `art-load` about 30 %.
- A nightly acceptance pass of all eight engine scenes on a busy PC completed every scene with 0 bytes on the
  frame thread.
- The combined picture's 99th percentile has roughly 0.2 ms of headroom, so it can miss its budget when
  something else uses the same graphics card.

### Notes for review in the check output (each with its reason)

- `.github/workflows/nightly.yml:20` removes a `nightly-try/**` push trigger: the engine comparison job is
  left out of a trial run on purpose, kept with its test (T9).
- Two "skips or retries a test" lines in `InfoCommandTests.cs` and `EconProcessTests.cs`: neither is a skip;
  the match is the assembly list in the expected output gaining `Economicon.Audio` (from `main`).
- Three "test removed or renamed" lines (`Scenarios_OfThePresentationSuite_IncludeInputMeshesTextAndAllHostRates`,
  `TextLoadRefill_IsHeldToTheSameMaximumAndReportsItsBytes`, `Workflows_RecordNoBaseline`): each was rewritten
  for behaviour this goal changed (the suite's new rows, the refill's byte limit, the recording workflow).
- Four solution filters and `nightly.yml` changed (CI): the new `TestMod.Presentation.Bench` project and the
  nightly's presentation jobs.
- Seven `PublicAPI.Unshipped.txt` files changed: the declared public API of what this goal added.

### Still open

- **Q17 (parked, yours to settle):** should the lightest picture (`presentation-acceptance:heaviest-world`) be
  judged against its own stored record at all? It calls a run slower about one time in seven with nothing
  slower in the engine. The same question applies to the mod's row, which is lighter still.
- **The nightly's runner records.** `benchmarks/runner-baselines.jsonl` does not exist, so every scheduled
  night is red on "baseline missing" until the recording job is run by hand once and its file committed (A13).
- CI has run nothing on this branch since 2026-12-23: the workflow deliberately runs a branch only once it has
  a pull request (owner, 2026-12-22), which this step opens. Its last run, at a commit from the T3 era, failed
  in four jobs; all four were read and fixed (progress.md, "T3 follow-up: the branch's CI").

### Follow-ups (not done here)

- `HeaviestSimulation.Faults()` is cumulative over the suite, so one refused save fails every later scene, and
  the counts in each row are totals since the sidecar started rather than that row's window. Never a false pass.
- `lastTick.measuredFramesAsked` reports the scene's constant even in a short nightly pass, while
  `judged.measuredTicks` holds the right number: two numbers in one report disagree.
- `FrameLoad`'s variant is in the report but not in the baseline shape; harmless while only one variant exists.
- Nothing reports or warns when a screen crosses the glyph boundary of four sizes and 8,192 code points (A16),
  and the four size tables are eager per face (about 456 KiB for 1,400 glyphs).
- `GlyphSupply`'s per-frame ask and `AtlasStatistics.Pending` are capped at 1,024 missing glyphs while
  `TextFrameReport.GlyphsPending` keeps the whole figure: two numbers that used to agree no longer do.
- `App` sets SDL's log output function globally and never restores it, so the hint can only be turned on.
- `widgets-load`, a drawn scene `main` brought in while this goal ran, declares no scenario and so is in no
  suite and no acceptance inventory; it belongs to whichever goal owns that scene.
- `BenchmarkScenario.MeasuredAs` copies every property by hand, so a new property is dropped from acceptance
  rows until someone remembers (one test catches it today).
- A mod's drawn scene cannot be measured on completion intervals until the frame pass, its evidence and its
  hitch capture move into `Economicon.Host` (A9).
- The largest single frame cost left is 16.5 ns a sprite inside `DrawSprite` (about 2.0 ms of a combined
  frame); removing the per-sprite batch store needs a dense texture index the renderer owns.
- `WaitForTheFile`, the screenshot wait, is the last five-second span of clock in `DrivenTicks`; bounding it by
  frames completed would make it load-proof the way T19 made the others.
- The refill's frame budget is the last load-sensitive figure in the frame-load tests; worth measuring in
  rasterizing passes as well as frames.
- `Economicon.Render.Tests` reaches the texture handoff through a new internal `Renderer.Uploads`; nothing else
  uses it.

### The check

`pwsh -NoProfile -File scripts/check.ps1` **GREEN in 913.0 s** at `5a497e30` (build 190.3 s, fast tests
710.7 s, guard scan 11.9 s), with 19 notes for review and no failures; the reviewer's own run at `567b03b7`
was GREEN in 416.3 s. `pwsh -NoProfile -File scripts/check.ps1 -Full` was **GREEN in 915.7 s** with `main`
merged in, which this goal needed because it changed what the graphics card draws.
