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

## 2026-12-20 UTC - T2 - Retaining roots

### Decision: What to cut and how far (T2, 2026-12-20)

**Sources:** T1 above and the release experiment below on 0915e147. Same Windows PC,
fixture, job and GC settings. The first exploratory job assignment failed, so I discarded
that run. An initial instrumented peak of 108,067,336 differed from T1. Background activity
was uncontrolled. I repeated twice in separate Release test processes without building.
Both gave 108,731,112 at Binding, 43,367,176 after return and identical release deltas.
This is a memory experiment only. All sizes are bytes, MB decimal.

The diagnostic repeats the load, escaping with just the binder and two lists at Binding.
After unwinding, drop roots in table order and subtract successive compacted live sizes.
Shared objects count once, at their last release. The printed array gives the initial
sample at index 15, then indices 0 through 8 after each drop.

| Binding root or edge released | Live bytes released |
|---|---:|
| Binder including target cache and scratch space | 1,952,152 |
| found list (Whole still shares the checked data) | 4,800,056 |
| Body.File.Source | 10,399,008 |
| Body, releasing files with node and child tables | 46,795,352 |
| Whole.Written serialized hand-offs | 7,013,112 |
| Whole.Fields | 14,696,848 |
| Whole.References including remaining target strings | 5,674,264 |
| Clear entries, releasing IDs and other referents | 5,558,560 |
| Drop empty entries list and backing storage | 11,840,056 |
| Difference to T1 including other frames, packs and noise | 1,704 |

A separate completed load gives indices 9 through 14. Release the database first
(2,463,792 for indexes and database-only storage). Replace each BoundDef with an
equal-sized wrapper dropping fields (15,822,904), references (5,824,096), then value
records (11,728,000). Drop the remaining load including wrappers and IDs (7,528,888).
Total 43,367,680, within 504 of T1. These bytes overlap the earlier stage. Reading
and Ordering retain the opened packs and lookup. Resolving has built the records
and slots (44,669,240). Rules drops to 42,633,400 after the binding frame returns.
References builds the database, reaching 43,614,224, and Checks retains 43,614,040.
No world is present. Operations dictionaries and merged fields are created after
Binding and gone by the Resolving return sample, hence zero in the peak accounting.
Their intra-stage high water remains unknown.

The investigation got the largest contributor right (57.19 MB versus about 52).
Stage backing stores are 16.64 MB versus 30–45, even adding 5.56 MB of ID referents
leaves them below the estimate. Provenance and references reach 20.37 MB versus
12–20 and outrank the backing stores, reversing second and third on that basis.
Serialized hand-offs and merges retain 7.01 MB versus 10–20. Final records, IDs,
wrappers and indexes together reach 21.72 MB versus 5–12, though absent at Binding.

**Options:** 30 MB leaves only 1.15 MB at Resolving if we remove the entire 15.82 MB
of field positions but keep the references. At 36 MB the same calculation allows
7.15 MB for compressed positions. A 45 MB ceiling would allow the whole unchanged
Resolving result.

**Chosen:** Replace A1 with **36,000,000 bytes** for T1's maximum of seven compacted
stage-end deltas from pre-open, including the result under construction. This aims
for a 67% reduction while allowing exact places. For scale, a third of today's
field storage plus 2 MB of overhead fits that allowance. A4 flags the higher target.
Use these recoverable shares for T3–T5, distinct from gross retained bytes because
each replacement still needs storage. Budget 45 MB from files and tables (allows
12.19 MB for immutable bytes and offsets), 17 MB from the 23.65 MB of lists and
serialized hand-offs combined, and 11 MB from positions and references. Together
these would leave 35.73 MB at Binding. Check every boundary again as the peak can
move. These are design budgets, not achieved savings.

### Reproduce the root experiment

Run in fresh pwsh from the repo root. This creates a disposable archive copy in TEMP.
Only the probe copy uses mutable access and bypasses analyzers. Rerun the final test
command twice before Pop-Location for the comparable pair.

