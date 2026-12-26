# Progress

## 2026-12-26 — Planned 7 tasks

Planned from `goal.md` (approved), design section 9, the T10 record in
`work/m4-control-screenshots/progress.md:1571-1700`, and the frame path itself:
`src/Economicon.Render/Renderer.cs:144-190` (BeginFrame), `src/Economicon.Render/Renderer.Frames.cs:104-130`
(the wait that frees a slot in flight), `src/Economicon.Render/WindowTarget.cs:113-131` (Present),
`src/Economicon.Host/GameHost.Frames.cs` (the host frame and how a hitch is judged),
`src/Economicon.Host/CapturedHitches.cs`, `src/Economicon.Host/HostFrameReport.cs`.

**What the code already gives the goal.** The host already captures over-budget frames with their profiler
zones (`CapturedHitches`), already takes the wait for a frame in flight out of what it judges
(`FrameReport.WaitedForAFrameInFlight`), and the sample's development build already arms that capture at
13.9 ms (`samples/SampleScene.Run/WatchedFrames.cs`). So the goal is not a new capture: it is a cause beside
the zones, the engine's own causes removed, and the opening of a window made quiet.

**The one thing already visible in the code, which T1 starts from.** The window's next image is waited for in
`WindowTarget.Present`, which runs inside `Renderer.EndFrame`, and that wait is in the host's `frame:submit`
zone. `CapturedHitches.FrameClosed` subtracts only `WaitedForAFrameInFlight`, so a frame that blocked on the
display reads today as slow engine work. Nothing can be put down to a cause until that wait is timed on its
own, which is why T1 comes first and everything else depends on it.

**Why 7 tasks, not 6 to 8 with a spike.** The risk the goal names is not whether a mechanism can be built but
what the misses actually are, and that can only be answered once a frame's numbers separate the display from
the engine. T1 to T4 build the instrument (one wait timed apart, one judgement, the report and its JSON, the
view named); T5 and T6 are the two fixes the goal asks for; T7 is the settled measurement on the quiet PC.
No task is only a test or only a doc: the allocation test and the `docs/` page sit in the tasks whose
behaviour they prove.

**T7 is blocked from the start**, with the text `goal.md` asks for under *How to work here*: the settled runs
need a visible window on a quiet PC that the orchestrator arranges. Every other task runs against the hidden
window, the tests and short runs taken when the PC has had no input for 10 minutes, so the goal is not
waiting on it.

**Two choices left to the task that makes them, not decided here.** How the frame thread's processor time is
read (no project in `src/` uses `DllImport` or `LibraryImport` today, so a platform call is a real decision
with a real alternative) and whether the one-off opening work is built up front or spread out. Each is the
first acceptance criterion of its task, with the decision record the workflow doc asks for.

**Follow-up noticed while planning, not a task.** `GameHost.CaptureHitchesOver` requires a profiler, so a
shipped build with zones compiled out can still count hitches but captures no zones; the goal's cause does
not need zones, so the cause will be available in a shipped build while the zones are not. T3 records that in
`docs/`.

## 2026-12-26 — T1: the wait for the window's next image, timed apart

