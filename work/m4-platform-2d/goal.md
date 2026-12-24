# M4 platform and 2D rendering: a window, input and fast 2D drawing on every PC, with the sim on its own threads

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Repo:** economicon

## For the owner
**Name:** A window and fast drawing on every PC
**Summary:** The engine opens a window, reads keyboard, mouse and gamepad, and draws pictures, shapes and text on Windows, Linux and Mac. The game runs alongside without ever slowing the picture, and Claude can take screenshots to check its own work.
**You'll get:**
- A window with keyboard, mouse and gamepad on Windows, Linux and Mac
- Smooth 144 frames a second at 1440p, even while the game works hardest
- A key press or click shows on screen in the very next picture
- Mods can change pictures, colours, fonts and key bindings
**Parts:**
- `m4-gpu-spike`: A first test of the graphics library
- `m4-platform-input`: A window, keyboard, mouse and gamepad
- `m4-render-core`: Drawing pictures on screen
- `m4-pack-art`: Pictures that mods can replace
- `m4-meshes-materials`: Shapes drawn in bulk, and their colours
- `m4-text`: Text on screen
- `m4-publication`: The game hands the picture its data
- `m4-frame-pacing`: The next picture is prepared while the last one draws
- `m4-game-host`: The picture never waits for the game
- `m4-sample`: A sample scene to look at
- `m4-sample-ci`: The sample checked on every system
- `m4-frame-bench`: Proof the picture stays fast
- `m4-control-screenshots`: Claude takes screenshots of a live game

