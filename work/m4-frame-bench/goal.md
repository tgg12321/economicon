# Smooth frames under full load: combined presentation benchmarks, frame hitch capture, regression checks and nightly measurements

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by Codex for the orchestrator; approved by the owner 2026-12-21
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Smooth frames under full load
**Summary:** You get proof that pictures stay smooth while the game runs its hardest steps, saves and loads drawing resources. Slow pictures report where their time went, and nightly checks catch slowdowns.
**You'll get:**
- 144 frames a second at 1440p while the game works hardest
- Measurements on your PC using Windows' default graphics driver
- Reports explaining slow pictures and catching performance regressions
- Nightly checks, including a mod's own drawing benchmark

## Why
The epic's eleventh child proves **144 fps at 1440p while the sim works hardest**. The merged renderer,
pack-art, text, meshes, publication and frame-pacing work already supply individual drawing workloads,
background resource loading, completed-frame timing and zero-allocation paths. `m4-game-host` supplies the
shared frame loop and session-driven simulation. `m4-sample` joins those mechanisms into a reusable sample.

This goal measures them together, at full size and under the epic's heaviest simulation load. It adds
`frame-load`, frame hitch capture, full-size allocation evidence, owner-PC regression enforcement and
nightly presentation measurements. It extends the existing benchmark infrastructure rather than building
another renderer, host, profiler or simulation runner.

The sample's base and modded reference pictures on Windows, Linux and Mac, their every-push artifacts and
sample NativeAOT publication belong to `m4-sample-ci`. Those establish correct rendering; this goal
establishes performance. The approved `m4-d3d12-frame-budget` must land first: Windows acceptance here
measures the default-selected Direct3D 12 backend, not the host's earlier Vulkan workaround.

## Dependencies
- **Start after `m4-sample`, `m4-d3d12-frame-budget` and every M1 child reach `main`.**
  `m1-acceptance` supplies the accepted full-size `core-load`; use its actual dimensions and systems.
  Do not substitute a smaller world or begin implementing missing sibling mechanisms.
- **Required M4 foundations:** `m4-platform-input`, `m4-render-core`, `m4-pack-art`,
  `m4-meshes-materials`, `m4-text`, `m4-publication`, `m4-frame-pacing` and `m4-game-host`.
  The sample also requires these. They must be on `main` before their APIs are consumed.
- **Required M2 foundations:** the merged loopback session, commands, snapshots and background autosaving.
  The heaviest-tick proof needs real snapshots of its running world every 100 ticks. An absent snapshot
  dependency is a lane wait, not permission to omit saves.
- **Host handoff.** At drafting, `m4-game-host` is finished in `../economicon--m4-game-host` and merging.
  Its `GameHost` owns graphics on the program's starting thread, drives `PlaySession.TryAdvance()` on a
  dedicated simulation thread and gives views frame-scoped publication leases. Follow the version that
  merges, including the later Direct3D 12 correction.
- **No start dependency on `m4-sample-ci` or `m4-control-screenshots`.** The former may run beside this
  goal after the sample lands; preserve its checks when they merge. This goal needs neither remote
  control nor live screenshot support. Neither child's unfinished acceptance is claimed here.
