# Report a moment: one rebindable key saves the picture, recent logs, game state and your note for an agent

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by Codex for the orchestrator; approved by the owner 2026-12-21
- **Repo:** economicon

## For the owner
**Name:** Report a moment
**Summary:** While playing any game on the engine, you press one key and type a short note. You get a report with the picture, recent logs and saved game state that an agent can find and read, without stuttering the game.
**You'll get:**
- One key collects the moment and your note into a report
- Agents can find reports and inspect the saved game state
- You and mods can change the key through the usual bindings
- Taking a report keeps the picture smooth

## Why
The owner requested this standalone engine feature on 2026-12-21. It follows the completed `m4-platform-2d` epic; it is not another child of that epic.

A picture alone does not explain a failure. An agent also needs recent diagnostics, restorable state, the versions and content that produced it, and the owner's description. These belong in one portable report with machine-readable discovery.

The engine already has bindings, live screenshots, background PNG writing, structured logs and saves. This goal joins those surfaces and adds the small report and note-entry boundary they lack.

## Dependencies
- **Starts after `m4-platform-2d` finishes and `m4-control-screenshots` reaches `main`.** Reuse the latter's in-process capture request/completion API and shared control server. Do not build another screenshot pipeline or protocol.
- **Merged presentation foundations:** `m4-platform-input` for `InputBindingDef`, `InputBindings` and action IDs; `m4-render-core` for rendering and frame identity; `m4-pack-art` for `PictureWrites`, `PngEncoder` and `PngDecoder`; `m4-text` for font loading, layout and glyph drawing; `m4-publication` for completed presentation data.
- **Game host:** follow the surface merged from `../economicon--m4-game-host/work/m4-game-host/summary.md`. `GameHost` owns starting-thread graphics and input, a separate session-driven simulation thread and frame-scoped publication leases. Reports must preserve those ownership rules.
- **Persistence:** reuse `m2-snapshots`' tick-boundary copies, `m2-saves`' world/session save and load, and `m3-save-pack-changes`' pack metadata, fingerprints and content remapping.
- **Logs:** extend the existing `JsonLinesLog` path narrowly to retain a bounded recent history. It already writes whole JSON lines through a background writer; flushing or waiting on that writer must not become a frame operation.
- At orientation, read the merged APIs and summaries. Dependency waits are recorded as waits, not owner questions. Do not duplicate work already supplied by these goals.

## Done when
- [ ] **One ordinary bound action starts a report in a hosted game.**
  - Register a namespaced report action through the existing binding system. One press starts one request; holding the key does not repeat it.
  - Provide reusable engine/host integration, with no sample-specific IDs, assets or game logic inside engine code. Games supply their normal session, logging and content context through public APIs.
  - Capture the selected current window picture before the note interface obscures it. Opening note entry does not defer selection until the owner finishes typing.
  - The owner can type, edit, submit or cancel a bounded Unicode note. Route text through platform text-input events, extending that surface narrowly if missing; do not derive typed text from physical binding keys.
  - While entering the note, typing and submit/cancel controls do not also issue gameplay actions. Ordinary input routing resumes afterward. Record focus-loss and repeated-request behaviour.
  - Show completion or a clear failure with the report's location. Cancellation releases retained resources and does not publish a completed report.

- [ ] **Each completed report contains the evidence for its moment.**
  - A PNG of the actual selected window frame, using `m4-control-screenshots`' capture contract.
  - Recent complete `JsonLinesLog` records from before the request, including available world/session and host diagnostics. Define bounded retention and record the retained range, truncation and known dropped-line counts.
  - A save through the existing persistence path, including world stores, tick, seed, queued commands and session state. Mod-registered stores travel through their existing save contracts.
  - The submitted note, preserved exactly within the documented input limit.
  - A versioned JSON manifest naming the report, game/run, engine and module versions, ordered packs and content fingerprints, artifacts and their relative paths, capture identities and outcomes.
  - Record screenshot frame identity and shown publication tick or ticks separately from the save's tick. Never label a newer save as the exact state drawn in an older picture. Record relevant registered views and presentation context needed to explain the difference.
  - Capture state at a safe simulation boundary without reading live stores from the frame thread. Retain stable copied data until background consumers finish.
  - With matching modules and content, tests restore the report's save, compare its state hash and continue it against the source session under the same subsequent commands. Document any presentation-only state that is not restored.
  - Reports identify required external modules/content and how to supply them; they do not silently claim to include those files.