```powershell
$dir = Join-Path $env:TEMP ([guid]::NewGuid())
New-Item $dir -ItemType Directory | Out-Null
git archive 0915e147 -o "$dir/src.tar"
tar -xf "$dir/src.tar" -C $dir
Push-Location $dir
. ./scripts/agent-job.ps1
$ErrorActionPreference='Stop'
Enter-AgentJob
function Edit-Probe($file,$from,$to) {
    $s = Get-Content $file -Raw
    if (!$s.Contains($from)) {throw $from}
    Set-Content $file $s.Replace($from,$to)
}
$c = 'src/Economicon.Content'
Edit-Probe "$c/ContentFile.cs" 'Source { get; }' 'Source { get; set; }'
Edit-Probe "$c/ContentValue.cs" 'private ContentFile File =>' 'internal ContentFile File =>'
Edit-Probe "$c/ContentLoad.cs" 'Database { get; }' 'Database { get; internal set; }'
Edit-Probe "$c/DefSet.cs" 'private const string FileSuffix' @'
internal static Action<List<DefEntry>, List<CheckedDef?>, object>? Probe;
private const string FileSuffix
'@
Edit-Probe "$c/DefSet.cs" 'watch?.Invoke(ContentStage.Binding);' 'Probe?.Invoke(entries, found, binder); watch?.Invoke(ContentStage.Binding);'
$p = 'tests/Economicon.Cli.Tests/ContentMemoryProfile.cs'
Edit-Probe $p 'MeasureLive();' @'
MeasureLive();
ProbeRoots();
}
private static List<DefEntry>? a;
private static List<CheckedDef?>? b;
private static object? cache;
private static ContentLoad? output;
[MethodImpl(MethodImplOptions.NoInlining)]
private void Capture()
{
    DefSet.Probe = (x,y,z) => { cache=z; a=x; b=y; throw new OperationCanceledException(); };
    try { Load(_=>{}); }
    catch (OperationCanceledException) when (a!=null) {}
    finally { DefSet.Probe=null; }
}
[MethodImpl(MethodImplOptions.NoInlining)]
private static void Drop(int k)
{
    if(k==0) { b=null; return; }
    if(k==7) { a=null; return; }
    if(k==8) { output!.Database=null; return; }
    if(k==12) { output=null; return; }
    if(k>=9) {
        var defs=System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsArray(output!.Defs)!;
        for(int i=0;i<defs.Length;i++){
            var d=defs[i];
            defs[i]=new BoundDef(d.TypeId,d.Id,d.Where,k==11?null!:d.Value,
                k==9?default:d.Fields,k==10?default:d.References);
        }
        return;
    }
    if(k==6) { a!.Clear(); return; }
    for(int i=0;i<a!.Count;i++){
        var e=a[i];
        if(k==1) e.Body.File.Source=default;
        if(k==2) a[i]=e with {Body=default};
        if(e.Whole is {} w && k>=3)
            a[i]=e with {Whole=k switch {
                3=>w with {Written=null!},4=>w with {Fields=default},
                _=>w with {References=default}}};
    }
}
private void ProbeRoots()
{
    long[] sizes=new long[16];
    Capture();
    sizes[15]=LiveBytes(); cache=null; sizes[0]=LiveBytes();
    for(int k=0;k<=7;k++){Drop(k); sizes[k+1]=LiveBytes();}
    output=Load(_=>{});
    sizes[9]=LiveBytes();
    for(int k=8;k<=12;k++){Drop(k); sizes[k+2]=LiveBytes();}
    TestContext.Out.WriteLine(string.Join(",",sizes));
'@
dotnet test tests/Economicon.Cli.Tests -c Release --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed' -p:RunAnalyzers=false
dotnet test tests/Economicon.Cli.Tests -c Release --no-build --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed'
Pop-Location
```

Verification was measurement-only. Inspected the CLI fixture profile JSON and release
vectors from Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling. No product
or test changes. Fast gate GREEN in 96.1s initially. Help_AdvertisesOneFormatForEveryWriterTheEngineHas
took 6.4s on one verification run, exceeding 3s. Unchanged rerun GREEN in 39.3s
with DOTNET_PROCESSOR_COUNT=4 for the gate only. No limits changed.

## 2026-12-20 UTC - T3 - Keep source slices through binding

### Decision: Which records to keep parsed (T3, 2026-12-20)

**Options:** Holding every file tree through binding avoids a second parse but kept
46,795,352 bytes of tables plus 10,399,008 bytes of source live in T2. Keeping the
same bytes with each body's extent and original location lets us parse a second
time only for patches and inheritance. The larger entries cost 960,000 bytes at
40,000 capacity (24 extra bytes each). The savings predicted from those roots alone
are 45,835,352 bytes.