- **Real surfaces to extend:**
  - `src/Economicon.Cli/PresentationSuite*.cs` registers input, mesh and text scenarios. The merged host
    adds its own rows there. `EngineSuite.SpritesLoad.cs` and `EngineSuite.ArtLoad.cs` supply the drawn
    `engine-render` scenarios.
  - `BenchmarkScenario` in `Economicon.Core` already carries budgets, counts, faults, last-frame JSON,
    publication and save evidence. `BenchSuites`, `BenchCommand`, `ScenarioMeasurement`,
    `ScenarioJudgement`, `ScenarioBaseline` and the existing baseline files supply execution and reporting.
  - `EngineSuite.CoreLoad*.cs`, `EngineSuite.CoreLoadInSession.cs` and
    `EngineSuite.AutosaveLoad.cs` demonstrate the real world, session and saving paths. Reuse their
    components; do not copy the separate autosave benchmark's extra grid into this workload by accident.
  - `FrameReport` distinguishes `SubmittedFrame`, `CompletedFrame` and `UnfinishedFrames`, and exposes
    `FrameTime`, `CpuTimeToSubmit`, pass order, draw counts and resource statistics.
  - `Economicon.Core.Profiler`, its bounded zone rings and `ZoneRecord` already record zones.
    `ScenarioRun.Zones.cs` and `HitchCapture.cs` demonstrate tick capture; frame capture is built here.
  - `PictureWrites`, `PngEncoder`, `PackArt`, `FontLibrary`, `GlyphSupply` and generated mesh uploads
    already provide loading and picture output.
- **Hot reload stays separate.** `m3-hot-reload` already supplies background def preparation and scheduled
  swaps. Startup selection of the sample's data mod uses ordinary packs. This goal neither integrates
  hot reload nor reopens its loader-memory or replay follow-ups.
- **Clearing a wait.** Before consuming another lane's work, merge `origin/main` in the goal worktree.
  If it is absent, mark the affected task blocked with “waits on `<child>` reaching main”.
  Clear landed waits at orientation; the orchestrator updates the goal branch and restarts the autopilot.
  Dependency waits are not owner questions.
- **Health while waiting.** Continue independent work. When only another lane holds up the remaining
  work, status.md says `slowed`, with a plain explanation in its `**Now:**` line.
- **Baseline runs are exclusive across epics.** Coordinate with the orchestrator before recording.
  No other lane records or runs competing measurements during that recording window.

## Done when
A **frame time** is the interval between consecutive GPU completions, as the epic defines it.
A submitted frame's drawing counts, shown tick and CPU work belong to that submission; a later report's
latest completion must not silently relabel them. A **hitch** is a frame over 13.9 ms.

- [ ] **One documented presentation acceptance run covers the drawn workloads.**
  - Inventory the merged presentation scenarios, including those still registered under `engine-render`.
    Give exact commands or one benchmark entry point that runs the complete inventory without omissions.
    Preserve existing scenario names and individual commands where possible.
  - Every drawn scene covered by the epic runs offscreen at 2560x1440 for at least 10,000 measured frames
    while the heaviest simulation runs in the same process. Include sprites, art loading, mesh drawing
    and updates, text and forced refill, the combined scene, and the presentation-mod scene.
  - Keep input-pump and host speed/pause checks discoverable with their existing contracts. A paused
    host row does not replace the active heaviest-world proof.
  - Existing scene-specific sizes and limits remain in force. The suite exits nonzero for a failed
    workload, a missing required scene, incomplete timing, resource failure or nonzero frame allocation.
  - Reuse the host and existing load implementations. Any small extraction needed for composition
    preserves their standalone tests and behaviour.

- [ ] **`frame-load` draws the sample and all three load shapes together.**
  - Extend the merged sample composition with `sprites-load`, `mesh-load` and `text-load` content:
    100,000 moving sprites from 8 textures; 10,000 changing instances of a 1,000-triangle mesh across
    4 materials; and 20,000 glyphs, 2,000 changing each frame.
  - These workloads coexist in each measured frame; running the three separately and combining their
    statistics is not the proof.
  - Views consume completed published data through the host. Tests show that changed published values
    change the drawing; static fixtures with a running but unused world do not satisfy the item.
  - Preserve the sample's base and data-mod startup variants through the same composition. Record the
    selected variant in each report and exercise both in a focused composition check. Do not recreate
    the sample's four mod-replacement proofs or its per-OS reference checks.
  - On the owner's PC, with the default Windows backend, at least 10,000 measured completed frames
    meet p99 ≤ 6.9 ms, maximum ≤ 13.9 ms, hitch count 0 and exactly 0 managed bytes per frame.

