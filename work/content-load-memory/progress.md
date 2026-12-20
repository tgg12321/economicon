# Progress

## 2026-12-19 - Planned 7 tasks

The goal is planned in seven tasks: two that measure (T1, T2), three that cut (T3, T4, T5), one that confirms
the cut and the loading speed (T6), and one that proves the reload tick over ten Release passes and settles
the allowance (T7). Each leaves the repo green; T3 to T5 are sequential because they change the same loading
pipeline.

**Why measurement is two tasks.** *Done when* item 1 asks for peak live memory, retained objects and roots by
stage, allocated bytes, promoted bytes and collection pauses, separately, with stated boundaries. T1 builds
the measurement and takes the whole-load figures plus the before-side benchmark numbers; T2 attributes the
peak to roots and sets the target from it. Splitting them keeps each session's reading small and means the
target is set from attribution rather than from one total.

**Why the cuts are measurement-gated.** The investigation at `econ-watch/codex/loadmem.out` is an unprofiled
hypothesis (goal.md, *Risks and unknowns*), so T3's share, and whether T4 and T5 are needed at all, come from
T2's attribution. T4 and T5 each begin by re-measuring against the target: if the target is already met, the
task records the numbers and leaves the change out rather than making a change nothing measured asks for
(workflow doc, *Keep the goal the size it was approved at*). T3 is first because the read stage's retention -
every def file's value table and source alive until the last pack is read (`DefSet.Of`, `entries` holding
`ContentValue` bodies into the resolving stage) - is the largest estimated contributor and the one the
hot-reload goal named as the real fix.

**Ordering of the risky parts.** Everything under *Risks and unknowns* is settled before the work that
depends on it: the unverified ranking in T2, source fidelity and error ordering in every cut task's criteria,
inheritance and patch order in T4, speed trade-offs in T6, and "memory is not a pause guarantee" in T7, whose
criteria cover both outcomes.

**Files these tasks are expected to change, with reasons due at the time:**

- `benchmarks/baselines.jsonl`, T7, the `engine:reload-under-load` line only, and only after the ten-pass
  proof succeeds (goal.md authorizes this one re-recording).
- a declared public API file (`PublicAPI.Unshipped.txt`), T5, only if compacting provenance changes a public
  signature while keeping observable behavior.

No task needs a process file.

**Planning-time facts checked in the repo, for the sessions that follow:**

- The fixture is `PatchedContentLoad` over `ContentReadLoad`'s pack: 24,500 defs bound per tick
  (`ContentReadLoad.Defs` less 500 removes plus 5,000 added), two references per def.
- The reload allowance lives in `EngineSuite.ReloadUnderLoad.cs` as `MaximumMilliseconds = 100`, with the
  median and 99th percentile at `TimeSpan.MaxValue`; the baseline line for it is `benchmarks/baselines.jsonl`
  line 40, `engine:reload-under-load`.
- One scenario runs with `econ bench --only <scenario> --json`; `--record` writes the baseline file.
- The repository has no heap-profiling tool installed and no local tool manifest, so T1's method decision
  starts from what the runtime itself offers.
- `econ content validate --json` carries the load fingerprint, its three parts and the content hash, which is
  the cheapest witness that a change left the result byte-identical.

## 2026-12-20 UTC - T1 - Stage memory profile

### Decision: How to measure a load (T1, 2026-12-20)

**Options:** A single ordinary load gives cumulative allocation and pauses, but the collector ran
only during Resolving in the first run. It supplied no post-collection live figure for Binding.
Collecting at all seven boundaries gives comparable live samples but forces at least seven pauses.
The two costs cannot be read from that same pass.

**Sources:** Native Windows x64 Release experiment below on the same warmed 7.93 MiB base and
1.99 MiB mod. The test checks 24,500 defs and 49,000 references on both passes. Reproduce from
the worktree root in PowerShell with the .NET 10 SDK, workstation GC and concurrent GC disabled
by the CLI test project. The detailed log includes one JSON object.

```powershell
. ./scripts/agent-job.ps1
Enter-AgentJob
dotnet test tests/Economicon.Cli.Tests -c Release --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed'
```