**Sources:** T2 release experiment and T1's Windows Release profile repeated here.
The test first failed at 108,730,544 live bytes against 64,000,000 (initial red run
overlapped the gate and failed job assignment, so use T1 for comparison). After
the change Binding remained highest at 62,894,616 bytes vs T1's 108,731,112,
saving 45,836,496. Resolving was 44,668,096 and finished result 43,367,176.
Unforced load allocated 241,881,472 bytes, promoted 50,054,648 and paused 41.494 ms.
A second run peaked at 62,895,760. Tightened the regression limit to 63,000,000.

**Chosen:** Store slices. The first pass still validates the full document and
duplicate names. Reparse from the opening brace's exact line and column, skipping
only the already completed name check. Cache shared parents when first needed.
The original disk contents cannot change these bytes. This saves the planned
45 MB at the measured boundaries, but adds about 14 MB of cumulative allocations.
T4 should reduce the cost of carrying entries. Check speed in T6, especially patches.
The profile still excludes spikes inside a stage.

Checked the CLI with a temporary test invoking Program.Run for content validate
--json with ContentReadModule and both PatchedContentLoad sources. Before and after
exit 0, fingerprint 0x15E407676A83E2BE, content hash 0x1F888461475935BF.
SHA-256 of UTF-8 def IDs joined by LF in ContentLoad.Of order on both runs was
4DABBB5CD372D9A201FCFFAE031011A4486E60CDAAAC3A8AA2DB7EE3BE1D5D25.
Changing the first and third patch targets in a separate fixture to missing00
and missing02 gave operation-on-missing-def in contentreadmod/defs/patches.json
at 2:3 then 18:3 both times. Removed the probe. Permanent regression test
Of_InheritingAcrossFiles_UsesEachOriginalSnapshotExactlyOnce consumes each
snapshot once, with unusable on-disk files, then checks inherited and own values.

Fast gate GREEN in 82.5s with DOTNET_PROCESSOR_COUNT=4. Release profile
Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling passed again at
62,895,760, with the normal processor count. Release content tests 133 passed,
0 skipped in 49 s (DefResolvingFuzzTests, CanonicalRoundTripTests, Provenance,
Position, DefOperation, DefParent, DefReference filters). No expected output changed.

### Decision: How should stages share checked defs and names? (T4, 2026-12-20)

**Options:** Copying checked structs through the lists keeps each lookup local,
but retains a wide slot even for a missing parent or absent record. T2 measured
16.64 MB of list storage, with another 0.96 MB added by T3. Sharing checked
records adds one indirection. With declarations sharing reference IDs this
peaked at 45,465,352 bytes. Sharing parent names too and looking up names
before constructing IDs brought that down to 44,774,208.

**Sources:** Release experiments over PatchedContentLoad on this PC, same
T1 boundaries. Run before and after with the normal processor count, after
dot-sourcing scripts/agent-job.ps1 and calling Enter-AgentJob.

~~~powershell
dotnet test tests/Economicon.Cli.Tests -c Release --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed' -p:RunAnalyzers=false
dotnet test tests/Economicon.Cli.Tests -c Release --no-build --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed'
~~~

**Chosen:** Share the checked record through its identity and keep a separate
parent object only where one exists. Keep operation coordinates distinct from
the body. Drop the name index after binding and release the entry list and
operation index once the declarations are in slot order. Patches invalidate
the checked result. The serialized bytes, field positions and reference arrays
are unchanged. The initial red ceiling of 45,890,000 reported 62,895,760.
Binding was the peak on both sides. This isolates 18,121,552 bytes of savings
from the entry, name and stage storage changes against T2's 17 MB share.
The 36 MB target still needs 8.78 MB. Tightened the test to 44,900,000.
Merges happen inside Resolving and no extra savings are claimed for them.