- [ ] **The heaviest tick is real, concurrent and visible in the evidence.**
  - Run accepted full-size `core-load` through the host's loopback session with 8 simulation worker
    threads, using the merged scheduler's actual counting convention. Report both worker count and
    total scheduler participants; the frame thread is never a simulation worker.
  - Take a snapshot of that world every 100 ticks through the existing mechanism, with compression
    and writing off the simulation thread.
  - Make one tick in 100 last at least 50 ms through a synthetic heavy system. It affects no game
    design and is confined to benchmark fixtures.
  - Reports identify completed ticks, heavy ticks and their observed durations, saves requested and
    completed, publication rows and shown ticks, and frame/publication wait counts.
  - The measured window includes heavy ticks and autosaves while frames continue. If 10,000 frames
    finish before those events occur, continue until they do. Do not insert a frame-thread wait to
    make the simulation catch up.
  - Verify completed snapshot output through the existing reader after timing. A refused, failed or
    silently dropped save fails the run.
  - Controlled tests hold a tick open and prove frames and publication reads continue without waiting.
    Simulation progress and correct load counts are required, not inferred from elapsed time.

- [ ] **Loading and refill remain inside the measured proof.**
  - Reuse the existing art-load, mesh-upload and text-refill paths. Show actual resource work occurring
    during measured frames, including a real-font load and at least one full glyph-atlas refill.
  - Keep the existing art workload of 100 pack textures at 1024x1024 and the merged mesh-update shape.
    Generated preparation happens before measurement; actual loading, bounded uploads and refill
    happen during it.
  - Loading never blocks a normal frame. Every measured frame remains within 13.9 ms and allocates
    exactly 0 managed bytes on the frame thread after warm-up.
  - Background loading and snapshot threads may allocate under their existing contracts. An existing
    scenario-wide `MayAllocate` flag, including the text-refill row's, cannot exempt frame-thread bytes.
    Measure and report the frame separately.

- [ ] **Timing and allocation accounting cannot hide work.**
  - Consume completed-frame identifiers in order, once each, and drain the measured tail through the
    merged timing API. Test repeated latest-completion reports, several completions between polls,
    warm-up boundaries and the final outstanding frames.
  - Every measured submission has its timing and shown-tick association retained until completion.
    No zero initial interval, duplicate completion or dropped slow tail frame enters a passing result.
  - Report CPU frame-start-to-submit time separately from GPU-inclusive completion intervals. Include
    host-side preparation before `IRenderer.BeginFrame`; `FrameReport.CpuTimeToSubmit` alone need not
    cover the complete host frame.
  - Preserve honest fence-observation semantics and the Direct3D 12 fix's attribution contract.
    Observer scheduling delay is reported, not subtracted merely to pass.
  - Small fast tests use `Allocation.Measure` for the warmed frame path. Full-size runs measure that
    same path, including input, view access, layout, submission, counters and capture bookkeeping.
    Reporting and serialization happen outside it.
  - A controlled per-frame allocation and a controlled omitted completion each make a committed test fail.

- [ ] **Frame hitch capture explains an over-budget frame.**
  - In a dev build, an over-budget completed frame writes its associated profiler zones into the report,
    using the existing profiler rather than a second tracing system.
  - Preserve bounded records until the corresponding GPU completion is known. Capture includes frame
    identity, shown tick, threshold and duration, CPU zones with their timing and nesting, and available
    submission/completion evidence. Do not present CPU zones as a GPU execution profile.
  - Memory is bounded and preallocated. JSON encoding and file writing run outside the frame path.
    Capacity exhaustion counts omitted captures or zones explicitly; it never hides the total hitch count.
  - Controlled-clock or controlled-delay tests show a below-threshold frame is absent, an over-threshold
    frame has its own zones, delayed completion does not attach the next frame's zones, and overflow is
    reported. A forced-hitch demonstration is separate from the passing acceptance run.
  - Capture bookkeeping allocates 0 bytes per warmed frame, including when a hitch is retained.

