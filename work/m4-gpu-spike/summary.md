# A first test of the graphics library

## For the owner
**What changed for you:**
- The graphics library draws a first picture, identical on Windows, Linux and Mac
- It also works in the build games ship as, and uses no new memory per frame
- The graphics library is kept; the test found nothing it cannot do

**Before you merge:**
- Three questions were answered for you overnight; read the answers and reverse any you disagree with
- The Mac build server leaves out the tests that draw; a small program checks drawing there instead
- If the Mac check on the pull request shows cancelled, re-run it; the queue dropped it twice

## Details

**Status: ready for you.** Adversary verdict **SHIP** on the second round. 11 tasks, all passing.
`pwsh -NoProfile -File scripts/check.ps1 -Full` on `10b42e1`: **GREEN in 184.6s** (build 22.5s, tests (all)
160.5s, guard scan 1.5s).

**CI.** All four jobs (windows, ubuntu, macos, native-aot) are green on `10b42e1`
([run 48336067267](https://github.com/tgg12321/economicon/actions/runs/48336067267)) and on `45fb9d4`, the last
commit that changes anything CI builds
([run 48334637756](https://github.com/tgg12321/economicon/actions/runs/48334637756)). Every commit after
`10b42e1` changes files under `work/` only. On the two that followed (`2bb2a9e`, `e0b62ab`; runs 48337108885
and 48338956933) windows, ubuntu and native-aot are green and GitHub's hosted queue cancelled the macOS job
after 100 and 91 minutes without starting it ("The job was not acquired by Runner of type hosted even after
multiple attempts", 0 steps). Re-running a job is yours (`gh run rerun` is outside what agents may run); the
finishing commit's push starts a new run, and the pull request shows it.

**Full gate time, before and after** (goal.md *Performance*, developer loop). Before, at planning: 97.0 s
(build 3.0 s warm, tests 93.6 s). After, at T10: 105.7 s (build 13.6 s, tests 90.5 s); round 1 measured 105.5 s
and 104.4 s. The four new test projects add no test time that can be told from run-to-run spread. Today's
184.6 s (and the adversary's 187.2 s) were taken with the PC at 57 % CPU from other programs, sampled with
nothing of this goal's running; the only change since the 105 s runs is one 0.4 s test. The fast gate: 9.7 s at T10.

## What was built

**Two presentation projects.** `src/Economicon.Platform` holds `App`, the one instance that owns SDL's
process-wide state and the GPU device (no statics of our own; a second live `App` is refused; `Dispose` releases
the device and shuts SDL down; an SDL failure throws `PlatformException` with SDL's text). It reports
`GpuBackend`, `GpuDevice` and `SdlVersion`. `src/Economicon.Render` references it and holds the spike's types:
`OffscreenTarget` (clear, read back, frame timing by fence) and `TexturedQuad`, with `CompiledShader` loading
the form the device's backend needs. No SDL type is in either public API. `ppy.SDL3-CS` 2026.1002.1 (MIT, no
dependencies, SDL3's own native library per platform) is one line in `quality/Packages.props`.

**The clear, the readback and the quad.** An offscreen target is cleared, downloaded and checked on every
pixel at 160×90 (fast) and 2560×1440 (slow). One HLSL vertex and fragment pair is compiled by SDL_shadercross
to DXIL, SPIR-V and Metal's source; the compiled forms are committed and embedded, and a PC that has the tool
rebuilds them at build time. A textured quad (a 4 by 2 checkerboard made in code, sampled nearest) is drawn
and checked on every texel. Both loops allocate exactly 0 bytes per frame.

**The render smoke program.** `src/Economicon.RenderSmoke` runs both at 2560×1440 on its own main thread and
writes a JSON report: SDL version, backend, device, every pixel check with the SHA-256 of the bytes read, bytes
per frame, and each measured frame's CPU submit time and frame time. Exit codes follow `econ`'s. It is kept
(A9): on macOS it is the only thing that can draw.

**Three systems, one picture.** The quad's checksum `45fe6c2f…c1d23e18` is the same on five backend and
device pairs: Direct3D 12 and Vulkan on this PC's RTX 3090, Direct3D 12 on the Windows runner's software
device, Vulkan on the Linux runner's Mesa llvmpipe, Metal on the macOS runner. The NativeAOT build publishes
with 0 warnings for `win-x64` (this PC) and `linux-x64` (CI) and draws the same pixels as the regular build;
no warning comes from inside the package.

**An architecture test.** `PresentationArchitectureTests` (fast): the five headless projects reach no
presentation project, neither presentation assembly carries the sim-tier stamp, names an SDL type in its
public API or has a static field of its own.

**Two research records.** Frame timing: SDL_gpu has fences and nothing else; a frame's time is taken where
its fence signals (1000 full-target clears measure 13.5 ms against 0.64 ms of submit time). GPU priority:
Windows lets a process lower its own GPU scheduling class with one call and no special rights
(`D3DKMTSetProcessSchedulingPriorityClass`); at idle class a stand-in game's median frame went from about
6.2 ms to 5.4 ms (4.5 ms alone) and the agent's process lost about a third of its throughput. Nothing is
applied: `scripts/agent-job.ps1` is yours, and the record (progress.md, T6) says what applying it would take.

**`quad-spike` on this PC** (Release, offscreen 2560×1440, 16 frames, PC in use; no budget judged, no baseline
recorded): frame time median 2.3 to 3.2 ms on Direct3D 12 and 3.1 to 3.2 ms on Vulkan, CPU submit 0.02 to
0.04 ms, 0 bytes per frame. The frame is the 14.7 MB download and its copy, not the drawing.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.RenderSmoke --                      # exit 0, prints the report
dotnet run -c Release --project src/Economicon.RenderSmoke -- --gpu-driver vulkan  # the same through Vulkan
dotnet run -c Release --project src/Economicon.RenderSmoke -- --gpu-driver no-such-driver --size 160x90   # exit 3, SDL's error in the report
```

The report goes to `runs/render-smoke/report.json` unless `--report <file>` names another. Each CI job
uploads its own as the artifact `render-smoke-report-<os>`.

## Adversary

Two rounds, each in its own detached worktree, neither touching this branch.

- **Round 1: FIX FIRST**, one finding: no test held "a driver named to `App` wins over `SDL_GPU_DRIVER`"
  (the existing test passed with the override priority removed). It became T11, a test that fails on that
  mutation and restores the shell's value.
- **Round 2: SHIP**, no findings. The new test fails on the mutation with the variable unset and with
  `SDL_GPU_DRIVER=vulkan`, leaves SDL's environment as it found it (probed directly), and the diff since
  round 1 touches no `src/`, `quality/`, CI or process file. Its four notes are follow-ups below.

**Disagreements with the adversary:** none.

**Not run by anyone:** a smoke run at 5120×2880 or 7680×4320 (the adversary's command was refused by its
session's permission check; the goal sets no budget there).

## Owner questions, answered under your overnight delegation

All three were answered on 2026-12-09 by the orchestrating session, not by you, each with the recommended
choice. Full text and sources in questions.md.

| | Question | Answer applied |
|---|---|---|
| Q1 | May the on-screen parts build on each other in a set order? | Platform ← Render ← UI ← a new `Economicon.Host`; nothing references back; the headless stack references none of them. A departure from design §3 |
| Q2 | Which extra tools may compile the shaders? | Microsoft's DXC binaries (v1.9.2602, at the SHA-256 SDL_shadercross pins), SPIRV-Cross and an SDL3 development kit from their official sources; SDL_shadercross built with Visual Studio's own tools; all under git-ignored `tmp/t9/`, nothing installed; compiled shaders committed, so no runner needs the tools |
| Q3 | What may the build servers use to draw, and what if one cannot? | Linux installs `mesa-vulkan-drivers` per run; Windows and macOS use what they have. macOS cannot create a device off the main thread, so three test projects (`Economicon.Platform.Tests`, `Economicon.Render.Tests`, `Economicon.RenderSmoke.Tests`) are held out of its gate by `.github/macos-gate.slnf` until `m4-sample-ci` at the latest; the render smoke step draws there |

No question is parked unanswered. The shader tools Q2 grants were built in `tmp/t9/` of this goal's worktree
and nothing was installed on the PC; removing the worktree removes them, and the next shader change rebuilds
them with `tmp/t9/build.cmd`'s steps (recorded in progress.md, T9).

## Assumptions (reverse any of them; full text in questions.md)

| | Chosen |
|---|---|
| A1 | The owner questions are written up in the first task, before anything is built, not during planning |
| A2 | Proof that needs this PC or the build servers is recorded run output in progress.md, not a test |
| A3 | Throwaway experiments and downloads live under git-ignored `tmp/` and are not committed |
| A4 | One `App` may be alive in a process at a time; a second is refused with a clear message |
| A5 | With no window, SDL's `offscreen` video driver is used; on macOS Cocoa is tried first (Metal needs it) |
| A6 | A GPU driver named to `App` wins over `SDL_GPU_DRIVER`; with none named, the environment decides |
| A7 | Tests that create a device themselves are slow; fast fixtures share one `App` and are non-parallel |
| A8 | `ReadPixels` waits on the frame's fence; a renderer reading while drawing polls instead (`m4-render-core`) |
| A9 | The render smoke program is kept, as the check that a system can draw at all |
| A10 | A frame's time is taken where its fence signals, in the blocking form for the spike |
| A11 | The report lists the submit time and frame time of each measured frame, not a summary |
| A12 | On macOS, gates that tests start on a copy of the repo use the same filter as the job's gate |
| A13 | Compiled shaders are committed; only a PC that has `shadercross` rebuilds them |
| A14 | The first quad sits in the middle of the target at a fixed size |
| A15 | The program judges every pixel of the quad but those whose centre lies exactly on an edge |
| A16 | SDL_gpu is kept; six limits are carried forward (below) |

## Decision records (progress.md, one line each)

- **T1** the package version: `ppy.SDL3-CS` 2026.1002.1, the newest; it ships a build of SDL's development branch (3.5.0).
- **T2** SDL subsystems: `SDL_INIT_VIDEO` with the video driver hint `cocoa,offscreen`; a windowless device needs video.
- **T2** the shape of `App`: one sealed class, `SDL_Quit` on dispose, one `PlatformException`, the device internal to `Economicon.Render`.
- **T2** GPU fixtures: `[NonParallelizable]`, one `App` per fast fixture; device creation is 0.15 to 0.4 s, seconds on a busy GPU.
- **T3** the colour target: `R8G8B8A8_UNORM`, bytes come back as given.
- **T3** the readback path: a download in a copy pass, wait on that submit's fence, map and copy.
- **T3** the render types: one `OffscreenTarget`; the caller owns the pixel buffer.
- **T4** the spike program: its own project with tests, kept.
- **T4** the report: one JSON object by source-generated `System.Text.Json`; bytes counted by the thread's own counter.
- **T4** CI layout: two steps after the gate under `!cancelled()`, run the program and upload its report.
- **T5** comparing native and regular pixels: SHA-256 of the bytes read, in the report.
- **T6** frame timing: fences, nothing else exists in SDL_gpu.
- **T6** GPU priority (a record, not a choice): possible with one call; nothing applied.
- **T7** where the stamps are taken: the loop's owner stamps start, submit and fence; `OffscreenTarget` keeps no state.
- **T8** macOS's gate: a solution filter passed from `ci.yml`, with `GateSolutionTests` holding it to every project but the three.
- **T9** obtaining SDL_shadercross: built from source on this PC under `tmp/t9/` (31 s); not built in CI.
- **T9** compiling shaders: an MSBuild step that runs when `Shadercross` names the tool; compiled forms committed.
- **T9** loading a shader: embedded resources chosen by backend; a missing form fails naming backend and shader.
- **T9** the quad's types: one `TexturedQuad`, drawn by `OffscreenTarget.DrawQuadAndReadFrame`.
- **T10** checking the quad at any size: whole-number arithmetic, edge-centre pixels in neither check.
- **T10** keep or switch: **SDL_gpu is kept.** No binding gap, no AOT warning, three systems. Limits carried forward:
  1. no GPU timestamps, so time per frame only, not per pass;
  2. on macOS a device exists only on the main thread, so in-process tests cannot draw there;
  3. on Direct3D 12 waiting on fences holds the submit lock, so `m4-render-core` polls a ring of fences;
  4. the package ships SDL's development branch, not a tagged release;
  5. SDL_shadercross has no release and there is no DXC binary for macOS, hence committed shaders;
  6. forced Vulkan on this PC logs a missing `VK_EXT_headless_surface` and still draws right.

## Notes for review (from `check.ps1 -Full`, each with its reason)

- `.github/workflows/ci.yml` (two removed lines and the file): the gate call became a splat so macOS can pass
  its solution filter, and the comment above it grew; added are the Mesa install on Linux, the render smoke
  and upload steps, and the `native-aot` job's publish, run and pixel comparison (T4, T5, T8, T10).
- `.github/macos-gate.slnf` (new): the filter Q3's answer asks for (T8).
- `quality/Packages.props:19`: the `ppy.SDL3-CS` line goal.md grants (T2).
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:16` "skips or retries a test": a false
  match on the word Platform in an assembly name; nothing is skipped.
- The four `PublicAPI.*.txt` files of the two new projects: their declared public members (T2, T3, T7, T9).
- Tests changed along the way, none loosened: T3's allocation loop runs 4+16 frames, not 8+64 (it passed 1 s
  on the Windows runner's software GPU; the assertion is still exactly 0 bytes), and
  `ProjectReferences_ReachedFromATestProject_...` expects `Economicon.Testing` too.

## Follow-ups (none a task)

For you:
- **The GPU-priority record** (progress.md, T6): setting the idle GPU class on the agents' processes is a
  change to `scripts/agent-job.ps1`.
- **Two tests that are not this goal's fail now and then under load:** `RuntimeSettings_AreTheOnesEconRunsWith`
  passes 1 s on a busy PC (seen twice here, green on re-run) and
  `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` failed twice on the Windows runner.
- **The macOS runner queue** held runs for 25 to 50 minutes and cancelled one.

For later children:
- `m4-sample-ci`: the macOS filter holds out whole projects, so two fixtures that need no GPU
  (`CompiledShaderTests`, `RenderReferencesTests`) do not run there; `AppTests` asserts `"offscreen"`, which is
  wrong on macOS once the project runs there.
- `m4-render-core`: `ReadPixels` blocks on a fence and owns one download buffer; `ShaderForm.Of` is a closed
  switch over backend names; `App` holds one device; disposing a target or quad after its `App` throws;
  `PrivateAssets="compile"` on the package would stop a game calling SDL directly; SDL's debug mode is off.
- `m4-meshes-materials`: nothing ties the committed compiled shaders to the HLSL on a machine without the tool.

Small, in this goal's code (nothing in the repo reaches them):
- `--report ""` ends with an unhandled exception, not the usage exit; `--size 1x1` judges 0 pixels under the
  quad and exits 0; a size over about 23,000 pixels a side overflows.
- `App`'s one-at-a-time guard is check-then-act; two threads creating one at once could both pass.
- `Create_AfterAFailedCreate_Works` would leak its `App` if the expected throw stopped happening, and the new
  test's restore asserts inside a `finally` (round 2's notes).
- Where the quad cannot be created the report drops the clear's checks too.
- `PixelCheck.OfOneColour` repeats a test helper in `Economicon.Render.Tests`.

The rest are in progress.md under each task's *Follow-ups noticed*.
