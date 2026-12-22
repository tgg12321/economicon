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
