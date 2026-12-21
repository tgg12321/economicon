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

## 2026-12-21 T1 — Host lifetime
GameHost owns the App, pump, renderer, target and optional window. The caller supplies renderer capacities and owns the log. Chose a nullable title over two constructors to keep both targets on one setup and frame path. MSBuild reports IsAotCompatible=true. Solution and Host test wiring build both projects. CLI references Host for type metadata, Quality.Tests loads it for presentation checks, RenderSmoke exercises it on entry main.

Red evidence — parsed info found 0 matching items for Host. HostOwnsTheOnlyAppUntilDisposedOnItsThread and FailedTargetSetupReleasesApp expected exceptions and got null. RenderSmoke rejected --host, then the default offscreen driver failed to claim a swapchain. Windowed runs now request the system display. The second App in each ownership test needs only video, avoiding a second GPU startup. No time limit changed. Final fast gate GREEN in 50.5s, including WithoutSdlTests, InfoCommandTests, presentation checks and both lifetime tests. Inspected econ info --json (Host tier null, presentation true).

Windows RTX 3090 Direct3D 12, dotnet run -c Release --project src/Economicon.RenderSmoke -- --host --visible. Observed via window logs and GPU readback: blue 320x180 for 45 frames, resize on frame 46, green 640x360 for 45 frames, zero wrong pixels at both checks, start and stop thread 2, clean exit. Hidden --host also passed all 57,600 pixels. Repeated on Debug under the agent job after a concurrent gate prevented joining the job for one Release invocation. Linux and Mac evidence follows on CI.

Review notes
- InfoCommandTests.cs adds Host to exact JSON and parsed assertions. The guard matched the JSON text, no skip or retry.
- macos-gate.slnf includes Host. GateSolutionTests lists its GPU tests beside the others requiring entry main on Mac.
- ci.yml runs hidden --host on all three systems through the existing main-thread executable.
- PublicAPI.Shipped.txt establishes the empty shipped contract.
- PublicAPI.Unshipped.txt pins GameHost construction, lifetime, resize, submission and pixel access.

## 2026-12-21 T1 baseline repair before T2
FailedTargetSetupReleasesApp took 4.3 s then 4.2 s under the fast gate, 392 ms alone. As in OffscreenTargetTests, run cold GPU setup once in the fixture. The invalid target still has to throw and the next App must start. No time limit or test category changed. Both lifetime tests passed alone (4 ms and 362 ms). Inspected hidden RenderSmoke --host on Direct3D 12, 320 by 180, start and stop on thread 2. One gate then reported the unrelated ReadTheSave_WithNothingDrivingTheLoad_ReadsNothingOfItsOwnAccord at 3.0 s. Final fast check GREEN in 34.7s. No new review notes. T2 remains next.
