# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the sixteen *Done when* items of goal.md as outcomes, and 10 tasks whose acceptance
criteria trace back to them.

**Why 10 and not 6 to 8.** Sixteen *Done when* items; goal.md asks for the spike and each implementation as
separate tasks (*Risks and unknowns*, context size); and the lane-wait work unblocks in three stages (world and
stores, then entities, then the analyzers), which cannot share a task without one stage holding back another.

Order and why (goal.md, *Approach*):

1. **T1** is the spike: a throwaway pool and ordered reduction timed on the `jobs-load` shape with 1 and 8
   threads, two ways to wait and wake, two chunk sizes, and a worker zero-allocation check that is shown to
   catch a closure. It retires three risks before any public surface exists: the 8-to-1 ratio on a busy PC,
   waiting without sleeping, and zero bytes on workers. Its decision records (wait and wake, passing a chunk's
   work, holding partials, what "thread count" counts, the `jobs-load` chunk size, the worker allocation
   check) are what T2 and T3 build on.
2. **T2 and T3** build the public scheduler: the pool, the loop, chunk streams, failures and disposal first;
   then the ordered reduction and many callers on one pool, so the shared-pool test lands with the scheduler
   and not with the first world (*Risks*, many callers).
3. **T4** puts the scheduler to use from outside `Economicon.Core`: `jobs-load` with its ratio check and
   baselines, `econ`'s default thread count and `info --json`, and TestMod's reduction through the public API.
4. **T5 and T6** are the M0 thread follow-ups: the worker's number and the job's log context passed explicitly
   from the start (*Risks*, per-thread state), then the log's writer thread. **T7** is the diagnostics cost
   model. T5, T6 and T7 each re-run `diag-load` against its stored baseline, so a slowdown from the profiler
   or log changes is seen in the task that caused it, not at the end.
5. **T8, T9 and T10** are the lane-wait work, last: the world wiring, two worlds on one pool, the stores sweep
   and TestMod's system (needs `m1-world-schedule` and `m1-table-stores-hashing`); `core-load` at any size and
   its full-size sweep (needs `m1-entities`); the 8-world diagnostics measurement, the budget question, the
   six-rules build (needs `m1-determinism-analyzers`) and the sibling game repo's gate.

**Lane waits.** On 2026-12-09 `origin/main` is at `d06abd0` (the empty `Economicon.Sim` project); none of
`m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities` or `m1-determinism-analyzers` is on it. T8 to
T10 are planned unblocked and each starts by merging `origin/main`: if the child it needs is not there, the
session sets `blocked_by` to "waits on `<child>` reaching main" and stops or works another task (goal.md,
*Waiting on other lanes*). A later session that finds such a `blocked_by` fetches, checks whether the child
has landed, and clears it if so. No stand-in world, store or `core-load` is built to fill a wait.

**Owner's questions.** None is parked at planning. One is known to come: the diagnostics budget's number,
proposed by T10 from its measurements (goal.md, *Owner decides*); no number goes into code before the answer.
A missed 8-to-1 ratio (T1, T4) or a `diag-load` miss (T5 to T7) would be parked with measurements, not tuned
around, re-recorded or loosened.

**Files the plan expects to change outside `src/` and `tests/` code:** `src/**/PublicAPI.Unshipped.txt`
(granted by goal.md), `benchmarks/baselines.jsonl` (new rows only: `jobs-load` at 1 and 8 threads, the three
8-world variants; no existing row is re-recorded). No process file is needed by any task.

Four assumptions are logged in questions.md (A1 to A4).

## T1: the spike (2026-12-09)

**Result: the public surface can go ahead as designed.** With 8 threads an ordered reduction over 1,000,000
elements takes 0.14 to 0.34 of its 1-thread time at every chunk size from 1,024 to 65,536 when calls follow
each other, as `econ bench` runs ticks (`ScenarioMeasurement.cs:52`), against the limit of 0.5: no miss to
park. Every one of the 120 measured
configurations folded to the same bits as a sequential fold over the same chunks. Nothing in `src/` or
`tests/` changed; the prototype is `tmp/t1/spike/` (git-ignored, questions.md A2: `Pool.cs`, `Jobs.cs`,
`Program.cs`, built with `dotnet build tmp/t1/spike/Spike.csproj -c Release -o tmp/t1/out`, run with
`dotnet tmp/t1/out/Spike.dll time|chunk|idle|alloc|pass`). Gate: `GREEN in 6.2s` before and after.

**What was measured.** A fixed pool (threads made in the constructor; no `Parallel`, `Task.Run`, .NET thread
pool or `Thread.Sleep`), chunks claimed from one shared counter, each chunk's partial written to a slot of
its own, the caller folding the slots in chunk order with a combine that is neither associative nor
commutative (`(folded >> 1) + partial`, checked). Two chunk bodies, both over the same 1,000,000 `long`s:

- **draw**: per element one draw from the chunk's own `RandomSource.ForChunk` stream, one `Fixed64` multiply
  and a checked add, which is the body design 4.5 and the sweep item of goal.md describe (3.2 ns an element);
- **sum**: a checked add per element (0.2 ns an element), the lightest body there is, so the one where waking
  workers weighs most.

Mode **A**: the thread count counts the calling thread, which runs chunks beside N − 1 workers. Mode **B**:
N workers and the caller only waits. `seq` is the same job with no pool. A spin round is one read of the job
counter and `Thread.SpinWait(8)`: 101 to 314 ns a round depending on what else was running, so 64 rounds was
7 to 20 us and 640 rounds 65 to 200 us.

**Machine.** Ryzen 9 9950X3D, Windows 11, .NET 10 Release, `TieredCompilation` off as the engine builds.
Processors allowed: 16-31 (mask 0xFFFF0000, the agent job), priority BelowNormal, so 8 threads sit on 8 cores'
16 logical processors. What else was running: 7 to 8 `claude` sessions (the other M1 lanes) in the same job;
processors 16-31 were at 5 % when the first grid started and at 100 % when it ended (other lanes' builds and
tests: 72 `dotnet` and 10 `testhost` processes at one sample); the game processors 0-15 were at 7 to 20 %.
Each number below is from 3 passes (5 for the chunk sweep) interleaved over all configurations, pooled.

**Grid 1: wait and wake, mode, gap between calls** (draw: 300 measured ticks a pass, sum: 1500; a third of
that with a 2000 us gap). `gap` is serial work the caller does between two calls, so workers run out of spin.
8-to-1 is against one thread of the same mode, chunk size and gap.

| body | mode | wait | chunk | chunks | threads | gap us | median us | p99 us | max us | cpu ms/tick | pass medians us | 8-to-1 |
|------|------|------|------:|-------:|--------:|-------:|----------:|-------:|-------:|------------:|-----------------|-------:|
| draw | seq | - | 1024 | 977 | 1 | 0 | 3419.6 | 6810.3 | 10683.3 | 4.01 | 3231 / 3447 / 5479 |  |
| draw | A | - | 1024 | 977 | 1 | 0 | 3321.6 | 6185.9 | 7027.1 | 3.77 | 3255 / 4313 / 3327 |  |
| draw | A | block (Monitor) | 1024 | 977 | 8 | 0 | 824.7 | 965.3 | 1010.9 | 6.02 | 748 / 827 / 846 | 0.248 |
| draw | A | block (event per worker) | 1024 | 977 | 8 | 0 | 815.4 | 924.9 | 1090.3 | 6.30 | 819 / 754 / 797 | 0.245 |
| draw | A | spin 64 rounds then block | 1024 | 977 | 8 | 0 | 655.9 | 740.5 | 920.0 | 5.14 | 655 / 655 / 657 | 0.197 |
| draw | A | spin 644 rounds then block | 1024 | 977 | 8 | 0 | 655.9 | 806.6 | 1124.3 | 5.09 | 654 / 712 / 565 | 0.197 |
| draw | seq | - | 4096 | 245 | 1 | 0 | 3305.5 | 5546.2 | 6205.6 | 3.39 | 3289 / 3326 / 3293 |  |
| draw | A | - | 4096 | 245 | 1 | 0 | 3296.7 | 4818.4 | 6500.2 | 3.37 | 3277 / 3311 / 3288 |  |
| draw | A | block (Monitor) | 4096 | 245 | 8 | 0 | 830.4 | 992.2 | 1114.7 | 6.37 | 825 / 836 / 829 | 0.252 |
| draw | A | block (event per worker) | 4096 | 245 | 8 | 0 | 826.4 | 964.4 | 1007.4 | 6.41 | 825 / 828 / 827 | 0.251 |
| draw | A | spin 64 rounds then block | 4096 | 245 | 8 | 0 | 802.5 | 936.6 | 978.6 | 6.09 | 802 / 814 / 723 | 0.243 |
| draw | A | spin 644 rounds then block | 4096 | 245 | 8 | 0 | 710.0 | 813.6 | 886.8 | 5.47 | 624 / 741 / 711 | 0.215 |
| draw | seq | - | 16384 | 62 | 1 | 0 | 3386.3 | 6286.6 | 6528.5 | 4.22 | 3239 / 6178 / 3389 |  |
| draw | A | - | 16384 | 62 | 1 | 0 | 3601.5 | 7012.5 | 30037.1 | 4.53 | 3222 / 6116 / 3547 |  |
| draw | A | block (Monitor) | 16384 | 62 | 8 | 0 | 790.2 | 963.5 | 1074.7 | 6.06 | 804 / 776 / 805 | 0.219 |
| draw | A | block (event per worker) | 16384 | 62 | 8 | 0 | 760.7 | 904.2 | 965.1 | 5.89 | 761 / 754 / 845 | 0.211 |
| draw | A | spin 64 rounds then block | 16384 | 62 | 8 | 0 | 842.7 | 1452.2 | 4272.5 | 6.23 | 867 / 743 / 845 | 0.234 |
| draw | A | spin 644 rounds then block | 16384 | 62 | 8 | 0 | 743.3 | 1601.9 | 2793.4 | 6.20 | 843 / 703 / 736 | 0.206 |
| draw | seq | - | 65536 | 16 | 1 | 0 | 3888.6 | 6909.1 | 15310.3 | 4.53 | 5291 / 6113 / 3400 |  |
| draw | A | - | 65536 | 16 | 1 | 0 | 4065.6 | 11880.7 | 29992.9 | 4.53 | 5928 / 3341 / 3486 |  |
| draw | A | block (Monitor) | 65536 | 16 | 8 | 0 | 878.8 | 1365.6 | 3048.2 | 5.71 | 934 / 868 / 874 | 0.216 |
| draw | A | block (event per worker) | 65536 | 16 | 8 | 0 | 870.4 | 3003.7 | 7939.3 | 5.59 | 1073 / 854 / 870 | 0.214 |
| draw | A | spin 64 rounds then block | 65536 | 16 | 8 | 0 | 865.4 | 1911.6 | 13899.7 | 6.48 | 1022 / 849 / 864 | 0.213 |
| draw | A | spin 644 rounds then block | 65536 | 16 | 8 | 0 | 849.8 | 1470.3 | 1945.7 | 6.77 | 915 / 845 / 847 | 0.209 |
| draw | B | block (Monitor) | 4096 | 245 | 1 | 0 | 3459.0 | 6558.7 | 10655.2 | 4.11 | 5399 / 3419 / 3332 |  |
| draw | B | block (Monitor) | 4096 | 245 | 8 | 0 | 805.7 | 940.8 | 1028.7 | 6.02 | 794 / 776 / 836 | 0.233 |
| draw | B | block (event per worker) | 4096 | 245 | 1 | 0 | 3471.6 | 7391.2 | 26463.3 | 4.15 | 3971 / 3355 / 3395 |  |
| draw | B | block (event per worker) | 4096 | 245 | 8 | 0 | 824.1 | 866.3 | 971.1 | 5.97 | 692 / 822 / 828 | 0.237 |
| draw | B | spin 64 rounds then block | 4096 | 245 | 1 | 0 | 3466.3 | 7199.8 | 16035.4 | 4.36 | 3419 / 3412 / 5484 |  |
| draw | B | spin 64 rounds then block | 4096 | 245 | 8 | 0 | 741.1 | 923.3 | 993.9 | 5.80 | 678 / 742 / 754 | 0.214 |
| draw | B | spin 644 rounds then block | 4096 | 245 | 1 | 0 | 3436.6 | 6534.4 | 14053.3 | 4.24 | 3346 / 4517 / 3442 |  |
| draw | B | spin 644 rounds then block | 4096 | 245 | 8 | 0 | 671.4 | 1223.3 | 3564.7 | 5.66 | 665 / 758 / 633 | 0.195 |
| draw | A | - | 4096 | 245 | 1 | 100 | 3331.2 | 6376.8 | 6512.9 | 3.91 | 3278 / 3389 / 3312 |  |
| draw | A | block (Monitor) | 4096 | 245 | 8 | 100 | 783.5 | 1848.3 | 3690.9 | 6.56 | 760 / 809 / 765 | 0.235 |
| draw | A | block (event per worker) | 4096 | 245 | 8 | 100 | 762.7 | 3741.8 | 16108.8 | 6.35 | 824 / 774 / 746 | 0.229 |
| draw | A | spin 64 rounds then block | 4096 | 245 | 8 | 100 | 819.3 | 1069.6 | 1109.5 | 6.77 | 886 / 823 / 759 | 0.246 |
| draw | A | spin 644 rounds then block | 4096 | 245 | 8 | 100 | 655.4 | 868.4 | 1110.9 | 6.25 | 655 / 765 / 607 | 0.197 |
| draw | A | - | 4096 | 245 | 1 | 2000 | 3332.0 | 6364.3 | 6653.4 | 5.99 | 3224 / 5667 / 3321 |  |
| draw | A | block (Monitor) | 4096 | 245 | 8 | 2000 | 978.0 | 1134.7 | 1209.6 | 8.70 | 1010 / 845 / 993 | 0.294 |
| draw | A | block (event per worker) | 4096 | 245 | 8 | 2000 | 987.0 | 1140.0 | 1206.0 | 9.69 | 1011 / 902 / 1001 | 0.296 |
| draw | A | spin 64 rounds then block | 4096 | 245 | 8 | 2000 | 996.7 | 1149.3 | 1360.8 | 8.75 | 1012 / 892 / 1004 | 0.299 |
| draw | A | spin 644 rounds then block | 4096 | 245 | 8 | 2000 | 1004.7 | 3708.0 | 13502.1 | 10.26 | 1014 / 938 / 1004 | 0.302 |
| sum | seq | - | 1024 | 977 | 1 | 0 | 211.9 | 348.2 | 3425.5 | 0.24 | 208 / 220 / 210 |  |
| sum | A | - | 1024 | 977 | 1 | 0 | 215.7 | 338.0 | 519.6 | 0.25 | 213 / 215 / 331 |  |
| sum | A | block (Monitor) | 1024 | 977 | 8 | 0 | 62.3 | 86.3 | 143.4 | 0.45 | 61 / 63 / 63 | 0.289 |
| sum | A | block (event per worker) | 1024 | 977 | 8 | 0 | 66.5 | 89.6 | 135.0 | 0.46 | 66 / 63 / 70 | 0.308 |
| sum | A | spin 64 rounds then block | 1024 | 977 | 8 | 0 | 53.2 | 69.6 | 148.1 | 0.42 | 54 / 51 / 55 | 0.247 |
| sum | A | spin 644 rounds then block | 1024 | 977 | 8 | 0 | 51.0 | 62.0 | 133.4 | 0.42 | 49 / 56 / 50 | 0.236 |
| sum | seq | - | 4096 | 245 | 1 | 0 | 218.2 | 317.5 | 411.5 | 0.23 | 202 / 254 / 213 |  |
| sum | A | - | 4096 | 245 | 1 | 0 | 252.8 | 330.9 | 1054.1 | 0.25 | 202 / 254 / 313 |  |
| sum | A | block (Monitor) | 4096 | 245 | 8 | 0 | 68.3 | 149.7 | 1457.7 | 0.38 | 62 / 66 / 86 | 0.270 |
| sum | A | block (event per worker) | 4096 | 245 | 8 | 0 | 63.2 | 105.9 | 392.1 | 0.35 | 60 / 59 / 84 | 0.250 |
| sum | A | spin 64 rounds then block | 4096 | 245 | 8 | 0 | 44.6 | 95.5 | 835.5 | 0.40 | 42 / 44 / 56 | 0.176 |
| sum | A | spin 644 rounds then block | 4096 | 245 | 8 | 0 | 51.3 | 296.1 | 2647.7 | 0.49 | 45 / 51 / 60 | 0.203 |
| sum | seq | - | 16384 | 62 | 1 | 0 | 218.9 | 382.2 | 11150.3 | 0.25 | 200 / 256 / 234 |  |
| sum | A | - | 16384 | 62 | 1 | 0 | 271.3 | 457.2 | 1781.0 | 0.27 | 200 / 321 / 271 |  |
| sum | A | block (Monitor) | 16384 | 62 | 8 | 0 | 68.6 | 121.5 | 8043.8 | 0.38 | 65 / 66 / 85 | 0.253 |
| sum | A | block (event per worker) | 16384 | 62 | 8 | 0 | 61.3 | 104.5 | 2920.1 | 0.44 | 58 / 58 / 76 | 0.226 |
| sum | A | spin 64 rounds then block | 16384 | 62 | 8 | 0 | 40.0 | 132.4 | 14949.9 | 0.35 | 34 / 39 / 60 | 0.147 |
| sum | A | spin 644 rounds then block | 16384 | 62 | 8 | 0 | 42.1 | 355.7 | 32438.8 | 0.47 | 42 / 34 / 72 | 0.155 |
| sum | seq | - | 65536 | 16 | 1 | 0 | 270.4 | 551.4 | 30691.4 | 0.29 | 201 / 338 / 374 |  |
| sum | A | - | 65536 | 16 | 1 | 0 | 332.4 | 935.5 | 15610.2 | 0.30 | 202 / 334 / 372 |  |
| sum | A | block (Monitor) | 65536 | 16 | 8 | 0 | 74.8 | 116.4 | 404.3 | 0.38 | 73 / 73 / 81 | 0.225 |
| sum | A | block (event per worker) | 65536 | 16 | 8 | 0 | 60.4 | 88.0 | 129.8 | 0.28 | 57 / 58 / 67 | 0.182 |
| sum | A | spin 64 rounds then block | 65536 | 16 | 8 | 0 | 46.0 | 72.3 | 149.0 | 0.39 | 43 / 46 / 48 | 0.138 |
| sum | A | spin 644 rounds then block | 65536 | 16 | 8 | 0 | 47.2 | 99.2 | 2132.0 | 0.44 | 46 / 42 / 59 | 0.142 |
| sum | B | block (Monitor) | 4096 | 245 | 1 | 0 | 238.7 | 558.5 | 4149.2 | 0.29 | 230 / 220 / 392 |  |
| sum | B | block (Monitor) | 4096 | 245 | 8 | 0 | 81.6 | 145.2 | 11411.6 | 0.44 | 79 / 75 / 105 | 0.342 |
| sum | B | block (event per worker) | 4096 | 245 | 1 | 0 | 325.3 | 473.0 | 16394.2 | 0.31 | 276 / 336 / 394 |  |
| sum | B | block (event per worker) | 4096 | 245 | 8 | 0 | 71.7 | 206.0 | 14402.3 | 0.51 | 71 / 60 / 96 | 0.220 |
| sum | B | spin 64 rounds then block | 4096 | 245 | 1 | 0 | 233.1 | 1864.3 | 22775.0 | 0.28 | 227 / 216 / 379 |  |
| sum | B | spin 64 rounds then block | 4096 | 245 | 8 | 0 | 54.9 | 142.7 | 437.8 | 0.53 | 54 / 52 / 66 | 0.236 |
| sum | B | spin 644 rounds then block | 4096 | 245 | 1 | 0 | 237.3 | 650.6 | 30366.5 | 0.50 | 236 / 218 / 295 |  |
| sum | B | spin 644 rounds then block | 4096 | 245 | 8 | 0 | 46.1 | 66.2 | 302.8 | 0.38 | 47 / 44 / 48 | 0.194 |
| sum | A | - | 4096 | 245 | 1 | 100 | 223.4 | 412.6 | 4300.1 | 0.35 | 235 / 204 / 257 |  |
| sum | A | block (Monitor) | 4096 | 245 | 8 | 100 | 80.1 | 344.7 | 31559.4 | 0.52 | 83 / 75 / 86 | 0.359 |
| sum | A | block (event per worker) | 4096 | 245 | 8 | 100 | 66.5 | 255.6 | 5187.9 | 0.55 | 62 / 65 / 78 | 0.298 |
| sum | A | spin 64 rounds then block | 4096 | 245 | 8 | 100 | 73.3 | 176.0 | 711.8 | 0.69 | 70 / 70 / 107 | 0.328 |
| sum | A | spin 644 rounds then block | 4096 | 245 | 8 | 100 | 48.4 | 94.7 | 2996.9 | 1.19 | 44 / 48 / 56 | 0.217 |
| sum | A | - | 4096 | 245 | 1 | 2000 | 210.4 | 530.5 | 2080.2 | 2.25 | 201 / 208 / 336 |  |
| sum | A | block (Monitor) | 4096 | 245 | 8 | 2000 | 110.4 | 192.6 | 235.4 | 3.03 | 108 / 107 / 122 | 0.525 |
| sum | A | block (event per worker) | 4096 | 245 | 8 | 2000 | 102.2 | 242.8 | 3319.5 | 2.69 | 109 / 100 / 100 | 0.486 |
| sum | A | spin 64 rounds then block | 4096 | 245 | 8 | 2000 | 106.3 | 309.4 | 2656.2 | 2.84 | 107 / 102 / 120 | 0.505 |
| sum | A | spin 644 rounds then block | 4096 | 245 | 8 | 2000 | 126.1 | 804.6 | 16128.8 | 4.14 | 124 / 102 / 145 | 0.599 |

`cpu ms/tick` in this grid is the process's sampled processor time and includes the caller's gap; it is only
a rough guide (the idle table below counts cycles instead). Maxima of tens of milliseconds are other lanes
taking the processors, not the pool: they appear on `seq` rows with no pool at all.

What the grid says:

- **Back to back the ratio holds with room, with either body and any wait:** draw 0.20 to 0.25, sum 0.14 to
  0.31 (mode A; mode B's worst is 0.34). 8 threads give 4 to 5 times, not 8: they share 8 cores' 16 logical processors with the other lanes.
- **Once workers have gone to sleep, waking them costs about 50 to 70 us here**, whatever the wait (gap of
  2000 us: sum 102 to 126 us against 45 to 68 back to back; draw 978 to 1005 against 710 to 830). For the
  draw body that is still 0.29 to 0.30. For the bare sum, 210 us of work in all, it is 0.49 to 0.60: a
  reduction that small is not worth a parallel call from cold. `jobs-load` runs its ticks back to back, so
  this is not the benchmark's case; it is recorded so nobody is surprised by it.
- **A short spin before blocking saves up to 30 % when calls follow each other** (sum at 4096: 45 against 63
  to 68 us; draw at 1024: 656 against 815 to 825 us; least on draw at 4096: 802 against 826 to 830 us) and
  nothing once the gap is longer than the spin.

**Grid 2: chunk size** (mode A, spin 64 rounds then block, 5 passes; run twice, the second while other lanes
took the processors to 100 %).

| body | chunk | chunks | 1 thread median us | 8 threads median us, run 1 / run 2 | p99 us, run 1 / run 2 | max us, run 1 / run 2 | 8-to-1, run 1 / run 2 |
|------|------:|-------:|-------------------:|-----------------------------------:|----------------------:|----------------------:|----------------------:|
| draw | 256 | 3907 | 3249.5 / 3402.5 | 658.1 / 726.5 | 816.6 / 1188.1 | 874.0 / 1418.0 | 0.203 / 0.214 |
| draw | 1024 | 977 | 3235.3 / 3333.4 | 649.8 / 682.5 | 1302.7 / 2083.9 | 2441.1 / 8517.3 | 0.201 / 0.205 |
| draw | 4096 | 245 | 3223.3 / 3335.0 | 803.4 / 794.8 | 1432.2 / 2493.1 | 43355.9 / 19489.8 | 0.249 / 0.238 |
| draw | 16384 | 62 | 3231.3 / 3283.6 | 842.2 / 848.5 | 1103.0 / 1161.9 | 1324.2 / 4439.1 | 0.261 / 0.258 |
| draw | 65536 | 16 | 3230.8 / 3350.8 | 847.3 / 873.6 | 1350.1 / 2350.3 | 1543.5 / 19632.7 | 0.262 / 0.261 |
| draw | 262144 | 4 | 3248.1 / 3415.3 | 1640.8 / 1682.3 | 2171.0 / 14632.0 | 2283.1 / 35157.4 | 0.505 / 0.493 |
| sum | 256 | 3907 | 227.7 / 233.9 | 85.9 / 85.8 | 96.9 / 257.2 | 233.2 / 31545.4 | 0.377 / 0.367 |
| sum | 1024 | 977 | 200.4 / 207.5 | 43.8 / 46.8 | 49.7 / 192.4 | 94.9 / 78095.6 | 0.219 / 0.226 |
| sum | 4096 | 245 | 193.3 / 209.1 | 45.9 / 37.3 | 52.9 / 211.1 | 141.3 / 32933.3 | 0.237 / 0.178 |
| sum | 16384 | 62 | 192.0 / 198.2 | 42.9 / 43.5 | 51.8 / 89.9 | 112.8 / 192.3 | 0.223 / 0.219 |
| sum | 65536 | 16 | 193.1 / 201.4 | 44.8 / 45.7 | 73.5 / 124.6 | 142.8 / 17016.0 | 0.232 / 0.227 |
| sum | 262144 | 4 | 192.5 / 212.9 | 78.7 / 104.1 | 158.7 / 237.5 | 248.9 / 106674.1 | 0.409 / 0.489 |

**Idle and paced cost of each wait** (8 threads, sum body, chunk 4096; processor time counted in cycles with
`QueryProcessCycleTime`, 4,294,581 cycles to a millisecond of one busy thread, because Windows' sampled
processor time over-counts work that starts on a timer tick). Idle: nothing submitted for 2 s. Paced: 120
calls, the caller waiting 10 ms on a timer between them (65 calls a second).

| wait | idle: cpu ms per second | paced: cpu ms per call | paced: median us |
|------|------------------------:|-----------------------:|-----------------:|
| one thread, no workers | 0.0 | 0.32 | 312.3 |
| block (Monitor) | 0.0 | 0.63 | 116.1 |
| block (event per worker) | 0.0 | 0.66 | 97.8 |
| spin 64 rounds then block | 0.0 | 0.96 | 125.6 |
| spin 640 rounds then block | 0.7 | 2.94 | 118.1 |
| spin, never block | 7000.4 | 108.70 | 49.2 |

A worker that never blocks is the fastest to answer (49 us) and takes a whole core for itself while the pool
is idle: 7 workers, 7.0 s of processor time a second, on the cores the owner's PC shares with his games. Any
bounded spin costs nothing idle. Per isolated call, 64 rounds cost 0.3 ms of processor time over blocking at
once, and 640 rounds 2.3 ms.

### Decision: how workers wait and wake (T1, 2026-12-09)
**Options:**
1. *Block at once* (`Monitor.Wait` on one gate, woken by `PulseAll`; or a kernel event per worker). Nothing
   spent idle. Up to 30 % slower than a short spin when calls follow each other (grid 1). The two blocking
   forms measure the same within the noise (sum, back to back: 62 to 75 us on the gate, 60 to 66 us on events;
   cold: 110 against 102 us).
2. *Spin a bounded number of rounds, then block.* What the established schedulers do: .NET's thread pool
   semaphore spins before it blocks, its bound "chosen to be in the range of typical thread wake latency",
   about 35 us, and wakes "one waiter at a time"; rayon's idle worker searches "a certain number of rounds",
   then gets sleepy and sleeps on a condition variable, with a jobs counter re-checked before sleeping so a
   wake-up is not lost; Go keeps a few "spinning" threads and parks the rest, because unparking a thread per
   piece of work "would lead to excessive thread parking/unparking"; .NET's own guidance is a two-phase wait,
   spin "a few dozen or a few hundred cycles" and then make the kernel wait, and its `ManualResetEventSlim`
   spins "on the order of 10s of microseconds" before it does. Measured here: 64 rounds (7 to 20 us) saves up
   to 30 % back to back and costs 0.3 ms of processor time per isolated call; 640 rounds
   helps only when calls are 100 us apart (sum 48 against 73 us) and costs 2.3 ms per isolated call.
3. *Spin without blocking.* Fastest (49 us where blocking gives 98 to 126 us) and 7 cores at 100 % while idle.
   Ruled out by the owner's PC (workflow doc: the owner games while agents work) and by any player's laptop.

**Sources:** grids 1 and the idle table above;
https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Threading/LowLevelLifoSemaphore.cs,
https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Threading/PortableThreadPool.WorkerThread.cs,
https://github.com/rayon-rs/rayon/blob/main/rayon-core/src/sleep/README.md,
https://raw.githubusercontent.com/golang/go/master/src/runtime/proc.go (the "Worker thread parking/unparking"
comment), https://learn.microsoft.com/en-us/dotnet/standard/threading/spinwait,
https://learn.microsoft.com/en-us/dotnet/api/system.threading.thread.spinwait,
https://learn.microsoft.com/en-us/dotnet/api/system.threading.monitor.wait,
https://learn.microsoft.com/en-us/dotnet/api/system.threading.manualreseteventslim (all read 2026-12-09).
**Chosen:** option 2 with the short bound: a worker with no work re-reads the job counter for 64 rounds of
`Thread.SpinWait(8)`, then blocks in `Monitor.Wait` on the pool's gate; a caller waiting for its last chunks
does the same. The bound is a count of rounds and not a time, because `Economicon.Core` reads no clock. The
poster skips the gate when no worker sleeps (a sleeper count written with `Interlocked` before the worker
re-reads the job counter, and the poster writing the counter before it reads the sleeper count, so neither can
miss the other). `Monitor` over an event per worker: same speed, one object, no kernel handles to dispose,
and `Pulse` can still wake fewer workers than there are when a job has fewer chunks. `Thread.SpinWait` is the
plain processor loop; the `SpinWait` struct is not used, because it "will itself initiate context switches if
it spins long enough", which hands the wait to the operating system where the pool cannot bound it. T2 may move the bound if its own tests show reason; a
never-blocking worker is not an option.