Temporary probe in the profile test, removed after comparison, ran Program.Run
with content validate, both fixture paths and --json using ContentReadModule.
Both returned 0, fingerprint 0x15E407676A83E2BE and hash 0x1F888461475935BF.
ContentLoad.Of over the same sources gave the same SHA-256 of UTF-8 def IDs
in slot order joined by LF on both sides,
4DABBB5CD372D9A201FCFFAE031011A4486E60CDAAAC3A8AA2DB7EE3BE1D5D25.
Unforced allocations fell from 241,887,784 to 199,595,352. Promotions went
from 50,056,936 to 89,982,488 and pauses from 30.408 to 71.017 ms, including
43.422 ms in Resolving where the first run recorded none. These are individual
runs with different collection timing. Recheck actual tick behaviour in T7.

Fast gate GREEN in 45.5s (pwsh -NoProfile -File scripts/check.ps1 with
DOTNET_PROCESSOR_COUNT=4 for this gate only). Release profile repeated at
44,775,352 with the probe removed, finished result 40,638,016. Release content
tests passed 133/133 in 40s using the T3 filters, including the unchanged
operation, parent and resolving fuzz suites. DefBinderScaleTests passed
separately. Removed nullable-struct .Value access from that test and OneDefBound
because CheckedDef is now a class. Assertions and expected outputs unchanged.

### Decision: How to keep exact field locations (T5, 2026-12-20)

**Options:** Eager BoundField arrays keep the public view ready but binding
retained 44,774,208 bytes versus the 36,000,000 target. Shared ordered paths
plus four bytes per field for line offset and UTF-16 column brought binding
to 33,299,168. That trades a first-read expansion for callers of Fields.
**Sources:** Ran before and after at the normal processor count.

```powershell
. ./scripts/agent-job.ps1
Enter-AgentJob
dotnet test tests/Economicon.Cli.Tests -c Release --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed' -p:RunAnalyzers=false
```

**Chosen:** Reuse the previous path array only when all paths match by
identity in order. Keep full fields for any other pack or file, earlier
line or oversized coordinate. WhereOf reads directly, Fields publishes
one immutable array on demand. Inspecting every def can therefore retain
both forms after load. No declared public API file changed.

The red ceiling of 33,775,352 reported 44,774,208. The only binding storage
change was positions, so the 11,475,040 drop at that same peak exceeds
T2's combined 11 MB share without changing reference arrays. Finished live
bytes fell from 40,638,016 to 31,208,968. Unforced allocations 199,594,064
to 188,350,088, promotions 68,630,544 to 66,135,912 and pauses 36.959 to
42.691 ms. These single runs cannot settle tick behaviour. Tightened the
test to 33,400,000 to allow for sampling variation.

Repeated Release peak 33,300,312. Fast gate GREEN in 41.0s using
pwsh -NoProfile -File scripts/check.ps1 with DOTNET_PROCESSOR_COUNT=4
only for that gate. Release content tests 144 passed, 0 skipped including
DefPrinter, DefProvenance, Position, DefResolvingFuzz, CanonicalRoundTrip,
DefOperation, DefParent, DefReference and DefBinderScale. Added
WhereOf_AroundTheOffsetLimits_AgreesWithTheOriginalFields for the last
compact values, first oversized values, an earlier line and repeated views.
The 8 PatchedContentLoadTests.ContentDef_ cases passed through Program.Run
in Release. CLI JSON names the original pack and file for unchanged fields
and the supplying mod file for patches, replacements and inherited fields.

### Decision: Recover the time spent rereading patched records (T6, 2026-12-20 UTC)

**Options:** Leave byte advancement in a single method. With T3–T5 the median
patched load fell relative to T1 but rose 9.58 ms against a fresh comparison.
Alternatively keep the common printable byte path small enough to inline,
calling a helper for control bytes. This kept the same grammar, UTF-16
count and CRLF handling and lowered the median by 33.94 ms from T5.

**Sources:** Release on the owner's Windows x64 Ryzen 9 9950X3D. Used T1's
econ.exe bench engine --only engine:content-read --only engine:patched-content-load --json
in separate processes. For this comparison both sides ran inside Enter-AgentJob
(processors 16–31, BelowNormal) without instrumentation, normal processor count.
The archived 13b9cf13 source and T5 alternated old/new, new/old, old/new.
The final three ran after the parser change. Each cell shows median and
p99 (= max) in ms, from the same two-scenario command.

