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
