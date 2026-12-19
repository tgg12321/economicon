# Content loads in far less memory

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-18; approved by the owner 2026-12-18
- **Parent:** none
- **Repo:** economicon

## For the owner

**Name:** Content loads in far less memory
**Summary:** Loading edited content uses far less memory, so saving a mod no longer causes a long freeze while the game runs. You keep the same loaded content and error reports, without slower loading.
**You'll get:**

- Less memory used while content loads
- Reload pauses brought back within the normal smoothness limit
- The same content, ordering and precise error reports
- Before-and-after measurements from your PC

## Why

This is a standalone follow-up from `m3-hot-reload`. On 2026-12-18 the owner approved a separate maximum of about 100 ms for `engine:reload-under-load`, with its baseline re-recorded, as a stopgap. Every other scenario keeps the 13.9 ms tick limit. This goal addresses the loader memory that caused the pause.

The hot-reload goal's `questions.md`, Q1, and `progress.md`, T8 decision record, report ten Release passes with worst ticks of 91.30, 6.50, 3.58, 24.39, 16.71, 8.69, 90.44, 5.56, 3.23 and 61.39 ms. Five exceeded 13.9 ms. Instrumented runs attributed the hitch to a garbage-collection suspension during background content loading, hundreds of ticks before the candidate was taken. Changing collector settings did not reliably meet the limit.

Those measurements reported 217 MB allocated by `ContentLoad.Of`, roughly 120–190 MB live during loading, and 51–192 MB promoted at a collection. These are different measurements; the planner must establish the actual peak live memory with profiling.

**Fixture correction:** the 24,500-def fixture loads **9.92 MiB of JSON**, comprising 7.93 MiB of base content and 1.99 MiB of mod content. The earlier notes counted only the mod. `PatchedContentLoad.cs:125` loads both.

## Done when

- [ ] **Profile first.** Measure `ContentLoad.Of` on the reload-under-load fixture before implementation. Record peak live memory, retained objects and roots by stage, total allocated bytes, promoted bytes and collection pauses separately. State the measurement boundaries and distinguish loader memory from the running world's existing memory.
- [ ] **Cut peak live memory.** The planner sets and records a numeric target from the profile, aiming for about 30 MB. Implementation meets that target on the same fixture and measurement method. Record the actual before-and-after peak, rather than presenting the aim or estimated savings as a result.
- [ ] **Restore the normal tick limit.** Across ten consecutive Release passes on the owner's PC, `engine:reload-under-load` has a maximum below 13.9 ms in every pass. Remove its separate approximately 100 ms allowance and re-record that scenario's baseline. Preserve its existing save-to-use and boundary-swap limits.
- [ ] **If the tick limit still cannot be reached.** After the memory cut, record all ten passes and the remaining pause evidence. Keep the existing allowance and log the remaining miss as an **Owner review** assumption, with the measurements and proposed next step. Continue independent work and bring the result to review rather than parking the goal. Do not claim the 13.9 ms criterion was met.
- [ ] **Loading stays at least as fast.** `content-read` and `patched-content-load` are not slower in comparable before-and-after Release measurements on the owner's PC, and remain within their existing budgets.
- [ ] **Results stay identical.** Load determinism, error places including pack/file/line/column, and def slot order remain byte-identical. Existing provenance, position, operation, parent, reference, resolving-fuzz and canonical round-trip tests pass unchanged; expected outputs are not rewritten to accept changed behavior.
- [ ] **Gates and evidence.** Required repository checks and CI are green. The summary records the profiling method, target, actual memory reduction, loading comparisons, ten reload passes, baseline change or retained allowance, and full-check time before and after.

## Scope

**In:**

- Profiling and reducing peak live memory inside `ContentLoad.Of`.
- Shortening the lifetime of parser tables and intermediate representations.
- Compact data layouts, indexed metadata and bounded parsing or binding batches where profiling supports them.
- Preserving immutable inputs, operation and inheritance semantics, source positions, stage gates and slot ordering.
- Measuring the existing content and reload benchmarks.
- Removing the reload-specific allowance and re-recording its baseline when the ten-pass proof succeeds.

