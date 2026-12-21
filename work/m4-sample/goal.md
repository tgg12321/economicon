# A sample scene to look at: published entities drawn with sprites, instanced meshes and text, next-frame input, and a data mod that changes the result

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-19, drafted by Codex for the orchestrator; approved by the owner 2026-12-21
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** A sample scene to look at
**Summary:** You get a sample that opens a window or draws a picture without one. It shows the game's published data, responds to keys and clicks in the next picture, and shows a mod changing pictures, colours, fonts and a key binding.
**You'll get:**
- A running sample with pictures, shapes and text
- Keys and clicks showing a response in the very next picture
- A mod that changes a picture, a colour, a font and a key binding
- The same sample world checked as several copies running together

## Why
The merged platform, renderer, publication, pack-art and text goals supply the pieces. The approved
`m4-frame-pacing`, `m4-meshes-materials` and `m4-game-host` goals complete the mechanisms the sample needs.
The epic's ninth child joins them in `samples/`: a base pack, tier L sim modules whose entities are
published, a separate presentation assembly, and a program that runs windowed or offscreen.

This is synthetic integration data with no game meaning. It proves that the public APIs work together,
including the sample's own input response and a data mod's visible replacements. It does not introduce
mechanics, creative assets or a game design.

The next child, `m4-sample-ci`, uses this sample to prove reference-checked rendering on Windows x64,
Linux x64 and macOS ARM64, for both the base and modded variants. `m4-frame-bench` uses it for the combined
heaviest-world run. `m4-control-screenshots` later attaches the control API. This goal supplies a reusable
sample and repeatable offscreen entry point without building those children's proofs.

## Dependencies
- **Start after these goals reach `main`:**
  - `m4-platform-input`: window, event pump, input injection, bindings and action commands.
  - `m4-render-core`: renderer, targets, cameras, passes, sprites, readback and frame reports.
  - `m4-pack-art`: textures from packs and PNG output.
  - `m4-meshes-materials`: generated instanced meshes, scene depth, engine shader IDs and material defs.
  - `m4-text`: pack fonts, layout, glyph supply and drawing.
  - `m4-publication`: entity publications, subscriptions and the non-waiting handover.
  - `m4-game-host`: the shared windowed/offscreen frame loop, session ownership, scheduled speed and pause,
    publication leases and input-response reporting.
  - `m4-frame-pacing`: frames in flight and completion-frame identity, also required by the approved mesh
    and host goals.
- **Foundations required on `main`:** `m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities`,
  `m1-jobs`, `m1-determinism-analyzers`, `m1-rng-ids` and `m1-measurement`; `m2-commands-events`,
  `m2-play-sessions` and `m2-multi-peer-checks`; M3's content packs, defs binding, defs database and
  world-content integration. Use the merged APIs rather than reconstructing these mechanisms.
- **Existing sample content.** `samples/SampleBasePack` already contains a tier L project, `BasePack`,
  `SampleModule`, source-generated def types and a pack. `samples/SampleDataMod/pack` already depends on
  that pack and patches its defs. Extend these fixtures where appropriate; do not replace their existing
  rules, IDs or content demonstrations merely to make the rendered sample.
- **Real merged surfaces:**
  - `PackArt` resolves textures through `ContentLookup` at `art/<pack>/<name>.png`;
    `IRenderer.LoadTexture` uses the existing background loader.
  - `FontLibrary.RegisterFromPacks` uses `FontLibrary.FileOf`, currently
    `fonts/<pack>/<name>.ttf`. `TrueTypeFonts.Read`, layout, atlas and `GlyphSupply` already exist.
  - `ModuleBuilder.AddPublication`, `Publication<T>`, `IPublicationWriter<T>` and
    `PublicationHandover<T>` already provide the publication path.
  - `PlaySession` and `PlaySessionBuilder` supply the loopback session; `PeerGroupBuilder` and `PeerGroup`
    supply the multi-peer check. `ScenarioPeers` is the existing CLI integration.
  - `PictureWrites` and the shared `Economicon.Core.PngEncoder` supply picture output.
- **Approved goals are contracts, not implemented APIs.** Follow the actual mesh, material and host
  surfaces that merge. Do not implement substitutes while waiting for them.
- **Hot reload already exists separately.** `Economicon.HotReload` prepares def changes in the background
  and submits a scheduled swap command. The sample's data-mod variant is selected at startup; this goal
  does not wire hot reload into the host or reload art.
- **Clearing a wait.** Before consuming another lane's work, merge `origin/main` in the goal worktree.
  If the dependency is absent, mark the affected task blocked with “waits on `<child>` reaching main”.
  Clear landed waits at orientation; the orchestrator updates the goal branch and restarts the autopilot.
  Dependency waits are not owner questions.
