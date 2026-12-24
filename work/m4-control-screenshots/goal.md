# Control and screenshots of a live game: shared headless control server, exact stepping, current-frame and named-view PNG capture without stalling drawing

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by Codex for the orchestrator; approved by the owner 2026-12-21
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Control and pictures of a live game
**Summary:** You can have Claude pause a running sample, move it forward by exact steps and inspect pictures of it. You get pictures of the current window or a named view, including views supplied by mods, without interrupting drawing.
**You'll get:**
- Claude can pause, step and inspect a running sample
- Pictures of the window or a named view, saved without stutter
- The same controls checked on Windows, Linux and Mac
- Mods' own views can be saved through the same controls

## Why
The epic's twelfth child proves **Claude can step a running instance and take screenshots**.
The sample started windowed with `--control` must accept the existing control protocol, keep drawing
while controlled, and save the current frame or a registered view at a requested size.

Much of the mechanism already exists. `Economicon.Net.ControlListener` supplies local transports;
`Economicon.Session.ControlConnection` supplies authenticated framed requests and method dispatch.
The remaining server orchestration is still inside `Economicon.Cli.ServedWorld`, tied to
`ScenarioRun`. The finished game host supplies starting-thread graphics ownership, a separate
session-driven simulation thread, scheduled pause and speed changes, and views registered by ID.
This goal shares the control server without making a game reference the CLI.

The merged PNG path is only part of live capture. `PictureWrites` encodes on its own thread,
but its `Save` method reads pixels on the caller and may wait for an earlier write.
`OffscreenTarget.ReadPixels`, also used by `WindowTarget.ReadPixels`, waits for a GPU download.
Calling these directly from a running frame would not satisfy the epic. This goal adds the
smallest capture handoff needed to keep readback waits, encoding and file I/O off that thread.

`m4-sample` supplies the scene and its repeatable capture preparation.
`m4-sample-ci` supplies per-OS references and comparison. `m4-frame-bench` supplies combined-load
performance acceptance and hitch capture. This goal consumes those boundaries rather than
rebuilding their mechanisms or proofs.

## Dependencies
- **Start after these goals reach `main`:**
  - `m4-sample`: the actual executable, base and modded composition, views, resource readiness,
    repeatable tick capture and report.
  - `m4-game-host`: `Economicon.Host.GameHost`, its frame loop, simulation driver, view registration,
    scheduled controls and publication leases.
  - `m4-pack-art`: shared PNG writing and existing background encoding.
  - `m2-control-api`: `econ serve`, `econ call`, authentication, local transport and request semantics.
  - Every M1 child, as the epic's Breakdown requires.
- **Inherited foundations:** the merged platform/input, render core, publication, text,
  meshes/materials and frame-pacing goals; M2's commands and loopback session; and M3's content
  loading. Extend their APIs only where this goal's acceptance requires it.
- **Host handoff.** At drafting, `m4-game-host` is finished in `../economicon--m4-game-host`
  and merging. Its actual surface includes `OpenView`, `NextFrame`, `StartSimulation`,
  `QueueSpeed`, `ReadPixels`, `Tick` and `Size`. Follow what merges. Exact stepping and
  control-server integration have not already been supplied by that surface.
- **Reference tasks wait on `m4-sample-ci` reaching `main`.** Reuse its decoded-pixel comparator,
  capture specification, per-OS base/modded references and runner setup. Control extraction,
  host integration and capture mechanics can proceed before it lands. Do not create another
  sample reference collection or take over its deliberate-red and NativeAOT work.
- **Owner-PC timing acceptance waits on `m4-d3d12-frame-budget` reaching `main`.** That approved
  goal fixes the host's known default-Windows timing misses. This goal does not diagnose or
  repair them, change the default backend, or count a Vulkan-only result as default-driver proof.
  Independent control and capture work can proceed before that correction lands.
- **No dependency on `m4-frame-bench`.** Its combined heaviest-world runs, regression policy,
  nightly jobs and general frame hitch capture remain separate. Preserve those additions when
  they merge.
