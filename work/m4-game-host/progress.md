# Progress

## 2026-12-21 UTC - Planned 8 tasks

Base f8196d49 includes all start dependencies, including m4-frame-pacing.
The previous full engine gate on equivalent code was GREEN in 872.6 s
(work/m4-frame-pacing/progress.md, 3ad19e0e). Mesh PR 61 is independent
and not merged. Keep registration and suite tests compatible if it lands.
The published reader in Sim and the session builder shown in OnePlayerSession
remain the boundaries. ActionCommands already accepts a submission delegate.
Use renderer submission and completion IDs separately. Resolve SDL ownership
before window work, then isolate session mutation before adding subscriptions,
pause and player orders. The benchmark must time the real response completion.
Use the agent job and small GPU tests. No baseline replacement is planned.

### Decision: Who owns a frame? (T1, 2026-12-21)
**Options:** On Windows and Linux SDL treats the video initializer as main. A dedicated video thread there would still have to own every window, pump and present, and cannot serve macOS where entry is main. A portable alternative is main-thread video plus a worker acquiring and submitting separate offscreen command buffers. That needs another bounded picture handoff and synchronization before main can present. Both arrangements can use fixed storage and AOT, but the second adds latency risk. App.RequireOwningThread guards Window and EventPump, WindowTarget.Present acquires on EndFrame and Renderer submits that same command buffer with a fence. Its watcher already overlaps completion.
**Sources:** SDL3 [main](https://wiki.libsdl.org/SDL3/SDL_IsMainThread), [init](https://wiki.libsdl.org/SDL3/SDL_Init), [window](https://wiki.libsdl.org/SDL3/SDL_CreateWindow), [poll](https://wiki.libsdl.org/SDL3/SDL_PollEvent), [acquire](https://wiki.libsdl.org/SDL3/SDL_WaitAndAcquireGPUSwapchainTexture), [submit](https://wiki.libsdl.org/SDL3/SDL_SubmitGPUCommandBufferAndAcquireFence), [release](https://wiki.libsdl.org/SDL3/SDL_ReleaseWindowFromGPUDevice), [quit](https://wiki.libsdl.org/SDL3/SDL_Quit). Checked App.cs, EventPump.cs, Window.cs, Renderer.cs and WindowTarget.cs.
**Chosen:** Windows, Linux and macOS all use entry main for App setup, window, pump, command acquisition, drawing, swapchain acquisition, submission and presentation. No extra copy or queue per frame. The dedicated sim thread owns session mutation and its own workers (T3). Main joins it before disposing the renderer (drains submissions and joins its watcher), targets, window and App. GPU tests on macOS use an executable entry point.

## 2026-12-21 T1 - Host lifetime
GameHost owns the App, pump, renderer, target and optional window. The caller supplies renderer capacities and owns the log. Chose a nullable title over two constructors to keep both targets on one setup and frame path. MSBuild reports IsAotCompatible=true. Solution and Host test wiring build both projects. CLI references Host for type metadata, Quality.Tests loads it for presentation checks, RenderSmoke exercises it on entry main.

Red evidence - parsed info found 0 matching items for Host. HostOwnsTheOnlyAppUntilDisposedOnItsThread and FailedTargetSetupReleasesApp expected exceptions and got null. RenderSmoke rejected --host, then the default offscreen driver failed to claim a swapchain. Windowed runs now request the system display. The second App in each ownership test needs only video, avoiding a second GPU startup. No time limit changed. Final fast gate GREEN in 50.5s, including WithoutSdlTests, InfoCommandTests, presentation checks and both lifetime tests. Inspected econ info --json (Host tier null, presentation true).

Windows RTX 3090 Direct3D 12, dotnet run -c Release --project src/Economicon.RenderSmoke -- --host --visible. Observed via window logs and GPU readback: blue 320x180 for 45 frames, resize on frame 46, green 640x360 for 45 frames, zero wrong pixels at both checks, start and stop thread 2, clean exit. Hidden --host also passed all 57,600 pixels. Repeated on Debug under the agent job after a concurrent gate prevented joining the job for one Release invocation. Linux and Mac evidence follows on CI.

Review notes
- InfoCommandTests.cs adds Host to exact JSON and parsed assertions. The guard matched the JSON text, no skip or retry.
- macos-gate.slnf includes Host. GateSolutionTests lists its GPU tests beside the others requiring entry main on Mac.
- ci.yml runs hidden --host on all three systems through the existing main-thread executable.
- PublicAPI.Shipped.txt establishes the empty shipped contract.
- PublicAPI.Unshipped.txt pins GameHost construction, lifetime, resize, submission and pixel access.

## 2026-12-21 T1 baseline repair before T2
FailedTargetSetupReleasesApp took 4.3 s then 4.2 s under the fast gate, 392 ms alone. As in OffscreenTargetTests, run cold GPU setup once in the fixture. The invalid target still has to throw and the next App must start. No time limit or test category changed. Both lifetime tests passed alone (4 ms and 362 ms). Inspected hidden RenderSmoke --host on Direct3D 12, 320 by 180, start and stop on thread 2. One gate then reported the unrelated ReadTheSave_WithNothingDrivingTheLoad_ReadsNothingOfItsOwnAccord at 3.0 s. Final fast check GREEN in 34.7s. No new review notes. T2 remains next.

### Decision: When does a view own input? (T2, 2026-12-21)
**Options:** Let each view poll as it draws, which would clear press edges for later views and let a mid-draw event change a picture. Or pump once before resolving the game's bindings, then pass a stack-only ViewFrame to each callback. The latter preserves input for the picture without making copies. Changing registrations mid-iteration would require deferral or a snapshot.
**Sources:** EventPump.NextFrame calls InputState.BeginFrame, which clears presses and retains held keys. InputBindings.Resolve updates actions in place. Renderer.EndFrame consumes the active command buffer. RenderSmoke --host exercised both sides of the boundary with 14 pixel comparisons, zero wrong pixels. Allocation.Measure saw zero bytes over 32 warmed offscreen frames.
**Chosen:** One pump and resolve on main, then views in registration order. Callers own views and resources and open or close only between frames. Throwing ends and submits even a partial frame before propagating the failure. The next picture remains usable.

## 2026-12-21 T2 - Views and immediate input
GameHost shares the frame path across targets. InjectedInput can now use the process queue without a window. Chose to embed FrameReport.ToJson in the host report so submission and completion keep the renderer's exact meanings. The publication tick is null until T4 adds per-view publications. Binding-to-order tests come in T6 and actual response GPU latency in T7.

Red evidence: ViewsSeeOnePumpAndRecoverAfterFailure expected 1 and saw 0. InputReportTracksTheResponseAndNeverRepeatsHeldPresses expected pumped frame 1 and saw null. FirstDrawFailureStillReportsItsSubmission expected a JSON object and saw null. All now pass. Fast gate GREEN in 66.2s. The allocation test includes injection, the pump, resolution, a callback, report updates and GPU submission. JSON serialization stays outside measurement.

Inspected dotnet run --project src/Economicon.RenderSmoke -- --host on Windows with Direct3D 12, RTX 3090. The hidden window showed red for Space, green for left click and black on release. Readback matched all 57,600 pixels on each of 14 input pictures, including held frames and events queued during drawing. The same entry-main smoke runs on CI including macOS.

Review notes
- Host/PublicAPI.Unshipped.txt declares registration, borrowed frame data, injection, bindings and report access.
- Platform/PublicAPI.Unshipped.txt declares windowless injection and the existing keyboard/mouse press sets' combined state.

### Decision: Who runs a session and how do orders cross? (T3, 2026-12-21)
**Options:** A locked session could hold the frame inside a slow tick. Giving Host a direct Session reference would break PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState. Instead the game binds one session at startup and passes methods to the driver. A bounded request queue alone could still lose results when the frame falls behind. Keeping each slot through acknowledgement costs one slot per unread result but requires no second queue or wait.
**Sources:** PumpAndDrawDuringWaitAndTick drew four frames at a missing turn and four inside a held tick. OrderSurvivesHeldTickAndReturnsSessionTarget copied two bytes, refused a second order at capacity one and got target 2 for slot 1. FramesAlongsidePool in Release ran a 65,536 element chunk job per tick beside 256 tiny offscreen submissions on Windows. One, two and four scheduler threads including the driver took 9.83, 9.97 and 9.55 ms for the frames, with 467, 720 and 1237 ticks respectively. This short sample measures overlap, not GPU latency or a universal optimum.
**Chosen:** Four threads for RenderSmoke, caller-selected in games. Startup builds the world with the host scheduler and transfers exclusive mutation to the driver. Frame and driver publish separate counters with volatile writes. Each pass takes a fixed batch. The frame retires targets in order via TryReadTarget. Overflow throws immediately and the driver logs refusal counts outside the frame. Waiting turns poll with an interruptible 1 ms stop wait. Stop finishes the in-flight tick and disposal joins driver then pool before graphics teardown.

## 2026-12-21 T3 - Session driver and bounded orders
Red evidence: PumpAndDrawDuringWaitAndTick expected true for turn 0 and got false. OrderSurvivesHeldTickAndReturnsSessionTarget, FaultStaysVisibleUntilStopAndJobsAreJoined and StopDuringTickFinishesOnlyThatTick expected an exception and got null on overflow, second fault read and post-stop submission. All now pass. The driver tests share the existing GPU fixture after cold startup took 4.6 s versus 628 ms alone. An unrelated CLI help timeout passed unchanged. Fast gate GREEN in 64.6s.

Inspected RenderSmoke --host. Thread 2 owned graphics, thread 9 drove a real loopback session with four scheduler threads, stopping at 279237 ticks. All 15 checks matched all 57,600 pixels. The test probe checks contiguous ticks and disposal of the scheduler. Host cannot call World.Advance under the existing architecture guard.

Review notes
- Host/PublicAPI.Unshipped.txt declares startup with caller-selected pool and order bounds, session callbacks, queue and receipt access, tick, wait and stop.
- RenderSmoke and Host.Tests reference Session to bind the real loopback outside presentation.

Next: T4 can capture publication endpoints during world construction and borrow completed buffers only around Draw. T5 should pace the currently unrestricted driver and process control requests before TryAdvance even while paused, waking on stop or new controls. T6 should drain order receipts in FIFO order and match the handoff bounds to session and transport limits.

### Decision: How long does a frame own the published rows? (T4, 2026-12-21)
**Options:** Holding a take across frames avoids copying, but PublicationHandover.TryTake rejects a second take and Release ends all access. A presentation cache costs one extra row array, two for interpolation, and one copy per new sample. It preserves the last complete state when no new data arrived.
**Sources:** Read World.Publications.cs and PublicationHandover{T}.cs. PublishedViewsKeepIndependentPairsAndExpireAfterDrawing measured 0 managed bytes over 32 warm draws with new samples. PublishedViewsSubscribeOnOwnerWhileSecondTickIsHeld drew 4 frames from tick 0 during tick 1 with 0 waits on both sides.
**Chosen:** Bind World.Subscribe and Unsubscribe in the session builder. The frame owner invokes them at registration and removal as World specifies. Claim each handover once. Host sees only the Core reader interface and releases each successful take in finally after copying, before invoking the view. The draw lease checks owner and frame and expires in finally. Empty means tick -1, empty rows, JSON null. Opt-in views can blend only matching counts one tick apart from the same take. Equal, missing or nonconsecutive ticks use current values. The view supplies the blend fraction. Never derive a pair from frame timing, speed or another view. Report ticks by ID and a common tick only when all agree.

## 2026-12-21 T4 - Drawing from completed publications
PublishedViewsKeepIndependentPairsAndExpireAfterDrawing first saw (-1,-1,-1,-1) instead of (0,10,0,10). It now shows ticks 2 and 0 independently, blends 11 and 12 to 11.5, falls back to 15 on a gap, expires after a throwing draw and continues with zero warm bytes. PublishedViewsSubscribeOnOwnerWhileSecondTickIsHeld initially saw -1 instead of 0. With the real endpoints connected, inspected JSON for host frame 4, publication 0, submission 4 and completion 3. The log contains both opened and closed messages and the writer copied once despite the session reaching at least four ticks. RenderSmoke --host exited 0 and logged shutdown at tick 297324. Fast gate GREEN in 64.6s.

Review notes
- Core/PublicAPI.Unshipped.txt declares the reader-only buffer contract so Host stays isolated from Sim.
- Host/PublicAPI.Unshipped.txt declares the generic view overload and checked draw lease.

T6 can register the floor handover directly, binding FloorView.Subscribe and the world removal callback during session construction.

### Decision: How to schedule rate changes without advancing a paused session (T5, 2026-12-21)
**Options:** Scheduling through a future gameplay turn would strand resume while paused. A separate bounded FIFO at the current pre-advance boundary can wake the driver without gameplay. Keeping elapsed debt gave 2 ticks instead of 1 after a 500 ms held step. Restarting the interval gave 1 and then 2 after another 50 ms.
**Sources:** Read SimulationDriver.Run and tested the overrun policies in SpeedAfterOverrunHasNoBacklog. Inspected the JSON log for SpeedControlsAtSlowTickBoundary with 40, 0 and 10 applied in order at tick 1. Four pictures submitted while paused.
**Chosen:** The frame reserves controls and receipts separately from orders at the same capacity. The driver submits pending orders first, then takes a FIFO snapshot, schedules each command for the next unstarted session tick and applies and logs it there before testing the deadline. A request after the snapshot waits for the next boundary. No turn or paused wait can prevent another boundary. Zero waits for a wake signal, a positive request resumes. Use monotonic TimeProvider timestamps, interruptible waits and 100, 50 (default), 25 ms intervals for three easily tested speeds. Start intervals at actual tick starts, or at completion after overrun. Discard elapsed time on each control. Interpolation continues to use only the T4 publication pair.

## 2026-12-21 T5 - Scheduled speed and pause
The unpaced loop entered the held step before the clock moved and timed out. SpeedControlsAtSlowTickBoundary now proves 49 + 1 ms startup, bounded refusals, pause, resume after 5000 paused ms, and gap versus adjacent interpolation. SpeedPreservesScheduledOrderHashes compares five changing store entries for the same submitted order at 20/1, 10/2 and 40/4 ticks per second/workers. Substituting 20 for 40 gave 0 ticks instead of 1 at 25 ms. All three Speed tests passed. Inspected RenderSmoke --host shutdown on simulation thread 9 at tick 4 and frame thread 2. Fast gate GREEN in 52.9s.

Review note: Host/PublicAPI.Unshipped.txt declares the optional controlled clock, speed queue and scheduled tick receipts. T6/T7 can drain TryReadSpeed and exercise all three rates and zero.

### Decision: Where a press becomes an order (T6, 2026-12-21)
**Options:** Submitting from each view ties orders to open views and could duplicate them. A single call after resolution uses the existing pressed flags once and lets both views draw independently.
**Sources:** Read ActionCommands.SubmitWhatWasPressed and PlaySession.Submit. MappedOrder used two views and a one-slot queue. Two consecutive pictures with the input held produced one receipt. Closing the floor left the effect visible at target + 1.
**Chosen:** Pump, resolve bindings, submit pressed actions in mapping order to QueueOrder for the configured player, then draw. Immediate feedback comes from this pump. Only a taken publication can supply the effect. The driver copies the order to PlaySession.Submit and returns its target through TryReadTarget.

## 2026-12-21 T6 - Bound orders and the mod floor
MappedOrder first failed with "Missing press receipt". The mapped pump passed the fast gate in 54.8s. Before the mod drew, its first red channel was 0 instead of 8. The eight key/click cases now pass at pause, 10, 20 and 40. Checked slot 1, type, payload 61/97 and the wire tick against the receipt. Pause scheduled tick 2, holding tick 1 scheduled tick 3. The immediate green marker at x=0 vanished on hold. The effect at x=1 appeared only with the target publication. After close, the floor received no more rows.

Ran dotnet run --project tests/Economicon.Host.Tests -c Release --no-build on Windows and inspected the frame JSON. Both views showed tick 0 during input. After removal only test:effect remained at tick 4. The same main-thread entry point is wired for Linux and macOS in CI. Their results are pending. Fast gate GREEN in 85.1s.

Review notes
- Host/PublicAPI.Unshipped.txt declares the local player and action mapping surface.
- TestMod.Presentation/PublicAPI.Unshipped.txt declares the floor registration and mod selection mapping.
- TestMod.Presentation references Host for the public view API. Host.Tests references the mod and copies the existing binding pack for the integration test.
- Host.Tests supplies its own entry point and .github/workflows/ci.yml runs it on all three systems so GPU checks run on the program's main thread.
### Decision: Measure the response at its own fence (T7, 2026-12-21)
**Options:** Pipeline two frames and correlate delayed observations, or use one frame in flight and drain every submission in this offscreen benchmark. EndFrame can still show an earlier completion. The one-frame drain sacrifices overlap but uses the existing watcher's timestamp directly and needs no frame history.
**Sources:** Renderer.Frames.cs Watch, Submit, Retire and FramePass.Collect. InputReportTracksTheResponseAndNeverRepeatsHeldPresses used two slots, checked missing latency before the drain and matched the newly completed ID afterward. Compared both Windows drivers below.
**Chosen:** Start the stopwatch before pumping, use the SDL fence watcher's timestamp once the response submission retires, and keep GPU completion intervals for frame statistics. Ordinary NextFrame remains asynchronous. Test the real loopback session by holding Update at tick 1 across all running frames. Pause at the boundary instead. A generated 128-pixel square reads the last publication and turns green on the mapped jump press. Separate rate variants prevent a bad maximum from disappearing into another rate's distribution. Vulkan met the limits on this machine with one frame in flight and no swapchain.

## 2026-12-21 T7 - Input to GPU completion
Red first on missing responseLatencyMilliseconds and missing host scenarios. Releasing and pressing in one pump produced "Missing response" because the action was still held last frame. Release on the frame after each press. HostGpu passed all four Windows slow cases with Allocation.Measure on input, orders, leases, draw and report updates. JSON is serialized after the measured loop. InfoJson_ExitsZero reproduced the hosted missing Host entry, then passed with the exact process output. Fast check GREEN in 63.8s for fence attribution and GREEN in 58.8s after an unchanged retry of Help_AdvertisesOneFormatForEveryWriterTheEngineHas (8.9s when busy).

Release Windows x64, Ryzen 9 9950X3D, RTX 3090, processors 16-31, BelowNormal, 2 workers, 2560x1440 offscreen, 128 warm-up and 1024 measured frames. Enter-AgentJob denied access in some shells. Applied its affinity, priority and build reuse settings directly on fallback and verified the process settings. Run from the worktree in the same processor group.

```powershell
$env:SDL_GPU_DRIVER = 'vulkan'
src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --json --only presentation:host-10 --only presentation:host-20 --only presentation:host-40 --only presentation:host-paused
```

Five fresh processes with --record added only the four new host rows. The command above then exited 0. SDL warns that VK_EXT_headless_surface is unavailable. The offscreen texture path drew one sprite per frame and requires no window surface. All four final reports showed bench:host tick 0 at session tick 1, with pump, response, submission and completion 1155. Each measured 64 responses with 0 hitches, 0 bytes and 0 waits on both sides. Timings in milliseconds. Held duration is the observed lower bound while the system is still inside Update.

| Requested and applied | Held | Median | p99 | Max | Max input | Response ID at max |
|---|---:|---:|---:|---:|---:|---:|
| 10 | 153.0005 | .0618 | .4361 | 1.7687 | .4951 | 195 |
| 20 | 105.2081 | .0588 | .3634 | 1.7237 | .2682 | 163 |
| 40 | 115.9531 | .0604 | .3212 | 2.1283 | .2413 | 147 |
| Pause | n/a | .0632 | .3818 | 1.6507 | .4477 | 387 |

For Direct3D 12 use the same command with $env:SDL_GPU_DRIVER = 'direct3d12' or leave the variable unset as tested here. The default missed the maximum at all rates (14.6139, 19.0422, 14.2092, 17.0785). With no dotnet, testhost or econ processes running before the repeat, maxima were 16.3697, 16.9699, 19.4224 and 16.1108 with 3, 2, 2 and 3 hitches. Worst response was 5.2594. Follow up on Direct3D 12 frame spikes separately. No backend default or budget changed.

Review notes
- Render/PublicAPI.Unshipped.txt exposes the most recently retired fence timestamp.
- Host/PublicAPI.Unshipped.txt declares the measurement drain, response latency and selected backend.
- EconProcessTests keeps exact equality and adds Host as presentation code. The guard matched the word Platform in the expected JSON.
- The presentation suite membership test was renamed to reflect its extended exact list.
- HostGpu is a new Windows slow test for the owner's full-size workload. Portable pixel and input tests remain in place.

## 2026-12-21 T8 shutdown and native verification

ShutdownWhilePaused("close") failed Join(2000), expected true but got false. SDL close now
signals the driver and latches StopRequested just like explicit stop. All three paused cases
(close, stop and draw fault) passed. A failed draw releases its lease and ends the submission.
Dispose joins the driver and disposes its job scheduler before unsubscribing views. Renderer
drains submissions, stops and joins its fence watcher, then releases uploads and textures.
Targets, window and App follow. Reused StopDuringTickFinishesOnlyThatTick,
FaultStaysVisibleUntilStopAndJobsAreJoined, Watcher_DrainsInOrder_AfterSourceRelease and
Recovery_ShutdownReleasesUnsubmittedRowsOnlyAfterTheUploaderStops.

Review note: Host/PublicAPI.Unshipped.txt declares the persistent stop flag for game loops.
No further project or CI wiring needed. RenderSmoke --host now injects a close after testing
keyboard and mouse response. Its existing three-system job runs beside the offscreen smoke
and scheduled mod pixel checks. Native Windows commands:

~~~powershell
dotnet publish src/Economicon.RenderSmoke -c Release -r win-x64 -p:PublishAot=true -p:ILLinkTreatWarningsAsErrors=true -o $env:TEMP/host8aot
& "$env:TEMP/host8aot/Economicon.RenderSmoke.exe" --host
& "$env:TEMP/host8aot/Economicon.RenderSmoke.exe" --host --visible
& "$env:TEMP/host8aot/Economicon.RenderSmoke.exe" --report "$env:TEMP/h8report.json"
~~~

All exited 0. Inspected readbacks and logs. Visible blue 320x180 and resized green 640x360
had zero wrong pixels, close frame 108, simulation thread 8 with four threads stopped at
tick 24 before host thread 1. Hidden closed at frame 19, tick 3. During concurrent checks
job admission was denied for a publish and some checks. Used BelowNormal, CPUs 16-31
and disabled reuse, applying affinity to the already started publish when detected.

Fast GREEN in 71.4s. First full run RED in 948.9s. Scenarios_StartedOneAfterAnother_EachGetSdlFromThePassBeforeThem
expected one text frame but saw zero because starting the host disposed the text pass.
Kept that exact assertion on both live text passes and checked positive submission and matching
completion on each host. Filtered Release test passed. Fast GREEN in 97.6s. Full engine
pwsh -NoProfile -File scripts/check.ps1 -Full GREEN in 887.3s versus 872.6s before (+14.7s).
See T7 above for exact benchmark command, Vulkan results and outstanding Direct3D 12 spikes.

TradeGame ea0ed96 main clean before and after. Set EngineRoot to
C:/Users/Trenton/source/repos/economicon--m4-game-host/ in ../tradegame-game.
dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot -getItem:ProjectReference
confirmed this Core and Analyzers. Packages.props hashes matched.
pwsh -NoProfile -File "$($env:EngineRoot)scripts/check.ps1" -Full GREEN in 10.3s.
pwsh -NoProfile -File scripts/check.ps1 -Full GREEN in 4.6s. Cleared override before engine runs.

Run 50855393938 passed NativeAOT, full-size acceptance and all three multi-peer jobs.
Windows, Linux and macOS full checks including smoke and subsequent hash comparison
still pending at handoff. Verify the latest run after final review.

## Adversary round 1 - 2026-12-21 UTC

FIX FIRST at 6b95cf58. Independent full GREEN in 906.9s. MappedOrder(20,false)
with a left click during a full one-slot queue threw before drawing host frame 6,
leaving submission 5. A paused release and re-press in a single pump had the
expected pixels but no second target receipt on both devices. Mutating the lease
generation test to >= survived all 28 tests until accessing saved.Rows.Length
during the next draw. T9 covers all three. Vulkan stress at 4096 frames and
capacity 320 had maximum 3.2715 ms and zero bytes, waits and hitches.
Direct3D 12 maxima of 17.8797, 18.3028, 19.3074 and 14.9837 ms confirm A7's risk.

## T9 - 2026-12-21 UTC

MappedOrder(20,False) first failed with "Order capacity 1 exhausted".
Chose a nonblocking queue attempt for mapped orders and a per-picture refusal count (A9).
Host/PublicAPI.Unshipped.txt exposes that count so games can react on the frame of refusal.
The host smoke entry point showed one refusal, both views at tick 0, pump, response,
submission and completion 6 and 0.2142 ms pump to completion. Pixel assertions passed.
The accepted Space order applied at tick 3 and a fresh click got a receipt after recovery.

Both MappedOrder(0,...) cases failed with "Missing re-press receipt". Resolve now
recognizes a release and press on one binding ending down unless another stayed down
throughout. Both paused receipts target tick 2 while the session stays at 1.
All eight mapped cases and 11 InputBindingTests passed, including the held alternate key.

PublishedViewsKeepIndependentPairsAndExpireAfterDrawing now reads saved.Rows.Length
during the next draw on the same data. Temporarily changing Active == _generation to >=
failed with "Expected: <System.InvalidOperationException> ... But was: null".
Restored equality. Warmed frame allocation remains zero.
Release host tests 28/28. Fast checks GREEN in 86.3s before changes, then GREEN in
61.8s, GREEN in 76.0s and GREEN in 75.9s. Full and hosted gates pending final review.

## Adversary round 2 - 2026-12-21 UTC

SHIP for all three findings on d8963323. Each probe failed with its fix
reverted or mutated and all nine restored cases passed. Fast gate 51.5s
after a CLI help timeout. Engine full local 917.7s and TradeGame 10.0s.
Windows CI passed. Linux rejected four NotExecuted results for HostGpu
because of Platform("Win"). macOS runner never acquired. T10 follows
the existing CLI GPU project split and preserves main-thread smoke.

## T10 - 2026-12-21 UTC

Ubuntu run 50863479772 reported HostGpu(10, 20, 40 and 0) individually as
NotExecuted. The run cited in the plan, 50858646752, was cancelled.
Moved the four slow cases to the existing CLI rendering project and removed
the Windows attribute. The public suite still runs all 128 warmup and 1,024
measured frames per rate. No filters or smoke steps changed. macOS keeps
its main-thread pixel check because the test runner uses worker threads.

Release HostGpu passed 4/4 locally with zero measured bytes and matching
final pump, response and GPU completion IDs. The main-thread host pixel
check passed and reported both views at tick 0 on response frame 3,
submitted and completed as frame 3. Fast check GREEN in 50.0s under agent limits.
Hosted verification pending.

- 2026-12-21 orchestrator: merged main (meshes) in; combined the five add-add lists (suite scenarios, suite test, Renderer.Frames, two PublicAPI files). SpeedPreservesScheduledOrderHashes runs three full host sessions (3.2 s on a busy PC) so it moves to [Category("Slow")]; it still runs in -Full and CI.

- 2026-12-21 orchestrator note for finish-goal: the owner approved merging with Vulkan as the tested driver. Retitle A7 in questions.md as "Owner review:" and record "approved by the owner 2026-12-21; Direct3D 12 frame-limit fix becomes follow-up goal m4-d3d12-frame-budget before m4-frame-bench". List it in the summary. Input latency proven only in 1-frame-in-flight mode: state that plainly in the summary.

## 2026-12-21 UTC - Finish verification

Engine `pwsh -NoProfile -File scripts/check.ps1 -Full` GREEN in 902.3s on 512d7702
(872.6s on main before the goal, +29.7s). TradeGame ea0ed96 with EngineRoot pointed at
this worktree: `pwsh -NoProfile -File scripts/check.ps1 -Full` GREEN in 8.0s, repo clean
before and after, no file there changed.

CI run 50885889681 on the branch head: check (windows-latest), check (ubuntu-latest),
check (macos-latest), native-aot, full-size-acceptance, compare-trails, multi-peer
(windows-latest) and multi-peer (ubuntu-latest) all success. multi-peer (macos-latest)
cancelled with no log emitted, the same never-acquired macOS runner the round 2 entry
records; run 50855393938 passed all three multi-peer jobs on this branch. `gh run rerun`
is outside the allowed command set, so the re-run goes to the owner. Not a real failure.

Retitled A7 as an owner-review assumption and recorded the owner's 2026-12-21 approval:
merge with Vulkan as the tested driver; the Direct3D 12 frame-limit fix becomes follow-up
goal m4-d3d12-frame-budget, before m4-frame-bench.

Follow-ups for the owner (not tasks, the goal's own use does not reach them):
- Direct3D 12 exceeds the frame limit at every host rate; goal m4-d3d12-frame-budget.
- Input-to-GPU-completion latency is proven only with one frame in flight; correlating a
  response across several outstanding frames needs timestamp history by submission number.

- 2026-12-21 orchestrator: FramesAlongsidePool start-up wait 1 s -> 10 s. It failed on the PR run only inside PublicApiGateTests' nested gate (CI run 50899214933); the wait is liveness, the test asserts thread count and tick bookkeeping, not speed.
