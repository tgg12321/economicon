# Questions for the owner

## A1 (plan, 2026-12-09): Your questions are written up in the first step, before anything is built
**Question:** goal.md wants the day-one questions in this file "on the goal's first day, before any other task
is worked", each citing sources opened in this goal. Are they parked while planning, or by the first task? And
how do the tasks that wait on an answer get marked before the question exists?
**Options:** (a) Park them while planning: the research (every compiler SDL_shadercross needs with its licence
and source on each system, the drivers each CI runner needs, the package's contents) is a session of its own,
and goal.md's risk *Context size* asks for research to be its own task. (b) The first task, T1, researches and
parks them, every other task depends on it, and the plan fixes their numbers in the goal's order (Q1 the
project references, Q2 the shader compilers, Q3 the CI drivers, Q4 the package's contents only if needed), so
the two tasks that wait on an answer carry `blocked_by` from the start: T9 (shader and quad) on Q2, T8
(applying the CI driver answer) on Q3.
**Chosen:** (b). Nothing else can start before T1, so the questions still reach the first review, and a later
session cannot pick up the quad or the CI change by mistake before its question is answered.
**To change it later:** Nothing to redo; `blocked_by` is cleared by the session that finds the answer.

## A2 (plan, 2026-12-09): Proof that needs your PC or the build servers is recorded run output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the clear and the quad through
Vulkan with the driver forced by name, the native `win-x64` binary's pixels against the JIT build's, the frame
given heavy GPU work measuring longer than its submit time, `quad-spike`'s numbers, each CI system's result,
and `tradegame-game`'s gate. What counts as proof?
**Options:** (a) Run the commands and record their output, the reports and the CI run links in progress.md
(T3, T4, T5, T7, T8, T9, T10), as the M0 and M1 goals did. The suite's own GPU tests take whichever backend
SDL picks on the system they run on. (b) Tests that force D3D12 or Vulkan by name, or assert a real time: a
forced backend fails on the systems that lack it, making the test conditional on the system is a weakened
check (goal.md *Rejected*), and no test may judge a time on a shared machine.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-09): Throwaway experiments and downloads are not committed
**Question:** T1 downloads the package to read what is inside it, and T6 may run a small GPU-priority
experiment and a timing prototype. Do those files go into the repo?
**Options:** (a) Keep them under the git-ignored `tmp/t<n>/`, each download in a new empty folder of its own,
and commit only the record with the commands and numbers. (b) Commit them under `work/m4-gpu-spike/`: more to
review and to keep building, for files nobody runs again.
**Chosen:** (a), as `m1-measurement` did (its A3). The spike program itself is not a throwaway: it is a
project in the solution, and T4 decides whether it is kept after the goal.
**To change it later:** Re-run the recorded commands.

