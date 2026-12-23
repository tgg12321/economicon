# Progress

## Orchestrator note (2026-12-21): lanes running beside this one
`m4-game-host` is on `main` and in this branch. Three lanes run at once: `m5-table-spike`, `m4-sample` and
`m4-d3d12-frame-budget`. To keep merges clean:
- Put a new bench scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` (or
  `PresentationSuite.<Scenario>.cs`) partial.
- Only append lines to shared lists: the suites' scenario lists, public API files, `baselines.jsonl`,
  `.github/macos-gate.slnf`.
- One lane records baselines at a time. The other lanes share this PC's GPU and cores, so repeat a timing miss
  when they are quieter before believing it, and note what was running.
- `m4-d3d12-frame-budget` owns changes to frame pacing, fences and submission in `Economicon.Platform` and
  `Economicon.Render`. `m4-sample` uses the host as it is and logs a problem there instead of fixing it.

## Planned 7 tasks (2026-12-21)
Seven tasks, ordered so the risky part comes first: the miss is reproduced and attributed (T1, T2) before any
remedy is compared (T3) or made (T4). The *Done when* items map on as:

| Outcome | Tasks |
|---------|-------|
| The miss is reproduced and explained | T1, T2 |
| The engine cause is fixed | T3, T4 |
| Timing remains honest | T5 |
| Default Direct3D 12 passes | T6 |
| Vulkan keeps passing | T7 |
| An external cause has a decision record | T3 |
| Gates and handoff | T7, then `finish-goal` |

Notes the first sessions need:
- **No task needs to switch the backend off.** Nothing in the engine names a GPU driver except `App`
  (`src/Economicon.Platform/App.cs`), and `GameHost` passes none, so leaving `SDL_GPU_DRIVER` unset *is* the
  default-driver run the goal asks for. `../tradegame-game`'s gate and the existing CI set the variable; the
  bench commands in this goal must not.
- **The leading lead, to prove or disprove in T2, not to assume.** `HostLoad` builds the renderer with
  `RendererSettings(1, …)` and calls `WaitForFrame()` every frame — exactly the "pipelined, one slot"
  configuration `work/m4-frame-pacing/progress.md` (T7 table) measured on D3D12 at 5.78 ms median / 19.42 ms
  maximum CPU submit, against 2.39 / 3.72 serial and 2.38 / 4.82 at two slots. That points at the submit path
  and the watcher handoff rather than real GPU execution. `work/m4-gpu-spike/progress.md` (T6) adds why a
  blocking fence wait is not the answer on D3D12: `D3D12_WaitForFences` holds the device submit lock that
  `D3D12_Submit` needs.
- **T1 changes a declared public API file.** Reporting the GPU device name through `GameHost` appends a line to
  `src/Economicon.Host/PublicAPI.Unshipped.txt`; that is the agent's to make, with a one-line reason here.
- No process file is needed, no baseline is re-recorded and no budget is loosened in any task. A remedy that
  would need either is parked for the owner (T3).
- The gate-only work is left to `finish-goal`, except the cross-repo check in `../tradegame-game`, which takes
  about ten seconds and rides along with T7.

## The fast-test time limit while the owner is playing (2026-12-21)
Planning changed no code (the branch differs from `main` only by this goal's four files), but the fast gate was
red on four runs out of four. Every complaint was the 3 s per-test wall-clock limit in `scripts/check.ps1`, never
an assertion: eleven different tests across five suites overran by 0.1 to 4.1 s, a rotating cast with almost no
overlap between runs (4, 3, 4 then 2 overruns, falling as the PC quietened). The owner was playing at the time;
`Scapewatch`, Chrome, Discord and Steam held the cores. Nothing is broken, and nothing here can fix it: raising
the limit or marking those tests slow is the owner's to allow, and none of them belong to this goal.

This matters to the goal, not just to the gate. The host rows this lane has to bring inside 13.9 ms are measured
on the same contended PC, so T1's record of "what else was running" is part of the evidence, and a row must be
repeated quiet before a miss is believed (see the orchestrator note above).

## T1 (2026-12-21): the Direct3D 12 misses reproduce on the default driver, and Vulkan does not

The four host rows were run in Release on the default-selected backend, with `SDL_GPU_DRIVER` unset (checked in
the session's environment) and no driver argument or constructor override. Every row's report names
`direct3d12`, so leaving the variable unset does select Direct3D 12 on this PC, as the plan assumed.

**What changed in the code.** `GameHost.GpuDevice` now forwards `App.GpuDevice`, and `HostLoad.Report()` writes
`device` and `sdlVersion` beside `backend`. `HostLoadScenarioTests.HostGpu` reads all three back off a pass.
`src/Economicon.Host/PublicAPI.Unshipped.txt` gains one line,
`Economicon.Host.GameHost.GpuDevice.get -> string?`: the goal's *Visibility* item asks every timing record to
carry the device, and the host rows reach the device only through `GameHost`. `App.SdlVersion` is static and
public, so the SDL version needed no new host surface. `Report()` runs once after the measured frames, never on
the frame path, so the string it formats costs no warmed-frame allocation; all three runs below still report 0
managed bytes.

**The machine and the conditions.**

| | |
|---|---|
| CPU | AMD Ryzen 9 9950X3D, 16 cores / 32 threads, x64, Windows 11 Pro 10.0.26300 |
| Processors the bench was allowed | 16-31 (mask `0xFFFF0000`), the non-3D-V-Cache CCD, as `agent-job.ps1` sets |
| GPU | NVIDIA GeForce RTX 3090, 24 GB |
| Graphics driver | NVIDIA 621.40 (Windows `32.0.16.2140`, dated 2026-11-20) |
| SDL | 3.5.0 (`SDL-3.5.0-ea7a2da`) |
| Build | Release, `src/Economicon.Cli/bin/Release/net10.0/econ.exe` |
| Workload | `presentation:host-{10,20,40}` and `presentation:host-paused`, 2560x1440 offscreen, 128 warm-up and 1,024 measured frames, one frame in flight, 2 sim workers, one 128 px sprite a frame |
| Also running | **The owner was playing Elden Ring on this PC throughout.** `eldenring` held about 12 % of 32 threads and the GPU sat at 35 % with 6,185 MiB in use; Discord, Chrome, Steam, MSI Afterburner and Scapewatch were also up |

**Commands.** Run from the worktree root, with `SDL_GPU_DRIVER` unset for the default-driver runs:

```
dotnet build -c Release src/Economicon.Cli/Economicon.Cli.csproj
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation \
  --only presentation:host-10 --only presentation:host-20 \
  --only presentation:host-40 --only presentation:host-paused --json
