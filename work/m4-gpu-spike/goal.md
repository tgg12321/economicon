# A first test of the graphics library: SDL_gpu from C#, offscreen clear and readback, one precompiled HLSL shader and one textured quad, AOT and three-OS CI, before any renderer is built on it

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09 by Claude from the approved epic's Breakdown, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** A first test of the graphics library
**Summary:** Checks that the chosen graphics library works from our code before anything is built on it. It draws a first picture without a window and tries it on Windows, Linux and Mac and in the build games ship as. If it falls short, you get the evidence and the choice of the backup.
**You'll get:**
- Proof the graphics library draws a picture before more is built on it
- The same first picture tried on Windows, Linux and Mac
- Your choices on extra build tools and test-machine drivers, asked on day one
- A clear keep-or-switch call on the graphics library, with the evidence

## Why
Nothing in the engine draws today. Design §10 and §11 choose SDL3 through ppy/SDL3-CS for the platform, SDL_gpu
(D3D12, Vulkan, Metal) as the first GPU backend, and HLSL shaders precompiled per platform with SDL_shadercross.
Design risk 9 says SDL_gpu from C# is lightly trodden, and its mitigation is this spike: M4 starts with it. Every
other M4 child (window and input, the renderer, art, meshes, text, the game host) builds on SDL_gpu, so a blocker
found later would cost that work. Two unknowns stand open right now: nothing can compile a shader until the
owner answers about SDL_shadercross's compilers, and whether CI runners can render at all is unknown. This
child creates the two presentation projects the next children need, parks the owner's questions on its first
day so they are answered at his first review, and proves what it can before the answers come.

## Done when
- [ ] **Day-one questions parked.** On the goal's first day, before any other task is worked, `questions.md`
      holds the owner questions below, each with its owner layer (workflow doc, *Write for the owner*) and
      citing sources opened in this goal:
      (1) The departure from §3 the epic proposes (`Economicon.Render` references `Economicon.Platform`;
      `Economicon.UI` references both; a game host project, proposed `Economicon.Host`, references all three,
      the headless stack and the control API's library; nothing references back), with the alternative of
      placing the host in `Economicon.UI`. Work goes on under the proposal and the owner reviews it after the
      fact.
      (2) Every compiler and tool SDL_shadercross needs to compile HLSL for D3D12, Vulkan and Metal (DXC,
      SPIRV-Cross, and whatever else its build pulls in, including build tools if it must be built from
      source). For each: its licence, where it comes from, how it is obtained on native Windows and on each CI
      runner, and whether any of it ships in a game. All of them go in as one question.
      (3) The GPU driver each CI runner needs to render (a software Vulkan driver for Linux, e.g. Mesa's;
      whatever the Windows and macOS runners need), with licences. Its choices include, for a system that
      cannot render with what is granted, holding the GPU tests out of that system's CI until it can (at the
      latest until `m4-sample-ci`), so a single answer settles both. When the CI attempt (below) runs, its
      result per system is added to this same question as evidence, not parked as a new one.
      (4) Only if `ppy.SDL3-CS` brings in anything beyond SDL3 itself: read from the package's NuGet
      dependency groups **and** the native libraries it ships under `runtimes/`, for the version chosen. While
      this goal was drafted, version 2026.1002.1 showed an MIT licence, no NuGet dependencies and only SDL3's
      own native library per platform; if the chosen version matches, that is recorded in progress.md with the
      source and no question is parked. If a question is parked, the package line waits on its answer and
      every task that needs the package is blocked with that question as its reason.
- [ ] **Projects and `App`.** `src/Economicon.Platform` and `src/Economicon.Render` exist, each with
      `IsAotCompatible` in effect (`quality/Economicon.props` sets it for every project; neither turns it off),
      no `EconomiconSimTier` (tier P, §5), its declared public API files (§12), and one NUnit test project
      (`tests/Economicon.Platform.Tests`, `tests/Economicon.Render.Tests`), all in `Economicon.slnx` so
      `scripts/check.ps1` runs them. `Economicon.Render` references `Economicon.Platform` (the parked proposal).
      `ppy.SDL3-CS` is added through central package management (*Owner files*). SDL's process-wide state
      (initialization and the GPU device) is held in one explicit `App` instance with no statics of our own
      (principle 4). Disposing it releases the device and shuts SDL down, and a test shows two `App`s created and
      disposed one after the other both work. A failure inside SDL (for example a GPU driver forced by name that
      does not exist) throws an exception carrying SDL's error text, and a test reaches that path. A fast
      architecture test shows that `Economicon.Core`, `Economicon.Sim`, `Economicon.Testing`, `Economicon.Cli`
      and `benchmarks/Economicon.Benchmarks` reference neither new project, directly or transitively, and that
      neither new assembly carries the sim-tier stamp. Later children extend that test.