- **Health while waiting.** Continue independent work. When only another lane holds up the remaining
  work, status.md says `slowed`, with a plain explanation in its `**Now:**` line.
- **Shared surfaces.** Extend the existing solution wiring, public API declarations, architecture tests,
  scenario registration and multi-peer discovery. Do not create parallel infrastructure.

## Done when
A **frame** is one iteration of the merged game host. A **tick** advances through the session.
An offscreen capture names the tick actually published and drawn; it never assumes a number of wall-clock
frames implies that the sim or background loaders have reached a particular state.

- [ ] **Sample projects and content are separate at the sim boundary.**
  - The sample lives under `samples/`, reusing `SampleBasePack` and `SampleDataMod` where appropriate.
    Its sim modules are tier L, with no reference to Platform, Render, UI, Host or the sample's
    presentation assembly.
  - A separate presentation assembly supplies the views. A small executable composes the sample,
    content and merged host. Presentation and executable projects have no sim tier.
  - New projects are included in `Economicon.slnx` and the appropriate gate wiring, are AOT-compatible,
    and declare their public APIs as required by the repo.
  - `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` covers the new assemblies.
    Headless libraries and tier L/A assemblies cannot reference presentation; non-rendering `econ`
    paths still run without loading SDL.
  - Content ships beside the executable through explicit project content wiring, including PNGs, fonts
    and their licence notices. Running from a directory other than the checkout works.
  - Existing sample scenarios and content tests retain their intended behaviour.

- [ ] **A synthetic entity world publishes what the views draw.**
  - Tier L sample modules create and update a bounded set of entities using deterministic integers or
    fixed-point values. Their only purpose is to exercise entity publication and the drawing paths.
  - They register entity publications by `NamespacedId` through the existing module API, including entity
    identity and the values needed by the views. Previous values are included where interpolation is used.
  - Presentation-owned writers perform conversion at the existing Publish boundary. Views consume the
    host's completed publication leases and never read live stores.
  - A test advances the sample through its session and checks the published entity IDs, values and ticks.
    Drawing consumes those values: changing a published value changes the corresponding pixels.
  - The same seed and tick-scheduled commands produce the same hash trail with and without presentation
    subscribed. Presentation state and immediate input markers remain outside the hash.

- [ ] **The sample draws sprites, instanced meshes and text together.**
  - A registered view or views draw published entities using all three paths: pack-backed sprites,
    generated instanced meshes using material defs, and text using a pack-loaded real font.
  - Generated geometry and test art are plain fixtures, such as patterned tiles and simple triangles.
    No mesh-file format is chosen or imported.
  - The sample uses the merged renderer's cameras, pass sequence, sorting, depth and blending contracts.
    Text and the immediate input marker remain visible in the intended overlay or UI pass.
  - Small offscreen pixel tests prove that each drawing path contributes visible output and reflects
    published data. A nonzero draw count alone does not satisfy this item.
  - Font loading, rasterizing, art loading and mesh preparation use the merged background paths.
    Pending resources never make a normal frame wait.
  - Cached layout, submission, publication access and report collection allocate exactly 0 managed bytes
    on the frame thread after warm-up, proved with `Allocation.Measure`.

- [ ] **One program runs windowed and offscreen.**
  - On the owner's PC, the documented command opens a visible window and draws the sample through
    `Economicon.Host`. Resize and close use the host's existing lifetime handling.
  - The same composition runs offscreen with explicit seed, target tick, dimensions, base or modded
    variant, and output destination. It supports 2560x1440 and small test targets on every supported OS.
  - Repeatable capture runs advance through the session to the requested tick, draw its completed
    publication without wall-clock interpolation, and write a PNG plus a machine-readable frame report.
    They do not require the future control server.
  - Capture preparation establishes that required art, meshes and glyphs are ready before taking the
    final picture. It may wait outside the measured frame path, with a bounded timeout and an error naming
    unfinished or failed resources; normal frames continue to follow the non-blocking policy.
  - Tests run the offscreen entry point, decode its PNG with the shared reader and parse its report.
    The report's dimensions, variant and shown tick agree with the requested capture.
  - Invalid arguments, content failures and unavailable rendering produce clear errors and nonzero exits.
    No rendering failure is reported as a successful empty picture.
  - The agent opens base and modded 2560x1440 output and records what each picture demonstrates.
    The summary gives exact commands and paths.

