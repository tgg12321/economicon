# Content loads in far less memory

## For the owner
**What changed for you:**
- Loading mods uses less memory and finished faster on your PC.
- Errors still point to the same place in the mod.
- Six of twenty reloads still had a slow tick. The worst took 51.6 ms.

**Before you merge:**
- Review the 36 MB target for stage ends. Memory reached 55 MB during one stage.
- Review keeping the temporary 100 ms limit while we investigate the pauses.

## Details

All seven tasks passed under the approved fallback. The 13.9 ms tick goal
remains unmet. No timing limit or benchmark baseline changed.

### What the measurements show

Release on the owner's 9950X3D, using the same 24,500 definitions from
9.92 MiB of JSON. The live measurements subtract the pre-open baseline
and include the result being built. No running world is in that measurement.
Forced full collections are separate from natural allocation and pause runs.

| Measurement | Before | After |
|---|---:|---:|
| Largest of seven stage-end live samples | 108.73 MB | 33.30 MB |
| Extra live sample near the end of resolution | 121.44 MB | 55.14 MB |
| Content read, median of three medians | 231.75 ms | 190.95 ms |
| Patched load, median of three medians | 328.56 ms | 304.20 ms |
| Full local check | 851.7 s | 980.6 s |

The stage-end maximum fell 69.4% and cleared the 36 MB target. Inside
resolution the reduction was 54.6%. The true peak is at least that high
and could be higher between samples. Reading every field later may retain
both compact and expanded positions. Two patched runs still triggered the
older stored speed advisory. All three improved on fresh before runs.
The full suite took 128.9 s longer across separate runs with other workloads.

Ten consecutive maximum ticks in ms, in order, were 4.15, 12.78, 3.37,
40.16, 19.49, 8.43, 51.62, 16.44, 3.61 and 3.44. The repeat had two
more misses (20.58 and 15.95 ms). All 20 reported no faults, no tick
allocations, save-to-use at most 1,061.32 ms and swap at most 39.7 µs.
The slowest tick exceeded the aggregate GC pause of that run. Next,
trace GC pauses, thread scheduling and tick times on the same timeline.
See progress.md for all 20 runs and the interior sampling procedure.

### Reproduce

Run these from the goal worktree in PowerShell on the same PC.

~~~powershell
. ./scripts/agent-job.ps1
Enter-AgentJob
dotnet test tests/Economicon.Cli.Tests -c Release --filter 'FullyQualifiedName~Profile_PatchedLoad' --logger 'console;verbosity=detailed'
dotnet build src/Economicon.Cli -c Release
$econ = './src/Economicon.Cli/bin/Release/net10.0/econ.exe'
& $econ bench engine --only engine:content-read --only engine:patched-content-load --json
1..10 | ForEach-Object { & $econ bench engine --only engine:reload-under-load --json }
~~~

### Decisions and assumptions

- A1 treated 30 MB as provisional until the baseline was measured.
- A2 used the repository's own test fixture and runtime counters without adding packages.
- A3 measured retained bytes at seven stage ends and collected natural GC data separately.
- A4 set 36 MB at those boundaries after the old result alone retained 43.37 MB. Owner review requested.
- A5 kept original bytes once and reopened only the slices needed for merges, avoiding disk rereads.
- A6 shared checked definitions and names and released consumed indexes.
- A7 shared ordered field paths and compacted positions where exact offsets fit, preserving full positions otherwise.
- A8 kept the common printable-byte path short while handling line breaks and control characters separately.
- A9 kept the 100 ms exception because both ten-run series missed 13.9 ms. Owner review requested.

### Verification

Adversary round 1 on 3ae9c1b4 returned **SHIP** with no blocking findings
or disagreements. Fingerprints, slot order, error ordering and source
locations matched. The additional interior measurement is recorded above.
No parked questions and no full-check review notes.

Local full check **GREEN in 980.6s**. Final fast check **GREEN in 43.2s**.
[Hosted checks on the reviewed commit](https://github.com/tgg12321/economicon/actions/runs/50572452492)
passed on retry. The first macOS run exceeded an existing damaged-save
allocation limit. All four local damaged-save tests and the unchanged
macOS retry passed. Watch for recurrence. The final commit adds only notes.
