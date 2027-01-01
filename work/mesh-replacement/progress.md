# Mesh replacement, 2026-12-31

## Measurement

Windows, Intel Core Ultra 7 355, Intel Graphics, SDL Direct3D 12, .NET 10 Release.
The slow timing test runs eight cases in about 36 seconds.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '4'
dotnet test tests/Mercator.Render.Tests -c Release -m:1 --filter FullyQualifiedName~MeshReplacementTimingTests --logger "console;verbosity=detailed"
```

Each case draws to a 2560×1440 offscreen target with two frames in flight and a 16 MiB upload allowance.
After the initial upload and warmup it runs 720 frames paced at 180 Hz. It requests 30 replacements per
second, keeping one pending at most. The control draws one triangle without replacements. The other cases
replace one triangle or an indexed grid, with zero or two extra CPU workers. Slower devices can finish
fewer frames in the time available. The timer excludes pacing and includes requesting a change through
the return from EndFrame. Worker overlap, GC pauses and waits occur inside those intervals and cannot be
added to them. The locks measured are the renderer's preparation and fence gates. SDL's internal waits
are included in its calls.

## Frame times

Paired runs of the grid measurement, in milliseconds. The last column counts the two streams created
during each run, excluding initial setup. The two largest runs completed 118 and 119 replacements
before the change. All other replacement runs completed 120.

| Triangles | Extra workers | Median before → after | p99 before → after | Max before → after | Buffers before → after |
| --- | --- | --- | --- | --- | --- |
| Control | 0 | 0.166 → 0.132 | 0.846 → 0.714 | 1.850 → 1.571 | 0 → 0 |
| Control | 2 | 0.168 → 0.151 | 0.350 → 0.396 | 2.321 → 1.443 | 0 → 0 |
| 1 | 0 | 0.191 → 0.154 | 1.951 → 1.064 | 4.614 → 8.534 | 240 → 2 |
| 1 | 2 | 0.214 → 0.166 | 1.843 → 0.374 | 1.915 → 0.724 | 240 → 2 |
| 34,000 | 0 | 0.191 → 0.172 | 1.691 → 0.758 | 3.488 → 2.532 | 240 → 2 |
| 34,000 | 2 | 0.167 → 0.179 | 1.795 → 0.547 | 4.646 → 1.254 | 240 → 2 |
| 625,000 | 0 | 0.172 → 0.168 | 4.669 → 0.658 | 7.622 → 1.984 | 236 → 2 |
| 625,000 | 2 | 0.194 → 0.170 | 5.771 → 0.361 | 6.901 → 0.771 | 238 → 2 |

The 8.534 ms outlier did not follow retirement. Submission took 0.869 ms and no measured worker
operation, GC pause or fence wait overlapped it. The remainder was unresolved. The timing report
now splits the full frame including work before and after submission. The frame budget is 6.9 ms
at 144 Hz and twice that for an individual frame.

Two further whole-project runs both passed 482 tests. They also caught frames beyond that budget.
In the first, a 16.572 ms large-grid frame spent 13.149 ms in setup and queueing. In the second,
a 41.379 ms one-triangle frame spent 41.248 ms after submission returned. A 126.820 ms large-grid
frame spent 124.108 ms in setup and queueing, including a 64.451 ms fence wait, while the packing
worker also took 133.057 ms. No buffer creation or GC pause overlapped any of those three frames.
The longest submission mean after retirement in these runs was 0.185 ms. One run needed a third
buffer for 34,000 triangles. The store declines a handle whose fence is still outstanding.
The timing test now links the [existing frame thread counter](../../src/Mercator.Host/ThreadProcessorTime.cs)
to report estimated CPU time separately where Windows provides it. These measurements cannot
attribute a gap between CPU and wall time to a particular scheduler or driver action.

With the counter enabled, a later 34,000-triangle run took 92.115 ms in its worst frame, with
0.421 ms of estimated frame-thread CPU time, 90.643 ms elapsed during recording and 0.001 ms
recording uploads. With two extra workers the same size took 669.416 ms, including 668.954 ms
waiting for a frame in flight and 0.475 ms of estimated CPU time. That case ran 416 frames and
70 replacements in 5.433 s before the time cap. Neither outlier overlapped creation or GC.
The eight cases finished in 44.5 s. The CPU reading is an estimate and can exceed wall time on
short frames. It was unavailable for the earlier outliers. A follow-up would need to separate GPU
completion from the time the watcher took to run and publish the fence. The original 45–63 ms
stalls on the other setup cannot be attributed from these runs.

The final whole-project run did reproduce that range **without any replacements**. The quiet
control reached 50.203 ms including 49.800 ms waiting for a frame in flight. With two workers
it reached 49.203 ms including 48.702 ms waiting. The busy triangle reached 62.698 ms including
59.628 ms waiting, 1.984 ms submitting and 0.001 ms entering gates. A worker was creating a
buffer for 60.043 ms of that frame. The quiet 34,000-triangle case reached 50.850 ms including
50.293 ms waiting with no concurrent creation. Overlap alone does not demonstrate a lock in SDL.
The busy large grid finished 120 replacements with a 0.132 ms median, 0.634 ms p99 and 0.849 ms
maximum. All cases ran 720 frames. Each replacement case created two to four buffers in total.
The machine's background load varied substantially, so individual maxima are not repeatable.

## Findings and choice

The [mesh upload](../../src/Mercator.Render/MeshVersion.cs) already uses
[shared staging blocks](../../src/Mercator.Render/TextureUploads.cs). The new resources were the vertex
and index buffers. In the quiet one-triangle case the slowest frame took 4.614 ms. Submission took
4.477 ms, retirement 0.004 ms and entering the gates 0.002 ms. No buffer creation, packing, staging
copy, fence wait or GC pause overlapped it. Submissions following retirement averaged 1.416 ms against
0.070 ms otherwise. For the busy large grid the same comparison was 3.562 against 0.144 ms.

The [earlier Direct3D 12 investigation](../m4-frame-bench/progress.md#L1905) describes cleanup inside
submission. The local ppy.SDL3-CS 2026.1002.1 README and XML contain no GPU contract and no SDL GPU
header or backend source was available. The timings identify the cost of buffer turnover at submission.
They do not isolate a particular driver operation.

Keeping only the current shape would allow writes while an older draw still reads it. As the
[cycling notes](../m4-control-screenshots/progress.md#L331) describe, SDL cycling can select a new
backing buffer during a multi-frame copy. Each replacement therefore takes private handles.
A retired handle is eligible only after the last submission that could have read it has retired.
An open frame keeps displaced versions until submission or cancellation. Workers take handles under a
worker-only lock. The frame publishes them without taking that lock. Shutdown stops preparation and
drains submissions before releasing the store.

Per renderer, two handles per power-of-two byte size through 16 MiB for each of vertices and indices
keep less than 128 MiB of requested GPU storage, including handles still waiting for fences. Larger
or excess handles go back to SDL. Live streams can round up to less than twice their requested size.
Driver overhead, shared staging, active shapes and pending work are separate.

GPU reuse alone reduced the busy large grid's mean submission after retirement to 0.103 ms. Its worst
frame still took 3.946 ms including a 3.398 ms GC pause. Packing allocated fresh arrays for every
replacement. Keeping one private copy per renderer after staging caps spare array payload at 32 MiB,
without retaining a second copy per mesh. The upload worker hands it back only after the last byte.
The asynchronous request and version objects still allocate per replacement. Drawing and retirement
allocate zero managed bytes after warmup.

## Tests

Before reuse the 32-replacement test counted 68 GPU buffers instead of four. Growing and shrinking
created eight instead of four, the draw-fence case created eight instead of six, and overflowing one
size class created twelve instead of eight. Packing two changes allocated 472 bytes instead of zero.
The tests also check pixels, both size cutoffs and a refused index allocation after taking a spare
vertex buffer. Existing tests cover shutdown during preparation and submission, cancellation and
disposal after a mid-frame drain.

Release runs passed all 448 fast tests and all 482 tests in Mercator.Render.Tests, including the
final run with CPU timing. No other test project ran. The refusal test makes the native creation
call return null. Physical device loss, software rendering and other GPU backends were not exercised.
