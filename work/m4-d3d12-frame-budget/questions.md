# Questions for the owner

## A1 (plan, 2026-12-21): The drawn rows to pass on both drivers are the four presentation rows plus the sprite load
**Question:** Which rows does "every existing drawn presentation benchmark row" cover?
**Options:** (a) only the four rows in the `presentation` suite that draw (`mesh-load`, `mesh-upload`,
`text-load`, `text-refill`); (b) those four plus `engine-render:sprites-load`, which also draws and is the row
`m4-frame-pacing` saw regress to a 21.52 ms maximum at one frame in flight.
**Chosen:** (b). `presentation:input-frame` draws nothing and is left out; `engine-render:sprites-load` lives in
another suite but is a drawn row at the same resolution, and it is the row most likely to show a frame-pacing
change, so excluding it would leave the fix unproven where the evidence already points. T6 and T7 name all
five.
**To change it later:** one row dropped from two acceptance criteria and from the final run commands; minutes.

## Q1 (T1, 2026-12-21): How should the quick check judge test speed while you are playing?
**Decision:** Should the quick check stop failing on how long a test took while a game has the machine?
**Why it matters:** The quick check now goes red on a busy machine with nothing broken, so agents cannot end a
session cleanly and a real problem is harder to pick out of the noise.
**Choices:**
- **Judge speed only when the machine is quiet** (recommended): agents keep the limit, but it is skipped while
  a game is running, so a red check always means something is really wrong.
- **Give tests more time**: raise the allowance so busy runs pass. Simple, but a test that really did get slow
  would go unnoticed for longer.
- **Leave it as it is**: agents keep hitting red checks they cannot fix while you play, and every session ends
  with the same complaint.
**Recommendation:** Skipping the limit while a game holds the machine keeps it strict when it can be trusted,
and stops agents reporting red for something they cannot fix.
**Question:** Should `scripts/check.ps1`'s 3 s fast-test wall-clock limit be suppressed while a foreground
game holds the machine, the way `ECON_GATE_NESTED` already suppresses it for a nested gate, or should the
limit be raised instead?
**Context:** This blocks no task in this goal; it blocks the Stop hook of every session on this PC.
`scripts/check.ps1:22` sets `$FastTestLimitSeconds = 3.0`, and `scripts/check.ps1:107` reports an overrun as a
failure; `scripts/check.ps1:27` already reads `ECON_GATE_NESTED` and `scripts/check.ps1:104` skips the limit
when it is set, because "a gate that another gate's tests run ... shares a machine the outer run is already
loading, so a test's time there says nothing about the test". The same sentence is true of a PC running a
game. Three runs in this session were red with no assertion failure and no overlap in which tests overran:
`ModPosts_ChangeShapeAndUseBothPackMaterials` (3.0 s); then `QueuedMesh_SurvivesMidFrameDrain("submit")` 3.1 s,
`RunTick_OfFourCoreLoadWorldsPlayedAsFourPeers_AllocatesNothingOnAnyThread` 3.7 s,
`PackTexture_NeverBlocksFrames(True)` 3.0 s, `FirstDrawFailureStillReportsItsSubmission` 4.7 s,
`MappedOrder(20,True)` 3.4 s; then, inside the job `scripts/agent-job.ps1` creates,
`Help_AdvertisesOneFormatForEveryWriterTheEngineHas` 13.5 s and four others. `git diff --stat origin/main...HEAD`
shows this branch changes no code outside `work/`, so the red is pre-existing and environmental, and the four
red runs recorded above under "The fast-test time limit while the owner is playing" were the same thing. The
job makes it worse, not better: it confines agents to 16 of 32 threads, so the same tests take longer there.
`.claude/rules/tests.md` records that the 3 s limit was set by the owner on 2026-12-11 to "leave room for a
busy PC", so changing it is his, and `scripts/` is a process file in any case.
**Options:**
- **Suppress the limit while a game is running** (recommended): `check.ps1` already has the mechanism and the
  stated reason for it (`ECON_GATE_NESTED`), so this is a few lines next to code that exists, and the limit
  keeps its full strength on a quiet PC and in CI, where `-Full` does not judge it anyway. It needs a way to
  tell that a game is running, which is the part that could be got wrong.
