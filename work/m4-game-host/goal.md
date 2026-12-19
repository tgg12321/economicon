# The picture never waits for the game: a host owning App, separate frame and sim loops, published views, scheduled speed and pause commands, and next-frame input

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-19, drafted by Codex for the orchestrator; approved by the owner 2026-12-19
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** The picture never waits for the game
**Summary:** You get a running window whose picture stays smooth even when a game step takes longer. Keys and clicks show a response in the next picture, including while paused, and game orders take effect at their scheduled step.
**You'll get:**
- A smooth picture while the game works on a slow step
- Keys and clicks showing a response in the very next picture
- Pause and speed changes without stopping the picture
- Mods showing their own views beside the engine's

## Why
The merged platform, renderer and publication goals supply the pieces but no game host joins them. `App` owns SDL, `EventPump.NextFrame()` reads input, `IRenderer` draws, and `PublicationHandover<T>` passes finished view data between threads. `PlaySession.TryAdvance()` already runs a world through its loopback session. The host must connect these without making the frame wait for a tick or letting presentation read live sim state.

The epic's Breakdown assigns this child the host project, SDL thread research, the frame and sim loops, the sim's worker pool, scheduled speed and pause commands, next-frame input, the 50 ms-tick proof and the tick each frame shows. Design §4.2 requires the frame and sim to run separately; §9 requires next-frame input and zero managed allocations per frame. The sample builds on this host. `m4-control-screenshots` later adds the running host's control server and screenshot calls.

`m4-frame-pacing` is approved but not built. It owns frames in flight, fence rings, per-frame staging and GPU-completion timing. This goal starts after it merges and consumes those surfaces rather than implementing another pacing mechanism.

## Dependencies
- **Start after these goals reach `main`:**
  - `m4-platform-input`: `App`, `Window`, `EventPump`, `InputState`, injected input, `InputBindings` and `ActionCommands`.
  - `m4-render-core`: `IRenderer`, window and offscreen targets, drawing and `FrameReport`.
  - `m4-publication`: publication registration and subscriptions, presentation-owned buffers, previous values and the non-waiting handover.
  - `m4-frame-pacing`: actual frames in flight and GPU-completion reports. This is an explicit additional start dependency in the epic's updated Breakdown, overriding its earlier parallel-lane start.
  - `m1-world-schedule`, `m1-jobs`, `m2-commands-events` and `m2-play-sessions`: world scheduling, `JobScheduler`, commands and the loopback session. These are already available in the checkout used for this draft.
- **Already merged; reuse rather than rebuild:**
  - `m4-text` and `m4-pack-art`: text, background font and art loading, bounded uploads and PNG writing. Their merge also clears `m4-frame-pacing`'s start dependencies.
  - `m3-hot-reload`: the separate `Economicon.HotReload` project and background preparation followed by a scheduled command. This child does not add hot reload to the game host or move its implementation.
- **Real session surface.** Use `Economicon.Session.PlaySession`, built through `PlaySessionBuilder` over `Economicon.Net.LoopbackNetwork`. `src/Economicon.Cli/OnePlayerSession.cs` demonstrates the existing setup but is internal CLI code; the host must not reference the CLI to obtain it.
- **Clearing a wait.** Before a task consumes another child's work, merge `origin/main`. If it is absent, mark the task blocked with “waits on `<child>` reaching main”. That is not an owner question. At orientation, clear waits whose work has landed; the orchestrator updates the goal branch and restarts the autopilot.
- **Health while waiting.** Remaining work waiting on another lane gives Health `slowed`, with a plain `**Now:**` line explaining the wait.
- **Shared surfaces.** Extend the existing architecture test, `econ info` presentation listing, presentation benchmark dispatch and frame report. Read what merged before changing them; do not create parallel versions.

## Done when
A **frame** here is one host frame iteration: pump input, resolve actions, take available completed view data, draw and submit. Its GPU completion can arrive later through the renderer's report. A **tick** is advanced only through the session.

- [ ] **A host project owning the platform lifetime.**
  - `src/Economicon.Host` and its tests are in `Economicon.slnx`, with declared public API files and `IsAotCompatible` in effect. There is no `EconomiconSimTier`; this is presentation code.
  - The host owns the one explicit `App`, its window when windowed, the renderer and its own threads and buffers. No mutable static state of our own is introduced.
  - The dependency direction follows the presentation order established by the merged work: Host may reference Platform, Render, UI and the headless libraries it needs; none references Host.
  - No SDL or adopted-library type appears in the host's public API.
  - The architecture test includes Host among presentation assemblies and proves the headless stack and tier L/A assemblies cannot reference it.
  - `econ info --json` lists `Economicon.Host` with no sim tier and `presentation: true`; a test parses it back. Existing non-rendering verbs still run without loading SDL.