- **Existing control split.** Protocol types already live in headless libraries. Extract only the
  reusable server lifecycle, connection discovery and dispatch boundary still in the CLI.
  Keep CLI scenario construction, run reporting and command-line parsing in their existing layer.
- **Hot reload remains separate.** Preserve the merged `world:reloads` and query behaviour and
  host-only reload-command refusal. Neither host watcher integration nor live art replacement
  belongs here.
- **Clearing a wait.** Before consuming another lane's work, merge `origin/main` in the goal
  worktree. If it is absent, mark dependent tasks blocked with
  "waits on `<child>` reaching main". Clear landed waits at orientation; the orchestrator updates
  the goal branch and restarts the autopilot. Dependency waits are not owner questions.
- **Health while waiting.** Continue independent work. If only another lane holds up the work
  left, status.md says `slowed`, with a plain explanation in its `**Now:**` line.

## Done when
A **captured frame** has its pixels, pixel dimensions, submitted-frame identity and shown
publication tick fixed together. Its tick is the data actually drawn, not the simulation's newer
tick when encoding finishes. A **completed screenshot** is a readable PNG on disk.

- [ ] **One reusable headless control server serves both hosts.**
  - Move the reusable orchestration out of `src/Economicon.Cli/ServedWorld*.cs` into a headless
    library, or an appropriate existing headless library. Reuse `ControlListener`,
    `ControlConnection`, `ControlRequest`, `ControlMethod` and the existing refusal semantics.
  - Separate server lifecycle and request dispatch from CLI-specific `ScenarioRun` operations.
    The game host references no CLI project; the control library references no presentation project.
  - Preserve `econ serve` and `econ call` compatibility, including existing methods, connection-file
    discovery, authentication, concurrent-client ordering, errors and shutdown cleanup.
  - Preserve query, watch, snapshot, field-image and reload behaviour through the CLI's adapter;
    do not move unrelated scenario or reporting infrastructure merely to extract the server.
  - New public surfaces are declared and AOT-compatible. Extend
    `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` to cover the resulting split.

- [ ] **The live sample exposes control only when requested.**
  - The sample's windowed executable accepts `--control`; it is off by default.
    Without it, no control listener, token file or control-serving thread is created.
  - With it, use the existing named-pipe or loopback transport and a fresh per-run token,
    preserving connection-file access restrictions and cleanup. Never log the token.
  - The existing client attaches using the documented connection discovery path.
    A wrong or absent token cannot execute a request; independent runs have independent endpoints.
  - Network reading, request parsing, response serialization and client waits stay off the frame
    thread. Work crosses to the owning thread through a bounded handoff with explicit refusal
    or failure at capacity.
  - Closing the window or stopping through control ends outstanding requests clearly, joins
    workers and removes discovery information without leaving clients waiting indefinitely.

- [ ] **Pause, step, run-to and query work on the running instance.**
  - Route controls through the host's simulation owner and existing session. No control thread
    calls `World.Advance`, runs a second simulation loop or reads live stores concurrently.
  - Pause acknowledges a defined completed tick boundary. Rendering and event pumping continue.
    Once acknowledged, gameplay ticks remain fixed until another control permits progress.
  - From that boundary, ten steps advance exactly ten ticks and leave the instance paused.
    Run-to reaches the requested future tick exactly; a past target is refused without mutation.
    Reuse existing single-step semantics where ten individual calls are sufficient.
  - Tick and state queries execute at a safe simulation boundary and identify the state answered.
    Querying does not advance gameplay.
  - Tests control an in-progress tick and competing requests, proving acknowledgement order,
    no extra tick after a completed step/run-to, continued frames while paused, and no duplicate
    session advancement. Preserve the host's scheduled speed/pause and input-command behaviour.