- [ ] **Owner-PC baselines enforce the epic's presentation regression rule.**
  - Record first baselines for new scenes through the existing recording mechanism, with machine,
    backend, dimensions, workload, queue depth and timing metric identified.
  - Preserve existing baselines. A workload or metric that is not comparable must be named distinctly
    and explained; it cannot overwrite history under an unchanged identity.
  - For the presentation acceptance run, fail when median exceeds baseline by 10% or p99 by 25%.
    Absolute scene budgets and zero allocation still fail independently.
  - Existing `ScenarioJudgement` currently reports stored-baseline differences without failing them.
    Implement this goal's explicit presentation policy narrowly; do not change unrelated headless or
    `--against` semantics.
  - Tests cover equality at each boundary, a value above it, missing or incompatible baselines and
    regression failure reflected in JSON and exit status.
  - A baseline is never automatically refreshed after failure. Record unsuccessful runs as evidence.

- [ ] **Nightly CI runs every presentation scene with a separate timing policy.**
  - Add scheduled nightly execution and a manual trigger using the established Windows x64, Linux x64
    and macOS ARM64 rendering arrangements. Keep every-push sample comparisons separate.
  - Every scene completes and allocates exactly 0 managed bytes per warmed frame. Required full-size
    workloads and the combined simulation are retained; bounded process timeouts catch hangs.
  - Judge CPU frame-start-to-submit statistics against that runner configuration's own persisted
    baselines, with a stated looser regression allowance supported by repeated measurements.
    Record the exact allowance and evidence before enabling the gate.
  - Report GPU-inclusive and available GPU timings, with their measurement method, but do not judge
    hosted software rendering against the owner's GPU budgets.
  - Baselines are separated by scenario, metric and relevant runner/backend configuration. Missing
    compatible history is explicit; initialization is a recorded first-baseline operation, not an
    automatic passing refresh. Ordinary runs cannot replace a failing baseline.
  - Upload machine-readable measurements, baseline comparisons, workload counts and available hitch
    diagnostics even after failure. A synthetic CPU regression and frame allocation prove the nightly
    judgement fails; inflated reported GPU time alone does not.
  - Graphics work runs on the starting thread where required. No platform or scene silently skips.

- [ ] **A presentation mod supplies its own benchmark.**
  - `testmods/TestMod.Presentation` declares a scene through the same public benchmark contract used by
    the engine, drawing through public presentation APIs and consuming its published data.
  - A caller hands the mod's registration in-process. The report lists its namespaced scene, measurements,
    drawing information and its own baseline; engine implementation files never name the test mod.
  - Tests prove registration, execution, rendered contribution and baseline separation. No mod discovery,
    callback framework or mod-specific benchmark runner is introduced.

- [ ] **Gates and handoff are complete.**
  - Owner-PC acceptance runs in Release in a quiet window, without `SDL_GPU_DRIVER` or a constructor or
    command override selecting a backend. Reports confirm Direct3D 12. A Vulkan pass is comparison
    evidence only.
  - `pwsh scripts/check.ps1 -Full` is green here and in unchanged `../tradegame-game` built against this
    worktree. Existing three-OS rendering, NativeAOT, hash comparison and multi-peer checks remain green.
  - Preserve `m4-sample-ci`'s base/modded references, artifacts and native sample execution when present.
    This goal neither replaces nor claims that child's acceptance.
  - The summary gives exact commands, complete scene inventory, machine conditions, all acceptance
    numbers, baseline identities, nightly allowance and run links, forced-hitch evidence and full-gate
    time before and after.

## Scope
**In:**
- Presentation acceptance orchestration across the existing drawing suites.
- `frame-load` using the sample, combined load content and published view data.
- Full-size `core-load`, periodic heavy ticks and real autosaves alongside rendering.
- Completion-correlated statistics, full-size frame allocation proof and frame hitch capture.
- First baselines for new benchmark identities and scoped presentation regression enforcement.
- Nightly presentation execution, runner CPU baselines and diagnostic artifacts.
- A public-contract benchmark supplied by `TestMod.Presentation`.
- Narrow tests, report additions and reproduction instructions needed for these proofs.