**Out:**

- New content features, file formats or game-design content.
- Changes to reload acceptance rules, watcher behavior, replay or world swapping.
- Process-wide collector tuning as a substitute for reducing loader memory.
- Moving collections outside the measured window to hide a pause.
- Weaker checks, changed expected results or unrelated refactors.
- Changes to a game repository.

## Decisions already made

- **The allowance is temporary.** The owner's 2026-12-18 answer to hot-reload Q1 permits approximately 100 ms for this scenario while the loader memory fix is separate work.
- **This goal restores 13.9 ms if the evidence supports it.** Removing that allowance and re-recording this scenario's baseline are authorized here after ten successful Release passes.
- **A remaining miss goes to Owner review.** Keep the allowance, report the measurements and record the unresolved trade-off instead of parking.
- **About 30 MB is an aim.** The planner sets the acceptance target from profiling and records the actual result.
- **Profiling runs natively on Windows, without containers.**
- **Existing observable content behavior stays identical.**
- **No new package or process-file change is approved by this goal.**

## Approach

1. **Establish comparable measurements.** Profile the existing fixture on the owner's PC in Release. Record commands, runtime settings, fixture size, units and measurement boundaries; capture the existing content benchmarks before changes.
2. **Confirm the retained sources.** Use heap roots and stage lifetimes to test the read-only investigation's ranking. Set the peak live-memory target and choose changes based on measured contributions.
3. **Reduce overlap and retention.** Implement the smallest supported changes, proving preserved behavior as each representation changes. Re-measure early.
4. **Verify compatibility and speed.** Run the unchanged content tests and compare `content-read` and `patched-content-load`.
5. **Prove reload behavior.** Run ten consecutive Release passes without profiling instrumentation. Restore the normal maximum and baseline on success; otherwise retain the allowance and document an Owner review assumption.
6. **Finish the gates and report.** Record reproducible commands, measurements, decisions and limitations.

The investigation at `C:\Users\Trenton\AppData\Local\Temp\econ-watch\codex\loadmem.out` suggests three candidates, without requiring any of them:

- Index immutable source bytes and entry positions, then parse, resolve and bind bounded def batches with only active inheritance dependencies cached.
- Use one compact entry table with integer indexes instead of copying large checked structs through collections; release consumed intermediates.
- Compact provenance using source-file/path IDs and exact line/column values while preserving existing API views.

Their estimated savings overlap and are unprofiled hypotheses.

## Performance

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `ContentLoad.Of` on the reload fixture: 24,500 defs, 9.92 MiB JSON | Peak live memory at or below the planner's profiled target; aim about 30 MB; record actual | Hot-reload follow-up and this goal; target confirmed by profiling |
| `engine:reload-under-load` | Maximum below 13.9 ms in each of ten consecutive Release passes | Existing engine tick limit; removes the temporary approximately 100 ms allowance |
| Reload save-to-use and boundary swap | Existing limits: 2 s and 100 µs | Hot-reload acceptance limits |
| `content-read` | No slower than the comparable pre-change measurement; existing budgets hold | This goal's regression constraint |
| `patched-content-load` | No slower than the comparable pre-change measurement; existing budgets hold | This goal's regression constraint |

Measure on the owner's PC in Release. Keep fixture, runtime configuration and measurement method comparable. Record units explicitly. Separate allocated bytes, live bytes, promoted bytes, process memory and pause duration; none substitutes for another.

Use profiling runs to explain memory and uninstrumented runs for timing acceptance. Record all ten final reload maxima. Measurements affected by competing load must be repeated under comparable conditions.

Only the `engine:reload-under-load` baseline may be re-recorded under this goal's stated authorization. If the memory cut does not bring all ten maxima below 13.9 ms, retain the allowance and bring the evidence to Owner review.