- [ ] **The screenshot call saves the current window frame.**
  - Extend the existing control method table and `econ call` argument handling with screenshot
    support; no new top-level CLI verb or second protocol is added.
  - Current-frame mode captures an actual frame at the window's pixel size. Define which completed
    presented frame a request selects and record that rule. Do not silently substitute a newly
    drawn offscreen view for the window's picture.
  - The response is JSON containing the PNG path, width, height and shown tick, plus enough frame
    identity to associate the answer with the pixels. Image bytes are never inline.
  - Send success only after the PNG is complete and readable. Decode it with the shared reader
    and verify dimensions and tick-associated pixels in tests.
  - Resize during capture cannot mix old dimensions with new pixels. Retain capture resources
    until their GPU copy and background consumers finish; ordinary rendering can reuse its own
    frame slots safely.

- [ ] **A registered view can be captured offscreen by ID.**
  - Screenshot parameters select a registered `NamespacedId` and explicit pixel width and height.
    Use the same registration and drawing contract as hosted views, through public APIs.
  - Draw the selected view through the existing renderer and completed publication data.
    Capture preparation follows the sample's readiness and repeatable-tick rules; it does not
    block normal frames waiting for resources or the simulation.
  - The requested dimensions are honoured, including 2560x1440 and small non-square test sizes.
    Invalid sizes and existing renderer/PNG limits produce clear errors before unbounded allocation.
  - Unknown IDs name the missing view and fail. Capturing one view does not close, replace or
    corrupt the window's open views or publication subscriptions.
  - The JSON answer uses the same path, dimensions, shown tick and frame association as current-frame
    capture, additionally identifying the selected view.

- [ ] **Capture does not stall drawing.**
  - Split capture initiation from completion. Necessary graphics recording stays on the program's
    starting thread under SDL's rules; GPU readback waiting, CPU pixel transfer, PNG encoding,
    JSON serialization and file writing run off the frame thread.
  - Do not call the existing blocking `ReadPixels` or `PictureWrites.Save` from a running frame.
    Reuse the shared `PngEncoder` and existing writer machinery, extending their boundary narrowly
    where needed rather than introducing another encoder.
  - Capture storage and outstanding requests are bounded. Define capacity, resource ownership,
    cancellation and shutdown behaviour; excess requests fail clearly without stopping frames.
  - Controlled tests hold download completion and encoding separately. Frames continue in both
    cases, retained pixels remain correct, and a failed write or disconnected client cannot wedge
    subsequent captures or resource disposal.
  - With no screenshot requested, the warmed frame path allocates exactly 0 managed bytes.
    Capture costs and permitted background allocations are reported separately.
  - On the owner's PC in Release, a 2560x1440 capture completes on disk within 1 second and no
    frame exceeds 14.5 ms (one skipped screen refresh; owner, 2026-12-23) while it is taken. Include completion through file close in that interval.

- [ ] **`econ serve` renders views supplied by presentation modules.**
  - A caller hands presentation registrations in-process alongside the world's modules.
    `econ serve` can screenshot their registered views by ID offscreen at the requested size.
    No reflection-based discovery or mod loader is introduced.
  - Keep presentation optional and lazily initialized. Serving and querying a world without
    requesting rendering still works without loading SDL or requiring graphics libraries.
  - Graphics initialization and drawing obey starting-thread ownership on macOS as well as
    Windows and Linux; the listener does not become the graphics owner.
  - On a machine that cannot render, or for an unregistered view ID, the screenshot request
    returns a clear failure and its `econ call` invocation exits with code 3. A rendering invocation
    that must terminate `econ serve` also exits 3; no empty PNG is reported as success.
  - Tests prove successful named-view rendering, unknown-view refusal and unavailable-renderer
    refusal, without requiring a physically broken GPU to exercise the latter.

- [ ] **Mods use the same screenshot surface.**
  - `testmods/TestMod.Presentation` registers a view through the public host/presentation boundary.
    Capture it by ID and prove its drawn contribution through decoded pixels.
  - The mod view consumes its published data and uses the ordinary renderer; no engine implementation
    file names either test mod.
  - Capture the sample's base and startup data-mod variants using the same executable and control
    path. Reuse the sample's existing texture, material, font and rebound-key demonstration.