## Why
After M1 to M3 the engine runs worlds, records and replays them, and loads content and data mods, but nothing
can be seen or played: there is no window, no input and no renderer (design §13: "No rendering before M4").
Design §13 defines M4 as the platform layer and 2D rendering: SDL3 window and input, an SDL_gpu renderer
(quads, sprites, instanced meshes, text), the sim and the frame on separate threads with published view data
(§4.2), offscreen screenshots, 1440p frame benchmarks, and screenshots through the control API (§9, *Agent
visibility*). M5's UI, M7's sample game and every game screen stand on it, so it must prove the §9 frame
targets before anything is built on top. Design risk 9 (SDL_gpu from C# is lightly trodden) says M4 starts
with a spike.

## Done when
- [ ] All twelve child goals are merged and CI on `main` is green: Windows x64, Linux x64, macOS ARM64, the
      NativeAOT job (which now also publishes the sample with trim warnings as errors) and the hash
      comparison. The architecture test shows that no project in the headless stack (Core, Content, Sim,
      Persistence, Net, Session, and the control API's library) and no tier L or A assembly (engine,
      `testmods/TestMod`, the sample's sim modules) references a presentation assembly, and that `econ` verbs
      that do not render run without loading SDL.
- [ ] **Renders on 3 OS.** On every push, CI on Windows x64, Linux x64 and macOS ARM64 renders the sample
      scene offscreen at 2560×1440 after a fixed number of ticks from a fixed seed, uploads the PNG and the
      frame report as artifacts, and fails unless the PNG matches that OS's stored reference image within the
      tolerance the test states. progress.md links one CI run on a throwaway branch where moving one sprite
      by a few pixels turned this check red. On the owner's PC the same sample opens a window and draws the
      same scene.
- [ ] **144 fps at 1440p while the sim works hardest.** `econ bench` on the M4 presentation suite, run on the
      owner's PC in a quiet window, exits 0. Every scene in the *Performance* table renders offscreen at
      2560×1440 for at least 10,000 frames while the sim in the same process runs its heaviest tick
      (defined in *Performance*): 99th percentile frame time ≤ 6.9 ms, no frame over 13.9 ms, hitch count 0,
      with frame time as *Performance* defines it (GPU included). A fast test with the `Economicon.Testing`
      helper shows the frame thread allocates exactly zero bytes per frame after warm-up, and `econ bench`
      reports the same at full size. Loading art, fonts or meshes while a scene runs, and a full glyph-atlas
      refill, cause no frame over 13.9 ms.
- [ ] **Input shows on the next frame.** A test injects a key press and a click while the sample runs
      offscreen. The first frame begun after each event shows the presentation's response to it in that
      frame's pixels (a marker the sample's presentation draws from the input state), at full speed and
      while paused, and the frame report records the frame each event arrived before and the frame that drew
      it. The sim's effect of the bound action (a command) appears in the first frame after the tick that
      applies it. Run in CI on all three systems and once on the owner's PC.
- [ ] **Claude steps a running instance and takes screenshots.** The sample started windowed with
      `--control` accepts the control API of `econ serve`. A test, run in CI on all three systems (hidden
      window) and once on the owner's PC with a visible window, attaches, pauses, steps 10 ticks, reads the
      tick back, and asks for a screenshot of the current frame and an offscreen render of a named view at
      a given size. Each answer is JSON with the PNG's path, size and tick (never image bytes inline), the
      PNG matches its reference image, and no frame goes over 13.9 ms while the screenshot is taken.
      `econ serve` running a headless world with presentation modules handed in renders a view those modules
      registered, by ID, offscreen, and exits with a clear error and code 3 on a machine that cannot render
      or for a view ID nobody registered.
- [ ] **Mods.** With the sample data mod loaded, the sample's screenshot shows a replaced texture, a patched
      material colour, a replaced font and a rebound key's effect. `testmods/TestMod` (tier L) publishes view
      data from its own store; a new presentation assembly `testmods/TestMod.Presentation` (no tier) reads
      it by ID, draws its own generated mesh through the public render API, registers a view that can be
      screenshotted, and adds its own presentation bench scene that appears in the `econ bench` report.
      Tests prove each. No engine file names either mod.
- [ ] **Visibility.** `econ bench --json` reports, for each presentation scene: frame time median, 99th
      percentile and maximum, hitch count, the passes in the order they ran, draw calls, instances and
      glyphs drawn, the GPU and backend used, and the tick each frame showed. A frame over budget in a dev
      build writes its profiler zones into the report. `econ info --json` lists `Economicon.Platform`,
      `Economicon.Render`, `Economicon.UI` and the game host project as presentation assemblies with no sim
      tier, and each of them has its declared public API files (§12).
- [ ] `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built against `main`, with no file in that
      repo changed.

## Scope
**In** (the M4 row of design §13, nothing more):
- `Economicon.Platform` on SDL3 (ppy/SDL3-CS): window (create, resize, close, pixel size and display
  scale), the event pump, keyboard, mouse and gamepad input (device added and removed, buttons and axes),
  input bindings as pack data (§10) for all three, test input injection.
- `Economicon.Render`: `IRenderer` over an SDL_gpu backend (D3D12, Vulkan, Metal), HLSL shaders precompiled
  per platform with SDL_shadercross; textured quads and sprites, instanced meshes, text; render targets and
  offscreen rendering; an orthographic camera; the fixed pass sequence shadows → scene → overlays → UI (the
  shadow pass exists and is empty until lit 3D); materials as data selecting an engine-provided shader;
  textures from pack art through our own PNG reader.
- Text: font rasterization through FontStashSharp behind an engine interface in a new `Economicon.UI` that
  holds only the text pieces for now (§11 places the library there); our own glyph atlas and text layout.
- Published view data (§4.2): subscriptions by ID, the copy in the `Publish` phase, the hand-over that never
  waits, opt-in interpolation. The publication and subscription types live in `Economicon.Sim` (headless);
  the buffers are owned by the presentation side; the conversion to floats happens inside `Publish` as the
  explicit conversion at the presentation boundary that §5 allows.
- A game host that owns the `App` instance, runs the sim through M2's loopback session on its own threads
  and the frame on the frame thread, holds game speed and pause (changed by commands), and serves the
  control API when started with `--control`.
- Offscreen screenshots; 1440p presentation scenes in `econ bench` with hitch counting and frame hitch
  capture; screenshots through the control API (`econ serve` and the game host).
- A sample in `samples/` (a base pack, tier L sim modules, and a separate presentation assembly with its
  views; synthetic, no game meaning) that renders on 3 OS.
- New projects, each created by the child that first needs it (§3), each with declared public API files
  (§12): `Economicon.Platform`, `Economicon.Render`, `Economicon.UI` (text only), the game host project
  (proposed `Economicon.Host`, see *Owner decides*), `testmods/TestMod.Presentation`, the sample's projects.

**Out:**
- Lit 3D: lighting, shadow maps, perspective scenes, large generated planet or terrain meshes (§13, built
  when a game needs them). The interface, asset formats and pass sequence must not rule them out.
- Lines, charts and every other UI widget, layout, themes, data binding, the UI tree and input by widget ID,
  dev tools, mod-development mode (M5). Gamepad navigation in the UI (§13, built when a game needs it).
- Outbound sim events delivered to presentation (§4.7): no M4 consumer needs them; M5's UI adds them. The
  publication's design must leave room for an event channel beside the data.
- Animation: keyframed transforms, sprite-sheet playback, shader-driven motion (no M4 consumer).
- GPU compute (§10: optional desktop extras).
- Audio (`Economicon.Audio`) and SDL storage.
- Text-entry and IME events (M5 adds them with its text fields); fullscreen and display-mode switching; more
  than one window.
- HarfBuzz shaping, right-to-left text, rich text, localization.
- Shaders supplied by mods (§10: materials select an engine-provided shader).
- Reloading textures, fonts or meshes while running (M3's hot reload swaps defs; art follows when a goal
  asks).
- The mod loader and mod SDK (M6): mods are handed in-process, as in M1 to M3.
- Tick hitch capture (profiler zones of over-budget ticks): M2's, per `work/m0-diagnostics/summary.md`. M4
  builds frame hitch capture itself.
- FNA3D, unless the spike shows SDL_gpu cannot work (then an owner decision).
- Network multiplayer and the server-authoritative session (§13, built when a game needs them).
- Any change to `tradegame-game` beyond keeping its gate green.

## Decisions already made
- **SDL3 through ppy/SDL3-CS** for window and input (§10, §11). Granted: the `ppy.SDL3-CS` package. Anything
  it pulls in beyond SDL3 itself is listed by the spike and parked like any other package.
- **SDL_gpu is the first GPU backend**; shaders are HLSL precompiled per platform with SDL_shadercross at
  build time (§10, §11). Granted: SDL_shadercross as a build tool. The compilers it needs (DXC, SPIRV-Cross
  and whatever else its build pulls in) are not named in the design: the spike lists each with its licence
  and how it is obtained, and parks them as one owner question on its first day. FNA3D is the design's
  alternate; switching to it is the owner's.
- **FontStashSharp for font rasterization only** (§10, §11). Granted: the `FontStashSharp` package itself.
  Its own dependencies (expected: StbTrueTypeSharp and a rectangle-packing library; `m4-text`'s first task
  lists the real set) ship in a game and are not named in the design: each is parked with its licence and
  its NativeAOT result, and the package is added only once they are answered. The glyph atlas and text
  layout are ours.
- **Every adopted library sits behind an engine interface**: game code never sees SDL, SDL_gpu or
  FontStashSharp types (§11).
- **The renderer model is §10's**, built in the order §10 gives: 2D first, lit 3D later. The frame is a fixed
  pass sequence, not a render graph. Materials are data that select an engine-provided shader and set its
  parameters. Offscreen rendering serves screenshots and benchmark scenes.
- **The frame never waits for the sim** (§4.2): the sim publishes only what open views subscribed to, into
  presentation-owned buffers, in a short bounded copy at the tick boundary. Rendering reads only those
  buffers, never live sim state. A slow tick slows game time and drops no frame. Moving things opt into
  interpolation by publishing their previous value. Presentation never writes back (§4.7); input reaches
  the sim only as commands (principle 5).
- **Every world runs inside a session** (principle 6, §8): the game host drives the world through M2's
  loopback session, never through a tick loop of its own around `World`.
- **Game speed is a host concern** (ticks per wall-clock second); speed and pause changes are commands
  applied at a scheduled tick (§4.2).
- **Heavy one-off work never runs inside a frame** (§4.2): loading and uploading textures, fonts and meshes,
  and rasterizing into the glyph atlas beyond a bounded amount per frame, run off the frame thread.
- **Presentation is tier P** (§5): floats are allowed; no `EconomiconSimTier` is set; nothing in it is
  hashed. Sim code and presentation code never share an assembly: a mod or sample with both ships a tier L
  (or A) assembly and a separate presentation assembly that references it.
- **No statics of our own in presentation**: SDL's process-wide handles live in one explicit `App` instance
  (principle 4).
- **Dependency rule** (§3): the headless stack references nothing in presentation, and runs with no
  graphics libraries present. Inside the presentation row M4 works under a proposed order that departs from
  §3 (see *Owner decides*).
- **Input bindings are data in packs** (§10), keyed by action IDs (`pack:name`), so players and mods rebind.
  The engine provides the mechanism; which key does what in a game is that game's design. The sample's
  bindings are test data.
- **The §9 frame targets are not provisional**: 144 fps at 2560×1440 (6.9 ms frame time at the 99th
  percentile), no frame over 13.9 ms, hitch count 0 in benchmark scenes, zero managed allocations per frame,
  a click or key press visible on the next frame. Measured on the owner's PC (§15, decided 2026-12-05).
  **"Visible on the next frame"** means: the first frame begun after the event is pumped draws a
  presentation-side response to it (read from that frame's input state, not through the sim). The sim's
  effect follows at the tick that applies the command, then is published; while paused or at low speed only
  the presentation response shows on the next frame. This is the agents' reading of §9 under §4.2's split,
  recorded for the owner's review.
- **Code stays AOT-compatible** (principle 8): `IsAotCompatible` on every new library, no reflection-based
  code; the NativeAOT job publishes the sample.
- **PNG reading and writing are our own** on System.IO.Compression (part of .NET, §11): a reader for the PNG
  forms the repo uses, failing with a clear message on any other; a writer for readbacks. The writer lives
  in a headless project (`Economicon.Core`'s diagnostics unless the M2 epic names another) so M2's field
  images and M4's screenshots share it; whichever gets there first builds it, neither waits for the other.
- **Sample and test art is generated or plain test data** (checkerboards, solid colours, numbered tiles):
  no creative content. A test font must carry a licence from the §11 list (MIT, BSD, zlib, Apache; e.g. an
  Apache-licensed font). OFL is not on that list, so an OFL font is an owner question.
- **The owner games on this PC** (workflow doc). The GPU is shared and the agents' job object does not
  limit it, so fast tests render small offscreen targets; full 1440p scenes run only to measure, briefly.
  As in M1 (owner, 2026-12-09): new baselines may be recorded on a busy PC for now and re-recorded later in
  a quiet window; a budget measured while other lanes run or while he plays is judged as measured: a pass
  stands, a miss is re-measured on a quieter PC before it counts. The 144 fps *Done when* item is judged in
  a quiet window.
- **Native Windows only** for builds, tests and measurements; Linux and macOS are checked in CI.
- **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*).

## Approach
The graphics library first, then what does not need the sim, then the split from the sim, then the proofs.
1. `m4-gpu-spike` settles design risk 9 before anything is built on SDL_gpu: offscreen clear and readback,
   one shader through SDL_shadercross, one quad, AOT publish, an attempt on all three CI systems, and the
   package and departure questions parked on day one.
2. Window, input, the renderer basics, pack art, meshes, materials and text need no world, so they run in
   parallel with the end of M1. Their pack-data parts wait for M3 on `main`.
3. Publication needs M1's `World` and stores, and starts as soon as they are on `main`. The game host's frame
   loop starts once the renderer and input are in; its sim loop waits for M2's loopback session.
4. The sample, then its CI check, prove "renders on 3 OS"; the frame benchmark then proves the §9 targets
   with the sim at its heaviest.
5. Screenshots through the control API come last, because they need M2's control API.
Rejected: one large renderer goal (M0's first goal grew from 9 tasks to 24); starting on FNA3D (the design
names SDL_gpu first and FNA3D as the alternate); drawing from live sim state with a lock (§4.2 forbids the
frame waiting); a general render graph (§10 fixes the pass sequence); a host tick loop of its own around
`World` (principle 6 puts every world in a session); render code inside `TestMod` (tier L forbids floats,
and headless runs must not load presentation).

## Performance
Every number is measured on the owner's PC in a Release build by `econ bench`, offscreen at 2560×1440
unless stated. **Frame time** is the interval between consecutive frames, taken where the GPU finishes each
frame (fences or GPU timestamps; agents choose and record the method), so a GPU-bound frame counts and a
scene can never pass on CPU time alone. Frames in flight are the agents' choice; the latency they add is not
frame time, and input latency is bounded by its own row. Every frame path allocates exactly zero bytes after
warm-up. The design gives the frame budget, the hitch line, the input rule and zero allocation; it gives no
scene sizes and no heaviest tick, so those are provisional, as in M1: each child measures its scene early; a
provisional budget that is met stands; one that cannot be met is parked as a question with the measurements
while tasks that do not depend on it go on. A child may tighten a provisional number, never loosen one.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 1 `m4-gpu-spike` | `quad-spike`: one textured quad, offscreen | recorded as evidence only, no budget; 0 bytes per frame | §9 (allocation) |
| 2 `m4-platform-input` | event pump and input state, one frame | median ≤ 0.1 ms; 0 bytes per frame; an injected key, click or gamepad button is in the input state of the first frame begun after it | provisional; §9 (input, allocation) |
| 3 `m4-render-core` | `sprites-load`: 100,000 sprites from 8 textures, all moving every frame | median ≤ 3 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms | provisional (scene); §9 (6.9 / 13.9 ms) |
| 4 `m4-pack-art` | `sprites-load` while 100 pack textures (1024×1024) load and upload | no frame over 13.9 ms; first draw of a texture never waits for its load | §4.2, §9 (hitch); provisional (sizes) |
| 5 `m4-meshes-materials` | `mesh-load`: 10,000 instances of a 1,000-triangle mesh across 4 materials, every transform changing every frame | median ≤ 3 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms | provisional (scene); §9 |
| 6 `m4-text` | `text-load`: 20,000 glyphs on screen, 2,000 of them changing every frame; plus a run forcing a full atlas refill | median ≤ 2 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms including the refill; 0 bytes per frame once glyphs are cached | provisional (scene); §4.2, §9 |
| 7 `m4-publication` | `publish-load`: publishing the positions (and previous positions) of `core-load`'s 100,000 entities at the tick boundary | sim side median ≤ 0.5 ms, 0 bytes per tick; the frame waits 0 times | provisional (copy cost); §4.2 |
| 8 `m4-game-host` | host with a test view: a 50 ms tick; injected input | a 50 ms tick causes no frame over 13.9 ms; the input response is in the pixels of the first frame begun after the event, at every speed and while paused; from pumping the event to that frame finishing on the GPU ≤ 13.9 ms | §4.2, §9 (input, hitch); provisional (13.9 ms latency bound) |
| 9 `m4-sample` | the sample scene, windowed and offscreen | renders; the same input rule as row 8 | §13 acceptance; §9 (input) |
| 10 `m4-sample-ci` | the sample scene, offscreen, CI | renders and matches its reference on 3 OS; no time budget on CI runners | §13 acceptance |
| 11 `m4-frame-bench` | `frame-load`: the sample scene with `sprites-load`, `mesh-load` and `text-load` content and published view data, while the sim runs its heaviest tick | 99th percentile ≤ 6.9 ms, no frame over 13.9 ms, hitch count 0 over ≥ 10,000 frames; 0 bytes per frame | §9 (budget); provisional (scene shape, frame count) |
| 11 `m4-frame-bench` | regression budget, all presentation scenes, owner's PC | fail when median is over baseline by 10 %, or 99th percentile by 25 % | provisional (owner, 2026-12-06, as in M1) |
| 11 `m4-frame-bench` | nightly CI, all presentation scenes | every scene completes and allocates 0 bytes per frame; CPU-side frame time (frame start to submit) against the runner's own baselines with a looser budget; GPU and full frame times reported, not judged (software drivers make them meaningless) | §9 (nightly, looser budget); provisional (looser budget) |
| 12 `m4-control-screenshots` | a 2560×1440 screenshot while the sample runs | no frame over 14.5 ms while it is taken (one skipped refresh; owner, 2026-12-23) (readback and PNG encoding off the frame thread); PNG on disk within 1 s; 0 bytes per frame when no screenshot is asked for | §9 (hitch); provisional (1 s) |

**Heaviest tick** (provisional): `core-load` at full size (M1) with 8 worker threads, an autosave of that
world every 100 ticks (M2's snapshots, written off the sim thread), and one tick in 100 made at least
50 ms long by a synthetic heavy system. The frame thread is never one of the sim's worker threads; how many
workers the host gives the sim beside the frame thread is the agents' choice, measured and recorded.

Developer-loop time: no new limit. Fast tests that touch the GPU render small offscreen targets (each fast
test at most 1 s); full-size scenes are slow tests or `econ bench` runs. Each child's summary states the
full gate's time before and after.

## Moddability
M3 gives packs, defs and the content database; M6 gives the mod loader, so a C# mod is still handed in
in-process (`testmods/TestMod` for sim code, the new `testmods/TestMod.Presentation` for its views and
drawing). What a mod reaches in M4:
- **Input bindings** are defs in packs: a data mod adds, patches, replaces or removes a binding of a key,
  mouse button or gamepad button or axis to an action ID.
- **Textures** are art files in packs, by ID: a later pack's file with the same ID replaces the texture.
- **Materials** are defs: a data mod adds a material over an engine-provided shader, or patches a
  material's parameters (colour, texture IDs, numbers). Engine shaders are listed by ID.
- **Fonts** are font files in packs, by ID: a data mod replaces or adds one.
- **Meshes** generated from code use the same public render API the engine uses; mesh files in packs
  follow once the owner picks their format (*Owner decides*).
- **Published view data**: a sim module, a mod's included, registers a publication of its own stores by
  ID; a view in a presentation assembly subscribes to it by ID.
- **Benchmarks**: a mod's presentation assembly adds its own presentation bench scene with its own baseline.
- **Screenshots**: any view, a mod's included, can be screenshotted by ID through the control API.
- Engine numbers a game or mod would tune (frames in flight, atlas size, publication buffer count) are
  passed in by whoever builds the host, so they can move into content without a rewrite.
- No hooks, callbacks or options are added for modders. Not in M4: mod-supplied shaders (§10).
Proof: the **Mods** item in *Done when*, and one such item in every child except the spike.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** every implementation choice the design leaves open,
with a decision record: public type and member names within §10's model, batching and sorting, buffer
upload scheme, frames in flight, present mode and vsync, how SDL_shadercross is obtained on native Windows
and in CI and whether compiled shaders are committed (once its compilers are answered), the publication
buffer scheme and the interpolation format, which thread owns the window and the GPU (within SDL's per-OS
rules), the reference-image comparison and its tolerance (it must catch one sprite moved by a few pixels),
where screenshots are written, the frame-time measurement method within the definition above, scene shapes
within the provisional sizes, the shapes of the binding and material defs, the `econ` option that saves a
scene's last frame (no new top-level verb), how `econ` keeps SDL unloaded for verbs that do not render, how
glyph rasterization is spread off the frame thread, and how hidden-window tests run on CI runners that
render nothing (SDL's own offscreen or dummy video driver; Xvfb would be a tool, so an owner question).
**Owner decides (park in questions.md):**
- **Departure from §3, parked by `m4-gpu-spike` on its first day; work goes on under the proposal and he
  reviews it after the fact.** §3 says a project may reference only projects in rows below its own, and puts
  Platform, Render and UI in one row. M4 proposes: `Economicon.Render` references `Economicon.Platform`;
  `Economicon.UI` references both; a new presentation project for the game host (proposed
  `Economicon.Host`, not in §3's diagram) references all three, the headless stack and the control API's
  library; nothing references back down-to-up. The alternative for the host is to place it in
  `Economicon.UI`.
- Packages and tools beyond the three granted: SDL_shadercross's compilers (DXC, SPIRV-Cross and the rest),
  FontStashSharp's dependencies (StbTrueTypeSharp and the rest), anything ppy.SDL3-CS pulls in beyond SDL3,
  a software GPU driver installed on CI runners (e.g. Mesa's for Linux), Xvfb, a PNG decoder package. Each
  is parked with its licence and (for what ships) its NativeAOT result; tasks that do not need it go on.
- Loosening any budget, provisional or not; re-recording a baseline.
- Switching from SDL_gpu to FNA3D.
- The file format modders author meshes in (glTF or our own: a modder-facing format that is costly to
  change once mods ship it).
- Anything that weakens "renders on 3 OS", such as a CI system that cannot render at all.
- An OFL-licensed test font.
- Any owner-controlled file a child's goal.md does not grant; any other departure from the design; a design
  decision with a significant trade-off that is costly to change later (workflow doc, *Stop for the owner*).

## Risks and unknowns
- **SDL_gpu from C# is lightly trodden** (design risk 9). The spike draws a quad on all three backends
  before any child builds on it; if it fails, FNA3D is the owner's call with the evidence.
- **Shader compilers are an owner question.** Until he answers, nothing can compile a shader, so textured
  drawing waits; the spike's clear-and-readback, AOT and CI tasks, and the window and input work, go on.
  The spike parks the question on day one so it is answered at his first review.
- **SDL_shadercross on native Windows**: it may have no ready-made build and need its compilers built
  locally. The spike settles how shaders get compiled for D3D12, Vulkan and Metal.
- **CI runners have no GPU.** Windows may render through Microsoft's software D3D12 driver, Linux needs a
  software Vulkan driver (an owner question, parked by the spike on its first day), and whether the macOS
  ARM64 runner offers Metal is unknown. The spike's CI task finds out early.
- **The GPU is shared with the owner's games**, and GPU lanes can skew other epics' CPU baselines through
  driver threads. Fast tests stay small; full scenes run briefly; the busy-PC rule above applies; one lane
  at a time across all epics records a baseline; the spike checks whether Windows lets a process lower its
  GPU priority.
- **SDL's thread rules differ per OS** (window and events on the main thread on macOS). The frame/sim split
  must fit them; `m4-game-host` researches before it builds.
- **Zero allocation through the bindings**: event handling and string marshalling in SDL3-CS may allocate.
  `m4-platform-input` writes its allocation test first.
- **Frame time that includes the GPU**: SDL_gpu may not expose GPU timestamps; the spike finds what it can
  measure (fences at least).
- **FontStashSharp may not split rasterizing from its own atlas** cleanly; `m4-text`'s first task checks and
  writes the atlas and layout against the engine interface with a generated test rasterizer meanwhile.
  Using StbTrueTypeSharp directly is then the owner's answer to the same dependency question.
- **AOT and trimming** of SDL3-CS and FontStashSharp are unproven here; the spike publishes with trim
  warnings as errors.
- **Single-maintainer dependencies** (design risk 10): both sit behind engine interfaces.
- **M2 and M3 are being planned in parallel.** Their children are named here by what they deliver; the M2
  and M3 epics give the folder names the blocked reasons use. Requirements M4 places on M2: the control
  API server is a headless library a game host can reference, not code inside `Economicon.Cli` (if M2
  merges it inside the CLI, `m4-control-screenshots`' first task moves it out); the loopback session
  exposes the tick API a host drives; the PNG writer is shared (see *Decisions*).
- **Agent rules mention no GPU work** (`.claude/rules/performance.md`, `tests.md`, `visibility.md`). Agents
  cannot edit them; the owner updates them as children land.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
2. Run the sample with the command in `m4-sample`'s summary.md: a window opens and draws the scene; a key
   press or click shows its marker at once, even while paused.
3. GitHub Actions on `main`: the three OS jobs are green and each has the sample's PNG as an artifact.
4. In a quiet window: `dotnet run -c Release --project src/Economicon.Cli -- bench <the M4 presentation
   suite> --json`: exit code 0, every scene listed with its frame times, hitch count 0 and its baseline.
5. Start the sample with `--control` and run the steps in `m4-control-screenshots`'s summary.md: the world
   steps and a screenshot PNG appears showing it.
6. Read the answers to the parked questions (the presentation order and host project, the compilers, the
   font library's dependencies, the CI GPU driver) and each child's `summary.md`: numbers, assumptions,
   follow-ups.

## Breakdown
M2 and M3 children are named by what they deliver; the M2 and M3 epics give their folder names. "On main"
lists the M1 children each child needs merged; everything from M0 is assumed. Every child that creates a
project adds its declared public API files.
1. `m4-gpu-spike` (feature): adds `ppy.SDL3-CS` and SDL_shadercross; the smallest `Economicon.Platform`
   (the `App` instance) and `Economicon.Render` with public API files; on day one parks the §3 departure,
   the shader compilers and the CI GPU driver questions; an offscreen 2560×1440 target cleared and read back
   with a pixel test (no PNG); one HLSL shader compiled for D3D12, Vulkan and Metal and one textured quad
   (waits on the compilers' answer); the render tried in CI on all three systems; a NativeAOT publish with
   trim warnings as errors; the allocation test of the quad loop; what frame timing SDL_gpu allows; a
   decision record: SDL_gpu kept, or the evidence for FNA3D. Proves no exit criterion alone. Owner files:
   the `quality/Packages.props` line for the granted package. On main: `m1-measurement` (already there).
   Depends on —.
2. `m4-platform-input` (feature): the window (create, resize, close, pixel size, display scale), the event
   pump, keyboard, mouse and gamepad state per frame (devices added and removed, buttons, axes), test input
   injection for all three, window and input events in the structured log with the frame number, input
   bindings as defs in packs, bound actions submitted as commands, the input-state budget. Mods: a data mod
   rebinds one action and binds a new one, a gamepad button among them. On main: `m1-measurement`,
   `m1-rng-ids` (namespaced IDs; both already there). Binding defs wait on M3's packs and defs; submitting
   commands waits on M2's commands and loopback session. Depends on `m4-gpu-spike`.
3. `m4-render-core` (feature): `IRenderer` over the SDL_gpu backend; swapchain on the window and offscreen
   targets of any size; the fixed pass sequence (shadow pass empty); the orthographic camera; textured
   quads and sprites (sub-rectangles of textures made from pixels in code) batched by texture and
   material; uploads staged off the frame thread; readback of any target to pixels; the frame-time
   measurement by the definition in *Performance*; the frame report as JSON (passes in order, draw calls,
   batches, sprites, frame time); the `sprites-load` scene. Mods: creates `testmods/TestMod.Presentation`,
   which draws a sprite through the public render API. On main: `m1-measurement`, `m1-rng-ids`. Depends on
   `m4-gpu-spike`, `m4-platform-input` (the on-screen path only).
4. `m4-pack-art` (feature): our PNG reader (inflate through System.IO.Compression, the filters and the colour
   types the repo uses, a clear error on any other); the shared PNG writer in a headless project unless M2's
   field images got there first; textures from pack art by ID, loaded and uploaded off the frame thread;
   readback of any target to PNG; the load-while-drawing test. Mods: a data mod replaces a texture by ID and
   the render shows it. On main: `m1-rng-ids`. Textures from packs wait on M3's packs. Depends on
   `m4-render-core` (the PNG reader and writer start once `m4-gpu-spike` is on main).
5. `m4-meshes-materials` (feature): instanced meshes built and updated from code (positions, normals, UVs,
   indices, so lit 3D fits later), per-instance transform and colour, a depth buffer in the scene pass;
   mesh data uploaded off the frame thread; the engine shader list by ID; materials as defs (shader ID plus
   parameters) with pack, file and line in load errors; the mesh file format parked for the owner while
   generated meshes go on; the `mesh-load` scene. Mods: a data mod patches a material's colour and adds a
   material; `TestMod.Presentation` draws its own generated mesh. On main: `m1-rng-ids`. Material defs wait
   on M3's defs; material textures by ID on `m4-pack-art`. Depends on `m4-render-core`.
6. `m4-text` (feature): an engine font interface in a new `Economicon.UI` (text pieces only) with a
   generated test rasterizer; lists FontStashSharp's dependencies and parks them; adds `FontStashSharp`
   behind the interface once answered; fonts as pack files by ID, loaded off the frame thread; our glyph
   atlas (cache, refill when full, rasterizing bounded per frame) and our text layout (one direction,
   wrapping at a width, line height, kerning where the font has it); glyphs drawn as quads through the
   renderer; atlas statistics (and the atlas as a PNG) in the frame report; the `text-load` scene with the
   refill run. Mods: a data mod replaces the font. Owner files: the `quality/Packages.props` line for the
   granted package. On main: `m1-measurement`. Fonts from packs wait on M3's packs; the atlas PNG on
   `m4-pack-art`'s writer. Depends on `m4-render-core`.
7. `m4-publication` (feature): publication and subscription types in `Economicon.Sim`; a module registers
   a publication of its stores by ID; views subscribe by ID; the sim copies only subscribed data into
   presentation-owned buffers in the `Publish` phase, converting to floats there as §5's boundary
   conversion; the hand-over where the frame takes the latest complete publication without waiting and the
   sim never waits; opt-in interpolation from previous values; entity publication; copy time and wait count
   recorded; room left for outbound events; the `publish-load` scenario. Mods: `TestMod` publishes its own
   store and `TestMod.Presentation` reads it by ID. On main: `m1-world-schedule` and
   `m1-table-stores-hashing` to start; `m1-entities` for entity publication; `m1-determinism-analyzers` for
   the boundary conversion to pass the float rule. Depends on —(`m4-render-core` only for a drawn check).
8. `m4-game-host` (feature): the game host project (proposed `Economicon.Host`) owning `App`; researches
   SDL's per-OS thread rules; the frame loop on the frame thread reading input, publications and drawing;
   the next-frame input test against a test view (presentation-side response in the pixels at every speed
   and while paused; event and drawing frame in the frame report); the sim on its own threads driven
   through M2's loopback session's tick API; the sim's worker pool beside the frame thread; game speed and
   pause as commands at a scheduled tick; the 50 ms-tick test; the tick each frame shows in the frame
   report. Mods: a view from `TestMod.Presentation` hosted beside the engine's. On main: `m1-world-schedule`,
   `m1-jobs`. The sim loop, speed and pause wait on M2's commands and loopback session. Depends on
   `m4-platform-input`, `m4-render-core`, `m4-publication`.
9. `m4-sample` (feature): a sample in `samples/`: a base pack, tier L sim modules whose entities are
   published, and a separate presentation assembly whose views draw them with sprites, instanced meshes
   and text and draw the input response marker; a host program that runs windowed on the owner's PC and
   offscreen anywhere; the input-to-next-frame test on the sample; the sample's world in M2's multi-peer
   check. Mods: the sample data mod changes a texture, a material and the font, and rebinds a key, and the
   render shows each. On main: `m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities`, `m1-jobs`,
   `m1-determinism-analyzers`. Waits on M2's loopback session and multi-peer check, and M3's packs.
   Depends on `m4-platform-input`, `m4-pack-art`, `m4-meshes-materials`, `m4-text`, `m4-game-host`.
10. `m4-sample-ci` (feature): the CI render of the sample on all three systems with PNG and frame report
    artifacts; per-OS reference images and the comparison with its stated tolerance; the GPU driver setup
    each runner needs (Linux's waits on the owner's answer; hidden windows through SDL's offscreen or dummy
    video driver); the throwaway-branch red run; the sample added to the NativeAOT job. Proves "renders on
    3 OS". Mods: the sample data mod's render is checked against its own reference. Owner files:
    `.github/workflows/*.yml` needs no grant; a CI GPU driver is the owner question the spike parked. On
    main: as `m4-sample`. Depends on `m4-sample`.
11. `m4-frame-bench` (feature): `econ bench` gains offscreen 2560×1440 presentation scenes reporting frame
    time median, 99th percentile and maximum, hitch count, and the frame report fields; `frame-load` with
    the heaviest tick running in the same process; frame hitch capture built here on the existing profiler
    zones (over-budget frames write their zones into the report); the frame thread's zero-allocation proof
    at full size; baselines on the owner's PC; the regression check; the nightly CI job as *Performance*
    states; `TestMod.Presentation`'s scene. Proves "benchmark scenes hold 144 fps at 1440p with no hitches
    while the sim runs its heaviest tick". On main: all M1 children, `m1-acceptance` (full-size `core-load`)
    among them. The autosave in the heaviest tick waits on M2's snapshots. Depends on `m4-sample`.
12. `m4-control-screenshots` (feature): moves M2's control API server into a headless library if M2 left it
    inside `Economicon.Cli`; the game host accepts it when started with `--control` (off by default,
    loopback or named pipe, per-run token); pause, step, run to a tick and query on a running windowed
    instance; the `screenshot` call (current frame at window size, or a registered view by ID offscreen at
    a given size) answering with path, size and tick; readback and encoding off the frame thread;
    `econ serve`'s screenshot of a view registered by the world's presentation modules, and its error where
    nothing can render or the view is unknown; the end-to-end test on 3 OS and on the owner's PC. Mods: a
    screenshot of a view `TestMod.Presentation` registers. Proves "Claude can step a running instance and
    take screenshots". On main: all M1 children. Waits on M2's `econ serve` and control API. Depends on
    `m4-sample`, `m4-game-host`, `m4-pack-art` (PNG writer).
13. `m4-frame-pacing` (feature, added by the owner 2026-12-14; numbered last so earlier numbers stay): frames
    really stay in flight (a fence per frame slot, staging per frame, frame time read off the frame thread);
    scope and acceptance in its own goal.md. Depends on `m4-render-core`; starts after `m4-pack-art` and
    `m4-text` merge. `m4-game-host` and `m4-frame-bench` wait on it.

### Parallel lanes (delegated, 2026-12-09)
Up to five autopilots run at once across all epics, each in its own worktree. Starting M4 children before
M1 to M3 are merged is a scheduling choice under the owner's 2026-12-09 delegation, for his review: §13's
"No rendering before M4" orders milestones, and no M4 child merges anything M1 to M3 still lack. Merging to
`main` follows the dependencies above, but a child may **start** before what it depends on is merged, when
most of its work does not need it:
- `m4-gpu-spike` starts at once; it needs nothing from M1 beyond what is on `main`. Its first day parks the
  §3 departure, the shader compilers and the CI GPU driver; its shader and quad tasks wait on the compilers.
- `m4-platform-input` and `m4-render-core` start once `m4-gpu-spike` is on `main` (it brings the package and
  the two projects). Window, input, gamepad, drawing, offscreen and frame-report tasks come first; binding
  defs and command submission come last.
- `m4-pack-art` starts once `m4-gpu-spike` is on `main` with the PNG reader and writer; texture loading waits
  on `m4-render-core`, textures from packs on M3.
- `m4-meshes-materials` and `m4-text` start once `m4-render-core` is on `main`; meshes from code, the shader
  list, the font interface, the atlas and layout come first; material defs, fonts from packs and the
  FontStashSharp package (after its dependencies are answered) come last.
- `m4-publication` starts once `m1-world-schedule` and `m1-table-stores-hashing` are on `main`: types,
  subscription by ID, the `Publish` copy and the never-wait hand-over come first; entity publication waits
  on `m1-entities`, the float conversion on `m1-determinism-analyzers`.
- `m4-game-host` starts once `m4-platform-input` and `m4-render-core` are on `main`: the project, `App`, the
  frame loop and the next-frame input test come first; the sim loop waits on M2's loopback session and
  `m1-world-schedule`, the worker pool on `m1-jobs`, speed and pause on M2's commands.
- `m4-sample` starts once the render, text, publication and host children are on `main`; `m4-sample-ci` once
  the sample is; `m4-frame-bench` once the sample and all of M1 are; `m4-control-screenshots` last, once
  the sample and M2's control API are.
- One lane at a time, across all epics, records a baseline: an M4 lane waits for any M1 to M3 baseline run
  to finish before recording, and the orchestrating session holds other epics' lanes to the same rule, so
  GPU work and CPU benchmarks do not skew each other.

A task that needs another child's work merges `origin/main` first. If that work is not on `main` yet, the
task is marked blocked with the reason "waits on `<child>` reaching main" (not an owner question); the
orchestrating session restarts the autopilot when it lands. Speed budgets measured while other lanes run
or while the owner plays are judged as measured: a pass stands; a miss is re-measured once the PC is quieter
before it counts.