- [ ] **Input reaches the sample's next picture and its scheduled sim tick.**
  - Reuse `InjectedInput`, `InputBindings`, `ActionCommands` and the host's command handoff.
    Bindings are sample pack data; action IDs and command mappings are synthetic test fixtures.
  - Inject a key press and a mouse click separately. The first frame begun after each event is pumped
    draws a marker directly from that frame's input state, proved by readback of that frame.
  - The proof runs at the host's supported speeds and while paused, including a controlled in-progress
    tick. Injection on either side of the pump proves which frame owns an event.
  - A bound press submits one command; holding it submits no additional command merely because frames run.
    Its sim effect is absent before the returned target tick and visible in the first frame that takes
    the publication applying it. The test distinguishes this effect from the immediate input marker.
  - The existing report records pumped and response frames, the shown publication tick and the response
    frame's GPU completion. Tests parse those fields and associate them with the pixels checked.
  - Small sample integration checks run through the established GPU setup in all three OS jobs.
    A native Windows run verifies the visible sample and the inherited input-latency bound.

- [ ] **The sample world runs through the existing multi-peer check.**
  - A headless scenario uses the same sample module, content, seed and tick-scheduled command setup as
    the rendered sample. It is not a separate simplified world built only to pass the check.
  - The existing `PeerGroupBuilder` / `ScenarioPeers` path runs it as 2 and 4 peers, compares checkpoints
    and reports agreement through the existing result format.
  - Base and modded content variants are checked separately. Each variant's peers agree with one another;
    the check does not demand equal hashes between different content variants.
  - Add the scenarios to the existing discovery/registration path and verify the established multi-peer
    CI job actually runs them. No second peer runner, hash comparison or session transport is added.
  - The check remains headless and loads no graphics library.

- [ ] **The sample data mod changes all four promised things.**
  - Extend the existing data-only `SampleDataMod` pack. It replaces one base texture by ID, patches a
    material's colour, replaces the pack font by ID, and rebinds a key through the existing binding defs.
  - Base and modded runs use the same sample executable, sim modules and presentation code.
    Differences come through normal pack ordering, layered file lookup and def patching.
  - Targeted pixel checks prove the replaced texture and patched material colour are drawn.
    The font proof uses the replacement's distinct metrics or glyph coverage, so it fails if the base
    font is used accidentally.
  - Injecting the replacement key produces the bound action's published effect. The old key no longer
    submits that action. Both assertions follow the command through its scheduled tick.
  - A modded offscreen capture shows the three visual replacements and the rebound key's resulting sim
    effect at a documented tick, using repeatable injected input or scheduled test commands as appropriate.
  - No engine library names the data mod, and no mod-only loader or drawing branch is introduced.
    Reuse the already committed Apache-licensed test fonts and their notices where suitable.

- [ ] **Reports and gates make the result reviewable.**
  - Capture output includes PNG path, dimensions, seed, target and shown tick, variant, GPU/backend and
    the existing frame report. Preserve pass order, draw/instance/glyph counts and input-response fields.
  - Keep submitted-frame counts distinct from completed-frame timing, following `m4-frame-pacing`.
    Serialize and write files outside the normal allocation-free frame path.
  - `pwsh scripts/check.ps1 -Full` is green here and in `../tradegame-game` built against this worktree,
    with no file in that repo changed.
  - CI's existing three OS checks, NativeAOT check, hash comparison and multi-peer checks are green.
    This goal does not add the sample to the NativeAOT publication job; `m4-sample-ci` owns that addition.
  - The summary records full-gate time before and after, visible-window evidence, capture commands,
    input results and multi-peer output.

## Scope
**In:**
- Synthetic sample entity modules, publications and deterministic test commands.
- Extension of the existing base pack and data mod without replacing their earlier demonstrations.
- Separate sample presentation assembly and a small executable using the merged game host.
- Sprites, generated instanced meshes, material defs and pack-font text in the same sample.
- Windowed operation and repeatable offscreen PNG/report output.
- Sample-specific next-frame input and scheduled-command pixel proofs.
- The sample world in the existing headless multi-peer checks.
- Texture, material, font and key-binding changes through the data mod.
- Necessary project wiring, architecture coverage and concise run instructions.

**Out:**
- Rebuilding the host loop, SDL ownership, speed/pause scheduling or command handoff (`m4-game-host`).
- Fence rings, upload staging, GPU timing or frame pacing (`m4-frame-pacing`).
- Renderer, mesh/material, text, pack-loading or publication mechanisms already owned by siblings.
- Per-OS reference images, comparison tolerance, artifact-upload workflow, deliberate red CI run,
  GPU-driver setup and sample NativeAOT publication (`m4-sample-ci`).
- The combined 10,000-frame heaviest-world benchmark, regression baselines, nightly timing policy and
  frame hitch capture (`m4-frame-bench`).