- [ ] **End-to-end proof runs on three OSes and the owner's PC.**
  - On Windows x64, Linux x64 and macOS ARM64, start the actual sample with `--control` and a hidden
    window through the established runner setup. Attach with the existing client, pause, step ten
    ticks, read the tick, query state, run to a specified tick and capture both screenshot modes.
  - Compare base and modded sample captures with the corresponding OS's stored references using
    `m4-sample-ci`'s comparator and tolerance. Align dimensions, seed, tick, resources, input state
    and interpolation with its capture specification; do not alter references to conceal a mismatch.
  - Exercise the mod-registered view and `econ serve` rendering/refusals in the three-OS path.
    Graphics execute on the starting thread. No platform silently skips.
  - Upload available PNGs, JSON replies, frame reports and comparison/error output, including after
    failures. Functional CI checks impose no owner-PC GPU frame-time budget on software drivers.
  - Repeat the live attach/step/capture sequence once on native Windows with a visible sample.
    Record default-selected Direct3D 12 timing after its correction lands, capture latency and
    GPU-inclusive frame evidence covering each screenshot.
  - Open the saved sample and mod-view pictures and record what they demonstrate.

- [ ] **Gates and handoff are complete.**
  - `pwsh scripts/check.ps1 -Full` is green here and in unchanged `../tradegame-game` built against
    this worktree. Three-OS, NativeAOT, hash comparison, multi-peer and existing sample checks remain green.
  - The extracted server and screenshot serialization are exercised by an AOT-compatible executable;
    extend existing publication coverage narrowly where needed. Preserve `m4-sample-ci`'s native
    sample publication rather than rebuilding that job.
  - The summary gives exact startup and client commands, connection discovery, request/response
    examples, view IDs, output locations, run links, timing evidence, assumptions and full-gate
    time before and after.

## Scope
**In:**
- Extraction of reusable CLI control-server orchestration into a headless library.
- Opt-in sample/host control using the existing local authenticated protocol.
- Safe pause, exact stepping, run-to and query on the live session.
- Current-window and registered-view screenshot calls returning PNG metadata.
- Bounded capture ownership and readback completion off the frame thread.
- Optional presentation registration and offscreen screenshots through `econ serve`.
- A public-API mod-view proof and base/modded sample control captures.
- Three-OS end-to-end checks, native visible-window evidence and reproduction instructions.

**Out:**
- Sample projects, content, drawing composition, input proofs and multi-peer registration
  already owned by `m4-sample`.
- Creating sample references, choosing their comparison policy, the sprite-movement red run
  and initial sample NativeAOT publication (`m4-sample-ci`).
- Default Direct3D 12 diagnosis or correction (`m4-d3d12-frame-budget`).
- Combined 10,000-frame heaviest-world acceptance, regression baselines, nightly performance
  policy and general frame hitch capture (`m4-frame-bench`).
- Rebuilding frame pacing, uploads, rendering, fonts, materials, publication or sessions.
- An in-game report hotkey collecting a screenshot, recent logs, game state and a typed note.
  A separate later goal will build on this control and screenshot surface. Leave capture
  request/completion reusable without requiring a socket client; do not build report collection,
  note entry, bundling or submission here.
- Hot-reload host integration, live texture/font/mesh replacement or earlier reload follow-ups.
- UI widgets, remote network access, mod discovery, mesh import, lighting, audio or creative content.
- Unrelated cleanup and changes to `tradegame-game`.

## Decisions already made
- Control is off by default and remains local, authenticated by a fresh per-run token.
- Reuse the existing protocol, transports and client; extract their missing reusable host boundary.
- Headless libraries and tier L/A assemblies reference no presentation assembly.
- Every world advances through its session under one simulation owner.
- Rendering consumes completed publications; control queries respect the simulation boundary.
- Graphics setup and drawing remain on the program's starting thread on all three systems.
- Heavy readback and encoding work never runs inside a frame.
- Screenshot answers contain a path, pixel dimensions and actual shown tick, never inline image bytes.
- Sample variants are selected through normal startup pack ordering, without hot reload.
- Use the shared PNG encoder/decoder and existing per-OS comparison infrastructure.
- Native Windows supplies local builds and measurements; Linux and macOS run in CI.

