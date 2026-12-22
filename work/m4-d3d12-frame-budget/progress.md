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