- [ ] **Reports are portable and completion is unambiguous.**
  - A report is a self-contained directory bundle whose evidence paths remain usable after copying it elsewhere. No artifact depends on a temporary absolute path.
  - Publish completion only after every required artifact and the manifest are closed and readable. Pending or failed attempts cannot appear as successful reports.
  - Bound note length, recent-log bytes, outstanding requests and retained capture storage. Refuse excess work clearly without blocking drawing or overwriting another request.
  - Controlled tests cover disk failure, a failed capture, cancellation, shutdown and repeated requests. Resources are released and a later request can succeed.
  - Control credentials and per-run authentication tokens never enter the bundle.

- [ ] **Agents find, list and read reports through `econ` as JSON.**
  - Add a small documented report command family, with discoverable help and source-generated, AOT-compatible JSON.
  - Agents can discover the normal report location, select an explicit report root, list completed reports and read one by ID or bundle path.
  - Listing provides stable IDs, creation time, game/run identity, note preview and capture ticks, with bounded paging. Reading returns the manifest, full note and bounded recent-log records as JSON, plus artifact paths.
  - Return PNG and save paths rather than inline binary data. Existing state inspection reads the report's save through its established path; demonstrate the exact commands.
  - Listing and reading work after the game exits, without starting graphics or requiring a live control connection.
  - If a live report operation is exposed, extend the shared control server and existing discovery/authentication. The hotkey uses the in-process API without needing a socket client.
  - Process tests parse stdout as JSON and exercise an empty root, multiple reports, paging, a moved bundle, an unknown ID and a malformed or incomplete bundle. Errors follow existing CLI conventions.

- [ ] **The feature works through mods and across games.**
  - A data mod replaces the report binding using ordinary pack ordering. The replacement starts a report and the old key no longer does.
  - `TestMod.Presentation` invokes the same public report surface; its rendered contribution appears in decoded screenshot pixels.
  - A mod's state and diagnostics appear in the save and logs. Restoring with the required mod succeeds; missing dependencies use existing clear persistence refusals.
  - Prove integration with two independently configured hosted worlds through public APIs, without naming either inside engine implementation.
  - Demonstrate the complete hotkey, note, bundle and CLI flow in the existing visible sample, including its modded variant.

- [ ] **Capture stays off the frame's critical path.**
  - Graphics recording stays on the starting thread. GPU waiting, PNG encoding, save compression, JSON serialization and file I/O run off the frame thread.
  - Reuse the asynchronous screenshot boundary; do not call blocking `ReadPixels` or `PictureWrites.Save` from a running frame.
  - Controlled tests hold capture completion, state-copy completion and output writing separately. Frames continue while each is held, and evidence remains associated with its original request.
  - The warmed idle report path allocates exactly 0 managed bytes per frame. Log retention is bounded and introduces no managed allocation on the existing warmed logging path.
  - Measure the full active flow under *Performance*, including note entry, background work and final publication.

- [ ] **Gates and handoff.**
  - The engine full gate, existing three-OS CI and NativeAOT checks are green. `../tradegame-game` builds and passes its full gate against this engine with no files there changed.
  - Exercise report creation and CLI reading on Windows, Linux and macOS through existing starting-thread graphics test infrastructure. Decode the PNG and inspect save contents; file existence alone is insufficient.
  - The summary includes exact startup, binding, report-list/read, state-inspection and restore commands; bundle layout; sample artifacts; measurements; run links; assumptions; and full-gate time before and after.

## Scope
**In:**
- Reusable host report coordination and one ordinary rebindable action.
- Minimal note entry using existing text drawing and platform input.
- Bounded recent-log retention, existing save capture and current-frame screenshot capture.
- Portable bundles, manifests and offline JSON discovery/list/read through `econ`.
- Public-API mod proofs, cross-game integration evidence and performance checks.

**Out:**
- Uploading, issue filing, agent messaging or a report submission service.
- A general widget toolkit, editor, mod loader or game-specific reporting logic.
- New screenshot, save, replay, logging or control protocols.
- Automatic reproduction of arbitrary presentation history or packaging game binaries/content.
- General crash recovery, hitch recording, hot reload or unrelated cleanup.
- Game-design and creative content.

## Decisions already made
- This is a standalone post-epic engine goal.
- The request selects evidence before the owner types the note.
- Use existing action bindings and normal pack overrides.
- Use existing asynchronous capture, persistence and structured logging.
- Presentation consumes completed publications; simulation state is copied at a safe boundary.
- Save and screenshot identities are explicit even when their ticks differ.
- Reports stay local and portable; agents consume them through JSON.
- The owner chooses the default key and note-box appearance.

