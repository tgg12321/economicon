# Smooth pictures on Windows

## For the owner
**What changed for you:**
- No picture over the time limit on the default Windows driver
- Keys and clicks still show up in the very next picture
- The other driver meets the same limit, and your game repo still builds

**Before you merge:**
- The speed checks now wait for pictures the way a real game does, not a stricter way
- The limit is met on an idle PC; a busy PC still stalls now and then, as it did before
- The thorough check cannot go green here until its practice builds get more time

## Details

### What was built

The four game-loop speed rows and the drawn rows now hold the 13.9 ms maximum on SDL's default Windows
backend, Direct3D 12, where they previously missed it by two to three times. The cause was not the GPU and not
the fence watcher: the host frame path drained the GPU queue on every frame, and a drained Direct3D 12 queue
pays a per-command-buffer cost inside `SDL_DrawGPUPrimitives` that Vulkan does not. The fix is in the host
frame path, not in driver selection or in any budget.

- `GameHost` now records each submission's pump start and whether it carried a response
  (`src/Economicon.Host/GameHost.Frames.cs`), and publishes a response's latency on the first later frame that
  sees that submission complete. `HostFrameReport.ResponseSubmission` names the submission a latency belongs
  to, in the report and in its JSON.
- `HostLoad` no longer calls `GameHost.WaitForFrame()` per frame. It correlates each press to its own
  submission number through `PressResponses` (`src/Economicon.Cli/PressResponses.cs`) and faults if a latency
  lands on another submission, if a pressed frame waited on its own submission, or if presses and responses
  do not match. The bench host rows run at `RendererSettings.DefaultFramesInFlight` (two), the depth a game
  actually gets, instead of one.
- `FenceObservation` (`src/Economicon.Render/FenceObservation.cs`) reports, per pass and in every rendering
  row's JSON, how late the engine's own sighting of each GPU completion was, so the reported frame time can be
  shown to be the GPU's interval and not the engine's reaction to it. Measured: 0.0001 ms mean on Direct3D 12,
  0.0005 ms on Vulkan, longest 0.0087 ms over eight passes.
- `FenceTrace` (`src/Economicon.Render/FenceTrace.cs`) stamps six timestamps per frame behind
  `econ bench presentation --trace-fences`; it is off by default and a traced frame still allocates nothing.

### How to see it working

Release build, then with `SDL_GPU_DRIVER` unset (which is Direct3D 12 on Windows):

```
dotnet build -c Release src/Economicon.Cli/Economicon.Cli.csproj
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --only presentation:host-10 \
  --only presentation:host-20 --only presentation:host-40 --only presentation:host-paused --json
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --only presentation:mesh-load \
  --only presentation:mesh-upload --only presentation:text-load --only presentation:text-load-refill --json
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine-render --only engine-render:sprites-load --json
```

Repeat each with `$env:SDL_GPU_DRIVER = 'vulkan'` for the comparison. Every report names its backend, the GPU
device and the SDL version. The pixel and next-frame input checks are
`dotnet test tests/Economicon.Cli.Rendering.Tests -c Release` (44 of 44 on both drivers, covering 10, 20 and 40
ticks per second and paused). Add `--trace-fences` to any presentation row for the per-frame timestamps.

### Before and after, both drivers

Before (merge base, default driver, four host rows): median 3.06-3.53 ms, p99 37-62 ms, maximum 129-251 ms,
24-44 hitches per row, plus a latency attribution fault. After, the final acceptance pass (T7, 18 of 18 rows):

| Row | Default driver median / p99 / max ms | Other driver median / p99 / max ms |
|---|---|---|
| host-10 | 0.051 / 0.140 / 3.065 | 0.038 / 0.238 / 1.764 |
| host-20 | 0.046 / 0.152 / 3.804 | 0.038 / 0.098 / 1.705 |
| host-40 | 0.043 / 0.121 / 3.988 | 0.038 / 0.178 / 1.711 |
| host-paused | 0.049 / 0.148 / 4.474 | 0.038 / 0.105 / 1.806 |
| mesh-load | 0.992 / 2.992 / 4.675 | 0.995 / 1.431 / 2.638 |
| mesh-upload | 0.959 / 2.897 / 4.323 | 0.968 / 1.277 / 2.266 |
| text-load | 1.336 / 2.165 / 2.261 | 1.304 / 3.399 / 4.682 |
| text-load-refill | 0.907 / 1.490 / 2.139 | 1.583 / 2.735 / 6.336 |
| sprites-load | 3.095 / 3.888 / 4.701 | 3.472 / 5.769 / 6.190 |

Zero hitches on every row, zero managed bytes on all but `text-load-refill`, which is marked `MayAllocate`
(a marking that predates this goal) because it rasterizes a thrashing atlas while drawing. Host rows: 2,178-2,179
frames submitted and as many completed, held tick 102.2-194.3 ms against a 50 ms rule, 128 presses and 128
responses, worst press-to-response 0.15-4.51 ms. Full-gate time before the fix 1,909.3s, after 1,638.6s on the
same shared PC, and 1,249.3s on an idle one: the fix costs the gate nothing.

### Adversary verdict

