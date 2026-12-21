# Progress

## 2026-12-20 UTC - Planned 7 tasks

Base 4fde4531 includes pack art and text. The renderer currently finishes the whole
frame before returning texture blocks. Changing just the wait would permit reuse
too early. T1 isolates the potentially blocking backend question and measures
the old path. T2 and T3 protect the two upload paths before T4 turns on overlap.
T4 owns the first safe end-to-end implementation and the changed heavy-frame test.
T5 covers failure and disposal combinations. T6 verifies the benchmark observes
each completion, then T7 uses it to choose the default and confirm the budgets.

Record public API additions when their consumers land. No settings, baseline,
package or guardrail change is planned. Use the agent job and keep the full
local check for when the owner is not gaming, per goal.md.

## T1 · 2026-12-20 · Serial measurements and fence probe

On Windows, Ryzen 9 9950X3D, agent job CPUs 16–31, BelowNormal, RTX 3090 direct3d12.
Games running, GPU utilisation sampled at 41% before benchmarking. Release offscreen
2560×1440, 100,000 moving sprites, 60 warm-up + 1,001 measured. Each JSON result
confirmed 106,100,000 sprites. All three medians exceed 4 ms under load. Treat misses
as provisional until a quieter run. No baseline or shipping behaviour changed.

| Slots | CPU submit median / p99 / max ms | Frame median / p99 / max ms | Allocated bytes |
|---|---|---|---|
| 1 | 2.6182 / 4.0859 / 5.1481 | 4.4707 / 6.4626 / 7.0392 | 0 |
| 2 | 2.5785 / 3.4563 / 4.1389 | 4.3734 / 5.7202 / 7.2984 | 0 |
| 3 | 2.5028 / 3.2643 / 6.5152 | 4.2749 / 5.5157 / 6.8233 | 0 |

To reproduce on a clean disposable checkout of 711fe5ca, use PowerShell from the root.
Temporary instrumentation isolates sprites-load because art-load also uses SpritesLoad
with a different frame count. Discarded an initial attempt that included art-load.
Read CPU ticks (100 ns) on stderr and frame stats from each JSON, even on budget failure.

```powershell
$ErrorActionPreference = 'Stop'
. ./scripts/agent-job.ps1
Enter-AgentJob
$s = [IO.Path]::GetTempPath()
$f=(Resolve-Path src/Economicon.Cli/SpritesLoad.cs).Path
$original=[IO.File]::ReadAllText($f)
$g=(Resolve-Path src/Economicon.Cli/EngineSuite.cs).Path
$o=[IO.File]::ReadAllText($g)
try {
[IO.File]::WriteAllText($g,$o.Replace('SpritesLoadScenario(), ArtLoadScenario(),','SpritesLoadScenario(), .. new[] { ArtLoadScenario() }.Take(0),'))
[IO.File]::WriteAllText($f,$original.Replace('RendererSettings.DefaultFramesInFlight, sprites','int.Parse(Environment.GetEnvironmentVariable("DEPTH")!, System.Globalization.CultureInfo.InvariantCulture), sprites').Replace('private FrameReport? _lastFrame;', 'private FrameReport? _lastFrame;
    private readonly long[] _samples = new long[1061];').Replace('_lastFrame = report;', '_samples[FramesRun] = report.CpuTimeToSubmit.Ticks;
        _lastFrame = report;').Replace('_pictures?.Dispose();','if (FramesRun == 1061) { Array.Sort(_samples, 60, 1001); Console.Error.WriteLine($"CPU ticks {_samples[560]} {_samples[1050]} {_samples[1060]}"); }
        _pictures?.Dispose();'))
dotnet build src/Economicon.Cli -c Release --no-restore -v:q
if ($LASTEXITCODE -eq 0) {
foreach($n in 1..3){$env:DEPTH="$n"; dotnet run --no-build -c Release --project src/Economicon.Cli -- bench engine-render --json > "$s/$n.json"; Start-Sleep -Seconds 2}
}
} finally {[IO.File]::WriteAllText($g,$o); [IO.File]::WriteAllText($f,$original)}
```

