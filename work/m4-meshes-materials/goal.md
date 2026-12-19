# Shapes drawn in bulk, and their colours: generated instanced meshes, scene depth, engine shaders by ID and materials from packs

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-19, drafted by Codex for the orchestrator; approved by the owner 2026-12-19
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Shapes drawn in bulk, and their colours
**Summary:** You can draw many copies of a generated shape, each moving and coloured separately. Mods can change or add materials, and shapes load without pausing the screen. You'll choose the file format for shapes later; generated shapes go ahead now.
**You'll get:**
- Thousands of copies of a shape, each with its own movement and colour
- Nearer shapes hide farther ones, with text and overlays still on top
- Mods can change a material's colour or add their own material
- Shapes load in the background, without pausing the screen

## Why
The renderer already draws sprites and text, but cannot draw an indexed mesh or many instances of one.
The epic's fifth child adds generated meshes with positions, normals, UVs and indices, per-instance
transform and colour, and depth in the scene pass. Normals belong in the data now so later lit 3D can use
the mesh surface; lighting itself stays outside this goal.

Materials become defs over engine-provided shaders, identified by `pack:name` IDs. A data mod can patch
their parameters or add a material without engine changes. Material errors name the pack, file and line.
The file format modders author meshes in is the one choice parked for the owner; generated meshes and
materials do not wait for it.

Heavy one-off work stays off the frame thread. Mesh creation and updates must use bounded uploads and
never make a frame wait. `m4-sample` later uses these meshes and materials, and `m4-frame-bench` combines
`mesh-load` with sprites, text and published view data while the sim works.

## Dependencies
- **Starts after `m4-frame-pacing` reaches `main`** (orchestrator queue order; `m4-render-core`, which the epic names, is already merged). Begin with generated
  meshes, the engine shader list and the scene's depth buffer.
- **M1 foundations:** `m1-rng-ids` supplies `NamespacedId` in `Economicon.Core`; `m1-measurement` supplies
  `econ bench`, baselines and `Allocation.Measure` in `Economicon.Testing`.
- **Renderer already built:** `src/Economicon.Render/IRenderer.cs` exposes targets, cameras, textures,
  sprite submission and frame completion. `Renderer.cs`, `GpuCommands.cs`, `RenderPass.cs`,
  `FrameReport.cs` and `PassReport.cs` implement the fixed shadows → scene → overlays → UI sequence,
  stable sort-key ordering, batching, readback and GPU-completion frame timing.
  `TextureUploads.cs` and `TextureUploads.Staging.cs` provide bounded staging off the frame thread.
  Extend these mechanisms rather than creating another renderer or upload loop.
- **Pack art already built:** `PackArt.cs`, `ArtTexture.cs` and `TextureLoads.cs` in `Economicon.Render`
  supply textures by ID through `IRenderer.LoadTexture`, using `ContentLookup` and reporting pending,
  loaded and failed textures. `PictureWrites.cs` and `Economicon.Core`'s `PngEncoder` supply readback
  pictures. Material texture IDs use this path; this goal adds no image reader, writer or texture loader.
- **Text already built:** `Economicon.UI` has `IFontFace`, layout, the glyph atlas, `GlyphSupply`,
  `FontLibrary` and `TrueTypeFonts.Read`. Glyphs draw through the existing sprite path, with no separate
  shader or texture format. Keep that path working when mesh ordering and depth are added.
- **Waits on, for the tasks that need them:**
  - M3's defs and content database for material defs, patches and source diagnostics;
  - `m4-pack-art` for material textures resolved by ID.
- **Clearing a wait.** Before a task uses another lane's work, merge `origin/main` into the goal worktree.
  If its dependency has not reached `main`, mark the task blocked with "waits on `<child>` reaching main".
  At orientation, clear waits whose dependencies have landed. These are dependency waits, not owner questions.
- **Shared surfaces:** extend the existing architecture tests, declared public APIs, `TestMod.Presentation`,
  presentation benchmark suites and picture option. Follow the names and registration paths on `main`.
  The summaries name `engine-render` for sprites and art, and `presentation` for text; do not assume they
  have already been combined.
- **Health while waiting.** When independent work remains, continue it. When only another lane is holding
  up work, status.md says `slowed`. The parked mesh format must not block generated meshes or materials.

## Done when
A **frame** here is one renderer frame from `BeginFrame` through `EndFrame`, using the existing
GPU-completion frame-time measurement. The game host's loop belongs to `m4-game-host`.