- [ ] **SDL thread rules researched and followed.**
  - Before the loop is built, a decision record compares viable thread arrangements using current official SDL documentation or source, the shipped platform guards and a small experiment where needed.
  - It states which thread creates and disposes `App`, owns the window, pumps events, acquires and presents its swapchain, submits GPU work and runs the sim, on Windows, Linux and macOS.
  - The arrangement respects `App`'s existing creating-thread checks and the OS main-thread requirements; it does not remove a guard to make a test work.
  - Hidden-window checks exercise the chosen arrangement on all three CI systems. A native Windows run opens a visible window, renders, resizes and closes it; progress.md records what the agent saw.

- [ ] **The frame loop hosts views without reading live sim state.**
  - A game supplies views through a public host surface, identified by `NamespacedId`, with the renderer, input and published data they need. No engine file names a test view or mod.
  - Windowed and offscreen runs use the same frame iteration. The offscreen path supports small exact-pixel tests and the full-size host benchmark without requiring the later sample.
  - Each iteration pumps once through `EventPump.NextFrame()`, resolves the existing bindings, submits mapped actions once, takes any newer complete publications and draws.
  - Rendering reads only presentation-owned published buffers. With no new publication it keeps the last complete state; before the first publication it follows a documented empty-state rule.
  - Subscription setup and removal reuse `World.Subscribe`, `World.Unsubscribe`, `Publication<T>` and `PublicationHandover<T>`. A host registration refuses reuse of one publication reader across different IDs or worlds with a clear error.
  - A frame holds each buffer for its documented drawing lifetime and releases it safely, including when a view throws or closes. A host wrapper refuses access through a released lease; it does not change the handover algorithm.
  - Previous/current values remain paired with their published ticks. A view can opt into interpolation using those values; skipped publications, pause and speed changes cannot cause a frame to blend unrelated ticks.
  - Tests cover no publication yet, several frames using one publication, skipped ticks, opening and closing a view, duplicate registration and a drawing failure releasing its leases.

- [ ] **The sim runs on its own threads through the session.**
  - A dedicated sim driver calls `PlaySession.TryAdvance()`; the host never runs a second loop around `World.Advance()`.
  - `JobScheduler` supplies the existing sim worker pool. Its thread count includes the calling sim thread, as its current contract states; the frame thread is never a sim worker.
  - The host passes worker count and relevant capacities in at construction. The decision record measures the chosen worker count beside the frame thread rather than assuming every core is available.
  - Session mutation has a stated thread owner. Input commands cross to it through a bounded, preallocated handoff; the frame never calls a non-thread-safe session concurrently with its sim driver.
  - Tests hold a tick open while several frames pump input, take the latest available view and draw. Neither the frame nor the publication writer waits for the other.
  - When a tick takes longer than its requested wall-clock interval, game time slows. Ticks are not dropped and the frame does not run catch-up work.
  - A session waiting for a turn leaves frames running. Sim faults are surfaced with their cause and tick, without an unobserved background exception.

- [ ] **Game speed and pause are scheduled commands.**
  - Speed means ticks per wall-clock second and belongs to the host; it does not alter the world's fixed tick meaning.
  - Speed and pause requests are commands with a scheduled tick and a recorded application boundary. They never mutate host timing directly from a view or input callback.
  - A decision record states the command path, ordering, admitted speed range, handling of accumulated wall time and the paused resume rule.
  - Resume remains possible while paused without waiting for an ordinary gameplay tick that pause prevents. The rule preserves scheduled command ordering and does not advance gameplay merely to process a frame.
  - Tests with a controllable clock prove normal speed, lower and higher rates, pause, resume, consecutive changes and changes requested while a tick is in progress. Assertions use tick counts and boundaries rather than scheduler timing.
  - Invalid speeds and exhausted command capacity give clear refusals naming the value or limit; they neither block the frame nor silently lose an order.
  - Different host rates and worker counts produce the same world hash trail for the same tick-scheduled gameplay commands. Presentation and host timing state remain outside the world hash.