### Decision: How to observe completions without blocking submits (T1, 2026-12-20)

**Options:** Blocking SDL waits look attractive for CPU use. D3D12 holds submitLock
across WaitForMultipleObjects, preventing overlap. Vulkan waits before locking for
cleanup. Metal waits on the command buffer then takes disposeLock for cleanup.
Polling on the frame thread delays observation by up to its next visit. A separate
observer can query without taking the submission lock, at a cost of CPU while busy.

**Sources:** Bundled Windows SDL revision string SDL-3.5.0-ea7a2da, ppy.SDL3-CS
2026.1002.1. [SDL threading and download guidance](https://wiki.libsdl.org/SDL3/CategoryGPU),
[buffer release](https://wiki.libsdl.org/SDL3/SDL_ReleaseGPUBuffer).
In [D3D12](https://github.com/libsdl-org/SDL/blob/ea7a2da/src/gpu/d3d12/SDL_gpu_d3d12.c)
see 1565–1584, 7695, 8115, 8203. In
[Vulkan](https://github.com/libsdl-org/SDL/blob/ea7a2da/src/gpu/vulkan/SDL_gpu_vulkan.c)
see 9801, 9840, 10526, 10727, 10807. In
[Metal](https://github.com/libsdl-org/SDL/blob/ea7a2da/src/gpu/metal/SDL_gpu_metal.m)
see 3401, 3547–3636, 4090. Queries read completed value, vkGetFenceStatus
or command buffer status respectively. Each backend retains a caller fence reference
and pending destruction checks resource references. Release handles after submit
and never access those released handles again. Keep upload bytes unchanged through signal.

**Chosen:** One watcher sleeps when empty, queries the oldest live fence with short
spin pauses, timestamps immediately and publishes in order. Device thread owns
submission and fence release, keeps each handle through observation and any diagnostic
queries, and joins before device teardown. T4 should use fixed slots, handle faults
and avoid allocating the probe's collection. Keep blocking waits for explicit readback.
Recheck CPU cost and observation gaps on the real workload.

Watcher_DrainsInOrder_AfterSourceRelease initially failed with zero completions
(“Missing: < 0, ... >”). Passed with the observer on D3D12 and Vulkan. All 96
uploaded integers survived immediate source and GPU buffer release and matched after
draining and joining. On 32 samples during concurrent game load the signed watcher
timestamp minus a frame-thread poll of the same signal (upper middle / max µs)
was 3.3 / 509 D3D12 and 0.6 / 3.6 Vulkan. This includes handoff and scheduling,
a relative estimate without hardware timestamps. Metal requires macOS CI, unavailable
on this Windows machine. Repeat under Enter-AgentJob with the platform's default
driver or set SDL_GPU_DRIVER to direct3d12 or vulkan on Windows.

```powershell
dotnet test tests/Economicon.Render.Tests --no-restore --filter FullyQualifiedName~FenceHandoffTests --logger 'console;verbosity=detailed'
```

Fast check GREEN in 39.5s. Initial unchanged checkout had one CLI help test take
6.2 s, green on unchanged repeat in 34.7 s. Full check left to CI while gaming.

## T2 · 2026-12-20 · Sprite uploads

### Decision: Who keeps sprite buffers alive between submissions (T2, 2026-12-20)

**Options:** Explicit pairs cost 2 × 100,000 × 40 bytes per slot at default
capacity (24 MB total at depth 3, excluding padding). They give a predictable
reservation but require slot selection and retirement on cancellation. SDL
cycling lets the backend choose storage when earlier commands still reference
it. Native backing memory may grow with overlap. Managed allocation was zero.

**Sources:** SpriteInstance.Bytes and RendererSettings.DefaultSpritesPerFrame.
SpriteUploads_BeforeRetiringEarlierSubmissions_KeepEachTintAndAllocateNothing
sent 1, 2 or 3 draws to separate 64 × 32 targets before retiring any fence.
Before cycling, depth 1 passed and depths 2 and 3 failed (slot 0 expected
0 mismatches, got 2,048 at depth 2). With cycling, every final target had
the exact RGBA for its slot and round on both Windows default and Vulkan.
Four warm-up rounds followed by 16 measured rounds allocated 0 managed bytes
at each depth. Run with Enter-AgentJob and dotnet test tests/Economicon.Render.Tests
--filter FullyQualifiedName~SpriteUploads, optionally setting SDL_GPU_DRIVER=vulkan.

**Chosen:** Cycle the CPU mapping of _staging and the GPU upload to _instances.
Each upload replaces every instance the frame reads. CPU ordering and gather
arrays are reusable after recording. ArtTexture resolves to the Texture overload,
and TextDrawer uses DrawSprite, so both share this queue. Offscreen readback
waits before mapping its download. TextureUploads staging belongs to T3.

The App overloads of GpuCommands let the test submit through the same device
without exposing it to the tests. Public API unchanged. Inspected GPU readback
directly while EndFrame remains serial. All 65 focused sprite cases passed.
Fast check GREEN in 49.8s. Full gate left to CI while gaming.

### Decision: How to hold texture rows until their own fence (T3, 2026-12-20)

**Options:** The old two-block pool uses 4 MiB by default but stops staging
after two full submissions. N blocks cover N full submissions with no space
left to stage ahead. N + 1 keeps a spare for that workload at a fixed cost
of another 2 MiB. Several small uploads can still occupy the whole pool in
one frame. That limits throughput until retirement and keeps memory bounded.

**Sources:** TextureSubmissions_CancelAndRetry_KeepEachBlockUntilItsFence
failed before the change at slot 2 (WaitUntilAChunkIsStaged expected true,
got false after 3 s). With four blocks it passed on Windows default and
SDL_GPU_DRIVER=vulkan. Six submissions of 16,384 bytes each included two
whole textures and a four-part texture. Cancelled the third recording before
retrying it. Inspected offscreen GPU readback against all 64 × 256 numbered
texels, with zero differences. The serial CLI cannot hold three submissions
yet, so this probe drives the GPU commands directly.

**Chosen:** N + 1 shared blocks, with preallocated chunk lists indexed by
frame slot. The worker reserves a free block, maps and fills it outside the
lock, unmaps and queues it. Recording takes staged chunks within the byte
limit. Submission keeps the slot and destination references intact. Only
after waiting for that fence does the frame thread credit rows, publish
readiness or write completion and return the blocks. Cancellation requeues
only its own chunks with row offsets intact. Partial updates keep the same
destination so earlier rows survive. The worker joins before block release.
RendererSettings documentation now states the reservation. No API change.

43 texture and art tests and 15 text and font tests passed. Fast check
GREEN in 51.8s. Full check left to CI. T4 must replace serial slot 0 in
Renderer with the actual slot, drain before uploader disposal, and ensure
test helpers waiting for staged rows can retire earlier work when all
blocks are occupied. T5 covers renderer-level cancellation and disposal.

### Decision: Frame slots and completion reporting (T4, 2026-12-20)

**Options:** T1 found blocking SDL waits can serialize submission. Polling only
at frame boundaries delays observation through CPU idle periods. T1's ordered
watcher keeps a CPU thread busy while fences are live but can timestamp them
independently. A shared latest sample suffices for display and can skip or
repeat a result. T6 needs separate ordered collection for benchmark statistics.

**Sources:** T1 backend inspection and probe above. On Windows RTX 3090, both
D3D12 and Vulkan showed two unsignalled fences after 19 of 20 submissions in
HeavySubmissions_AtTwo_OverlapAnUnfinishedFence. The unchanged 8x test with
300 sprites at 1536 square gave 4.090 / 0.092 ms and 4.307 / 0.098 ms
respectively for the least CPU time pair. Submissions_KeepTheConfiguredBound
first failed all three depths with KeyNotFoundException on submittedFrame.
It now checks 50 submissions per depth, monotone completion IDs, exact
previous completion at depth one and zero watcher bytes after eight warmups.

**Chosen:** Begin waits for observation of submission s-N+1 only if necessary
after s successes, then retires observed slots. CPU measurement starts after
that capacity wait. Recording uses s modulo N. A cancelled recording requeues
its own rows and leaves s unchanged. After submission the frame thread queries
each live fence once oldest first, including the new one. UnfinishedFrames
counts false results, a sequence of actual observations rather than an atomic
snapshot. The watcher sleeps when empty, polls outside the lock, timestamps in
order and publishes under the same lock used for fence handoff. Only then can
the frame thread release a fence and return its upload blocks. Disposal drains
and joins before uploader teardown. As before, a GPU that never signals a
valid fence can stall shutdown.

Frame numbers start at one. EndFrame snapshots prior observations at publication
and keeps the current counts and CPU span. Before the first observation both
completion ID and time are zero. The first interval starts at its own Begin,
then consecutive completion timestamps define each interval. Explicit drains
refresh only the shared report's completion fields. RenderSmoke drains after
readback and the separate art-load classifier pairs each time with its own
load state via an explicit drain. The ordinary sprite path stays pipelined.

ConsecutiveSubmissions_KeepEachSpritesPixelsAndTextureWrite initially threw on
texture disposal after readback. Disposing now retires submitted writes while
preserving the guard for rows needing future frames. Exact red/green half
images with independent fresh uploads and writes passed at depths 2 and 3.
80 focused render tests including window resize/readback, 10 unchanged mod
tests and 15 UI tests passed. WindowTarget.Present still returns on null
image and EndFrame still submits and counts the work. Null image was checked
by code inspection, not forced on this driver. RenderSmoke on D3D12 showed
five checks with zero wrong pixels and both loops at zero bytes per frame.
The first smoke invocation reported agent-job access denied while the gate ran.
Repeated successfully under the job after it finished.

Review note: src/Economicon.Render/PublicAPI.Unshipped.txt declares the two
frame IDs, unfinished count and explicit drain needed for timing consumers.

Fast check GREEN in 35.2s. An earlier run flagged the unrelated persistence
test ReadTheSave_WithNothingDrivingTheLoad_ReadsNothingOfItsOwnAccord at
3.1 s against 3 s. Passed on rerun without changes. Full check left to CI.
T5 should exercise cancellation and disposal with prior work outstanding.

### Decision: Who can release resources and retry rows after failure (T5, 2026-12-20)
**Options:** Draining every disposal would stall unrelated draws and still leave
unsubmitted rows owned by the uploader. SDL defers native resource destruction.
A ready texture or target can release its handle immediately after submission.
For pending rows the active writer can retire submitted batches. The original
creator cannot do that for another renderer, as the two-renderer test showed.

**Sources:** [Texture release](https://wiki.libsdl.org/SDL3/SDL_ReleaseGPUTexture),
[submission](https://wiki.libsdl.org/SDL3/SDL_SubmitGPUCommandBufferAndAcquireFence),
[cancellation](https://wiki.libsdl.org/SDL3/SDL_CancelGPUCommandBuffer),
[image acquisition](https://wiki.libsdl.org/SDL3/SDL_WaitAndAcquireGPUSwapchainTexture)
and the backend reference checks in T1 above. Both new disposal tests failed
with "Pixels of this 1 by 1 texture are still being carried to the GPU" before
the fix. Removing either failed batch return produced 0 uploaded bytes on retry
instead of 4 in its corresponding fault case.

**Chosen:** Track the current uploader. Keep the guard for rows needing future
frames until that uploader has joined and submitted work has drained. Then
caller-owned textures can be released without claiming the missing rows landed.
Cancel before image acquisition on a recording failure. After submission SDL
invalidates the buffer even on failure, so return just the batch to staging and
publish no fence. A successful acquisition with no image still submits the
picture and counts the frame. The renderer joins its watcher and uploader before
releasing their resources. No timeout frees memory under a valid unsignalled fence.

## T5 · 2026-12-20 · Recovery and resource lifetime
Recovery_ShutdownReleasesUnsubmittedRowsOnlyAfterTheUploaderStops and
Recovery_DisposalRetiresTheWriterEvenWhenAnotherRendererCreatedTheTexture
cover shutdown and cross-renderer writes. Recovery_RetriesOnlyTheFailedFrameAndCountsAnUnavailableImage
injects acquisition failure, null image and a consumed buffer returning no fence.
All other commands use SDL. Checked unchanged frame counts on failure, the next
submission, exact last pixel (200, 100, 50, 255) after back-to-back target reuse
and texture release, target release after submit and shutdown with pending work.
TextureSubmissions_CancelAndRetry_KeepEachBlockUntilItsFence holds two prior
batches deterministically. The integrated fault tests do not assume GPU speed.
All acquired test buffers are consumed or cancelled and normal shutdown returned.
No native leak profiler or real device loss was involved. The T4 risk from a
permanently unsignalled valid fence remains.

49 focused renderer tests and 10 unchanged presentation mod tests passed.
RenderSmoke on D3D12 at 2560 x 1440 showed all five pixel checks with zero
wrong pixels and both loops at zero allocated bytes per frame.
Fast check GREEN in 61.8s. The API note is unchanged from T4.

### Decision: Collecting measured completions (T6, 2026-12-20)

**Options:** Timing the CPU call read no GPU samples. The simulated latest
IDs after measured submissions were 11, 13, 13, 15, 15 and finally 17.
Sampling those alone loses 14 and 16. Waiting after each submit forced
completedFrame to 8 on submission 8 in the art test. Retaining one interval
per slot costs 8 bytes per slot. At most N previous frames can retire between
two successive EndFrame reports, and at most N remain for the final drain.
**Sources:** Of_DelayedFrames_ConsumesEveryMeasuredCompletionOnceAndDrainsOnlyAtTheEnd
(red list had 0 elements, green read 13 through 17 once each), ArtLoadScenario_TickedWhileItsTexturesAreStillLoading_DrawsTheSceneWithoutWaitingForThem
(red expected less than 8, got 8) and the two runs below.
**Chosen:** Retain the last N intervals. FramePass binds the scene's tick
directly so ScenarioMeasurement can recognize it via the delegate target.
Keep this binding when adding frame benchmarks. The first measured submission
sets the lower ID bound, excluding setup and warm-up even when still pending.
Read through completedFrame after each tick and again after one final drain.
Convert TimeSpan ticks before sorting. Art tracks pending status by submission
slot so both maxima include their own delayed samples.

## T6 · 2026-12-20 · Benchmark completion reporting

Renderer and sprites-load JSON use submittedFrame for CPU, draws, batches,
sprites and unfinishedFrames (fences unsignalled immediately after submission,
including the new frame). completedFrame identifies frameTimeMilliseconds,
zero before any completion. Draining updates only the timing pair. Creation
already logs FramesInFlight. peak-unfinished-frames includes scene warm-up.
Render/PublicAPI.Unshipped.txt adds CompletedFrameTime so CLI can recover
intermediate durations. CLI uses internal bindings and existing Counts.

Release econ bench engine-render --json, RTX 3090, default depth 2, both
scenarios passed on each backend. D3D12 sprites-load median/p99/max
2.778/3.8495/4.5653 ms, 0 bytes. Last tick submitted and completed 1068,
unfinished 1, CPU 2.901 ms, frame 3.39 ms, 8 calls and batches, 100000 sprites.
Vulkan 2.8027/3.7604/4.4218 ms, 0 bytes. Peak unfinished was 1 on both,
meeting the owner's positive count check. For two simultaneous unfinished
submissions see T4's heavy scene. 21 focused CLI rendering tests passed,
including SpritesLoadScenario_StartedAndTicked and both art tests.
Fast check GREEN in 46.5s after moving sprite timing to its own partial file.

### Decision: Keep two frames in flight (T7, 2026-12-20)

**Sources:** T1 experiment repeated with games closed (GPU 8% before the run),
same agent job, machine and D3D12. Local disposable clones at 711fe5ca and
2d024a29, with T1's temporary instrumentation. On the latter apply the sample
field and report assignment edits to SpritesLoad.Timing.cs. Release econ bench
engine-render --json, sprites-load only, 2560 x 1440. All reported 106,100,000
sprites (100,000 moving sprites, 60 warmups + 1,001 measured). Dropped a trial
outside the job. Verified CPUs 16–31 in all recorded JSON.

| Renderer | Slots | CPU submit median / p99 / max ms | Completion median / p99 / max ms | Bytes |
|---|---:|---|---|---:|
| Serial | 1 | 2.3918 / 3.4002 / 3.7183 | 4.0398 / 5.5617 / 6.1247 | 0 |
| Serial | 2 | 2.4008 / 3.3791 / 3.7202 | 4.1146 / 5.6092 / 6.2008 | 0 |
| Serial | 3 | 2.5044 / 3.4052 / 4.4623 | 4.1871 / 5.8017 / 6.5922 | 0 |
| Pipelined | 1 | 5.7778 / 9.7072 / 19.4207 | 7.6165 / 12.4024 / 21.5164 | 0 |
| Pipelined repeat | 1 | 5.6766 / 9.8847 / 22.7344 | 7.5630 / 13.2973 / 24.0007 | 0 |
| Pipelined | 2 | 2.3816 / 2.7967 / 4.8237 | 2.6860 / 3.3613 / 4.8812 | 0 |
| Pipelined | 3 | 2.3731 / 3.0106 / 4.1966 | 2.6758 / 3.4955 / 4.2162 | 0 |

**Options:** One slot prevents overlap and missed all three default limits
twice. Its CPU regression merits profiling if used for gameplay. Three allows
one more frame of queueing for a 0.0102 ms median gain over two in this run,
with a lower maximum but higher p99.
**Chosen:** Two. It cuts median completion interval about 35% from serial
at the same setting and meets all three limits with zero managed bytes.
No baseline, budget, API or production changes.

## T7 · 2026-12-20 · Allocation and performance proof

Extended nine warmed loops and added PresentSprites_AfterWarmup_AllocatesNothing
at 1, 2 and 3. Covers clear, readback, camera, sprites, sorting, passes,
report and completion lookup, concurrent picture writing, texture loading,
staging and writes, and window presentation. A temporary object allocation
in EndFrame failed all 30 cases (384 bytes over 16 window frames). Removed
the mutation. 50 focused renderer tests passed, including the watcher byte
and 50-frame bounds checks in Submissions_KeepTheConfiguredBound, plus 10
unchanged TestMod.Presentation tests.

Default JSON ended on submitted and completed 1067, one unfinished at submit,
eight draws and batches, 100,000 sprites. Peak unfinished was one in this
workload. HeavySubmissions_AtTwo_OverlapAnUnfinishedFence proved overlap.
Heavy frame 4.090 ms versus 0.095 ms CPU at the lowest CPU reading, above 8x.
D3D12 fence probe signed watcher minus poll median / maximum 4.7 / 370.8 µs
here, alongside T1's 3.3 / 509 µs during gaming. This measures relative
observation delay including scheduling. Hardware timestamps remain unavailable.
Fast check GREEN in 34.5s. Public API review note unchanged from T4 and T6.

Local full check in the agent job at 9865d6c4 passed in 879.8s (build 44.9s, tests 830.7s, guard 4.2s). The only review note was the Render public API for frame identifiers, queue depth, draining and completed times described in T4 and T6.

## Adversary round 1 · 2026-12-20

FIX FIRST on 36e4d8c2. Independent full gate GREEN in 892.8s. Two mutations
survived 195 renderer, 32 rendering CLI and 18 measurement tests. Returning
_latestTime for every valid lookup and retiring through _submitted at depth
three each escaped detection. Direct probes failed with the mutations and
passed on original D3D12 and Vulkan. T8 covers both gaps. No production
failure reproduced. The only review note remains the API additions.

## T8 · 2026-12-20

CompletedFrameTime_AfterSlotReuse saves four distinct drained intervals at
depth three, checks IDs 2 through 4 exactly and rejects 1 and 5. Returning
_latestTime instead failed on frame 2 (expected 13.0495 ms, got 31.9621 ms).
HeavySubmissions_AtThree requires three unsignalled fences after slot reuse.
Draining through _submitted at depth three failed (expected 3, got 1).
Chose the existing heavy draw over a new handoff hook to exercise real fences.
The slow test stops at its first success to limit software rendering cost.
Both new tests and HeavySubmissions_AtTwo passed on original D3D12 and Vulkan.
No production changes or new review notes. The API note remains from T4 and T6.
Fast checks GREEN in 33.6s and 65.6s. Release econ bench engine-render --json
passed both scenarios. Sprites-load completed frame 1068, one unfinished at
submission, median 2.7852 ms and zero allocated bytes.

## 2026-12-20 UTC - Windows CI follow-up

Local full check on 0c73279c GREEN in 864.9s. Hosted 50598265476
passed Linux and macOS but Windows reported one blocked frame instead
of zero in TimesAFrameBlockedOnTheTextureHandoff twice, once within
the nested public API check. No Windows trail was produced. T9 addresses
the real contention before the branch is handed over.

### Decision: How to hand off staged rows without waiting (T9, 2026-12-20)

**Options:** The shared monitor serialized recording, cancellation and retirement
with worker queue updates. A failed TryEnter counted one wait then called Enter.
Skipping a busy monitor could indefinitely delay ready rows or the return of
the last block. A single producer and consumer can instead share a bounded
ring with one extra preallocated batch for cancelled rows and one wake event.

**Sources:** Windows CI 50598265476 reported 1 instead of 0 twice in
TimesAFrameBlockedOnTheTextureHandoff, including the nested check. It cannot
locate the particular acquisition. Holding the worker gate for 3 seconds in
TextureSubmissions_WhileWorkerGateIsHeld reproduced 1 instead of 0 on recording.
With the ring it recorded, cancelled, retried and retired while still held.

**Chosen:** Publish the count after unmapping and removing finished input.
Retry a cancelled batch first since it already fits one frame. Each chunk
owns one block until its fence retires, so the worker always has space for
the block it holds. Returning blocks publishes free flags before signalling.
One wake suffices for multiple returns because the worker rechecks every
block and drains available work before sleeping. Shutdown signals and joins
before releasing the event and buffers.

## T9 - 2026-12-20 - Windows texture handoff

The original zero-wait assertion is unchanged. Explicit CreateTexture and
WriteTexture calls inside an open frame can still contend on the input
queue, and now count failed TryEnter calls. Loader requests do not count.
TextureRequest_DuringAFrame_CountsAnActualQueueWait failed with counting
disabled. The protocol assumes one recording at a time and one worker.
More producers or concurrent recordings would need new ownership rules.
118 focused renderer tests passed including TextureLoadTests, texture
writes, cancellation and pixel readback, frame reports, allocation tests
and window targets. Fast check GREEN in 47.8s after an initial unrelated
CLI help test took 5.3s. No new public API declarations or review notes.
Release econ bench engine-render --json passed both scenarios with zero allocated bytes. Art-load completed frame 1368 with zero blocked handoffs.

## Adversary round 2 · 2026-12-20

SHIP on both round-one findings at 0c73279c. Independent confirmation of
T8 failed as intended when the latest interval replaced historical timing
(frame 2 expected 13.0628 ms, got 32.0048 ms) and when depth three drained
every prior frame (three expected, one observed). Both restored tests passed
on D3D12 and Vulkan. Fast check green in 35.6s after two CLI help timeouts
and one reproduction of the handoff issue. T9 separately addresses that CI
failure and was outside the two-finding review.

Final verification at 3ad19e0e after T9, under Enter-AgentJob:
pwsh -NoProfile -File scripts/check.ps1 -Full GREEN in 872.6s. Build 45.8s,
all tests 822.8s, guard scan 4.0s. The review note covers the frame report
identifiers, unfinished count, explicit wait and completion lookup, needed
to attribute timings and consume every result. CI passed on all three
systems including the trail comparison, native AOT and multiplayer.
https://github.com/tgg12321/economicon/actions/runs/50674291807