## Approach
1. Map the merged host, capture, save, logging and CLI surfaces; record the smallest integration boundary.
2. Park the two owner choices and proceed with the placeholders below.
3. Prove bounded request ownership and capture/state association with controlled completion tests.
4. Assemble portable bundles and offline JSON commands.
5. Add minimal note entry, binding overrides and public-API integration proofs.
6. Inspect a complete base and modded report, measure active capture and finish the gates.

Research substantial trade-offs before choosing them. Record sources actually opened, experiments and decisions in progress.md. Routine reversible choices need a short reason.

## Performance
Measure Release on the owner's PC with the post-epic default backend, a visible 2560x1440 sample and the existing representative snapshot world.

| Scenario | Requirement |
|----------|-------------|
| Warmed idle report path | Exactly 0 managed bytes per frame |
| Report capture, note entry and bundle writing | No frame over 13.9 ms; retain the existing 6.9 ms p99 target |
| Screenshot stage | Preserve the upstream one-second completion bound from accepted capture |
| State copy | Preserve existing snapshot tick/allocation budgets |
| Held background completion | Frames continue without waiting for it |

Record request-to-evidence-ready and submit-to-complete times separately; time spent typing is not processing latency. Report background allocations, retained memory and frame times through final file close. No new whole-bundle latency promise is assumed.

A busy-PC pass stands; repeat a miss in a quieter window before judging it. Record misses and conditions. Do not loosen budgets or re-record existing baselines.

## Moddability
The report action is normal binding data. Games and presentation mods use the same public request API; engine implementation knows no test mod or game by name. Mod state follows existing persistence registration and mod diagnostics follow existing logging.

Report capacities and retention limits are explicit host configuration. This goal adds no separate mod-report framework.

## Visibility
- JSON manifests expose artifact paths, versions, content requirements, frame/tick association and log coverage.
- Report status exposes pending, completed, cancelled and failed outcomes with actionable reasons.
- CLI help documents root discovery, paging, schemas and state-inspection commands.
- Diagnostics identify request, stage, elapsed time and refusal without logging note contents unnecessarily.
- The summary links a complete bundle and records what the agent saw in its picture and restored state.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Library placement, public contracts and minimal host wiring.
- CLI spelling, manifest schema, report IDs and portable directory layout.
- Safe-boundary selection and honest screenshot/save association.
- Bounded log retention, capacities, ownership and cancellation.
- Minimal text-input plumbing and input routing within the owner's presentation choice.
- Test seams and narrow integration with existing CI.

Significant technical trade-offs are decided and logged in questions.md as `A<n> (<task>, <date>): Owner review:` assumptions, with alternatives, consequences and reversal steps. Reuse earlier decisions; no package is expected.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
- Which key should collect a report? Use F12 as a replaceable binding meanwhile.
- How should the note box look? Use a plain text box with submit and cancel controls meanwhile.

These are small owner choices; other work continues with the placeholders. Park any actual inability to meet an explicit requirement without changing an approved constraint, protected process file, check or budget. Dependency waits and ordinary technical choices are not owner questions.

## Owner files this goal may change
None. Declared public API files, project wiring, intended JSON fixtures and narrow test/CI changes are agent changes with a recorded reason under the workflow.

No changes to `scripts/`, `.claude/`, workflow documentation, existing goals or other protected process files are granted. Preserve existing performance baselines.

## Risks and unknowns
- A displayed publication can lag the simulation. Preserve both identities rather than promising an exact visual replay from a later save.
- `JsonLinesLog` can apply backpressure. Recent-history capture must not flush or wait on its writer from a frame.
- Save copies and GPU captures retain sizable buffers. Bound concurrency and prove lifetime through cancellation and shutdown.
- Physical keys are not text input. Extend platform text events narrowly without building a general UI system.
- An agent may lack the original modules or content. Include precise requirements and preserve existing load refusals.
- “Any game” requires a reusable host contract, not assumptions about the sample's composition.

## How the owner will check it
1. Start the documented game, press the report key, type a note and submit.
2. Open the report's picture and confirm it shows the moment before the note box appeared.
3. Ask an agent to list reports, read this one and inspect its saved state through the documented commands.
4. Copy the bundle elsewhere and repeat after closing the game.
5. Rebind the key through a mod and repeat with the mod's picture and state.
6. Read the smooth-frame evidence, cross-platform results and any Owner review assumptions.
