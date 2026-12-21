# The picture never waits for the game

## For the owner
**What changed for you:**
- The picture stays smooth while the game works on a slow step
- Keys and clicks show a response in the very next picture, paused too
- Pause and speed changes, and mods showing their own views

**Before you merge:**
- A Mac networking check was cut short by the build service; please start it again on GitHub

## Details

### What was built

A new `Economicon.Host` project joins the merged platform, renderer, publication and session
work into one game host. `GameHost` owns the single `App`, its optional window, the renderer
and its targets; the program's entry main thread owns setup, event pumping, drawing, swapchain
acquisition, submission and presentation on all three systems. A dedicated simulation thread
drives `PlaySession.TryAdvance()` with its own `JobScheduler` pool; the host never calls
`World.Advance()`. Games register views by `NamespacedId` and draw from frame-scoped leases
over presentation-owned publication buffers, never live sim state. Speed (10, 20 and 40 ticks
per wall-clock second) and pause are bounded scheduled commands applied at a recorded tick
boundary, so resume works while paused without advancing gameplay. Mapped input is submitted
once per pump through `ActionCommands.SubmitWhatWasPressed`, crosses a preallocated bounded
handoff and returns the session's own target tick. `testmods/TestMod.Presentation` supplies a
mod view through the same public API beside the engine's. Shutdown joins the driver and pool,
releases leases and tears graphics down in the researched order.

See it working:

```powershell
dotnet run --project src/Economicon.RenderSmoke -- --host --visible
dotnet run --project src/Economicon.RenderSmoke -- --host
dotnet run --project src/Economicon.Cli -- info --json
$env:SDL_GPU_DRIVER = 'vulkan'
src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --json `
  --only presentation:host-10 --only presentation:host-20 `
  --only presentation:host-40 --only presentation:host-paused
pwsh -NoProfile -File scripts/check.ps1 -Full
```

### Measured numbers

Release Windows x64, Ryzen 9 9950X3D, RTX 3090, processors 16-31, BelowNormal, 2 workers,
2560x1440 offscreen, 128 warm-up and 1024 measured frames, Vulkan, one frame in flight, while
the session holds a tick of at least 50 ms (observed 105-153 ms). Milliseconds:

| Rate | Median | p99 | Max | Max input latency |
|---|---:|---:|---:|---:|
| 10 | .0618 | .4361 | 1.7687 | .4951 |
| 20 | .0588 | .3634 | 1.7237 | .2682 |
| 40 | .0604 | .3212 | 2.1283 | .2413 |
| Paused | .0632 | .3818 | 1.6507 | .4477 |

Zero hitches, zero managed bytes per warmed frame and zero publication waits on both sides in
all four. Input latency is measured to the completion of the particular GPU frame containing
the response, and is proven only with one frame in flight; correlating a response across
several outstanding frames would need timestamp history by submission number. The benchmark
command above added four new rows to the presentation suite (`presentation:host-10`, `-20`,
`-40`, `-paused`); no existing baseline was re-recorded. Direct3D 12, the default driver,
missed the frame limit at every rate (maxima 14.2-19.4 ms with 2-3 hitches); the owner
approved merging with Vulkan as the tested driver on 2026-12-21 and that fix becomes
follow-up goal `m4-d3d12-frame-budget`, before `m4-frame-bench`.

### Adversary verdict

Round 1 (6b95cf58): FIX FIRST with three findings - a full one-slot mapped-order queue threw
before drawing, a paused release-and-re-press in one pump produced no second receipt, and the
lease generation check survived mutation to `>=`. Independent full GREEN in 906.9s. All three
became task T9. Round 2 (d8963323): SHIP on all three; each probe failed with its fix reverted
or mutated and all nine restored cases passed. Round 2 also reported four `NotExecuted` HostGpu
results on Linux from a `Platform("Win")` attribute, which became task T10. No findings are
disputed; nothing is recorded as a disagreement.

### Assumptions (questions.md; any can be reversed)

- A1 (owner review): drawing and events stay on the program's starting thread everywhere, with
  the session on its own thread; display drivers are requested only for windows.
- A2: a picture counts as a response only when the drawing view marks it, not on every press.
- A3: an accepted order keeps its slot until its target tick is read; new orders are refused
  explicitly at capacity rather than overwriting an unread result.