**Out:**
- Rebuilding the renderer, uploads, text, publication, sessions, scheduler or game host.
- The default Direct3D 12 diagnosis and correction owned by `m4-d3d12-frame-budget`.
- Sample projects, content, input demonstrations and multi-peer registration (`m4-sample`).
- Per-OS sample references, image comparator, deliberate sprite-movement CI failure and sample
  NativeAOT publication (`m4-sample-ci`).
- Remote control, live screenshots and `econ serve` rendering (`m4-control-screenshots`).
- A general GPU profiler, tick-hitch rewrite or unrelated performance cleanup.
- Hot reload, live art replacement, mesh import formats, lighting, widgets or mod discovery.
- Game design, creative content and changes to `tradegame-game`.

## Decisions already made
- The default Windows backend is the acceptance backend. `m4-d3d12-frame-budget` lands first.
- GPU completion intervals determine owner-PC frame acceptance; CPU submission alone cannot pass it.
- The sample and existing load scenes are inputs. Their mechanisms and visual proofs are not rebuilt.
- Every world runs through a session. Views read completed publications, never live simulation stores.
- Simulation workers and the frame thread are separate. A slow tick must not stall rendering.
- Frame allocations are exactly zero after warm-up; permitted background allocations remain separate.
- The fixed pass order, public API boundary, resource lifetime rules and starting-thread graphics
  ownership remain intact.
- Existing baselines and budgets are preserved. New identities must describe genuinely different
  workloads or metrics, not conceal regressions.
- Three-OS reference rendering and sample NativeAOT publication remain `m4-sample-ci`'s.
- Native Windows supplies local builds and measurements; Linux and macOS run in CI.
- No new package is expected. Reuse the existing profiler, benchmark machinery and PNG writer.

## Approach
1. After the start dependencies merge, map actual sample, host, completion, benchmark and saving APIs.
   Inventory scenes and existing baselines; record the acceptance composition and metric identities.
2. Prove completion accounting and complete CPU-frame measurement with controlled clocks and small
   workloads before full-size measurement.
3. Compose the accepted world, session, eight-worker load, heavy ticks and autosaves through the host.
   Prove concurrency, publication use and completed saves.
4. Compose `frame-load` from the sample and existing load shapes. Add the other drawn scenes to the
   same acceptance harness and prove frame allocation separately from background work.
5. Add bounded frame hitch retention and off-frame reporting on the existing profiler. Demonstrate a
   forced hitch without changing the passing benchmark workload.
6. Add the presentation-mod scene and scoped regression policy. Record new baselines in an exclusive
   window, then run the complete owner-PC acceptance on default Direct3D 12.
7. Measure runner CPU variation, choose and record the looser nightly allowance, wire the nightly jobs
   and prove their failure policy. Finish the gates and handoff.

Research real trade-offs before choosing them: completion-history retention, hitch-buffer bounds,
composition reuse and runner-baseline persistence. Compare viable options against honest timing,
allocation, AOT, existing infrastructure and reversal cost. Record sources actually opened and
experiments in progress.md.

Rejected: summing separate scene timings; measuring CPU submission as full frame time; using Vulkan to
satisfy default-Windows acceptance; sleeping on the frame thread for simulation progress; writing hitch
JSON in a frame; refreshing baselines until green; judging software GPU throughput by owner-PC limits.