- [ ] **Offscreen clear and readback.** The spike creates an SDL_gpu device with no window, makes an offscreen
      2560×1440 colour target, clears it to a known colour, downloads it to CPU memory and checks every pixel
      against the expected bytes (no PNG; that is `m4-pack-art`'s). A fast test does the same on a small target
      (at most 1 s, *Performance*); the full-size one is a slow test (`[Category("Slow")]`). Both pass on the
      owner's PC through D3D12 and, with the driver forced by name, through Vulkan. The backend and device each
      run used are in its report.
- [ ] **Frame timing.** A decision record in progress.md lists what SDL_gpu exposes for timing GPU work
      (fences, GPU timestamps or neither), with sources, and chooses the method that will measure the epic's
      *frame time* (taken where the GPU finishes each frame). A measurement on the owner's PC shows the method
      counts GPU-bound work: a frame given heavy GPU work (e.g. many full-target clears or copies; no shader is
      needed) measures longer than its CPU submit time.
- [ ] **GPU priority.** A record in progress.md, from sources opened in this goal and a small experiment if one
      settles it, of whether Windows lets a process lower its own GPU scheduling priority, and at what cost.
      Applying it to the agents' job is the owner's (`scripts/` is a process file); the record is what he needs
      to decide.
- [ ] **Tried on three systems.** The clear and readback (and the quad, once it exists) run in CI on Windows
      x64, Linux x64 and macOS ARM64, through the existing `check` job's test run. progress.md records for each
      system, with a link to the run: the backend and device found, or the error SDL gave, and whether the pixel
      check passed. The spike's report is uploaded per system as an artifact. A system that cannot render with
      what is granted turns its job red; that evidence goes into question 3, and the goal is not handed over
      until question 3 is answered and CI on the goal branch is green (*Owner decides*: holding tests out is
      his). Status reads `slowed` meanwhile, and the other items go on.
- [ ] **AOT.** A small spike program (location the agents' choice, *Agents decide*) that runs the clear and
      readback, and the quad once it exists, publishes with NativeAOT with trim and AOT warnings as errors and
      zero warnings: `win-x64` on native Windows locally, and `linux-x64` in CI's `native-aot` job (a publish
      step there; running the binary in that job only if the Linux runner can render). The native `win-x64`
      binary on the owner's PC produces the same pixels as the JIT build. Any warning that comes from inside
      `ppy.SDL3-CS` is recorded with its cause, never suppressed, and its AOT result goes into progress.md
      beside the package's licence.
- [ ] **Zero allocation.** With the `Economicon.Testing` helper (`Allocation.Measure`), a fast test shows the
      clear-and-readback frame loop allocates exactly 0 bytes per frame after warm-up. The quad's loop gets the
      same test once the quad exists.
- [ ] **Shader and quad** (waits on the owner's answer to question 2; ordered last). One HLSL vertex and
      fragment shader pair is compiled by SDL_shadercross at build time to the format each backend needs (D3D12,
      Vulkan, Metal), and the device loads the right one for its backend. It draws one textured quad (a texture
      made from pixels in code, e.g. a small checkerboard, sampled nearest) into an offscreen target. A fast
      pixel test checks known positions inside, outside and on each texel of the quad. It passes on the owner's
      PC through D3D12 and through Vulkan, and in CI on every system that can render. progress.md records how
      shaders get compiled on native Windows and in CI. The quad loop allocates exactly 0 bytes per frame
      (test above), and `quad-spike` is measured on the owner's PC (*Performance*), numbers in progress.md.
- [ ] **Keep or switch.** A decision record in progress.md says SDL_gpu is kept, with the evidence above, or
      shows what it could not do. In that case switching to FNA3D is parked as an owner question with that
      evidence (the epic's *Owner decides*), and no work moves to FNA3D.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the `native-aot` job.

## Scope
**In:**
- The day-one questions; the `ppy.SDL3-CS` package line; SDL_shadercross as a build tool, obtained once its
  compilers are answered.
- `Economicon.Platform` holding only the `App` instance and what SDL initialization needs; `Economicon.Render`
  holding only what the clear, readback and quad need. Each has its public API files and a test project.
- The first architecture test (dependency rule and no sim tier on presentation assemblies).
- Offscreen clear and readback at 2560×1440 and small sizes; the pixel tests.
- The frame-timing decision record and measurement; the GPU priority record.
- One HLSL shader pair compiled for three backends, one textured quad (waits on question 2).
- The CI attempt on three systems with report artifacts; the NativeAOT publish of the spike program.
- The allocation tests; the `quad-spike` measurement as evidence.
- Decision records for every choice in *Agents decide*, and the keep-or-switch record.

**Out:**
- Windows, the event pump, input of any kind and a swapchain on a window (`m4-platform-input`, `m4-render-core`).
- `IRenderer`, batching, sprites, cameras, the pass sequence, render targets as public API, upload staging and
  the frame report (`m4-render-core`). The spike's types are the smallest that work; that child shapes the
  public renderer and may replace them.
- `Economicon.UI` and the game host project (`m4-text`, `m4-game-host`).
- PNG reading and writing, and textures from packs (`m4-pack-art`). Meshes, materials and the engine shader list
  (`m4-meshes-materials`). Text (`m4-text`).
- Presentation scenes in `econ bench`. `econ` verbs referencing presentation assemblies, and `econ info`
  listing them (later children; `Economicon.Cli` does not reference presentation here).
- Reference images, the CI render of the sample, and making "renders on 3 OS" a gating check (`m4-sample-ci`).
- Installing anything on CI runners or the owner's PC that is not granted (questions 2 and 3).
- Any work on FNA3D beyond citing it in the keep-or-switch record.
- Changing `scripts/check.ps1`, `scripts/agent-job.ps1` or any other process file.
- Any change to `tradegame-game`.

## Decisions already made
- **SDL3 through ppy/SDL3-CS, SDL_gpu first, HLSL precompiled per platform with SDL_shadercross** (§10, §11).
  Granted: the `ppy.SDL3-CS` package (licence and version recorded in progress.md), and SDL_shadercross as a
  build tool from its official source (libsdl-org). Its compilers, a third-party repackaging of it, and
  anything the package brings in beyond SDL3 are not granted (questions 2 and 4).
- **Every adopted library sits behind engine types** (§11): no SDL type appears in a public signature of either
  project.
- **Presentation is tier P** (§5): floats allowed, no `EconomiconSimTier`, nothing hashed.
- **No statics of our own**: SDL's process-wide handles live in one explicit `App` instance (principle 4).
- **The departure from §3 is worked under the proposal** while question 1 is open (the epic's *Owner decides*).
- **Code stays AOT-compatible** (principle 8): `IsAotCompatible` on both projects, no reflection-based code; the
  spike publishes with trim and AOT warnings as errors.
- **Test art is generated** (checkerboards, solid colours), never creative content.
- **The owner games on this PC** (workflow doc): GPU tests render small offscreen targets; full-size renders run
  only to measure, briefly. A number measured on a busy PC is judged as measured.
- **Native Windows only** for builds, tests and measurements (no containers, Docker or WSL); Linux and macOS are
  checked in CI.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence, never
  copied.

## Approach
0. Nothing here waits on another child: the spike needs only M0 and `m1-measurement` (the `Economicon.Testing`
   helper, `Allocation.Measure`), both on `main`. Its waits are on owner answers, and those items come last. A
   task that needs an answer is marked blocked with the question it waits on (an owner question, not
   "waits on `<child>` reaching main"), and the tasks that do not need it go on.
1. Day one: research and park the questions before anything else, so they reach the owner's first review.
2. The two projects, `App` and the architecture test.
3. Offscreen clear and readback, small then full size, through D3D12 and Vulkan locally; its allocation test.
4. The CI attempt with what exists (clear and readback), as early as possible, because whether runners can
   render is the largest unknown; its result goes into question 3. Then the NativeAOT publish of the spike
   program (on Windows the publish command needs the Visual Studio installer folder on `PATH`, as recorded in
   `work/build-modes/questions.md` Q1's answer).
5. Frame timing and the GPU priority record.
6. Last, once question 2 is answered: SDL_shadercross and its compilers, the shader, the quad, its allocation
   test, `quad-spike`, the quad in CI. Then the keep-or-switch record.

Rejected: starting on FNA3D (the design names SDL_gpu first and FNA3D as the alternate, and switching is the
owner's); building the public renderer in the spike (that is `m4-render-core`'s, and a spike's types should be
cheap to replace); compiling shaders at run time (§10 precompiles per platform); a third-party build of
SDL_shadercross or its compilers without an answer (not granted); making GPU tests conditional on the runner
having a GPU (a skipped test is a weakened check, the owner's).

## Performance
Measured on the owner's PC by the spike program, Release build, offscreen at 2560×1440. Frame time follows the
epic's definition (where the GPU finishes each frame) with the method this goal's frame-timing record
chooses.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `quad-spike`: one textured quad, offscreen | recorded as evidence only, no budget; 0 bytes per frame | epic; design §9 (allocation) |
| clear-and-readback loop | 0 bytes per frame after warm-up | design §9 (allocation) |

The spike sets no frame budget and records no baseline. Its numbers are evidence for `m4-render-core`, which
brings presentation scenes into `econ bench`. The 0 bytes per frame is exact, proven by the fast allocation
tests. Developer loop: no new limit. Each fast GPU test renders a small offscreen target within the gate's 1 s
per test (if device creation cannot fit, the device is shared per fixture; if a test still cannot fit, it goes
in the slow tier with the reason in progress.md). The summary states the full gate's time before and after.

## Moddability
None in this child: the epic exempts the spike from a mod item, because nothing a mod reaches exists yet
(textures, materials, fonts, bindings and views come with later children). What it must not rule out: `App`
and the device are handed to whoever builds the host, never reached through statics, so a mod's presentation
assembly will later draw through the same public render API the engine uses. No hooks, callbacks or options
for modders.

## Visibility
The spike program writes a JSON report and prints its path: SDL version, the backend and device used, the
target size, the result of each pixel check, the frame-timing method and the frame times measured, and bytes
allocated per frame after warm-up. CI uploads it per system as an artifact. SDL failures surface as exceptions
with SDL's error text, so an agent reading the log or the report sees why a system could not render.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the `ppy.SDL3-CS` version; which SDL subsystems `App`
initializes and whether a GPU device needs a window or the video subsystem on each OS; the shape and names of
`App` and the spike's render types, and their public API; where the spike program lives and whether it is kept
after the goal (deleted, or kept as a render smoke program); where the architecture test lives; the texture and
target formats; the readback path; the frame-timing method within the epic's definition; how the GPU tests are
grouped and named; the CI step layout and report format; how SDL_shadercross is obtained on native Windows and
in CI, and whether compiled shaders are committed (both once question 2 is answered); exception types; internal
naming and file layout.
**Owner decides (park in questions.md):** the day-one questions; any package or tool beyond `ppy.SDL3-CS`
and SDL_shadercross; switching from SDL_gpu to FNA3D; holding GPU tests out of a CI system that cannot render,
or any other weakening of a check; any owner-controlled file not granted below; any departure from the design
beyond the parked §3 proposal.

## Owner files this goal may change
- `quality/Packages.props`: the `ppy.SDL3-CS` line (the granted package).

Open files the work may change without a grant, each with a one-line reason in progress.md: `src/**/PublicAPI.*.txt`
(declaring `App` and the spike's public render types) and `.github/workflows/ci.yml` (the report artifacts and the
spike program's publish in the `native-aot` job). `Economicon.slnx` is not owner-controlled. No process file
(`scripts/`, `.claude/`, `docs/agents/`, the guard's lists) is changed.

## Risks and unknowns
- **SDL_gpu from C# is lightly trodden** (design risk 9): bindings may miss or mistype SDL_gpu functions.
  Readback and the quad are the proof; a gap goes into the keep-or-switch record.
- **Nothing compiles a shader until question 2 is answered.** The shader and quad items are ordered last; every
  other item goes on.
- **SDL_shadercross may have no ready-made Windows build** and need its compilers built locally, which may need
  build tools that are not on the PC. The day-one research finds this, and question 2 lists them.
- **CI runners have no GPU.** Whether SDL_gpu's D3D12 backend can use Microsoft's software driver on the
  Windows runner, whether Linux can render without a software Vulkan driver (question 3), and whether the
  macOS ARM64 runner offers Metal are all unknown. The CI attempt runs early. CI's `check` job runs main's
  `scripts/check.ps1 -Full` over every test project in the solution on every system, and a skipped test fails
  it, so a system that cannot render turns CI red until question 3 is answered.
- **SDL's thread rules differ per OS** (on macOS, video and events belong to the main thread). Tests run on
  NUnit's worker threads; the spike records whether a windowless GPU device works there on each system.
- **Device creation time** may push a fast GPU test over 1 s; the spike measures it and shares one device per
  test fixture if needed.
- **AOT and trimming of `ppy.SDL3-CS`** are unproven here (its library targets net8.0); the publish runs with
  warnings as errors.
- **NativeAOT on Windows** needs the C++ build tools (installed, MSVC 14.44) and the Visual Studio installer
  folder on `PATH` in the publishing command; `scripts/agent-job.ps1` on `main` sets this for new runs.
- **Zero allocation through the bindings**: string marshalling and struct passing may allocate. The allocation
  test is written before the loop is tuned.
- **The GPU is shared with the owner's games** and with other lanes. Full-size renders run briefly, and no
  baseline is recorded here.
- **Context size.** Plan research (questions, frame timing, GPU priority) and implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. Read the day-one questions in `work/m4-gpu-spike/questions.md` and answer them.
3. Run the spike program with the command in the summary: it prints the path of a report showing the backend
   used, every pixel check passing and 0 bytes per frame.
4. Read in `work/m4-gpu-spike/progress.md`: the result on each CI system with its run link, the frame-timing and
   GPU-priority records, and the keep-or-switch record.
5. GitHub Actions on the goal branch: the three OS jobs and the `native-aot` job, all green, each OS job with
   the spike's report as an artifact.