```

**The three runs, interleaved, under one unchanged load.** Artifacts are in git-ignored `tmp/t1/`:
`host-d3d12-busy.json`, `host-vulkan-busy.json`, `host-d3d12-busy-2.json` (each with its `.err`).
Budgets: median 2 ms, 99th percentile 6.9 ms, maximum 13.9 ms, zero hitches, zero managed bytes.

| Run | Row | Median | p99 | Maximum | Hitches | Bytes | Worst input-to-completion |
|---|---|---|---|---|---|---|---|
| D3D12 #1 | host-10 | 3.645 | 9.641 | **18.911** | 4 | 0 | 9.491 |
| D3D12 #1 | host-20 | 3.231 | 9.835 | **16.525** | 3 | 0 | 9.827 |
| D3D12 #1 | host-40 | 0.334 | 11.227 | **81.786** | 10 | 0 | **15.546** |
| D3D12 #1 | host-paused | 0.315 | 51.602 | **88.781** | 181 | 0 | **35.642** |
| Vulkan | host-10 | 0.115 | 1.429 | 7.543 | 0 | 0 | 1.483 |
| Vulkan | host-20 | 0.121 | 3.402 | 8.974 | 0 | 0 | 1.350 |
| Vulkan | host-40 | 0.111 | 1.820 | 2.902 | 0 | 0 | 2.379 |
| Vulkan | host-paused | 0.121 | 5.287 | 8.945 | 0 | 0 | 5.760 |
| D3D12 #2 | host-10 | 3.721 | 15.096 | **50.025** | 21 | 0 | 12.369 |
| D3D12 #2 | host-20 | 4.131 | 12.769 | **22.613** | 8 | 0 | 11.270 |
| D3D12 #2 | host-40 | 3.501 | 10.987 | **16.548** | 6 | 0 | **16.533** |
| D3D12 #2 | host-paused | 3.917 | 34.693 | **68.169** | 79 | 0 | **23.780** |

All milliseconds. Every row in all three runs kept its other requirements: 64 responses, 0 publication waits, 0
simulation waits, the applied rate equal to the requested one, the session tick unmoved, and a held tick of
2,823 to 6,002 ms for the running rows, far over the 50 ms the goal asks for. Both Direct3D 12 passes exited 1
and the Vulkan pass exited 0.

**What the interleaving settles.** The plan and the orchestrator note both warned that a timing miss on a busy
PC must be repeated quiet before it is believed. The owner's game could not be quieted, so the control was run
instead of waited for: the Vulkan pass sits **between** the two Direct3D 12 passes, under the same game, the
same cores and the same GPU. It passed every row with zero hitches and a 0.111-0.121 ms median, while Direct3D
12 missed every row both times with 79 to 181 hitches on the paused row. Contention cannot explain a 30x gap at
the median between two drivers measured minutes apart on one unchanged machine, so the miss is the Direct3D 12
path and not the PC. The absolute maxima here (50 to 89 ms) are inflated by the game and must not be quoted as
the size of the defect; `m4-game-host` measured 14.6-19.4 ms on a quieter PC, and that range is the honest one.
A quiet repeat is still owed before the fix is judged, and T6 will provide it.

**The shape of the miss, for T2 to explain.** Two things in the table do not look like one mechanism:
- At 10 and 20 ticks per second the **median itself** is 3.2-4.1 ms against a 0.11-0.12 ms Vulkan median. That
  is per-frame cost on every frame, not a tail event, and it is close to the 5.78 ms median
  `work/m4-frame-pacing/progress.md` (T7) measured for pipelined one-slot CPU submit on Direct3D 12.
- The paused row, which holds its last publication and draws the same single sprite, has the **worst tail** of
  all four (51.6 ms p99, 181 hitches) while its median in run #1 was the lowest at 0.315 ms. A row doing the
  least work having the worst tail points at the fence watcher's observation interval rather than at GPU
  execution.
Run #2's medians rose to 3.5-3.9 ms on all four rows, including paused, so the low paused median of run #1 is
not stable either. T2 has to separate actual GPU execution, submit-lock contention and delayed observation; the
`cpuTimeToSubmitMilliseconds` field already in the frame report (4.1425 ms on the last host-10 frame of run #1,
against a 9.2468 ms frame time) is the first place to look.

**Follow-up noticed (not a task).** `presentation:host-*` baselines in `benchmarks/baselines.jsonl` were
recorded on Vulkan (median 61,300 ns for host-10), so every default-driver run also reports a baseline
regression beside its budget failure. That is the same defect, not a second one, and no baseline is re-recorded
here.

**The quiet repeat was waited for and did not come.** After the three runs a watcher polled for the game to
exit for the rest of the session; it was still running at the end (and still holding ~6 GB of GPU memory), so
acceptance (d) is met by the interleaved Vulkan control rather than by a quiet repeat. T6's acceptance runs
require a quiet PC anyway, so the owed quiet measurement happens there and the miss is not declared fixed until
it does.

**Parked.** `Q1` in questions.md: the fast check has gone red in seven runs now (four while planning, three
here) purely on the 3 s per-test wall-clock limit, with a different cast of tests each time and zero assertion
failures, while the owner games on the other half of the machine. The branch changes no code outside `work/`
and `src/Economicon.Cli` + `src/Economicon.Host` as listed above, so the red is environmental and pre-existing
on `main`. Raising the limit, marking tests slow or judging speed only on a quiet machine all change
`scripts/check.ps1` or the fast-tier rule, which are the owner's, so it is parked rather than decided. It
blocks no task in this goal.

**Gate.** `GREEN in 49.3s` (build 9.3s, fast tests 37.2s, guard scan 2.9s) after one red run on the same commit
whose only failure was `Help_AdvertisesOneFormatForEveryWriterTheEngineHas: took 4.2s` — the same test took
13.5s earlier in the session, which is the variance `Q1` is about. Test evidence for the new reporting:
`HostGpu(0)`, `HostGpu(10)`, `HostGpu(20)`, `HostGpu(40)` in
`tests/Economicon.Cli.Rendering.Tests/HostLoadScenarioTests.cs` now read `backend`, `device` and `sdlVersion`
back off a pass; the device assertion is the one that failed before `GameHost.GpuDevice` existed.

**Notes for review.** `src/Economicon.Host/PublicAPI.Unshipped.txt : changed` — one line,
`Economicon.Host.GameHost.GpuDevice.get -> string?`, because T1 requires the host row's report to name the GPU
device and `App.GpuDevice` was reachable only from inside the host.

## T2 (2026-12-22): the delay is the frame thread's own recording, not the GPU and not observation

**What changed.** A temporary per-frame diagnostic, `src/Economicon.Render/FenceTrace.cs`, stamps six
timestamps for every frame a renderer runs: when the frame began, when SDL handed out its command buffer, when
recording finished, when `SDL_SubmitGPUCommandBuffer` returned, when the frame thread's own
`SDL_QueryGPUFence` first saw the fence signalled, and the fence watcher's timestamp for the same fence. It is
off unless something sets it (`Renderer.Fences`, `GameHost.Fences`); stamping writes into arrays the trace
already holds, so a traced frame still allocates nothing. `econ bench presentation` takes `--trace-fences` and
`--frames-in-flight <1-3>`, and prints the trace as a `fenceTrace` object beside the row.

### Decision: where do the host rows' missed frames go? (T2, 2026-12-22)

**Options:** the three the task names - GPU execution (the fence genuinely signals late), submission
contention (SDL's device `submitLock` held by something else while the frame thread submits), delayed
observation (the fence watcher sees a completion the GPU reached much earlier).

**Sources:**
- SDL 3.5.0 at revision `ea7a2da`, read this session:
  `https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/src/gpu/d3d12/SDL_gpu_d3d12.c` and
  `.../src/gpu/vulkan/SDL_gpu_vulkan.c`. `D3D12_INTERNAL_Submit` takes `submitLock`, closes and executes the
  command lists, signals the fence and runs a **non-blocking** `GetCompletedValue` cleanup; the offscreen path
  it uses never waits on the GPU under that lock. The blocking waits (`WaitForSingleObject`,
  `SetEventOnCompletion`) live in `D3D12_Wait`, `D3D12_WaitForFences` and the swapchain acquire, none of which
  a headless host row calls. `D3D12_QueryFence` is a single `GetCompletedValue` with no lock at all.
- This session's measurements, the four traced passes in the table below (1,024 measured frames each, the
  first quarter of the trace dropped as startup and warm-up).

**Measurements, 2560x1440 offscreen, medians in milliseconds (p99 in brackets).** `acquire` is
`SDL_AcquireGPUCommandBuffer`, `record` is everything recorded into that buffer, `submit` is the
`SDL_SubmitGPUCommandBuffer` call alone, `execute` is submit until the frame thread's own query saw the fence,
`observe` is that sighting until the watcher's stamp.

| row | driver | slots | acquire | record | submit | execute | observe | frame |
|-----|--------|-------|---------|--------|--------|---------|---------|-------|
| host-10 | d3d12 | 1 | 0.171 (0.67) | **2.486 (3.99)** | 0.057 (0.47) | 0.155 (7.00) | 0.0001 (0.002) | 3.135 (10.05) |
| host-40 | d3d12 | 1 | 0.247 (1.02) | **2.898 (6.23)** | 0.083 (0.52) | 0.161 (8.70) | 0.0000 (0.001) | 4.056 (13.15) |
| host-10 | d3d12 | 2 | 0.227 (0.95) | **2.846 (5.36)** | 0.080 (0.60) | 0.148 (7.17) | 0.0000 (0.001) | 3.805 (11.34) |
| host-40 | d3d12 | 2 | 0.226 (0.84) | **2.774 (4.67)** | 0.075 (0.48) | 0.153 (6.75) | 0.0001 (0.001) | 3.556 (10.78) |
| host-10 | vulkan | 1 | 0.003 (0.01) | 0.014 (0.04) | 0.048 (0.09) | 0.011 (1.67) | 0.0003 (0.007) | 0.086 (1.78) |
| host-40 | vulkan | 1 | 0.003 (0.01) | 0.013 (0.04) | 0.048 (0.09) | 0.010 (1.29) | 0.0003 (0.007) | 0.083 (1.36) |
| host-10 | vulkan | 2 | 0.003 (0.01) | 0.013 (0.04) | 0.047 (0.09) | 0.012 (1.29) | 0.0003 (0.007) | 0.083 (1.35) |
| host-40 | vulkan | 2 | 0.003 (0.01) | 0.013 (0.09) | 0.045 (0.09) | 0.016 (1.34) | 0.0001 (0.008) | 0.084 (1.41) |

**Chosen: none of the three. The median miss is CPU time on the frame thread, spent recording the frame's
commands, and the tail is GPU execution on top of it.**
- **Delayed observation is ruled out.** The watcher's stamp lands 0.0001 ms after the frame thread's own
  sighting on Direct3D 12 and 0.0003 ms after it on Vulkan, with a p99 of 2 microseconds. The paused row's bad
  tail in T1 was not the watcher.
- **Submission contention is ruled out.** `SDL_SubmitGPUCommandBuffer` itself returns in 0.057-0.083 ms on
  Direct3D 12 against 0.045-0.048 ms on Vulkan: the same order, and under 3% of the 3.1-4.1 ms frame. This
  matches the source: the offscreen submit path holds `submitLock` over no blocking wait.
- **GPU execution explains the tail, not the median.** `execute` has a Direct3D 12 median of 0.148-0.161 ms but
  a p99 of 6.75-8.70 ms, against Vulkan's 1.29-1.67 ms p99. So about 5-7 ms of each row's p99 is the GPU
  genuinely running late, which is a real second defect, but a row whose median frame is 3.1-4.1 ms has already
  missed the 2 ms median budget before the GPU is asked for anything.
- **The median is `record`:** 2.49-2.90 ms on Direct3D 12 against 0.013-0.014 ms on Vulkan, a factor of about
  200, on an identical frame (four render passes, one sprite drawn, one draw call, zero uploads after warm-up).
  Acquire adds another 0.17-0.25 ms against Vulkan's 0.003 ms. Together they are 2.7-3.1 ms of a 3.1-4.1 ms
  frame.

**What the recording cost is not.** Two bounded experiments this session:
- Empty render passes are not the cost. `Economicon.RenderSmoke --clears 1|4|16 --gpu-driver direct3d12|vulkan`
  at 2560x1440 reports a CPU-to-submit median of 0.038/0.043/0.047 ms on Direct3D 12 and 0.032/0.034/0.059 ms
  on Vulkan: sixteen render passes per frame cost Direct3D 12 nothing like 2.5 ms, and the pass count barely
  moves either driver. A frame that clears but draws nothing does not pay the cost at all.
- It does not scale with the draw volume either. One sprite here costs 2.8 ms, while
  `work/m4-frame-pacing/progress.md` (T7) measured 2.38 ms median CPU submit for `engine-render:sprites-load`
  with 100,000 sprites on the same driver and two slots. So it reads as a fixed cost paid once per frame as
  soon as the frame draws anything on Direct3D 12 (pipeline bind, descriptor writes or a buffer acquired from
  SDL's pool), and T3 compares remedies against that.

**The one-slot CPU submit regression is ruled out on these rows.** One slot and two slots are within noise of
each other: acquire + record + submit is 2.71 ms (host-10) and 3.23 ms (host-40) at one slot against 3.15 ms
and 3.07 ms at two, and the frame medians move the same little. `m4-frame-pacing` saw 5.78 ms against 2.38 ms,
but that was 100,000 sprites; at the host rows' draw volume the depth makes no measurable difference, so the
host misses are not that regression.

**Looked at, not only tested.** The four passes were run through the built CLI, not a test:
`econ bench presentation --only presentation:host-40 --only presentation:host-10 --trace-fences
--frames-in-flight <1|2> --json`, with `SDL_GPU_DRIVER` unset for Direct3D 12 and `SDL_GPU_DRIVER=vulkan` for
Vulkan, from the worktree root against the Release build. Each pass reported `framesInFlight`, the backend and
a `fenceTrace` of 1,155 frames beside the row; the artifacts are in git-ignored `tmp/t2/`
(`d3d12-f1.json`, `d3d12-f2.json`, `vulkan-f1.json`, `vulkan-f2.json`, `smoke-<driver>-<clears>.json`).
Direct3D 12 failed both rows in both passes and Vulkan passed all four, as T1 found.

**Zero managed bytes with the trace on.** `Frame_AfterFrameOnTheSameTarget_AllocatesNothing` now runs at one,
two and three slots untraced and at one and two slots traced, and every traced bench pass above reported
`allocatedBytes: 0` against `bytesAllowed: 0`.

**Gate.** `GREEN in 90.9s` (build 46.7s, fast tests 41.3s, guard scan 2.9s). Test evidence:
`Frame_WithAFenceTrace_StampsSubmitPollAndWatcherForEveryFrame(1|2)` and
`Frame_AfterFrameOnTheSameTarget_AllocatesNothing` in `tests/Economicon.Render.Tests/RendererTests.cs`,
`HostGpu_WithAFenceTrace_StampsEveryFrameItRetiredAtEitherQueueDepth(1|2)` in
`tests/Economicon.Cli.Rendering.Tests/HostLoadScenarioTests.cs` (slow tier, run by filter: 2 passed), and
`BenchHostTraceOptionsTests` in `tests/Economicon.Cli.Tests` (8 passed).

**A bug the trace caught in the renderer.** The first run of the host trace test at two slots found a retired
frame with no sighting of its own: `RetireThrough` polls only up to the frame the gate asked for, while
`Retire` sweeps every frame the watcher has already observed, so at two slots a frame could be retired without
the frame thread ever querying its fence. Fixed in the renderer, not in the test: `Retire` now stamps the
sighting it is itself making, and a frame keeps its first sighting only.

**Decisions.** Chose a command-line option over an environment variable for the switch: no `src/` code reads
`GetEnvironmentVariable`, so there is no precedent to follow. Chose to make the renderer's queue-depth range
public (`RendererSettings.FewestFramesInFlight`, `MostFramesInFlight`) rather than repeat 1 and 3 in the bench
options, and deleted the private copies in `Renderer.cs`. Made `PresentationSuite.FramesInFlight` and
`TraceFences` public because `Economicon.Cli.Rendering.Tests` cannot see that assembly's internals.

**Notes for review.** `src/Economicon.Render/PublicAPI.Unshipped.txt : changed` - the diagnostic has to be
reachable from outside the renderer, so `FenceTrace`, `Renderer.Fences` and the two queue-depth constants are
declared. `src/Economicon.Host/PublicAPI.Unshipped.txt : changed` - `GameHost.Fences` is how the bench pass
hands the renderer a trace before its first frame.

**Follow-ups noticed (not tasks).** The `execute` p99 of 6.75-8.70 ms says the Direct3D 12 GPU also finishes
late, five times Vulkan's tail, which the recording fix will not touch; T3 should say whether it is in scope.
`FenceTrace` is temporary by its own summary: whatever T4 leaves behind, the goal should end with the trace
either removed or kept deliberately, and the two public API declarations with it.

## 2026-12-21 — T3: Compare remedies and choose the smallest the evidence supports

Split the traced frame all the way down to the individual SDL calls, measured three remedies against the host
rows on Direct3D 12, built a minimal reproducer outside the host, and read SDL's Direct3D 12 driver where the
time is spent. The cost is one native call. No budget was loosened and no baseline re-recorded.

**Where the time is.** T2 placed the median miss in `record`. T3 split `record` into `queue`, `upload`,
`sprite` and `pass`, then `pass` into `passBegin` and `passDraw`, then `passDraw` into `bind` and `drawCall`,
and `drawCall` into the one `SDL_DrawGPUPrimitives` call. Three red-green cycles added the spans to
`FenceTrace` (`Frame_WithAFenceTrace_SplitsTheRecordSpanAcrossQueueingUploadsSpritesAndPasses`,
`..._SplitsThePassSpanAcrossBeginningPassesAndDrawing`, `..._SplitsTheDrawSpanAcrossBindingAndDrawCalls`).

Host rows, Release, 2560x1440, two slots, 1,155 traced frames per row (`tmp/t3/d3d12-draw.json`, exit 1 —
both rows miss, as expected at this point):

| span (ms) | host-10 med | host-10 p99 | host-10 max | host-40 med | host-40 p99 | host-40 max |
|---|---|---|---|---|---|---|
| frame | 3.897 | 10.726 | 17.518 | 3.761 | 15.169 | 18.002 |
| record | 2.9211 | 5.1921 | 12.1478 | 2.7907 | 4.4360 | 16.7113 |
| pass | 2.4474 | 4.5109 | 11.6578 | 2.3074 | 3.9335 | 16.1583 |
| passBegin | 0.0070 | 0.0417 | 1.6213 | 0.0062 | 0.0422 | 0.7437 |
| bind | 0.1867 | 0.3883 | 0.9013 | 0.1779 | 0.4144 | 0.8649 |
| drawCall | 2.2306 | 4.2390 | 11.4400 | 2.0964 | 3.7500 | 15.9495 |
| **primitive** | **2.2303** | 4.2386 | 11.4396 | **2.0960** | 3.7496 | 15.9491 |
| submit | 0.0675 | 0.5838 | 5.4310 | 0.0616 | 0.5326 | 0.9882 |
| execute | 0.1711 | 6.9081 | 443.4914 | 0.2069 | 11.2649 | 84.2887 |

`primitive` equals `drawCall` to four decimals: the whole 2.1-2.2 ms median sits inside the single
`SDL_DrawGPUPrimitives` call, on the CPU, before anything is submitted. Hitches were 5 and 36. The same run on
Vulkan spends 0.0006-0.0007 ms in that call. Per-decile the span is flat across all 1,155 frames
(host-10 1.61 -> 2.18 -> 2.44 -> 2.35), so nothing is growing or churning.

**Not the cause** (each measured, not reasoned): sprite count — `presentation:text-load` draws 20,000 sprites
in one draw call for 1.46 ms of CPU-to-submit, less than the host's one sprite; the render pass the sprite is
drawn in — moving the host sprite from Overlays to Scene gave 1.8397 ms against 2.0606 (`tmp/t3/d3d12-scene.json`,
still exit 1); pass begin/end and uploads (0.007 and 0.0001 ms); GPU clocks — `nvidia-smi -lms 200` through a
traced host run held 1695 MHz, the card's full boost, for all 40 samples at 12% median utilisation
(`tmp/t3/clocks-host.csv`); CPU contention — eight normal-priority busy loops against the below-normal bench
moved the reproducer's median from 0.0195 to 0.0348 ms and its p99 from 2.11 to 2.35, i.e. not the amplifier
(`tmp/t3/hog-direct3d12.json`); machine conditions — re-running T2's smoke now reproduces T2's numbers.

### Decision: What remedy for the Direct3D 12 host-row misses does the evidence support? (T3, 2026-12-21)

**Options:**
- *Three frames in flight.* Measured on the host rows (`tmp/t3/rem-flight3.json`, exit 1): host-10 median
  4.891 ms, p99 183.386, max 381.796, 49 hitches, `primitive` 2.9492; host-40 median 3.216, p99 5.003, max
  16.445, 3 hitches, `primitive` 1.9829. Worse than two slots on every number. Rejected, and it would need the
  owner anyway (goal.md fixes the default at two).
- *One frame in flight.* Measured in T2: host-10 frame median 3.135 ms p99 10.05, host-40 4.056 p99 13.15,
  with `record` 2.486 and 2.898. Also fails; the per-draw cost is independent of slot count.
- *Prefer Vulkan on Windows.* Measured on the host rows (`tmp/t3/rem-vulkan.json`, exit 0): host-10 median
  0.074 ms, p99 0.376, max 1.847, 0 hitches, `primitive` 0.0007; host-40 median 0.073, p99 0.319, max 1.929,
  0 hitches, `primitive` 0.0006. It passes every budget, but goal.md puts changes to the default backend under
  *Owner decides* and its acceptance requires the reports to confirm Direct3D 12, so this is not T3's to take.
  Parked as Q2 with these numbers so the owner has the fallback in hand early.
- *Keep two slots on Direct3D 12 and look for the fix in the frame path.* No configuration change; T4 keeps its
  brief. Costs nothing to reverse.

**Sources:** SDL 3.5.0 at revision `ea7a2da`, `src/gpu/d3d12/SDL_gpu_d3d12.c` and `src/gpu/vulkan/SDL_gpu_vulkan.c`,
fetched this session from
`https://raw.githubusercontent.com/libsdl-org/SDL/ea7a2da/src/gpu/d3d12/SDL_gpu_d3d12.c` and the matching
Vulkan path (copies in `tmp/t3/`). `D3D12_DrawPrimitives` (5261) is `D3D12_INTERNAL_BindGraphicsResources`
followed by `ID3D12GraphicsCommandList_DrawInstanced`; the bind helper (5029) takes GPU descriptor heaps from
the pool only on a command buffer's first draw (4970, 2425), writes descriptors with
`CopyDescriptorsSimple` (4991) and sets root arguments. Descriptor heaps and uniform buffers return to their
pools in `D3D12_INTERNAL_CleanCommandBuffer` (7799), which `D3D12_Submit`'s cleanup loop (8089-8100) runs for
every submitted buffer whose fence has signalled; since `execute` median is 0.17-0.21 ms, the previous frame has
always signalled by the next submit, so the pools cannot starve. `D3D12_WaitForFences` (8203) runs the
identical conditional cleanup loop, and `SDL_QueryGPUFence` cleans nothing, so which wait the engine uses
changes no cleanup. Measurements: the tables above and the reproducer below.