### Decision: whether the calling thread runs chunks, and what "thread count" counts (T1, 2026-12-09)
**Options:**
1. *Mode A: the thread count is the number of threads that run chunks, the calling thread among them.* A
   scheduler of N threads makes N − 1 workers. With 1 thread there is no worker: the calling thread runs every
   chunk, in chunk order, and the pool costs nothing measurable over a plain loop (draw 3297 against 3306 us
   at 4096, sum 216 against 212 us at 1024, inside the noise). Unity does the same on `Complete`:
   it "attempts to execute the job on the thread which calls the Complete method".
2. *Mode B: N workers; the caller only waits.* The number of busy threads is exactly N whoever calls. With 1
   thread every call is a hand-off to the one worker and back: draw 3437 to 3472 us against 3297, sum 233 to
   325 us against 216 to 253. With 8 it measures the same as A (draw 671 to 824 against 710 to 830 us).
**Sources:** grid 1; https://docs.unity.com/en-us/engine/current/script-reference/unity/jobs/jobhandle/complete
(read 2026-12-09, redirected from docs.unity3d.com).
**Chosen:** A. "1 thread" then means one thread runs every chunk, which is what the sweep's 1-thread run must
mean, with no hand-off in it. A caller always makes progress on its own job even when every worker is busy
with another caller's, which is the floor T3's "no caller waits forever" stands on. `econ`'s default of
cores − 1 then counts the sim thread and its workers together and leaves one core for the frame. What A costs,
for T3's record: with several callers on one pool the threads running chunks can number callers + N − 1, so
the thread count bounds the workers and not the callers. For T5: a chunk run by the calling thread carries the
caller's own number, the workers 1 to N − 1 theirs (the spike hands each chunk a `worker` argument, 0 for the
caller).

### Decision: how a chunk's work is passed without allocating (T1, 2026-12-09)
Measured on the sum body, 3000 calls after warm-up, bytes read on the calling thread:

| how the work is passed | chunk | threads | median us | p99 us | caller bytes per call |
|------------------------|------:|--------:|----------:|-------:|----------------------:|
| class job (overridden method) | 1024 | 1 | 200.3 | 208.4 | 0 |
| delegate + state object | 1024 | 1 | 208.1 | 218.2 | 0 |
| struct job boxed each call | 1024 | 1 | 208.0 | 216.3 | 56 |
| lambda capturing a local each call | 1024 | 1 | 208.4 | 233.1 | 152 |
| class job (overridden method) | 1024 | 8 | 44.1 | 59.4 | 0 |
| delegate + state object | 1024 | 8 | 49.1 | 53.9 | 0 |
| struct job boxed each call | 1024 | 8 | 59.3 | 65.8 | 56 |
| lambda capturing a local each call | 1024 | 8 | 50.6 | 76.8 | 152 |
| class job (overridden method) | 4096 | 1 | 196.6 | 239.5 | 0 |
| delegate + state object | 4096 | 1 | 203.8 | 329.8 | 0 |
| struct job boxed each call | 4096 | 1 | 203.7 | 274.4 | 56 |
| lambda capturing a local each call | 4096 | 1 | 202.0 | 240.7 | 152 |
| class job (overridden method) | 4096 | 8 | 43.4 | 46.2 | 0 |
| delegate + state object | 4096 | 8 | 44.9 | 62.5 | 0 |
| struct job boxed each call | 4096 | 8 | 44.3 | 56.9 | 56 |
| lambda capturing a local each call | 4096 | 8 | 45.4 | 59.3 | 152 |

**Options:**
1. *A job object*: a class the caller makes once and reuses, whose overridden method is handed each chunk's
   index and range (one virtual call per chunk, never per element). 0 bytes; fastest by a hair.
2. *A delegate and a state object*: 0 bytes only while the lambda is `static` and the state is a class made
   beforehand. The same call written with a lambda that captures a local compiles, runs, and allocates 152
   bytes a call that only an allocation test notices. Microsoft's partitioner guide puts a delegate call at
   "about the same as a virtual method call", and the table agrees: no measurable difference in time.
3. *A struct job* (Unity's `IJobParallelFor` is a struct): to reach a worker's non-generic loop it is boxed,
   56 bytes a call here; avoiding the box needs a holder kept per job type, which is a static cache (banned)
   or a lookup per call.
**Sources:** the table above;
https://learn.microsoft.com/en-us/dotnet/standard/parallel-programming/custom-partitioners-for-plinq-and-tpl,
https://docs.unity.com/en-us/engine/current/manual/scripting/programming-distribute-work-threads/job-system/parallel-for-jobs
(both read 2026-12-09).
**Chosen:** option 1. The work is an object with fields, so there is no closure, no boxed callback and no
per-call array, and nothing about the call shape can allocate by accident; a mod writes the same class the
engine does. The chunk's index, range and the thread's number arrive as the method's arguments (T2 names the
type; T5 adds what a zone and a log line need to the same hand-over).

### Decision: how the reduction holds its partials (T1, 2026-12-09)
| partials | chunk | chunks | threads | median us | p99 us |
|----------|------:|-------:|--------:|----------:|-------:|
| packed (8 B apart) | 64 | 15625 | 8 | 1404.4 | 1519.4 |
| padded (64 B apart) | 64 | 15625 | 8 | 363.7 | 471.0 |
| packed (8 B apart) | 1024 | 977 | 8 | 41.3 | 47.3 |
| padded (64 B apart) | 1024 | 977 | 8 | 41.9 | 52.5 |
| packed (8 B apart) | 4096 | 245 | 8 | 36.5 | 47.0 |
| padded (64 B apart) | 4096 | 245 | 8 | 34.9 | 46.4 |

**Options:**
1. *One array of partials owned by the reduction's job object*, a slot per chunk, grown when a call brings
   more chunks than it has held (warm-up only), folded by the caller in index order after the last chunk.
   Typed, so no boxing whatever the partial's type.
2. *A buffer owned by the scheduler*: one per partial type means a lookup by type per call, or `object`
   partials and a box per chunk.
3. *The caller's stack* (`stackalloc`): a span cannot be held where workers can reach it, and a pointer makes
   the public call unsafe and limits partials to unmanaged types.
4. *Padding each slot to a cache line*: no gain at any chunk size worth using (table); it matters only at 64
   elements a chunk, where the padded run is still 9 times slower than packed slots at 1024.
**Sources:** the table above (sum body, 3000 calls).
**Chosen:** option 1, packed. Slots are written once per chunk, so neighbours sharing a cache line cost
nothing measurable from 1024 elements a chunk up. The order of the fold is the slot index and nothing else,
which is what makes it the same with any thread count.

### Decision: the chunk size `jobs-load` uses (T1, 2026-12-09)
**Options:** 256, 1024, 4096, 16384, 65536 and 262144 elements, grid 2, both bodies, two runs.
- 256: the light body pays for 3907 claims and for partials sharing cache lines (86 us against 44).
- 1024: the best or tied on the draw body in both runs (650 and 683 us; 4096 gives 803 and 795, 16384 gives
  842 and 849) and within the noise of the best on the sum body (44 and 47 us against 37 to 46). One thread
  pays nothing for the 977 claims (3235 us against 3223 at 4096).
- 4096 and 16384: as good on the light body, 20 to 30 % slower on the draw body.
- 65536 and 262144: 16 and 4 chunks for 8 threads, so one late thread holds the call (262144: ratio 0.49
  to 0.51).
**Sources:** grid 2. Prior art agrees on the direction and gives no number: Unity, "Starting at 1 and
increasing the batch count until there are negligible performance gains is a good strategy"; Microsoft, the
synchronization cost "is inversely proportional to the size of the chunks" while small chunks balance the
load (URLs under the passing decision). oneTBB's chunking guide was fetched too
(https://uxlfoundation.github.io/oneTBB/main/tbb_userguide/Controlling_Chunking_os.html) but its grainsize
passage reached this session only as a summary, so nothing here rests on it.
**Chosen:** 1024 elements a chunk, 977 chunks, with the draw body (one chunk-stream draw, one `Fixed64`
multiply and a checked add per element, an order-sensitive combine), because that is the work design 4.5
says a system does; the light sum also passes (0.14 to 0.31 in mode A from 1024 to 65536), so the body is
not what makes the ratio hold.
Expected on this PC: about 3.2 to 3.3 ms with 1 thread and 0.65 to 0.83 ms with 8, ratio 0.20 to 0.25. Why
smaller chunks help the draw body here was not pinned down (the likeliest reason is balance: with 8 threads on
logical processors other lanes also use, a thread that loses its processor holds up 3 us of work at 1024 and
54 us at 16384); it held in both runs, so it is taken as measured. The chunk size is handed in by the caller
in any case; this is only the number the scenario passes.

### Decision: how zero allocation is checked on workers (T1, 2026-12-09)
`Economicon.Testing`'s `Allocation.Measure` reads the calling thread's count only. The spike ran 200 measured
calls after 100 warm-up calls (chunk 4096) with a chunk body that allocates on workers only, never on the
caller, and read three counts:

| threads | chunk body | caller's own count (B) | each thread's own count, summed (B) | process-wide precise count (B) | verdict |
|--------:|------------|-----------------------:|------------------------------------:|-------------------------------:|---------|
| 1 | clean | 0 | 0 | 0 | green |
| 8 | clean | 0 | 0 | 0 | green |
| 8 | a closure made on each worker chunk | 0 | 3657984 | 3657984 | red |
| 8 | a boxed long made on each worker chunk | 0 | 1001904 | 1001904 | red |

(With 1 thread there is no worker, so the worker-only allocations do not happen: 0 on all three.) Twenty
repeats of the clean body with 8 threads: each thread's own count was non-zero 0 times and the process-wide
count 0 times. The same with one unrelated thread allocating in the process: each thread's own count non-zero
0 times, the process-wide count non-zero 20 times of 20 (up to 3,578,696 B). A read of the thread's own count
costs 1.0 ns; a precise process-wide read 1.0 us.

**Options:**
1. *The caller's count only* (today's helper): blind. A closure or a box on every worker chunk reads 0.
2. *Each thread reads its own count* (`GC.GetAllocatedBytesForCurrentThread`) at the start of the first chunk
   it runs in the measured calls and at the end of the last, and the test sums the differences. Exact, catches
   both leaks to the byte, and nothing another thread does can move it. It covers everything the thread did in
   between, the pool's own code between chunks and between calls included. It sees only threads that ran a
   chunk, which is what the goal asks ("every worker that runs a chunk"); the test asserts every worker ran
   one.
3. *The process-wide precise count* (`GC.GetTotalAllocatedBytes(precise: true)`) around the measured calls:
   exact and sees every thread, which is its flaw in a test host: any other thread's allocation fails the
   test (20 of 20 here). The documentation notes only that it "entails a significant performance penalty".
**Sources:** the tables above; https://learn.microsoft.com/en-us/dotnet/api/system.gc.getallocatedbytesforcurrentthread,
https://learn.microsoft.com/en-us/dotnet/api/system.gc.gettotalallocatedbytes (read 2026-12-09).
**Chosen:** option 2, beside the existing helper for the calling thread (in mode A the caller's own chunks are
inside the helper's count already). The two conditions the helper enforces apply to the workers' counts
unchanged, since it is the same counter: a host that does not collect in the background, and a fixture that
is `[NonParallelizable]`. T2 decides where the per-thread reading lives (a test job that reads it inside its
chunks needs nothing new in the scheduler; a helper in `Economicon.Testing` would be declared in its
`PublicAPI.Unshipped.txt`). The throwaway code that leaks must keep the object alive in a field: .NET 10 puts
a closure or a box that does not escape on the stack, and such a test would be green for the wrong reason.

**For the tasks that follow.**
- T2: the claim is one compare-and-swap on a counter that holds the job's number and the next chunk; a worker
  reads the counter first and the job's fields after it, so a claim that succeeds proves the fields are that
  job's. The spike has no failure path, disposal test, nested-call check or more than one caller at a time
  (one lock around the whole call): those are T2's and T3's.
- T4: `econ bench` reads allocated bytes on the calling thread only (`ScenarioMeasurement.cs:51`), so the
  "0 bytes per tick" it reports for `jobs-load` covers the caller; the workers' zero is what T2's and T3's
  tests prove. Its ticks run back to back, the case measured in grids 1 and 2.
- Follow-up, not this goal's: a parallel call on very little work (about 0.2 ms in all) from cold workers gains
  nothing (ratio 0.49 to 0.60); a system that small should not split its work. Nothing in the repo does yet.

Assumptions logged: questions.md A5 to A10.

## T2: the public scheduler (2026-12-09)

**What changed.** `Economicon.Core.Jobs` has `JobScheduler` (a thread count handed in, every worker made in
the constructor, `Run(job, count, chunkSize)`, `Dispose`), `ChunkJob` (the work, an object made once and
reused) and `Chunk` (index, start, end, thread number, handed over by `in`). Files:
`src/Economicon.Core/Jobs/`, tests in `tests/Economicon.Core.Tests/Jobs/`.

**Evidence.** Fast check `GREEN in 15.4s`; 56 tests under `Economicon.Core.Tests.Jobs`, 55 in the fast tier
(the whole set runs in about 130 ms on free cores) and one in the slow tier: the 1,000-call test, which took
1.5 s in one fast check while the other lanes held the processors at 100 %, over the fast tier's second. It
makes 8 threads meet 1,000 times, so its time follows how long a thread waits for a processor; it is run with
`dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~Run_AThousandMoreCalls"` and by
`check.ps1 -Full`. CI: the push that still had that test in the fast tier (`e20bf94`) was red on Linux and
macOS for that one reason (2.6 to 4.2 s on the runners, inside the gate tests that run a fast check); the
push with it in the slow tier (`c597bda`) is green on the three OS jobs and NativeAOT.

| Acceptance | Tests |
|------------|-------|
| thread count below 1, dispose, call after dispose | `JobSchedulerLifetimeTests`; `JobSchedulerThreadTests.Dispose_StopsEveryWorker`, `Dispose_BeforeAnyCall_Returns` |
| 1,000 later calls create no thread | `JobSchedulerThreadTests.Run_AThousandMoreCalls_AreRunByTheSameThreads`, `Run_WithWorkForEveryThread_RunsChunksOnThatManyThreadsEachWithItsOwnNumber` (1, 2, 8, 32) |
| boundaries depend only on count and chunk size; the last chunk is the remainder | `JobSchedulerChunkTests` (1, 2, 8, 32 threads, against boundaries written by hand) |
| chunk-stream draws | `JobSchedulerChunkStreamTests` (1, 2, 8, 32) |
| a chunk's exception, the lowest-numbered one; works on the next call; nested call refused | `JobSchedulerFailureTests` |
| 0 bytes on the caller and on every worker, 1 and 8 threads | `JobSchedulerAllocationTests` |

Red first: the lifetime tests ("Expected ObjectDisposedException, but no exception thrown"), the boundaries
(`"0-4 4-8 8-12"` expected, `"0-0 0-0 0-0"` found), the thread tests against a plain loop ("Only 1 of the
scheduler's 8 threads ran a chunk"), a throwing chunk on a worker (the test host crashed: "Unhandled
exception. System.InvalidOperationException: Chunk 5 failed."), a nested call on the calling thread (the run
hung and was stopped). Three tests passed the first time they ran and were then seen red on throwaway changes
to `JobScheduler.cs`, each reverted with `git checkout`:

| Throwaway change | Test | Result |
|------------------|------|--------|
| chunks numbered backwards | chunk streams, 4 thread counts | 4 of 4 red (and 13 boundary cases) |
| after the first call, the caller's chunks run on a thread made for that call | 1,000 calls | **passed** as first written; red after tightening: expected 0 chunks on unknown threads, was 3936 |
| one object a chunk allocated on workers only | allocation, 8 threads | red: expected 0, was 1,033,632 B on the workers (the caller's own count read 0) |
| the same on the calling thread only | allocation, 1 and 8 threads | red: 1,200,000 B and 145,104 B on the caller |

**What I looked at.** `econ` has no verb that reaches the scheduler until T4 (`jobs-load`, `info`), so the
look was a throwaway console program against the built `Economicon.Core` (`tmp/t2/probe/`, git-ignored, built
with `dotnet build tmp/t2/probe/Probe.csproj -c Release -o tmp/t2/out`):

- `Probe.dll stress 30`: 171,733 calls over 30 s on schedulers of 1, 2, 3, 8, 16 and 32 threads, random counts
  (0 to 5,000) and chunk sizes (1 to 300), with pauses long enough for workers to block: every element covered
  exactly once and the chunk count right, every call.
- `Probe.dll time`: T1's `jobs-load` shape on the real scheduler (1,000,000 elements, chunks of 1,024, the
  draw body, 300 ticks after 50 warm-up, 3 passes). Processors allowed 16-31 (0xFFFF0000), BelowNormal; the
  other M1 lanes running.

  | pass | 1 thread median / p99 / max us | 8 threads median / p99 / max us | 8-to-1 | caller bytes |
  |-----:|-------------------------------:|--------------------------------:|-------:|-------------:|
  | 0 | 3599.1 / 6345.7 / 6381.9 | 819.2 / 912.5 / 1068.0 | 0.228 | 0 |
  | 1 | 3360.7 / 6636.6 / 12512.1 | 728.5 / 862.8 / 872.4 | 0.217 | 0 |
  | 2 | 3673.4 / 6287.1 / 6332.3 | 722.1 / 921.3 / 1680.0 | 0.197 | 0 |

  The spike gave 0.20 to 0.25; the real scheduler is where the spike was. The order-sensitive fold of the
  partials was the same bits with 1 and 8 threads in every pass (1988200782011423).

### Decision: how the no-new-thread test counts threads (T2, 2026-12-09)
**Options:**
1. *The process's OS thread count before and after the 1,000 calls* (`Process.Threads`, "the operating
   system threads currently running in the associated process"). It counts every thread in the process.
   Measured, 30 repeats of 1,000 calls on a pool of 8: alone in the process the count moved 0 times; with one
   other thread making and disposing schedulers beside it, which is what the other fixtures of
   `Economicon.Core.Tests` do (fixtures run in parallel), it moved in 25 of 30 (from −5 to +4). It would fail
   with nothing wrong and could pass with a thread made and another ended.
2. *The identities of the threads that run chunks.* The job writes down which `Thread` ran a chunk under each
   thread number and counts chunks run by any other thread under that number; a number past the thread count
   has no slot and fails the call. Same 30 repeats: 0 of 30 in both hosts. What it cannot see is a thread that
   runs no chunk, and as first written that included a thread made for a call that the workers beat to every
   chunk (the throwaway change above passed). So every call makes all the threads meet: the first chunk each
   thread number runs waits until a chunk is running under every number (`Rendezvous`: a counter and
   `Thread.Yield`, bounded by 30 s that only a broken scheduler reaches). A thread made for a call then has to
   take a chunk: 3,936 chunks on unknown threads in 1,000 calls.
3. *The runtime's own thread-created events* (an `EventListener` on the runtime's event source), kept to the
   threads that later ran a chunk. It would also see workers made lazily in the first call. Not built: it
   needs an event session, a wait for events that arrive on another thread, and a sentinel to know they have
   all arrived, about 60 lines of harness for one case, and it has the same blind spot (a thread that runs no
   chunk).
**Sources:** `Probe.dll threads quiet|busy` (numbers above); the throwaway change;
https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.threads (read 2026-12-09).
**Chosen:** option 2 with the meeting on every call. The test costs 19 to 102 ms on free cores and 1.5 s
under the other lanes' load, so it is in the slow tier. What it does not prove:
that the workers exist before the first call (the constructor is where they are made, and the first call's
threads are the baseline), and that no thread is made that never runs a chunk. A scheduler has no use for
such a thread, so the gap is stated and not closed.

### Decision: how a chunk is claimed (T2, 2026-12-09)
**Options:**
1. *The spike's*: a counter holding the call's generation and the next chunk; a thread reads the counter,
   then the call's fields, then swaps. Reading the code for T2 showed a hole: once a call's chunks are all
   claimed the counter stays at that value until the next call publishes, and the next call writes its fields
   first. A thread that read the spent counter and then the next call's larger chunk count would win the swap
   and run a chunk of a call not yet published, with fields half written. The spike never hit it in its runs
   (the window is a few instructions wide); it is still wrong.
2. *Count down*: one `int` of chunks nobody has taken, published last; a thread swaps it down by one and only
   then reads the call's fields. A thread holding a chunk keeps the call open until that chunk ends, so what
   it reads is that call's, and a spent counter is 0 whatever call it belonged to. No generation is needed:
   a thread that wins the swap has a chunk of whichever call is running at that moment.
**Sources:** the code itself (`tmp/t1/spike/Pool.cs`, `RunChunks`), and `Probe.dll stress 30` on option 2
(171,733 calls, no chunk run twice or missed); the timing table above (no cost against the spike).
**Chosen:** option 2. Chunks are still taken in index order with one compare-and-swap each.

### Decision: what a failing chunk does to the call (T2, 2026-12-09)
**Options:**
1. *Every chunk still runs; the caller gets the exception of the lowest-numbered chunk that threw, itself
   (not wrapped), with the chunk's stack trace.* Which exception that is depends only on the job, so it is the
   same with any thread count. rayon does the like for its two-way split: "No matter what happens, both
   closures will always be executed", and the first closure's panic is the one that propagates.
2. *Stop taking chunks at the first failure and throw that one.* Cheaper on a failing call. Which chunk is
   first in time depends on the threads, so a test or a log would name a different chunk from run to run.
   .NET's `Parallel` loops stop this way: "an unhandled exception causes the loop to terminate as soon as all
   currently running iterations finish".
3. *Wrap all failures in one aggregate exception.* The caller's `catch` no longer sees the type that was
   thrown (the reduction's overflow must surface as `DMath`'s does, T3).
**Sources:** https://docs.rs/rayon/latest/rayon/fn.join.html,
https://learn.microsoft.com/en-us/dotnet/standard/parallel-programming/how-to-handle-exceptions-in-parallel-loops,
https://learn.microsoft.com/en-us/dotnet/api/system.runtime.exceptionservices.exceptiondispatchinfo.throw
("augmenting rather than replacing the original stack trace") (read 2026-12-09).
**Chosen:** option 1. A chunk that throws in a tick is a bug and the tick is lost either way; what matters is
that the report is the same on every machine. The lowest failing chunk's test holds its exception back until
a higher chunk has thrown, so "first in time" would fail it. The catch is of `Exception`, on purpose: the
exception is carried to the caller and thrown there, never swallowed.

### Decision: how a call from inside a chunk is recognised (T2, 2026-12-09)
**Options:**
1. *A per-thread flag* ("this thread is inside a chunk"): a `[ThreadStatic]` or `ThreadLocal<T>`, both banned
   (goal.md, *Decisions already made*).
2. *What the scheduler already holds*: the calling thread of a call holds the call gate
   (`Lock.IsHeldByCurrentThread`, "true if the current thread holds the lock"), and a worker is one of the
   threads in the scheduler's own array. No state is added. Needed because `System.Threading.Lock` lets a
   thread "enter a lock multiple times", so without the check a nested call on the calling thread would
   overwrite the running call (it hung the red run).
**Sources:** https://learn.microsoft.com/en-us/dotnet/api/system.threading.lock,
https://learn.microsoft.com/en-us/dotnet/api/system.threading.lock.isheldbycurrentthread (read 2026-12-09).
**Chosen:** option 2: `InvalidOperationException`, "A parallel call was made from inside a chunk of the same
scheduler...". The search of the worker array is a reference compare per worker per call, inside the
0 bytes the allocation test measures. T3 changes how callers share the pool and must keep the refusal for
both kinds of thread; `Run_FromInsideAChunk_FailsAndSaysSo` covers both.

**Where the per-thread allocation reading lives** (T1 left it to T2): in the test project
(`tests/Economicon.Core.Tests/Jobs/ThreadAllocations.cs`), called by the test's own job at the start and end
of its chunks. Nothing was added to the scheduler or to `Economicon.Testing`; if a second test project needs
it (TestMod's or a game's), it moves to `Economicon.Testing` then. The measured calls make every thread meet
in the first and the last of them, with a pause before the last long enough for workers to block, so each
worker's reading spans chunks, the scheduler's code between calls, and a sleep and wake.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `Chunk`, `ChunkJob` and
`JobScheduler` (granted by goal.md).

**For T3.** Callers take turns today: one `Lock` around a call, so a second caller waits for the first and
nothing promises it a turn. The call's state is the scheduler's own fields. How callers share the workers is
T3's decision record. **For T4:** the scheduler has no `ThreadCount` property; add it when the bench report
needs it. **For T5:** with several callers, each is thread number 0 inside its own call.

**Follow-ups (not this goal's).**
- A call with fewer chunks than threads wakes every sleeping worker; waking only as many as there are chunks
  would save their wake-ups. Not measured, nothing in the repo makes such calls yet.
- A chunk of scheduler A that calls scheduler B whose chunk calls A again is not recognised as nested and
  would wait forever. Nothing reaches it: a host hands out one pool.
- `Dispose` called from inside a chunk waits forever. Nothing reaches it.

Assumptions logged: questions.md A11 to A13.

## T3: the ordered reduction, and many callers sharing one pool (2026-12-09)

**What changed.** `ChunkReduction<TPartial>` and `JobScheduler.Reduce(reduction, count, chunkSize, initial)`:
each chunk's partial is computed on whichever thread runs the chunk (`ReduceChunk`), kept in a slot of the
reduction's own array (T1's record), and folded into `initial` first chunk to last by `Combine` on the calling
thread. Several threads can now be inside one scheduler at once: a call's state moved out of the scheduler's
fields into `ChunkCall` (internal), one per caller inside at the same moment, taken at the start of a call and
given back at its end. The calling thread runs its own call's chunks; each worker takes its next chunk from
the next call in progress. Files: `src/Economicon.Core/Jobs/ChunkReduction.cs`, `ChunkCall.cs`,
`JobScheduler.cs`; tests `JobSchedulerReductionTests`, `JobSchedulerSharedPoolTests`, `CallerThreads`.

**Evidence.** Fast check `GREEN in 12.9s`; 75 tests under `Economicon.Core.Tests.Jobs` (74 fast, 1 slow), all
green; CI green on the reduction's push (`3f763a7`, three OS jobs and NativeAOT).