## Moddability

Base packs and mods retain the same loading path. Patches, replacements, inheritance and references produce the same results in the same order. Batching must not reread mutable files during a load or let an editor save produce a mixture of old and new input.

The existing patched-content fixture and unchanged operation, parent and reference tests provide the proof. No new mod feature is introduced.

## Visibility

Preserve exact error places, including pack, file, line and column, along with existing error ordering and stage gates. Compact internal provenance must continue to expose the same values.

Record profiling evidence and benchmark results in `progress.md`, with reproducible commands and a concise comparison in `summary.md`. No new user-facing command is required.

## Agents decide / owner decides

**Agents decide (record the choice in progress.md):**

- data layout and intermediate lifetimes;
- batching and inheritance-dependency handling;
- which candidate changes to implement, based on profiling;
- the profiling tool, running natively on Windows without containers;
- the numeric peak live-memory target, based on profiling and aiming for about 30 MB;
- internal names, file layout and task split.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**

- loosening a budget beyond what this goal states;
- adding a package;
- process-file changes;
- weakening a check.

## Owner files this goal may change

Expected changes for review, subject to the repository's protected-path rules:

- `benchmarks/baselines.jsonl`: re-record only `engine:reload-under-load` after the ten-pass proof succeeds.

Existing provenance, position, operation, parent, fuzz and canonical round-trip expectations remain unchanged. Any public API change must be justified by the chosen implementation while preserving observable behavior. Process-file changes remain an owner decision.

## Dependencies and blocked work

- **Follow-up source:** `m3-hot-reload`, especially Q1 and its owner answer, and the T8 decision record.
- **Required measurement path:** the existing reload-under-load fixture and its background `ContentLoad.Of` call must be available in the working branch before final acceptance.
- **Parent:** none; this is a standalone goal.
- **Remaining performance miss:** handled as an Owner review assumption after measurement, rather than a reason to park.

The read-only investigation is planning input, not a prerequisite implementation or proof of savings.

## Risks and unknowns

- **Unverified allocation ranking.** The investigation estimates parser tables/source retention at about 52 MB (`ValueTable.cs:31`, `ContentFile.cs:21`, `DefEntry.cs:28`, `WrittenFields.cs:14`); copied stage structs at 30–45 MB (`DefSet.cs:161–171,217`, `DefOperations.cs:37,203`, `DefParents.cs:61–64`); provenance/reference arrays at 12–20 MB (`DefBinding.cs:80–82,149`, `BoundDef.cs:27–28`); serialized handoffs and merge intermediates at 10–20 MB (`DefBinder.cs:163–172,197`, `MergedFields.cs:67,88`); and final records/indexes at several MB. Paths are relative to `src/Economicon.Content/`. Confirm sizes and roots before selecting work.
- **Separate export path.** `CanonicalContent.Of` is a post-load export, not called by `ContentLoad.Of`; its whole-file strings do not explain the reported load allocation.
- **Inheritance and patch order.** Batching can change replacement order, dependency lifetimes or failure results unless those contracts are preserved.
- **Source fidelity.** Compact metadata and reparsing must preserve exact UTF-16 columns, provenance and error ordering.
- **Memory is not a pause guarantee.** A smaller live set may still leave a tick above 13.9 ms. The ten-pass proof determines whether the allowance can be removed.
- **Speed trade-offs.** Reconstructing fields or resolving dependencies in smaller batches can cost time. Measure both content benchmarks before accepting the design.

## How the owner will check it

1. Read the summary's measured memory reduction, chosen target and actual result.
2. Run the recorded Release commands on the owner's PC: ten reload passes, each with a maximum below 13.9 ms, or a clearly recorded Owner review item explaining the retained allowance.
3. Compare the recorded `content-read` and `patched-content-load` results before and after.
4. Confirm the unchanged content tests and required repository checks are green.
5. Review the reload allowance removal and its re-recorded baseline, or the evidence explaining why both remain.