**Chosen:** the fourth option. The evidence places the median miss inside one native
`ID3D12GraphicsCommandList::DrawInstanced` call in SDL's Direct3D 12 driver on this GPU and driver, not in any
engine configuration: no slot count, pass, sprite count, clock state or CPU load moves it, and the pool
starvation that would explain it is ruled out in SDL's own source. Both configuration remedies are measured
failures; the one remedy that passes is the owner's to approve, so it is parked rather than taken. Keeping two
slots costs nothing to reverse and leaves T4 free to attempt the frame-path fix the reproducer points at.

**Minimal reproducer** (`Economicon.RenderSmoke --size 2560x1440 --clears 1 --gpu-driver <driver>`, one sprite,
128 warm-up and 1,024 measured frames, no window, no host, no sim). The only variable is what the frame does
after `EndFrame`; CPU time to submit, in ms:

| driver | after EndFrame | median | p99 | max |
|---|---|---|---|---|
| direct3d12 | wait for the frame's fence | **2.8785** | 16.2314 | 55.9941 |
| direct3d12 | read the target back, then wait | 0.0285 | 0.0862 | 3.6700 |
| direct3d12 | neither | 0.0195 | 2.1116 | 3.3597 |
| vulkan | wait for the frame's fence | 0.0816 | 0.4439 | 2.8348 |
| vulkan | read the target back, then wait | 0.0822 | 0.2004 | 3.1697 |
| vulkan | neither | 0.0253 | 0.2238 | 2.1660 |

A single sprite into a 2560x1440 offscreen target costs 2.88 ms of CPU inside the draw call on Direct3D 12
when the frame lets the GPU queue drain, and 0.02 ms when it does not; Vulkan is unaffected either way. That
reproduces the host rows' median in 1,024 frames with no engine host involved, which is what an upstream report
needs. The reproducer was run with temporary edits to `SmokeRun.cs` (frame counts and a drain switch); those
were reverted and are not in the branch.