## Approach
1. Map the merged server, host and sample interfaces. Extract server lifecycle and dispatch behind
   a headless boundary, retaining existing CLI behaviour and tests.
2. Attach opt-in control to the host. Prove pause, exact advancement and safe queries through
   controlled simulation boundaries before adding graphics requests.
3. Record a capture ownership and threading decision. Compare viable asynchronous download
   arrangements against SDL rules, frame timing, bounded storage, resource lifetime and AOT.
4. Add current-frame and named-view capture with controlled download/encode completion tests.
   Reuse the PNG writer and keep the completion boundary usable by a later in-process caller.
5. Add optional presentation registration to `econ serve` and the public-API mod-view proof.
6. After sample references land, run live control captures through their existing comparison path
   on all three systems. After the Direct3D 12 correction lands, record visible-window timing.
7. Inspect pictures, complete gates and write exact reproduction instructions.

Research real trade-offs before choosing them and record sources actually opened and experiments
in progress.md. Routine reversible choices need a short reason.

Rejected: making the game reference the CLI; a second protocol or simulation loop; live store reads
from the frame thread; blocking readback disguised as background encoding; using the simulation's
latest tick to label older pixels; and replacing reference checks with file existence.

## Performance
The epic's child 12 row governs screenshot acceptance. Measure Release on the owner's PC at
2560x1440, using default-selected Direct3D 12 after its correction reaches `main`.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| Screenshot while the sample runs | No frame over 14.5 ms while capture is in progress (one skipped refresh; owner, 2026-12-23) | Epic child 12; frame hitch limit |
| Screenshot completion | Readable PNG on disk within 1 second of the accepted request | Epic child 12; provisional latency bound |
| Warmed frame path without a screenshot request | Exactly 0 managed bytes per frame | Epic child 12; allocation rule |
| Publication consumption | Frame waits for the simulation 0 times | Merged host/publication contract |
| Three-OS control capture | Correct replies, ticks and reference-matching PNGs; no GPU timing budget | Epic end-to-end acceptance and CI policy |

Frame time includes GPU completion intervals, following the merged timing contract. Retain submission,
completion and shown-tick association; a latest-completion report cannot relabel another frame's pixels.
Measure frames throughout download and encoding, including the final outstanding work.

The overall p99 target remains 6.9 ms. Combined-load throughput acceptance belongs to `m4-frame-bench`;
this goal introduces no throughput baseline or control-protocol budget change.

Fast checks use small targets and controlled ordering within the existing one-second test limit.
Full-size captures and timing are slow checks or brief deliberate runs. Background I/O may allocate;
ordinary frame allocations stay separate and exact.

A busy-PC pass stands; repeat a miss in a quieter window before it counts. Record all failures and
conditions. Do not loosen limits or re-record existing baselines. State full-gate time before and after.

## Moddability
Views supplied in-process by a presentation assembly register by `NamespacedId` through the same
public boundary as engine and sample views. Screenshot requests resolve that registry without
engine knowledge of a mod. `TestMod.Presentation` proves registration, publication consumption,
drawing and capture by ID.

The sample data-mod capture uses ordinary pack ordering and the existing replacement assets,
material patch, font and rebound-key setup. This goal checks their assembled control-capture result;
the individual replacement proofs remain the sample's.

Capture capacities and limits are explicit construction choices where introduced. No mod-discovery
framework, creative configuration or separate mod screenshot path is added.

## Visibility
- Existing method discovery and CLI help describe control and screenshot parameters and refusals.
- Screenshot replies identify path, pixel dimensions, shown tick, frame and optional view ID.
- Capture diagnostics identify request, selected frame, download/write outcome and elapsed time.
  Tokens never enter logs or artifacts.
- Preserve existing frame reports, backend/device identification and submitted/completed identities.
- Structured errors name unknown views, invalid dimensions, capacity refusal, unavailable rendering,
  unfinished resources and file failures.