| Version | Read 1 | Read 2 | Read 3 | Patched 1 | Patched 2 | Patched 3 |
|---|---|---|---|---|---|---|
| T1 recorded | 276.85 / 365.90 | 291.78 / 400.48 | 285.19 / 341.35 | 384.11 / 425.08 | 420.14 / 445.33 | 405.91 / 449.70 |
| 13b9cf13 here | 247.83 / 272.48 | 231.75 / 270.38 | 219.67 / 276.78 | 329.48 / 376.22 | 320.13 / 366.45 | 328.56 / 392.02 |
| T5 | 214.16 / 247.56 | 208.04 / 261.94 | 208.08 / 259.56 | 338.14 / 368.29 | 340.19 / 375.98 | 335.41 / 386.42 |
| T6 | 189.52 / 230.09 | 190.95 / 226.67 | 192.08 / 247.43 | 304.20 / 335.61 | 299.97 / 311.22 | 307.64 / 328.97 |

**Chosen:** Inline Step and move the control branch out. Medians of medians
fell from 231.75 to 190.95 and 328.56 to 304.20 ms. All final runs pass the
300 / 900 / 900 and 600 / 1350 / 1350 ms budgets. CLI totals were 320,000 and
392,000 defs bound, 784,000 references resolved on patched. The separate
historical patched median of 274.38 ms still gave 10% advisory warnings in
runs 1 and 3 (+10.9% and +12.1%). All fresh pre-change runs also exceeded
that tolerance. No baseline or budget changed.

Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling on the same
24,500 defs, max of seven compacted live deltas from before opening packs,
no world, peaked at Binding again. T1 108,731,112 bytes to T6 33,300,312,
down 75,430,800 (69.4%), meeting the 36,000,000-byte target. Intra-stage
spikes are outside this measure. The finished result held 31,216,992 bytes.
Separate unforced totals were 188,355,248 bytes allocated on the loader
thread, 40,101,712 promoted and 32.409 ms of process GC pauses.

RepeatedLoads_KeepTheFingerprintSlotsAndOrderedFaults compared two loads
per process with fixed results from 13b9cf13. Initial missing expectations
failed with 0xB525A1725F1C0EBF, slot-order digest 6F070F85… and, on adding
two invalid scalar documents in reverse filename order, serialized error
digest 37FC9B3E…. Each slot is looked up in the database. Both independent
Release test hosts passed on the final code. Fast gate GREEN in 56.5s
(DOTNET_PROCESSOR_COUNT=4 for that gate only).

## 2026-12-20 UTC - T6 - Full verification

pwsh -NoProfile -File scripts/check.ps1 -Full in Enter-AgentJob with the
normal processor count on the same PC. Before 851.7 s on fd12773f per
work/m3-acceptance/summary.md lines 61–64 (only work notes differ through
13b9cf13, other green runs 899.6 and 838.1 s). After GREEN in 980.6s,
exit 0, build 50.8 s, all tests 920.1 s, guard scan 9.6 s. The whole
gate took 128.9 s longer. These separate runs include unrelated workloads
and do not isolate loader time. The paired CLI measurements above do.
No review notes. T7 still needs the ten uninstrumented tick passes.

## 2026-12-20 UTC - T7 - Reload still needs the temporary limit

At 8b654526 on the owner's Windows x64 Ryzen 9 9950X3D, normal processor
count (32), Enter-AgentJob, CLI reporting CPUs 16-31, eight worker threads.
No profiler or concurrent checks. Scapewatch and javaw were active, so
I repeated the series under comparable conditions without closing apps.
Series A ran 02:47:06–02:47:58 UTC and B 02:48:11–02:48:58 UTC.
Each series used ten consecutive fresh Release processes:

    1..10 | ForEach-Object { ./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine --only engine:reload-under-load --json }