**What reversing the choice would cost:** nothing but a run. No code, setting, budget or baseline changed in
T3; the only committed changes are the three new `FenceTrace` spans and their tests. Taking the Vulkan option
later is one driver-preference change plus re-running the rows.

**Follow-ups.**
- The `execute` p99 of 6.9-11.3 ms on Direct3D 12 (against Vulkan's 1.3-1.7) is a second, smaller defect in
  late GPU completion. It is the tail, not the median miss, and T4 should re-measure it after the median is
  dealt with rather than chase it now.
- `FenceTrace` is still temporary, now with three more spans. The goal must end with it either removed or kept
  deliberately, together with its two public API declarations.
- `Renderer.cs` reached the 400-line guard limit while instrumenting, so `RecordAndSubmit` and `Fill` moved to
  `Renderer.Frames.cs`. No guard list was touched.

## 2026-12-22 - T4: the engine fix and its regression check

**What changed.** The host frame path no longer drains the GPU queue, and the bench host rows no longer
measure a drained one.

- `GameHost` keeps each submission's pump start and whether it carried a response (`GameHost.Frames.cs`,
  `RecordSubmission`), and publishes a response's latency on the first later frame that sees that submission
  complete (`AttributeCompletedResponse`). `HostFrameReport.ResponseSubmission` names the submission the
  latency belongs to, in the report and in its JSON.
- `Renderer.CompletedTimestamp` became `CompletedTimestamp(long frame)`, beside the existing
  `CompletedFrameTime(long frame)`: a latency that ends at a GPU completion belongs to the submission that
  carried it, which is not always the latest one.
- `HostLoad` no longer calls `GameHost.WaitForFrame()` per frame. It records which submission each press went
  out on, collects the latency when the report names that submission, and throws if a latency is attributed to
  another submission, if a press frame waited for its own submission, or if a press is still unattributed when
  the next arrives. `Faults()` now also fails when the measured responses do not equal the measured presses,
  so a silently dropped attribution cannot pass. The pass drains once at the end, which attributes the last
  press.
- `GameHost.WaitForFrame()` stays, documented for measurement only, and attributes whatever the drain completes.
- `PresentationSuite.HostFramesInFlight` is now `RendererSettings.DefaultFramesInFlight` (2).

**Why the depth had to change too.** With the frame path fixed, the four rows still missed at one frame in
flight: `Renderer.BeginFrame` calls `RetireThrough(_submitted - _slots.Length + 1)`, which at one slot is
`RetireThrough(_submitted)` - a wait for the previous frame's completion before the next is recorded. One frame
in flight *is* a drained queue, so Direct3D 12 kept paying its per-command-buffer draw cost. See the decision
record below.