- A4: every registration, including reopening a view, takes a fresh publication reader.
- A5: half, normal and double speed (10, 20, 40 per second); a slow step or a speed request
  starts a fresh interval instead of carrying elapsed time.
- A6: bound orders use one local player slot chosen at startup, default zero.
- A7 (owner review): the Windows timing run uses Vulkan with one frame in flight - approved by
  the owner 2026-12-21, with the Direct3D 12 fix as a follow-up goal.
- A8: a close request finishes the current picture and exposes a persistent stop flag rather
  than disposing inside the event pump.
- A9: a refused mapped order is counted on the report of the picture that shows the input,
  instead of throwing and losing that picture.

No questions are parked; every entry in questions.md is an answered assumption.

### Decision records (progress.md)

- T1 - who owns a frame: entry main owns `App`, window, pump, acquisition, drawing, submission
  and presentation on Windows, Linux and macOS; no extra per-frame copy or queue. (SDL3 docs.)
- T2 - when a view owns input: one pump and bind resolution before views, then a stack-only
  `ViewFrame` per callback; a throwing view still submits its partial frame.
- T3 - who runs a session and how orders cross: the game binds the session at startup and hands
  the driver methods; each order keeps its slot until acknowledged; four scheduler threads
  including the caller (measured 9.83 / 9.97 / 9.55 ms frames at 1 / 2 / 4 threads).
- T4 - how long a frame owns published rows: claim each handover once, copy the latest complete
  pair, release in `finally`, and expire the lease per frame; interpolation only across
  consecutive aligned ticks from one take.
- T5 - scheduling rate changes: a separate bounded FIFO applied at the next unstarted tick
  boundary, so pause cannot strand resume; elapsed time is discarded on each control.
- T6 - where a press becomes an order: a single submission after bind resolution, in mapping
  order, before any view draws.
- T7 - measuring the response: one frame in flight with every submission drained, using the SDL
  fence watcher's own timestamp instead of frame history.
- Orchestrator: `SpeedPreservesScheduledOrderHashes` runs three full host sessions (3.2 s on a
  busy PC), so it moved to `[Category("Slow")]`; it still runs in `-Full` and on CI.

### Notes for review from `check.ps1 -Full`

- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:30` and
  `tests/Economicon.Quality.Tests/EconProcessTests.cs:50` - flagged as "skips or retries"
  because the expected exact JSON text now lists `Economicon.Host`. No test is skipped or
  retried; the guard matched words inside the expected string.
- test renamed: `Scenarios_OfThePresentationSuite_IncludeInputMeshesAndBothTextScenes` -
  renamed because the task extended its exact scenario list with the host scenarios.
- `.github/macos-gate.slnf` and `.github/workflows/ci.yml` - Host added to the macOS gate, and
  the host's hidden-window, pixel and input checks wired onto all three systems through the
  existing main-thread executable.
- Declared public API files changed: `Economicon.Core` (reader-only buffer contract),
  `Economicon.Host` (both shipped and unshipped: the whole new surface),
  `Economicon.Platform` (windowless input injection), `Economicon.Render` (last retired fence
  timestamp) and `testmods/TestMod.Presentation` (the mod's view and mapping).

### Follow-ups

- `m4-d3d12-frame-budget`: Direct3D 12 exceeds the frame limit at every host rate. Owner
  approved, scheduled before `m4-frame-bench`.
- Input-to-GPU-completion latency across several frames in flight needs timestamp history by
  submission number; today it is proven with one frame in flight.

### Checks

Engine `pwsh -NoProfile -File scripts/check.ps1 -Full` GREEN in 902.3s on 512d7702, against
872.6s before the goal (+29.7s). TradeGame ea0ed96 built against this worktree: GREEN in 8.0s,
with no file there changed. CI run 50885889681 on the branch head: Windows, Linux and macOS
checks, NativeAOT, full-size acceptance, the hash comparison and the Windows and Linux
multi-peer jobs all passed; `multi-peer (macos-latest)` was cancelled before its runner was
acquired and emitted no log, which is why it needs starting again. That job passed on this
branch in run 50855393938.