- [ ] **The mesh file format is parked; generated meshes go on.** `questions.md` holds one owner question
  about the format modders author meshes in. It follows the workflow's owner-layer limits, compares real
  options using sources opened during this goal, explains compatibility and maintenance consequences,
  and recommends an option. No mesh-file reader, authoring format or extension is silently chosen.
  No generated-mesh task depends on the answer.

- [ ] **Meshes built and updated from code.**
  - The public render API accepts indexed triangle meshes with positions, normals and UVs, and accepts
    updates to their vertex and index data. The declared public API states coordinate, winding and UV
    conventions, index bounds, data ownership, update readiness and disposal.
  - Each draw supplies per-instance transform and colour. A test draws several instances of one generated
    mesh with different transforms and colours and reads back the expected pixels.
  - A vertex-data update changes the visible geometry; an index-data update changes which triangles draw.
    Tests prove both after the update reaches the GPU.
  - Normals are carried in the mesh data even though the shaders here are unlit. Tests prove they survive
    the CPU-side preparation and upload layout.
  - Invalid indices, inconsistent attribute counts, incomplete triangles, non-finite values and inputs
    over the stated limits are rejected with errors naming the invalid value or count and its limit.
    Validation happens before data can cause an out-of-bounds GPU read.
  - Limits and capacities a game would tune are passed in by whoever builds the renderer or mesh system.
    Public APIs expose no SDL or shader-compiler types.

- [ ] **Instancing and batching.**
  - Repeated draws of the same mesh and compatible material use GPU instancing, with transform and colour
    supplied per instance. A small test proves that many compatible instances take one instanced draw,
    rather than one draw per instance.
  - Batching preserves the renderer's promised sort-key and equal-key submission order wherever order
    affects pixels. Tests mix meshes, sprites and text with crossed keys and equal keys.
  - Material differences that change output prevent an incorrect batch merge. A pixel test uses the same
    mesh with two different material parameter sets and proves each gets its own values.
  - Submission and preparation of warmed-up instances allocate exactly 0 bytes on the frame thread.

- [ ] **Depth in the scene pass.**
  - Offscreen and window targets have the depth attachment the scene needs. It is cleared for each frame
    and follows target resizing and disposal.
  - Two overlapping opaque generated meshes at different depths show the nearer one, in either submission
    order. A second frame proves old depth does not leak into it.
  - Scene sprites keep their existing behaviour, and overlays and UI still draw over the scene. Tests cover
    a mesh behind and in front of scene content, followed by an overlay and text.
  - The pass sequence remains shadows → scene → overlays → UI; shadows remain empty. The decision record
    states depth comparison, clear value, writes and the treatment of transparent content, with tests for
    the behaviour chosen. No lighting or shadow rendering is added.

- [ ] **Mesh preparation and uploads never block a frame.**
  - Mesh validation, preparation and staging run off the frame thread. GPU transfer work follows the
    renderer's established SDL thread rules and a bounded per-frame upload allowance.
  - The budget accounts for mesh and texture uploads together, so adding meshes cannot bypass the
    renderer's limit. Tests queue more data than fits in one frame and prove the bound while both kinds
    of upload make progress.
  - A mesh not ready to draw never makes the frame wait; it is skipped and counted. An update preserves
    a coherent drawable version or follows another explicitly recorded, tested policy. No frame draws
    partially updated vertex and index data.
  - Tests hold preparation or staging open through a controlled seam and prove frames still complete.
    They verify the ownership and lifetime contract while an update is in flight.
  - Pending work and its per-frame processing allocate exactly 0 bytes on the frame thread after warm-up.
    Background preparation may allocate.

- [ ] **Engine shaders listed by ID.**
  - The public engine surface lists available engine shaders by `NamespacedId`, with the parameters and
    parameter types each supports. It includes the existing sprite shader and the unlit mesh shader or
    shaders this goal needs, following the actual compiled pipeline on `main`.
  - The list is readable as JSON on request and usable by a presentation mod without internal access.
    A test parses the listing and resolves every listed ID.
  - New mesh shaders use the existing HLSL compilation and backend pipeline. No mod-supplied shader,
    runtime shader compiler or new shader toolchain is introduced.