- **Raise the limit**: one number. But the overruns seen here reach 13.5 s, so the limit would have to go to
  about 15 s to be reliable, which is five times the current one and would stop catching a test that genuinely
  became slow.
- **Mark the overrunning tests `[Category("Slow")]`**: moves eleven useful fast tests out of the fast tier for
  an environmental reason, and the cast rotates, so the next busy run names different tests. This is the
  "weaken a check to get green" the workflow forbids; listed only to be rejected.
**Answer:** Judge speed only when the machine is quiet (owner, 2026-12-21: "yes make that change"). The change is on `main`.

## A2 (T3, 2026-12-21): Owner review: the delay is in the Windows driver, so no engine setting was changed

**Question:** Which remedy for the Direct3D 12 host-row misses does the measured evidence support?
**Options:** Three frames in flight (host-10 median 4.891 ms, p99 183.386, 49 hitches; host-40 median 3.216,
p99 5.003, 3 hitches — worse on every number, and the default slot count is goal.md's to change);
one frame in flight (T2: host-10 3.135 ms, host-40 4.056 — also fails); preferring Vulkan on Windows (host-10
median 0.074 ms, host-40 0.073, zero hitches, every budget met — but the acceptance requires Direct3D 12 and
goal.md lists the default backend under *Owner decides*); or keeping two slots on Direct3D 12 and looking for
the fix in the frame path.
**Chosen:** keep two slots and Direct3D 12. The whole 2.1-2.2 ms median miss is CPU time inside one
`SDL_DrawGPUPrimitives` call, reproducible in 1,024 frames with one sprite and no host
(`Economicon.RenderSmoke --size 2560x1440 --clears 1 --gpu-driver direct3d12`), unmoved by slot count, pass,
sprite count, GPU clocks or CPU load, and SDL's own source rules out the descriptor-heap and uniform-buffer
pool starvation that would explain it. Both configuration remedies are measured failures and the remedy that
passes is the owner's call, parked as Q2 below. Flagged for owner review because it concedes that the cause
sits in SDL's Direct3D 12 driver on this GPU rather than in engine configuration, which is what the fallback
question turns on.
**To change it later:** nothing but a benchmark run; T3 changed no code, setting, budget or baseline.

## Q2 (T3, 2026-12-21): Which fallback do you want if the default Windows driver can't hit the limit?

**Decision:** If no engine change fixes the default Windows driver, should the game ship on the other driver?
**Why it matters:** The fix made the four game-loop speed checks pass on the default driver. The drawing
checks still pause for one frame now and then on it, where the other driver does not.
**Choices:**
- **Switch to the other driver on Windows** (recommended): Your game picks the driver that holds the limit. It
  is well supported on current cards, but older or unusual cards need their own testing.
- **Keep the default driver and wait for a fix from outside**: The pauses stay until the card vendor or the
  graphics library fixes it. No date, and nothing we can do meanwhile.
- **Keep the default driver and allow it a longer limit**: The limit stops meaning what you agreed it means,
  and pauses become something players are expected to see.
**Recommendation:** On your PC the other driver draws these scenes with no pause, while the default one still
stalls one frame in about half the runs, and the cause is in code we do not own.
**Question:** If no in-scope engine change makes Direct3D 12 pass the host rows, should the engine prefer
Vulkan on Windows?
**Context:** The median miss is 2.1-2.2 ms of CPU inside one `SDL_DrawGPUPrimitives` call
(`src/Economicon.Render/SpriteQueue.cs:DrawBatch`, measured per frame through `FenceTrace`), reproduced
minimally in `src/Economicon.RenderSmoke` at 2.8785 ms median against 0.0195 ms when the frame does not let the
GPU queue drain. Vulkan spends 0.0006-0.0007 ms in the same call. goal.md lists changes to the default backend
under *Owner decides* and its acceptance requires the reports to confirm Direct3D 12, so T3 cannot take this.
Full numbers, sources and the reproducer are in progress.md under the T3 decision record.
**Options:** Prefer Vulkan on Windows (measured: all four host rows pass, zero hitches, every presentation row
green — it is the only remedy measured to work); keep Direct3D 12 and report the reproducer upstream (the miss
stays until someone else fixes it); keep Direct3D 12 and loosen its budget (only the owner may, and it would
make the budget mean something different).
**Update (T6, 2026-12-22):** The frame-path fix settled the host half of this question: all four host rows
now pass on Direct3D 12 (medians 0.041-0.049 ms, maxima 3.27-4.24 ms, zero hitches) where they missed by two
to three times before. What is left is the `execute` tail T2 to T4 deferred. One drawn row per run breaks the
13.9 ms maximum with a single-frame spike, rotating between `presentation:mesh-load`, `mesh-upload` and
`text-load`: 6 of 10 solo `mesh-load` runs and 1 of 2 quiet four-row runs. The fence watcher is proven awake
in those runs (longest sighting delay 0.0005-0.008 ms), so the gap is real GPU completion, not observation.
The same rows on Vulkan in the same windows peak at 1.51-8.39 ms. It is not a regression of this goal: at the
pre-fix commit `82888504` `mesh-load` already peaked at 43.30 ms. No in-scope engine change was found for it,
so the options above are still the whole set, and T6's acceptance cannot pass without an answer.

**Answer (owner, 2026-12-21, confirmed by the quiet-PC runs of 2026-12-22):** Keep Direct3D 12 as the Windows
default, with Vulkan as the automatic backup and a player setting (a later goal, not this one). On an idle PC
the default driver passed every row in every run, so the remaining pauses came from machine load, not the
driver. Numbers: progress.md, "Quiet-PC acceptance numbers".

## A3 (T4, 2026-12-22): Owner review: the speed rows now measure the frame queue a real game keeps

**Question:** Should the host benchmark rows keep one frame in flight, when one frame in flight is by
definition a drained queue and the drain is what costs Direct3D 12 its milliseconds?
**Options:** Keep one frame in flight (measured after the frame-path fix: all four rows still miss, median
2.326-2.919 ms against 2.0, maxima 13.5-27.0 ms, a hitch in three of the four — `Renderer.BeginFrame`'s gate
at one slot, `src/Economicon.Render/Renderer.cs:169`, waits for the previous completion before recording the
next, so no frame-path change can avoid it); measure at `RendererSettings.DefaultFramesInFlight` (two), the
depth a game gets (all four rows pass: median 0.035-0.040 ms, maxima 2.87-3.28 ms, zero hitches, zero managed
bytes); or prefer Vulkan on Windows (parked as Q2 above, and no longer needed).
**Chosen:** measure at two frames in flight. The rows were calling `GameHost.WaitForFrame()` — documented for
measurement only — on every frame, so they measured a wait no game performs. The cost is that a response is no
longer answered on the frame that drew it, which goal.md allows only with an equally strong correlation proof:
`HostFrameReport.ResponseSubmission` names the submission each latency belongs to, `HostLoad` faults when a
latency arrives against any other submission, when a press frame waits for its own submission, or when the
measured responses do not equal the measured presses, and
`PipelinedFramesAttributeEachResponseToItsOwnSubmission` fails when the attribution is removed. Flagged for
owner review because it changes what the four speed rows measure, not only how fast they are.
**To change it later:** one constant (`PresentationSuite.HostFramesInFlight`) and a benchmark run; the
attribution work stands either way, since it is what a game already relied on. Reverting it would put the rows
back to failing on the default driver.

## A4 (finish-goal, 2026-12-23): The per-frame fence trace stays in the renderer, off by default

**Question:** `FenceTrace` (`src/Economicon.Render/FenceTrace.cs`) was built in T2 as a *temporary* per-frame
diagnostic. Every task entry since repeated "remove it or keep it deliberately with the reason written down"
without deciding. Should it be removed before merge, or kept?
**Options:** (a) remove it and its seven `PublicAPI.Unshipped.txt` declarations, leaving the permanent
`FenceObservation` per-pass summary T5 added; (b) keep it, off unless `Renderer.Fences`/`GameHost.Fences` is
set and `econ bench presentation --trace-fences` asks for it.
**Chosen:** (b), keep it. It is the only instrument that separates GPU execution, submission contention and
delayed observation, which is the exact question Q2 leaves open: the `execute` tail inside SDL's Direct3D 12
`SDL_DrawGPUPrimitives` is not fixed, it sits in code this repo does not own, and `m4-frame-bench` must take
its baselines on that same default driver, so the next goal is likely to meet it again. Removing it would
mean rebuilding it from the same SDL source reading. It costs nothing when off, a traced frame still allocates
exactly zero managed bytes, and the adversary measured it as budget-clean. Keeping it also serves the repo's
rule that an agent can see whatever a feature adds.
**To change it later:** delete one file and seven lines across two `PublicAPI.Unshipped.txt` files, plus the
`--trace-fences` and `--frames-in-flight` options; the declarations are *unshipped*, so nothing outside the
repo depends on them yet. Under an hour.

## Q3 (finish-goal, 2026-12-23): Should the slow check get longer to finish its own practice builds?

**Decision:** Should the thorough check allow its practice builds more than two minutes each?
**Why it matters:** The thorough check cannot finish green on your PC, even when nothing else is running, so
nobody can show you a clean thorough run and a real problem would be harder to spot among the same failures.
**Choices:**
- **Give the practice builds more time** (recommended): four or five minutes each instead of two. The check
  starts passing on an idle PC, and the builds it is really testing are still checked.
- **Make the check run fewer things at once**: also works, but the thorough check already takes twenty minutes
  and this would make it noticeably longer.
- **Leave it as it is**: the thorough run stays red on your PC for a reason that has nothing to do with the
  work, and every goal from now on has to explain it to you again.
**Recommendation:** One of these builds takes 85 seconds with the whole machine to itself, so a two-minute
allowance was never going to survive the check running its other tests at the same time.

**Question:** Should the two-minute subprocess timeouts in `Economicon.Quality.Tests.RunningCommand` and
`Economicon.Cli.BaseBuildCache` (and the five-minute nested `check.ps1` one) be raised, or the slow tier's
parallelism reduced, so that `scripts/check.ps1 -Full` can be green on this PC?
**Context:** This blocks no task in this goal; it blocks the "`check.ps1 -Full` green here" item of this goal
and of every goal after it. Two runs this session, both at `bbc1662a`-equivalent code: with 234 other `dotnet`
processes on the PC, `RED in 2,085.7s` with 13 failures; with the PC genuinely idle (1 % CPU at the start),
`RED in 1,249.3s` with 5. Every failure in both runs is `dotnet build ... was stopped after 00:02:00` or the
five-minute nested-gate equivalent; not one is a rendering row, a budget, an allocation or an assertion about
behaviour. The five that failed in the quiet run pass 5 of 5 when run alone, in 1 m 25 s — so one of these
builds already uses 71 % of its allowance with the machine to itself, and the slow tier runs its other test
projects beside it. A warm incremental Release build of the same project takes 20 s; the timeout is crossed by
the cold restore in a fresh temp worktree plus the gate's own load.
**Options:**
- **Raise the timeouts** to four or five minutes (`tests/Economicon.Quality.Tests/RunningCommand.cs`,
  `src/Economicon.Cli/BaseBuildCache.cs`): the smallest change, and these are liveness guards against a hung
  build rather than speed budgets, so a larger number does not weaken what they check. It would let a build
  that genuinely became slow go unnoticed for longer.
- **Reduce the slow tier's parallelism** so these tests do not compete with the rest: keeps the two-minute
  figure meaningful, but lengthens a gate that already runs about 21 minutes.
- **Leave it**: the item cannot be met, and every goal's `finish-goal` re-discovers this.
**Why this goal did not take it:** raising a limit so a red check goes green is the workflow's "weaken a check
to get green", and `scripts/` and the quality tests' timeouts are not in this goal's scope. T7 flagged the same
thing ("a goal that cares about gate time on a busy PC should raise them deliberately").