- `--control`, remote pause/step/query, live screenshots and `econ serve` rendering
  (`m4-control-screenshots`).
- Hot-reload integration, loader memory improvements or live replacement of art, fonts and meshes.
- Mesh import formats, lighting, animation systems, UI widgets, audio and mod discovery.
- Game mechanics, balance, creative names, prose, assets or visual design.
- Unrelated sibling follow-ups and changes to `tradegame-game`.

## Decisions already made
- The sample is synthetic test data with no game meaning.
- Sim and presentation are separate assemblies. Sim modules are tier L; presentation has no sim tier.
- Every world runs through a session. Rendering consumes completed publications, never live sim state.
- Immediate input feedback is presentation-side; a command's sim effect follows its scheduled tick.
- The merged host owns threads, pause, speed, publication leases and orderly shutdown.
- Texture, material, font and binding changes use the same pack paths as the base content.
- Generated meshes use the public API; their authoring file format remains outside this goal.
- Use the existing PNG reader/writer, pack-art loader, real-font adapter, atlas and background work paths.
- No mutable presentation statics or reflection-based module discovery are introduced.
- Art is generated or plain test data. Reused fonts retain their approved licences and notices.
- Native Windows supplies local builds, visible-window checks and measurements; Linux and macOS run in CI.
- The sample's three-OS reference-image acceptance is completed by `m4-sample-ci`, after this goal merges.

## Approach
1. Read the host and mesh/material APIs that actually merged. Map the existing sample pack, module,
   scenario registration and content copying before adding projects.
2. Add the smallest synthetic entity module and publication. Prove its headless scenario and hash
   agreement with and without subscribers.
3. Compose the sample through the existing host and separate presentation assembly. Add sprites,
   generated mesh instances and real-font text, with small pixel checks.
4. Add windowed startup and bounded, repeatable offscreen capture using the same composition.
   Record readiness, publication-tick and interpolation rules.
5. Prove immediate input and scheduled effects on the actual sample, including paused operation.
6. Extend the data mod and prove each replacement through pixels and scheduled commands.
7. Register both headless variants with the existing multi-peer checks, inspect the full-size pictures
   and complete the gates and run instructions.

Research mechanisms with real trade-offs before choosing them. Compare viable options against allocation,
repeatable capture, AOT and the merged ownership rules; record sources actually opened and experiments in
progress.md. Routine reversible composition choices need only a short reason.

## Performance
The epic's sample row requires rendering windowed and offscreen and the same input rule as the host row.
It introduces no sample scene-size or median-time budget.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| Sample scene, windowed and offscreen | Renders using sprites, instanced meshes and text | Epic child 9 |
| Injected key or click, supported speeds and paused | Response in the first frame begun after pumping the event | Epic sample and host rows; design §9 |
| Pumped event to its response frame completing on the GPU | At most 13.9 ms on the owner's PC | Inherited host row; provisional latency bound |
| Warmed-up sample frame path | Exactly 0 managed bytes on the frame thread | Epic allocation rule; design §9 |
| Taking published view data | Frame waits for the sim 0 times | Design §4.2; merged publication contract |

Input latency belongs to the particular frame containing the response, not whichever completed-frame
timing the renderer most recently returned. Preserve that identity when collecting evidence.

The overall 1440p target remains 99th percentile ≤ 6.9 ms and maximum ≤ 13.9 ms.
The combined heaviest-tick, 10,000-frame acceptance and baseline work belong to `m4-frame-bench`.
This goal does not repeat siblings' load scenes or introduce a new sample throughput baseline.

Fast GPU tests use small targets within the current gate's limits. Full-size captures and native latency
measurements are brief Release runs. CI verifies functional ordering and pixels without imposing the
owner's-PC timing budget on software drivers.

A pass while the owner plays or other lanes run stands; a miss is re-measured on a quieter PC before it
counts. Coordinate any measurement with other lanes. Do not loosen a budget or re-record an existing
baseline. The summary states full-gate time before and after.

## Moddability
The existing sample data mod supplies all four changes through ordinary content:
a texture file at the base texture's path, a material-def patch, a font file at the base font's path,
and a binding-def change. Base and modded runs share their code.

The sample's sim module registers publications through the public module API. Its separate presentation
assembly registers views through the host and draws through public renderer and text APIs. No special
sample or mod hook is added to an engine library.

Settings a game would tune—worker count, capacities, atlas sizes and renderer configuration—are supplied
through the merged construction surfaces. Use their actual contracts rather than repairing unrelated
configuration follow-ups here.