`WindowTarget.Present` now times the acquire itself and answers the span; `Renderer` carries it into
`FrameReport.WaitedForTheWindowsNextImage` (zero for a frame with no window), writes it in the frame's JSON as
`waitedForTheWindowsNextImageMilliseconds`, and `CapturedHitches.FrameClosed` takes it out of the frame's own
work beside `WaitedForAFrameInFlight`, so a frame that only blocked on the display is no hitch.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 163.2s` (29 of 40 test projects).
- `WaitedForTheWindowsNextImage_WhenTheWindowHeldTheFrameBack_IsThatBlockAndNotTheFramesOwnWork`: a window
  target whose acquire is held 40 ms reported `waited 40.281 ms for the window's next image, CPU to submit
  47.203 ms` - the span is the block, and it is inside the submission, not over the whole frame.
- `WaitedForTheWindowsNextImage_OnAFrameDrawnIntoAPictureOfItsOwn_IsNoWaitAtAll`: exactly zero where there is
  no display to wait for (fast tier).
- `FrameClosed_WithAFrameThatBlockedOnTheGpuOrTheDisplay_JudgesItsOwnWorkAlone`: five cases, no wall clock
  read - 12 ms of frame with 9 ms of display wait is no hitch against a 4 ms budget, 12 ms with 1 ms of each
  wait still is.
- `EndFrame_FrameAfterFrameWithTheReportReadAndNoJsonAsked_AllocatesNothing` (fast tier, depths 1 to 3) now
  reads both waits every frame: 0 bytes. `PresentSprites_AfterWarmup_AllocatesNothing` (the windowed path,
  depths 1 to 3) is still 0 bytes.

**Looked at, not only tested.** `econ bench presentation --only presentation:frame-load --json` in Release:
the frame JSON reads `"waitedForAFrameInFlightMilliseconds":0,"waitedForTheWindowsNextImageMilliseconds":0`
with `"presentMode":"offscreen"`, so the number is in the CLI's own output and is zero for a run with no
window, beside its 10,240 measured frames on direct3d12 at 2560x1440.

### Decision: where a frame waits for the window's next image, and how that wait is timed (T1, 2026-12-26)
**Options:**
- *The blocking acquire where it is today, timed around the call.* `SDL_WaitAndAcquireGPUSwapchainTexture`
  "Blocks the thread until a swapchain texture is available to be acquired, and then acquires it", fills the
  handle with NULL in cases such as a minimized window ("This is not an error"), and the texture "should only
  be referenced by the command buffer used to acquire it". Two timestamps around the call cost the frame two
  reads of the performance counter and nothing else.
- *Acquire at the frame's start, in `BeginFrame`.* Possible, because `BeginFrame` already holds the command
  buffer the frame submits, so the one-command-buffer rule is kept. But it moves the block in front of the
  frame's uploads and passes, so the CPU work no longer overlaps the display's wait at all, and SDL warns
  "Always remember to acquire your swapchain texture AFTER you've mapped your transfer buffers!" - this engine
  maps transfer buffers for texture and mesh uploads during the frame, which is exactly what that warning is
  about. It also makes the SDL rule "It is an error to call SDL_CancelGPUCommandBuffer() after a swapchain
  texture is acquired" bite on every frame that throws, where today it only bites after the acquire.
- *The non-blocking `SDL_AcquireGPUSwapchainTexture`, paced by the frames in flight.* "If too many frames are
  in flight, this function will fill the swapchain texture handle with NULL and return true... it should be
  considered as an indication to wait", and "In VSYNC present mode (which is the default) this function may
  block on vblank" - so it does not remove the block, it only moves the decision to the engine. SDL's own
  guidance is against it: "If you use this function, it is possible to create a situation where many command
  buffers are allocated while the rendering context waits for the GPU to catch up, which will cause memory
  usage to grow. You should use SDL_WaitAndAcquireGPUSwapchainTexture() unless you know what you are doing
  with timing."

**Sources:** https://wiki.libsdl.org/SDL3/SDL_WaitAndAcquireGPUSwapchainTexture,
https://wiki.libsdl.org/SDL3/SDL_AcquireGPUSwapchainTexture,
https://wiki.libsdl.org/SDL3/SDL_WaitForGPUSwapchain (all opened this session). The measurement above
(40.281 ms held of a 47.203 ms submission) is the experiment that the timing is around the right call.

**Chosen:** the first. The acquire stays where the frame already does it, after the uploads, and the block is
measured with two timestamps around that one call. It is the only option of the three that neither takes
overlap away from the frame nor goes against SDL's own advice, and it is the cheapest to reverse: the two
timestamps do not depend on where the acquire sits, so T5 can still move the acquire if the measurements ask
for it. Moving it is what the other two options cost, and no measurement yet says to.

**Why the wait is not taken out of `CpuTimeToSubmit`.** That number is documented as the span from the start
of `BeginFrame` until the commands were handed over, and other work reads it as that span (the bench pass's
own CPU statistics). The report now carries both numbers, so anything that wants the engine's work alone
subtracts, which is what `CapturedHitches` does. Chosen over redefining `CpuTimeToSubmit`: redefining it would
silently change every stored bench number, and nothing in this goal needs it.

**Notes for review this change added, each with its reason.**
- *test removed or renamed: `FrameClosed_WithAFrameThatBlockedOnAFrameInFlight_JudgesItsOwnWorkAlone`* - the
  same test, renamed to `...BlockedOnTheGpuOrTheDisplay...` and given two more cases, because the behaviour it
  covers is now both waits rather than one. Nothing was removed; it went from 3 cases to 5.
- *`src/Economicon.Render/PublicAPI.Unshipped.txt` changed* - the one line that declares the new public getter
  `FrameReport.WaitedForTheWindowsNextImage`, which is what T1 asks the report to answer.

**Follow-ups noticed, not tasks.**
- A hitch does not yet carry the window wait as a number of its own: `Hitch.WaitedForAFrameInFlight` is the
  only wait it reports, while its `Duration` now has both taken out. T3 names the cause of a late frame in the
  host's report and its JSON, which is where that belongs.
- `Economicon.Cli.FrameEvidence.CpuWork` subtracts only the wait for a frame in flight. Every bench pass draws
  into an offscreen target, so the window wait is always zero there and no number moves; worth folding in if a
  bench scenario ever draws into a window.
- SDL says it is an error to cancel a command buffer after a swapchain texture is acquired, and
  `RecordAndSubmit` cancels in its `catch`. Today the acquire is the last thing before submission, so only a
  failure inside `BlitOnto` could reach that path. T5 looks at the order the engine waits, draws and hands
  over in.
- `Cancel_TheRequestThePressBegan_PublishesNothingAndLetsAnotherPressThrough` (`Economicon.Moments.Tests`)
  failed once in this session's first check while other programs used 76% of this PC, and passes on its own
  and in the green re-run. It presses a second time before asserting the first report's folder is gone, so a
  second press that lands in the same folder would explain it. Nothing to do with this task's files.
