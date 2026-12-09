# Progress

## 2026-12-09: Planned 10 tasks

Read goal.md, the parent epic (`work/m4-platform-2d/goal.md`: *Owner decides*, *Performance*, the breakdown),
design sections 3, 10 and 11, the workflow doc, `work/README.md`, the `work-task` skill (question and record
formats), `quality/Economicon.props`, `quality/Packages.props`, `quality/protected-paths.txt`,
`quality/TestAssemblyInfo.cs`, the CI workflow, `Economicon.slnx`, the `Economicon.Sim` project and its test
project (the newest pair, the template for a new one), `tests/Economicon.Quality.Tests` (where the existing
reference tests live) and `m1-measurement`'s plan, questions and progress (the shape of a finished goal).

- **Order.** goal.md's *Approach*, step for step. T1 researches and parks the day-one questions and chooses
  the package version; everything depends on it. T2 the two projects, the package, `App` and the architecture
  test. T3 the clear and readback with its allocation test. T4 the spike program, its report and the CI
  attempt, as early as a thing to run exists, because whether runners can render is the largest unknown. T5
  the NativeAOT publish. T6 the two research records (frame timing, GPU priority), T7 the frame-time
  measurement. T8 applies the owner's answer on CI drivers (waits on Q3). T9 the shader and quad (waits on
  Q2). T10 carries the quad into the program, CI and the native build, takes `quad-spike`'s numbers, writes
  the keep-or-switch record and checks `tradegame-game`.
- **Why 10 tasks and not 6 to 8.** Two things push past eight. goal.md's risk *Context size* asks for the
  research (the questions, frame timing, GPU priority) to be planned apart from the implementation, which
  makes T1 and T6 tasks of their own. And the goal waits on two different owner answers, each of which needs
  a task that can sit blocked while the rest goes on (`blocked_by` holds one question): T8 on Q3 and T9 on
  Q2. Folding either into T10 would block the keep-or-switch record on both.
- **Questions.** None is parked by planning: T1 parks them (A1). Their numbers are fixed in the goal's order,
  so T9 is `blocked_by` Q2 and T8 `blocked_by` Q3 from the start. Q1 blocks nothing (work goes on under the
  proposal). Q4 exists only if the package brings in more than SDL3; then T1 blocks the tasks that need it.
- **Owner and open files.** Granted: the one `ppy.SDL3-CS` line in `quality/Packages.props` (T2). Open, each
  with a one-line reason when changed: the four new `PublicAPI.*.txt` files (T2, then T3, T7, T9 as members
  are added) and `.github/workflows/ci.yml` (T4 the report artifacts, T5 the publish step, T8 whatever the
  answer to Q3 grants, T10 the quad). No process file is needed by any task; where the answer to Q3 would
  need one (holding a system's tests out of main's gate), T8 puts that part to the owner.
- **Found while planning.**
  - CI's `check` job runs main's `scripts/check.ps1 -Full` from a detached worktree of `origin/main`, over
    every test project, on all three systems, and a skipped test fails it. So from T2's first push a runner
    with no usable GPU driver turns its job red. That is the evidence Q3 asks for; T2 and T3 do not chase it,
    T4 records it and T8 fixes it with the owner's answer. status.md reads `slowed` from T1 on.
  - Fixtures run in parallel in every test project (`quality/TestAssemblyInfo.cs`), while SDL's
    initialization and the GPU device are process-wide. T2's record decides how GPU fixtures are grouped and
    whether one device is shared per fixture (goal.md: device creation may not fit a 1 s fast test).
  - A test that forces D3D12 or Vulkan by name cannot pass on all three systems, and a test made conditional
    on the system is ruled out. The suite's tests take the backend SDL picks; the forced-Vulkan proof is a
    recorded run on the owner's PC (A2).
  - The allocation tests need the helper's host conditions in the new test project: background collection
    off in the project file and the fixture apart (`work/m1-measurement/progress.md`, T2 and T4).
  - `Economicon.Sim` is on this branch (empty, tier L), so the architecture test can name all five projects
    goal.md lists. The existing reference tests (`SimTierReferenceTests`) are slow because they build a
    project; the new one must be fast, so it reads references without building.
  - The report artifact needs a CI step that runs whatever the test run's result, or a red system uploads
    nothing; and the report must be written even when SDL cannot create a device.
  - The spike program is a new project: `Economicon.Cli` and `benchmarks/Economicon.Benchmarks` must not
    come to reference presentation through it (the architecture test holds that).