## Performance
Release, offscreen at 2560x1440, on the owner's PC unless the row says otherwise. Frame time includes the
GPU and the interval between frames. Preserve stricter limits in the merged scene definitions.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `frame-load`, combined content and published views with the heaviest tick | p99 ≤ 6.9 ms; maximum ≤ 13.9 ms; 0 hitches over at least 10,000 measured frames | Epic child 11; design frame targets |
| Every drawn presentation acceptance scene under the same simulation load | At least 10,000 measured frames; p99 ≤ 6.9 ms; maximum ≤ 13.9 ms; 0 hitches; existing scene-specific limits retained | Epic acceptance and Performance |
| Sprite / mesh / text load medians | Existing limits unchanged; epic targets are 3 / 3 / 2 ms | Epic scene rows; merged contracts |
| Resource loading, mesh updates, font loading and forced atlas refill | No frame over 13.9 ms; frame waits on loading 0 times | Epic loading acceptance |
| Every warmed frame path, including capture bookkeeping | Exactly 0 managed bytes per frame | Epic allocation rule |
| Owner-PC presentation regression | Fail above baseline median × 1.10 or p99 × 1.25 | Epic child 11 regression row |
| Nightly, every presentation scene | Completes; 0 frame bytes; CPU frame time judged against compatible runner baselines with an evidenced looser allowance | Epic nightly row |
| Nightly GPU and full frame time | Reported, not judged against owner-PC GPU budgets | Epic software-driver rule |

**Heaviest tick:** accepted full-size `core-load`, 8 simulation workers, a snapshot every 100 ticks written
in the background, and one tick in 100 made at least 50 ms long. Run length must include those events in
the measured window, even if that requires more than 10,000 frames. Report the host rate and worker
counting convention rather than silently inheriting the host benchmark's earlier two-worker setup.

Scene shape and frame count are provisional within the epic's rule; budgets may be tightened from
evidence, never loosened. A miss is not repaired by reducing counts, omitting loading or increasing warm-up
to discard it. Retain every measured completion.

The owner shares the GPU with agents. A busy-PC pass stands; a miss is repeated in a quieter window before
it counts. Final 144 fps acceptance requires a quiet window. Keep full-size runs deliberate and coordinate
exclusive baseline recording across epics. Fast GPU checks use small targets within the existing
one-second limit; long runs belong in slow checks or `econ bench`. Record full-gate time before and after.

## Moddability
A presentation assembly supplies a namespaced benchmark through the public `BenchmarkScenario` contract
and explicit in-process registration. It uses the same host, rendering, publication, measurement and
baseline paths as engine scenes. `TestMod.Presentation` proves this without an engine reference to the
test mod.

The sample data mod remains a startup content variant through normal pack ordering. Reuse its texture,
material and font replacements and rebound-key demonstration; their detailed correctness and per-OS
references belong to the sample children. Benchmark reports identify the variant so unlike workloads
cannot share an ambiguous baseline.

Engine numbers callers already supply, including queue depth, resource budgets and publication capacity,
remain caller-owned. No new mod hooks, discovery system or creative configuration is added.

## Visibility
- `econ bench --json` reports median, p99, maximum, hitch count and exact frame allocation per scene.
- Reports identify dimensions, variant, backend/GPU, build, queue depth, worker count, warm-up and
  measured counts, baseline identity and the timing policy being judged.
- Frame evidence retains pass order, draw calls, sprites, mesh instances, glyphs, resource progress,
  submitted/completed identity and the publication tick each measured frame showed.
- Simulation evidence records heavy ticks, their durations, autosaves and publication wait counts.
- Dev hitch reports contain the corresponding frame's profiler zones and explicit overflow counts.
- CPU frame statistics remain distinct from GPU-inclusive completion intervals; unavailable separate
  GPU execution timing is labelled unavailable rather than inferred from CPU time.
- Nightly artifacts retain measurements, comparison reasons and available diagnostics after failure.
- Existing `--pictures` output can save representative final frames. Open them and record what they
  demonstrate; reference comparison and live screenshots remain sibling work.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Minimal composition changes and public registration surface within the existing benchmark contract.