- [ ] **Materials are defs** *(waits on M3's defs; texture parameters on `m4-pack-art`)*.
  - A material def has an ID, an engine shader ID and typed parameters, including colour, texture IDs and
    numeric values where the selected engine shader supports them.
  - It uses M3's existing loading, validation, patching and source-location machinery. No separate def
    parser or patch system is added.
  - Unknown shader IDs, unknown parameters, wrong parameter types, missing required values and invalid
    values produce content errors naming the material, pack, file and line. Tests cover each case.
  - Texture parameters resolve through the existing pack-art path. A pending or failed texture follows a
    documented non-blocking drawing policy; a failure retains its source error and frames continue.
  - Generated test textures prove UVs and the texture parameter affect the mesh's pixels. Tests also
    prove material colour and per-instance colour combine according to the recorded blending convention.
  - Material loading and preparation stay off the frame thread. Resolving and drawing an already prepared
    material allocate exactly 0 bytes per frame.
  - `src/Economicon.Render/Material.cs` already represents a sprite's texture and sampling filter. Extend
    or adapt that surface with the smallest compatible change; existing sprite callers and text keep
    their behaviour.

- [ ] **A mod can use it.**
  - `testmods/TestMod.Presentation` builds and updates its own generated mesh and draws instances through
    public APIs alone. A test invokes that code and reads back its pixels.
  - A test data mod patches an existing material's colour and adds another material over an engine shader.
    Pixel tests prove the patched colour and the added material are used, through the same content path
    the base pack uses.
  - A material using a pack texture reaches the existing texture-by-ID lookup. No engine file names a
    test pack or mod, and no mod-only drawing entry point is added.
  - The architecture tests still forbid headless projects and tier L or A assemblies from referencing
    presentation assemblies. The presentation mod stays separate from `TestMod`.

- [ ] **Frame reports, pictures and the scene.**
  - `FrameReport` and the relevant `PassReport` fields count mesh instances drawn and skipped, mesh draw
    calls and batches, pending mesh uploads and mesh bytes uploaded. Existing sprite, texture and text
    reporting remains available.
  - `econ bench --json` carries these fields for `mesh-load`, alongside frame times, hitch count, GPU and
    backend, and passes in order. Tests parse the JSON.
  - The scene's last frame can be saved through the existing `--pictures` path and shared PNG writer.
    The agent opens it and records what it proves in progress.md.
  - Structured logs identify mesh preparation and upload failures, and material load errors retain pack,
    file and line. No logging or JSON serialization is added to the normal frame path.

- [ ] **Speed and zero allocation.**
  - `econ bench` has `mesh-load`: 10,000 instances of a 1,000-triangle generated mesh across 4 materials,
    every transform changing every frame, offscreen at 2560x1440 for at least 1,000 frames.
  - The Release run on the owner's PC meets *Performance* and records its first baseline. A fast
    `Allocation.Measure` test covers warmed-up instance updates, submission and frame reporting at exactly
    0 bytes per frame; the full-size scene reports the same.
  - A companion run prepares and uploads generated mesh data while drawing, including an update to a mesh
    already in use. No frame waits, no frame exceeds 13.9 ms, and upload bounds remain in effect.
  - Measurements, GPU/backend, scene shape and baseline are recorded in progress.md. A miss is handled
    under the epic's provisional-budget and busy-PC rules.

- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here and in `../tradegame-game` built against this
  worktree, with no game-repo file changed. CI is green on the three OS jobs, NativeAOT and hash comparison.
  Mesh pixel tests run through the established GPU setup on each OS. NativeAOT includes the mesh drawing
  path, with trim warnings as errors. The summary records full-gate time before and after.

## Scope
**In:**
- Generated indexed meshes with positions, normals and UVs, built and updated through public APIs.
- Instanced drawing with per-instance transform and colour.
- Scene depth, integrated with the existing passes, targets, cameras, sorting and sprite/text paths.
- Off-frame mesh preparation and bounded uploads, readiness and lifetime rules.
- Engine shaders listed by ID and their supported parameters.
- Material defs using engine shader IDs and typed parameters, including existing pack textures by ID.
- Material diagnostics with pack, file and line.
- The generated-mesh presentation mod, material-patching data mod and pixel proofs.
- `mesh-load`, the load/update-while-drawing run, reporting, pictures and allocation checks.
- One parked mesh-file-format question.

**Out:**
- Choosing or implementing a mesh file format, importing meshes from packs or building authoring tools.
- Lit 3D, lights, shadows, perspective scenes or large terrain and planet meshes.
- Skinning, skeletal animation, mesh simplification or general geometry processing.
- Mod-supplied shaders, runtime shader compilation or another shader toolchain.
- Rebuilding pack textures, PNG support, text, the renderer's pass sequence or benchmark infrastructure.
- Hot reload of meshes or materials while running; explicit generated-mesh updates are in scope.
- The game host, publication, sample scene and combined 10,000-frame stress run.
- Game-design decisions, creative assets or content.

## Decisions already made
- **Build on `Economicon.Render`.** The renderer, pass sequence, orthographic cameras, premultiplied
  blending, stable sprite ordering, frame timing, targets and readback already exist.
- **Meshes carry positions, normals, UVs and indices** (epic, *Breakdown*). Normals prepare the data surface
  for later lighting; they do not bring lighting into this goal.
- **Materials are defs over engine-provided shaders**, with shader IDs and parameters. Mod shaders are out.
- **The mesh authoring format stays parked.** Generated meshes proceed without choosing a file format.
- **Heavy one-off work never runs inside a frame.** Preparation and staging happen elsewhere; uploads are
  bounded and a frame never waits for readiness.
- **Presentation is tier P:** floats are allowed, no `EconomiconSimTier`, and render state is not hashed.
  Material defs must fit M3's actual headless schema and dependency rules; no headless project gains a
  reference to Render just to load a material.
- **No static mutable state of our own.** Tunable capacities and upload limits are supplied by the caller.
- **Pack data is untrusted.** Material inputs are validated through the existing content boundary with
  clear source diagnostics.
- **No adopted-library types in the public API; NativeAOT compatibility remains in effect.**
- **Use generated test geometry and textures.** No creative assets or game content are needed.
- **The GPU is shared with the owner's games.** Fast GPU tests use small targets; full-size runs are brief,
  and only one lane records a baseline at a time.
- **Native Windows for local builds and measurements; Linux and macOS through CI.**
- Research meaningful implementation trade-offs, compare options, measure when useful and record evidence.

## Approach
1. Read the surfaces now on `main` and park the mesh-format question. Record the existing renderer,
   material, upload and content integration points; do not reopen choices earlier children settled.
2. Spike indexed instancing and scene depth through the existing shader pipeline. Measure the
   `mesh-load` shape early, before material defs, to expose GPU or upload limits.
3. Add generated mesh creation and updates, validation, readiness and disposal, with tests first.
   Extend bounded staging and prove frames progress while preparation is held open.
4. Add per-instance transform and colour, instanced batching and mixed-content ordering. Prove scene
   depth and overlays with small readback tests.
5. List engine shaders by ID and supported parameters. Add the smallest bridge from the existing
   `Material` surface to prepared mesh materials.
6. Integrate material defs and texture IDs using M3 and pack art. Prove source errors, the patched colour
   and the added material, then the presentation mod's generated mesh.
7. Extend reports and the existing picture path, complete the scene and its load/update run, record the
   baseline, open the PNG and run the gates.

Rejected: another renderer, upload worker or def parser; implementing a file reader before the owner chooses
the format; doing preparation on the frame thread; per-instance draw calls; reordering transparent content
to improve batching; adding lighting because normals are present.

## Performance
Measured on the owner's PC by `econ bench`, Release, offscreen at 2560x1440. **Frame time** is the interval
between consecutive GPU frame completions, using the renderer's existing measurement; CPU submission time
alone cannot pass the scene. Every warmed-up frame path allocates exactly 0 bytes.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `mesh-load`: 10,000 instances of a 1,000-triangle mesh across 4 materials, every transform changing every frame | median ≤ 3 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms; 0 bytes per frame | epic child 5; provisional scene; design §9 |
| Generated mesh preparation and uploads while drawing, including an update | no frame over 13.9 ms; no frame waits for mesh readiness; 0 frame-thread bytes after warm-up | epic *Done when*; design §4.2 and §9 |

Each run lasts at least 1,000 frames and, for the upload run, until all requested work has landed and been
drawn. Mesh sizes, update frequency and scene layout within the required counts are chosen and recorded by
agents. The scene must exercise the stated triangles, materials and changing transforms; it cannot pass by
submitting content that is all skipped or invisible.

The later `m4-frame-bench` goal owns the combined scene with sprites, meshes, text, published data and the
heaviest sim tick for at least 10,000 frames, plus the cross-scene regression budgets. This goal supplies a
reusable mesh scene and report, rather than implementing that combined host.

Provisional budgets may be tightened, never loosened. A budget that cannot be met is reported with
measurements while independent work continues; it is not silently changed. A pass measured while the owner
plays stands; a miss is re-measured on a quieter PC before it counts. Existing baselines are not re-recorded.

Developer loop: no new limit. Small GPU tests stay within the existing fast gate's limit; full-size scenes
belong in slow tests or benchmark runs. Background preparation time is recorded as evidence, without a
separate budget. The summary states full-gate time before and after.

## Moddability
- Generated meshes use the same public API for engine code and presentation mods.
  `TestMod.Presentation` proves creation, update and instanced drawing.
- Materials are defs. A later data pack patches a material's colour or adds a material with an engine shader
  ID and supported parameters. Texture IDs use the existing layered pack lookup.
- Engine shaders and their parameters are discoverable by ID; mods need no internal pipeline types.
- Capacity and upload numbers a game would tune are passed in by whoever builds the system.
- Mesh files wait for the owner's format choice. No hooks, callbacks or mod-only options are added.

Proof: the *Done when* item "A mod can use it".

## Visibility
- The existing frame report and benchmark JSON gain mesh instances drawn and skipped, mesh draw calls and
  batches, pending uploads and uploaded mesh bytes, without losing sprite, texture or text fields.
- Engine shader IDs and supported parameters are available as JSON on request.
- `mesh-load` reports median, 99th percentile, maximum, hitches, allocation, GPU/backend and pass order.
  Its last frame is available through the existing `--pictures` option.
- Structured logs carry mesh failures and material errors with their source information. Normal frame
  execution neither builds JSON nor writes picture files.
- The summary names the exact benchmark commands, saved picture and measurements, and lists any remaining
  dependency waits or owner decisions.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Public type names and the mesh submission/update surface within *Done when*.
- Vertex and index layouts, index width, buffer reuse and instance layout.
- Coordinate and winding conventions consistent with the renderer.
- Depth format, comparison, clear value and writes; transparent-content behaviour consistent with existing
  ordering and blending.
- Batching and mixed-content ordering implementation.
- Upload ownership, update publication, readiness and disposal rules within the non-blocking contract.
- How mesh and texture uploads share the bounded allowance.
- Mesh limits and capacities, supplied through construction or settings.
- Engine shader IDs and parameter descriptions, using `NamespacedId`.
- Material def schema and the bridge to the existing `Material` type, within M3's dependency rules.
- JSON additions, scene geometry and layout, test seams and internal file layout.
- Meaningful technical trade-offs and new packages, if needed: research, choose and log an
  `Owner review` assumption under the workflow's current rule, preferring a reversible option when close.
  No new package is expected.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
- **The one parked question:** the file format modders author meshes in, such as glTF or an engine-specific
  format, with evidence about authoring, compatibility and maintenance. Generated meshes, their updates,
  materials and the benchmark go ahead without the answer. Importing files is outside this goal.

The workflow's guardrails still apply: do not weaken checks, loosen budgets, re-record existing baselines
or change owner-controlled files without authorization. This goal grants none of those changes and does
not duplicate earlier children's answered or parked questions.

## Owner files this goal may change
None. Declared public API files, legitimate settings and CI changes, and architecture-test updates are
agent changes with a recorded reason under the workflow's *Settings and test changes are yours* rule.
No process-file edits or new package lines are required by this draft.

## Risks and unknowns
- **Ten million triangles every frame.** The required scene may be GPU-bound. Measure early with real
  instancing and GPU-completion timing; report evidence rather than reducing its counts.
- **Depth changes existing scene behaviour.** Test sprites, meshes and text together, including equal keys,
  transparent content and resized targets. Keep overlays and UI independent of scene depth.
- **Updates can overwrite data still in use.** State ownership and publication rules explicitly, and use
  controlled in-flight tests to prove coherent geometry and safe disposal.
- **Upload starvation.** Mesh work must not consume an unbounded allowance or prevent pack textures and
  glyph pages from progressing. Test both kinds queued together.
- **Materials cross a headless boundary.** Use M3's actual schema support and source diagnostics without
  pulling presentation types into a headless assembly.
- **The existing material surface is small.** Extend it only as much as shader IDs and typed parameters
  require; preserve the sprite and text callers already on `main`.
- **Cross-backend pixels.** Use simple generated triangles, point sampling and pixel-aligned checks.
  Any comparison tolerance is stated, justified and still catches incorrect depth or ordering.
- **The GPU is shared.** Keep full-size runs brief and coordinate baseline recording with other lanes.
- **The file-format answer may arrive later.** Keep generated mesh data independent of serialization so
  an eventual importer can feed the same public creation API.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green here and against the unchanged game repo.
2. Run the Release `econ bench` command named in the summary with `--json`: `mesh-load` and its upload run
   complete within budget, report 0 frame-thread bytes, and carry mesh counts and pass order.
3. Run it with the existing `--pictures` option and open the named PNG: generated instances with different
   colours and transforms, correct overlap, and overlays still above the scene.
4. Read the mesh-format question. Generated meshes and materials are complete without answering it.
5. Read progress.md for the early timing, upload and depth decisions, material schema, mod pixel proof and
   the recorded baseline.
6. GitHub Actions on the goal branch: the three OS jobs, NativeAOT and hash comparison are green.
