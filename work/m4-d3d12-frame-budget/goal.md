# Default Windows graphics driver meets the frame budget

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by Codex for the orchestrator; approved by the owner 2026-12-21
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Smooth pictures on Windows
**Summary:** Your game keeps within the picture-time limit using Windows' default graphics driver. You get evidence of what caused the pauses and that the fix keeps the other working driver within the same limits.
**You'll get:**
- No picture over the agreed time limit on the default Windows driver
- Keys and clicks still visible in the very next picture
- Measurements showing the cause and the improvement

## Why
The finished `m4-game-host`, not yet on `main` when this goal was drafted, exceeds the 13.9 ms maximum on SDL's default Windows GPU backend, Direct3D 12. Its Vulkan benchmark passes. The owner approved merging the host with Vulkan as its tested driver on 2026-12-21 and added this focused child to the epic's Breakdown by that decision. It must land before `m4-frame-bench`, which must measure the default driver.

The host's `questions.md` assumption A7 and its summary and progress record the evidence. With 128 warm-up and 1,024 measured frames, Direct3D 12 maxima at 10, 20 and 40 ticks per second and paused were 14.6139, 19.0422, 14.2092 and 17.0785 ms. A repeat with no other dotnet, testhost or econ processes initially running reached 16.3697, 16.9699, 19.4224 and 16.1108 ms, with 2–3 hitches per row. Vulkan maxima were 1.6507–2.1283 ms.

There are leads, not a diagnosis. `m4-gpu-spike` found that Direct3D 12 fence waits hold SDL's submit lock. `m4-frame-pacing` introduced a polling watcher whose completion intervals include observer scheduling delay; its one-slot sprite run regressed to 21.52 ms maximum, while two slots reached 4.88 ms. The host deliberately drains each frame to attribute input latency to its own completion. `m4-meshes-materials` also passed Direct3D 12 runs with multiple slots. This goal distinguishes actual GPU delay, submission contention and delayed observation before choosing a fix.

## Dependencies
- **Starts after `m4-game-host` reaches `main`.** Merge `origin/main` before implementation; until then mark dependent work blocked with “waits on `m4-game-host` reaching main”.
- Builds on the merged `m4-gpu-spike`, `m4-frame-pacing` and `m4-meshes-materials`, and the existing renderer and presentation benchmarks.
- **Must reach `main` before `m4-frame-bench`.** That child retains the combined 10,000-frame heaviest-world proof and must run with the default driver.
- Does not wait on or build `m4-sample`.

## Done when
- [ ] **The miss is reproduced and explained.** Record the default-selected backend, SDL version, GPU and driver version, build, workload and process conditions. Reproduce the host rows without `SDL_GPU_DRIVER` or a programmatic driver override. Profile the missed frames and compare focused experiments against Vulkan. The decision record links SDL source or official documentation actually opened and identifies where the delay occurs, with measurements that support the conclusion.
- [ ] **The engine cause is fixed.** Make the smallest change supported by that evidence in the platform, renderer or host path. Preserve correct pixels, resource lifetimes, SDL thread rules, zero managed allocations after warm-up and asynchronous ordinary host frames. Add a focused regression check that fails without the fix.
- [ ] **Timing remains honest.** Frame statistics include GPU completion, not CPU submission alone. Input latency belongs to the particular frame containing the response. Preserve the host's one-frame attribution proof; changing its queue depth requires an equally strong correlation proof. No missed frames are discarded, averaged away or moved into warm-up to obtain a pass.
- [ ] **Default Direct3D 12 passes.** On the owner's PC, Release, 2560x1440 offscreen, all four existing host rows pass with at least 128 warm-up and 1,024 measured frames each. A held simulation tick lasts at least 50 ms for running rows. Every existing drawn presentation benchmark row also passes its current workload, budgets and run length, with at least 1,000 measured frames. All report zero hitches and zero managed bytes per warmed frame. No environment, command or constructor override selects the backend; the reports confirm Direct3D 12.
- [ ] **Vulkan keeps passing.** Repeat the same host and drawn presentation rows with Vulkan explicitly selected for comparison, at the same budgets. Keep the pixel and next-frame input checks green at every host speed and while paused.
- [ ] **An external cause has a decision record.** If evidence places the cause in SDL or the graphics driver, provide a minimal reproducer, relevant source findings and measured alternatives. A significant workaround or dependency trade-off is decided and logged in `questions.md` as an **Owner review** assumption, with alternatives, consequences and reversal steps. External attribution alone does not satisfy the timing acceptance; only the owner may loosen a budget.
- [ ] **Gates and handoff.** `pwsh scripts/check.ps1 -Full` is green here and in unchanged `../tradegame-game` built against this worktree. Existing three-OS rendering and NativeAOT CI checks remain green. `summary.md` gives exact commands, before/after numbers, selected backends, assumptions and full-gate time before/after, and tells `m4-frame-bench` to measure the default driver.