- CI retains actual pictures, replies and comparison/error evidence on all three systems.
- The summary names exact commands and output paths; the agent opens pictures and records observations.
- The capture request/completion boundary remains reusable by a later in-process report feature.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Headless library placement and the smallest extraction boundary preserving existing CLI behaviour.
- Public type names, registration contracts and source-generated JSON declarations.
- Control handoff capacity, safe query dispatch and acknowledgement semantics within *Done when*.
- Screenshot method spelling and arguments within the existing protocol.
- Current-frame selection, frame/tick metadata and resize-safe resource ownership.
- Asynchronous download mechanics, bounded buffers, cancellation and overflow reporting.
- Screenshot output naming and placement within the existing run/output conventions.
- Narrow CI integration, controlled test seams and error artifacts.

Significant technical trade-offs are researched, decided and logged in questions.md as
`A<n> (<task>, <date>): Owner review:` assumptions, with alternatives, consequences and reversal steps.
An unexpected package follows that rule, must be AGPL-compatible and needs AOT evidence if shipped.
No package is expected. Reuse earlier answered decisions.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
No showstopper is known at drafting. Park only an actual inability to meet an explicit requirement
without weakening a check, loosening a budget, re-recording an existing baseline, changing an ungranted
protected process file or departing from the approved design. Dependency waits and ordinary technical
choices are not owner questions. No game-design or creative choice is needed.

## Owner files this goal may change
None. Declared public API files, project/solution wiring, tests, intended JSON fixtures, legitimate
settings and narrow CI changes are agent changes with a recorded reason under the workflow's
*Settings and test changes are yours* rule.

No edits to `scripts/`, `.claude/`, workflow documentation, existing goal files or other protected
process files are granted. Preserve existing performance baselines and sample reference policy.

## Risks and unknowns
- **The CLI server is coupled to run management.** Extract lifecycle and dispatch without moving the
  entire scenario system or making the control library depend on presentation.
- **The existing server blocks its owning thread waiting for requests.** That loop cannot become the
  live host's frame loop. Separate request arrival from work on simulation and graphics owners.
- **Exact stepping can race an already-started tick.** Acknowledge the pause boundary and serialize
  advancement permissions; test ordering rather than assuming a quiet scheduler.
- **Background encoding alone does not remove readback stalls.** Existing readback waits and writer
  backpressure require an explicit asynchronous capture boundary.
- **Frames in flight and resize can invalidate a capture source.** Retain the selected pixels and
  dimensions until download completes, independently of later rendering and target replacement.
- **A simulation tick can outrun its publication.** Report the tick actually drawn and use the
  sample's repeatable capture preparation for reference comparisons.
- **Optional serve rendering can leak graphics into headless use.** Check unloaded SDL on ordinary
  serve/query paths and preserve architecture constraints.
- **macOS requires starting-thread graphics ownership.** Control I/O and test-worker convenience
  cannot override it; use the established executable-based CI route.
- **Disk failures, disconnects or shutdown can strand resources.** Bounded lifecycle tests must prove
  requests complete or fail clearly and later captures remain possible.
- **References and the Windows timing correction may land later.** Keep those as explicit lane waits,
  without copying sibling work or claiming incomplete acceptance.
- **The GPU is shared.** Keep full-size runs brief and distinguish scheduling noise from repeatable
  capture costs without hiding missed frames.

## How the owner will check it
1. Start the summary's visible sample command with control enabled. Attach using its documented
   client command, pause, step ten times and read back the exact tick.
2. Run to the documented tick and query state. The window keeps drawing while paused or controlled.
3. Request the current window picture and a named view at the documented size. Open both PNGs;
   their replies identify the correct dimensions and shown tick.
4. Repeat with the sample data mod and capture the registered mod view. Read the default-Windows
   timing evidence: each picture completes within one second with no frame over the agreed limit.
5. Use the documented `econ serve` presentation registration and screenshot commands. Unknown views
   and unavailable rendering give clear errors and code 3.
6. Open the linked Windows, Linux and Mac runs: live stepping, both screenshot modes, base/modded
   reference comparisons and mod-view checks succeed, with pictures and reports available.
7. Confirm both full gates and existing CI remain green. Read progress.md and questions.md for
   threading decisions, capture ownership, measurements and Owner review assumptions.
