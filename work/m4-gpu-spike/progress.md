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