| Pass | Max tick ms | Total GC pause µs | Gen 2 count | Save to use ms | Swap µs |
|---|---:|---:|---:|---:|---:|
| A1 | 4.1483 | 3230 | 1 | 816.507 | 19.9 |
| A2 | 12.7797 | 11451 | 1 | 835.2969 | 16.1 |
| A3 | 3.3745 | 301282 | 2 | 1061.3146 | 4 |
| A4 | 40.1597 | 71200 | 2 | 932.5655 | 18.9 |
| A5 | 19.4925 | 24628 | 1 | 776.1568 | 4.3 |
| A6 | 8.4273 | 201345 | 2 | 966.6547 | 3.4 |
| A7 | 51.6156 | 15328 | 1 | 764.7545 | 3.5 |
| A8 | 16.4372 | 30067 | 2 | 853.7303 | 20.8 |
| A9 | 3.6105 | 1628 | 1 | 832.6957 | 19.7 |
| A10 | 3.4409 | 1639 | 1 | 808.8593 | 14.5 |
| B1 | 3.5527 | 2565 | 2 | 819.6657 | 15.9 |
| B2 | 20.5768 | 18997 | 1 | 830.8984 | 21.4 |
| B3 | 4.1005 | 1698 | 1 | 805.4646 | 16.5 |
| B4 | 5.9294 | 202625 | 1 | 955.5976 | 3.8 |
| B5 | 11.9289 | 88916 | 1 | 842.6119 | 3 |
| B6 | 3.4167 | 2069 | 1 | 844.2433 | 17.3 |
| B7 | 3.5323 | 1258 | 1 | 799.7021 | 19.1 |
| B8 | 15.9488 | 18272 | 2 | 856.9654 | 18.2 |
| B9 | 4.6631 | 140787 | 1 | 902.9375 | 3.8 |
| B10 | 3.856 | 2381 | 1 | 800.9092 | 39.7 |

All 20 exited 0 with empty failures (including scenario faults), one
reload, 24,500 defs in use and zero tick allocations. Worst save to use
1061.3146 ms < 2000 ms and swap 39.7 µs < 100 µs. A had four passes
over 13.9 ms by maximum tick duration and B had two affected passes. The normal
limit was missed in both series. Keep the 100 ms allowance and baseline
unchanged per goal.md. See A9. Total process pause time cannot identify
the cause of a specific slow tick. A7's 51.6156 ms tick exceeded even the
15.328 ms aggregate pause while A3 had 301.282 ms total and a 3.3745 ms
maximum. Follow up with time-aligned tick, GC and scheduling traces.

The existing Scenarios_TheReloadUnderLoad_RunsTheSameTicksAsCoreLoadAndKeepsItsOwnHitchLimit
test pins exactly 100 ms and passed in isolation in Release. No behavior
or test change needed. Fast check GREEN in 43.2s (DOTNET_PROCESSOR_COUNT=4
for check.ps1 only), no review notes.

## 2026-12-20 UTC - Adversary round 1

SHIP on 3ae9c1b4. No blocking findings. A mod patched a parent after an emoji,
removed another def and added a child. The child inherited 99 at
mod/defs/things.json:2:75 and 5,000 concurrent field reads agreed. A mutation
reusing the old record failed Of_APatch_WritesOnlyTheFieldsItNames (7 vs 42).
A duplicate fixture in the disposable review checkout caused two failures
in its full check. Removing that copy restored all four CommittedPackTests.
The goal worktree passed the full check in T6.

The largest of seven stage-end samples understates memory during resolution.
In disposable copies of 0915e147 and 3ae9c1b4 the same extra full collection
gave **121,435,088 to 55,141,080 bytes** (54.6% less) immediately before the
last resolved declaration. The seven regular samples in those runs peaked at
108,731,176 and 33,300,376 bytes (69.4% less). Neither captures every spike.
A4's 36 MB target applies only to the latter measurement.

To repeat in each disposable copy, add internal static Action? Probe to
DefParents and insert the following before var declared = _declared[def]
in CheckTheResolved.

    if (def == _declared.Count - 1) Probe?.Invoke();

In ContentMemoryProfile.MeasureLive wrap the existing load as follows.

    DefParents.Probe = () => TestContext.Out.WriteLine("ResolvingInside " + (LiveBytes() - baseline));
    var result = Load(watch);
    DefParents.Probe = null;

Run the T1 detailed Release profile with -p:RunAnalyzers=false in those
copies only. No forced root lifetimes. No probe left in the branch.

Hosted run 50572452492 attempt 1 failed a nested macOS damaged-save check
(5,608 bytes vs <5,228), leaving the comparison short one trail. The other
three fingerprints matched. All four BadSaveTests passed locally in Release.
Retried failed jobs at the same SHA without changing limits.
Attempt 2 passed on 3ae9c1b4, including macOS and compare-trails. https://github.com/tgg12321/economicon/actions/runs/50572452492