- [ ] **Input reaches the next picture and then the scheduled sim tick.**
  - Reuse `InjectedInput`, `InputBindings` and `ActionCommands.SubmitWhatWasPressed`; do not rebuild input mapping or introduce game-specific bindings.
  - A generated test view draws a marker directly from that frame's input state. Inject a key press and a mouse click separately: the first frame begun after each is pumped contains its response in the pixels.
  - This holds at every supported speed and while paused, including while the sim is inside a controlled slow tick. Boundary tests inject before and after a pump to prove which frame owns the event.
  - A bound action produces one order on a press and none merely from holding it. The order crosses the host handoff and goes through `PlaySession.Submit`, retaining its player slot, payload and returned target tick.
  - The sim effect is absent before its scheduled tick and appears in the first frame that takes the publication from the tick applying it. The test distinguishes that effect from the immediate presentation marker.
  - The frame report records the input event's pumped frame, response frame and the tick of the publication used, with an explicit value before any tick has been published. Its JSON is parsed back in a test.
  - Exact input/pixel checks run on all three CI systems; the owner's PC also supplies the GPU-completion latency measurement in *Performance*.

- [ ] **A 50 ms tick does not stall the picture.**
  - A host benchmark with a generated test view runs offscreen at 2560x1440 while the session executes a synthetic tick lasting at least 50 ms. It injects input during that tick and also exercises pause and speed changes.
  - GPU-inclusive frames meet *Performance*, and input latency is measured to completion of the particular GPU frame containing the response.
  - A separate controlled test proves frames complete while a tick is deliberately held open. It does not infer independence merely from a timing pass.
  - `Allocation.Measure` proves exactly 0 managed bytes per frame after warm-up on the frame thread: input, command handoff, publication access, drawing and report collection included. A slow sim and paused frames are covered.
  - The benchmark reports frame times, hitch count, frame-thread allocations, input latency and publication wait counts through `econ bench --json`, extending the existing presentation suite.
  - Progress.md records the owner's PC, backend, settings and measured numbers. The summary names the exact benchmark command and any first baseline added; no existing baseline is re-recorded.

- [ ] **A mod's view runs beside the engine's.**
  - `testmods/TestMod.Presentation` supplies a hosted view through the same public API as the engine test view. Reuse its `FloorView` and `TestMod`'s registered publication rather than adding another publication mechanism.
  - A test runs both views together and reads back pixels showing the mod's published data. The mod can register its own action-to-command mapping through the existing public input surface.
  - Closing the mod view releases its subscription without stopping the engine view or the sim. No file under `src/` names either mod.

- [ ] **Orderly shutdown and gates.**
  - Closing the window or requesting shutdown stops the sim driver, joins its workers and releases publication leases and graphics resources in the researched ownership order.
  - Tests cover shutdown while paused, while a tick is in progress and after a view or sim failure. No thread survives host disposal and no GPU resource is freed while still in use; use the renderer's existing disposal guarantees.
  - `pwsh scripts/check.ps1 -Full` is green. It is green in `../tradegame-game` built against this worktree, with no file there changed.
  - CI is green on Windows x64, Linux x64, macOS ARM64, NativeAOT and the hash comparison. The host's exercised path publishes NativeAOT with trim warnings as errors; no reflection-based discovery is added.
  - The summary states the full gate's time before and after.

## Scope
**In:**
- `Economicon.Host`, its declared public API and tests, owning `App` and its lifetime.
- SDL thread research and the frame/sim arrangement on all three systems.
- Windowed and offscreen host iterations, view registration and publication lease lifetime.
- Driving the existing loopback session on its own thread with the existing sim workers.
- Bounded input-to-order handoff and scheduled host speed/pause commands.
- The next-frame input and 50 ms-tick proofs, host report fields and benchmark.
- A hosted mod view, architecture checks, presentation listing and AOT verification.

**Out:**
- Fence rings, frames-in-flight implementation, upload staging and GPU timing machinery (`m4-frame-pacing`).
- Rebuilding window/input, bindings, session transport, publication copying or buffer handover.
- The sample, its content and cross-platform reference images (`m4-sample`, `m4-sample-ci`).
- The combined 10,000-frame heaviest-world benchmark, nightly regression policy and frame hitch capture (`m4-frame-bench`).
- The control server, `--control`, remote pause/step/query and screenshot calls (`m4-control-screenshots`). The host leaves a reusable command and view boundary for that child.
- UI widgets, text entry, gamepad navigation, multiple windows, fullscreen and audio.
- New art, fonts, mechanics, named game actions or other creative content.
- Wiring hot reload into this host, changing its loader, or addressing its memory-cost follow-ups.
- Unrelated follow-ups from merged siblings and changes to `tradegame-game`.