**SHIP**, round 1, at `13b212ed`. It reproduced the miss at the merge base and the pass at HEAD in its own
worktree, ran an alternating driver A/B, and broke the attribution deliberately (shrinking the rings from
`FramesInFlight + 1` to `FramesInFlight` fails all six host rendering rows) to prove the correlation is
load-bearing. It raised one finding, an owner-text contradiction in `questions.md` where a stale answer block
told you the goal was blocked; that block is deleted. No disagreements were recorded: every note it raised was
accepted, as a follow-up or as assumption A4.

### Assumptions (reverse any of them)

- **A1** — Which drawn rows must pass on both drivers? The four presentation rows that draw, plus
  `engine-render:sprites-load`, the row most likely to show a frame-pacing change. Reversal: minutes.
- **A2 (Owner review)** — Which remedy do the measurements support? Keep two frames in flight and Direct3D 12.
  Three frames and one frame were both measured and both fail; preferring Vulkan was measured to work but the
  default backend is yours to choose. Reversal: a benchmark run; T3 changed no code.
- **A3 (Owner review)** — Should the host speed rows keep one frame in flight? No: one frame in flight is by
  definition a drained queue, and the rows were calling a wait documented for measurement only, so they measured
  a wait no game performs. They now run at the engine default of two, with the response-to-submission
  correlation proof goal.md requires. Reversal: one constant plus a benchmark run, but it would put the rows
  back to failing.
- **A4** — Should the temporary per-frame fence trace be removed or kept? Kept, off by default: it is the only
  instrument that separates GPU execution from submission contention and delayed observation, the question Q2
  leaves open is still live, and `m4-frame-bench` takes its baselines on the same default driver. Reversal:
  one file and seven unshipped declarations, under an hour.

### Decision records in progress.md

- **T2** — Where do the missed frames go? Not GPU execution, not submission contention, not delayed
  observation: the frame thread's own recording. Sourced from SDL 3.5.0 at revision `ea7a2da`, read that
  session, plus four traced passes.
- **T3** — Which remedy does the evidence support? Keep two slots and Direct3D 12; the residual 2.1-2.2 ms
  median sits in CPU time inside one `SDL_DrawGPUPrimitives` call, reproduced minimally in
  `Economicon.RenderSmoke` with one sprite and no host, and SDL's own source rules out descriptor-heap and
  uniform-buffer starvation.
- **T4** — Can the host rows keep one frame in flight? No; `Renderer.BeginFrame` at one slot waits for the
  previous completion before recording the next, so no frame-path change can avoid the drain.
- **finish-goal** — Why is the slow tier red? Subprocess timeouts, not assertions; parked as Q3 rather than
  loosened.

### Notes for review from the gate

Both runs list exactly two, and the guard scan is green:

- `src/Economicon.Host/PublicAPI.Unshipped.txt : changed` — the host exposes the GPU device name and the
  response-submission field benchmark reports need (reason in the T1 and T2 entries).
- `src/Economicon.Render/PublicAPI.Unshipped.txt : changed` — the `FenceObservation` per-pass summary T5
  requires and the `FenceTrace` diagnostic A4 keeps.

No budget was loosened, no baseline re-recorded, no process file changed, no test removed or skipped.

### Still parked, and follow-ups

**Parked for you:** Q3 — the thorough check cannot finish green on this PC because its practice builds get two
minutes each and one of them takes 1 m 25 s with the machine to itself. Raising that limit is yours; this goal
would not do it to turn a red check green. Q1 and Q2 are both answered.

**Follow-ups (not tasks, not reached by this goal's own use):**
- No test pins a latency to its own completion timestamp; a mutation that reads the latest completion instead
  survives the suite. The error is bounded and one-directional, reporting a longer latency and never a shorter
  one, so it cannot turn a missed response into a passing one.
- `Renderer.CompletedTimestamp` can read a slot the watcher has just rewritten for a later frame; the race
  inflates a reported latency and never hides a miss.
- `--frames-in-flight` and `--trace-fences` appear in no usage line.
- The allocation test covers depths 1, 2 and 3 but omits one combination; attaching a trace mid-run reports one
  garbage frame; a traced run emits about 1 MB of JSON.
- The stored host baselines predate the fix, so a host p99 still reads as a note against them (never a
  failure), now at +530-590 % instead of +3,700 %. Re-recording is yours.
- Drawn and host maxima break 13.9 ms whenever this PC is busy, at the merge base and at HEAD alike. Nothing
  here regresses it, but a future "144 fps while agents work" claim would not hold as stated.
- CI never runs `bench presentation` (no GPU on the runners), so these budgets are enforced only by local runs.
  Pre-existing; `m4-frame-bench` owns it.

**For `m4-frame-bench`:** its baselines must be taken with `SDL_GPU_DRIVER` unset, which on Windows means
Direct3D 12, with each report's backend field checked the way `HostLoadScenarioTests` now checks it. Vulkan is
a comparison, not the baseline: it draws a host frame in 39-42 us against Direct3D 12's 43-51 us, so numbers
taken on it would not describe what a player gets.

### Check summary

`pwsh -NoProfile -File scripts/check.ps1 -Full` on an idle PC: `RED in 1,249.3s` (build ok 51.5s, tests (all)
1,195.0s with 5 failures, guard scan ok 2.8s). All five are `dotnet build ... was stopped after 00:02:00`
subprocess timeouts and pass 5 of 5 when run alone in 1 m 25 s; none is a rendering row, a budget, an
allocation or an assertion about behaviour. See Q3. The fast gate is green at this commit, and CI is green on
the last commit that changes code, `c3cb27bd`.