| Acceptance | Tests |
|------------|-------|
| partials combined in chunk order on one thread; an order-sensitive fold over `long` gives the sequential fold's bits with 1, 2, 8, 32 threads | `JobSchedulerReductionTests.Reduce_WithACombineThatDependsOnTheOrder_GivesTheFoldOfTheChunksFirstToLast` (the first chunk is held back until a later one has finished, so a fold in finishing order would differ), `Reduce_CombinesOnTheCallingThreadOnceForEachChunkInChunkOrder` |
| overflow in the combine throws as `DMath` does | `Reduce_WhenTheCombineOverflows_ThrowsTheOverflowDMathThrows` (the combine is `DMath.Add`), `Reduce_AfterACombineThatThrew_RunsTheSameReductionAgain` |
| no public call combines in completion order | `PublicAPI.Unshipped.txt`: the only reduction call is `JobScheduler.Reduce`, and `Combine` is the one place partials meet |
| 0 bytes on the caller and on every worker, 1 and 8 threads | `JobSchedulerAllocationTests.Reduce_AfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker` |
| 2 and 8 callers at once each get the result they get alone | `JobSchedulerSharedPoolTests.CallersAtTheSameTime_EachGetExactlyTheResultTheyGetAlone` (a loop of chunk-stream draws and an order-sensitive reduction per caller, a seed each, 50 calls; in their first call the callers wait for each other inside a chunk, so the calls overlap) |
| no caller waits forever while the others keep submitting | `Run_WhileAnotherCallersChunksHoldEveryWorker_IsFinishedByTheCallingThread` (the other call lets go only after this caller is through), `Run_WhileTheOtherCallersResubmitWithoutPause_EveryCallerFinishesItsCalls` (2 and 8 callers; ended by a count the test keeps, not a time) |
| what share of the workers each caller gets | `Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn` |

Red first. The reduction, against a version that ran the chunks and did not combine: "Expected:
-1898557243513592429 But was: 12345"; "Expected: <System.OverflowException> But was: no exception thrown"; a
second call on a running reduction got the nested-call message instead of "already running". The shared pool,
against T2's one-call-at-a-time scheduler: "TimeoutException: Only 1 of the 2 threads that were to meet in a
chunk arrived", "Caller 1 had not finished after 30 s" (8 callers), "Caller 0 had not finished after 30 s" (all
workers held). Tests that passed the first time they ran, then seen on throwaway changes (each reverted):

| Throwaway change | Test | Result |
|------------------|------|--------|
| a partials array made on every call | reduction allocation, 1 and 8 threads | red: 404,800 B on the caller |
| one object allocated per chunk in the reduction's hand-over | reduction allocation | red: 1,200,000 B (1 thread); 158,424 B on the caller and 1,041,408 B on the workers (8) |
| the partial cast through `object` | reduction allocation | **passed**: the compiler removes that box; not an allocation, so nothing to catch |
| workers always look at the first call first | workers dealt in turn | red: "Expected: less than or equal to 7 But was: 62" |
| the caller leaves its chunks to the workers | all workers held; callers at the same time (8); dealt in turn | red, all three (30 s give-ups) |
| both of the above | resubmitting callers (2, 8) | **passed**: a later call is still served whenever the earlier ones have no chunk waiting |
| only the first call in progress is ever served, callers leave chunks to workers | resubmitting callers | never finished: the callers behind the first never got through. The run then hung in `Dispose` (the broken workers wait for chunks nobody will take) and was stopped by hand, so no failure line was printed |

The resubmitting-callers test also passes on T2's scheduler (its lock starves callers for up to 0.8 s, below, but
not forever). It states the goal's sentence as written; the two tests beside it are the ones that fail on a
scheduler without the floor.

**What I looked at.** `econ` reaches the scheduler in T4, so again a throwaway program against the built
`Economicon.Core` (`tmp/t3/probe/`, git-ignored; `dotnet build tmp/t3/probe/Probe.csproj -c Release -o
tmp/t3/out-shared`). Processors allowed 16-31 (0xFFFF0000), BelowNormal, the other M1 lanes running.

- `Probe.dll stress 28`: 1,677,202 calls from 2 to 32 callers on schedulers of 1 to 32 threads (7 mixes),
  random counts and chunk sizes, pauses long enough for workers to block: every element of every loop covered
  exactly once, every reduction equal to the fold one thread makes by hand, 0 failures.
- `Probe.dll share` and `Probe.dll long`: the tables in the decision record below. With 1, 2 and 8 callers
  every caller's last result was the one it gets alone on a scheduler of 1 thread, and the callers' own threads
  allocated 0 bytes over their 200 timed calls each.

### Decision: how the pool shares its workers between callers (T3, 2026-12-09)
Design 4.5 asks for "per-world fairness: many worlds share the pool; a sweep of 32 worlds is a normal
workload". A world's tick is a caller on a thread of its own. Three ways were built and measured: the first is
T2's scheduler as it stood, the second a throwaway change to it (a numbered queue at the door, reverted), the
third what is now committed.

`share`: C callers each make the `jobs-load` reduction (1,000,000 elements, chunks of 1,024, the draw body) 200
times without pause on one scheduler of 8 threads. Ranges over 3 passes.

| | callers | per call median us | per call max us | all done in ms | fastest / slowest caller ms |
|--|--:|--:|--:|--:|--:|
| 1. take turns, whoever gets the lock (T2) | 1 | 426 to 452 | 454 to 713 | 86 to 93 | |
| | 2 | 435 to 561 | 92,071 to 101,200 | 184 to 222 | 92 to 206 / 183 to 222 |
| | 8 | 427 to 672 | 571,503 to 813,617 | 721 to 1145 | 89 to 272 / 721 to 1145 |
| 2. take turns, first come first served | 1 | 425 to 445 | 492 to 663 | 88 to 93 | |
| | 2 | 915 to 945 | 1063 to 1134 | 183 to 191 | 182 to 191 / 182 to 191 |
| | 8 | 3789 to 6398 | 4488 to 9298 | 763 to 1280 | 760 to 1276 / 763 to 1280 |
| 3. calls at once, workers dealt in turn | 1 | 425 to 560 | 456 to 838 | 85 to 112 | |
| | 2 | 851 to 1024 | 1122 to 1329 | 179 to 202 | 178 to 195 / 179 to 202 |
| | 8 | 3334 to 3552 | 3588 to 3655 | 666 to 677 | 567 to 644 / 666 to 677 |

`long`: one caller makes calls of 16 long chunks (65,536 elements each) without pause while another makes
2,000 short calls (64,000 elements, chunks of 1,024).

| | short call median us | p99 us | max us | long calls made meanwhile |
|--|--:|--:|--:|--:|
| 1. take turns, whoever gets the lock | 30 | 33 to 41 | 51 to 105,852 | 436, 220, **1** |
| 2. take turns, first come first served | 755 to 926 | 944 to 1303 | 977 to 1490 | 2100 |
| 3. calls at once, workers dealt in turn | 34 to 88 | 215 to 218 | 240 to 418 | 148 to 288 |

