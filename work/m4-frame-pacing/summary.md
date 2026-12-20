# Next picture starts before last ends

## For the owner
**What changed for you:**
- The computer can prepare the next picture while the graphics card draws.
- The typical time between pictures fell from 4.11 to 2.69 ms in the sprite test.
- Drawing uses no extra managed memory per frame after warm-up.

**Before you merge:**
- Keep the default of two frames. Choosing one was slower than before.

## Details

The renderer starts the next frame without waiting for the last submission.
At capacity it retires the oldest slot. A background thread observes GPU
fences in order. Completion intervals include observer scheduling delay.
The default stays at two slots. No package, baseline or timing limit changed.

### Evidence

Release, D3D12, RTX 3090, 100,000 sprites at 2560 by 1440. Times in ms
are median / p99 / maximum between observed completions. These are T7
comparisons with the game closed. See progress.md for CPU timings and
the earlier busy-machine runs.

| Slots | Serial | Overlapping renderer | Managed bytes per frame |
|---|---|---|---:|
| 1 | 4.04 / 5.56 / 6.12 | 7.62 / 12.40 / 21.52 | 0 |
| 2 | 4.11 / 5.61 / 6.20 | 2.69 / 3.36 / 4.88 | 0 |
| 3 | 4.19 / 5.80 / 6.59 | 2.68 / 3.50 / 4.22 | 0 |

Two slots met 4 / 6.9 / 13.9 ms with a 35% lower median. The third slot
saved 0.01 ms median with higher p99. The sprite workload showed one
unfinished submission. Separate heavy draws verified real overlap on
19 of 20 submissions at depth two and three unfinished frames after slot
reuse at depth three. The heavy frame measured 4.090 ms against 0.095 ms
CPU submission time in T7. Pixel checks, presentation mod, cancellation
and disposal tests passed. The post-T9 rendering benchmarks passed with
zero managed bytes and art-load reported no blocked handoffs.

Run from the repository root in PowerShell.

~~~powershell
. ./scripts/agent-job.ps1
Enter-AgentJob
dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json
dotnet test tests/Economicon.Render.Tests -c Release
pwsh -NoProfile -File scripts/check.ps1 -Full
~~~

Use SubmittedFrame for current draw counts and CPU time. CompletedFrame
identifies the latest finished interval, initially zero. UnfinishedFrames
counts outstanding work at submission, including the newly submitted
frame if still pending. See the sprites-load report in the JSON above.

### Decisions and assumptions

- A1 uses a watcher to poll while busy and sleep when empty. Blocking SDL waits could serialize D3D12 submissions.
- A2 cycles sprite transfer and destination buffers through SDL to preserve earlier frames.
- A3 reserves one upload block per slot plus one spare, 6 MiB at the default.
- A4 reports the latest finished interval beside the submission and supports an explicit drain.
- A5 tracks the active uploader so cleanup after shutdown can release unfinished writes.
- A6 retains one interval per slot. Benchmarks consume new IDs in order and drain the tail once.
- T7 keeps two slots on measured throughput and queue depth.
- A7 passes staged rows through a bounded ring. The frame owns cancelled retries and signals returned blocks.

### Review and follow-up

Round one found two untested failures. Round two confirmed both fixes
and returned SHIP. No disagreements or parked questions. A separate
Windows CI failure exposed contention handing off texture rows. T9 fixed
it without changing the original zero-wait assertion. A controlled test
held the worker lock during recording, cancellation, retry and retirement.
A positive control checks that explicit texture requests during a frame
still report input queue waits.

Follow up on the depth-one CPU regression before using it for gameplay.
The watcher uses CPU while work is outstanding and can stall shutdown
if a fence never signals. Real device loss and native leaks were not tested.
SDL cycling can increase native storage. A different producer or recording
model would need new ownership rules.

The sole guard note was Render/PublicAPI.Unshipped.txt. Frame identifiers,
unfinished count, explicit waiting and historical timing let callers
match timing to completed work. Local full check **GREEN in 872.6s**.
[Hosted verification of the final code](https://github.com/tgg12321/economicon/actions/runs/50674291807)
passed on Windows, macOS and Linux, including cross-platform comparison.