## Decisions already made
- The game host is presentation code, with no sim tier and no hashed presentation state.
- SDL's process-wide state belongs to one explicit `App`; no mutable presentation statics of our own.
- A frame reads completed published view data, never live sim stores, and never waits for the sim.
- Every world runs through a session. The shipped loopback session and command path remain the authority for gameplay orders.
- Input gives immediate presentation feedback; the sim effect follows its scheduled command and publication.
- Speed and pause belong to the host and change through scheduled commands.
- A slow tick slows game time; it does not drop frames or skip sim ticks.
- `m4-publication` already supplies the bounded Publish-phase copy, float conversion boundary, previous values and non-waiting handover.
- Fonts and art already load off the frame thread through the merged UI and renderer paths. The host does not pull that work into a frame.
- `m4-frame-pacing` supplies the renderer's in-flight behavior and GPU completion timing. Consume its actual merged API.
- Fast GPU tests use small targets. Full-size timing runs are brief, in Release on native Windows; Linux and macOS are verified in CI.

## Approach
1. Read the merged APIs and research SDL ownership before choosing threads. Record the arrangement and the host's command and publication lifetimes.
2. Build the smallest host with a generated view, one `App` and the shared windowed/offscreen frame iteration. Prove next-frame presentation input before attaching a world.
3. Attach the existing loopback session and `JobScheduler` on the sim side. Prove frame progress while a controlled tick is held open.
4. Add publication subscriptions and leases, then route existing action commands across the bounded handoff. Prove scheduled effects through pixels.
5. Add host speed and pause commands with clock-controlled tests, including resume while paused and slow-tick behavior.
6. Host the existing mod publication beside the engine view. Add report serialization, benchmark measurements and shutdown/AOT checks.

For a mechanism with a real trade-off, compare at least two viable options against allocation, latency, AOT and the existing ownership rules. Record sources actually opened, experiments and the choice in progress.md. Routine reversible choices need only a short reason.

## Performance
Measured on the owner's PC in Release through `econ bench`, offscreen at 2560x1440 unless stated. Frame time is the interval between consecutive GPU completions, as supplied by the merged renderer. CPU submit time alone cannot satisfy a frame budget.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| Host test view while a session tick lasts at least 50 ms | No frame over 13.9 ms; hitch count 0 | Epic host row; §4.2 and §9 |
| Injected key press or click, every supported speed and paused | Response in the first frame begun after pumping the event | Epic host row; §9 |
| Pumped event to completion of its response frame on the GPU | At most 13.9 ms | Epic host row; provisional latency bound |
| Every warmed-up host frame path | Exactly 0 managed bytes on the frame thread | Epic allocation rule; §9 |
| Publication access | Frame waits for the sim 0 times | §4.2; existing publication contract |

The overall M4 target remains 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms at 1440p. This child proves its host row; the combined heaviest-world run and its 10,000-frame acceptance remain `m4-frame-bench`'s.

Input latency is measured against the response frame's own GPU completion, not the latest timing sample returned by `EndFrame`. Frames in flight and present mode must fit that bound. Their choice here is configuration and evidence, not a rewrite of frame pacing.

Fast tests use controlled synchronization and clocks for ordering and progress; CI has no owner's-PC GPU timing budget. Full-size host runs are slow tier or benchmarks. No new developer-loop limit is introduced.

A pass measured while the owner plays or other lanes run stands; a miss is re-measured on a quieter PC before it counts. One lane at a time records a baseline. Agents may tighten a provisional budget, never loosen it.

## Moddability
A presentation assembly registers a view by ID and receives the same input, drawing and published-data access as engine views. Its sim assembly publishes through the already-shipped registration mechanism; the host does not need to know the module or its stores.

Bindings remain pack data. A mod maps action IDs to commands through `ActionCommands`; the host carries those orders to the session. No engine-defined game actions or mod-specific branches are added.

Worker count, command capacities, publication capacities and renderer settings are supplied by whoever builds the host, so a game can tune them without rewriting the engine. No new mod loader or separate mod-only hooks are built.