**Measurements (this machine: Ryzen 9 9950X3D, RTX 3090, SDL 3.5.0, backend `direct3d12`, offscreen 2560x1440,
cores 16-31 under the agent job, owner's PC in use).** Four rows, 128 warm-up and 1024 measured frames each,
budget median 2.0 / p99 6.9 / max 13.9 ms:

| Row | Depth | Median | p99 | Max | Hitches | Bytes | Verdict |
|-----|-------|--------|-----|-----|---------|-------|---------|
| `presentation:host-10` | 1 | 2.919 | 7.756 | 16.694 | 1 | 0 | fails |
| `presentation:host-20` | 1 | 2.326 | 6.146 | 27.038 | 1 | 0 | fails |
| `presentation:host-40` | 1 | 2.354 | 3.461 | 16.212 | 1 | 0 | fails |
| `presentation:host-paused` | 1 | 2.379 | 4.080 | 13.545 | 0 | 0 | fails |
| `presentation:host-10` | 2 | **0.040** | 1.951 | 3.283 | **0** | 0 | **passes** |
| `presentation:host-20` | 2 | **0.037** | 1.978 | 3.284 | **0** | 0 | **passes** |
| `presentation:host-40` | 2 | **0.035** | 1.923 | 3.284 | **0** | 0 | **passes** |
| `presentation:host-paused` | 2 | **0.039** | 1.944 | 3.076 | **0** | 0 | **passes** |

All four exit 0 at the default depth, every row inside the 13.9 ms maximum with zero hitches and zero managed
bytes, and each beats its stored baseline (median 0.061 ms); no baseline or budget was re-recorded. Earlier in
the task, with the per-frame drain still in place at depth 2, `presentation:host-10` measured median 2.945, p99
4.898, max 15.678 with 3 hitches, of which `record` was 2.2919 ms and the single `SDL_DrawGPUPrimitives` call
inside it 1.7549 ms (p99 3.6227, max 11.1138); with the drain removed the same span fell to **0.0004 ms**.

**What I looked at besides the tests.** The row report from `econ bench presentation --only
presentation:host-10 --json`: `backend direct3d12`, `device NVIDIA GeForce RTX 3090`, `framesInFlight 2`,
`responses 64` (one per measured press, none dropped), `maximumLatencyMilliseconds 2.016`, and in the last
frame `responseSubmission 1154` matching `render.submittedFrame`. The traced `primitive` span across runs is
what the table above reports.

**Evidence.** `scripts/check.ps1`: `GREEN in 83.0s` (build 44.2s, fast tests 36.1s, guard scan 2.7s).
`dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~HostGpu"`: 6 passed.
New tests: `PipelinedFramesAttributeEachResponseToItsOwnSubmission` (the press frame's completed frame is
behind its submission, nothing is published that frame, and a later frame publishes the latency against that
submission number, in the report and its JSON) and
`PipelinedResponsesAllocateNothingAtEveryQueueDepth(1,2,3)` (zero managed bytes with responses attributed at
one, two and three frames in flight). Reverting the fix - removing `AttributeCompletedResponse(report)` from
`NextFrame` - fails the first with `No host frame attributed the response.`

**Notes for review.**
- `src/Economicon.Render/PublicAPI.Unshipped.txt`: `CompletedTimestamp` became a method taking the frame
  number, because a latency ends at the completion of the submission that carried it.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: declares `HostFrameReport.ResponseSubmission` and
  `GameHost.CompletedFrameTime(long)`, the two members the pipelined attribution needs.
- `tests/Economicon.Cli.Rendering.Tests/HostLoadScenarioTests.cs`: the host GPU scenario asserted drained
  attribution (a latency on the last frame, `completedFrame == id`); it now asserts the pipelined attribution
  this task replaces it with (the last press still in flight, `completedFrame < submittedFrame`, and the
  measured presses reported as responses).

### Decision: can the host rows keep one frame in flight? (T4, 2026-12-22)
**Options:**
- *Keep one frame in flight.* Measured above: all four rows still miss (median 2.33-2.92 ms against a 2.0 ms
  budget, maxima 13.5-27.0 ms, a hitch in three of them). `Renderer.BeginFrame`'s gate
  (`src/Economicon.Render/Renderer.cs:169`) waits for the previous completion at one slot, so the next command
  buffer is always recorded on a drained queue and pays Direct3D 12's ~1.8 ms first-draw cost measured in T3.
  No change to the frame path can avoid this: at depth one the wait is the definition of the depth.
- *Measure at the renderer's own default of two frames in flight.* All four rows pass with a median of
  0.035-0.040 ms and no hitches. This is the depth `RendererSettings.DefaultFramesInFlight` gives a game, so the
  rows measure what a game does. The cost is that a response is no longer answered on the frame that drew it,
  which the goal allows only with an equally strong correlation proof - built here as
  `HostFrameReport.ResponseSubmission` plus `HostLoad`'s per-press correlation and the two new tests.
- *Prefer Vulkan on Windows.* Parked with the owner as Q2 and not needed: the default driver now passes.

**Sources:** the measurements in the table above, taken this session with `econ bench presentation --only
<row> --json` at both depths on the default driver; the T3 reproducer and `FenceTrace` spans recorded in this
file; `src/Economicon.Render/Renderer.cs:169` and `Renderer.Frames.cs:79` for the gate.

**Chosen:** measure at two frames in flight, the renderer's default. The frame-path fix is what makes it
honest: an ordinary frame never waits for its own submission, so a drained row was measuring something no game
does. The one-frame attribution proof is replaced by a per-submission one, not dropped.

**Follow-ups.**
- `execute` still shows a long tail on Direct3D 12 (a maximum of 257 ms in the depth-2 drained run and 81 ms
  in the undrained one), with the medians fine. It does not break a budget now that the rows pass; T6 should
  confirm it stays out of the maxima across the acceptance runs.
- `FenceTrace` is still temporary and still carries two public API declarations; the goal must end with it
  removed or kept deliberately.
- `GameHost.cs` reached the 400-line guard limit, so the frame path moved to `GameHost.Frames.cs`. No guard
  list was touched.

## 2026-12-22 — T5 Keep the timing honest and each response in its own frame

**What changed.** The frame time the rows report is now pinned by a test to the interval between GPU
completions, and the engine reports how late its own sighting of each completion is.
`FenceObservation` (`src/Economicon.Render/FenceObservation.cs`) is a new public record struct carrying the
frames retired, the last frame's delay, the total and the longest; `FrameReport.Completion` takes it and
`ToJson` writes it as a `fenceObservation` object, so it reaches every rendering row's JSON through the
`render` nesting. The watcher re-stamps `slot.Unsignalled` before and after every failed
`SDL_QueryGPUFence`, so the delay is `Finished - (the last moment the watcher knew the fence was unsignalled)`:
a descheduled watcher leaves its absence in the delay, while an already-signalled fence reports only the cost
of the query. `Retire` accumulates it on the frame thread with no allocation.
`HostLoad`'s press-to-response correlation moved into `PressResponses`
(`src/Economicon.Cli/PressResponses.cs`) so the two faults it raises are testable in the fast tier, and the
host row report gained a `presses` field beside `responses`, so the counting is visible and not only asserted.

**Fence observation delay, per row, both drivers.** Four rows, 128 warm-up and 1024 measured frames each, at
2560x1440 offscreen, two frames in flight, from the Release `econ bench presentation --json` runs recorded
below. Delay is the mean and longest sighting delay over the frames the pass retired.

| row | driver | median ms | p99 ms | max ms | hitches | bytes | presses/responses | fence mean ms | fence longest ms | frames |
|-----|--------|-----------|--------|--------|---------|-------|-------------------|---------------|------------------|--------|
| host-10 | direct3d12 | 0.053 | 0.714 | 37.556 | 1 | 0 | 64/64 | 0.0001 | 0.0031 | 1154 |
| host-20 | direct3d12 | 0.056 | 0.506 | 10.437 | 0 | 0 | 64/64 | 0.0001 | 0.0017 | 1155 |
| host-40 | direct3d12 | 0.064 | 2.737 | 10.404 | 0 | 0 | 64/64 | 0.0001 | 0.0034 | 1155 |
| host-paused | direct3d12 | 0.053 | 2.674 | 5.596 | 0 | 0 | 64/64 | 0.0001 | 0.0069 | 1155 |
| host-10 | vulkan | 0.043 | 0.457 | 7.618 | 0 | 0 | 64/64 | 0.0005 | 0.0066 | 1154 |
| host-20 | vulkan | 0.040 | 0.400 | 2.188 | 0 | 0 | 64/64 | 0.0005 | 0.0087 | 1155 |
| host-40 | vulkan | 0.041 | 0.295 | 3.422 | 0 | 0 | 64/64 | 0.0005 | 0.0065 | 1156 |
| host-paused | vulkan | 0.043 | 0.505 | 4.152 | 0 | 0 | 64/64 | 0.0005 | 0.0034 | 1155 |

The sighting delay is 0.0001 ms on Direct3D 12 and 0.0005 ms on Vulkan at the mean, with a longest of
0.0087 ms over the eight passes: four to six orders of magnitude under the 2.0 ms median budget, so the
reported frame time is the GPU's interval and not the engine's reaction to it. The frame counts (1154-1156)
are the warm-up plus measured frames the renderer retired, with none discarded or averaged away: every
measured frame is in the statistics, and the drain at the end of the pass is what brings the completed frame
up to the submitted one.

Commands (Release build, this machine, the owner's game running):

```
dotnet build -c Release src/Economicon.Cli/Economicon.Cli.csproj
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --only presentation:host-10 \
  --only presentation:host-20 --only presentation:host-40 --only presentation:host-paused --json
SDL_GPU_DRIVER=vulkan ./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation ... --json
```

**What I looked at besides the tests.** The four-row JSON from both drivers above: every row reports
`presses 64` and `responses 64`, `allocatedBytes 0`, a `responseSubmission` at or below its
`render.submittedFrame`, and a populated `render.fenceObservation`. Also four earlier single-row Direct3D 12
runs, which gave the same shape of numbers (host-10 median 0.0501 p99 0.9140, host-20 0.0563/3.3541,
host-40 0.0506/0.6461, host-paused 0.0570/6.0077), confirming the measurement is not an artefact of running
the rows together.

**Evidence.** `dotnet test tests/Economicon.Render.Tests --filter
"...CompletedFrameTime_OfEveryFrameAfterTheFirst"`: passed; with `_previousFinish` mutated to the submission
timestamp it fails at `Frame 2`, which is the acceptance test that CPU submission time cannot be reported in
the frame time's place. `Observation_OfEveryRetiredFrame_IsNoLongerThanThatFrameTimeAndSumsOverThePass` pins
the invariant that a frame's sighting delay cannot exceed its frame time (the watcher only starts on frame N
after observing N-1). `tests/Economicon.Cli.Tests --filter "...PressResponses|...ScenarioMeasurementTests"`:
22 passed, including `Answered_WithASubmissionOtherThanTheOutstandingOne_Faults`,
`Pressed_WhileTheFrameBeforeIsStillUnanswered_Faults` and
`Of_APassWhoseFinalDrainLeavesAFrameUnfinished_Faults`.
`tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~HostLoadScenarioTests"`: 6 passed, with
`HostGpu` now driven through `ScenarioMeasurement.Of` (the production measured path) and asserting
`presses == responses == HostLoad.MeasuredPresses` and a reported sighting delay.
Acceptance 4 was already met by T4's `PipelinedFramesAttributeEachResponseToItsOwnSubmission`, which
correlates each response to its own submission number across the outstanding frames; `PressResponses` adds the
unit-level fault for a response attributed to another submission.

**Decisions.**
- Chose to measure the sighting delay from the *last* known-unsignalled moment rather than from the frame's
  submission: the submission-relative figure is the GPU's own work, which the frame time already reports,
  while the question the acceptance asks is how late the engine *saw* the completion. Cheap to change: one
  timestamp.
- Removed the `scenario.Faults!()` assertion from `HostGpu` on purpose. `Faults()` mixes the pass's 13.9 ms
  latency budget with its counting, and the slow tier runs on a machine shared with the owner's game, so that
  assertion made a counting test fail on load. The counting it was there for is now asserted directly, and the
  budget is the bench verb's acceptance run (T6).

**Notes for review.**
- `src/Economicon.Render/PublicAPI.Unshipped.txt`: declares `FenceObservation` and `FrameReport.Observation`,
  the new public report of how late the engine sees each GPU completion.
- `src/Economicon.Cli/Economicon.Cli.csproj`: `InternalsVisibleTo Economicon.Cli.Rendering.Tests`, so the host
  row's test asserts the same press count the pass faults on rather than a copy of it.

`scripts/check.ps1`: `GREEN in 50.8s` (build 8.5s, fast tests 38.5s, guard scan 3.5s).

**Follow-ups.**
- `presentation:host-10` broke its 13.9 ms maximum (37.6 ms, one hitch) in the four-row Direct3D 12 run while
  the owner's game was running, with the median and p99 well inside budget; the same row passed on its own and
  on Vulkan. T6's acceptance runs decide whether that is machine load or a real tail.
- `FenceTrace` is still temporary (T4's follow-up stands): the goal must end with it removed or kept
  deliberately.
- The fast gate is red on its own 3 s per-test limit whenever another agent session runs tests on this machine
  at the same time: 12 runs of `check.ps1` reported a rotating set of 5 to 23 unrelated tests over the limit
  with no failing assertion, then `GREEN in 50.8s` once the machine was quiet. Measured cause, not a guess: the
  same filter and build over 11,073 fast tests had 1 test over 3 s without `--blame-hang-timeout` and 10 with
  it (the gate always passes it), and 66 `dotnet` plus 17 `testhost` processes that this session did not start
  appeared 90 seconds after its own run exited, with the machine at 48 per cent. Nothing was loosened or
  skipped for it; the owner may want the gate to say so rather than name the tests.

## 2026-12-22 — T6: Pass the default Direct3D 12 acceptance runs

Ran the whole acceptance set on the default driver before and after the frame-path fix, made every drawn row's
report name the driver that drew it, and found one acceptance item that no in-scope change reaches. Nothing was
loosened, skipped or re-recorded. **T6 does not pass: `presentation:mesh-upload` (and in other runs `mesh-load`
or `text-load`) breaks the 13.9 ms maximum with a single-frame spike on Direct3D 12, which is the `execute`
tail T2 to T4 deferred and the subject of the open Q2.** `blocked_by` is Q2.

**The commands.** `econ` is `src/Economicon.Cli/bin/Release/net10.0/econ.exe`, built with
`dotnet build -c Release src/Economicon.Cli/Economicon.Cli.csproj`; `SDL_GPU_DRIVER` unset throughout, so SDL
picked Direct3D 12 itself, and every report below says so.

```
econ bench presentation --only presentation:host-10 --only presentation:host-20 \
    --only presentation:host-40 --only presentation:host-paused --json
econ bench presentation --only presentation:mesh-load --only presentation:mesh-upload \
    --only presentation:text-load --only presentation:text-load-refill --json
econ bench engine-render --only engine-render:sprites-load --json
```

The before numbers come from a detached worktree at `82888504`, the last commit before
`5205609c fix: stop the host frame path from draining the GPU queue`:
`git worktree add --detach ../economicon--t6-before 82888504`, the same Release build and the same three
commands, then `git worktree remove`.

**Before and after, on the default driver.** Milliseconds, median / 99th percentile / maximum, with hitches.
Both halves are from quiet windows on this machine (AMD Ryzen 9 9950X3D, bench pinned to processors 16-31,
NVIDIA RTX 3090, driver 621.40, SDL 3.5.0, offscreen 2560x1440). `text-load-refill` is `MayAllocate` by design
(it thrashes the atlas); every other row allocated zero bytes in both halves.

| row | before | after | hitches before / after |
|---|---|---|---|
| `presentation:host-10` | 3.968 / 27.285 / 76.848 | **0.041 / 2.188 / 3.273** | 29 / 0 |
| `presentation:host-20` | 3.679 / 19.445 / 52.003 | **0.043 / 2.237 / 3.300** | 18 / 0 |
| `presentation:host-40` | 5.634 / 64.901 / 223.058 | **0.041 / 2.381 / 3.476** | 83 / 0 |
| `presentation:host-paused` | 3.661 / 6.622 / 156.536 | **0.049 / 0.339 / 4.237** | 4 / 0 |
| `presentation:mesh-load` | 0.980 / 3.644 / 43.298 | 0.981 / 3.765 / 5.024 | 1 / 0 |
| `presentation:mesh-upload` | 0.946 / 3.218 / 4.979 | 0.946 / 3.877 / **15.890** | 0 / 1 |
| `presentation:text-load` | 1.329 / 1.944 / 2.960 | 1.839 / 2.311 / 2.650 | 0 / 0 |
| `presentation:text-load-refill` | 0.930 / 1.653 / 1.912 | 1.386 / 2.111 / 3.671 | 0 / 0 |
| `engine-render:sprites-load` | 3.079 / 4.562 / 5.216 | 3.111 / 5.193 / 5.708 | 0 / 0 |

**Acceptance 1 is met.** With no override the four host rows pass at 128 warm-up and 1,024 measured frames:
zero hitches, zero managed bytes, `presses`/`responses` 64/64 on every row, `publicationWaits` and `simWaits`
zero, the applied rate equal to the requested one, and a held tick of 146.241, 112.136 and 113.560 ms on the
three running rows (`presentation:host-paused` holds no tick by definition). The same four rows passed again in
a second window earlier in the session (medians 0.038-0.040 ms, maxima 3.385-3.981 ms), so this is not one
lucky run. T5's busy-PC `host-10` miss (37.556 ms, one hitch) did not reproduce in either window: it was
machine load, which answers T5's follow-up.

**Acceptance 3 is met, and needed a change.** Before this session only the host rows named the driver: the
drawn rows' only report is the frame report, which carried no backend at all, so a `mesh-load` or `text-load`
run could not show what drew it. `FrameReport` now carries `Backend` and `Device`, read from
`App.GpuBackend`/`App.GpuDevice` once in the `Renderer` constructor (fixed for the renderer's life, so a frame
pays nothing) and written into `ToJson`. Every row in the table above reports
`"backend": "direct3d12", "device": "NVIDIA GeForce RTX 3090"`, and `produced` now reads e.g.
`10610000 instances over 1061 frames on direct3d12, NVIDIA GeForce RTX 3090`.

**Acceptance 2 is not met: one drawn row per run breaks its maximum.** Measured, not guessed:

- Ten solo `presentation:mesh-load` runs: six failed the 13.9 ms maximum (14.810, 17.478, 197.477, 13.943,
  85.915, 43.293) and four passed (8.160, 12.421, 9.594, 12.483). The median never moved: 0.980-0.984 ms.
- Five runs of the four drawn rows alternating with Vulkan, and three more pairs in quiet windows: in the calm
  pairs Direct3D 12 peaks at 5.02-16.95 ms on the mesh rows where Vulkan peaks at 1.51-8.39 ms. Vulkan's three
  solo `mesh-load` runs: 7.721, 8.394, 8.341 ms, zero hitches.
- The spike rotates between rows rather than belonging to one scene: `mesh-load` in one run, `mesh-upload`
  (15.890 ms) in the quiet acceptance run above, `text-load` (46.094 ms) in a loaded one.
- It is not the fence watcher. In the failing quiet runs `fenceObservation.longestDelayMilliseconds` is
  0.0005-0.0074 ms, so the engine saw each completion at once and the gap is real GPU completion. CPU time to
  submit is the same on both drivers (0.50-0.83 ms).
- It is not a regression of this goal. At `82888504` `mesh-load` already peaked at 43.298 ms with one hitch on
  a quiet machine. The fix improved the row (43.298 -> 5.024-17.478 ms) without removing the spike.

This is the `execute` tail T2 recorded, T3 left to T4 and T4 asked T6 to confirm: it does not stay out of the
maxima. The remedies are the three Q2 already lists (prefer Vulkan on Windows, keep Direct3D 12 and report
upstream, or change the budget), all of them the owner's. Q2 is updated with these numbers instead of a new
question, because it is the same decision. T6 stays open behind it.

**On machine load.** The PC was never idle: other agent sessions ran test bursts throughout (1 to 25
`testhost` processes), and the owner's game holds a GPU context. Under a burst both drivers collapse equally
(Direct3D 12 maxima 40-200 ms, Vulkan 27-83 ms, with `fenceObservation.longestDelayMilliseconds` up to 38.467
ms, i.e. the watcher thread itself starved), so loaded runs say nothing about either driver. Every number above
comes from a window with at most one other `testhost` alive; all runs, including the collapses, are in
`tmp/t6/` (git-ignored).

**What I looked at beyond the tests.** The `--json` report of all nine rows: `backend`, `device`,
`framesInFlight`, `presses`/`responses`, `publicationWaits`/`simWaits`, `requestedRate` against `appliedRate`,
`fenceObservation` (frames, mean and longest sighting delay), `unfinishedFrames`, `drawCalls`, `batches`,
`meshInstancesDrawn` and the per-pass breakdown, plus `produced` for every drawn row. That is how the
backend gap, the watcher-starvation signature and the rotating spike were all found.

**Notes for review.** `src/Economicon.Render/PublicAPI.Unshipped.txt : changed` - the drawn rows' only report
is the frame report, and acceptance 3 requires every report to name its backend, so `FrameReport.Backend` and
`FrameReport.Device` are declared and the implicit public parameterless constructor (which cannot set them) is
gone.

**Evidence.** `scripts/check.ps1`: `GREEN in 69.8s` (build 28.2s, fast tests 38.5s, guard scan 3.1s).
`dotnet test tests/Economicon.Render.Tests --filter "FullyQualifiedName~ToJson_OfAFrameReport"`: 2 passed. The
new test `ToJson_OfAFrameReport_NamesTheBackendAndTheDeviceTheFrameWasDrawnOn` was red before the change
(`GetProperty("backend")` threw) and asserts the report's backend equals the app's and is not empty, so it
fails if the renderer ever stops passing the device through.

**Follow-ups.**
- The host report now names the backend twice: `HostLoad.Report()` writes a top-level `backend`/`device`/
  `sdlVersion` trio and the nested frame report writes its own pair. Left as it is, because the top-level trio
  also carries `sdlVersion`, which the frame report has no business knowing.
- `presentation:text-load`'s median on Direct3D 12 sits close to its 2 ms budget and wanders: 1.290, 1.345,
  1.374, 1.839 and 2.104 ms over the five after-runs here, failing the median once at 2.104 ms, against 1.329
  ms in the one before-run. The spread is wider than the fix could explain, so it is run-to-run variance on
  this machine rather than a regression; worth a look when Q2 is answered.
- `FenceTrace` is still temporary and still carries two public API declarations; the goal must end with it
  removed or kept deliberately.

**No workable task is left.** T7 (`Repeat the rows on Vulkan and keep the unchanged game green`) depends on T6,
and T6 is parked on Q2, so the goal waits on the owner's answer. The Vulkan evidence Q2 needs is already in the
Q2 update and in the T6 entry above (five interleaved A/B runs plus three solo `presentation:mesh-load` runs);
T7 is the full-length repeat of all nine rows, which only makes sense once the answer says whether Vulkan
becomes the default on Windows. Health is `stuck`.

## Orchestrator note (2026-12-22): Quiet-PC acceptance numbers, Q2 answered, T6 unblocked

The owner left the PC idle, and every other agent process was suspended. Release `econ.exe`, processors 16-31 at
low priority, RTX 3090, offscreen 2560x1440. Raw reports: `tmp/quiet-default/` and `tmp/quiet/` (git-ignored).

**Direct3D 12 with no override** (`SDL_GPU_DRIVER` unset; every report names direct3d12). 39 of 39 runs passed:

| Row | Runs | Median ms | Worst p99 ms | Worst max ms | Hitches |
|---|---|---|---|---|---|
| host-10 | 3/3 | 0.037-0.038 | 1.87 | 3.3 | 0 |
| host-20 | 3/3 | 0.036-0.044 | 2.07 | 3.5 | 0 |
| host-40 | 3/3 | 0.038-0.042 | 1.93 | 3.4 | 0 |
| host-paused | 3/3 | 0.037-0.041 | 2.00 | 3.5 | 0 |
| mesh-load | 33/33 | 0.979-0.994 | 2.89 | 4.7 | 0 |
| mesh-upload | 3/3 | 0.945-0.946 | 3.05 | 5.2 | 0 |
| text-load | 3/3 | 1.160-1.173 | 1.81 | 2.2 | 0 |
| text-load-refill | 3/3 | 0.835-0.846 | 1.41 | 2.0 | 0 |
| sprites-load | 3/3 | 2.797-2.871 | 3.46 | 5.0 | 0 |

Zero managed bytes on every row except text-load-refill, which allocates by design (its own row allows it).
Commands, from this worktree: `econ bench presentation --only presentation:<row> [--only ...] --json` and
`econ bench engine-render --only engine-render:sprites-load --json`.

**Direct3D 12 against Vulkan, each selected explicitly, alternating.** Direct3D 12: all rows passed, mesh-load
13/13 with a worst maximum of 5.5 ms. Vulkan: mesh-load 13/13 (worst max 7.7), mesh-upload 3/3 (7.1), text-load
3/3 (2.7), text-load-refill 3/3 (2.4), sprites 3/3 (5.1), host-paused 3/3 (1.8), all with zero hitches.
Vulkan's three running host rows failed 0/3 each on validity only: medians 0.033-0.036, worst p99 0.27, worst
max 2.1, zero hitches, but 1,024 frames finish in about 41 ms and the row needs a held tick of at least 50 ms.

**For the next session.**
- T6: the runs above are its evidence. Add the "before" numbers beside them from the earlier entries, then pass it.
- T7: make the running host rows last long enough on a driver this fast by measuring MORE frames (or extending the
  measured part until the held tick has lasted 50 ms). Never lower the 50 ms or any budget. Then run Vulkan's
  host rows again. The other drawn-row numbers above can be reused.
- The branch is behind main: merge `origin/main` first. CI is now Windows, Linux and ARM Linux on every push, with
  Mac only on main, nightly and by hand.
- Remove `FenceTrace`, or keep it deliberately with the reason written down, before finishing.

## 2026-12-22 - T6: Pass the default Direct3D 12 acceptance runs

**T6 passes.** All nine rows pass on the default driver with no override, and the before/after pair below was
taken on the same idle PC in this session, so both halves are comparable for the first time.

**First, a red CI run fixed.** The full check failed on Windows and Linux at `f7d1aeb7` (run 51168894380) on
`Scenarios_StartedOneAfterAnother_EachGetSdlFromThePassBeforeThem`: `completedFrame` 4 against a `submittedFrame`
of 5. It reproduced here on the first try (locally 3 against 4). The test asserted that a host pass has retired
every frame it submitted, which was true before T4 and is exactly what T4 removed: the pass now keeps a frame
queue (`Renderer.BeginFrame` retires only through `_submitted - FramesInFlight + 1`, `Renderer.cs:170`), and
`HostLoad.Frame` throws if a pressed frame ever waits for its own submission
(`src/Economicon.Cli/HostLoad.cs:150`). On the RTX 3090 the GPU usually finished in time, so the stale assertion
passed by luck; the slower CI renderers made it fail. The test now asserts the invariant the queue actually has:
`submitted` and `completed` both positive (a pass that took SDL but drew nothing retires none) and
`submitted - completed` within `0..HostFramesInFlight`. Red before the change, green after
(`test: bound the host pass's frame queue instead of draining it`). Nothing was loosened: the bound is exact and
fails if the slot bookkeeping ever lets the queue run deeper than the renderer allows. The two `compare-trails`
failures in the same run were only the missing trail uploads from those two failed jobs.

**The commands.** `econ` is `src/Economicon.Cli/bin/Release/net10.0/econ.exe`, built with
`dotnet build -c Release src/Economicon.Cli/Economicon.Cli.csproj`. `SDL_GPU_DRIVER` unset, no command or
constructor override, run from this worktree:

```
econ bench presentation --only presentation:host-10 --only presentation:host-20 \
    --only presentation:host-40 --only presentation:host-paused --json
econ bench presentation --only presentation:mesh-load --only presentation:mesh-upload \
    --only presentation:text-load --only presentation:text-load-refill --json
econ bench engine-render --only engine-render:sprites-load --json
```

The before half is the same three commands from a detached worktree at `82888504` (the last commit before
`5205609c fix: stop the host frame path from draining the GPU queue`), built and run the same way, then
removed. Raw reports: `tmp/t6-final/` (git-ignored).

**Before and after, on an idle PC.** Milliseconds, median / 99th percentile / maximum, zero hitches everywhere.
AMD Ryzen 9 9950X3D, processors 16-31, RTX 3090, offscreen 2560x1440, every report naming `direct3d12`.

| row | before | after | verdict before / after |
|---|---|---|---|
| `presentation:host-10` | 3.211 / 5.011 / 6.738 | **0.047 / 1.897 / 9.442** | fails / **passes** |
| `presentation:host-20` | 2.446 / 3.985 / 5.810 | **0.042 / 2.072 / 5.008** | fails / **passes** |
| `presentation:host-40` | 2.482 / 4.043 / 6.061 | **0.048 / 2.217 / 4.914** | fails / **passes** |
| `presentation:host-paused` | 2.564 / 4.075 / 7.244 | **0.051 / 2.300 / 3.422** | fails / **passes** |
| `presentation:mesh-load` | 0.980 / 2.028 / 3.420 | 0.980 / 2.072 / 3.131 | passes / passes |
| `presentation:mesh-upload` | 0.945 / 2.078 / 3.412 | 0.950 / 4.103 / 6.439 | passes / passes |
| `presentation:text-load` | 1.163 / 1.328 / 1.897 | 1.182 / 1.815 / 2.036 | passes / passes |
| `presentation:text-load-refill` | 0.842 / 1.235 / 1.974 | 0.848 / 1.245 / 2.019 | passes / passes |
| `engine-render:sprites-load` | 2.825 / 4.011 / 5.157 | 2.822 / 3.323 / 4.223 | passes / passes |

The four host rows failed before the fix on their median alone (2.446-3.211 ms against the 2 ms budget) even on
an idle PC, and now sit 50 to 68 times under it. Their budget is `TickBudget(2, 6.9, 13.9)` ms
(`PresentationSuite.Host.cs:26`), so host-10's 9.442 ms maximum is a frame inside the budget, not a hitch: a
hitch is a measured frame over the 13.9 ms maximum (`ScenarioMeasurement.cs:134`). The spike that blocked this
task on a busy PC did not appear in any of the nine rows here.

**Acceptance, item by item.**
1. Four host rows, 128 warm-up and 1,024 measured frames (`HostLoad.Warmup`, `HostLoad.Measured`), no override:
   all four pass, zero hitches, zero managed bytes, `presses`/`responses` 64/64, `publicationWaits` and
   `simWaits` zero, requested rate equal to applied (10/10, 20/20, 40/40, 0/0), and a held tick of 173.168,
   118.461 and 151.494 ms on the three running rows, all over the 50 ms the item asks for (`host-paused` holds
   none by definition).
2. The five drawn rows pass their own workloads and budgets at 1,061 frames each (1,024 measured), zero hitches
   and zero managed bytes. `presentation:text-load-refill` reported 80,462,112 bytes: that row is
   `MayAllocate = true` by design because it thrashes the atlas and reads a font file while it draws
   (`PresentationSuite.TextLoad.cs:100`), and the cached `text-load` row beside it is what holds a frame of that
   scene to no byte at all.
3. Every report names the driver: `lastTick.backend` is `direct3d12` on all nine rows (under `frame` on the two
   text rows, at the top of the row's own report on the others), with `device` `NVIDIA GeForce RTX 3090`, and
   each drawn row's `produced` line ends `on direct3d12, NVIDIA GeForce RTX 3090`.
4. The commands and the per-row before/after numbers are the two blocks above.

**What I looked at beyond the tests.** The `--json` reports of all nine rows: `passed`/`failed`, each row's
`failures` and `againstTheBaseline`, `backend`, `device`, `framesInFlight` (2), `presses`/`responses`,
`publicationWaits`/`simWaits`, `requestedRate` against `appliedRate`, `slowTickMilliseconds`,
`maximumLatencyMilliseconds` (2.486-10.289 ms) and `produced` for every drawn row.

**Follow-ups.**
- The stored baselines predate T4, so the host rows' 99th percentile now reads 389-541 % over them
  (`host-paused` 2.300 ms against 0.359 ms) and `mesh-upload` +97.6 %, all inside budget and reported as
  `againstTheBaseline` notes, never failures. That is the intended shape of the change: the medians fell 17-31 %
  because frames pipeline instead of draining, and a pipelined frame's 99th percentile is the queue's depth, not
  a stall. Re-recording a baseline is the owner's decision, so nothing was touched; it belongs in the summary he
  reads before merging.
- `presentation:text-load`'s median wandering (noted at T5) did not recur: 1.163 ms before and 1.182 ms after,
  against a 2 ms budget.
- `FenceTrace` is still temporary and still carries two public API declarations; finish-goal must remove it or
  keep it with the reason written down.

## 2026-12-22 - T7: Repeat the rows on Vulkan and keep the unchanged game green

**T7 passes.** All nine acceptance rows pass on Direct3D 12 and on Vulkan, each driver selected explicitly, with
zero hitches, zero managed bytes on every row that is judged for them, and every report naming the driver the run
asked for. The pixel and next-frame input checks pass at 10, 20 and 40 ticks per second and while paused on both
drivers. `../tradegame-game` builds against this worktree and its full check is green with no file changed there.

**What the task needed in code** (both committed before this entry, with their tests red first):
- `test: measure the host rows long enough for the held tick on any driver` (`f022a32a`). Vulkan draws a host
  frame in 39-42 us, so the 1,024 measured frames T5 set finished in 40-43 ms, short of the 50 ms the held
  simulation tick must last; the three running host rows failed on that validity rule, not on time.
  `HostLoad.Measured` is now 2,048 frames, which puts Vulkan at 80-86 ms and Direct3D 12 over 100 ms
  (`src/Economicon.Cli/HostLoad.cs:30`). Nothing was loosened: the 50 ms rule and every budget are untouched, and
  the row still fails if the window is short.
- `test: prove a host row ran on the driver its run asked for` (`c3cb27bd`). `HostLoadScenarioTests` now asserts
  the report's `backend` equals `SDL_GPU_DRIVER` when the run sets it, so a run that silently fell back to
  another driver can no longer be read as evidence for the one it asked for.

**Commands, both drivers side by side.** `$env:SDL_GPU_DRIVER = '<driver>'`, then, with the Release `econ`
(`src/Economicon.Cli/bin/Release/net10.0/econ.exe`) from this worktree:

```
econ bench presentation --only presentation:host-10 --only presentation:host-20 --only presentation:host-40 --only presentation:host-paused --json
econ bench presentation --only presentation:mesh-load --only presentation:mesh-upload --only presentation:text-load --only presentation:text-load-refill --json
econ bench engine-render --only engine-render:sprites-load --json
```

**The acceptance pass, side by side** (`tmp/t7-final/<driver>-host|drawn|sprites.json`, git-ignored). Release
`econ.exe`, processors 16-31 at low priority, RTX 3090, offscreen 2560x1440, SDL 3.5.0; every report names the
driver asked for and `NVIDIA GeForce RTX 3090`. 18 of 18 rows passed.

| Row | D3D12 median / p99 / max ms | D3D12 hitches / bytes | Vulkan median / p99 / max ms | Vulkan hitches / bytes |
|---|---|---|---|---|
| host-10 | 0.051 / 0.140 / 3.065 | 0 / 0 | 0.038 / 0.238 / 1.764 | 0 / 0 |
| host-20 | 0.046 / 0.152 / 3.804 | 0 / 0 | 0.038 / 0.098 / 1.705 | 0 / 0 |
| host-40 | 0.043 / 0.121 / 3.988 | 0 / 0 | 0.038 / 0.178 / 1.711 | 0 / 0 |
| host-paused | 0.049 / 0.148 / 4.474 | 0 / 0 | 0.038 / 0.105 / 1.806 | 0 / 0 |
| mesh-load | 0.992 / 2.992 / 4.675 | 0 / 0 | 0.995 / 1.431 / 2.638 | 0 / 0 |
| mesh-upload | 0.959 / 2.897 / 4.323 | 0 / 0 | 0.968 / 1.277 / 2.266 | 0 / 0 |
| text-load | 1.336 / 2.165 / 2.261 | 0 / 0 | 1.304 / 3.399 / 4.682 | 0 / 0 |
| text-load-refill | 0.907 / 1.490 / 2.139 | 0 / 116,001,400 | 1.583 / 2.735 / 6.336 | 0 / 45,463,632 |
| sprites-load | 3.095 / 3.888 / 4.701 | 0 / 0 | 3.472 / 5.769 / 6.190 | 0 / 0 |

Eight of the nine rows allocated nothing. `text-load-refill` is the one row whose bytes no rule judges: it
rasterizes a thrashing atlas and reads a font file while its frames draw, so it is marked `MayAllocate`
(`src/Economicon.Cli/PresentationSuite.TextLoad.cs:100`), and the zero-byte proof for a text frame is the cached
`text-load` row and the fast allocation test beside it. Its bytes differ between the drivers because the two
rasterize different amounts before the atlas settles; neither number is judged.

**The host rows' validity, on both drivers.** Per row: 2,178 or 2,179 frames submitted and exactly as many
completed, measured window 87.7-138.9 ms (the rule is at least 50), held tick 102.2-194.3 ms on the three running
rows and 0 while paused, requested rate equal to applied rate (10/10, 20/20, 40/40, 0/0), 128 presses made and 128 answered,
`publicationWaits` and `simWaits` zero, worst press-to-response latency 0.15-4.51 ms, two frames in flight. The drawn rows measured
1,061 frames each.

**The pixel and input checks on both drivers.** `SDL_GPU_DRIVER=vulkan dotnet test tests/Economicon.Cli.Rendering.Tests -c Release`:
44 passed in 18 s. `SDL_GPU_DRIVER=direct3d12 dotnet test tests/Economicon.Cli.Rendering.Tests -c Release --no-build`:
44 passed in 54 s. That project holds `HostGpu(10|20|40|0)`, so both drivers were covered at all three speeds and
while paused, and the new backend assertion proves each run really got the driver it asked for.

**The unchanged game repo.** `$env:EngineRoot = 'C:/Users/Trenton/source/repos/economicon--m4-d3d12-frame-budget/'`
then `pwsh -NoProfile -File scripts/check.ps1 -Full` in `../tradegame-game`: `GREEN in 32.5s` (build 17.3s, tests
(all) 14.9s, guard scan 0.3s). `git status --porcelain` there was empty before and after, and its
`src/Game/obj/project.assets.json` and `Game.csproj.nuget.dgspec.json` name this worktree, which is how the run
is known to have built against it. `EngineRoot` was removed from the environment afterwards.

**Passes taken while the PC was busy do not count, and none was used.** Q1's answer ("judge speed only when the
machine is quiet") decides what the three later passes mean. Passes 2 and 3 were taken while other agent
sessions were building and testing in sibling worktrees (267, then 85 `dotnet` processes) and pass 4 while the
owner was playing a game on this PC (two `eldenring` processes using about 19% of all 32 processors). All three
failed, on both drivers equally, and on rows this goal never touched (`vulkan sprites-load` reached a 616 ms
frame in pass 4). The same binary had passed every row minutes earlier in pass 1, so the failures are the
machine, not a regression. No budget was loosened and no baseline re-recorded. The lesson is in the runner:
`tmp/t7-final/bench-quiet.ps1` now waits on the gate's own load measure (`Get-OtherProgramsLoad` at or below
the 10% share `check.ps1` uses) instead of only looking for build processes, so a pass starts only when the
rule that judges it would also call the PC quiet.

**The full gate, before and after the fix.** Both runs were taken on this shared PC, so they measure the same machine,
not the same quiet. Before the fix, at `82888504` (T4's parent) in a detached worktree at
`tmp/t7-prefix`: `RED in 1,909.3s` (build 157.0s, tests (all) 1,743.8s, guard scan 8.4s,
`tmp/t7-final/full-before.log`). After, at `06058cad` here: `RED in 1,638.6s` (guard scan 8.8s,
`tmp/t7-final/full-after.log`). The fix costs the gate nothing; if anything the later run is 4.5 minutes
shorter. Neither run is green, and in both every failure is the same thing: a two-minute subprocess timeout
inside the quality tests (the base build, the Release `econ` build, a nested `check.ps1`) while 69 `dotnet`
processes from sibling agent worktrees and the owner's game shared the machine. Not one failure is a rendering
row, a budget or an allocation; the rendering project passes 44 of 44 on both drivers minutes either side of
these runs. A green full gate here needs a quiet window and belongs to `finish-goal`, which runs it once at the
end; this entry records the two times the acceptance item asks for.

**`m4-frame-bench` must measure the default driver.** The next goal's benchmark rows have to be taken with
`SDL_GPU_DRIVER` unset, which on Windows means Direct3D 12 (Q2's answer keeps it the default). Vulkan is a
comparison, not the baseline: it draws a host frame in 39-42 us against Direct3D 12's 43-51 us, so numbers taken
on it would not describe what a player gets. Whatever `m4-frame-bench` records as a baseline must come from the
default driver, with the backend field of each report checked, the way `HostLoadScenarioTests` now checks it.

**Notes for review.** T7's two commits touch `src/Economicon.Cli/HostLoad.cs` and
`tests/Economicon.Cli.Rendering.Tests/HostLoadScenarioTests.cs` and add no note of their own. The fast check
still lists `src/Economicon.Host/PublicAPI.Unshipped.txt : changed` and
`src/Economicon.Render/PublicAPI.Unshipped.txt : changed`, both carried from T2 to T6 and explained in those
entries; they stand or fall with the `FenceTrace` decision below.

**Follow-ups.**
- `FenceTrace` is still temporary and still carries two public API declarations. `finish-goal` must remove it or
  keep it deliberately with the reason written down; the two public API notes go away with it.
- The stored host baselines predate T4's fix, so a host p99 still reads as an `againstTheBaseline` note (never a
  failure). Re-recording them is the owner's call, not an agent's.
- CI is red at `06058cad` on a test this goal does not touch:
  `Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget` wanted under 100 ms and
  measured 118.6 on the hosted runner. The same commit's parent was green and `06058cad` changes only `work/`
  docs; the test passes here in the local full gate. It is a hosted-runner speed flake, not a regression, and
  belongs to whoever owns that budget.
- The full gate's two-minute subprocess timeouts (base build, Release build, nested `check.ps1`) are what fail
  first when the PC is shared. They are not speed budgets, so Q1's rule does not cover them; a goal that cares
  about gate time on a busy PC should raise them deliberately.

## Adversary round 1 (2026-12-23)

**Verdict: SHIP.** Reviewed at `13b212ed` in its own worktree. It reproduced the miss at the merge base
`0ff69c45` (all four host rows failing: median 3.06-3.53 ms, p99 37-62 ms, maximum 129-251 ms, 24-44 hitches
each, plus the latency fault), measured the whole presentation suite at HEAD on a quiet PC (9 of 9 rows pass,
zero hitches, zero managed bytes, host medians 0.045-0.050 ms, maxima 3.18-3.77 ms), and ran an alternating
driver A/B (vulkan, direct3d12, vulkan) on three rows, 9 of 9 passing. The two-driver acceptance therefore
reproduces independently of this file.

**Its one finding, fixed here.** Q2 in questions.md carried two `**Answer:**` blocks, and the stale first one
told the owner "the budget is unchanged and is NOT met. T6 and T7 stay blocked", which the T6 and T7 runs
disprove and which the correct block immediately below contradicts. The stale block is deleted. No code
changed; no second review round is needed for it.

**Its notes, and what each got.**
- *`FenceTrace`'s keep-or-remove was never resolved, though nine entries said it must be.* Resolved as
  assumption A4 above: it stays, off by default, because the `execute` tail Q2 leaves open is still live and
  `m4-frame-bench` takes its baselines on the same default driver.
- *A surviving mutation: changing `CompletedTimestamp(_attributed)` to `CompletedTimestamp(report.CompletedFrame)`
  in `src/Economicon.Host/GameHost.Frames.cs:93` leaves all six `HostGpu` rows green, so no test pins a latency
  to its own completion timestamp.* Agreed and recorded as a follow-up, not a task: the error is bounded and
  one-directional (it reports a longer latency, never a shorter one), so it cannot turn a missed response into
  a passing one, and the submission-number correlation that the goal's own acceptance rests on is separately
  pinned by `PipelinedFramesAttributeEachResponseToItsOwnSubmission` and by the mutation below that does fail.
- *`Renderer.CompletedTimestamp` can read a `slot.Finished` the watcher has just rewritten for a later frame
  when `frame == _retired`.* Same reasoning: the race inflates the reported latency and never hides a miss.
  Follow-up.
- *`--frames-in-flight` and `--trace-fences` appear in no usage line.* Follow-up; they are agent-facing
  diagnostics and `econ bench presentation --help` is the place for them.
- *`Frame_AfterFrameOnTheSameTarget_AllocatesNothing` omits the `(3, true)` case; attaching a trace mid-run
  reports one garbage frame; a traced run emits about 1 MB of JSON.* Follow-ups, none on a path the goal's own
  use reaches.
- *The host rows report `againstTheBaseline` of +50 % median and +530-590 % p99 against the stale pre-fix
  baselines (down from +3,700 % before the fix).* Already a follow-up; re-recording a baseline is the owner's.
- *CI never runs `bench presentation` (no GPU on the runners), so these budgets are enforced only locally.*
  Pre-existing and outside this goal; `m4-frame-bench` owns it.

**What it confirmed rather than took on trust.** That `Measured = 2048` dilutes nothing (a hitch count is
absolute, a maximum is a maximum, 2,048 exceeds the goal's 1,024, and 128 warm-up plus a press every 16th
measured frame is exactly the 128 presses the rows assert against 128 responses); that A3's replacement
correlation proof is as strong as the drain it replaced, shown by shrinking the attribution rings from
`FramesInFlight + 1` to `FramesInFlight`, which fails all six `HostGpu` rows with "A response was still
unattributed when the next arrived."; that `MayAllocate` on `text-load-refill` predates the goal
(`git show origin/main:src/Economicon.Cli/PresentationSuite.TextLoad.cs`); that `benchmarks/baselines.jsonl`
is untouched and no process file changed; and that every failure in the red full gate is a subprocess timeout
or a load flake rather than a rendering row, a budget or an allocation.

**Its three risks.** (1) Every drawn and host maximum breaks 13.9 ms when this PC is busy, at the merge base
and at HEAD alike, so the budget is demonstrated on a quiet machine only; nothing here regresses it, but a
future "144 fps while agents work" claim would not hold as stated. (2) The Done-when item asking for a green
local `-Full` rests on CI plus the fast gate, not on a green local full run (see the gate note below).
(3) HEAD's own CI run was still going when it checked.

## finish-goal (2026-12-23): the two full-gate runs, and why the slow tier is red for no reason of this goal's

Two `pwsh -NoProfile -File scripts/check.ps1 -Full` runs at this goal's final code, on this PC:

| Run | Other `dotnet` processes | Build | Tests (all) | Guard scan | Result | Failures |
|---|---|---|---|---|---|---|
| Busy | 234 | 173.0s | 1,909.0s | 3.7s | `RED in 2,085.7s` | 13 |
| Quiet (1 % CPU at the start) | 35, idle | 51.5s | 1,195.0s | 2.8s | `RED in 1,249.3s` | 5 |

Every failure in both runs is a subprocess timeout, not an assertion: `dotnet build ... was stopped after
00:02:00` in `BaseBuildCache.Run` and `Economicon.Quality.Tests.RunningCommand.WaitAsync`, plus (busy run
only) the five-minute nested `check.ps1` one and two CLI control-stream flakes. None is a rendering row, a
budget, an allocation, or any behaviour this goal touched. The guard scan is green in both and lists the same
two notes, `src/Economicon.Host/PublicAPI.Unshipped.txt` and `src/Economicon.Render/PublicAPI.Unshipped.txt`
(reasons in the T2 entry; they belong to the `FenceTrace` and `FenceObservation` declarations, kept
deliberately by A4).

**Why a quiet PC is not enough.** The five tests that failed in the quiet run pass 5 of 5 when run on their
own: `dotnet test tests/Economicon.Quality.Tests -c Release --no-build --filter
"FullyQualifiedName~EconsReleaseBuild|FullyQualifiedName~BaselinesCannotBeRead"` — `Passed! Failed: 0,
Passed: 5, Duration: 1 m 25 s`. One of those builds therefore spends 71 % of its two-minute allowance with the
whole machine to itself, and the slow tier runs its other test projects alongside it. A warm incremental
Release build of the same project takes 20 s here (`dotnet build src/Economicon.Cli/Economicon.Cli.csproj
--configuration Release --output tmp/timing-probe-a`, exit 0, 20 s), so what crosses the limit is the cold
restore in a fresh temp worktree plus the gate's own parallelism. The limit is a liveness guard against a hung
build, not a speed budget.

**Not taken in this goal.** Raising it to get a red check green is the workflow's "weaken a check to get
green", and neither `scripts/` nor the quality tests' timeouts are in this goal's scope. Parked as Q3 with the
numbers above. The adversary reached the same conclusion independently, verifying each failure rather than
accepting the claim, and still returned SHIP.

**What the green evidence for this goal actually is:** the fast gate green at this commit; CI green on the last
commit that changes code, `c3cb27bd`; `tests/Economicon.Cli.Rendering.Tests -c Release` 44 of 44 on both
drivers; the full presentation suite 9 of 9 on the default driver with zero hitches and zero managed bytes,
reproduced by the adversary in its own worktree; and `../tradegame-game`'s own `check.ps1 -Full` green in
32.5 s against this worktree (T7).