## Scope
**In:**
- Focused profiling, SDL source/documentation research and small experiments.
- The engine fix and regression checks needed for the Direct3D 12 misses.
- Existing host and presentation benchmark verification on Direct3D 12 and Vulkan.

**Out:**
- `m4-frame-bench`'s combined 10,000-frame heaviest-world run, hitch-capture product work, nightly jobs and regression framework.
- `m4-sample`, new scenes, game content or creative decisions.
- A general renderer redesign or unrelated performance cleanup.

## Decisions already made
- The owner approved this new child on 2026-12-21.
- `m4-game-host` may merge with Vulkan as its tested driver; this goal resolves the default Direct3D 12 misses before `m4-frame-bench`.
- SDL_gpu remains the rendering backend. Vulkan passing does not establish Direct3D 12 acceptance.
- The engine's ordinary default remains two frames in flight. Existing benchmark-specific queue depths are evidence to investigate, not permission to weaken input attribution.

## Approach
1. Reproduce the default-driver host misses and capture where time is spent.
2. Compare at least two plausible remedies using small experiments. Vary queue depth, fence observation or submission behaviour only where the evidence points.
3. Implement the smallest supported engine fix and its regression proof.
4. Run the existing host and presentation rows on both drivers, then the gates. Keep investigation and measurements in `progress.md`.

## Performance
Use the epic's definition: frame time is the interval between consecutive GPU completions. Fence-observer scheduling delay must be investigated and reported; CPU-only timing cannot replace the acceptance measure.

| Workload | Budget |
|---|---|
| Host at 10, 20 and 40 ticks per second and paused | Maximum ≤ 13.9 ms; zero hitches |
| Host input | Response in the first frame begun after the event; pump to that frame's GPU completion ≤ 13.9 ms |
| Existing drawn presentation rows | Their existing scene sizes, median, p99 and maximum limits, unchanged |
| Every warmed frame path | Exactly 0 managed bytes |

The epic's scene budgets include median ≤ 3 ms for sprites and meshes, median ≤ 2 ms for text, p99 ≤ 6.9 ms and maximum ≤ 13.9 ms. Loading, upload and refill rows retain their existing limits.

Record all comparison runs, including failures. A pass on a busy PC stands; a miss is repeated once the PC is quieter before it counts. Only one lane records baselines at a time. No existing baseline is re-recorded without the owner. Full-size runs remain slow checks; fast GPU tests stay within the existing one-second limit.

## Moddability
The fix applies through the same public host and renderer APIs used by games and presentation mods. Existing `TestMod.Presentation` checks remain green. No new mod hooks or configuration surface is required.

## Visibility
- Preserve benchmark JSON frame statistics, hitch and allocation counts, and input-response submission/completion identifiers.
- Record the actual backend, device, SDL and graphics-driver versions alongside timing evidence.
- Keep profiles and experiment commands reproducible, with artifact paths in `progress.md`.
- Reuse existing reports and profiler zones; broader hitch capture belongs to `m4-frame-bench`.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Profiling method, bounded experiments and implementation details.
- The smallest engine correction supported by measurements.
- Queue and fence-observation details within the timing, input and lifetime contracts.
- Focused regression coverage and temporary diagnostics.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
- Loosening any budget or re-recording an existing baseline.
- Significant SDL or driver workarounds, dependency changes, or changes to the default backend.
- Any departure from the design or weakening of rendering, input, allocation or cross-platform checks.
- Any owner-controlled file not granted below.

An Owner review assumption records a significant technical trade-off; it does not authorize a budget increase.

## Owner files this goal may change
None granted. Any required owner-controlled dependency or tooling change follows *Owner decides*.

Declared public API files, settings, CI and tests may change with a reason under the workflow's existing rules, within this goal's scope.

## Risks and unknowns
- The reported spike may include watcher scheduling delay, GPU execution or SDL lock contention; current evidence does not distinguish them.
- More frames in flight may improve throughput while adding input latency. A queue-depth change must prove both.
- A driver-specific remedy may regress Vulkan or resource retirement; both drivers need the same workload checks.
- If no engine remedy meets the limits, the external-cause evidence and owner decision are required. The goal cannot be called complete merely because Vulkan passes.

## How the owner will check it
1. Run the summary's host command with `SDL_GPU_DRIVER` unset and no driver argument. All four rows exit 0 and report Direct3D 12.
2. Run the summary's existing presentation rows the same way: unchanged budgets, zero hitches and zero warmed-frame allocations.
3. Repeat with Vulkan selected: the same rows remain within budget.
4. Read the cause, profiles, comparisons and any Owner review assumptions.
5. Confirm the engine and unchanged game gates and existing CI checks are green, and that this goal lands before `m4-frame-bench`.