Proof: the *Done when* item “A mod's view runs beside the engine's”.

## Visibility
- Frame report JSON includes the host frame number, shown publication tick, input pump and response frames, and response latency associated with its GPU completion.
- Where several views show different publication ticks, report them by view ID rather than claiming one common tick.
- Preserve the renderer's distinction between the submitted frame's counts and the completed frame's timing.
- The host benchmark reports frame median, 99th percentile, maximum, hitches, frame-thread bytes, publication waits, requested/applied speed and pause state, worker count, backend and input latency.
- Structured logs record host start/stop, thread ownership, view registration/removal, command refusal and speed/pause application with its scheduled tick. Reuse existing window and input logging.
- Tests can read back the generated view through existing renderer APIs. PNG inspection uses the shared writer where a saved picture helps verify the result; no new screenshot service is added.
- `econ info --json` lists Host as presentation code with no sim tier.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Public host, view, command and settings types and their names.
- The thread arrangement within SDL's rules, and lifetime ownership within the dependency order.
- The bounded frame-to-sim handoff, capacities and explicit overflow refusal.
- Worker count, supported speed range, clock mechanism and accumulated-time policy.
- The scheduled host-control path and resume rule, preserving the requirements above.
- Publication lease shape, registration checks and interpolation calculation.
- Present mode and frames-in-flight configuration that meet the input bound.
- Report field names and benchmark shape within *Performance*.
- Generated test markers, exception types, internal naming and file layout.

Significant trade-offs are researched, decided and logged in questions.md as `A<n> (<task>, <date>): Owner review:` assumptions, including any costly host-control or ownership choice. An additional package follows the same owner-review assumption rule, with AGPL-compatible licensing and AOT evidence.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
No showstopper is known at drafting. Park only an actual need to loosen a budget or re-record an existing baseline, weaken a check, change an ungranted process file, or depart from an explicit requirement that cannot be met within this goal. Include the evidence and keep independent work moving. A missing dependency on `main` is a lane wait, not an owner question.

## Owner files this goal may change
None. Declared public API files, project/solution wiring, settings, CI and architecture tests are agent changes with a recorded reason under the workflow's *Settings and test changes are yours* rule.

No change to workflow files, scripts, existing goal files or other protected process files is granted.

## Risks and unknowns
- **SDL ownership differs by OS.** A Windows-only arrangement may fail on macOS; research first and exercise the chosen arrangement in all three CI jobs.
- **The renderer API will change before this starts.** `m4-frame-pacing`'s approved goal is a contract, not an implemented surface. Follow what merges, especially completion-frame identity.
- **Session calls are mutable.** A frame calling `Submit` while the sim calls `TryAdvance` is not established as safe. Give session mutation one owner and test the handoff.
- **Pause can prevent its own resume command.** The scheduling record must resolve this explicitly without running gameplay merely to service host controls.
- **Publication buffers have a lifetime.** A reused or released buffer can show another tick's data; the host's view boundary must prevent such access.
- **Views may show different ticks.** Report each accurately; do not introduce a cross-publication synchronization barrier that makes the frame wait.
- **Frames in flight add latency.** A good throughput number does not prove the input bound; measure the event's actual response frame through GPU completion.
- **Background loading can still cause process-wide collection pauses.** Reuse merged loaders and keep their work off the frame thread. The heavy combined proof belongs to the later benchmark child.
- **Shutdown during a slow tick.** Cancellation must respect a tick and its workers rather than abandoning a thread or disposing resources beneath it.
- **The owner's PC is shared.** Keep fast tests small, measure full-size scenes briefly and apply the epic's busy-PC rule without hiding a miss.
- **Context size.** Plan SDL research, frame ownership, sim handoff, pause scheduling and latency measurement as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green; the summary records the sibling game's unchanged gate too.
2. Run the visible host check named in the summary: a window draws, resizes and closes while its game runs separately.
3. Run the exact Release `econ bench` command named in the summary: the host scene meets its slow-tick and input bounds, with zero frame-thread bytes and publication waits.
4. Read the report: input's pumped and drawn frames, the tick each view showed and the GPU completion belonging to the response.
5. Read progress.md and questions.md for the SDL arrangement, worker measurements and owner-review assumptions.
6. GitHub Actions on the goal branch: all three OS jobs, NativeAOT and the hash comparison green.