## A4 (T2, 2026-12-09): Only one graphics session can exist in a program at a time; a second is refused
**Question:** SDL's state is process-wide. `App` must shut SDL down when disposed (goal.md), and SDL's header
says only `SDL_Quit` does that fully. What happens when a second `App` is created while one is alive?
**Options:** (a) `SDL_Quit` on dispose and refuse a second live `App` with a clear `InvalidOperationException`
(read from SDL's own `SDL_WasInit`, so no static of ours). (b) Ref-counted `SDL_InitSubSystem` /
`SDL_QuitSubSystem` so several can overlap: SDL then never fully shuts down ("You still need to call SDL_Quit()
even if you close all open subsystems"), and hints set for one `App` leak into the next. (c) No guard: the first
dispose pulls SDL from under the second, a crash far from its cause.
**Chosen:** (a), proven by `Create_WhileAnotherAppIsAlive_ThrowsSayingOnlyOneMayExist` and the lifetime tests.
**To change it later:** `App`'s constructor and `ShutDown`, and the fixtures' `[NonParallelizable]`.

## A5 (T2, 2026-12-09): With no window, drawing uses the library's screenless mode, except on a Mac
**Question:** A GPU device needs SDL's video subsystem even with no window. Which video driver does a
windowless `App` start it with?
**Options:** (a) The hint `cocoa,offscreen`: SDL's `offscreen` video driver everywhere but macOS. It needs no
display, and D3D12 and Vulkan devices were created through it on this PC and D3D12 on the Windows runner. On
macOS SDL's Metal backend works only through the Cocoa video driver (`METAL_PrepareDriver` wants its
`Metal_CreateView`), and Cocoa creates its device on the main thread only, so Cocoa is tried first there.
(b) The system's own driver everywhere: fails on the Linux runner, which has no display ("No available video
device"). (c) `offscreen` alone: tried in CI run 48290413136, where macOS then found no GPU backend at all.
(d) The system's driver, with `SDL_VIDEODRIVER=offscreen` set in CI: headless use then depends on the shell.
**Chosen:** (a). SDL's `SDL_VIDEODRIVER` environment variable still wins over the hint. Forcing Vulkan on
this PC makes SDL log "Installed Vulkan doesn't implement the VK_EXT_headless_surface extension"; the device is
still created. **On macOS an `App` can only be created on the process's main thread**, which no NUnit test
runs on: T4 has to reach macOS another way (for example the spike program, which owns its main thread).
**To change it later:** One line in `App`. `m4-platform-input` must use the system's driver when it opens a
window, and decides then whether the windowless mode stays.

## A6 (T2, 2026-12-09): A graphics backend named in code wins over one named in the environment
**Question:** SDL reads the GPU driver from its hint (filled by the `SDL_GPU_DRIVER` environment variable)
before the name passed to it. Which wins when `App` is given a name?
**Options:** (a) The name given to `App`, set as an overriding hint; with no name, the environment variable or
SDL's own order decides. (b) SDL's order: the environment wins, so a test that names a driver that does not exist
passes or fails depending on the shell it runs in (seen: the suite failed with `SDL_GPU_DRIVER=vulkan`).
**Chosen:** (a), proven by `Create_WithAGpuDriver_WinsOverTheDriverSdlsEnvironmentVariableNames`; the whole
project's tests pass with `SDL_GPU_DRIVER=vulkan` set, which is how T3 forces Vulkan from outside the tests.
**To change it later:** Four lines in `App`'s constructor.

## A7 (T2, 2026-12-09): Tests that start the graphics device themselves run in the slow group
**Question:** Creating a GPU device takes about 0.3 s on this PC when quiet (D3D12) and was seen to take 7 to
17 s when the PC was busy. Fast tests must finish in 1 s. How are the GPU tests grouped?
**Options:** (a) A fast fixture creates one `App` in its one-time set-up (not counted in a test's time) and its
tests only read it; a test that must create or dispose an `App` itself is `[Category("Slow")]`. Every fixture
that touches SDL is `[NonParallelizable]`. (b) Every test creates its own `App` in the fast tier: red on a busy
PC. (c) One `App` for the whole test assembly: the lifetime tests cannot share it, and it needs a static.
**Chosen:** (a). Four lifetime tests are slow (they run in the full check and on CI); seven are fast.
**To change it later:** Move attributes; no production code.

## A8 (T3, 2026-12-09): Reading a picture back waits for the graphics card to finish drawing it
**Question:** How are a target's pixels brought back to memory, in which format, and who owns the memory?
**Options:** (a) Plain 8-bit RGBA, downloaded into one buffer made with the target, the read waiting on the
fence of the commands that hold the copy, into a buffer the caller owns. (b) The same without waiting, the
pixels arriving frames later: what a game wants while it draws, but a pixel check needs them now. (c) An sRGB
or BGRA target: the bytes read back would not be the clear colour's own, or would need swapping for a picture
file. (d) A new array per read: 14.7 MB allocated per frame at 2560×1440.
**Chosen:** (a), recorded with sources in progress.md (T3). Every pixel comes back exact through Direct3D 12
and Vulkan at 160×90 and 2560×1440, at 0 bytes per frame (`OffscreenTargetTests`).
**To change it later:** `OffscreenTarget` is one file and the spike's own; `m4-render-core` shapes the public
renderer and may replace it, choosing (b) for reads on the frame path and deciding linear or sRGB targets.

## A9 (T4, 2026-12-09): The small test program is kept, as the check that a system can draw at all
**Question:** Where does the spike program live, is it kept after the goal, and how does a build server run it?
**Options:** (a) A program of its own, `src/Economicon.RenderSmoke` with `tests/Economicon.RenderSmoke.Tests`,
kept after the goal as a render smoke program: CI runs it in each system's job after the gate, whatever the
gate said, and uploads its report. (b) The same, deleted at finish: CI would lose the only GPU check that runs
on a main thread (macOS creates a device nowhere else) and the only presentation program the `native-aot` job
can publish. (c) A verb of `econ`: ruled out, `Economicon.Cli` may not reference presentation in this child.
(d) Under `benchmarks/`: it judges no time, and `Economicon.Benchmarks` must stay headless.
**Chosen:** (a), recorded with sources in progress.md (T4). Its exit codes follow `econ`'s: 0, 1 a wrong pixel
or an allocating frame, 2 usage, 3 SDL's failure, whose text is in the report and on standard error.
**To change it later:** Delete the two projects, their two solution lines and the two steps in CI's `check`
job. `m4-render-core` replaces `OffscreenTarget`, so it rewrites or removes the program's one use of it;
`m4-sample-ci` may replace the program with the sample's render.

## A10 (T6, 2026-12-09): A frame's time is taken when the graphics card reports the frame finished
**Question:** How is frame time measured "where the GPU finishes each frame", given what SDL_gpu offers?
**Options:** (a) Submit each frame with a fence, wait on it on the frame thread and stamp the clock when it
signals; frame time is the interval between consecutive stamps. Exact, 0 bytes per frame, no frame in flight.
(b) The same fences kept in a small ring and polled, blocking only when the ring is full: 17 to 20 % more
frames on Direct3D 12 when the GPU is the limit, none on Vulkan. (c) A second thread waiting on the fences:
SDL's Direct3D 12 backend holds its submit lock during the wait, so nothing is gained. (d) GPU timestamps:
SDL_gpu has none and hands out no native handle to take them with.
**Chosen:** fences, in form (a) for the spike (T7), recorded with sources and measurements in progress.md
(T6): a frame of heavy GPU work measured 11.9 ms against 1.2 ms of CPU submit time.
**To change it later:** The timed loop is the spike's own. `m4-render-core` builds the public frame-time
measurement and may take (b) with the frames in flight it chooses; per-pass GPU times would need a change to
SDL itself.

## Q1 (T1, 2026-12-09): May the engine's on-screen parts build on each other in a set order?
**Decision:** Do you approve how the engine's on-screen parts depend on each other, with a new part that hosts the game?
**Why it matters:** The design puts the on-screen parts side by side, so none may use another. Drawing needs the window layer. Work goes on under this order while you review; changing it later means moving code.
**Choices:**
- **Ordered parts plus a separate host** (recommended): Window layer, then drawing, then interface, then a host on top that ties them to the game. Each part stays small and usable alone.
- **Ordered parts, host inside the interface**: One part fewer, but anything that uses the interface also carries the host and everything the host needs.
- **Keep the design as written**: Parts stay side by side. Drawing then cannot use the window layer directly, and a shared part has to be added beneath them.
**Recommendation:** A separate host keeps each part usable on its own, the way the parts that run without a screen are already stacked. It costs one more project and nothing while a game runs.
**Question:** Design §3 puts `Economicon.Platform`, `Economicon.Render`, `Economicon.UI`, `Economicon.Audio` and
`Economicon.DevTools` in one row and says "a project may reference only projects in rows below its own". M4
needs references inside that row. Is the proposed order approved, and where does the game host live?
**Context:** `docs/design/2026-12-04-engine-design.md:104` (the Presentation row) and `:118-121` (the dependency
rule: only rows below; nothing in the headless stack references Presentation; enforced by project references
and an architecture test). The epic's wording is `work/m4-platform-2d/goal.md:295-302`. The spike needs the
first edge now: the GPU device is SDL process-wide state held by `App` in `Economicon.Platform`, and
`Economicon.Render` must reach it (goal.md, *Projects and `App`*). The headless rule is untouched by every
option: `Economicon.Core`, `Sim`, `Testing`, `Cli` and the benchmarks reference no presentation project, and the
architecture test T2 adds holds that.
**Options:**
1. (proposal, in effect) `Economicon.Render` → `Economicon.Platform`; `Economicon.UI` → both; a new presentation
   project, proposed `Economicon.Host`, → all three, the headless stack and the control API's library; nothing
   references back. §3's rule becomes "rows below, and within Presentation only in this order". Cost to undo:
   moving types between projects and their public API files; small while only the spike exists, growing with
   each M4 child.
2. Same order, with the host's code inside `Economicon.UI`. One project fewer; `Economicon.UI` then references
   the headless stack and the control API's library, so a mod's presentation assembly that wants only widgets
   takes those too.
3. §3 as written: no references inside the row. `Render` could not take `App`'s device, so the SDL and device
   handles would move to a new lower row (a project §3 does not name either) or be passed as raw handles
   through a public signature (which the "no SDL type in a public signature" rule forbids).

No task is blocked: work goes on under option 1 (goal.md, *Decisions already made*).
**Answer:** Option 1 (recommended), decided 2026-12-09 by the orchestrating session under the owner's overnight delegation ("dont wait for my feedback, just proceed and i will review your decisions after the fact"); the owner reviews it afterwards. Presentation projects reference in the order Platform <- Render <- UI <- a new `Economicon.Host`; nothing references back, and the headless stack references no presentation project.

## Q2 (T1, 2026-12-09): Which extra tools may be used to compile the engine's shaders?
**Decision:** Which tools may be downloaded or built, on your PC and the build servers, to compile the engine's shaders?
**Why it matters:** Shaders are the small programs a graphics card runs. Until they compile, nothing can draw an image. The tools run only while building; none of them ships in a game.
**Choices:**
- **Microsoft's ready-made compiler, rest built here** (recommended): Download Microsoft's compiler as it publishes it, and build the two small open-source pieces with what is already on your PC. Nothing is installed.
- **Build every piece from source**: No ready-made download from anyone, but Microsoft's compiler is a very large build: a long first build on your PC and on each build server.
- **Use the library authors' own test builds**: Ready-made and quickest, but they are temporary files from the authors' build servers, not a release: they expire and need a GitHub login.
**Recommendation:** Microsoft's download is the same one the library's own build fetches, checked against a fixed fingerprint. The two small pieces build in minutes with tools your PC already has.
**Question:** SDL_shadercross (granted, from libsdl-org) needs other compilers and build tools. Which of them,
obtained how, are granted for native Windows and for the three CI runners?
**Context:** Read in this session (sources under *Options*). On this PC today: git; Visual Studio 2022 Community
with MSVC 14.44.35207, and inside it CMake 3.31.6 and Ninja
(`Common7\IDE\CommonExtensions\Microsoft\CMake\...`, not on `PATH`); the Windows SDK 10.0.26100.0 with an older
DXC (`bin\10.0.26100.0\x64\dxc.exe`, `dxcompiler.dll` 1.7.2308.16, `dxil.dll`). Not on this PC: SDL_shadercross,
SPIRV-Cross, an SDL3 development kit (headers and import library), the Vulkan SDK.

| Piece | What it does | Licence | Comes from | Needed when | Ships in a game |
|-------|--------------|---------|------------|-------------|-----------------|
| SDL_shadercross (CLI `shadercross`) | drives the others: HLSL → DXIL, SPIR-V, MSL | zlib | libsdl-org/SDL_shadercross, source only: the releases page has no release; its CI uploads workflow artifacts (`SDL3_shadercross-VC-x64`, `-linux-x64`, `-macos-arm64`, …) | always (granted) | no |
| DirectXShaderCompiler (DXC): `dxcompiler.dll`, `dxil.dll` / `libdxcompiler.so` | HLSL → DXIL and HLSL → SPIR-V | LLVM Release License (University of Illinois/NCSA). The Windows zip also carries `LICENSE-MIT.txt` (for `d3d12shader.h`) and `LICENSE-MS.txt` (Microsoft DirectX Shader Compiler terms, "solely for use on Windows"); its release notes say `LICENSE-LLVM.txt` applies to "all other files" | (a) Microsoft's release binaries, the ones SDL_shadercross's own script fetches by SHA-256: `v1.9.2602`, `dxc_2026_02_20.zip` (Windows x86/x64/arm64) and `linux_dxc_2026_02_20.x86_64.tar.gz`; no macOS binary in that script. (b) from source: the submodule `libsdl-org/DirectXShaderCompiler`, branch `1.8.2502-SDL` (an LLVM-sized build) | always (`SDLSHADERCROSS_DXC`, default ON) | no |
| SPIRV-Cross (`spirv-cross-c-shared`) | SPIR-V → MSL (Metal) | Apache-2.0 | KhronosGroup/SPIRV-Cross, source (a submodule of SDL_shadercross) | always | no |
| SPIRV-Headers, SPIRV-Tools | parts of building DXC from source | not read (not needed with Microsoft's binaries) | KhronosGroup, submodules | only when DXC is built from source (`SDLSHADERCROSS_VENDORED=ON`) | no |
| SDL3 development kit | SDL_shadercross links SDL3 (`find_package(SDL3 3.1.3)`) | zlib | libsdl-org/SDL (source or its development download); the `ppy.SDL3-CS` package has the runtime library only | always | SDL3 itself already does, through the package |
| CMake ≥ 3.22, a C/C++ compiler, Ninja (optional), git | build tools | already installed, nothing new | on this PC inside Visual Studio; on the runners SDL_shadercross's own CI builds with them (MSVC and Ninja on Windows, Ubuntu 24.04, macOS) | building from source | no |
| vkd3d, `d3dcompiler_47`, Vulkan-Headers/-Loader, bison | DXBC output and SDL_shadercross's "install runtime" mode | not read | not obtained | not needed: D3D12 takes DXIL | no |

Nothing ships in a game: design §10 precompiles shaders, so a game carries only the compiled shader files
(DXIL, SPIR-V, MSL text). SDL_shadercross's README recommends shipping SPIRV-Cross and the DXIL libraries for
its runtime translation, which the engine does not use (our reading; the README does not state the offline
case). Per CI runner: Windows and Linux can do what the PC does (Microsoft publishes both binaries). macOS has
no Microsoft binary, so there either DXC is built from source or the compiled shaders come from another system;
MSL is produced by SPIRV-Cross on any system. Whether compiled shaders are committed or compiled in each CI job
is T9's decision once this is answered (goal.md, *Agents decide*); if they are committed, no runner needs any of
these tools.
**Options:**
1. (recommended) Grant: Microsoft's DXC release binaries (Windows zip, Linux tarball) at the version and
   SHA-256 SDL_shadercross's `build-scripts/download-prebuilt-DirectXShaderCompiler.cmake` pins; SPIRV-Cross
   and an SDL3 development kit from their official sources; building SDL_shadercross and SPIRV-Cross with the
   CMake, Ninja and MSVC already inside Visual Studio (`SDLSHADERCROSS_VENDORED=OFF`,
   `-DDirectXShaderCompiler_ROOT=...`). Nothing is installed on the PC; downloads go under the git-ignored
   `tmp/`. The one licence to look at is `LICENSE-MS.txt` in Microsoft's zip.
2. Grant building everything from source (`SDLSHADERCROSS_VENDORED=ON`: DXC, SPIRV-Cross, SPIRV-Headers,
   SPIRV-Tools from the submodules). No binary from Microsoft and no `LICENSE-MS.txt`; an LLVM-sized build on the
   PC (shared with the owner's games) and on every runner that compiles shaders.
3. Grant libsdl-org's own CI workflow artifacts (`SDL3_shadercross-VC-x64` and the others). Official source and
   no build, but not a release: artifacts expire, need a signed-in GitHub download, and cannot be pinned to a
   version. A third-party repackaging stays ungranted under every option.

Also possible beside option 1 or 2: the DXC 1.7.2308 already in the Windows SDK on this PC. It is older than
the pinned 1.9.2602 and exists only on Windows, so it is not offered as a choice of its own.

Sources (opened 2026-12-09): https://github.com/libsdl-org/SDL_shadercross (README),
https://raw.githubusercontent.com/libsdl-org/SDL_shadercross/main/.gitmodules,
https://raw.githubusercontent.com/libsdl-org/SDL_shadercross/main/CMakeLists.txt,
https://raw.githubusercontent.com/libsdl-org/SDL_shadercross/main/.github/workflows/main.yml,
https://raw.githubusercontent.com/libsdl-org/SDL_shadercross/main/build-scripts/download-prebuilt-DirectXShaderCompiler.cmake,
https://github.com/libsdl-org/SDL_shadercross/releases ("There aren't any releases here"),
https://raw.githubusercontent.com/libsdl-org/SDL_shadercross/main/LICENSE.txt,
https://raw.githubusercontent.com/microsoft/DirectXShaderCompiler/main/LICENSE.TXT,
https://raw.githubusercontent.com/KhronosGroup/SPIRV-Cross/main/LICENSE,
https://github.com/microsoft/DirectXShaderCompiler/releases/download/v1.9.2602/dxc_2026_02_20.zip (downloaded to
`tmp/t1/`, SHA-256 `a1e89031…8436151e` equal to the script's; file list and licence files read, nothing run).
Not verified: the `shadercross` command line (T9 reads it), and whether `LICENSE-MS.txt` still governs `dxil.dll`
(the zip's release notes list only the LLVM and MIT files).
**Answer:** Option 1 (recommended), decided 2026-12-09 by the orchestrating session under the owner's overnight delegation ("dont wait for my feedback, just proceed and i will review your decisions after the fact"); the owner reviews it afterwards. Microsoft's DXC release binaries at the version and SHA-256 SDL_shadercross pins, SPIRV-Cross and an SDL3 development kit from their official sources, SDL_shadercross and SPIRV-Cross built with the tools inside Visual Studio; downloads under the git-ignored `tmp/`, nothing installed. Prefer committing compiled shaders so no CI runner needs the tools.

## Q3 (T1, 2026-12-09): What may the build servers use to draw, and what if one cannot?
**Decision:** May build servers draw in software where they have no graphics card, and what if one still cannot draw?
**Why it matters:** Tried now: Windows draws as it is. Linux cannot draw without a driver. The Mac draws from a small test program but not from the automatic tests. Until all three are settled the goal waits.
**Choices:**
- **Add the Linux driver; hold out what still fails** (recommended): Linux installs a free open-source driver on each run. The Mac keeps the small drawing program; its drawing tests wait for the three-system sample check.
- **Add the Linux driver; never hold a system out**: Same driver, but the Mac stays red and this goal waits until its drawing tests can start there, which needs another way of running tests.
- **Hold drawing tests out of every build server**: Nothing is installed. Windows and the Mac are still checked by the small drawing program; Linux drawing stays unchecked until the sample check.
**Recommendation:** The driver is free and installs in seconds each run. The Mac already draws; only its tests cannot start there, so holding those out loses little and the goal does not wait.
**Question:** What may be installed or configured on each CI runner so SDL_gpu can create a device, and for a
runner that cannot render with that, are its GPU tests held out of CI (at the latest until `m4-sample-ci`)?
**Context:** Read in this session, before any GPU test has run in CI (T4 adds the results below).
- **Windows x64** (`windows-latest` = Windows Server 2025): the image readme lists no GPU driver. Windows itself
  carries WARP, "a high speed, fully conformant software rasterizer", with Direct3D 12 since Windows 10 and
  feature levels 12_0 and 12_1 since 1709. SDL's D3D12 backend takes the first adapter by high-performance
  preference at feature level 11_0 and has no check that rejects a software adapter
  (`SDL_gpu_d3d12.c`: `EnumAdapterByGpuPreference`, `D3D_FEATURE_LEVEL_CHOICE`; no `DXGI_ADAPTER_FLAG_SOFTWARE`
  or WARP test anywhere in the file). Expected to render with nothing installed; unproven until T4. Licence:
  part of Windows.
- **Linux x64** (`ubuntu-latest`: the runner-images README maps it to Ubuntu 26.04, GitHub's docs page still
  links 24.04; the job log says which): neither image readme lists Mesa, a Vulkan driver or the Vulkan loader.
  Needed: Mesa's software Vulkan driver, lavapipe, in Ubuntu's `mesa-vulkan-drivers` package (its file list
  holds `libvulkan_lvp.so` and `lvp_icd.x86_64.json`), and the Vulkan loader `libvulkan1` if the package does
  not pull it in (not verified). Licences: Mesa "is licensed according to the terms of the MIT license" (some
  files carry their own); the Khronos Vulkan loader is Apache-2.0. SDL accepts it: "By default, Vulkan device
  enumeration includes drivers of all types, including software renderers (for example, the Lavapipe Mesa
  driver)", and the source only logs a warning for a CPU device unless
  `SDL_PROP_GPU_DEVICE_CREATE_VULKAN_REQUIRE_HARDWARE_ACCELERATION_BOOLEAN` is set. Installed per run by a step
  in `.github/workflows/ci.yml` (an open file); nothing lasts on the runner and nothing ships in a game.
- **macOS ARM64** (`macos-latest` = macOS 26, arm64, M1): Metal is part of macOS and nothing can be installed
  for it. GitHub's runner page and the image readme say nothing about GPU or Metal on these runners. SDL needs
  `MTLCreateSystemDefaultDevice()` to return a device that supports `MTLGPUFamilyMac2`. Unknown until T4.
- **Holding a system out.** CI's `check` job runs main's `scripts/check.ps1 -Full` over every test project on
  every system (`.github/workflows/ci.yml:23-27`), and a skipped or inconclusive test fails it. The script has
  two parameters, `-Full` and `-Solution`. So holding a system's GPU tests out means either (a) a change to
  `scripts/check.ps1` on `main` (a process file, the owner's), or (b) `ci.yml` passing that system a
  `-Solution` that leaves the GPU test projects out (`ci.yml` is an open file and the solution filter a new
  file, so no process file; whether main's script accepts it that way is for T8 to prove). A test that skips
  itself when no device exists is ruled out (goal.md *Rejected*).

**Options:**
1. (recommended) Grant `mesa-vulkan-drivers` (and `libvulkan1` if needed) on the Linux runner; Windows and macOS
   use what the system has. A system that still cannot render is held out by (b), or by (a) with the exact
   change put to the owner, until `m4-sample-ci` at the latest.
2. Grant the Linux packages; hold nothing out. A system that cannot render stays red and the goal is not
   handed over until it renders (for macOS that could mean a different runner type, a new question).
3. Grant nothing; hold the GPU test projects out of all three systems until `m4-sample-ci`. Rendering is then
   proven only on the owner's PC (D3D12 and Vulkan), and Metal not at all.

Sources (opened 2026-12-09): https://wiki.libsdl.org/SDL3/SDL_CreateGPUDeviceWithProperties,
https://wiki.libsdl.org/SDL3/SDL_CreateGPUDevice, https://wiki.libsdl.org/SDL3/SDL_HINT_GPU_DRIVER,
https://raw.githubusercontent.com/libsdl-org/SDL/main/src/gpu/vulkan/SDL_gpu_vulkan.c (lines 12173-12180, 12527),
https://raw.githubusercontent.com/libsdl-org/SDL/main/src/gpu/d3d12/SDL_gpu_d3d12.c (lines 124, 8621-8714),
https://raw.githubusercontent.com/libsdl-org/SDL/main/src/gpu/metal/SDL_gpu_metal.m (lines 4643-4676),
https://raw.githubusercontent.com/actions/runner-images/main/README.md,
https://raw.githubusercontent.com/actions/runner-images/main/images/ubuntu/Ubuntu2404-Readme.md and
`Ubuntu2604-Readme.md`, `images/windows/Windows2025-VS2026-Readme.md`, `images/macos/macos-26-arm64-Readme.md`,
https://docs.github.com/en/actions/reference/runners/github-hosted-runners,
https://learn.microsoft.com/en-us/windows/win32/direct3darticles/directx-warp,
https://docs.mesa3d.org/license.html,
https://packages.ubuntu.com/noble/amd64/mesa-vulkan-drivers/filelist,
https://raw.githubusercontent.com/KhronosGroup/Vulkan-Loader/main/LICENSE.txt.

### Evidence from the build servers (T4 adds each system's result here)
First results, from T2's pushes (creating the GPU device only; no drawing yet, T4 completes this):
- **Windows x64**: the device is created with nothing installed. Runs 48288290683 and 48289766501 are green on
  Windows, and in run 48290413136 every device test passed (that job is red for an unrelated file-locking test,
  `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`). The backend's name is not in the log yet.
- **Linux x64**: with no display the system's video driver fails ("No available video device", run
  48288290683). With SDL's offscreen video driver that step works and SDL then stops at "SDL could not create a
  GPU device: No supported SDL_GPU backend found!" (run 48290413136): no Vulkan driver, as expected above.
- **macOS ARM64**: not a missing driver. SDL's Metal backend needs the Cocoa video driver, which exists only
  on the process's main thread; tests run on worker threads, so every in-process device test fails there
  ("No available video device" in run 48288290683; "No supported SDL_GPU backend found!" with the offscreen
  driver in run 48290413136). Whether the runner's Metal works from a main thread is still unknown: T4's spike
  program is the first thing that can try it.
- As committed (Cocoa tried first, then the offscreen driver), run 48292095742: Windows green, Linux and
  macOS as above ("No supported SDL_GPU backend found!").
Runs: https://github.com/tgg12321/economicon/actions/runs/48288290683, `.../48289766501`, `.../48290413136`,
`.../48292095742`.

**The attempt itself (T4, run https://github.com/tgg12321/economicon/actions/runs/48296989254):** the clear and
readback at 2560×1440, by the render smoke program on its own main thread (a step after the gate) and by the
NUnit tests inside the gate, on worker threads. Each system's report is an artifact of the run and is printed
in its job's log.
- **Windows x64** (`windows-2025-vs2026`): renders with nothing installed. Backend `direct3d12`, device
  "Microsoft Basic Render Driver" (WARP); every pixel right, 0 bytes per frame; a windowless device works on
  worker threads too. Its job was red only because two of our own fast tests ran 72 frames, which took 1.0 to
  1.4 s on the software device against the 1 s limit; they now run 20 (commit 3ae2cc2), and run 48298494005
  shows no test over its time. That run's Windows job is red for one unrelated, intermittent file-locking
  test (`Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`). Nothing to grant.
- **Linux x64** (`ubuntu-26.04`): cannot render. The program and every GPU test stop at "SDL could not create
  a GPU device: No supported SDL_GPU backend found!". This is the system the driver in option 1 is for.
- **macOS ARM64** (`macos-26-arm64`): **the runner renders.** From the program's main thread: backend `metal`,
  device "Apple Paravirtual device", every pixel right, 0 bytes per frame. From the tests: "No supported
  SDL_GPU backend found!", in every GPU fixture, because Metal needs SDL's Cocoa video driver and Cocoa exists
  only on the process's main thread, where NUnit runs no test. No driver is missing and none can be granted.
- **What that means for the options.** Under option 1, Linux gets the driver and its tests run; on macOS the
  GPU test projects are held out of the gate ((a) or (b) above) and the program's step stays as the check that
  macOS draws, pixels included. Under option 2, macOS stays red until its tests can run on a main thread,
  which NUnit does not offer (a test host of our own would be new work, or MoltenVK a new package). Under
  option 3 the program's step still checks Windows and macOS, and Linux draws nowhere in CI.

**After the answer was applied (T8, run https://github.com/tgg12321/economicon/actions/runs/48314344125):** all
three systems and the `native-aot` job are green.
- **Windows x64**: unchanged, nothing installed. `direct3d12`, "Microsoft Basic Render Driver"; every pixel
  right, 0 bytes per frame; the whole gate green.
- **Linux x64**: `mesa-vulkan-drivers` (26.2.4-1ubuntu1~26.04.1) installed per run; `libvulkan1` was already on
  the image and is a dependency of the package, so it is not named. Backend `vulkan`, device "llvmpipe (LLVM
  22.1.2, 256 bits)"; every pixel right, 0 bytes per frame; the whole gate green, GPU tests on worker threads
  included. The native binary draws the same pixels there as the regular build.
- **macOS ARM64**: the gate checks a solution filter that leaves out the three test projects that need a GPU
  device (`.github/macos-gate.slnf`; no process file changed), and is green. The program still draws there on
  its main thread: `metal`, "Apple Paravirtual device", every pixel right, 0 bytes per frame. A12 says how
  the gates that tests start leave the same three projects out.

**With the textured quad (T10, run https://github.com/tgg12321/economicon/actions/runs/48323141738):** all
three systems and the `native-aot` job are green, and the quad's picture is the same on each: Windows
(`direct3d12`, "Microsoft Basic Render Driver"), Linux (`vulkan`, llvmpipe) and macOS (`metal`, "Apple
Paravirtual device") each draw every pixel right at 0 bytes per frame, with one checksum.

**Answer:** Option 1 (recommended), decided 2026-12-09 by the orchestrating session under the owner's overnight delegation ("dont wait for my feedback, just proceed and i will review your decisions after the fact"); the owner reviews it afterwards. `mesa-vulkan-drivers` (and `libvulkan1` if needed) installed per run on the Linux runner; Windows and macOS use what the system has. A system that still cannot render is held out through a `-Solution` filter passed from `ci.yml` (no process file), until `m4-sample-ci` at the latest.

## A11 (T7, 2026-12-09): The test program's report lists both times of each frame it measured
**Question:** What does the report carry for frame timing, and how is a frame given heavy GPU work?
**Options:** (a) The method's name and, for each of the 16 measured frames, its CPU submit time and its frame
time (previous frame's finish to this frame's finish), in milliseconds; heavy work is `--clears <n>`, that many
full-target clears in the frame's one command buffer. (b) A summary only (median, 99th percentile, maximum):
shorter, but the check that no frame is shorter than its own submit needs each frame, and 16 frames give no
real 99th percentile. (c) Heavy work as full-target copies: needs a second texture; clears need nothing new.
**Chosen:** (a), recorded with the measurement in progress.md (T7): 1000 clears make a 13.5 ms frame against
0.64 ms of submit time on Direct3D 12, at 0 bytes per frame.
**To change it later:** `FrameTiming` and the loop in `SmokeRun` are the program's own; a summary or a frame
count option is a few lines there. `m4-render-core` builds the real frame report.

## A12 (T8, 2026-12-09): On the Mac build server, checks that start the whole check leave out the same tests
**Question:** The owner's answer to Q3 holds the test projects that need a GPU device out of the macOS gate
through a `-Solution` filter passed from `ci.yml`. Three tests of the gate itself (`PublicApiGateTests`) copy
the repo and run the gate on the copy, with the gate's default solution, so the GPU tests ran again inside
them and macOS stayed red. How do those inner gates leave the same projects out?
**Options:** (a) `ci.yml` names the filter once, in the variable `ECONOMICON_GATE_SOLUTION`, and passes it to
the gate; a gate a test starts on a copy (`RepoCopy.CheckAsync`) passes the copy's own file of that name. With
the variable unset (Windows, Linux, every PC) nothing changes. (b) The inner gates always leave the GPU tests
out: one rule everywhere, but wider than the answer (Windows and Linux would lose them there too). (c) Hold
`Economicon.Quality.Tests` out of macOS as well: wider still, the tests of the gate and of the repo's rules, which have nothing to do with
drawing. (d) A change to `scripts/check.ps1` so the gate reads the solution from the environment itself: a
process file, the owner's, and not needed.
**Chosen:** (a). The filter (`.github/macos-gate.slnf`) is a solution filter over `Economicon.slnx`, and a fast
test holds it to every project of the solution but the three GPU test projects, so a project added later
cannot fall out of macOS's gate unseen. Shown on this PC with a GPU driver name that does not exist: the gate
and the three tests are red without the filter and green with it (progress.md, T8).
**To change it later:** Delete the filter file, the `include` entry and the `env` line in `ci.yml`,
`GateSolution` and its tests. `m4-sample-ci` is where the answer ends the hold-out at the latest.

## A13 (T9, 2026-12-09): Compiled shaders are kept in the repo; only a PC that has the tool rebuilds them
**Question:** Question 2's answer grants building SDL_shadercross here and prefers committing compiled
shaders. How does the build compile them, where do the compiled forms live, and what do CI runners need?
**Options:** (a) A target in `Economicon.Render.csproj` runs `shadercross` on every `Shaders/*.hlsl` where the
`Shadercross` property or environment variable gives the tool's path; the DXIL, SPIR-V and Metal forms are
committed under `Shaders/Compiled/` and embedded in the assembly, so a machine without the tool builds with
them as they are. (b) Nothing committed: every machine that builds the engine needs the tool, and macOS cannot
make DXIL (Microsoft publishes no DXC binary for it). (c) A script under `scripts/`: a process file. (d) No
build step, only a documented command.
**Chosen:** (a), recorded with sources, versions, hashes and the build commands in progress.md (T9). The tool
builds from source in 31 s with what is inside Visual Studio; compiling twice gives the same bytes.
**To change it later:** The target and the `EmbeddedResource` line in the project file, and
`CompiledShader.Load`. Nothing on a machine without the tool checks that the committed forms still match the
HLSL; `m4-meshes-materials` owns the engine's shader list and is where that check belongs.

## A14 (T9, 2026-12-09): The first textured square sits in the middle of the picture, at a fixed size
**Question:** What is the smallest textured quad that still proves SDL_gpu's drawing path from C#?
**Options:** (a) `TexturedQuad`: a pipeline, a nearest sampler, a texture from pixels given in code and four
corners in a vertex buffer, always the middle of its target, a quarter in from each edge. (b) No vertex
buffer, corners computed in the shader: less code, but vertex buffers and the pipeline's vertex layout are
what every sprite will use and where a mistyped binding would show. (c) A placement the caller gives: a camera
in all but name, which is `m4-render-core`'s.
**Chosen:** (a), proven on every pixel under each texel and around the quad, through Direct3D 12 and Vulkan
(`TexturedQuadTests`), at 0 bytes per frame.
**To change it later:** `TexturedQuad` is one file and the spike's own; `m4-render-core` replaces it with the
public renderer's sprites.

## A15 (T10, 2026-12-09): The test program checks every pixel of the textured square but those on its edge
**Question:** The program draws at any size. At some sizes the quad's edge runs through the middle of a row of
pixels, where a GPU may give either colour. What does the program's check do there?
**Options:** (a) Judge every pixel whose centre is not on an edge, under the quad against its texel and around
it against the clear colour; at 2560×1440 that is every pixel. (b) Refuse such sizes: every pixel always
judged, but `--size 160x90`, which the tests and earlier records use, becomes an error. (c) Trust the
rasterizer's rule for edge pixels: one more thing a software driver could differ on.
**Chosen:** (a), proven by `OfAQuad_WherePixelCentresLieOnTheQuadsEdge_JudgesEveryPixelButThose` and the runs
at both sizes (progress.md, T10).
**To change it later:** `PixelCheck.OfAQuad`, one method of the program's own.

## A16 (T10, 2026-12-09): The graphics library is kept; the test found nothing it cannot do
**Question:** Is SDL_gpu kept, or is a switch to FNA3D put to the owner?
**Options:** (a) Keep it: the clear, the readback and the textured quad draw every pixel right on Windows,
Linux and macOS through Direct3D 12, Vulkan and Metal, with no gap in the bindings, no warning in the native
build and 0 bytes per frame. (b) Park a switch: only if something could not be done, and nothing was.
**Chosen:** (a), recorded with the evidence and six limits to carry forward in progress.md (T10): no GPU
timestamps, a device only on the main thread on macOS, a lock held during fence waits on Direct3D 12, a
development build of SDL in the package, no release of the shader tool, and a harmless Vulkan log line.
**To change it later:** A switch is the owner's (the epic's *Owner decides*). `OffscreenTarget`, `TexturedQuad`
and `App` are the only code that touches SDL; `m4-render-core` builds the public renderer over them.