- Acceptance entry point and scene inventory presentation, preserving existing standalone commands.
- Preallocated completion history, sample storage and hitch retention bounds.
- Frame-zone placement, overflow reporting and off-frame serialization.
- Exact warm-up, run extension and controlled test seams within the required measured workloads.
- New baseline identities and provenance; preservation of compatible existing entries.
- Runner-baseline storage and first-recording procedure.
- The exact looser nightly CPU allowance, supported by measurements before activation.
- Narrow CI wiring, artifact names, process timeouts and report additions.

Significant technical trade-offs are researched, decided and logged in questions.md as
`A<n> (<task>, <date>): Owner review:` assumptions, with alternatives, consequences and reversal steps.
An unexpected package follows that rule, must be AGPL-compatible and needs AOT evidence if shipped.
An assumption does not authorize weakening acceptance or increasing an existing budget.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
No showstopper is known at drafting. Park only an actual inability to meet an explicit requirement without
loosening a budget, re-recording an existing baseline, weakening a check, changing an ungranted protected
process file or departing from the approved design. Dependency waits and ordinary technical choices are
not owner questions. No game-design or creative choice is needed.

## Owner files this goal may change
None. CI workflows and narrow helpers under `.github/`, benchmark data for first baselines, declared public
API files, tests, project wiring and legitimate settings may change with a recorded reason under the
workflow's *Settings and test changes are yours* rule.

No edits to `scripts/`, `.claude/`, workflow documentation, existing goal files or other protected process
files are granted. Existing baseline entries are not replaced.

## Risks and unknowns
- **Sample and Direct3D 12 APIs may differ when merged.** Read their actual surfaces; approved goals are
  contracts, not implemented types. Do not build substitutes while waiting.
- **Completion reports can repeat or lag.** Correlation and tail draining must be proved before their
  statistics are trusted.
- **The combined scene can exceed capacity or budget although individual scenes pass.** Size its existing
  caller-owned buffers explicitly, measure early and retain failures. Do not reduce promised work.
- **A fast renderer can outrun the simulation's event schedule.** Require observed heavy ticks and saves
  during measured frames rather than assuming 10,000 frames guarantees them.
- **Snapshot writers can fall behind on shared runners.** Bound storage using the existing mechanisms,
  report refusals and complete saves outside timing without losing their concurrent frame cost.
- **Whole-process allocation counts can confuse permitted loading with frame allocation.** Keep the
  frame's exact count separate, without hiding loader-induced pauses in completion timing.
- **Hitch zones can be overwritten before completion is observed.** Bounded per-frame retention must
  preserve association and disclose lost diagnostics.
- **Hosted runner identities and software drivers can change.** Compatible baseline selection and
  explicit initialization must prevent comparisons against unrelated machines or metrics.
- **Scoped regression enforcement differs from today's informational baseline deltas.** Keep this
  approved presentation policy explicit and leave unrelated benchmark semantics intact.
- **Other lanes can skew measurements or edit shared CI.** Coordinate recording windows and merge
  landed sibling work before changing shared registration and workflows.

## How the owner will check it
1. Run the summary's complete Release acceptance command in a quiet window with no graphics-driver
   override. It exits 0, reports Direct3D 12 and lists every required scene.
2. Read each scene's measured frame count, p99, maximum, hitches and frame bytes, alongside heavy ticks,
   completed saves and publication evidence.
3. Open a saved combined-scene picture and read the separate forced-hitch report with its frame's zones.
4. Read the baseline comparisons: presentation slowdowns beyond the stated limits fail, and existing
   baselines remain intact.
5. Open the linked nightly runs for Windows, Linux and Mac. Every scene completes, frame bytes are zero
   and CPU comparisons use the stated runner baselines; GPU times remain visible as evidence.
6. Confirm the presentation mod's own scene and baseline appear, existing sample CI remains green, and
   both the engine and unchanged sibling game pass their full gates.
7. Read progress.md and questions.md for measurement conditions, failures, technical decisions and
   Owner review assumptions.