**Chosen:** Run the benchmark tick once to warm caches. Then use two passes of the same
implementation behind ContentLoad.Of. An internal watch exposed to the CLI tests keeps the
public API unchanged. The first pass reads the loading thread's allocated byte counter,
process pause duration and collection count immediately before opening the packs and at
each stage end. Sum runtime GCHeapStats generation 0 and 1 promoted bytes by collection
ordinal, excluding old generation and large object survivors. A blocking collection before
the starting sample synchronizes event delivery. No forced collection occurs in this window.
The second pass subtracts its own pre-open live baseline from heap size less fragmentation
after compacting full collections. No running world exists. The last sample keeps only the
returned load alive after disposal and return from a separate frame. Process counters can
include test host noise. All diagnostics ship with the runtime and run without a new package
or container.

| Stage | Live bytes above start | Allocated bytes | Promoted bytes | Pause ms |
|---|---:|---:|---:|---:|
| Reading | 1,688 | 15,016 | 0 | 0 |
| Ordering | 2,928 | 3,200 | 0 | 0 |
| Binding | 108,731,112 | 135,187,040 | 0 | 0 |
| Resolving | 44,669,240 | 91,457,752 | 49,966,688 | 44.021 |
| Rules | 42,633,400 | 75,864 | 0 | 0 |
| References | 43,614,224 | 981,344 | 0 | 0 |
| Checks | 43,614,040 | 0 | 0 | 0 |
| Peak / totals | 108,731,112 | 227,720,216 | 49,966,688 | 44.021 |

The finished result retains 43,367,176 bytes. The peak is the largest **boundary** delta.
It includes the output under construction and misses transient peaks inside a stage.
The Slow test Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling first failed
with "Expected: less than or equal to 0 / But was: 108731112". Its initial guard is
110,000,000 bytes, rounding up to allow roughly 1.2% host noise. T2 sets the reduction target
after isolating roots and checking transient overlap.

Of_AWatch_ReportsEveryStageInTheOrderTheStagesRun and Of_AWatchAndADefFault_StopsReportingAtTheStageThatFaulted
verify ordering and refusal. Both Open_WatchThrows_ClosesTheArchive cases reproduced
"the process cannot access the file 'mod.zip'" before adding cleanup. All four pass.
The first fast rerun exceeded the three-second limit in Help_AdvertisesOneFormatForEveryWriterTheEngineHas
(4.6 s and 6.2 s). It passed in 93 ms alone. With fewer competing test hosts
(`$env:DOTNET_PROCESSOR_COUNT='4'` for `pwsh -NoProfile -File scripts/check.ps1`), the gate
reported `GREEN in 38.7s`. No timing test or threshold was changed.

The Release Slow rerun passed and reproduced both the peak and result exactly. Its JSON
reported 227,719,496 allocated bytes, 50,119,264 promoted and 51.494 ms paused during
Resolving. Timing varies. This measures one standalone load and cannot prove the tick budget.

### Before optimization

An isolated copy with tracked files matching 13b9cf137db7c0dbd01cad612f39e7bd77b607fb built cleanly. Windows x64, Ryzen 9 9950X3D, High performance, SDK 10.0.405. Three separate Release processes starting at 19:43:44, 19:44:02 and 19:44:14 Central. Affinity inherited from the launching shell, using the repo's cache selection. No job priority limit applied. Background activity uncontrolled. Each process exited 0. Times in ms.

| Raw file | Read median | Read p99 / max | Patched median | Patched p99 / max |
|---|---:|---:|---:|---:|
| agent.json | 276.85 | 365.90 | 384.11 | 425.08 |
| agent2.json | 291.78 | 400.48 | 420.14 | 445.33 |
| agent3.json | 285.19 | 341.35 | 405.91 | 449.70 |

Run from the repo root in a fresh PowerShell process on this PC. Repeat the final command three times.

```powershell
dotnet build src/Economicon.Cli -c Release
. ./scripts/agent-job.ps1
(Get-Process -Id $PID).ProcessorAffinity = [intptr][Economicon.AgentJob]::ProcessorsAwayFromLargestCache()
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine --only engine:content-read --only engine:patched-content-load --json
```

Verify processors 16–31. The initial unrestricted 32-processor run (before.json) exited 1 for missing matching baselines. Exclude it from comparisons. The stored medians are 212.25 and 274.38 ms. Today's runs were slower even though the CLI passed. Use paired runs against the clean commit for speed decisions. No baseline was rewritten.
