# Progress

## 2026-12-06: Planned 20 tasks

Read goal.md, the parent epic (`work/m1-core-sim-runtime/goal.md`, still a draft), design sections 2, 3, 9, 11
and 12, the rules in `.claude/rules/` (performance, tests), `scripts/check.ps1`, `quality/`, the CI workflow,
`src/Economicon.Cli`, `benchmarks/Economicon.Benchmarks`, `testmods/TestMod`, the five allocation tests and
the three `TestHostTests`, `m0-diagnostics`' summary, plan, questions and its T16 entry (how allocation tests
were made exact), and `../tradegame-game`'s build files.

- **Order.** The first risk first: T1 measures how far `diag-load`'s numbers move between runs, quiet and
  disturbed, and settles how a baseline is taken and whether 10 % and 25 % hold. Then the helper, start to
  finish: its spike (T2), the new project (T3, which is also the early check that `Economicon.Testing` builds
  under the shared settings and that `tradegame-game` still builds), the loud failure (T4), the five M0 tests
  moved (T5) and TestMod's test (T6). Then the verb's two remaining spikes (T7 timing and keeping scenarios
  apart, T8 machine identity), and the verb from the inside out: a scenario measured (T9), the machine (T10),
  the baseline file (T11), the judgement (T12), the verb (T13), `diag-load` in its suite (T14), errors (T15),
  `--json` (T16), recording (T17), TestMod's scenario (T18). Last, the numbers on the owner's PC (T19) and the
  final proof (T20).
- **Spikes and implementations are separate tasks** (goal.md, *Risks*: context size). A spike commits its
  record, not its prototype (A3). The smaller choices (where the scenario API lives, the file's format, the
  JSON shape, the command line) are the first criterion of the task that builds them.
- **Owner files.** Only the declared API files are granted. T3 creates
  `src/Economicon.Testing/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`; T4 adds lines there; T9 and
  possibly T18 add lines to the `PublicAPI.Unshipped.txt` of the assembly that holds the scenario API. The CI
  workflow is not granted and is not needed: the NativeAOT job already publishes `econ`.
- **Found while planning.**
  - `git grep -n GetAllocatedBytes -- tests` also finds a comment in each of the three `TestHostTests.cs`
    files. T5 rewords the comments; the tests in them stay.
  - A sixth allocation test, `DiagLoadBenchmarkTests.Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`,
    reads no counter itself (the old benchmark program does, outside `tests/`), so it is not one of the five
    and stays as it is.
  - Two of the five tests hand the measured code a running tick number, and all five assert on what the
    measured runs did. The helper's call has to fit them without an assertion changing (T2's third criterion).
  - `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` and
    `TestMod_DeclaresAReferenceToEconomiconCoreAlone` hold TestMod to `Economicon.Core`. goal.md asks that
    TestMod itself adds a scenario, so a scenario API outside Core would change what those tests expect, which
    is the owner's. T9's record has to weigh that.
  - The verb's tests run in a Debug build (fast gate), a Release build (full gate) and on three CI runners.
    They are exact only with a fake clock (A4), and goal.md's default for a Debug build (measure nothing, exit
    2) must not stop them, without the code detecting a test (T7's third criterion, T15).
  - A mod's scenario is handed to `econ` in-process until M6, so "a process per scenario" cannot simply be
    chosen for it (T7).
  - The unknown-verb message lists the commands, so two existing tests' expected text changes when `bench` is
    added (T13 says so), as in M0.
  - Nothing in CI runs `bench` on the NativeAOT binary. T16 runs it once in the Docker image and records it.
  - macOS is reached only through CI: T8 decides from sources, T10's test runs on the macOS job.
  - `../tradegame-game/Directory.Packages.props` imports `quality/Packages.props` from the main `economicon`
    checkout whatever `EngineRoot` says. This goal adds no package, so it does not matter here.
- **Baseline at `a70caa9`, owner's PC, before any change:** `check.ps1 -Full`: `build 2.1s`,
  `tests (all) 22.8s`, `guard scan 0.3s`, `GREEN in 25.2s`. `check.ps1` straight after: `build 1.0s`,
  `tests (fast) 1.9s`, `guard scan 0.3s`, `GREEN in 3.2s`. .NET SDK 10.0.404. The summary states the full
  gate's time before and after (goal.md, *Performance*); there is no new limit.
- **plan.json has a `notes` field per task** (the outcome it serves, granted owner files, traps), as in the
  M0 goals; it is guidance, not part of the contract.
- Four planning assumptions are logged in questions.md (A1 to A4). Nothing is parked for the owner.

## 2026-12-06: T1 (spike): how far `diag-load`'s numbers move from run to run, and how a baseline is taken

No code changed; the prototype is throwaway under git-ignored `tmp/t1/` (A3). Start commit `e800b6e`.

**What was run.** The old benchmark program, Release, copied to `tmp/t1/bench-bin/` so a build beside it could
not lock or replace it, one new process per run (`tmp/t1/bench-bin/Economicon.Benchmarks.exe`). Owner's PC:
Ryzen 9 9950X3D (16 cores, 32 logical), Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, code at `e800b6e`.
Each run was paired with one run of a probe (`tmp/t1/probe`: the same loop as `DiagLoadBenchmark.Run`, same
runtime settings, built against the same DLLs) that also reads things about itself over the measured ticks.
The probe's numbers agree with the old program's (quiet: median 54.5 to 57.5 µs, 99th percentile 134.5 to
146.1 µs in q1 and q2), so its readings describe the same kind of run. Scripts: `tmp/t1/run.ps1` (a set),
`disturbed.ps1` (a set beside a load), `analyze.py` (spread), `replay.py` (the replays below).

**The sets** (old program; µs; spread = (highest − lowest) / lowest). Every run allocated 0 B on the tick's
thread.

| set | runs | beside it | median | 99th percentile | maximum | exit codes |
|---|---|---|---|---|---|---|
| q1, 05:20 | 60 | nothing started | 54.4 to 57.2 (5.1 %) | 136.4 to 150.0 (10.0 %) | 463.3 to 815.0 (75.9 %) | all 0 |
| q2, 05:27 | 60 | nothing started | 54.9 to 57.8 (5.3 %) | 138.0 to 143.9 (4.3 %) | 449.7 to 779.3 (73.3 %) | all 0 |
| q3, 05:32 | 30 | nothing started | 54.6 to 56.8 (4.0 %) | 136.9 to 155.5 (13.6 %) | 449.7 to 677.2 (50.6 %) | all 0 |
| **quiet, all** | **150** | | **54.4 to 57.8 (6.2 %)** | **136.4 to 155.5 (14.0 %)** | **449.7 to 815.0 (81.2 %)** | all 0 |
| d1-check, 05:22 | 30 | `check.ps1 -Full` in a loop (3 passes, all GREEN, 23.7 to 24.2 s) | 56.3 to 64.9 (15.3 %) | 142.9 to 198.8 (39.1 %) | 488.3 to 9,576.5 (1,861 %) | 28 × 0, 2 × 1 |
| d2-rebuild, 05:24 | 30 | `dotnet build Economicon.slnx -c Release --no-incremental` in a loop (35 builds) | 56.7 to 60.3 (6.3 %) | 144.5 to 193.9 (34.2 %) | 490.4 to 19,934.2 (3,965 %) | 11 × 0, 19 × 1 |
| d3-burn32, 05:25 | 24 | 32 threads spinning (`tmp/t1/burn`) | 76.4 to 81.6 (6.8 %) | 214.1 to 259.0 (21.0 %) | 10,542.7 to 29,044.3 (175 %) | all 1 |
| d4-burn16, 05:26 | 24 | 16 threads spinning | 56.4 to 57.5 (2.0 %) | 142.0 to 198.9 (40.1 %) | 394.9 to 1,812.3 (359 %) | all 0 |

"Nothing started" is not an idle PC. During the quiet sets `javaw` used 0.6 to 0.85 of a processor
throughout, and Steam's web helpers, Chrome, Scapewatch, Discord, Docker Desktop and two Claude sessions
were open; the machine as a whole was 5.0 to 12.5 % busy in 149 of the 150 quiet runs (one q2 run: 21.8 %;
`msedgewebview2` used 6.6 processor-seconds during that set; the run still passed, and another q2 run
changed processor 185 times at 10.0 % busy).
The numbers match M0's on its final code (median 54.7 to 55.6 µs, 99th percentile 139.0 to 141.4 µs,
`work/m0-diagnostics/summary.md`, committed 2026-12-06; when those runs were taken was not checked), on
other code.

A disturbed run is slower in every number, and the maximum is hit hardest: beside a rebuild 19 of 30 runs
broke the 2 ms maximum budget, beside the full gate 2 of 30. Against a quiet baseline (below) the regression
rule failed 5 of 30 beside the full gate (3 by the median, 3 by the 99th percentile), 9 of 30 beside the
rebuild, 3 of 24 beside 16 busy threads and all 24 beside 32.

**Each run** (old program, in run order; median/99th percentile/maximum in µs):

```
q1
  55.2/139.2/468.3  54.6/139.5/592.6  55.0/142.1/532.0  54.6/141.0/583.3  54.5/139.4/485.4  54.6/138.8/475.1
  54.6/141.8/592.6  55.0/140.2/481.5  54.6/140.5/645.3  55.5/141.8/582.7  56.9/141.3/697.0  57.1/144.3/534.2
  56.8/142.8/637.6  57.1/144.6/669.2  56.6/145.1/614.4  57.2/142.0/573.5  57.2/143.8/596.8  55.5/143.9/649.4
  54.6/138.6/815.0  55.1/141.6/594.1  54.7/140.2/631.2  54.9/141.5/583.8  54.6/146.8/591.2  54.5/139.9/467.0
  54.9/141.4/542.8  54.8/142.6/539.6  55.1/150.0/665.3  54.6/136.9/620.0  54.6/139.8/463.3  54.7/140.0/559.5
  55.1/137.3/616.0  54.7/139.2/563.8  54.6/139.5/599.2  54.6/139.7/464.0  55.3/140.5/706.2  54.6/138.5/580.2
  55.3/139.5/655.6  54.6/140.4/625.4  54.9/139.9/545.6  55.0/138.9/486.4  54.9/141.1/491.9  54.7/138.9/516.5
  54.6/138.0/739.4  55.3/139.5/633.6  55.0/136.4/639.6  55.1/140.3/569.3  54.7/139.4/603.2  56.5/141.4/601.9
  54.6/140.4/484.7  55.3/140.9/621.1  56.2/139.3/652.8  56.2/144.1/483.4  54.7/138.5/793.5  55.0/139.0/614.3
  54.7/140.1/580.8  54.4/140.1/571.2  54.8/140.4/653.6  55.1/138.6/707.5  55.3/137.0/560.4  54.9/139.0/635.2
q2
  55.6/140.6/551.7  55.6/141.7/674.6  56.0/143.1/459.1  56.8/143.4/624.0  55.6/142.2/607.8  55.9/141.3/476.9
  55.7/140.7/484.1  55.9/141.7/653.3  55.5/138.7/676.0  55.5/143.0/471.8  55.5/143.9/597.9  55.6/142.3/451.1
  55.6/139.7/487.7  55.4/142.0/537.5  55.3/140.6/545.5  55.5/142.3/624.5  55.5/142.5/608.7  55.1/140.0/616.3
  55.6/141.8/640.9  55.5/140.0/620.6  55.4/142.1/588.1  55.8/141.3/467.0  55.3/138.0/580.4  55.2/141.5/605.1
  55.4/141.6/478.6  55.9/141.4/614.9  55.2/142.1/648.1  55.5/141.8/465.4  55.3/140.5/487.5  55.7/140.7/600.8
  55.6/140.3/657.3  55.6/141.8/595.8  55.4/139.4/675.8  55.5/140.4/449.7  55.6/141.5/641.0  55.3/140.6/600.4
  55.3/141.6/699.3  55.1/140.9/481.2  55.8/140.8/606.5  55.5/139.3/624.5  55.6/140.4/471.4  56.5/140.2/602.4
  56.4/141.5/661.1  55.4/140.0/490.6  55.2/139.8/583.3  56.8/141.4/481.4  55.1/140.6/611.0  57.8/141.2/572.2
  55.4/141.3/649.0  55.1/138.4/622.2  55.2/140.4/599.3  55.0/141.4/486.4  56.0/141.7/779.3  56.3/143.4/581.3
  55.0/140.8/647.5  55.2/140.7/596.9  55.0/140.1/598.2  54.9/139.1/605.3  55.3/138.1/493.1  55.9/142.0/459.9
q3
  55.1/138.4/472.8  54.8/140.4/622.1  55.0/139.8/523.0  54.8/139.9/449.7  54.9/139.7/576.2  54.8/139.5/464.0
  55.6/139.2/649.4  55.3/141.2/453.3  55.1/140.7/609.6  54.6/139.7/670.9  54.9/140.2/480.9  55.1/140.6/647.3
  54.6/138.3/592.5  55.2/145.9/469.1  54.9/141.1/651.4  55.0/140.8/612.3  55.2/139.9/677.2  54.9/139.9/558.3
  55.0/139.6/477.2  54.9/142.1/511.6  55.0/155.5/649.2  55.2/140.4/502.2  55.1/139.8/467.4  55.4/140.3/460.7
  56.8/140.6/627.6  54.9/136.9/598.7  55.0/140.3/461.6  54.8/140.6/603.2  55.2/139.5/611.3  55.3/139.8/656.3
d1-check
  58.5/161.9/620.4  64.9/157.1/9576.5  58.3/150.6/588.1  59.5/145.3/488.3  58.4/150.8/716.4  57.3/151.3/624.1
  57.7/150.4/540.3  58.4/155.1/502.6  57.2/143.7/558.8  56.7/145.8/678.6  56.3/168.4/514.2  57.4/152.5/617.1
  57.0/143.2/788.8  57.2/143.5/665.7  59.4/151.7/503.3  59.7/198.8/1095.8  58.2/165.8/548.7  58.8/169.6/532.2
  57.6/149.0/600.8  58.3/151.6/676.6  58.2/150.9/632.0  58.7/161.4/650.7  56.9/142.9/673.5  58.2/143.2/666.8
  57.0/143.9/524.7  57.9/145.6/636.6  56.6/143.3/534.6  62.2/193.1/677.4  60.3/156.0/613.4  59.8/181.3/4512.6
d2-rebuild
  58.7/157.0/564.9  57.4/148.5/584.0  56.7/147.9/655.6  57.0/147.0/692.5  57.4/146.9/663.1  57.9/155.6/3368.1
  57.5/155.0/5557.0  57.8/190.9/7017.4  58.8/179.9/9871.8  58.8/169.6/19934.2  57.6/167.9/4828.6  57.4/153.4/7865.9
  57.0/144.5/618.4  57.2/149.4/1014.0  58.4/150.9/4527.0  58.0/163.4/9140.5  59.3/192.4/11582.4  59.5/182.8/19002.2
  60.3/178.5/14698.0  57.4/193.9/14815.2  58.6/176.3/13944.2  57.8/158.1/7195.1  56.8/152.7/612.0  57.4/145.7/638.6
  57.2/145.4/597.5  57.7/177.3/490.4  57.4/151.6/5582.7  59.1/151.8/12851.7  60.0/157.3/6441.7  59.5/190.6/14431.5
d3-burn32
  78.3/251.5/16616.6  78.8/259.0/17262.3  79.0/246.9/16373.5  77.9/222.0/17384.2  77.1/239.4/13847.3  79.3/251.5/25896.0
  78.3/231.4/16735.2  79.4/214.9/17183.6  78.8/254.1/21045.3  78.7/247.1/29044.3  77.3/247.1/23161.0  80.0/246.3/16245.7
  81.6/246.0/16113.8  76.6/214.1/16247.9  76.4/238.5/14760.0  76.7/224.7/15150.2  76.5/229.3/11881.3  76.5/231.6/13831.9
  76.6/228.0/10592.6  76.6/233.2/12817.7  78.2/229.4/10542.7  77.0/225.3/13882.8  79.4/248.8/16945.6  77.1/233.0/13859.8
d4-burn16
  57.2/144.6/445.0  57.5/157.6/530.6  56.7/150.1/559.5  57.1/147.4/420.9  57.2/152.9/528.4  57.1/145.8/491.9
  57.1/146.1/553.0  57.4/158.0/442.6  56.9/144.3/517.7  57.0/152.3/526.1  56.9/150.2/595.0  57.2/144.5/501.4
  56.4/148.6/394.9  57.1/189.0/482.3  57.0/198.9/609.2  56.9/142.0/563.7  57.1/193.6/1812.3  57.1/151.3/488.8
  57.0/157.2/541.0  56.5/161.4/417.6  57.1/145.7/701.3  57.0/148.0/474.1  57.0/156.3/459.9  56.9/145.2/470.4
```

**Can a run tell that it was disturbed?** The probe read, over its measured ticks: the tick thread's
processor time against the elapsed time (`GetThreadTimes`), the thread's processor cycles per elapsed
millisecond (`QueryThreadCycleTime`, the same share at fine grain), the whole process's processor time
against the elapsed time (`Environment.CpuUsage`), how often the thread changed processor, and the share of
the whole machine's processor time that was busy (`GetSystemTimes`). Ranges per set:

| reading | quiet (150) | d1-check | d2-rebuild | d3-burn32 | d4-burn16 |
|---|---|---|---|---|---|
| thread processor time / elapsed | 0.969 to 1.021 | 0.953 to 1.018 | 0.899 to 1.008 | 0.771 to 0.970 | 0.967 to 1.017 |
| thread cycles per ms (thousands) | 4,271 to 4,295 | 4,217 to 4,294 | 3,942 to 4,289 | 3,369 to 4,103 | 4,220 to 4,294 |
| process processor time / elapsed | 1.014 to 1.107 | 1.014 to 1.089 | 0.957 to 1.072 | 0.798 to 1.017 | 1.006 to 1.103 |
| moves between processors | 0 to 8 (one run: 185) | 0 to 202 | 29 to 223 | 35 to 79 | 0 to 66 |
| machine busy, % | 5.0 to 12.5 (one run: 21.8) | 12.9 to 53.7 | 18.0 to 50.5 | 100 | 55.1 to 59.2 |

Taking q1's worst value as the limit for each reading, and counting the probe's own runs that failed
(regression rule against a quiet baseline, or over the 2 ms maximum; 8 of 30 in d1, 24 of 30 in d2, 24 of
24 in d3, 1 of 24 in d4):

| reading | q2 runs wrongly flagged | failing runs flagged: d1 | d2 | d3 | d4 |
|---|---|---|---|---|---|
| thread processor time / elapsed | 0 of 60 | 1 of 8 | 13 of 24 | 23 of 24 | 0 of 1 |
| thread cycles per ms | 0 of 60 | 5 of 8 | 23 of 24 | 24 of 24 | 0 of 1 |
| process processor time / elapsed | 0 of 60 | 0 of 8 | 11 of 24 | 23 of 24 | 0 of 1 |
| moves between processors | 1 of 60 | 8 of 8 | 24 of 24 | 24 of 24 | 0 of 1 |
| machine busy | 1 of 60 (the 21.8 % run) | 8 of 8 | 24 of 24 | 24 of 24 | 1 of 1 |

So: **the tick thread's processor time does not tell a disturbed run from a quiet one** unless the
machine is saturated. With 32 logical processors a build beside the run almost never takes the tick's
processor away (the thread still gets 95 to 100 % of the elapsed time beside the full gate); the harm
arrives through shared hardware (the other thread of the core, caches, clock speed), and a slower tick from
that looks exactly like slower code.

Two readings do separate the sets. **The machine-wide busy share**: every one of the 108 disturbed runs was
above every quiet run but one. It also flags the disturbed runs that passed (51 of 51), so it says "the PC
was busy", never "this run was hurt", and the gap is thin (12.5 % against 12.9 %) and particular to this PC
(one processor is 3.1 % of it; `javaw` was always running). **The tick thread's own count of moves between
processors** (read after each tick), with q1's worst (8) as the limit: 97 of the 108 disturbed runs (24 of
30, 30 of 30, 24 of 24, 19 of 24) against 1 of 150 quiet ones, and 56 of the 57 failing probe runs. It is
the weaker of the two: it misses 11 disturbed runs, among them the one that failed beside 16 busy threads;
it does not grow with the harm (the saturated set, where every run failed, moved 35 to 79 times, fewer
than beside a rebuild, 29 to 223); and the one quiet run it flags moved 185 times at 10.0 % busy and
passed, more than any saturated run, so no limit on the count is safe. It also costs a call per tick
between the measured ticks; how it is read outside Windows was not looked up.

### Decision: how a baseline is taken from noisy runs (T1, 2026-12-06)
**Options**, each replayed over the 150 quiet runs in order: every window of k consecutive runs is a
baseline, every other quiet run is judged against it by "median more than 10 % over, or 99th percentile
more than 25 % over". "Tightest" is the smallest tolerance pair with no quiet run failed for any window.
"Always caught from" is the slowdown a run is sure to fail at, whichever window was the baseline and
however fast the run would have been (highest baseline × tolerance against the lowest quiet run).

| way | baselines | quiet runs failed | tightest median / 99th | always caught from: median / 99th |
|---|---|---|---|---|
| one run | 150 | 0 of 22,350 | 6.2 % / 14.0 % | 16.9 % / 42.5 % |
| median of 3 runs' numbers | 148 | 0 of 21,756 | 5.9 % / 12.7 % | 15.7 % / 32.5 % |
| **median of 5** | 146 | 0 of 21,170 | 5.9 % / 12.0 % | 15.5 % / 32.2 % |
| median of 10 | 141 | 0 of 19,740 | 5.9 % / 11.7 % | 15.0 % / 31.3 % |
| median of 20 | 131 | 0 of 17,030 | 5.7 % / 11.5 % | 12.4 % / 30.0 % |
| lowest of 5 | 146 | 0 of 21,170 | 6.2 % / 14.0 % | 14.4 % / 30.1 % |
| lowest of 20 | 131 | 0 of 17,030 | 6.2 % / 14.0 % | 11.4 % / 27.7 % |
| highest of 5 | 146 | 0 of 21,170 | 5.3 % / 11.2 % | 16.9 % / 42.5 % |

In time order (the real use): the median of q1's first 5 runs is 54.6 / 139.5 / 532.0 µs; the 145 runs
after it all pass, the highest being 5.9 % over on the median and 11.5 % over on the 99th percentile.
Taken while the PC was busy, one run gives a baseline median anywhere from 56.3 to 64.9 µs (d1) and a 99th
percentile from 142.9 to 198.8 µs; the median of 5 narrows that to 57.0 to 59.8 µs and 143.3 to 165.8 µs.
- *One run*: no false alarm today either, but it is the widest (a 99th percentile baseline anywhere from
  136.4 to 155.5 µs), and one unlucky run sets the baseline for good, since only the owner re-records.
- *Lowest of several*: the most sensitive, but it is an extreme: it needs the widest tolerance to stay
  quiet and one unusually fast run would fail every later run until the owner re-records.
- *Median of several*: the middle of the runs; up to two odd runs of five do not move it. More runs help
  little: from 5 to 10 the tightest tolerance moves by 0.3 points, from 5 to 20 the sure-catch on the
  median moves from 15.5 % to 12.4 %, for four times the recording time on every scenario.
- *A statistical test over all samples of both sides* (what Criterion and benchstat do): not an option
  here. goal.md fixes what a baseline stores (median, 99th percentile, maximum) and the rule (a percent
  over the baseline, design §9).
**Sources:** the experiment above (`tmp/t1/replay.py` over `tmp/t1/data/*.csv`). Opened this session:
Criterion.rs, *Analysis Process* (https://bheisler.github.io/criterion.rs/book/analysis.html): compares
with a t-test and bootstrapped mean and median differences over many samples, has a configurable noise
threshold, flags outliers without dropping them, and says "It is best to benchmark on a quiet computer".
Go's benchstat (https://pkg.go.dev/golang.org/x/perf/cmd/benchstat): "median for summaries, and the
Mann-Whitney U-test for A/B comparisons", "at least 10, ideally 20" runs, on "an otherwise idle machine".
BenchmarkDotNet, *Baselines* and *How it works* (https://benchmarkdotnet.org/articles/features/baselines.html,
https://benchmarkdotnet.org/articles/guides/how-it-works.html): the ratio is a mean over iterations with
outliers removed, one process launch by default. None of the three keeps a single run or a minimum, and
none detects a busy machine: they tell the user to use a quiet one.
**Chosen:** a baseline is the **median of 5 runs**, each of the three numbers taken on its own (the median
of the five medians, of the five 99th percentiles, of the five maxima), recorded on a quiet PC. It is the
centre benchstat also summarises with, it survives two odd runs of five, and it costs five runs per
scenario once. The evidence is for runs in a new process each; whether the verb's five recording runs are
five processes or five repeats in one is T7's question, and T17 builds it. T19 records the first baseline
with nothing else started and says what was running.

### Decision: the regression tolerances (T1, 2026-12-06)
**Options:** (a) keep goal.md's provisional 10 % (median) and 25 % (99th percentile); (b) tighten to what
today's runs would bear (about 6 % and 12 %).
**Sources:** the replay above. With a median-of-5 baseline, 0 of 21,170 quiet judgements fail at 10 % and
25 %; in time order 145 runs in a row pass (the criterion asks for 20). The furthest any quiet run sat
above any median-of-5 baseline is 5.9 % and 12.0 %.
**Chosen:** (a), **10 % and 25 % stand**. (b) is measured in one sitting of twelve minutes on one day; the
spread across a reboot, another day, a driver or runtime update is not measured, the 99th percentile's
quiet range grew from 10.0 % to 14.0 % just by adding the third set, and a false alarm stops an unattended
agent. The price is sensitivity: a slowdown is sure to be caught only from 15.5 % on the median and 32.2 %
on the 99th percentile; smaller ones are caught some of the time. The `diag-load` budget and the zero-byte
rule are untouched. T19's 20 runs test this again on the new harness.

### Decision: what the verb reports about a disturbed run (T1, 2026-12-06)
**Options:** (a) nothing; (b) the tick thread's or the process's processor time against elapsed time;
(c) the tick thread's count of moves between processors; (d) the share of the machine's processor time
that was busy during the measured ticks. Any of them as information beside the numbers, never part of pass
or fail.
**Sources:** the readings tables above. (b) flags 1 of 8 failing runs beside the full gate (5 of 8 with the
Windows-only cycle counter), so it would mostly say "undisturbed" about a disturbed run. (c) flags 97 of
108 disturbed runs and 1 of 150 quiet ones, but the count does not follow the harm and one quiet run
out-moved every saturated one. (d) flags all 108 disturbed runs and 1 of 150 quiet ones.
**Chosen:** (d) is the reading worth reporting, and **this goal does not build it** (A6 in questions.md).
It needs a third per-OS read (`GetSystemTimes`, `/proc/stat`, a Mach call on macOS) that no *Done when*
item asks for, and it cannot excuse a failure anyway: a run that fails on a busy PC must be run again on a
quiet one. The JSON report can gain the field later without a change to the others. Until then a failing
run is checked by hand: read the machine's load, run again with nothing beside it.

**Not measured:** the spread across a reboot or another day (only M0's numbers on other code hint that it
is small); another PC; the new harness (T7, T19).

**Noticed for later tasks** (not tasks): about 9.6 % of a quiet run's ticks take more than twice the
median (90th percentile 103.9 to 117.4 µs), so the 99th percentile sits in the tail of a second, slower
kind of tick and is the noisier number by nature (T7). All 150 quiet runs started on logical processors
18, 20 or 22. Within q1 seven runs in a row sat at 56.6 to 57.2 µs before dropping back to 54.6: the
median drifts by about 4 % over tens of seconds on an untouched PC. Every probe run read 48 B on the tick's
thread where the old program read 0 B for the same ticks: one of the probe's own readings around or between
the ticks allocates (which one was not found). The verb must count its bytes around nothing but the ticks
and its own timestamps (T7, T9).

**Evidence.** `check.ps1` before the task: `GREEN in 3.3s`. Looked at: the raw lines of the old program
and the probe, the per-set CSV files, and the replay's output, not only its totals.

**Review (T1).** Range `e800b6e..b425ae6`. First pass: CHANGES REQUIRED. The conclusion said nothing the
tick thread reads tells a disturbed run, while the table's own row for moves between processors flagged 56
of 57 failing runs; fixed in `b425ae6` (the move count is weighed as an option and rejected with its
numbers), with the 90th percentile's real range and a note on the probe's 48 B. Second pass: PASS; the
reviewer re-derived every number from `tmp/t1/data/*.csv`. `check.ps1 -Full` after the fix:
`build 1.0s`, `tests (all)`, `guard scan 0.3s`, `GREEN in 23.3s` (the reviewer's own run: `GREEN in 23.7s`).
T1 passes. Follow-ups, none a task: the machine-wide busy share in the report (A6); the spread across a
reboot or another day is still unmeasured.

## 2026-12-06: T2 (spike): how the helper counts bytes exactly, and how it stays exact beside parallel fixtures

No code changed; the prototypes are throwaway under git-ignored `tmp/t2/` (A3). Start commit `d9c9d7c`.
Owner's PC: Ryzen 9 9950X3D (32 logical processors), Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, runtime
10.0.15, NUnit 5.0.0. The Linux numbers are from `mcr.microsoft.com/dotnet/sdk:10.0-aot` (runtime 10.0.15,
x86_64) on the same PC. The guard hook refuses a scratch `Directory.Build.props` (an owner-controlled name),
so the prototypes build under the repo's shared settings with every analyzer an error: what they call (the
thread's byte counter, `GCSettings.LatencyMode`, NUnit's `TestExecutionContext`) already passes the AOT and
trim analysis `Economicon.Testing` will be held to (T3).

**The prototype** (`tmp/t2/Proto/Alloc.cs`): one loop in four shapes and with two counters. Each runs the
code `warmUpRuns` times, reads the counter, runs the code `measuredRuns` times, reads the counter again and
returns the difference. Nothing else is between the two readings.

### Experiment 1: the ways to count and the shapes of the call (`tmp/t2/Count`)
1,000 warm-up runs and 10,000 measured, in a Debug and a Release build, 4 processes each, no background
collection. "Allocates nothing" is the profiler test's code (two nested zones opened and closed). "One
object" is `new object()` in measured run 5,000 and in no other. Each row of the table read the same in all
8 processes, but for the last:

| counted with, code handed over as | empty | allocates nothing | one object in one of 10,000 runs |
|---|---|---|---|
| this thread's counter, `Action` | 0 | 0 | 24 |
| this thread's counter, `Action<int>` (the run's number) | 0 | 0 | 24 |
| this thread's counter, a state value and a static function | 0 | 0 | 24 |
| this thread's counter, a struct callback (generic, constrained to an interface) | 0 | 0 | 24 |
| the whole process's count (`precise: true`), `Action<int>` | 0 | 0 | 24 |
| this thread's counter, while another thread makes 256-byte arrays in a loop | 0 | 0 | 24 |
| the whole process's count, beside that thread (24 readings) | 742,280 to 50,182,440 | the same range | the same range |

- A lambda written in the call that captures two locals: 0 B in 8 of 8. Its closure and its delegate are
  made before the helper is entered, so they are never between the two readings.
- **With no warm-up the first run's one-off work is on the count:** a type first used inside the first
  measured run (a static field, not readonly, given `new int[16]`) read 88 B with 0 warm-up runs, and a
  second type of the same form read 0 B with 1, in 2 Debug and 2 Release processes (`count-*-5.txt`,
  `count-*-6.txt`). The 8 processes before those proved nothing here: in the first three of each build both
  types held a `static readonly` array and read 0 both ways (the runtime keeps such an object off the
  counted heap), and in the fourth only the 0-warm-up type had been changed (88 and 0, the 0 from the
  readonly form). The reviewer found that and measured the pair on one form itself; the same numbers.
- **The runtime's allocation events** (an `EventListener` on `Microsoft-Windows-DotNETRuntime`, the GC and
  the allocation-sampling keywords, verbose): around one object in 10,000 runs, 0 events in 8 of 8; around
  an object in every run (240,000 B on the counter), 1 to 4 `AllocationSampled` events; around a 1,000-byte
  array in every run (10,240,000 B), 102 to 119. `GCAllocationTick` never reached the listener in any run
  (it saw 19 kinds of event, that one not among them; listed in `tmp/t2/out/count-*-4.txt`).

### Decision: how bytes are counted and how the measured code is handed over (T2, 2026-12-06)
**Options, counting:**
- *(a) The calling thread's counter, read before and after the measured runs*
  (`GC.GetAllocatedBytesForCurrentThread`). Exact for the three cases in both builds, and the only way that
  still reads the measured code alone while another thread allocates. Blind to other threads, which goal.md
  puts out of scope until `m1-jobs`. It can be moved by the runtime in two ways (the next decision).
- *(b) The whole process's count* (`GC.GetTotalAllocatedBytes(precise: true)`). Exact alone, 0.7 to 50 MB
  wrong beside one busy thread, and a test host always has other threads (M0 read 680 KB for a tick that
  allocates nothing, `work/m0-diagnostics/progress.md`, *T7*). The docs: "Gathering a precise value entails
  a significant performance penalty."
- *(c) The runtime's allocation events.* A sample, not a count: one 24-byte object is never seen, 240,000 B
  give 1 to 4 events. It cannot assert zero.

**Options, the shape of the call:** all four read 0, 0 and 24 B in both builds, so bytes do not choose.
- *(i) `Action`.* The shortest signature. The two call sites that need a running tick number keep a counter
  of their own in the closure.
- *(ii) `Action<int>`, handed the run's number* (from 0, warm-up runs first, the measured ones carrying on).
  Two of the five call sites and TestMod's tick take a tick number, and every later M1 child measures a
  tick; the other three write `_ =>`.
- *(iii) A state value and a static function.* It exists to avoid a closure, and the closure is never on the
  count. One more type parameter and argument at every call site for nothing measured.
- *(iv) A struct callback.* Removes the indirect call, which matters to a timing and not to a byte count;
  costs a public interface and a struct declared per test.

**Sources:** the experiment above. Opened in this session:
https://raw.githubusercontent.com/dotnet/dotnet-api-docs/main/xml/System/GC.xml
(`GetAllocatedBytesForCurrentThread`: "Gets the total number of bytes allocated to the current thread since
the beginning of its lifetime"; `GetTotalAllocatedBytes`: the quotation in (b)),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/vm/comutilnative.cpp (line 926,
what the thread's counter is made of),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/vm/ClrEtwAll.man (the
`AllocationSampled` event, line 4333).
**Chosen:** (a) with (ii): one public call, proposed as

```csharp
public static long Measure(int warmUpRuns, int measuredRuns, Action<int> run)   // on a static class, say Allocation
```

returning the bytes allocated on the calling thread over the measured runs. No overload: the three call
sites that need no number write `_ =>`. T3 names the type and the members. Two things for T3 from the
measurements: `measuredRuns` below 1 must be refused (a helper that ran nothing would return 0, which is the
passing answer), and `warmUpRuns` below 1 should be too (the 88 B above: a first run's one-off work would
read as an allocation of the tested code).

### Experiment 2: a background collection moves the counter (`tmp/t2/Void`; M0's cause 2)
The prototype measures the two nested zones (100 warm-up runs, 1,000 measured) 2,000 times in a process
while another thread makes 1 MB arrays. A pass is "off" when it reads anything but 0.

| host | off passes of 2,000, per process | lowest to highest reading |
|---|---|---|
| background collection on (the default), Debug, 6 processes | 77, 86, 89, 82, 93, 75 | 120 to 7,912 B |
| the same, Release, 2 processes | 114, 109 | 104 to 7,624 B |
| `DOTNET_gcConcurrent=0`, Debug, **20 processes** | **0 in 20 of 20** (3,089 to 4,137 blocking collections beside each) | |
| the same, Release, 2 processes | 0, 0 | |
| `"System.GC.Concurrent": false` in `runtimeconfig.json` (what the project setting writes) | 0 | |
| that file, with `DOTNET_gcConcurrent=1` in the environment | 108 | 264 to 7,624 B |
| background on, the program sets `GCSettings.LatencyMode = Batch` first, 6 processes | 0 in 6 of 6 (no background collection ran) | |
| background on, the program sets `SustainedLowLatency` first, 2 processes | 82, 108 | 264 to 7,912 B |
| server collector, background on / off (200 passes each) | 1 / 0 | 3,432 B |
| Linux container, background on, 3 processes | 25, 18, 12 | 304 to 7,912 B |
| Linux container, `DOTNET_gcConcurrent=0`, 3 processes | 0, 0, 0 | |

What a process can read about its own host, in each of those:

| host | `GCSettings.LatencyMode` | `GC.GetConfigurationVariables()["ConcurrentGC"]` | `AppContext.GetData("System.GC.Concurrent")` |
|---|---|---|---|
| background on (default: Windows workstation and server collector, Linux workstation) | `Interactive` | `True` | null |
| `DOTNET_gcConcurrent=0` (the same three) | `Batch` | `False` | null |
| `runtimeconfig.json` says false | `Batch` | `False` | `false` |
| `runtimeconfig.json` says false, the environment says 1 | `Interactive` | `True` | **`false`** (and 108 passes off) |
| background on, the program sets `Batch` | `Batch` | `True` | null |
| background on, the program sets `SustainedLowLatency` | `SustainedLowLatency` | `True` | null |

Can a collection be noticed instead, from counts read around each pass? Over the six Debug processes with
background collection on (502 off passes of 12,000): the generation 2 collection count had moved around 107
of them (9 to 26 per process) and around 4,431 passes that read 0 (691 to 766 per process); the index of the
last background collection (`GC.GetGCMemoryInfo(GCKind.Background).Index`) had moved around 297 of the 502
and around 3,848 that read 0. Neither finds the off passes, and each accuses a third or more of the exact
ones.

### Experiment 3: the runtime's shared table is charged to the calling thread (`tmp/t2/Grow`; M0's cause 1)
The prototype measures a generic call through an interface (what a generated log method makes: 10 warm-up
runs, 100 measured) 20,000 times in a process with no background collection, after 70 such calls with new
type arguments have filled part of the runtime's table, while four other threads make 250 new ones each.
- **Beside the other threads: 21 of 140 processes read exactly 12,360 B, each in one pass of its 20,000**
  (6 of 40, then 15 of 100). With 40 calls made first: 0 of 40; with 90: 2 of 40, the same 12,360.
- **Apart (the other threads' calls over before the first measured pass): 0 of 140** (40, then 100
  alternating with the 100 beside).

Why it is a race, and one pass: the table is lossy below its largest size as well. A new entry takes the
place of one that sits further from its home slot ("robbing the poor", `GenericCache.cs:278`), so another
thread's call can push out the measuring thread's entry; the measuring thread's next call misses, finds the
eight places it may go taken, and makes the table of twice the size itself (`TrySet`,
`while (TryGrow(table))` at 332, `new Entry[size + 1]` at 220): 24 + 257 x 48 = 12,360 B on its counter. The
new table starts empty, so its entry goes back to its home slot and cannot be pushed out again.

### Experiment 4: what a test can read about where NUnit runs it (`tmp/t2/Shift`, an NUnit 5.0.0 test project)
Four fixtures crowd the table (250 new generic calls each, over 100 to 300 ms). Three tests measure the same
generic call with the prototype for 150 to 300 ms (184,000 to 503,000 passes): one in a fixture with no
attribute, one in a `[NonParallelizable]` fixture, one `[NonParallelizable]` method in a fixture with none.
Each writes down NUnit's worker (`TestContext.CurrentContext.WorkerId`), whether that worker serves a
parallel queue (`TestExecutionContext.CurrentContext.TestWorker.WorkQueue.IsParallelQueue`), how many
crowding fixtures it saw running, and its readings.

| assembly | test | worker | parallel queue | crowding fixtures seen running | runs |
|---|---|---|---|---|---|
| `[assembly: Parallelizable(ParallelScope.Fixtures)]`, as every test project here | fixture with no attribute | `NUnit.Fw.ParallelWorker#n` | true | 4 | 123 of 123 |
| | `[NonParallelizable]` fixture | `NUnit.Fw.NonParallelWorker` | false | 0 | 123 of 123 |
| | `[NonParallelizable]` method | `NUnit.Fw.NonParallelWorker` | false | 0 | 123 of 123 |
| no assembly attribute (NUnit's default) | all three | `NUnit.Fw.NonParallelWorker` | false | 0 | 3 of 3 |
| the first assembly, run with `NUnit.NumberOfTestWorkers=0` | all three | none | none | 0 | 3 of 3 |

- **The fault itself, in a test host:** in 1 of the 123 runs the test in the fixture with no attribute read
  **12,360 B** in one pass (`tmp/t2/out/shift-A-checked.txt`, line 52), with four crowding fixtures running
  beside it. The 246 tests on the non-parallel worker read 0 in every pass. M0 could not make this appear
  in a test host on demand; neither can this: once in 123.
- **The checks, built into the probe for the last 30 of those runs:** the fixture with no attribute was
  refused in 30 of 30 ("Allocation cannot be measured exactly while other fixtures run beside this one ...
  Mark the fixture [NonParallelizable]."), the run with the 12,360 among them; the two on the non-parallel
  worker measured 0 B in 30 of 30. With `DOTNET_gcConcurrent=1` on the same test host (2 more runs), those
  two were refused by the collector check instead ("... Set
  <ConcurrentGarbageCollection>false</ConcurrentGarbageCollection> in the test project file (the collector's
  latency mode is Interactive, not Batch).").
- `tmp/t2/Void` with the collector check: refused with background collection on, measured 0 B with it off,
  on Windows (workstation and server collector) and in the Linux container.

### Decision: how the helper stays exact beside fixtures that run in parallel (T2, 2026-12-06)
Both faults only ever add bytes: the helper can report an allocation nobody made, never hide one. What is
at stake is a test that fails now and then on unchanged code (5 of 21 CI runs in M0), not a wrong pass.

**Options, a background collection (cause 2):**
- *(a) Refuse to measure unless the collector's latency mode is `Batch`* (`GCSettings.LatencyMode`). It is
  the fact the collector itself asks before it starts a background collection (`background_allowed_p`,
  `gc.cpp:17409`); a host that can collect in the background starts in `Interactive` (`gc.cpp:7905`). The
  docs: `Batch` "Disables garbage collection concurrency", and "If background, or concurrent, garbage
  collection is enabled, switching to Batch mode prevents any further concurrent collections." It read
  right in every host of experiment 2, the environment variable over the project setting included, and M0's
  `TestHostTests` have held it on Windows, Linux and macOS in CI. One enum compared, nothing allocated. Its
  gap: code that set `Batch` while a background collection was already running could still be hit once;
  nothing here sets the mode, and set before the first collection it read 0 in 6 of 6.
- *(b) Refuse unless `GC.GetConfigurationVariables()` says `ConcurrentGC` is false.* What the host started
  with, so no gap; it read right in every host too. But it makes a dictionary on every call, the key is a
  name inside the runtime that the docs do not list ("Gets the configurations used by the garbage
  collector"), and it was not seen on macOS.
- *(c) Read the project setting through `AppContext`.* Wrong: null when the environment sets it, and `false`
  in a host that collects in the background because the environment said so (108 passes off).
- *(d) Notice a collection from counts read around the measured runs and fail then.* Measured: it misses
  205 to 395 of 502 off passes and flags a third or more of the exact ones.
- *(e) The helper sets `Batch` itself for the measured runs and puts the old mode back.* 0 of 2,000 in 6 of
  6, but it changes a process-wide setting under the other fixtures, does nothing about a collection already
  running, and goal.md asks for the opposite: fail and name the setting.

**Options, the runtime's shared table (cause 1):**
- *(f) A rule only: the fixture is `[NonParallelizable]`, as today, and the helper's documentation says so.*
  Forgotten, it costs a red run in a few hundred with a number nobody recognises (M0 spent a task on it).
- *(g) The helper refuses to measure on a worker of NUnit's that serves a parallel queue*
  (`TestExecutionContext.CurrentContext.TestWorker?.WorkQueue.IsParallelQueue`), naming the remedy. The fact
  was right in 387 of 387 tests under three ways of running an assembly: on a parallel worker other fixtures
  were running beside the test every time (123), on the non-parallel worker or with no worker never (264).
  It makes a forgotten attribute fail on the first run, every run. It needs `Economicon.Testing` to reference
  NUnit, and the members are public but in `NUnit.Framework.Internal`: a later NUnit that moved them would
  break the build, not quietly switch the check off. `TestContext.CurrentContext.WorkerId` is the same fact
  as a name, and the names are NUnit's to change (`"NUnit.Fw.ParallelWorker#1"` in 5.0.0).
- *(h) Read the table's size before and after by reflection and fail when it grew.* Private fields of the
  runtime, which the trim analysis refuses; the casting cache grows the same way and would need the same;
  and growth is charged to another thread most of the time (M0: it grew during 24 of 200 tests and none
  failed).
- *(i) Fill the table to its largest size when the host starts* (M0's option (f)): thousands of contrived
  calls resting on a constant inside the runtime.

A tolerance, a retry and a forced collection are not options (they weaken an exact check, or are banned).

**Sources (opened in this session):** the four experiments. dotnet/runtime, branch `release/10.0`:
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/gc/gc.cpp (7905; 8029 to 8031, an
ordinary collection takes the unused rest of a thread's buffer off its count; 8053 to 8063 and 39484 to
39486, the end of a background collection's mark phase drops the buffer and does not; 17407 to 17410;
52164 to 52189, setting the mode),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/gc/gcconfig.h (line 67),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/System.Private.CoreLib/src/System/Runtime/CompilerServices/VirtualDispatchHelpers.cs
(55, 56, 59) and
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/GenericCache.cs
(58, 220, 252 to 332, 413).
https://raw.githubusercontent.com/dotnet/dotnet-api-docs/main/xml/System.Runtime/GCLatencyMode.xml (the two
quotations in (a)), https://raw.githubusercontent.com/dotnet/dotnet-api-docs/main/xml/System/GC.xml
(`GetConfigurationVariables`),
https://raw.githubusercontent.com/dotnet/docs/main/docs/core/runtime-config/garbage-collector.md
(*Background GC*: the `runtimeconfig.json` name, the MSBuild property, `DOTNET_gcConcurrent`).
NUnit at tag `v5.0.0`, under
https://raw.githubusercontent.com/nunit/nunit/v5.0.0/src/NUnitFramework/framework/ :
`Internal/Execution/ParallelWorkItemDispatcher.cs` (60 to 79, the workers and their queues; 133 to 136),
`Internal/Execution/TestWorker.cs` (65), `Internal/Execution/WorkItemQueue.cs` (123),
`Internal/TestExecutionContext.cs` (296), `TestContext.cs` (98), `Internal/Execution/WorkItem.cs` (460 to
494, how a test gets its queue). NUnit's docs:
https://raw.githubusercontent.com/nunit/docs/master/docs/articles/nunit/writing-tests/attributes/nonparallelizable.md
("When used on a fixture or method, that test queues on the non-parallel queue and does not overlap with
concurrent parallel-eligible tests") and
https://raw.githubusercontent.com/nunit/docs/master/docs/articles/nunit/technical-notes/usage/Framework-Parallel-Test-Execution.md
("no two shifts are active simultaneously"; non-parallel tests' shifts "run after the Parallel Shift has
finished"; "If the command line specifies zero workers, all use of the dispatcher and its queues is
bypassed"; and of a non-parallel method in a parallel class, "may actually be running in parallel with
other, unrelated methods from other classes", which the 123 runs here did not show: the check reads the
worker, not the attribute, so it holds either way).

**Chosen:** (a) and (g), both as checks the helper makes before it runs anything, each failing with a
message that names the remedy. (a) is what goal.md asks for and is the fact the collector itself uses. (g)
turns M0's rule into something an agent writing the next allocation test is told at once, which is what
"never quietly wrong" is for, and the remedy stays the one already on the five fixtures.

**`Economicon.Testing` depends on NUnit**, for (g) alone: an approved package every test project of this
repo and of a game repo already has (`quality/Economicon.Tests.props`), so no package is added. The helper
still returns a number and asserts nothing; the test keeps its own `Assert.That(allocated, Is.Zero)`.
Called from a test that NUnit does not run there is no worker, and it measures unchecked for cause 1; the
documentation comment says so. Logged as A7 for the owner.

The fixtures keep `[NonParallelizable]` and the test projects keep
`<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` and their `TestHostTests` (goal.md, *Out*).

### The five call sites, with the chosen call
Each was tried in place against a stand-in with the chosen signature (a scratch `Allocations.cs` in the two
test projects for the trial, then `git checkout -- tests` and the two files removed; nothing committed): all
five passed three times in a Debug build with every assertion as it is today. Only the lines that read the
counter change; the name, `Assert.That(allocated, Is.Zero)` and the assertions after it stay.

```csharp
// ProfilerTests.OpenZone_AfterWarmUp_AllocatesNothingPerZone: 1,000 + 10,000 pairs, ZonesClosed still 22,000
var allocated = Allocation.Measure(
    warmUpRuns: 1_000, measuredRuns: 10_000, _ => CloseNestedZonePairs(profiler, pairs: 1));

// MetricSamplerTests.AddRecordAndSample_AfterWarmUp_AllocateNothing: ticks 0 to 1,099, last sample still 1,099
var allocated = Allocation.Measure(
    warmUpRuns: 100,
    measuredRuns: 1_000,
    tick => RecordAndSampleTicks(sampler, widgets, stock, firstTick: tick, ticks: 1));

// JsonLinesLogTests.Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall: still 11,000 lines
var allocated = Allocation.Measure(
    warmUpRuns: 1_000, measuredRuns: 10_000, _ => LogMarketCleared(logger, calls: 1));
log.Flush();

// JsonLinesLogTests.Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall: still 11,000 lines
var allocated = Allocation.Measure(
    warmUpRuns: 1_000, measuredRuns: 10_000, _ => WriteWidgetsBuilt(logger, calls: 1));
log.Flush();

// DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing: ticks 0 to 199, the last sampled tick still Ticks - 1
var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));
log.Flush();
```

Two things T5 will meet: `DiagLoad.RunTick` takes a `long`, so it is a lambda and not a method group; and
`DiagLoadTests.RunTicks` is then unused, which is a build error (IDE0051), so it goes (a private helper, not
a test). That each of the five can still fail on an allocation is T5's to show; it was not run here.
*Amended by T5:* the helpers lost their one-turn loops instead of being called with a count of 1 (see T5's
entry); the calls to `Measure` and the counts are as written here.

### Not proven
- macOS was not reached: the latency mode there rests on M0's `TestHostTests` in CI, the worker check on
  NUnit's code being the same on every OS. T4's tests run on the macOS job.
- The worker check says no other fixture runs beside the test. It says nothing about the host's other
  threads (NUnit's own, the adapter's, one a finished test left running): as in M0, not seen, not excluded.
- The 12,360 B in a test host was seen once in 123 runs; that the non-parallel worker removes it rests on
  0 of 246 there, on `Grow`'s 0 of 140 apart against 21 of 140 beside, and on NUnit's shifts.
- `GCAllocationTick` not arriving at the listener was not looked into; the sampled event was enough to
  reject (c).

**Follow-ups noticed** (not tasks): with both checks in the helper, the three `TestHostTests` and the
comment on each `[NonParallelizable]` fixture say what the helper already enforces (removing a test is the
owner's).

**Evidence.** `check.ps1` before the task: `GREEN in 3.2s`. Outputs under `tmp/t2/out/` (`count-*`, `void-*`,
`grow*`, `shift-*`); the sources as downloaded under `tmp/t2/sources/`. Commands, from the worktree's root:
`tmp/t2/Count/bin/Debug/net10.0/Count.exe` (and `Release`); `tmp/t2/Void/bin/Debug/net10.0/Void.exe 2000
plain` (or `batch`, `sustained`) and `Void.exe 1 checked`, with `DOTNET_gcConcurrent` and `DOTNET_gcServer`
set as the tables say; `docker run --rm -v "(worktree)/tmp/t2/Void/bin/Debug/net10.0:/app:ro"
mcr.microsoft.com/dotnet/sdk:10.0-aot dotnet /app/Void.dll 2000 plain`;
`tmp/t2/Grow/bin/Debug/net10.0/Grow.exe 70 beside` (or `apart`); `dotnet test tmp/t2/Shift/Shift.csproj -c
Debug --no-build` with `SHIFT_OUT`, `SHIFT_FIRST`, `SHIFT_MEASURE_MS` and `SHIFT_CROWD_MS` set (built with
`-p:FixturesInParallel=false`, or run with `-- NUnit.NumberOfTestWorkers=0`, for the table's last two rows).
Looked at: every output file's lines, not only the tallies (the one 12,360 in a test host was found that
way).

**Review (T2).** Range `d9c9d7c..0b6e38c`: PASS, no required finding. The reviewer re-derived every tally
from `tmp/t2/out/`, checked each cited line and quotation against the downloaded sources, and ran the rows
that were not saved itself: the `runtimeconfig.json` host 0 of 2,000, and 105 off with the environment
variable over it (108 here); the server collector 2 of 200 off (1 here); Release 96 off (114, 109 here);
`Grow` beside, 12,360 B in 1 of 3 processes; the `Shift` suite refused in the fixture with no attribute and
0 B in the other two. Its nit, fixed after the review: the warm-up comparison had measured its two legs on
two different forms of static field (the bullet under experiment 1 now says so, with four new processes on
one form: 88 B and 0 B). `check.ps1 -Full` before the commit: `build 1.1s`, `tests (all) 21.9s`,
`guard scan 0.3s`, `GREEN in 23.3s` (the reviewer's own run: `GREEN in 23.7s`). T2 passes.
**Follow-up from the review, for T4 (not a task):** where the project setting is already `false` and
`DOTNET_gcConcurrent=1` in the environment turns background collection back on, the prototype's message
points at a project file that is already right. T4 words the message; a clause naming the environment
variable covers that host.

## 2026-12-06: T3: `Economicon.Testing`, one call that returns the bytes the measured runs allocated

Start commit `4ddb10d`. Owner's PC (Ryzen 9 9950X3D, Windows 11 Pro 10.0.26200, .NET SDK 10.0.404).

**What changed.**
- New project `src/Economicon.Testing` (in `Economicon.slnx`): `Allocation.Measure(int warmUpRuns, int
  measuredRuns, Action<int> run)`, the call T2's record chose, with the names it proposed. It runs the code
  `warmUpRuns` times, reads the calling thread's byte counter, runs it `measuredRuns` times more, reads the
  counter again and returns the difference. Each run is handed its number, from 0 for the first warm-up run.
  It refuses `warmUpRuns` or `measuredRuns` below 1 (`ArgumentOutOfRangeException` naming the parameter) and
  no code (`ArgumentNullException`): T2's two findings (no measured run would return 0, the passing answer;
  no warm-up run puts a first run's one-off work on the count, 88 B there).
- New test project `tests/Economicon.Testing.Tests` (in `Economicon.slnx`), 12 fast-tier tests in one
  `[NonParallelizable]` fixture, the project with `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>`
  (the host conditions T2 chose).
- Owner files, both granted (`src/**/PublicAPI.*.txt`) and new: `src/Economicon.Testing/PublicAPI.Shipped.txt`
  (`#nullable enable` only) and `PublicAPI.Unshipped.txt` (the type and the one member).
- The project file holds its root namespace and the reference to `Microsoft.CodeAnalysis.PublicApiAnalyzers`,
  as `Economicon.Core.csproj` does, and nothing else: every analysis setting comes from
  `quality/Economicon.props`.

**Small choices (mine, no mechanism chosen here; the mechanism is T2's record).**
- No NUnit reference yet. T2 chose it for the worker check alone, which is T4; until a line of the helper
  needs it the reference would be unused. The built assembly references `System.Runtime` and nothing else.
- No fourth `TestHostTests` in the new test project. T4 puts the collector check into the helper itself,
  which then holds the condition in every project that measures; a test added here could not be removed
  again without the owner. Between this task and T4 the project setting alone holds it.
- The message of a refused count is the runtime's (`warmUpRuns ('0') must be greater than or equal to '1'.`).

**Red, then green (each test seen failing).**
- The declared API (acceptance 3). `dotnet build src/Economicon.Testing` with the type and the member in the
  code and `PublicAPI.Unshipped.txt` holding `#nullable enable` only:
  `Allocation.cs(6,21): error RS0016: Symbol 'Economicon.Testing.Allocation' is not part of the declared
  public API` and `Allocation.cs(8,24): error RS0016: Symbol 'static Economicon.Testing.Allocation.Measure(int
  warmUpRuns, int measuredRuns, System.Action<int>! run) -> long' is not part of the declared public API`.
  Green once both lines were declared.
- `Measure_WarmUpAndMeasuredRuns_RunsTheCodeOncePerRunHandingItTheRunsNumber`: `error CS0117: 'Allocation'
  does not contain a definition for 'Measure'` (the first use of a new member has no other red; a member
  that ignored its parameters does not build, IDE0060). Green with the loop.
- `Measure_OneSmallObjectInOneOfTenThousandMeasuredRuns_ReturnsMoreThanZero`: `Expected: greater than 0  But
  was: 0` against a helper that ran the code and returned 0. Green with one reading before all the runs and
  one after.
- `Measure_AnObjectInTheLastWarmUpRun_DoesNotCountIt`: `Expected: 0  But was: 24` against that helper. Green
  with the first reading moved to after the warm-up runs. The one-object test then got its three cases (the
  first measured run, one in the middle, the last), which with the warm-up test pin both ends of the
  measured region.
- `Measure_AnEmptyPieceOfCode_ReturnsExactlyZero` and `Measure_CodeThatAllocatesNothing_ReturnsExactlyZero`
  passed when written, so they were shown to be able to fail: with the helper boxing each measured run's
  number (`object boxed = number; run((int)boxed);`, never committed) both read `Expected: 0  But was:
  240000` (24 B x 10,000), as did the warm-up test; the change was undone by hand.
- `Measure_NoMeasuredRun_ThrowsNamingMeasuredRuns` (0, -1) and `Measure_NoWarmUpRun_ThrowsNamingWarmUpRuns`
  (0, -1): `But was: no exception thrown`. `Measure_NoCode_ThrowsNamingRun`: `But was:
  <System.NullReferenceException ...>`. Green with the three checks.

**AOT and trim analysis are on in the new project** (acceptance 3; nothing in its project file touches
them). Shown by putting a call each analysis refuses into `Measure`, building, and taking it out again
(never committed): `_ = Type.GetType(run.Method.Name)!.GetMethods();` gave `Allocation.cs(20,13): error
IL2057: Unrecognized value passed to the parameter 'typeName' of method 'System.Type.GetType(String)'`
(trim); `_ = Array.CreateInstance(run.GetType(), 1);` gave `Allocation.cs(20,13): error IL3050: Using member
'System.Array.CreateInstance(Type, Int32)' which has 'RequiresDynamicCodeAttribute' can break functionality
when AOT compiling` (AOT).

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`, at `639bf81` with a clean tree: `build 1.6s`,
  `tests (all) 23.1s`, `guard scan 0.4s`, `GREEN in 25.1s` (planning baseline: `GREEN in 25.2s`). The fast
  gate: `build 1.6s`, `tests (fast) 2.0s`, `guard scan 0.4s`, `GREEN in 4.0s` (baseline 3.2 s).
- `dotnet test tests/Economicon.Testing.Tests -c Release --no-build`: `Passed! - Failed: 0, Passed: 12,
  Skipped: 0, Total: 12, Duration: 19 ms`; the same 12 in Debug. The longest test took 18 ms.
- **tradegame-game** (`main`, `89dfc51`), with the environment variable `EngineRoot` set to
  `C:/Users/Trenton/source/repos/economicon--m1-measurement/` and the working directory in that repo:
  `pwsh -NoProfile -File scripts/check.ps1 -Full` gave `build 1.4s`, `tests (all) 1.3s`, `guard scan 0.2s`,
  `GREEN in 2.9s`, exit 0. `git -C ../tradegame-game status --porcelain` printed nothing, before and after.
  That it was this worktree's engine: the run rewrote this worktree's
  `src/Economicon.Core/bin/Debug/net10.0/Economicon.Core.dll` (23,552 bytes, 06:29:01) and the game's
  `src/Game/bin/Release/net10.0/Economicon.Core.dll` is that file (same size, same second); the main
  checkout's copies were not touched (05:06:36 and the day before).

**Looked at** (the helper is a library for tests; no verb reaches it, and `econ` does not load it):
- The built `Economicon.Testing.dll` (Release), read with a metadata reader: it references `System.Runtime`
  alone, its one public type is `Economicon.Testing.Allocation`, and it has no `InternalsVisibleTo`.
- The test host's `Economicon.Testing.Tests.runtimeconfig.json`: `"System.GC.Concurrent": false`.
- `econ info --json` (Release) is as before: `{"engine":"Economicon","contractVersion":0,"assemblies":
  [{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`, exit 0 (goal.md's default: `econ`
  does not list the new assembly).

**Follow-ups noticed** (not tasks):
- `tradegame-game`'s Release gate builds the engine's `Economicon.Core` in Debug (the engine project is not
  in the game's solution, so `-c Release` does not reach it). It was so before this goal; seen in the file
  sizes above.
- `warmUpRuns + measuredRuns` above `int.MaxValue` would wrap; nothing in the repo comes near it.

**Review (T3).** Range `4ddb10d..76bddfa`: PASS, no required finding. The reviewer ran the full gate itself
(`GREEN in 25.1s`) and `tradegame-game`'s against this worktree (`GREEN in 2.5s`, exit 0, that repo's status
empty, still `89dfc51`), and repeated the three reds in the worktree, undoing each: RS0016 for both symbols
with the declared API emptied, IL3050 and IL2057 with the two refused calls put into `Measure`, and
`Failed: 3, Passed: 9` with the measured loop boxing each run's number. Its one finding, marked a follow-up:
the wrap above is worse than "would wrap". With `warmUpRuns: 1, measuredRuns: int.MaxValue` the loop's bound
goes negative, no measured run happens and `Measure` returns 0, the passing answer the check on
`measuredRuns` exists to prevent. The call sites use 100 to 10,000 runs and no *Done when* item reaches it,
so it stays a follow-up; the fix when it matters is a `long` bound or a refusal of counts whose sum does not
fit, with a test. T3 passes.

## 2026-12-06: T4: the helper refuses a host that collects in the background, and a worker that runs fixtures in parallel

Start commit `9bb7432`. Owner's PC (Ryzen 9 9950X3D, Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, runtime
10.0.15, NUnit 5.0.0).

**What changed.**
- `Allocation.Measure` makes T2's two checks after its argument checks and before it runs anything. Each
  throws `InvalidOperationException`; no public member was added, so the declared API files are untouched.
  - *The collector:* unless `GCSettings.LatencyMode` is `Batch`: "Allocation cannot be measured exactly in a
    test host that collects in the background: a background collection adds up to 8 KB that nobody allocated
    to the thread's byte count. Set `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` in the
    test project file, and leave the environment variable DOTNET_gcConcurrent unset or 0 (the collector's
    latency mode is Interactive, not Batch)." The clause on the environment variable is the follow-up from
    T2's review (a host whose project file is already right).
  - *The worker:* when `TestExecutionContext.CurrentContext.TestWorker?.WorkQueue.IsParallelQueue` is true:
    "Allocation cannot be measured exactly where other fixtures may run beside this one: the runtime charges
    memory it shares between threads to whichever thread is calling. Mark the fixture [NonParallelizable]."
- `src/Economicon.Testing` references NUnit (T2's record, A7): approved in `quality/Packages.props`, in every
  test project already. No package was added.
- New test project `tests/Economicon.Testing.BackgroundCollection.Tests` (an added line in `Economicon.slnx`),
  one test, with `<ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>`.
- `tests/Economicon.Testing.Tests` gains a second fixture, `AllocationBesideOtherFixturesTests`, without
  `[NonParallelizable]` on purpose, with two tests.
- The documentation comment of `Measure` states both conditions and what is not checked (below).

### Decision: where a test gets a host that collects in the background (T4, 2026-12-06)
The helper's other tests need a host where background collection is off, and the setting is read once, when
the collector starts (the docs: these settings "are only read by the runtime when the GC is initialized").
**Options:**
- *(a) A second small test project with the setting on.* One project file and one test; it runs in the
  gate like any other project, on all three CI jobs. Measured: the test takes 10 to 25 ms; the fast gate
  went from `GREEN in 3.4s` before the task to 3.5, 3.5 and 3.6 s (three runs), the full gate from 25.1 s
  (T3) to 25.6 s.
- *(b) A child process started with `DOTNET_gcConcurrent=1`.* Measured with T2's prototype
  (`tmp/t2/Void/bin/Debug/net10.0/Void.exe 1 checked`): refused, exit 1, 44 to 54 ms per start (median 45,
  20 starts), so it fits the fast tier. But the child has to be a program that calls the helper, and none
  exists: it needs a new project as well (a console program, not a test), and the test needs the plumbing
  to find the built program, start it and read its output. More parts for the same proof.
- *(c) Set `GCSettings.LatencyMode = Interactive` inside the existing test host.* Not a host that collects in
  the background, only one that says so: it would prove the comparison and nothing about a real host, and
  it changes a process-wide setting under the other fixtures.
- *(d) Run the existing test project a second time with the environment variable set.* That is a change to
  `scripts/check.ps1` and the CI workflow, both the owner's.
**Sources:** the measurements above, and the runs under *Looked at*. Opened in this session:
https://raw.githubusercontent.com/dotnet/docs/main/docs/core/runtime-config/garbage-collector.md
(*Background GC*: `System.GC.Concurrent` in `runtimeconfig.json`, the MSBuild property
`ConcurrentGarbageCollection`, the environment variable `DOTNET_gcConcurrent`; "Default: Use background GC.
This is equivalent to setting the value to `true`.") and
https://raw.githubusercontent.com/dotnet/docs/main/docs/core/runtime-config/index.md ("Starting in .NET 9,
environment variables take precedence over both MSBuild properties and *runtimeconfig.json* settings").
**Chosen:** (a), `tests/Economicon.Testing.BackgroundCollection.Tests`. It is the fewest parts, and the host
is a real test host of the kind an agent would make by forgetting the setting. The project **states** the
setting `true` and does not leave it at the default, for two measured reasons: with it stated, the test
still passes with `DOTNET_gcConcurrent=0` in the environment (4 of 4 runs); left at the default, the same
environment turns the test red ("But was: no exception thrown"). And a shared default set later in
`quality/Economicon.Tests.props` (goal.md, *Out*: the owner's to do) cannot quietly turn this host into the
other kind. Its fixture is `[NonParallelizable]`, so the background collection is the one condition broken.
The docs' precedence sentence and the first of those two measurements do not agree (the environment's 0 did
not win over the project's `true`; T2 saw the environment's 1 win over the project's `false`). Why was not
looked into; the test holds either way the runtime resolves it today.

**Red, then green.**
- `Measure_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing` (new project, the host's
  `runtimeconfig.json` reading `"System.GC.Concurrent": true`), before the check existed: `Expected:
  <System.InvalidOperationException> and property Message containing
  "<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>"  But was:  no exception thrown`. Green
  with the collector check. It also asserts the code ran 0 times (it fails without measuring) and that the
  message names `DOTNET_gcConcurrent`; that second part was added after green and shown to fail with the
  variable's name taken out of the message (`But was: "... leave the environment variable the collector
  switch unset or 0 ..."`), never committed.
- In a host where background collection is off the same call measures and returns: the 12 tests of T3 in
  `Economicon.Testing.Tests` (project setting `false`) pass unchanged with the check in place.
- `Measure_InAFixtureThatRunsBesideOthers_RefusesNamingNonParallelizableAndRunsNothing`: `Expected:
  <System.InvalidOperationException> and property Message containing "[NonParallelizable]"  But was:  no
  exception thrown`. Green with the worker check.
- `Measure_OnAThreadNUnitDidNotStart_RunsTheCode` (the same fixture; the call is made on a pool thread that
  NUnit's context does not flow to) passed when written, so it was shown to fail two ways, neither
  committed: with the context flowing to the thread, the call is refused like the test's own worker
  (`System.InvalidOperationException : Allocation cannot be measured exactly while other fixtures run beside
  this one ...`), which shows the thread really has no worker; and with the helper refusing whenever the
  queue is not known to be non-parallel (`!= false`), `Failed: 1, Passed: 13`.

**The runtime's shared table (acceptance 3): a check, with one gap that is a rule.** The check is built and
tested as above. It cannot cover code NUnit did not start (a thread the test made, another test framework,
`NUnit.NumberOfTestWorkers=0`): there is no worker to ask, and nothing else a thread can read says whether
other threads are making generic calls beside it (T2: the table's size is private to the runtime, and its
growth is usually charged to another thread). There the helper measures without the check, and the
documentation comment says so: "Code that NUnit did not start is not checked for the second: keep other
threads from running beside it yourself." With zero workers NUnit runs everything on one thread, so nothing
runs beside the test anyway.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full` at `eb760d9`, clean tree: `build 1.1s`, `tests (all) 23.9s`,
  `guard scan 0.5s`, `GREEN in 25.6s`. The fast gate: `build 1.1s`, `tests (fast) 1.9s`, `guard scan 0.5s`,
  `GREEN in 3.5s`.
- 40 runs in a row of each of the two projects (Debug, `dotnet test <project> --no-build`): 40 x `Passed: 14`
  and 40 x `Passed: 1`, no failure. Release: `Passed: 14` and `Passed: 1`.
- CI on `eb760d9`: https://github.com/tgg12321/economicon/actions/runs/47650574355, `check (windows-latest)`,
  `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all `success`. This is the first time
  both checks ran on macOS, which T2 left unproven: there the latency mode is not `Batch` in the background
  host and is `Batch` in the others (the tests passing say that much; the value itself was not printed), and
  NUnit's worker reads the same way.

**Looked at** (the helper is a library for tests; no verb reaches it):
- `Economicon.Testing.Tests` (project setting `false`) run with `DOTNET_gcConcurrent=1`: `Failed: 9, Passed:
  5`. The nine are every test that reaches the checks, each with the collector's message naming the setting
  and the variable; the five that pass are the argument tests, which throw before the checks. So the
  message's second clause is the one that helps in that host.
- The same project with `DOTNET_gcConcurrent=0`: `Passed: 14`.
- The built `Economicon.Testing.dll` (Release) references `System.Runtime` and `nunit.framework 5.0.0.0`
  and nothing else. `PublicAPI.Unshipped.txt` is as T3 left it (`git diff 9bb7432..HEAD` shows no API file).
- `econ info --json` (Release) is unchanged: `Economicon.Core` and `econ`, exit 0.

**A mistake caught on the way:** after the mutation runs I first ran the 40 repeats with `--no-build` on
binaries still built from a mutation, and got 80 failures that meant nothing. Rebuilt, then ran everything
above again; the numbers here are all from the committed code.

**Follow-ups noticed** (not tasks):
- CI on the docs-only commit `76bddfa` (T3) failed on `check (windows-latest)`, in an M0 test this goal does
  not touch: `Run_OfABuildThatOutlivesItsTimeout_ThrowsAndLeavesNoBuildProcessRunning: System.IO.IOException:
  The process cannot access the file '...\tmp\quality-tests\4ce0...' because it is being used by another
  process`, at `ScratchFolder.Dispose()` (`tests/Economicon.Quality.Tests/ScratchFolder.cs:31`). The next
  three runs were green. Not an allocation test; T20's CI proof may meet it again.
- With both checks in the helper, the three `TestHostTests` assert what the helper now enforces at every
  call (removing a test is the owner's; said in T2 as well).
- Why `DOTNET_gcConcurrent=0` does not win over `"System.GC.Concurrent": true` in `runtimeconfig.json`,
  against the docs' sentence, was not looked into.

**Review (T4).** Range `9bb7432..cba801d`: PASS, no required finding. The reviewer ran the full gate itself
(`build 1.6s`, `tests (all) 23.7s`, `guard scan 0.5s`, `GREEN in 25.8s`) and repeated the reds by mutation,
undoing each: the collector's condition made never true, 1 of 1 red in the new project; the worker's
condition as `== false`, 8 of 14 red (the refusal test among them, the no-worker test green); as `!= false`,
the no-worker test alone red. It reproduced both reasons for stating the setting `true` (removed: green
alone, red under `DOTNET_gcConcurrent=0`; stated: green under it), the `Failed: 9, Passed: 5` under
`DOTNET_gcConcurrent=1`, 12 and 5 clean runs of the two projects, and the CI run's four jobs. Its two nits
are fixed after the review: the macOS sentence above claimed a value CI never printed, and the worker's
message and the documentation comment said other fixtures *run* beside the test where the fact read is that
they *may* (the fixture is on the parallel queue). T4 passes.
**Follow-ups from the review** (not tasks):
- The collector check refuses every mode but `Batch`, so a host that set `SustainedLowLatency` or
  `LowLatency`, or is in a no-GC region, would be told to change `ConcurrentGarbageCollection`, which is not
  its remedy. Nothing in the repo sets a mode; refusing is still right (T2: `SustainedLowLatency` reads
  wrong) and the message prints the mode it found.
- `Economicon.Testing` gained a package reference after T3 proved `../tradegame-game` builds against this
  worktree. The game does not reference the assembly; T20 runs that gate again.

## 2026-12-06: T5: the five M0 allocation tests take their byte count from the helper

Start commit `c2e129c`. Owner's PC (Ryzen 9 9950X3D, Windows 11 Pro 10.0.26200, .NET SDK 10.0.404).

**What changed** (`adb7bcd`; only files under `tests/`, no owner file, nothing under `src/`).
- `ProfilerTests.OpenZone_AfterWarmUp_AllocatesNothingPerZone`,
  `MetricSamplerTests.AddRecordAndSample_AfterWarmUp_AllocateNothing`,
  `JsonLinesLogTests.Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall`,
  `JsonLinesLogTests.Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall` and
  `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing` call `Allocation.Measure` with the warm-up and measured
  counts they had (1,000 + 10,000; 100 + 1,000; 1,000 + 10,000 twice; 100 + 100). Each keeps its name, its
  `Assert.That(allocated, Is.Zero)` and every other assertion, unchanged: `git diff c2e129c..adb7bcd -- tests`
  holds no line with `[Test`, `Assert.` or a public method.
- `Economicon.Core.Tests` and `Economicon.Cli.Tests` reference `src/Economicon.Testing` (one added line
  each). Both keep `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>`, their `TestHostTests`
  and `[NonParallelizable]` on the four fixtures.
- The comment in the three `TestHostTests.cs` files says "the calling thread's byte count" where it named the
  counter; no test in them changed. `git grep -n GetAllocatedBytes -- tests` prints nothing (exit 1).

**A departure from T2's written-out calls** (*The five call sites, with the chosen call*). T2 kept the
private loop helpers and called them with a count of 1. A loop that only ever runs once is a leftover, so
the loops went instead: `CloseANestedZonePair(profiler)`, `RecordAndSampleATick(sampler, widgets, stock,
tick)`, `WriteWidgetsBuilt(logger)` with no count, and `LogMessages.MarketCleared(logger)` called directly
(`LogMarketCleared` deleted). `DiagLoadTests.RunTicks` is deleted as T2 foresaw. What one measured run does
is what one turn of the old loop did, so every total the tests assert still holds (22,000 zones; last
sample 1,099; 11,000 lines twice; 200 ticks). The call to `Measure` is as T2 chose it.

**Each of the five can still fail** (acceptance 3). `GC.KeepAlive(new byte[8]);` (32 B) put by hand into
`Profiler.Close`, `MetricSampler.Sample` and `JsonLinesLog.EndLine`, Debug build, the five run by filter:
`Failed: 4, Passed: 0` and `Failed: 1, Passed: 0`, each `Expected: 0  But was:`
- `OpenZone_AfterWarmUp_AllocatesNothingPerZone`: 640000 (20,000 zones x 32 B)
- `AddRecordAndSample_AfterWarmUp_AllocateNothing`: 32000 (1,000 samples x 32 B)
- `Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall`: 320000 (10,000 lines x 32 B)
- `Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall`: 320000
- `RunTick_AfterWarmUp_AllocatesNothing`: 3523200 (100 ticks x (1,000 zones + 1 sample + 100 lines) x 32 B)

The same five numbers M0's reviewer saw (`work/m0-diagnostics/progress.md`, *T16*). Reverted with `git
checkout -- src/Economicon.Core/Profiler.cs src/Economicon.Core/MetricSampler.cs
src/Economicon.Core/JsonLinesLog.cs`, `git status --short` empty, never committed.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full` at `adb7bcd`, clean tree, after the revert: `build 1.6s`,
  `tests (all) 23.8s`, `guard scan 0.6s`, `GREEN in 26.0s` (T4: 25.6 s). The fast gate: `build 1.4s`,
  `tests (fast) 2.0s`, `guard scan 0.6s`, `GREEN in 4.0s`. The guard scan reports no test removed or renamed.
- The five by filter (Debug): `Passed: 4` in `Economicon.Core.Tests` (33 ms), `Passed: 1` in
  `Economicon.Cli.Tests` (45 ms).
- 30 runs in a row of each of the two projects' fast tier (Debug, `dotnet test <project> --no-build --filter
  "TestCategory!=Slow"`): 60 of 60 passed.

**Looked at** (a change to tests; no verb or state is added): the five tests' own red output above, the
grep, and the diff for any changed test or assertion line.

**Review (T5).** Range `c2e129c..adb7bcd`: PASS, no required finding. The reviewer ran the full gate itself
(`GREEN in 25.3s`) and the fast gate (`GREEN in 3.7s`), repeated the mutation and got the same five counts,
undoing it, checked each test's totals against the helper's run numbers, and ran the gate's fast test
command 10 times in a row, 10 of 10 passed. It judged the removed one-iteration loops the better call. Its
one nit, left as a follow-up: the reworded `TestHostTests` comment says the allocation tests read the byte
count, which the helper now does for them (in `Economicon.Benchmarks.Tests` the old program still reads it
itself, so the sentence is exact there). T5 passes.

**Follow-ups noticed** (not tasks): the three `TestHostTests` and the comment on each `[NonParallelizable]`
fixture say what the helper now enforces at every call (said in T2 and T4; removing a test is the owner's).

## 2026-12-06: T6: a test of TestMod's code uses the helper through `Economicon.Testing`'s public API alone

Start commit `d6c390a`. Owner's PC (Ryzen 9 9950X3D, Windows 11 Pro 10.0.26200, .NET SDK 10.0.404).

**What changed** (`7c2f73f`, `d00982f`; one new file, `tests/Economicon.Cli.Tests/WorkshopTests.cs`; nothing
under `src/` or `testmods/`, no owner file, no project file).
- `WorkshopTests.RunTick_AfterWarmUp_AllocatesNothing` runs `TestMod.Workshop.RunTick` through
  `Allocation.Measure` (100 warm-up ticks, 1,000 measured) and asserts exactly 0 bytes. It also asserts what
  the 1,100 runs did, so a helper that ran nothing could not pass: 1,100 zones closed, 1,100 log lines, and
  605,550 widgets in the one sample taken afterwards (tick n builds n + 1). `Workshop.RunTick` allocates
  nothing as it is: no change to the mod.
- `WorkshopTests.EconomiconTesting_ShowsNoAssemblyItsInternals` asserts the `Economicon.Testing` assembly
  carries no `InternalsVisibleTo`, so every caller reaches the one declared member (`Allocation.Measure`).
- `testmods/TestMod` gained no reference: `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` and
  `TestMod_DeclaresAReferenceToEconomiconCoreAlone` are unchanged and pass (`TestModTests.cs` is byte for
  byte as at `d6c390a`).

### Decision: which test project holds the mod's allocation test (T6, 2026-12-06)
**Options:**
- (a) `Economicon.Cli.Tests`, in a fixture of its own (`WorkshopTests`, `[NonParallelizable]`). The project
  already references `TestMod` and `Economicon.Testing` (T5), sets
  `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` and holds the mod's other tests
  (`TestModTests`). The reference a mod's test project would write is the same plain `ProjectReference`.
  Cost: one file.
- (b) A test project of TestMod's own (`tests/TestMod.Tests`), referencing TestMod, `Economicon.Core` and
  `Economicon.Testing` only. It would show at compile time that the test needs no `Economicon.Cli`. Cost: a
  new project file under the guard scan, a line in `Economicon.slnx`, its own collector setting, and one more
  test host in every gate run, for one test.
- (c) The test inside `TestModTests`: that fixture runs beside others, so the helper would refuse it (T4), and
  marking the whole fixture `[NonParallelizable]` would take six tests out of the parallel run for one.
**Sources:** the repo itself, read in this session. `git grep InternalsVisibleTo` finds the attribute nowhere
in a project, props or source file (only the two tests that assert its absence), so no test project reaches
any engine assembly's internals, and (b) would prove nothing (a) does not about the *public API alone*.
`Economicon.Testing.Tests` already builds against the helper with no reference to `Economicon.Cli`
(`tests/Economicon.Testing.Tests/Economicon.Testing.Tests.csproj`), and the helper's use from another repo
is the *Gates* item (`../tradegame-game`, T3 and T20).
**Chosen:** (a). What the *Done when* item needs proven is that code outside the engine reaches the helper by
its declared API with no friend assembly; (a) proves that with one file. The reviewer judged the same.

**Each of the two can fail** (acceptance 1 and 2), Debug build, run by filter on the final code, both changes
made by hand together and reverted with `git checkout -- testmods/TestMod/Workshop.cs
src/Economicon.Testing/Allocation.cs`, never committed:
- `GC.KeepAlive(new byte[8]);` (32 B) in `Workshop.RunTick`: `Failed RunTick_AfterWarmUp_AllocatesNothing`,
  `Expected: 0  But was:  32000` (1,000 measured ticks x 32 B).
- `[assembly: InternalsVisibleTo("TestMod")]` in `Allocation.cs`: `Failed
  EconomiconTesting_ShowsNoAssemblyItsInternals`, `Expected: <empty>  But was:  <
  <System.Runtime.CompilerServices.InternalsVisibleToAttribute> >`.
Both tests passed the first time they ran (the behaviour existed); the red above is the proof they can fail.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on the final code: `build 1.1s`, `tests (all) 23.6s`,
  `guard scan 0.6s`, `GREEN in 25.3s` (T5: 26.0 s). At `7c2f73f`: `GREEN in 26.1s`. The fast gate: `build
  1.2s`, `tests (fast) 2.0s`, `guard scan 0.7s`, `GREEN in 3.9s`.
- `WorkshopTests` and `TestModTests` by filter (Debug): `Passed: 8`, 104 ms.
- 30 runs in a row of `Economicon.Cli.Tests`' fast tier (Debug, `dotnet test tests/Economicon.Cli.Tests
  --no-build --filter "TestCategory!=Slow"`), at `7c2f73f`: 30 of 30 passed.

**Looked at** (two tests; no verb, state or output is added, so there is nothing new to see through `econ`):
the two tests' red output above, the totals the test reads back from the profiler, the log stream and the
sampler, and `git diff --stat d6c390a..HEAD` (one file, 57 lines added).

**Review (T6).** Range `d6c390a..7c2f73f`: PASS. The reviewer ran the full gate itself (`GREEN in 25.4s`),
repeated both mutations (32,000 B; a friend added for `Economicon.Cli.Tests`) and undid them, and ran the two
fixtures 8 times in a row, 8 of 8. Its one required finding was this entry (the decision record and the red
output were not written yet). Its three nits are taken in `d00982f`: the comment copied from `DiagLoadTests`
now says what this test arranges (and the sampler's ring is 1, since one sample is taken), the tick counts
carry their reason, and the no-friends test moved from `TestModTests` into `WorkshopTests`, the fixture about
the mod using the helper. The mutations and the full gate were repeated on that code (above). T6 passes.

## 2026-12-06: T7 (spike): how a scenario is timed, and whether scenarios in one process measure the same

No code changed; the prototype is throwaway under git-ignored `tmp/t7/` (A3). Start commit `0b88fdc`.
Owner's PC: Ryzen 9 9950X3D (16 cores, 32 logical), Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, runtime
10.0.15.

**What was run.** `tmp/t7/Proto`: a Release console program built against a copy of the Release engine DLLs
(`tmp/t7/bin/`, built from `0b88fdc`; the old benchmark program is in the same folder), with the runtime
settings of `econ` (its `runtimeconfig.json` equals the old program's, compared). It takes a clock and a list
of scenarios and runs them one after another in its process: each scenario is made new (its own profiler,
sampler and log), run for 100 warm-up ticks and then 10,000 measured ticks through a delegate, and reported
as one line. Scenarios: `diag` (the old program's load: `DiagLoad.RunTick`, rings of 4,096, lines to
`Stream.Null`), `diagalt` (the same tick on another stream type and rings of 1,024), `workshop`
(`TestMod.Workshop.RunTick`), `compute` (no engine code: 1,000 dependent reads and writes scattered over
32 MB per tick, about 70 µs) and `empty` (nothing, 1,000,000 ticks). `tmp/t7/run.ps1` runs every mode once
per round, a new process each, with the old program first; `analyze.py` prints the ranges. Data:
`tmp/t7/data/r1.txt` (25 rounds, 07:24:59 to 07:30:06), `r2.txt` (the smaller sets), `aot.txt`,
`aot-debug.txt` (the container).

During the 25 rounds nothing else was started. As in T1 that is not an idle PC: the processes that lived
through the set used 3.1 % of the machine (`javaw` 0.6 of a processor; Steam's web helpers, Chrome, Discord,
Scapewatch and two Claude sessions open). T1's quiet range for the old program, to judge a difference
against: median 54.4 to 57.8 µs, 99th percentile 136.4 to 155.5 µs, maximum 449.7 to 815.0 µs.

**`diag-load`, 25 runs of each, a new process per run** (µs, lowest to highest; all 525 passes of the
prototype and the old program's 25 runs allocated 0 B on the tick's thread):

| what ran in the process | median | 99th percentile | maximum | slow start ends at tick |
|---|---|---|---|---|
| the old benchmark program | 54.6 to 55.2 | 135.6 to 141.9 | 464.9 to 782.7 | |
| `diag` alone | 54.6 to 56.6 | 137.8 to 143.0 | 469.8 to 740.2 | 2,552 to 2,768 |
| `compute`, then `diag` | 54.5 to 55.7 | 138.9 to 145.4 | 300.6 to 512.6 | 2,750 to 2,920 |
| `workshop`, then `diag` | 54.5 to 56.2 | 137.0 to 142.9 | 506.1 to 845.1 | 2,420 to 2,665 |
| `diagalt`, then `diag` | 54.5 to 56.4 | 56.9 to 63.8 | 77.4 to 219.0 | none |
| `diag` twice: the first | 54.6 to 55.9 | 136.5 to 142.7 | 452.1 to 721.1 | 2,543 to 2,726 |
| `diag` twice: the second | 54.5 to 55.4 | 57.0 to 64.8 | 77.8 to 671.4 | none |
| `diag` five times: the first | 54.6 to 57.2 | 137.0 to 152.4 | 464.0 to 694.2 | 2,527 to 2,737 |
| `diag` five times: the second to the fifth | 54.3 to 56.5 | 56.9 to 64.8 | 76.9 to 584.8 | none |

"Slow start ends" is the first tick from which 50 in a row keep under 1.5 medians. In ten further runs of
`compute`, `diag`, `diag` the first `diag` read 54.5 to 55.2 / 139.7 to 141.3 / 326.4 to 487.2 and the
second 54.4 to 54.8 / 57.0 to 57.5 / 85.3 to 208.0.

- **The median does not care what ran before**: every row's median is within 0.1 µs of T1's quiet range.
- **The 99th percentile and the maximum depend on whether the scenario's code has already run in the
  process.** Cold, the 99th percentile is 137 to 152 µs; once the same code has run (the scenario itself, or
  another scenario built from the same methods), it is 57 to 65 µs, 59 % lower, and the maximum falls from
  450 to 850 µs to mostly under 220 µs. A scenario that shares no code with it (`compute`) or little
  (`workshop`: 10,100 ticks of 0.4 µs) leaves it cold: after `compute` the slow start is about 7 % longer
  and the maximum lower (300.6 to 512.6 µs, below most of T1's quiet range; the cause was not looked for).
- **It goes both ways.** `workshop` alone: 363.5 to 389.4 ns a tick (mean; 25 runs). After `diag`: 141.0 to
  146.8 ns, 61 % lower.

**The cause is the JIT's tiers, not the load** (as M0 found for its spikes,
`work/m0-diagnostics/progress.md`, *T2*). A cold `diag` pass is three kinds of tick: the first 1,000 have a
median of 101.9 to 104.8 µs, 933 to 986 of the ticks after them take more than twice the pass's median
(a warm pass has 0 to 11 such ticks), and from tick 2,552 to 2,768 on they take 55 µs. So about a quarter of the measured ticks run in code the JIT has not
finished, and the 90th percentile (104.4 to 110.4 µs) and the 99th are the speed of that code. Ten runs
each, `diag` alone:
- `DOTNET_TieredCompilation=0`: no slow start; 57.5 to 57.9 / 60.1 to 63.9 / 89.4 to 148.7 µs.
- `DOTNET_TieredPGO=0`: the slow start ends at tick 1,593 to 1,731; 57.5 to 58.2 / 102.4 to 106.7 / 467.5 to
  678.6 µs.
- NativeAOT (no JIT; Linux container on this PC, five runs of `diag` twice): the first pass 48.8 to 49.3 /
  61.5 to 75.0 µs, the second 48.8 to 49.1 / 61.9 to 75.3 µs: the same. `workshop` 132.6 ns alone, 124.5 ns
  after `diag`. The regular build in the same container shows the Windows pattern (first 49.8 to 52.0 /
  123.3 to 125.6, second 49.8 to 50.7 / 62.2 to 63.3 µs).
- An unmeasured pass first does not settle a short scenario: `workshop` three times in a row (ten runs) reads
  363.9 to 372.8, 354.8 to 371.7 and 363.9 to 371.2 ns; after `diag` it reads 140.6 to 146.3 and again 142.4
  to 145.9 ns. Three passes last 11 ms, and the runtime waits for a quiet 100 ms before it compiles a method
  again (source below).
- Pinned to one logical processor (2, 4, 18 or 20; three runs each) the whole pass stays slow: median 101.9
  to 103.8 µs, 99th percentile 105.0 to 106.7 µs. The design says the second compile runs on a background
  thread; pinned, it seems never to get the processor (inferred, not verified).

**Two ways to read the time, and a third** (25 runs each, `diag` alone, µs):

| clock | median | 99th percentile | maximum | empty tick, mean over 1,000,000 |
|---|---|---|---|---|
| `Stopwatch.GetTimestamp()` read by the harness, before and after the tick | 54.6 to 57.2 | 137.0 to 143.7 | 473.0 to 820.5 | 16.9 to 17.8 ns |
| the `TimeProvider` handed in (`TimeProvider.System`), before and after the tick | 54.6 to 56.6 | 137.8 to 143.0 | 469.8 to 740.2 | 17.8 to 18.0 ns |
| the `TimeProvider`, one read per tick boundary | 54.5 to 55.6 | 137.6 to 144.1 | 445.0 to 695.6 | not run |

The three cannot be told apart. The two reads cost about 17 ns, 0.03 % of a 55 µs tick, and the virtual
call through the provider under 1 ns of that.

**The prototype beside the old benchmark program**, back to back in 25 pairs (the old program, then `diag`
alone with the provider; medians in µs, difference of the prototype from the old program):

```
54.7 54.6 -0.2   55.0 54.6 -0.7   54.8 55.1 +0.5   54.7 54.7 +0.0   54.8 54.8 +0.0   54.9 55.2 +0.5
54.8 55.0 +0.4   54.6 55.3 +1.3   54.8 55.5 +1.3   54.8 55.0 +0.4   54.8 55.0 +0.4   54.8 55.2 +0.7
55.1 55.0 -0.2   55.2 55.0 -0.4   54.7 56.6 +3.5   54.9 55.0 +0.2   54.7 55.2 +0.9   55.1 54.9 -0.4
55.2 55.3 +0.2   54.9 55.2 +0.5   54.7 54.9 +0.4   54.7 55.0 +0.5   54.9 55.0 +0.2   54.8 54.7 -0.2
55.1 55.0 -0.2
```

The largest difference is 3.5 %, and 24 of 25 are within 1.3 %: inside the 10 % goal.md allows. The 99th
percentile and the maximum agree too (table above). T19 repeats this with the verb itself.

**How the program is started changes the numbers by 11 %.** Found while testing whether the program can
start itself. Six runs each, `diag` alone, µs (the first four rows in one sitting, the last two in another):

| started as | median | 99th percentile |
|---|---|---|
| `Proto.exe` (the SDK's default host) | 55.0 to 55.4 | 137.6 to 142.1 |
| `dotnet Proto.dll` | 49.3 to 49.7 | 118.8 to 121.3 |
| the old program, `Economicon.Benchmarks.exe` | 54.8 to 55.3 | 138.8 to 141.6 |
| the old program, `dotnet Economicon.Benchmarks.dll` | 48.8 to 49.3 | 117.6 to 121.4 |
| `Proto.exe` built with `-p:CETCompat=false --no-incremental` | 48.9 to 49.7 | 116.2 to 121.8 |
| `Proto.exe` built again without that property, straight after | 54.9 to 55.6 | 137.5 to 141.4 |

Same runtime folder in both (`C:\Program Files\dotnet\shared\Microsoft.NETCore.App\10.0.15`), same
processors (18 or 22 at the end of every run), and the gap stays when both are pinned to one processor
(101.9 to 103.8 against 88.4 to 89.4 µs). The cause is the executable, as the last two rows show: since
.NET 9 the host the SDK writes is marked compatible with hardware shadow stacks (.NET 9 breaking change,
https://learn.microsoft.com/en-us/dotnet/core/compatibility/interop/9.0/cet-support, opened this session:
"`apphost` and `singlefilehost` are now marked as Intel CET—compatible", "You can opt out of CET by adding
`<CETCompat>false</CETCompat>` to your app's project file"). The page names no cost and does not mention
`dotnet.exe`; measured here the cost is 11 % of a tick, and `dotnet.exe` behaves as a host without the
mark. (An incremental build keeps the host it had: a first `CETCompat=false` build without
`--no-incremental` still read 54.9 to 55.3 µs.) `dotnet run` starts the executable (the prototype under
`dotnet run` reported its process as `Proto.exe`), so goal.md's own command, and every number M0 and T1
recorded, are with shadow stacks on. A baseline recorded through `dotnet econ.dll` would fail every run
through `econ.exe` on the median (11 to 12 % over). See A10.

### Decision: how scenarios are kept apart (T7, 2026-12-06)
**Options:**
- (a) *A process per scenario, started by the verb.* Every scenario is measured cold, whatever else is in
  the suite: `diag-load` reads what "alone" reads above. A program can start itself: three children of
  `Proto.exe` read 54.9 to 55.3 / 139.0 to 139.7 µs; started as `dotnet Proto.dll` it must pass its own DLL
  as the first argument (`Environment.ProcessPath` is `dotnet.exe`); the NativeAOT binary started two
  children, exit code 0, 48.8 / 60.9 and 48.8 / 74.2 µs. But a child cannot be handed what the parent was
  handed in-process. Until the mod loader (M6) that is every mod's scenario, and it is every test of the
  verb: a test hands in a fake clock, a machine of its own and scenarios that are objects in the test's
  memory (A4), and the test host is not `econ`. So (a) needs a second, in-process way to run a scenario
  beside it. The engine's scenarios would then be measured cold and a mod's warm (`workshop`: 364 to 389 ns
  against 141 to 147 ns), which is not "run, reported and compared exactly like `diag-load`" (goal.md,
  *Moddability*), and the tests would cover only the path the real program does not take.
- (b) *One process, every scenario in a fixed order*, each made new, with its own warm-up and its measured
  ticks, nothing between them. One code path for the engine's scenarios, a mod's and the tests; it runs
  unchanged under NativeAOT. The first scenario is measured as if alone. A later one is measured in a
  process where code it shares with the earlier ones is already compiled: its median is unchanged, its 99th
  percentile and maximum may be up to 59 % lower than cold (table above). That is repeatable as long as the
  same scenarios run before it.
- (c) *One process, each scenario warmed up apart*: an unmeasured pass of the scenario before its measured
  one, so every scenario is measured warm whatever ran before. For `diag-load` that holds (the second `diag`
  reads 57 to 65 µs after anything). It does not hold for a short scenario (`workshop` above: three passes
  and still cold), it doubles the run, and it changes what `diag-load`'s numbers are: goal.md keeps its M0
  definition, which M0 measured in a cold process after 100 warm-up ticks (`work/m0-diagnostics/progress.md`:
  "the scenario as goal.md states it (a cold process, 100 warm-up ticks)";
  `benchmarks/Economicon.Benchmarks/Program.cs`: "a new process"). A 99th percentile of 58 µs in place of
  140 µs is a different measurement. Changing it is the owner's (A9).
**Sources:** the experiments above. Opened this session: BenchmarkDotNet, *Toolchains*
(https://benchmarkdotnet.org/articles/configs/toolchains.html): "To achieve process-level isolation,
BenchmarkDotNet generates, builds and executes a new console app per every benchmark"; its in-process
toolchain "can be useful if want to run the benchmarks very fast or if you want to run them for framework
which we don't support". JMH, sample 12
(https://github.com/openjdk/jmh/blob/master/jmh-samples/src/main/java/org/openjdk/jmh/samples/JMHSample_12_Forking.java):
"JVMs are notoriously good at profile-guided optimizations", "different tests can mix their profiles
together", "Forking (running in a separate process) each test can help to evade this issue". The runtime's
tiered compilation design (https://github.com/dotnet/runtime/blob/main/docs/design/features/tiered-compilation.md,
written for .NET Core 2.1): a method "needs to be called at least 30 times", "At startup a timer is
initiated with a 100ms timeout", "If any Tier0 jitting occurs while the timer is running then it is reset",
and the new code is "compiled on a background thread". Runtime configuration, *Compilation*
(https://learn.microsoft.com/en-us/dotnet/core/runtime-config/compilation): tiered PGO uses "additional
instrumentation that's put in place during tier 0". Native AOT
(https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/): "Native AOT apps don't use a
just-in-time (JIT) compiler when the application runs"; the page lists no limit on starting a process.
Both prior tools isolate by process for the reason measured here; both can, because their benchmarks are
found by name in a build, not handed over in memory.
**Chosen:** (b). It is the only option with one path for the engine, a mod and the tests, which the goal
asks for, and it keeps `diag-load` exactly as M0 measured it, since `diag-load` is the first scenario of its
suite (T14) and every `econ bench` is a new process. What it costs is written down as rules for the tasks
that build it:
1. A suite's scenarios run in a fixed order: the engine's in the order the suite lists them, then the ones
   handed in, in the order they were handed in. Each is made new for its pass (T9, T13).
2. One `econ bench` is one pass over the suite in one process. The verb never runs a scenario a second time
   in its process: a second pass measures something else (99th percentile 57 to 65 µs against 137 to 152).
3. So the five runs of a baseline (T1) are five processes, not five repeats in one. Replayed over the 25
   five-pass runs, a baseline taken as the median of five repeats in one process has a 99th percentile of
   57.0 to 63.7 µs, and the 25 plain runs (137.8 to 143.0 µs) are 116 to 151 % over it: every one fails the
   25 % rule. T17 chooses how the verb gets five processes (it can start itself, measured above; a child
   does not have a scenario that was handed in, so a test's recording cannot go that way).
4. A baseline belongs to a scenario at its place in its suite. A new scenario goes at the end of its suite.
   Moving or removing a scenario that runs before others can raise their 99th percentile and maximum to the
   cold values, which reads as a regression; that needs the entries re-recorded, which is the owner's (A8).
(a) becomes possible when a child process can load a mod itself (M6); the numbers here are the case for
looking at it again then.

### Decision: how a tick is timed and the numbers taken (T7, 2026-12-06)
**Options, the clock:** (a) `Stopwatch.GetTimestamp()` read by the verb; (b) the `TimeProvider` the host
hands in, read before and after each tick; (c) the `TimeProvider`, read once per tick boundary, each tick
running from the read before it to the read after it. Measured above: no difference between them.
**Options, where the times are kept:** (d) one `long[]` with a slot per measured tick, made before the
warm-up, holding the difference of the two timestamps; (e) a `TimeSpan[]` filled through
`GetElapsedTime`, as the old program does; (f) a fixed histogram.
**Options, the percentile:** (g) nearest rank, the old program's rule: the k-th smallest tick time, k = the
count times the percent over 100, rounded up; (h) interpolation between the two nearest ranks.
**Sources:** the experiments above; the prototype's array is (d), and all 525 of its passes in the 25 rounds
read 0 B over the measured ticks. Opened this session: `TimeProvider.cs`
(https://github.com/dotnet/runtime/blob/main/src/libraries/Common/src/System/TimeProvider.cs):
`public virtual long GetTimestamp() => Stopwatch.GetTimestamp();`,
`public virtual long TimestampFrequency => Stopwatch.Frequency;`, and `GetElapsedTime` returns
`new TimeSpan((long)((endingTimestamp - startingTimestamp) * ((double)TimeSpan.TicksPerSecond / timestampFrequency)))`,
through a `double`. Windows, *Acquiring high-resolution time stamps*
(https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps): "the
System.Diagnostics.Stopwatch class uses QPC as its precise time basis"; "QPC does not go backward"; "the
performance counter results are consistent across all processors"; its cost "ranges from 10s of CPU cycles
to several hundred CPU cycles". `Stopwatch.Frequency` on this PC is 10,000,000: the clock steps 100 ns.
Wikipedia, *Percentile* (https://en.wikipedia.org/wiki/Percentile), nearest rank: "the smallest value in
the list such that at least P percent of the data is less than or equal to that value", and it "will always
be a member of the original ordered list". HdrHistogram (https://github.com/HdrHistogram/HdrHistogram): "A
Histogram's memory footprint is constant, with no allocation operations involved in recording data values",
but "Value precision is expressed as the number of significant digits".
**Chosen:**
- **The clock is the `TimeProvider` the host hands in, read just before and just after each tick** (b).
  `Program.Run` already takes one and the profiler already works that way; `Economicon.Core` still reads no
  clock; a fake clock makes every tick's time exact on any machine (A4), which (a) cannot. It costs nothing
  measurable. Two reads and not one (c): the time is then the tick's alone, the same thing the old program
  times, so the two harnesses can be compared (T19), and what the loop does between two ticks is never
  counted as a tick.
- **The times are kept as (d)**: an array of timestamp differences, one slot per measured tick, made before
  the warm-up, so nothing is allocated between the two byte-counter reads; the bytes are
  `GC.GetAllocatedBytesForCurrentThread()` read before the first measured tick and after the last, as the
  old program does (`econ` does not load `Economicon.Testing`; T2 chose the same counter for the helper).
  The array is sorted and the numbers taken after the second read. Not (e): the conversion goes through a
  `double`, exact at this PC's frequency and not at every other; keep the clock's own integer units and
  convert the reported numbers once, in integer arithmetic (T9, T12). Not (f): T9 and T12 need the exact
  median and an exact "just over the limit", and a histogram gives a number of digits.
- **The percentile is nearest rank** (g): always a time some tick really took, integers only, and the old
  program's rule, so its numbers and M0's compare like for like. For 10,000 ticks the median is the 5,000th
  smallest and the 99th percentile the 9,900th.

### Decision: what the verb does in a build that is not optimised, and how it can tell (T7, 2026-12-06)
**Options, how it can tell:**
- (a) A constant compiled into `econ` (`#if DEBUG`). It says how `econ` was compiled, not the code the tick
  runs: with a Release program and a Debug `Economicon.Core` (the mix M0 saw in `tradegame-game`,
  `work/m0-diagnostics/summary.md`, *Follow-ups*) it says "optimised" while `diag` reads 110.5 to 114.9 µs.
  And a constant cannot be handed in: in the fast gate's Debug build no test could reach exit code 0 or 1.
- (b) `DebuggableAttribute.IsJITOptimizerDisabled`, read from each assembly whose code the ticks run.
  Measured (`Proto optcheck`): all four assemblies Debug: `True` on each, `diag` 118.6 to 120.2 / 150.6 to
  153.0 µs (and no slow start); Release program with a Debug
  `Economicon.Core`: `True` on Core alone, 110.5 to 114.9 µs; all Release: `False` on each. Under NativeAOT
  the attribute is absent from every assembly, whatever the configuration.
- (c) `AssemblyConfigurationAttribute` (the configuration's name; it survives NativeAOT). It is a name, not
  a fact: a Release NativeAOT publish of Debug-compiled engine DLLs runs at 49.9 to 50.1 µs, as fast as the
  all-Release publish, because the publish compiles them again, while the name on those DLLs is the one
  they were compiled under (read as "Debug" in the `-c Debug` publish of the same DLLs and "Release" in the
  all-Release one, `aot-debug.txt`; not printed in the mixed run itself); and a configuration with another
  name says nothing.
**Options, what it does and how the tests for exit codes 0 and 1 run in a Debug build:**
- (d) goal.md's default (say so, measure nothing, exit 2), with the fact read where the real program
  starts and handed to the in-process entry, beside the clock, the machine and the baseline file's place
  (A4). `Main` hands in the real reading; the verb's tests hand in their own: "optimised" for the tests of
  exit codes 0 and 1, which judge no real time (fake clock) and so run the same in the fast gate's Debug
  build and the full gate's Release build; "not optimised" for the test of exit code 2. The reader itself
  gets a test that reads a real assembly, in both gates' configurations. Nothing in production code asks
  whether a test is running.
- (e) An argument that lets the verb measure anyway. Its only caller would be the tests, and it would let
  anyone record a Debug baseline.
- (f) Measure anyway and mark the report. Against a Release baseline a Debug run is 115 to 120 % over on
  the median, so it would exit 1 and name a regression that is not one.
- (g) Run the tests for 0 and 1 only in Release. The fast gate would then not cover the verb at all.
**Sources:** the experiments above (`tmp/t7/data/aot.txt`, `aot-debug.txt` for the container). Opened this
session: BenchmarkDotNet's `JitOptimizationsValidator.cs` and `AssemblyExtensions.cs`
(https://github.com/dotnet/BenchmarkDotNet/blob/master/src/BenchmarkDotNet/Validators/JitOptimizationsValidator.cs,
https://github.com/dotnet/BenchmarkDotNet/blob/master/src/BenchmarkDotNet/Extensions/AssemblyExtensions.cs):
it checks the benchmark's assembly and each assembly that one references with
`GetDebuggableAttribute(assembly)?.IsJITOptimizerDisabled`, an absent attribute giving `null` and no
complaint, and says "Benchmark was built without optimization enabled (most probably a DEBUG
configuration). Please, build it in RELEASE." `DebuggableAttribute.IsJITOptimizerDisabled`
(https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.debuggableattribute.isjitoptimizerdisabled):
"`true` if the runtime optimizer is disabled; otherwise, `false`." C# compiler options
(https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/code-generation): "The
*Optimize* option is enabled by default for a *Release* build configuration. It is off by default for a
*Debug* and any other build configuration."
**Chosen:** (b) with (d). The verb is not optimised when `IsJITOptimizerDisabled` is true on `econ`, on
`Economicon.Core` or on the assembly a scenario came from; it then names the assembly, says to build with
`-c Release`, measures nothing, writes nothing and exits 2. An absent attribute counts as optimised, as in
BenchmarkDotNet; that is every NativeAOT binary. T13 gives the in-process entry its shape and T15 builds
and tests this; both keep to (d): read at the program's start, handed in, never read inside the verb.
**The boundary:** a NativeAOT publish made with `-c Debug` is not detected (no attribute). Nothing in the
repo makes one (CI publishes Release). Measured, it is not quiet about it for `diag-load`: 515.2 to 521.9
µs, over the 200 µs budget, exit 1. Noted in A11 and as a follow-up.

**For the next tasks** (none is a new task):
- *T9:* the measuring loop is the prototype's `Measure.WithProvider` (`tmp/t7/Proto/Measure.cs`): the
  array first, the warm-up, the byte counter, then per tick a read, the tick, a read. The tick was called
  through a delegate here and still matched the old program's direct call.
- *T13, T14:* the order rule (1) and the one-pass rule (2). `diag-load` first in its suite.
- *T15:* the reading above, handed in.
- *T16:* the report does not say how `econ` was started. With shadow stacks worth 11 %, the process's name
  (`econ.exe` or `dotnet`) is a cheap thing to carry; the choice is T16's.
- *T17:* five processes (rule 3). A scenario handed in in-process cannot be re-run by a child, so T17 says
  how its five runs are obtained, or states the boundary with a clear message (the reviewer's follow-up).
- *T18:* on Windows the clock steps 100 ns and `workshop`'s tick is one to four steps (median 0.1 or 0.4
  µs), so a real run cannot judge it to 10 %. The tests use the fake clock, so no *Done when* item rests on
  it; a scenario meant to be judged on the real clock needs a tick of tens of microseconds.
- *T19:* record and run through the same command, goal.md's `dotnet run -c Release --project
  src/Economicon.Cli -- bench ...` (the executable), never `dotnet econ.dll` (A10). Rebuilding in between
  is fine; a different host is not.

**Not measured:** macOS; Linux outside a container on this PC; a suite of more than two scenarios; what a
scenario that allocates does to the one after it; the verb itself (T13 on).

**Follow-ups** (none is a task): turning shadow stacks off for `econ` and for a game's host would make a
tick 11 % faster and is a security setting, so it is the owner's (A10); `diag-load`'s 99th percentile is the
JIT's slow start, and a warm-up of about 3,000 ticks would make it the tick's (A9); a Debug NativeAOT
publish is not detected (A11); process-per-scenario once M6 can load a mod in a child (A8).

**Evidence.** `check.ps1` before the task: `GREEN in 3.8s`. Looked at: the raw lines of every mode in
`tmp/t7/data/r1.txt` and `r2.txt`, not only the ranges; the container's full output; `Proto optcheck` in
each of the six builds. No verb exists yet, so there is nothing to look at through `econ`.
`pwsh -NoProfile -File scripts/check.ps1 -Full` on the record's commit: `build 1.6s`, `tests (all) 24.1s`,
`guard scan 0.7s`, `GREEN in 26.4s`.

**Review (T7).** Range `0b88fdc..5395a22`: PASS. The reviewer re-derived every table from
`tmp/t7/data/` with its own parser, re-ran the sets that were printed to the terminal only (the two hosts
and the `CETCompat=false` build: 54.6 to 55.2, 49.1 to 49.4 and 48.9 to 49.2 µs; pinned; `optcheck` in the
Debug, mixed and Release builds; the self-start), fetched five of the cited sources and found the quotes
verbatim, and ran the full gate (`GREEN in 26.4s`). One follow-up, for T17 (a handed-in scenario's five
runs, noted above), and one nit, taken: the record now says which run the configuration's name was read
in. T7 passes.

**Follow-ups noticed** (not tasks): none.

## 2026-12-06: T8 (spike): which facts identify a machine, and how they are read on each OS

No code changed; the prototype is throwaway under git-ignored `tmp/t8/` (A3). Start commit `9b657d8`.
Owner's PC: Ryzen 9 9950X3D (16 cores, 32 logical), Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, runtime
10.0.15, Docker 29.4.3 on WSL2 (kernel 6.18.33.2-microsoft-standard-WSL2).

**What was run.** `tmp/t8/Probe`: a console program that is deliberately *not* cut off from the repo's
`Directory.Build.props`, so it builds under the shared settings econ's own code builds under (AOT and trim
analysis, analyzers and style as errors). It prints every candidate fact, each read every way considered.
- Windows: `dotnet build tmp/t8/Probe -c Release` (`0 Warning(s)`, `0 Error(s)`), then `Probe.exe` four
  times: plain, under `cmd /c start /affinity F /wait /b`, with `DOTNET_PROCESSOR_COUNT=8`, plain again.
  Output: `tmp/t8/data/windows-runs.txt`.
- Linux: `docker run --rm -v "<worktree>:/src:ro" -v "<worktree>\tmp\t8\out:/out"
  mcr.microsoft.com/dotnet/sdk:10.0-aot sh /src/tmp/t8/build.sh` copies the probe with the repo's
  `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig` and `quality/`, and
  builds it twice: `dotnet build -c Release -o /out/jit` and `dotnet publish -c Release -r linux-x64
  -p:PublishAot=true -o /out/aot` (a 2.1 MB native `Probe`; `tmp/t8/data/linux-build.txt`). Then
  `docker run --rm [limit] -v "<worktree>\tmp\t8:/t8:ro" -v "<worktree>\tmp\t8\out:/out:ro" <image> sh
  /t8/run.sh` runs both builds in five containers: no limit, `--cpus 4`, `--cpuset-cpus 0-3`,
  `-e DOTNET_PROCESSOR_COUNT=8`, `--memory 4g`. Output: `tmp/t8/data/linux-runs.txt`.
- `tmp/t8/count.ps1`: the old benchmark program (`tmp/t7/bin`, built from `0b88fdc`; `src/` has not changed
  since), ten rounds alternating three conditions, a new process per run. Output: `tmp/t8/data/count.txt`.

The build under the shared settings taught one thing the implementing task needs: the platform analyzer
(CA1416) does not follow an `OperatingSystem.IsWindows()` guard into a lambda, so an OS-specific read is
called directly inside its guard, never handed over as a delegate made outside it (the first build failed
on exactly that, three errors).

**The CPU model, from every source on this PC** (brackets show the padding; times are one read, first call
in the process):

| source | Windows | Linux container, regular build | Linux container, NativeAOT |
|---|---|---|---|
| CPUID leaves 0x80000002 to 0x80000004 (`X86Base.CpuId`) | `[AMD Ryzen 9 9950X3D 16-Core Processor          ]`, 1.7 to 1.9 ms | the same bytes, 1.8 to 2.0 ms | the same bytes, 4 to 5 µs |
| registry `HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0`, `ProcessorNameString` | the same bytes, 0.8 ms | | |
| `/proc/cpuinfo`, `model name` | | `[ AMD Ryzen 9 9950X3D 16-Core Processor]`, 0.4 to 0.6 ms | the same, 63 to 74 µs |
| environment variable `PROCESSOR_IDENTIFIER` | `AMD64 Family 26 Model 68 Stepping 0, AuthenticAMD` | | |
| a child process (`uname -m`, standing in for `sysctl`) | | answers, 8.1 to 9.2 ms | answers, 2.7 to 4.4 ms |

With leading, trailing and repeated spaces removed, CPUID equals the registry in 4 of 4 Windows runs and
equals `/proc/cpuinfo` in 10 of 10 Linux runs (5 regular, 5 NativeAOT): `AMD Ryzen 9 9950X3D 16-Core
Processor`. The CPUID read is the same code and the same bytes on both systems and in both builds.

The probe's own lines, plain on Windows and as the NativeAOT binary in the container with no limit
(`windows-runs.txt`, `linux-runs.txt`; the times differ from run to run):

```
os family: windows
os description: Microsoft Windows 10.0.26200
runtime identifier: win-x64
framework: .NET 10.0.15
compiled ahead of time: False
process architecture: X64
os architecture: X64
Environment.ProcessorCount: 32
total memory (GC): 33345097728
cpuid brand, raw: [AMD Ryzen 9 9950X3D 16-Core Processor          ]   (1771 us)
cpuid brand, normalised: AMD Ryzen 9 9950X3D 16-Core Processor
IDENTITY (x86 path): AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
holds machine name: False
holds user name: False
registry ProcessorNameString, raw: [AMD Ryzen 9 9950X3D 16-Core Processor          ]   (842 us)
registry ProcessorNameString, normalised: AMD Ryzen 9 9950X3D 16-Core Processor
registry CentralProcessor subkeys: 32
env PROCESSOR_IDENTIFIER: AMD64 Family 26 Model 68 Stepping 0, AuthenticAMD
registry equals cpuid, normalised: True
```

```
os family: linux
os description: Ubuntu 24.04.5 LTS
runtime identifier: linux-x64
framework: .NET 10.0.15
compiled ahead of time: True
process architecture: X64
os architecture: X64
Environment.ProcessorCount: 16
total memory (GC): 12540600320
cpuid brand, raw: [AMD Ryzen 9 9950X3D 16-Core Processor          ]   (5 us)
cpuid brand, normalised: AMD Ryzen 9 9950X3D 16-Core Processor
IDENTITY (x86 path): AMD Ryzen 9 9950X3D 16-Core Processor, x64, linux, 16 logical processors
holds machine name: False
holds user name: False
/proc/cpuinfo model name, raw: [ AMD Ryzen 9 9950X3D 16-Core Processor]   (73 us)
/proc/cpuinfo model name, normalised: AMD Ryzen 9 9950X3D 16-Core Processor
/proc/cpuinfo processor entries: 16
/proc/cpuinfo equals cpuid, normalised: True
child process (uname -m, found on PATH), raw: [x86_64]   (2969 us)
child process (uname -m, found on PATH), normalised: x86_64
```

**The other facts, and what moves them:**

| where | `Environment.ProcessorCount` | the system's own count | `GC` total memory | OS description |
|---|---|---|---|---|
| Windows, plain (twice) | 32 | 32 (registry subkeys) | 33,345,097,728 | `Microsoft Windows 10.0.26200` |
| Windows, `start /affinity F` | 4 | 32 | the same | |
| Windows, `DOTNET_PROCESSOR_COUNT=8` | 8 | 32 | the same | |
| container, no limit | 16 | 16 (`/proc/cpuinfo` entries) | 12,540,600,320 | `Ubuntu 24.04.5 LTS` |
| container, `--cpus 4` | 4 | 16 | the same | |
| container, `--cpuset-cpus 0-3` | 4 | 16 | the same | |
| container, `DOTNET_PROCESSOR_COUNT=8` | 8 | 16 | the same | |
| container, `--memory 4g` | 16 | 16 | 3,221,225,472 | |

The regular build and the NativeAOT binary read the same in each container. Process and OS architecture
are `X64` everywhere. Docker's WSL2 virtual machine hands a container 16 of this PC's 32 logical
processors and 12.5 of its 33.3 GB, so the "same PC under Linux" that can be reached here is already a
smaller machine. The OS description in a container is the image's, not the kernel's.

**Does the processor count move `diag-load`?** The old benchmark program, ten runs of each, alternating
(µs, lowest to highest; 0 B in all 30):

| condition | median | 99th percentile | maximum |
|---|---|---|---|
| all 32 processors | 54.5 to 55.0 | 137.0 to 139.9 | 469.5 to 803.0 |
| `start /affinity F` (4 processors, one affinity mask) | 55.0 to 55.8 | 140.8 to 163.2 | 295.6 to 1,658.7 |
| `DOTNET_PROCESSOR_COUNT=4` (the count alone) | 54.6 to 55.0 | 137.5 to 141.9 | 439.4 to 628.4 |

The count alone changes nothing for this single-threaded scenario. Four real processors leave the median
within 2.4 % (55.8 against 54.5 µs at the widest) and lift the top of the 99th percentile by 17 % (163.2 against 139.9 µs), still inside the
25 % tolerance. So for `diag-load` the count is not needed to keep a comparison honest; what it is for is
below.

**Windows against Linux on this PC** (T7, above; the first pass of `diag` twice in one process, the only
condition T7 ran in both): the Linux container's regular build read 49.8 to 52.0 µs median and 123.3 to
125.6 µs 99th percentile, against 54.6 to 55.9 and 136.5 to 142.7 µs under Windows. The Windows medians are
5 to 12 % over the Linux ones, so against a baseline recorded under Linux a Windows run can fail the 10 %
rule on unchanged code, and against one recorded under Windows a Linux run starts 5 to 11 % under the
baseline and could slow by that much, on top of the 10 %, and still pass.

### Decision: what identifies a machine (T8, 2026-12-06)
**The three tests:** two different PCs must not share a baseline; a system update must not orphan one; the
same PC under Windows and under Linux is decided one way or the other. Never a host or user name.
**Options:**
- (a) The CPU model alone. Survives every update. Fails the first test where it matters most: a virtual
  machine given 4 processors of a 64-core CPU reads the same model as the whole CPU (GitHub's Linux and
  Windows runners are 4-processor x64 machines, source below), and this PC under Linux would share the
  Windows baseline, which the numbers above show is wrong in both directions.
- (b) The CPU model, the process's architecture and the OS family (`windows`, `linux`, `macos`). Decides
  Windows against Linux: two machines. The architecture is nearly implied by the model; it differs when an
  x64 `econ` runs under emulation on an ARM64 machine, which is a different speed. Still shares a baseline
  between the whole CPU and a slice of it.
- (c) (b) with the number of logical processors the process may use (`Environment.ProcessorCount`).
  Separates a slice from the whole, and a PC with simultaneous multithreading switched off from one with it
  on. Measured above: it follows an affinity mask, a container's CPU limit and `DOTNET_PROCESSOR_COUNT`, so
  a run under any of those reads as another machine and says "baseline missing" with the count in the
  report. For `diag-load` that is stricter than needed; for a scenario that uses worker threads (from `m1-jobs`
  on) it is the truth, and a fact added to the identity later orphans every committed baseline.
- (d) (b) with the system's own processor count (registry subkeys, `/proc/cpuinfo` entries, a `sysctl` key
  on macOS). Blind to affinity and limits (32 and 16 in every row above), and one more read per OS for a
  number that says less about what the run could use.
- (e) Any of these with the memory size or the OS version. Memory read 33.3 GB, 12.5 GB and 3.2 GB on this one
  PC depending on the container, and a memory upgrade would orphan a baseline; the OS version is a build
  number under Windows and the image's name in a container, and changes with updates: it fails the second
  test by construction.
**Sources:** the measurements above. Opened this session: `Environment.ProcessorCount`
(https://learn.microsoft.com/en-us/dotnet/api/system.environment.processorcount?view=net-10.0): "this API
returns the minimum of: The number of logical processors on the machine. If the process is running with CPU
affinity, the number of processors that the process is affinitized to. If the process is running with a CPU
utilization limit, the CPU utilization limit rounded up to the next whole number", and "The value returned
by this API is fixed at .NET runtime startup for the process lifetime." GitHub-hosted runners
(https://docs.github.com/en/actions/reference/runners/github-hosted-runners), standard runners for public
repositories: `ubuntu-latest` and `windows-latest` 4 processors, 16 GB, x64; `macos-latest` "3 (M1)", 7 GB,
arm64; the page names no CPU model. BenchmarkDotNet and Google Benchmark (URLs in the next record) report
the processor name and counts, or frequency and caches, for a person to read; neither keys stored results
on them, so there is no prior art for the choice itself.
**Chosen:** (c). A machine is four facts:

| fact | value on this PC | in the Linux container |
|---|---|---|
| CPU model (spaces trimmed and collapsed) | `AMD Ryzen 9 9950X3D 16-Core Processor` | the same |
| architecture of the process (`x64`, `arm64`) | `x64` | `x64` |
| OS family (`windows`, `linux`, `macos`) | `windows` | `linux` |
| logical processors the process may use | 32 | 16 |

Two machines are the same when all four are equal, compared ordinally. **This PC under Windows and under
Linux is two machines**, each with its own baseline. Nothing else is read: no host name, no user name, no
OS version, no memory, no serial number (the probe checks the CPU model it read, the only free text of the four, against
`Environment.MachineName` and `Environment.UserName`: `False`, `False` in all 14 runs).
**How it is written.** In the baseline file and the JSON report: the four facts by name, in plain text, so
a person reads which machine it is (`cpu`, `architecture`, `os`, `logicalProcessors`; the file's format is
T11's and the report's is T16's, the facts and their values are fixed here). Not a hash: nothing in the
four needs hiding in a public repo, and a hash cannot be read. In the text report, one line:
`AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors` (the probe prints exactly
this; in the container `..., x64, linux, 16 logical processors`, and `4` or `8` under a limit).
**What it does not tell apart, by design:** two PCs with the same CPU, OS family and processor count
(different memory, cooling or power settings) share an entry; with hardware facts only, nothing
distinguishes them without drifting into a serial number. **What orphans a baseline:** a firmware update
that renames the CPU, switching simultaneous multithreading, running under an affinity mask or CPU limit.
Each shows as "baseline missing" with the machine line beside it, never as a wrong comparison. Logged as
A12.

### Decision: how each fact is read on Windows, Linux and macOS ARM64 (T8, 2026-12-06)
The architecture, the OS family and the processor count come from the runtime on every OS
(`RuntimeInformation.ProcessArchitecture`, `OperatingSystem.IsWindows()`/`IsLinux()`/`IsMacOS()`,
`Environment.ProcessorCount`): no package, nothing OS-specific, read in the probe under both builds. The
CPU model is the only fact with a choice.
**Options, the CPU model:**
- (a) One source per OS: the registry on Windows, `/proc/cpuinfo` on Linux, `sysctl` on macOS. Three
  paths, of which this PC can run two. BenchmarkDotNet's first Windows detector reads this registry value,
  its Linux one reads `model name` from `/proc/cpuinfo`, its macOS one reads `machdep.cpu.brand_string`.
  On ARM64 Linux there is no `model name` line for a 64-bit process (kernel source below), so (a) does not
  reach further than (b) on any machine the repo uses.
- (b) One source per architecture: on x86, the processor's own brand string from CPUID through
  `System.Runtime.Intrinsics.X86.X86Base.CpuId`, managed code, the same on Windows, Linux and an Intel Mac;
  on macOS ARM64, `sysctl`. Measured: identical bytes under Windows and Linux, regular build and NativeAOT,
  and equal to (a)'s two sources once spaces are normalised, which is expected: the Linux kernel fills
  `model name` from the same three leaves. Two paths, one of them run on this PC under both systems, and
  its boundary is a pure function from a leaf number to four integers, so a test can feed it recorded
  leaves on any runner.
- (c) Ask an OS tool everywhere, as BenchmarkDotNet's fallbacks do (`Get-CimInstance Win32_Processor`
  through PowerShell, `wmic`, `lscpu`). A process start per run on every OS, a parse per tool, and
  BenchmarkDotNet's own remark that WMIC "is not installed by default on Windows 11 25H2".
- (d) `PROCESSOR_IDENTIFIER`: Windows only, an environment variable anyone can set, and a family and model
  number instead of a name a person recognises.
**Options, macOS ARM64** (neither can be run on this PC; both compile in the probe under the shared
settings and in the NativeAOT publish):
- (e) Start `sysctl -n machdep.cpu.brand_string` and read its one line. No unsafe code; every failure is a
  managed exception or a non-zero exit code. The mechanism (start a program found on `PATH`, read standard
  output) is measured here in a Linux container under both builds: 8.1 to 9.2 ms regular, 2.7 to 4.4 ms NativeAOT,
  once per run and before anything is timed. BenchmarkDotNet runs `sysctl -a` the same way.
- (f) Call `sysctlbyname` in `libSystem` through `[LibraryImport]`. No process and microseconds, but
  unsafe code whose signature and library name can only be checked on a Mac, and a wrong one is a crash
  instead of a message.
**Sources** (all opened this session):
- BenchmarkDotNet's detectors
  (https://github.com/dotnet/BenchmarkDotNet/tree/master/src/BenchmarkDotNet/Detectors/Cpu):
  `Windows/WindowsCpuDetector.cs` chains `new DefaultCpuDetector(), new PowershellWmiCpuDetector(), new
  WmicCpuDetector()`; `DefaultCpuDetector.cs` reads `ProcessorNameString` under
  `HARDWARE\DESCRIPTION\System\CentralProcessor` and returns `null` on any exception;
  `Linux/LinuxCpuDetector.cs` and `LinuxCpuInfoParser.cs` run `cat /proc/cpuinfo` and `lscpu` and take
  `model name`; `macOS/MacOsCpuDetector.cs` and `SysctlCpuInfoParser.cs` run `sysctl -a` and take
  `machdep.cpu.brand_string`. Each of the detectors read returns `null` when it finds nothing; the name
  is printed, nothing is keyed on it.
- Google Benchmark's `sysinfo.cc` (https://raw.githubusercontent.com/google/benchmark/main/src/sysinfo.cc):
  reads counts, frequency and cache sizes on each OS and no model name at all.
- `X86Base.CpuId`
  (https://learn.microsoft.com/en-us/dotnet/api/system.runtime.intrinsics.x86.x86base.cpuid?view=net-10.0):
  `public static (int Eax, int Ebx, int Ecx, int Edx) CpuId(int functionId, int subFunctionId);`.
  `X86Base.IsSupported`
  (https://learn.microsoft.com/en-us/dotnet/api/system.runtime.intrinsics.x86.x86base.issupported?view=net-10.0):
  "A value of `false` indicates that the APIs will throw PlatformNotSupportedException."
- Wikipedia, *CPUID* (https://en.wikipedia.org/wiki/CPUID), leaves 80000002h to 80000004h: "These return
  the processor brand string in EAX, EBX, ECX and EDX." "CPUID must be issued with each parameter in
  sequence to get the entire 48-byte ASCII processor brand string"; it is found by "issuing CPUID with EAX =
  80000000h first and checking if the returned value is not less than 80000004h"; "The string is specified
  in Intel/AMD documentation to be null-terminated, however this is not always the case"; it "frequently
  contains multiple leading, trailing or middle spaces".
- Linux, x86 (https://raw.githubusercontent.com/torvalds/linux/master/arch/x86/kernel/cpu/proc.c,
  `.../cpu/common.c`): `show_cpuinfo` prints `"model name\t: %s\n"` from `c->x86_model_id`, or `"unknown"`
  when it is empty; `get_model_name` returns when `c->extended_cpuid_level < 0x80000004`, else reads
  `cpuid(0x80000002 ...)`, `cpuid(0x80000003 ...)`, `cpuid(0x80000004 ...)` and trims leading and trailing
  whitespace.
- Linux, ARM64 (https://raw.githubusercontent.com/torvalds/linux/master/arch/arm64/kernel/cpuinfo.c):
  `c_show` prints `model name` only `if (compat)`, where `compat` is `personality(current->personality) ==
  PER_LINUX32`; a 64-bit process gets `CPU implementer`, `CPU part` and the like, with no name.
- macOS: fastfetch
  (https://raw.githubusercontent.com/fastfetch-cli/fastfetch/dev/src/detection/cpu/cpu_apple.c) reads
  `ffSysctlGetString("machdep.cpu.brand_string", &cpu->name)` outside its `__aarch64__` block and then
  tests `ffStrbufStartsWithS(cpuName, "Apple M")`; the Rust `sysinfo` crate
  (https://raw.githubusercontent.com/GuillaumeGomez/sysinfo/master/src/unix/apple/cpu.rs) reads
  `get_sysctl_str(b"machdep.cpu.brand_string\0")` with no architecture branch, beside the comment "On apple
  M1, `sysctl machdep.cpu.vendor` returns """; gopsutil
  (https://raw.githubusercontent.com/shirou/gopsutil/master/cpu/cpu_darwin.go): `c.ModelName, _ =
  unix.Sysctl("machdep.cpu.brand_string")`. The manual pages
  (https://keith.github.io/xcode-man-pages/sysctl.8.html, `sysctl.3.html`): `-n` is "Do not show variable
  names", and `int sysctlbyname(const char *name, void *oldp, size_t *oldlenp, void *newp, size_t newlen);`
  returns -1 on error.
- Not found: Apple's own pages on the key
  (https://developer.apple.com/documentation/kernel/1387446-sysctlbyname/determining_system_capabilities
  and one more) returned a title and no body; the kernel file that defines the key for ARM64 was not found
  (`bsd/dev/arm/sysctl.c` is a 404 on `main`); no page showing the value a GitHub macOS runner prints was
  found. The manual page lists the key under "defined for the i386 architecture". So that the key exists
  on Apple silicon rests on three libraries that read it there, and its value there is not known from any
  source opened: T10's CI run is the first real reading.
**Chosen:** (b) with (e).
- **x86 (Windows, Linux, Intel Mac):** `X86Base.CpuId`. If `X86Base.IsSupported` is false or leaf
  0x80000000 reports less than 0x80000004, the model cannot be read. Otherwise the 48 bytes of leaves
  0x80000002 to 0x80000004 (EAX, EBX, ECX, EDX of each, little-endian), cut at the first zero byte if there
  is one, as ASCII; then leading, trailing and repeated spaces removed. An empty result cannot be read.
- **macOS on ARM64:** the first line `sysctl -n machdep.cpu.brand_string` prints, normalised the same way.
  A program that cannot be started, a non-zero exit code or an empty line cannot be read.
- **Anything else** (Linux or Windows on ARM64, another OS): cannot be read. Nothing in the repo or its CI
  runs there; it is a stated boundary with a clear message, not a silent gap.
- No package: `X86Base`, `RuntimeInformation`, `OperatingSystem`, `Environment` and `Process` are in the
  shared framework; the registry and `/proc/cpuinfo` are not needed.

### Decision: a fact that cannot be read, and how T10's tests reach macOS (T8, 2026-12-06)
**Options, a fact that cannot be read:**
- (a) Exit code 3 (design §9: an engine error) with a message that names the fact, the architecture and
  the OS, before anything is measured or written.
- (b) Put a placeholder (`unknown`) in its place and carry on. Every machine that cannot be read would then
  share one baseline entry: the quiet wrong answer the identity exists to prevent.
- (c) Measure, report against the scenario's own budget and treat every baseline as missing. Useful on an
  unsupported machine, but a second way through the verb that no *Done when* item asks for, and it exits 1
  either way.
**Chosen:** (a). Only the CPU model can fail; the other three come from the runtime. The identity is read
once, only when `bench` runs (so `econ info` and `econ diag` still work on a machine it cannot read), and
before the first scenario, never inside a measured region. The message has the shape `Cannot read the CPU
model on <os> <architecture>: <what was tried and what came back>.` T15 tests the exit code through the
machine its test hands in (its note already allows for this).
**How T10's tests cover the three systems:**
- *The boundary.* The reader is handed its two raw reads (a CPUID leaf gives four integers; `sysctl` gives
  a line or nothing); everything after them is pure. Fast-tier tests on every runner feed it recorded
  input: this PC's leaves (padded with spaces, zero-terminated) give `AMD Ryzen 9 9950X3D 16-Core
  Processor`; a string that fills all 48 bytes with no zero; leaves that stop below 0x80000004; a `sysctl`
  line; no line. The unreadable cases assert the message names the CPU model.
- *The real read.* One fast-tier test reads the real machine with nothing handed in: four facts present
  and not empty, two reads equal, neither `Environment.MachineName` nor `Environment.UserName` in them. The
  Windows and Linux jobs run the CPUID path, which this PC also runs; the macOS job (`macos-latest`, ARM64)
  is the only place the `sysctl` path runs for real. Its assertion message carries the identity it read, so
  a red macOS job shows what came back.
- *What "done" means for T10.* It pushes and reads the macOS job of that commit before it is marked as
  passing, and records the run's URL. If the key is absent or empty on the runner, T10 switches the macOS
  read to (f) `sysctlbyname` or to another key and records what the job showed; that is a change inside
  T10, not a new task.

**For the next tasks** (none is a new task):
- *T10:* the three records above. The probe's `CpuIdBrand.cs` (`tmp/t8/Probe`) is the x86 read, under 40 lines.
  Call each OS- or architecture-specific read directly inside its guard (CA1416, above).
- *T11, T16:* the four facts by name, in plain text.
- *T13:* the machine is handed to the in-process entry (A4) as the four facts; `Main` reads the real one
  only for `bench`.
- *T15:* exit code 3 with the message above.
- *T19:* record and run with no affinity mask and no `DOTNET_PROCESSOR_COUNT`, or the entry is for another
  machine. The entry for this PC will read `..., x64, windows, 32 logical processors`.

**Not proven:** macOS (nothing was run there; the value of the key on Apple silicon is unknown until T10's
CI run); Linux on this PC outside Docker's virtual machine (it would read 32 processors, not 16); a
virtual machine's CPUID (a hypervisor may rename the CPU; the identity would still be stable for that
machine); an x64 process under emulation on ARM64; whether the CPU's name ever changes with firmware.

**Follow-ups** (none is a task): GitHub's runners of one label are not one CPU model, so `m1-acceptance`'s
nightly benchmark job will need a baseline per model it meets, or a fixed runner; a NativeAOT `econ` reads
1 to 7 % faster than the regular build in the same container (T7) and the identity does not tell them
apart, since how `econ` was built is not a fact about the machine (T16 may carry it in the report, beside
the process's name).

**Evidence.** `check.ps1` before the task: `GREEN in 3.7s`. Looked at: the full output of all 14 probe
runs, not only the filtered lines; the 30 lines of `count.txt`. No verb exists yet, so there is nothing to
look at through `econ`.

**Review (T8).** Range `9b657d8..0d3cbf4`: PASS, nothing required. The reviewer re-derived every table
from `tmp/t8/data/`, found both output blocks byte-identical to the recorded files, rebuilt the probe on
Windows and in the container (the same `0 Warning(s)`, `0 Error(s)` and artifact sizes), reproduced the
CA1416 finding in a minimal case, opened each cited source and found the quotes, confirmed the two "not
found" claims, and ran the full gate (`GREEN in 26.0s`). Four nits, all taken: the Windows-against-Linux
comparison now names its condition and reads 5 to 12 % (it compared a container pass with a different
Windows row and said 14 %); the median under four processors is given as its widest pair, 2.4 %; the
host- and user-name check is described as what it was, a check of the CPU model string; A12 says which
processor counts were measured under which condition. T8 passes.

**Full gate on the record's commit:** `build 1.2s`, `tests (all) 23.8s`, `guard scan 0.7s`,
`GREEN in 25.6s`.

## 2026-12-06: T9: a benchmark scenario with a `pack:name` and its own budget, measured with the host's clock

Start commit `63a3c62`. Two commits of an earlier session built the code and its tests (`46bc025` the
scenario, `5f8eb5f` the measuring loop); this session added the decision record below, looked at the
committed code with the real clock on real engine work, and had the whole of T9 reviewed as one range.

**What T9 holds.**
- `src/Economicon.Core/BenchmarkScenario.cs`: a scenario — its name, its warm-up and measured tick counts,
  its budget and the delegate that makes it new for one pass and returns its tick. It reads no clock.
- `src/Economicon.Core/TickBudget.cs`: the three times a tick is held to (median, 99th percentile, maximum),
  stated by whoever declares the scenario.
- `src/Economicon.Core/PackName.cs`: the `pack:name` check, lifted out of `MetricSampler` (it was private
  there since M0) so a metric's name and a scenario's are checked by one rule.
- `src/Economicon.Cli/ScenarioMeasurement.cs`: the measuring loop T7's record chose, and the numbers taken
  from it by nearest rank, in integer arithmetic.
- `tests/Economicon.Core.Tests/BenchmarkScenarioTests.cs` (7 tests, 11 cases),
  `tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs` (10 tests, 12 cases) and `FakeClock.Advance`.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: the two new public types and their members, added lines
  only. That is the one owner file this goal grants, for exactly this purpose. `Economicon.Cli` declares no
  public API, so `ScenarioMeasurement` needs no entry.

### Decision: which assembly holds the public scenario API, and what a scenario is (T9, 2026-12-06)
**Question:** `econ bench` needs a thing a scenario *is*, declared by the engine for `diag-load` and by a
mod for `testmod:workshop`, "run, reported and compared with its own baseline exactly like `diag-load`"
(goal.md, *Moddability*). Which assembly holds that public type, and what does it carry?

**Options, where the declaring API lives.** The repo decides most of this: `testmods/TestMod` is held to
`Economicon.Core` by two tests, and TestMod has to declare `testmod:workshop` (T18).
- (a) **`Economicon.Core`.** The one engine assembly a mod references today, so TestMod can declare a
  scenario with no new reference and both tests stay as they are. `Economicon.Core` must still read no clock
  (M0 epic; goal.md *Decisions already made*): the scenario therefore only *carries* the clock through to
  the code it starts, exactly as `Profiler` has since M0 (`src/Economicon.Core/Profiler.cs`: "The host hands
  in the time source, so this assembly reads no clock itself"). Measured:
  `grep -rn "GetTimestamp\|TimestampFrequency" src/Economicon.Core --include=*.cs` prints four lines, three
  in `Profiler.cs` and one in `ChromeTrace.cs` that reads the profiler's frequency and not a clock.
  `BenchmarkScenario` is in none of them; and `Economicon.Core` is sim
  tier `L`, so the build already fails it on `System.Diagnostics.Stopwatch`, `DateTime.UtcNow` and the rest
  (`quality/BannedSymbols.Sim.txt`). Cost: two more public types in the engine's API surface, which the
  owner-granted `PublicAPI.Unshipped.txt` lines declare.
- (b) **A new assembly** (`Economicon.Benchmarking` or the like). Clean separation, and it could read a
  clock itself. But a mod that declares a scenario must reference it, which fails both tests. Measured, by
  giving TestMod a second engine reference (`Economicon.Testing` standing in, plus one use of a type from
  it, then reverted): `TestMod_DeclaresAReferenceToEconomiconCoreAlone` fails with
  `But was: "Economicon.Core, Economicon.Testing"`, and
  `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly` fails with `Extra (1): < "Economicon.Testing" >`
  (`Failed: 2, Passed: 4, Total: 6`). Changing what those two tests expect is the owner's and is parked,
  not taken (workflow doc, *Stop for the owner*) — so this option cannot be taken in this goal.
- (c) **`Economicon.Cli`.** Where the verb and the measuring loop live, so no new assembly at all. Same
  failure as (b) for a mod, and worse: a mod library would reference an executable.
- (d) **`Economicon.Testing`.** It exists already and a mod's tests use it (T6). Same failure as (b) for a
  mod, and it would drag the test framework into the shipped `econ`: measured, with a reference from
  `Economicon.Cli` to `Economicon.Testing` (then reverted), `src/Economicon.Cli/bin/Release/net10.0/econ.deps.json`
  grew from 4 libraries to 6, the new ones being `Economicon.Testing/1.0.0` and `NUnit/5.0.0`, and
  `nunit.framework.dll` (638,464 B) and `nunit.framework.legacy.dll` (79,360 B) landed beside `econ.exe`.
  `Economicon.Testing` references NUnit for one fact (`src/Economicon.Testing/Economicon.Testing.csproj`),
  and goal.md's default is that `econ` does not load it.

**Options, what a scenario is.**
- (e) **A sealed class holding data and one delegate**: the name, the two tick counts, the budget, and
  `Func<TimeProvider, Action<long>>` — handed the clock, returning the tick. One seam, one type, nothing to
  implement.
- (f) **An interface or abstract base** (`IBenchmarkScenario.Start`). The code-quality rule allows neither
  until two real implementations need it: "use a delegate for a single seam" (`.claude/rules/code-quality.md`).
  The two scenarios this goal has (`econ:diag-load`, `testmod:workshop`) differ only in the delegate.
- (g) **Methods found by an attribute**, as both prior tools do. `[Benchmark]`/`@Benchmark` is discovered by
  reflection over an assembly, which this goal rules out ("nothing reflection-based", T9's notes;
  principle 8) and which NativeAOT trims.

**Sources.** The two experiments above, run this session, and the repo files named. Opened this session:
BenchmarkDotNet, *Getting started* (https://benchmarkdotnet.org/articles/guides/getting-started.html): you
"Install BenchmarkDotNet via the NuGet package" into your own console application and then "Write a class
with methods that you want to measure and mark them with the `Benchmark` attribute", while a separate
runner executes them ("The `BenchmarkRunner.Run<Md5VsSha256>()` call runs your benchmarks"). JMH, sample 1
(https://github.com/openjdk/jmh/blob/master/jmh-samples/src/main/java/org/openjdk/jmh/samples/JMHSample_01_HelloWorld.java):
the user's own class imports `org.openjdk.jmh.annotations.Benchmark`, "users annotate the methods with
@Benchmark", and "The surrounding infrastructure is provided by the harness itself"; the annotated method
takes no arguments and the sample sets no warm-up or iteration counts, leaving both to the harness and its
options. So in both tools the *declaring* API is a small library the measured code references, and the
measuring host is a separate thing that runs it — which is the split chosen here. Neither hands the
benchmark a clock, because neither has a determinism ban to keep.

**Chosen:** (a) with (e), and the measuring loop outside `Economicon.Core`.
- **`Economicon.Core` holds `BenchmarkScenario` and `TickBudget`.** It is the only option that lets a mod
  declare a scenario without changing the two TestMod tests, and the only one that gives the engine's
  scenarios and a mod's one declaring type, which goal.md's *Moddability* asks for. `Economicon.Core` still
  reads no clock: `BenchmarkScenario.Start(TimeProvider)` passes the clock to the delegate and never calls
  it, the same arrangement `Profiler` has had since M0.
- **`Economicon.Cli` holds `ScenarioMeasurement`**, which reads the clock, counts the bytes and takes the
  numbers. Timing stays outside the simulation assemblies (goal.md, *Decisions already made*), and `econ`
  needs no assembly it does not already reference.
- **A scenario is:** a name of the form `pack:name` (`PackName`, the rule M0 set for metric names; refused
  when the scenario is made, with a message naming the name); `WarmUpTicks` (0 or more, run and not
  measured) and `MeasuredTicks` (1 or more — the median of no tick is no number); a `TickBudget` of three
  `TimeSpan`s (median, 99th percentile, maximum) stated by whoever declares the scenario, not by the verb;
  and `Start(TimeProvider)`, which makes the scenario new for one pass and returns its tick. `TimeSpan` and
  not nanoseconds in the budget, so a declaration reads as `TimeSpan.FromMicroseconds(200)` and the ban on
  magic numbers is kept; the measurement reports integer nanoseconds, and the two meet once, where hitches
  are counted.
- **What the tick is handed** is the tick's number, counting from 0 for the first warm-up tick and running
  on through the measured ones, so a tick can tell them apart and a scenario's own series says every tick
  ran (`ScenarioMeasurementTests`, the workshop case: 1,100 ticks, 1,100 × 1,101 / 2 widgets).
- **What `Start` is handed** is the host's clock, the only clock a scenario may read: a profiler it makes
  takes that clock, so a scenario's own zones are on the same clock as the tick's time, and a fake clock in
  a test makes both exact (A4).
- **The boundary:** `Economicon.Core` gains no way to *run* a scenario. Whoever measures one brings the
  clock and the loop. If a later goal needs a second kind of scenario (a world, a frame), (f) is the change
  to look at then, with two implementations in hand.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1` before the task: `GREEN in 5.7s`.
- Tests that can fail, all fast tier: `Of_TicksOfKnownLengths_HoldsTheirMedian99thPercentileAndMaximumByNearestRank`
  (the exact three numbers; a mean or an interpolated percentile fails it),
  `Of_WarmUpTicks_RunBeforeTheMeasuredOnesAndAreNotTimed` (a warm-up tick of a second would be the maximum
  if it were counted), `Of_TicksLongerThanTheMaximumBudget_CountsThemAsHitches` (a tick of exactly the
  budget is not a hitch, A1), `Of_AScenarioThatDoesNothing_...`,
  `Of_AScenarioThatAllocatesNothing_AllocatesExactlyNothingOnTheTicksThread` (the mod's tick through
  `Economicon.Core`'s public API), `Of_OneSmallObjectInOneMeasuredTick_AllocatesMoreThanNothing` (first,
  middle and last tick), `Of_AnObjectAllocatedInAWarmUpTick_IsNotCounted`,
  `Of_ATickOfHours_ReadsItsLengthInNanoseconds` (64 bits overflow without the 128-bit product),
  `Of_AScenario_StartsItOnceWithTheClockItWasGiven`, and
  `Constructor_NameNotPackName_ThrowsNamingTheScenario` over four shapes of a bad name.
- **Looked at, not only the tests.** No verb exists yet (T13), so a throwaway Release console program under
  git-ignored `tmp/t9/Look` ran the *committed* `BenchmarkScenario` and `ScenarioMeasurement` against the
  Release engine DLLs in `tmp/t9/bin`, with `TimeProvider.System` and `econ`'s runtime settings, one process
  per run (the folder was deleted after the review; the program is 45 lines and re-creatable from this
  record, A3). `econ:diag-load` at its M0 size (100 warm-up, 10,000 measured ticks, rings of 4,096, lines to
  `Stream.Null`), five runs: median 55.6 to 56.7 µs, 99th percentile 140.2 to 145.9 µs, maximum 497.3 to
  851.5 µs, 0 hitches, 0 B. That is T7's prototype range (54.6 to 56.6 / 137.8 to 143.0 / 469.8 to 740.2
  µs) and inside the goal's budget (200 / 400 / 2,000 µs). `testmod:workshop`, three runs: median 0.4 µs,
  99th percentile 0.4 µs, maximum 22.3 to 62.7 µs, 0 B — T7's 363.5 to 389.4 ns a tick, at the clock's
  100 ns step. Beside the old benchmark program, five pairs back to back (old, then new; medians in µs):
  55.8/56.8, 56.6/56.8, 56.6/56.9, 56.4/56.7, 56.4/57.0 — the new harness reads 0.4 to 1.8 % above the old
  one, inside goal.md's 10 % (T19 does this properly, 20 runs, through the verb). Both read 0 B on the
  tick's thread in every run. The clock is 10,000,000 Hz, the process `Look.exe` (an SDK host, as `econ.exe`
  is; A10).

**Review (T9).** Range `63a3c62..6b4e853`: PASS, nothing required and no nit. The reviewer re-derived the
record's claims rather than taking them (the grep over Core's sources, the two assertions the TestMod
experiment turns on, `Economicon.Testing`'s non-private NUnit reference against both current
`econ.deps.json` files, the four external quotes verbatim), re-ran the look-at program (`diag-load` median
56.5 µs, 99th percentile 141.8 µs, maximum 492.3 µs, 0 B; `workshop` 0.4 / 0.4 / 21.5 µs, 0 B), and
mutation-checked the tests: `>` to `>=` in `CountLongerThan`, nearest rank to truncation, the array
allocated after the first counter read, and the counter read before the warm-up each fail tests that pass
today. It also confirmed `[StructLayout(LayoutKind.Auto)]` on `TickBudget` is required (`MA0008` without
it) and ran both gates (`GREEN in 5.3s`, `GREEN in 29.1s`). T9 passes.

**Follow-ups** (none is a task): none new. T13 and T14 take the two rules T7's record left for them (the
fixed order, one pass per process); the scenario's name inside the `pack:name` scheme is T14's to settle
(`econ:diag-load` is what the look-at program used, not a decision).

**Full gate on the record's commit:** `build 1.4s`, `tests (all) 26.7s`, `guard scan 0.8s`,
`GREEN in 28.9s`. On the finishing commit: `build 1.4s`, `tests (all) 24.4s`, `guard scan 0.8s`,
`GREEN in 26.6s`.


**Follow-ups noticed** (not tasks): none beyond the two listed above.
## 2026-12-06: T10: the machine's identity, read from hardware and system facts on every OS

Start commit `c64f037`. T8 had already chosen what identifies a machine, how each fact is read on Windows,
Linux and macOS ARM64, and what happens when one cannot be read; this task builds exactly that and nothing
else, so it holds no new decision record.

**What T10 holds.**
- `src/Economicon.Cli/Machine.cs`: the four facts a baseline is stored under — `Cpu`, `Architecture`, `Os`,
  `LogicalProcessors` — as a record, `OfThisProcess()` for the real machine, and the one seam `Of(...)` the
  tests feed recorded input through. `ToString()` is the one line T8's record fixed:
  `AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors`.
- `src/Economicon.Cli/CpuModel.cs`: the only fact with a choice of source. `FromCpuId` assembles the brand
  string from leaves 0x80000002 to 0x80000004 (four registers each, little-endian, cut at the first zero byte
  if there is one, ASCII, then leading, trailing and repeated spaces removed, an empty result unreadable);
  `FromSysctlLine` normalises what `sysctl` printed the same way; `PrintedBySysctl` starts
  `sysctl -n machdep.cpu.brand_string` and takes its first line on exit code 0. No package.
- `tests/Economicon.Cli.Tests/MachineTests.cs`: 12 tests, 14 cases.
- No owner file changed. `Economicon.Cli` declares no public API file, so the new public `Machine` needs no
  entry, as `ScenarioMeasurement` needed none in T9.

**Choices inside T8's boundaries** (none re-opens a decision):
- *Where it lives.* `Economicon.Cli`, beside `ScenarioMeasurement`: a mod never reads the machine, `econ` is
  what reads it (T8: "the identity is read once, only when `bench` runs"), and `Economicon.Core` would have
  gained public API for nothing.
- *The seam.* T8's record asks for the two raw reads to be handed in so every case is tested on every runner.
  They are two delegates — a CPUID leaf answering four registers, and the line `sysctl` printed — each none on
  a machine that cannot answer it, so a test on this PC reads a Mac's identity and an ARM64 Linux machine's
  refusal. Everything past them is pure.
- *The architecture name* is the runtime's own (`ProcessArchitecture`) in lower case, so `x64` and `arm64`
  read as T8 writes them with nothing to keep in step.
- *One fact more than the CPU model can fail.* T8 says only the CPU model can fail, because the other three
  come from the runtime; but the OS family comes from it as one of three names, and a fourth family has no
  name to be written under. It is refused with its own message (`Of_AnOperatingSystemNoBaselineIsKeptFor_...`)
  rather than written into a baseline as nothing: the boundary the workflow asks for, not completeness.
- *A `sysctl` that cannot be started* throws `Win32Exception` out of `Process.Start` instead of becoming the
  chosen message. It is loud, not silent, and T15's host boundary turns an exception into exit code 3; closing
  it properly is a follow-up below.

**The identity as `econ`'s code reads it.** No verb prints it yet (T13 and T16), so a throwaway Release
console program under git-ignored `tmp/t10/Look` calls the committed `Machine.OfThisProcess()` and prints the
four facts, whether the line holds `Environment.MachineName` or `Environment.UserName`, and whether a second
read is equal (`tmp/t10/data/windows-runs.txt`, `linux-runs.txt`; A3, not committed).

| where | identity | machine name | user name | second read equal |
|---|---|---|---|---|
| Windows, plain | `AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors` | False | False | True |
| Windows, `cmd /c start /affinity F` | `..., x64, windows, 4 logical processors` | False | False | True |
| Windows, `DOTNET_PROCESSOR_COUNT=8` | `..., x64, windows, 8 logical processors` | False | False | True |
| Linux container, no limit | `AMD Ryzen 9 9950X3D 16-Core Processor, x64, linux, 16 logical processors` | False | False | True |
| Linux container, `--cpus 4` | `..., x64, linux, 4 logical processors` | False | False | True |
| Linux container, `DOTNET_PROCESSOR_COUNT=8` | `..., x64, linux, 8 logical processors` | False | False | True |

The regular build and the NativeAOT publish printed the same four facts in every container. That is exactly
what T8's record predicted for this PC, and it confirms the two things the identity is for: this PC under
Windows and under Linux are two machines, and a run under an affinity mask, a CPU limit or
`DOTNET_PROCESSOR_COUNT` is a third, which will read as "baseline missing" with the count beside it.

The commands: `dotnet build tmp/t10/Look -c Release` and the executable, three times on Windows; then
`docker run` of `mcr.microsoft.com/dotnet/sdk:10.0-aot` with the worktree mounted read-only at `/src` and
`tmp/t10/Look`'s output folder mounted writable, running `tmp/t10/build.sh`, which copies the repo's
`Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig`, `quality/`,
`src/Economicon.Core`, `src/Economicon.Cli` and the look program and builds it twice (`dotnet build -c Release`
and `dotnet publish -c Release -r linux-x64 -p:PublishAot=true`, both `0 Warning(s), 0 Error(s)`, a 2.78 MB
native `Look`); then `tmp/t10/run.sh` in each of the three containers, which runs both builds. The NativeAOT
publish is the proof that this code passes AOT and trim analysis where they are errors. The identity's one
call in a process costs, over the nine runs: 4.2 to 5.1 ms on Windows, 4.4 to 5.0 ms as the container's
NativeAOT binary, and 7.9 to 11.2 ms as the container's regular build, where the first call being compiled
dominates (T8 measured the CPUID read itself at 1.8 to 2.0 ms compiled and 4 to 5 us ahead of time). It is
read before any scenario and never inside a measured region.

**macOS.** The `sysctl` path ran for real for the first time on `macos-latest` in CI:
https://github.com/tgg12321/economicon/actions/runs/47688364339 on `c0097eb` —
`check (macos-latest)`, `check (windows-latest)`, `check (ubuntu-latest)` and `native-aot` all `success`. That
runner is the arm64 machine GitHub documents for `macos-latest` ("3 (M1)", arm64, in the page T8's record
cites), so the path the green job ran is `sysctl` and not CPUID: the key `machdep.cpu.brand_string` answers a
non-empty name on Apple silicon, and the family reads `macos`. That is what T8 left unproven and what the
read needed. **What the string
says there is still unknown:** the gate runs `dotnet test -v q` and reports only failures, so a passing
test's output never reaches the CI log, and `.github/workflows/ci.yml` is owner-controlled, so nothing in
this task could print it. It will be read the first time a macOS run fails (the assertion message carries
the identity) or the first time `econ bench --json` runs there (T16); until then no baseline exists for a Mac.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1` before the task: `GREEN in 4.0s`.
- Tests that can fail, all fast tier:
  `Of_TheBrandStringThisPcsProcessorReports_ReadsItsModelWithoutThePadding` (three paddings: this PC's 10
  trailing spaces and a zero, a leading space as `/proc/cpuinfo` has it, repeated spaces inside),
  `Of_ABrandStringFillingEveryByteOfTheLeaves_ReadsAllOfIt` (48 bytes, nothing to cut at),
  `Of_WhatSysctlPrintsOnAnArm64Mac_ReadsItsModel`,
  `Of_AProcessorWhoseLeavesStopBelowTheBrandString_ThrowsNamingTheCpuModel`,
  `Of_ABrandStringOfNothingButPadding_ThrowsNamingTheCpuModel`,
  `Of_SysctlPrintingNoLine_ThrowsNamingTheCpuModel`,
  `Of_AMachineWithNeitherCpuIdNorSysctl_ThrowsNamingTheCpuModel`,
  `Of_AnOperatingSystemNoBaselineIsKeptFor_ThrowsNamingTheOperatingSystemFamily`,
  `OfThisProcess_OnThisMachine_HoldsTheFourFactsABaselineIsKeptUnder`,
  `OfThisProcess_TwoReadsInOneProcess_AreEqual`,
  `OfThisProcess_OnThisMachine_HoldsNeitherTheMachineNorTheUserName`,
  `ToString_AMachine_ReadsAsTheOneLineAReportShows`.
- Mutation-checked before the review: dropping the highest-extended-leaf guard, keeping a name of nothing but
  spaces, guessing `unknown` where neither source answers, leaving the architecture in upper case and putting
  the machine name in the line each fail the tests that pass today (three and three failures).

**Review (T10).** Range `c64f037..c0097eb`: CHANGES REQUIRED, then PASS. The reviewer re-ran the full gate
(`GREEN in 29.8s`), re-ran the look program on this PC and got the same identity, re-derived the four facts
from the code, grepped `src/`, `tests/`, `benchmarks/` and `testmods/` for a host name, user name, OS version,
memory or serial number (none), verified the CI run and its four green jobs, and mutated the production code
five ways (the zero-byte cut, the highest-leaf guard, `Trim()` instead of collapsing spaces, swapped EAX and
EBX, the OS guard removed), each time failing the tests meant to catch it. Its one required finding was that
this record did not exist yet, so it was written: both identities, the commands, the CI URL and the
still-unknown macOS string. On the second pass it checked the record against the evidence files row by row
and required one more correction, taken above: the read's cost was given as 4.5 to 7.9 ms, which was an
earlier pair of runs and not the nine in `tmp/t10/data/`, whose spread is 4.2 to 11.2 ms and splits by build;
and the macOS paragraph now leans on GitHub's own page for the runner's architecture instead of leaving it
open. It judged the extra OS-family guard in boundary, not scope creep.

**Follow-ups noticed** (neither is a task):
- `CpuModel.PrintedBySysctl` lets a `Win32Exception` out of `Process.Start` when `sysctl` is not on `PATH`
  instead of giving T8's chosen message; catching that one exception and carrying its text into what came
  back would close the last case of "a program that cannot be started". Nothing in the repo or CI reaches it
  (`sysctl` ships with macOS), and it is loud either way.
- What `machdep.cpu.brand_string` says on a GitHub macOS runner is still unread, above.

## 2026-12-06: T11: the baseline file, one entry per machine and scenario

`BaselineFile` (`src/Economicon.Cli/BaselineFile.cs`) is the store the verb reads and records through:
`ReadFrom(path)` (no file yet means no baselines), `Of(machine, scenario)` (none when there is no entry) and
`Record(machine, scenario, baseline)`, which refuses a machine and scenario that already has one and
otherwise writes the whole file. `ScenarioBaseline` holds the three stored times in nanoseconds, the units
`ScenarioMeasurement` already reports in. Both are public because `Economicon.Cli` has no
`InternalsVisibleTo` and its tests reach only its public types, as `Machine` and `ScenarioMeasurement` are
(T9, T10). `Economicon.Cli` declares no public API file, so no owner file changed.

### Decision: where the baseline file lives and what format it has (T11, 2026-12-06)
**Options for the format**, each written out with the same six entries (two machines, three scenarios) and
diffed against the same six plus one recorded entry (`tmp/t11/shapes.py`, `git diff --numstat`):

| format | bytes for six entries | lines changed by one recorded baseline |
|---|---|---|
| **JSON Lines, one flat object per line** | 1,317 | 1 added, 0 removed |
| one indented JSON document, an array of entries with a nested machine | 1,995 | 12 added, 0 removed |
| line-based text, tab-separated with a header row | 621 | 1 added, 0 removed |

- *JSON Lines* costs twice the bytes of the tab-separated file because every line repeats the machine's four
  facts, and that is also what makes a line readable on its own and `git grep`-able by scenario or by CPU.
  A field added later (the machine-wide busy share, A6) is one more key on new lines and leaves every reader
  of the other lines alone. The repo already writes and parses this shape (`Economicon.Core/JsonLinesLog.cs`,
  `JsonLinesLogTests`), and `Utf8JsonWriter` escapes whatever the processor reported.
- *One indented JSON document* reads best when a person opens the file whole, and worst in a diff: the
  recorded entry is twelve added lines because the array element and its nested machine object each take
  braces of their own, so a reviewer cannot see at a glance that nothing else moved.
- *Tab-separated text* is the smallest and diffs as well, but it has no escaping of its own.
  `CpuModel.Normalised` (`src/Economicon.Cli/CpuModel.cs`) splits the brand string on `' '` only, so a tab or
  a control byte the processor reported reaches the CPU model unchanged and would silently split or break a
  line. Inventing quoting rules for a format JSON already specifies buys 700 bytes.
- *Reflection-based serialization* is out (goal.md, design principle 8). JSON Lines is written with
  `Utf8JsonWriter` by hand and read with `JsonDocument`, like `ChromeTrace` and `MetricJson`; no type is added
  to `EconJsonContext`, which holds what a verb prints.

**Options for where it lives:** (a) one file for the repo, `benchmarks/baselines.jsonl`; (b) one file per
machine, `benchmarks/baselines/<machine>.jsonl`; (c) one file per suite.
- (a) is one path for the verb to default to and one file in review. Entries are written sorted by machine
  and then scenario, so a machine's baselines sit together and a recording is one added line wherever it
  lands. Two machines recording at once would touch one file, but only the owner records, and a line each
  merges.
- (b) is what asv does ("Putting results from different machines in separate directories makes the results
  trivial to merge"), and it would have to turn the machine's four facts into a file name: the CPU model
  carries spaces and whatever else the processor reported (above), which is a second escaping problem on a
  path, on an OS whose file names reject characters Linux allows.
- (c) splits the engine's suite from a game's, which the suite's own repo already does: a game repo has its
  own file.
- **Finding it:** the file is a path the verb takes, defaulting to `benchmarks/baselines.jsonl` relative to
  the current directory; nothing searches parent folders. Measured this session: `dotnet run --project
  src/Economicon.Cli -- diag` from the repo root wrote its run folder to
  `C:\Users\Trenton\source\repos\economicon--m1-measurement\runs\...`, so a relative path resolves
  against the shell's directory, not the project's. The owner's check step 2 runs from the repo root and
  finds the engine's file; a game or mod repo run from its own root finds its own; a published `econ` with no
  repo around it has no surprise parent to search. The verb's argument is T13's and T17's.

**Sources** (opened this session): asv, *Using airspeed velocity*
(https://asv.readthedocs.io/en/stable/using.html) and *Developer docs*
(https://asv.readthedocs.io/en/stable/dev.html): results are JSON under `results/$MACHINE`, one file per
commit and environment, with the machine's own facts in each file's `params` and the machine list in
`~/.asv-machine.json` outside the repo; it says results "may grow quite large" and suggests separate
repositories or submodules per machine. pytest-benchmark, *Usage*
(https://pytest-benchmark.readthedocs.io/en/stable/usage.html): one JSON file per saved run under a storage
path, default `file://./.benchmarks`, named `counter_NAME.json`; neither page says whether the files are
committed, and neither documents how the path is resolved from another directory. Google Benchmark,
*Benchmark Tools* (https://google.github.io/benchmark/tools.html): `compare.py` takes two files the user
names, with no stored layout at all. (https://iai-callgrind.github.io/iai-callgrind/latest/html/ answered
404, so its named baselines are unread.) None of the three keeps one small committed file per repo, because
none of them is comparing against a baseline a person reviews in a diff; what they share is that the machine
is part of the key and the numbers are JSON.
**Chosen:** **one file, `benchmarks/baselines.jsonl`, JSON Lines, one flat object per line**
(`scenario`, `cpu`, `architecture`, `os`, `logicalProcessors`, `medianNanoseconds`,
`percentile99Nanoseconds`, `maximumNanoseconds`), sorted by machine then scenario, `'\n'` ends, UTF-8
without a byte-order mark. A recorded baseline is one added line; the same entries are the same bytes
whatever order they were recorded in, so a re-written file is no diff.

**Tests** (`tests/Economicon.Cli.Tests/BaselineFileTests.cs`, 16 cases, fast tier). Round trip:
`Record_ABaselineForAMachineAndScenario_ReadsItBackEqual`,
`Record_ABaselineForAMachineAndScenario_WritesOneLineHoldingTheMachineTheScenarioAndTheThreeTimes` (the test
parses the line itself and asserts all eight fields, so the format is held by a test and not a golden file),
`ReadFrom_NoFileYet_HasNoBaselineAndTakesTheFirstOne`, `Of_AMachineOrScenarioWithNoEntry_IsNone` (another
machine, another scenario, and the same PC with another processor count),
`Record_ANewEntry_LeavesEveryOtherEntryAsItWas`,
`Record_TheSameEntriesInEitherOrder_WritesTheSameBytesWithLineFeedEnds`,
`Record_ACpuModelHoldingATab_ReadsItBackUnchanged` (the escaping the format was chosen for). Refusals:
`Record_AnEntryThatIsAlreadyStored_ThrowsNamingTheMachineAndScenarioAndChangesNoByte`,
`ReadFrom_AFileHoldingTwoEntriesForOneMachineAndScenario_ThrowsNamingTheFile`, and
`ReadFrom_AFileThatIsNotTheFormat_ThrowsNamingTheFileAndTheLine` over seven bad lines (not JSON, not an
object, no fields, a missing time, an empty CPU model, no processor, a time below zero), each naming the file
and `line 2`. A file that cannot be read raises `InvalidOperationException`, never an empty set of baselines:
an empty set would read as "no baseline yet" and let a recording write over entries the file still holds.
The red steps: the round trip failed with `Expected: <ScenarioBaseline { MedianNanoseconds = 54600, ... }>
But was: null` before the file was parsed, and both refusals failed with `Expected:
<System.InvalidOperationException> But was: null`. The other ten cases were written after the code they
cover and passed first run; mutation checked instead: with the sort taken out of `Lines()`,
`Record_TheSameEntriesInEitherOrder_...` fails (`Failed: 1, Passed: 15`).

**Decided inside the task, and why:** a stored scenario name is not checked against the `pack:name` shape.
`PackName` is internal to `Economicon.Core`, and making it public for this reads past the goal's grant
(*Owner files this goal may change* covers the scenario API, not a name check); a name that matches no
scenario shows up as a missing baseline, which T12 fails on, so nothing is quietly accepted. A duplicate
entry *is* refused, because `Of` would otherwise answer with whichever line came first.

**Evidence.** `check.ps1` before the task: `GREEN in 4.5s`. After: `GREEN in 4.7s` fast,
`check.ps1 -Full`: `build 1.6s`, `tests (all) 25.4s`, `guard scan 0.9s`, `GREEN in 27.9s`.
**Looked at**, not only the tests: a scratch program against the real store (`tmp/t11/Look`) on this PC,
which recorded three entries under `Machine.OfThisProcess()` and printed the file:

```
{"scenario":"economicon:diag-load","cpu":"AMD EPYC 7763 64-Core Processor","architecture":"x64","os":"linux","logicalProcessors":4,"medianNanoseconds":91200,"percentile99Nanoseconds":240000,"maximumNanoseconds":980000}
{"scenario":"economicon:diag-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":54600,"percentile99Nanoseconds":139500,"maximumNanoseconds":532000}
{"scenario":"testmod:workshop","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":800,"percentile99Nanoseconds":1900,"maximumNanoseconds":4100}
```

read the Ryzen's `diag-load` entry back, answered `none` for the runner's `testmod:workshop`, refused a
second recording with "A baseline for 'economicon:diag-load' on AMD Ryzen 9 9950X3D 16-Core Processor, x64,
windows, 32 logical processors is already stored in '...'. A stored baseline is never written over: the owner
removes the entry and records it again.", and, with `{"scenario":"economicon:broken"}` appended, said
"Cannot read '...' as baselines: line 4 is not a baseline ('cpu' is missing or is not text)." There is no
verb to look through yet; `econ bench` arrives in T13 and this store is what it reads.

**Follow-ups noticed** (neither is a task):
- `BaselinesFolder` (the test's temporary folder, which deletes only files ending in `.jsonl` it finds
  directly inside the folder it made) repeats the shape of `RunsFolder`. If a third one appears, the three
  want one helper that takes the names it is allowed to delete.
- `Record` does not make the folder of the path it writes. `benchmarks/` exists, so nothing in this goal
  reaches it; a game repo recording its first baseline into a folder it has not made yet would get the
  runtime's `DirectoryNotFoundException` instead of a message of ours.
- A `BaselineFile` rewrites the whole file from the entries it read, so one read before another process
  wrote to the same path would drop the lines added meanwhile (the reviewer's finding 1). Nothing reaches it:
  one process records, only the owner records, and a dropped line shows as a removal in the diff. Re-reading
  and re-checking immediately before the write would close it.

**Review (T11).** Range `d2be875..0caab42`: PASS on the first pass, no required finding. The reviewer re-ran
the full gate (`GREEN in 27.2s`), reproduced the decision record's table from `tmp/t11/shapes.py` (1,317 /
1,995 / 621 bytes and 1 / 12 / 1 added lines), opened all four cited pages and found the asv quote verbatim
and the 404 as stated, and mutated the production code nine ways (the sort, `Environment.NewLine` for the
line end, both duplicate checks, skipping malformed lines instead of throwing, the two number bounds, the
empty-text check, the processor count out of the machine key), each caught by the test meant to catch it; one
mutant survived (comparing scenario names by length, which the test data happens not to separate) and it
judged that not worth a test. Its nits: the "generated code against hand-written JSON" axis is dismissed in a
clause rather than weighed (it checked the clause against `ChromeTrace`, `MetricJson` and `EconJsonContext`
and read criterion 1 as met), and ten of the sixteen cases were written after the code they cover, which the
record already discloses; the next task writes its tests first.
T11 passes.

## 2026-12-06 — T12: judge a scenario against its own budget, zero bytes and its baseline

`ScenarioJudgement` (`src/Economicon.Cli/ScenarioJudgement.cs`, 99 lines) takes a `BenchmarkScenario`, the
`ScenarioMeasurement` of one pass and the `ScenarioBaseline` stored for this machine (or none), and answers with
the scenario's name, those two, and a list of failure lines — empty when nothing is wrong. Each of the five
judgements is made and reported, so a report says all that was broken and not only the first thing:

- the median, the 99th percentile and the maximum against the scenario's own `TickBudget`;
- zero bytes, exact, no tolerance (goal.md, *Decisions already made*);
- the median and the 99th percentile against the baseline, at 110 % and 125 % of it;
- a missing baseline is itself a failure ("nothing says whether it got slower"), which is outcome 4's half.

The maximum is held to the scenario's budget alone and never to the baseline: in M0 it swung between 487 and
992 µs on unchanged code (goal.md, *Performance*). The two tolerances are `private const`, so no scenario and
no mod can set them (goal.md, *Moddability*: the regression budget is one engine rule); the scenario API in
`Economicon.Core` gained no member, and the public-API analyzer fails the build if one appears.

**The tolerances are T1's, not new ones.** 110 % and 125 % are what the decision record "the regression
tolerances (T1, 2026-12-06)" settled: 0 of 21,170 quiet judgements fail at 10 % and 25 % against a median-of-5
baseline, and 145 runs in a row pass. Nothing in this task re-opened that; the code comment cites the record.

**Both comparisons are whole-number**, so "exactly at the limit" is exact and not a rounded double:
`(Int128)nanoseconds * 100 > (Int128)baselineNanoseconds * percent` for the baseline, and the budget's
`TimeSpan.Ticks * NanosecondsPerTick` through `Int128` because the longest `TimeSpan` in nanoseconds does not
fit 64 bits.

**Tests** (`tests/Economicon.Cli.Tests/ScenarioJudgementTests.cs`, 13 cases, fast tier, 71 ms).
`Of_TimesWithinTheScenariosBudgetAndItsBaselineAndNoByteAllocated_Passes` (well inside the budget, and exactly
at it), `Of_ATimeOverTheScenariosBudget_FailsNamingTheScenarioAndTheTime` (the median, the 99th percentile, the
maximum, each with the baseline set to the measured numbers so only the budget can break),
`Of_TicksThatAllocated_FailsNamingTheScenarioAndTheBytes`,
`Of_ATimeOverTheRegressionBudgetOfItsBaseline_FailsNamingTheScenarioAndTheTime` (110,001 and 250,001 ns),
`Of_ATimeExactlyAtTheRegressionBudgetOfItsBaseline_Passes` (110,000 and 250,000 ns),
`Of_AMaximumFarOverItsBaselineButWithinTheScenariosBudget_Passes`,
`Of_NoBaselineForThisMachine_FailsAsBaselineMissingAndKeepsItsNumbers`,
`Of_ATimeOverItsBudgetAndBytesAllocated_NamesBoth`. The fixture's baseline (100,000 / 200,000 / 532,000 ns)
puts both regression limits (110,000 and 250,000 ns) well inside the scenario's budget (200 / 400 µs), so a
regression case can never be mistaken for a budget case.

**Mutation check** (`tmp/t12/mutate.py`, `tmp/t12/mutate2.py`): seven mutants, each caught by the test written
for it — the budget's `>` turned `>=` (the "exactly at it" case fails), the baseline's `>` turned `>=` (both
"exactly at the limit" cases), the median tolerance moved to 125 %, the byte check turned `< 0` (two tests),
the maximum held to the baseline as well, only the first failure kept, and the missing-baseline message removed.
Leaving out the missing-baseline branch altogether does not compile (CS8602), so `mutate2.py` removes its
message instead.

**Evidence.** `check.ps1`: `GREEN in 4.9s` fast. `check.ps1 -Full`: `build 1.2s`, `tests (all) 25.3s`,
`guard scan 1.0s`, `GREEN in 27.5s`.
**Looked at**, not only the tests: `tmp/t12/Look`, a Release scratch program that builds the real `diag-load`
scenario, measures it and judges it against the real `BaselineFile`:

```
measured: median 55600 ns, 99th 145200 ns, maximum 498400 ns, 0 hitches, 0 B
machine: AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
--- no baseline for this machine: passes = False
    economicon:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.
--- the baseline this run recorded: passes = True
--- a baseline whose stored median and 99th percentile are half the measured ones: passes = False
    economicon:diag-load: the median of 55600 ns is more than 10 % over its baseline of 27800 ns.
    economicon:diag-load: the 99th percentile of 145200 ns is more than 25 % over its baseline of 72600 ns.
--- a baseline a shade more than a tenth under the measured median, and a maximum a fifth of it: passes = True
--- a scenario over every budget that also allocated: passes = False
    economicon:diag-load: the median of 250000 ns is over its budget of 200000 ns.
    economicon:diag-load: the 99th percentile of 500000 ns is over its budget of 400000 ns.
    economicon:diag-load: the maximum of 2500000 ns is over its budget of 2000000 ns.
    economicon:diag-load: the measured ticks allocated 24 bytes on the tick's thread, where the budget is zero.
    economicon:diag-load: the median of 250000 ns is more than 10 % over its baseline of 55600 ns.
    economicon:diag-load: the 99th percentile of 500000 ns is more than 25 % over its baseline of 145200 ns.
```

The measured median of 55.6 µs sits with T1's 54.6 µs, the owner's check step 4 (halve the stored median →
fail naming `median`) is the third case above, and a maximum a fifth of the stored one passes. There is still no
verb to look through; `econ bench` is T13, and this judgement is what it prints.

**Follow-up noticed** (not a task, the reviewer's one nit): `(Int128)budget.Ticks * TimeSpan.NanosecondsPerTick`
with its "through 128 bits" comment now stands in two places, `ScenarioJudgement.AddIfOverBudget` and
`ScenarioMeasurement.CountLongerThan`; they are the repo's only two `NanosecondsPerTick` sites. One small shared
conversion (a member on `TickBudget`, or an internal helper beside the two) would remove the duplicated line and
comment. Left alone here because `ScenarioMeasurement` is T9's file and outside this task's diff; T14, which
brings `diag-load` into the suite, is the moment for it.

**Review (T12).** Range `21736dc..a8a57fc`: PASS on the first pass, no required finding. The reviewer re-ran
the full gate (`GREEN in 27.4s`), confirmed the range is two added files and 250 lines with no owner file,
`PublicAPI.*.txt`, package or existing test touched, mutated three of the comparisons itself with `sed` and saw
the right tests fail, recomputed both regression limits by hand from the fixture, checked the 110 / 125 constants
against T1's record, and confirmed `Economicon.Core`'s declared public API lists no tolerance member. Its one nit
is the duplicated nanosecond conversion above.
T12 passes.

## 2026-12-06 — T13: the verb `econ bench <suite>`, every scenario of the suite run and reported

Start commit `08b1fc7`. A session was interrupted part-way through this task: commit `060fbca` ("feat: econ
bench <suite> runs a suite and reports every scenario") held the verb and its ten tests, and one line was
left in the working tree — mutant 1 of `tmp/t13/mutate.py` (the suite's scenarios sorted by name), whose
`finally` restore never ran. It is a mutant, not a change: T7's rule 1 is that a suite's scenarios run in a
fixed order, the engine's as its suite lists them and then the ones handed in, in the order they were handed
in, because a baseline belongs to a scenario at its place in its suite (A8). The test
`Bench_ASuiteOfTwoScenariosWithinTheirBudgetsAndBaselines_...` hands two scenarios in the other way round
and asserts that order, and it is the test that failed with the line in. Reverted with
`git checkout -- src/Economicon.Cli/Program.cs`, and the whole mutation run repeated below.

### Decision: the suite names and how a suite gets its scenarios (T13, 2026-12-06)
**Options:**
- (a) *A suite is a pack*: the part of a scenario's `pack:name` before the colon. `econ bench economicon`
  runs the scenarios the engine brings, `econ bench testmod` a mod's. Nothing is declared and nothing is
  registered: the names already carry the grouping, and `BenchmarkScenario` has already refused a name that
  is not `pack:name` (T9). A mod cannot add to the engine's suite by accident, because its scenario's name
  carries its own pack, which is M0's reason for namespacing metric names.
- (b) *A suite is an object of its own* that lists scenario names, so one scenario can be in several suites
  (BenchmarkDotNet's categories, `dotnet test --filter`). It buys grouping nothing in this goal asks for —
  the engine has one suite and a mod has one — at the price of a second public type a modder must reach and
  of a way for a mod to add to a suite it does not own. goal.md: "No hooks, callbacks or options are added
  for modders."
- (c) *No suites*: `econ bench` runs every scenario there is. goal.md's verb is `econ bench <suite>`, and
  with a game, the engine and a mod all handing scenarios in, one run would mix three sets of numbers and
  one slow mod scenario would be in the way of every engine run.
**Sources:** goal.md (*Decisions already made*: "Scenario names are namespaced `pack:name`, as metric names
have been since M0"; the verb is `econ bench <suite>`); T7's record, rules 1 and 4, and A8; `PackName`
(`src/Economicon.Core/PackName.cs`), the check `BenchmarkScenario` already makes. No new source was needed:
this is the goal's own naming, not a mechanism with prior art to weigh.
**Chosen:** (a). The suite is the pack, read as `Name[..Name.IndexOf(':')]`, and a run keeps the scenarios
of that pack alone (`Bench_ASuite_RunsTheScenariosOfThatPackAlone`). **How a suite gets its scenarios:**
those the engine brings first, in the order the engine lists them (T14 adds the first of them,
`economicon:diag-load`; today the engine brings none), then those handed in-process to the new `Program.Run`
overload, in the order they were handed in, as a mod's workload is handed to `econ diag` today. A pack no
scenario belongs to is an unknown suite: exit 2, naming the suites there are, nothing measured and no file
written.

### Decision: how the in-process entry is handed the clock, the machine and the baseline file's place (T13, 2026-12-06)
**Options, the entry:** (a) a new `Program.Run(args, output, error, time, machine, params
ReadOnlySpan<BenchmarkScenario> scenarios)` beside the existing `Run(..., params ReadOnlySpan<DiagWorkload>
mods)`, falling through to it for every command but `bench`; (b) one overload taking both mods and scenarios:
two `params` are not allowed, so the mods of every `diag` test would become an explicit array and T13's note
("the existing `Program.Run` overloads and every `diag` test stay as they are") would be broken; (c) a
`BenchOptions` object: a type whose only caller is a test.
**Options, the machine:** (d) read it where the program starts and hand it to every command, as T7's record
(d) has the not-optimised fact read; (e) read it in the `bench` arm alone. `Machine.OfThisProcess` throws
`InvalidOperationException` where a fact cannot be read (A12), so (d) would stop `econ info` and `econ diag`
on a machine whose CPU model is unreadable, for a fact neither of them uses.
**Options, the baseline file's place:** (f) a command-line argument, `--baselines <file>`, defaulting to
`benchmarks/baselines.jsonl` relative to the current directory (T11's record: "The verb's argument is T13's
and T17's"); (g) a parameter of the `Run` overload: then the tests would reach a path the owner's command
line cannot, and T17's recording would still need an argument; (h) an environment variable: static mutable
state (principle 4) that parallel fixtures would share.
**Sources:** `src/Economicon.Cli/Program.cs` as it stood (the `diag` overload and `DiagWorkload`), T7's
record (the clock is the `TimeProvider` the host hands in, read around each tick), T11's record (the file is
a path the verb takes, nothing searches parent folders), A4 (the verb's tests hand in a fake clock, a machine
of their own and a baseline file in a temporary folder), A12 (the four facts, and that a fact may not be
readable).
**Chosen:** (a), (e), (f). The clock stays the `TimeProvider` the host hands in — `Main` hands
`TimeProvider.System`, a test its `FakeClock` — so the measured times are exact on every machine and nothing
in `Economicon.Core` reads a clock. The machine is read in the `bench` arm, where a run that needs it fails
with its own message. The baseline file is `--baselines <file>`, so the tests go through the same argument
parsing the owner's command does, and a game or mod repo run from its own root finds its own file.

### Decision: the layout of the text report (T13, 2026-12-06)
**Options:**
- (a) *A header, a line per scenario, the reasons indented under it, a footer.* The header is the command,
  the machine and the full path of the baseline file; each scenario is `ok` or `FAILED` in a fixed
  eight-column field, its name, then median, 99th percentile, maximum, hitches and bytes; each reason the
  judgement gave is a line indented by that same eight columns, so it sits under the name; the footer counts
  the scenarios, passed and failed. One scenario is one line, so two scenarios' numbers line up for the eye
  without any width pass, `FAILED` is at a line's start for a search, and the five numbers are in the order
  goal.md lists them.
- (b) *A table with a column per number, widths measured over the results first.* It has to hold every
  result before printing the first line, which is the opposite of printing a scenario as soon as it is
  measured (a run of the engine's suite takes seconds a scenario), and a mod's long `pack:name` widens every
  column.
- (c) *A block per scenario, a number a line.* Six lines a scenario: nothing lines up, and the owner's check
  step 2 stops fitting on a screen.
**Sources:** goal.md, *Done when* ("prints, per scenario: median, 99th percentile and maximum tick time,
the hitch count, and the bytes allocated on the tick's thread") and *How the owner will check it* step 2 and
step 4 (exit 1 "naming `diag-load` and `median`"); the failure lines are `ScenarioJudgement`'s own, written
in T12 and not re-worded here; `econ diag`'s two-line report (`Program.Diag`), the only report in the repo
to be consistent with.
**Chosen:** (a). Times are nanoseconds throughout — the clock's own integer units converted once, in whole
numbers (T7) — and the unit is on every number, because a bare number with the unit in a header is the kind
of thing that gets read as microseconds. Nothing in the line is culture-dependent: `InvariantGlobalization`
is `true` for every project (`quality/Economicon.props`), and the numbers are plain `long`s with no
grouping. `--json` is T16's and prints the same numbers.

### What was built
`econ bench <suite> [--baselines <file>]` in `src/Economicon.Cli/Program.cs` (+118 lines, no new file): the
`bench` arm of `Run`, the new `Run` overload above, `Bench` (the arguments), `RunSuite` (the pass over the
suite), `Report` (a scenario's line and its reasons), `SuiteOf` and `SuiteNames`. One `econ bench` is one new
process and one pass over the suite, each scenario made new for its pass and run through T9's
`ScenarioMeasurement.Of` and judged by T12's `ScenarioJudgement.Of` — the verb itself holds no measuring, no
judging and no tolerance of its own. A failed scenario does not stop the pass: every scenario of the suite is
run and reported, and the exit code is 0 when all passed and 1 when one did not. The unknown-command message
now lists `bench`, so the expectation in `DiagCommandTests.UnknownVerb_ListsTheCommands` and in
`EconProcessTests.UnknownVerb_ExitsTwo_...` changed with it (T13's note allows exactly that; no other
existing test moved, and no owner file was touched).

**Ahead of T15, on purpose:** `Bench` cannot parse `<suite>` without deciding what an argument it does not
know does, and `RunSuite` cannot run a suite without deciding what a suite nothing belongs to does; both are
exit 2 here, with tests. T15 keeps the rest of its criteria: a baseline file that cannot be read (exit 3) and
a build that is not optimised.

**Tests** (`tests/Economicon.Cli.Tests/BenchCommandTests.cs`, 254 lines, 10 cases, fast tier, 110 ms). A fake
clock, a machine of the test's own (`Fake CPU 1 GHz, x64, linux, 4 logical processors`) and a baseline file in
a temporary folder the fixture deletes (A4; `BaselinesFolder`, T11):
`Bench_ASuiteOfTwoScenariosWithinTheirBudgetsAndBaselines_PrintsEachOnesNumbers_AndExitsZero` (the whole
report, line for line, with the two scenarios handed in the other way round so the order rule is held to),
`Bench_AScenarioWithNoBaselineForThisMachine_PrintsItsNumbers_SaysTheBaselineIsMissing_AndExitsOne`,
`Bench_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_ExitsOne_NamingTheScenarioAndItsMedian` (and the second
scenario of the suite still reported `ok` against its own baseline),
`Bench_AScenarioOverItsOwnBudget_ExitsOne_NamingIt_AndCountsItsLongTicksAsHitches`,
`Bench_AScenarioThatAllocates_ExitsOne_NamingItAndTheBytes`,
`Bench_ASuite_RunsTheScenariosOfThatPackAlone`, `Bench_ASuiteNoScenarioBelongsTo_ExitsTwo_...` and
`Bench_WithAnArgumentItDoesNotKnow_ExitsTwo_...` (three cases). The scenarios are built from the fake clock:
100 ticks of 50 µs, and 99 of 10 µs with one of 100 µs, so a scenario's median, 99th percentile and maximum
are three different numbers in the report and cannot be confused.

**Mutation check** (`tmp/t13/mutate.py`, `tmp/t13/mutate2.py`): eleven mutants of the verb, each caught by
the test meant to catch it — the suite's scenarios sorted instead of kept in the order handed in (1 failure),
no suite filter (2), a failed scenario exiting 0 (4), the failure reasons not printed (4), every verdict
printed `ok` (3), `--baselines` ignored and the default file read (3), an unknown suite exiting 0 (1), an
unknown argument exiting 0 (3), and the footer counting every scenario as passed (2). Two of the eleven do
not build as `mutate.py` writes them (an unused `private const` is a build error here, IDE0051), so
`mutate2.py` writes those two so that the constant is still read and the behaviour still broken; both are
caught. No mutant survived. The scripts rewrite `Program.cs` with CRLF where the repo keeps LF
(`.gitattributes`), so the file was restored with `git checkout --` after them, not left as python wrote it.

**Evidence.** `check.ps1` fast: `GREEN in 4.9s`.

**Looked at, not only the tests.** The real `econ` first: `dotnet run -c Release --project src/Economicon.Cli
-- bench engine` prints `Unknown suite 'engine'. Suites: none` and exits 2 (the engine brings no scenario
until T14), and `-- benhc` prints `Unknown command 'benhc'. Commands: bench, diag, info` and exits 2. Then
`tmp/t13/Look`, a throwaway Release program (not committed, A3) that hands the real `Program.Run` overload
two scenarios of its own, the real `TimeProvider.System`, this PC read by `Machine.OfThisProcess` and a
baseline file under `tmp`, so the whole verb runs with nothing faked (`tmp/t13/look.txt`):

```
### 1. no baseline yet
econ bench look on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: C:\...\tmp\t13\Look\bin\Release\net10.0\look-baselines.jsonl

FAILED  look:spin: median 9600 ns, 99th percentile 11100 ns, maximum 14800 ns, hitches 0, bytes 0
        look:spin: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.
FAILED  look:spin-less: median 2800 ns, 99th percentile 3900 ns, maximum 6200 ns, hitches 0, bytes 0
        look:spin-less: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.

2 scenarios: 0 passed, 2 failed.
exit code: 1

### 2. a baseline recorded from a measured pass of each (as T17 will do)
{"scenario":"look:spin","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":9600,"percentile99Nanoseconds":11100,"maximumNanoseconds":16300}
{"scenario":"look:spin-less",...,"medianNanoseconds":2800,"percentile99Nanoseconds":4200,"maximumNanoseconds":8600}

ok      look:spin: median 9600 ns, 99th percentile 11100 ns, maximum 17700 ns, hitches 0, bytes 0
ok      look:spin-less: median 2400 ns, 99th percentile 2800 ns, maximum 5900 ns, hitches 0, bytes 0

2 scenarios: 2 passed, 0 failed.
exit code: 0

### 3. the stored median of look:spin halved
FAILED  look:spin: median 9200 ns, 99th percentile 10100 ns, maximum 13100 ns, hitches 0, bytes 0
        look:spin: the median of 9200 ns is more than 10 % over its baseline of 4800 ns.
ok      look:spin-less: median 2400 ns, 99th percentile 2800 ns, maximum 6400 ns, hitches 0, bytes 0

2 scenarios: 1 passed, 1 failed.
exit code: 1

### 4. a suite nothing belongs to, and an argument it does not know
Unknown suite 'nosuch'. Suites: look                                    exit code: 2
Usage: econ bench <suite> [--baselines <file>]. Got: econ bench look --baselnies C:\...  exit code: 2
```

That is the owner's check steps 2 and 4 on a real clock and a real machine (step 2's suite is T14's and
step 4's halving is done here by the program itself), with `0 bytes` on the tick's thread in every pass and
the scenarios kept in the order they were handed in. The look program runs three passes in one process, which
a real `econ bench` never does (T7's rule 2): that is why its `look:spin` median reads 9600, then 9600, then
9200 ns. The verb itself does one pass.

**Follow-ups noticed** (none is a task):
- `Bench` matches its arguments positionally (`[suite]`, `[suite, "--baselines", file]`), while `Diag` walks
  them in a loop so `--json` and `--runs` may come in any order. T16 adds `--json` to `bench`: at three
  options the positional patterns stop paying, and that is the moment to give `bench` the same loop.
- The machine is read in the `bench` arm and T7's not-optimised fact is to be read where the program starts
  (T15). Two facts about the host read in two places; T15 can settle whether both belong in one reading that
  only `bench` asks for.
- `RunSuite` reads the baseline file after it has checked the suite, so an unknown suite never touches the
  file. T15's exit 3 for a file that cannot be read has to keep that order.

**After the review, one nit taken** (finding 3, readability): the long tick of
`TenMicrosecondTicksAndOneLongOne` was written as the literal `tick == 109`. The two tick counts every
scenario of the fixture uses are now named constants (`WarmUpTicks = 10`, `MeasuredTicks = 100`) and the long
tick is `LastTick = WarmUpTicks + MeasuredTicks - 1`, so `ScenarioOf` no longer takes `measuredTicks` from
each caller. Two mutants say what the tests hold and what they do not: `LastTick` moved to the *second*-last
measured tick is **not** caught (all 10 cases pass — the distribution is the same 99 of 10 µs and one of
100 µs wherever in the measured window the long tick falls, so which measured tick it is was never the
point), while `LastTick` moved into the warm-up **is** caught
(`Bench_ASuiteOfTwoScenariosWithinTheirBudgetsAndBaselines_...` fails: with the long tick warmed away the
maximum reads 10000 ns, not 100000 ns). The name now says the property the test does rely on — the long tick
is a measured tick, the last one. `check.ps1 -Full`: `GREEN in 27.6s`.

Findings 1 and 2 are not T13's and were left for the task that owns them, as the reviewer marked them: the
default baseline file `benchmarks/baselines.jsonl` is pinned by no test, because the only one-argument case
exits 2 before the file is read (T17's recording tests run the verb for real and can assert the path the
header prints); and `Machine.OfThisProcess()` is read in the `bench` arm before `Bench` parses the arguments,
so on a machine whose CPU model cannot be read `econ bench --nonsense` would throw instead of exiting 2
(T15's first criterion, and A12's exit 3 for that fact, are both T15's — progress.md already listed the
placement of that reading as a follow-up for T15 above).

**Review (T13).** Range `08b1fc7..cbcf5ea`: PASS on the first pass, no required finding. The reviewer ran the
full gate itself (`GREEN in 27.2s`), re-derived the fake clock's arithmetic (`Advance(len - 1)` plus the
microsecond the reading itself costs, so a 50 µs tick reads 50000 ns) and the nearest-rank 99th percentile
index (`(((100 * 99) + 99) / 100) - 1 = 98`), ran the real `econ bench` three ways (`bench engine`, `bench`
and a run with an extra argument: all exit 2 with the messages progress.md claims), and wrote two mutants of
its own — the exit code always 0 (4 of 10 tests fail, caught) and the default baseline path changed (nothing
fails, finding 1 above). It confirmed that no owner-controlled file was touched (`Economicon.Cli` has no
`PublicAPI.*.txt`, so the new public `Run` overload needs no grant), that only the two expectation strings
T13's note allows changed and that the commit says so, that the three decision records each weigh at least
two real options, and that the regression budget is still unreachable from outside
(`MedianPercentOfBaseline` and `Percentile99PercentOfBaseline` stay private to `ScenarioJudgement`), so the
moddability rule holds. Its three findings are a nit and two follow-ups, handled above. T13 passes.

## 2026-12-06 — T14: `diag-load` is the first scenario of the engine's suite

### Decision: the name `diag-load` takes in `pack:name`, and the name of the suite that holds it (T14, 2026-12-06)
**Options:**
- (a) `engine:diag-load`, suite `engine`. The pack is what the scenario comes from, and this one comes from
  the engine itself; `econ bench engine` reads as "benchmark the engine". A game's or a mod's scenarios are
  `tradegame:...` and `testmod:workshop` beside it, so the suite says whose scenarios ran and nothing else
  has to be invented to tell them apart.
- (b) `diag:diag-load`, suite `diag`. The load's metric series are already `diag:system0.series0` since M0, so
  the pack would match the metrics. But the suite is a home for every later scenario of the engine (a world's
  tick, the schedule, jobs in `m1-jobs`), and none of those is a diagnostic: they would either be misfiled
  under `diag` or need a second engine suite. `diag` also reads as the verb `econ diag`, which is a different
  thing, and the name stutters.
- (c) `econ:diag-load`, suite `econ`. `econ` is the program that runs a suite, not a pack anything comes from;
  a mod's scenario would then look like it belonged to the CLI.
**Sources:** `docs/design/2026-12-04-engine-design.md` line 424 (`econ bench <suite>`); goal.md,
*Decisions already made* ("Scenario names are namespaced `pack:name`, as metric names have been since M0")
and *Moddability* (`testmod:workshop` is a mod's scenario name); `.claude/rules/moddability.md`
(*Stable, namespaced identity*); T13's `Program.SuiteOf`, which already makes a suite the pack part of a
scenario's name, so choosing the name chooses the suite; the metric names in `src/Economicon.Cli/DiagLoad.cs`
(`SeriesName`).
**Chosen:** (a). `engine:diag-load`, suite `engine`, run as `econ bench engine`. The scenario keeps the name
`diag-load` the owner's goal and M0 use; only the pack in front of it is new.

### Decision: how a pass's parts are kept, and how a test counts the ticks that really ran (T14, 2026-12-06)
**Options:**
- (a) The suite keeps what the latest pass made (its profiler and its metric sampler) and the ticks are read
  as `Profiler.ZonesClosed / DiagLoad.ZonesPerTick`. Exact, adds nothing to the measured tick (the thousand
  zones a tick opens are counted anyway), and gives the sampler somewhere to be disposed: the runtime holds a
  sampler's meters in a process-wide list until it is (`MetricSampler`, its own comment), and the old
  benchmark program disposes its sampler for that reason.
- (b) The log's stream handed in by the caller (`Stream.Null` for the verb, a `LineCountingStream` for a
  test) and the ticks read as the lines divided by the hundred each tick writes. Measured against the code:
  `LineBuffer.Capacity` is 64 KB and a benchmark pass never flushes (nothing calls `JsonLinesLog.Flush`, as
  in the old benchmark program), so the last partial buffer — up to about 590 lines of this load — never
  reaches the stream and the count is short by an unknown number of ticks. Not exact, so not a count a test
  can assert.
- (c) A tick counter wrapped around `DiagLoad.RunTick`. Exact, but then the scenario's tick is a wrapper and
  not `DiagLoad.RunTick`, which this task's own criterion and T19's comparison of the two harnesses rest on,
  and it puts work inside the measured region for a test's sake.
**Sources:** `src/Economicon.Core/LineBuffer.cs` (`Capacity = 64 * 1024`, `Flush` only on a full buffer or an
explicit flush), `src/Economicon.Core/MetricSampler.cs` (the meter list and `Dispose`),
`benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs` (`using var metrics`), `src/Economicon.Core/Profiler.cs`
(`ZonesClosed`), and the real runs below.
**Chosen:** (a). `EngineSuite` is the suite and holds its latest pass, so `DiagLoadTicksRun` is an exact count
read after the run and the pass's sampler is disposed with the suite. The verb disposes the suite after the
pass (`Program.BenchTheEnginesSuite`), and starting a scenario a second time disposes the pass before it.

### What was built
`src/Economicon.Cli/EngineSuite.cs` (new, 66 lines): the suite `engine`, its one scenario
`engine:diag-load` — 10,000 measured ticks after 100 warm-up ticks (A9: the warm-up stays at M0's 100), the
owner's budget of median 200 µs, 99th percentile 400 µs, maximum 2 ms, handed in with the scenario — and
`DiagLoadTicksRun`. The scenario's tick is `DiagLoad.RunTick` itself, started on a profiler and a metric
sampler with rings of 4,096 and a log that writes to `Stream.Null`, the three the old benchmark program uses,
so the two harnesses measure the same tick. `Program`'s `bench` arm now hands the verb
`new EngineSuite().Scenarios()` through `BenchTheEnginesSuite` (where `Machine.OfThisProcess()` is still read,
A12), and disposes the suite after the pass. `EngineSuite` is public for the same reason `DiagLoad` is: the
tests run it. `Economicon.Cli` declares no public API file, so no owner file changed.

**Tests** (`tests/Economicon.Cli.Tests/EngineSuiteTests.cs`, 2 cases, and `StandingClock.cs`, a clock whose
every timestamp is the same):
- `Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget` (fast tier, 2 ms): the suite holds exactly
  `engine:diag-load`, at 100 warm-up and 10,000 measured ticks, with that budget on the scenario.
- `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated` (`[Category("Slow")]`,
  0.9 s in a Debug build here): the verb, in-process, on the engine's suite with a standing clock and a
  baseline file of its own. The report holds
  `ok      engine:diag-load: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0`,
  `DiagLoadTicksRun` is 10,100 and the exit code is 0. The standing clock is what keeps the test off the
  runner's speed: every tick reads as no time at all and the stored baseline is the same nothing, so what the
  test asserts is that every tick of the pass ran, that the pass allocated nothing, and that the verb reported
  the scenario.
- The bugs they catch: a scenario at the wrong size or budget, or under another name (the fast case); a tick
  that is not the load's, a pass that stops early, a warm-up that is not run, and a tick that allocates (the
  slow case, through the count and the report line).

**Evidence.** `check.ps1`: `GREEN in 4.5s`. `check.ps1 -Full`: `GREEN in 28.2s` (27.6s before T14: the slow
case adds about 0.9 s and the gate's own figure moved by less than a second).
`benchmarks/Economicon.Benchmarks` and its tests are untouched and green in both.

**Looked at, not only the tests.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine` on
this PC (AMD Ryzen 9 9950X3D, Windows, 32 logical processors), which is the owner's check step 2 without a
baseline yet:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: C:\...\economicon--m1-measurement\benchmarks\baselines.jsonl

FAILED  engine:diag-load: median 56000 ns, 99th percentile 140500 ns, maximum 539700 ns, hitches 0, bytes 0
        engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.

1 scenario: 0 passed, 1 failed.
exit code: 1
```

Every number is inside the owner's budget (200 µs / 400 µs / 2 ms), nothing allocated, no hitch, and the only
failure is the missing baseline, which T17 records and T19 commits. No file was written: `git status` was
clean after the run.

**The two harnesses, back to back, three times each** (Release, this PC; the old program first, then the verb):

| | old program | `econ bench engine` |
|---|---|---|
| median | 55.7, 55.7, 55.8 µs | 55.7, 56.1, 55.4 µs |
| 99th percentile | 144.1, 143.4, 141.3 µs | 144.4, 144.5, 145.1 µs |
| maximum | 757.5, 623.3, 495.4 µs | 815.0, 545.5, 525.7 µs |
| bytes on the tick's thread | 0 | 0 |

The medians differ by at most 0.7 % and the 99th percentiles by at most 2.7 %, far inside the provisional
10 % of goal.md; the maximum swings as M0 said it does, which is why it is held to the budget and not to a
baseline. This is T19's *Done when* item in miniature, taken here because it is the one thing that says the
new harness measures the same tick as the trusted one; T19 does it properly with its 20 runs.

**Follow-ups noticed** (none earns a task):
- `src/Economicon.Cli/Economicon.Cli.csproj` sets `<ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>`,
  so the real `econ bench` measures with background collection on — the very setting T2 and T4 found can add
  up to 8 KB nobody allocated to a thread's byte count, and which `Allocation.Measure` refuses outright
  (progress.md, T2 experiment 2, and T4). `ScenarioMeasurement` reads the counter without that check, so a
  zero-byte judgement in the verb could in principle fail for nothing. Six real passes above read exactly 0
  bytes, and a pass of `diag-load` allocates nothing itself, so nothing in it provokes a collection. T19's 20
  runs in a row are where this would show; if it ever does, the question is the owner's, because turning
  background collection off in `econ` changes how the shipped CLI collects.
- `EngineSuite.DiagLoadTicksRun` is the suite's only window on a pass, and it is named for one scenario. When
  the engine's suite holds more than one (the later M1 children), that is the moment to let a pass be read by
  scenario instead of by name.

**After the review, the one required finding taken** (finding 1, tests): nothing proved that the verb gets
its suite from the engine. The reviewer unhooked the `bench` arm (back to `scenarios: default`, with
`BenchTheEnginesSuite` deleted) and all 104 `Economicon.Cli.Tests` still passed, because `EngineSuiteTests`
handed `engine.Scenarios()` to the overload that takes scenarios — so `econ bench engine` could have printed
`Unknown suite 'engine'. Suites: none` with the suite green. Now
`Bench_ASuiteNothingBelongsTo_NamesTheEnginesSuiteAsTheOneTheVerbRuns` (fast tier) calls the production
overload `Program.Run(["bench", "nosuchsuite"], output, error, clock)` with nothing handed in and asserts
exit 2 with `Unknown suite 'nosuchsuite'. Suites: engine`: it measures nothing and writes nothing. Re-run with
the same mutant, it fails (`But was: "Unknown suite 'nosuchsuite'. Suites: none"`). `check.ps1 -Full`:
`GREEN in 27.7s`.

Finding 2 was a nit the reviewer did not block on: `StartDiagLoad` disposes the pass before it, which nothing
in the repo reaches because the verb makes a new suite per run. The line stays — it is what keeps a reused
suite from leaking a sampler's meters — and its comment now says that nothing reuses a suite today.

**Review (T14).** Range `ba4af00..f57f24d`: CHANGES REQUIRED on the first pass, PASS on the second. The
reviewer ran the full gate itself (`GREEN in 28.1s`, then `GREEN in 30.3s`), re-derived the exact tick count
(100 + 10,000 ticks times `DiagLoad.ZonesPerTick`, divided back), checked object for object that the measured
tick is the same work the old program runs (same profiler, sampler, ring of 4,096 and `Stream.Null`, same
tick numbering, same placement of the byte-counter reads), reproduced the real run on this PC (median 55500
ns, 99th percentile 138300 ns, maximum 508500 ns, 0 bytes, only the missing baseline failing, nothing
written) and the old program beside it (55.6 µs, 0 B), and confirmed the two decision records' facts in
`LineBuffer` and `MetricSampler`. Its mutants killed the fast case on any change to the name, the warm-up,
the measured count or any budget field, and the slow case on a tick that is not the load's, a warm-up that is
not run, a pass that stops early and a tick that allocates. Its one required finding — the wiring from the
verb to the engine's suite was untested — is the test added in `f57f24d`, and it re-ran its own mutant
against it (`Failed: 1, Passed: 104`). It also confirmed the new test is not a duplicate of
`BenchCommandTests.Bench_ASuiteNoScenarioBelongsTo_...` (that one goes through the scenario-taking overload,
this one through the production suite list) and that no owner-controlled path was touched. T14 passes.

## 2026-12-06 — T15: `econ bench`'s exit codes 2 and 3, and a build that is not optimised

Start commit `0e1e449`.

### Decision: how the host's two facts reach the verb, and in what order they are read (T15, 2026-12-06)
**Question:** T8's record has the machine read for `bench` alone and exit 3 when a fact cannot be read; T7's
record has the not-optimised fact read where the program starts and handed in. T13 left both as a follow-up:
"Two facts about the host read in two places; T15 can settle whether both belong in one reading that only
`bench` asks for." How are they handed in, so that a usage error is still a usage error on a machine whose
CPU model cannot be read, and so that a test can reach exit 3?
**Options:**
- (a) *One value, `BenchmarkHost(Machine, UnoptimisedAssembly)`, read through a `Func<BenchmarkHost>` the verb
  is handed.* One concept with a name and one reading, as T13's follow-up asked for. Deferring it is what
  makes the order decidable at all: the verb reads the host only after the command line and the suite hold
  up, so `econ bench --nonsense` and `econ bench nosuchsuite` exit 2 on a machine no baseline can be kept for
  (T13's finding 2), and a test can hand in a reading that really fails — `Machine.Of("arm64", "linux", 4,
  null, null)`, the production reader on the one machine that answers neither CPUID nor `sysctl`, which
  throws the real message. `Main` hands in `BenchmarkHost.OfThisProcess`, nothing more.
- (b) *Two parameters, `Machine machine` (as T13 had it) and `string? unoptimisedAssembly`.* A `Machine`
  value cannot fail to be read, so the exit-3 path would be reachable only on an unsupported machine and
  untestable; and `Main` would have to read the machine before the arguments are parsed, which is exactly
  what makes `econ bench --nonsense` throw today. Six parameters and a `params` span, one of them a bare
  `string?` a caller has to be told the meaning of.
- (c) *Read both inside the verb* (`Machine.OfThisProcess()` and the assembly marks where `RunSuite` runs).
  Nothing could be handed in, so every test of exit codes 0 and 1 would be judged on the real machine and
  would read `econ` as unoptimised in the fast gate's Debug build: A4 and T7's (d) both rule it out.
**Sources:** this goal's own records — T7's *what the verb does in a build that is not optimised* (option
(d): read where the program starts, handed in beside the clock, never read inside the verb), T8's *a fact
that cannot be read* (exit 3, read once and only for `bench`), T13's *how the in-process entry is handed the
clock, the machine and the baseline file's place* and its two open findings, and A4. No external source: this
is the goal's own plumbing, not a mechanism with prior art to weigh. The reading itself was decided with
evidence in T7 (`DebuggableAttribute.IsJITOptimizerDisabled`, BenchmarkDotNet's validator, the six measured
builds).
**Chosen:** (a). The order is: the command line, then the suite, then the host, then the baseline file, then
the pass. A usage error never reads the host or the file; a host that cannot be read never opens the file;
nothing is measured or written in any of them. The two reads that can fail (`Machine.Of`,
`BaselineFile.ReadFrom`) each name what they could not read and where, so the verb prints that message and
exits 3 without adding a word of its own.
**Not decided here:** the order between the not-optimised check and the baseline read (the check comes
first, and no test pins that); whether a mod's own assembly is read for the mark. T7's rule names "the
assembly a scenario came from", and a `BenchmarkScenario` does not carry its assembly; whoever hands a
scenario in also hands in the host, so a mod's host can add its own anchor. Listed as a follow-up for T18.

### What was built
- `src/Economicon.Cli/BenchmarkHost.cs` (49 lines, new): the record `BenchmarkHost(Machine, string?
  UnoptimisedAssembly)`, `OfThisProcess()` (this machine and the mark on `econ` and `Economicon.Core`) and
  `UnoptimisedAmong(params ReadOnlySpan<Type> anchors)` — the first of those assemblies whose
  `DebuggableAttribute.IsJITOptimizerDisabled` is true, each reached through a type it defines and never by
  name, an absent mark counting as optimised (T7: every NativeAOT binary).
- `src/Economicon.Cli/Program.cs`: the bench `Run` overload takes `Func<BenchmarkHost>` where it took
  `Machine`; `Main`'s path hands it `BenchmarkHost.OfThisProcess`. `RunSuite` now checks the suite, then
  reads the host (exit 3 on a fact it cannot read), then refuses a build that is not optimised (exit 2,
  naming the assembly and `-c Release`), then reads the baseline file (exit 3 on a file it cannot read as
  baselines), and hands the pass to the new `MeasureSuite` — the split MA0051 asked for at 63 lines. The
  filter over the suite's scenarios became `ScenariosOfTheSuite`.

**Exit codes, all four of design §9 now reachable:** 0 every scenario passed, 1 a scenario failed, 2 a usage
error *or* a build that is not optimised (goal.md's default), 3 a fact the run needs and cannot read.

### Tests
`tests/Economicon.Cli.Tests/BenchmarkHostTests.cs` (new, 3 cases, fast tier): `UnoptimisedAmong` is none for
an assembly the runtime ships optimised (`typeof(object)`); over `econ` and `Economicon.Core` it is `econ` in
a Debug build and none in a Release one, and `OfThisProcess` reads the same two — both written against one
`#if DEBUG` constant, so the pair runs in the fast gate's Debug build *and* the full gate's Release build and
asserts the opposite answer in each (T7's (d) asked for exactly that). Run both ways on purpose:
`dotnet test ... --filter BenchmarkHostTests` and the same with `-c Release`, `Passed: 3` each.

Six cases added to `BenchCommandTests` (fast tier), each handed the fake clock, a host of its own and a
baseline file in a temporary folder (A4): `Bench_WithNoSuite_ExitsTwo_WithTheUsageLine_AndMeasuresNothing`,
`Bench_AUsageErrorNamingABaselineFile_WritesNoFile`,
`Bench_ABuildThatIsNotOptimised_ExitsTwo_NamingTheAssembly_AndMeasuresNothing`,
`Bench_ABaselineFileThatCannotBeRead_ExitsThree_NamingTheFileAndTheLine_AndMeasuresNothing`,
`Bench_AMachineFactThatCannotBeRead_ExitsThree_NamingTheFact_AndMeasuresNothing` and
`Bench_AnUnknownSuiteOnAMachineThatCannotBeRead_ExitsTwo_NamingTheSuite`. The last two hand in the
production reader on a machine it cannot read — `Machine.Of("arm64", "linux", 4, null, null)` — so the
message asserted is the one `Machine.Of` really writes, not a fake. The nine existing calls to the bench
overload (eight here, one in `EngineSuiteTests`) now pass a host instead of a machine; no expectation of an
existing test changed.

**Red, before the code:** `Failed: 4` of 16 — the two exit-3 cases and
`Bench_AnUnknownSuiteOnAMachineThatCannotBeRead_...` with `InvalidOperationException` out of `RunSuite`, and
the not-optimised case `Expected: 2, But was: 1`. `BenchmarkHostTests` was first run against a stub that
names the first anchor's assembly without reading any mark: `Failed: 2` of 3.

**Mutation check** (`tmp/t15/mutate.py`, `tmp/t15/mutate2.py`, not committed — A3): eight mutants, none
survived. Exit code 3 changed to 2 (2 failures); the not-optimised check deleted (1); the host read before
the suite is checked (2 — the ordering case and the exit-3 case); `bench` with no suite running the engine's
suite (1); an argument after the baseline file ignored (1); every assembly counted as optimised (3); the mark
read but every assembly named anyway (1); `OfThisProcess` reading the engine's mark and not `econ`'s (1).
Three of the eight have to be written as something other than the obvious break, because the analyzers reject
the obvious one as a build error: two leave a `using` unused (IDE0005) and the not-optimised check guarded by
an always-false condition leaves `unoptimised` unread (IDE0059), so that one is written as deleting the whole
block. The scripts restore the file they mutate and `git status src/` held nothing but this task's own
uncommitted work after them. All eight were run again after the review's restructure, with the same result.

**Not pinned by a test:** the order between the not-optimised check and the baseline read (a Debug build with
an unreadable baseline file exits 2, not 3; no mutant of that order fails a test). A baseline file the OS
refuses to open is not covered either — `BaselineFile.ReadFrom` treats "no file" as no baselines, and a file
a test could lock is not refused on Linux, so there is nothing deterministic to assert on every runner.

### Evidence
`check.ps1` before the task: `GREEN in 4.5s`. After: `GREEN in 4.9s`.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.6s`, `tests (all) 26.4s`, `guard scan 1.2s`,
`GREEN in 29.2s`; after the review's two nits were taken, `GREEN in 27.7s`.

### Looked at, not only the tests
The real `econ`, both configurations, this PC:

```
# Debug build (the fast gate's)
dotnet run --project src/Economicon.Cli -- bench engine
econ was built without optimization, so a measured tick would not be the tick a game runs. Build with -c Release. Nothing was measured.
exit code: 2

# Release, a file that is not baselines ({"scenario":"engine:diag-load"} and nothing else)
dotnet run -c Release --project src/Economicon.Cli -- bench engine --baselines tmp/t15/bad.jsonl
Cannot read 'tmp/t15/bad.jsonl' as baselines: line 1 is not a baseline ('cpu' is missing or is not text).
exit code: 3                      (the file was unchanged afterwards)

# Release, no suite
dotnet run -c Release --project src/Economicon.Cli -- bench
Usage: econ bench <suite> [--baselines <file>]. Got: econ bench
exit code: 2

# Release, a suite nothing belongs to
dotnet run -c Release --project src/Economicon.Cli -- bench nosuchsuite
Unknown suite 'nosuchsuite'. Suites: engine
exit code: 2

# Release, the measuring path unchanged: a baseline file that does not exist yet
dotnet run -c Release --project src/Economicon.Cli -- bench engine --baselines tmp/t15/none.jsonl
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: C:\...\tmp\t15\none.jsonl

FAILED  engine:diag-load: median 56500 ns, 99th percentile 118200 ns, maximum 525100 ns, hitches 0, bytes 0
        engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.

1 scenario: 0 passed, 1 failed.
exit code: 1
```

`none.jsonl` was not created by that run, and `benchmarks/` holds no baseline file: the verb still writes
nothing anywhere (recording is T17's). `diag-load`'s 56.5 µs median is the number T7 measured for the
executable host (55 µs), well inside its 200 µs budget; T19 records its baseline. `econ info` still exits 0,
so moving the host read into `bench` left the other commands alone.

### Follow-ups noticed (none is a task)
- A mod's own assembly is not read for the optimizer mark. T7's rule names "the assembly a scenario came
  from", and a `BenchmarkScenario` does not carry one; the host is handed in by whoever hands the scenarios
  in, so T18 can let TestMod's host add `typeof(Workshop)` as an anchor — one argument, no new mechanism.
- `BaselineFile.ReadFrom` names the file as it was handed in (`tmp/t15/bad.jsonl`), while the report's header
  prints the full path. Reading through `Path.GetFullPath` would make both absolute; it would change T11's
  stored path and its tests, and no criterion asks for it.
- A baseline file the OS refuses to open (a locked file, a permission) still throws out of `econ`. Catching
  `IOException` beside `InvalidOperationException` is two lines, but there is no test for it that is
  deterministic on every runner (see *Not pinned by a test*).
- A NativeAOT publish made with `-c Debug` carries no mark and so counts as optimised (A11, already logged).

### Review (T15)
Range `0e1e449..fe401be`: **PASS** on the first pass, no required finding. The reviewer ran the full gate
itself (`GREEN in 28.4s`), ran the whole bench test set in both configurations (`Passed: 19` in Debug and in
Release, which is the half of criterion 3 about the two gates' builds), wrote six mutants of its own (two of
which the analyzers reject, as above) and saw none survive, reproduced all five real `econ` runs quoted above
byte for byte, and checked that the two messages the tests assert are the production ones by reading
`Machine.Of` and `BaselineFile.Read` rather than trusting the record. It confirmed that the only edits to
existing tests are the nine host arguments and the extracted `UsageLine` constant (same text, same matcher),
that the guard scan is green and no owner-controlled path was touched, and that `new EngineSuite()` being
built before the options are parsed on the real path writes nothing (its constructor does no work).

Both nits were taken:
- *tests:* `Bench_ABaselineFileThatCannotBeRead_...` proved the exit code and the message but not the
  criterion's "writes nothing". It now keeps the line it wrote as a constant and asserts the file still holds
  exactly that after the run.
- *readability:* the not-optimised check sat inside the `try` whose only job is to turn an unreadable fact
  into exit 3 — two ideas in one block, and an `InvalidOperationException` out of its `WriteLine` would have
  been reported as an engine error. The host is now read in a `try` of its own, the mark checked after it, and
  the baseline file read in a second one; both catches are one line through the new `CannotRead`.

## 2026-12-06 — T16: `econ bench <suite> --json`, one object of the numbers, the machine and the baseline

Start commit `a0713a0`.

### Decision: the shape of the JSON report (T16, 2026-12-06)
**Question:** `econ bench <suite> --json` prints "one JSON object with the same numbers, the machine it ran on
and the baseline it compared with" (goal.md, *Done when* 3). Which shape, written how, and able to grow when
the epic's later children add per-system times and a state hash to it?
**Options:**
- (a) *One object: the run's facts at the top level (`suite`, `machine`, `baselineFile`, `passed`, `failed`)
  and one entry per scenario in a `scenarios` array, each entry holding the five numbers of the scenario's
  text line, `passes`, `failures` and `baseline`.* It is the shape Google Benchmark's JSON reporter has had
  since schema version 1 — "two top level attributes: `context` and `benchmarks`" — where `context` is the
  run (date, host, CPU, caches, library version) and `benchmarks` is one object per result with `name`,
  `iterations`, `real_time`, `cpu_time`, `time_unit`. The array keeps the order the scenarios ran in, which
  this goal needs: a baseline belongs to a scenario *at its place in its suite* (A8). It grows by adding a
  field, which is what both benchmark harnesses read today tell their consumers to expect ("The JSON output
  may gain new fields over time. Consumers should ignore unknown fields", google/benchmark; "Additional
  messages or fields may be added to the output in the future", cargo-criterion).
- (b) *One JSON object per scenario, one per line, as the baseline file itself is written (T11).* It is what
  `cargo-criterion --message-format=json` does: "The output goes to stdout, with one JSON object per line",
  each line discriminated by a `reason` field (`benchmark-complete`, `group-complete`), and it is also the
  shape of `econ diag`'s log file. It streams, so a long suite's first scenarios could be read before the
  last has run. But goal.md asks for *one* object; the run's facts (the machine, the file) would have to be
  repeated on every line or sent as a line of their own with a discriminator this verb has no other use for;
  and a consumer that wants the whole run has to parse n lines and reassemble them.
- (c) *One object whose scenarios are a map keyed by the scenario's name* (`"scenarios": {"engine:diag-load":
  {...}}`). Shorter to index by name in `jq`, but it loses the order the pass ran in, which A8 made part of
  what a baseline means, and a `pack:name` key is awkward in a path expression. Neither harness read today
  keys its results by name.
**Sources:** google/benchmark's user guide, *Output Formats* and *Command Line Options*, opened today:
https://github.com/google/benchmark/blob/main/docs/user_guide.md (the `context`/`benchmarks` split, its field
names, `time_unit` as one of `ns|us|ms|s`, and the compatibility promise). cargo-criterion's machine-readable
stream, opened today:
https://bheisler.github.io/criterion.rs/book/cargo_criterion/external_tools.html (one object per line,
`reason` as the discriminator, each statistic carrying its own `unit`). In the repo: `EngineDescription`
(`econ info --json`) and `DiagRun` (`econ diag --json`), both one object on one line through
`EconJsonContext`, and `BaselineFile` for the line-per-entry shape. The runs under *Looked at* are the
measurement: the same object out of the JIT build on this PC and out of a NativeAOT binary in a container.
**Chosen:** (a). Two differences from Google Benchmark, each for a reason of this repo's:
- **No `context` wrapper.** The run has four facts, not twenty, and three of them (`suite`, `baselineFile`,
  `passed`/`failed`) are not machine facts at all. `machine` is its own object, with exactly the four fields
  the baseline file stores it under (`cpu`, `architecture`, `os`, `logicalProcessors`), so an entry in the
  file and the machine in the report are read the same way. **No host name and no user name**, which
  `context.host_name` is: the baselines are committed to a public repository (goal.md).
- **No `time_unit` field.** Every time field names its unit (`medianNanoseconds`, `percentile99Nanoseconds`,
  `maximumNanoseconds`), as `ScenarioMeasurement` and the baseline file already do, and is a whole number of
  nanoseconds. A unit that travels in a separate field is a unit a consumer can forget to read; a unit in the
  name cannot be. Whole numbers also mean nothing is rounded through a double and nothing is formatted
  through a culture.
The object is serialized by `EconJsonContext`, the build-time source generator every other `--json` shape in
`econ` goes through (design principle 8: no reflection-based serializer). The NativeAOT publish under *Looked
at* is the proof that it needs no reflection: it prints the same object, and the publish logs no trim or AOT
warning.

### Decision: what `--json` prints on exit codes 2 and 3 (T16, 2026-12-06)
**Question:** With `--json`, what is on standard output when the verb exits 2 (a usage error, an unknown
suite, a build that is not optimised) or 3 (a fact or a file it cannot read)? Nothing was measured in either
case, so there are no numbers to print.
**Options:**
- (a) *Nothing on standard output; the message stays one line on standard error, as it is without `--json`.*
  Standard output then holds either exactly one report object or nothing at all, which is the simplest
  contract a caller can hold: parse it when the exit code is 0 or 1, read standard error otherwise. It is
  what every other verb of `econ` already does — `econ info --json --nonsense` and `econ diag --json --oops`
  both put the usage line on standard error and nothing on standard output — and what T15's four exit-code
  tests already assert for `bench`.
- (b) *An error object on standard output* (`{"error": "..."}`, or the report with its scenarios empty). It
  would need a second shape, or a shape that is a report in name only, for a case where the caller already
  has the exit code and the message, and a caller parsing standard output would have to tell the two apart.
  No *Done when* item asks for it, and the acceptance criterion says "parses what standard output holds
  **wherever the record says an object is printed**", which leaves the choice here.
- (c) *The message as JSON on standard error.* It changes what a usage error looks like for `bench` alone,
  and the reader of that line is a person who mistyped an option.
**Chosen:** (a). The verb prints an object exactly when it measured: exit 0 and exit 1. Three usage cases and
the unreadable-baseline case are tested with `--json` for an empty standard output, and run for real below.

### What was built
- `src/Economicon.Cli/BenchReport.cs` (new, 35 lines): the record
  `BenchReport(Suite, Machine, BaselineFile, Passed, Failed, Scenarios)` and `Of(...)`, which turns the
  pass's judgements into the report and counts what passed and failed.
- `src/Economicon.Cli/ScenarioReport.cs` (new, 31 lines): the record
  `ScenarioReport(Scenario, Passes, MedianNanoseconds, Percentile99Nanoseconds, MaximumNanoseconds, Hitches,
  AllocatedBytes, Baseline, Failures)` and `Of(ScenarioJudgement)`. `Baseline` is `null` in the object when
  this machine has none for the scenario, which is how "there is none" is said.
- `src/Economicon.Cli/EconJsonContext.cs`: one more `[JsonSerializable(typeof(BenchReport))]`. `Machine` and
  `ScenarioBaseline` are reached through it and need no line of their own.
- `src/Economicon.Cli/Program.cs`: `bench`'s options are parsed in a loop, as `diag`'s are, so `--json` and
  `--baselines <file>` may come in either order after the suite; a word starting with `-` in the suite's
  place is a mistyped option and gets the usage line, which now reads
  `Usage: econ bench <suite> [--json] [--baselines <file>].` The parsed line travels as one
  `BenchOptions(Suite, BaselineFilePath, Json)` value instead of three more parameters through two methods.
  In `MeasureSuite` the text report goes to `TextWriter.Null` when `--json` was asked for, and the object is
  written at the end: standard output then holds exactly one object and nothing else. Without `--json`
  nothing changed — `BenchCommandTests`'s whole-report equality test still passes byte for byte.

**The object** (the real one, from the run under *Looked at*; it is printed on one line, wrapped here):

```json
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64",
 "os":"windows","logicalProcessors":32},"baselineFile":"C:\\...\\tmp\\t16\\real.jsonl","passed":1,"failed":0,
 "scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":55600,
 "percentile99Nanoseconds":108700,"maximumNanoseconds":677600,"hitches":0,"allocatedBytes":0,
 "baseline":{"medianNanoseconds":55500,"percentile99Nanoseconds":128700,"maximumNanoseconds":561700},
 "failures":[]}]}
```

### Tests
`tests/Economicon.Cli.Tests/BenchJsonReportTests.cs` (new, 8 cases, fast tier, `[NonParallelizable]`). Every
one parses the *whole* of standard output with `JsonDocument.Parse`, which throws on a second value or on
anything after the first, so "exactly one JSON object" is asserted and not assumed.
- `BenchJson_ASuiteWithinItsBudgetsAndBaselines_PrintsOneObjectHoldingTheTextReportsNumbers_AndExitsZero`:
  the suite, the machine (compared as a `Machine` value against the one the host handed in), the full path of
  the baseline file, `passed`/`failed`, the two scenarios **in the order they were handed in**, and for one of
  them all five numbers, `passes`, an empty `failures` and its stored baseline. It then runs the same suite
  *without* `--json` and asserts the text report contains the line rebuilt from the object's own numbers — so
  the two reports cannot drift apart in any of the five.
- `BenchJson_AScenarioWithNoBaselineForThisMachine_SaysThereIsNone_AndWhatFailed_AndExitsOne`: `baseline` is
  JSON `null`, `failures` holds the one sentence, `passed`/`failed` are 0 and 1. The file is handed in
  relative and in a folder that does not exist, and the test asserts the report holds the full path and that
  the folder was not created.
- `BenchJson_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_HoldsItAndTheMedianThatFailed_AndExitsOne`: the
  baseline object it was compared with, and the median sentence out of `failures`.
- `BenchJson_AScenarioWhoseEveryNumberIsDifferent_HoldsTheLineTheTextReportPrintsForIt_AndExitsOne`: 98
  measured ticks of 3 ms, one of 5 and one of 10, with one object allocated on the tick's thread, so the
  median (3 ms), the 99th percentile (5 ms), the maximum (10 ms), the hitch count (100) and the bytes are
  five different numbers and none is zero. No two of them can be swapped and none hardcoded.
- `BenchJson_AUsageError_PrintsNoObject_AndExitsTwo` (3 cases: an unknown suite, a word the parser does not
  know, and `--json` where the suite goes): exit 2, standard output empty, and the expected first line of
  standard error per case.
- `BenchJson_ABaselineFileThatCannotBeRead_PrintsNoObject_AndExitsThree`: exit 3, standard output empty, the
  message naming the file and the line.

`tests/Economicon.Cli.Tests/TestBench.cs` (new, 55 lines): the machine, the optimised host, the budget, the
tick counts and the three scenario builders `BenchCommandTests` had private and `EngineSuiteTests` had
copied. Both now measure on the one rig, and the new fixture uses it instead of a third copy. No expectation
of an existing test changed except `BenchCommandTests`'s `UsageLine`, which holds the usage line the verb now
prints (`[--json]` added) — the behaviour this task changed.

**Red, before the code:** `Failed: 4, Passed: 3` of 7 — the three tests that parse an object got exit 2 and
an empty standard output (`--json` was an argument the parser did not know), and the exit-3 test got 2 for
the same reason. The three usage cases were green from the start, as they must be.

**Mutation check** (`tmp/t16/mutate.py`, not committed — A3): 13 mutants of this task's code, **none
survived**. The text report written in `--json` too (4 failures); the object printed in the text mode instead
(5); `--json` never read (that one the compiler rejects, CS0219 — the variable becomes unused, as three of
T15's mutants did); a word starting with `-` taken for a suite (1); `--json` consuming the word after it (7);
the baseline file written as handed in and not as a full path (1 — this one survived the first round, and is
why the no-baseline test hands in a relative path); the median and the 99th percentile swapped (1); the hitch
count, the bytes, the baseline, `failures` and `passes` each hardcoded (1, 1, 2, 2, 3); `passed` and `failed`
swapped (9). The script restores the file it mutates, pass or fail, and `git status src/` was clean after it.

**Not pinned by a test:** the order of the fields inside the object (`JsonDocument` reads them by name); and
that a *NativeAOT* build prints the object — the recorded container run below is that evidence, since no test
may measure or judge on a shared runner (goal.md, *Out*).

### Evidence
`check.ps1` before the task: `GREEN in 4.5s`. After: `GREEN in 5.1s`.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.4s`, `tests (all) 25.7s`, `guard scan 1.3s`,
`GREEN in 28.4s`.
`dotnet test tests/Economicon.Cli.Tests`: `Passed: 121` with the first eight cases, `Passed: 124` after the
stronger ones.

### Looked at, not only the tests
The real `econ`, Release, this PC (paths shortened; the baseline files are under git-ignored `tmp/t16/`,
written by hand because recording through the verb is T17's):

```
# exit 1: a baseline file that does not exist yet
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json --baselines tmp/t16/none.jsonl
{"suite":"engine","machine":{...,"os":"windows","logicalProcessors":32},"baselineFile":"C:\\...\\none.jsonl",
 "passed":0,"failed":1,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":55500,
 "percentile99Nanoseconds":128700,"maximumNanoseconds":561700,"hitches":0,"allocatedBytes":0,"baseline":null,
 "failures":["engine:diag-load: the baseline for this machine is missing, ..."]}]}
exit code: 1                       (nothing on standard error; none.jsonl was not created)

# exit 0: those same numbers stored as the baseline (the object is quoted in full under *What was built*)
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json --baselines tmp/t16/real.jsonl
exit code: 0                       median 55600 ns against a stored 55500 ns

# exit 1: the stored median halved
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json --baselines tmp/t16/halved.jsonl
failures: ["engine:diag-load: the median of 55500 ns is more than 10 % over its baseline of 27750 ns."]
exit code: 1

# exit 2: an argument it does not know, and --json where the suite goes
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json --nonsense
Usage: econ bench <suite> [--json] [--baselines <file>]. Got: econ bench engine --json --nonsense
exit code: 2                       standard output: 0 bytes
dotnet run -c Release --project src/Economicon.Cli -- bench --json
Usage: econ bench <suite> [--json] [--baselines <file>]. Got: econ bench --json
exit code: 2                       standard output: 0 bytes

# exit 3: a file that is not baselines
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json --baselines tmp/t16/bad.jsonl
Cannot read 'tmp/t16/bad.jsonl' as baselines: line 1 is not a baseline ('cpu' is missing or is not text).
exit code: 3                       standard output: 0 bytes
```

Each report was read back through a JSON parser and not only looked at: `json.load` of the whole of standard
output in every case, which is the same "exactly one object" check the tests make.

**NativeAOT.** `econ` published as a native binary and run there, the one place the source-generated
serializer has no reflection to fall back on (T16's note; the image and the publish command are T8's). The
worktree is mounted read-only in the container and `tmp/t16/out` writable; `tmp/t16/aot.sh` copies the repo's
`Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig`, `quality/`,
`src/Economicon.Core` and `src/Economicon.Cli` into the container, runs
`dotnet publish src/Economicon.Cli -c Release -r linux-x64 -p:PublishAot=true` (a 3.32 MB native `econ`, no
trim or AOT warning in the log) and then `econ bench engine --json` against a baseline file that does not
exist:

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"linux",
 "logicalProcessors":16},"baselineFile":"/work/none.jsonl","passed":0,"failed":1,
 "scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":49813,
 "percentile99Nanoseconds":64814,"maximumNanoseconds":145989,"hitches":0,"allocatedBytes":0,"baseline":null,
 "failures":["engine:diag-load: the baseline for this machine is missing, ..."]}]}
exit code: 1                       (nothing on standard error)
```

The same object with the same field names, out of a build with no reflection available: exit 1 for a missing
baseline, which is what the task expected there. The container is a third machine by T8's identity — `linux`
and 16 logical processors against this PC's `windows` and 32 — so it has no baseline of its own, exactly as
T10 predicted. Its `diag-load` reads faster than the Windows executable's (49.8 µs against 55.5 µs), which is
the spread A10 already recorded between hosts; nothing judges the two against one baseline.

### Follow-ups noticed (none is a task)
- The report has no field saying a run may have been disturbed. A6 already chose to build none in this goal
  and named the machine-wide busy share as the follow-up worth having; the shape now has an obvious place for
  it, beside `machine`.
- `allocatedBytes` in the object is `bytes` in the text line. The JSON name says what it is; the text line is
  as wide as a terminal allows. Worth keeping in mind if a later child ever generates one report from the
  other.
- Nothing runs `econ bench --json` as a process in the test suite (`EconProcessTests` does that for `info` and
  `diag`). A `bench` case there would measure 10,000 ticks on a CI runner, which goal.md's *Out* forbids; if a
  suite of trivial scenarios is ever handed to the built `econ`, the case becomes free to add.
- `BenchOptions` now carries the parsed command line of `bench`. If `diag` grows a third option, the same
  shape would suit it, and its `while` loop is already the same loop.

### Review (T16)
Range `a0713a0..HEAD` plus this entry: **PASS** on the first pass, no required finding. The reviewer ran the
full gate itself (`GREEN in 28.6s`), checked against .NET 10 that `JsonDocument.Parse` of the whole of
standard output really throws on a second value and on trailing text (so "exactly one object" is asserted and
not assumed), ran the real Release `econ` for all four exit codes and reproduced the recorded numbers and the
empty standard output on 2 and 3, diffed `BenchCommandTests`'s `[TestCase]` list and every expectation
against `a0713a0` to confirm `UsageLine` is the only changed one, re-ran the five pre-existing usage-error
cases through the rewritten parser, and confirmed `passed`/`failed` are not JSON-only decoration (the text
summary line and the exit code read them too).

Its one nit was taken: the parser accepts `--json` and `--baselines <file>` in either order after the suite
and the record said so, but every test passed `--json` first, so a parser that only special-cased that order
would have passed the suite. `BenchJson_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_...` now hands them in
the other way round (`--baselines <file> --json`). Full gate after the change: `GREEN in 31.1s`.

## 2026-12-06 — T17: recording a baseline through the verb, a run at a time

### Decision: how recording is asked for, and how the five runs of a baseline are obtained (T17, 2026-12-06)
**The question:** T1 chose a baseline as the median of five runs, each of the three numbers on its own, and
A8 that a baseline's five runs are five processes, leaving to T17 how `econ bench` obtains them. What does the
command line look like, and where do the runs of a baseline live until there are five?
**Options, the five runs:**
- (a) *A run at a time, in a transient file beside the baselines.* `--record` measures one pass, as a plain
  run does, and stores its three numbers in `<baselines>.recording.jsonl`; the fifth run of a machine and
  scenario writes the median of the five as the baseline and drops them. Five invocations are five processes,
  so every run is as cold as the plain run it will later be judged against, and a mod's scenario handed in
  in-process records exactly like the engine's. The price is an intermediate file and a recording that can be
  left half done.
- (b) *Five passes in one process.* One command, no extra file — and measurably the wrong numbers: A8 measured
  a scenario whose code already ran in the process reading up to 59 % lower on the 99th percentile and the
  maximum (`diag-load`: 57 to 65 µs against 137 to 152 µs cold). A baseline of warm passes would fail every
  normal run on the 99th percentile for ever.
- (c) *Five child processes started by the verb.* Cold runs and one command, but a child cannot be handed a
  scenario that was handed to the parent in-process, which until the mod loader (M6) is every mod's scenario
  and every test of the verb (A8, A4): recording would exist for the engine's suite alone, and no fast test
  could reach it.
- (d) *One run is the baseline.* The least code, and T1's replay shows one-run baselines fail no quiet run at
  10 % and 25 % either — but it drops T1's decision for a measurably less sensitive one (a slowdown sure to be
  caught from 16.9 % / 42.5 % on the median and the 99th percentile, against 15.5 % / 32.2 % for the median of
  five), and one unlucky run would set the baseline until the owner re-records. Weakening the regression check
  is the owner's, not ours (workflow doc, *Stop for the owner*).
**Options, the command line:** (e) `--record`, a flag of the verb beside `--json` and `--baselines`, recording
every scenario of the suite that has no baseline here. (f) `--record <scenario>`, one scenario at a time: a
second way to name what to run, beside the suite every other part of the verb is asked for, and the owner's
check steps name no scenario. (g) A verb of its own, `econ baseline record <suite>`: a second command that
would have to measure a pass exactly as `bench` does, for a one-off operation on one machine. (h) An
environment variable: static mutable state (principle 4) that parallel fixtures would share.
**Sources:** this session's reading of how established tools record a baseline, and T1's and A8's own
measurements (above in this file).
- Criterion.rs, *Command-Line Options*
  (https://bheisler.github.io/criterion.rs/book/user_guide/command_line_options.html): "To save a baseline,
  use `cargo bench -- --save-baseline <name>`. To compare against an existing baseline, use `cargo bench --
  --baseline <name>`"; `--save-baseline <name>` "will compare against the named baseline, then overwrite it",
  `--baseline <name>` "will compare against the named baseline without overwriting it". One invocation saves,
  and nothing combines several invocations; the page documents no protection against overwriting, which is the
  opposite of goal.md's rule that a stored baseline is never written over.
- Go's benchstat (https://pkg.go.dev/golang.org/x/perf/cmd/benchstat): the runs of one side live in one file
  of many lines — "go test -run='^$' -bench=. -count=10 > old.txt" — and "For each benchmark, benchstat
  computes the median and the confidence interval for the median", with "median for summaries" and "at least
  10, ideally 20" runs, on an otherwise idle machine. A file of runs summarised by the median afterwards is
  exactly (a)'s shape; benchstat itself writes no stored baseline.
- Google Benchmark, *Repetitions* and *tools*
  (https://github.com/google/benchmark/blob/main/docs/user_guide.md#repetitions,
  https://github.com/google/benchmark/blob/main/docs/tools.md): `--benchmark_repetitions=N` is "The number of
  runs of each benchmark. If greater than 1, the mean and standard deviation of the runs will be reported",
  all inside one invocation, and `compare.py` takes "either ... a benchmark executable file, or a JSON output
  file", a recorded file standing in for a baseline. Again no tool-written, protected baseline file.
**Chosen:** (a) and (e). `econ bench <suite> --record` measures one pass and stores its numbers as one run of
five; the fifth run of a machine and scenario writes the median of the five, each number on its own, and drops
the stored runs, so the file of runs is gone once nothing is being recorded (`.gitignore` keeps a half-finished
recording out of a commit). It is the only option left that keeps every recording run cold (against (b)),
records a mod's in-process scenario and is reachable by a fast test (against (c)), and holds T1's decision
without the owner having to weaken it (against (d)); and the file of runs is the shape benchstat's own
procedure has, with the combining done by the verb at the fifth run instead of by hand.

**The two cases of outcome 4, told apart** (A13 logs the reading): a recording run records every scenario of
the suite that has no baseline for this machine and leaves the ones that have one to be compared with it, as a
plain run does. When no scenario of the suite has anything left to record, there is nothing to ask for: the
verb says so, names the machine and the scenarios, measures nothing, writes no file and exits 2 — which for a
one-scenario suite (`engine` today, and the owner's check steps) is outcome 4's "asked to record over an
existing one" word for word.

**What a recording run exits with** (plan.json leaves this to the agent "to decide and say"): the judgement is
not changed by recording, so a run whose baseline was missing still fails on that and the run exits 1 while
the baseline is being recorded, 0 only once a later plain run has a baseline to be judged against. A run is
never judged against the baseline it recorded itself (that would be circular, and the five runs include this
one), and the report says so in place of the stale advice to record it. Exit 0 would have claimed "all
scenarios pass" (design §9) about a scenario nothing had judged.

**A run that may not become a baseline:** only a pass within the scenario's own budget that allocated nothing
is stored. A bad run stored as a baseline would make every good run after it read as a regression, and a
baseline over the budget would hide a scenario that cannot meet it. Such a pass is reported as failing, with
one line saying it was not recorded and what it must be first.

### What was built
- `src/Economicon.Cli/BaselineRecording.cs` (new, 115 lines): the runs of the baselines still being recorded.
  `ReadFrom` reads the file beside the baselines (`Path.ChangeExtension(path, ".recording.jsonl")`), `Store`
  appends one run and, when the machine and scenario have the five a baseline needs, records the median
  through `BaselineFile.Record` and drops those runs. The baseline is written before the runs are dropped, so
  a run that stops in between leaves the runs to be seen and never a baseline nothing stands behind.
- `src/Economicon.Cli/BaselineEntry.cs` (new, 82 lines): one line of either file — a machine, a scenario and
  three times — moved out of `BaselineFile` unchanged, because the file of runs holds lines of the same shape
  (one per run, so a machine and scenario may have several until they make a baseline). `BaselineFile` keeps
  its own rule, that two lines for one machine and scenario are an unreadable file.
- `src/Economicon.Cli/RecordedRun.cs` (new, 10 lines): what a recording run stored for one scenario — which of
  the runs this was, how many make a baseline, and the baseline it wrote when it was the last of them.
- `ScenarioBaseline.MedianOf` (internal): the median of the runs' medians, of their 99th percentiles and of
  their maxima, each on its own, taken by the nearest-rank rule the measured times are taken with
  (`ScenarioMeasurement.AtPercent`, now internal and shared instead of a second copy of the one line).
- `ScenarioJudgement.OnlyTheBaselineIsMissing`: the pass is within its own budget and allocated nothing and
  the only thing wrong is that this machine has no baseline yet — what a run must be before it may be stored.
- `Program.cs`: `--record` in the parse loop and the usage line, `MeasureOnTheHost` (split out of `RunSuite`,
  which the complexity analyzer would not have at 65 lines) reading the file of runs and refusing a suite with
  nothing left to record before anything is measured, and three report lines (a run stored, a baseline
  written, a pass that may not be stored). `ScenarioReport` carries `recorded` into the JSON object and
  `BenchReport.Of` now counts the reports it is given instead of building them.

### Tests
`tests/Economicon.Cli.Tests/BenchRecordTests.cs` (new, 11 tests) on `TestBench`'s rig and a baseline folder of
its own (A4), parsing the file of runs itself so its format is held by a test and not a golden file: one run
stored with its three numbers in their own fields (a scenario of 98 ticks of 10 µs, one of 50 and one of 100,
so no two of the three are equal); the fifth run writing the median of five runs whose numbers are in
different orders, and dropping only its own; a plain run afterwards compared with what was written and the
file of runs gone; a suite of two scenarios storing a run of each; one scenario reaching its fifth run beside
another still being recorded; a mixed suite recording the missing scenario alone with the baselines file's
bytes unchanged; a suite with nothing left to record changing no file, measuring nothing (the fake clock is
still unread) and exiting 2 naming the machine and both scenarios; a pass over its budget and a pass that
allocates storing no run; an unreadable file of runs exiting 3 naming the file and the line; and the `--json`
object's `recorded` for a scenario being recorded beside one that already had a baseline.

Of the existing tests, only the two `UsageLine` constants changed (`[--record]` is now in the usage line, the
behaviour this task changed). Nothing else was removed, renamed, skipped or loosened.

**Mutation check** (`tmp/t17/mutate.py`, not committed — A3): 17 mutants of this task's code, **none
survived**. One run makes a baseline; the lowest run instead of the median; the median run's three numbers
instead of each number's own median; the stored run's 99th percentile and maximum swapped; a failing run
allowed to become a baseline; the runs not dropped, or every run of the machine dropped; another scenario's
runs counted towards this one (two ways: the count and the drop, both caught by a test); the runs never
stored; the file of runs left standing empty; a suite with nothing left to record measured anyway; one stored baseline enough to refuse;
`--record` read but not acted on; `--record` eating the word after it; the runs read from the baselines file
itself. The script restores the file it mutates, pass or
fail, and `git status src/` was clean after it.

**Not pinned by a test:** that the file of runs is written between the scenarios of a pass rather than once at
the end (a follow-up below), and that a recording left half done is never expired (the same).

### Evidence
`check.ps1` before the task: `GREEN in 4.6s`. After: `GREEN in 5.4s`.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.6s`, `tests (all) 28.1s`, `guard scan 1.4s`,
`GREEN in 31.0s`.
`dotnet test tests/Economicon.Cli.Tests`: `Passed: 131` with the first nine tests, `Passed: 133` with the
two the review asked for and the assertions on the report's wording. All nine were red before the code (the first run: `Failed: 9, Passed: 0` — `--record` was
an argument the parser did not know, so every one got exit 2).

### Looked at, not only the tests
The real `econ`, Release, this PC, a baseline file under git-ignored `tmp/t17/` (the committed baseline of
`diag-load` is T19's). Five recording runs, then a plain run, then a sixth recording run:

```
dotnet run -c Release --project src/Economicon.Cli -- bench engine --record --baselines tmp/t17/baselines.jsonl
FAILED  engine:diag-load: median 56700 ns, 99th percentile 117700 ns, maximum 553300 ns, hitches 0, bytes 0
        recorded run 1 of 5 of the baseline of engine:diag-load; this run was not judged against a baseline. Run --record again on a quiet machine.
exit code: 1                       (runs 2 to 4 the same, median 56800, 56600, 56900 ns)

run 5:  median 56300 ns, 99th percentile 158200 ns, maximum 881000 ns
        recorded the baseline of engine:diag-load from 5 runs: median 56700 ns, 99th percentile 117700 ns, maximum 627800 ns. This run was not judged against it.
exit code: 1
```

The five runs read median 56.7 / 56.8 / 56.6 / 56.9 / 56.3 µs, 99th percentile 117.7 / 122.5 / 113.7 / 115.2
/ 158.2 µs and maximum 553.3 / 691.9 / 579.6 / 627.8 / 881.0 µs, so the baseline is 56.7 / 117.7 / 627.8 µs:
the median of each number on its own, and the three come from three different runs. The medians sit with T1's
54.6 µs and T16's 55.5 µs on this PC; the maxima are high for this PC (M0 saw 480 to 992 µs) because this
session was building and testing beside the runs — T19 records the committed baseline on a quiet PC, and this
one is thrown away.

```
# the file of runs, after run 1 (gone after run 5: ls tmp/t17 shows baselines.jsonl alone)
{"scenario":"engine:diag-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":55500,"percentile99Nanoseconds":124400,"maximumNanoseconds":782000}

# the baseline the fifth run wrote
{"scenario":"engine:diag-load",...,"medianNanoseconds":56700,"percentile99Nanoseconds":117700,"maximumNanoseconds":627800}

# a plain run against it
ok      engine:diag-load: median 56000 ns, 99th percentile 119400 ns, maximum 941100 ns, hitches 0, bytes 0
1 scenario: 1 passed, 0 failed.                                             exit code: 0

# asked to record again (md5 of the baselines file the same before and after: 2e0fab38...)
Every scenario of 'engine' already has a baseline for AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors: engine:diag-load. A stored baseline is never written over: remove the entry from '<the full path of tmp/t17/baselines.jsonl>' and record it again. Nothing was measured.
exit code: 2

# --record --json, read back through a JSON parser
"scenario": "engine:diag-load", "baseline": null,
"recorded": {"run": 1, "ofRuns": 5, "baseline": null}
```

That is a whole recording through the owner's own command, on the real clock and the real machine identity,
with `0 bytes` on the tick's thread in every pass.

### Follow-ups noticed (none is a task)
- A stored run carries no mark of the build it measured, and nothing expires it. A recording abandoned at run
  3 blends into a baseline recorded after later code changes; the only clue is "recorded run 4 of 5" on what
  the reader thinks is a first run. Worth a build or commit fact in the run line, and a word in the report
  when the runs are older than this build.
- The file of runs is read, changed and written with no lock, so two `--record` processes at once would lose
  or double-count a run. Recording is sequential on a quiet machine by its own procedure, so nothing in this
  goal reaches it.
- The file of runs is written between the scenarios of a recording pass, so the second scenario of a suite is
  measured just after a write a plain run does not make. The warm-up should absorb it; a suite of many
  scenarios would be better served by writing the runs once at the end of the pass.
- The text report leaves out the failure line of a scenario whose run was recorded (the recorded line answers
  it), while the JSON object still carries it in `failures`. A later child that generates one report from the
  other should know.

### Review (T17)
Range `08d804d..HEAD` plus this entry: **CHANGES REQUIRED** on the first pass, two required findings, both
taken.
1. *The tests could not tell two numbers or two scenarios apart.* The reviewer built and ran two mutants that
   survived all 131 tests: the stored run's 99th percentile and maximum swapped (every recorded run in the
   tests was `FiftyMicrosecondTicks`, whose three numbers are all 50,000 ns), and `RemoveAll` dropping every
   run of the machine instead of the scenario's (no test ever had two scenarios of one machine being recorded
   at once — the shape T18 and every later suite will have). Fixed by recording a scenario whose three numbers
   are all different and by two new tests, a suite of two scenarios neither with a baseline and one scenario
   reaching its fifth run beside another still being recorded. Both mutants, and the matching one in the
   counting, are now caught (17 of 17 above).
2. *The reading of outcome 4 was unlogged*, and plan.json's note asks for it as an assumption where the
   reading is not forced. Logged as A13, and this entry's decision record now says how the two cases are told
   apart and what a recording run exits with.

The re-review was **PASS**, with two nits, both taken: the suppressed failure line and the two new sentences
of the report were themselves unpinned (a test now holds all three), and this entry said twelve tests where
the fixture has eleven.

Three optional findings of the first pass were taken as well: the stale "Record it on a quiet machine." reason is no longer
printed under a run that just recorded it (the recorded line says what happened and that nothing judged the
run); `ArgumentOutOfRangeException.ThrowIfZero` went from `MedianOf`, whose one caller cannot hand it an empty
list; and `*.recording.jsonl` is in `.gitignore`, so T19's four intermediate runs cannot be committed by a
`git add -A`. Its fourth optional finding, the unmarked and unexpiring runs, is a follow-up above. Full gate
after the changes: `GREEN in 31.0s` (and `check.ps1` fast `GREEN in 5.4s`).

## 2026-12-06 — T18: the stand-in mod's own scenario, `testmod:workshop`

Start commit `e86a7d4`.

### What the task needed deciding, and why it needed no decision record
Nothing here was a mechanism to choose: the scenario API (`BenchmarkScenario`, `TickBudget`) was decided in
T9, the suite in T13 (a suite is a pack), the in-process entry in T13, the fake clock in A4 and the one pass
per process in A8. T18 only had to use them from a mod, so no new option was weighed. What it did have to
read and settle is below.

**"Beside the engine's scenarios where the suite holds them"** (plan.json's second acceptance criterion) is
vacuous for this goal, and nothing was built to make it true: T13 chose that a suite *is* a pack, so
`testmod:workshop` is in the suite `testmod` and the engine's `diag-load` in the suite `engine`, and no suite
holds both. The clause is read as "beside the other scenarios of the suite it is in", which is what the tests
show: `testmod:workshop` reported beside a second scenario of the mod's own pack, each judged against its own
entry. That a run keeps the scenarios of one pack alone was already pinned in T13
(`Bench_ASuite_RunsTheScenariosOfThatPackAlone`), and the real `econ`, which does not reference the mod,
answers `Unknown suite 'testmod'. Suites: engine` (below).

**The size and budget of `testmod:workshop` are test data**, as plan.json's note asks: 100 warm-up and 1,000
measured ticks (the size the mod's own allocation test runs, so one pass fits the fast tier), and a budget of
100 µs median, 200 µs 99th percentile and 1 ms maximum. The declaration says so in a comment. They are not a
budget anyone approved and nothing in the gate judges this scenario on a real clock: measured on the owner's
PC the tick is 500 ns, some 200 times inside the median budget, which is right for a stand-in whose tick is
one zone, one metric value and one log line.

**`TimeSpan.FromMicroseconds(100)` and `FromMilliseconds(1)` take a `double`,** and `TestMod` is a tier-L
assembly. That is not licence for doubles in tier-L simulation code: these three are evaluated once at static
initialization, are exactly representable, never enter simulation state, and the judgement compares whole
nanoseconds through `Int128` (`ScenarioJudgement`). `EngineSuite` declares `diag-load`'s budget the same way.

### What was built
- `testmods/TestMod/WorkshopBenchmark.cs` (new, 64 lines): the mod's benchmark scenario, `testmod:workshop`,
  named and budgeted through `Economicon.Core`'s public API alone. `Scenario()` declares it; `Start` makes
  the pass new — a profiler on the clock the verb hands in, a `MetricSampler(capacity: 1)` and a
  `JsonLinesLog` to `Stream.Null` — and returns `Workshop.RunTick`; `TicksRun` is the ticks the latest pass
  ran, counted by the one zone each tick opens, so a test can see that the pass really ran the mod's tick
  (`EngineSuite.DiagLoadTicksRun` is there for the same reason). `Dispose` drops the pass's sampler, which
  the runtime holds until it is disposed.
- Nothing under `src/` changed. Everything the mod needed — `BenchmarkScenario`, `TickBudget` and
  `Program.Run(args, output, error, time, Func<BenchmarkHost>, params ReadOnlySpan<BenchmarkScenario>)` —
  was already public from T9 and T13, so no `PublicAPI.Unshipped.txt` line was needed and none was added.
  `git grep -n "testmod" -- src` prints nothing.

### Tests
`tests/Economicon.Cli.Tests/TestModBenchTests.cs` (new, 5 tests), on the `TestBench` rig with a baseline
folder of its own and the fake clock (A4). Every tick of the workshop costs exactly three readings of that
clock — the measurement reads it before the tick, the tick's zone reads it opening and closing, and the
measurement reads it after — so all three times of the pass are 3,000 ns on every machine, and an extra or
missing clock read anywhere breaks the tests' exact text.

- `Scenario_TheModsOwn_IsTestmodWorkshopAtItsOwnSizeWithItsOwnBudget`: the name, the warm-up, the measured
  ticks and the `TickBudget` the mod hands in, and that nothing has run yet.
- `Bench_TheModsSuite_ReportsItsScenarioWithItsOwnNumbers_AndExitsZero`: the whole text report, word for
  word, and `TicksRun` at 1,100 — the pass ran the workshop's tick and nothing else.
- `BenchJson_TheModsSuite_PutsItsScenarioInTheObjectWithItsOwnNumbersAndBaseline`: the suite, the scenario,
  its three times, hitches, bytes and its baseline, parsed out of the one object.
- `Bench_TheModsScenarioWithNoBaselineOfItsOwn_SaysItsBaselineIsMissing_AndExitsOne`: the other scenario of
  the suite has an entry under the same machine, so a lookup that read the machine alone would find it.
- `Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_FailsItOnMedian_AndTheOtherOnePasses`: exit 1, the
  failure sentence naming `median`, `ok testmod:other`, and `2 scenarios: 1 passed, 1 failed.`

The existing tests that hold the mod's references passed unchanged: `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly`,
`TestMod_DeclaresAReferenceToEconomiconCoreAlone` and `EconomiconCore_ShowsTestModNoInternals`. Nothing was
removed, renamed, skipped or loosened; the only existing files touched are `BenchJsonReportTests`, whose private
`Bench` helper moved to `TestBench.Run` unchanged (the review's nit 1), and `TestBench`, which gained it.
No test name, argument or assertion was altered.

**Mutation check** (`tmp/t18/mutate.py`, not committed — A3): 14 mutants of `WorkshopBenchmark.cs`, **13
caught**. The scenario's name, and a name in another pack; a median, a 99th percentile and a maximum budget
nothing meets; no warm-up, a longer warm-up and one measured tick; a tick that does nothing; the ticks run
not counted, and counted from a profiler that is not the pass's; the scenario reading a clock of its own
instead of the one handed in; and the log writing to a buffer nothing drains (which allocates, so the pass
is no longer zero-byte). The survivor is `Dispose` turned into a no-op: an undisposed `MetricSampler`'s
meters are not observable from outside the process, and `EngineSuite.Dispose` is equally unpinned — a
follow-up below, not a test worth writing here.

The script's first run reported two survivors; one was its own bug (it replaced the first occurrence of
`Stream.Null`, which is in a comment, not the code). It now refuses a target that does not occur exactly
once.

### Evidence
`check.ps1` fast before the task: `GREEN in 4.9s`. After: `GREEN in 5.7s`.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.3s`, `tests (all) 27.9s`, `guard scan 1.4s`,
`GREEN in 30.7s`.
`dotnet test tests/Economicon.Cli.Tests`: `Passed: 138`. The five new tests run in 130 ms, inside the fast
tier's 1 s a test. All five were red before the code: `WorkshopBenchmark` did not exist, so the project did
not compile.

### Looked at, not only the tests
A mod's scenario can only reach the verb in-process until the mod loader exists (M6), so the real `econ`
cannot run it. Looked at through a throwaway host outside the repo
(`%TEMP%/econ-t18-look`, not committed — A3) that hands the scenario to `Program.Run` with
`TimeProvider.System` and `BenchmarkHost.OfThisProcess`, Release, on the owner's PC (AMD Ryzen 9 9950X3D,
x64, windows, 32 logical processors), with a baseline file under git-ignored `tmp/t18/`:

```
# no baseline yet
FAILED  testmod:workshop: median 500 ns, 99th percentile 600 ns, maximum 23900 ns, hitches 0, bytes 0
        testmod:workshop: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.
exit code: 1; ticks run: 1100

# --record five times, then the baseline it wrote
{"scenario":"testmod:workshop","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":500,"percentile99Nanoseconds":600,"maximumNanoseconds":28600}

# a plain run against it
ok      testmod:workshop: median 500 ns, 99th percentile 600 ns, maximum 24800 ns, hitches 0, bytes 0
1 scenario: 1 passed, 0 failed.                              exit code: 0; ticks run: 1100

# the stored median halved to 250, the owner's check step 4 for this scenario
FAILED  testmod:workshop: median 500 ns, 99th percentile 600 ns, maximum 25000 ns, hitches 0, bytes 0
        testmod:workshop: the median of 500 ns is more than 10 % over its baseline of 250 ns.
exit code: 1

# the real econ, which does not reference the mod
dotnet run -c Release --project src/Economicon.Cli -- bench testmod
Unknown suite 'testmod'. Suites: engine                                      exit code: 2
```

`--json` on the same run held one object with `"suite": "testmod"`, the machine, the full path of the
baseline file, and the scenario with `medianNanoseconds` 500, `percentile99Nanoseconds` 600,
`maximumNanoseconds` 26300, `hitches` 0, `allocatedBytes` 0 and its `baseline`. So a mod's scenario is
recorded, reported and judged exactly as the engine's is, on the real clock and the real machine identity,
with zero bytes on the tick's thread in every pass. The baseline above is thrown away with `tmp/t18/`: it
belongs to a stand-in mod, and the committed baseline of this goal is `diag-load`'s (T19).

### Follow-ups noticed (none is a task)
- **A mod's own assembly is not read for the optimizer mark.** `BenchmarkHost.OfThisProcess` reads `econ`
  and `Economicon.Core` (A11). A host that hands a mod's scenario in should add the mod's own anchor —
  `BenchmarkHost.UnoptimisedAmong(typeof(Program), typeof(EngineInfo), typeof(Workshop))` — or a Debug mod
  measured beside a Release engine is reported as a real number. T15's record pointed this at T18; no
  acceptance criterion or *Done when* item asks for it, and nothing in the repo runs a mod's scenario
  through `OfThisProcess`, so it stays a follow-up for whoever writes the real mod host (M6).
- **`WorkshopBenchmark.Dispose` is pinned by no test**, as `EngineSuite.Dispose` is not: an undisposed
  `MetricSampler` keeps its meters in the runtime, which nothing outside the process can see.
- The mod's scenario is handed in as one scenario, not as a suite object; a mod with several would hand in
  an array, which `Program.Run` already takes. Nothing needed here until a mod has two.

### Review (T18)
Range `e86a7d4..HEAD`: **PASS** on the first pass, with no required findings and five optional ones. The
reviewer ran the full gate itself (`GREEN in 31.1s`), built its own mutants (an empty tick fails 4 of the 5
tests; `MeasuredTicks` 1,000 → 999 fails 2), and checked that `src/` names the mod nowhere and that the
3,000 ns per tick the tests assert follows from the three clock reads.

Taken: nit 1, the fixture's private `Bench` helper, a near-duplicate of `BenchJsonReportTests`' — the one
helper now lives in `TestBench.Run` and both fixtures use it; and nit 5, a comment two lines from the call it
explained. `BenchCommandTests` keeps building its clock and writers inline on purpose: two of its tests hand
in a different host, so moving it onto the shared helper would need a host parameter nothing else wants.
The re-review of the refactor was **PASS** with one nit, the wording above, now fixed: it checked that
`TestBench.Run` runs the same five statements as the helper it replaces, that every `[Test]`, `[TestCase]`
and `Assert.That` line of `BenchJsonReportTests` is unchanged (47 assertions, same hash), and that the
mod's tests still fail 4 of 5 with the mod's tick emptied out. Its other three findings are the follow-ups and the tier-L `double` note above: the optimizer-mark
anchor (no *Done when* item asks for it), the unpinned `Dispose`, and `TimeSpan.From*` taking a `double` in a
tier-L assembly.

## 2026-12-06 — T19: `diag-load` through the verb on the owner's PC, its first baseline committed

No engine or test code changed: T19's proof is the recorded commands and their output (A2), plus the one
committed baseline entry. Start commit `d93ccb1`.

**The machine and the build.** Owner's PC: AMD Ryzen 9 9950X3D (16 cores, 32 logical), Windows 11 Pro
10.0.26200, .NET SDK 10.0.404. Release, code at `d93ccb1`
(`dotnet build -c Release Economicon.slnx` and `dotnet build -c Release benchmarks/Economicon.Benchmarks`,
both `Build succeeded, 0 Warning(s), 0 Error(s)`). Every run below is one new process of
`src/Economicon.Cli/bin/Release/net10.0/econ.exe` or of
`benchmarks/Economicon.Benchmarks/bin/Release/net10.0/Economicon.Benchmarks.exe` — the marked executable A10
chose, the same one `dotnet run` starts. Working directory the repo root, so the verb's default baseline
path (`benchmarks/baselines.jsonl`) is this worktree's.

**How quiet the PC was.** T1's sense of quiet (nothing started by me, the usual desktop running): the
machine as a whole read 13.1, 4.9 and 6.6 % busy over three one-second samples before the first run, around
T1's quiet range of 5.0 to 12.5 % with the first sample a little above it. Open and idling throughout: two `steamwebhelper`, two `Scapewatch`,
`dllhost`, Docker Desktop, Chrome, and this Claude session. Nothing was built, tested or started beside the
runs; the full gate was run only after all of them.

### 1. The baseline, recorded through the verb and committed

`src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine` before recording, exit 1:

```
FAILED  engine:diag-load: median 57100 ns, 99th percentile 116000 ns, maximum 529200 ns, hitches 0, bytes 0
        engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.
```

Then five `econ bench engine --record` runs (T17's one pass per invocation; each run of a baseline is its own
process, A8). Each exits 1 while the baseline is being recorded, as T17 decided (a run is never judged
against the baseline it is part of):

| recording run | median | 99th percentile | maximum | hitches | bytes | exit |
|---|---|---|---|---|---|---|
| 1 | 56,600 ns | 127,700 ns | 547,200 ns | 0 | 0 | 1 |
| 2 | 56,400 ns | 109,800 ns | 600,300 ns | 0 | 0 | 1 |
| 3 | 56,400 ns | 119,500 ns | 570,700 ns | 0 | 0 | 1 |
| 4 | 56,400 ns | 144,500 ns | 975,200 ns | 0 | 0 | 1 |
| 5 | 56,800 ns | 109,900 ns | 732,000 ns | 0 | 0 | 1 |

The fifth run's line: `recorded the baseline of engine:diag-load from 5 runs: median 56400 ns, 99th
percentile 119500 ns, maximum 600300 ns. This run was not judged against it.` Each number is the median of
the five taken on its own (T1): medians sorted 56,400 / 56,400 / **56,400** / 56,600 / 56,800; 99th
percentiles 109,800 / 109,900 / **119,500** / 127,700 / 144,500; maxima 547,200 / 570,700 / **600,300** /
732,000 / 975,200. The transient `benchmarks/baselines.recording.jsonl` was gone afterwards, as T17 built it.

The committed entry (`benchmarks/baselines.jsonl`, the whole file, commit `eba39b2`):

```
{"scenario":"engine:diag-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300}
```

`dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` — goal.md's own command, exit 0:

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32},"baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-measurement\\benchmarks\\baselines.jsonl","passed":1,"failed":0,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":56500,"percentile99Nanoseconds":111500,"maximumNanoseconds":682200,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300},"failures":[],"recorded":null}]}
```

Every number is inside the budget goal.md states (median 200 µs, 99th percentile 400 µs, maximum 2 ms, 0
bytes): median 56.5 µs is 28 % of its budget, the 99th percentile 111.5 µs is 28 %, the maximum 682.2 µs is
34 %, and the tick's thread allocated nothing. The text form of the same command prints
`ok      engine:diag-load: median 57000 ns, 99th percentile 110100 ns, maximum 805000 ns, hitches 0, bytes 0`
and exits 0.

### 2. Twenty runs in a row on unchanged code

`econ.exe bench engine --json`, twenty new processes back to back, nothing else started
(`tmp/t19/twenty-*.json`, `tmp/t19/twenty.csv`). **All twenty exited 0.**

| run | median (ns) | 99th (ns) | maximum (ns) | hitches | bytes |
|---|---|---|---|---|---|
| 1 | 56,400 | 112,300 | 559,400 | 0 | 0 |
| 2 | 56,600 | 108,900 | 604,400 | 0 | 0 |
| 3 | 56,400 | 109,600 | 662,600 | 0 | 0 |
| 4 | 56,400 | 110,900 | 556,700 | 0 | 0 |
| 5 | 56,500 | 112,400 | 592,600 | 0 | 0 |
| 6 | 56,900 | 111,000 | 753,000 | 0 | 0 |
| 7 | 56,300 | 108,800 | 595,400 | 0 | 0 |
| 8 | 56,400 | 114,500 | 901,000 | 0 | 0 |
| 9 | 56,500 | 108,200 | 772,700 | 0 | 0 |
| 10 | 56,500 | 110,000 | 768,400 | 0 | 0 |
| 11 | 56,400 | 108,200 | 845,100 | 0 | 0 |
| 12 | 56,500 | 121,300 | 603,400 | 0 | 0 |
| 13 | 56,400 | 110,800 | 852,800 | 0 | 0 |
| 14 | 56,700 | 110,400 | 685,500 | 0 | 0 |
| 15 | 56,600 | 108,600 | 768,500 | 0 | 0 |
| 16 | 56,600 | 114,000 | 655,900 | 0 | 0 |
| 17 | 56,400 | 109,900 | 580,600 | 0 | 0 |
| 18 | 56,400 | 108,200 | 572,100 | 0 | 0 |
| 19 | 56,400 | 109,600 | 558,200 | 0 | 0 |
| 20 | 56,700 | 123,800 | 767,700 | 0 | 0 |

Lowest to highest: median 56,300 to 56,900 ns (1.1 % spread), 99th percentile 108,200 to 123,800 ns
(14.4 %), maximum 556,700 to 901,000 ns (61.8 %). Hitches 0 and bytes 0 in all twenty.

Against the committed baseline the margins are wide: the highest median is 0.9 % over the stored 56,400 ns
where 10 % fails, and the highest 99th percentile 3.6 % over the stored 119,500 ns where 25 % fails. **No
tolerance moved**, so no decision record and no assumption was needed for it; 10 % and 25 % stand as T1
chose them. Beside T1's 150 quiet runs of the old program the new harness's median spread is tighter (1.1 %
here against 6.2 %) and its 99th percentile's is the same or a shade wider (14.4 % against 14.0 %) — over 20
runs against 150, and T1 found that range growing just by adding a third set, so the comparison says only
that the new harness is not noisier, not that it is quieter. Ten further runs of the verb
follow in section 3, also all exit 0: thirty clean runs in a row in all.

The maximum is the number that swings (61.8 % here, 81.2 % in T1's quiet sets), which is why goal.md holds
it to the scenario's own budget and never to the baseline. Its worst run, 901,000 ns, is 45 % of the 2 ms
budget.

### 3. The old benchmark program beside the verb, ten alternating pairs

One run of `Economicon.Benchmarks.exe`, then one of `econ.exe bench engine --json`, ten times
(`tmp/t19/pairs.csv`). All ten old runs exited 0 and all ten verb runs exited 0. Microseconds:

| pair | old median | old 99th | old max | verb median | verb 99th | verb max |
|---|---|---|---|---|---|---|
| 1 | 56.4 | 144.5 | 577.9 | 56.5 | 128.4 | 619.5 |
| 2 | 58.4 | 151.5 | 562.8 | 56.9 | 129.8 | 790.0 |
| 3 | 56.9 | 144.1 | 541.1 | 56.6 | 125.3 | 746.1 |
| 4 | 56.3 | 144.5 | 632.6 | 56.4 | 111.5 | 698.7 |
| 5 | 56.6 | 142.9 | 479.6 | 56.5 | 109.8 | 853.9 |
| 6 | 56.6 | 144.3 | 572.0 | 56.8 | 111.7 | 1,003.0 |
| 7 | 56.6 | 143.9 | 508.2 | 56.6 | 113.1 | 593.7 |
| 8 | 57.0 | 140.7 | 498.7 | 56.4 | 117.3 | 580.8 |
| 9 | 56.7 | 142.6 | 560.6 | 56.4 | 127.9 | 936.6 |
| 10 | 56.5 | 146.3 | 455.3 | 56.9 | 128.5 | 952.1 |

**The medians agree.** Old 56.3 to 58.4 µs, median of the ten 56.6 µs; verb 56.4 to 56.9 µs, median of the
ten 56.55 µs. The two differ by **0.09 %**, far inside the 10 % goal.md allows, so the provisional 10 %
stands untouched and no tolerance was settled here either. Both also sit inside M0's recorded range for the
old program on this PC (median 54.7 to 57.6 µs).

**The 99th percentile does not agree, and the cause is the warm-up, not the tick.** The verb's 99th
percentile is 15.9 % lower than the old program's (medians of the ten: 121.3 against 144.2 µs), and the two
ranges do not overlap: 108.2 to 123.8 µs over the twenty runs above against 136.4 to 155.5 µs over T1's 150
quiet runs. The two loops time the same thing — `ScenarioMeasurement.Of` and
`DiagLoadBenchmark.Run` both take a timestamp, run one tick and take another, over 10,000 ticks after 100
warm-up ticks, and both read the 99th percentile by the same nearest-rank rule
(`ScenarioMeasurement.AtPercent`, `DiagLoadCost.AtPercent`) — so the difference is in what the process has
already compiled when the measured ticks start. A9 measured that 2,550 to 2,770 of `diag-load`'s 10,000
measured ticks run in code tiered compilation has not finished with, and that those ticks are most of the
99th percentile and the maximum. The verb runs code before the scenario that the old program does not (the
CPU model through CPUID, the baseline file, `JsonDocument`), so tiering is further along when tick 1 is
timed. Measured, three pairs with `DOTNET_TieredCompilation=0` set for both:

| run | old (median / 99th / max, µs) | verb (median / 99th / max, µs) |
|---|---|---|
| 1 | 60.2 / 67.9 / 155.5 | 59.8 / 65.1 / 88.4 |
| 2 | 59.9 / 74.7 / 98.0 | 59.6 / 62.5 / 101.5 |
| 3 | 59.6 / 71.9 / 197.4 | 59.5 / 62.4 / 142.4 |

With tiering off the two agree on the median and the 99th percentile: the 99th percentile gap falls from
22.9 µs to 2.8, 12.2 and 9.5 µs and both drop to about 62 to 75 µs, near the steady tick A9 measured at 57 to
65 µs, and the median is the same in both harnesses, about 5 to 7 % slower than with tiering on (59.5 to
60.2 µs against 56.3 to 56.9 µs) because tier-1 code never arrives.

**No cause is claimed for the maximum.** It reads 39 % higher in the verb over these ten pairs (768.1 against
550.9 µs), which is the opposite sign to what an earlier warm-up would do, and ten pairs cannot resolve a
difference that size in a number whose own run-to-run spread is 61.8 % over the twenty runs above and 81.2 %
over T1's 150 quiet runs: the two ranges all but overlap (old 449.7 to 815.0 µs in T1, verb 556.7 to
901.0 µs here). With tiering off the three pairs' maxima are 155.5/88.4, 98.0/101.5 and 197.4/142.4 µs
(old/verb) — no agreement either way. Both harnesses' maxima sit well inside the 2 ms budget, which is what
the maximum is judged against and why goal.md never holds it to a baseline; whether the verb's maximum really
differs from the old program's would take the tens of runs each that T1 needed for the spread. Nothing is changed by this: `DOTNET_TieredCompilation` was set for the experiment only, and the
baseline and every judged run above are the default build A10 chose. What it means for the owner is that the
verb's 99th percentile for `diag-load` (about 110 to 130 µs) is **not comparable with M0's number for the
same scenario** (139 to 141 µs): the scenario and the budget are the same, the tick is the same, and the 99th
percentile is read earlier in the process's warm-up. The budget (400 µs) is met with three times the room
either way.

### 4. Recording over the committed baseline (looked at on the real file, not only in a test)

`econ.exe bench engine --record` with the entry in place, exit 2 and nothing touched:

```
Every scenario of 'engine' already has a baseline for AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors: engine:diag-load. A stored baseline is never written over: remove the entry from 'C:\Users\Trenton\source\repos\economicon--m1-measurement\benchmarks\baselines.jsonl' and record it again. Nothing was measured.
```

`Get-FileHash` of `benchmarks/baselines.jsonl` before and after is the same hash, `git status --porcelain`
printed nothing, and no `benchmarks/baselines.recording.jsonl` was left behind. This is outcome 4's "asked
to record over an existing one, it changes no file and exits 2 naming the entry", on the committed file.

### Looked at, not only the tests
- The committed baseline file itself, whole: one line, one machine, one scenario, the four machine facts
  written out as A12 chose and the three numbers the fifth recording run printed.
- Both report forms of the verb (text and `--json`) for the same suite, through `econ.exe` and through
  `dotnet run`, before and after the baseline existed: the missing-baseline advice, the recording lines, and
  the `ok` line with the baseline beside the measured numbers.
- The two measurement loops side by side (`ScenarioMeasurement.Of`, `DiagLoadBenchmark.Run`) and both
  percentile rules, to find where the tail difference comes from rather than only reporting it.

### Evidence
- `check.ps1` before the task: `build 1.3s`, `tests (fast) 2.3s`, `guard scan 1.4s`, `GREEN in 4.9s`.
- `check.ps1 -Full` after it: `build 1.7s`, `tests (all) 28.3s`, `guard scan 1.4s`, `GREEN in 31.4s`.
- 43 runs of the verb in all: 1 first plain run before any baseline (exit 1, the baseline missing), 5
  recording runs (exit 1 each), 1 plain `--json` run straight after recording (exit 0; median 56,500 ns, 99th
  percentile 111,600 ns, maximum 605,700 ns, `tmp/t19/json-first.txt`), 2 of goal.md's `dotnet run` form (exit
  0), the 20 in a row (exit 0), the 10 paired (exit 0), 3 with `DOTNET_TieredCompilation=0` (exit 0), and 1
  refused recording (exit 2, nothing measured). Every judged run exited 0 with every number inside the budget,
  0 bytes and 0 hitches throughout.
- Raw output kept under git-ignored `tmp/t19/` (A3): `record-1..5.txt`, `json-first.txt`, `owner-step2.json`,
  `twenty-1..20.json`, `twenty.csv`, `pairs.csv`. The three `DOTNET_TieredCompilation=0` pairs were read from
  the console and are written out in section 3 only.

### Follow-ups noticed (none is a task)
- The verb reads `diag-load`'s 99th percentile about 16 % lower than the old benchmark program because of
  where the process's warm-up has got to, not because the tick differs (section 3). A warm-up long enough to
  leave tiering behind would make the number the tick's and the two harnesses' 99th percentiles equal; that
  changes `diag-load`'s definition, which is the owner's (A9). Whether the maximum also differs is not known
  from ten pairs and would need tens of runs each.
- `benchmarks/baselines.jsonl` is not in `quality/protected-paths.txt`, so nothing but this rule stops an
  agent re-recording it after the owner removes an entry (goal.md, *Out*: adding that line is the owner's).

### Review (T19)
Range `d93ccb1..eba39b2` plus the working tree. First pass: CHANGES REQUIRED, four findings, all about the
record rather than the measurements. The reviewer re-derived the committed entry from the five recording runs,
every percentage in the entry, and every table against `tmp/t19/`, and reproduced exit 0 against the committed
baseline and exit 2 on a refused re-recording. The findings and the fixes: (1) the tail explanation claimed the
warm-up as the cause of the maximum's 39 % too, which is the opposite sign to what an earlier warm-up does and
is unresolvable at ten pairs against the maximum's own 61.8 to 81.2 % spread — section 3 now claims the
warm-up for the 99th percentile only and says plainly that no cause is claimed for the maximum; (2) "the new
harness's own spread is narrower" contradicted the 14.4 % against 14.0 % it quoted — it now says the median
spread is tighter, the 99th percentile's the same or a shade wider over a fifth of the runs, and concludes only
that the new harness is not noisier; (3) the run count said 35 where its own breakdown summed to 39 and left
out three runs — it is 43 with every run listed, including `tmp/t19/json-first.txt`'s numbers; (4) two of the
three load samples sat outside the quiet range they were said to be inside. Second pass: **PASS**, with every
changed number re-derived and the three acceptance criteria each tied to the raw output that proves it.
`check.ps1 -Full` on the fixed tree: `build 1.1s`, `tests (all) 24.9s`, `guard scan 1.2s`, `GREEN in 27.2s`
(the reviewer's own run; mine before the fixes: `GREEN in 31.4s`). T19 passes.

## 2026-12-06 — T20: the final proof — both gates, 60 fast-tier runs, tradegame-game, CI, the owner's steps

No engine, test or data file changed: T20 runs the commands the goal's last outcome asks for and records them
(A2). Start commit `cd91814`. Every run below is on the owner's PC (AMD Ryzen 9 9950X3D, 16 cores, 32
logical), Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, with a clean tree, at `cd91814` or at `69ddda2` — this
entry's own commit, which differs from `cd91814` in nothing but this entry.

### 1. Both gates here, beside the planning baseline

A gate's time depends on what else the PC is doing, so one reading is not a number. Five readings of each
were taken on this code: three of mine (`cd91814` and `69ddda2`, which differ only in progress.md) and two the
reviewer took independently on the same PC. The planning baseline is a single reading, which is all there is
of it.

| gate | planning baseline (`a70caa9`, one reading) | T20, the range over five readings |
|---|---|---|
| `check.ps1 -Full` | `build 2.1s`, `tests (all) 22.8s`, `guard scan 0.3s`, **GREEN in 25.2s** | `build 1.1 to 2.2s`, `tests (all) 24.9 to 28.6s`, `guard scan 1.3 to 1.4s`, **GREEN in 27.3 to 31.9s** |
| `check.ps1` (fast) | `build 1.0s`, `tests (fast) 1.9s`, `guard scan 0.3s`, **GREEN in 3.2s** | `build 1.1 to 2.0s`, `tests (fast) 2.1 to 2.6s`, `guard scan 1.2 to 1.4s`, **GREEN in 4.4 to 6.1s** |

Mine were `GREEN in 27.3s`, `28.7s` and `30.9s` full, `4.4s`, `4.7s` and `5.0s` fast; the reviewer's `31.9s`
and `31.3s` full, `6.1s` and `4.8s` fast (its fast readings' parts, which only it saw: `build 2.0s` /
`tests (fast) 2.6s` / `guard scan 1.4s`, and `build 1.2s` / `2.2s` / `1.4s`). So the full gate is 2.1 to 6.7 s
slower than the planning reading and the fast gate 1.2 to 2.9 s slower — seconds, not minutes (workflow doc:
*seconds of gate time are not worth a task*). Where the time went, and it is not the new tests alone:

- **Tests, +2.1 to 5.8 s full / +0.2 to 0.7 s fast.** The goal added tests and removed none: across `tests/`
  and `testmods/`, 88 added `[Test]` lines and 41 added `[TestCase` lines — 129 cases — and 0 of either
  removed (`git diff --unified=0 origin/main...HEAD -- tests testmods`). The fast tier now runs 309 of them
  (counted from every run's `.trx` in section 2). Each test stays inside the gate's own 1 s per-test limit,
  which `check.ps1` enforces (`scripts/check.ps1:22`) and which is green with room to spare: over all 18,540
  durations in the 60 runs' `.trx` files, the slowest single fast test was
  `Diag_RunTwiceWithTheSameArguments_WritesTheSameBytes("log.jsonl")` at 78 ms.
- **Guard scan, +1.0 s, and it is the branch's changed files, not the repo.** The scan walks the added and
  removed lines of the branch's diff against `main`, and it does so with **one `git diff` process per changed
  file** (`Get-AddedAndRemovedLines`, `scripts/check.ps1:177-191`, called at `scripts/check.ps1:285`). It
  reads only the watched globs — `*.cs`, `*.csproj`, `*.props`, `*.targets`, `*.rsp`, `*.slnx`,
  `*.globalconfig`, `*.editorconfig`, `*.yml`, `*.yaml` (`scripts/check.ps1:179`) — so this goal's markdown
  under `work/m1-measurement/` is never walked and is not why the scan got slower. What grew is the number of
  changed watched files: **55** of them now, against none at planning. Timed here, those 55 per-file `git
  diff` calls take 0.80 s on their own (4,517 output lines), while the two whole-repo `git grep` passes that
  look for removed tests (`scripts/check.ps1:322-323`) take 0.05 s together and the name-only call that lists
  the files 0.02 s — so the per-file pass is nearly the whole reading. It grew with the branch through the
  goal: 0.3 s at planning, 0.4 s at T3 (`639bf81`), 1.2 to 1.4 s now. For the record the branch holds 65
  commits and `64 files changed, 8500 insertions(+), 71 deletions(-)` at `cd91814`
  (`git diff --shortstat origin/main...HEAD`) — 8,571 added-or-removed lines, 4,364 of them in
  `work/m1-measurement/` and so invisible to the scan. The whole cost falls back to a near-empty diff the
  moment the pull request is merged, so there is nothing here to fix.

### 2. The fast test tier, 60 runs in a row

The gate's own fast-tier command, one new `dotnet test` process per run, nothing else started, a `trx` per
run kept under git-ignored `tmp/t20/runs/` with a summary in `tmp/t20/sixty.csv` (`tmp/t20/sixty.ps1`):

```
dotnet test Economicon.slnx -c Debug --no-build --nologo -v q --filter 'TestCategory!=Slow'
```

**All 60 runs exited 0. 309 tests passed in every one of them; no test failed, was skipped or was
inconclusive in any run — no allocation-test failure and no other failure at all.** Each run took 1.6 to
1.7 s. That is 18,540 test results in all.

Among them, 60 runs each of **every test that calls the helper**. There are 21 such cases in the fast tier,
across the 17 `Allocation.Measure` call sites that `git grep -n "Allocation\.Measure" -- tests testmods`
lists (its eighteenth line is a comment):

- **the five M0 tests T5 moved onto the helper** — `OpenZone_AfterWarmUp_AllocatesNothingPerZone`
  (`tests/Economicon.Core.Tests/ProfilerTests.cs:127`), `AddRecordAndSample_AfterWarmUp_AllocateNothing`
  (`MetricSamplerTests.cs:164`), `Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall` and
  `Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall` (`JsonLinesLogTests.cs:334,349`), and
  `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing` (`tests/Economicon.Cli.Tests/DiagLoadTests.cs:82`);
- **the helper's own 14 cases** in `tests/Economicon.Testing.Tests/` — `AllocationTests`' twelve
  (`Measure_WarmUpAndMeasuredRuns_RunsTheCodeOncePerRunHandingItTheRunsNumber`,
  `Measure_NoMeasuredRun_ThrowsNamingMeasuredRuns` × 2, `Measure_NoWarmUpRun_ThrowsNamingWarmUpRuns` × 2,
  `Measure_NoCode_ThrowsNamingRun`, `Measure_AnEmptyPieceOfCode_ReturnsExactlyZero`,
  `Measure_CodeThatAllocatesNothing_ReturnsExactlyZero`,
  `Measure_OneSmallObjectInOneOfTenThousandMeasuredRuns_ReturnsMoreThanZero` × 3 and
  `Measure_AnObjectInTheLastWarmUpRun_DoesNotCountIt`) and `AllocationBesideOtherFixturesTests`' two
  (`Measure_InAFixtureThatRunsBesideOthers_RefusesNamingNonParallelizableAndRunsNothing`,
  `Measure_OnAThreadNUnitDidNotStart_RunsTheCode`);
- **T4's loud failure**, in the test host of its own that collects in the background —
  `Measure_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing`
  (`tests/Economicon.Testing.BackgroundCollection.Tests/AllocationTests.cs:13`);
- **the mod's, T6's** — `WorkshopTests.RunTick_AfterWarmUp_AllocatesNothing`
  (`tests/Economicon.Cli.Tests/WorkshopTests.cs:27`), which reaches the helper through its public API alone.

So T2's two checks (the collector's latency mode and the NUnit worker, A7) were exercised 60 times over
without one false reading, and the two ways the helper refuses to measure fired 60 times each on purpose.

The fast tier's other allocation tests do not go through the helper, and they too ran 60 times green. The
verb's own measurement reads the counter inside `ScenarioMeasurement.Of`
(`src/Economicon.Cli/ScenarioMeasurement.cs:32,40`), so its six cases
(`Of_AScenarioThatDoesNothing_AllocatesExactlyNothingOnTheTicksThread`,
`Of_AScenarioThatAllocatesNothing_AllocatesExactlyNothingOnTheTicksThread`,
`Of_OneSmallObjectInOneMeasuredTick_AllocatesMoreThanNothing` × 3 and
`Of_AnObjectAllocatedInAWarmUpTick_IsNotCounted`,
`tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs:127,139,163,187`) measure the verb, not
`Economicon.Testing`. And the sixth old allocation test,
`Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`
(`tests/Economicon.Benchmarks.Tests/DiagLoadBenchmarkTests.cs:14`), reads the old program's own counter
(progress.md, *Planned*).

`git grep -n GetAllocatedBytes -- tests` **prints nothing** (exit 1). Over the whole repo the counter is left
only where it belongs: `src/Economicon.Testing/Allocation.cs:39,45` (the helper), `src/Economicon.Cli/
ScenarioMeasurement.cs:32,40` (the verb's own measurement) and `benchmarks/Economicon.Benchmarks/
DiagLoadBenchmark.cs:34,44` (the old program, which goal.md leaves alone), plus prose in `work/`.

### 3. `tradegame-game` built against this worktree

`tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before the run. With the environment
variable `EngineRoot` set to `C:/Users/Trenton/source/repos/economicon--m1-measurement/` and the working
directory in that repo, `pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build             1.2s
[ok  ] tests (all)       1.7s
[ok  ] guard scan        0.2s
GREEN in 3.1s
```

exit 0. **`git -C ../tradegame-game status --porcelain` printed nothing after the run** — no file in that repo
changed, and no commit was made there (goal.md, *Out*). That it was this worktree's engine and not the main
checkout's: the game's `src/Game/bin/Release/net10.0/Economicon.Core.dll` is this worktree's
`src/Economicon.Core/bin/Debug/net10.0/Economicon.Core.dll` — both 26,112 bytes, both `17:14:59` — while the
main checkout's copy is a different, older file (23,552 bytes, `14:22:57`).

### 4. CI on the goal branch

Run <https://github.com/tgg12321/economicon/actions/runs/47715030260>, triggered by the push of `cd91814`
(`headSha` `cd91814f6c5e98a5905aa8c299b79938728b2406`, the branch's latest commit before this entry),
conclusion **success**, all four jobs green:

| job | result |
|---|---|
| `check (windows-latest)` | ✓ 1m50s |
| `check (ubuntu-latest)` | ✓ 1m45s |
| `check (macos-latest)` | ✓ 1m35s |
| `native-aot` | ✓ 36s |

The only annotations are the runners' two standing notices (Node 20 deprecation in
`actions/checkout@v4`/`setup-dotnet@v4`, and macOS arm64 queue capacity), both on `main` as well and neither a
failure. T20's own commits touch `work/` only, so plan.json's note does not ask for the proof again — but the
branch's head has its own green run all the same: pushing this entry as `69ddda2` gave run
<https://github.com/tgg12321/economicon/actions/runs/47716054877> (`headSha`
`69ddda2954e1fbaf4311c7fafc8f8f984fd852c3`), conclusion **success**, the same four jobs green
(`check (windows-latest)` 2m58s, `check (ubuntu-latest)` 2m4s, `check (macos-latest)` 1m22s, `native-aot`
30s).

### 5. The owner's own steps, walked through

Each step is goal.md, *How the owner will check it*. Release build, working directory the repo root, the PC
quiet (nothing built, tested or started beside these runs).

**Step 1 — `pwsh scripts/check.ps1 -Full`: green.** Section 1.

**Step 2 — `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0.**

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32},"baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-measurement\\benchmarks\\baselines.jsonl","passed":1,"failed":0,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":56000,"percentile99Nanoseconds":113100,"maximumNanoseconds":845300,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300},"failures":[],"recorded":null}]}
```

`diag-load` with its numbers, the machine and the baseline it compared with, all inside goal.md's budget
(median 56.0 µs of 200 µs, 99th percentile 113.1 µs of 400 µs, maximum 845.3 µs of 2 ms, 0 bytes, 0 hitches)
and inside the regression tolerances (the median 0.7 % *under* its baseline of 56,400 ns; the 99th percentile
5.4 % under its 119,500 ns).

**Step 3 — open the baseline file: one entry for this PC and `diag-load`.** `benchmarks/baselines.jsonl`, the
whole file, one line:

```
{"scenario":"engine:diag-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300}
```

**Step 4 — halve the stored median and run again: exit 1, naming `diag-load` and `median`.** With
`"medianNanoseconds":56400` edited to `28200` and nothing else changed, the text form:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: C:\Users\Trenton\source\repos\economicon--m1-measurement\benchmarks\baselines.jsonl

FAILED  engine:diag-load: median 55400 ns, 99th percentile 113100 ns, maximum 765700 ns, hitches 0, bytes 0
        engine:diag-load: the median of 55400 ns is more than 10 % over its baseline of 28200 ns.

1 scenario: 0 passed, 1 failed.
```

exit 1, and the step's own `--json` form the same way:

```
{"suite":"engine",...,"passed":0,"failed":1,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":55400,"percentile99Nanoseconds":107400,"maximumNanoseconds":818500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":28200,...},"failures":["engine:diag-load: the median of 55400 ns is more than 10 % over its baseline of 28200 ns."],"recorded":null}]}
```

Only the median failed, as the edit intended: the 99th percentile and the maximum were still judged against
their untouched stored numbers and passed. **The edit was then undone** (`git checkout --
benchmarks/baselines.jsonl`); the file reads `56400` again and `git status --porcelain` prints nothing.

**Step 5 — the decision records.** *Scope* asks for four, and progress.md holds each (plus twenty more):

| what *Scope* asks | the record |
|---|---|
| how bytes are counted exactly | *how bytes are counted and how the measured code is handed over* (T2, line 344), with *how the helper stays exact beside fixtures that run in parallel* (T2, line 470) |
| how a scenario is timed and kept apart from the others | *how a tick is timed and the numbers taken* (T7, line 1208) and *how scenarios are kept apart* (T7, line 1144) |
| what identifies a machine | *what identifies a machine* (T8, line 1475), with *how each fact is read on Windows, Linux and macOS ARM64* (line 1537) and *a fact that cannot be read* (line 1632) |
| how a baseline is taken from noisy runs | *how a baseline is taken from noisy runs* (T1, line 198), with *the regression tolerances* (T1, line 247) |

**Step 6 — GitHub Actions.** Section 4.

### Looked at, not only the tests

The whole of T20 is looking rather than testing: 60 real runs of the gate's own test command, the real
`econ.exe` and `dotnet run` against the real committed baseline file, the real file opened and edited by hand,
a sibling repo's real gate, and the CI run's real jobs. Nothing was asserted by a test that was not also seen
happen.

### Evidence
- `check.ps1 -Full` five times, mine and the reviewer's: `GREEN in 27.3s`, `28.7s`, `30.9s`, `31.9s`,
  `31.3s`; `check.ps1` five times: `GREEN in 4.4s`, `4.7s`, `5.0s`, `6.1s`, `4.8s` (section 1).
- 60 of 60 fast-tier runs exit 0, 309 passed and 0 failed, skipped or inconclusive in each (section 2);
  `tmp/t20/sixty.csv`, `tmp/t20/runs/run1..60/`.
- `tradegame-game`: `GREEN in 3.1s`, exit 0, `git status --porcelain` empty (section 3).
- CI run `47715030260` on `cd91814`: success, four of four jobs green; and run `47716054877` on this entry's
  own commit `69ddda2`: success, the same four jobs green (section 4).
- The verb run 3 more times by hand for the owner's steps: exit 0 against the real baseline, exit 1 twice with
  the median halved. 0 bytes and 0 hitches in all three.
- Raw output under git-ignored `tmp/t20/` (A3).

### Follow-ups noticed (none is a task)
- `.claude/rules/performance.md` and `.claude/rules/tests.md` still say "until `econ bench` exists". It
  exists now; agents cannot edit those files, so the summary reminds the owner (goal.md, *Out*).
- The guard scan's cost grows with the branch's diff (section 1). It is bounded by a pull request's lifetime
  and is seconds, not minutes, so there is nothing to do; worth remembering only if a branch ever lives long
  enough for the scan to reach minutes.

### Review (T20)
Range `cd91814..69ddda2`. First pass: **CHANGES REQUIRED**, five findings, every one about the accuracy of
the record rather than about anything measured — which is the right place to be strict, because in this task
the record *is* the deliverable. The reviewer reproduced everything substantive independently: both gates
green here, all 60 runs re-derived from the `.trx` files with its own parser (309 passed, no other outcome, in
every run), the empty grep, `tradegame-game` green and clean with the DLL-identity check, the CI run exactly
as quoted, the owner's steps 2 to 4 down to the wording and the arithmetic, and all four decision records at
the lines cited. The findings and the fixes:

1. The list of allocation tests in section 2 was built from a grep of test *names*, not from the helper's
   callers, so it was wrong on both sides: it put `ScenarioMeasurementTests`' `Of_*` tests under "the helper's
   own" (they go through `ScenarioMeasurement.Of`, which reads the counter itself) and left out 14 of the 21
   cases that do call `Allocation.Measure` — 10 methods, among them T4's background-collection test and the
   whole of `AllocationBesideOtherFixturesTests`. Of the 21 the old list had named 7 correctly. Re-derived from `git grep -n "Allocation\.Measure" -- tests
   testmods`: 21 fast-tier cases over 17 call sites, now listed in four groups with file and line, and the
   tests that measure the verb rather than the helper named separately.
2. Section 4 promised the CI run for this entry's own commit "below in *Evidence*" and `Evidence` held only
   the run for `cd91814`. Run `47716054877` on `69ddda2` (success, the same four jobs) is now written out in
   both places.
3. The guard-scan explanation named the wrong mechanism and the wrong numbers. `scripts/check.ps1:259` is a
   blank line; the line walk is `Get-AddedAndRemovedLines` (`:177-191`, called at `:285`), it spawns one
   `git diff` per changed file, and it reads only ten source globs — so this goal's markdown is never walked
   and cannot be why the scan got slower. Re-measured here: 55 changed watched files, 0.80 s for their
   per-file diffs against 0.05 s for both `git grep` passes. The arithmetic was out too: 8,500 + 71 = 8,571
   added-or-removed lines, not the 8,699 a `grep -c '^[+-]'` gives (it counts the `+++`/`---` headers), and
   4,364 of them in `work/`, not 4,372. The conclusion — the branch's diff, not the repo, and it resets on
   merge — survived; the explanation was rewritten around what was actually measured.
4. "131 added `[Test]`/`[TestCase]` lines" counted two `[TestBench...]` collection-expression lines. It is
   88 `[Test]` + 41 `[TestCase` = 129, and 0 removed.
5. (nit) The reviewer's own two gate readings were slower than the two recorded (`31.9s`/`31.3s` full against
   `27.3s`/`28.7s`), which is PC load, not a false claim — but the goal's summary will quote these as the
   "before and after", so one reading each is not enough. A third was taken (`30.9s` full, `5.0s` fast) and
   section 1 now reports the range over all five readings, mine and the reviewer's, and says which are whose.

Everything in findings 1 to 4 was re-derived here before it was written, not copied from the report. Second
pass: see below.

### T20 does not pass: CI on the branch's head is red

The reviewer's second pass found what my own section 4 had missed, because it happened after that section was
written: pushing `2db5c2b` gave run <https://github.com/tgg12321/economicon/actions/runs/47717469782>
(`headSha 2db5c2b7e93c8163d453d9d2d9d0f11338332b0a`), conclusion **failure**. `native-aot`,
`check (ubuntu-latest)` and `check (macos-latest)` passed; `check (windows-latest)` went `RED in 115.7s` on a
slow-tier test of this goal's own code:

```
Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated
  Expected: String containing "ok engine:diag-load: median 0 ns, ..., hitches 0, bytes 0"
  But was:  "... FAILED engine:diag-load: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0,
             bytes 98352   engine:diag-load: the measured ticks allocated 98352 bytes on the tick's thread,
             where the budget is zero. 1 scenario: 0 passed, 1 failed."
```

(`tests/Economicon.Cli.Tests/EngineSuiteTests.cs:85`.) So **T20's third acceptance criterion is not met and the
task does not pass.** Every other criterion of it is proven above and nothing in them changes; what is missing
is a green CI run on the branch's head, and getting one by pushing again would be papering over a defect in
code this goal built. That is the one thing the goal's own standard for the helper — "never quietly wrong" —
forbids doing to the verb.

**How often, and what else has been red.** Across all 67 CI runs of this branch: 59 success, 8 failure. Of the
8, **six** are a pre-existing windows flake in a test this goal never touched
(`Economicon.Quality.Tests.Run_OfABuildThatOutlivesItsTimeout_ThrowsAndLeavesNoBuildProcessRunning`, an
`IOException` in `ScratchFolder.Dispose` on a scratch file another process still holds — runs `47713038999`,
`47700204532`, `47695765657`, `47692693540`, `47649629488`, `47649334645`), one (`47699465911`) left no test
failure in its log, and **one — `47717469782` — is this allocation failure**. So it is about 1 windows run in
40 on this branch, not the "roughly one in three" the review estimated from the single case; it is still a
failure that cannot be allowed to stand.

**What is known about the cause.** It is not reproducible on the owner's PC: the reviewer ran the test six
times in a row (`dotnet test tests/Economicon.Cli.Tests -c Debug --filter
FullyQualifiedName~Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad`) with 6 of 6 passing, and five full gates
between us are green. Two facts narrow it:

- **It is not a background collection.** `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj:5` sets
  `ConcurrentGarbageCollection=false`, and the built host's `Economicon.Cli.Tests.runtimeconfig.json` reads
  `"System.GC.Concurrent": false`. The fixture is `[NonParallelizable]`
  (`tests/Economicon.Cli.Tests/EngineSuiteTests.cs:13`). Both of the helper's guards would therefore have
  passed, and 98,352 B is far more than the up-to-8 KB a background collection can add (A7).
- **The verb's own measurement has neither guard.** `ScenarioMeasurement.Of` reads
  `GC.GetAllocatedBytesForCurrentThread` directly (`src/Economicon.Cli/ScenarioMeasurement.cs:32,40`) with no
  check of the collector's latency mode and no check of the NUnit worker — the two checks `Allocation.Measure`
  makes (`src/Economicon.Testing/Allocation.cs:30-31`). The named suspect is therefore A7's second mechanism,
  the table the runtime shares between threads and charges to whichever thread is calling when it grows: A7
  measured a single charge of 12,360 B, and 98,352 B is of the same shape (0x18030 — 96 KB and 48 bytes, as
  12,360 B is 12 KB and 72). goal.md's *Risks* said of exactly this one that it "cannot obviously be detected
  from inside the helper".

**A second defect found while looking, and it is in the shipped verb, not only in a test.**
`src/Economicon.Cli/Economicon.Cli.csproj:6-7` sets `ServerGarbageCollection=true` and
`ConcurrentGarbageCollection=true`, and `src/Economicon.Cli/bin/Release/net10.0/econ.runtimeconfig.json`
confirms `"System.GC.Concurrent": true`. So every real `econ bench` run measures bytes **with background
collection on** — the condition `Allocation.Measure` refuses outright, and which A7 measured reading wrong in
75 to 114 of 2,000 passes. It has not bitten yet: all 43 runs of T19 and the 3 of section 5 read `bytes 0`.
But `econ bench` can report bytes nobody allocated, and the goal's rule for those bytes is exact zero with no
tolerance. Neither of the two obvious remedies is an agent's to take: turning background collection off in
`econ` changes what `diag-load` measures and would need every committed baseline re-recorded, and widening the
byte assertion weakens a check (goal.md, *Owner decides*).

**What this earns.** A *Done when* item is not met without it and what the goal built is wrong for an input
the goal's own use reaches (a windows CI runner), so by the workflow doc's *Keep the goal the size it was
approved at* this is a new task, not a follow-up: **T21**, appended to plan.json, to find out which mechanism
it is with experiments, fix it where the fix is an agent's, and park it for the owner with the evidence where
it is not. T20's `depends` now names T21, so the CI proof is taken again after it and T20 is not picked up
again before then; nothing else in T20 or in any other task changed. The goal was planned with 20 tasks and
has grown by one, well inside the "more than half" the workflow doc asks to be told about.

### Review (T20), second pass
Range `69ddda2..2db5c2b`. **CHANGES REQUIRED**, one blocking finding and two nits. The blocking finding is the
red CI run above, which the reviewer found by checking the branch's head rather than taking section 4's run id
on trust — the right instinct, and the reason this task does not pass. It re-derived every one of the five
first-pass fixes and found them all correct: the 17 call sites and 21 cases (cross-checked against run 1's
`.trx`, 14 results for `Economicon.Testing.Tests` and 1 for the background-collection host, names matching one
for one), the head-commit CI run's four job times, the guard scan's mechanism and every number including that
`grep -c '^[+-]'` prints 8,699 because it counts 64 × 2 file headers, the 129, and the five readings'
attribution and arithmetic. Its own third timing of the scan (per-file diffs 1.28 to 1.38 s against 0.04 to
0.11 s for both `git grep` passes) is slower than my 0.80 s and reaches the same conclusion. The two nits are
fixed above: the fast-gate row now carries the parts of the reviewer's two readings, which only it saw
(`build` to 2.0 s, `tests (fast)` to 2.6 s, so the tests delta is +0.2 to +0.7 s), and finding 1's
retrospective count is 14 cases over 10 methods, not nine. I re-derived both before writing them. On the
estimate of how often the allocation failure happens I did not take the report's number: it is 1 windows run
in 40 on this branch, with six of the eight red runs a pre-existing flake in `Economicon.Quality.Tests`.

## 2026-12-06 — T21: the bytes nobody allocated, found and shut out

The 98,352 bytes of CI run `47717469782` are the runtime's **cast cache growing to its largest size**, charged
to the thread that happened to be casting. Not a background collection. `ScenarioMeasurement.Of` now reports a
byte count above zero only once a second pass of the same ticks has read it too, which takes a reproduction of
19 processes in 160 down to 0 in 160. The exact-zero rule did not move, no test was deleted, skipped or
loosened, and no baseline was re-recorded.

### Experiment 1: what size is a charge nobody made? (`tmp/t21/Cast`)
A console program with 72 generated interfaces and 72 generated classes, each class implementing every
interface: 5,184 distinct `(source, target)` casts, more than the runtime's cast cache can hold. The measuring
thread first casts its own 8 to 64 pairs until they are in the cache, so it inserts nothing new afterwards and
allocates nothing at all; then four churn threads start walking all 5,184 pairs, and the measuring thread
reads `GC.GetAllocatedBytesForCurrentThread()` around passes of 200 to 1,000 casts of its own pairs. Release,
`ConcurrentGarbageCollection=false`, so `GCSettings.LatencyMode` is `Batch` in every run below.

**60 processes, 40,000 passes each: 29 processes read bytes on a thread that allocated nothing.** Every
reading, and no other value appeared:

| bytes read | processes | what it is |
|---|---|---|
| 98,352 | 2 | the cast cache's table at 4,096 entries |
| 49,200 | 15 | the same at 2,048 |
| 24,624 | 10 | the same at 1,024 |
| 12,336 | 2 | the same at 512 |

Every one is `24 + 24 × (size + 1)`: `CastCache.CreateCastCache` allocates `new int[(size + 1) *
sizeof(CastCacheEntry) / sizeof(int)]` and `CastCacheEntry` is `uint _version` plus two `nuint` = 24 bytes, so
a table of 4,096 entries is `24 + 24 × 4,097 = 98,352` bytes — **the CI reading to the byte**. 4,096 is the
cache's maximum (`castcache.h:188`: "4096 * sizeof(CastCacheEntry) is 98304 bytes on 64bit"), which is why the
ladder stops there and why a process can be charged this at most once. The other table of the same shape, the
generic one T2 measured at 12,360 B, is the one M0 saw on its red ubuntu and macOS CI runs
(`work/m0-diagnostics/plan.json:255`): the same mechanism, a different table. `GC.CollectionCount(0/1/2)` was 0 in
every one of those processes: nothing was collected, so nothing about collection can explain them.

### Experiment 2: a background collection, reproduced and bounded (same program, `--alloc`)
Candidate A is the mechanism the helper already refuses. It is reproduced here, and ruled out as the cause of the CI reading three ways, all three with numbers:
- **Size.** It can only leave behind the unused part of a dropped allocation buffer, at most 8 KB; T2
  measured 104 to 7,912 B over eight processes. 98,352 B is twelve times the ceiling, and the four values
  above are a ladder of a table's sizes, not a spread.
- **The host.** `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj:5` sets
  `ConcurrentGarbageCollection=false` and the built `runtimeconfig.json` carries it, so the failing test host
  was in `Batch`, where T2 measured 0 off passes in 20 of 20 processes.
- **Reproducing one here, and what it takes.** `Cast.exe --churn 0 --alloc 8 --touch 128 --passes 3000
  --casts 100000` (`DOTNET_gcConcurrent=1`, eight threads making 1 MB arrays, 1,317 to 1,363 collections per
  process, `tmp/t21/out/alloc-touch.log`): **319, 346 and 345 non-zero passes of 3,000** in three processes,
  readings from 24 B to 8,048 B and none on the cast-cache ladder. So candidate A is real and, unlike the
  cast cache, it **repeats**: it is a race whose window is open whenever the thread holds a fresh allocation
  buffer. What it needs is that buffer: the same command with `--touch 0`, a measuring thread that allocates
  nowhere in its loop, read **1 non-zero pass of 9,000 over 3 processes** (1,560 to 1,843 collections each,
  one reading of 7,880 B, `tmp/t21/out/alloc-notouch.log`) — a thousandth of the rate (1,010 of 9,000 against 1 of 9,000), because the only buffer
  left to drop is whatever the thread was handed long before. Neither shape of it can reach
  98,352 B, which is what rules it out as the cause of the CI reading — this bullet is about what it can do,
  not about what it did there.

### Experiment 3: the same thing through `ScenarioMeasurement.Of` (`tmp/t21/Pass`)
A probe that references `Economicon.Cli` and measures a real `BenchmarkScenario` whose ticks allocate nothing
and cast (what diag-load's logging path does through the runtime's helpers), beside the same four churn
threads. `--old 1` measures the way `Of` did before this task — one pass, the counter read around the measured
ticks; `--old 0` calls `ScenarioMeasurement.Of` itself. 50 measured ticks, 200 passes per process.

| the measurement | processes | processes that read bytes nobody allocated | readings |
|---|---|---|---|
| one pass (`Of` before T21) | 160 | **19** | 98,352 × 13, 49,200 × 2, 24,624 × 1, 147,552 × 2, 172,176 × 1 |
| `Of` with the second pass | 160 | **0** | — |

The two larger readings are sums of the same ladder (`49,200 + 98,352` and `24,624 + 49,200 + 98,352`): two
and three growths inside one measured region. **19 in 160 is 1 in 8.4**; the fault on CI was 1 windows run in
40, in a host whose other threads cast far less eagerly than four threads doing nothing else.

### Decision: what the verb does with a byte count it cannot stand behind (T21, 2026-12-06)
**Options:**
- *(a) Confirm a reading above zero with a second pass of the same ticks, and report the second.* A thread's
  byte counter only ever rises, so nothing can make a reading of zero too low: **zero is proof of zero**, and
  only a reading above zero needs a second opinion. The two charges nobody makes are races, each with its own
  small chance of catching one pass; ticks that really allocate allocate again on **every** pass, with
  certainty. So two passes separate them, and they separate them the safe way round: a charge that catches
  both passes is a loud false failure of a run, never a quiet zero on a scenario that allocates. The cast
  cache is weaker than a race on top of that — it has six sizes and stops at the largest, so a pass that has
  already paid for a rung cannot be charged it again — while a background collection can catch any pass that
  holds a fresh allocation buffer (measured: 319 to 346 passes of 3,000 beside eight hard-allocating
  threads). Measured end to end: 19 of 160 processes down to 0 of 160 (experiment 3), and
  `Of_BytesEveryPassOfTheTicksReads_...` holds the report of a scenario that does allocate to exactly one
  pass's bytes. Costs a second pass only when the first reads something, which on a scenario that keeps to its
  budget is never: all 20 Release runs of `econ bench engine` below read 0 and paid nothing.
- *(b) Fill the tables before measuring.* 4,096 distinct type pairs and the private growth rule of a table the
  runtime may change in any release; T2 rejected the same idea for the generic table (option (c) there). It
  also cannot help with a background collection.
- *(c) Detect the charge and subtract or excuse it.* Would need the ladder's values hard-coded — a tolerance
  for six particular numbers, which is the exact-zero rule weakened, and the owner's to weaken.
- *(d) Refuse to measure where it cannot be exact*, as `Allocation.Measure` does. The verb cannot: the
  condition is another thread casting at that moment, which nothing can read, and `econ` itself has no way to
  stop the runtime's own threads.
- *(e) Park it all for the owner.* The two remedies that are his (background collection off in `econ`, a wider
  assertion) are not needed once (a) holds, and leaving a known-wrong reading in the verb for a release is
  worse than fixing it.

**Sources:** the three experiments above and their scripts under `tmp/t21/`. Opened in this session:
<https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/CastCache.cs>
(`CastCacheEntry`'s three fields at line 63-88, `CreateCastCache`'s `new int[(size + 1) * sizeof(CastCacheEntry)
/ sizeof(int)]` at 216-228, `TryGrow`'s doubling at 417-424),
<https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/vm/castcache.h> (`INITIAL_CACHE_SIZE
= 128`, `MAXIMUM_CACHE_SIZE = 4096` and the comment naming 98,304 bytes, lines 184-188),
<https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/GenericCache.cs>
(the same shape for the generic table T2 measured: `new Entry[size + 1]` at 220, `TryGrow` at 413).
**Chosen:** (a). `ScenarioMeasurement.Of` runs the pass; if its byte count is zero it is reported as it always
was, and if it is not, the whole pass is run again from `scenario.Start` and **the second pass's count** is
reported beside the **first pass's times**. The times are never the second pass's: a scenario whose code has
already run in the process reads up to 59 % faster at the 99th percentile (A8), so a baseline would mean
nothing. It cannot hide a scenario that allocates on every pass, which is what a per-tick allocation is; it
does excuse one that allocates only the first time its ticks ever run, which is one-off work a warm-up is
meant to cover.

### What was built
- `src/Economicon.Cli/ScenarioMeasurement.cs`: `Of` is now the rule above over `PassOf`, which is the body it
  had. Six lines and the comment that says why.
- `tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs`: two tests, and the second pass written into the
  expectation of `Of_WarmUpTicks_RunBeforeTheMeasuredOnesAndAreNotTimed`, whose ticks add to a `List<long>`
  and therefore allocate — the one existing test the new behaviour reaches. Its assertion still holds every
  tick number and their order; it now holds both passes' and says why. Nothing else in it changed.

### Tests
- `Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported`: a scenario that allocates one object in a measured tick
  of its first pass alone reads 0 bytes, and the scenario was started twice. **Red before the fix**
  (`Expected: 0, But was: 24`), green after. It is the mechanism of experiment 3 in a test: a byte charged to
  one pass and not the next.
- `Of_BytesEveryPassOfTheTicksReads_AreReportedFromOnePassAlone`: a scenario that allocates a `byte[1000]` in
  a measured tick of every pass is reported with exactly the bytes of one such array, measured through
  `Allocation.Measure` in the test. It catches the fix adding the two passes together, and it is the proof
  that a real allocation is still reported.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.8s` (build 1.2s, tests (fast) 2.1s, guard scan 1.4s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 29.3s` (build 1.7s, tests (all) 26.2s, guard scan
  1.4s).
- **The slow-tier test at issue, 180 runs in a row** on the owner's PC
  (`dotnet test tests/Economicon.Cli.Tests -c Debug --no-build --filter
  FullyQualifiedName~Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad`, `tmp/t21/runs.ps1`): **120 quiet runs, 0
  not green; 60 runs beside `tmp/t1/burn-bin/Burn.exe` on 24 threads, 0 not green**
  (`tmp/t21/out/slow-quiet.log`, `slow-burn.log`). What this can and cannot say: at 1 run in 40 one would
  expect 4 or 5 failures in 180 and the chance of none is 1.0 %, so the fault is gone or far rarer here —
  but it was never seen on this PC before the fix either (the reviewer's 6 of 6), because the charge needs
  another thread of the same process to be casting, and a windows CI runner's test host interleaves
  differently. The 160-process reproduction of experiment 3 is what tests the fix; these 180 runs test that
  nothing else broke.
- **The fast tier, 30 runs in a row** (`dotnet test Economicon.slnx -c Debug --no-build --nologo -v q --filter
  'TestCategory!=Slow'`): all five test projects printed `Passed!` in all 30, no failure line anywhere
  (`tmp/t21/out/fast-30.log`).
- `git grep -n GetAllocatedBytes -- tests` still prints nothing: no test reads the counter itself. The three
  places that read it are `src/Economicon.Testing/Allocation.cs`, `src/Economicon.Cli/ScenarioMeasurement.cs`
  and the old benchmark program (`benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs:34,44`, which this
  goal leaves alone).

### Looked at, not only the tests
`src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine` on the owner's PC, against the committed
baseline:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: C:\Users\Trenton\source\repos\economicon--m1-measurement\benchmarks\baselines.jsonl

ok      engine:diag-load: median 58100 ns, 99th percentile 111000 ns, maximum 711900 ns, hitches 0, bytes 0

1 scenario: 1 passed, 0 failed.
```

Exit 0, and `--json` the same numbers in one object with the machine and the baseline. **Twenty `econ bench
engine --json` runs in a row, all exit 0** (`tmp/t21/out/bench-20.txt`): median 55,800 to 56,500 ns, 99th
percentile 109,100 to 145,200 ns, maximum 572,800 to 870,100 ns, **`allocatedBytes` 0 in all twenty**. T19
recorded the baseline at median 56,400 ns from runs of 56,400 to 56,800 ns, so the fix moved nothing: the
second pass is never run when the first reads zero, and nothing in the verb read anything else in 20 runs.

### CI on the branch: four green runs on the fix, and one old flake after it
One green run cannot tell a fixed intermittent fault from a lucky one (this task's own note), so every
push of T21 is here. The four that carry the fix are **success** on all four jobs; the fifth, which adds this
very table, is red on the pre-existing flake named under it:

| run | head | code in it | native-aot | check (windows-latest) | check (ubuntu-latest) | check (macos-latest) |
|---|---|---|---|---|---|---|
| <https://github.com/tgg12321/economicon/actions/runs/47720496054> | `312d574` | the fix | success 30s | success 2m38s | success 1m30s | success 1m49s |
| <https://github.com/tgg12321/economicon/actions/runs/47721981628> | `464c8e8` | the same, `work/` only on top | success 40s | success 2m35s | success 1m33s | success 2m06s |
| <https://github.com/tgg12321/economicon/actions/runs/47723525056> | `866823c` | the review's comment fix | success 35s | success 2m53s | success 2m08s | success 1m44s |
| <https://github.com/tgg12321/economicon/actions/runs/47723962718> | `773a244` | the same, this record on top | success 37s | success 3m05s | success 1m59s | success 1m30s |
| <https://github.com/tgg12321/economicon/actions/runs/47724394665> | `052370e` | the same, the row above on top | success | **failure**, see below | success | success |

`check (windows-latest)` is the job that went red on run `47717469782`, and it is the slow tier of this
goal's own code that failed there, so the first four rows are four runs of exactly the thing that was broken.
Rows 2 to 4 differ from the fix by comment text and `work/` alone, so the tree they proved is the tree that
ships. A run can never record its own id, which is why each row is written by the push after it.

**Row 5 is the other flake, and it is not this goal's code.** `check (windows-latest)` failed in its
*Check (full), with main's gate* step — the step that checks out `origin/main` in a worktree and runs **main's**
gate, here at `22f03be` — with `Run_OfABuildThatOutlivesItsTimeout_ThrowsAndLeavesNoBuildProcessRunning:
System.IO.IOException : The process cannot access the file '...\tmp\quality-tests\bed63880...' because it is
being used by another process` at `tests/Economicon.Quality.Tests/ScratchFolder.cs:31`. That is the
pre-existing windows flake T20 counted in six of the eight red runs of this branch (runs `47713038999`,
`47700204532`, `47695765657`, `47692693540`, `47649629488`, `47649334645`), in a test this goal never touched
(`git log 3c1eaea..HEAD -- tests/Economicon.Quality.Tests` is empty), and the step it failed in does not read
this branch's code at all. The allocation failure T21 is about did not recur: `Economicon.Cli.Tests` passed in
that job as in the four before it. It is a follow-up for the owner, below, not something this task may fix —
`ScratchFolder` is in another goal's test project and the remedy is a retry or a wait, which is weakening a
check unless it is built properly.

### The shipped `econ` and its background collection
`src/Economicon.Cli/Economicon.Cli.csproj:6-7` still turns server and background collection on, so every real
`econ bench` run measures under the condition `Allocation.Measure` refuses outright. That is **covered, not
parked**, and here is exactly how far the cover goes. A background collection's charge is not a once-per-process
event like the cast cache's largest rung: experiment 2 reads it in 319 to 346 passes of 3,000 when eight
threads allocate 1 MB arrays beside the measuring thread. It is a race, so what the second pass buys is that a
run only fails when the race is won **twice** — and it buys it the safe way round, because the direction it
can still go wrong in is a false failure of a run, never a quiet zero on a scenario that allocates on every
tick. How small that chance is for the verb is a measurement, not an argument: a pass of `diag-load`
allocates nothing, so nothing in the measured region asks the collector for anything, and **63 Release runs of
the verb have read `bytes 0`** (T19's 43 and the 20 above), with the charge never seen once, let alone twice
in one run. Neither of the owner's two remedies is needed for that: background collection stays on, so
`diag-load` measures exactly what T19's committed baseline was recorded against, and the byte assertion stays
exact. Raising the latency mode to `Batch` inside the verb would close the window altogether (T2 measured 0
off passes in 6 of 6 processes doing it), but it changes the collector for the measured region and so what
`diag-load` measures; it is a follow-up below, with the measurement it would need.

### Follow-ups noticed (none is a task)
- **`Allocation.Measure` has the same hole as the verb had.** Its two checks catch a background-collecting
  host and a parallel NUnit worker, and neither catches the cast cache: a `[NonParallelizable]` fixture in a
  host with `ConcurrentGarbageCollection=false` can still be charged 12,336 to 98,352 bytes by another thread
  of the test host. No allocation test has been seen to fail that way (T20's 60 fast-tier runs, the 30 above),
  because the five moved tests measure small pieces of code in passes of microseconds. The same second-pass
  rule would fit the helper, and it would need every call site re-read for code that allocates only the first
  time it runs.
- **The windows flake in `Economicon.Quality.Tests`.** The test
  `Run_OfABuildThatOutlivesItsTimeout_ThrowsAndLeavesNoBuildProcessRunning` fails about one windows run in
  ten with an `IOException` in `ScratchFolder.Dispose`
  (`tests/Economicon.Quality.Tests/ScratchFolder.cs:31`): the timed-out build's `dotnet` process still holds a
  file in the scratch folder when the fixture deletes it. Seven red runs of this branch are this one test, the
  latest `47724394665`. It is the only thing standing between this branch and a green CI run that needs no
  explaining, and it belongs to whoever owns that test, not to this goal.
- **`GCSettings.LatencyMode = Batch` around the verb's measurement**, as above: it would want its own proof
  that `diag-load`'s numbers do not move, which is a measurement task, not a line of code.

## 2026-12-06 — T20, second attempt: the final proof taken again after T21, on a PC that is not quiet

T21 changed `src/Economicon.Cli/ScenarioMeasurement.cs`, so plan.json's note asks for T20's CI proof again,
and the whole of T20 with it. No engine, test or data file changed in this task: it runs the commands the
goal's last outcome asks for and records them (A2). Start commit `bbe8da8`. Every run below is on the owner's
PC (AMD Ryzen 9 9950X3D, 16 cores, 32 logical), Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, with a clean
tree at `bbe8da8`.

**The PC was not quiet, and that matters for one outcome only.** Through the whole of this task the owner was
playing Elden Ring: `eldenring` (pid 40088, started 18:44:32) burned 28.0 processor-seconds in a 6-second
window — 4.7 of the 32 logical processors — beside Steam, Discord, RuneLite and Docker Desktop. The machine's
busy share was sampled during five of the verb's runs only (three samples each, `tmp/t20/final/busy-5.csv`):
12.4 to 18.8 % over the fifteen samples, 14.3 to 16.4 % as each run's mean. T1 read 5.0 to 12.5 % over 149
of its 150 quiet runs **and 21.8 % in one of them**, so all five of today's sampled runs average above T1's
quiet maximum while no single sample today reaches T1's quiet outlier. The 30 runs that were not sampled
include all 11 that failed, so what their busy share was is an inference from these five and not a reading.
Nothing that is pass-or-fail by a test is affected (sections 1 to 4 are all green), but the verb's
99th-percentile regression check fires on unchanged code, which section 6 is about.

### 1. Both gates here, beside the planning baseline

| gate | planning baseline (`a70caa9`, one reading) | T20 first attempt (five readings, quiet PC) | now, three readings, game running |
|---|---|---|---|
| `check.ps1 -Full` | `build 2.1s`, `tests (all) 22.8s`, `guard scan 0.3s`, **GREEN in 25.2s** | **GREEN in 27.3 to 31.9s** | `build 1.2 to 1.3s`, `tests (all) 27.2 to 29.6s`, `guard scan 1.4s`, **GREEN in 29.9s, 32.3s, 30.4s** |
| `check.ps1` (fast) | `build 1.0s`, `tests (fast) 1.9s`, `guard scan 0.3s`, **GREEN in 3.2s** | **GREEN in 4.4 to 6.1s** | `build 1.2 to 1.3s`, `tests (fast) 2.3s`, `guard scan 1.4s`, **GREEN in 5.0s, 4.9s, 4.9s** |

All six readings green. The full gate is 4.7 to 7.1 s slower than the planning reading and the fast gate 1.7
to 1.8 s slower — seconds, not minutes (workflow doc: *seconds of gate time are not worth a task*). The two
causes are the ones the first attempt measured and nothing new: the tests the goal added (90 added `[Test]`
lines and 41 added `[TestCase` lines — **131 cases** — and 0 of either removed, re-derived with
`git diff --unified=0 origin/main...HEAD -- tests testmods`; the first attempt's 129 was two short because it
was counted before T21) and the guard scan's one `git diff` per changed file over a branch that now has 55 changed watched
files, which falls back to a near-empty diff the moment the pull request is merged. T21 added two test cases
(311 fast-tier tests now against 309), which is the whole of the fast tier's change since the first attempt.

### 2. The fast test tier, 60 runs in a row

The gate's own fast-tier command, one new `dotnet test` process per run, a `trx` per run kept under
git-ignored `tmp/t20/final/runs/` with a summary in `tmp/t20/final/sixty.csv` (`tmp/t20/final/sixty.ps1`):

```
dotnet test Economicon.slnx -c Debug --no-build --nologo -v q --filter 'TestCategory!=Slow'
```

**All 60 runs exited 0. 311 tests passed in every one of them; 18,660 results in all, every one `Passed` —
no test failed, was skipped or was inconclusive in any run.** Each run took 1.8 to 2.0 s. The outcome counts
were re-derived from the 60 `.trx` files, not from the console lines.

Among them, 60 runs each of **every test that calls the helper**. There are **22 such cases over 18
`Allocation.Measure` call sites** that `git grep -n "Allocation\.Measure" -- tests testmods` lists (its
nineteenth line is a comment) — one call site and one case more than the first attempt, both T21's. Counted
back out of the `.trx` files, 22 × 60 = **1,320 results**, which is what the parser found:

- **the five M0 tests T5 moved onto the helper** — `OpenZone_AfterWarmUp_AllocatesNothingPerZone`
  (`tests/Economicon.Core.Tests/ProfilerTests.cs:132`), `AddRecordAndSample_AfterWarmUp_AllocateNothing`
  (`MetricSamplerTests.cs:172`), `Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall` and
  `Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall` (`JsonLinesLogTests.cs:340,355`), and
  `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing` (`tests/Economicon.Cli.Tests/DiagLoadTests.cs:92`);
- **the helper's own 14 cases** in `tests/Economicon.Testing.Tests/` — `AllocationTests`' twelve over eight
  methods (`Measure_WarmUpAndMeasuredRuns_RunsTheCodeOncePerRunHandingItTheRunsNumber`,
  `Measure_NoMeasuredRun_ThrowsNamingMeasuredRuns` × 2, `Measure_NoWarmUpRun_ThrowsNamingWarmUpRuns` × 2,
  `Measure_NoCode_ThrowsNamingRun`, `Measure_AnEmptyPieceOfCode_ReturnsExactlyZero`,
  `Measure_CodeThatAllocatesNothing_ReturnsExactlyZero`,
  `Measure_OneSmallObjectInOneOfTenThousandMeasuredRuns_ReturnsMoreThanZero` × 3 and
  `Measure_AnObjectInTheLastWarmUpRun_DoesNotCountIt`) and `AllocationBesideOtherFixturesTests`' two
  (`Measure_InAFixtureThatRunsBesideOthers_RefusesNamingNonParallelizableAndRunsNothing`,
  `Measure_OnAThreadNUnitDidNotStart_RunsTheCode`);
- **T4's loud failure**, in the test host of its own that collects in the background —
  `Measure_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing`
  (`tests/Economicon.Testing.BackgroundCollection.Tests/AllocationTests.cs:18`);
- **the mod's, T6's** — `WorkshopTests.RunTick_AfterWarmUp_AllocatesNothing`
  (`tests/Economicon.Cli.Tests/WorkshopTests.cs:36`), which reaches the helper through its public API alone;
- **T21's** — `ScenarioMeasurementTests.Of_BytesEveryPassOfTheTicksReads_AreReportedFromOnePassAlone`
  (`tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs:252`), which measures one `byte[1000]` through the
  helper to check the verb reports exactly that and no more.

So T2's two checks were exercised 60 times over without one false reading, and the two ways the helper
refuses to measure fired 60 times each on purpose. The verb's own measurement reads the counter inside
`ScenarioMeasurement.Of` rather than through the helper, so its eight cases — the six methods that assert on
`measurement.AllocatedBytes` (`tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs:138,159,185,209,241,268`),
one of them with three `[TestCase]`s: `Of_AScenarioThatDoesNothing_...`,
`Of_AScenarioThatAllocatesNothing_...`, `Of_OneSmallObjectInOneMeasuredTick_...` × 3,
`Of_AnObjectAllocatedInAWarmUpTick_IsNotCounted`, T21's
`Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported` and T21's
`Of_BytesEveryPassOfTheTicksReads_AreReportedFromOnePassAlone` — measure the verb, not `Economicon.Testing`.
The last of them is the one case that belongs to both lists: it reads the verb's count and the helper's for
the same array and asserts they are equal. They too ran 60 times green.

`git grep -n GetAllocatedBytes -- tests` **prints nothing** (exit 1). Over the whole repo the counter is left
only where it belongs: `src/Economicon.Testing/Allocation.cs:39,45` (the helper),
`src/Economicon.Cli/ScenarioMeasurement.cs:51,59` (the verb's own measurement) and
`benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs:34,44` (the old program, which goal.md leaves alone).

### 3. `tradegame-game` built against this worktree

`tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before the run. With the environment
variable `EngineRoot` set to this worktree's path **with its trailing slash** (without it the game's
`Directory.Build.props:7` import of `$(EngineRoot)quality/Economicon.props` fails restore with `MSB4181`) and
the working directory in that repo,
`pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build             1.3s
[ok  ] tests (all)       1.8s
[ok  ] guard scan        0.2s
GREEN in 3.3s
```

exit 0. **`git -C ../tradegame-game status --porcelain` printed nothing after the run** — no file in that repo
changed, and no commit was made there (goal.md, *Out*). That it was this worktree's engine and not the main
checkout's: the game's `src/Game/bin/Release/net10.0/Economicon.Core.dll` is this worktree's
`src/Economicon.Core/bin/Debug/net10.0/Economicon.Core.dll` — both 26,112 bytes, both `18:52:30` — while the
main checkout's copy is a different, older file (23,552 bytes, `17:53:28`).

### 4. CI on the goal branch

Run <https://github.com/tgg12321/economicon/actions/runs/47724893990>, on the branch's head `bbe8da8`
(`headSha` `bbe8da8fbd235fd65a47abe52470695e344cf275`), conclusion **success**, all four jobs green:

| job | result |
|---|---|
| `check (windows-latest)` | ✓ 2m52s |
| `check (ubuntu-latest)` | ✓ 2m01s |
| `check (macos-latest)` | ✓ 1m26s |
| `native-aot` | ✓ 28s |

This is the fifth green run carrying T21's fix and the first on the branch's head since it (T21's table ends
one commit earlier, with the `Economicon.Quality.Tests` flake on `052370e`). `check (windows-latest)` — the
job the allocation failure of run `47717469782` was in, and the job the pre-existing flake hits — is green
here. The `native-aot` job still publishes `econ`: `dotnet publish src/Economicon.Cli -c Release -r linux-x64
-p:PublishAot=true` succeeded with the new verb's code in it (`Generating native code`, then
`Economicon.Cli ->` the job's temp output folder), and the published binary's `info --json` is byte-identical
to the JIT build's. Nothing in CI runs `bench` on that binary by design (progress.md, line 46); T16 ran it in
the Linux container and recorded it. The only annotations are the runners' two standing notices (Node 20
deprecation in `actions/checkout@v4`/`setup-dotnet@v4`, and macOS arm64 queue capacity), both on `main` as
well.

The branch's head moved on when this entry was pushed as `94d0812`, and that commit has its own green run:
<https://github.com/tgg12321/economicon/actions/runs/47727171025> (`headSha`
`94d0812bcdd2a6d3e9818b063c6103b16b21e24e`), conclusion **success**, the same four jobs green
(`check (macos-latest)` 2m17s, `check (windows-latest)` 2m13s, `check (ubuntu-latest)` 1m30s, `native-aot`
33s). `94d0812` differs from `bbe8da8` in `work/` alone, so plan.json's note did not ask for the proof again;
it is here so that the acceptance criterion's "the goal branch's latest commit" is literal and not argued.
A run can never record its own id, so a later commit of this record carries no run of its own — the tree it
would prove is this one with these lines added.

### 5. The owner's own steps, walked through

Each step is goal.md, *How the owner will check it*. Release build, working directory the repo root, the game
running (the note at the top of this entry).

**Step 1 — `pwsh scripts/check.ps1 -Full`: green.** Section 1, three readings.

**Step 2 — `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0.**

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32},"baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-measurement\\benchmarks\\baselines.jsonl","passed":1,"failed":0,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":57200,"percentile99Nanoseconds":136900,"maximumNanoseconds":806800,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300},"failures":[],"recorded":null}]}
```

`diag-load` with its numbers, the machine and the baseline it compared with, all inside goal.md's budget
(median 57.2 µs of 200 µs, 99th percentile 136.9 µs of 400 µs, maximum 806.8 µs of 2 ms, 0 bytes, 0 hitches)
and inside the regression tolerances — the median 1.4 % over its stored 56,400 ns where 10 % fails, the 99th
percentile 14.6 % over its stored 119,500 ns where 25 % fails. On a busy PC that second margin is thin, which
is section 6.

**Step 3 — open the baseline file: one entry for this PC and `diag-load`.** `benchmarks/baselines.jsonl`, the
whole file, one line:

```
{"scenario":"engine:diag-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":32,"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300}
```

**Step 4 — halve the stored median and run again: exit 1, naming `diag-load` and `median`.** With
`"medianNanoseconds":56400` edited to `28200` and nothing else changed (`git diff --stat`:
`1 file changed, 1 insertion(+), 1 deletion(-)`), the text form:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: C:\Users\Trenton\source\repos\economicon--m1-measurement\benchmarks\baselines.jsonl

FAILED  engine:diag-load: median 56800 ns, 99th percentile 150000 ns, maximum 675900 ns, hitches 0, bytes 0
        engine:diag-load: the median of 56800 ns is more than 10 % over its baseline of 28200 ns.
        engine:diag-load: the 99th percentile of 150000 ns is more than 25 % over its baseline of 119500 ns.

1 scenario: 0 passed, 1 failed.
```

exit 1, and the step's own `--json` form the same way (median 56,700 ns, 99th percentile 155,000 ns, both
failures in the `failures` array). The step asks for `diag-load` and the word `median`, and both are there.
**The 99th-percentile line is not part of the step and was not expected**: its stored number was untouched,
and the run was over it anyway — the disturbed tail of section 6, caught here by accident. **The edit was then
undone** (`git checkout -- benchmarks/baselines.jsonl`); the file reads `56400` again and
`git status --porcelain` prints nothing.

**Step 5 — the decision records.** *Scope* asks for four, and progress.md holds each:

| what *Scope* asks | the record |
|---|---|
| how bytes are counted exactly | *how bytes are counted and how the measured code is handed over* (T2, line 344), with *how the helper stays exact beside fixtures that run in parallel* (T2, line 470) and T21's *what the verb does with a byte count it cannot stand behind* (line 4061) |
| how a scenario is timed and kept apart from the others | *how a tick is timed and the numbers taken* (T7, line 1208) and *how scenarios are kept apart* (T7, line 1144) |
| what identifies a machine | *what identifies a machine* (T8, line 1475), with *how each fact is read on Windows, Linux and macOS ARM64* (line 1537) and *a fact that cannot be read* (line 1632) |
| how a baseline is taken from noisy runs | *how a baseline is taken from noisy runs* (T1, line 198), with *the regression tolerances* (T1, line 247) |

**Step 6 — GitHub Actions.** Section 4.

### 6. The 99th-percentile check on a PC that is not quiet: 11 of 35 runs flagged, and it is the machine

Walking the owner's steps turned up a 99th-percentile failure nobody asked for, so it was measured rather
than noted. **35 Release runs of the verb on unchanged code today, 11 of them exit 1 — every one on the 99th
percentile alone, none on the median, the maximum, the hitch count or a byte.** `allocatedBytes` was 0 in all
35.

| series | runs | exit 1 | median (ns) | 99th percentile (ns) |
|---|---|---|---|---|
| 20 `econ.exe bench engine --json` back to back (`tmp/t20/final/twenty-exe.csv`) | 20 | 5 | 56,400 to 57,400 | 136,400 to 159,800 |
| 10 alternating pairs with the old benchmark program (`tmp/t20/final/pairs.csv`) | 10 | 6 | 56,200 to 56,700 | 140,200 to 156,300 |
| 5 runs with the machine's busy share sampled during each (`tmp/t20/final/busy-5.csv`) | 5 | 0 | 56,700 to 56,900 | 135,800 to 146,200 |

The stored 99th percentile is 119,500 ns, so the check fails above 149,375 ns.

**The cause is the machine, and the old benchmark program proves it.** In the ten alternating pairs the old
program — M0's code, which this goal never touched and which T21 did not change — read a 99th percentile of
**152.2 to 174.9 µs, mean 157.7**, against **140.7 to 151.5 µs** over T19's quiet pairs and **136.4 to
155.5 µs** over T1's 150 quiet runs. Both harnesses' tails are up together while **both medians are
unmoved** (old 56.2 to 57.6 µs, verb 56.2 to 56.7 µs, against 56.3 to 56.9 µs quiet in T19) — which is
exactly what T1 measured a busy PC doing: "the harm arrives through shared hardware (the other thread of the
core, caches, clock speed), and a slower tick from that looks exactly like slower code". **That is the whole
of the evidence for the cause, and it is enough on its own**: the two harnesses run the same scenario in
separate processes, so a tail that rises in both while neither one's code changed is the machine. T1's chosen
indicator points the same way but more weakly than it first looks: the busy share was sampled during five
runs only, reading 12.4 to 18.8 % (means 14.3 to 16.4 %) against 5.0 to 12.5 % over 149 of T1's 150 quiet
runs — but T1's 150th quiet run read 21.8 %, higher than any sample today, and the five sampled runs are
precisely the series in which nothing failed. So the verb is reporting a real slowdown in the tail, not a
defect of its own; what it cannot do is say the PC was busy (A6, which chose exactly that and parked the
reading).

**Why it bites the verb and not the old program.** The old program has no baseline — it is judged against the
400 µs budget and passes with room. The verb's 99th-percentile baseline was recorded on a quiet PC at
119,500 ns, so 25 % leaves **29.9 µs** of absolute headroom on a number whose quiet spread is already 14 %
(T19) and whose disturbed value rises by about 30 µs. The budget check is nowhere near: 136 to 160 µs against
400 µs.

### Decision: whether the 99th percentile's 25 % stands after today's disturbed runs (T20, 2026-12-06)
**Options:**
- (a) **Keep 25 %.** It holds with room on a quiet PC: 0 of 21,170 judgements in T1's replay over 150 quiet
  runs, 20 of 20 clean in T19 (highest 3.6 % over the stored number) and 20 of 20 clean in T21 on exactly the
  code that ships. It fails 11 of 35 runs beside a game using 4.7 processors.
- (b) **Widen to about 40 %**, the tightest round value that would have passed all 35 of today's runs (the
  worst was 159,800 ns, 33.7 % over). Cost, from T1's replay arithmetic: the slowdown a run is *sure* to be
  caught at moves from 32.2 % to about 48 % on the one number that already catches the least, for a condition
  the goal says to avoid rather than tolerate (a baseline is "recorded on a quiet machine", and the verb's own
  missing-baseline message says so).
- (c) Widen only when the PC is busy: that needs A6's reading, which this goal does not build.
**Sources:** today's three series above (`tmp/t20/final/twenty-exe.csv`, `pairs.csv`), the old program's own
numbers in the same ten pairs, T1's quiet and disturbed sets and its replay table (progress.md lines 150 to
270), T19's twenty quiet runs and ten pairs (lines 3472 to 3577), T21's twenty quiet runs (line 4122).
**Chosen:** **(a), 25 % stands.** The criterion goal.md sets for a tolerance is "20 runs in a row on unchanged
code exit 0", and that was met twice on a quiet PC, the second time on the shipping code; today's failures are
a correct reading of a machine T1's own indicator calls disturbed, and both harnesses show it. `econ bench` is
never part of the gate, so a false alarm costs a re-run on a quiet PC (A6's rule) and never a blocked
developer loop. Taking (b) would spend half the check's remaining sensitivity to make the tool quiet while a
game runs. Logged for the owner as A15, who may reverse it.

### Looked at, not only the tests

The whole of T20 is looking rather than testing: 60 real runs of the gate's own test command, 35 real runs of
the real `econ.exe` and `dotnet run` against the real committed baseline file, 10 runs of the old benchmark
program beside them, the real baseline file opened and edited by hand, a sibling repo's real gate, the CI
run's real jobs and the `native-aot` job's publish log. The one thing the tests could not have told me — that
the verb's 99th-percentile check fires on a busy PC, and that the old program's tail moves with it — came out
of looking.

### Evidence
- `check.ps1 -Full` three times: `GREEN in 29.9s`, `32.3s`, `30.4s`; `check.ps1` three times: `GREEN in 5.0s`,
  `4.9s`, `4.9s` (section 1).
- 60 of 60 fast-tier runs exit 0; 18,660 results, all `Passed`; 311 tests in every run; 1,320 of those results
  are the 22 helper cases (section 2). `tmp/t20/final/sixty.csv`, `tmp/t20/final/runs/run1..60/`.
- `git grep -n GetAllocatedBytes -- tests` prints nothing (exit 1).
- `tradegame-game`: `GREEN in 3.3s`, exit 0, `git status --porcelain` empty (section 3).
- CI run `47724893990` on `bbe8da8`: success, four of four jobs green; and run `47727171025` on this entry's
  own commit `94d0812`, the branch's head: success, the same four jobs green (section 4).
- The owner's steps 2 to 4 by hand: exit 0 against the real baseline, exit 1 twice with the median halved, the
  edit undone and the tree clean (section 5).
- 35 Release runs of the verb, 11 exit 1 on the 99th percentile, 0 bytes in all 35, and the old program's own
  tail elevated in the same ten pairs (section 6). `tmp/t20/final/twenty-exe.csv`, `pairs.csv`, `busy-5.csv`.
- Raw output under git-ignored `tmp/t20/final/` (A3).

### Follow-ups noticed (none is a task)
- `.claude/rules/performance.md` and `.claude/rules/tests.md` still say "until `econ bench` exists". It
  exists now; agents cannot edit those files, so the summary reminds the owner (goal.md, *Out*).
- **A6's reading is worth more than it looked.** The machine-wide busy share costs one per-OS read and would
  probably have labelled today's 11 failures — probably, because the share was sampled during five runs only
  and none of them was one of the eleven. It is the follow-up T1 already named; today is the first time it
  would have saved a reader from a wrong conclusion, and if it is ever built, sampling it on every run is the
  point.
- The guard scan's cost grows with the branch's diff (section 1); it resets when the pull request is merged.
- The windows flake in `Economicon.Quality.Tests` (T21's follow-up) did not recur in either of this task's CI
  runs.
- **`finish-goal` must put A15 and the busy-PC caveat in summary.md** (the reviewer's point). Otherwise the
  owner meets the 11 of 35 only by reading progress.md, and it is the one measured thing in this goal that
  changes how he should read a failing `econ bench` run.

### Review (T20, second attempt)
Range `bbe8da8..94d0812`. **CHANGES REQUIRED**, two required findings and three optional, every one about the
accuracy of the record rather than about anything measured — which is where to be strict, because in this
task the record is the deliverable. The reviewer reproduced everything substantive independently: both gates
green here (`GREEN in 31.9s` full, `6.0s` fast, on the same busy PC), all 60 runs re-parsed from the `.trx`
files with its own parser (18,660 results, every one `Passed`, 311 per run), the 22 helper cases over 18 call
sites and the 1,320 results they account for, the empty grep and the three places the counter is read,
`tradegame-game` green and clean with the DLL-identity check reproduced, CI run `47724893990` with its four
job durations to the second, the owner's steps 2 to 4 end to end including the undo and the clean tree, all
ten cited decision-record line numbers, and section 6's arithmetic down to the 149,375 ns threshold, the
33.7 %, the 29.9 µs of headroom and T1's 48.1 % sure-catch at 40 %. Its own run read a 99th percentile of
147,800 ns — 1,600 ns under the threshold — which is an independent reading of how thin the margin is. The
findings and the fixes, each re-derived here before it was written:

1. **The busy-share evidence was overstated, and it was carrying section 6's conclusion.** Three things were
   wrong: 12.4 % is *inside* T1's quiet range, not above it; T1's quiet set has a 21.8 % run higher than any
   sample taken today, which the entry omitted; and the share was sampled during five runs only — the five in
   which nothing failed — so "T1's indicator calls every run disturbed" and "would have labelled all 11
   failures" were inferences written as measurements. Fixed in the opening note, in section 6 and in the
   follow-up: the five runs' samples and means are given as what they are, T1's outlier is named, the 30
   unsampled runs (all 11 failures among them) are called out, and the cause now rests where the evidence
   actually is — the old benchmark program's own tail rising in the same ten pairs, two separate processes
   running the same scenario with neither one's code changed. The five runs' numbers are now kept in
   `tmp/t20/final/busy-5.csv` and cited in the table, which had been the one series with no file behind it.
2. **"129 cases added" was stale by two** and contradicted the next sentence. Re-derived with the first
   attempt's own command (`git diff --unified=0 origin/main...HEAD -- tests testmods`): 90 added `[Test]`
   lines and 41 added `[TestCase` lines — **131 cases** — and 0 of either removed. The 129 was counted before
   T21 added its two.
3. (optional) "its eight cases" then listed seven. `ScenarioMeasurementTests` has exactly eight cases
   asserting on `measurement.AllocatedBytes` (six methods, one with three `[TestCase]`s); the missing eighth
   is T21's `Of_BytesEveryPassOfTheTicksReads_AreReportedFromOnePassAlone`, which is also in the helper-caller
   list a paragraph earlier. Both are now named, with the line numbers and the fact that this one case belongs
   to both lists because it asserts the verb's count equals the helper's for the same array.
4. (optional) Acceptance criterion 3 says "the goal branch's **latest** commit", and the entry proved CI on
   `bbe8da8` while the head had moved to `94d0812`. plan.json's note allows that (only `work/` changed after
   it), but there is a green run on `94d0812` too — `47727171025`, the same four jobs — so section 4 now cites
   it and the criterion is literal rather than argued.
5. (nit) Section 3 said `EngineRoot` was "set to this worktree's path" without the trailing slash the import
   needs; the reviewer hit `MSB4181` on its first attempt because of it. The slash and the reason are now in
   the sentence.

### Review (T20, second attempt), second pass
Range `94d0812..9122b86`. **PASS.** The reviewer re-derived each of the five fixes rather than taking them
on trust: it recomputed the five per-run busy-share means from `busy-5.csv`'s sample triples (49.0/3, 47.7/3,
45.7/3, 42.9/3, 49.2/3 → 16.3, 15.9, 15.2, 14.3, 16.4) and confirmed every number the corrected prose gives,
including that 18.8 % stays under T1's 21.8 % quiet outlier and that all five means sit above its 12.5 %
quiet maximum; it re-counted 90 `[Test]` + 41 `[TestCase` = 131 added, 0 removed; it counted the eight
`AllocatedBytes` cases over six methods at the six cited lines; it verified run `47727171025` on `94d0812`
green on four jobs with the durations matching the API to the second, and that `94d0812` differs from
`bbe8da8` in `work/` alone; and it confirmed `Directory.Build.props:7` is the import that needs the trailing
slash. Its own full gate on this commit: `GREEN in 33.1s`. Nothing it had verified in the first pass was
disturbed. All three acceptance criteria proven, with the sibling repo's gate, the 60 trx sets, the owner's
steps 2 to 4 and the ten decision-record citations all reproduced independently.

**CI for `9122b86`.** Run <https://github.com/tgg12321/economicon/actions/runs/47728474445> was still running
when the task closed. It changes `work/` only, so plan.json's note does not ask for the CI proof again, and
section 4 already carries two green runs — `47724893990` on `bbe8da8` and `47727171025` on `94d0812`, the
tree this record proves. `finish-goal` checks this last run before the pull request.

## Adversary round 1 (2026-12-06)

**Verdict: FIX FIRST.** Five findings. The adversary ran its own detached worktree at `67f13d6`
(`check.ps1 -Full` → `GREEN in 31.8s`, fast → `GREEN in 6.7s`), left the goal worktree untouched, and
reproduced by mutation or by probe test everything it claimed. Its own confirmations that *held* are worth
recording because they are the goal's exactness claims, independently attacked: the exact-zero rule survives
being weakened to `> 8192` (killed by two tests); the background-collection refusal survives being turned into
`== GCLatencyMode.NoGCRegion` (killed in the **fast** tier); A14's two-pass byte confirmation is pinned in both
directions; `ScenarioMeasurement.Of` reports `AllocatedBytes` exactly 0 at 10 k, 100 k, 1 M and 10 M measured
ticks; the machine key really includes the processor count (`DOTNET_PROCESSOR_COUNT=8` → "8 logical processors"
and "baseline missing"); the five moved M0 tests are byte-for-byte unchanged in name and assertion; and a mod
reaches both tools through the public API alone. The nearest-rank percentile, the `Int128` overflow guards and
every documented exit-2/exit-3 command line held too.

### 1. Only malformed *content* maps to exit 3; any I/O failure escapes as a stack trace — **task T22**

`Program.cs:195` catches `InvalidOperationException` alone. `File.ReadAllLines` (`BaselineFile.cs:33`),
`File.WriteAllText` (`BaselineFile.cs:69`) and `File.WriteAllText`/`File.Delete`
(`BaselineRecording.cs:113, 103`) can all throw `IOException`, `UnauthorizedAccessException` or
`DirectoryNotFoundException`, and none is caught. *Done when* outcome 3 names this exact case for exit 3: "an
engine error (for example a baseline file that cannot be read)". So a *Done when* item is not met, and it is a
task.

Reproduced here, not only taken from the report. `DefaultBaselineFile` is
`Path.Combine("benchmarks", "baselines.jsonl")` — relative to the current directory — so from a subdirectory:

```
$ cd tmp/finish && ../../src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine --record
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: ...\tmp\finish\benchmarks\baselines.jsonl
Unhandled exception. System.IO.DirectoryNotFoundException ...
   at Economicon.Cli.BaselineRecording.Write() ... BaselineRecording.cs:line 113
   at Economicon.Cli.Program.MeasureSuite(...) Program.cs:line 239
```

The whole measurement runs first and is then thrown away with a CLR stack trace. The adversary's other case is
goal.md's words literally — a baseline file another process holds open — which gives
`System.IO.IOException ... being used by another process` and exit `-532462766`.

### 2. Finding 5 is the same subject, and goes in the same task — **task T22**

A `--baselines` path that is not a readable file is reported as "the baseline is missing", because
`File.Exists` is false for a directory (`BaselineFile.cs:29`). Reproduced here:

```
$ ./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench engine --baselines benchmarks
baselines: ...\economicon--m1-measurement\benchmarks
FAILED  engine:diag-load: median 56800 ns, 99th percentile 143600 ns, maximum 634100 ns, hitches 0, bytes 0
        engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower.
1 scenario: 0 passed, 1 failed.   exit=1
```

And because the default path is relative, a plain `econ bench engine` from any directory but the repo root
silently ignores the committed baselines and tells the reader to record one. The owner's own check steps run
from the repo root, so this never bit, but the NativeAOT `econ` that CI publishes is normally run from
somewhere else. One task with finding 1: both are "a baseline path the verb cannot use", and the same catch
and the same message carry them.

### 3. Nothing tests the optimizer mark on an anchor after the first — **task T23**

`BenchmarkHost.UnoptimisedAmong` (`BenchmarkHost.cs:35-49`) loops over its anchors, and A11 rejected its
option (a) precisely because `econ` can be Release while `Economicon.Core` is Debug — "the mix M0 saw in
`tradegame-game`". The adversary mutated `foreach (var anchor in anchors)` to `anchors[..1]` and **both gates
stayed green** (`GREEN in 6.7s` fast, `GREEN in 34.5s` full): in this repo the two assemblies always share a
configuration, so in Debug the first anchor already answers and in Release both answer null. On a mixed host
the verb would measure unoptimised engine code silently and a baseline recorded from it is permanent, because
only the owner re-records. The goal's own use reaches that host (A11 says so), the behaviour is real and the
test costs one line, so it is a task with the adversary's probe.

### 4. The 99th percentile's 25 % and the possibly stale stored p99 — **parked as Q1, with one disagreement**

The adversary ran 20 consecutive Release `econ.exe bench engine --json` on `67f13d6`: **3 exited 1**, every one
on the 99th percentile alone, `allocatedBytes` 0 and the median within 1 % in all 20. Worse than the count: the
*lowest* p99 of the 20 was 135,600 ns against a stored baseline of 119,500 ns — 13.5 % over, so **not one run
got near the baseline**, and only 11.5 points of the nominal 25 remained. T19's twenty quiet runs read
108,200 to 127,700 ns. The whole distribution has moved up by about 15 %.

It says goal.md's *Performance* gives a mechanical remedy — "if one cannot hold without false alarms, choose
the tightest value that gives 20 clean runs in a row on unchanged code" — and that A15 instead kept 25 % and
read the *Done when* item as meaning a quiet PC.

**Where I agree:** the *Done when* item "20 runs in a row on unchanged code all exit 0" is not reproducible on
the owner's PC in the state it is actually in, and the 20 runs above are a second independent demonstration
after T20's 11 of 35. A15 records that, but a reader who stops at *Done when* would not expect it.

**Where I disagree, recorded for the owner:** its fix (A15 option (b), widen to 40 %) is the wrong one to take
on this evidence, and taking it would answer the wrong question. By T1's replay arithmetic 40 % moves the
slowdown a run is *sure* to be caught at from 32.2 % to about 48 % on the one number that already catches the
least — half the check's remaining sensitivity spent so the tool stays quiet beside a game — and it would do
that without knowing whether the 15 % shift is load or drift. If it is drift, 40 % hides a real 15 % regression
permanently; the fix then is the owner re-recording, not a wider tolerance.

**Why an agent cannot settle it today.** Separating the two needs 20 runs on a quiet PC, and the PC is not
quiet: sampled while writing this, `\Processor(_Total)\% Processor Time` read 20.2, 17.8 and 19.0 %, with
`eldenring` resident at 1.6 GB, two `steamwebhelper`, Docker Desktop and a second game. The adversary's 20 runs
were taken under that load too (it reports 8 to 12 % and the same processes), so they cannot tell load from
drift either. And the remedy that the evidence may point to — re-recording the stored p99 — is the owner's
alone (workflow doc, *Stop for the owner*; goal.md *Owner decides*). Parked as **Q1** with both options and
the recommendation, rather than a task: no task an agent may do would settle it.

### 5. The later M1 children will have to reopen what this goal stored — follow-up, not a task

The adversary checked this goal's shapes against the parent epic's own budget table
(`work/m1-core-sim-runtime/goal.md` lines 146 to 150) and found three of the eight approved budgets
inexpressible. It says itself this is not this goal's work; it is a follow-up for the owner and for whoever
plans the next child, listed below. I agree with all of it: nothing here is wrong for an input *this* goal
reaches, and goal.md's *Out* scopes worker-thread counting and later scenarios out.

### Follow-ups noticed in this round (none is a task)

- **The next children reopen `TickBudget`, `ScenarioMeasurement` and the stored baseline format.** `m1-jobs`
  wants a *relative* budget ("median with 8 threads at most half the median with 1"), which `TickBudget`'s
  three absolute `TimeSpan`s and `ScenarioJudgement.Of`'s one-scenario-one-baseline shape cannot express;
  `m1-acceptance` wants a whole-run wall-clock budget, which `ScenarioMeasurement` (per-tick median, p99, max,
  hitches, bytes) does not report; `m1-table-stores-hashing` wants a *count* ("an unwritten store is hashed 0
  times"), and adding a non-time measure changes `ScenarioMeasurement`, `ScenarioReport`, `BenchReport`'s JSON,
  `ScenarioBaseline` and `BaselineEntry.Json` — the last two being the committed format, so every stored
  baseline would be re-recorded, which is the owner's. **The cheapest moment to widen the stored format is
  before baselines exist on three operating systems.**
- **`econ bench` under-reports allocation from `m1-jobs` on.** `ScenarioMeasurement.PassOf` reads
  `GC.GetAllocatedBytesForCurrentThread()` only, so a scenario whose work runs on job workers reports
  `bytes 0` and passes the exact-zero rule. goal.md scopes worker-thread counting out of the *helper* and says
  nothing about the verb; `m1-jobs` extends both.
- **`EngineSuite` holds per-scenario state inline** (`_diagLoadProfiler`, `_diagLoadMetrics`,
  `DiagLoadTicksRun`, `StartDiagLoad`) and `Dispose()` disposes exactly `_diagLoadMetrics`
  (`EngineSuite.cs:50`). Each of the eight remaining children adds three members and must remember to extend
  `Dispose`, or the sampler's process-wide meters leak.
- **One engine suite, no `--scenario`.** `Program.SuiteOf` makes the suite the pack part of the name, so all
  nine children's scenarios land in `engine`, and A8 ties each scenario's numbers to the ones that ran before
  it in the same pass. By `m1-acceptance` one `econ bench engine` runs every scenario and a child cannot
  measure its own alone — nor fix the fallout, since re-recording is the owner's. A `--scenario` form is the
  obvious answer and would be a task in whichever child first needs it.
- **`OfThisProcess` reads only `econ` and `Economicon.Core`.** A11's "each scenario's assembly" holds only
  because today's one engine scenario lives in `econ`; a game or mod calling `BenchmarkHost.OfThisProcess()`
  with its own scenario gets no optimizer check on its own assembly. One sentence in that doc comment pointing
  callers at `UnoptimisedAmong` would say so (folded into T23, which is already in that file).
- **Nothing ever *runs* `econ bench` from the NativeAOT binary.** The CI job publishes it; the tests run the
  managed build. *Done when* asks only that the job "still publishes `econ` with the new verb in it", so the
  item is met, but an AOT-only failure in `Machine.OfThisProcess` (CPUID through `X86Base`) or in the
  `DebuggableAttribute` read would ship unseen. `m1-acceptance`'s nightly job is where that belongs.
- **The budget and the baseline are valid at 10,000 measured ticks only.** At ten times the size the adversary
  read `max 5,871,800 ns, hitches 1` against the committed 2 ms maximum, and the median *fell* to 49,100 ns
  (from 56,800) because the JIT start is diluted — A9's point, now measured at another size. Any later child
  that lengthens a scenario reopens its maximum.
- Still open from earlier tasks: `.claude/rules/performance.md` and `.claude/rules/tests.md` say "until
  `econ bench` exists"; A6's machine-wide busy share is the reading that would have labelled the failures in
  this round and the last.

## 2026-12-06 — T22: a baseline path the verb cannot use is an engine error

`econ bench` no longer throws a CLR stack trace at a baseline path it cannot use. A folder that is not there,
a path that is a folder, a file something else holds open, a path the operating system cannot make sense of:
each is exit 3 with one line naming the path and what was wrong with it, and each is decided **before the
first tick** wherever it can be. A path nothing is at yet still reads as a machine without a baseline, exactly
as before. The default path stays relative to the folder `econ` was run in, and the report now says so.

### Decision: whether the default baseline path keeps depending on the current folder (T22, 2026-12-06)
**The question.** `DefaultBaselineFile` is `Path.Combine("benchmarks", "baselines.jsonl")`, resolved against
the current folder, so `econ bench engine` from anywhere but the repo root ignored the committed baselines and
asked the reader to record one (*Adversary round 1*, finding 5).

**Options**
- **(a) Resolve the default against the assembly** (`AppContext.BaseDirectory`), so the path no longer depends
  on where `econ` was started. Measured here: the Release build's folder is
  `src/Economicon.Cli/bin/Release/net10.0/`, and `ls` of `benchmarks` under it is
  `No such file or directory` — the committed `benchmarks/baselines.jsonl` is not there and nothing copies it
  there. So (a) does not find the committed file either; it would make the default a path **inside `bin/`**,
  where a developer's `--record` would write baselines that are deleted by the next `dotnet clean` and are
  never committed. For the NativeAOT `econ` the publish folder is a third place again. It would move the
  committed file's path, which T22's own note rules out.
- **(b) Keep the default relative to the folder `econ` was run in, and say so in the report.** The path the
  baselines were read from was already printed as a full path; what a reader could not tell was that the
  default is relative, so running `econ` elsewhere is why a baseline looked missing.

**Sources and measurements** (experiments in this session, Release `econ.exe` 2026-12-06, after the fix):
- From the repo root: `baselines: C:\...\economicon--m1-measurement\benchmarks\baselines.jsonl (the default,
  'benchmarks\baselines.jsonl' under the folder econ was run in)`, `ok engine:diag-load`, exit 0.
- From `tmp/t22`: the same line naming `C:\...\tmp\t22\benchmarks\baselines.jsonl`, then
  `the baseline for this machine is missing`, exit 1 — the reader is now told which file was looked in and
  that the path it came from is relative.
- `ls src/Economicon.Cli/bin/Release/net10.0/benchmarks` → `No such file or directory` (the evidence against
  (a) above).

**Chosen: (b).** The committed baselines keep the one path the owner's check steps, CI and
`work/m1-measurement` all name, `--record` keeps writing where the developer is standing, and the one thing
that was really missing — *where it looked, and relative to what* — is now in the report. Pinned by
`Bench_WithNoBaselineFileNamed_ReadsTheDefaultUnderTheFolderItWasRunIn_AndSaysWhichFileThatWas`.

### What was built
- `src/Economicon.Cli/BaselineFiles.cs` (new, internal): the file system under the baselines. `FullPathOf`,
  `Exists`, `LinesOf`, `CheckCanBeWritten`, `Write`, `Delete`, each turning `IOException`,
  `UnauthorizedAccessException` (and for a path that is no path, `ArgumentException` /
  `NotSupportedException`) into the `InvalidOperationException` the verb already reports as exit 3. No
  `catch (Exception)`: one clause per type, as `.claude/rules/code-quality.md` requires.
  `Exists` refuses a path that is a folder, which is what told "not a usable file" apart from "no file yet".
- `BaselineFile.ReadFrom` / `Record` and `BaselineRecording.ReadFrom` / `Write` go through it.
  `BaselineRecording.ReadFrom` now checks that **both** files it would write can be written, before anything
  is measured (`BaselineFile.CheckCanBeWritten`, `BaselineFiles.CheckCanBeWritten`). The check opens an
  existing file and closes it and never creates one, so a folder that passes the check is left as it was —
  which is what keeps `Record_AScenarioWhoseBaselineIsMissing_...`'s `Does.Not.Exist` true.
- `Program.cs`: the baseline path is made absolute once, in `MeasureOnTheHost`, so every message, the report
  and both files name the one path; `BenchOptions` carries whether that path came from the default;
  `CannotRead` became `AnEngineError` because it now carries writes too; and the one write that can only fail
  after the measurement (`recording.Store`) is caught in the pass, which prints what the scenario measured
  before the error.
- Program.cs passed the 400-line guard, so the per-scenario report lines moved to
  `ScenarioReport.WriteTo(TextWriter, bool)` — the record that already holds exactly what those lines print.
  No wording changed: every existing assertion on the text report still passes byte for byte.

### Tests
`tests/Economicon.Cli.Tests/BenchBaselinePathTests.cs` (new, 8 cases). All 8 red on `a2f990b~1` with
unhandled `DirectoryNotFoundException`, `IOException` or `ArgumentException`, green after.
- `Bench_ABaselineFileInAFolderThatDoesNotExist_ExitsThree` — the adversary's probe, `--record` under a folder
  that is not there: exit 3, the path in the message, standard output empty (nothing measured), the folder
  still not there.
- `Bench_ABaselineFileThatIsAFolder_ExitsThree_NamingIt_AndMeasuresNothing([Values] bool recording)` — the
  directory case of finding 5, with and without `--record`: exit 3, `a folder, not a file`, nothing measured,
  nothing written in the folder.
- `Bench_ABaselineFileHeldOpenBySomethingElse_ExitsThree_NamingIt_AndMeasuresNothing` — goal.md's own words,
  a file held with `FileShare.None`: exit 3, nothing measured, the file still zero bytes long.
- `Bench_RecordingBesideAFileOfRunsHeldOpenBySomethingElse_ExitsThree_AndMeasuresNothing` — the same for the
  *file of runs* beside the baselines, which is the other file `--record` writes.
- `Bench_AFileOfRunsHeldOpenAfterItWasChecked_PrintsWhatItMeasured_ThenExitsThree` — the write that cannot be
  judged in advance: the file of runs is writable when the verb checks it and is held open from the first
  **warm-up** tick (so nothing it allocates is on the measured ticks' count). The scenario's measured line is
  on standard output, the error names the file of runs, exit 3, and no baseline file was written.
- `Bench_ABaselinePathThatIsNoPath_ExitsThree_AndMeasuresNothing` — `--baselines ""` was an unhandled
  `ArgumentException` out of `Path.GetFullPath`; it is now `Cannot use '' as a baseline file: The path is
  empty.` and exit 3.
- `Bench_WithNoBaselineFileNamed_ReadsTheDefaultUnderTheFolderItWasRunIn_AndSaysWhichFileThatWas` — pins the
  decision above: the full path of the default and that it is read under the folder `econ` was run in.
- `BaselineFileTests.Record_IntoAFileSomethingElseHoldsOpen_ThrowsNamingTheFile` — the write failure at the
  level of the public `BaselineFile.Record`, where the fifth recording run writes the baseline.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 6.3s` (build 2.0s, tests (fast) 2.7s, guard scan 1.6s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 32.8s` (build 1.8s, tests (all) 29.4s, guard
  scan 1.5s).
- No existing test was deleted, renamed, skipped or loosened; no message, exit code or stored format an
  existing test holds changed. Only additions, plus the move of the report lines into `ScenarioReport`.

### Looked at, not only the tests
Release `econ.exe` (`src/Economicon.Cli/bin/Release/net10.0/econ.exe`), the four cases the adversary
reproduced:
1. `econ bench engine --baselines benchmarks` (a folder):
   `Cannot read 'C:\...\economicon--m1-measurement\benchmarks' as baselines: it is a folder, not a file.`
   `exit=3`. Was: the whole scenario measured, then `the baseline for this machine is missing`, exit 1.
2. `econ bench engine` from the repo root: `ok engine:diag-load: median 56800 ns, 99th percentile 143500 ns,
   maximum 640400 ns, hitches 0, bytes 0`, `exit=0` — the committed baseline is still read from the one place
   it lives, and the header now names it with `(the default, …)`.
3. `econ bench engine --record` from `tmp/t22`: `Cannot write 'C:\...\tmp\t22\benchmarks\baselines.jsonl': its
   folder 'C:\...\tmp\t22\benchmarks' does not exist.` `exit=3`, and `ls -a` of `tmp/t22` shows nothing was
   written. Was: 10,000 ticks measured and thrown away under
   `Unhandled exception. System.IO.DirectoryNotFoundException … at BaselineRecording.Write()`.
4. `econ bench engine --baselines ""`: `Cannot use '' as a baseline file: The path is empty. (Parameter
   'path')` `exit=3`. Was an unhandled `ArgumentException` — found while reading `Path.GetFullPath`'s callers
   for this task, and the same family as findings 1 and 5, so it is in the task rather than a follow-up.

### Review (T22)
PASS on the first pass, `check.ps1 -Full` → `GREEN in 33.6s` in the reviewer's own run. It confirmed by
reading that `ScenarioReport.WriteTo` prints the removed `Program.Report` byte for byte, that
`CheckCanBeWritten` can never create a file (`FileMode.Open` behind `!File.Exists` → return), that both
pre-flight calls are load-bearing (deleting either breaks a named test), and that each new test was red
before the fix. Two findings, neither required:
- **Taken (nit).** `ArgumentNullException.ThrowIfNull(path)` in `BaselineFiles.FullPathOf` was redundant —
  the class is internal, its one caller hands it a command-line string, and the public boundary
  (`BaselineFile.ReadFrom`) still checks. Removed.
- **Left as a follow-up (its own words).** Criterion 5's "the numbers are still printed before the exit-3
  message" holds in text mode only; with `--json` the measured numbers are lost when a write fails mid-pass,
  because standard output must hold exactly one object and `text` is `TextWriter.Null`. Listed below.

### Follow-ups noticed (none is a task)
- **`--json` loses the numbers when a write fails after the measurement.** `recording.Store` can only fail
  mid-pass after something changed since the pre-flight check; in text mode the scenario's line is printed
  first, but with `--json` nothing is. Writing the measured line to standard **error** before the exit-3
  message would keep it without breaking "one object on standard output". No *Done when* item reaches
  `--json` together with a mid-pass write failure.
- **A permissions failure shares its clause with the held-open cases** (`UnauthorizedAccessException`) and has
  no test of its own: a file an unprivileged user may not write is not reliably producible on a CI runner, and
  T22's own test list does not ask for one.

## 2026-12-06 — T23: the optimizer mark is read on every anchor, not only the first

Adversary round 1, finding 3: `BenchmarkHost.UnoptimisedAmong` could be cut to its first anchor and both
gates stayed green, because in this repo `econ` and `Economicon.Core` always share a configuration — in Debug
the first anchor already answers, in Release both answer null. The code was right; the test was missing. This
task is that one test plus one doc sentence, and nothing else: one new test, one comment, no production
behaviour changed.

### What changed
- `tests/Economicon.Cli.Tests/BenchmarkHostTests.cs`: new fast-tier test
  `UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFound`. It passes `typeof(object)` first —
  `System.Private.CoreLib` is always optimised, so the first anchor can never answer — and `typeof(Program)`
  second, and asserts the result is the file's existing `ThisBuildsUnoptimisedAssembly`.
- `src/Economicon.Cli/BenchmarkHost.cs`: `OfThisProcess`'s doc comment now says it reads `econ` and
  `Economicon.Core` only, so a game or a mod measuring a scenario of its own gets no optimizer check on the
  assembly that scenario lives in and should call `UnoptimisedAmong` with a type of its own among the anchors.
  A11 chose "each scenario's assembly where the program starts", which holds today only because the one
  engine scenario lives in `econ`.

### Evidence: the mutation is re-run and the new test dies with it
With the test committed, the adversary's mutation applied to `src/Economicon.Cli/BenchmarkHost.cs:39`
(`foreach (var anchor in anchors)` → `foreach (var anchor in anchors[..1])`):

```
$ dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~BenchmarkHostTests"
  Failed UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFound [18 ms]
  Error Message:
     Assert.That(BenchmarkHost.UnoptimisedAmong(typeof(object), typeof(Program)), Is.EqualTo(ThisBuildsUnoptimisedAssembly))
  Expected: "econ"
  But was:  null
Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4
```

The other three host tests pass under the mutation (the reviewer re-ran it and confirmed the same, and that
the new test is the only one that kills it). Mutation reverted, then:
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 5.3s` (build 1.4s, tests (fast) 2.4s, guard scan 1.5s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 32.2s` (build 2.0s, tests (all) 28.7s, guard
  scan 1.5s).
- No existing test was deleted, renamed, skipped or loosened; no message or exit code changed. Additions only.

### Decision: assert the stored value, not a second call to the same method
The acceptance named the adversary's probe, which asserted `UnoptimisedAmong(typeof(object), typeof(Program))`
equals `UnoptimisedAmong(typeof(Program))`. The committed test asserts it equals `ThisBuildsUnoptimisedAssembly`
instead ("econ" in Debug, null in Release). Both kill `anchors[..1]` in Debug, but the self-referential form
also passes under any mutation that breaks both calls equally — `return null` unconditionally, for one —
because it compares the method with itself. Pinning the expected value keeps the reader's answer under test as
well as the loop. The reviewer checked both forms and agreed the departure is right.

### Looked at, not only the tests
`dotnet run -c Debug --project src/Economicon.Cli -- bench engine` still prints `econ was built without
optimization, so a measured tick would not be the tick a game runs. Build with -c Release. Nothing was
measured.` and exits 2 — the Debug path the first anchor answers on is unchanged.

### Review (T23)
CHANGES REQUIRED on the first pass, with one required finding: the mutation re-run was done but its record
was missing from progress.md (acceptance criterion 2), which this section is. Its second finding is a
follow-up it marked not required, listed below. Its own `check.ps1 -Full` read `GREEN in 31.2s`. PASS on the
second pass over `7d3cef7..53bd0fb`, nothing new found, its own `check.ps1 -Full` reading `GREEN in 34.2s`. It
re-ran the mutation itself both passes and confirmed the new test is the only one of the four that kills it.

### Follow-ups noticed (none is a task)
- **The mutation still survives the Release gate.** In Release nothing in this repo carries the optimizer
  mark, so `ThisBuildsUnoptimisedAssembly` is null and the new test is null-equals-null there. Criterion 1
  asks for a fast-tier test and the fast tier is Debug, where the mutation dies. Killing it in Release too
  would need an assembly deliberately compiled without optimization — a new project, which T23's notes
  forbid. A later child that adds a test fixture assembly could take it.
- **`OfThisProcess` reads two assemblies only** (already listed for a later child): a game or a mod measuring
  its own scenario gets no optimizer check on its own assembly. T23's doc sentence tells callers what to do
  about it; reading the scenario's own assembly is the fix, and it needs the scenario API to carry an anchor.

## Adversary round 2 (2026-12-06)

**Verdict: FIX FIRST.** Seven findings on `d8ccf7d`, the tree whose full gate reads `GREEN in 33.1s` here. The
adversary worked in its own detached worktree (`check.ps1 -Full` → `GREEN in 32.2s`, green again before,
between and after every mutation), left this worktree untouched (`git status --porcelain` empty, HEAD still
`d8ccf7d`) and removed the worktree at the end. It was told round 1's five findings and asked not to
re-litigate them; it verified the two fixes instead and then attacked ground round 1 did not reach.

**Round 1's fixes hold.** T22: removing `Exists`'s refusal of a folder is killed by
`Bench_ABaselineFileThatIsAFolder_...(False)` (exit 1 where 3 was expected), and dropping the up-front
"the baseline file can be written" check is killed by `Bench_ABaselineFileInAFolderThatDoesNotExist_ExitsThree`.
T23: `anchors[..1]` is killed in the fast tier. Both round-1 subjects are closed for the cases they named;
findings 2, 4 and 6 below are the three places next to them that are still open.

**Its confirmations that held** are the goal's exactness claims attacked a second time, and are worth the
record: the hitch boundary (`tick > budget` → `>=` killed by `Of_TicksLongerThanTheMaximumBudget_...`), the
nearest-rank percentile (`((n*p)+99)/100-1` → `(n*p)/100-1` killed by `Record_TheFifthRunOfAScenario_...`),
every malformed-baseline line (not JSON, not an object, `{}`, a missing time, an empty CPU, zero processors, a
negative time: each exits 3 naming the file and the line), `econ info --json` still listing only
`Economicon.Core` and `econ` (goal.md's stated default), `git grep -n GetAllocatedBytes -- tests` still
printing nothing with the five moved tests' names and exact-zero assertions byte-for-byte unchanged, and both
of the helper's refusals really being tested (the background-collection host is a project of its own with
`<ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>`; the parallel-worker refusal rides on
`quality/TestAssemblyInfo.cs`'s `[assembly: Parallelizable(ParallelScope.Fixtures)]`; both assert the code ran
nothing). It checked the decision records against their sources and found none whose own evidence contradicts
it and no mechanism chosen without one — the load-bearing one, `GCSettings.LatencyMode == Batch` as the fact
that identifies a host that never collects in the background, is carried both by T2's own 20-process
measurement and by the API reference it opened ("Batch 0 — Disables garbage collection concurrency"). On the
grant: the only protected path touched is `src/**/PublicAPI.*.txt`, which goal.md grants, and the 23 added
Core entries are exactly `BenchmarkScenario` and `TickBudget`, the scenario API the grant names.

**Scale.** `diag-load` at 1×, 5× and 20× its shipped size, Release, in-process: wall 941 / 2,571 / 10,420 ms —
4.05× the time for 4× the ticks, so linear, with no super-linear cost — and `AllocatedBytes` exactly 0 at every
size. The harness's own allocation is the one `long[measuredTicks]` (8 B/tick), taken before the counter is
read, so nothing of it is charged to the ticks.

### 1. Nothing pins that the reported *times* come from the first pass — **task T24**

A14 is "report the second pass's count beside the first pass's times" and only the count half is protected.
The mutation `return pass with { AllocatedBytes = PassOf(scenario, time).AllocatedBytes };` →
`return PassOf(scenario, time);` (`ScenarioMeasurement.cs:36`) **survives both gates** (`GREEN in 5.7s` fast,
`GREEN in 33.7s` full). The second pass runs warm, and A8's own measurement reads a warm `diag-load` 99th
percentile and maximum up to 59 % lower (57–65 µs against 137–152 µs); the adversary reproduced the size of the
gap in-process on this PC (10,000 ticks cold p99 201,700 ns against 63,200 and 66,900 ns at 50,000 and 200,000
warm ticks). Because the second pass reports 0 bytes, such a run is *recordable*, so the regression would
quietly store a baseline of roughly half the true tail — and only the owner re-records. The *Baselines* and
*Regressions* outcomes and the owner's own check steps 3 and 4 all rest on the stored numbers being the cold
pass's, so this is a task with the adversary's probe (the existing
`Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported` with a tick length that differs between the passes; it
passes on `d8ccf7d` and fails on the mutation).

### 2. A scenario that throws escapes the verb entirely — **task T25**

`ScenarioMeasurement.Of(scenario, time)` in `MeasureSuite` (`Program.cs:241`) is not wrapped and `Main` has no
top-level handler, so a scenario whose `Start` or whose tick throws gives a CLR stack trace, nothing on
standard error and an exit code outside the documented 0/1/2/3, with the report header already printed. The
adversary's two probes read `exit=999` (its sentinel for `Program.Run` never returning) for both cases. This is
round 1's finding-1 class in the one place T22 did not reach, and the input is the goal's own: *Done when* "A
mod can use both" means a mod writes the `Func<TimeProvider, Action<long>>`, and a modder's first version of
one throws. The workflow doc's boundary rule names exactly this ("handle what the repo uses and fail with a
clear message on anything else, with a test for that failure"), so it is a task. The unbounded `MeasuredTicks`
under *Risks* below is the same catch and goes in the same task.

### 3. Two scenarios of one name in a suite are accepted — follow-up, not a task

`BaselineFile.ReadFrom` already refuses two entries for one machine and scenario in the *file*, but
`ScenariosOfTheSuite` accepts a suite holding the name twice: both run, both are reported under it, both are
judged against the one stored baseline, and with `--record` one invocation stores **two** runs — so a baseline
is written after 3 processes from "5 runs", against A8's "a baseline's five runs are five processes", and the
duplicate is judged against the baseline its twin wrote in the same process while the report prints "This run
was not judged against it". Reproduced with three `--record` passes over a two-instance suite. The adversary
calls it a follow-up itself and I agree: nothing in the repo hands in a duplicate, and it is reached only by a
mod prefixing its scenario `engine:`.

### 4. T23's test asserts nothing in the configuration the full gate runs — **task T26**

`ThisBuildsUnoptimisedAssembly` is `null` under `#else`, so in Release
`UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFound` is `Assert.That(null, Is.EqualTo(null))`, while its
own comment says "the reader is tested in both gates' configurations". The `anchors[..1]` mutation is still
caught in the full gate, but only by accident: `PublicApiGateTests` spawns the *Debug* fast gate as a
subprocess and that is what goes red (`Assert.That(reverted.ExitCode, Is.Zero)` → "Expected: 0 But was: 1").
The adversary calls this a follow-up. **I am making it a task**, for two reasons: the behaviour T23 was created
to protect — A11's mixed-configuration host, which the goal's own use reaches — has no assertion at all in the
configuration the owner's check step 1 runs, and the test's comment states something untrue about itself, which
the next agent will trust. T23's own follow-up note had already seen this and closed it as needing "a new
project, which T23's notes forbid"; the adversary's route avoids that — an assembly emitted at test time
carrying `[Debuggable(DisableOptimizations)]` as the second anchor — so there is a new option to weigh, with
correcting the comment as the honest cheap close if the dynamic assembly costs more than it buys.

### 5. The scenario overload replaces the engine's scenarios instead of adding to them — follow-up

`Program.Run(["bench", "engine"], ..., mod.Scenario())` exits 2 with "Unknown suite 'engine'. Suites: testmod",
so a host that loads a mod in-process can no longer run the engine's own suite — while in `econ diag`, the
model goal.md names ("a mod's scenario is handed to `econ` in-process, as `econ diag` does"), the mods are
*added* and the engine's workload still runs. I agree with the finding and with its classification: the *Done
when* item asks only that the mod's scenario be reported, judged against its own baseline, and it is (T18), and
nothing in the repo or in the owner's check steps reaches the mixed call. Follow-up for the child that adds the
second engine scenario.

### 6. A `--baselines` path under a folder that does not exist still reads as "no baseline yet" — follow-up

T22 closed this for a path that *is* a folder and for every `--record` path, but a plain run whose
`--baselines` folder (or drive) does not exist measures the scenario and then says "the baseline for this
machine is missing ... Record it on a quiet machine" and exits 1 (`econ bench engine --baselines
no-such-folder/baselines.jsonl`, and `Q:/nope/baselines.jsonl`, both on the Release `econ.exe`).
`Bench_ABaselineFileInAFolderThatDoesNotExist_ExitsThree` covers `--record` only. The adversary calls it
defensible and a follow-up and I agree — the file genuinely is not there, and `--record` catches the typo —
but the reading is accidental rather than chosen, so the follow-up is to add the `[Values] bool recording` case
to that test and make whichever answer is kept deliberate.

### 7. A baseline does not record the scenario's position in its suite — follow-up

A8 makes a baseline belong to a scenario's position (a scenario running after another reads up to 59 % lower),
and `BaselineEntry.Json()`/`Read` carry machine + scenario + three times and no order, while
`EngineSuite.Scenarios()` holds the order as an array literal with nothing asserting it. Every later M1 child
adds a scenario to the `engine` suite; one inserted *before* another silently makes the later ones' stored
numbers wrong in either direction, and re-recording is owner-only. This is the concrete failure inside round
1's finding 5, which named the format generally. I agree, and agree it is a follow-up: no reorder has happened
and this goal ships one engine scenario. Cheapest guard for a later child: pin the suite's order with a test so
a reorder is a deliberate act; the fuller fix is to carry the index in the entry.

### Q1: a third data set, the same conclusion

Twelve Release `econ bench engine --json` runs on `d8ccf7d`: **6 exited 1, every one on the 99th percentile
alone**, p99 143,100–182,800 ns against the stored 119,500 (the *lowest* 19.8 % over), medians 56,800–58,200 ns
(within 1 % of baseline in all twelve) and `bytes 0` in all twelve. The PC was again not quiet
(`\Processor(_Total)\% Processor Time` 18.8, 24.5, 19.9 %, `eldenring` resident at 2.3 GB). This neither
settles nor changes Q1 — it is a third independent set agreeing with T20 and round 1 that the whole p99
distribution sits 15–20 % above the stored number on a loaded PC — so Q1 stays open with its recommendation
unchanged, and the set is added to its table. Round 1's recorded disagreement (widening to 40 % before knowing
load from drift is the wrong fix) stands; the adversary did not re-argue it.

### Follow-ups noticed in this round (none is a task)

- **Duplicate scenario names in one suite are accepted** (finding 3): reject them in `ScenariosOfTheSuite`
  with a message naming the name, the rule `BaselineFile.ReadFrom` already applies to the file.
- **The scenario overload replaces rather than adds** (finding 5): have it prepend `EngineSuite`'s scenarios,
  disposing the suite as `BenchTheEnginesSuite` does, with a test that `bench engine` and `bench testmod` both
  work from one call.
- **A `--baselines` path under a missing folder on a plain run** (finding 6): make the reading deliberate, with
  the `[Values] bool recording` case on the existing test.
- **A baseline carries no scenario position** (finding 7): pin `EngineSuite`'s order with a test, or carry the
  index in `BaselineEntry`.
- **Concurrent `--record` can lose a run.** Two `econ bench --record` processes against one baseline file each
  read the runs file before measuring and write it after, so one run can be lost or one process's baseline
  overwritten by the other's. Recording is five sequential runs by a person today, so nothing reaches it; the
  committed baseline is what is at stake if it ever is.

### Risks it recorded (not findings)

- **An unbounded `measuredTicks` sizes an array.** `new long[scenario.MeasuredTicks]` is allocated per pass, so
  a mod declaring, say, 500 million measured ticks gets an `OutOfMemoryException` out of `PassOf` which — like
  finding 2 — escapes with no exit code. Nothing in the repo reaches it and the same catch closes it, so it is
  folded into T25 rather than left as a risk.

## 2026-12-06 — T24: the reported times come from the first pass, not the warmed second one

Adversary round 2, finding 1: `ScenarioMeasurement.Of` could have its confirming second pass promoted from
"its byte count alone" to "its whole measurement" and both gates stayed green. A14 is "report the second
pass's count beside the first pass's times", and only the count half was protected. The code was right; the
test was missing. This task is that one test and nothing else: no production code changed.

### Why it mattered enough to be a task
The second pass runs warm, where the first pays the JIT's slow start. A8 measured a warm `diag-load` 99th
percentile and maximum up to 59 % lower than cold (57–65 µs against 137–152 µs), and the adversary's probe
reproduced the gap in-process (10,000 ticks cold p99 201,700 ns against 63,200 and 66,900 ns warm). Because
the second pass reports zero bytes, such a run is *recordable*, so the mutation would quietly store a
baseline of roughly half the true tail — and a stored baseline is permanent (only the owner re-records).

### What changed
- `tests/Economicon.Cli.Tests/ScenarioMeasurementTests.cs`: the existing
  `Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported` now makes the two passes differ in tick length as well
  as in what they allocate — `ColdTickMicroseconds = 100` on the first pass, `WarmTickMicroseconds = 10` on
  the second, advanced as `- 1` the way the file's own `ScenarioOf` helper does — and asserts median, 99th
  percentile and maximum are all exactly 100,000 ns beside the three assertions it already had.
- **Extended rather than added beside** (the criterion allowed either, "whichever the tests rule prefers").
  A second pass only runs when the first reads bytes above zero, so a separate test would have to repeat the
  pass-1-only allocation verbatim; `.claude/rules/tests.md` says to extend before adding a near-duplicate.
  The alternative, renaming the test so its name covers both assertions, is a guard-scan violation
  (`check.ps1` reads a renamed test as a weakened check), so the name stays and the in-test comment carries
  the other half of it. The reviewer raised that gap as a nit and agreed with both halves of the reasoning.

### Evidence: the mutation is re-run and the test dies with it
With the test committed (`c12470e`), the adversary's mutation applied to
`src/Economicon.Cli/ScenarioMeasurement.cs:36` (`return pass with { AllocatedBytes = PassOf(scenario,
time).AllocatedBytes };` → `return PassOf(scenario, time);`):

```
$ dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ScenarioMeasurementTests"
  Failed Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported [17 ms]
  Expected: (100000, 100000, 100000)
  But was:  (10000, 10000, 10000)
Failed!  - Failed:     1, Passed:    13, Skipped:     0, Total:    14
```

```
$ pwsh -NoProfile -File scripts/check.ps1
[ok  ] build             1.1s
[FAIL] tests (fast)      2.1s
  Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported: ... Expected: (100000, 100000, 100000) But was: (10000, 10000, 10000)
[ok  ] guard scan        1.3s
RED in 4.6s
```

The same gate was `GREEN in 4.7s` under the same mutation before the assertion was added, which is why this
task exists. The new assertion is the only one of the fourteen that kills it (the reviewer re-ran the
mutation independently and confirmed `Failed: 1, Passed: 13`). Mutation reverted, then:
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.7s` (build 1.2s, tests (fast) 2.1s, guard scan 1.3s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 28.3s` (build 1.8s, tests (all) 25.1s, guard
  scan 1.4s). The reviewer's own run on a clean tree at `c12470e`: `GREEN in 26.9s`.
- No existing test was deleted, renamed, skipped or loosened; no message, format or exit code changed.
  Additions only, in one test file.

### Looked at, not only tested
`dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` on this PC, exit code 0:

```
"scenario":"engine:diag-load","passes":true,"medianNanoseconds":53600,"percentile99Nanoseconds":105100,
"maximumNanoseconds":662800,"hitches":0,"allocatedBytes":0,
"baseline":{"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300}
```

The reported p99 of 105,100 ns is in the cold band (T19 read 108,200–127,700 ns over twenty runs) and nowhere
near A8's warm band of 57–65 µs, so the shipped verb really is reporting the cold pass — the fact the test now
holds. Incidentally this run is the first quiet-PC reading since the three loaded sets in Q1: its p99 is 12.1 %
*below* the stored baseline of 119,500 ns, which points at load rather than drift. That is one run, not the
twenty the recommendation in Q1 asks for, so nothing in Q1 changes.

### Follow-ups noticed (none is a task)
- **The two-pass path is never exercised by a real scenario in a test.** Every test that reaches the second
  pass forces it with a deliberate pass-1-only allocation; a real `econ bench` run reaches it only when the
  runtime charges the tick thread for something it did not allocate, which is a race (19 of 160 processes in
  T21). Nothing can be asserted about a race, so this stays a note.

## 2026-12-06 — T25: a scenario that throws is an engine error naming it

Adversary round 2, finding 2: a scenario's `Start` or one of its ticks could throw straight out of
`Program.Run`. The probes read the verb's report header on standard output and then a CLR stack trace and an
exit code outside the documented 0/1/2/3. This is the class round 1 found for I/O (T22) in the one place T22
did not reach: the baseline files are all guarded, the scenario itself was bare. The input is the goal's own
— *Done when* "A mod can use both" means a mod writes the `Func<TimeProvider, Action<long>>`, and a modder's
first version of one throws.

### What changed
- `src/Economicon.Cli/BenchCommand.cs`: the pass over the suite wraps `ScenarioMeasurement.Of(scenario,
  time)` in `try`/`catch (Exception threw)` and returns the existing `AnEngineError` path with the message
  `Scenario '<pack:name>' threw <ExceptionType>: '<its message>'. Nothing was measured for it.` The
  scenarios measured before it keep their lines on standard output, as the write that fails after a pass
  already does (T22).
- `tests/Economicon.Cli.Tests/BenchScenarioFailureTests.cs` (new, 3 tests): a tick that throws, a `Start`
  that throws, and a throw after a scenario that passed. The first two assert `run.Error.Trim()` **equals**
  the whole message, so a leaked stack trace, a lost scenario name or a dropped exception text fails them
  too; the third asserts `test:one`'s `ok ...` line is still on standard output with exit 3.
- `AnEngineError(TextWriter, InvalidOperationException)` is gone: its three call sites pass `.Message` to the
  one `AnEngineError(TextWriter, string)`, so every engine error of the verb has one shape (the reviewer's
  nit 2).

### Which exceptions the catch covers, and why it is `catch (Exception)`
- **Anything a scenario's `Start` or a tick throws**, of any type, from the warm-up ticks or the measured
  ticks, on either of the two passes `ScenarioMeasurement.Of` makes. A scenario is a mod's code or a game's,
  so the set of types cannot be listed — which is exactly the boundary `.claude/rules/code-quality.md`
  allows a broad catch at: "a top-level host boundary", here the verb's own pass over the suite. It is the
  only `catch (Exception)` in `src/` (`grep -rn "catch (" src/`), it is outside the tick loop so it costs
  nothing per tick, and it never swallows: the exception's own text is carried whole.
- **`OutOfMemoryException` out of `PassOf`**, which `new long[scenario.MeasuredTicks]`
  (`ScenarioMeasurement.cs:48`) raises for an unbounded `MeasuredTicks` (say 500 million). The task asked
  for no test here and none was written: nothing in the repo declares such a scenario, and provoking a real
  out-of-memory allocation in the gate would cost far more than it proves.
- **Not covered, and cannot be:** `StackOverflowException`, and the other failures the CLR lets nobody catch
  (`ExecutionEngineException`, a failing `AccessViolationException`). Those end the process, so no exit code
  of ours applies. Nor a throw on a thread a scenario started itself: that tears the process down before any
  catch here. Nothing in the repo starts one, and worker threads arrive with `m1-jobs`, which extends the
  helper anyway.

### Decision: where the bench verb lives (T25, 2026-12-06)
**Options:** (a) keep the catch in `Program.cs` — the file was 381 lines and the catch, its message helper
and the `AnEngineError` overload took it to 409, over the guard's 400-line limit (`scripts/check.ps1`), and
`MeasureSuite` itself over MA0051's 50 lines; (b) shorten the comments until it fits — gets green by
deleting the reasoning the next agent needs, which is what the guard exists to prevent; (c) split the verb
out by responsibility, which is what the guard's message asks for.
**Sources:** the two gate failures themselves (`src/Economicon.Cli/Program.cs : 409 lines (limit 400); split
it by responsibility`, and `MA0051: Method is too long (63 lines; maximum allowed: 50)`), and
`.claude/rules/code-quality.md` ("One idea per method. If a method needs a comment to separate its parts,
split it").
**Chosen:** (c). `Program.cs` (99 lines) is now the entry point and the dispatch of `econ`'s verbs plus
`diag`; `src/Economicon.Cli/BenchCommand.cs` (313 lines) is the `bench` verb, which was already two thirds
of the old file; `src/Economicon.Cli/ExitCode.cs` holds the four codes of design §9 that both files read,
which were a private copy in `Program` before. The move is behaviour-preserving: `BenchTheEnginesSuite` →
`BenchCommand.OfTheEnginesSuite`, `Bench` → `BenchCommand.Run`, `BenchUsage` → `Usage` (the `Bench` prefix
is the class's name now), and the tail of `MeasureSuite` became `ReportTheSuite` for MA0051. The reviewer
diffed the moved region against `e567def:src/Economicon.Cli/Program.cs` with only those renames applied and
found no other difference.

### Evidence
- The three new tests, run against `MeasureSuite` with the catch removed: `Failed: 3, Passed: 0`, with the
  escaping `InvalidOperationException` from `PassOf` in the output. With the catch: `Passed: 3`. The reviewer
  re-ran the same mutation independently and got `Failed: 3, Passed: 0`.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.6s`.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 26.1s` (build 1.2s, tests (all) 23.6s, guard
  scan 1.3s). The reviewer's own full-gate run: `GREEN in 26.9s`.
- No existing test deleted, renamed, skipped or loosened; no message, stored format or exit code an existing
  test holds changed.

### Looked at, not only tested
The shipped `econ.exe` (Release), to prove the split changed nothing a user sees — all four documented exit
codes still come out of the moved verb:

```
$ econ info                        -> exit 0   Economicon (contract v0) / .NET 10.0.15, 32 logical cores
$ econ bench engine --json         -> exit 0   {"suite":"engine",...,"passed":1,"failed":0,"scenarios":[
    {"scenario":"engine:diag-load","passes":true,"medianNanoseconds":52500,
     "percentile99Nanoseconds":103100,"maximumNanoseconds":733500,"hitches":0,"allocatedBytes":0,
     "baseline":{"medianNanoseconds":56400,"percentile99Nanoseconds":119500,"maximumNanoseconds":600300},
     "failures":[],"recorded":null}]}
$ econ bench nosuch                -> exit 2   Unknown suite 'nosuch'. Suites: engine
$ econ bench engine --baselines "" -> exit 3   Cannot use '' as a baseline file: The path is empty.
```

The text report of the same build reads `ok      engine:diag-load: median 53300 ns, 99th percentile 102800
ns, maximum 791300 ns, hitches 0, bytes 0` against the committed baseline, exit 0. A throwing scenario cannot
be reached through the shipped binary — only a mod or a game hands one in, in-process, until the mod loader
exists (M6) — so the three tests, which go through `Program.Run` exactly as TestMod's do, are the whole of
that look.

### Follow-ups noticed (neither is a task)
- **An exit-3 run writes no JSON.** With `--json`, a scenario that throws (like every other engine error,
  T15 and T22) leaves standard output empty and a prose line on standard error, so an agent parsing the
  report sees nothing structured. The goal asks for JSON on the report only, so this is the owner's call: one
  JSON shape for engine errors would be a verb-wide change.
- **A throw out of the harness's own code would be reported as the scenario's.** The catch cannot tell
  `ScenarioMeasurement.Of`'s own failure from the scenario's. Nothing in the repo reaches it
  (`BenchmarkScenario` validates the name and both tick counts at construction), and the only such throw
  today is the `OutOfMemoryException` above, which really is the scenario's declaration at fault.

## 2026-12-06 — T26: the optimizer-mark test asserts something in the configuration the full gate runs

T23 added `UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFound` to hold the reader to A11's
mixed-configuration host. In the fast gate (Debug) it does. In the full gate it does not: the expected value
is the compile-time constant `ThisBuildsUnoptimisedAssembly`, which is `null` under `#else`, so in Release the
test is `Assert.That(null, Is.EqualTo(null))` — while its own comment claimed "the reader is tested in both
gates' configurations". The full gate is Release and is the owner's check step 1, so the behaviour T23 exists
to protect had no assertion there, and the comment told the next agent otherwise.

### Decision: how to assert the mark past the first anchor in Release (T26, 2026-12-06)
**Options:**
- **(a) A dynamic assembly carrying the mark, built in the test** (the adversary's suggestion):
  `AssemblyBuilder.DefineDynamicAssembly` + `CustomAttributeBuilder` for
  `[Debuggable(DebuggingModes.DisableOptimizations)]`, its type handed in as the second anchor. Ten lines, no
  new project. Measured here: it does not compile. `quality/Economicon.props:14,17` set `IsAotCompatible=true`
  and `TreatWarningsAsErrors=true` for every project in the repo, test projects included, so the call is
  `error IL3050: Using member 'System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(AssemblyName,
  AssemblyBuilderAccess)' which has 'RequiresDynamicCodeAttribute' can break functionality when AOT
  compiling.` Getting past it needs a suppression (the owner's, and the code-quality rule forbids it) or
  `[RequiresDynamicCode]` on the test method, which makes a test assembly no longer AOT-compatible and so
  departs from design principle 8. Rejected on the measurement.
- **(b) An assembly built with the optimizer off whatever the gate builds**, holding the one test: the
  compiler leaves the mark the reader looks for, in Debug and in Release alike, so a single assertion stands
  in both gates. One csproj, one test file, one line in `Economicon.slnx`. No reflection, no new API, nothing
  in the NativeAOT publish's closure (the job publishes `src/Economicon.Cli` only, `.github/workflows/ci.yml:40-42`),
  and `<Optimize>` matches none of `check.ps1`'s build guards. It follows a pattern the repo already has:
  `tests/Economicon.Testing.BackgroundCollection.Tests` exists for exactly this reason — a host property that
  only a build setting can create, stated in the project so a later default cannot change it quietly (T4).
- **(c) Correct the comment and pin which gate proves what.** Free, honest, and the close T26's notes allow.
  It leaves the Release gap open: the owner's check step 1 would still prove nothing about the reader, and the
  next change to `UnoptimisedAmong` could be made in Release with only the Debug gate to catch it.
**Sources:** the build error above, from `dotnet build tests/Economicon.Cli.Tests -c Release` with the
dynamic-assembly test in place; `quality/Economicon.props:14,17`; the existing precedent in
`tests/Economicon.Testing.BackgroundCollection.Tests/Economicon.Testing.BackgroundCollection.Tests.csproj`.
**Chosen:** (b). It is the smallest option that makes a real assertion in Release — (a) cannot compile here
without weakening a check, and (c) makes no assertion at all. The comment correction from (c) is kept on top
of it, because the old comment would still be wrong about the test it sits beside.

### What changed
- New project `tests/Economicon.Cli.UnoptimisedBuild.Tests/`, with `<Optimize>false</Optimize>` stated
  unconditionally and one test,
  `UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFoundInEveryConfiguration`: the first anchor is
  `typeof(object)`, whose assembly the runtime always ships optimised and which therefore can never answer, and
  the second is the test's own type, whose assembly carries the mark in every configuration. Added to
  `Economicon.slnx`.
- `tests/Economicon.Cli.Tests/BenchmarkHostTests.cs`: the comment on `ThisBuildsUnoptimisedAssembly` no longer
  claims the reader is tested in both gates' configurations. It now says that every assertion against that
  constant is an assertion against `null` in the full gate, and names the project that holds the one standing
  in both. No test, assertion or name in that file changed.
- No production code changed.

### Evidence
- Red step: before `<Optimize>false</Optimize>` was added, the new test failed in Release —
  `Expected: "Economicon.Cli.UnoptimisedBuild.Tests" But was: null`. With it: `Passed: 1` in Release (2 ms)
  and in Debug (68 ms).
- The mutation T23 was written against,
  `foreach (var anchor in anchors)` → `foreach (var anchor in anchors[..1])` at
  `src/Economicon.Cli/BenchmarkHost.cs:39`, re-run in the configuration this test runs in:

```
$ python -c "...replace 'foreach (var anchor in anchors)' with 'foreach (var anchor in anchors[..1])'..."
$ dotnet test tests/Economicon.Cli.UnoptimisedBuild.Tests -c Release --no-build
  Failed UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFoundInEveryConfiguration [85 ms]
  Error Message:
     Assert.That(BenchmarkHost.UnoptimisedAmong(typeof(object), typeof(BenchmarkHostTests)),
                 Is.EqualTo("Economicon.Cli.UnoptimisedBuild.Tests"))
  Expected: "Economicon.Cli.UnoptimisedBuild.Tests"
  But was:  null
Failed!  - Failed: 1, Passed: 0, Skipped: 0, Total: 1
```

  And through the gate the owner runs, `pwsh -NoProfile -File scripts/check.ps1 -Full` under the same
  mutation: `RED in 26.6s`, naming this test as its first failure. Before T26 that gate went red only
  indirectly, through `PublicApiGateTests` spawning the Debug fast gate as a subprocess. Mutation reverted.
- The reviewer re-ran the mutation independently (`Failed: 1`) and also flipped `<Optimize>` to `true`, getting
  `Failed: 1` in Release: the passing result comes from the build setting, so removing that setting later
  fails loudly instead of going vacuous again — the failure mode T26 exists to end.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.9s`.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 26.6s` (build 1.4s, tests (all) 23.9s, guard
  scan 1.3s). The reviewer's own full-gate run: `GREEN in 27.8s`.
- The new test takes 2 ms in Release, well inside the fast tier's 1 s.
- No existing test deleted, renamed, skipped or loosened; no production code, message, stored format or exit
  code changed.

### Looked at, not only tested
`dotnet run -c Release --project src/Economicon.Cli -- bench engine` on the shipped build, to confirm the verb
is untouched by a test project added beside it:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 32 logical processors
baselines: ...\benchmarks\baselines.jsonl (the default, 'benchmarks\baselines.jsonl' under the folder econ was run in)

ok      engine:diag-load: median 52300 ns, 99th percentile 100800 ns, maximum 719100 ns, hitches 0, bytes 0

1 scenario: 1 passed, 0 failed.    -> exit 0
```

### Follow-ups noticed (not a task)
- **`BenchmarkHost.OfThisProcess` still reads only `econ` and `Economicon.Core`**, so a game or a mod
  measuring its own scenario gets no optimizer check on its own assembly. T23's doc sentence says so and
  points at `UnoptimisedAmong`; a later child can make the verb read every scenario's own assembly. Unchanged
  by T26 — this task owed only the Release assertion.
- **Only `Economicon.Cli.UnoptimisedBuild.Tests` is built unoptimised.** If a second reader of the mark ever
  lands outside `Economicon.Cli`, it needs its own fixture assembly or this one has to be referenced more
  widely; one unoptimised project is the smallest thing that proves today's reader.

## Adversary round 3 (2026-12-06)

Run on `goal/m1-measurement` at `e4e8d2a`, all 26 tasks passing, in the adversary's own detached worktree
(`economicon--m1-measurement--adversary`, removed at the end; the goal worktree stayed at `e4e8d2a` with an
empty `git status --porcelain`).

**Verdict: SHIP.** No *Done when* item unmet; it could not make the shipped code give a wrong answer for any
input the goal's own use reaches. `scripts/check.ps1 -Full` GREEN in 35.2s in its worktree (and GREEN again
after every mutation was reverted); CI on the branch head green on all four jobs (run 47743038980, 2m58s).

Its probe work: **20 mutations across the verb, the helper and the scenario API, 19 killed.** Killed, among
others: both regression tolerances loosened (110→125, 125→140); the second-pass byte confirmation dropped;
the median rank moved 50→51; the helper's warm-up loop dropped; both of the helper's refusals broken or
inverted; a run that failed its own budget recorded as a baseline; measured ticks renumbered from zero; the
baseline looked up by CPU model alone; the architecture no longer lower-cased; the maximum-over-budget check
dropped; `measuredTicks` 0 and negative `warmUpTicks` allowed; a pack name with several colons; a mistyped
option read as a suite name; `--json` also printing the text report. Round 1's and round 2's fixes all hold
under mutation: T23/T26's `anchors` → `anchors[..1]` is now killed **in Release** by
`Economicon.Cli.UnoptimisedBuild.Tests`, closing round 2's finding 4; T24's and T25's mutations are killed too.
It also re-ran all four of goal.md's *How the owner will check it* commands clean on the Release `econ.exe`,
confirmed A12's identity on the real binary with `DOTNET_PROCESSOR_COUNT=8`, confirmed
`git grep -n GetAllocatedBytes -- tests` prints nothing and the five moved M0 tests keep their names and
assertions byte for byte, confirmed the protected-path grant covers every owner-controlled file in the diff
and nothing more, and measured the verb's own scale by scenario count (1/10/100/500 → ~4.3 KB per scenario,
all per-pass, nothing per tick).

**This was the third round, so no finding became a task** (workflow doc, *finish-goal* step 4). The adversary
itself dispositioned all three as follow-ups and an owner note, and its verdict is SHIP.

### 1. The five-run boundary of `--record` is unprotected, and no test runs `--record` twice — follow-up

`src/Economicon.Cli/BaselineRecording.cs:75` (`if (stored.Count < RunsOfABaseline)`) survives the mutation
`RunsOfABaseline` → `RunsOfABaseline - 1`, which writes a baseline from four runs while the report still says
"of 5": all six behaviour test projects stay green (Cli 153, Core 146, Testing 14, BackgroundCollection 1,
UnoptimisedBuild 1, Benchmarks 11). It survives because `Record_TheFifthRunOfAScenario_…` seeds four runs by
hand with `WriteRuns`, so `stored.Count` is 5 either way, and `Record_AScenarioWhoseBaselineIsMissing_…` only
ever reaches 1. The adversary's enumeration over `BenchRecordTests` confirms no test calls `Program.Run` with
`--record` more than once, so production never reads back a runs file production wrote — which is exactly what
the owner's five `econ bench engine --record` processes do, and what T19 did on the real PC.

It wrote the probe that kills it (passes on `e4e8d2a`; under the mutation it is the *only* failure,
`Failed: 1, Passed: 153, Total: 154`): five recording runs from an empty folder, asserting no file exists
after runs 1–4 and that the fifth writes the median of the five runs' numbers. The probe is quoted in the
round-3 report; a later child adding it also gains the only end-to-end cover of the production-write →
production-read round trip of the transient runs file.

Why it is a follow-up and not a task: A5's five-run rule is proven end to end by T17's own evidence and by
T19 on the real PC (five processes, the fourth leaving `runs` and the fifth writing the baseline, both looked
at on the real files), and the behaviour ships correct — the gap is a test that cannot fail on the boundary
constant, not a wrong answer. Round 3 may add no tasks.

### 2. `--json` carries the missing-baseline advice on a recording run; the text report suppresses it — follow-up

`src/Economicon.Cli/ScenarioReport.cs:51-60` drops the "the baseline for this machine is missing … Record it
on a quiet machine" line from the *text* report on a recorded run (its comment: "the advice to record it would
be stale"), but the same line stays in `BenchReport`'s `failures`, so `--json` prints advice that is wrong for
that run. Evidence, Release `econ.exe`, fresh folder:

```
$ econ.exe bench engine --record --json --baselines tmp/adv/rec/baselines.jsonl
…"passes":false,…,"failures":["engine:diag-load: the baseline for this machine is missing, so nothing says
whether it got slower. Record it on a quiet machine."],"recorded":{"run":1,"ofRuns":5,"baseline":null}}
-> exit 1
```

Agreed, and it is real: the repo's visibility rule makes JSON the channel an agent reads, and the two reports
disagree about the same run. It is not a *Done when* gap — outcome 3 asks `--json` for "the same numbers", and
every number, the machine and the baseline do agree; only the advisory sentence differs — and it is not a
wrong number, an exit code or a stored value. The fix the adversary proposes (when `Recorded is not null`,
drop that one failure from the reported `Failures`, or replace it with the sentence the text prints, in one
place so both reports agree) is a few lines plus a test, and `Passes`/`Failed`/the exit code stay as they are:
"a run is never judged against the baseline it recorded itself" is deliberate. Listed for the owner in the
summary.

### 3. A third failure mode of a run on a busy PC: the maximum, not only the 99th percentile — added to Q1

60 Release runs of `econ bench engine --json` on `e4e8d2a`, PC at 10.2 / 14.3 / 13.2 % processor time with
RuneLite and Discord resident (lighter than rounds 1 and 2, which sampled 18–24 %):

- **57 of 60 exit 0**, with clean streaks of 21 and 24 in a row — so *Done when*'s "20 runs in a row on
  unchanged code all exit 0" holds on this set.
- Medians 53,700–55,900 ns against the stored 56,400: every run **below** baseline. `bytes 0` in all 60.
  `hitches 0` in 59.
- p99 105,200–157,600 ns against the stored 119,500; **2 of 60** over the 25 % line (157,600 and 149,500).
  The p99 failure rate fell from round 2's 6 of 12 and round 1's 3 of 20 to 2 of 60 as the machine got
  quieter — fresh support for Q1 option (a) ("it is load, not drift"), not against it.
- Run 8 of the first 20: `median 54200, p99 140800, max 4195300, hitches 1, bytes 0` — **exit 1 on the
  maximum**, against the owner's approved 2 ms. The other 59 maxima were 562,200–1,453,200 ns, so it is a
  single ~3× outlier, not a shift.

No code fault: the verb reported a tick that really took 4.2 ms. But Q1's table and its options are entirely
about the 99th percentile, and option (b) (widen the p99) would not cover a maximum. Q1 is extended with this
set and with one line naming the maximum as a second way a run on a busy PC exits 1, so the owner's answer
covers both.

### Risks it recorded (not findings)

- **`Allocation.Measure` adds its run counts as `int`**, so `Measure(int.MaxValue, 1, code)` overflows the
  loop bound, runs the code 2,147,483,647 times, measures none of them and returns exactly 0 — a vacuous pass
  for a helper whose *Done when* heading is "never quietly wrong". Verified by a probe that passed in 422 ms.
  Nothing in the repo states counts anywhere near this; the fix is one guard
  (`ArgumentOutOfRangeException.ThrowIfGreaterThan(measuredRuns, int.MaxValue - warmUpRuns)`) or `long` loop
  arithmetic. Follow-up.
- **Nothing ever runs `econ bench` from the NativeAOT binary** (already a recorded follow-up; round 3 gives it
  a concrete shape). The AOT job runs `info --json` and `diag` on the native `econ`, so an AOT failure in
  `Machine.OfThisProcess` (`X86Base.CpuId`) or in the `DebuggableAttribute` read would ship unseen; it could
  not publish AOT locally ("Platform linker not found"). The smoke test it suggests judges no time on a shared
  runner: `econ bench engine --record --baselines "$RUNNER_TEMP/none/b.jsonl"` reads the machine and the
  optimizer mark, then exits 3 with "its folder … does not exist. Nothing was measured." — no tick runs.
- **Two commits on this branch are red on CI** — `test: the engine error is the whole of standard error, not
  a trace` (run 47740512399) and `test: the reported times are the first pass's, not the warm second one`
  (47738916833): the TDD red step was committed and pushed, against workflow.md's "never commit red". The
  branch head is green and it cannot be fixed in place; noted for the owner in case the history matters.

### Follow-ups noticed in this round (none is a task)

- The `--record` five-run boundary test (finding 1), with the probe the adversary wrote.
- The `--json` missing-baseline advice on a recorded run (finding 2).
- `Allocation.Measure`'s `int` run-count overflow guard (risk 1).
- An AOT smoke test of `econ bench` that judges no time (risk 2).