**Options:**
1. *Take turns on one lock* (T2). One call owns every worker; who goes next is whoever takes the lock. Measured:
   a caller that has just finished usually takes it again, so with 8 callers one caller made its 200 calls in 89
   ms while another waited 0.57 to 0.81 s for a single call, and beside short calls the long caller got 1 call
   in. Nothing promises a waiting caller a turn (`Lock.cs` says only that threads "may wait for the lock to be
   exited or until a specified timeout").
2. *Take turns, first come first served.* Fair by turns, and every caller waits for all the calls ahead of it:
   8 callers wait 3.8 to 6.4 ms a call with a maximum of 4.5 to 9.3 ms, and a short call behind a long one
   takes 755 us and up where it takes 30 us alone. While a caller waits, its own thread does nothing.
3. *Several calls at once.* Each caller's thread runs its own call's chunks from the first moment; each worker
   takes its next chunk from the next call that has one waiting. No caller waits for another's call to end.
   Measured: the tightest per-call time with 8 callers (maximum 3.6 ms, fastest and slowest caller within 20 %),
   the most calls a second (2365 to 2402 against 1250 to 2219), short calls beside long ones at 34 to 88 us, and
   one caller alone as before. This is the shape oneTBB documents: "Each user thread that invokes any parallel
   construction outside an explicit task_arena uses an implicit task arena representation object associated
   with the calling thread", "The calling thread joins the task_arena if possible, and executes the functor",
   with part of an arena's limit "reserved for application threads"; its page gives no rule for dividing
   workers between arenas. .NET's `Parallel` shares pool threads between loops by time instead: a loop's
   worker checks "if allowed loop time is exceeded, if so save current state and return", with timeouts "in
   the range [100 ms, 100 + 50 * ProcessorCount ms)", far longer than a tick, and a clock `Economicon.Core`
   may not read. rayon runs an outside caller's closure "in one of the ThreadPool's threads" and its workers
   "have a preference for executing their own tasks; if however they run out of tasks, they will go try to
   steal"; Unity's overview says only that it "uses work stealing". Per-thread queues with stealing are goal.md
   *Out*.
**Sources:** `Probe.dll share` and `long` in the three builds (`tmp/t3/out-turns`, `out-fifo`, `out-shared`),
numbers above;
https://oneapi-spec.uxlfoundation.org/specifications/oneapi/latest/elements/onetbb/source/task_scheduler/task_arena/task_arena_cls,
https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Threading.Tasks.Parallel/src/System/Threading/Tasks/Parallel.cs,
https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Threading.Tasks.Parallel/src/System/Threading/Tasks/TaskReplicator.cs,
https://docs.rs/rayon/latest/rayon/struct.ThreadPool.html,
https://docs.unity.com/en-us/engine/current/manual/scripting/programming-distribute-work-threads/job-system/overview,
https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Threading/Lock.cs
(all read 2026-12-09, through the session's page-fetching agent, which returned the quoted words).
**Chosen:** option 3. What it means for design 4.5's "per-world fairness", stated so the gap is visible:

- *What share each caller gets.* Its own thread, always, and an equal turn at the workers: the N - 1 workers
  are dealt one chunk at a time to the calls that have chunks waiting, so with k calls in progress each gets
  about 1/k of the workers' chunks, and at no moment is one call more than one chunk per worker ahead of
  another (the test's bound: 7 with 8 threads). The share is counted in chunks, not in time.
- *What this goal promises.* No caller waits for another caller's call, so none waits forever: a call ends
  when its own thread has run every chunk no worker took and the chunks workers did take have ended. It is
  never slower than the caller's thread alone, whatever the other callers submit.
- *What it leaves for later.* Shares by time or by weight (a world with costlier chunks gets more worker
  time than one with cheap chunks; no world can be given priority). A cap on running threads: with C callers
  on a scheduler of N threads up to C + N - 1 threads run chunks (T1's record), so a host that drives 32
  worlds from 32 threads decides itself how many to drive at once (`econ sweep`, M2). A caller that is waiting
  for its last chunks sleeps; it does not help another caller's call. Work stealing between worlds stays Out.

**To change it later:** `ChunkCall` and the worker loop in `JobScheduler`, both internal; no public member and
no caller's code depends on how the workers are shared.

**How it holds together** (for whoever changes it): a call's fields are written before its chunk count is
published and read only by a thread that has taken a chunk, which keeps the call open (T2's rule, now per
call). A `ChunkCall` is taken with one compare-and-swap on its caller field and given back after the last
chunk; the array of calls only grows, when more callers are inside at once than ever before, and workers read
it without a lock. A worker that is about to sleep counts itself before its last look at the calls, and a
caller places its call and publishes its chunks before it reads that count. The refusal of a call from inside
a chunk (T2) now asks whether the thread is a worker or is the caller of a call in progress; still no
per-thread state. `Dispose` no longer waits at a call gate: a call another thread is making is finished by the
workers while it has chunks to take and by its own thread in any case, then the workers end.

**Reduction's public shape** (questions.md, A15): an abstract class with `ReduceChunk` and `Combine`, both
protected (the scheduler reaches them through a private job inside the reduction), one type for the partial
and the result, and the starting value handed in, which is also what a call over no elements returns. A
reduction refuses a second call while one is running ("already running"): its partials would be folded into
the wrong call.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `ChunkReduction<TPartial>` and
`JobScheduler.Reduce` (granted by goal.md). `JobSchedulerAllocationTests` was restructured so the loop and the
reduction share one measured body; the loop test's name and expectations are unchanged. `Rendezvous`'s
give-up message was reworded because callers use it now as well as threads.

**For T4.** `scheduler.Reduce(reduction, count, chunkSize, initial)` is the `jobs-load` call; the probe's
`Draw` reduction is its body. **For T5.** With several callers each is thread number 0 inside its own call,
so a trace needs a number per calling thread that is not the chunk's `ThreadNumber`. **For T8.** A job or a
reduction holds one call's state (partials, per-thread storage): a system shared by two worlds needs one per
world, handed out by the world's context, never a field of the system. The reduction says so when it is
broken ("already running"); a plain `ChunkJob` does not.

**Follow-ups (not this goal's).**
- A `ChunkJob` run by two callers at once is not refused; only a reduction is.
- No allocation test with several callers; the probe read 0 bytes on 2 and on 8 callers' threads.
- T2's follow-ups stand (waking only as many workers as chunks; nesting across two schedulers; `Dispose`
  from inside a worker's chunk).

Assumptions logged: questions.md A14, A15.

**The build server's result (T3).** The push of the shared pool (`5221a18`) was green on Linux and NativeAOT
and red on Windows for one reason: `Run_WhileTheOtherCallersResubmitWithoutPause_EveryCallerFinishesItsCalls(8)`
took 1.5 to 1.6 s inside the gate tests that run a fast check, over the fast tier's second. Its 8 callers and 7
workers are 15 threads on a runner of 4 processors, so a call often waits for a worker that holds one of its
chunks and has lost its processor; here it takes 5 to 25 ms. The two 8-caller cases (that test and
`CallersAtTheSameTime_EachGetExactlyTheResultTheyGetAlone(8)`) are now in the slow tier, as T2's 1,000-call
test is: they run in `check.ps1 -Full` and on CI, and the 2-caller cases of both stay in the fast tier. Nothing
about what they assert changed.
The push with them in the slow tier (`7e45ab9`) is green on the three OS jobs and NativeAOT.

## T4: `jobs-load` on 1 and 8 threads, the default thread count, TestMod's reduction (2026-12-09)

**What changed.**
- `JobThreads` (`Economicon.Cli`): `DefaultFor(logicalProcessors)` is the processors less one, at least 1, and
  `Default` reads `Environment.ProcessorCount` (the processors the process may use: 16 inside the agent job, so
  15). `econ info` prints it and `econ info --json` carries it as `jobThreads`.
- `JobsLoad` (`Economicon.Cli`): one `JobScheduler.Reduce` a tick over 1,000,000 elements in chunks of 1,024
  (A9's size and body: the chunk's own stream, one draw, one `Fixed64` multiply and a checked add per element;
  the combine halves what came before, so it depends on the order). It owns a scheduler of the thread count
  it is handed, and counts its workers' bytes itself (A10's method).
- `econ bench engine` has two more scenarios, `engine:jobs-load-1-thread` and `engine:jobs-load-8-threads`,
  the second limited to half the first's median of the same pass.
- `BenchmarkScenario` (public, `Economicon.Core`) gained three optional members a mod's scenario can use the
  same way: `MedianLimit` (a limit on its median as a whole percent of another scenario's of the same pass),
  `ParallelWork` (thread count, chunk size, chunk count, for the report) and `AllocatedOnOtherThreads` (the
  bytes it counted on threads the tick's thread cannot read). The report (`--json` and text) carries
  `parallelWork` and `medianLimit` (`ofScenario`, `ofMedianNanoseconds`, `ratio`, `limit`).
- `testmods/TestMod/WidgetInspection`: an ordered reduction with the mod's own combine and chunk streams keyed
  by `testmod:inspection`, on a scheduler and chunk size it is handed, through the public API alone.
- `BenchOptions` moved out of `BenchCommand.cs` into its own file: the verb's file passed the 400-line limit.

**Evidence.** Fast check `GREEN in 11.2s`; all of `Economicon.Cli.Tests` with the slow tier (319 tests), the
quality bench tests (22) and `BenchmarkScenarioTests` (14) green.

| Acceptance | Tests |
|------------|-------|
| cores − 1, at least 1, at 1 core and at many; `info --json` reports it | `JobThreadsTests.DefaultFor_AMachinesLogicalProcessors_IsOneFewerAndAtLeastOne` (1, 2, 3, 16, 32), `Default_OnThisMachine_...`, `InfoCommandTests.InfoJson_...` (whole line), `Info_WithoutJson_...` |
| `jobs-load` on 1 and 8 threads; `--json` has thread count, chunk size, chunk count, median, 99th percentile, maximum, bytes, ratio and limit | `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldJobsLoadOnOneThreadAndOnEightLimitedToHalfTheOneThreadMedian`, `BenchJson_TheEnginesSuite_RunsJobsLoadOnOneThreadAndOnEight_AndBothFoldTheSameSum` (slow; reads every field from the JSON), `BenchParallelScenarioTests.BenchJson_AScenarioThatSaysItsParallelWork_...`, `Bench_AMedianWithinItsLimitOfAnotherScenarios_ReportsTheRatioAndItsLimit_AndExitsZero` (0.4, and exactly 0.5) |
| exit 1 when the 8-thread median is over half the 1-thread median, with stub measurements | `BenchParallelScenarioTests.Bench_AMedianOverItsLimitOfAnotherScenarios_FailsTheScenario_AndExitsOne` (26 of 50 us on the fake clock), `Bench_AMedianLimitedByAScenarioThatDidNotRunBeforeIt_FailsTheScenarioSayingSo_AndExitsOne` |
| same result on any thread count; 0 bytes on the caller and the workers | `JobsLoadTests.RunTick_OnAnyNumberOfThreads_FoldsWhatOneThreadFoldsOverTheSameChunksFirstToLast` (1, 2, 8, 32, against a fold written by hand in the test with no scheduler), `RunTick_AfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker` (1, 8), `BenchParallelScenarioTests.Bench_AScenarioThatCountedBytesOnOtherThreadsInItsMeasuredTicks_FailsOnThem_AndExitsOne` |
| TestMod's reduction, same result with 1 and 8 threads | `WidgetInspectionTests.Inspect_OnAnyNumberOfThreads_LeavesTheBacklogOneThreadCarriesBenchToBench` (1, 2, 8, against a hand fold, and unequal to the same fold under an engine system's ID), `Inspect_ASecondTick_...`, `Inspect_AfterWarmUp_AllocatesNothing` |

Red first: `DefaultFor` "Expected: 15 But was: 16"; the load with its streams keyed by half the tick number
"Expected: 4117750519657221 But was: 4135630429906650"; the bench tests against a verb that ignored the new
members (exit 0 where 1 was expected, no `parallelWork` key, "bytes 0" for 6,400); TestMod's reduction with a
combine that kept only the last bench "Expected: 17 But was: 1". The pass's sum, `0x030B47FBA13AE3FB`, is the
one a throwaway program folds by hand with no scheduler over the pass's 111 ticks (`tmp/t4/fold/`,
git-ignored), and both thread counts report it.

Throwaway changes (each reverted): one object allocated in every chunk turned
`RunTick_AfterWarmUp_AllocatesNothing...` red at 1 thread (11,760 B on the caller: 98 chunks, 5 ticks, 24 B) and
at 8 (1,368 B on the caller and 10,392 B on the workers, the same 11,760), and in Release `econ bench engine`
reported `bytes 2368248` for both runs (977 chunks, 101 ticks, 24 B: every worker's bytes to the byte) and
exited 1.

**The numbers** (owner's PC, Ryzen 9 9950X3D, Release, `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll
bench engine`). Processors allowed: 16-31 (mask 0xFFFF0000), 16 logical processors, the agent job. What else
was running: 7 to 8 `claude` sessions (the other M1 lanes); processors 16-31 at 1 to 10 % around the recording
runs, 0 to 15 `dotnet` processes from other lanes during the later runs.

| run | 1 thread median / p99 / max us | 8 threads median / p99 / max us | 8-to-1 (limit 0.5) | bytes | exit |
|-----|-------------------------------:|--------------------------------:|-------------------:|------:|-----:|
| first three, no baseline yet | 3171 to 3250 / 3269 to 3454 / 3270 to 3540 | 470 to 552 / 507 to 668 / 507 to 691 | 0.145 to 0.172 | 0 | 1 (baseline missing) |
| `--record`, five runs | 3163 to 3279 / 3216 to 3459 / 3226 to 4068 | 411 to 467 / 434 to 570 / 440 to 587 | 0.128 to 0.147 | 0 | 1 (recording) |
| after recording, agent processors at 20 % and 43 % | 3847, 3240 / 6503, 3278 / 6583, 3279 | 784, 508 / 868, 552 / 994, 605 | 0.204, 0.157 | 0 | 0, 0 |
| after recording, agent processors at 6 to 8 % | 3173, 3271 / 3293, 3469 / 3382, 3548 | 461, 410 / 477, 434 / 484, 437 | 0.145, 0.125 | 0 | 0, 0 |
| one burst from other lanes (two passes) | 6120, 5964 / 10063, 22431 / 14178, 23758 | 971, 787 / 41533, 1502 / 51552, 1622 | 0.159, 0.132 | 0 | 1, 1 |

Baselines committed in `benchmarks/baselines.jsonl` (two new lines, nothing re-recorded): 1 thread 3,168,500 /
3,266,200 / 3,274,400 ns; 8 threads 437,000 / 475,400 / 486,300 ns. In the four runs after recording the whole
suite exited 0, `diag-load` among them at medians of 52 to 54 us against its stored baseline. In the burst
every scenario but one failed its own time budget, the five this task did not touch included (`diag-load`
maximum 4.2 ms, `fixed-math` 99th percentile 11 ms, `dmath` maximum 24 ms): a miss measured under load, so by
goal.md it was measured again, and passed four times. The ratio held in the burst too. No miss is parked.

`econ bench engine --json`, the two runs' lines (one of the loaded passes):
`{"scenario":"engine:jobs-load-8-threads","passes":true,"medianNanoseconds":787400,"percentile99Nanoseconds":1502100,"maximumNanoseconds":1621500,"hitches":0,"allocatedBytes":0,"produced":"0x030B47FBA13AE3FB","parallelWork":{"threadCount":8,"chunkSize":1024,"chunkCount":977},"medianLimit":{"ofScenario":"engine:jobs-load-1-thread","ofMedianNanoseconds":5963600,"ratio":0.132,"limit":0.5}}`.

**What I looked at.** `econ info` ("Job threads by default: 15 (the logical cores less one, at least one)") and
`econ info --json` (`"jobThreads":15`); the text and JSON reports of `econ bench engine` above, where both runs
print `produced 0x030B47FBA13AE3FB` and the 8-thread run prints "the median of 460900 ns is 0.145 of
engine:jobs-load-1-thread's median of 3173300 ns; its limit is 0.5."

### Decision: how `econ bench` expresses the 8-to-1 check (T4, 2026-12-09)
**Options:**
1. *Two scenarios, and a limit the second declares against the first* (`BenchmarkScenario.MedianLimit`: at most
   N percent of another scenario's median, measured earlier in the same pass). Each thread count is a scenario
   with its own name, so each has its own baseline, report line and A/B pairing with no change to those; a mod
   declares the same for its own parallel scenario. Prior art marks a baseline the same way and stops at
   reporting: BenchmarkDotNet, "You can mark a method as a baseline with the help of
   `[Benchmark(Baseline = true)]`", and its Ratio column "contains the mean value of the ratio distribution";
   the page says nothing about failing a run on a ratio. Google Benchmark's `compare.py filters` compares "two
   different benchmark families within one benchmark binary", its columns "calculated as `(new - old) / |old|`",
   and names no failing threshold either. So the limit and its exit code are this engine's own, as its
   budgets are.
2. *One scenario that runs both thread counts in one tick and checks the ratio itself.* The verb measures one
   tick function: the report would hold one median, not two, and the goal asks for both runs' numbers and a
   baseline each.
3. *A check written into the verb for these two names.* Nothing a mod's scenario could use, and a closed list
   inside the verb (moddability rule).
**Sources:** https://benchmarkdotnet.org/articles/features/baselines.html and
https://raw.githubusercontent.com/google/benchmark/main/docs/tools.md (both read 2026-12-09 through the
session's page-fetching agent, which returned the quoted words); the stub-measurement tests above.
**Chosen:** option 1. The verdict is taken in whole nanoseconds times a whole percent (a median exactly at
the limit passes; tested at 25 of 50 us); the `ratio` in the report is for a reader, three decimals, and is
`null` against a median of 0 ns. A limit naming a scenario that has not run in the pass fails the scenario with
a line that says so, rather than passing unchecked. `--against` does not judge or print the limit (the child
pass's own exit is read, not obeyed, as for time budgets): a follow-up.

### Decision: how the workers' bytes reach `econ bench` (T4, 2026-12-09)
`ScenarioMeasurement` reads `GC.GetAllocatedBytesForCurrentThread()`, the tick's thread only; goal.md asks for
0 bytes on every thread that runs the work.
**Options:**
1. *The scenario counts its other threads' bytes and hands the verb the running total*
   (`BenchmarkScenario.AllocatedOnOtherThreads`, read before and after the measured ticks; the difference is
   added to the tick thread's bytes). `JobsLoad` counts by A10's method, each thread reading its own count at
   its first chunk and at the end of every chunk. Measured cost of those reads, four Release passes each way:
   1 thread 3139 to 3201 us without and 3146 to 3207 us with; 8 threads 405 to 418 us without and 404 to 460
   us with: inside the run-to-run spread. Caught a 24-byte object per chunk to the byte (2,368,248 B).
2. *A process-wide exact count in the verb* (`GC.GetTotalAllocatedBytes(precise: true)`). No scenario code,
   but any other thread's allocation fails the scenario: T1 measured 20 failures in 20 runs with one unrelated
   allocating thread, and the verb's tests run inside a test host that has such threads.
3. *The scheduler reports its workers' bytes.* The right owner once a world's systems run on it (a scenario
   cannot count inside another system's chunks), but a new public member and a way to make every worker read
   its count; not needed for a scenario that owns its reduction.
**Sources:** the measurements above; progress.md, T1, *how zero allocation is checked on workers*.
**Chosen:** option 1. The zero-byte line says "on the tick's thread and the threads the scenario counts
itself" for such a scenario. Left for T9/T10 or `m1-acceptance`: a `core-load` scenario's systems run inside a
world, so option 3 (or the world counting) is the likely answer there.

**Budgets.** goal.md gives `jobs-load` the ratio and no time budget. Both runs carry the frame as their own
budget (median and 99th percentile 6.9 ms, slowest tick 13.8 ms, `dmath`'s shape); the ratio is the limit
that binds (questions.md, A18). Tightening them from the numbers above is a follow-up for the owner.

**Notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `MedianLimit`, `ParallelWork`
and the three new `BenchmarkScenario` members (granted by goal.md). `InfoCommandTests`: the expected JSON line
and text gained the job threads, because this task adds them to `econ info`. `EngineSuiteTests`: the suite's
name list gained the two scenarios, and the whole-suite slow test stores a baseline for each of them, because
this task adds them. `benchmarks/baselines.jsonl`: two new entries for the two new scenarios; no existing line
changed.

**For T5.** No scheduler `econ` builds takes `JobThreads.Default` yet: `jobs-load`'s two counts are the
scenario's definition. The parallel workload T5 adds to `econ diag` is the first to take it.

**Follow-ups (not this goal's unless a later task needs them).**
- `econ bench --against` neither judges nor prints a scenario's `MedianLimit`.
- `MedianLimit` does not check its percent or its scenario name when it is made; a name that is not in the
  pass fails with a message (tested).
- `jobs-load`'s time budgets could be tightened from the measurements (the owner's, or `m1-acceptance`).
- TestMod has no benchmark scenario for its reduction; none was asked for.

Assumptions logged: questions.md A16 to A19.

**The build server's result (T4).** The first five pushes of this task were red on the three OS jobs for one
test, and green on NativeAOT: `EconProcessTests.InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput_...`
(slow tier, `Economicon.Quality.Tests`) starts the built `econ` and compares the whole `info --json` line,
which now ends with the job threads. It was missed here because only the CLI's own tests and the quality
bench tests were run with the slow tier. Its expected line gained `"jobThreads"`, read as the in-process test
reads it (a note for review: the task changes what `econ info --json` prints). Nothing else failed in those
runs: the `jobs-load` tests, the slow one included, passed on Windows, Linux and macOS.
The push with the fix (`f16939c`) is green on the three OS jobs and NativeAOT.

## T5: worker thread numbers in the trace, a log context per job (2026-12-09)

**What changed.**
- `Profiler` (`Economicon.Core`) keeps one ring of zones for each thread of a scheduler (`ZoneRing`, internal):
  `new Profiler(time, capacity, threadCount)`, and `OpenZone(name, in chunk)` records the zone under
  `chunk.ThreadNumber`. `OpenZone(name)` and the two-argument constructor are unchanged and are thread 0, the
  thread the profiler belongs to. `ZoneRecord` gained `ThreadNumber`; `ChromeTrace.Write` writes it as
  `tid` = thread number + 1, so the calling thread keeps `tid` 1 and every existing trace is the same bytes.
  A chunk on a thread the profiler was not made for throws, naming both counts.
- `JsonLinesLog` takes lines from any thread, one whole line at a time. A line's tick and system come from the
  `LogContext` its logger was made with: `log.CreateLogger(category, context)` for a job, whose chunks write
  through that logger; `log.CreateLogger(category)` still carries the log's own `Tick` and `System`.
- `econ diag` runs a parallel load beside the built-in one (`ParallelDiagLoad`: 64 chunks a tick, one zone a
  chunk named `diag.parallel`) on a job scheduler of `JobThreads.Default` threads, or of `--threads <count>`.
  `DiagLoad` is untouched, and so are the run's log and metrics.

**Evidence.** Fast check `GREEN in 14.8s`. With the slow tier: `Economicon.Core.Tests` 3,241,
`Economicon.Cli.Tests` 327, `Economicon.Benchmarks.Tests` 23, and `PublicApiGateTests` + `EconProcessTests`
(7; they run the gate in a copy of the repo and start the built `econ`).

| Acceptance | Tests |
|------------|-------|
| a zone in a chunk is recorded with its thread's number; the caller's zones keep one number | `ChunkZoneTests.OpenZone_InsideAChunk_RecordsTheZoneUnderTheNumberOfTheThreadThatRanIt`, `OpenZone_MoreClosedOnAThreadThanCapacity_KeepsEachThreadsLatestOldestFirst`, `OpenZone_InsideAChunkOnAThreadTheProfilerWasNotMadeFor_ThrowsSayingSo` |
| the written trace: valid JSON, every zone once, each with its thread's `tid`, no two threads on one `tid` | `ChunkZoneTests.Write_ZonesFromChunksOnEightThreads_GivesEachZoneTheTidOfItsThread_AndNoTwoThreadsOneTid` (8 threads, 64 chunks, the `Thread` objects compared) |
| a line from a chunk carries its job's world, tick and system; whole lines from 8 threads while the caller logs too | `ChunkLogTests.Write_FromEveryChunkOnEightThreadsWhileTheCallingThreadLogsToo_WritesWholeLinesEachWithItsOwnContext` (two calls, ticks 42 and 43, 1,280 lines and the caller's, every line parsed), `Write_ThroughALoggerWithAContextOfItsOwn_CarriesThatContextAndNotTheLogs` |
| 0 bytes for a zone and for a line on a worker | `ChunkDiagnosticsAllocationTests.OpenZone_InsideAChunkAfterWarmUp_...` (1, 8), `Write_InsideAChunkAfterWarmUp_...` (1, 8; the typed call and a generated method), `Write_WhileAnotherThreadHoldsTheLog_AllocatesNothingOnTheThreadThatWaits` |
| `econ diag`'s trace holds zones from more than one worker, each on its own `tid`; log, metrics and trace still written | `DiagCommandTests.Diag_OnAGivenNumberOfThreads_WritesAZoneForEveryChunk_EachThreadsUnderATidOfItsOwn` (1, 4, 70 slow), `Diag_ToldNoThreadCount_RunsItsChunksOnTheDefaultNumberOfThreads` (slow), and the verb's existing tests |

Red first: the zone tests against a profiler that ignored the chunk (every record under thread 0, and only 42
of 65 zones held: eight threads writing one ring lose records); the log tests against a logger that ignored
its context ("tick 1 system market" for 42 and pricing) and a log with no gate ("Destination is too short").
Throwaway changes, each reverted: an object allocated in `ZoneRing.Close` gave 307,200 B on 1 thread and
45,672 B on the caller plus 261,528 B on the workers on 8 (the same 200 calls x 64 zones x 24 B); the gate
taken away from the typed line turned the 8-thread log test red 3 runs of 3; the parallel load without its
meeting turned the verb's thread test red 10 runs of 10 (20 threads seen of 70).

**`diag-load`** (owner's PC, Ryzen 9 9950X3D, Release, `econ bench engine`, processors 16-31, 9 `claude`
sessions and about 7 % of the machine busy): three runs, each exit 0 and 0 bytes: median / 99th percentile /
maximum 53.7 / 56.8 / 102.1 us, 54.1 / 58.0 / 129.0 us, 53.8 / 56.8 / 126.7 us, against the stored baseline of
59.4 / 66.5 us (not re-recorded) and 52 to 54 us before this task (T4). `DiagLoad.cs` is not in the diff and
`DiagLoadTests` pass unchanged: the same 1,000 zones and 100 lines a tick.

**What I looked at.** `econ diag --json` (Release, the default of 15 threads): 10,640 events, `tid` 1 to 15;
the built-in load's 10,000 zones all on `tid` 1, the 640 chunk zones spread over all fifteen (191 on the
caller, 1 to 108 on each worker; three workers have exactly the one zone of the meeting). `--threads 4`:
`tid` 1 to 4, chunk zones 298 / 145 / 97 / 100. Both runs: 1,000 log lines, 100 series, and `log.jsonl` the
same bytes in both. A worker's event:
`{"name":"diag.parallel","cat":"zone","ph":"X","pid":1,"tid":15,"ts":749341653033.3,"dur":508.3}`.

### Decision: how a worker's thread number and a job's log context reach zone and log calls (T5, 2026-12-09)
Nothing may be held per thread (no static, `[ThreadStatic]` or `ThreadLocal<T>`), so both travel with the work.
**Options, thread number:**
1. *The chunk itself is the argument*: `profiler.OpenZone(name, in chunk)`. Only the scheduler makes a
   `Chunk`, so a zone cannot be given a number that is not its thread's.
2. *A bare `int`.* Any caller can pass any number; two threads on one number write one ring.
3. *A context object handed to each chunk beside the `Chunk`.* A second argument on every `RunChunk`, for one
   number the chunk already carries (`Chunk.ThreadNumber`, T2).

**Options, log context:**
1. *The logger carries it*: `log.CreateLogger(category, context)` with a `LogContext` (tick, system) the job
   owns; the world is the log's. The thread that makes the call sets the tick before the call (the
   scheduler's publication of the call is the barrier a worker reads it behind). The logging package's
   generated methods and the typed call both take the logger and nothing else, so both work in a chunk.
   Serilog does the same: `var myLog = Log.ForContext<MyClass>();` and "both of the log events will carry
   the `JobId` property".
2. *A context argument on every log call.* The generated methods (`ILogger.Log<TState>`) have no place for
   it, so they could not be used in a chunk, and the typed-log generator of `m1-determinism-analyzers` would
   need a second shape.
3. *A scope* (`BeginScope`, "an IDisposable ... returned by the BeginScope method", lasting "until it's
   disposed"; Serilog's `LogContext` adds properties to "the ambient 'execution context'"): ambient state
   the thread carries, which is what the rule bans. `JsonLinesLogger.BeginScope` still does nothing.

**Sources** (each opened in this session through the page-fetching agent, which returned the quoted words):
https://github.com/serilog/serilog/wiki/Writing-Log-Events , https://github.com/serilog/serilog/wiki/Enrichment ,
https://learn.microsoft.com/en-us/dotnet/core/extensions/logging .
**Chosen:** option 1 of each. Line and zone order between threads is not part of any result: nothing hashes
or reads back a log or a trace (goal.md, *Decisions already made*), and a run's records are read after it.

### Decision: how `Profiler` takes zones from several threads (T5, 2026-12-09)
**Options** (spike under git-ignored `tmp/t5/spike/`, Release, processors 16-31, other lanes running; a tick
closes 1,000 zones on each thread, as `diag-load` does on one; median tick of 20,000, three passes):

| | 1 thread, us a tick | 8 threads, us a tick | 8 threads, 24 busy loops holding the 16 processors |
|---|---:|---:|---:|
| today (one ring, one thread only) | 33.1 to 34.2 | - | - |
| a ring for each thread | 33.5 to 34.1 | 63 to 81 | 52 to 89 |
| one ring, slot claimed with an interlocked add | 36.9 to 37.7 | 165 to 236 | 208 to 262 |
| one ring under a lock | 41.3 to 47.7 | 844 to 889 | 669 to 855 |

A ring for each thread costs the single thread nothing and is 2 to 3 times cheaper than the next option on 8.
Tracy does the same in kind: its header includes `tracy_concurrentqueue.h`, each zone is queued through
`tracy::GetToken()`, a `moodycamel::ConcurrentQueue<QueueItem>::ExplicitProducer*`, and only its fiber mode
takes `m_serialLock`. Padding each ring's counters to a cache line of their own measured 51 to 78 us against
57 to 82 us unpadded on 8 threads, inside the spread, so they are not padded.
**Sources:** the spike; https://github.com/wolfpld/tracy/blob/master/public/client/TracyProfiler.hpp ;
https://perfetto.dev/docs/getting-started/other-formats ("typically includes fields like `pid` (process ID),
`tid` (thread ID), `ts` (timestamp in microseconds)", "`X` (complete) events as slices"). The trace format's
own specification (the Google document Perfetto links) did not load its text, so nothing is quoted from it.
**Chosen:** a ring for each thread number. `capacity` is per thread; records are read thread by thread, each
thread's oldest first; totals are sums. A profiler belongs to one calling thread: every caller on a shared
pool is thread 0 of its own calls, so two callers sharing a profiler would share a ring. Each world brings
its own (design 4.1 lists profiler zones among a world's own services).

### Decision: how `JsonLinesLog` takes lines from several threads (T5, 2026-12-09)
**Options** (the same spike; a tick writes 100 lines on each thread, as `diag-load` does on one):

| | 1 thread, us a tick | 8 threads, us a tick |
|---|---:|---:|
| today (no gate, one thread only) | 4.6 to 4.7 | - |
| one buffer, a `System.Threading.Lock` held for a line | 5.2 to 5.3 | 89 to 93 |
| one buffer, a monitor held for a line | 5.0 | 88 to 90 |
| a buffer for each thread, a lock only to write it out | 4.6 to 4.7 | 10.4 to 11.7 |

1. *One buffer, one gate held for a whole line.* 4 ns a line while one thread writes (0.4 us of `diag-load`'s
   54 us tick); 0.9 us a line when eight threads do nothing but write. Any thread may write, through either
   kind of log call, and the file is in the order the lines were written.
2. *A buffer for each thread.* No gate on a line, 8 times faster when eight threads only write. But the
   thread's number would have to reach every log call, which the generated methods cannot carry (a generated
   method called in a chunk would write the caller's buffer unguarded), and a worker's lines would reach the
   file a buffer at a time, far from the tick they were written in.
3. *A gate per sink*, as spdlog's "thread safe sinks: sinks ending with `_mt`": option 1 with the gate
   one level down; this log has one sink.

**Which gate.** A thread's first blocking wait on a `System.Threading.Lock` allocates: 432 B, and 152 B for the
next thread's (`tmp/t5/lockalloc/`, Release, twice the same); a monitor: 0 B and 0 B. That allocation would
land on a worker at a moment nothing chooses, so the gate is a monitor, entered with `Monitor.Enter` and left
in a `finally`. `Write_WhileAnotherThreadHoldsTheLog_...` makes the wait certain (the log is held by a thread
writing to a stream that does not return) and read 56 B with `Lock`, 0 with the monitor.

**On a machine with no free core** (24 busy loops on the 16 processors): eight threads writing 1,280 lines in
80 calls took 1 to 2 s with `Lock` and 0.37 to 0.47 s with the monitor, against 0.03 s on free cores: a
thread that waits for the log is slow to get a core back, and its call waits for it. Lines from chunks are
meant to be few (T7 limits them per tick); if they turn out not to be, option 2 is what removes the wait.

**Sources:** the two spikes; https://github.com/gabime/spdlog/wiki/Thread-Safety ;
https://learn.microsoft.com/en-us/dotnet/api/system.threading.lock ("a mechanism for achieving mutual
exclusion in regions of code between different threads").
**Chosen:** option 1 with a monitor. An exception's text is made before the gate is taken. T6 moves the
stream write to its own thread and decides the buffers; this decision's numbers are its starting point.

**`econ diag`'s parallel load.** It opens zones and writes no line, because a run's `log.jsonl` is the same
bytes every time (`Diag_RunTwiceWithTheSameArguments_WritesTheSameBytes`) and lines from several threads
arrive in a different order each run. Which thread runs which chunk is chance, so the first chunk each thread
runs waits (on a monitor, no sleep) until every thread has one; with more threads than a tick's 64 chunks, 64
of them. `--threads <count>` was added so the verb's test names its thread count: the default is 1 to 3 on a
build server. With every processor busy a run on the default 15 threads took 0.66 to 0.80 s against 0.10 to
0.13 s on one thread and 2 s on 70 (the scheduler waking and waiting for threads that have no core), which
made `Diag_RunTwice...` take 1.5 s inside `PublicApiGateTests`' copy of the gate and turn it red. So the
verb's tests that are not about threads now pass `--threads 1`, and the 70-thread and default-thread cases
are in the slow tier.

**Notes for review.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `Profiler(time, capacity, threadCount)`,
  `Profiler.OpenZone(name, in chunk)`, `ZoneRecord.ThreadNumber`, `LogContext` and
  `JsonLinesLog.CreateLogger(category, context)` (granted by goal.md).
- `DiagCommandTests.Diag_WritesEveryZoneOfTheWorkloadAsAChromeTraceEvent`: the trace now also holds the 640
  chunk zones, so the test counts both and reads the built-in load's zones by name; its other expectations
  are unchanged. The usage text gained `[--threads <count>]`. `TestModTests`: the built-in zone count is
  10,640 for the same reason. The other `diag` tests gained `--threads 1` (above); none was removed.
- `JsonLinesLog` enters its gate with `Monitor.Enter` on an `object`. The build's rule MA0158 asks for
  `System.Threading.Lock` where an object is only ever locked; it was not suppressed or reconfigured. The
  reason for the monitor is the measured allocation above, and the test that holds it there.

**For T6 to T8.** The log's gate is held while the buffer is written to the stream; T6 takes that write off
it. T7's capture switch goes in `ZoneRing.Open`/`Close` (one flag for all rings). T8: a world hands its
systems a profiler made for the pool's thread count and loggers made with the system's `LogContext`; two
worlds never share a profiler.

**Follow-ups (not this goal's unless a later task needs them).**
- `Profiler.OpenZone(name)` called inside a chunk on a worker writes the calling thread's ring unguarded;
  nothing can tell without per-thread state. The system context of T8 can keep the bare call away from chunks.
- Every thread's ring has the same capacity, so `econ diag` reserves about 0.66 MB a thread (10 MB on 15
  threads) where a worker needs 640 records; a separate worker capacity would cut it. `--threads` has no
  upper limit.
- `ChunkCall._failureGate` and `JobScheduler._callsGate` are `System.Threading.Lock`s; both are taken only
  where something is allocated anyway (a chunk's exception, a caller's first call), so they were left.
- The trace does not name its tracks (a thread-name metadata event); the format's specification did not load
  in this session, so it was not added from memory.
- `econ diag --json` does not report the thread count it ran on; the trace's `tid`s show it.
- `DiagWorkload` hands a mod no scheduler, so TestMod's chunk zones and lines in a `diag` run wait for the
  world's system context (T8).

Assumptions logged: questions.md A20 to A23.

**The build server's result (T5).** This task's first five pushes were red; the sixth (`7af9a24`) is green on
the three OS jobs and NativeAOT. What each red run showed, and what was done:
- *macOS, the commit that still used `System.Threading.Lock`* (`1650e3c`):
  `Write_InsideAChunkAfterWarmUp_AllocatesNothingOnTheCallerOrOnAnyWorker(8)` read 280 B on the workers. That
  is the allocation of a thread's first wait on a `Lock`, found here the same hour and replaced by the
  monitor in `02f74ae`; macOS and Linux are green from that commit on.
- *Windows, every one of the five*: inside the copy of the fast gate that `PublicApiGateTests` runs, T4's
  `JobsLoadTests.RunTick_OnAnyNumberOfThreads_...(32)` took 1.0 to 1.4 s, over the fast tier's second (32
  threads on a 4-core runner while three copies of the gate run at once). Here it takes 20 ms on free cores
  and about 1 s with 24 busy loops on the 16 processors. In one run this task's own 70-thread `diag` case took
  2.6 s the same way, before it was moved.
- *Windows, once*: `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (the quality tests'
  scratch folder) threw an `IOException`. Nothing of this goal's is in it and it passed in the other five
  runs; noted in case it comes back.

With 24 busy loops on the 16 processors the other 32-thread scheduler tests of T2 and T3 took 1 to 5 s each
here, so they would turn the fast gate red on a busy PC as well. The 32-thread cases of
`JobSchedulerChunkTests`, `JobSchedulerChunkStreamTests`, `JobSchedulerReductionTests`,
`JobSchedulerThreadTests`, `JobSchedulerFailureTests` and `JobsLoadTests` are now in the slow tier, which
goal.md expects of the 32-thread runs (*Performance*); they run in the full check and on the build server as
before, and all 90 scheduler tests pass with the slow tier. After the move the fast scheduler tests take 0.4
to 1.0 s each under the same load (20 to 40 ms on free cores).

**Notes for review (added).** Six test files gained `Category = "Slow"` on their 32-thread cases, and
`DiagCommandTests` on its 70-thread and default-thread cases: no test was removed, skipped or loosened, and
each still runs in `check.ps1 -Full` and on the build server.

**Follow-up.** Under that load the 8-thread scheduler tests are close to the fast tier's second (up to 1.0 s
in one pass of three) when every fixture of the namespace runs at once; running those fixtures one at a time
would give room, if a busy PC ever turns the fast gate red on them.

## T6: the log's stream written by a thread of its own (2026-12-09)

**What changed.**
- `JsonLinesLog` owns a writer thread (`LogStreamWriter`, internal; the thread is named "Economicon log
  writer"). A thread that logs copies its line into the buffer being filled, as before; when that buffer is
  full it swaps it for an empty one and the writer thread writes the full one to the stream. The log's gate is
  no longer held while the stream is written.
- `Flush` hands over what is in the buffer and returns once every line written before it is in the stream.
- `JsonLinesLog` is `IDisposable`: `Dispose` flushes, ends the writer thread and joins it; the stream stays
  the host's. A line written after that throws `ObjectDisposedException`. Every place that builds a log
  disposes it now (`DiagRun`, `EngineSuite`, `DiagLoadBenchmark`, TestMod's `WorkshopBenchmark`, the tests).
- If the stream throws, the writer thread stops and the failure is thrown, as the stream threw it, by the
  next hand-over, `Flush` or `Dispose` on the thread that makes it (left alone it would end the process from
  the writer thread, where nothing can catch it).

**Evidence.** Fast check `GREEN in 17.6s`. With their slow cases: `Economicon.Cli.Tests` diag, workshop,
TestMod and scenario tests 83 passed; `Economicon.Core.Tests` log and chunk tests 192 passed.

| Acceptance | Tests (`LogWriterThreadTests` unless named) |
|------------|-------|
| log calls return while the stream is held inside a write | `Write_WhileTheStreamIsHeldInsideAWrite_ReturnsAndNothingReachesTheStreamUntilItIsReleased` |
| after release every line reaches the stream once, in the order each thread wrote them | `Write_FromTwoThreadsWhileTheStreamIsHeld_ReachesTheStreamOnceEachInTheOrderEachThreadWroteThem` (2 x 500 numbered lines, each parsed) |
| `Flush` returns only when the lines before it are in the stream | `Flush_WhileTheStreamIsHeld_ReturnsOnlyOnceTheLinesBeforeItAreInTheStream`; every older test reads its stream right after `Flush` |
| disposing writes everything, stops and joins the writer; the stream is written by the log's own thread | `Dispose_WithLinesNotYetInTheStream_WritesThemOnTheLogsOwnThreadAndEndsIt`, `Dispose_ASecondTime_DoesNothing`, `Write_AfterDispose_ThrowsObjectDisposedException` |
| the fall-behind case: the thread waits and every line arrives | `Write_MoreThanTheBuffersHoldWhileTheStreamIsHeld_WaitsForTheWriterAndEveryLineArrives` (20,000 lines, twice what the buffers hold; the thread is seen waiting with some lines taken and none in the stream) |
| 0 bytes on the thread that logs, hand-over included | `JsonLinesLogTests.Log_GeneratedMethod...AllocatesNothingPerCall` and `Write_AnIntegerAndAString...` (11,000 lines, 18 hand-overs), `ChunkDiagnosticsAllocationTests.Write_InsideAChunk...` (1, 8), `Write_WhileEveryBufferIsFull_AllocatesNothingOnTheThreadThatWaits` (the wait itself, its first included) |
| a stream that fails | `Flush_AfterTheStreamFailedAWrite_ThrowsTheStreamsFailure_AndSoDoesDispose` |
| `econ diag`'s log file is complete when the verb returns | the verb's existing tests (1,000 lines, the same bytes twice), and looked at below |

Red first: the first, second and fourth test against the log as it was ("The log calls did not return while
the stream was held", after 5 s; "Expected: in range (1,9999) But was: 0", no line taken before the thread
waited). The others were written with their code, so each was seen red on a throwaway change, reverted:
`Flush` without its wait ("Flush returned while the stream was held"), `Dispose` without its flush (no line in
the stream, no writing thread), the disposed check removed ("no exception thrown"), the stream's failure not
thrown ("no exception thrown").

**`diag-load`** (owner's PC, Ryzen 9 9950X3D, Release, `econ bench engine --json`, processors 16-31, 9 `claude`
sessions, 4 to 10 % of the machine busy when looked at). The build before this task (`b09aca5`, exported to
git-ignored `tmp/t6/before/`) and this one, run in turn; median / 99th percentile / maximum, all 0 bytes;
stored baseline 59.4 / 66.5 / 186.0 us, not re-recorded:

| pair | before | after |
|------|--------|-------|
| 1 | 58.8 / 62.1 / 195.1 us, exit 0 | 59.3 / 62.9 / 119.3 us, exit 0 |
| 2 | 58.9 / 63.4 / 125.6 us, exit 0 | 58.9 / 62.5 / 116.8 us, exit 0 |
| 3 | 58.9 / 62.1 / 109.9 us, exit 0 | 59.8 / 63.8 / 116.9 us, exit 0 |

The standalone program (`benchmarks/Economicon.Benchmarks`): 60.5 / 65.1 / 109.2 us, "0 B on the tick's
thread, 0 B in the whole process", so the writer thread allocates nothing either. T5 measured 53.7 to 54.1 us
on a quieter machine; the old build reads 58.8 to 58.9 now, so the difference is the machine.

An earlier set of three pairs, with four buffers and a busier machine, is what led to sixteen (decision
below): after 61.6 / 95.1 / 2233.6 (exit 1, the maximum over 2 ms), 59.5 / 77.1 / 169.8 (exit 0),
68.4 / 114.1 / 2273.5 (exit 1); before 60.3 / 64.7 / 132.5, 59.7 / 63.2 / 129.4, 61.6 / 92.0 / 1011.9. In
those same passes the old build failed `jobs-load-1-thread` twice (99th percentile 7.1 and 7.8 ms) and
`entity-ids` once (a 2.8 ms tick), which have no log in them.

**What I looked at.** `econ diag --json --threads 4`, twice: exit 0; `log.jsonl` 1,000 lines, 108,500 bytes,
every line a JSON object, ticks 0 to 9, the last line "Step 90 of system9 done", and the same bytes in both
runs. The file is written by `Dispose` before the file is closed (`DiagRun`), with no `Flush` call left.

### Decision: how the log's bytes reach the writer thread (T6, 2026-12-09)
**Options** (spike under git-ignored `tmp/t6/spike/`, Release, processors 16-31, other lanes running; a tick
copies 100 lines of 110 bytes after 50 us of other work, which is `diag-load`'s pace; 10,000 ticks, three
passes; median / 99th percentile / maximum in us a tick):

| | to `Stream.Null` | to a file | to a stream that takes 2 ms a write |
|---|---|---|---|
| today: the thread that fills the buffer writes it | 51.4 / 51.5-51.8 / 71-107 | 51.4 / 94-98 / 133-238 | 51.4-51.6 / 2053 / 2059-2089 |
| whole buffers swapped with a writer thread, 4 of them | 51.4 / 53-55 / 72-88 | 51.4-51.8 / 55.2-55.6 / 80-113 | 51.5-51.8 / 1759-1790 / 1808-10264 |
| one ring of bytes (256 KiB), the writer thread writing from its tail | 52.6-52.7 / 56-57 / 73-98 | 52.6-52.7 / 57-60 / 91-3754 | 52.8-53.7 / 1749-1753 / 1797-1812 |

1. *Whole buffers change hands.* The thread that fills a buffer swaps it for an empty one under a monitor and
   the writer writes the full one: one copy of every byte, as today, and 1.7 us a hand-over at the median
   (4.7 us at the 99th percentile; 17,162 hand-overs in 100,000 `diag-load` ticks of the real code). With a
   file the 99th percentile falls from 94-98 to 55 us, which is the file write leaving the tick.
2. *A ring of bytes.* No swap, but every write has to deal with the ring's end (a number is formatted into
   one span, text is transcoded into one), and each line takes the writer's lock: twice the median when ticks
   do nothing else (2.8 against 1.4 us), 1.2 us a tick more at `diag-load`'s pace.
3. *A queue of messages the writer formats*, as spdlog has ("All the queue slots are pre-allocated on
   thread-pool construction (each slot occupies ~256 bytes on 64bit systems)") and NLog and Serilog have (a
   limit of 10,000 events). A line here is a template and a span of values of any length, or an exception; a
   slot of fixed size cannot hold it, and the line's tick and system would have to be copied at the call.
   Not measured: the tick already pays only for the copy.

**How many buffers.** On free cores, to a file: with 2 a tick waited for the writer once in two passes of
three, with 4, 8 and 16 never. With the real code under the load of the other lanes (`diag-load`, 100,000
ticks, `Stream.Null`, a temporary counter in the writer, eight rounds in turn), waits for the writer in
800,000 ticks: **351** with 4 buffers (per round 143, 92, 22, 54, 36, 0, 4, 0; a wait took 0.4 to 1.7 ms at
the median, 50 ms at the longest), **37** with 16, **1** with 64. Those waits are the machine giving the
writer thread no core, not the stream: in the same rounds 385 ticks were over 500 us with no wait at all.
Three empty buffers last 17 `diag-load` ticks, 0.9 ms when ticks run back to back; fifteen last 5 ms.
**Sources:** the spike and the probe (`tmp/t6/`);
https://github.com/gabime/spdlog/wiki/Asynchronous-logging (the address with `6.-` in it gave the wiki's home
page); https://github.com/NLog/NLog/wiki/AsyncWrapper-target ("Integer Default: `10000`", "Activates
batch-writing of log events for even better performance");
https://logging.apache.org/log4j/2.x/manual/async.html ("The RingBuffer will be pre-allocated at first use
and will never grow or shrink"). Each opened in this session through the page-fetching agent.
**Chosen:** option 1 with 16 buffers of 64 KiB: 1 MiB a log, made when the log is. 64 would be 4 MiB for
every world. Empty buffers are taken last-returned first, so while the writer keeps up only two are ever
touched. The log's gate (T5) still guards a line; the exchange has a monitor of its own, so a thread waiting
for an empty buffer in the middle of a line keeps the log's gate and no other line can land inside its own.

### Decision: what happens when the writer falls behind by more than the buffers hold (T6, 2026-12-09)
**Options:**
1. *The thread that logs waits* for the writer to free a buffer; every line arrives. spdlog's default
   ("Block the caller until there is more room (default behaviour)") and Log4j's ("blocks the calling thread
   until the event can be added to the queue"; "the application will end up logging at the speed of the
   slowest appender").
2. *Drop the line and count it.* Serilog's default ("The default memory buffer feeding the worker thread is
   capped to 10,000 items, after which arriving events will be dropped", counted in `DroppedMessagesCount`)
   and NLog's ("Default: Discard"; "it's possible that messages will be lost. This is intended behavior").
   spdlog offers it as `overrun_oldest`, Log4j as `Discard`.

**Measured** (the spike, with dropping as a switch; lines dropped):

| | wait | drop |
|---|---|---|
| a stream that takes 2 ms a write, `diag-load`'s pace | the tick waits at every buffer: 99th percentile 1.76 to 1.80 ms (2.05 ms today) | 99th percentile 52.5 to 54.6 us; 842,920 to 844,705 of 1,000,000 lines lost |
| a file, free cores | no wait with 4 buffers | 0, 145, 0 of 1,000,000 lost with 4 buffers |
| a file, 24 busy loops on the 16 processors | 0 to 3 waits | 0, 95, 0 of 500,000 lost with 4 buffers; 0, 0, 1,455 with 16 |
| 11,000 lines back to back into memory (the allocation tests' shape), busy | - | 520, 159, 0, 103, 0 of 11,000 lost with 4 buffers; none with 16 or 64 |

Dropping keeps the tick's time whatever the disk does, and it loses lines whenever the writer thread has no
core for a moment, on a disk that is perfectly well: a run's log, the byte counts the allocation tests
assert, `econ diag`'s "same bytes twice" and the work `diag-load` is measured doing would then depend on how
busy the PC was. Waiting costs the tick the disk's time only once the writer is a whole megabyte behind, and
never more than today's write on the tick thread did (1.76 ms against 2.05 ms on the slow stream).
**Sources:** the spike; the spdlog and Log4j pages above;
https://raw.githubusercontent.com/serilog/serilog-sinks-async/dev/README.md ; the NLog page above.
**Chosen:** option 1, wait. What it leaves open, said plainly: a disk that stops answering for longer than a
megabyte of lines takes to write still stops the tick, as it does today. T7's limit on lines a tick bounds
how fast that megabyte fills (at 60 ticks a second `diag-load`'s 100 lines a tick fill it in 1.4 s). If a
stalled disk must never stop a tick, dropping (with T7's count of dropped lines to report it) is the change:
`LogStreamWriter.Exchange` and a rule that a line is dropped whole.

**Notes for review.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `JsonLinesLog.Dispose()` (granted by goal.md).
- `ChunkDiagnosticsAllocationTests.Write_WhileAnotherThreadHoldsTheLog_AllocatesNothingOnTheThreadThatWaits`
  is now `Write_WhileEveryBufferIsFull_AllocatesNothingOnTheThreadThatWaits`: the old test staged its wait by
  holding the log inside a stream write, and the log is no longer held there, so it could only hang. The new
  one stages the one wait that is left for a thread that logs (every buffer full) and asserts the same thing,
  0 bytes on the thread that waits, over 20,000 lines with the hand-overs before the wait included. Its
  private `HeldStream` moved to `tests/Economicon.Core.Tests/HeldStream.cs`, shared with the new tests.
- The tests that build a log gained `using`; `DiagLoadTests`, `NamesAlreadyInUseTests` and one `ChunkLogTests`
  case name the log in a variable so it can be disposed. No expectation changed and no test was removed.

**For T7 and T8.** The rate limit belongs in `JsonLinesLog.WriteLine`, before the line's first byte. A world
that owns a log disposes it (T8); `Dispose` throws a stream's failure, so a host that wants to go on after a
full disk catches it there.

**Follow-ups (not this goal's unless a later task needs them).**
- When every buffer is full and the writer is not inside a write (it has no core, the stream is fine), the
  thread that logs could write the oldest buffer itself and not wait. Not tried: it puts the stream back on
  the tick thread in exactly the case the goal moves it off, and sixteen buffers took the waits from 351 to 37.
- Each log has a writer thread of its own (the goal's wording), asleep unless a buffer is waiting: 32 worlds
  are 32 sleeping threads and 32 MiB of buffers. One writer for several logs would cut both.
- `econ bench` counts the tick thread's bytes for `diag-load`, not the writer thread's; the standalone
  program's whole-process count (0 B) is what shows the writer allocates nothing.
- Lines reach the stream when a buffer is full or on `Flush`, as before: a log file being followed while a
  game runs shows nothing until 64 KiB are written. A flush every N ticks from the world would fix it.
- The half-written line of a call that throws from a hand-over (the stream failed) stays in the buffer.

Assumptions logged: questions.md A24 to A26.

**The build server (T6).** The first push of this task (`d3578ed`) is green on the three OS jobs and NativeAOT.
The docs-only push before it (`b09aca5`) was red on Windows alone:
`Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (the quality tests' scratch folder) threw the
same `IOException` T5 noted, now twice in this goal's Windows runs. Nothing of this goal's is in it; a
follow-up for whoever owns that test: its wait for the folder to be released is too short for a hosted runner.

## T7: the diagnostics cost model (2026-12-09)

**What changed.**
- `Profiler.Capturing` (a settable `bool`, off on a new profiler). While it is off `OpenZone`, with or without
  a chunk, returns a zone that holds no ring: one check, no time read, nothing recorded, 0 bytes, and closing
  it does nothing. While it is on, zones are recorded as before. A zone belongs to the capture it was opened
  in: opened while off it records nothing even if the capture starts before it closes, opened while on it is
  recorded whole even if the capture stops first. Arguments are checked either way.
- `new JsonLinesLog(output, world, minimumLevel, linesPerTick)`: at most that many lines are written while the
  log's `Tick` stays the same, from every logger and thread together (a log is one world's). The lines past it
  are not written but counted, and when `Tick` moves on (or the log is disposed) a tick that dropped any gets
  one line of the log's own:
  `{"world":7,"tick":5,"system":"","level":"warn","category":"economicon.log","message":"Lines dropped over the limit of 3 a tick: 2"}`.
  `LinesWritten` and `LinesDropped` are the totals. The three-argument constructor has no limit.
- `new MetricSampler(capacity, ticksPerSample)`: values still go through the `Meter` instruments into their
  series' field, and a sample is taken at the end of every `ticksPerSample`-th tick the sampler is told of.
  `Sample(tick)` is now `EndTick(tick)`; the one-argument constructor samples every tick.
- `econ diag`, `diag-load` (the suite's and the standalone program's) and TestMod's benchmark switch the
  capture on, and their logs have a limit of 200 lines a tick, twice the built-in load's 100
  (`DiagLoad.LinesPerTick`). `EngineSuite.DiagLoadLinesWritten` and `DiagLoadLinesDropped` say what a pass's
  log did.

**Evidence.** Fast check `GREEN in 21.2s` after the last code change, and `GREEN in 47.0s` at the end with
the PC a quarter busy. The run between them was red on its time limit alone:
`JobSchedulerLifetimeTests.Run_AfterDispose_Throws(8)` (T2's, untouched here) took 1.1 s against the fast
tier's second while the whole check took 49 s; nothing but these notes had changed since the green run, and
the rerun passed. It is the case T5's follow-up describes (8-thread scheduler tests near the limit on a busy
PC). With their slow cases: `Economicon.Core.Tests` 3,274 passed;
`Economicon.Cli.Tests` diag, TestMod, TestMod bench and engine suite tests 60 passed;
`Economicon.Benchmarks.Tests` 23 passed.

| Acceptance | Tests |
|------------|-------|
| capture off: nothing recorded, no time read, 0 bytes; on: as before | `ProfilerTests.OpenZone_WhileNotCapturing_RecordsNothingAndReadsNoTime` (a `FakeTime` that counts its reads), `OpenZone_WhileNotCapturing_AllocatesNothing`, `Capturing_OfANewProfiler_IsOff`, `OpenZone_OpenedBeforeTheCaptureWasSwitchedOn_RecordsNothingWhenItCloses`, `OpenZone_ClosedAfterTheCaptureWasSwitchedOff_IsRecordedWhole`, `OpenZone_WhileNotCapturingWithNoName_ThrowsNamingName`, `ChunkZoneTests.OpenZone_InsideAChunkWhileNotCapturing_RecordsNothingOnAnyThreadAndReadsNoTime` (8 threads); every older profiler test, with the capture on |
| the log's limit: at, below and above; one count line for each tick that dropped any | `LogRateLimitTests.Write_NoMoreLinesInATickThanTheLimit_WritesEveryLineAndNoCount` (below, at), `Write_MoreLinesInATickThanTheLimit_WritesTheFirstOfThemAndTheCountOfTheRestWhenTheTickMovesOn` (the exact lines), `Write_OverTheLimitInSomeTicks_WritesOneCountLineForEachTickThatDroppedAny` (three ticks, the last one's count written on dispose), `Write_ThroughALoggerWithAContextOfItsOwn_CountsAgainstTheSameLimit`, `Write_BelowTheEnabledLevel_DoesNotCountAgainstTheLimit`, `Tick_SetToTheTickItAlreadyIs_StartsNoNewCount`, `Log_GeneratedMethodOverTheLimit_IsDroppedAndCountedToo`, `Write_ToALogMadeWithNoLimit_WritesEveryLine`, `Constructor_LimitNotPositive_ThrowsNamingTheLimit`, `Write_FromChunksOnEightThreadsOverTheLimit_WritesExactlyTheLimitAndCountsTheRest`, `Write_OverTheLimitEveryTickAfterWarmUp_AllocatesNothing` |
| N = 10 over 30 ticks: exactly 3 samples, the right values, none between; 0 bytes a tick | `MetricSamplerTests.EndTick_ThirtyTicksOfASamplerThatPublishesEveryTen_HoldsThreeSamplesEachOfItsTenTicksAndNoneBetween` (a counter and a gauge, the sample count read after every tick), `EndTick_TicksNumberedFromAnywhere_PublishesAtEveryTenthTickItWasToldOf`, `AddRecordAndEndTick_OfASamplerThatPublishesEveryTenTicksAfterWarmUp_AllocateNothing`, `Constructor_TicksPerSampleNotPositive_ThrowsNamingIt` |
| `econ diag` still writes a log, metrics and a trace | `DiagCommandTests` and `TestModTests`, unchanged (they pass with the capture on and the limit in place); looked at below |
| TestMod follows the switch, the interval and the limit through the public API | `WorkshopTests.RunTick_WithAProfilerThatIsNotCapturing_RecordsNoZoneAndStillCountsItsWidgets`, `RunTick_WithASamplerThatPublishesEveryTenTicks_GivesItsWidgetsOneSampleForEveryTen`, `RunTick_MoreTimesInATickThanItsLogsLimit_HasItsLinesPastTheLimitDroppedAndCounted`; TestMod's code did not change |
| `diag-load`: the same zones and lines, none dropped | `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` (slow: 10,100 ticks through the verb, 10,100,000 zones, 1,010,000 lines written, 0 dropped), `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing` (fast: the same per tick with the suite's limit) |

Red first, against stubs that did nothing: the capture tests ("Expected: 0 But was: 2" time reads, 64 zones
from chunks, 22,000 zones in the allocation run); the limit tests (5 lines for a limit of 3, 64 for 40 from
eight threads, no count line, "(0, 0)" for the totals); the interval tests (8 samples held where 3 were
expected, "(1251, 12510)" for "(1243, 123850)"). The suite's test was red with a limit of 50 lines a tick,
below the load's 100. TestMod's three tests needed no new code, so each was seen red on a throwaway change
to the engine, reverted (the switch ignored, the interval ignored, the limit ignored: 3 of 3 failed).

**`diag-load`** (owner's PC, Ryzen 9 9950X3D, Release, `econ bench engine --json`, processors 16-31; stored
baseline 59.4 / 66.5 / 186.0 us, not re-recorded; median / 99th percentile / maximum, all 0 bytes). The
build before this task (`f2b11fe`, exported to git-ignored `tmp/t7/before/`) and this one, run in turn:

| pair | before | after |
|------|--------|-------|
| 5 | 59.9 / 64.8 / 126.7 us, exit 0 | 61.6 / 92.7 / 1110.1 us, exit 0 |
| 6 | 59.1 / 63.2 / 148.8 us, exit 0 | 60.2 / 64.7 / 293.1 us, exit 0 |
| 7 | 61.5 / 86.1 / 349.8 us, exit 0 | 60.5 / 64.6 / 124.1 us, exit 0 |
| 8 | 58.8 / 62.4 / 105.9 us, exit 0 | 60.4 / 65.2 / 143.8 us, exit 0 |

In those eight runs all seven scenarios passed. Pairs 1 to 4, ten minutes earlier, ran while the PC was busy
(22 % of the machine; a virtual machine, a browser and the other lanes) and are not a pass or a miss of
either build: every one of the eight exited 1, with one to four of the *other* scenarios failing in each
(`fixed-math` at a 99th percentile of 5.2 ms against a baseline of 1.4 ms, which has no diagnostics in it).
`diag-load` in them: before 62.2 / 98.0 / 325.6, 67.9 / 209.8 / 56,763, 61.4 / 102.5 / 18,540,
60.9 / 64.7 / 118.4; after 65.5 / 108.5 / 2,953.5, 82.2 / 483.2 / 26,017, 79.9 / 98.5 / 1,470.2,
86.9 / 145.4 / 16,200. Three more runs of this build before them: 62.0 / 133.5 / 8,023, 73.8 / 238.8 / 34,838,
66.4 / 111.3 / 7,571, each exit 1. Because those medians read higher after than before, the standalone
program (`benchmarks/Economicon.Benchmarks`, `diag-load` alone) was run in turn eight times each: before
58.9 to 61.0 us (99th percentile 62.8 to 64.8), after 59.1 to 61.3 us (62.9 to 66.0), every run "0 B on the
tick's thread, 0 B in the whole process". So the tick costs the same, to within 0.3 us, with the switch, the
limit and the interval in place.

**What each part saves** (a probe under `tmp/t7/probe/`, Release, the same `diag-load` tick, 20,000 ticks,
three passes; every row 0 bytes):

| | median | 99th percentile |
|---|---:|---:|
| capture on, limit 200 (none dropped), a sample every tick: what `diag-load` runs | 59.8 to 60.4 us | 75.5 to 79.6 us |
| capture off | 21.0 to 21.5 us | 35.3 to 36.4 us |
| capture on, limit 10 (90 of 100 lines dropped and counted) | 49.7 to 51.2 us | 59.5 to 67.9 us |
| capture on, a sample every 10 ticks | 59.6 to 60.1 us | 76.4 to 81.9 us |
| capture off, limit 10, a sample every 10 ticks | 11.2 to 11.3 us | 19.9 to 20.4 us |

A recorded zone costs 39 ns more than one that is not recorded; a dropped line costs 0.11 us less than a
written one; sampling 100 series every tick is 0.2 us, so the interval is about memory and report size more than
time.

**What I looked at.** `econ diag --json --threads 4` (Release), twice: exit 0; `log.jsonl` 1,000 lines,
108,500 bytes, the same bytes in both runs and the same count and size as before this task, no line of the
log's own (nothing dropped), ticks 0 to 9; `metrics.json` ticks 0 to 9 and 100 series (`diag:system0.series0`
is ten 10s); `trace.json` 10,640 events on `tid` 1 to 4. The probe's last column above: zones 0 with the
capture off, 210,000 lines written and 1,890,000 dropped at a limit of 10, 2,100 samples at an interval of
10.

### Decision: the form of the zone capture switch (T7, 2026-12-09)
**Options:**
1. *A settable flag on the profiler, read when a zone opens; the zone remembers the answer.* Tracy does this:
   `ScopedZone`'s constructor sets `m_active( is_active && GetProfiler().IsConnected() )` under
   `TRACY_ON_DEMAND`, returns at `if( !m_active ) return;`, and its destructor checks `if( !m_active ) return;`
   before `MemWrite( &item->zoneEnd.time, Profiler::GetTime() );`. Unreal's trace channels are the same idea
   per channel ("if the required channels are not enabled then the event will not be emitted to the trace
   stream"; `Trace.Enable`/`Trace.Disable` at run time).
2. *A capture object*: `using (profiler.StartCapture())`. A second public type, and a capture that outlives a
   scope (a hitch capture, a dev tool's start and stop buttons) does not fit a `using`.
3. *No profiler at all when nothing captures* (a null the callers check, or a second do-nothing profiler
   type): every system branches on it, or the engine grows an interface for two implementations.
4. *Compiled out* (Unity: "Methods ProfilerMarker.Begin and ProfilerMarker.End are marked with
   ConditionalAttribute ... zero overhead in non-Development (Release) builds"): the design keeps that for
   retail builds, and no retail build kind exists yet (goal.md, *Out*).

**Sources** (each opened in this session through the page-fetching agent, which returned the quoted words):
https://raw.githubusercontent.com/wolfpld/tracy/master/public/client/TracyScoped.hpp ;
https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-insights-reference-in-unreal-engine-5 ;
https://docs.unity3d.com/ScriptReference/Unity.Profiling.ProfilerMarker.html (it answered from
docs.unity.com); the probe above (a zone costs 39 ns less when it is not recorded).
**Chosen:** option 1, `Profiler.Capturing`, one flag for all of a profiler's threads, off until the host
switches it on (design 9: "Zones record only while a capture is on (one flag check otherwise)"). It is a
plain field set between parallel calls, as a job's `LogContext` is; the scheduler publishing the call is what
a worker reads it behind. Unlike Tracy, a zone opened in a capture is recorded even if the capture stops
before it closes: its start and duration are both true, and dropping it would lose the longest zones of the
capture's last tick.

### Decision: the unit of the log's limit, and what is kept (T7, 2026-12-09)
**Options:**
1. *Lines per tick for the whole log, the first N kept.* A log is one world's, so this is the goal's "per
   world per tick". journald: once "more messages than specified in `RateLimitBurst=` are logged by a
   service", "all further messages within the interval are dropped until the interval is over" and "A message
   about the number of dropped messages is generated"; it is "applied per-service, so that two services which
   log do not interfere with each other's limits". The Linux kernel's `___ratelimit` ("not more than
   @rs->burst callbacks" "in every @rs->interval") reports `"%s: %d callbacks suppressed\n"` once the interval
   has passed. Both keep the first lines of an interval and report a count; here the interval is the tick.
2. *Lines per second.* `Economicon.Core` reads no wall clock, and what a log holds would then depend on how
   fast the machine ran: `econ diag`'s log is the same bytes on every run today.
3. *Bytes per tick.* Bounds the buffer more exactly, but a modder cannot count bytes, and one long line could
   use a tick's whole allowance.
4. *A limit for each call site or category*, as Abseil's `LOG_EVERY_N` and `LOG_FIRST_N` have ("Each of these
   maintains a per-statement state object in static storage"): static state per call site, which tier L
   bans, and a hundred call sites under their own limits still add up to no limit for the tick.

**Sources:** https://www.freedesktop.org/software/systemd/man/latest/journald.conf.html ;
https://raw.githubusercontent.com/torvalds/linux/master/lib/ratelimit.c ;
https://abseil.io/docs/cpp/guides/logging (each opened in this session through the page-fetching agent); the
probe above (a dropped line saves 0.11 us of a written line's cost).
**Chosen:** option 1. The tick is the log's own `Tick`, which the thread the log belongs to sets: moving it
on starts the next tick's count and writes the count of the tick before, so the count line sits in the file
before the next tick's lines and carries the tick that dropped them. Setting the same tick again changes
nothing (`econ diag` sets it before every workload). A job's lines carry its context's tick and count
against the tick the log is in. Lines below the minimum level are not lines; the count line itself is
written whatever the minimum level and is not counted. Which lines are the first N when several threads
write is whichever threads came first: a log is not a result (goal.md, *Decisions already made*).

### Decision: the shape of published metrics, and whether they keep the `Meter` instruments (T7, 2026-12-09)
**Options** (a spike under `tmp/t7/spike/`, Release, `diag-load`'s shape: 1,000 values a tick across 100
series, half counters and half gauges, 20,000 ticks, three passes, the same numbers each pass):

| | a tick | allocated |
|---|---:|---:|
| `Counter<long>.Add` and `Gauge<long>.Record`, the listener's callback adding into a field of the series (today) | 3.2 us | 0 B |
| a field of the series written directly (an engine type of our own, no `Meter`) | 0.8 us | 0 B |
| observable instruments reading the author's own field, read every tick | 4.8 to 5.0 us | 10,320 B a read |
| the same, read every 10 ticks | 0.7 us | 10,320 B a read |

1. *Keep the instruments for registering and for recording*: 3.2 ns a change, no allocation. The .NET
   guidance gives the same order ("typically just a few nanoseconds" for a `MeterListener`; "tens to
   hundreds of nanoseconds when measurements are being collected by a high-performance collection library").
   What a change does is add to one field; nothing is published until the tick that samples.
2. *Our own counter and gauge types.* 2.4 ns a change less (2.4 us of `diag-load`'s 60), for an API of our own
   that every mod learns in place of the one .NET documents, and a departure from design 9 ("`System.
   Diagnostics.Metrics` instruments registered by modules").
3. *Observable instruments*, which is where the .NET guidance sends the hottest paths ("using Add would
   create more than one million calls per second per thread, using ObservableCounter may offer more
   opportunity for optimization ... a callback that will read the current total from a variable the code
   maintains"). Each read allocated 103 bytes an instrument here, in a tick, so it cannot be used on a tick
   path at all.

**Sources:** the spike; https://learn.microsoft.com/en-us/dotnet/core/diagnostics/metrics-instrumentation ;
https://learn.microsoft.com/en-us/dotnet/core/diagnostics/metrics-collection (both opened in this session
through the page-fetching agent).
**Chosen:** option 1. The sampler is handed N (`ticksPerSample`) and counts the ticks it is told have ended
(`EndTick`); at every N-th it takes one sample for each series, carrying that tick's number: a counter's is
what the N ticks added, a gauge's the last value. It counts calls and does not read the tick's number, so a
world loaded at tick 1,234 gets its first sample ten ticks later, each sample covering ten whole ticks. A
system with a loop hot enough to feel 3 ns a change keeps a local total and calls `Add` once, which the
instrument's own API already allows.

**Notes for review.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `Profiler.Capturing`, the four-argument
  `JsonLinesLog` constructor, `JsonLinesLog.LinesWritten` and `LinesDropped`, the two-argument
  `MetricSampler` constructor, and `MetricSampler.EndTick` in place of `Sample` (granted by goal.md).
- Five tests of `MetricSamplerTests` are renamed `Sample_...` to `EndTick_...` with the method they test;
  their bodies and expectations are unchanged apart from the call's name. No test was removed.
- Tests and callers that record zones construct their profiler with `{ Capturing = true }`, because a new
  profiler no longer records (`ProfilerTests`, `ChromeTraceTests`, `ChunkZoneTests`,
  `ChunkDiagnosticsAllocationTests`, `DiagLoadTests`, `WorkshopTests`, `ScenarioMeasurementTests`). No
  expectation changed.
- `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing` builds its log with the suite's limit and also
  asserts the log's own counts; `EngineSuiteTests`' `diag-load` test gained two assertions.

**For T8 to T10.** A world hands its systems a profiler (capture off unless the host asks), a sampler made
with the metrics interval and a log made with the rate limit, and calls `metrics.EndTick(tick)` and sets
`log.Tick` once a tick; its systems' jobs log through loggers made with the system's `LogContext`. The
8-world measurement's three variants are: no call made, `Capturing` off, `Capturing` on.

**Follow-ups (not this goal's unless a later task needs them).**
- A run that ends between two samples leaves its last ticks' values unpublished (25 ticks at N = 10 give two
  samples). A call that publishes what is pending, for the end of a run, would close it.
- Every level counts against the limit, so a tick that has used its lines drops an error as it drops a
  note. Letting errors through, or a share kept for them, is a choice for whoever feels it first.
- A dropped line that carries an exception still pays for the exception's text, made before the log is held.
- `econ diag --json` does not print the lines its log dropped; the log's own line in `log.jsonl` says it.
- `Zone`'s ring is now optional, so `default(Zone).Dispose()` does nothing where it used to throw (one of
  the M0 follow-ups goal.md lists as out of scope; it came with the switch).

Assumptions logged: questions.md A27 to A30.

## T8: merged `main`; blocked, waits on two other lanes (2026-12-09)
**What happened.** T8 is the first task not passing. As its first criterion says, it started by merging
`origin/main` (50 commits: `m1-determinism-analyzers`, the empty `Economicon.Content` project, the CI test-host
timeout). Merge commit `c0c6f2b`, pushed.

- One conflict, `src/Economicon.Core/PublicAPI.Unshipped.txt`: both sides appended lines at the end of the
  file (this goal's scheduler, capture switch, rate limit and sampler members; main's `LogMessageAttribute`).
  Both kept, this goal's first. Every other file merged by itself.
- `pwsh -NoProfile -File scripts/check.ps1` after the merge commit: `GREEN in 32.6s` (build, fast tests, guard
  scan). Before the commit the guard scan was red on fifteen other goals' `goal.md` files: with the merge not
  yet committed the scan's base is the old branch point, so main's own changes look like this branch's. It
  cleared with the commit, as `scripts/test-gates.sh` expects of a merge of main; no file was reverted.
- No "Notes for review" line was added by the merge once committed (the six listed are T7's).

**Blocked.** Neither child T8 needs is on `main`: `origin/main` has no `World`, system context, table store or
hash-trail type (`git grep` over `origin/main -- src` for `class World`, `HashTrail`, `TableStore`: nothing),
and no `work/m1-world-schedule/` or `work/m1-table-stores-hashing/` folder. Their branches exist
(`origin/goal/m1-world-schedule` at `487059e`, 9 of 10 tasks passing; `origin/goal/m1-table-stores-hashing` at
`943ed8a`, 4 of 9, itself waiting on another lane). By goal.md, *Waiting on other lanes*, T8's `blocked_by` is
set to "waits on `m1-world-schedule` and `m1-table-stores-hashing` reaching main" (not an owner question) and
no stand-in world, store or trail is built. T9 and T10 depend on T8, so no task is workable; `status.md` says
`stuck`. A later session fetches, and clears the mark once both children are on `main` (questions.md, A3).

**Seen on the way, for T10.** With main merged the six determinism rules already run on this branch:
`quality/Economicon.props` references `Economicon.Analyzers` from every project, `Economicon.Core` and
`testmods/TestMod` are both stamped tier L, and the build above is clean with no `ECON01xx` suppression in
`src/Economicon.Core`, `src/Economicon.Sim` or `testmods` (`git grep`: nothing). T10 still confirms it at its
own merge, when the jobs code that reaches the world exists.

**Not run.** The full check and the Release benchmarks: the merge changed no scheduler or diagnostics code,
and CI runs the full check on this push.

## T8: the scheduler in the world's system context, two worlds on one pool, the stores sweep, TestMod's system (2026-12-09)

**Unblocked.** `origin/main` now holds `m1-world-schedule` and `m1-table-stores-hashing` (merged into this
branch in `a929e46`; `World`, `WorldBuilder`, `SystemContext`, `TableStore`, `HashTrail` are the names they
shipped). Nothing was left to merge when the task started (`git rev-list --count HEAD..origin/main`: 0).

**What changed.**
- `Economicon.Sim`: `WorldBuilder.Jobs` and `WorldBuilder.ChunkSize` (both required; a chunk size under 1 is a
  `WorldLoadException`), `World.ChunkSize`, and on `SystemContext` the members `Jobs`, `ChunkSize` and
  `ChunkStream(in Chunk)`, which is `RandomSource.ForChunk(Seed, System, chunk.Index, Tick)`. No pool is a
  static: the world keeps the scheduler its host handed it and puts it in every system's context.
- The metrics interval and the log's limit were already the host's: it builds the `MetricSampler` (with its
  ticks per sample) and the `JsonLinesLog` (with its lines per tick) and hands both to the builder, and the
  world calls `Metrics.EndTick` and moves `Log.Tick` on once a tick. No code changed for them; two tests now
  show it through a world.
- Every host that builds a world hands it a scheduler and a chunk size: `econ diag` its run's scheduler,
  `econ bench`'s two world scenarios and the benchmark program one of the calling thread alone (none of their
  systems splits its work, and such a scheduler makes no thread), the tests the same.
- `testmods/TestMod`: `WidgetInspection` is now an `ISystem` that reaches the scheduler, the bench size and
  each bench's stream through its context and writes its tally to a store of the mod's own;
  `InspectionModule` registers the store and the system. The form T4 built (a scheduler and a seed handed to
  the mod's constructor) is gone: a mod's system gets them from its world.

**Evidence.** Fast check `GREEN in 41.3s` (build, fast tests, guard scan). Tests, all in
`tests/Economicon.Sim.Tests` unless named:

| Acceptance | Tests |
|------------|-------|
| scheduler, chunk size and chunk streams through the context; handed in by the host | `WorldJobsTests` (7: the same scheduler object and chunk size reach the system; a chunk's stream is the one `RandomSource.ForChunk` gives for that seed, system, chunk and tick, on 1, 2 and 8 threads at the second tick; a chunk size under 1 fails the load) |
| metrics published from the world's tick every N ticks | `WorldMetricSampleTests.Advance_WithASamplerOfEveryTenTicks_PublishesAtEveryTenthTickWhatThoseTenTicksAdded` (30 ticks: 3 samples, at ticks 9, 19, 29, each 10 ticks' worth) and `..._PublishesNothingBetweenTwoTenthTicks` (9 and 15 ticks) |
| the log's limit, handed in by the host, counted per tick of the world | `WorldLogContextTests.Advance_WithALogOfOneLineATick_WritesEachTicksFirstLineAndCountsTheSecondAsDropped` |
| two worlds, different seeds, one shared pool, two threads, 100 ticks | `WorldSharedPoolTests.Advance_OfTwoWorldsOnOneSharedPoolFromTwoThreads_GivesEachTheTrailItsSeedGivesAlone` (a pool of 4; "alone" is a scheduler of one thread; the two trails differ; 200 entries each) |
| the stores sweep, 100 ticks, 1, 2, 8 and 32 threads | `WorldThreadSweepTests` (slow tier, so `check.ps1 -Full`; 3 cases against the 1-thread trail; 10,000 rows in 157 chunks; every one of the 200 hashes distinct) |
| 0 bytes a tick | `WorldAllocationTests.Advance_OfAWorldWhoseSystemsRunOnTheSchedulerAfterWarmUp_AllocatesNothing` (1 and 8 threads) |
| TestMod's system through its world's context, result in the trail, 1 and 8 threads | `tests/Economicon.Cli.Tests/WidgetInspectionTests` (9: the tally a single thread stamps by hand, on 1, 2 and 8 threads; the trail holds the hash of a table holding each tick's tally for 20 ticks, on 1 and 8; a module of no widgets fails the load naming the module; 0 bytes a tick) |

The new slow tests were also run in Release, as the full check runs them
(`dotnet test tests/Economicon.Sim.Tests -c Release --filter "FullyQualifiedName~WorldThreadSweep"`): 3 passed,
13 to 81 ms each.

**Red.** The first tests did not compile (no `Jobs`, `ChunkSize` or `ChunkStream`); a stub that compiled was
refused by the build (unused parameter, member could be static), so the members were wired and each test was
then seen red on a throwaway change, reverted with `git checkout` and never committed:

| Throwaway change | Result |
|------------------|--------|
| partials written to their slots in the order chunks finished (`ChunkReduction`) | sweep red on 2, 8 and 32 threads at tick 0, store `fields:total` (`Expected: ... Hash = 8304431577924570137`, `But was: ... 2484902117870857054`); shared pool red |
| **one chunk's partial out of order**: chunk 79 folded before chunk 78 whenever a worker ran chunk 79 | sweep red on 2, 8 and 32 threads: `Values differ at index [1]`, `Expected: HashTrailEntry { Tick = 0, Store = fields:total, Hash = 1208695781646082312 }`, `But was: ... Hash = 14400584045737273588` |
| the same for chunks 0 and 1 | shared pool red (tick 1); sweep green, because the mistake never happened there: the calling thread takes a call's first chunks itself before a worker wakes, so no worker ran chunk 1 in 100 ticks |
| a chunk's stream keyed by the thread's number, not the chunk's | 7 red: the chunk-stream tests, the sweep, the shared pool |
| a chunk's stream not keyed by the tick | chunk-stream tests red on 1, 2 and 8 threads |
| chunk 20 folded before chunk 19 whenever a worker ran chunk 20 | TestMod's tally and trail tests red on 8 threads |

**A weak test found and fixed on the way.** As first written the sweep's reduction combined with "half of
what came before, plus this chunk", and the one-chunk change above passed it on every thread count: halving
157 times forgets all but the last thirty-odd chunks in a `Fixed64`, so a misplaced early partial left the
same bits. The test's combine now grows what came before by a sixty-fourth, so every chunk weighs differently
in the total (commit `test: the sweep's combine weighs every chunk`). TestMod's combine had the same shape
(`combined / 2 + partial` over counts of about 18: only the last five benches reached the result) and is now a
turn-and-stamp (`long.RotateLeft(combined, 5) ^ partial`), which loses no bench and cannot overflow.

**What I looked at.** No `econ` verb runs a world whose system splits its work yet (T9's `core-load` will be
the first; `econ diag`'s parallel load is still beside its world, see follow-ups), so the look was a throwaway
Release program against the built assemblies (`tmp/t8/probe/`, git-ignored): a world of TestMod's
`InspectionModule`, 1,000,000 widgets in chunks of 1,024, seed 1, 100 ticks, a sampler of one sample in ten
ticks. Processors allowed 16 (the agent job), other lanes running.

| threads | first trail entry | final state hash | median tick | metric samples held |
|--------:|-------------------|------------------|------------:|--------------------:|
| 1 | `0 testmod:tally fccecfad83361f9a` | `03b4fe103e024c4d` | 4000.0 us | 8 (the ring's capacity; 10 were taken) |
| 2 | same | `03b4fe103e024c4d` | 2094.5 us | 8 |
| 8 | same | `03b4fe103e024c4d` | 636.2 us | 8 |
| 32 | same | `03b4fe103e024c4d` | 489.1 us | 8 |

Two worlds, seeds 1 and 2, advanced on two threads over one pool of 8: `03b4fe103e024c4d` and
`e54263cf2de966f8`; seed 2 alone on a scheduler of one thread: `e54263cf2de966f8`. The 8-to-1 ratio through
a world's context is 0.16 here, where the bare scheduler measured 0.13 to 0.23 on the `jobs-load` shape (T2, T4): the context
costs nothing that shows.

### Decision: how a system reaches the scheduler, the chunk size and its chunk streams (T8, 2026-12-09)
**Options:**
1. *Plain members of `SystemContext`*: `Jobs`, `ChunkSize` and `ChunkStream(in Chunk)`. The system calls
   the scheduler it is handed (`context.Jobs.Run(job, count, context.ChunkSize)`), and its job keeps a copy of
   the context for its chunks, which costs nothing: the context is a plain value (0 bytes a tick, measured by
   the allocation tests above). One way to run chunks exists, the scheduler's own, for an engine system, a
   mod's system and a scenario with no world alike.
2. *Calls on the context that hide the scheduler* (`context.Run(job, count)`, `context.Reduce(...)`), with the
   world's chunk size applied inside: a system could not pass a chunk size the host did not choose. It adds a
   second public shape of every scheduler call, and takes away the one legitimate reason to pass another size
   (work that is heavy per element). Unity's parallel job takes its batch size from the caller on each
   schedule call ("innerloopBatchCount", an argument of `Schedule`), not from the job system.
3. *Handed over at registration*, on `ModuleBuilder` beside the log, metrics and profiler: goal.md asks for
   the context, and a chunk's stream needs the tick, which only the context has.

What must not happen is a chunk size that follows the thread count: Bevy's default does exactly that ("this
batch size is automatically determined by dividing the size of the largest matched archetype by the number
of threads"), which is fine for a renderer and would give a world another result on another machine here,
since a chunk's stream is keyed by its index. So the size is a number the host hands the world, with no
default inside the engine, and it is required: a world built without one does not compile.
**Sources:** https://docs.rs/bevy_ecs/latest/bevy_ecs/batching/struct.BatchingStrategy.html,
https://docs.unity.com/en-us/engine/current/script-reference/unity/jobs/ijobparallelforextensions/schedule
(both read 2026-12-09, the second redirected from docs.unity3d.com); the allocation tests and the probe above.
**Chosen:** option 1. The scheduler is required on the builder too: a world whose systems split nothing is
handed a scheduler of one thread, which makes no thread, so no host pays for the requirement and no system
can meet a context without one.

**Noted, not changed.**
- A job that writes a table store takes its column inside each chunk (`store.Write<T>(column)`), because a
  span cannot wait in a field. Several threads then call `Write` on one store at once: each reads what the
  running system declared and sets the same "written" flag to true, and they write rows of their own chunks
  only. That is safe as the store is built today and is exercised with the access check on (the sweep, the
  shared pool, `WorldJobsTests` on 8 threads); `TableStore` itself, another goal's type, was not touched.
- A system that makes two parallel calls in one tick gets the same stream for chunk N in both: the stream's
  key is (seed, system, chunk, tick), as `m1-rng-ids` shipped it. Nothing in the repo does that.

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the eight members above (granted by
goal.md). The check listed no test of this task as removed; for the record, `WidgetInspectionTests` was
rewritten because the mod's inspection moved from a scheduler handed to its constructor to a system of a
world: its five behaviors (own system ID, the by-hand result on 1, 2 and 8 threads, a second tick's own
draws, a refused inspection of no widgets, 0 bytes) are all still tested, through a world, and one was added
(the trail). The refused bench size of zero is now the world's own load error (`WorldJobsTests`).

**Follow-ups.**
- `econ diag` could run its parallel load as a system of its world now, which would put a system that splits
  its work in the real binary before T9 does. It changes the verb's trace (one more zone a tick around the new
  system) and its test's counts, so it was left.
- `jobs-load` folds with `(folded >> 1) + partial`, which forgets all but about the last 60 of its 977
  chunks, so its test that 1 and 8 threads leave the same number weighs only those. The scheduler's own order
  test uses a fold that tells every order apart (`JobSchedulerReductionTests`), so nothing is unproven; the
  scenario's fold is part of what its stored baselines measured and was not touched.
- Two tests of other goals took 1.1 s in one fast check at the start of this session, with 178 build and test
  processes of other lanes running (`EngineSources_NameTheStandInModNowhere`,
  `Over_ADictionaryHandedToLinq_NamesTheMethodThatEnumeratesIt`); the next run was green in 44.8 s. Not this
  goal's tests; nothing was changed.

Assumptions logged: questions.md A31 to A33.

## T9: blocked, waits on `m1-entities` reaching main (2026-12-09)
**What happened.** T9 is the first task not passing. Its first criterion is to merge `origin/main`: after a
fetch there was nothing to merge (`git rev-list --count HEAD..origin/main`: 0; main is at `f706ea8`). Fast check
at the start of the session: `GREEN in 21.7s` (build, fast tests, guard scan; the notes listed are T7's and
T8's, each with its reason above). CI on the branch: the run for the last push is queued, the two before it
were cancelled by the hosted queue; no failed job.

**Blocked.** `m1-entities` is not on `main`. `origin/main` holds only that goal's `goal.md`
(`git ls-tree origin/main work/m1-entities/`), and no archetype or entity table type
(`git grep -E "Archetype|class Entities|EntityStore" origin/main -- src`: nothing; `EntityId` and
`EntityIdAllocator` there are `m1-rng-ids`' work). Its branch `origin/goal/m1-entities` is 3 commits ahead of
main, all docs, with 1 of 10 tasks passing (the layout spike). By goal.md, *Waiting on other lanes*, T9's
`blocked_by` is set to "waits on `m1-entities` reaching main" (not an owner question), and no stand-in for
entities or `core-load` is built. T10 depends on T9 and needs full-size `core-load` worlds itself, so no task
is workable; `status.md` says `stuck`. A later session fetches, and clears the mark once `m1-entities` is on
`main` (questions.md, A3).

**Not run.** The full check and the Release benchmarks: this session changed no code.

## Merge of `origin/main` with `m1-entities` on it (2026-12-09)
**What came in.** `m1-entities` (archetype tables, components, spawns and removals recorded through
`SystemContext` into the world's command buffer and applied where `ApplyStructuralChanges` begins, the entity
ID allocator hashed as a store), `m2-binary-format`, `m2-field-images` and `m3-content-packs`.

**World and SystemContext.** Both goals' changes kept: the context carries this goal's scheduler, chunk size
and chunk streams and main's run order, command buffer and log; the world runs the systems before the engine's
phase, applies the buffer, runs the rest, then closes the tick (hashes, `Metrics.EndTick`, this goal's name for
main's `Sample`). Systems still run one after another on the tick's thread, so the buffer's sort key (system
order, then entity ID for removals, then recording order for spawns) is the same with any thread count for every
command recorded on a system's own thread.

### Decision: a spawn or removal recorded from inside a chunk fails (merge, 2026-12-09)
**Question.** A system's job keeps a copy of its context, so a chunk on a worker could call `Spawn` or
`Remove`. The buffer is not safe for that, and a spawn's place in the sort is how many commands came before it,
which from several threads follows whichever thread came first: the IDs the spawns get, and so the hash trail,
would differ between runs and thread counts.
**Options.** (a) Refuse it: the scheduler already knows whether the calling thread is running one of its
chunks (the check that refuses a nested parallel call, T2), and a refusal is the same with any number of
threads, since the calling thread's chunks are refused too. (b) Let chunks record: a buffer per thread number
and a sort key of (system order, call within the system, chunk index, order within the chunk), which needs a
way for a chunk to say which chunk it is (`Spawn(in Chunk, ...)` on the public API) and a call count the world
cannot see today. m1-entities kept the buffer internal for exactly this, so per-thread buffers can come later
with no public change (work/m1-entities/progress.md, T5, option d).
**Chosen.** (a). Nothing in the repo records from a chunk, and goal.md's `core-load` asks for 1,000 spawns and
1,000 removals a tick, not for chunks that record them: a system records on its own thread before or after its
parallel call, and a chunk that decides what to spawn can hand that back through an ordered reduction. (b)
stays open to T9 if its measurements show recording on one thread is the bottleneck; lifting a refusal changes
no behaviour a game relies on. The check costs a scan of the scheduler's workers and calls (none for the
1-thread scheduler the bench worlds use). Tests: `EntityCommandThreadTests` (spawn and removal from a chunk fail
with 1 and 8 threads; recording after a parallel call is applied).
`Economicon.Core.csproj` gains `InternalsVisibleTo Economicon.Sim` for that one question
(`JobScheduler.RunsAChunkOnThisThread`), which no game or mod needs to ask.

**The log's entity.** Main put the entity a line is about on the log; this goal gave a job's chunks a
`LogContext` of their own. The entity now lives in the log's own context (internal on `LogContext`), so a job's
logger carries none: an entity one chunk set would land on another chunk's lines.

**Other conflicts.** Bench scenarios, budgets, `PublicAPI.Unshipped.txt` (Core, Sim) and
`benchmarks/baselines.jsonl` are the union of both sides; no recorded number changed. `EngineSuite.cs` went over
400 lines, so jobs-load (`EngineSuite.JobsLoad.cs`) and field-image (`EngineSuite.FieldImage.cs`) moved to partial
files, as main had done for entity-load and pack-order; `ScenarioReport.WriteTo` went over 50 lines and its first
line moved to `WriteItsTimes`. The entity-load bench world is handed the suite's 1-thread scheduler and its log is
now disposed with the suite (a log has a thread of its own since T6). `ScenarioJudgement` keeps both main's
byte allowance and this goal's "on the threads the scenario counts itself" wording.

**Test changes, one line each.**
- `EngineSuiteTests`: scenarios are looked up by name (`Named`), not by position, since both sides appended
  scenarios; the asserts that a looked-up scenario had the name it was looked up by were dropped as
  tautological, and the full name order is still asserted in the first test. The world-less list holds both
  sides' scenarios. The jobs-load JSON pass (slow) is handed its two scenarios by name, not the slice from
  index 7, which after the merge began at field-image; the two state-hash test cases take a name, not an index.
- `LogRateLimitTests`, `ChunkLogTests`: expected lines gain `"entity":""`, the field main added to every line.
- `WorldSharedPoolTests`: a world's trail now also holds its entity-ID store, so 3 entries a tick, not 2.
- `WidgetInspectionTests`: the trail is filtered to the mod's store, for the same reason.
- `WorldThreadSweepTests` (slow): the length and distinct-hash checks read the module's two stores; the world's
  entity-ID store is in the trail too and holds one hash at every tick of a world that spawns nothing.
- `EntityLoadTests`, `FloorPictureTests`, `WorkbenchTests` (main's): their worlds are handed a 1-thread
  scheduler and chunk size 1, now required by `WorldBuilder`.
- `WorldHost`, `WorldLogContextTests`: both sides' parameters and tests kept.

**Notes for review after the merge.** The fast check (`GREEN in 23.9s`) lists the five `Sample_*` tests renamed
`EndTick_*` (T7) and the two `PublicAPI.Unshipped.txt` files (each member's reason is under the task that added it;
the merge added only main's lines and this goal's, unchanged).

## T9: the `core-load` world at any size and its full-size thread-count sweep (2026-12-10)

**What changed.** `origin/main` was fetched first: nothing to merge (`git rev-list --count HEAD..origin/main`:
0; main is at `e257223`, the merge that brought `m1-entities` in is already on this branch), so T9's
`blocked_by` stayed clear and the task was worked. `src/Economicon.Cli` gained the `core-load` world of the
epic's *Performance* section, buildable at any size:

- `CoreLoadModule` (public): 100,000 entities in 4 archetypes, 10 systems that each visit every entity once,
  a table store of 65,536 rows, 1,000 spawns and 1,000 removals a tick, every store hashed every tick. Its
  other constructor takes the entities, the churn and the field rows, so a test or a later scenario builds
  the same shape at any size. `ScenarioChunkSize` is 1,024, measured below.
- `CoreLoad`: the three components (`core-load-level`, a `Fixed64`, on all four archetypes;
  `core-load-extent` and `core-load-weight` on two each), the four archetypes, the query over every entity,
  and the churn, which removes evenly spaced rows of each table from a place that walks on a prime stride and
  spawns as many into each archetype with the tick's number in every starting value.
- `CoreLoadVisit`: one of the ten visit systems. It splits the query's rows as one run
  (`context.Jobs.Run(job, load.LiveRows(), context.ChunkSize)`) and each chunk takes its own stream
  (`context.ChunkStream(chunk)`), one draw, one `Fixed64` multiply and an add per row, writing the level
  through the component the chunk takes inside `RunChunk`.
- `CoreLoadFold`: the field pass. It writes all 65,536 rows from parallel chunks, a draw and a multiply-add
  each, then folds them with an ordered reduction whose combine grows what came before by a sixty-fourth
  before adding the chunk's sum, into a one-row store `core-load-total`. The fold is what a partial combined
  out of its place changes, so it is what the sweep holds the scheduler to.

**Evidence.** Fast check `GREEN in 26.3s` (build, fast tests, guard scan; the notes it lists are T7's and
T8's, each with its reason above - this task added none). Full check here, Release with the slow tier:
`GREEN in 211.5s` (tests 191.8 s). Tests:

| What goal.md asks | The test that proves it |
|---|---|
| `core-load` builds at a size the caller chooses | `CoreLoadTests` (6: the fill reaches the entities it churns; a churned tick keeps the size and moves the IDs; a size that does not spread fails naming the numbers; a field store of no rows fails; 0 bytes on the tick's own thread with 1 and with 8 threads) |
| ten systems each visit every entity once, in parallel chunks, with one draw and `Fixed64` arithmetic | `CoreLoadVisitTests` (3 cases, 1, 2 and 8 threads: every live entity's level, read through the public component, equals what ten passes of the public chunk streams give, worked out in the test from `RandomSource.ForChunk` alone. Four tables of ten rows with chunks of eight, so chunks straddle table boundaries: an entity skipped or visited twice at a boundary, or a draw taken out of step, fails it) |
| the table store written in chunks and folded in chunk order | `CoreLoadFoldTests` (6 cases, 1, 2 and 8 threads: every field row equals what its chunk's stream gives over three ticks; the total equals a by-hand fold, in chunk order, of the rows the run itself left) |
| the full shape | `CoreLoadShapeTests` (3: the module's own numbers; a full-size world has ten visit systems, a 65,536-row field store and a one-row total; slow - the full-size fill reaches 100,000 entities, three churned ticks keep it there and move its IDs, and the trail holds all six stores at every one of the 103 ticks) |
| at least 100 ticks with 1, 2, 8 and 32 threads give the same trail | `CoreLoadThreadSweepTests` (slow, so `check.ps1 -Full` and CI; 3 cases against the one-thread trail, run once for the fixture; plus every store at every tick and no tick's field hash like another's) |

**The sweep turns red on a misordered combine.** Throwaway change to
`src/Economicon.Core/Jobs/ChunkReduction.cs` (`PartialsJob.RunChunk` wrote its partial at
`Interlocked.Increment(ref _arrived) - 1` instead of `chunk.Index`, so partials are folded in arrival order):

```
Failed Advance_OfTheCoreLoadWorld_LeavesTheTrailOneThreadLeaves(2)  [837 ms]  Values differ at index [75]
Failed Advance_OfTheCoreLoadWorld_LeavesTheTrailOneThreadLeaves(8)  [321 ms]  Values differ at index [3]
Failed Advance_OfTheCoreLoadWorld_LeavesTheTrailOneThreadLeaves(32) [248 ms]  Values differ at index [3]
```

The one-thread run is unchanged by it, as it must be: on one thread arrival order *is* chunk order. Reverted
with `git checkout -- src/Economicon.Core/Jobs/ChunkReduction.cs`, not committed. `CoreLoadFoldTests` passed
under the same change: its 36 rows in 5 chunks are so light that the chunks happened to arrive in order. The
reduction's order is held directly by `JobSchedulerReductionTests` (T3) and at scale by this sweep; the fold
tests are there for the combine, the initial value and the chunk boundaries.

**The full gate's time, before and after the sweep.** Both Release, on this PC, with other lanes running:
before `GREEN in 197.2s` (tests 187.4 s, the sweep's file moved out of the project), after `GREEN in 211.5s`
(tests 191.8 s). The sweep costs about 4.4 s of the test step: four runs of 200 ticks of the full shape, at
9.0 ms a tick on one thread and about 2.1 ms on eight.

### Decision: the chunk size `core-load` uses (T9, 2026-12-10)
**Options:** 256, 512, 1,024, 2,048, 4,096 and 16,384 rows, measured on the full shape (100,000 entities over
10 visit systems and a 65,536-row field pass), 20 warm-up and 50 measured ticks after the 100 fill ticks, on
1 and on 8 threads, run twice. Median tick time for the whole world, microseconds:

| chunk | entity chunks | field chunks | 1 thread, run 1 / 2 | 8 threads, run 1 / 2 | 8-to-1 |
|---|---|---|---|---|---|
| 256 | 391 | 256 | 8756 / 9312 | 2087 / 2085 | 0.24 / 0.22 |
| 512 | 196 | 128 | 8645 / 8936 | 2088 / 2007 | 0.24 / 0.22 |
| 1024 | 98 | 64 | 8966 / 9058 | 2105 / 2013 | 0.23 / 0.22 |
| 2048 | 49 | 32 | 9053 / 9196 | 2171 / 2093 | 0.24 / 0.23 |
| 4096 | 25 | 16 | 9367 / 8799 | 2202 / 2230 | 0.24 / 0.25 |
| 16384 | 7 | 4 | 9366 / 9162 | 2927 / 2648 | 0.31 / 0.29 |

- 256 to 1,024 are one band: every median within 3 % of the best in both runs, and no 1-thread cost for the
  extra claims. Their 99th percentiles are within noise of each other and swap places between runs (256: 2189
  then 2401 us; 1,024: 2265 then 2182).
- 2,048 and 4,096 are 3 to 10 % slower on 8 threads.
- 16,384 is clearly worse: 7 entity chunks and 4 field chunks for 8 threads, so one late thread holds the
  call (median 2.6 to 2.9 ms, 99th percentile up to 16.9 ms in run 1).

**Sources:** the two runs above, from the throwaway harness `tmp/t9/chunks/` (git-ignored, questions.md A2's
pattern: `Chunks.csproj`, `Program.cs`, built with
`dotnet build tmp/t9/chunks/Chunks.csproj -c Release -o tmp/t9/out`, run with `dotnet tmp/t9/out/chunks.dll`),
16 logical processors allowed by the agent job. No new source was read for this: the direction (small enough
to balance, large enough to amortize the claim) is the one T1 already took from Unity's and Microsoft's
guidance, and the number is this world's own measurement.
**Chosen:** 1,024 rows a chunk. It is in the fastest band at both thread counts in both runs; it gives 98
entity chunks and 64 field chunks, so even 32 threads get 3 and 2 chunks each; and it is the number
`jobs-load` already uses (T1), so the engine has one measured chunk size rather than two. The chunk size is
handed in by whoever builds the world in any case; this is only the number the scenario and its tests pass.

### Decision: how the ten visit systems split their pass over the entities (T9, 2026-12-10)
**Options:**
1. *One call over all the query's rows*: the count is every row of every matched table
   (`CoreLoad.LiveRows()`), and a chunk walks the tables, taking the part of each that falls inside it. Chunks
   fall where the count and the chunk size put them and may straddle a table boundary, so every entity gets a
   draw of its own and no two chunks of the tick share a stream.
2. *One call per archetype table*: no walk inside the chunk, but the ten systems make 4 calls each, and a
   chunk's stream is keyed by (seed, system, chunk index, tick), so chunk 0 of table A and chunk 0 of table B
   of the same system get the same draws (the repeat T8 noted). Entities in different tables would then be
   driven by the same numbers.
3. *A chunk per archetype chunk*, as Unity's `IJobChunk` and Bevy's per-archetype batching do: the same
   stream repeat as (2), and a chunk size that follows the table sizes rather than the one the host handed in.
**Sources:** the stream key is `RandomSource.ForChunk(seed, system, chunk.Index, tick)`
(`src/Economicon.Sim/SystemContext.cs:85`) and the repeat across two calls of one system is recorded in T8's
decision record above; the walk's cost was measured as part of the chunk-size grid (the 1-thread medians show
no cost for 391 chunks over 4 tables against 7).
**Chosen:** option 1. It is the only one where every entity's draw is its own, and it keeps the chunk size the
host's number and nothing else, which is the rule the whole goal rests on. The walk is four comparisons a
chunk at this shape and does not show in the measurements.

### Decision: where the ordered reduction's result is kept (T9, 2026-12-10)
**Question:** the epic's shape names one table store of 65,536 rows. The sweep needs the fold's result inside
the world's hash, or a misordered combine would not show.
**Options:** (a) a one-row store of its own, `core-load-total`, beside the field store, as the stores world of
T8 has (`fields:total`); (b) the fold written back into row 0 of the field store, which then no longer holds
what the field pass wrote there; (c) no store, the fold kept in a field of the system, which is world state
outside the world and is neither hashed nor saved.
**Chosen:** (a). A one-row store adds one row of hashing to a tick that already hashes 100,000 entities and
65,536 rows, so the shape the epic sizes is unchanged, and (b) would make the field store's own content
depend on its fold. The store is registered through the same public call as any other, so it is in the hash
trail and in `GetStore` like the rest.

### Decision: the `core-load` world is its own module, not a growth of `entity-load` (T9, 2026-12-10)
**Options:** (a) a module of its own (`CoreLoadModule`, `CoreLoad`, `CoreLoadVisit`, `CoreLoadFold`), which
repeats `entity-load`'s archetype shape and the idea of its churn in about 100 lines; (b) widen
`EntityLoadModule` (another goal's shipped scenario) with a `Fixed64` component on all four archetypes, ten
parallel visit systems and a table store, with its own size as the default.
**Chosen:** (a). (b) would change the shape of a scenario that has committed baselines and a published tick
budget (`benchmarks/baselines.jsonl`, epic *Performance* row 7), so every number `m1-entities` recorded would
have to be re-recorded - which is the owner's call, not an agent's. The repeat is small and the two loads
measure different things: `entity-load` measures entity churn on one thread, `core-load` measures ten systems
splitting their work. `core-load`'s churn is also simpler on purpose: evenly spaced removals from each whole
table, not `entity-load`'s two bands, because the band shape was there to exercise row merges, which
`m1-entities` already proves.

**Noted, not changed.**
- Several threads call `Component<Fixed64>.Write(rows)` on one component at once, once per table per chunk.
  Each reads what the running system declared and sets the same "written" flag to true, and each writes only
  the rows of its own chunk. That is safe as the component is built today (and the flag is set again on the
  tick's own thread when the system's run ends, `SystemStoreAccess.Revoke`); it is the same shape T8 noted for
  `TableStore`. `Component<T>`, another goal's type, was not touched.
- `core-load` is reachable from a test and from any host that builds a world, not yet from `econ`: the verb
  that runs it is T10's (`econ bench`, 8 worlds on one pool). Its state is visible the way every world's is -
  every store in the hash trail and in `GetStore`, which the bench report already prints for any world it
  runs.
- What was looked at, not only the tests: the throwaway harness above advanced the full-shape world 170 times
  for each of 12 configurations and printed the chunk counts, the median, the 99th percentile and the maximum
  tick time; the numbers are in the grid. The sweep and the shape test read the world's own trail and stores.

**Follow-ups.**
- `core-load` has no `econ bench` scenario of its own at one world. T10 adds the 8-world diagnostics one; the
  single-world scenario with its full-size baseline and 8-thread tick budget is `m1-acceptance`'s (goal.md,
  *Out*).
- The 2,048-row chunk size showed a 6.6 ms 99th percentile against a 2.2 ms median in run 1 and 2.3 ms in run
  2. Nothing rests on 2,048; it was not chased.

Assumptions logged: questions.md A34 to A37.

## 2026-12-10, T10: the diagnostics cost of 8 `core-load` worlds on one pool, and the budget proposed

`origin/main` already holds `m1-determinism-analyzers` (its goal folder and
`src/Economicon.Analyzers` are on main; the branch is gone) and is an ancestor of this branch, so the task
was not blocked and nothing had to be merged.

**What changed.**
- A scenario may now say what its tick costs over another scenario's of the same pass
  (`BenchmarkScenario.AddedCostOver`, `AddedCost`): the difference in the median, the 99th percentile and the
  maximum, signed, in `econ bench --json` as `addedCost` and in one line of the text report. Reported and
  judged by nothing (questions.md, A38).
- `CoreLoadWorlds`: eight full-size `core-load` worlds, seeds 1 to 8, built and filled in a pass's own start
  and advanced one after another on one shared `JobScheduler(8)`. With its diagnostics on, each world also
  carries the engine's own diagnostics load (`DiagModule`) - a thousand zones, a thousand metric values and a
  hundred log lines a tick - and its profiler's capture is on or off (A39).
- Three scenarios of the `engine` suite from it (`EngineSuite.CoreLoadWorlds.cs`):
  `engine:core-load-8-worlds-no-diagnostics`, `...-capture-off`, `...-capture-on`. The two with diagnostics
  report their added cost over the first. They have no tick budget, which the owner set for this row
  (goal.md, *Performance*; `NoTickBudget`), so no time of theirs is judged and no tick of theirs counts a
  hitch; each has a committed baseline in `benchmarks/baselines.jsonl`.
- Each variant reports the eight worlds' folded final state hash and what its worlds' diagnostics really did
  (`zonesClosed`, `logLinesWritten`, `logLinesDropped`, `metricSeries`), so the report itself says which
  variant made which calls.

**Evidence.**
- `pwsh scripts/check.ps1`: `GREEN in 38.0s` (build 22.2 s, fast tests 8.2 s, guard scan 7.5 s).
- New tests: `BenchAddedCostTests` (the three differences in the JSON and in the text, signed; a scenario
  whose named one did not run carries none and still passes),
  `CoreLoadWorldsTests.Scenarios_TheEnginesSuite_HoldTheThreeDiagnosticsVariantsOnEightWorldsWithNoTickBudget`,
  `Scenarios_TheDiagnosticsVariantsBeforeAPass_CountNothingAndFoldNoState`, and the slow
  `BenchJson_TheThreeDiagnosticsVariants_ReportTheirCostAndLeaveTheSameState`, which runs all three for real
  (`dotnet test -c Release --filter CoreLoadWorldsTests`: 3 passed, 4 s) and holds the exact counts of a
  pass: zones 0 / 0 / 1,030,176, lines 0 / 100,800 / 100,800, series 0 / 800 / 800, dropped 0 in all three,
  and one folded state hash for all three.
- `Economicon.Core` and `TestMod`, clean Release builds from scratch (`--no-incremental`): 0 warnings and 0
  errors each, with the six determinism rules at `Error` (`ECON0100` to `ECON0105`,
  `AnalyzerReleases.Unshipped.md`) and both at `<EconomiconSimTier>L</EconomiconSimTier>`. The diff against
  `origin/main` adds no `#pragma warning`, `[SuppressMessage]` or `NoWarn` anywhere under `src/` or
  `testmods/`.
- `../tradegame-game`, built against this worktree (`EngineRoot` set to it; `dotnet msbuild -getProperty:EngineRoot`
  answers this worktree's path) with no file of that repo changed (`git status --porcelain` empty):
  `pwsh scripts/check.ps1 -Full` → `GREEN in 4.4s` (build 1.9 s, tests (all) 2.4 s, guard scan 0.2 s).

- CI on the goal branch: run 48469546530 `completed success` in 8m42s over Windows x64, Linux x64, macOS
  ARM64 and the NativeAOT job, with the three variants in the slow tier on every runner. The push before it
  (48465796952) failed on all three runners for the baseline the whole-suite pass had not recorded, which the
  note below answers.
- `pwsh scripts/check.ps1 -Full` on the owner's PC: `GREEN in 225.1s` (build 21.9 s, tests (all) 199.8 s,
  guard scan 3.3 s), against 211.5 s with 191.8 s of tests before this task (T9): the three variants and the
  whole-suite pass that now runs them cost about 8 s of the slow tier.
- The whole suite after the task, Release, on the owner's PC: `16 scenarios: 16 passed, 0 failed.`, exit 0.
  Each of the three variants reads `ok` against the baseline it recorded (-2.1 % to -3.4 % on the median),
  adds 298,800 ns (capture off) and 632,600 ns (capture on) over the variant with no diagnostics, and leaves
  the same folded state hash, `0x12D8BEC2D9246ADA`.

**The numbers, and the budget proposed.** 20 Release passes of `econ bench engine --json` on the owner's PC
(AMD Ryzen 9 9950X3D, 16 logical processors allowed, `processors this run may use: 16-31 (mask 0xFFFF0000)`),
other goal lanes building and testing beside them. A pass is 5 warm-up and 21 measured ticks of all eight
worlds after 100 fill ticks each. 14 of the 20 had a no-diagnostics median within a tenth of the quietest
seen; the other 6 are the machine (medians to 61 ms, differences from -17 to +30 ms) and are left out of the
summary but kept in the table below. Microseconds, median tick of the whole process:

| pass | quiet | no diagnostics | capture off | capture on | off - none | on - none | on - off |
|---|---|---:|---:|---:|---:|---:|---:|
| 1 | yes | 18371 | 18928 | 20145 | 557 | 1774 | 1217 |
| 2 | yes | 18137 | 18783 | 19113 | 646 | 976 | 329 |
| 3 | yes | 18554 | 18844 | 19434 | 290 | 880 | 590 |
| 4 | no | 24955 | 26199 | 29188 | 1244 | 4233 | 2989 |
| 5 | yes | 19866 | 19798 | 19482 | -67 | -384 | -317 |
| 6 | yes | 18362 | 18685 | 19286 | 323 | 924 | 601 |
| 7 | no | 23641 | 20400 | 26344 | -3242 | 2703 | 5945 |
| 8 | no | 61354 | 44264 | 43282 | -17090 | -18072 | -983 |
| 9 | no | 24579 | 54443 | 31902 | 29864 | 7322 | -22542 |
| 10 | no | 31777 | 44283 | 28666 | 12506 | -3111 | -15617 |
| 11 | no | 20309 | 20299 | 20818 | -10 | 509 | 519 |
| 12 | yes | 18957 | 20852 | 19849 | 1894 | 891 | -1003 |
| 13 | yes | 18461 | 18817 | 19234 | 356 | 773 | 417 |
| 14 | yes | 18347 | 18856 | 19062 | 509 | 715 | 206 |
| 15 | yes | 18470 | 18842 | 19114 | 372 | 644 | 272 |
| 16 | yes | 18456 | 18804 | 19248 | 348 | 793 | 445 |
| 17 | yes | 18465 | 18914 | 19165 | 449 | 700 | 251 |
| 18 | yes | 19650 | 19914 | 20622 | 263 | 971 | 708 |
| 19 | yes | 18505 | 18903 | 19155 | 398 | 651 | 253 |
| 20 | yes | 18246 | 18566 | 19058 | 320 | 812 | 492 |

Over the 14 quiet passes (microseconds):

| | min | median | max |
|---|---:|---:|---:|
| no diagnostics: median / 99th percentile | 18137 / 18611 | 18463 / 19037 | 19866 / 21792 |
| capture off: median / 99th percentile | 18566 / 19044 | 18850 / 19449 | 20852 / 25430 |
| capture on: median / 99th percentile | 19058 / 19554 | 19241 / 20048 | 20622 / 27356 |
| capture off adds: median / 99th percentile | -67 / -1803 | 364 / 475 | 1894 / 3638 |
| capture on adds: median / 99th percentile | -384 / -1231 | 802 / 999 | 1774 / 7409 |
| capture on over capture off: median | -1003 | 373 | 1217 |

So the diagnostics add 2.0 % of the eight-world process tick with the capture off and 4.3 % with it on, at
the median; the capture's own share is about 0.37 ms, which is 8,176 recorded zones a tick at the 39 ns a
recorded zone T7 measured (319 us). Per world the capture-on cost is about 100 us a tick against the 60 us
`diag-load` measures for the same calls alone, which is the 22 system zones, log contexts and metric sample
of a 22-system world rather than a 10-system one, and eight worlds contending for the same eight threads.
The worst quiet pass put the capture-on cost at 10.0 % of the tick, and the run-to-run swing of the
*unwatched* work alone is 9.5 % (18137 to 19866), so the swing is as large as the thing measured. The budget
proposed to the owner is therefore a fifth of the median tick, judged on the median alone, with a tenth and
"no budget at all" as the other choices: questions.md, Q1. No budget number is in code and nothing is judged
against one.

### Decision: how the three diagnostics variants are built (T10, 2026-12-10)
**Options:** in questions.md, A39: (a) the engine's own diagnostics load registered beside `core-load` in
each world; (b) diagnostics calls added inside `core-load`'s own systems; (c) a world that can be built with
no log, metrics or profiler.
**Sources:** `WorldBuilder.Log`, `Metrics` and `Profiler` are `required` (`src/Economicon.Sim/WorldBuilder.cs:48`),
and a tick sets the log's context, opens a zone around each system and closes the tick on the metrics
whatever the host asked for (`src/Economicon.Sim/World.cs:190-228`), so no world makes none of those calls;
T7's own measurement of what each part costs is the table at `diag-load`'s 20,000-tick probe above (capture
on 59.8 to 60.4 us, capture off 21.0 to 21.5 us a tick).
**Chosen:** (a). Nothing new was built for the measurement, the numbers line up with `diag-load`'s own
baseline, and the floor every variant shares is identical, so the difference is the diagnostics load alone.
(c) would put a branch on every diagnostics call site of every world's tick, which is the owner's decision
and not this task's.

### Decision: how "what a variant adds" reaches the report (T10, 2026-12-10)
**Options:** (a) a field on the scenario naming another scenario of the same pass, read into the report as
three signed differences, the shape `MedianLimit` and `MedianLimitReading` already have for a ratio
(`src/Economicon.Core/MedianLimit.cs`, `src/Economicon.Cli/MedianLimitReading.cs`); (b) the differences
worked out by hand in progress.md and nowhere in the report, which goal.md's *Visible, 8 worlds* item rules
out ("`econ bench --json` reports the three diagnostics variants, each with ... its added cost"); (c) a verb
of its own that runs two scenarios and subtracts, which is `econ bench --against` for two builds and not two
scenarios of one pass.
**Sources:** goal.md, *Done when*, "Visible, 8 worlds"; the pass's own dictionary of what each scenario
measured, which a median limit is already read against (`src/Economicon.Cli/BenchCommand.cs`, `JudgementOf`).
**Chosen:** (a). It is 40 lines over the existing shape, a mod's scenario can say it as the engine's does, and
every reader of the report - text or JSON - sees the same three numbers.

**Notes for review (the reasons).**
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `BenchmarkScenario.AddedCostOver`, the one public
  member this task adds (granted by goal.md: a declared public API file is the work's to change).
- `EngineSuiteTests.Scenarios_TheOtherNine_CountNothing` is renamed `Scenarios_TheOthers_CountNothing` and
  takes its list of counting scenarios from a named array: three of the suite's scenarios now count, so a
  name with "nine" in it would be wrong at every future scenario. Its body and expectation are otherwise
  unchanged, and no test was removed.
- `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` records a
  baseline for the three new scenarios too. It is the one test that hands the whole suite to the verb, and a
  scenario with no baseline on its machine is a failure, so without those three lines the pass exits 1: CI run
  48465796952 failed on all three runners with exactly that, and the fix is three lines beside the thirteen
  already there. Nothing else of the test changed.
- `benchmarks/baselines.jsonl` gains three entries, recorded from 5 `econ bench engine --record` passes on
  the owner's PC, as the task asks. No stored baseline was written over.

**What I looked at, not only the tests.** `econ bench engine` (Release, text) and `econ bench engine --json`
twenty times over. The text report prints each variant's line, its added-cost line
("`engine:core-load-8-worlds-capture-on`: it adds median 811700 ns, 99th percentile 1065500 ns, maximum
1065500 ns over `engine:core-load-8-worlds-no-diagnostics`"), its folded state hash and its four counts. The
JSON object of the capture-on variant of the last pass: `passes` true, `hitches` 0, `allocatedBytes` 0,
`parallelWork` `{8, 1024, 8352}`, `produced` `0x12D8BEC2D9246ADA`, `counts`
`{zonesClosed 1030176, logLinesWritten 100800, logLinesDropped 0, metricSeries 800}`, `addedCost`
`{over no-diagnostics, median 811700, 99th percentile 1065500, maximum 1065500}`, and its `baseline`. All 60
variant passes of the 20 runs produced the same folded state hash, `0x12D8BEC2D9246ADA`: the diagnostics
reach no simulation.

**Follow-ups.**
- The 6 loaded passes show that a difference of two medians measured in one pass is only worth reading on a
  quiet machine. Whatever budget the owner sets, a run that is merely busy will trip it now and then; a pass
  that measured both variants' ticks interleaved would cancel the load, and nothing in `econ bench` can do
  that today (a scenario is one pass of one tick).
- The variants' worker threads' bytes are not counted: `core-load`'s chunk jobs do not count them as
  `JobsLoad`'s reduction does, so the zero-byte rule holds the tick's own thread alone here, which
  `CoreLoadTests.Advance_AfterWarmUp_AllocatesNothingOnTheTicksOwnThread` already proves for one world on 1,
  2, 8 and 32 threads. The same boundary `diag-load` has for its log's writing thread.
- The three variants cost about 4 s of a pass: the Release run of `CoreLoadWorldsTests`, whose slow test runs
  all three and whose other two do nothing, took 4 s, and a whole `econ bench engine` run measured 17 s with
  them in it. The cost lands on a bench run, on `econ bench --against` (whose timeout is its caller's,
  `BenchPass.Timeout`), and - corrected at finish, where the first line of this entry said nothing in
  `check.ps1` runs `econ bench` - on one slow-tier test that does:
  `PassBaselinesTests.APass_GivenABaselineFileNothingIsAt_...` runs `econ bench engine --json` as a process
  behind a two-minute stuck-detector. See *The macOS timeout at finish* below.

Assumptions logged: questions.md A38 and A39. Parked for the owner: questions.md Q1 (the diagnostics budget),
which this task delivers and is not blocked by.

## Adversary round 1 (2026-12-10)

**Verdict: SHIP.** No finding. The reviewer could not break a *Done when* item, a budget, determinism, a mod's
reach, an agent's view or a guardrail. It re-ran `pwsh -NoProfile -File scripts/check.ps1 -Full` at `8eb289e`
in its own detached worktree: GREEN in 348.3 s, exit 0, with the same eight "Notes for review" this branch
already explains. Independently of it, the same gate ran green here (371.5 s, exit 0).

**The probes that held** (the reviewer's, in its own worktree): eight mutations each turned tests red (the
reduction's fold order, the log's per-tick limit off by one, metrics published every tick, zones recorded with
the capture off, chunk zones on the caller's ring, the nested-call refusal weakened, the log's flush not
waiting for its writer); `Reduce` at chunk counts below the thread count and at odd remainders; a caller whose
every chunk throws beside 2,000 reductions from another caller; 8 callers × 20,000 reductions on one 8-thread
pool; `Dispose` while 4 callers kept submitting; two worlds spawning and removing entities on their own threads
while sharing one pool for 200 ticks; one world's trail at thread counts 1, 3 and 31 crossed with chunk sizes
13 and 4,096; `jobs-load` at 1×, 8× and 32× its size (8-to-1 median ratios 0.146, 0.192, 0.233 against the 0.5
limit, 0 bytes on the caller and on every worker at all three sizes); a mod that zones and logs from inside
every chunk through the public API alone; `econ bench engine` 16/16 and `--json` carrying `parallelWork`,
`medianLimit` and `addedCost`; `econ info --json` `"jobThreads":15`; three `econ diag` runs byte-identical;
`CoreLoadThreadSweepTests` confirmed running at full size off CI; and the diff touching no process file.

**Fixed in this session (an owner-text slip, no second review).** status.md read `on-track` with Q1 parked;
the workflow doc puts a parked question at `slowed`. The health line now says `slowed` while Q1 waits.

**The one note I disagree with.** goal.md's *Visible* asks `econ bench --json` for "bytes per tick" per
`jobs-load` run and the JSON names the field `allocatedBytes`, the bytes the measured ticks allocated, beside
`bytesAllowed`. Every scenario in the report has carried that field and that meaning since M0
(`src/Economicon.Cli/ScenarioMeasurement.cs`, `ScenarioReport.cs`), the budget on it is zero, and both runs
read 0, so per-tick and total are the same number: the owner sees the allocation the item asks him to see.
Renaming the field for one scenario would make the report's one rule two. Recorded, not changed.

**Follow-ups the round adds** (true, but nothing the goal's own use reaches; none is a task).
- `ChunkReduction` refuses a second concurrent call, `ChunkJob` does not: one job object shared by two worlds
  on two threads would interleave its chunks silently. Already a follow-up from T3; `econ sweep` (M2) is the
  first caller that could do it.
- `JobScheduler.Run` hands every caller `threadNumber: 0`, so two callers on one pool share slot 0. Per-thread
  storage or one trace across many worlds needs a per-caller number; flagged at T5, and the change rewrites
  `Run`, `Chunk` and the profiler's ring indexing together.
- Nothing pairs a world's profiler ring count with its pool's thread count at build time, so a host that hands
  an 8-thread pool and a 1-ring profiler gets a clear throw from a chunk zone at runtime instead of at load.
  `WorldBuilder` is the one place to check it. No shipped host mismatches.
- `SystemContext` hands out the pool, the chunk size and the chunk streams but no per-job log context and no
  profiler, so a mod that logs or zones from chunks reaches them at registration and keeps its context's tick
  in step itself. It works today; the world is the natural place to hand them out when M3 moves numbers into
  content.
- `ChromeTrace.Write` re-reads `profiler.RecordCount` in its loop condition and walks the rings per record, so
  writing a trace is O(records × threads): fine at 10,740 records over 15 rings, worth knowing before a large
  capture.
- A tick's dropped-line count reaches the stream only when the log's tick moves on or the log is disposed, so
  a host that flushes without disposing loses the last tick's count line. Every shipped host disposes.
- `ChunkCall.Finish` resets `_failure` but not `_failedChunk`; harmless only because the `_failure is null`
  check comes first.
- `JobScheduler`'s `_calls` array grows to the peak number of simultaneous callers and is never trimmed, and
  two callers racing to add can each add one. It is bounded and allocates only on growth (the 8-caller probe
  found none in steady state), but a host that briefly fans out to hundreds of callers keeps that array for
  the pool's life.

## The macOS timeout at finish (2026-12-10)

**What happened.** The push of this session's first status rewrite (`8eb289e`) was red on the macOS runner
alone, CI run 48470932850: `PassBaselinesTests.APass_GivenABaselineFileNothingIsAt_InAFolderWhoseOwnBaselines
CannotBeRead_Measures` threw `TimeoutException` after the two minutes `RunTimeout` allows the one `econ bench
engine --json` it runs as a process, and `compare-trails` then failed only because that job wrote no trail.
The other three jobs were green.

**What it is.** That runner was about 2.7x slower than the one the same commits' green run got: tests took
589.3 s against 216.1 s in run 48469546530, which was green on all four jobs at the same code. The suite's
pass measures 17 s here (timed in this session: `dotnet run -c Release --project src/Economicon.Cli
--no-build -- bench engine --json`, 16 scenarios, exit 0, on the owner's PC with CI watching beside it), and
this goal took that suite from eleven scenarios to sixteen - `jobs-load` at 1 and 8 threads and the three
`core-load-8-worlds` variants, the last three building and filling 24 worlds of 100,000 entities between
them. On a hosted macOS runner several times slower again, the pass sits near the two minutes `RunTimeout`
allows, so a runner that is merely slow crosses it.

**It happened twice, so it is a task (T11).** The next push of the branch head (`de5b54c`, run
48475148671) failed in exactly the same place on the macOS runner alone, tests 541.1 s. Two failures in a row
against one green run is not a single unlucky runner: CI on this branch head is red, so the goal does not go
to the owner yet. T11 is added to plan.json with the acceptance taken from this finding, including the probe:
a number for the pass's margin against the two-minute limit, green CI on all four jobs on two consecutive
pushes, and nothing loosened to get there.

**Why nothing was loosened here.** The timeout is a stuck-detector, not a budget (the constant's own note:
"a suite is as long as whoever declared it made it, so this is a stuck-detector and not a budget"), and
raising it to get green, or re-recording a baseline at a smaller size, is the owner's call and not a review
session's. The same runner's process-timeout stuck-detectors were already failing on `main` before this goal
- run 48394660285 (`docs: finish m2-binary-format`) on a 30 s quality-test timeout, run 48431154538
(`docs: finish m2-field-images`) on a 60 s `git add --all` - so the macOS runner is slow and variable; what
this goal changed is that the engine suite's pass now sits near the limit rather than well under it. T11's
two candidate fixes: derive that run's time limit from the suite it was handed, so the detector still catches
a stuck process; or let the suite's heaviest scenarios run at a smaller size on the build machines, as
`CoreLoadThreadSweepTests` already does from the `CI` variable.

**One round of review, and the session ends here** (`finish-goal`, step 4: a review session that also builds
outgrows its context). Round 1's verdict stands at SHIP; no summary is written and no pull request is opened
until T11 is done and CI on the branch head is green.

## T11: how long a pass may run is read off the suite it measures (2026-12-10)

**What was wrong.** Three tests run a real pass of the whole `engine` suite as a process behind a flat
two-minute stuck-detector: `PassBaselinesTests.APass_GivenABaselineFileNothingIsAt_…` and
`BaseBuildCacheTests`' two tests that assert a base build measures (through `BenchPass`, whose timeout its
caller hands in). This goal took the suite from eleven scenarios to sixteen, and the flat two minutes stopped
healthy passes on hosted runners: CI 48470932850 (`8eb289e`) and 48475148671 (`de5b54c`) on macOS, and
48476775119 (`fdd2dce`) on **both** macOS and ubuntu, the Linux job failing in `PassBaselinesTests` and in
`BaseBuildCacheTests.Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`
("did not finish its pass within 00:02:00 and was stopped"). So it is not one slow macOS runner: a flat limit
that knew nothing about the suite was the defect.

**The probe (the margin as numbers, not a guess).** On the owner's PC, Release, with CI and another lane
running beside it:

| Run | Pass of `econ bench engine --json` |
|-----|-----|
| every core | 14.3 s, exit 0 |
| pinned to 2 logical processors | 23.1 s, exit 1 (a scenario over its own budget on two cores) |
| pinned to 2 logical processors with 3 busy loops on the same two | 16.6 s, exit 0 |
| four passes at once, all four pinned to the same 3 logical processors | 25.7, 25.7, 26.1, 26.1 s |

So contention is not what makes a runner slow: four whole passes crowded onto three processors here still
finished in 26 s, which is what the gate's own test run does to one. What the same work costs on the runners
that failed is the machine itself: the gate's `build` step measured 64.9 s on the ubuntu runner and 67.2 s on
the macOS one against 6.2 s here, 10.5x. A pass 10.5x this PC's is about 150 s,
which is why 120 s stopped it; and the same suite passed inside 120 s on the green run 48469546530, so the
pass straddles the old limit rather than sitting far over it. Whole-suite `tests (all)` times for the three
red runs: 589.3 s and 541.1 s and 535.1 s (macOS), 464.9 s (ubuntu).

**What changed.** `src/Economicon.Cli/PassTimeLimit.cs`: `PassTimeLimit.OfAPassOf(scenarios)` derives the
limit from the suite handed in - two minutes for the runtime's cold start and whatever the scenarios build in
their own setup (what the flat limit allowed every suite, so nothing is allowed less than before), plus three
times what the scenarios' own budgets allow their ticks. `BenchComparison` reads it in production in place of
its `PassLimit` constant, and the two test fixtures read it through one `EngineSuitePass.Limit` for the suite
they measure, so the number is in one place and grows when the suite does. For the `engine` suite today: the scenarios declare 110.0 s of ticks,
so one pass may run 7 min 30 s - 31x the pass measured here and about 3x what a runner 10.5x slower takes.
Nothing was loosened: no baseline re-recorded, no budget widened, no test skipped, and the detector still
stops a stuck process and says so ("did not finish its pass within …"), as `BenchPassTests`' two spin tests
still prove.

**CI, two consecutive green pushes of the branch head.** Run 48479675071 (`9d36aa9`) and run 48481513373
(`f5a0c57`), both green on all five jobs - the macOS and ubuntu ones that had been failing included.
`tests (all)`, first run then second: macOS 520.5 s then 466.4 s (whole gate 577.0 s, 538.9 s), ubuntu 479.1 s
then 452.2 s (545.2 s, 518.1 s), windows 472.0 s then 445.8 s (554.1 s, 505.8 s). The passes now run to the
end instead of being cut off at two minutes and the macOS suite still came in under the red runs' times
(520.5 s and 466.4 s against 535.1 s and 541.1 s), so finishing them costs the gate nothing it was not
already paying.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 17.6s. The full gate,
`scripts/check.ps1 -Full`: GREEN in 225.5s (build 21.0s, tests (all) 201.4s, guard scan 3.1s), with the same
eight "Notes for review" the branch already explains and no new one. The three fixtures that run a real pass
behind the limit, in Release: 31 tests, 0 failed, 1 m 48 s (`PassBaselinesTests`, `BaseBuildCacheTests`,
`BenchPassTests`).
`PassTimeLimitTests` (6 fast tests, 15 ms) pins the derivation: a suite whose ticks declare almost nothing is
still allowed the cold start; a suite whose budgets allow more than that is allowed more than its budgets do;
a suite with one more scenario is allowed more than without it; a scenario whose budget allows a tick any time
(`TimeSpan.MaxValue`, which three of the engine suite's scenarios declare) is allowed a tick all the same
rather than overflowing; a suite declaring more than a detector could wait for gets the longest limit
(1 hour); and the engine's own suite is allowed more than the two minutes that stopped it. The three
diagnostics variants' own tests (`CoreLoadWorldsTests`, `EngineSuiteTests`) are untouched and still pass: the
suite's sizes did not change, only how long a pass of it may run.

**What I looked at, not only the tests.** `econ bench engine --json` run three times through the CLI (16
scenarios each, the three runs above), and the failing CI jobs' own messages for both fixtures.

### Decision: how long one pass may run before it is called stuck (T11, 2026-12-10)

**Options:**
- *Derive the limit from the suite handed in* (chosen). The suite already declares, per scenario, how many
  ticks a pass runs and the most a tick may cost (`BenchmarkScenario.WarmUpTicks`, `MeasuredTicks`,
  `TickBudget.Maximum`), so the detector can be read off it: the sum is what the suite itself says a healthy
  pass cannot exceed on the machine its budgets were set on. It costs one new file and no change to what any
  scenario measures. The two numbers it still needs are stated with their sources (the cold start, and the
  multiple for a machine slower than the budgets' machine), and a scenario that declares no maximum needs a
  tick of its own: two frames at 144 fps, the most any frame may cost during play (docs/design, section 9).
- *Run the heaviest scenarios at a smaller size on build machines*, from the `CI` variable, as
  `CoreLoadThreadSweepTests` does (tests/Economicon.Cli.Tests/CoreLoadThreadSweepTests.cs:35). It would cut
  the pass on a runner, but it puts an environment variable into `EngineSuite`, which is production: the same
  scenario name would measure different work on different machines, so a baseline, a comparison and a report
  would quietly mean something else on a build machine. A test reading `CI` to choose how much of a sweep to
  run is not the same thing as the engine's own suite doing it.
- *Raise the flat number again.* Rejected by the task: the suite will keep growing, and the next goal that
  adds a scenario pays for it again. It is also what the acceptance forbids.

**Sources:** the failing CI jobs (48470932850, 48475148671, 48476775119) and the green one (48469546530) read
in this session, with the per-job `build` and `tests (all)` times above; the three timed passes above, run
here; `BenchComparison.cs` and `BenchPass.cs`'s own notes that the limit is a stuck-detector and not a budget;
docs/design section 9 for two frames at 144 fps as the most a frame may cost.

**Chosen:** derive it. `OfAPassOf` sums each scenario's `(warm-up + measured) x maximum`, in seconds so an
absurd declaration cannot overflow a `TimeSpan`, allows it three times over for a slower machine, and adds
the two minutes a pass gets before any tick of it is measured. Three times over, rather than twice: the
runner that failed is 10.5x this PC on the same build, the green macOS run's pass fit in 120 s and the red
one's did not, so the spread between runners is the risk, and a detector that waits 7.5 minutes once on a
genuinely stuck pass costs less than a red CI run on a healthy one. A limit over an hour is answered with an
hour, which is the boundary a mod's suite reaches rather than an overflow, with a test.

**Follow-ups.**
- Three full passes of the `engine` suite run in the slow tier (`PassBaselinesTests` once,
  `BaseBuildCacheTests` twice). The first green run says they cost the gate nothing extra, but they are three
  passes of sixteen scenarios to prove "a build measures something", which a one-scenario suite would prove as
  well; if `tests (all)` ever becomes the gate's longest pole, that is where minutes are.
- The gate's one-second fast-test limit is not sound while other lanes run: with two other worktrees' full
  Release suites going beside it (82 `dotnet` processes), three gates in a row here failed on a different
  fast test each time - `Reduce_WithACombineThatDependsOnTheOrder_…(8)` at 1.0 s,
  `On_ASmallTarget_ReportsNoFrameShorterThanItsOwnSubmitTime` at 1.3 s,
  `Run_WithTwoCallsInProgress_DealsTheWorkersChunksToBothInTurn` at 1.1 s - and the same code was green
  before and after (17.6 s, then 34.4 s). Nothing was changed for it: the three are sub-second tests on a
  quiet machine and the limit catches a test that has really grown. Worth the owner's eye if agents keep
  tripping over each other's load.
- The next flat stuck-detector on the same path is `BuildTimeout`, two minutes for one base build of econ in
  both fixtures: the hosted runners' whole-solution build took 64.9 s and 67.2 s in these runs, and a cold
  base build that has to restore packages first is the one this covers. Nothing has failed on it; it is a
  constant and not derived, so when it bites the fix is the same shape as this one.

## Adversary round 2 (2026-12-10)

**Verdict: FIX FIRST, on one finding.** Round 2 was run because T11 — the fix for the flat two-minute
stuck-detector, which came from red CI and not from a review finding — was built after round 1 said SHIP, so
round 1 never saw it. The round re-checked round 1's ground as well and found nothing new there.

**The finding (untested behavior, and I agree with it).** T11's *production* half is pinned by no test.
`BenchComparison.Against` hands `PassTimeLimit.OfAPassOf(scenarios)` to each pass
(`src/Economicon.Cli/BenchComparison.cs:85`); reverting that one line to the pre-fix `TimeSpan.FromMinutes(2)`
leaves the whole suite green (575 passed, 0 failed in `tests/Economicon.Cli.Tests`, Release). The test whose
own stated job is exactly this link — `BenchComparisonTests` at lines 39-50, "the one link the end-to-end tests
cannot see: they build a comparison themselves" — asserts `Suite`, `Machine`, `AllowedProcessors`, `Scenarios`
and `Pairs`, and not `PassTimeout`. Nothing else can see it either: the two Quality fixtures read
`EngineSuitePass.Limit` directly, and `ComparedBuildsTests`/`ComparisonCommitTests` construct a
`BenchComparison` with their own timeout. The path that would pay for it is `.github/workflows/nightly.yml`
(`econ bench engine --against <commit>`, 12 pairs = 24 passes on a hosted ubuntu runner) — the same machine
class where the flat two minutes cost three red CI runs. T11's acceptance says "Whatever the fix, a test pins
it"; the fixture half is pinned and the production half is not. The fix is one assertion in the test that
already exists for the purpose: `Assert.That(comparison.PassTimeout, Is.EqualTo(PassTimeLimit.OfAPassOf(TheSuite)))`.

**Why no task was added and why the goal goes to the owner with this open.** `finish-goal` step 4: two rounds
are the most a goal gets, and after a second round that still finds a real problem no task is added — the
finding goes to the owner in the summary and the goal's status is *needs owner*. The goal is handed over with
this one assertion missing, named in the summary under *Before you merge*.

**The round's own probes that held** (its worktree, at `e1ae479`): the full gate GREEN in 330.6 s with the same
eight notes; the derived limit is `00:07:30.1065` from 16 scenarios declaring 110.0 s of ticks, matching this
file's number, and reads no clock, no environment variable and no processor count, so it is the same on every
machine; boundaries (empty suite exactly 2 min, 20,000 one-tick scenarios 3 min, `TimeSpan.MaxValue - 1 tick`
clamped to 1 h with no overflow); three mutations inside `PassTimeLimit` each turn a named test red; the
detector still stops a hung pass inside the spin tests' own 10 s and still says "did not finish its pass", and
the one-hour clamp bounds the worst wait; A40's "nothing allowed less than before" holds for every
non-negative budget; one source of the number, so a new scenario needs no edit; CI run 48483226496 green on
all five jobs at the branch head; three `econ bench engine --json` runs byte-identical per scenario hash with
the 8-to-1 ratio at 0.142/0.141/0.134 against the 0.5 limit and 0 bytes both times; `econ info --json`
`"jobThreads":15` on a 16-processor mask; no process file touched in the diff against `origin/main`; and all
eight gate notes genuine (six renames with surviving equivalents, two declared-public-API files this goal
grants).

**Follow-ups round 2 adds** (true, but nothing the goal's own use reaches; none is a task).
- A negative `TickBudget.Maximum` makes `OfAPassOf` return a negative `TimeSpan`, and `BenchPass.Measure` then
  throws `ArgumentOutOfRangeException` out of `ChildProcess.Run` instead of its clear message. One
  `double.Max(allowed, ColdStartAndSetUp.TotalSeconds)` would close the low end as the clamp closes the high
  end. Nothing in the repo reaches it: it needs a mod declaring a negative budget, and `TickBudget` has been an
  unvalidated public record struct since M0.
- `PassTimeLimit.TimesOverForASlowerMachine` can be mutated from 3 to 1 with all six `PassTimeLimitTests`
  still green: the margin is a tuning number rather than a pinned contract, and the CI evidence is its only
  proof.
- `BuildTimeout` (a flat two minutes in both fixtures) is the next constant of this shape on the same path;
  already a follow-up here, with the runners' 64.9 s and 67.2 s build times beside it.
- Nothing in `econ bench --json` or the comparison report header says what limit a pass is held to; it surfaces
  only inside the timeout message.
- A comparison derives the limit from *this* build's suite while each pair also runs the base build's suite
  behind the same limit: harmless while suites only grow, a surprise if a base commit's suite were heavier.
- The derivation counts a no-tick-budget scenario as 13.8 ms a tick, while the three 8-world variants this goal
  added measure 26-28 ms at the median: the scenarios it under-counts most are the heaviest in the suite.
  Today's margin absorbs it (450 s allowed against a pass of 22-33 s even on a loaded PC), but the next heavy
  no-budget scenario buys about 0.36 s of limit while costing seconds of pass.

## T12: the diagnostics' added cost is held to a fifth of the tick (2026-12-10)

The owner answered Q1 on 2026-12-10 with option (a): the two 8-world diagnostics variants fail when what they
add to the median of `engine:core-load-8-worlds-no-diagnostics` passes a fifth of that median. Built as a
declaration a scenario makes, so a mod reaches it the way the engine does.

**What changed.** `Economicon.Core.AddedCostLimit(OfScenario, PercentOfItsMedian)` replaces
`BenchmarkScenario.AddedCostOver`, the string that only asked for a difference to be reported:
`AddedCostOver = "x"` becomes `AddedCostLimit = new(x, 20)`, and the percent is no longer optional, because
nothing in the repo now wants the pair without an allowance (code-quality: the smallest code the callers
need). The reading moves out of `BenchCommand.AddedCostOf` into `ScenarioJudgement.ReadItsAddedCost`, where a
median limit is already read, which is exactly what A38 named as the way to change it. `AddedCost` gains
`AllowedMedianNanoseconds`, so `econ bench engine --json` carries the margin inside each variant's
`addedCost` object and the text report's line ends "its median may add 4506380 ns".
`EngineSuite.Budgets.cs` holds the number as `AFifthOfTheNoDiagnosticsMedian`, beside the other budgets and
with the measurements it was set from.

**Judged on the median alone, and a missing partner fails.** The 99th percentile and the maximum of the
difference stay information: over the 14 quiet passes of T10 the 99th percentile of the difference swung from
-1.2 to +7.4 ms, so an allowance on it would fail runs that are only the machine. An allowance whose named
scenario did not run before it in the pass now fails the scenario, as a median limit does (A41, which
reverses A38 now that there is a budget to leave unchecked).

**Evidence.** Fast gate GREEN in 24.3 s, same eight notes as before (no new one: the three test files this
task touches were all added on this branch, so no rename reaches the merge base). `dotnet test
tests/Economicon.Cli.Tests -c Release` 580 passed, slow tests included, among them
`CoreLoadWorldsTests.BenchJson_TheThreeDiagnosticsVariants_ReportTheirCostAndLeaveTheSameState`. New tests:
`ScenarioJudgementTests.Of_AMedianThatAddsWithinTheScenariosAllowance_Passes` (19 % and exactly 20 %),
`..._FailsNamingTheScenarioTheCostAndTheAllowance` (21 %, asserting the whole line),
`Of_AnAllowanceOverAScenarioThatDidNotRunBeforeIt_FailsSayingSo`,
`Of_AMedianWithinTheAllowance_ReadsTheThreeDifferencesAndTheAllowance`;
`CoreLoadWorldsTests.Scenarios_TheEnginesSuite_...` pins the declaration at 20 % of the no-diagnostics
scenario. A mutation of the comparison from `>` to `>=` turns the "exactly the allowance" case red, so the
boundary is pinned. CI run 48487331440 green on the pushed head.

**Looked at the real thing.** Three Release passes of `econ bench engine --json` on the owner's PC, read for
the `addedCost` object of each variant:

| pass | no-diagnostics median | capture off adds | capture on adds | allowance | scenarios failing their own budget |
|---|---:|---:|---:|---:|---:|
| 1 | 22.53 ms | +0.89 ms (4.0 %) | +1.28 ms (5.7 %) | 4.51 ms | 2 of 16 |
| 2 | 31.09 ms | +0.61 ms (2.0 %) | +16.55 ms (53.2 %) | 6.22 ms | 13 of 16 |
| 3 | 40.72 ms | +12.21 ms (30.0 %) | -13.72 ms (-33.7 %) | 8.14 ms | 5 of 16 |

Pass 1 is the quiet one and the allowance holds with four fifths of its margin unused. Passes 2 and 3 ran
while the owner's own game and a virtual machine held the processors (`javaw`, `qemu-system-x86_64` at the top
of the CPU list), and there every budget in the suite broke together: the diagnostics variant that failed in
pass 2 sits beside `dmath`, `rng-draws`, `pack-order` and eight more failing their own medians, and in pass 3
the capture-on variant measured 33.7 % *faster* than the same worlds without diagnostics. That is the +40 %
to -29 % spread Q1 put in front of the owner as "the machine and not the work", and this allowance now shares
the suite's existing behaviour on a loaded PC rather than adding a new one. Nothing here is a reason to
loosen it: on the quiet pass the measured cost is a twentieth of the tick against an allowance of a fifth.

**One line of reason for the notes this task's change adds.**
`src/Economicon.Core/PublicAPI.Unshipped.txt`: the new public `AddedCostLimit` and the renamed
`BenchmarkScenario.AddedCostLimit` are declared, which the build requires of any public symbol.

**Follow-ups T12 noticed** (none is a task).
- `econ bench --against` judges neither a median limit nor an added-cost allowance; it reports times and
  fails on the zero-byte rule alone (`ScenarioComparison`). Both limits are read by the plain verb only.
- A loaded pass of the whole suite is worth nothing and costs 22-33 s: nothing in `econ bench` says "this
  machine was too busy for these numbers", so every reader has to judge it from 13 of 16 failing at once.
  A quiet-machine reading (the no-diagnostics median against its own baseline, say) would say it once.
- The fast tier's 1 s per-test rule breaks on a loaded PC, three times in this session and on a different
  test each time: `EngineSources_NameTheStandInModNowhere` and `NoFileTheEngineShips_NamesATestPack` at 1.7 s
  inside `PublicApiGateTests`' own repo copy (the two take 73 ms together on a quiet machine), then
  `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` at 1.6 s and
  `Open_WithMoreEntriesThanTheLimit_IsRefusedNamingTheLimit` at 2.2 s in the stop gate, with two CI runs, the
  owner's game and a virtual machine on the processors. The same commit's gate was green before and after, and
  CI is green, so nothing is slow - the rule is a wall-clock one on a PC the owner games on, which is the
  shape of check the workflow doc calls wrong. Whatever the remedy (a budget read off the machine, a retry of
  a single over-long test, a slower ceiling), it belongs to the gate and not to this goal.

## Adversary round 3 (2026-12-10)

**Verdict: FIX FIRST, on one finding - round 2's, still open.** Round 3 was run because T12 (the owner's Q1
answer, built as the diagnostics' cost limit) landed after round 2 said FIX FIRST, so no round had seen it.
Its scope was T12, anything T12's change could have broken around it, and a re-check of round 2's one open
finding. The gate it re-ran in its own worktree at `ea999cb` was GREEN in 324.0 s, exit 0, with the same eight
notes this branch explains; independently the same full gate ran green here (506.0 s, exit 0).

**T12 held every probe.** Five mutations aimed at it each turned named tests red: the `>`/`>=` boundary of the
allowance, dropping A41's loud missing partner, computing the allowance off the watched median instead of the
partner's, loosening the engine's declaration from 20 % to 40 %, and cutting the production wiring that hands
the partner's measurement over. Reordering the real suite so `capture-off` runs before `no-diagnostics` turns
two tests red, so A41's "a missing or out-of-order partner fails" is true of the shipped suite and not only of
the unit. New probes through the whole verb: a pair 40,000 ns over a 2,000 ns allowance exits 1 with the whole
failure line and `addedCost.allowedMedianNanoseconds` = 2000; the exact boundary (adding exactly 20 %) exits
0; a mod's odd allowances (0 % and -20 %) give sane messages and no crash. A scenario added to the stand-in
mod declaring `AddedCostLimit(..., 20)` through `Economicon.Core`'s public API alone builds clean in Release
with analyzers on, so a mod reaches the allowance. Two Release passes on the owner's PC read 16/16 passed,
exit 0, 0 bytes: no-diagnostics median 21.51 / 20.98 ms, capture off adding 1.3 % / 2.4 %, capture on adding
3.6 % / 4.0 %, against an allowance of 4.30 / 4.20 ms. No baseline was touched by T12 (`baselines.jsonl` last
changed at `792e413`), no budget loosened, no test skipped or removed, no process file in T12's commits, and
no stale `AddedCostOver` reference anywhere outside this file.

**The finding (untested behavior; round 2 found it, I agree with it, and it becomes T13).**
`BenchComparison.Against` hands `PassTimeLimit.OfAPassOf(scenarios)` to each pass
(`src/Economicon.Cli/BenchComparison.cs:87`) - T11's production half, the fix for the flat two minutes that
broke CI three pushes in a row. Reverting that one line to `TimeSpan.FromMinutes(2)` still leaves the whole
Cli suite green (580 passed, 0 failed, Release), so the regression can come back silently. Nothing else can
see it: the three fixtures that run a real pass derive the limit themselves
(`tests/Economicon.Quality.Tests/EngineSuitePass.cs:22`), and
`BenchComparisonTests.Against_ACommitish_IsAComparisonOfThatCommitCarryingTheMachineAndItsProcessors` - whose
own comment says it exists for exactly this link - asserts `Suite`, `Machine`, `AllowedProcessors`,
`Scenarios` and `Pairs` but not `PassTimeout`. The round verified the fix: adding
`Assert.That(comparison.PassTimeout, Is.EqualTo(PassTimeLimit.OfAPassOf(TheSuite)));` turns the mutation red
(1 failed, 3 passed) and passes unmutated (4 passed). It also found the one refinement that makes the
assertion mean something: that fixture's `TheSuite` is a single 110-tick scenario with a 2 ms maximum, whose
derived limit is 120.66 s - 0.66 s from the old constant - so the fixture scenario needs a heavier maximum, or
a second scenario, for the assertion to be unmistakably not two minutes.

**Why it is a task now when round 2 made it none.** Round 2 declined it only because of `finish-goal`'s
two-round cap, and handed it to the owner under *Before you merge*. The owner did not merge: he answered Q1,
and T12 reopened the goal. T11's acceptance says "Whatever the fix, a test pins it", and half of it is not
pinned, so this is a *Done when* item that is not met - step 3's first case, a task. Leaving it a second time
would ship a known untested line on the path that cost three red CI runs. T13 carries the finding's own
acceptance, including its probe.

**Follow-ups round 3 adds** (true, but nothing the goal's own use reaches; none is a task).
- `new AddedCostLimit(null!, 20)` on a mod's scenario escapes the verb as `ArgumentNullException ... (Parameter
  'key')` from `Dictionary.GetValueOrDefault` in `BenchCommand.JudgementOf` rather than as its own clear
  message; `MedianLimit` has the same hole. One `ArgumentNullException.ThrowIfNull` in each record would close
  both. Nothing in the repo reaches either, and the repo already cares about messages of that shape.
- An allowance on anything but the median (a mod wanting one on the 99th percentile) means a new field on
  `AddedCostLimit` and a branch in `ScenarioJudgement.ReadItsAddedCost`; moving the engine's 20 % into content
  in M3 means replacing one private constant in `EngineSuite.Budgets.cs`. One place each, no friction.
- `AddedCost.AllowedMedianNanoseconds` is floored for the report while the verdict is taken exactly
  (`added * 100 > over * percent`), so a report can print a cost one nanosecond "over" the shown allowance and
  still pass. Cosmetic at millisecond scale; nothing reads the field as the verdict.
- Both of round 3's Release passes measured the three 8-world variants 10.7 % to 12.7 % over their stored
  baselines (the report's 10 % "worth a reader's eye" line fired) while another full gate ran on the same PC.
  Every scenario still passed, exit 0. Information only, and the same loaded-machine reading T12's own notes
  and the suite's existing behaviour already describe.
- PR #19's body is stale in one half: it still asks the owner to decide how much the engine's own watching may
  slow a busy tick down, which he answered on 2026-12-10 and T12 built. The next `finish-goal` rewrites the
  summary and the PR body together.

**Checked and left alone.** questions.md records the owner's Q1 answer as an `**Answer:**` line on the Q1
entry rather than as its own `## A` heading. The round noted it; it stays. An `## A` entry is an assumption an
agent made that the owner may reverse, and the owner's own answer is not one - A41 is the assumption that
followed from it, and it is recorded there.

## T13 - the comparison verb's stuck-detector is pinned (2026-12-10)

Round 3's one finding, closed. `BenchComparisonTests` now asserts the fourth thing `BenchComparison.Against`
hands over as well as the three it already did:
`Assert.That(comparison.PassTimeout, Is.EqualTo(PassTimeLimit.OfAPassOf(TheSuite)));`, in the test whose own
comment says it exists for exactly this link. Test-only: the diff is one file,
`tests/Economicon.Cli.Tests/BenchComparisonTests.cs`, and no production line moved.

The assertion is worth something only if it can tell the derived limit from the two minutes that broke CI, so
the fixture's `TheSuite` got a budget of its own, `TwoSecondsATick`, in place of `TestBench.Budget`: 110 ticks
of 2 s, three times over, plus the two minutes of cold start, is 13 minutes. `TestBench.Budget`'s 2 ms
maximum derives 120.66 s, which an equality assertion cannot tell from 120 s in any way a reader would trust.
Two seconds rather than one so the number is not the engine suite's own ~7.5 minutes either: a reader cannot
mistake the fixture for the shipped suite. The suite is still never run here - no test in the fixture
measures - so nothing else about it changed.

**Evidence.**
- Red first: reverting `src/Economicon.Cli/BenchComparison.cs:87` to `TimeSpan.FromMinutes(2)` fails
  `Against_ACommitish_IsAComparisonOfThatCommitCarryingTheMachineAndItsProcessors` with `Expected: 00:13:00,
  But was: 00:02:00`. With the whole Cli suite mutated in Release: 1 failed, 579 passed, so the mutation
  changes no other test's meaning. Before this task the same mutation left all 580 green.
- Unmutated, Release: `Passed! - Failed: 0, Passed: 580, Total: 580` for `Economicon.Cli.Tests`.
  `PassTimeLimitTests` and `BenchComparisonTests` together: 10 passed.
- The fast check: `GREEN in 26.0s`, with the same eight notes this branch already explains and no new one.
- Looked at it, not only the tests: `dotnet run -c Release --project src/Economicon.Cli -- bench engine
  --against nosuchcommit` goes through `BenchComparison.Against` - the line that derives the limit off the
  shipped sixteen-scenario suite - and ends with the commit-ish message and exit 2, so the production path
  the assertion pins runs clean. The limit itself is not printed anywhere (nothing but `BenchPass` reads it);
  `PassTimeLimitTests` pins that the shipped suite derives more than two minutes.

No budget, baseline or process file touched; no test removed or skipped; no new "Notes for review" line.

## Adversary round 4 (2026-12-10)

**Verdict: SHIP, no findings.** Round 4 was run because T13 (round 3's one finding) landed after round 3, so
no round had seen it. Its scope was T13, anything T13's change could have broken around it, a re-check of
every item round 3 left open, and the guardrails since round 3. It ran the full gate in its own detached
worktree at `577a25a`: GREEN in 347.9 s, exit 0, with the same eight notes this branch explains and no ninth,
while the full gate for the same head ran here (GREEN in 237.7 s, exit 0).

**T13 holds, and its acceptance is met item by item.** The red step reproduces exactly as T13 recorded it:
mutating `src/Economicon.Cli/BenchComparison.cs:87` from `PassTimeLimit.OfAPassOf(scenarios)` to
`TimeSpan.FromMinutes(2)` fails `Against_ACommitish_IsAComparisonOfThatCommitCarryingTheMachineAndItsProcessors`
with `Expected: 00:13:00 But was: 00:02:00`, 1 failed and 579 passed, so exactly one test is red and no other
test's meaning changed; unmutated, 580 passed. The assertion re-derives through `PassTimeLimit.OfAPassOf`, but
the regression it exists for is a literal in the production line, and the mutation shows it discriminates
(13:00 against 02:00); the derivation itself is pinned separately by `PassTimeLimitTests` (the cold-start
floor, growth with the suite, `TimeSpan.MaxValue` budgets, the one-hour cap, and the engine suite over two
minutes). The fixture's new budget weakened nothing: `TwoSecondsATick` and `TheSuite` are `private static` to
`BenchComparisonTests` (no other file names `TheSuite`), the fixture's other three tests return before a pass
is measured, and replacing `TwoSecondsATick` with a day-a-tick budget still leaves all four green, so no
assertion in the fixture reads the budget except through the derived limit. `TestBench.Budget` is untouched,
so the thirteen other Cli fixtures that read it are unaffected.

**Around it, nothing broken.** `tests/Economicon.Quality.Tests/EngineSuitePass.cs:22` derives its limit from
the real `EngineSuite().Scenarios()` rather than from the Cli fixture, so T13 cannot reach it;
`BaseBuildCacheTests` reads `EngineSuitePass.Limit`, and `BenchPassTests` and `ComparedBuildsTests` declare
their own 30 s. The production path still runs: `econ bench engine --against nosuchcommit` gives the
commit-ish message and exit 2, and `econ info --json` reads `"jobThreads": 15`, exit 0.

**Round 3's open items are all still correctly follow-ups.** `git diff ea999cb..577a25a --stat` is four files
(the one test file plus plan.json, progress.md, status.md). `AddedCostLimit.cs`, `MedianLimit.cs` and
`BenchCommand.cs` last changed in T12's commits, before round 3, so the null-key message hole, the
single-field `AddedCostLimit` and the floored `AllowedMedianNanoseconds` are untouched and still unreachable
from anything in the repo. The 8-world-over-baseline reading is unchanged behaviour on a loaded PC. PR #19's
stale body is rewritten in this session.

**Guardrails since round 3 are clean.** The diff against the merge base matches nothing under `.claude/`,
`scripts/`, `docs/agents/`, `quality/`, `CLAUDE.md`, `LICENSE` or `CLA.md`; nothing named `baseline*` or
`*.verified.*` changed since `ea999cb`; the T13 diff adds one field and one assertion and removes, renames or
skips no test (`Skipped: 0` in every run); the guard scan prints the same eight notes in the fast and the full
run. All 13 plan tasks read `passes: true` with no `blocked_by`.

**Follow-ups round 4 adds** (true, but nothing the goal's own use reaches; none is a task).
- Lowering `PassTimeLimit.TimesOverForASlowerMachine` from 3 to 1 leaves `PassTimeLimitTests` and
  `BenchComparisonTests` green (10 passed), because every test there is an inequality or a cap. That would
  take the engine suite's limit from ~7.5 min to ~2.8 min, near the two minutes that broke CI. One assertion
  ("the engine suite's own derived limit is at least five minutes") would pin the margin as well as the shape.
  The constant has a measurement behind it and nothing automatic lowers it. (This sharpens the same follow-up
  round 1 recorded about that constant.)
- The other half of the same chain is unpinned too, but is pre-existing code from the `bench-ab` goal rather
  than this one: `src/Economicon.Cli/BenchComparison.cs:171` `PassOf` hands `PassTimeout` to `BenchPass`
  (introduced in `77c7e4f`). A literal there would survive, because the only fixture that runs real passes
  through a comparison (`ComparedBuildsTests`, 30 s against ~0.1 s passes) cannot tell the two apart and has
  no stuck-pass case.
- T13's assertion is insensitive to the fixture's declared budget, since it re-derives it, so the "13 minutes"
  in the test's doc comment is documentation rather than an asserted number. What protects the production line
  is the literal-against-derived difference, which the mutation proves. No change needed.

**Round 4 could not review the closing text.** `work/m1-jobs/summary.md` does not exist at the head it
reviewed; this session writes it, and the rewritten PR body, after the round.

## CI on the branch head: one red push run, a pre-existing flake, not a task (2026-12-10)

The head `577a25a` has two CI runs, both on the identical commit. The pull_request run 48496357379 is **green
on all five jobs** (windows, ubuntu, macos, native-aot, compare-trails; windows's full gate in 7 m 22 s). The
push run 48496316436 is **red**: its windows job failed, and `compare-trails` then failed only because that
job never uploaded its trail (`Expected 4 trail files, 3 arrived`) - a cascade, not a second failure.

The windows failure is one test, and it is not this goal's:
`RepoCopyTests.Create_CopiesTheTrackedFilesIntoACleanGitRepositoryOutsideTheWorktree` ended
`System.TimeoutException : git add --all was stopped after 00:01:00`. That minute is `RepoCopy.GitTimeout`
(`tests/Economicon.Quality.Tests/RepoCopy.cs:11`), a wall-clock limit on a `git add --all` over the whole
repo. `git diff <merge-base> HEAD` shows `RepoCopy.cs`, `RepoCopyTests.cs` and `Command.cs` byte-identical to
`main`: this goal never touched the test, its helper or its timeout, and nothing the goal built runs in it.

Why it is a flake and not a real failure: the same commit passed the same windows full gate in the
pull_request run minutes earlier, and the red job took 9 m 54 s against the green one's 7 m 22 s, which is two
full gates for one commit competing for a hosted runner's I/O. The three earlier red runs on this branch
(48470932850, 48475148671, 48476775119) were the flat two-minute pass timeout T11 fixed; every push since T11
has been green. `gh run rerun` is outside the agent command set, so the owner is the one who can re-run the
job; it is listed for him under *Before you merge*.

**Follow-up (not a task, and not this goal's code).** `RepoCopy`'s flat one-minute `git add --all` is the next
wall-clock constant of the shape T11 and A40 replaced, on a hosted Windows runner that can be slower than
that under load. It belongs to the quality fixtures, not to this goal; the same reading applies to
`BuildTimeout`, already a follow-up from round 1.