Proof: the *Done when* items “The sample data mod changes all four promised things” and
“The sample world runs through the existing multi-peer check”.

## Visibility
- The sample can write a repeatable base or modded PNG and JSON report without a control server.
- Reports identify the seed, content variant, dimensions and actual shown tick, together with GPU/backend,
  pass order and the renderer's sprite, instance and glyph counts.
- Input evidence names the pumped frame, response frame, scheduled command tick and the publication
  displaying its effect. GPU timing retains its completion-frame identity.
- Existing content errors retain pack, file and line where provided; resource-readiness failures identify
  the unfinished or failed resource.
- The agent opens both full-size pictures and records what it saw. The summary names exact commands,
  output paths and the existing multi-peer check's result.
- `m4-sample-ci` consumes this entry point and report for its per-OS base and modded references and artifacts.
  No reference images or tolerance policy are introduced here.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Sample project names and file layout, extending existing fixtures where appropriate.
- Synthetic entity counts, fixed arithmetic, publication fields and test-only action IDs.
- Generated test geometry, patterned images and diagnostic text needed to exercise the approved paths.
- View registration, cameras and test layout within the merged rendering contracts.
- Executable arguments and report fields beyond those required above.
- Repeatable capture preparation, bounded readiness timeout and failure reporting.
- How existing scenario registration reaches the same sample world in headless multi-peer runs.
- Test seams, pixel regions and command schedules that prove each promised effect.
- Reuse and packaging of already approved test fonts and their licence notices.

Significant technical trade-offs are researched, decided and recorded in questions.md as
`A<n> (<task>, <date>): Owner review:` assumptions. An unexpected package follows that same rule with
AGPL-compatible licensing and AOT evidence; none is expected. These choices do not grant game-design or
creative decisions.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
No showstopper is known at drafting. Park only an actual need to weaken a check, loosen a budget,
re-record an existing baseline, change an ungranted process file, or depart from an explicit requirement
that cannot be met within this goal. A dependency not yet on `main` is a lane wait. Keep independent work
moving and do not reopen earlier children's answered decisions.

## Owner files this goal may change
None. Declared public API files, project/solution wiring, legitimate settings and CI discovery changes,
and architecture tests are agent changes with a recorded reason under the workflow's
*Settings and test changes are yours* rule.

No edits to scripts, workflow documentation, existing goal files or other protected process files are
granted. Sample reference-image CI and its NativeAOT publication remain the next child's work.

## Risks and unknowns
- **Host and mesh APIs are not built yet.** Follow what merges; do not infer public type names from the
  approved goals or implement their missing mechanisms in the sample.
- **Existing sample content has other consumers.** Preserve its rules, IDs and scenarios while adding the
  rendering fixture. Prefer an additive module over changing unrelated content behaviour.
- **Asynchronous readiness makes captures unstable.** Establish required resource readiness outside the
  frame path, and capture the requested completed publication with wall-clock interpolation disabled.
- **A marker can hide a broken command path.** Check immediate presentation feedback and the later
  published sim effect separately, including the old and replacement keys.
- **A replacement can load without being drawn.** Pixel and font-metric checks must depend on the mod's
  actual files and material patch, not merely its presence in the load report.
- **Presentation references can leak into headless scenarios.** Keep registration and scenario construction
  usable without the sample executable or presentation assembly.
- **Frames in flight separate submission from completion.** Associate input pixels and timing with the
  same frame rather than interpreting the latest timing sample as the submitted frame's result.
- **Cross-backend pixels may differ.** Keep integration assertions simple and local. Per-OS whole-image
  references and their justified tolerance belong to `m4-sample-ci`.
- **Hot reload has separate restrictions and memory costs.** Startup mod selection needs no watcher,
  runtime def swap or art reload; do not expand this goal to address those follow-ups.
- **The GPU is shared.** Keep full-size runs brief and use controlled ordering tests instead of assuming
  a quiet scheduler.
- **Context size.** Plan publication, sample composition, capture, input and mod proofs as separate pieces.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green here and against the unchanged sibling game.
2. Run the windowed command in the summary: pictures, generated shapes and text appear; keys and clicks
   show their marker immediately, including while paused.
3. Run the documented base and modded offscreen commands at the same seed and tick. Open their PNGs:
   the replaced picture, material colour and font are visible, with the rebound key's effect demonstrated.
4. Read their JSON reports: dimensions, variant, shown tick, draw counts and input frames agree with the run.
5. Run the summary's headless multi-peer commands: both content variants agree across 2 and 4 copies.
6. Read progress.md and questions.md for capture readiness, input evidence and owner-review assumptions.
   The later sample CI goal supplies the three-OS reference-image proof.