- **Planning baseline (full gate, unchanged code, this PC with other lanes and the owner's programs running).**
  `pwsh -NoProfile -File scripts/check.ps1 -Full`, two runs back to back:
  - Run 1: `RED in 267.6s` (build 28.1 s, tests (all) 237.6 s). One failure, in code this goal does not touch:
    `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted(a constant added to EngineInfo)`
    starts a fast gate of its own in a copy of the repo, and that inner gate went red because
    `RuntimeSettings_AreTheOnesEconRunsWith` took 1.7 s against the fast tier's 1 s limit.
  - Run 2: `GREEN in 97.0s` (build 3.0 s, tests (all) 93.6 s, guard scan 0.4 s). The fast gate between the
    two: `GREEN in 36.1s`.
  - So the red is load, not a defect on this branch: the same commit is green minutes later. It matters here
    because this goal's last item is a green full gate. If it shows again at finish, re-run once and record
    both results; do not loosen the limit or touch the test (that is the owner's). **Follow-up for the
    owner's list:** a fast test near the 1 s limit, run inside a slow test's inner gate, fails the full gate
    on a busy PC.
  - The number to compare with at the end is run 2: 97.0 s.

## 2026-12-09: T1, the day-one questions and the package version

Research only: nothing under `src/`, no package line, nothing installed, no owner file touched. Q1 (the
project references), Q2 (the shader compilers) and Q3 (the CI drivers) are parked in `questions.md`, each with
its owner layer and technical fields. No Q4: the package brings in nothing beyond SDL3 (record below). T9 stays
`blocked_by` Q2 and T8 `blocked_by` Q3; Q1 blocks nothing. status.md reads `slowed`.

### Decision: which `ppy.SDL3-CS` version (T1, 2026-12-09)
**Options:** (a) 2026.1002.1, the newest on NuGet (the flat-container index ends
`…, 2026.623.0, 2026.629.0, 2026.722.0, 2026.1002.1`) and the version goal.md was drafted against. (b) An
older one (e.g. 2026.722.0): no reason found to prefer it; the package has no stable/prerelease split (every
version is an "Automated release" of the bindings with an SDL build inside), so older only means an older SDL.
**Sources:** https://api.nuget.org/v3-flatcontainer/ppy.sdl3-cs/index.json and
https://api.nuget.org/v3-flatcontainer/ppy.sdl3-cs/2026.1002.1/ppy.sdl3-cs.2026.1002.1.nupkg, downloaded into
the new empty folder `tmp/t1/ppy-sdl3-cs-2026.1002.1/` (A3) and read as a zip, nothing run. SHA-512 of the
`.nupkg`: `31F4869D6F14B624…C51E05353BE`.
**Chosen:** (a) `ppy.SDL3-CS` 2026.1002.1. T2 adds the one line to `quality/Packages.props`.

**What the package holds, read from the `.nupkg` itself:**
- **Licence:** `<license type="expression">MIT</license>` in `ppy.SDL3-CS.nuspec` ("Copyright (c) 2024 ppy Pty
  Ltd"; repository https://github.com/ppy/SDL3-CS at commit `442a5a2346600f574f654e95a12d6bf4305a4732`). SDL3
  itself is zlib-licensed (https://raw.githubusercontent.com/libsdl-org/SDL/main/LICENSE.txt). Both are
  AGPL-compatible.
- **NuGet dependency groups:** two, both empty: `net8.0` and `net8.0-android34.0`. No dependencies.
- **Managed library:** `lib/net8.0/SDL3-CS.dll` (363,008 bytes) and its `.xml`; an Android flavour under
  `lib/net8.0-android34.0/` (`SDL3-CS.dll`, and `SDL3-CS.aar`, SDL's own Android glue) that a `net10.0` desktop
  build does not select. It targets net8.0, so its AOT and trim behaviour is unproven here (T5).
- **AOT and trimming (added by T5):** proven. A program that uses the package publishes with NativeAOT for
  `win-x64` (this PC) and `linux-x64` (CI) with 0 warnings, trim and AOT warnings being errors, and none comes
  from inside `SDL3-CS.dll` even with per-assembly warning folding off. The native binary draws the same pixels
  as the regular build. The record is under T5 below.
- **Native libraries under `runtimes/`**, one per platform, SDL3 only: `win-x64`, `win-arm64`, `win-x86`
  (`native/SDL3.dll`); `osx-x64`, `osx-arm64` (`native/libSDL3.dylib`); `linux-x64`, `linux-x86`,
  `linux-arm64`, `linux-arm` (`native/libSDL3.so`); `ios` (`native/SDL3.xcframework`); `android-arm`,
  `android-arm64`, `android-x64`, `android-x86` (`native/libSDL3.so`). No SDL_image, SDL_ttf, SDL_mixer or any
  other library: the package's readme lists those as separate packages.
- This matches what goal.md saw at drafting (MIT, no dependencies, only SDL3's own native library per
  platform), so **no Q4 is parked**.
- **Noted for the keep-or-switch record (T10):** the `win-x64` `SDL3.dll` is stamped file version `3, 5, 0, 0`,
  and SDL's `main` branch reads 3.5.0 today
  (https://raw.githubusercontent.com/libsdl-org/SDL/main/include/SDL3/SDL_version.h). So the package ships a
  build of SDL's development branch, not a tagged stable release. It is still SDL3 itself and nothing beyond
  it; what it means for stability is evidence for T10, and T2 records the version SDL reports at run time.

**What the research for the questions found** (sources are listed in each question):
- SDL_shadercross has no release from libsdl-org, only CI workflow artifacts; from its official source it is
  built. Its own script fetches Microsoft's DXC binaries (v1.9.2602) for Windows and Linux x64 by SHA-256, and
  none for macOS. This PC already has what a build needs (CMake 3.31.6 and Ninja inside Visual Studio 2022, MSVC
  14.44.35207, git), so the recommended choice in Q2 installs nothing.
- SDL's Vulkan backend accepts a software (CPU) device by default and only logs a warning; its D3D12 backend
  has no check that rejects a software adapter; Metal needs a device supporting `MTLGPUFamilyMac2`. The Linux
  runner images list no Vulkan driver; the Windows runner has WARP as part of Windows; nothing is documented
  about Metal on the macOS ARM64 runner. T4's CI attempt turns each of these from expected into measured.
- Native Claude connectors were checked first (owner's global rule): none covers NuGet, SDL or GitHub runner
  images, so the sources are the projects' own pages and files.
- A `gh api` call to read a public release list was refused by the guard (outside the allowed `gh` set); the
  same facts came from the public pages and the downloaded files, and no `gh` call beyond `gh run list` was made.

**Evidence:** fast check `GREEN in 11.2s` at the start of the session (build 6.4 s, fast tests 4.4 s, guard
scan 0.4 s) and `GREEN in 6.3s` after the change. CI on the planning commit: run 48284325854,
`completed success`. The owner layer of Q1 to Q3 was measured against the workflow doc's limits with a
throwaway script (`tmp/t1/measure-owner-layer.ps1`): every heading, decision, reason, label, meaning and
recommendation is within its limit.

**Looked at:** the questions as the owner's board will show them (the plain fields of each `Q` entry, read
back from `questions.md`), and the package's file list and `.nuspec` printed from the `.nupkg`.

**Follow-ups noticed:**
- `ubuntu-latest` is moving from Ubuntu 24.04 to 26.04 (runner-images README); the job log says which image a
  run used. T4 records it with each result.
- Whether `mesa-vulkan-drivers` pulls in the Vulkan loader (`libvulkan1`) was not verified (the package page
  timed out); Q3 asks for both, and T8 installs only what is needed.
- The `shadercross` command line was not read; T9 reads it from `src/cli.c` once Q2 is answered.

## 2026-12-09: T2, the two projects, `App` and the first architecture test

`src/Economicon.Platform` (the `App` instance and `PlatformException`) and `src/Economicon.Render` (empty until
T3, references `Economicon.Platform`), each with its `PublicAPI.*.txt` files and a test project, all four in
`Economicon.slnx`. `ppy.SDL3-CS` 2026.1002.1 is one line in `quality/Packages.props`. Neither project sets
`IsAotCompatible` or `EconomiconSimTier`. The architecture test is `PresentationArchitectureTests` in
`tests/Economicon.Quality.Tests`.

### Decision: which SDL subsystems `App` starts, and whether a windowless GPU device needs video (T2, 2026-12-09)
**Options:** (a) No subsystem, only the GPU device. Not possible: `SDL_GPUSelectBackend` begins with
`SDL_GetVideoDevice()` and fails with "Video subsystem not initialized" when there is none
(`src/gpu/SDL_gpu.c:607-616`). (b) `SDL_INIT_VIDEO` with the system's video driver. The first push showed it
works on the Windows runner and fails on Linux and macOS with "No available video device" (CI run 48288290683):
Linux has no display, and Cocoa's `Cocoa_CreateDevice` returns NULL off the main thread
(`src/video/cocoa/SDL_cocoavideo.m:63`), while NUnit runs tests on worker threads. (c) `SDL_INIT_VIDEO` with
SDL's `offscreen` video driver, asked for with `SDL_HINT_VIDEO_DRIVER`. It is created only when the hint names
it (`src/video/offscreen/SDL_offscreenvideo.c:54-70`), needs no display, has no main-thread check, and loads
Vulkan itself (`SDL_offscreenvulkan.c`: `vulkan-1.dll`, `libvulkan.so.1`, MoltenVK). SDL's `dummy` driver was
tried too: Vulkan fails with it ("SDL_HINT_GPU_DRIVER vulkan unsupported!").
**Sources:** https://raw.githubusercontent.com/libsdl-org/SDL/main/src/gpu/SDL_gpu.c,
`.../src/SDL.c` (video implies events, `SDL_Quit`), `.../src/video/SDL_video.c:666-712` (driver selection),
`.../src/video/offscreen/SDL_offscreenvideo.c`, `.../src/video/offscreen/SDL_offscreenvulkan.c`,
`.../src/video/cocoa/SDL_cocoavideo.m`, `.../include/SDL3/SDL_init.h` (all fetched into `tmp/t2/sdl-src/` and
read, nothing run). Experiment on this PC (`tmp/t2/measure`, Release): with `SDL_VIDEODRIVER=offscreen`, D3D12
and Vulkan devices are created (video start 0.1 to 0.3 ms against 12 to 16 ms for the Windows driver); forced
Vulkan logs "Installed Vulkan doesn't implement the VK_EXT_headless_surface extension" and still creates the
device.
**Chosen:** (c) with one exception: `SDL_INIT_VIDEO` (events come with it) with the hint `cocoa,offscreen`
(A5). `offscreen` alone was pushed first (CI run 48290413136) and showed the exception: on macOS
`METAL_PrepareDriver` returns false unless the video device has `Metal_CreateView`
(`src/gpu/metal/SDL_gpu_metal.m:4403-4419`), which only Cocoa has, so there Cocoa is tried first and
`offscreen` is what a worker thread falls back to. SDL tries a comma-separated list in order
(`SDL_video.c:677-697`), and `cocoa` matches no driver on Windows or Linux. The package's SDL reports version
3.5.0, revision `SDL-3.5.0-ea7a2da`, at run time; the sources read are SDL's `main`.

**What CI showed (four pushes; T4 records the full attempt, and the same lines are in question 3):**

| Run | Windows x64 | Linux x64 | macOS ARM64 |
|-----|-------------|-----------|-------------|
| 48288290683, system video driver | green | "No available video device" | "No available video device" |
| 48289766501, the same | green | the same | the same |
| 48290413136, `offscreen` only | device tests pass; job red for `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` | "No supported SDL_GPU backend found!" | "No supported SDL_GPU backend found!" |
| 48292095742, `cocoa,offscreen` (as committed) | green | "No supported SDL_GPU backend found!" | "No supported SDL_GPU backend found!" |

Runs are at https://github.com/tgg12321/economicon/actions/runs/<run>. `native-aot` is green in all four. So: Windows creates a device with nothing installed; Linux now reaches the
GPU stage and stops for want of a Vulkan driver (question 3); **on macOS an `App` can only be created on the
main thread, so no in-process NUnit test can create one there**, whatever is granted. That bears on goal.md's
"run in CI ... through the existing `check` job's test run" for macOS: T4 decides how macOS is reached (the
spike program owns its main thread) and whether the runner's Metal works at all.

### Decision: the shape of `App`, shutdown, the exception, and how `Economicon.Render` reaches the device (T2, 2026-12-09)
**Options, shutdown:** (a) `SDL_Quit` on dispose, one `App` alive at a time, a second refused (A4). (b)
ref-counted `SDL_InitSubSystem`/`SDL_QuitSubSystem`: SDL's header says "You still need to call SDL_Quit() even
if you close all open subsystems" (`SDL_init.h:262`), so SDL would never be shut down as goal.md asks.
**Options, the device for Render:** (a) an `internal` accessor on `App` with `InternalsVisibleTo` for
`Economicon.Render`: no SDL type and no raw handle in a public signature, and a mod draws through Render's
public API, not the device. (b) a public `nint` handle: a raw handle in the public API, which Q1 already rules
out. (c) Render creates the device itself: goal.md puts the device in `App`.
**Options, the exception:** (a) one `PlatformException` whose message is what failed plus SDL's error text;
(b) a type per failure, or an SDL-named type: nothing needs to tell failures apart yet.
**Sources:** the SDL files above; the bindings' signatures read by reflection from the package's
`SDL3-CS.dll` (`SDL_CreateGPUDevice(SDL_GPUShaderFormat, SDLBool, Utf8String)` returns `SDL_GPUDevice*`; all
its types are in the namespace `SDL`, plus an embedded `JetBrains.Annotations`); `src/gpu/SDL_gpu.c:625-641`
and `src/SDL_hints.c:107-114, 258-280` (the hint, which the environment variable fills, is read before the
name; only an overriding hint beats the environment).
**Chosen:** `public sealed class App : IDisposable` with `App(string? gpuDriver = null)`, `GpuBackend` (SDL's
name: direct3d12, vulkan, metal) and `Dispose`; shutdown (a); `PlatformException` (a); device access (a). The
accessor and the `InternalsVisibleTo` line come with their first user in T3: nothing in Render uses the device
yet. The device is created for DXIL, SPIR-V and MSL shaders (SDL offers a backend only for a format the app can
supply: `D3D12_PrepareDriver`, `VULKAN_PrepareDriver`, `METAL_PrepareDriver`), with SDL's debug mode off (it
needs validation layers that are not installed here or on the runners). A named driver wins over the
environment (A6). No binding gap met: every function used exists with the expected signature.

### Decision: how GPU fixtures are grouped (T2, 2026-12-09)
**Options:** (a) each fixture that touches SDL is `[NonParallelizable]`; a fast fixture creates one `App` in
its one-time set-up; tests that create an `App` themselves are slow. (b) every test its own `App`, fast tier.
(c) one `App` per test assembly.
**Sources:** https://docs.nunit.org/articles/nunit/writing-tests/attributes/nonparallelizable.html ("not run
in parallel with anything else") and
https://docs.nunit.org/articles/nunit/technical-notes/usage/Framework-Parallel-Test-Execution.html (the
non-parallel queue has one worker and "no two shifts are active simultaneously"). Measured on this PC
(RTX 3090, Release, `tmp/t2/measure`, eight creations each, GPU at 58 % from other programs):

| Backend | start video | create device | destroy device | `SDL_Quit` | total |
|---------|-------------|---------------|----------------|------------|-------|
| direct3d12 | 11 to 16 ms | 248 to 334 ms | 20 to 24 ms | about 1 ms | 285 to 376 ms |
| vulkan (forced) | 3 to 14 ms | 117 to 126 ms, first 475 ms | 32 to 35 ms | under 1 ms | 153 to 166 ms, first 524 ms |

In three test runs out of about twenty, device creation took 7 to 17 s per `App` for a whole run (other lanes
and the owner's programs share the PC), then 0.3 s again on the next run. A test's own time in those runs was
still under 1 ms when the `App` came from the fixture's set-up, which the gate does not count per test.
**Chosen:** (a) (A7). Seven fast tests, four slow. **For T3:** share one `App` per fixture the same way; the
clear and readback inside a fast test may also stall on a busy GPU, so measure it there.

### The architecture test
`PresentationArchitectureTests` (12 cases, 35 ms): the five headless projects reach no presentation project
through `ProjectReference` items, followed transitively from the project files without building
(`ProjectReferences`); neither presentation assembly carries `SimAssemblyAttribute`; no line of their declared
public API names a type in the namespace `SDL` (the build already fails on an undeclared public member); and
neither has a static field of its own. A later child adds its project's name to `PresentationAssemblies`
and a `ProjectReference` to it in `Economicon.Quality.Tests.csproj`; a new headless project gets a `[TestCase]`.
Options weighed for reading references: project files (chosen: an unused or conditional reference still
counts), the tests' `deps.json` (holds only what the test project references), assembly metadata (the compiler
drops unused references). Not covered: a reference added through an imported props file, and a public type
whose base type is an SDL type (base types are not in the declared API files).

Shown able to fail, by hand, reverted with `git checkout` and never committed: a `ProjectReference` from
`Economicon.Testing` to `Economicon.Render`, `EconomiconSimTier` A on Render, a public
`SDL_GPUDevice* Device` on `App`, and an `internal static readonly` field on `App`:
```
Failed HeadlessProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother("src/Economicon.Testing/Economicon.Testing.csproj")
  Expected: <empty>
  But was:  < "Economicon.Platform", "Economicon.Render" >
Failed PresentationAssembly_CarriesNoSimTierStamp("Economicon.Render")
  Expected: null
  But was:  <Economicon.Core.SimAssemblyAttribute>
Failed PresentationAssembly_HasNoStaticFieldOfItsOwn("Economicon.Platform")
  But was:  < "App.Marker" >
Failed PresentationAssembly_NamesNoSdlTypeInItsDeclaredPublicApi("Economicon.Platform")
  First non-matching item at index [4]:  "Economicon.Platform.App.Device.get -> SDL.SDL_GPUDevice*"
```
`EconomiconRender_DeclaresAReferenceToEconomiconPlatformAlone` was seen red with the reference removed.

**Evidence:** fast check `GREEN in 18.3s` at the end (build 12.5 s, fast tests 5.1 s, guard scan 0.7 s).
`dotnet test tests/Economicon.Platform.Tests`: `Passed: 11` through direct3d12, and `Passed: 11` with
`SDL_GPU_DRIVER=vulkan` in the environment (the test output reads `GPU backend: vulkan`). Render tests
`Passed: 1`, architecture tests `Passed: 12`. Red seen first for each `App` behavior, e.g.
`Dispose_OfTheApp_ShutsSdlDown: Expected: 0 But was: SDL_INIT_VIDEO, SDL_INIT_EVENTS`,
`Create_WithNoWindow_...: Expected: "offscreen" But was: "windows"`,
`Create_WithAGpuDriver_...: But was: "... SDL_HINT_GPU_DRIVER named-elsewhere unsupported!"`.

**Looked at:** the timing program's output above (backend, device name, SDL version), the test output's
backend line under both drivers, and the failed CI logs of the first push.

**Notes for review, one reason each:**
- `quality/Packages.props`: the `ppy.SDL3-CS` line, the package goal.md grants (version from T1).
- The four `PublicAPI.*.txt` files: new projects; `App` and `PlatformException` declared.
- `PresentationArchitectureTests.cs:16` "skips or retries a test": a false match on the word Platform in the
  assembly name `Economicon.Platform`; nothing is skipped.
- `Create_WhenSdlCannotStartItsVideoSubsystem_...` was changed within this task (it now sets its hint at
  override priority) because `App` began choosing the video driver itself.

**Follow-ups noticed:**
- The package's compile assets flow to every project that references `Economicon.Platform`, so a game could
  call SDL directly. `PrivateAssets="compile"` would stop that; for `m4-render-core` or the owner.
- `PresentationAssembly_HasNoStaticFieldOfItsOwn` leaves out compiler-generated types (names starting with `<`).
- SDL's debug mode is off; `m4-render-core` may want it in development builds.
- `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (`ScratchFolderTests`, not this goal's
  code) failed once on the Windows runner (run 48290413136) with an `IOException` on a folder still in use.
  It did not repeat in run 48292095742. For the owner's list.

## 2026-12-09: T3, clear an offscreen target and read it back

`Economicon.Render` gains `OffscreenTarget` (create on an `App`, `Clear`, `ReadPixels`, `Dispose`), and `App`
gains `GpuDevice` (the driver's name for the device) and an internal `Device` that only `Economicon.Render`
sees. Every pixel of a cleared target comes back as the clear colour's own bytes through Direct3D 12 and
through Vulkan, at 160×90 and at 2560×1440, and the clear-and-readback loop allocates 0 bytes per frame.

### Decision: the colour target's format (T3, 2026-12-09)
**Options:** (a) `R8G8B8A8_UNORM`: in SDL's list of formats every backend supports as a colour target; the
bytes read back are red, green, blue, alpha in that order (what a PNG keeps, so `m4-pack-art` needs no swap),
and a clear to `byte / 255` comes back as that byte with no curve in between. (b) `B8G8R8A8_UNORM`: also in the
list, and the order swapchains usually have; a readback would have to swap red and blue for a picture file, and
no swapchain exists in this child. (c) `R8G8B8A8_UNORM_SRGB`: also in the list; the GPU applies the sRGB curve
on write, so a clear colour's bytes do not come back as given and the "known bytes" would be a table. Whether
the renderer draws in linear light is `m4-render-core`'s, not the spike's.
**Sources:** `include/SDL3/SDL_gpu.h` lines 718-772 (the guaranteed formats per usage) and 3255-3258 (a new
texture's contents are undefined until written), fetched from
https://raw.githubusercontent.com/libsdl-org/SDL/main/include/SDL3/SDL_gpu.h into `tmp/t3/sdl-src/` and read.
Experiment (`tmp/t3/look`, Release, this PC): all 256 byte values through every channel come back exact on
both backends.
**Chosen:** (a).

### Decision: the readback path (T3, 2026-12-09)
**Options:** (a) A copy pass with `SDL_DownloadFromGPUTexture` into one download transfer buffer made with the
target, submitted with `SDL_SubmitGPUCommandBufferAndAcquireFence`; wait on that fence
(`SDL_WaitForGPUFences`), release it, map the buffer, copy to the caller's span, unmap. This is the path SDL's
header describes ("submitting the command buffer with SDL_SubmitGPUCommandBufferAndAcquireFence() will return a
fence handle that the app can poll or wait on ... Once the fence indicates that the command buffer is done
processing, it is safe to read the downloaded data"). It waits for exactly the commands that hold the copy.
(b) The same download, then `SDL_WaitForGPUIdle`: no fence to hold, but it waits for everything the device was
given by anyone, which a renderer with other work in flight would pay for. (c) The same download with the
fence polled over later frames (`SDL_QueryGPUFence`): no wait on the frame path, which is what a renderer wants
for screenshots, but the pixels arrive frames later and the spike has to check them now.
(d) A transfer buffer per read: creating GPU resources on the frame path, for nothing.
**Sources:** `SDL_gpu.h` lines 96-103, 4516-4539 (`SDL_DownloadFromGPUTexture`: "not guaranteed to be copied
until the command buffer fence is signaled"), 4915-5034 (the fence functions), 1452-1466 (rows are tightly
packed when `pixels_per_row` is 0; Direct3D 12 on "older/integrated hardware" wants 256-byte rows and SDL then
makes a temporary copy); `src/gpu/d3d12/SDL_gpu_d3d12.c` lines 6279-6427 (that realignment: skipped when the
device has `UnrestrictedBufferTextureCopyPitchSupported`, else a temporary native buffer per download) and
5875-5920 (download buffers are mapped on demand). Both from SDL's `main`, fetched into `tmp/t3/sdl-src/`. The
bindings' signatures were read by reflection from the package's `SDL3-CS.dll`: every function used exists with
the header's shape (`SDL_MapGPUTransferBuffer` returns `IntPtr`, `SDL_WaitForGPUFences` takes
`SDL_GPUFence**`). **No binding gap met.**
**Chosen:** (a). `ReadPixels` blocks until the GPU has finished, which is right for a pixel check and wrong for
a game's frame path: `m4-render-core` takes (c) when it reads back while drawing. The small test target is
160×90, whose 640-byte rows are not a multiple of 256, so a device that needs SDL's realignment goes through
it; 2560-pixel rows (10,240 bytes) are aligned.

### Decision: the spike's render types and their public API (T3, 2026-12-09)
**Options:** (a) One sealed class, `OffscreenTarget(App, width, height)` with `Clear(red, green, blue, alpha)`
in bytes, `ReadPixels(Span<byte>)` into the caller's buffer, `Width`, `Height`, `BytesPerPixel` and `Dispose`.
The texture and the download buffer are private; the caller owns the pixel memory, so nothing is allocated
per read. (b) Separate public `Texture`, `CommandBuffer` and `Readback` types mirroring SDL's: more surface
than a clear needs, and `m4-render-core` shapes the real ones. (c) `ReadPixels()` returning a new `byte[]`:
14.7 MB allocated per frame at 2560×1440. (d) A colour value type: nothing but `Clear` would use it yet.
**Sources:** goal.md (*Out*: "the spike's types are the smallest that work"), the allocation test below.
**Chosen:** (a). The device reaches `Economicon.Render` through `internal App.Device` and
`InternalsVisibleTo` in `Economicon.Platform.csproj` (T2's record chose this; it comes now with its first
user). `App.GpuDevice` reads `SDL_PROP_GPU_DEVICE_NAME_STRING` (all three backends set it:
`SDL_gpu_d3d12.c:9603`, `SDL_gpu_vulkan.c:13375`, `SDL_gpu_metal.m:4693`; SDL calls every device property
optional, so a missing one reads "unnamed"). SDL failures throw `PlatformException` with SDL's error text.
A target used after `Dispose` throws `ObjectDisposedException`: without that check the test host crashed
inside SDL ("Test host process crashed : Fatal error"), seen with the check removed by hand.

### Evidence
- Red first, against a target that did nothing: `ReadPixels_AfterAClear_GivesTheClearColourInEveryPixel(32,64,128,255):
  Expected: 0 But was: 14400`, `..._OfA2560By1440Target...: Expected: 0 But was: 3686400`,
  `Create_WithASizeOfZero_...: no exception thrown`, `ReadPixels_IntoABufferOfAnotherSize_...: no exception thrown`;
  and `GpuDevice_OfTheApp_...: But was: <string.Empty>`.
- **Direct3D 12** (SDL's pick on this PC):
  `dotnet test tests/Economicon.Render.Tests --filter "FullyQualifiedName~OffscreenTargetTests" --logger "console;verbosity=detailed"`
  gives `Passed: 9` of 9, with `GPU backend: direct3d12, device: NVIDIA GeForce RTX 3090`; the fast cases take
  under 1 ms each, the allocation test 37 ms, the 2560×1440 slow test 41 ms.
- **Vulkan, forced by name from outside the tests**: the same command with `SDL_GPU_DRIVER=vulkan` in the
  environment of the test run (SDL fills its GPU driver hint from that variable, and `App` leaves it alone
  when no driver is named: A6). `Passed: 9` of 9, with `GPU backend: vulkan, device: NVIDIA GeForce RTX 3090`;
  the slow test 41 ms. SDL logs "Installed Vulkan doesn't implement the VK_EXT_headless_surface extension", as
  in T2.
- **Zero allocation**: `ClearAndReadPixels_FrameAfterFrame_AllocatesNothing` (8 warm-up frames, 64 measured,
  `Allocation.Measure`) was green the first time the real loop ran: nothing needed tuning. Shown able to fail
  with `GC.KeepAlive(new byte[16]);` put by hand into `Clear`: `Expected: 0 But was: 2560` (64 frames of 40
  bytes), reverted and never committed.
- Fast check: `GREEN in 9.5s` (build 4.5 s, fast tests 4.3 s, guard scan 0.6 s). All Platform tests, slow ones
  included: `Passed: 12`.

**Looked at** (`tmp/t3/look`, a throwaway program on the public API, Release): for both backends and both
sizes it printed the backend, the device and, for five clear colours, the first and last pixel and whether
every pixel was equal, e.g. `backend vulkan, device NVIDIA GeForce RTX 3090, target 2560x1440, 14745600 bytes`,
`clear (200,100,50,25) -> first [200,100,50,25] last [200,100,50,25] every pixel equal: True`,
`all 256 channel values come back exact: True`. Clear plus readback over 50 frames, the PC in use by other
programs: 160×90 median 0.08 ms (D3D12) and 0.06 ms (Vulkan); 2560×1440 median 3.35 ms, max 6.68 ms (D3D12)
and median 3.24 ms, max 4.36 ms (Vulkan). Evidence only, no budget (goal.md *Performance*); most of the
full-size time is the wait and the 14.7 MB copy.

**Notes for review, one reason each:**
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: `App.GpuDevice` declared (the device a run used must be
  readable through the public API).
- `src/Economicon.Render/PublicAPI.Unshipped.txt`: `OffscreenTarget` and its members declared.
- `ProjectReferences_ReachedFromATestProject_IncludeWhatItsProjectReferencesInTurn` now expects
  `Economicon.Testing` too: `Economicon.Render.Tests` references it for `Allocation.Measure`. What the test
  proves (Platform is found through Render) is unchanged.
- `tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj`: `ConcurrentGarbageCollection` false, the
  host condition `Allocation.Measure` requires.

**Follow-ups noticed:**
- An `SDL_GPU_DRIVER` that is set but empty makes SDL refuse every backend ("SDL_HINT_GPU_DRIVER  unsupported!").
  SDL's behaviour, seen from a shell loop; nothing in the repo sets it.
- Disposing an `OffscreenTarget` after its `App` throws `ObjectDisposedException` from `Dispose`. The order is
  documented on the type; `m4-render-core` decides who owns GPU resources.
- `dotnet format --verify-no-changes` prints CS8618 for fields set in `[OneTimeSetUp]` (also in files from
  before this goal); the build and the gate do not.
- T4 can take its pixel check and timing loop from `tmp/t3/look/Program.cs`.

## 2026-12-09: T4, the spike program with its report, and the first attempt on three systems

`src/Economicon.RenderSmoke` is the spike program: it clears an offscreen target (2560×1440 unless `--size`
says otherwise), reads it back, checks every pixel, runs the same as a frame loop, and writes a JSON report
whose path it prints. CI runs it in each system's `check` job after the gate, whatever the gate said, and
uploads the report. `App` gains `SdlVersion`. **Result on the three systems: Windows renders with nothing
installed (software Direct3D 12), macOS renders through Metal from the program's main thread but not from the
tests' worker threads, Linux has no GPU backend.** Run it:
`dotnet run -c Release --project src/Economicon.RenderSmoke -- [--size 2560x1440] [--gpu-driver vulkan] [--report <file>]`.

### Decision: where the spike program lives and whether it is kept (T4, 2026-12-09)
**Options:** (a) Its own program, `src/Economicon.RenderSmoke`, with `tests/Economicon.RenderSmoke.Tests`, kept
after the goal as a render smoke program. (b) The same, deleted at finish. (c) A verb of `econ`: goal.md rules
it out (`Economicon.Cli` references no presentation project here). (d) In `benchmarks/Economicon.Benchmarks`:
that project is headless by the architecture test and judges a time; this judges none.
**Sources:** goal.md (*Agents decide*, *Out*); this task's CI run 48296989254, which showed what only a program
can do: on macOS the same clear and readback fails in every NUnit test ("No supported SDL_GPU backend found!",
worker threads) and passes in the program (main thread, Metal). `PresentationArchitectureTests` (12 cases
green): `Economicon.Cli` and the benchmarks reach no presentation project, and nothing references the program
but its own tests.
**Chosen:** (a) (A9). It is the only GPU check that owns a main thread, and the presentation program T5
publishes with NativeAOT. It is one library-free program: `SmokeRun.On(App, width, height)` is the testable
part (a fast fixture hands it a shared `App`), `SmokeRun.OnItsOwnApp` and `Program.Run` the whole. To remove it
later: two projects, two solution lines, two CI steps.

### Decision: the report's format and how a frame's allocation is counted (T4, 2026-12-09)
**Options, format:** (a) One JSON object written with source-generated `System.Text.Json` (`SmokeJsonContext`),
indented, camelCase, as `econ` writes its JSON (`EconJsonContext`): `sdlVersion`, `gpuBackend`, `gpuDevice`,
`targetWidth`, `targetHeight`, `pixelChecks` (each `name`, `pixels`, `wrongPixels`, `passed`), `warmUpFrames`,
`measuredFrames`, `allocatedBytesPerFrame`, `error`. A run SDL stopped still writes it, with SDL's text in
`error` and nulls for what was never known. (b) JSON by hand with `Utf8JsonWriter`: no generated code, more
lines, and escaping of SDL's error text to get right. (c) Reflection-based `JsonSerializer`: not AOT-compatible
(principle 8; the build's trim analyzer refuses it).
**Options, allocation:** (a) `GC.GetAllocatedBytesForCurrentThread()` around the measured frames, in a program
whose project sets `ConcurrentGarbageCollection` false (the condition `Allocation.Measure` insists on;
`work/m1-measurement/progress.md`, T2). (b) `Allocation.Measure` itself: `Economicon.Testing` references NUnit
and reads NUnit's worker state, which would go into a program published with NativeAOT (T5) for no gain.
**Sources:** `src/Economicon.Cli/EconJsonContext.cs`, `src/Economicon.Testing/Allocation.cs`,
`benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs` (the same thread count, the same way). Experiment
(`tmp/t4/frames`, Release, this PC, 160×90, bytes and time read per frame): over 10,000 frames only frame 0
allocated (384 bytes, once), on direct3d12 and on vulkan; median 0.083 ms and 0.059 ms a frame.
**Chosen:** format (a), allocation (a). Exit codes follow `econ` (design section 9): 0; 1 a wrong pixel or an
allocating frame; 2 usage; 3 SDL's failure, its text in the report and on standard error. The report is also
printed, so a build server's log shows it without the artifact being opened. `App.SdlVersion` is static and
holds nothing (it asks SDL each time), so a report of why SDL could not start still says which SDL it was.

### Decision: the CI step layout (T4, 2026-12-09)
**Options:** (a) Two steps in the `check` job after the gate, both `if: ${{ !cancelled() }}`: run the program
(`dotnet run --project src/Economicon.RenderSmoke -c Release -- --report "$env:RUNNER_TEMP/render-smoke/report.json"`),
then `actions/upload-artifact@v7` with the name `render-smoke-report-${{ matrix.os }}`. The program's exit code
fails its step on a system that cannot render. (b) Upload a report a test wrote: on macOS no test can create a
device, so the main thread would never be tried, and the workflow would have to find a file a test hid.
(c) A job of its own per system: a second checkout and SDK set-up, and goal.md asks for the artifact "from
each of the three OS jobs". (d) `if: always()`: GitHub's page warns against it and names `!cancelled()` as
"the recommended alternative".
**Sources (opened in this session):** https://raw.githubusercontent.com/actions/upload-artifact/main/README.md
(usage examples are `@v7`; "Artifact names must be unique since each created artifact is idempotent so multiple
jobs cannot modify the same artifact", hence the matrix value in the name; no files found "will succeed but
print out a warning") and https://docs.github.com/en/actions/reference/workflows-and-actions/expressions
("A default status check of `success()` is applied unless you include one of these functions").
**Chosen:** (a). Seen working in run 48296989254: the step ran after a red gate on all three systems and the
upload step succeeded on all three, Linux included, where the report holds SDL's error.

### The three systems (CI run 48296989254, commit 67e1689)
https://github.com/tgg12321/economicon/actions/runs/48296989254. `native-aot`: green.

| System (image) | The program, on its main thread | Pixel checks | The NUnit tests, on worker threads |
|----------------|--------------------------------|--------------|------------------------------------|
| Windows x64 (`windows-2025-vs2026` 20261129.326.1) | `direct3d12`, "Microsoft Basic Render Driver" (Windows' software renderer), exit 0 | 3 of 3 at 2560×1440, 0 wrong pixels, 0 bytes per frame | A windowless device works there. The job was red for time only: see below |
| Linux x64 (`ubuntu-26.04`) | no device: "SDL could not create a GPU device: No supported SDL_GPU backend found!", step failed | none ran | the same error in every GPU fixture's set-up |
| macOS ARM64 (`macos-26-arm64`) | `metal`, "Apple Paravirtual device", exit 0 | 3 of 3 at 2560×1440, 0 wrong pixels, 0 bytes per frame | no device: "No supported SDL_GPU backend found!" (Cocoa, which Metal needs, exists on the main thread only) |

- The report artifact: the upload step succeeded on all three (`render-smoke-report-windows-latest`,
  `-ubuntu-latest`, `-macos-latest`). The guard refuses `gh run download`, so the artifacts were not opened
  here; the same JSON is in each job's log.
- **Windows was red since T3's push (runs 48294650495, 48294950446, 48296746204) for a reason that is ours, not
  a missing driver.** On the software device a frame is slow: inside the gate's own nested fast runs
  (`PublicApiGateTests`, three cases) `ClearAndReadPixels_FrameAfterFrame_AllocatesNothing` "took 1.1s",
  "1.3s", "1.4s" and `On_ASmallTarget_ReportsEveryPixelOfEachCheckRightAndNoBytesAllocatedPerFrame` "took
  1.0s; fast tests must take <= 1s". Both ran 8 warm-up and 64 measured frames, so a frame took 14 to 19 ms
  there (0.08 ms on this PC). Fixed in commit 3ae2cc2: both loops are 4 warm-up and 16 measured frames. The
  assertion is unchanged (exactly 0 bytes), and the experiment above shows what the shorter loop gives up:
  nothing seen in 10,000 frames. The limit itself was not touched.
- **After the fix (run 48298494005, commit 3ae2cc2,
  https://github.com/tgg12321/economicon/actions/runs/48298494005):** no test is over its time on Windows any
  more, and the program again exits 0 there (`direct3d12`, "Microsoft Basic Render Driver"). The Windows job
  is still red in that run for one test that is not this goal's and not a GPU test:
  `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (`ScratchFolderTests`), an `IOException` on
  a folder still in use. It is the failure T2 saw once in run 48290413136, now twice in this branch's eleven
  runs; it passed 6 of 6 times here (`dotnet test tests/Economicon.Quality.Tests --filter
  "FullyQualifiedName~ScratchFolderTests"`). Linux and macOS are as in the table. `native-aot`: green.
- Linux and macOS stay red, as goal.md says, until question 3 is answered: nothing is skipped, filtered or
  made conditional. Their results are in question 3 as evidence. **What macOS adds to that question:** no
  driver is missing there. The runner renders; the test suite cannot, because NUnit runs tests off the main
  thread. So for macOS "holding the GPU tests out" would leave the program's step as the check that it draws.

### On this PC (Release, 2560×1440, RTX 3090)
- `src/Economicon.RenderSmoke/bin/Release/net10.0/Economicon.RenderSmoke.exe --report tmp/t4/d3d12.json`:
  exit 0, `"gpuBackend": "direct3d12"`, `"gpuDevice": "NVIDIA GeForce RTX 3090"`, three checks with
  `"wrongPixels": 0` (3,686,400 pixels each), `"allocatedBytesPerFrame": 0`, `"error": null`; 0.8 s in all.
- The same with `--gpu-driver vulkan --report tmp/t4/vulkan.json`: exit 0, `"gpuBackend": "vulkan"`, the same
  device, three checks with `"wrongPixels": 0`, `"allocatedBytesPerFrame": 0`; 0.4 s in all. SDL logs
  "Installed Vulkan doesn't implement the VK_EXT_headless_surface extension", as in T2 and T3.
- `--gpu-driver no-such-driver --size 160x90`: exit 3, standard error and the report's `error` read "SDL could
  not create a GPU device: SDL_HINT_GPU_DRIVER no-such-driver unsupported!", `gpuBackend` null, no checks.
- `--size huge`: exit 2, "Usage: Economicon.RenderSmoke [--size <width>x<height>] [--gpu-driver <name>]
  [--report <file>]. Got: --size huge". With no arguments the report goes to `runs/render-smoke/report.json`.

### Evidence
- Red first: `SdlVersion_OfTheSdlInUse_IsItsVersionNumberAndItsRevision: Expected: String matching
  "^3\.\d+\.\d+ \(.+\)$" and containing "SDL-3.5.0-ea7a2da" But was: <string.Empty>`. The program's 20 tests
  were red against stubs: the pure ones and `Program.Run` on `NotSupportedException` (the analyzers refuse an
  empty stub or `NotImplementedException`), `On_ASmallTarget_...` on its assertions (no checks, no backend).
- `dotnet test tests/Economicon.RenderSmoke.Tests`: `Passed: 20` (direct3d12), and `Passed: 20` with
  `SDL_GPU_DRIVER=vulkan` in the environment (the report in the test output reads `"gpuBackend":"vulkan"`).
  `On_ASmallTarget_...` 28 and 43 ms; the one test that creates a device itself,
  `Run_OnASmallTarget_ExitsZero_AndWritesTheReportWhosePathItPrints`, is slow (A7), 482 ms.
  `Economicon.Platform.Tests`: `Passed: 13`. `Economicon.Render.Tests`: `Passed: 10`.
- What each new test catches: a report that leaves out or misnames a field; a check that compares fewer than
  four bytes of a pixel (`OfOneColour_WithOneChannelOfOnePixelOff_...`, one case per channel); an exit code of 0
  for a wrong pixel, for an allocation under one byte a frame, or for a run SDL stopped; a report that is not
  written, or whose path is not printed, when SDL fails; a size of zero, a negative size or a missing value
  taken as a run.
- Fast check: `GREEN in 23.7s` (build 15.1 s, fast tests 7.5 s, guard scan 1.0 s; the PC was busy).

**Looked at:** the program's printed report through both backends and on its failure paths (above), the three
CI job logs (`gh run view 48296989254 --job <id> --log`: each system's report as the program printed it, and
the gate's failure lines), and the reports the tests wrote to their output.

**Notes for review, one reason each:**
- `.github/workflows/ci.yml`: the two steps that run the program and upload its report from each system.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: `App.SdlVersion` declared (the report names the SDL).
- `ClearAndReadPixels_FrameAfterFrame_AllocatesNothing` (T3's test) now runs 4+16 frames, not 8+64: it broke
  the fast tier's 1 s on the Windows runner's software GPU; the assertion is the same.

**Follow-ups noticed:**
- `PixelCheck.OfOneColour` repeats the test helper `Pixels.CountOtherThan` in `Economicon.Render.Tests`; a
  program cannot reference a test project. `m4-render-core` may give both one home.
- A size whose byte count passes `int.MaxValue` (over about 23,000 pixels a side) ends the program with an
  `OverflowException`, not a usage error. Nothing in the repo asks for one.
- The program's step exits 1 in the log where the program returned 3 (`pwsh` reports a failed native command
  as 1). The report and standard error carry the reason.
- **For the owner's list, now seen twice:** `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`
  fails now and then on the Windows runner (runs 48290413136 and 48298494005) and not on this PC. It is another
  goal's test, so it is not changed here, but this goal's last item needs a green Windows job: if it shows
  again at finish, re-run the job once and record both results.
- T5: the program references no NUnit and no `Economicon.Testing`, so the publish has only the engine's
  projects and the SDL bindings to judge. T7 adds the frame-timing fields to `SmokeReport`.

## 2026-12-09: T5, the render smoke program published with NativeAOT

The render smoke program publishes with NativeAOT with 0 warnings, for `win-x64` on this PC and for
`linux-x64` in CI's `native-aot` job. **On this PC the native binary's report is byte-for-byte the regular
build's, through Direct3D 12 and through Vulkan**: the same backend, device, pixel checks, bytes per frame and
the same SHA-256 of every pixel read back. To make "the same pixels" something a report can show, each pixel
check now carries `sha256`, the checksum of the bytes it read. No warning comes from inside `ppy.SDL3-CS`.

### Decision: how the native binary's pixels are compared with the regular build's (T5, 2026-12-09)
**Options:** (a) Each pixel check in the report carries the SHA-256 of the bytes read back, from the runtime's
own `SHA256.HashData(ReadOnlySpan<byte>, Span<byte>)` into a stack buffer, written as lowercase hex. Two
reports are compared as text; a checksum can be reproduced by any other tool (`sha256sum`). (b) A hand-written
FNV-1a 64 (the repo has one inside `NamespacedId`, private and over characters): no dependency on the system's
crypto library, but arithmetic of our own to test, and a 64-bit sum another tool cannot reproduce. (c) A
`--pixels <file>` option that dumps the bytes for `cmp`: 14.7 MB per check at 2560×1440, a new option and
files to clean up, and nothing in the report an artifact reader can see.
**Sources (opened in this session):**
https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.sha256.hashdata?view=net-10.0 (the
span overload returns the bytes written, 32, and exists since .NET 5),
https://learn.microsoft.com/en-us/dotnet/api/system.convert.tohexstringlower?view=net-10.0 (since .NET 9),
https://learn.microsoft.com/en-us/dotnet/standard/security/cross-platform-cryptography ("All hash algorithm
... classes ... defer to the OS libraries"; SHA-2-256 is listed for Windows, Linux and macOS; the page does not
say which Linux library, so whether a Linux runner needs OpenSSL for it is not read from a source: the
`native-aot` job restores packages over HTTPS with the same runtime, and T8's run of the binary there shows
it). Experiment on this PC, Release, 2560×1440, three checks of 14.7 MB each: the whole program takes 0.6 s
(Direct3D 12) and 0.4 s (Vulkan) with the checksums, against 0.8 s and 0.4 s recorded by T4 without them;
`allocatedBytesPerFrame` stays 0 (the checksum is taken outside the measured loop).
**Chosen:** (a). One call, nothing of ours to get wrong, and it publishes with NativeAOT with no warning. The
checksum is of the bytes read, right or wrong, so it also tells two wrong pictures apart.

### The publish on this PC (`win-x64`)
```
$env:Path = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer;" + $env:Path
dotnet publish src/Economicon.RenderSmoke -c Release -r win-x64 -p:PublishAot=true -o tmp/t5/aot "-clp:Summary"
  ...
  Economicon.RenderSmoke -> ...\src\Economicon.RenderSmoke\bin\Release\net10.0\win-x64\Economicon.RenderSmoke.dll
  Generating native code
  Economicon.RenderSmoke -> ...\tmp\t5\aot\

Build succeeded.
    0 Warning(s)
    0 Error(s)
```
- Trim and AOT warnings are errors because every warning is (`TreatWarningsAsErrors` in
  `quality/Economicon.props`); nothing was added to the project and nothing suppressed. The output:
  `Economicon.RenderSmoke.exe` 2,242,560 bytes and `SDL3.dll` 3,121,664 bytes (the package's native library,
  copied beside it), plus `.pdb` and `.xml` files.
- **Warnings from inside `ppy.SDL3-CS`: none.** `SDL3-CS.dll` carries no `IsTrimmable` or `IsAotCompatible`
  mark (searched in the file), so the compiler analyses all of it and would fold what it found into one warning
  per assembly. The same publish with `-p:TrimmerSingleWarn=false` (each warning on its own line) also ends
  `0 Warning(s)`, `0 Error(s)`. That covers what the spike calls through the bindings (device, texture,
  transfer buffer, command buffer, render and copy pass, fence, hints, version); the compiler leaves out what a
  program never reaches, so T10 repeats the publish once the quad adds shaders, a pipeline and a sampler.

### The same pixels, native and regular build (this PC, Release, 2560×1440, RTX 3090)
Commands: `src/Economicon.RenderSmoke/bin/Release/net10.0/Economicon.RenderSmoke.exe` (after
`dotnet build src/Economicon.RenderSmoke -c Release`) and `tmp/t5/aot/Economicon.RenderSmoke.exe`, each with
`--report tmp/t5/<name>.json`, and again with `--gpu-driver vulkan`. All four exit 0.

| Run | Backend, device | Pixel checks | Bytes per frame | Time |
|-----|-----------------|--------------|-----------------|------|
| regular, Direct3D 12 | `direct3d12`, NVIDIA GeForce RTX 3090 | 3 of 3, 0 wrong of 3,686,400 each | 0 | 614 ms |
| native, Direct3D 12 | `direct3d12`, NVIDIA GeForce RTX 3090 | 3 of 3, 0 wrong | 0 | 517 ms |
| regular, Vulkan | `vulkan`, NVIDIA GeForce RTX 3090 | 3 of 3, 0 wrong | 0 | 414 ms |
| native, Vulkan | `vulkan`, NVIDIA GeForce RTX 3090 | 3 of 3, 0 wrong | 0 | 351 ms |

The checksums, the same in all four reports:
- clear to 32, 64, 128, 255: `9437243a01183508efd8d6de64170c01489ff56d0f1c92027a926d1fa2333ab8`
- clear to 200, 100, 50, 25: `b5845963fc7702be6414f3fec74535bc75618da1acce9d07b46ca232f07e2be6`
- last frame of the loop (32, 64, 19, 255): `4b1bc4064c03acded3be4b74e1871b8312679cfe25c658e6a0d6da50adf9476c`

`Get-FileHash` of the regular and the native report is equal for Direct3D 12, and equal for Vulkan: the two
builds write the same report to the byte. The times are single runs on a PC in use and judge nothing.

### CI (`linux-x64`)
Run https://github.com/tgg12321/economicon/actions/runs/48300822795 (commit d7fd365), job `native-aot`: green,
the new step included. The step publishes the way the job's others do,
`dotnet publish src/Economicon.RenderSmoke -c Release -r linux-x64 -p:PublishAot=true -o "$RUNNER_TEMP/render-smoke-aot"`,
then lists the folder. Its log ends "Generating native code", "Economicon.RenderSmoke ->
/home/runner/work/_temp/render-smoke-aot/" with no warning line (a warning would have failed the step), and
the listing shows `Economicon.RenderSmoke` 2,377,944 bytes and `libSDL3.so` 4,433,864 bytes beside it.
**The binary is not run there**: T4 found the Linux runner cannot render ("No supported SDL_GPU backend
found!"), so the run waits for question 3 (T8).

The `check` jobs of that run and of run 48300507975 (commit 34f7092, the checksum): Linux and macOS red as
before, waiting on question 3. Windows green in 48300507975. In 48300822795, whose only change is the CI step
in another job, Windows is red for a test that is not this goal's and not a GPU test:
`Record_AScenarioAtItsFifthRunBesideAnotherStillBeingRecorded_WritesItsBaselineAlone` (`BenchRecordTests`)
"took 1.0s; fast tests must take <= 1s", inside one of the gate's nested fast runs. Here it takes 43 to 63 ms
(4 runs of `dotnet test tests/Economicon.Cli.Tests --filter
"FullyQualifiedName~Record_AScenarioAtItsFifthRunBesideAnotherStillBeingRecorded"`), so it does not reproduce
and is left alone.

### Evidence
- Red first: `OfOneColour_WithEveryPixelThatColour_PassesHavingCountedThePixels` (`Sha256 = ` empty against
  `580cef8d…23479`), `OfOneColour_WithOneByteDifferent_CarriesTheSha256OfThoseBytes` and
  `On_ASmallTarget_ReportsWithEachCheckTheSha256OfThePixelsItReadBack` ("Expected string length 64 but was 0"),
  3 failed of 21 against a stub that returned an empty checksum.
- `dotnet test tests/Economicon.RenderSmoke.Tests`: `Passed: 22`. The expected checksums in `SmokeReportTests`
  come from `sha256sum` over the same twelve bytes, not from the code under test; `SmokeRunTests` hashes a
  buffer it fills itself and requires the three checks' checksums to differ.
- Fast check: `GREEN in 43.9s` ([ok ] build 32.8s; [ok ] tests (fast) 8.0s; [ok ] guard scan 3.1s).

**Looked at:** the four reports the two builds wrote on this PC (above), the publish output folder, and the
`native-aot` job's steps in CI.

**Notes for review, one reason each:**
- `.github/workflows/ci.yml`: the step that publishes the render smoke program with NativeAOT for `linux-x64`.
- `SmokeReportTests`: two existing tests now build or compare a `PixelCheck` with its new `Sha256` field; what
  they assert of the count and the result is unchanged.

**Follow-ups noticed:**
- T8: once the Linux runner renders, run `"$RUNNER_TEMP/render-smoke-aot/Economicon.RenderSmoke"` in the
  `native-aot` job and compare its report's pixel checks with the regular build's there (the checksums make
  that a text comparison).
- The checksums also compare systems: a build server's report can be held against this PC's (same size, same
  three clears). Seen already in runs 48300507975 and
  48300822795: the Windows runner (`direct3d12`, "Microsoft Basic Render Driver") and the macOS runner
  (`metal`, "Apple Paravirtual device") print the same three checksums as this PC's Direct3D 12 and Vulkan
  runs. Four backend and device pairs, one picture.
- **For the owner's list:** a second test that fails now and then on the Windows runner only, for time:
  `Record_AScenarioAtItsFifthRunBesideAnotherStillBeingRecorded_WritesItsBaselineAlone` (run 48300822795),
  beside `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (T4). Neither is this goal's; the
  goal's last item needs a green Windows job, so a re-run at finish may be needed.
- T10 repeats the publish and the comparison with the quad in the program.

## 2026-12-09: T6, how GPU work can be timed, and whether Windows lets a process lower its GPU priority

Research only: nothing under `src/`, no test, no owner file. Two records. **Frame time:** SDL_gpu has fences and
nothing else for timing; a frame's time is taken where its fence signals, and T7 builds the blocking form.
**GPU priority:** Windows lets a process lower its own GPU scheduling priority with one call and no special
rights; on this PC it moved GPU time toward the other process but did not give it all back. Nothing is applied.
The prototype and the experiment script are throwaway, under git-ignored `tmp/t6/` (A3).

### Decision: how a frame's time is taken where the GPU finishes it (T6, 2026-12-09)
**What SDL_gpu exposes.** Fences only. `SDL_gpu.h` declares `SDL_SubmitGPUCommandBufferAndAcquireFence`,
`SDL_WaitForGPUFences`, `SDL_QueryGPUFence`, `SDL_ReleaseGPUFence` and `SDL_WaitForGPUIdle` (lines 4939-5034),
and `SDL_SetGPUAllowedFramesInFlight` for swapchains (4710-4737: default 2, range 1 to 3). It has **no GPU
timestamp or query of any kind**: the words "timestamp", "timer" and "GPUQuery" do not occur in the header, and
none of the three backends uses a timestamp query (`QueryHeap`, `vkCmdWriteTimestamp`, `GPUStartTime`,
`GPUEndTime` and `addCompletedHandler` do not occur in them). The device's properties are four strings
(`SDL_PROP_GPU_DEVICE_NAME_STRING` and three driver strings, 2679-2682): no native device or queue handle comes
out, so the backends' own timestamps cannot be reached around SDL either.
What a fence is in each backend: Direct3D 12 signals an `ID3D12Fence` on the command queue right after the
frame's command list (`SDL_gpu_d3d12.c` 8037), waited on with `SetEventOnCompletion` and
`WaitForMultipleObjects` (8244-8257) and polled with `GetCompletedValue` (1584); Vulkan uses the submit's
`VkFence` with `vkWaitForFences` (`SDL_gpu_vulkan.c` 10701) and `vkGetFenceStatus` (9766); Metal waits with
`waitUntilCompleted` and polls the command buffer's status (`SDL_gpu_metal.m` 3596-3615). So on all three a
fence tells when the GPU has finished that submission.
**What the bindings expose (2026.1002.1, by reflection from `SDL3-CS.dll`):** all of it, with the header's
shapes: `SDL_SubmitGPUCommandBufferAndAcquireFence(SDL_GPUCommandBuffer*)`, `SDL_WaitForGPUFences(SDL_GPUDevice*,
SDLBool, SDL_GPUFence**, UInt32)`, `SDL_QueryGPUFence`, `SDL_ReleaseGPUFence`, `SDL_WaitForGPUIdle`,
`SDL_SetGPUAllowedFramesInFlight`; and SDL's clocks `SDL_GetTicksNS`, `SDL_GetPerformanceCounter`,
`SDL_GetPerformanceFrequency`. **No binding gap.** The missing GPU timestamps are SDL_gpu's own limit, listed
for the keep-or-switch record (T10).
**Options** (each stamps with `Stopwatch.GetTimestamp()`, the system's high-resolution counter, no allocation):
(a) *Fence, waited on by the frame thread.* Submit the frame with a fence, `SDL_WaitForGPUFences`, stamp when it
returns, release. Frame time is the interval between consecutive stamps. Cost: one kernel wait per frame and no
frame in flight (the CPU cannot start frame N+1 while the GPU works on N). 0 bytes per frame, measured.
(b) *Fences in a small ring (frames in flight).* Keep up to K fences; at each frame's start retire the signaled
ones with `SDL_QueryGPUFence`, and block on the oldest only when the ring is full. Cost: a poll per frame (9 ns
a call on Direct3D 12, 409 ns on Vulkan, measured) and K fences held. 0 bytes per frame, measured. The stamp is
exact when the GPU is the limit (it comes from the blocking wait) and is taken at the next frame's start when
the CPU is the limit, where the frame interval is the CPU's cadence anyway.
(c) *A second thread that waits on each fence.* Ruled out by SDL's source: `D3D12_WaitForFences` holds the
device's `submitLock` for the whole wait (`SDL_gpu_d3d12.c` 8239-8283), and `D3D12_Submit` takes the same lock,
so the frame thread's next submit would queue behind the waiter. No frame in flight is gained on Direct3D 12,
and a thread is added.
(d) *GPU timestamps.* Not available through SDL_gpu (above); it would take a patched SDL.
(e) *`SDL_WaitForGPUIdle` each frame.* The same wait as (a), but for everything the device was given by anyone.
**Measurements** (`tmp/t6/timing`, Release, this PC, RTX 3090, offscreen 2560×1440, 1.5 s each, the PC in use by
other programs; a frame is N full-target clears in one command buffer; times in ms, median / 99th / max):

| Backend, load, method | CPU submit | Frame time | Frames per second | Bytes per frame |
|-----------------------|-----------|------------|-------------------|-----------------|
| Direct3D 12, 1 clear, (a) | 0.027 / 0.097 / 0.184 | 0.081 / 2.869 / 3.257 | 3729 | 0 |
| Direct3D 12, 200 clears, (a) | 0.298 / 0.425 / 0.512 | 2.701 / 5.205 / 5.311 | 367 | 0 |
| Direct3D 12, 1000 clears, (a) | 1.154 / 1.666 / 1.670 | 11.853 / 15.842 / 15.866 | 83 | 0 |
| Direct3D 12, 1000 clears, (b) K=2 | (includes the wait) | 10.773 / 20.403 / 48.166 | 97 | 0 |
| Direct3D 12, 1000 clears, (b) K=3 | (includes the wait) | 10.330 / 13.367 / 14.504 | 100 | 0 |
| Vulkan, 1 clear, (a) | 0.023 / 0.061 / 2.354 | 0.057 / 1.605 / 2.902 | 5111 | 0 |
| Vulkan, 1000 clears, (a) | 1.802 / 16.075 / 17.392 | 8.528 / 33.439 / 40.727 | 104 | 0 |
| Vulkan, 1000 clears, (b) K=2 | (includes the wait) | 7.763 / 45.688 / 52.141 | 101 | 0 |

A frame of 1000 clears takes the GPU about 10.8 ms (Direct3D 12) and 6.9 ms (Vulkan) after a CPU submit of 1.2
and 1.8 ms: **a fence-timed frame counts GPU-bound work**, about ten times its submit time here. Polling the
fence in a tight loop instead of waiting (same load, Direct3D 12) sees it finish at a median 10.73 ms after
submit against 10.83 ms for the blocking wait: the wait's wake-up costs about 0.1 ms. No frame's completion
came before its own submit in any run. The 99th percentiles and maxima move with whatever else used the GPU
and judge nothing.
**Sources (opened in this session):** `include/SDL3/SDL_gpu.h`, `src/gpu/d3d12/SDL_gpu_d3d12.c`,
`src/gpu/vulkan/SDL_gpu_vulkan.c`, `src/gpu/metal/SDL_gpu_metal.m` from
https://raw.githubusercontent.com/libsdl-org/SDL/main/ (fetched into `tmp/t6/sdl-src/`, line numbers as
fetched); the bindings read by reflection from the package's `lib/net8.0/SDL3-CS.dll`; the epic's definition
(`work/m4-platform-2d/goal.md`, *Performance*); the experiment above.
**Chosen:** fences, because nothing else exists, and of the two usable forms **(a) for the spike**. It is exact,
the smallest, and the spike's loop already waits on a fence for its readback. **What T7 builds and measures:**
a timed frame in the spike's loop that stamps (1) the frame's start, (2) the return of its last submit, (3) the
return of the wait on its fence. *CPU submit time* is (2) − (1). *Frame time* is the interval from the previous
frame's (3) to this frame's (3), and for a loop's first frame (3) − (1). Since a frame starts after the one
before it has finished, no frame's time can be shorter than its own submit time on any machine, which is the
one timing assertion T7's tests make. Heavy GPU work with no shader: N clears of the target in one command
buffer before the fence (1000 at 2560×1440 is about 10 ms on this PC). The report names the method
(`fence-wait`) and carries both times per frame; the loop must stay at 0 bytes per frame.
**For `m4-render-core`** (not built here): (b) is the same mechanism with frames in flight. It gave 17 to 20 %
more frames on Direct3D 12 when the GPU was the limit and none on Vulkan, and its stamps stay "where the GPU
finishes". On a window, SDL keeps its own in-flight fences per swapchain (`SDL_SetGPUAllowedFramesInFlight`).
(c) is closed on Direct3D 12 for as long as SDL waits under its submit lock.

### Record: can a Windows process lower its own GPU scheduling priority, and at what cost (T6, 2026-12-09)
**Yes, with one call and no special rights.** `D3DKMTSetProcessSchedulingPriorityClass(process, class)`,
exported by `gdi32.dll`, "sets the scheduling priority for a process"; the classes are idle, below normal,
normal, above normal, high and realtime (values 0 to 5 in that order, read back on this PC), and
`D3DKMTGetProcessSchedulingPriorityClass` reads it. Microsoft documents both since Windows Vista, in the driver
reference (not the application reference), and the pages state no privilege, no default and no effect; what
follows about those is from the experiment.
**What else was read, and why it does not serve:**
- `IDXGIDevice::SetGPUThreadPriority` (−7 "Idle priority" to 7, 0 the default; "can impede rendering speed and
  result in a poor user experience" if misused): a method of a DXGI device object, which SDL does not hand out.
- `D3D12_COMMAND_QUEUE_PRIORITY`: normal, high and global realtime only, nothing below normal; SDL creates its
  queue with priority 0 (`SDL_gpu_d3d12.c` 9834) and offers no property for it.
- Vulkan `VK_EXT_global_priority` ("a mechanism for callers to set their system-wide priority", with a low
  level; only requests above the default may be refused for want of privileges): SDL's Vulkan backend does not
  use it (the words do not occur in `SDL_gpu_vulkan.c`; it asks for an ordinary queue priority of 1.0, 12549).
- `ID3D12Device6::SetBackgroundProcessingMode` is about the driver's background shader work, not scheduling.
- The CPU priority class says nothing of the GPU (Microsoft's *Scheduling Priorities* page does not mention it),
  and the experiment agrees: this session runs inside the agents' job at CPU priority BelowNormal and every
  process in it read GPU class normal.
- Microsoft's page on hardware-accelerated GPU scheduling returned 404, so how the classes are honoured with it
  on (it is on here: `HwSchMode` 2) is not read from a source.
So the process-wide call is the only way that needs no change to SDL: it works from outside the GPU library.
**Experiment** (this PC, RTX 3090, Windows 11, not elevated; `tmp/t6/timing` and `tmp/t6/inherit.ps1`):
- A process sets its own class to idle or below normal: status 0, and it reads back. It is **not inherited**: a
  child started by an idle parent reads normal. A parent **can** set it on a child it started (status 0, reads
  back). Not elevated, a process could also raise itself to high (status 0, read back 4, then put back): the
  call is not guarded here, in either direction.
- The cost, two loads side by side through Direct3D 12 at 2560×1440, 4 to 5 s a run, three rounds. A stand-in
  for the game (200 clears a frame, class normal) beside a stand-in for an agent's render (1000 clears a frame):

| Agent's GPU class | Stand-in game: frames per second, median frame | Agent: frames per second |
|-------------------|------------------------------------------------|--------------------------|
| normal | 132, 97, 114; 6.3, 6.1, 6.4 ms | 46, 32, 39 |
| below normal (one run) | 124; 6.2 ms | 39 |
| idle | 128, 129, 168; 5.4, 5.6, 5.3 ms | 26, 28, 30 |
| (each alone) | 199, 148; 4.4, 4.6 ms | 62 at normal, 49 at idle |

  **Idle moves GPU time toward the other process, and does not give it all back**: the stand-in game's median
  frame went from 6.1-6.4 ms to 5.3-5.6 ms (4.4-4.6 ms alone), and the idle process lost about a third of its
  own throughput. Below normal showed no difference in its one run. The PC was in use throughout (the stand-in
  alone ran 367 frames per second minutes earlier and 148 to 199 during these runs; 99th percentiles of 20 to
  66 ms in every run, alone included), so the numbers are judged as measured: the direction held in all three
  rounds, the size is rough.
- Limits of the experiment: the stand-in is not a game (no window, never the focused program; whether Windows
  favours the focused program's GPU work was not read from a source), and the agent's frame was one 10 ms
  command buffer of clears, harder to interrupt than many small draws. No experiment needed administrator
  rights or changed a system setting; the classes set were this prototype's own and ended with its processes.
**What the owner would have to change to apply it** (nothing is applied; `scripts/` is his): the agents' job
limits CPU priority and processor affinity through a Windows job object (`scripts/agent-job.ps1`), and the GPU
class is neither part of what that script sets nor inherited, so it has to be set on each process that draws.
Two ways: (1) `scripts/agent-job.ps1` sets the idle class on the processes in the job (it already lists them)
when they appear, which covers test hosts and the render smoke program without touching the engine; (2) a
program that renders sets its own class when told to by its environment, which is engine code and would reach
games too, so it is a design choice and not proposed here. Cost to the agents under (1): GPU tests and
measurements slow down while a game runs (about a third here), and **a frame time measured by an agent at idle
class would be meaningless while the owner plays**, as it already is on a busy GPU; `m4-frame-bench` measures
"in a quiet window". No question is parked: nothing has to be chosen now, and the record is in the summary's
list for the owner.
**Sources (opened in this session):**
https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtsetprocessschedulingpriorityclass,
https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/ne-d3dkmthk-_d3dkmt_schedulingpriorityclass,
https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtgetprocessschedulingpriorityclass,
https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtsetcontextschedulingpriority,
https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtsetcontextinprocessschedulingpriority,
https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nf-dxgi-idxgidevice-setgputhreadpriority,
https://learn.microsoft.com/en-us/windows/win32/api/d3d12/ne-d3d12-d3d12_command_queue_priority,
https://learn.microsoft.com/en-us/windows/win32/api/d3d12/ns-d3d12-d3d12_command_queue_desc,
https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12device6-setbackgroundprocessingmode,
https://learn.microsoft.com/en-us/windows/win32/procthread/scheduling-priorities,
https://learn.microsoft.com/en-us/windows-hardware/drivers/display/gpu-preemption (says only that work that
cannot be interrupted delays high-priority GPU work),
https://docs.vulkan.org/refpages/latest/refpages/source/VK_EXT_global_priority.html (where the Khronos registry
link redirects), SDL's sources as above, `scripts/agent-job.ps1` (read, not changed). Not loaded:
https://learn.microsoft.com/en-us/windows-hardware/drivers/display/hardware-accelerated-gpu-scheduling (404).
Native Claude connectors were checked first (owner's global rule): none covers Microsoft's or SDL's
documentation.

### Evidence
- Fast check at the start of the session: `GREEN in 44.1s` ([ok ] build 25.2s; [ok ] tests (fast) 14.8s;
  [ok ] guard scan 4.0s). No code changed in this task.
- CI at the start: run 48303270297 (T5's record) queued; the two before it red on Linux and macOS as before,
  waiting on question 3.
- The prototype's commands: `tmp/t6/timing/bin/Release/net10.0/timing.exe <direct3d12|vulkan> 2560 1440
  <clears> <block|spin|ring2|ring3> <seconds> <keep|0|1> <label>`, and
  `pwsh -NoProfile -File tmp/t6/inherit.ps1 -Exe <timing.exe>`.

**Looked at:** the prototype's printed lines for every run above (backend, device, the three time rows, bytes
allocated, the GPU class before and after), and the inheritance script's output.

**Follow-ups noticed:**
- **For the owner's list:** the GPU-priority record above, and what applying it would take in the agents' job.
- For T10's keep-or-switch record: SDL_gpu has no GPU timestamps and hands out no native handles, so GPU time
  per pass (as opposed to per frame) cannot be measured through it; `SDL_WaitForGPUFences` holds the submit
  lock on Direct3D 12.
- `m4-render-core`: choose the frames in flight for the offscreen bench with the numbers above.

## 2026-12-09: T7, frame time measured where the GPU finishes each frame

The spike's frame loop is now timed by the method T6 chose (`fence-wait`). `OffscreenTarget.ClearAndReadFrame`
is one frame: N clears and the download in one command buffer, submitted with a fence, waited on, pixels copied
out; it returns `FrameStamps` (start, submit returned, fence wait returned; `Stopwatch.GetTimestamp()`
readings). The render smoke program's loop turns them into each measured frame's *submit time* and *frame time*
(previous frame's finish to this frame's finish), puts both lists and the method's name in the report
(`frameTiming`), and takes `--clears <per frame>` to give a frame heavy GPU work with no shader. No binding
gap: every call T6 listed exists and works through `ppy.SDL3-CS`, so T6's second option was not needed.

### Decision: where the three stamps are taken (T7, 2026-12-09)
**Options:**
(a) *One public method that is the whole frame and returns its stamps* (`ClearAndReadFrame` → `FrameStamps`).
The fence is an SDL type and may not appear in a public signature, so the submit and the wait both have to be
inside `Economicon.Render`; the stamp between them is taken there. One command buffer per frame, as T6's
prototype had. 0 bytes per frame (a struct of three longs).
(b) *The program stamps around the existing `Clear` and `ReadPixels`.* `ReadPixels` submits and waits in one
call, so the submit time could not be told from the GPU's time; and heavy work would be N `Clear` calls, each
its own submission: T6 measured 0.027 ms of CPU per one-clear frame on Direct3D 12, so 1000 of them are about
27 ms of CPU against about 11 ms of GPU work, and the frame would no longer be GPU-bound.
(c) *Split public steps* (submit a read, wait for it, copy it), stamped by the program: three calls that only
work in one order, each with its own misuse cases to test, for a type `m4-render-core` replaces.
**Sources:** T6's record and measurements above (the table, and `SDL_gpu.h` 4939-5034 for the fence calls); this
task's runs below.
**Chosen:** (a), the smallest that keeps SDL types out of the public API and the frame GPU-bound. The frame
time is computed by the loop's owner (the program), not by `OffscreenTarget`, which keeps no state between
frames. The report lists both times for each of its 16 measured frames rather than a summary: the list is
bounded, and the one timing assertion (below) is about each frame.

### The measurement (this PC, Release, offscreen 2560×1440, RTX 3090)
`src/Economicon.RenderSmoke/bin/Release/net10.0/Economicon.RenderSmoke.exe --gpu-driver <direct3d12|vulkan>
--clears <1|1000> --report runs/render-smoke/t7-<driver>-<clears>.json`, each exit code 0, every report with
3 of 3 pixel checks passed, `allocatedBytesPerFrame` 0 and `frameTiming.method` `fence-wait`. 16 measured frames
after 4 warm-up frames; times in ms, minimum / median / maximum of the 16:

| Backend, clears per frame | CPU submit time | Frame time | Frames shorter than their submit |
|---------------------------|-----------------|------------|----------------------------------|
| Direct3D 12, 1 | 0.027 / 0.062 / 0.106 | 1.543 / 2.923 / 5.294 | 0 of 16 |
| Direct3D 12, 1000 | 0.601 / 0.640 / 1.015 | 9.622 / 13.458 / 16.834 | 0 of 16 |
| Vulkan, 1 | 0.043 / 0.059 / 0.071 | 1.522 / 3.095 / 4.067 | 0 of 16 |
| Vulkan, 1000 | 1.285 / 1.349 / 1.520 | 6.661 / 10.174 / 14.974 | 0 of 16 |

**A frame given heavy GPU work measures longer than its CPU submit time:** with 1000 full-target clears the
median frame is 13.5 ms against 0.64 ms of submit on Direct3D 12 (21 times) and 10.2 ms against 1.35 ms on
Vulkan (7.5 times). Going from 1 clear to 1000 adds 10.5 ms to the frame and 0.58 ms to the submit (Direct3D
12): the added time is the GPU's, and the fence wait counts it. The 1-clear frame is itself about 2.9 ms, of
which the CPU submits for 0.06 ms: the rest is the 14.7 MB download on the GPU and the copy of it into the
caller's buffer, which falls between one frame's finish and the next one's start and so inside the next
frame's time (frame time is finish to finish; nothing is left out).
**What else was running:** the PC was in use. A snapshot right after the runs: a Java program (`javaw`) using
29 % of the GPU's 3D engine, CPU at 7 %; Steam, Chrome, Discord and a QEMU virtual machine open. Judged as
measured: the spread between minimum and maximum (9.6 to 16.8 ms) moves with that and judges nothing. No budget
is judged and no baseline recorded.
**The native build too:** `dotnet publish src/Economicon.RenderSmoke -c Release -r win-x64 -p:PublishAot=true
-o tmp/t7/aot "-clp:Summary"` (Visual Studio's installer folder on `PATH`) ends `0 Warning(s)`, `0 Error(s)`;
`tmp/t7/aot/Economicon.RenderSmoke.exe --clears 1000` exits 0 with `direct3d12`, `fence-wait`, median submit
0.651 ms and frame 13.009 ms, 0 bytes per frame, and the same three pixel checksums as the regular build's run.

### Evidence
- Fast check at the start: `GREEN in 18.1s`. At the end: `GREEN in 34.1s` ([ok ] build 21.0s; [ok ] tests
  (fast) 10.0s; [ok ] guard scan 3.0s).
- `tests/Economicon.Render.Tests` (`OffscreenTargetTests`, 16 fast tests pass):
  `ClearAndReadFrame_AfterAnotherColour_GivesTheFramesColourInEveryPixel(1|3)`,
  `ClearAndReadFrame_StampsItsStartThenItsSubmitThenTheGpuFinishing_AllInsideTheCall`,
  `ClearAndReadFrame_FrameAfterFrame_AllocatesNothing` (`Allocation.Measure`, exactly 0),
  `ClearAndReadFrame_WithoutAClear_ThrowsArgumentOutOfRange(0|-1)`,
  `ClearAndReadFrame_IntoABufferOfAnotherSize_ThrowsNamingTheSizeItNeeds`,
  `ClearAndReadFrame_OfADisposedTarget_ThrowsObjectDisposed`.
  Shown able to fail against a frame broken by hand (one clear left out, a `new byte[1]` in the frame, two
  stamps swapped; reverted, never committed): `Expected: 0 But was: 14400` (wrong pixels), `Expected: 0 But
  was: 512` (bytes allocated over 16 frames), `Expected: collection ordered`.
- `tests/Economicon.RenderSmoke.Tests` (29 pass, slow ones included):
  `On_ASmallTarget_ReportsTheFenceWaitMethodAndBothTimesOfEveryMeasuredFrame`,
  `On_ASmallTarget_ReportsNoFrameShorterThanItsOwnSubmitTime` (the only assertion about a time; it holds by
  construction on any machine),
  `On_ASmallTarget_WithSeveralClearsPerFrame_ReportsThemAndStillEveryPixelRightAndNoBytesAllocated`,
  `On_WithoutAClearPerFrame_ThrowsArgumentOutOfRange`, and the existing
  `On_ASmallTarget_ReportsEveryPixelOfEachCheckRightAndNoBytesAllocatedPerFrame`, which now runs the timed loop.
  Red first: both timing tests failed while the report had no `frameTiming`; with the two lists swapped by hand
  the second failed with `Expected: all items not less than 0 But was: < -1.48, -0.09, ... >` (reverted).
- Test changes, with reasons: the existing `SmokeRunTests` calls pass `clearsPerFrame: 1` (the method gained the
  parameter); `Run_OnASmallTarget_ExitsZero_...` now passes `--clears 3` and also checks the report's method and
  clears; the SDL-failure test also checks `frameTiming` is null; the usage test gained three `--clears` cases;
  `SmokeReportTests.ReportOf` passes the new field. Nothing removed, renamed or loosened.
- Notes for review, reason: `src/Economicon.Render/PublicAPI.Unshipped.txt` gains `FrameStamps` (a record
  struct's members) and `OffscreenTarget.ClearAndReadFrame`, the timed frame this task adds.
- CI: run 48305579361 (T6's record) is red on Linux and macOS only, as before, waiting on question 3; Windows
  and `native-aot` are green. This task's pushes (runs 48306739618, 48307306198) were still running at the end
  of the session; the next session's orient step reads them.

**Looked at:** the four reports' `frameTiming` blocks (method, clears per frame, the 16 submit and 16 frame
times each), their pixel checks and bytes per frame; the native binary's report beside the regular build's;
the GPU-usage snapshot.

**Follow-ups noticed:**
- For T10: `quad-spike` is measured with this loop; 16 measured frames give a minimum, median and maximum but
  no meaningful 99th percentile. If T10 wants one, the program needs a frame count option.
- For T10's keep-or-switch record: no binding gap met in T7.
- `m4-render-core`: the copy of a full-size readback (14.7 MB) costs about 3 ms a frame between frames; reads
  on the frame path should not wait (A8's option b).

**What is left:** T8 waits on question 3 (the build servers' drivers), T9 on question 2 (the shader tools), and
T10 depends on both. No task can be worked until the owner answers; status.md reads `stuck`.

## 2026-12-09: T8, the owner's answer on the build servers' drivers applied

Question 3 is answered (option 1, by the orchestrating session under the owner's overnight delegation): Mesa's
software Vulkan driver on the Linux runner, Windows and macOS with what the system has, and a system that
still cannot render held out through a `-Solution` filter passed from `ci.yml`. Applied as answered:

- **Linux**: a step in the `check` job (Linux only) and in `native-aot` installs `mesa-vulkan-drivers` for the
  run. `libvulkan1`, granted "if needed", is not named: the runner image already has it (1.4.341.0-1) and the
  package depends on it (`apt-cache depends mesa-vulkan-drivers` in the step's log: "Depends: libvulkan1").
- **Windows**: left as it is. It rendered in T4 with nothing extra (Direct3D 12 on Windows' software renderer).
- **macOS**: its gate is given the solution filter `.github/macos-gate.slnf`, which leaves out the three test
  projects that need a GPU device (`Economicon.Platform.Tests`, `Economicon.Render.Tests`,
  `Economicon.RenderSmoke.Tests`) and nothing else. The render smoke step, on the program's own main thread,
  stays as the check that macOS draws, pixels included. No process file is touched: main's `scripts/check.ps1`
  already takes `-Solution`. No test is skipped, made conditional or removed.
- **`native-aot`**: the Linux runner now renders, so the job runs the published binary and the regular build
  and requires the same pixel checksums from both (`cmp` over the reports' `sha256` lines).

### Decision: how macOS's gate leaves the GPU test projects out (T8, 2026-12-09)
**Options:**
(a) *A solution filter (`.slnf`) over `Economicon.slnx`*, in `.github/`, listing every project but the three.
One list of projects stays the truth (the filter names projects of the solution; it cannot add one). Tried
here: `dotnet build` and `dotnet test` take it (SDK 10.0.404), the three projects neither build as tests nor
run, and main's gate is green with `-Solution <the filter>`.
(b) *A second `.slnx`*. In the repo's root it would be found by the gate's own search (`Get-ChildItem -Filter
*.slnx | Select-Object -First 1` in `scripts/check.ps1`), and a name sorting before `Economicon.slnx` would
become every system's default solution; in a subfolder every path needs `../`. A copy of the list, not a
filter of it.
(c) *A test filter in `ci.yml`*: the gate script has no such parameter (a process file).
**The gates inside tests.** `PublicApiGateTests` (three cases) copy the repo and run the gate on the copy,
with the gate's default solution, so on macOS the GPU tests ran again inside them and the job stayed red with
the filter alone. Options and choice are in questions.md, A12: `ci.yml` names the filter once in
`ECONOMICON_GATE_SOLUTION`, passes it to the gate, and `RepoCopy.CheckAsync` passes the same name to the
copy's gate (`GateSolution.CheckArguments`). Unset (Windows, Linux, every PC), nothing changes.
**Sources:** experiments in this session, no page opened (packages.ubuntu.com could not be reached; the CI
step's own output is the evidence for the package). On this PC a missing device is imitated with
`SDL_GPU_DRIVER=no-such-driver` (A6: with no driver named in code, the environment's wins):
- `pwsh scripts/check.ps1`: `[FAIL] tests (fast)`, `RED in 10.1s`. With `-Solution .github/macos-gate.slnf`:
  `GREEN in 14.9s`.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~PublicApiGateTests"`: `Failed: 3`
  (the copy's gate prints "SDL could not create a GPU device: SDL_HINT_GPU_DRIVER no-such-driver
  unsupported!" 29 times a run). With `ECONOMICON_GATE_SOLUTION=.github/macos-gate.slnf`: `Passed: 3`.
**Chosen:** (a) with the variable. `GateSolutionTests` (fast) hold the filter to every project of
`Economicon.slnx` but the three, so a project a later child adds cannot fall out of macOS's gate unseen: the
test goes red until the filter lists it (or, for a new GPU test project, until someone decides it joins the
three, which is the owner's answer to widen).
**A path through a link (first attempt, run 48310158523).** The copy's gate was first given the filter as a
full path built from the copy's folder. macOS then failed one test inside the copies,
`TestMod_DeclaresAReferenceToEconomiconCoreAlone` ("Sequence contains no matching element": no `TestMod`
entry in `Economicon.Cli.Tests.deps.json`), which passed in the outer gate of the same job. The temp folder on
macOS is reached through a link (`/var` to `/private/var`), and the gate finds the copy with git by its real
path; with the default solution every path came from there. The filter is now passed as a path from the
folder the gate runs in, which is what the test asserts.
Run 48314344125 is green on macOS with that one change.

### The three systems after the change (CI run 48314344125, commit 6de1d5d)
https://github.com/tgg12321/economicon/actions/runs/48314344125: all four jobs green, the first fully green
run on this branch since the GPU tests arrived (T2).

| System (image) | The gate (`check.ps1 -Full`) | The program, on its main thread | Pixel checks | Report artifact |
|----------------|------------------------------|--------------------------------|--------------|-----------------|
| Windows x64 (`windows-2025-vs2026`) | `GREEN in 230.6s`, every project | `direct3d12`, "Microsoft Basic Render Driver" | 3 of 3 at 2560×1440, 0 wrong pixels, 0 bytes per frame | `render-smoke-report-windows-latest` (id 16289054128) |
| Linux x64 (`ubuntu-26.04`) | `GREEN in 250.6s`, every project, the GPU tests on worker threads included | `vulkan`, "llvmpipe (LLVM 22.1.2, 256 bits)" | 3 of 3, 0 wrong pixels, 0 bytes per frame | `render-smoke-report-ubuntu-latest` (id 16290944817) |
| macOS ARM64 (`macos-26-arm64`) | `GREEN in 283.3s`, with the filter: every project but the three GPU test projects | `metal`, "Apple Paravirtual device" | 3 of 3, 0 wrong pixels, 0 bytes per frame | `render-smoke-report-macos-latest` (id 16292556933) |

- The three systems' reports carry the same three checksums as this PC's Direct3D 12 run today (`9437243a…`,
  `b5845963…`, `4b1bc406…`): five backend and device pairs, one picture.
- Linux: `mesa-vulkan-drivers` 26.2.4-1ubuntu1~26.04.1 installed by the step; `libvulkan1` 1.4.341.0-1 was on
  the image. A windowless device works on NUnit's worker threads there. No fast test went over its second on
  the software device (the gate's inner fast runs are green).
- `native-aot` (Linux): green. The regular build and the native binary both draw through `vulkan` on llvmpipe,
  each 3 of 3 checks with 0 wrong pixels and 0 bytes per frame, and `cmp` finds their `sha256` lines equal. The
  publish step still shows no warning.
- The runs before it: 48310158523 (commit 2c99905) Windows, Linux and `native-aot` green, macOS red for the
  linked path above. 48312229789 (commit e061787, the fix) Windows, Linux and `native-aot` green; its macOS
  job sat in GitHub's queue for half an hour and was cancelled there, so the fix is shown by 48314344125.
- CI on the goal branch is green on the three OS jobs for the clear and readback, and no system is left red.

### Evidence
- Fast check at the start: `GREEN in 32.8s`. At the end: `GREEN in 24.3s` ([ok ] build 16.5s; [ok ] tests
  (fast) 6.0s; [ok ] guard scan 1.8s).
- `tests/Economicon.Quality.Tests`, `GateSolutionTests` (5 fast tests pass):
  `MacGateFilter_HoldsEveryProjectOfTheSolution_ButTheTestsThatNeedAGpuDevice`,
  `MacGateFilter_FiltersTheSolutionAtTheRepoRoot`,
  `CheckArguments_WithNoSolutionNamed_RunTheGateOnTheSolutionItFinds(null|"")`,
  `CheckArguments_WithASolutionNamed_RunTheGateOnThatFileFromTheFolderTheGateRunsIn`.
  Red first: the three `CheckArguments` cases on `NotSupportedException` against a stub, and the first test
  against a filter with a GPU test project put back by hand: `Extra (1): <
  "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj" >` (reverted, never committed). After the
  macOS failure the last test was changed first and was red: `Expected: ... "-Solution",
  ".github/macos-gate.slnf" But was: ... "/copy\.github/macos-gate.slnf"`.
- What each catches: a project added to the solution and missing from macOS's gate, or a fourth project
  quietly held out; a filter pointing at another solution; a copy's gate that ignores the solution CI named
  (macOS red again) or names it by a path through the link; a gate given `-Solution` on a system that named
  none.
- `PublicApiGateTests` with and without the variable, and the gate with and without the filter, on a PC with
  no usable driver: in the decision record above.

**Looked at:** the four job logs of run 48314344125 (each system's report as the program printed it, the
gate's closing lines, the driver step's `apt-cache depends` and `dpkg-query` output, the artifact uploads, the
native binary's report beside the regular build's and the `cmp` step), and this PC's full-size report for the
checksums. The guard refuses `gh run download`, so the artifacts themselves were not opened; the same JSON is
in each job's log.

**Notes for review, one reason each:**
- `.github/workflows/ci.yml`: the Linux driver step in both jobs, the matrix entry and `env` line that give
  macOS's gate its filter, and the native binary's run and comparison. Two removed lines are listed: the end
  of a comment that was extended, and the gate's call, which now passes `-Full` and, where a solution is
  named, `-Solution` through a table. The `native-aot` comment saying the binary is not run is replaced,
  because it now is.
- `.github/macos-gate.slnf`: new, the solution filter macOS's gate checks (question 3's answer).
- `tests/Economicon.Quality.Tests/RepoCopy.cs`: `CheckAsync` passes the solution CI named to the copy's gate
  (A12); with none named it runs exactly as before.

**Follow-ups noticed:**
- The hold-out on macOS ends at `m4-sample-ci` at the latest (the owner's answer). Until then a later child
  that adds a test project needing a GPU device makes `GateSolutionTests` red on purpose: adding it to the
  three is widening what the owner answered, so it goes to him.
- T10 adds the quad to the `native-aot` run; the comparison step already covers every `sha256` line.
- GitHub's macOS queue was slow today (one job cancelled after half an hour queued). At finish, a cancelled
  macOS job is re-read from the next run, not taken as red.
- The two tests seen failing now and then on the Windows runner (T4, T5) did not show in these three runs.

**What is left:** T9 (the shader and the quad; question 2 is answered, option 1) and T10.

## 2026-12-09: T9, one HLSL shader pair compiled for three backends, and a textured quad

`Economicon.Render` gains its first shader pair (`Shaders/TexturedQuad.vert.hlsl`, `.frag.hlsl`), compiled by
SDL_shadercross to DXIL, SPIR-V and Metal's source and carried inside the assembly; `CompiledShader.Load`
gives the form a backend takes; `TexturedQuad` (a pipeline, a nearest sampler, a texture made from pixels in
code and a vertex buffer of four corners) and `OffscreenTarget.DrawQuadAndReadFrame`. The quad's pixels are
right under every texel and around it through Direct3D 12 and through Vulkan, at 0 bytes per frame. Question
2 was answered with option 1, and nothing beyond it was used. **No binding gap met**: every SDL_gpu function
and struct the quad needs is in the package with the header's shape (read by reflection from `SDL3-CS.dll`).

### Decision: how SDL_shadercross and its compilers are obtained, on this PC and in CI (T9, 2026-12-09)
**Options, native Windows:** (a) Build SDL_shadercross and SPIRV-Cross from their official sources with the
CMake, Ninja and MSVC inside Visual Studio, against Microsoft's DXC release binaries and SDL's own development
kit (the owner's answer, option 1). Measured: both builds and installs in 31 s, nothing installed, everything
under `tmp/t9/`. (b) `SDLSHADERCROSS_VENDORED=ON`, DXC built from source too: an LLVM-sized build, and not
what was answered. (c) libsdl-org's CI artifacts: not granted.
**Options, CI:** (a) No runner gets the tool: the compiled forms are committed and CI builds with them (the
answer's stated preference). (b) Each job builds the tool as above before the gate: minutes per job on three
systems, and macOS has no DXC binary from Microsoft, so DXIL could not be made there at all.
**Sources (opened in this session):** libsdl-org/SDL_shadercross at commit `44d743a` (2026-12-02), cloned
into `tmp/t9/shadercross-src`: `README.txt`, `CMakeLists.txt` (lines 40-55 the options, 145-164 the
non-vendored path: `find_package(spirv_cross_c_shared)` and `DirectXShaderCompiler_ROOT` fixed to
`external/DirectXShaderCompiler-binaries`), `cmake/FindDirectXShaderCompiler.cmake` (the folder layout it
wants: `windows/inc`, `windows/bin/x64`, `windows/lib/x64`),
`build-scripts/download-prebuilt-DirectXShaderCompiler.cmake` (the pinned URL and SHA-256), `src/cli.c` (lines
43-58 the options; 427-463: source, destination and stage are read from the file names `.hlsl`,
`.dxil`/`.spv`/`.msl`, `.vert`/`.frag`), `src/SDL_shadercross.c` line 1637 ("Metal doesn't allow a "main"
entrypoint ... main -> main0 on MSL"). https://github.com/libsdl-org/SDL/releases/latest (redirects to
`release-3.4.22`).
**Chosen:** (a) and (a). What was obtained, all under the git-ignored `tmp/t9/`:

| Piece | From | Version |
|-------|------|---------|
| SDL_shadercross | `git clone https://github.com/libsdl-org/SDL_shadercross` | commit `44d743a8035bb1fb888ffd86c3b1ec30d4ddb2a6` |
| SPIRV-Cross | its submodule alone (`git submodule update --init --depth 1 external/SPIRV-Cross`) | commit `f11ba9f0b21ba8fc15153d50a2a1ae31ab1cf8f7` |
| DXC | Microsoft's `dxc_2026_02_20.zip` (v1.9.2602), the copy T1 downloaded | SHA-256 `a1e89031421cf3c1fca6627766ab3020ca4f962ac7e2caa7fab2b33a8436151e`, equal to shadercross's pin |
| SDL3 development kit | https://github.com/libsdl-org/SDL/releases/download/release-3.4.22/SDL3-devel-3.4.22-VC.zip | SHA-256 `8e2abf2c6a0d91593b1cc9af6da5368f916da7fc8defae1bb1921247ba30954b` |

The commands (`tmp/t9/build.cmd`, run from a plain shell inside `tmp\t9`; `%T9%` is that folder, `%VS%`
Visual Studio's):
```
unzip dxc_2026_02_20.zip -d shadercross-src/external/DirectXShaderCompiler-binaries/windows
call "%VS%\VC\Auxiliary\Build\vcvars64.bat"
set PATH=%VS%\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin;%VS%\Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja;%PATH%
cmake -S shadercross-src\external\SPIRV-Cross -B build-spirv-cross -G Ninja -DCMAKE_BUILD_TYPE=Release -DSPIRV_CROSS_SHARED=ON -DSPIRV_CROSS_STATIC=ON -DSPIRV_CROSS_CLI=OFF -DSPIRV_CROSS_ENABLE_TESTS=OFF -DCMAKE_INSTALL_PREFIX=%T9%prefix
cmake --build build-spirv-cross -j 8 && cmake --install build-spirv-cross
cmake -S shadercross-src -B build-shadercross -G Ninja -DCMAKE_BUILD_TYPE=Release -DSDLSHADERCROSS_VENDORED=OFF -DSDLSHADERCROSS_DXC=ON -DSDLSHADERCROSS_INSTALL=ON -DCMAKE_PREFIX_PATH=%T9%prefix;%T9%sdl-devel\SDL3-3.4.22 -DCMAKE_INSTALL_PREFIX=%T9%prefix
cmake --build build-shadercross -j 8 && cmake --install build-shadercross
```
`exit 0 in 31s`. The tool is then one folder, `tmp/t9/tool/`: `shadercross.exe`, `SDL3_shadercross.dll`,
`spirv-cross-c-shared.dll` (from `prefix/bin`), `SDL3.dll` (the kit's `lib/x64`), `dxcompiler.dll` and
`dxil.dll` (the zip's `bin/x64`). None of it ships in a game or is referenced by any project. The kit is SDL
3.4.22 and the package's runtime is 3.5.0: the kit serves only the tool.

### Decision: how the build compiles the shaders, and whether the compiled forms are committed (T9, 2026-12-09)
**Options:** (a) A target in `Economicon.Render.csproj`, `CompileShaders`, before the build: for every
`Shaders/*.hlsl` it runs `shadercross <file> -o Shaders/Compiled/<name>.{dxil,spv,msl}`, only where the
property `Shadercross` (or an environment variable of that name) gives the tool's path, and only when a source
is newer than its outputs. The six compiled files are committed and embedded in the assembly, so a machine
without the tool (every CI runner, a fresh clone) builds with them as they are. (b) The same target with
nothing committed: every machine that builds the engine needs the tool, macOS cannot make DXIL, and game
makers building against the engine's source would need it too. (c) A script under `scripts/` that compiles
them: a process file, the owner's. (d) No build step, a command in a document: "at build time" (goal.md) would
not hold, and a changed shader would wait on someone remembering.
**Sources:** the owner's answer to question 2 ("Prefer committing compiled shaders so no CI runner needs the
tools"); design §10 (precompiled per platform); `src/cli.c` as above. Experiments on this PC: the six files
compiled twice (by hand, then by the target) are byte for byte equal (`sha256sum`, `SAME-AS-FIRST-COMPILE`),
and after touching both sources the target recompiled all six and `git status` stayed clean, so recompiling
never dirties the tree. A second build prints `Skipping target "CompileShaders" because all output files are
up-to-date`. A shader that does not compile fails the build with DXC's message
(`EXEC : error : Failed to compile DXIL from HLSL: ... hlsl.hlsl:11:1: error: unknown type name 'oops'`).
**Chosen:** (a). **How shaders get compiled:**
- **Native Windows:** `dotnet build src/Economicon.Render -p:Shadercross=<path to tmp/t9/tool/shadercross.exe>`
  (or `Shadercross` set in the environment of any build or gate run), then commit the changed files under
  `Shaders/Compiled/`. The tool takes the stage and both formats from the file names, so a new shader is a
  new `Name.vert.hlsl` or `Name.frag.hlsl` and nothing else.
- **CI:** not compiled there. The three systems build with the committed forms; no runner has the tool.

`.gitattributes` marks `*.dxil` and `*.spv` binary; Metal's form is text and checks out with LF everywhere.

### Decision: how a compiled shader reaches the device (T9, 2026-12-09)
**Options:** (a) Embedded in `Economicon.Render` under its file name; `CompiledShader.Load(shader, gpuBackend)`
(public) returns the bytes, and an internal table (`ShaderForm`) maps SDL's backend name to the file
extension, SDL's shader format and the entry point (`main`; `main0` for Metal). (b) Loose files beside the
assembly: a second thing to copy for every host, test and NativeAOT publish, for six small files. (c) Asking
the device for its formats (`SDL_GetGPUShaderFormats`) with no table: Metal's entry point still needs one.
**Sources:** `SDL_gpu.h` (SDL's `main`, the copy in `tmp/t3/sdl-src/`, read again in this session) lines
3056-3099 (HLSL register spaces: a fragment shader's textures and samplers in `space2`) and 3222-3228
(Direct3D 12 vertex inputs are `TEXCOORD0`, `TEXCOORD1`, ...); `SDL_gpu_metal.m` lines 850-880 (Metal's source
is taken by pointer and length, the entry point by name, `main0` when none is given).
**Chosen:** (a). `Load` is public because the test of "a backend with no compiled form" cannot be reached with
a real device (every backend SDL has is compiled for) and tests go through the public surface; it throws
`NotSupportedException` naming the shader and the backend. The engine's shader list, and shaders a mod can
reach, are `m4-meshes-materials`'s (goal.md *Out*; the spike has no mod item).

### Decision: the quad's types (T9, 2026-12-09)
**Options:** (a) `TexturedQuad(App, textureWidth, textureHeight, texturePixels)`: four corners in a vertex
buffer (position and texture coordinate, a triangle strip), at a fixed place, the middle of whatever target
it is drawn to, a quarter in from each edge; `OffscreenTarget.DrawQuadAndReadFrame(colour, quad, pixels)`
clears, draws, downloads and returns the frame's three stamps as `ClearAndReadFrame` does (T10 measures
`quad-spike` with them). (b) No vertex buffer, corners from the vertex's number in the shader: less code, but
vertex buffers, their upload and the pipeline's vertex layout are what every sprite and mesh will use, and
they are the structs most likely to be mistyped in the bindings. (c) A placement given by the caller or a
uniform: a camera in all but name, which is `m4-render-core`'s.
**Sources:** goal.md (*Out*: "the spike's types are the smallest that work"; risk "SDL_gpu from C# is lightly
trodden"); the pixel tests below.
**Chosen:** (a). In a 64 by 32 target with a 4 by 2 texture every texel is a block of 8 by 8 pixels and no
pixel's centre lies on an edge, so every pixel has one right colour on any GPU.

### Evidence
- Red first: the eight `CompiledShaderTests` against a `Load` that only threw; then 13 of 19
  `TexturedQuadTests` against a quad that drew nothing (`..._UnderEachTexel_...(0,0): Expected: 0 But was: 64`
  for each of the eight texels, the allocation test, the disposed quad, the three creation checks).
- **Direct3D 12** (SDL's pick): `dotnet test tests/Economicon.Render.Tests --filter
  "FullyQualifiedName~TexturedQuadTests|FullyQualifiedName~OffscreenTargetTests|FullyQualifiedName~CompiledShaderTests"
  --logger "console;verbosity=detailed"` gives `Total tests: 44`, `Passed: 44`, with
  `GPU backend: direct3d12, device: NVIDIA GeForce RTX 3090`.
- **Vulkan, forced by name from outside the tests** (`SDL_GPU_DRIVER=vulkan` in the run's environment, as in
  T3): the same command, `Passed: 44`, with `GPU backend: vulkan, device: NVIDIA GeForce RTX 3090`.
- The pixel tests: `DrawQuadAndReadFrame_UnderEachTexel_GivesThatTexelsColourInEveryPixel` (eight cases, one
  per texel, every pixel of its block) and `..._OutsideTheQuad_GivesTheClearColourInEveryPixel` (the four
  bands around the quad, after another colour). Each takes under 10 ms.
- **Zero allocation**: `DrawQuadAndReadFrame_FrameAfterFrame_AllocatesNothing` (4 warm-up frames, 16
  measured) was green the first time the real loop ran. Shown able to fail with `GC.KeepAlive(new byte[16]);`
  put by hand into `TexturedQuad.Draw`: `Expected: 0 But was: 640` (16 frames of 40 bytes), reverted and never
  committed.
- The compiled forms: `CompiledShaderTests.Load_OfAShaderForABackend_GivesTheFormThatBackendTakes` (six cases:
  each form begins as its kind does, `DXBC`, SPIR-V's magic number, `#include <metal_stdlib>`) and
  `Load_WhereNoCompiledFormExists_ThrowsNamingTheBackendAndTheShader` (a backend none is compiled for, and a
  shader that does not exist). Sizes: vertex 3072 (DXIL), 620 (SPIR-V), 496 bytes (Metal); fragment 3660, 756,
  450.
- Fast check: `GREEN in 29.7s` (build 18.0 s, fast tests 9.4 s, guard scan 2.3 s; other lanes were building).

**Looked at** (`tmp/t9/look`, a throwaway program on the public API, Release, both backends by name): the
64 by 32 picture printed one character per pixel shows the quad in columns 16 to 47 and rows 8 to 23, the
four texels of the upper row as `0 1 2 3` and of the lower as `a b c d`, each a block of 8 by 8, the same
through Direct3D 12 and Vulkan; `pixel (16,8) = [40,40,255,255], (47,23) = [190,140,255,255]`. At 2560×1440:
`wrong pixels 0 of 3686400` on both. Start to GPU finished over 50 frames, the PC in use: median 3.55 ms, max
5.79 ms (Direct3D 12); median 2.48 ms, max 44.95 ms (Vulkan, one slow frame). Evidence only; `quad-spike` is
measured by the smoke program in T10.

**Notes for review, one reason each:**
- `src/Economicon.Render/PublicAPI.Unshipped.txt`: `CompiledShader`, `TexturedQuad` and
  `OffscreenTarget.DrawQuadAndReadFrame` declared.
- `src/Economicon.Render/Economicon.Render.csproj` (not listed by the gate): the `CompileShaders` target and
  the embedded compiled shaders, as decided above.
- `.gitattributes`: `*.dxil` and `*.spv` are binary, so git never rewrites their bytes.
- `tests/Economicon.Render.Tests/Pixels.cs`: gains a count over one block of a picture; the existing count is
  unchanged.

**Follow-ups noticed:**
- Metal's compiled form exists and loads by backend, and has never been run: T10 draws the quad on macOS from
  the smoke program. The tool's default Metal language version (1.2.0, `--msl-version`) is untried there.
- Nothing checks that the committed compiled forms still match the HLSL beside them on a machine without the
  tool. One pair, compiled once, is this goal's whole use; `m4-meshes-materials` owns the engine shader list
  and is where a check (for example a hash of each source kept with its compiled forms) belongs.
- The tool lives under the git-ignored `tmp/t9/`, so a new worktree rebuilds it with the commands above
  (31 s). A script for that would be a process file, the owner's to add.
- A quad made on one `App` and drawn after that `App` is disposed throws `ObjectDisposedException`, as a
  target does; `m4-render-core` decides who owns GPU resources.
- The guard hook reads `gh api` as outside its set, so SDL's latest release was found from the public
  releases page with no sign-in.

**What is left:** T10.

## 2026-12-09: T10, the quad on every system and in the native build, its numbers, and keep or switch

The render smoke program now draws the textured quad after the clear and readback, and its report carries a
`quad` section: two pixel checks of the loop's last frame (every pixel under the quad against its texel, every
pixel around it against the clear colour), the frame times of the quad's loop by the `fence-wait` method, and
its bytes per frame. A wrong pixel or an allocating frame of the quad exits 1, as the clear's do. CI needed no
new step: each system's job already runs the program and uploads its report, and the `native-aot` job already
compares every `sha256` line of the two builds' reports, which now include the quad's.

### Decision: how the program checks the quad's pixels at any size (T10, 2026-12-09)
**Options:** (a) `PixelCheck.OfAQuad` judges every pixel whose centre is not on an edge: under the quad against
its texel, around it against the clear colour, in whole-number arithmetic; a pixel whose centre lies exactly on
an edge of the quad or between two texels is in neither check. At 2560×1440 (and any width divisible by 8 and
height by 4) no centre lies on an edge and every pixel is judged: 921,600 under and 2,764,800 around. (b)
Refuse sizes where a centre lies on an edge: every pixel always judged, but `--size 160x90`, which the existing
tests and T4's records use, becomes a usage error and those tests' sizes would have to change. (c) Trust the
rasterizer's top-left rule on edge pixels: the same on a conforming GPU, but one more thing a software driver
could differ on, for rows the check does not need.
**Sources:** T9's `TexturedQuadTests` (a 64 by 32 target chosen so no centre lies on an edge); the runs below.
**Chosen:** (a). At 160×90 the quad's upper and lower edges run through the centres of rows 22 and 67, so
3,520 pixels are judged under it and 10,720 around; the test states those counts.
The quad's run is `SmokeRun.QuadOn`, apart from `SmokeRun.On`: the existing fast tests each run `On` once, and
adding a pipeline and a second loop to each would bring them near 1 s on a build server's software GPU (T4).
The fixture runs `QuadOn` once in its set-up and two tests read it. The texture is the 4 by 2 checkerboard
T9's tests use, generated in code; it and the target share one format (`R8G8B8A8_UNORM`, T3's record).

### `quad-spike` on this PC (Release, offscreen 2560×1440, RTX 3090)
`src/Economicon.RenderSmoke/bin/Release/net10.0/Economicon.RenderSmoke.exe --gpu-driver <direct3d12|vulkan>
--report runs/render-smoke/t10-quad-<driver>-<n>.json`, three runs each, every one exit 0, the quad's two
checks `0 wrong of 921600` and `0 wrong of 2764800`, `allocatedBytesPerFrame` 0 for the clear and for the quad,
method `fence-wait`. A quad frame is one clear, the quad, the download of the target and the copy into the
caller's buffer. 16 measured frames after 4 warm-up frames; ms, minimum / median / maximum of the 16:

| Backend, run | Quad: CPU submit time | Quad: frame time | Clear-only loop: frame time |
|--------------|-----------------------|------------------|-----------------------------|
| Direct3D 12, 1 | 0.022 / 0.036 / 0.092 | 1.379 / 3.200 / 5.750 | 1.391 / 3.396 / 5.393 |
| Direct3D 12, 2 | 0.026 / 0.040 / 0.063 | 1.406 / 2.305 / 5.232 | 1.371 / 3.107 / 5.559 |
| Direct3D 12, 3 | 0.026 / 0.036 / 0.088 | 1.403 / 2.723 / 5.502 | 1.393 / 2.999 / 5.787 |
| Vulkan, 1 | 0.017 / 0.026 / 0.048 | 1.370 / 3.061 / 3.566 | 1.353 / 3.160 / 4.089 |
| Vulkan, 2 | 0.016 / 0.028 / 0.036 | 1.381 / 3.205 / 4.301 | 1.401 / 3.282 / 4.014 |
| Vulkan, 3 | 0.015 / 0.021 / 0.039 | 1.363 / 3.102 / 3.731 | 1.355 / 2.875 / 3.983 |

The quad adds nothing that can be told from the clear-only loop: the frame is the 14.7 MB download and its
copy (T7), not the drawing. **What else was running:** the PC was in use; a snapshot right after the runs
showed a Java program (`javaw`) using 23 % of the GPU's 3D engine and the CPU at 3 %. Judged as measured: no
budget is judged and no baseline recorded (goal.md *Performance*). 16 frames give no 99th percentile;
`m4-render-core` measures presentation scenes in `econ bench`.

### The native build with the quad (`win-x64`, this PC)
```
$env:Path = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer;" + $env:Path
dotnet publish src/Economicon.RenderSmoke -c Release -r win-x64 -p:PublishAot=true -p:TrimmerSingleWarn=false -o tmp/t10/aot "-clp:Summary"
  Generating native code
  Economicon.RenderSmoke -> ...\tmp\t10\aot\
Build succeeded.
    0 Warning(s)
    0 Error(s)
```
`-p:TrimmerSingleWarn=false` only makes each warning from inside a package print on its own line; there are
none, so **no warning comes from inside `ppy.SDL3-CS`** with shaders, a pipeline, a sampler, a vertex buffer
and a texture upload now reached. `Economicon.RenderSmoke.exe` 2,331,648 bytes, `SDL3.dll` 3,121,664 bytes; the
compiled shaders are inside the binary (embedded in `Economicon.Render`).
**The same pixels:** the regular build and `tmp/t10/aot/Economicon.RenderSmoke.exe`, each with
`--gpu-driver direct3d12` and `--gpu-driver vulkan` and `--report tmp/t10/<jit|aot>-<driver>.json`, all four
exit 0. The lines of the two reports that carry the backend, the device, every `wrongPixels`, every `sha256`
and both `allocatedBytesPerFrame` are equal as text, for each backend. Every `wrongPixels` is 0, both bytes per
frame are 0, and the checksums are the same in all four reports:
- the three clears as in T5: `9437243a…2333ab8`, `b5845963…f07e2be6`, `4b1bc406…adf9476c`
- the quad's last frame: `45fe6c2f61cdc529751e48961db66f9b848e68362629596049ae8cb8c1d23e18`

### The quad on the three systems and in CI's native build (run 48323141738, commit 2844db9)
https://github.com/tgg12321/economicon/actions/runs/48323141738: the three OS jobs and `native-aot`, all green.
Shaders are not compiled there: every system builds with the committed forms (T9's record), so this run is
also the first time each compiled form ran on a build server, and the first time Metal's form ran anywhere.
Each system's report is the artifact `render-smoke-report-<os>` and is printed in its job's log; the program
ran at 2560×1440 on its own main thread.

| System (image) | Backend, device | Quad: under / around | Bytes per frame (clear, quad) | Quad frame, ms (min / median / max) | Gate |
|----------------|-----------------|----------------------|-------------------------------|-------------------------------------|------|
| Windows x64 (`windows-latest`) | `direct3d12`, Microsoft Basic Render Driver | 0 wrong of 921,600 / 0 wrong of 2,764,800 | 0, 0 | 19.2 / 20.0 / 58.6 | `GREEN in 331.5s`, `TexturedQuadTests` inside it |
| Linux x64 (`ubuntu-26.04`) | `vulkan`, llvmpipe (LLVM 22.1.2, 256 bits) | 0 wrong / 0 wrong | 0, 0 | 4.6 / 4.9 / 5.8 | `GREEN in 217.8s`, `TexturedQuadTests` inside it |
| macOS ARM64 (`macos-26-arm64`) | `metal`, Apple Paravirtual device | 0 wrong / 0 wrong | 0, 0 | 1.7 / 1.8 / 2.0 | `GREEN in 144.3s`, over the filter that leaves the GPU test projects out (Q3's answer); the program is what draws the quad there |

- **One picture everywhere.** The quad's checksum is `45fe6c2f…c1d23e18` in all three reports, the same as on
  this PC through Direct3D 12 and through Vulkan: five backend and device pairs, the same 3,686,400 pixels.
  The three clears' checksums are T5's on every system too.
- **The quad's pixel test in CI**: `TexturedQuadTests` (and `CompiledShaderTests`) run inside the gate on
  Windows and Linux, on worker threads, and both gates are green. On macOS no test can create a device (A5), so
  the quad is proven there by the program's two checks, every pixel.
- **`native-aot` (`linux-x64`)**: `dotnet publish src/Economicon.RenderSmoke -c Release -r linux-x64
  -p:PublishAot=true -o "$RUNNER_TEMP/render-smoke-aot"` ends "Generating native code" with no warning line (a
  warning fails the step). The native binary and the regular build each ran there (`vulkan`, llvmpipe), and
  the step "The two reports carry the same pixels" compares every `sha256` line of the two reports with `cmp`:
  equal, five lines, the quad's among them.
- The software GPUs' times judge nothing; they show the fence wait counts the GPU's work there too (the quad
  frame on the Windows runner is 20 ms against 0.2 ms of submit).
- Runs 48320206321 (T9's shaders) is green on all four jobs. 48318855741's macOS job was cancelled by the
  hosted queue after 49 minutes of waiting; 48321203984 and 48321934608 still had their macOS job queued when
  this was written (their other three jobs are green). The macOS queue took 26 minutes for this run.

### Decision: keep SDL_gpu or switch (T10, 2026-12-09)
**Question:** Does SDL_gpu, reached from C# through `ppy.SDL3-CS`, do what M4 needs, or did the spike find
something it cannot do?
**Options:** (a) Keep SDL_gpu. (b) Park a switch to FNA3D for the owner. FNA3D is cited from the design only
("spike first, FNA3D as alternate", `docs/design/2026-12-04-engine-design.md:498`; the epic's *Owner decides*,
`work/m4-platform-2d/goal.md:308`): nothing about it was researched, built or installed.
**Evidence, all from this goal:**
- *Readback.* An offscreen target cleared and downloaded with every pixel exact at 160×90 and 2560×1440,
  through Direct3D 12 and Vulkan on this PC (T3) and on WARP, llvmpipe and Apple's paravirtual Metal device in
  CI (T4, T8).
- *The quad.* One HLSL pair compiled to DXIL, SPIR-V and Metal's source, a pipeline, a sampler, a texture
  upload and a vertex buffer: every pixel right, one checksum on five backend and device pairs (T9, above).
- *Binding gaps met: none.* Every SDL_gpu function and struct used (device, texture, transfer buffer, command
  buffer, render and copy passes, fences, shaders, pipeline, sampler, buffers, hints, version) is in the
  package with the header's shape (T2, T3, T6, T7, T9; nothing new was needed in T10).
- *AOT.* The program publishes with NativeAOT for `win-x64` and `linux-x64` with 0 warnings, none from inside
  the package, and the native binaries draw the same pixels as the regular builds (T5, above).
- *Allocation.* 0 bytes per frame for the clear's loop and the quad's, in tests and in every report.
- *Three systems.* Windows and Linux render with what the owner granted; macOS renders from a main thread.
- *Frame timing.* Fences give a frame's time where the GPU finishes it, at 0 bytes per frame (T6, T7).
**What it could not do, or costs** (none stops a renderer; each is carried to the child that meets it):
1. No GPU timestamps and no native handles: GPU time per pass cannot be measured through SDL_gpu, only per
   frame (T6). Per-pass times would need a change to SDL itself.
2. On macOS a GPU device exists only on the process's main thread (Metal needs SDL's Cocoa video driver), so
   in-process tests cannot draw there and those test projects are held out of its gate until `m4-sample-ci` at
   the latest (A5, A12, Q3). A host that owns its main thread, as a game does, is unaffected.
3. On Direct3D 12 `SDL_WaitForGPUFences` holds the submit lock, so a second thread waiting on fences gains
   nothing (T6); `m4-render-core` polls a small ring of fences instead (A10's option b).
4. The package ships a build of SDL's development branch (it reports 3.5.0), not a tagged release (T1). No
   fault was met in it. A later package version is a one-line change the owner makes.
5. SDL_shadercross has no release and Microsoft publishes no DXC binary for macOS: the tool is built from
   source on Windows in 31 s and the compiled shaders are committed (T9, A13).
6. Forcing Vulkan on this PC logs "Installed Vulkan doesn't implement the VK_EXT_headless_surface extension";
   the device is still created and draws right (A5).
**Chosen:** (a) **SDL_gpu is kept.** Every *Done when* item that tests it holds, on three systems and five
backend and device pairs, with no binding gap and no AOT warning. No question is parked and no work moves to
FNA3D.

### Gates
- **Here:** `pwsh -NoProfile -File scripts/check.ps1 -Full` (Visual Studio's installer folder on `PATH`):
  `GREEN in 105.7s` ([ok ] build 13.6s; [ok ] tests (all) 90.5s; [ok ] guard scan 1.5s), on a PC in use.
  **Beside the planning baseline** (*Planned*, run 2): `GREEN in 97.0s` (build 3.0 s, tests (all) 93.6 s, guard
  scan 0.4 s). The tests take no longer with the four new test projects in; the difference is the build, which
  was warm in the baseline run. The fast gate: `GREEN in 9.7s`.
- **`../tradegame-game`** (`89dfc51`, on `main`), with the environment variable `EngineRoot` set to
  `C:/Users/Trenton/source/repos/economicon--m4-gpu-spike/` (`dotnet msbuild src/Game/Game.csproj
  -getProperty:EngineRoot` prints that path): `pwsh -NoProfile -File scripts/check.ps1 -Full` gives
  `GREEN in 7.3s` ([ok ] build 5.1s; [ok ] tests (all) 2.0s; [ok ] guard scan 0.1s), and
  `git -C ../tradegame-game status --porcelain` prints nothing. No file in that repo was changed.
- **CI on the goal branch:** run 48323141738, the three OS jobs and `native-aot`, green.

### Every choice under *Agents decide* has its record
| Choice (goal.md) | Record |
|------------------|--------|
| The `ppy.SDL3-CS` version | T1, "which `ppy.SDL3-CS` version" |
| SDL subsystems; window or video subsystem per OS | T2, "which SDL subsystems `App` starts"; A5 |
| Shape and names of `App` and the render types, their public API | T2 "the shape of `App`", T3 "the spike's render types", T7 "where the three stamps are taken", T9 "how a compiled shader reaches the device" and "the quad's types" |
| Where the spike program lives, kept or deleted | T4 "where the spike program lives"; A9 (kept, so `finish-goal` deletes nothing) |
| Where the architecture test lives | T2, "The architecture test" |
| Texture and target formats | T3 "the colour target's format"; the quad's texture takes the same format (this entry) |
| The readback path | T3 "the readback path"; A8 |
| The frame-timing method | T6 "how a frame's time is taken"; A10 |
| How GPU tests are grouped and named | T2 "how GPU fixtures are grouped"; A7 |
| CI step layout and report format | T4 "the CI step layout", "the report's format"; T5 (checksums); T8 (macOS's gate); this entry (the quad) |
| How SDL_shadercross is obtained; compiled shaders committed | T9, both records; A13 |
| Exception types | T2 "the shape of `App`, shutdown, the exception" |
| Internal naming and file layout | in each task's type records; nothing chosen apart from them |

### Evidence
- Red first: 13 of 43 failed against stubs: `ExitCodeFor_WithAFailedPixelCheckOfTheQuad_IsOne` and
  `..._WithBytesAllocatedPerFrameOfTheQuad_IsOne` (`Expected: 1 But was: 0`), the nine `OfAQuad_...` cases
  (`Expected: (16, 0) But was: (0, 0)`, `Expected: (8, 0, 32, 0) But was: (222, 0, 222, 0)`), the two
  `QuadOn_...` tests (`Expected: (4, 2) But was: (0, 0)`, `Expected: "fence-wait"`) and
  `Run_OnASmallTarget_ExitsZero_...`. `ToJson_OfARunWithAQuad_...` passed at once (the serializer is generated
  from the record); shown able to fail with `[JsonIgnore]` put by hand on the quad's `FrameTiming`
  (`NullReferenceException` at `quad["frameTiming"]["method"]`), reverted, never committed.
- `dotnet test tests/Economicon.RenderSmoke.Tests`: `Passed: 43`, slow ones included. The `OfAQuad` tests take
  their pictures from rows of characters written by hand, not from the arithmetic under test.
- Test changes, with reasons: `Run_OnASmallTarget_ExitsZero_...` also checks the report's quad section and
  `Run_WithAGpuDriverSdlDoesNotHave_...` that it is null; `SmokeReportTests.ReportOf` passes the new field;
  `SmokeRunTests`' set-up also runs the quad once. Nothing removed, renamed or loosened.
- Notes for review, reason: `.github/workflows/ci.yml`: one step's name and one comment now say the quad is
  drawn and compared too; no step added or removed.

**Looked at:** the reports the program wrote on this PC at 2560×1440 through both backends (the quad section,
its two checks, 16 submit and 16 frame times, bytes per frame); the same from the native binary; the three
build servers' report artifacts, downloaded and read; the `native-aot` job's log, both reports and the
comparison step.

**Follow-ups noticed:**
- Where the quad cannot be created the program's report holds SDL's error and no pixel checks, the clear's
  included; a report that keeps what passed before the failure would say more. Not met on any system.
- `m4-render-core`: a frame on the frame path should not wait for a full-size download (A8, T7).
- For the owner's list (from T4 and T5, unchanged): two tests that are not this goal's fail now and then for
  time on the Windows runner; the macOS queue can hold a run for 25 to 50 minutes.

**What is left:** nothing; every task passes. `finish-goal` is next.

## 2026-12-09: Adversary round 1

**Before the review:** every task in plan.json passed; `pwsh -NoProfile -File scripts/check.ps1 -Full` on
`552b55b`: `GREEN in 105.5s` ([ok ] build 17.6s; [ok ] tests (all) 86.6s; [ok ] guard scan 1.3s). status.md
rewritten and committed (`bf58277`) before the adversary ran.

**Verdict: FIX FIRST.** One blocking finding; the rest are notes. The adversary re-ran the full gate on
`bf58277` in its own worktree (`GREEN in 104.4s`) and found every "Notes for review" entry has its reason here.

**Finding 1 (untested behaviour): becomes T11.** `src/Economicon.Platform/App.cs:59`; the test at
`tests/Economicon.Platform.Tests/AppLifetimeTests.cs:71`. A6 ("a graphics backend named in code wins over one
named in the environment") is not held by any test. `Create_WithAGpuDriver_AsksSdlForItOverADriverSdlWasToldOfElsewhere`
sets the hint with `SDL_SetHint` (normal priority), which a later normal-priority `SDL_SetHint` also overrides,
so it passes with or without `SDL_HINT_OVERRIDE`. SDL's `SDL_GPU_DRIVER` environment variable beats a
normal-priority hint, and nothing exercised it. Naming a driver (`App(gpuDriver)`, `--gpu-driver`) is behind
two *Done when* items ("with the driver forced by name, through Vulkan") and step 3 of *How the owner will
check it*.
- Mutation `SDL_SetHintWithPriority(SDL_HINT_GPU_DRIVER, gpuDriver, SDL_HINT_OVERRIDE)` to
  `SDL_SetHint(SDL_HINT_GPU_DRIVER, gpuDriver)`: `dotnet test tests/Economicon.Platform.Tests -c Release` gives
  `Passed! - Failed: 0, Passed: 13`, and the full gate stays green.
- The mutation is a real defect: `SDL_GPU_DRIVER=no-such-driver Economicon.RenderSmoke.exe --size 16x16
  --gpu-driver direct3d12` reports `"error": "SDL could not create a GPU device: SDL_HINT_GPU_DRIVER
  no-such-driver unsupported!"` mutated, and `"gpuBackend": "direct3d12", "error": null` unmutated.
- The adversary's probe test, which passed unmutated and failed mutated (`Failed: 1, Passed: 13`):
  ```csharp
  [Test]
  public void Create_WithAGpuDriver_WinsOverTheDriverSdlsEnvironmentVariableNames()
  {
      string backend;
      using (var found = new App()) { backend = found.GpuBackend; }
      unsafe { SDL3.SDL_SetEnvironmentVariable(SDL3.SDL_GetEnvironment(), "SDL_GPU_DRIVER", "no-such-driver", overwrite: true); }
      try
      {
          using var app = new App(backend);
          Assert.That(app.GpuBackend, Is.EqualTo(backend));
      }
      finally
      {
          unsafe { SDL3.SDL_UnsetEnvironmentVariable(SDL3.SDL_GetEnvironment(), "SDL_GPU_DRIVER"); }
      }
  }
  ```
- **Agreed.** T11 adds the test (restoring the variable to what the shell had, since the suite is also run
  with `SDL_GPU_DRIVER=vulkan`) and corrects A6's "proven by" line. No change to `src/` is expected.

**Notes (none blocks; none is a one-minute text fix, so each is a follow-up or goes to the owner):**
- *For the owner, before merge:* Q1, Q2 and Q3 were answered by the orchestrating session under his recorded
  overnight delegation, not by him. Q3's answer holds three test projects out of the macOS gate and installs
  `mesa-vulkan-drivers` per run on the Linux runner; Q2's brings DXC's binaries onto this PC. Each answer says
  so plainly. The summary lists them under *Before you merge*.
- Follow-up (`m4-sample-ci` at the latest): `.github/macos-gate.slnf` holds out whole test projects, so macOS
  also loses two fixtures that need no GPU (`CompiledShaderTests`, `RenderReferencesTests`).
- Follow-up: `Economicon.RenderSmoke --report ""` ends with an unhandled `System.ArgumentException` from
  `Program.cs:32`, not the usage exit 2. Nothing in the repo passes an empty path.
- Follow-up: `--size 1x1` (and `3x3`) judges 0 pixels under the quad and still exits 0. The default size and
  every size the repo uses judge pixels (2560×1440 judges all 3,686,400).
- Follow-up: `App`'s one-at-a-time guard is a check-then-act on `SDL_WasInit`; two threads creating an `App`
  at once could both pass. Not reached: every SDL fixture is `[NonParallelizable]`.
- Follow-up (`m4-render-core`): `OffscreenTarget.Dispose` and `TexturedQuad.Dispose` call `_app.Device`, so
  disposing them after their `App` throws. Documented and never done in the repo.
- Follow-up (`m4-meshes-materials`, already recorded in T9): nothing ties the committed compiled shaders to
  the HLSL on a machine without `shadercross`.
- Follow-up (`m4-render-core`, agreed, already recorded in T7 and T10): `ReadPixels` and `ClearAndReadFrame`
  block on a fence and own one download buffer; `ShaderForm.Of` is a closed `switch` over backend names; `App`
  holds exactly one device. The spike's types are the smallest that work (goal.md *Out*).
- Follow-up: `AppTests.Create_WithNoWindow_UsesSdlsOffscreenVideoDriverWhichNeedsNoDisplay` asserts
  `"offscreen"`, which is wrong on macOS; harmless while macOS holds that project out.
- Checked and held: goal.md's *Moddability* exemption (no defs, content, registries or statics added; a mod
  replacing a compiled shader is `m4-meshes-materials`'s).
- Not run by the adversary: a single smoke run at 5120×2880 and 7680×4320 (its command was refused by the
  session's permission check). goal.md sets no frame budget here; 0 bytes per frame was verified. Not run by
  this session either.

**Probes that held:** the full gate; `../tradegame-game` against its worktree (`GREEN in 10.3s`, nothing
changed there); the four checksums reproduced on Direct3D 12 and Vulkan and read from the macOS job's log; the
`win-x64` native publish (0 warnings, same checksums, 0 bytes per frame); 2000 frames of each loop at 0 bytes;
removing the fence wait fails 8 Render tests; adding `Economicon.Render` to `Economicon.Cli.csproj` fails the
architecture test; 200 rounds of create and release; `--clears 2000` (frame time at or above submit time on
every frame); the suite with `SDL_GPU_DRIVER=vulkan`; CI run 48323141738 green with the three report
artifacts; no process file in the diff.

**Next:** T11 with `work-task`, then `finish-goal` again (round 2 re-checks only finding 1). No summary yet.

**The stop gate at the end of this session (fast gate, tree clean at `a69a522`):** first run `RED in 54.0s`:
`RuntimeSettings_AreTheOnesEconRunsWith: took 1.3s; fast tests must take <= 1s` (build 36.2 s on a busy PC).
Re-run at once, nothing changed: `GREEN in 21.4s` ([ok ] build 10.6s; [ok ] tests (fast) 9.1s; [ok ] guard scan
1.7s). The same test, not this goal's, as in the planning baseline (*Planned*, run 1): load, not a defect on
this branch. The limit and the test were not touched (the owner's). It stays on the owner's follow-up list.

## 2026-12-09: T11, a test that a GPU driver named to `App` wins over `SDL_GPU_DRIVER`

**What changed:** one test, `Create_WithAGpuDriver_WinsOverTheDriverSdlsEnvironmentVariableNames`
(`tests/Economicon.Platform.Tests/AppLifetimeTests.cs`, `[Category("Slow")]`, in the fixture that is already
`[NonParallelizable]`), and A6's "proven by" line in questions.md. Nothing under `src/`. The test finds the
backend SDL picks (`new App().GpuBackend`), sets `SDL_GPU_DRIVER=no-such-driver` in SDL's own environment
(`SDL_SetEnvironmentVariable(SDL_GetEnvironment(), ...)`), creates an `App` naming the backend found and asserts
it reports that backend. A `finally` puts the variable back to the value read before (set again, or unset when
there was none). `Create_WithAGpuDriver_AsksSdlForItOverADriverSdlWasToldOfElsewhere` stays as it is.

**The bug it catches:** `App` setting its driver hint at normal priority, where SDL's environment variable
wins: `--gpu-driver` and `App(gpuDriver)` would then be ignored in a shell that sets `SDL_GPU_DRIVER`.

**Evidence (this PC, `dotnet test tests/Economicon.Platform.Tests -c Release`):**
- As committed: `Passed!  - Failed:     0, Passed:    14, Skipped:     0, Total:    14`.
- Shown able to fail: with `App.cs:59` changed by hand to `SDL_SetHint(SDL_HINT_GPU_DRIVER, gpuDriver)`:
  `Failed Create_WithAGpuDriver_WinsOverTheDriverSdlsEnvironmentVariableNames`, "SDL could not create a GPU
  device: SDL_HINT_GPU_DRIVER no-such-driver unsupported!", `Failed!  - Failed:     1, Passed:    13`. Only
  that test failed, so the tests after it did not see the variable. Reverted (`git diff --stat -- src` prints
  nothing), never committed; then 14 passed again.
- With `$env:SDL_GPU_DRIVER = 'vulkan'` in the shell: all 14 passed, the new test included (389 ms), and the
  fixtures that ran after it still logged Vulkan's "VK_EXT_headless_surface" line, so the shell's driver was
  put back, not unset.
- Why the restore matters, seen while writing the test: a first version asserted before its `try` and left
  `no-such-driver` behind; `Dispose_ASecondTime_LeavesALaterAppsSdlRunning` then failed with "SDL_HINT_GPU_DRIVER
  no-such-driver unsupported!". SDL's copy of the environment outlives `SDL_Quit`. The set is now inside the
  `try`.
- Fast gate at the test's commit: `GREEN in 22.5s` ([ok ] build 11.3s; [ok ] tests (fast) 8.9s; [ok ] guard
  scan 2.2s). No new "Notes for review" entry.
- CI, commit `45fb9d4`, run https://github.com/tgg12321/economicon/actions/runs/48334637756: `check
  (windows-latest)` success, `check (ubuntu-latest)` success, `native-aot` success. `check (macos-latest)` was
  still in GitHub's queue when this was written (it holds this test project out, A12); job logs cannot be read
  until the run completes, so the per-test line was not read from CI. `finish-goal` confirms the whole run.

**Looked at:** the render smoke program with the environment naming a driver that does not exist
(`$env:SDL_GPU_DRIVER = 'no-such-driver'; dotnet run --project src/Economicon.RenderSmoke -c Release -- --size
16x16 --gpu-driver direct3d12`): exit 0, report `"gpuBackend": "direct3d12"`, `"gpuDevice": "NVIDIA GeForce RTX
3090"`, `"error": null`.

**Decisions:** none new; the test method is the adversary's probe plus the restore the plan asked for. The
bindings return `SDLBool` from the two environment calls, converted to `bool` for the assertion.

**Follow-ups noticed:** none.

**What is left:** nothing; every task passes. `finish-goal` is next (round 2 re-checks finding 1).

## 2026-12-09: Adversary round 2

**Before the review:** every task in plan.json passed (T1 to T11); `pwsh -NoProfile -File scripts/check.ps1 -Full`
on `10b42e1`: `GREEN in 184.6s` ([ok ] build 22.5s; [ok ] tests (all) 160.5s; [ok ] guard scan 1.5s), the PC busy
with other lanes. status.md rewritten and committed (`2bb2a9e`) before the adversary ran. Round 2 re-checked
round 1's one finding and the diff since round 1 (`git diff bf58277..2bb2a9e`), nothing else.

**Verdict: SHIP.** No findings. The adversary re-ran the full gate on `2bb2a9e` in its own worktree
(`GREEN in 187.2s`; [ok ] build 20.0s; [ok ] tests (all) 162.8s; [ok ] guard scan 4.4s), with no "Notes for
review" entry beyond the ones round 1 accounted for.

**Round 1's finding 1 (A6 held by no test): resolved.** All run by the adversary, in its worktree:
- As committed, `dotnet test tests/Economicon.Platform.Tests -c Release`: `Passed! - Failed: 0, Passed: 14`.
- With `App.cs:59` mutated to `SDL_SetHint(SDL_HINT_GPU_DRIVER, gpuDriver)`: `Failed
  Create_WithAGpuDriver_WinsOverTheDriverSdlsEnvironmentVariableNames`, "SDL_HINT_GPU_DRIVER no-such-driver
  unsupported!", `Failed: 1, Passed: 13`; and with `SDL_GPU_DRIVER=vulkan` in the shell the new test alone:
  `Failed: 1, Passed: 0`. So it holds A6 in both shell states. Mutation reverted, never committed.
- It leaves nothing behind: a probe test that ran the new test, re-read SDL's environment and created a fresh
  `App` printed `before=[null] backendAfter=direct3d12` with the variable unset and `before=[vulkan]
  backendAfter=vulkan` with it set; the whole project with `SDL_GPU_DRIVER=vulkan`: 15 of 15 (14 and the probe).
- The behaviour in the program: `SDL_GPU_DRIVER=no-such-driver` with `--gpu-driver direct3d12 --size 32x32`
  gives `"gpuBackend": "direct3d12"`, `"allocatedBytesPerFrame": 0`, `"error": null`, exit 0; without
  `--gpu-driver` it gives SDL's "no-such-driver unsupported!" error.
- T11's four acceptance items each met; the diff since round 1 is 39 added lines in one test file plus `work/`
  files: no `src/`, `quality/`, CI or process file.

**Notes (none blocks; follow-ups, in the summary):**
- `Create_AfterAFailedCreate_Works` creates its `App` inside an assert-that-throws lambda and never disposes it;
  if the throw ever stops happening the device leaks and every later test reports "SDL is already running in
  this process" (seen only under the mutation with `SDL_GPU_DRIVER=vulkan`: 10 failures cascade from one).
- `SetSdlEnvironmentVariable` asserts inside the new test's `finally`, so a failed restore would hide the first
  failure's message.
- The new test names back to `App` the backend SDL picked on its own; on a system where that name is not one
  `SDL_GPU_DRIVER` accepts it would fail for a reason that is not A6's. Not so on any system CI runs it on.
- A shell that sets `SDL_GPU_DRIVER` to a driver SDL does not have fails the new test at its first `new App()`,
  as it already fails most tests in the project.

**Not run by the adversary in round 2:** macOS CI for the head (queued; it holds this test project out, A12),
`../tradegame-game`, the native publish and large-size smoke runs (round 1 ran the first three; nothing under
`src/` changed since).

**Next:** wait for CI on the branch head, then the summary and the pull request.

## 2026-12-09: Finish, CI on the head and the summary

- **CI on the head `e0b62ab`** (run https://github.com/tgg12321/economicon/actions/runs/48338956933): `check
  (windows-latest)`, `check (ubuntu-latest)` and `native-aot` success. `check (macos-latest)` sat in GitHub's
  queue from 15:38:54Z to 17:10:00Z and was then cancelled by the hosted queue with 0 steps run: "The job was
  not acquired by Runner of type hosted even after multiple attempts", under the notice "Due to capacity
  constraints, jobs targeting macOS arm64 runners may experience longer queue times". The run for `2bb2a9e`
  (48337108885) ended the same way at the same moment. Not a failure of the work: nothing ran.
- **What is green on all four jobs:** `45fb9d4`, the last commit that changes anything CI builds (run
  48334637756), and `10b42e1` (run 48336067267). `git diff --stat 45fb9d4..e0b62ab` lists `plan.json`,
  `progress.md` and `status.md` under `work/m4-gpu-spike/` and nothing else.
- **The re-run is the owner's.** `finish-goal` says to re-run a job the hosted queue cancelled; `gh run rerun
  48338956933 --failed` was refused by the guard ("outside the allowed set (PR create/view, run status); needs
  the owner") and was not tried another way. The finishing commit's push starts a new run on the new head in
  the ordinary way; that run is waited for before the pull request is opened, and the summary's *Before you
  merge* tells the owner to re-run the Mac check if the queue drops it again.
- **Full gate time today** (184.6 s here, 187.2 s in the adversary's worktree, against 105.7 s at T10): the PC
  was at 57 % CPU from other programs, sampled over six seconds with nothing of this goal's running. The only
  change since the 105 s runs is one test of 0.4 s.
- A background `gh run watch` started for the head's run was stopped by the session at its 90-minute limit;
  the run was followed with foreground waits instead, and nothing was lost.
- The summary (`summary.md`) follows; the render smoke program is kept (A9), so nothing is deleted at finish.
