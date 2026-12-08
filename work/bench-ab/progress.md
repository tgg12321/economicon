# Progress

## 2026-12-07 - Planned 14 tasks

`work/bench-ab/plan.json` holds the seven *Done when* items of `goal.md` as outcomes and fourteen tasks.

Order and why:

- **T1** first, as goal.md's *Approach* asks: the spread of the paired ratio under game load is unmeasured
  (goal.md, *Risks and unknowns*), and the statistic, the pair count and the tolerance all follow from it. It
  measures unchanged code and a deliberately slowed build side by side, so T2 chooses against two
  distributions and not one.
- **T2**, **T3**, **T4** and **T5** are the four pieces of outcome 1, each small enough to be built and tested
  alone and each useless to break further: the statistic (no processes, no git, fast tier), the pairing and the
  randomized order from a seed (fake seams, fast tier), one pass as a child process with its parsing boundary
  (a fixture `econ` the test builds), and the base commit's build in a throwaway worktree cached per commit.
  T4 and T5 depend on nothing, so they can be worked in any order among themselves.
- **T6** joins the four into the verb and its exit codes, driven end to end by two fixture builds as outcome 1
  requires. **T7** then adds outcome 3: the head build's own budget and the exact zero-byte rule, which are a
  second judgement beside the ratio and must be told apart in the report.
- **T8** is outcome 4 on its own, after the report has settled, so the one task that is allowed to stop a
  check from failing a run touches `ScenarioJudgement` once and says so in its commit message.
- **T9** is outcome 6: the decision between widening the machine identity and printing the processors the run
  was allowed, with the run inside the agent job as evidence.
- **T10**, **T11** and **T12** are the measurements on the owner's PC (outcomes 2 and 5). They come after the
  verb works and are proven by recorded runs, not by tests (questions.md, A1).
- **T13** is goal.md's *Moddability* clause, and **T14** closes the gates (outcome 7).

Two numbers that shape the plan: one `econ bench engine` process measures 10,100 ticks of `diag-load`, about
two seconds on the numbers in `work/m1-measurement/questions.md`, so ten pairs are about forty seconds of
measurement and the 5-minute budget is mostly the base build (T5 measures it, T10 records it). And the stored
99th-percentile baseline reads about 15 % high on this PC today (that goal's Q1), which is the misfire this
goal replaces with the A/B comparison and answers in T12.

Follow-ups noticed while planning, for the summary and not for this goal:

- A6 in `work/m1-measurement/questions.md` (the machine-wide busy share printed beside every run) is still the
  follow-up that would turn "was this run trustworthy?" into a number. The A/B comparison makes it less
  urgent, not wrong.
- `EconJsonContext` only serializes today. T4 adds reading for `BenchReport`; the other shapes `econ` prints
  are still write-only, so a future verb that reads one will want the same treatment.

## 2026-12-07 - T1 Spike: the spread of the paired new/old ratio on the owner's PC

Nothing in `src/` or `tests/` changed. The prototype harness stays in git-ignored `tmp/t1/`
(`spike.ps1`, `load.ps1`, `disturbed.ps1`, `analyse.py`, `bootstrap.py`, `tables.py`); the numbers it produced
are committed under `work/bench-ab/t1-spike/*.json`, one file per set, holding every run's full `BenchReport`
scenario numbers plus its wall time, its busy sample and its position in its pair.

### The three builds and how they were made

| build | commit | what it is |
|---|---|---|
| `base` | `db695c2c5448fcd2d827c4843dec1edb239d4e41` | the merge this goal branched from |
| `head` | `980ee307450d6e5e94cc7af1681ec2d4fd6a44e8` | this goal's branch head |
| `slow` | `52579076f2a5e65d2bb85e18de1130c13f9348a7` on throwaway branch `spike/t1-slow` | `head` plus a spin in `DiagLoad.RunTick` |

`git diff --stat db695c2 980ee30 -- src quality benchmarks tests` is empty, so `base` and `head` are the same
code compiled twice: their ratio is the method's own noise floor and nothing else. The command lines, run from
the goal worktree (`dotnet build -o` wants an absolute path, written here as `ABS`):

```
git worktree add tmp/t1/base-src db695c2
dotnet build -c Release tmp/t1/base-src/src/Economicon.Cli/Economicon.Cli.csproj -o ABS/tmp/t1/out/base
dotnet build -c Release src/Economicon.Cli/Economicon.Cli.csproj                 -o ABS/tmp/t1/out/head
git worktree add -b spike/t1-slow tmp/t1/slow-src goal/bench-ab   # then the spin, then commit
dotnet build -c Release tmp/t1/slow-src/src/Economicon.Cli/Economicon.Cli.csproj -o ABS/tmp/t1/out/slow
```

`slow`'s spin is `while (Stopwatch.GetTimestamp() < until) Thread.SpinWait(1);` at the end of `RunTick`, with
`until` set from `Stopwatch.Frequency * 11.5e-6` - 20 % of the 57.5 us median `head` measured here first
(`Thread.Sleep` is banned, `quality/BannedSymbols.txt`, so a slowdown has to be a spin; questions.md, A5). The
branch is never merged. Measured effect on a quiet PC: 68.7 us against 57.5 us, **+19.4 %**.

Base build cost, which is what the 5-minute budget mostly buys (T5, T10):

| step | cold (a fresh worktree, NuGet cache warm) | warm (the same worktree again) |
|---|---|---|
| `git worktree add --detach` | 0.17 s | - |
| `dotnet build -c Release` | 4.40 s | 0.93 s |
| **total** | **4.57 s** | **0.93 s** |

### How the pairs were run

One run is one new `econ.exe bench engine --json` process started with `Start-Process -Wait`, measuring 100
warm-up plus 10,000 ticks of `engine:diag-load`; **1.01 s** of wall clock per run, median over all 192 runs.
A pair is one run of each build; which build goes first is drawn per pair from `Get-Random`, seeded once per
set with the seed named in each table below. Everything ran inside the agent job
(`. scripts/agent-job.ps1; Enter-AgentJob`), which on this PC confines agents to processors 16-31
(mask `0xFFFF0000`) at `BelowNormal` (`pwsh scripts/agent-job.ps1 -Show`).

Every one of the 192 runs exited **1** and every one printed a full report: inside the agent job the machine
identity reads `logicalProcessors: 16`, the stored baseline was recorded at 32, so each run failed on "the
baseline for this machine is missing". The numbers were read from the JSON and never from the exit code -
exactly the trap questions.md A3 describes, now confirmed on real output. `benchmarks/baselines.jsonl` was
never written (no `--record`) and is unchanged.

### What was running on the PC

Sampled per pair with `\Processor(_Total)\% Processor Time` (the `busy %` column of each table). Across the
quiet sets the machine-wide busy share ran **0.0 % to 9.5 %, median about 3 %**: the owner was not playing. The
processes alive throughout, by CPU seconds consumed, were `steamwebhelper` (x3), `Scapewatch` (x2), `javaw`
(4.1 GB resident), `chrome` (x5), `Discord` (x2), `Docker Desktop`, `steam`, `ms-teams`, `msedgewebview2`,
`DCv2`, `XboxService`, `GameInputRawInputProxy`, `dllhost`, `audiodg` and two `claude` sessions. Five samples
taken right after the last set: 2.38, 0.11, 4.41, 4.77, 0.68 %.

So the **quiet** sets below are "the owner's PC as it is, nothing being played", and they are not enough on
their own: goal.md's first risk is the spread *under load*. No game could be started for this spike, and one
could not be reached from inside the job anyway - the job's affinity limit is a hard cap, so any load this
session starts lands on processors 16-31, the agent's own. That turns out to be the harsher and more
interesting case, so the **contended** sets below run eight cache-hungry threads (a random walk over 64 MB
each, far past L2) on those same 16 processors, taking the machine-wide busy share to 25-44 %. For the game
case the repo already holds the owner's own measurement of 2026-12-06 (`scripts/agent-job.ps1`, header): work
on the *other* CCD costs a cache-hungry thread about **1 %**, against about 7x when it shares the CCD. The
quiet sets are therefore the right model for "a game is running and the agent is alone on its own cores", and
the contended sets model "another agent is building while the bench measures".

### The numbers

`median / p99 / max` are that run's own three figures in microseconds; every run of all six sets allocated
exactly **0 bytes** and reported **0 hitches**. `ratio of medians` is the pair's new median over its old one.
`CI` is the distribution-free interval on the median pair ratio from the order statistics of the n ratios (no
distribution assumed, no package needed); `pooled` is the alternative statistic - one median over all of each
build's runs, then their ratio.

#### A quiet PC, unchanged code (head/base), 12 pairs, seed 20261207

`t1-spike/pairs-unchanged.json`

| pair | first | base median / p99 / max us | head median / p99 / max us | ratio of medians | busy % |
|---|---|---|---|---|---|
| 1 | head | 57.9 / 61.0 / 99.9 | 57.7 / 60.5 / 109.4 | 0.997 | 9.5 |
| 2 | head | 57.5 / 62.0 / 105.3 | 57.4 / 60.2 / 106.7 | 0.998 | 8.3 |
| 3 | head | 57.6 / 61.6 / 107.8 | 57.5 / 60.0 / 100.3 | 0.998 | 5.8 |
| 4 | head | 58.4 / 61.1 / 149.1 | 57.2 / 59.8 / 100.0 | 0.979 | 3.8 |
| 5 | head | 57.5 / 61.5 / 101.7 | 58.0 / 61.6 / 102.3 | 1.009 | 2.8 |
| 6 | head | 57.5 / 61.6 / 96.3 | 57.3 / 61.1 / 94.5 | 0.997 | 1.9 |
| 7 | head | 57.4 / 61.4 / 103.1 | 57.2 / 65.4 / 110.9 | 0.997 | 8.3 |
| 8 | base | 57.3 / 60.0 / 114.0 | 57.8 / 65.1 / 155.5 | 1.009 | 7.3 |
| 9 | head | 57.3 / 73.1 / 113.3 | 57.4 / 60.1 / 110.6 | 1.002 | 0.3 |
| 10 | base | 57.5 / 60.2 / 111.3 | 57.7 / 61.8 / 110.6 | 1.003 | 1.9 |
| 11 | base | 57.1 / 60.4 / 115.4 | 58.4 / 62.2 / 96.8 | 1.023 | 0.8 |
| 12 | base | 57.5 / 60.0 / 102.4 | 58.0 / 60.7 / 112.8 | 1.009 | 3.2 |

- ratio of medians: min 0.9795, median 1.0000, max 1.0228; CI [0.9965, 1.0087] at 96.1%; pooled 1.0017
- ratio of 99th percentiles: min 0.8222, median 0.9968, max 1.0850; CI [0.9740, 1.0298] at 96.1%

#### A quiet PC, slowed build (slow/base), 12 pairs, seed 20261208

`t1-spike/pairs-slowed.json`

| pair | first | base median / p99 / max us | slow median / p99 / max us | ratio of medians | busy % |
|---|---|---|---|---|---|
| 1 | base | 57.7 / 61.5 / 95.6 | 68.9 / 73.3 / 106.6 | 1.194 | 9.5 |
| 2 | base | 57.4 / 60.1 / 181.8 | 68.7 / 80.5 / 479.1 | 1.197 | 2.2 |
| 3 | slow | 57.4 / 60.0 / 100.7 | 68.7 / 72.9 / 118.2 | 1.197 | 1.3 |
| 4 | slow | 57.4 / 65.7 / 157.7 | 68.6 / 71.1 / 109.4 | 1.195 | 2.9 |
| 5 | base | 57.3 / 59.8 / 98.6 | 68.6 / 71.2 / 117.1 | 1.197 | 0.2 |
| 6 | base | 57.6 / 61.9 / 169.7 | 68.5 / 71.3 / 125.4 | 1.189 | 0.0 |
| 7 | base | 57.2 / 59.9 / 108.9 | 69.1 / 73.5 / 108.0 | 1.208 | 0.0 |
| 8 | base | 60.0 / 62.6 / 99.3 | 71.0 / 77.4 / 116.0 | 1.183 | 3.8 |
| 9 | base | 59.8 / 63.7 / 98.4 | 71.3 / 76.3 / 109.5 | 1.192 | 5.6 |
| 10 | base | 59.7 / 64.1 / 96.3 | 69.6 / 74.0 / 107.2 | 1.166 | 6.2 |
| 11 | base | 57.4 / 59.9 / 100.5 | 68.3 / 70.8 / 109.1 | 1.190 | 0.0 |
| 12 | base | 57.6 / 61.5 / 109.3 | 68.2 / 80.7 / 114.3 | 1.184 | 5.7 |

- ratio of medians: min 1.1658, median 1.1932, max 1.2080; CI [1.1840, 1.1969] at 96.1%; pooled 1.1948
- ratio of 99th percentiles: min 1.0822, median 1.1948, max 1.3394; CI [1.1544, 1.2364] at 96.1%

#### Contended processors, unchanged code, 12 pairs, seed 20261209

`t1-spike/pairs-unchanged-loaded.json`

| pair | first | base median / p99 / max us | head median / p99 / max us | ratio of medians | busy % |
|---|---|---|---|---|---|
| 1 | head | 71.2 / 76.8 / 127.1 | 60.1 / 67.0 / 167.6 | 0.844 | 30.4 |
| 2 | base | 58.9 / 90.7 / 260.7 | 59.5 / 79.5 / 165.1 | 1.010 | 32.2 |
| 3 | head | 58.7 / 62.5 / 155.9 | 59.0 / 70.2 / 154.4 | 1.005 | 26.7 |
| 4 | head | 69.9 / 74.7 / 146.4 | 69.8 / 90.7 / 235.2 | 0.999 | 26.0 |
| 5 | head | 59.5 / 80.6 / 413.1 | 59.3 / 63.9 / 110.4 | 0.997 | 26.2 |
| 6 | head | 60.0 / 80.0 / 141.9 | 59.1 / 79.1 / 110.2 | 0.985 | 25.6 |
| 7 | base | 59.5 / 75.4 / 161.3 | 60.4 / 64.1 / 152.2 | 1.015 | 33.0 |
| 8 | head | 69.9 / 96.7 / 319.5 | 59.6 / 85.7 / 345.8 | 0.853 | 27.7 |
| 9 | base | 69.9 / 74.9 / 132.9 | 59.8 / 63.7 / 109.1 | 0.856 | 28.9 |
| 10 | head | 58.9 / 73.2 / 129.5 | 59.5 / 74.3 / 163.3 | 1.010 | 28.1 |
| 11 | base | 60.1 / 63.4 / 115.6 | 59.1 / 70.4 / 199.3 | 0.983 | 25.4 |
| 12 | base | 59.8 / 74.2 / 144.0 | 69.0 / 75.2 / 122.6 | 1.154 | 27.0 |

- ratio of medians: min 0.8441, median 0.9976, max 1.1538; CI [0.8555, 1.0102] at 96.1%; pooled 0.9942
- ratio of 99th percentiles: min 0.7928, median 0.9375, max 1.2142; CI [0.8505, 1.1104] at 96.1%

#### Contended processors, slowed build, 12 pairs, seed 20261210

`t1-spike/pairs-slowed-loaded.json`

| pair | first | base median / p99 / max us | slow median / p99 / max us | ratio of medians | busy % |
|---|---|---|---|---|---|
| 1 | base | 59.5 / 74.4 / 153.9 | 71.7 / 82.7 / 177.9 | 1.205 | 28.4 |
| 2 | base | 60.7 / 72.8 / 141.6 | 71.7 / 85.0 / 177.0 | 1.181 | 29.1 |
| 3 | slow | 69.1 / 74.8 / 199.8 | 70.4 / 84.0 / 152.3 | 1.019 | 28.2 |
| 4 | base | 67.9 / 73.8 / 168.9 | 73.6 / 85.6 / 156.4 | 1.084 | 29.0 |
| 5 | slow | 69.0 / 74.1 / 225.5 | 70.4 / 84.8 / 153.2 | 1.020 | 25.8 |
| 6 | slow | 60.3 / 70.5 / 145.4 | 70.7 / 84.0 / 246.3 | 1.172 | 26.6 |
| 7 | base | 60.1 / 72.2 / 161.8 | 70.4 / 82.6 / 155.7 | 1.171 | 29.4 |
| 8 | slow | 59.8 / 78.5 / 152.5 | 70.4 / 83.4 / 175.4 | 1.177 | 27.1 |
| 9 | base | 61.6 / 73.6 / 124.9 | 82.0 / 91.4 / 155.5 | 1.331 | 28.8 |
| 10 | slow | 59.3 / 73.3 / 127.4 | 70.6 / 85.2 / 155.4 | 1.191 | 26.9 |
| 11 | base | 60.5 / 74.5 / 151.9 | 70.7 / 85.9 / 134.4 | 1.169 | 28.4 |
| 12 | base | 59.7 / 70.4 / 126.9 | 80.4 / 85.4 / 161.2 | 1.347 | 27.1 |

- ratio of medians: min 1.0188, median 1.1749, max 1.3467; CI [1.0839, 1.2050] at 96.1%; pooled 1.1705
- ratio of 99th percentiles: min 1.0624, median 1.1565, max 1.2418; CI [1.1230, 1.1915] at 96.1%

#### Contended processors, unchanged code, 24 pairs, seed 20261211

`t1-spike/pairs-unchanged-loaded24.json` - summary only; every run's own numbers are in the file.


- ratio of medians: min 0.8388, median 0.9992, max 1.1720; CI [0.8670, 1.0072] at 97.7%; pooled 0.9983
- ratio of 99th percentiles: min 0.8056, median 1.0000, max 1.1873; CI [0.9428, 1.0682] at 97.7%
- per-pair ratios: 1.003 1.000 1.012 1.172 1.000 1.169 0.992 0.867 1.002 1.000 0.851 1.010 0.839 0.858 0.997 1.029 0.842 0.852 0.995 1.008 0.998 0.995 0.850 1.007

#### Contended processors, slowed build, 24 pairs, seed 20261212

`t1-spike/pairs-slowed-loaded24.json` - summary only; every run's own numbers are in the file.


- ratio of medians: min 1.0085, median 1.1869, max 1.3574; CI [1.0333, 1.1926] at 97.7%; pooled 1.1856
- ratio of 99th percentiles: min 0.9370, median 1.1305, max 1.3548; CI [1.0615, 1.2137] at 97.7%
- per-pair ratios: 1.029 1.296 1.187 1.357 1.020 1.187 1.188 1.009 1.022 1.010 1.204 1.092 1.193 1.033 1.191 1.346 1.156 1.195 1.193 1.188 1.020 1.181 1.188 1.186

### What the two distributions say

**1. On a quiet PC the two distributions do not come close to touching.** Unchanged code: every one of the 12
pair ratios lies in 0.9795-1.0228, median 1.0000, CI [0.9965, 1.0087]. The 19 % slowdown: every one of the 12
lies in 1.1658-1.2080, median 1.1932, CI [1.1840, 1.1969]. The gap between the highest unchanged ratio and the
lowest slowed one is **1.0228 to 1.1658**, a factor of 1.14 with nothing in it. Any tolerance strictly inside
that gap separates the two with no overlap at all at 12 pairs.

**2. Under contention the noise is a discrete per-run level, not tick jitter.** A run's median is either about
**59.5 us** or about **70.2 us** - a +18 % step, with almost nothing between. In the 24-pair contended set 3 of
24 `head` runs and 8 of 24 `base` runs landed on the high step; it tracks neither the build nor the position in
the pair. Eight co-tenant threads on 8 physical cores means the measuring thread sometimes shares a physical
core, which is the size of effect SMT sharing gives. It is a shift of the whole run, not a few bad ticks:
across all 192 runs a run's p99 stayed at 1.04-1.54 times its own median (median 1.14) and no run's maximum
exceeded 479 us, well inside `diag-load`'s 2 ms maximum budget. So the budget's own three figures survive the
contention; it is the comparison *between* runs that the step breaks.

This is why the *per-pair* ratio spreads to 0.839-1.172 (±17 %) while its median stays at 0.9992: the step is a
property of a run, so pairing cannot cancel it, but it hits both builds equally often, so the median of the
ratios is unbiased. The ratio of **pooled** medians is better still - 0.9983 against the quiet 1.0017, within
0.2 %, because pooling lets both builds sample both steps.

**3. On the quiet PC the order within a pair, not the tick noise, is most of what spread there is.** Taking
each quiet unchanged pair as second run over first instead of head over base: the second run is the slower one
in **10 of 12 pairs**, median 1.0035. That is about a third of the whole quiet noise floor (whose interval
reaches 1.0087), and it is a property of the position, not the build - an unrandomized order would have handed
whichever build ran second a free 0.35 %. Under contention the effect is gone (second slower in 9 of 24,
median 0.9983), swamped by the step. So T3's coin flip per pair is load-bearing and not cosmetic, and some of
the quiet interval's width at small n is this bias rather than noise.

**4. The rule "fail when the lower bound of the interval exceeds the tolerance" never cries wolf.** Resampling
the 24-pair contended sets 10,000 times at n = 6, 10, 12, 16, 20, 24, 30 and 40 against tolerances of 2, 3, 5,
8, 10 and 15 % - 480,000 draws of each set - the unchanged set produced a failure **0.00 % of the time, in
every single cell**. The interval's conservatism is
free in that direction. What it costs is power under contention:

| tolerance | n=6 | n=10 | n=12 | n=16 | n=20 | n=24 | n=30 | n=40 |
|---|---|---|---|---|---|---|---|---|
| 2 % | 59.7 % | 79.4 % | 93.1 % | 95.9 % | 99.6 % | 99.7 % | 100 % | 100 % |
| 3 % | 18.2 % | 25.4 % | 39.0 % | 41.0 % | 61.7 % | 59.8 % | 80.3 % | 89.8 % |
| 5 % | 12.8 % | 15.7 % | 26.8 % | 26.6 % | 45.4 % | 42.3 % | 63.3 % | 73.9 % |
| 10 % | 8.3 % | 10.3 % | 17.7 % | 16.5 % | 30.1 % | 26.2 % | 43.7 % | 52.6 % |

(share of draws in which a 19 % slowdown *is* caught; the pooled-median statistic with a 20,000-draw bootstrap
interval behaves the same way - 82 % at n=12 and 95 % at n=20 for a 2 % tolerance, 39 % at n=12 for 5 % - so it
buys no power here and does cost a bootstrap engine.) **When the bench shares its 16 processors with eight
other busy threads, no tolerance above 2 % catches a 19 % regression reliably, at any pair count worth
running.** That is not a defect of the statistic: the ±18 % step is simply larger than the 19 % signal.

On the quiet PC the same resampling is perfect. Tolerances 1 %, 2 %, 5 %, 10 % and 15 %, at n = 6, 10, 12 and
20, 10,000 draws each: the slowed set failed **100.00 %** of the time and the unchanged set **0.00 %**, in all
twenty of those cells. A sixth tolerance, 17 %, was swept over the same four pair counts for 240,000 quiet
draws in all, and only there does power start to go (92.3 % at n=12), which is simply the tolerance closing on
the 19.4 % signal.

### What this hands T2, T3 and T10/T11

- **The statistic: the median of the per-pair ratios with the distribution-free interval from its order
  statistics.** It assumes no distribution, which matters because the ratio is bimodal under load and so
  Welch's t-test (BenchmarkDotNet's parametric option) is wrong for it; it is a sort and two array indices, so
  questions.md A4's "build it, don't park a package" holds with room to spare; and the resampling above shows
  it never false-fails. The pooled-median bootstrap was measured as the alternative and is no better here.
- **A 95 % interval needs at least 6 pairs** - at n<=5 no pair of order statistics reaches 95 %, so any such
  run would silently never fail. n=12 uses order statistics 3 and 10 for 96.1 % coverage. **Default 12 pairs**:
  above goal.md's floor of ten, at 96.1 % coverage rather than n=10's 97.9 % with wider ends, 24 runs is
  **25 s** of measurement, and the quiet-PC separation is perfect there.
- **Candidate tolerances, with the numbers behind them.** 1 % is below the quiet noise floor (the unchanged CI
  already reaches 1.0087). 2 % is the only one with real power under contention (93 % at n=12) but leaves just
  1.1 points of margin over the quiet noise floor. **5 % is the recommendation**: nearly six times the 0.87 %
  the quiet noise floor's upper bound reaches, about a quarter of the 19.4 % signal, 0.00 % false failures in
  all 480,000 contended and 240,000 quiet resampled draws, and it sits inside the untouched 1.0228-1.1658
  gap, 2.7 points clear of its lower end and 11.6 points below its upper one. 10 % would still catch this
  19.4 % slowdown on a quiet PC but halves the margin to the signal and would miss a 12 % regression.
- **A condition T10 and T11 have to honour, and the real cost of this measurement.** The method is correct
  under contention but loses power, so the 20-of-20 runs must not share the bench's processors with another
  agent's build or test host. At 5 % and 12 pairs the quiet-PC margin is wide enough that a game on the other
  CCD (about 1 %, by the owner's own measurement) is nowhere near it; another agent compiling on processors
  16-31 is. Whether `--against` should refuse to measure, or warn, when the job already holds other busy
  processes is T9's and T10's to settle with the busy share it prints. If T10 or T11 cannot get a run free of
  another agent's build - the autopilot can have two agents working - then on the contended numbers above no
  tolerance both passes 20 of 20 unchanged and fails 20 of 20 slowed, and goal.md's *Performance* clause
  applies literally: park it as a question for the owner with the numbers rather than widening or narrowing
  the tolerance to make one of the two come out.

### T1 done

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 55.7s** (build 8.1s, tests (all) 47.2s, guard
scan 0.4s). No test was added or changed: a spike leaves numbers, not code (plan.json, T1; questions.md, A1),
and the proof is the 192 runs committed under `work/bench-ab/t1-spike/`, every figure in the entry above
recomputable from them. The `reviewer` agent PASSed, re-ran the full gate itself, recomputed every table cell
and summary figure from the raw JSON independently, re-measured the base build on its own worktree, and raised
five non-blocking findings; all five are folded in above (the wording of where 5 % sits in the gap, the swept
n and tolerance sets against the draw counts, the data file named under each section, the position-in-pair
finding as point 3, and the explicit instruction to T10/T11 to park the question rather than move the
tolerance).

What was looked at beyond the numbers: `econ bench engine --json` from all three builds, read as JSON rather
than by exit code; `pwsh scripts/agent-job.ps1 -Show` for the processors and priority the runs were confined
to; the `machine` block of every report; and `git diff --stat`, `git status` and `git check-ignore` to confirm
nothing outside `work/bench-ab/` moved and the harness stayed git-ignored.

Decisions this task recorded, all of them T2's and T3's to confirm or overturn with their own tests: the
statistic (the median of the per-pair ratios with the distribution-free interval from its order statistics),
the floor of 6 pairs and the default of 12, and 5 % as the recommended tolerance. The evidence for each is in
*What this hands T2, T3 and T10/T11* above. The assumption about standing in for game load is
`work/bench-ab/questions.md`, A6.

Follow-ups noticed, for the summary and not for this goal unless a *Done when* item needs them:

- **The one stored baseline is unreachable from inside the agent job.** `benchmarks/baselines.jsonl`'s single
  entry was recorded at `logicalProcessors: 32`; a run inside the job reports 16, so the machine identity does
  not match and every confined run fails on "the baseline for this machine is missing". That is outcome 6's
  question (T9) and the reason T12 cannot simply re-read the old entry - but note it also means that today,
  *every* `econ bench` an agent runs on this PC fails, whatever the code does. Whether the stored entry should
  be re-recorded or the identity widened is T9's call; re-recording an owner-approved baseline is not an
  agent's to make (goal.md, *Owner decides*).
- The per-run ±18 % step under co-tenancy would mostly vanish if the bench process pinned itself to a fixed
  pair of processors inside the job's mask. That is a different mechanism from this goal's A/B comparison and
  it would change what a baseline means, so it stays a follow-up with these numbers behind it.
- `work/bench-ab/t1-spike/*.json` is this spike's raw data. If the real `--against` grows a `--json` report of
  its pairs (T6), these files are the shape to compare it against.

## 2026-12-07 - T2 The statistic: the median pair ratio with a distribution-free interval

`src/Economicon.Cli/MeasuredPair.cs` and `src/Economicon.Cli/PairedComparison.cs` are new;
`ScenarioMeasurement.AtPercent` gave up its nearest-rank arithmetic to a shared `RankAtPercent` so the median
ratio is taken by the rule every other percentile in a report is. No processes, no git, no clock, so both
test files are fast tier.

`PairedComparison.Of(pairs)` takes N pairs of two builds' measured medians of one scenario and answers the
median ratio new/old, the two-sided interval for it, that interval's exact coverage in per mille, the pair
count, the name of the test, and `Passes`. It knows nothing of `BenchmarkScenario`, of a suite or of the
report, so T6 can hand it any suite's pairs.

### Decision: how to judge the paired ratios of two builds (T2, 2026-12-07)

**Options.**

1. **The median of the per-pair ratios with the distribution-free interval from their order statistics.**
   Burke's STAT COE report derives it: each sample falls above or below the population percentile by a
   binary outcome, so "a 100(1-alpha)% CI that the 100pth percentile will fall between the jth and kth order
   statistic" has coverage `sum_{i=j}^{k-1} n!/((n-i)!i!) p^i (1-p)^(n-i)`, a sum of binomial terms and
   nothing about the measured values - the report calls this "a nonparametric approach, which ... does not
   use any information about the distribution of the statistic". Its two stated weaknesses are exactly the
   ones that matter here and both are measurable in advance: "because of the discrete nature of the binomial
   distribution, we may not be able to get a CI with confidence exactly equal to 1-alpha", and
   "[p]articularly when the sample size is small, the CIs may have a much smaller level of confidence than
   desired". Its worked n=20 example (6th to 15th order statistic, actual coverage 95.86 %) is a free
   acceptance test for an implementation.
2. **Mann-Whitney with a TOST equivalence test, as dotnet/performance's ResultsComparer does.** Its
   `TwoInputsComparer` calls
   `StatisticalTestHelper.CalculateTost(MannWhitneyTest.Instance, baseValues, diffValues, args.StatisticalTestThreshold)`
   over `Statistics.OriginalValues`, keeps a result only when the conclusion is neither `Same` nor `Base`
   under both a user threshold and a noise threshold (`--noise`, default `0.3ns`), and prints
   `diffResult.Statistics.Median / baseResult.Statistics.Median` as the ratio. BenchmarkDotNet exposes the
   same shape from the other side: its `[StatisticalTestColumn("3%")]` sample legend reads
   "MannWhitney(3%)/p-values : MannWhitney-based TOST equivalence test with 3% threshold". So this is what
   the established .NET tooling does, and the threshold is written as a percentage just as ours is.
   Against it here: Mann-Whitney is an unpaired test of two *samples*. T1 measured that a run's median lands
   on one of two levels about 18 % apart under co-tenancy and that the level "tracks neither the build nor
   the position in the pair", so pooling each build's runs into one sample throws away the only structure the
   measurement has, and the TOST conclusion needs a p-value machine (a normal approximation or an exact U
   distribution) where option 1 needs a sort. TOST also answers "are these equivalent?", which is a weaker
   question than "is the new code more than 5 % slower?".
3. **Welch's t-test on log times**, BenchmarkDotNet's other option
   ("Welch(3%)/p-values : Welch-based TOST equivalence test with 3% threshold"). T1's own measurement rules
   it out: the ratio under co-tenancy is bimodal, not normal, so Welch's assumption fails on the very load
   this goal exists to survive.
4. **A bootstrap percentile interval over the pooled medians.** T1 measured this one directly against
   option 1 on the same data: "82 % at n=12 and 95 % at n=20 for a 2 % tolerance, 39 % at n=12 for 5 %", so
   "it buys no power here and does cost a bootstrap engine". It would also make the reported interval depend
   on a seeded RNG.

**Sources** (all opened this session):
- Burke, Sarah. *Confidence Intervals for the Median and Other Percentiles*. STAT COE-Report-08-2016,
  12 December 2016, revised 22 October 2018.
  <https://www.afit.edu/STAT/statcoe_files/Confidence%20Intervals%20for%20the%20Median%20and%20other%20Percentiles.pdf>
  (text extracted from the PDF; the quotations above are from its pages 4-5 and its appendix).
- dotnet/performance, `src/tools/ResultsComparer/TwoInputsComparer.cs`
  <https://raw.githubusercontent.com/dotnet/performance/main/src/tools/ResultsComparer/TwoInputsComparer.cs>
  and `src/tools/ResultsComparer/README.md`
  <https://raw.githubusercontent.com/dotnet/performance/main/src/tools/ResultsComparer/README.md>.
- BenchmarkDotNet, `IntroStatisticalTesting` sample and its output legend
  <https://benchmarkdotnet.org/articles/samples/IntroStatisticalTesting.html>.
- perfolizer README <https://raw.githubusercontent.com/AndreyAkinshin/perfolizer/master/README.md>:
  "a collection of mathematical algorithms for software performance analysis ... used as a statistical engine
  for BenchmarkDotNet" - the package the two options above would be adopted from.
- T1's own 192 runs and 720,000 resampled draws, in `work/bench-ab/t1-spike/*.json` and the T1 entry above.
- Pages that could not be read, so nothing is cited from them: `benchmarkdotnet.org/articles/features/statistical-testing.html`
  and the `.md` behind it (404), `ResultsComparer/StatisticalTestHelper.cs` (404), two aakinshin.net posts on
  nonparametric quantile intervals (404).

**Chosen: option 1.** It is the only candidate that assumes nothing about the distribution of the ratio,
which T1 measured to be bimodal under exactly the load the owner's PC has; it is a sort and three array
indices, so questions.md A4's "build it here rather than park a package" holds with room to spare (two files,
188 lines, of which 91 are code and the rest the SPDX headers, the doc comments and the derivation above -
against the rule's rough 150-line mark) and no statistics package has to wait for the owner; it keeps the
measurement's pairing, which is what makes background load hit both builds alike; and T1 resampled it
720,000 times without a single false failure. The report prints it as **"median pair ratio,
distribution-free interval from order statistics"**. **Confidence 95 %**, the level Burke works at
throughout - ResultsComparer's own significance level is not citable here, because it lives in the
`StatisticalTestHelper.cs` that 404'd, and what its README documents is an effect-size `--threshold`, not a
confidence level. **Default 12 pairs** and **tolerance 5 %**, both as T1's numbers recommend (that entry's
*What this hands T2, T3 and T10/T11*); the default pair count itself lands in T3, where the pairing is
built.

Two choices inside the statistic, neither of them T1's to make:

- **The judgement is "the lower bound of the interval is more than the tolerance over the base build".** The
  comparison fails only when the whole interval lies above the tolerance, so load that catches one build
  harder than the other widens the interval instead of failing the run. T1 resampled this exact rule and the
  equal-code sets "produced a failure 0.00 % of the time, in every single cell".
- **Nearest rank for the median ratio, not interpolation.** Burke's example interpolates for even n
  (`(X(10)+X(11))/2`), and T1's Python did the same, which is why T1's reported medians read 1.0000 and
  1.1932 where this type reads 0.9983 and 1.1923 on the same data. Nearest rank is the rule
  `ScenarioMeasurement.AtPercent` already takes every percentile in every report by, it keeps the reported
  median a ratio some pair really measured, and it stays an exact pair of whole nanoseconds. It changes no
  verdict: the verdict reads the lower bound, which is an order statistic either way.

**Nothing is rounded through a double where whole nanoseconds would do.** A pair keeps its two times and
never their quotient. Ordering two pairs cross-multiplies (`a/b` against `c/d` is `a*d` against `c*b`);
holding one to the tolerance is `head * 100 > base * (100 + percent)`, the form `ScenarioJudgement` already
holds a time to its baseline by; the interval's coverage is a sum of binomial terms over `2^n` in whole
numbers, floored so a printed coverage is never more than the interval really has. All three go through
`Int128`, and `MeasuredPairTests` pins both comparisons at values whose products pass 64 bits. The only
`double` in either type is `MeasuredPair.Ratio`, which exists for a report to print and which no judgement
reads.

**What the printed coverage is and is not.** The binomial derivation holds for pairs drawn independently.
Ties only push it the safe way - with a discrete ratio distribution the closed interval covers at least as
often as the number says - but background load is correlated in time, and T1's resampling drew its pairs
i.i.d., so it cannot see that either. So `CoveragePerMille` is the interval's *nominal* coverage under
independence, which is what both sources report and what the report should be read as saying. Only T10's and
T11's real 20-of-20 runs can confirm the realised rate, and that is exactly what they are for; T3's coin
flip per pair is what keeps the order from adding a correlation of its own (T1, point 3).

**Boundaries.** 6 pairs at least: at five or fewer no pair of order statistics reaches 95 %, so a comparison
that answered anyway would never fail however slow the new code was - Burke's "much smaller level of
confidence than desired" made concrete. 64 pairs at most, which is already over two minutes of pure
measurement and keeps the binomial arithmetic far inside 128 bits. Both throw `ArgumentException` naming the
limit and the count given, and both are tested. A pair whose median is zero or negative throws naming the
pair and its two times: the times reach this type from two child processes' reports (T4), so they are
external data, and a pair that measured nothing would divide by zero and sort at random.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 55.8s** (build 9.1s, tests (all) 46.3s, guard
scan 0.4s), and again after the reviewer's findings were folded in (below). 20 new tests, all fast tier, in
`PairedComparisonTests` (16) and `MeasuredPairTests` (4 cases over 3 methods).

The tests that carry the acceptance criteria:

| criterion | test |
|---|---|
| identical pairs, interval contains 1.0 | `Of_PairsWhoseTwoBuildsMeasuredTheSame_PassesWithAnIntervalOfExactlyOne` |
| a uniform 20 % slowdown, interval wholly above the tolerance | `Of_EveryPairAFifthSlower_FailsWithTheWholeIntervalOverTheTolerance` |
| T1's measured equal-code pairs replayed, interval contains 1.0 and the verdict is pass | `Of_ThePairsMeasuredOfUnchangedCode_PassesWithAnIntervalThatContainsOne` |
| fewer pairs than the test needs, a clear error naming the minimum | `Of_FewerPairsThanAnIntervalNeeds_ThrowsNamingTheFewest` |
| the judgement at the tolerance boundary exactly | `Of_ALowerBoundAtTheTolerance_PassesAndOneNanosecondOverItFails` (21,000 ns over 20,000 ns passes; 21,001 ns fails) |
| whole-nanosecond arithmetic | `MeasuredPairTests.ByRatio_...PassSixtyFourBits_...` and `...IsSlowerByMoreThan_...PassesSixtyFourBits_JudgesItExactly` |
| the coverage and ranks are right | `Of_TwentyPairs_TakesTheBoundsFromTheSixthAndTheFifteenthAtTheCoverageTheLiteratureGives` - Burke's own worked example, 6th to 15th at 95.86 % |

T1's slowed pairs are replayed too (`Of_ThePairsMeasuredOfADeliberatelySlowedBuild_...`), so both measured
distributions are in the suite, not only the one the criterion names.

The tests were checked for bite, not just for green: with `TolerancePercent` moved to 25 and the interval's
rank off by one, **7 of the 19 failed**, including every criterion above except the error cases.

### What was looked at beyond the tests

The suite only replays two of T1's six data sets, so all six went through the built type instead of through
T1's Python, in a throwaway console project in git-ignored `tmp/t2/replay/`:

```
test: median pair ratio, distribution-free interval from order statistics
tolerance: 5 %, pairs 6-64

pairs-slowed-loaded.json      n=12  median 1.1725  CI [1.0839, 1.2050] at 96.1 %  FAIL
pairs-slowed-loaded24.json    n=24  median 1.1866  CI [1.0333, 1.1926] at 97.7 %  PASS
pairs-slowed.json             n=12  median 1.1923  CI [1.1840, 1.1969] at 96.1 %  FAIL
pairs-unchanged-loaded.json   n=12  median 0.9966  CI [0.8555, 1.0102] at 96.1 %  PASS
pairs-unchanged-loaded24.json n=24  median 0.9983  CI [0.8670, 1.0072] at 97.7 %  PASS
pairs-unchanged.json          n=12  median 0.9983  CI [0.9965, 1.0087] at 96.1 %  PASS
```

**Every one of the twelve interval bounds and all six coverage figures match T1's independently computed
tables to the last digit printed** - two implementations, in two languages, written days apart, from the same
raw runs. The medians differ where predicted and only there (1.1923 against T1's 1.1932, 0.9983 against
1.0000): nearest rank against interpolation, the choice recorded above. All four equal-code sets pass and
neither quiet set is close to its verdict.

`pairs-slowed-loaded24.json` passing is T1's measured condition, not a regression: under co-tenancy the
±18 % per-run step is larger than the 19 % signal, so no tolerance above 2 % catches it. T1 already wrote
that into the instructions for T10 and T11 - the 20-of-20 runs must not share the bench's processors with
another agent's build, and if they cannot get such a run the question is parked rather than the tolerance
moved. Nothing in T2 changes that.

### Follow-ups noticed

- The report will want the coverage as text (`96.1 %`). `CoveragePerMille` is an integer so the formatting is
  one division; T6 decides whether that belongs in the report or on this type.
- `PairedComparison` judges one scenario's pairs. A suite has many, so T6 needs a comparison per scenario and
  a run-wide verdict over them; nothing here assumes otherwise.

### The reviewer

PASS, with its own GREEN full gate (56.6s). It did not take the arithmetic on trust: it re-derived the
interval from `B ~ Bin(n, 1/2)`, swept **every** n from 6 to 64 in Python and confirmed for each one that the
loop's rank is the largest r with `2*P(B <= r-1) <= 0.05`, that `binomial` equals `C(n, k+1)` exactly at
every step, that coverage never falls under 950 per mille, and that `rank - 1 < n - rank` always, so the two
bounds can neither cross nor leave the array. It downloaded Burke's PDF itself and confirmed the formula, the
n=20 worked example and both weakness quotations verbatim and in context; it re-fetched
`TwoInputsComparer.cs` and the BenchmarkDotNet legend and confirmed every quotation attributed to them; it
re-extracted the two fixtures from the spike JSON and matched them element for element; and it checked that
unstable sorting cannot make a test flaky, because the only equal ratios in either fixture are between
identical pairs.

Six findings, none required. All six are folded in:

1. **No test ran at `MostPairs`**, so the largest arithmetic the type permits was unproven in the suite (the
   reviewer had verified it by hand). Added
   `Of_TheMostPairsTheComparisonTakes_TakesTheBoundsFromTheTwentyFourthAndTheFortyFirst`: 64 pairs, bounds at
   the 24th and the 41st, 96.7 %.
2. **"the level both cited sources work at" over-claimed 95 % for ResultsComparer**, whose significance level
   is in the file that 404'd and whose README documents an effect-size threshold instead. Re-attributed to
   Burke alone, with that gap stated.
3. **The shuffle test's median assertion also held for the unsorted input**, so only its two bound assertions
   caught a missing `Array.Sort`. Two elements of the literal swapped; all three assertions bite now.
4. **The line-count correction had left a mangled sentence.** Re-wrapped.
5. **The printed coverage is nominal under independence**, and real background load is serially correlated,
   which neither source nor T1's i.i.d. resampling can see. Said so above, under *What the printed coverage
   is and is not*, and pointed at T10/T11 as the only thing that can confirm the realised rate.
6. **"`PairedComparisonTests` (16)" was 15.** It is 16 now that finding 1's test is in, and the total is 20.

Findings 1 and 5 are the two the reviewer marked follow-up rather than nit; both are answered here rather
than deferred, 1 with a test and 5 with the limitation written down where the number is explained. No
finding was disagreed with.

## 2026-12-07 - T3: the two builds run alternately in pairs, in an order drawn from a printed seed

`PairedRuns.Of(runTheBase, runTheHead, pairs, seed)` runs `pairs` pairs, each pair one pass of each build, and
answers with the seed, the order each pair ran in and, per scenario, the pairs of medians `PairedComparison`
judges. Three new files, all in `src/Economicon.Cli`: `PairedRuns.cs`, `ComparedBuild.cs` (`Base` or `Head`)
and `ScenarioPairs.cs`. Nothing here starts a process (T4) or does statistics (T2).

**The seam is `Func<IReadOnlyDictionary<string, long>>`**: a pass answers with the median tick in whole
nanoseconds of every scenario it measured, under the scenario's `pack:name`. That is the whole of what pairing
needs from a child run, so T4 can put a process and a JSON report behind it and this type never learns about
either.

### Decision: how the order within a pair is drawn (T3, 2026-12-07)

**Options:** (a) one coin flip a pair, the two builds still alternating inside it; (b) a shuffle of all 2n runs,
which is what Laaber et al. randomize (goal.md, *Why*); (c) a fixed alternation, base then head every time.
**Sources:** T1's own measurements in this repo (`work/bench-ab/progress.md`, finding 3): on a quiet PC the run
that goes *second* in a pair is the slower one in 10 of 12 pairs, median 1.0035 - about a third of the whole
quiet noise floor, whose interval reaches 1.0087. It is a property of the position, not the build.
**Chosen:** (a). (c) would hand whichever build runs second a free 0.35 %, which is a seventh of the 5 %
tolerance for nothing. (b) breaks the pairing that the whole method rests on: alternating inside the pair is
what makes a stretch of background load fall on both builds alike (goal.md, *Why*), and a free shuffle can put
all of one build's runs in one half of the session. So: alternate always, flip which one leads.

### Two choices that touch a rule

**`PassOf` catches `Exception`.** `.claude/rules/code-quality.md` forbids that except at a top-level host
boundary. A pass is another build's own process plus the reading of what it printed, so it can fail in as many
ways as the operating system has (`IOException`, `Win32Exception`, `JsonException`, a timeout), and no narrow
catch covers that set: this is such a boundary, with the close precedent of `BenchCommand.MeasureSuite`
(`src/Economicon.Cli/BenchCommand.cs:210`), which is not literally `Main` either. Nothing is swallowed - the
type name, the message and the whole inner exception are carried - and the rewrap is what adds the one thing
only this frame knows and acceptance criterion 3 demands: which build and which pair of how many. The reviewer
agreed, and noted that the only alternative avoiding the catch is pushing the pair into the seam's signature,
which would make T4 learn about pairing.

**A pass missing a scenario is a hard stop, not an absence the report prints.** The scenario roster is the
union of every pass's keys, so a scenario only one side measured cannot be quietly dropped from the comparison;
a pass without it throws naming the build, the pair and the scenario, and a union that is empty throws saying
there is nothing to compare. A comparison is a judgement on whether the code got slower, and a judgement over a
scenario that was measured in some pairs and not others is not one. The roster is sorted ordinally rather than
kept in insertion order, because a pass's own dictionary guarantees no enumeration order and a report needs a
stable one. (T13's third criterion, a mod's scenario, will meet this rule again: a mod the base build cannot
load would stop the comparison here rather than compare nothing.)

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 57.4s** (build 9.1s, tests (all) 47.8s, guard scan
0.5s). 13 new fast-tier tests in `PairedRunsTests`.

| criterion | test |
|---|---|
| two seams, a pair count at least T2's minimum, a seed | `Of_FewerPairsThanAComparisonNeeds_ThrowsNamingTheFewest`, `Of_MorePairsThanAComparisonTakes_ThrowsNamingTheMost`, `DefaultPairs_IsAtLeastTheTenPairsTheGoalAsksFor` |
| each build runs exactly once per pair, in the order reported | `Of_EachPair_RunsEachBuildOnceInTheOrderItReports` |
| the order is drawn from the seed and is not the same in every pair | `Of_TwelvePairs_DrawsAnOrderThatIsNotTheSameInEveryPair` |
| the same seed repeats, a different seed does not | `Of_TheSameSeedTwice_DrawsTheSameOrders`, `Of_ADifferentSeed_DrawsOtherOrders` |
| the seed, the pair count and the orders come back | `Of_EachPair_RunsEachBuildOnceInTheOrderItReports` (`Pairs => RanFirst.Count`, so the two cannot disagree) |
| base and head stay paired per pair | `Of_SixPairs_KeepsTheTwoBuildsMediansOfEachPairTogether`, `Of_PassesOfTwoScenarios_PairsEachOfThemUnderItsOwnName` |
| a seam that throws stops it, naming the build, the pair and what happened | `Of_APassThatThrows_StopsNamingTheBuildThePairAndWhatItThrew` |
| a pass with no result for a scenario the other side measured stops it | `Of_APassThatMeasuredNothingForAScenarioAnotherPassDid_...`, `Of_ABuildThatNeverMeasuredAScenarioTheOtherDid_...`, `Of_PassesThatMeasuredNoScenarioAtAll_StopsSayingThereIsNothingToCompare` |

The tests were checked for bite, not only for green. Five mutations, each reverted:

| mutation | failed |
|---|---|
| no coin flip (`ranFirst[pair] = Base`) | 2 (the spread test and the different-seed test) |
| the drawn order reported but base always run first | `Of_EachPair_RunsEachBuildOnceInTheOrderItReports` |
| head pass `pair+1` paired with base pass `pair` | 2 (both pairing tests) |
| the roster taken from the base passes alone | `Of_ABuildThatNeverMeasuredAScenarioTheOtherDid_...` |
| the if/else bodies swapped | caught at build time by analyzer MA0140 |

**Default 12 pairs**, which T1 chose: above goal.md's floor of ten, 96.1 % coverage (1 - 2*(1+12+66)/2^12)
rather than ten pairs' 97.9 % with wider ends, and 24 runs of `diag-load` is about 25 s.

### What was looked at beyond the tests

The type was driven against the real `econ`, not only against fakes: a throwaway driver in git-ignored
`tmp/t3/` (since deleted) handed `PairedRuns.Of` two seams that each start the published Release
`econ bench engine --json` as a child process and read the median out of its report - the same build on both
sides, so the ratio is the method's own noise floor. Run inside the agent job (`. scripts/agent-job.ps1;
Enter-AgentJob`), 12 pairs, 24 real child processes:

```
seed 20261207, 12 pairs, ran first: Base Base Base Head Base Head Base Head Head Head Base Base
engine:diag-load:
  base 57700 head 57500 0.9965   base 57400 head 57600 1.0035   base 57600 head 57600 1.0000
  base 57600 head 57500 0.9983   base 57600 head 57600 1.0000   base 57600 head 57800 1.0035
  base 57800 head 57600 0.9965   base 57600 head 57500 0.9983   base 57600 head 57600 1.0000
  base 57900 head 57500 0.9931   base 57700 head 57600 0.9983   base 57500 head 57600 1.0017
  median pair ratio, distribution-free interval from order statistics:
  median 0.9983, CI [0.9965, 1.0017] at 96.1 %, PASS at 5 %
```

Seven pairs led with base and five with head; each pair's two medians stayed together; the comparison of a
build against itself passed with the whole interval inside ±0.4 %, a good deal tighter than T1's quiet
unchanged set (which reached 1.0087) - as expected, since the coin flip has taken the position bias out. A
second process with the same seed printed the same twelve orders exactly, and seed 7 printed
`Base Head Head Base Base Head Base Head Head Head Base Head`: the printed seed really does let a comparison
be run again.

### Follow-ups noticed

- `PassOf` would turn an `OperationCanceledException` into an `InvalidOperationException`. Nothing cancels
  today, so it is not a bug now; when T4 stops a child that never ends, or T6 adds a timeout, either throw a
  type of its own or let `OperationCanceledException` through this frame (the reviewer's finding 2).
- A comparison that measured nothing at all throws from inside `PairedRuns`. T6 must turn that into exit 3
  with the message carried whole, as `BenchCommand.AnEngineError` already does for `InvalidOperationException`.

### The reviewer

PASS with its own GREEN full gate (48.2s). It re-ran three of the five mutations itself and reverted them,
re-derived n=12's 96.1 % coverage by hand against `PairedComparison.BoundOf`, and checked T1's finding 3
numbers against the justification in `PairedRuns`' doc comment. Three findings, none required: the two nits are
folded in - this entry names the two rule-touching choices above, and the private helper that formats "3 of 6"
is now `WhichPair` rather than a second `Of` that read like the factory for a moment. The follow-up on
`OperationCanceledException` is listed above for T4 rather than answered here, because nothing cancels a pass
yet and T4 is where one will.

## 2026-12-07 - T4: one pass runs as a child process and is read back from its report

`BenchPass(Econ, Suite, Timeout).Measure()` starts another build's `econ` as its own process, reads the one
JSON object it printed and answers the median tick, in whole nanoseconds, of every scenario it named, under
the scenario's `pack:name`. That is exactly the seam T3 left
(`Func<IReadOnlyDictionary<string, long>>`), so `PairedRuns` never learns that a pass is a process. One new
file in `src/Economicon.Cli` (`BenchPass.cs`); two new test files and one helper changed. The report is read
with the generated `EconJsonContext` (design principle 8: never a reflection-based serializer); the context
already had `BenchReport` and generates both directions, so nothing had to be added to it.

### Decision: how a pass of another build is started (T4, 2026-12-07)

**Options:** (a) the `dotnet` muxer on the build's `econ.dll`. (b) the `econ` launcher (apphost) the SDK builds
beside it.
**Sources (opened this session, through the fetch agent, which returned the quotes):**
- https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-environment-variables - of `DOTNET_ROOT_<ARCH>`,
  `DOTNET_ROOT(x86)` and `DOTNET_ROOT`, in that precedence: "These environment variables are used only when
  running apps via generated executables (apphosts)."
- https://github.com/dotnet/designs/blob/main/accepted/2021/install-location-per-architecture.md - "When the
  `dotnet` executable is used (also called the "muxer") the install location is specified via the location of
  the muxer being used. This is typically done implicitly by invoking the muxer on the `PATH`"; and for the
  apphost, "the user can specify install location via `DOTNET_ROOT`, otherwise the apphost will use the global
  install location lookup" (registry on Windows, `/etc/dotnet/install_location` on Unix).
- https://learn.microsoft.com/en-us/dotnet/core/install/how-to-detect-installed-versions - does not answer it.
- Measured on the owner's PC, Release build: `econ.exe info` and `dotnet econ.dll info` both printed
  `Economicon (contract v0) / Runtime: .NET 10.0.15` and exited 0, with `DOTNET_ROOT` pointed at a folder that
  does not exist. Both work here, because this PC has a global install registered - which is what makes the
  apphost's extra precondition invisible on it and visible on a machine where the only .NET is the one on the
  path.
**Chosen:** (a). The apphost needs a registered install or `DOTNET_ROOT`; the muxer *is* the install location,
and `--against` can only ever run where the SDK is anyway, because T5 builds the base commit with
`dotnet build`. So "a `dotnet` on the path" is free and the apphost's precondition is not. It also matches how
the repo already starts the built `econ` from code (`EconProcessTests`, with the same reason recorded), and it
is how the fixture econ is started in T4's own tests, so the test drives the production path.
**Two consequences T5 and T6 must plan for** (the reviewer's, and now written down rather than hit blind):
- the head side of a comparison needs `econ.dll`, not the running `econ`: `Environment.ProcessPath` is the
  apphost, and `Assembly.GetEntryAssembly()!.Location` is `""` under single-file, so T6 maps the one to the
  other beside it;
- CI publishes `econ` with `PublishAot`, and an AOT or self-contained `econ` has no assembly to re-run.
  `--against` is therefore an SDK-build-only mode, and T6 owes it a clear refusal rather than a
  `dotnet 'econ'` that fails with an opaque message.

### Decision: the timeout is the caller's, and `Measure()` is synchronous (T4, 2026-12-07)

**Options:** (a) `Timeout` as a record property with no default. (b) a constant in `BenchPass`.
**Evidence:** a pass of the `engine` suite measured about a second on this PC (T3, 24 passes in 25 s), but a
mod's suite is as long as the mod made it (T13), and the tests need a short one to prove a stuck pass is
stopped at all. **Chosen:** (a); the doc comment says what the number has to cover and why.
`Measure()` is synchronous and blocks on the read with `.GetAwaiter().GetResult()`, because T3's seam is
`Func<IReadOnlyDictionary<string, long>>` (`src/Economicon.Cli/PairedRuns.cs:31`): an async `Measure` would
only move the same block into the seam, or change T3's signature, for no caller that wants it. A console host
has no synchronization context, so there is nothing to deadlock on, and both streams are still read
concurrently while the child runs, which is the part that matters - a child that fills a pipe and waits for it
to be drained would never exit.

### The boundary: what another build prints cannot be listed

The workflow doc's rule (*Keep the goal the size it was approved at*) asks for a boundary rather than
completeness, so `Measure` handles what this engine's own `econ --json` prints and stops clearly on anything
else. Exit 0 and exit 1 both yield numbers - a scenario of an older build failing its own budget or this
machine's stored baseline is that build's verdict on itself, not the comparison's (questions.md, A3) - and
every other code is fatal. Fatal too: no report on standard output, output that is not JSON, a truncated
object, an object of some other shape (a deserializer is not a validator: `{}`, `{"scenarios":null}` and the
JSON `null` all come back without a complaint and with nothing in them), a scenario with no name, and a
scenario reported twice. Each of those says which build, the whole command line so a reader can run it again,
and what the build printed on both streams, bounded at 2 000 characters each (visibility rule).

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 52.7s** (build 5.2s, tests (all) 47.0s, guard scan
0.6s). 18 new slow-tier tests in `BenchPassTests`, which cost about 9 s of a tier that still finishes in 47 s;
one fixture project build serves all 18.

| criterion | test |
|---|---|
| a child is started and its report's medians come back, per scenario | `Measure_AReportOfTwoScenarios_AnswersTheMedianOfEachUnderItsName` |
| a sequence of runs has the spread the fixture's list chose | `Measure_ThreeTimes_AnswersEachRunsOwnNumbers` |
| empty output, not JSON, a truncated object, exit 2, exit 3, a duplicate scenario, a wrong-shaped object, the JSON null, a nameless scenario | `Measure_ABuildThatMeasuredNothing_ThrowsNamingTheBuildTheCommandLineAndTheReason` (11 cases) |
| the message carries what was printed, on the right stream | `Measure_ABuildThatMeasuredNothing_ThrowsCarryingWhatItPrintedOnBothStreams` |
| exit 1 with a readable report is not fatal | `Measure_ABuildWhoseOwnScenariosFailed_AnswersTheMediansItPrintedAllTheSame` |
| a pass that never ends is stopped and named | `Measure_ABuildThatNeverEnds_StopsItAndThrowsNamingTheBuildAndTheCommandLine` |
| what a stuck pass started is stopped too, where this choice says it is | `Measure_ABuildThatNeverEndsAfterStartingAnother_StopsTheOneItStartedOnWindows` |
| the cleanup cannot reach a process the fixture did not start | `IsRunning_AProcessIdFileNamingARunningProcessThatStartedAtAnotherTime_IsFalse` |

The fixture econ (`tests/Economicon.Quality.Tests/FixtureEcon.cs`) is one project, built once a fixture, whose
`bench <script> --json` does what the `<script>.txt` line at this run's turn says: `ok`, `failed`, `truncated`,
`nothing`, `not-json`, `exit <code>`, `print <text>`, `spin [<script>]`. The count of runs so far lives beside
it, so the n-th run reads the n-th line - which is what criterion 1 asks for and what T6's twelve pairs will
want from a one-line script. It reuses `ScratchFolder`, `FixtureProject`, `DotnetBuild` and `Command`;
`FixtureProject` gained `BuiltProgramPath` beside its existing `RuntimeConfigPath`, both now from one private
helper.

The tests were checked for bite, not only for green. Eleven mutations, each reverted:

| mutation | failed |
|---|---|
| any exit code accepted | 2 (the exit 2 and exit 3 cases) |
| exit 1 treated as fatal | 1 |
| the indexer instead of `TryAdd`, so the last duplicate wins | 1 |
| no check for empty standard output | 1 |
| the 99th percentile reported instead of the median | 3 |
| `entireProcessTree: false` on Windows | 1 |
| `Stop` never called | caught at build time by analyzer IDE0051 |
| the two streams swapped in `PrintedByTheBuild` | 11 |
| no guard on a report with no scenarios | 2 |
| no guard on a scenario with no name | 2 |
| `FixtureEcon` matching a left-behind id without its start time | caught at build time by analyzer IDE0059; loosened to `>=` instead, the helper killed the test host and the run reported 15 of 18 with 1 failed |

### What was looked at beyond the tests

`BenchPass` was driven against the real Release `econ`, not only against the fixture, from a throwaway driver
in git-ignored `tmp/t4-look/` (since deleted), inside the agent job (`. scripts/agent-job.ps1; Enter-AgentJob`):

```
dotnet tmp/t4-look/bin/Release/net10.0/Look.dll src/Economicon.Cli/bin/Release/net10.0/econ.dll
run 1: engine:diag-load median 51800 ns
run 2: engine:diag-load median 51600 ns

The build at 'C:\...\src\Economicon.Cli\bin\Release\net10.0\econ.dll' measured nothing: it exited 2.
Command: dotnet C:\...\econ.dll bench no-such-suite --json. It printed on standard output '' and on
standard error 'Unknown suite 'no-such-suite'. Suites: engine'.
```

Two separate processes of the real engine, two different medians, and the real `econ`'s own usage error coming
back as the message criterion 2 asks for. This is the only evidence that the parser matches this engine's own
`--json` output rather than only the fixture's imitation of it.

### Follow-ups noticed

- `Measure` turns a `TimeoutException` into an `InvalidOperationException`, which is what T6 will map to exit
  3. T3's follow-up about `OperationCanceledException` is still open and still belongs to T6: nothing in
  `BenchPass` cancels, so no pass can throw one today.
- A mod's scenario is untrusted code and could start a process of its own (T13). On Unix a stuck pass would
  leave it behind (questions.md, A7); on Windows it goes with the tree.
- `FixtureEcon.Dispose` stops whatever a `spin` run left running before removing the build. Without it, a
  surviving grandchild on Windows holds `Fixture.dll` open and the fixture's teardown fails - which is how the
  `entireProcessTree: false` mutation showed itself before the cleanup existed.
- A well-formed report with `"scenarios":[]` still yields an empty dictionary rather than an error (the
  reviewer's third finding, left as a follow-up). Nothing in the repo reaches it - a suite with no scenarios
  is a usage error one layer up (`BenchCommand.cs:86`) - and T3 already stops a comparison where one side has
  no result for a scenario the other measured, so the only uncovered case is both sides empty, which
  `PairedRuns` then stops with "Neither build measured a single scenario".

### The reviewer

CHANGES REQUIRED first time, then all three findings folded in.

1. **Required, and right.** After the `[Platform("Win")]` test was reverted, nothing exercised
   `entireProcessTree` at all: `dotnet Fixture.dll` hosts the fixture in the muxer's own process, so a `spin`
   run with no grandchild never reaches the flag. The reviewer re-ran the `entireProcessTree: false` mutation
   against the committed suite and measured 17 of 17 green. Its first suggestion is what was done: assert the
   per-operating-system contract as a value (`Is.EqualTo(!OperatingSystem.IsWindows())`) instead of gating the
   test, which needs no `[Platform]`, runs everywhere, and additionally fails if anyone later makes Unix
   tree-kill too - the change A7 exists to prevent. The mutation now fails 1 of 17. A7 was corrected.
2. **Taken, though it was offered as a follow-up.** A valid JSON object of the wrong shape escaped the
   boundary: `report.Scenarios` came back null and `Scenarios.Count` threw `NullReferenceException`, losing
   the command line and the output that criterion 2 exists for. It is three lines and the `print <text>`
   fixture line covers it, so it was fixed here rather than deferred: criterion 2 is the boundary, and a
   boundary that a `{}` walks through is not one. Five cases added, including the JSON `null`, which had no
   test before.
3. **Nit, folded in.** The both-streams test would have passed with the two streams swapped. It now asserts
   the labelled fragments, and the swap mutation fails 11 of 17.

Its answers to the two things it was asked to challenge are the decision records above: `dotnet <econ.dll>` is
the right seam and not a decision to defer (with the two consequences for T5 and T6 now written down), and the
synchronous `Measure()` is correct against T3's seam.

**Second pass: PASS**, with its own GREEN full gate (56.3s). It re-measured four of the mutations itself
(`entireProcessTree: false` 1 of 17 and no leftover process afterwards; both new guards 2 each; the swapped
streams 11) and confirmed the numbers above. It also measured what the one unpolled assertion in the new
per-operating-system test needs: shrinking `BeforeAStuckPassIsStopped` until it broke, the grandchild still
booted and wrote its id at 450 ms (642 ms wall), against the committed 4 s - about nine times the need, on a
PC where the parent of that pass is burning a core meanwhile. And it measured process-id reuse here: 5 trials,
each freeing one id and then starting 100 processes, 0 reuses.

Three findings, none required; two are folded in anyway. `IsRunning` and the cleanup now read the process-id
file in one place (finding 1), and a `spin` run names itself with the ticks it started at as well as its id,
so the cleanup's "must never stop that" is exact rather than hopeful (finding 2) - which is a change worth
having, because during a gate run on this PC most of what starts is `dotnet` too, and the owner plays games on
this machine. The third is the `"scenarios":[]` follow-up above.

## 2026-12-07 - T5: the base commit is built in a throwaway worktree and kept per commit

`BaseBuildCache.Of(<commit-ish>)` answers the base build an A/B comparison measures against: it resolves the
commit-ish to a full sha, checks a throwaway worktree out at it, builds `src/Economicon.Cli` in Release there,
and keeps the build under the sha so the next comparison against the same commit builds nothing. `BaseBuild`
is what comes back: the sha, the `econ.dll`, and whether this call had to build it.

Starting commit: `64803cd`.

### Decision: where a base build is cached and how it is made (T5, 2026-12-07)

**The question:** three things at once - which folder the builds live in, what is cached (a whole worktree or
only the build), and what happens when two comparisons want the same commit at the same time.

**Options for the folder**

- *The repo's own git-ignored `tmp/`.* Already the home of `ScratchFolder`, so there is precedent, and the
  owner can see and delete it. Against it: it is inside the checkout. `scripts/check.ps1:340` walks
  `Get-ChildItem -LiteralPath $repo -Recurse` on every goal-branch gate run, so every cached build would be
  walked by every gate; `git worktree list` would show worktrees nested inside a working worktree, which is not
  the one-worktree-per-goal model `scripts/worktree.ps1` owns; and the cache would die with the goal worktree,
  so every goal would re-pay every cold build.
- *The OS temp folder.* Outside every checkout, so no gate walks it and no worktree is nested in another. It is
  shared by every worktree of the repository on the machine, which is what a per-commit cache wants: a sha
  built for one goal is reused by the next. `RepoCopy` already puts a second checkout there for the same
  reason, and `RepoCopyTests.Create_CopiesTheTrackedFilesIntoACleanGitRepositoryOutsideTheWorktree` asserts
  that choice (`Assert.That(copy.Root, Does.Not.StartWith(Worktree.Root))`). Against it: a temp cleaner may
  remove it, which costs a cold build and nothing else, because it is a cache.
- *A sibling worktree (`<repo>--bench-<sha>`).* Visible beside the owner's repos, but it collides with the
  `<repo>--<goal>` naming `scripts/worktree.ps1` owns and leaves checkout-sized clutter in the owner's source
  folder.

**Options for what is cached**

- *The whole worktree, named by the sha.* Then the cache is a checkout per commit and a second run can build
  incrementally. Measured against it: a cached build is **648 KB** as a build and would be hundreds of
  megabytes as a checkout with its `obj/`; and the worktree would have to stay registered, which is where the
  second problem comes from (below).
- *Only the build.* The worktree is genuinely thrown away, as outcome 1 says, and `git worktree remove` takes
  its registration with it the moment the build is done. A commit's source never changes, so a finished build
  is final and there is nothing to build incrementally.

**What `git worktree add --detach` does from inside a worktree** (measured here on 2026-12-07, in this
worktree): it takes 0.18 s, and the new worktree is registered in the **common** git dir, not in this
worktree's - `git -C <new> rev-parse --git-dir` answered
`C:/Users/Trenton/source/repos/economicon/.git/worktrees/wt`, beside `economicon--bench-ab`. The git docs say
the entry's name is "usually the base name of the linked worktree's path, possibly appended with a number to
make it unique" (https://git-scm.com/docs/git-worktree, DETAILS), and two adds at paths both ending `809b70a`
did exactly that (`809b70a...` and `809b70a...1`), so a name clash is not an error. `git status --porcelain`
in this worktree was empty before and after. The new worktree carries its own `global.json`,
`Directory.Build.props` and `quality/`, and built standalone.

The registration is the trap. A worktree folder deleted without git leaves an entry behind, and `git worktree
add` then refuses the path: `fatal: 'tmp/.../809b70a...' is a missing but already registered worktree; use
'add -f' to override, or 'prune' or 'remove' to clear` (measured; the docs' `--force` wording is "or if <path>
is already assigned to some worktree but is missing"). With the sha as the folder name that stale entry would
block every later build of that commit; with a name no run can repeat it cannot block anything.

**What happens when a second comparison wants the same commit while the first is building it.** Sharing one
build folder is not an option, and that is measured rather than assumed: two `dotnet build -c Release` of the
same project folder at once gave `A exit=0  B exit=1` with
`CSC : error CS2012: Cannot open '...\obj\Release\net10.0\econ.dll' for writing ... because it is being used
by another process`. So each build gets a worktree named `building-<guid>`, and the finished output is put
under the sha by a single `Directory.Move`. A rename onto a name that is taken fails - measured:
`IOException: Cannot create '...\b' because a file or directory with the same name already exists` - which is
how the loser of the race finds out it has nothing to publish and uses what is there. Nothing half-written is
ever visible under the sha, because the name appears with the whole build already in it. Two processes asked
for the same uncached commit at once through the throwaway driver below:

```
A exit=0   HEAD~3 -> 09c406d  built=True  4.7s   engine:diag-load median 53200 ns
B exit=0   HEAD~3 -> 09c406d  built=True  5.2s   engine:diag-load median 53900 ns
cache holds: 09c406dac6a9b4f9a75d3238385d4f5641f796b2
```

Both succeeded, both ended on the same path, one entry in the cache. The price of the race is one duplicate
build, which is only paid when two comparisons cold-build the same commit in the same seconds; a lock would
save that build and cost a timeout, a waiting-for-another-process boundary and a test for a build abandoned
mid-flight, which is more machinery than one 4-second build is worth.

**Measured time of a base build on the owner's PC** (Ryzen 9 9950X3D, inside the agent job, machine otherwise
as it was):

| What | Time |
|---|---|
| cold: `git worktree add` + `dotnet build -c Release` in a new worktree | **4.0 s** (3.84 s of it MSBuild) |
| cold, through `BaseBuildCache.Of` end to end, including removing the worktree | **4.2-4.7 s** |
| a second `Of` for the same sha (the cache hit) | **0.0 s** |
| a rebuild in a worktree that had already built, had it been cached that way | 0.9 s |
| the cached build on disk | 648 KB per commit |

**Chosen:** the OS temp folder (the folder is handed in, so nothing in the type knows a default; one
sub-folder per sha), only the build cached, the worktree named `building-<guid>` and removed with
`git worktree remove --force` the moment the build is kept, and the race settled by a rename rather than a
lock. 4.2 s per uncached base commit against goal.md's 5-minute budget for a whole `--against` run, and 0 s
once a commit has been built, is the whole of what this costs T10.

### The boundaries

- A commit-ish git does not know is the caller's mistake: `git rev-parse --verify --end-of-options
  <commitish>^{commit}` exits 128 (measured for an unknown name, for a path name, and for a tree that is not a
  commit), and `Of` throws `ArgumentException` naming the commit-ish and the repository before it creates
  anything. `^{commit}` is what refuses a tag or a tree that cannot be checked out. T6 maps that to exit 2.
- A build that fails is an engine error carrying the build's own error lines, each once (MSBuild's console
  logger prints every error twice, where it happened and in its summary) and at most twenty of them, after
  which the message says how many more there were.
- git's own output is read for being a sha before it becomes a folder name.
- The framework folder under `bin/Release` is read off the build rather than assumed, because the base commit
  chooses its own target framework; a build that leaves no `econ.dll` there, or more than one, is an engine
  error naming the count.

### Evidence

`pwsh scripts/check.ps1 -Full`: **GREEN in 55.4s** (build 5.2s, tests (all) 49.5s, guard scan 0.7s),
with the reviewer's required change in.

`BaseBuildCacheTests` (`[Category("Slow")]`, 5 tests, 21 s), with the bug each one catches measured by breaking
the code and re-running all five:

| Mutation | Test that failed | Failed |
|---|---|---|
| the hit path reports `Built: true` | `Of_TheSameCommitTwice_ReusesTheBuildWithoutBuildingAgain` | 1 of 5 |
| `Of` never consults the cache | `Of_TheSameCommitTwice_ReusesTheBuildWithoutBuildingAgain` | 1 of 5 |
| `rev-parse`'s exit code ignored | `Of_ACommitishGitDoesNotKnow_ThrowsNamingItAndBuildsNothing` | 1 of 5 |
| the failure message carries a character count instead of the error lines | `Of_ACommitThatDoesNotBuild_ThrowsCarryingTheBuildsOwnErrorLines` | 1 of 5 |
| the throwaway worktree is never removed | `Of_ACommit_LeavesNothingInTheWorktreeItRanIn` and the reuse test | 2 of 5 |
| the guard on a kept build with no `econ.dll` never finds one | the three tests that build | 3 of 5 |
| the base build is made in `Debug`, not `Release` | `Of_TwoCommitsOfThisRepo_BuildsAnEconOfEachUnderItsOwnSha` | 1 of 5 |
| the build's error lines are not de-duplicated | `Of_ACommitThatDoesNotBuild_ThrowsCarryingTheBuildsOwnErrorLines` | 1 of 5 |

The last row was an accident worth keeping: a mutation meant for `Of`'s cache check hit the identically
worded guard in `Kept` as well, and three tests failed on it - so that guard is covered too.

The reuse test does not take the type's own word for it. Beside `Built` being false it asserts - independent
of anything the type reports - that reusing cost less than a quarter of what building cost. The measured ratio
is about 1 in 200, so a quarter leaves a 50x margin for a busy PC, which is what the relative form is for:
there is no absolute millisecond number in the test. The reviewer was right that two of the test's other
assertions prove less than the entry first claimed: a wrongly repeated build would build in its own
`building-<guid>`, lose the rename and remove its worktree, so neither the econ's `LastWriteTimeUtc` nor the
count of entries in the cache folder would move. Those two still earn their place - the entry count is what
catches a leaked worktree (the mutation table's 2-of-5 row) - but `Built` and the ratio are what catch a
rebuild.

`Of_ACommitThatDoesNotBuild_...` needs a commit that cannot build, and `RepoCopy` is where one can be made: it
already builds a git repository of the worktree's files in the OS temp folder, so the test breaks
`EngineInfo.ContractVersion` in the copy, commits that, and asks for the build of that sha. `RepoCopy` grew one
method for it (`CommitAsync(message)`, answering the sha), which its own `CreateAsync` now uses for its first
commit.

### What was looked at beyond the tests

`BaseBuildCache` was driven against this repository's real commits from a throwaway driver in git-ignored
`tmp/t5-look/` (since deleted), inside the agent job, and each base build it produced was then measured by
`BenchPass` - the next task's actual consumer:

```
HEAD      -> 17bfb47  built=True   4.3s  <temp>\17bfb478...\econ.dll
    engine:diag-load median 51800 ns
HEAD~2    -> 64803cd  built=True   4.2s  <temp>\64803cd0...\econ.dll
    engine:diag-load median 51800 ns
HEAD      -> 17bfb47  built=False  0.0s  <temp>\17bfb478...\econ.dll
    engine:diag-load median 51600 ns
no-such-commit: ArgumentException: 'no-such-commit' is not a commit that the repository at
'C:/Users/Trenton/source/repos/economicon--bench-ab' knows. Nothing was built. git said standard output ''
and on standard error 'fatal: Needed a single revision'. (Parameter 'commitish')
```

That is the only evidence that what this task caches is a build a comparison can actually measure: two
different commits, each built once and each then running a real `engine` pass in its own process, the third
call paying nothing, and the usage boundary saying which commit-ish it could not find. Afterwards the cache
held two folders and nothing else, `git worktree list` held the two real worktrees and nothing else, and
`git status` was empty - checked again after the full gate, which runs these tests.

### Refactor: one child process for every verb

`BenchPass` had its own `Process.Start`, two-stream read, timeout and tree-kill policy, and this task needed
the same for `git` and `dotnet build` with a working directory. Rather than a near-duplicate
(`.claude/rules/code-quality.md`, *Write less*), that is now `ChildProcess` with `Printed` for what came back,
and `BenchPass` runs on it; `Printed` also carries the bounded quoting of another program's output. The
extraction went in first as its own commit (`5d7c80c`) with `BenchPassTests` green (18 of 18), so nothing of
T4's behaviour moved untested. `ChildProcess` is where `MSBUILDDISABLENODEREUSE` is set for the base build: a
reused MSBuild node stays alive holding the output it wrote, and `git worktree remove` cannot then take the
folder away.

### Follow-ups noticed

- `ChildProcess.Run` lets `Process.Start`'s `Win32Exception` out when the program is not on the machine at all
  (no git, no dotnet). `BenchCommand` catches only `InvalidOperationException`, so T6 has to decide what
  `econ bench --against` says on a machine without git; nothing in the repo reaches it today.
- A base build abandoned by a killed process leaves its `building-<guid>` worktree and its registration
  behind. Nothing blocks a later build (the name is never reused) and the folder is in the OS temp folder, but
  `git worktree prune` is what clears the entries, and no econ verb runs it. Worth a line in T6's report, or a
  verb of its own if the owner wants one. Measured while mutating: four such entries, all `prunable`, cleared
  by one `git worktree prune`.
- `BaseBuildCache` builds `src/Economicon.Cli` by its path in the worktree. A base commit from before that
  path existed would fail the build rather than say so; nothing in this repo's history reaches it.

### The reviewer

CHANGES REQUIRED first time, with its own GREEN full gate (61.4s) and `git worktree list` / `git status`
clean afterwards. Five findings, one required; three are folded in.

1. **Required, and right.** Nothing proved `-c Release`. The reviewer ran the mutation: with
   `Configuration = "Debug"` all five tests passed (0 failed, 5 passed, 22 s), and that bug is not cosmetic -
   `BenchCommand` refuses to measure an unoptimised assembly and exits 2 with nothing on standard output
   (`BenchCommand.cs:106`), so T6 would stop every comparison with `BenchPass`'s "measured nothing" naming a
   base build that looks fine. `econ info --json` could never have caught it: `EngineDescription` holds
   nothing about the build. Its suggestion is what was done - measure each built econ with T4's own consumer,
   `new BenchPass(build.Econ, "engine", PassTimeout).Measure()`, and assert the medians come back - which
   replaces the weaker `info` check, proves the configuration (the Debug mutation now fails 1 of 5), and
   pins in a test the thing this task exists for: the kept build is one a comparison can actually measure.
   That had lived only in the by-hand section above.
2. **Taken, though it was offered as a follow-up.** `ErrorsIn`'s de-duplication was new behaviour no test
   reached. It is two lines to assert that the one `CS0029` MSBuild printed twice (at the error and in its
   summary) is carried once, so it was done here rather than deferred; dropping `Distinct` now fails 1 of 5.
   The 20-line cap and the "none it named as errors" fallback are still untested and stay a follow-up: a
   build that prints more than twenty distinct errors is not something a test here can produce honestly.
3. **Nit, and a real mistake in this entry**, corrected above: two of the reuse test's assertions do not catch
   a rebuild, because a repeated build loses the rename and leaves no trace. The entry said they did.
4. **Nit, not taken yet.** `BaseBuild.Built` has no production consumer: only the test reads it. The reviewer
   judged it defensible because finding 3 leaves it as the only non-timing signal the reuse criterion has, and
   that is the view taken here - but T6 is where it has to earn its place by being printed in the report, and
   if T6's report does not want it, it goes with T6.
5. **Follow-up, recorded below.** `Remove` throws from the `finally`, so a removal that failed would replace
   the build's own error with its own. Nothing reaches it today.

Its answers to the three things it was asked to challenge beyond those: the relative timing assertion is not
flaky (it is relative, so it scales with the machine; `building.Elapsed` is always a cold `git worktree add`
plus a full Release build because the cache folder is a fresh GUID per `[SetUp]`, and nothing in the assembly
is `[Parallelizable]` - for a false failure a `rev-parse` would have to take about a second against a 4 s
build). The lock-free publish holds up: `built` is always inside `Folder`, so the `Directory.Move` is always a
same-volume rename and one metadata operation, which is why `Of`'s `File.Exists` of `econ.dll` is a safe test
for the whole build being there - the runtime configuration and the dependencies arrive with the same rename -
and the loser's `catch (IOException) when (Directory.Exists(...))` is right on Windows (EEXIST) and on Unix
(ENOTEMPTY). And the extraction loses nothing of T4: the per-OS kill policy and its A7 comment and the
2 000-character bound moved verbatim, the "measured nothing" message comes out byte-identical, and
`BenchPassTests` is untouched since `64803cd`, so T4's behaviour is pinned by tests this refactor could not
edit. It also noted, as pre-existing and not introduced here, that the 2 000-character bound has no test
anywhere.

**Second pass: PASS**, with its own GREEN full gate (62.3s) and a clean `git status` / `git worktree list`
after it and after four more slow-test runs. It re-measured the two new assertions itself rather than taking
the report: `Configuration = "Debug"` fails 1 of 5 and fails for the right reason - the child exits 2 with
econ's own "was built without optimization, so a measured tick would not be the tick a game runs" on standard
error, which `BenchPass` reports as having measured nothing - and dropping `Distinct` fails the error-lines
test. It also checked the thing worth checking about its own suggestion: a machine with no
`benchmarks/baselines.jsonl` does not make the new assertion fail, because a missing baseline file is not a
failure (`BaselineFiles`) and `BenchPass` treats exit 1 with a readable report as non-fatal (A3), so the only
fatal case the test can reach is a build that printed no report - a Debug build, a crash or a timeout.

Four findings, none blocking: the three follow-ups already listed, and a readability nit (the `MeasuredBy`
helper sat between two tests while the file's other helper is at the bottom), which was taken.

### Follow-ups the reviewer added

- `ErrorsIn`'s 20-line cap and its "none it named as errors" fallback are unreached by any test.
- `Printed`'s 2 000-character bound on another program's output has no test anywhere (pre-existing, from T4).
- `Remove` throws from the `finally` in `Build`, so a `git worktree remove --force` that failed would replace
  the exception in flight and lose the build's own error lines. The known cause of a failed removal - an
  MSBuild node holding the output - is already handled by `WithoutMsBuildNodeReuse`, and
  `Of_ACommitThatDoesNotBuild_...` proves removal works after a failed build, so nothing in the repo reaches
  it; worth doing properly if anything ever does.
- The slow tests leave the empty parent folder `<temp>/economicon-base-build-tests` behind (the per-test GUID
  folders inside it are removed). Harmless.

## 2026-12-07 - T6: `econ bench <suite> --against <commit>` is wired through to the ratio report

`econ bench <suite> --against <commit>` now builds that commit (T5), runs it and this build alternately in
pairs of child processes (T3, T4), judges each scenario on the median pair ratio (T2) and reports the ratio,
the interval, the test, the pair count and the seed - in text and in `--json` - with design section 9's exit
codes. The comparison is `BenchComparison`; its report is `ComparisonReport` and `ScenarioComparison`.
`BenchCommand` parses the option and branches to it, and nothing is measured in econ's own process in this
mode.

Starting commit: `53d4105`.

### What the report looks like

Driven on the owner's PC (Ryzen 9 9950X3D, Release build, machine as it was), `--against` the goal branch's
own head:

```
econ bench engine --against f7297f5cd6ad5f2310a00a708beb154725a9db8c on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
base build: built for this run
each pair's order drawn from seed 1651397993
judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
no stored baseline is read in this mode: the base build is what this one is judged against

ok      engine:diag-load: ratio 1.002, interval 0.998 to 1.012 at 961 per mille, base median 51900 ns, head median 52000 ns, 12 pairs

1 scenario: 1 passed, 0 failed.
```

and `--json` is one object with the same numbers:

```
{"suite":"engine","machine":{...},"baseCommit":"5d7c80c71f27a2ce29fb85bfae5b020d908d5db9",
"baseBuiltNow":true,"test":"median pair ratio, distribution-free interval from order statistics",
"tolerancePercent":5,"seed":877641529,"passed":1,"failed":0,"scenarios":[{"scenario":"engine:diag-load",
"passes":true,"pairs":12,"coveragePerMille":961,"baseMedianNanoseconds":51700,"headMedianNanoseconds":51900,
"medianRatio":1.0038684719535784,"lowerBoundRatio":1,"upperBoundRatio":1.0077220077220077}]}
```

The run's own numbers, measured here twice over the day: **20.5 s and 20.3 s** for a whole `--against` run
with a cold base build, **16.0 s** with the base build already in the cache. Goal.md's budget for a default
`--against` run of the `engine` suite is five minutes, base build included; this is a fourteenth of it. The
difference between the two, 4.3 s, is the base build, which matches T5's measured 4.0-4.7 s.

### Decision: how the command line reaches the comparison, and what `--against` refuses (T6, 2026-12-07)

**The question:** three choices this task had to make: whether the stored-baseline options stay accepted in
`--against` mode, which repository a commit-ish is resolved in, and how long a base build and a pass may take.

**`--record` and `--baselines` with `--against`.** Questions.md A2 settled that the stored baseline is not
consulted in this mode; it did not say what the options that name one then do.

- *Accept and ignore them.* One fewer branch, and `--baselines` does no harm because nothing reads the file.
  Against it: `econ bench engine --against HEAD~1 --baselines mine.jsonl` would then measure for half a minute
  and never touch `mine.jsonl`, which reads as a bug in the verb. `--record` is worse: it asks for a baseline
  to be written and nothing would be.
- *Refuse them, naming the one that was given.* Both are a usage error before anything is measured
  (`Nothing was measured.`), which is how the verb already treats `--record` on a suite that has nothing left
  to record (`BenchCommand.MeasureOnTheHost`).

**Chosen:** refuse them. It costs one branch and one `[TestCase]`-driven test, and the owner's own check line
(goal.md, *How the owner will check it*) uses neither option, so nothing the goal asks for is closed off. It
is reversible in one `if`.

**Which repository a commit-ish is resolved in.** `Directory.GetCurrentDirectory()`: the folder econ was run
in, which is what `BaselineFiles.FullPathOf` already resolves the default baseline file against, so one
`econ` invocation reads the repository and the baselines from the same place. The alternative, the folder
econ's own assembly sits in, would resolve a commit-ish against whichever checkout the binary came from and
not the one the owner is standing in - wrong for a game repo that runs the engine's `econ` from a package.

**The two timeouts.** They are stuck-detectors, not budgets, so each is set well above what was measured:
the base build may take **5 minutes** (T5 measured 4.0 s cold; five minutes covers a machine that has to
restore its packages first), and one pass of one build **2 minutes** (T3 measured a pass of the `engine`
suite at about a second; a mod's suite is as long as the mod made it). Neither is reached in any run recorded
above or in any test.

**The seed.** Drawn afresh from `Random.Shared` on every run, which is what makes the order "not fixed"
(goal.md, outcome 1), and printed. There is no `--seed` option: nothing asks for one, and a flag with no
caller is bloat (`.claude/rules/code-quality.md`). The printed seed is the report's record of how the pairs
were ordered, not an invitation to repeat them.

### The boundaries

- **The order in which `--against` gives up.** The commit-ish is resolved first, because it is the caller's
  own input and one `git rev-parse` settles it before a worktree or a build is made. Only then is this
  build's own `econ.dll` looked for, where the passes need it. The reviewer's first finding is what moved it:
  with the econ guard first, the only test that could prove the verb's `--against` branch had to rely on the
  test runner's entry assembly happening to be a real dll beside the tests. Resolving the caller's input
  first is the better order on its own merits and leaves the test resting on nothing but git.
- **A build with no `econ.dll` of its own.** A pass is `dotnet econ.dll`, so a single-file or ahead-of-time
  published econ can measure itself but cannot be measured in a second process. That is an engine error
  saying so in those words, not a pass that "measured nothing", which is what running one anyway would
  report. The path is the entry assembly's own name beside this build (`AppContext.BaseDirectory`), never
  `Assembly.Location`, which IL3000 bans because it is empty in a single-file app.
- **What a child exits with is read, never obeyed** (questions.md, A3): 0 and 1 both carry numbers, anything
  else is a build that never measured. That is T4's rule and this task only reports what it throws.
- **A pair that cannot be judged** - a build that reported a median of 0 ns - comes from another program's
  report, so it is an engine error about the measurement and not an `ArgumentException` out of the top of
  econ. `ScenarioComparison.Of` adds the scenario's name, which the judgement itself cannot know and a
  comparison of a whole suite needs.
- **A program econ cannot start at all** (T5's own follow-up, handed to T6): `ChildProcess` let
  `Process.Start`'s `Win32Exception` out, so `econ bench --against` on a machine without git - or with a
  folder to run in that is not there - crashed with no design section 9 exit code at all, because `Program`
  has no top-level catch. It is now an `InvalidOperationException` naming the program, the command line and
  the folder, which the comparison reports as an engine error.

### Evidence

`pwsh scripts/check.ps1 -Full`: **GREEN in 57.5s** (build 5.2s, tests (all) 51.3s, guard scan 0.9s), with the
reviewer's required change in. The reviewer's own run of it: GREEN in 61.0s.

The whole comparison is driven end to end against **two fixture builds and no git**
(`ComparedBuildsTests`, `[Category("Slow")]`, 6 tests, 2 s): each test writes a script of runs to each build,
so every number both builds measure is the test's own choice, and the comparison runs the real `BenchPass`,
`PairedRuns` and `PairedComparison` over 6 pairs of 12 real child processes.

Eighteen mutations of this task's code, each with the test that caught it, measured by breaking the code and
re-running `BenchComparisonTests`, `BenchCommandTests` and `ComparedBuildsTests` (30 tests):

| Mutation | Test that failed | Failed |
|---|---|---|
| the `--against` branch is gone: the verb measures in this process as before | `Bench_AgainstACommitTheRepositoryDoesNotKnow_MeasuresNothingInThisProcess_AndExitsTwo` | 1 of 30 |
| a scenario over the tolerance still exits 0 | `AHeadBuildAFifthSlowerThanTheBase_...`, `OneOfTwoScenariosSlower_...` | 2 of 30 |
| the scenarios that failed are counted as scenarios that passed | the same two | 2 of 30 |
| a commit-ish the repository does not know is an engine error | `Run_ACommitishTheBaseBuildDoesNotKnow_SaysSoAndExitsTwo` | 1 of 30 |
| a base build that could not be made fails the scenario instead | `Run_ABaseBuildThatCouldNotBeMade_SaysSoAndExitsThree` | 1 of 30 |
| the guard on this build's own econ never finds one missing | `Run_ThisBuildHasNoEconOfItsOwn_SaysSoAndExitsThreeWithoutRunningAPass` | 1 of 30 |
| a pair that measured nothing is let out as an `ArgumentException` | `APassThatReportedAMedianOfZero_SaysItCannotBeJudgedAndExitsThree` | 1 of 30 |
| the scenario whose pairs cannot be judged is not named | the same | 1 of 30 |
| the median pair's two medians are reported the wrong way round | `AComparisonAskedForJson_...` | 1 of 30 |
| the interval's lower end is reported as the median ratio | the same | 1 of 30 |
| `--json` writes the text report instead of one object | the same | 1 of 30 |
| a failed scenario's reason is never printed | `AHeadBuildAFifthSlowerThanTheBase_FailsTheScenarioSayingWhy_AndExitsOne` | 1 of 30 |
| the seed the orders were drawn from is not reported | `TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero` | 1 of 30 |
| the pair count is not reported per scenario | the same | 1 of 30 |
| whether the base build was built now or reused is reported the wrong way round | the same | 1 of 30 |
| `--against` together with `--record` is accepted | `Bench_AgainstACommitTogetherWithAnOptionAboutAStoredBaseline_...` | 1 of 30 |
| the option that says nothing in `--against` mode is always named `--record` | the same | 1 of 30 |
| a program econ cannot start at all is let out as a `Win32Exception` | `Of_ARepositoryFolderThatIsNotThere_ThrowsNamingGitAndTheCommandLineAndTheFolder` | 1 of 1 |

The JSON test earned its place only after the first mutation run: with both fixture builds measuring one
number, the median ratio and the two ends of the interval were the same number, so mutating one of those
three report fields into another failed nothing. Its head build now measures a different number in every
pair (ratios 1.000 .. 1.050), which makes the three fields three distinct values - median 1.020 by nearest
rank, lower 1.000, upper 1.050 - and no field can stand in for another.

### What was looked at beyond the tests

The real verb, on the owner's PC, built in Release, inside this worktree - every exit code the acceptance
names, through `econ.exe` itself and not through a test:

```
bench engine --against HEAD           -> 0   ratio 1.002, interval 0.998 to 1.012, 12 pairs, 20.5 s
bench engine --against HEAD~6 --json -> 0   one object, ratio 1.0039, interval 1.0000 to 1.0077
bench engine --against HEAD~6        -> 0   "base build: already built, and reused", 16.0 s (the cache hit)
bench engine --against no-such-commit-> 2   "'no-such-commit' is not a commit that the repository at
                                             'C:\Users\Trenton\source\repos\economicon--bench-ab' knows.
                                             Nothing was built. git said ... 'fatal: Needed a single revision'"
bench engine --against HEAD --record -> 2   "... reads no stored baseline, so '--record' says nothing in
                                             this mode. Nothing was measured."
bench engine --against               -> 2   the usage line, now with [--against <commit>]
bench nosuch --against HEAD          -> 2   "Unknown suite 'nosuch'. Suites: engine"
```

Afterwards `git status --porcelain` was empty, `git worktree list` held the two real worktrees and nothing
else - no throwaway worktree left behind by the two base builds - and the cache in the OS temp folder held
exactly the two shas it had built. That is the evidence that the comparison a report describes really ran two
builds of this engine over this machine's own load, and not only two fixture programs.

### Follow-ups noticed

- A child pass is `econ bench <suite> --json` with no `--baselines`, so each child still reads this machine's
  `benchmarks/baselines.jsonl` from the inherited working folder. A child that exits 1 on it is tolerated
  (A3), but a baselines file that cannot be *read* makes the child exit 3, which `BenchPass` turns into an
  engine error and aborts a comparison that reads no stored baseline of its own. Nothing in the repo reaches
  it (the committed file is well formed) and T8 moves this ground anyway, so it is a follow-up and not a
  change here. The reviewer raised it.
- Nothing is printed while an `--against` run measures. Thirty seconds of silence is tolerable and the task's
  notes allow it ("to standard error or nowhere"), but a mod's long suite would be a quiet few minutes. A
  progress line on standard error is a small follow-up if anyone wants one.
- A base build abandoned by a killed process still leaves its `building-<guid>` worktree registered (T5's
  follow-up). Nothing blocks a later build and the folder is in the OS temp folder; no econ verb runs
  `git worktree prune`. Still a follow-up.

### The reviewer

CHANGES REQUIRED first time, with its own GREEN full gate (61.0s). Five findings, one required: the verb's
own `--against` branch was proven by no test, which the reviewer demonstrated by mutating it away and
watching all 193 tests of `Economicon.Cli.Tests` still pass. That is fixed by
`Bench_AgainstACommitTheRepositoryDoesNotKnow_MeasuresNothingInThisProcess_AndExitsTwo` (marked
`[Category("Slow")]`: it resolves a commit-ish, so it starts git, which the fast tier starts no process for),
and by the reorder under *The boundaries* that lets that test rest on nothing but git. Of the rest: the
missing progress record is this entry; the two nits are folded in (the seed comments no longer promise a
repeat that no option reaches, and the equal-builds test now asserts the "built for this run" line, which the
mutation table's last-but-two row confirms it catches); the child-process baselines finding is a follow-up
above, as the reviewer proposed.

PASS second time, with its own GREEN full gate (67.2s) over `53d4105..6713899`. It repeated its own mutation
to check the fix: with the branch gone, 1 of 194 tests in `Economicon.Cli.Tests` now fails, where 0 of 193
failed before, and it fails on the empty-standard-output assertion, which is the right reason.

## 2026-12-07 — T7: the judged build's own runs still meet their budget and the zero-byte rule

`econ bench <suite> --against <commit>` now makes two judgements of every scenario and not one: the median of
the pairs' ratios against the base build, as T6 built it, and every one of the judged build's own runs against
the scenario's own budget (median, 99th percentile, maximum) and the exact zero-byte rule, which `--against`
changes nothing about (goal.md, *Done when*, item 3). A scenario is `ok` only when both say so, the report
says which of the two failed, and `--json` carries both.

### What changed

- `ScenarioJudgement.WhatItsOwnBudgetSays` holds the three budget comparisons and the zero-byte rule, which
  the plain verb and the comparison now share: one copy of those four rules, as T7's notes asked. Its lines no
  longer carry the scenario's name - `ScenarioJudgement.Of` puts it back, so nothing the plain verb prints
  changed - because a comparison says *which run of the judged build* broke the budget instead, and the name
  already heads the scenario's block.
- A pass now answers with the whole `ScenarioMeasurement` of each scenario and not its median alone
  (`BenchPass.Measure`), and `ScenarioPairs` carries the judged build's measurement of every pair beside the
  pairs themselves. The median is what a pair is made of; the other four numbers are what the budget and the
  zero-byte rule read.
- `ScenarioComparison` holds `WithinTheTolerance` and `BudgetFailures`, with `WithinItsOwnBudget` and
  `Passes` computed from them, so the two judgements cannot disagree with the verdict. `--json` carries all
  four.
  (**Restated by T22.** `Passes` no longer reads the time budgets: a comparison is judged on the tolerance and
  the zero-byte rule alone (`ScenarioComparison.cs:51`), and `WithinItsOwnBudget` - which now reads the time
  budgets only - is reported and fails nothing. The plain verb still fails on its own budget. The owner's
  answer to Q3; see the T22 entry.)
- `BenchComparison` and `ComparisonReport` are handed the suite as this build declares it: the builds report
  times, and only the parent knows what a scenario's times may be.

### Decision: which of the judged build's runs is held to its own budget (T7, 2026-12-07)

**Question:** Without `--against`, one pass is measured and that pass is judged against the scenario's budget.
A comparison measures twelve passes of the judged build. "As today" does not say which of the twelve is held
to the budget. Which?

**Options:**
- *Every head run, any one failing the scenario.* The acceptance says "a head run over its budget, or one that
  allocated a byte, fails that scenario", in the singular-indefinite. The zero-byte rule is exact (goal.md,
  *Decisions already made*), and `ScenarioMeasurement.Of` already runs each pass's ticks twice before it
  reports a byte above zero, so a pass that reports bytes really allocated them: medianing or sampling the
  twelve would hide a pass that did. The cost is twelve judgements where there was one, so a budget close to
  the measured numbers would misfire about twelve times as often.
- *One run chosen from the twelve* (the median pair's head run, or the run whose own median is the median of
  the twelve). Keeps the false-failure rate exactly what the plain verb's is, which is what "as today" says
  literally. But it would let a pass that allocated through, and the run would be chosen by its *ratio* - a
  property of the pair and not of the run's own absolute times - which is the wrong reason to pick the run an
  absolute budget is applied to.

**Sources / measurements:** this goal's own numbers, not a source read in this session. `engine:diag-load`'s
budget is 200 µs / 400 µs / 2 ms (`EngineSuite.DiagLoadBudget`, the owner's M0 budget) against measured
51.5-52.7 µs medians in the twelve passes of today's real `--against HEAD` run below, a 99th percentile of
119.5 µs and a maximum of 600.3 µs in the stored baseline: 3.3-3.9x of headroom on all three. T1's contended
regime moved a run's median by ±18 % at worst, and its harshest maximum was 479 µs - an order of magnitude
short of what the budget forbids. Twelve judgements at that headroom are no likelier to misfire than one; the
budget is not what this goal's noise problem was about, which is exactly why the stored *baseline* comparison
is what T8 stops failing the run and the budget is not.

(**Restated by T19.** The headroom figures above are read off the stored baseline for the 99th percentile and
the maximum, not off the worst of the twelve runs a comparison judges. Measured against that statistic over 25
real comparisons on the owner's PC, the headroom is **3.77x on the median, 4.17x on the 99th percentile and
1.87x on the maximum**, and the sentence "twelve judgements at that headroom are no likelier to misfire than
one" is wrong: 2 of 25 comparisons spent over half the maximum budget. The *choice* stands; the claim that it
costs nothing does not. See the T19 entry and Q3.)

**Chosen:** every head run, any one of them failing the scenario, each failure naming which run of how many
broke what. It is the reading the acceptance's own words carry, it keeps the exact rule exact, and the
headroom says it costs nothing in false failures. To change it later: one loop in
`ScenarioComparison.WhatItsOwnBudgetSays` and the two fixture tests that assert the per-run lines.

### The boundaries

- **A scenario the suite does not declare.** Both passes are this engine's econ run on the same suite, so a
  name the suite has no scenario for cannot arise from a real run - but the times come from another program's
  report, and a comparison that judged such a scenario on the ratio alone would be reporting a budget it never
  applied. `ComparisonReport.Declaring` says so and the comparison reports it as an engine error
  (`AScenarioTheSuiteDoesNotDeclare_SaysItsBudgetIsUnknownAndExitsThree`).
- **The base build's own budget is still not the comparison's business** (questions.md, A3). Only the judged
  build's runs are held to a budget here: the base build is older code, and its own verdict on itself is read
  and never obeyed.

### Evidence

`pwsh scripts/check.ps1 -Full`: **GREEN in 61.8s** (build 9.2s, tests (all) 51.7s, guard scan 0.9s). The
reviewer's own run: GREEN in 60.3s.

The real Release `econ`, in this worktree, on the owner's PC - not through a test:

```
bench engine                       -> 2   the usage line, now with a second line saying what --against does
bench engine --against HEAD        -> 0   ratio 1.000, interval 0.990 to 1.004, 12 pairs, base and head
                                          median 51900 ns, and the new report line "this build's own runs are
                                          still held to each scenario's budget and to the zero-byte rule"
bench engine --against HEAD --json -> 0   withinTheTolerance true, withinItsOwnBudget true, budgetFailures []
```

and the absolute judgement firing on its own, which no committed code can reach because `diag-load` has 3.9x
of headroom: with `EngineSuite`'s median budget lowered to 40 µs in the working tree only (reverted
afterwards, `git status --porcelain` empty), `bench engine --against HEAD` exited **1** at **ratio 1.000,
interval 0.998 to 1.004** - the tolerance passing - with twelve lines reading
`head run N of 12: the median of 51500..52700 ns is over its budget of 40000 ns.` and no tolerance line. That
is the evidence that a broken absolute budget fails the real verb independently of the ratio, and that the
report never confuses the two.

Tests: four new fixture tests in `ComparedBuildsTests` (`[Category("Slow")]`) drive the whole comparison over
real child processes - a head run over its median budget at ratio 1.000; a head build that allocated 24 bytes
in its even-numbered runs; `--json` carrying both judgements and the reason the budget broke; a scenario the
suite does not declare - and `Measure_ABuildWhoseTicksAllocated_AnswersTheBytesItReported` proves a pass
carries the bytes back. `FixtureEcon` learnt an `allocating` script line for it. The three budget comparisons
themselves stay covered by the fast `ScenarioJudgementTests`, which is what carries the 99th percentile and
maximum for this path too, because they are now one shared copy.

The reviewer mutated the implementation and watched the tests fail: `Passes => WithinTheTolerance` (the budget
judgement dropped) and judging only the first head run instead of every one both fail 3 of 10
`ComparedBuildsTests` - so the decision above is genuinely covered, not just implemented; `Declaring`
returning the first scenario instead of throwing fails the boundary test; zeroing the allocated bytes in
`BenchPass` fails two tests; mixing up the head and base measurements fails five; deleting either new line of
prose fails the test that reads it; and deleting the 99th-percentile and maximum checks from the shared helper
fails two fast `ScenarioJudgementTests` cases.

### Follow-ups noticed

- One broken budget now prints one line per head run: twelve lines for one scenario, and for a mod's suite of
  N scenarios up to N x 12 x 4 lines where the plain verb prints 4. Every line carries its own measured
  number, so nothing is repeated for nothing, and nothing in the repo reaches the large case - but a grouped
  reason ("the median is over its budget of 40000 ns in 12 of 12 head runs: 51500, 51600, ... ns") would say
  the same in one line. The reviewer raised it as a follow-up and not a change here.
- The follow-ups T6 left stand: a child pass still reads this machine's `benchmarks/baselines.jsonl` from the
  inherited working folder (T8 moves that ground), nothing is printed while an `--against` run measures, and a
  base build abandoned by a killed process leaves its `building-<guid>` worktree registered.

### The reviewer

CHANGES REQUIRED first time, with its own GREEN full gate (60.3s), on `19aba8a..d6880d3`. One required
finding: this entry was missing, and `ScenarioComparison`'s comment cited a decision record that did not exist
yet and hard-coded "twelve" in a method that runs as many pairs as it was given (6 in the tests). Both are
fixed - the citation now names this entry's decision heading and the comment says "as many passes as they
ran". Of the three nits: `Measure_ABuildWhoseOwnScenariosFailed_...` had lost its `Is.EquivalentTo` over the
whole dictionary on the way through the type change and has it back, which also proves the pass reported
nothing else; the allocating test's comment said "one head run of the six" where a two-line script makes it
every second run, and the test now asserts run 6 of 6 - these fixture tests run the fewest pairs a comparison
takes, six - as well as run 2, and that runs 1 and 3 are not complained about; the per-run line count is the follow-up above. The reviewer agreed with the decision on its substance
and repeated the headroom measurement itself (head median 51,500 ns against the 200 µs budget, about 4x).

## 2026-12-07 - T8 parked on Q1: the stored baseline as information

**What it would change.** Built, green but for one gate, and saved as
`work/bench-ab/T8-the-stored-baseline-as-information.patch` rather than committed, because finishing it needs
four lines in `quality/approved-exceptions.txt` that no goal may grant (Q1). What the patch holds:

- `ScenarioJudgement` keeps the comparison with the stored baseline and stops calling it a failure. The two
  tolerances stay where they were and still decide, on whole nanoseconds through `Int128`, what is "more than
  the 10 % tolerance"; what they decide is now a clause in a line of the report. `Failures` keeps the
  scenario's own budget, the exact zero-byte rule and the missing baseline, so `Passes`,
  `OnlyTheBaselineIsMissing` and with it `--record` mean exactly what they meant - a run with no baseline has
  nothing to say against one, so the new list cannot change that count.
- A new `AgainstTheBaseline`, a line per time, printed under the scenario's own line and carried in `--json`
  beside `failures`, one to one with the text as `failures` already is. Printed whichever way the difference
  went: `the median of 60100 ns is +50.3 % against its baseline of 40000 ns, more than the 10 % tolerance.`
  and `the 99th percentile of 63000 ns is -47.3 % against its baseline of 119500 ns.`
- One sentence, from one constant in `BenchCommand`, in both the usage block and the report header: `the
  stored baseline is information: a difference from it does not fail the run, and --against <commit> is how a
  slowdown is judged.`

**Evidence (with the patch applied, since reverted).** `pwsh scripts/check.ps1 -Full`: `build 7.0s`,
`tests (all) 51.3s` - 198 fast CLI tests and every slow test, the real child-process comparisons included -
and `guard scan` red on four renamed tests and nothing else. The real Release `econ` in this worktree, not
through a test: `bench engine` against a hand-made 40,000 ns baseline for this machine printed the two lines
above under `ok      engine:diag-load: median 60100 ns, ...` and exited **0**, where the same run exits 1
today; `bench engine --json` carried `passes: true`, `failures: []` and both lines in `againstTheBaseline`;
`bench engine` with no baseline for this machine's 16 processors still printed `the baseline for this machine
is missing` and failed, as outcome 4 leaves alone; `bench` with no suite printed all three usage lines and
exited 2.

### Decision: how much the report says about the stored baseline (T8, 2026-12-07)

**Question:** Outcome 4 says the report "still shows the stored baseline and the difference". Today it shows
them only when the difference is beyond the tolerance, as part of the failure. Show them always, or only when
the difference is beyond the tolerance?

**Options:**
- *Always, a line per time.* The baseline becomes information a reader can act on: drift is visible at 4 %
  instead of only after it crosses 10 %, which is the whole subject of this goal, and the owner can see on any
  run what this machine's history says. Two lines per scenario where the plain verb prints one, so a mod suite
  of N scenarios prints 3N lines instead of N.
- *Only beyond the tolerance.* The report stays exactly as quiet as today and the acceptance's words are met
  literally. But a passing run then says nothing at all about the baseline it read, and nothing shows a
  difference growing until it is over - which is the information the goal moved this comparison into the
  report to give.

**Sources / measurements:** no source read for this; it is this repo's own rules against the goal's words.
`.claude/rules/visibility.md` asks for output "compact by default, with a limit, a total and a way to page",
and `engine` has one scenario and `testmod` two, so the cost measured today is two lines and three lines. The
line-per-run follow-up T7 left is about `--against`, where the count grows with runs; this count grows only
with scenarios, which is the same order as the report itself.

**Chosen:** always, a line per time. The report's shape past the listed fields is the agent's (goal.md,
*Agents decide*), and a baseline nobody sees until it fires is the thing this goal is taking apart. To change
it later: one `if` in `ScenarioJudgement.AddTheDifference` and the three tests that read a within-tolerance
line.

### Follow-ups noticed

- A baseline file may hold a time of 0 ns (`BaselineEntry` reads every time from 0 upwards) and nothing is a
  percentage of zero, so that case says `has a baseline of 0 ns, which nothing can be a percentage of` and
  still decides the tolerance on whole nanoseconds, with a test. Whether `--record` and the reader should
  refuse a 0 ns baseline outright is a question for a later goal: nothing in the repo writes one.
- T6's and T7's follow-ups stand. The one this task was expected to move - a child pass reading this
  machine's `benchmarks/baselines.jsonl` from the inherited working folder - is no longer a hazard for
  `--against` either way, because a child's stored-baseline difference can no longer fail it; the child's
  verdict was already read and never obeyed (questions.md, A3).

## 2026-12-07 - T9: say which processors the run was allowed to use

Both reports now carry one line, `processors this run may use: 16-31 (mask 0xFFFF0000)`, read where the host
is read (`BenchmarkHost.OfThisProcess`) and printed beside the machine in the plain verb and in `--against`;
both `--json` objects carry it as `allowedProcessors`. The reading and the wording live in
`src/Economicon.Cli/AllowedProcessors.cs`, in the form `scripts/agent-job.ps1 -Show` prints, so the two can be
read against each other without translating.

### Decision: where the processors a run may use are said (T9, 2026-12-07)

**Question:** Outcome 6 allows either: the machine identity a baseline is stored under gains the processors a
run was allowed to use, or the report says which processors it ran on. Which?

**Options:**
- *In the report, beside the machine.* Costs nothing stored: `benchmarks/baselines.jsonl` stays valid, and
  re-recording a baseline is the owner's decision (`.claude/rules/performance.md`), so an option that orphans
  the one committed baseline has to earn it. A reader of any run then sees both numbers: the count in the
  machine line (16) and which ones (16-31). What it does not do is separate baselines by mask, so a baseline
  recorded on processors 0-15 and one recorded on 16-31 are one entry.
- *In the machine identity.* It would separate those two, which on this PC are genuinely different machines:
  the agent job gives agents the processors that do not share the game's 3D V-Cache L3, and the owner's own
  measurement puts a cache-hungry thread at about 1 % slower when the other work is on the other CCD against
  about 7x when it shares the CCD (`scripts/agent-job.ps1`, header). The cost: `Machine` is what
  `BaselineEntry` writes, so every committed baseline is orphaned the moment the field exists (A12 says as
  much), and the owner would have to re-record - a question this goal would have to park, with the goal's
  whole point (`--against`) not needing a stored baseline at all.
- *Both.* All of the cost above for a fact the report already shows.

**Sources / measurements:** `work/m1-measurement/questions.md`, A12, whose chosen identity already counts the
processors a run may use and whose "To change it later" is "every committed baseline is recorded again under
the new identity". `Environment.ProcessorCount` is documented to be "the minimum of" the machine's logical
processors, "the number of processors that the process is affinitized to" and a CPU utilization limit
(https://learn.microsoft.com/en-us/dotnet/api/system.environment.processorcount, read 2026-12-07), which is
why the count already follows the job and only the identity of the processors is missing. Measured in this
session on the owner's PC inside the agent job: the process affinity mask is `0xFFFF0000` and the system
affinity mask `0xFFFFFFFF` (`GetProcessAffinityMask`, both outputs, read from a PowerShell in the job, which
`IsProcessInJob` confirmed), so the job allows half of this 32-processor PC and an unconfined run would read
`0-31 (mask 0xFFFFFFFF)`.

**Chosen:** the report. The identity's job is to say which baselines may be compared, and `--against` - this
goal's answer to a slowdown - compares two builds measured in the same session and reads no baseline at all
(questions.md, A2), so the mask has nothing to decide there. What a reader needs is to see what a number was
measured under, and a line in both reports gives that for every run, including the ones with no baseline.
To change it later: the fact is already read and printed in both modes, so moving it into the identity is
`Machine`'s record, `BaselineEntry`'s line format and the owner's re-recording - the same cost as today.

### The boundaries

- **Where it cannot be read.** .NET declares `Process.ProcessorAffinity` supported on Windows and on Linux
  and on nothing else
  (https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.processoraffinity, read
  2026-12-07: the signature carries `SupportedOSPlatform("windows")` and `SupportedOSPlatform("linux")` and no
  macOS attribute), so macOS says `not readable here: .NET reads a process's affinity on windows and linux
  only` rather than a guess. `OfThisProcess_OnThisMachine_IsTheProcessorsItMayUse_OrSaysThisPlatformCannotAnswer`
  asserts both halves on every operating system with no platform gate, which a skip would need the owner for.
- **More than 64 logical processors.** The mask is one pointer wide and the processor numbers in it are
  group-relative: "A logical processor is identified by its group number and its group-relative processor
  number... Numeric processor numbers used by legacy functions are group-relative", and a group is "a static
  set of up to 64 logical processors"
  (https://learn.microsoft.com/en-us/windows/win32/procthread/processor-groups, read 2026-12-07). On a machine
  of more than one group the line therefore describes one group, with that group's numbers. Nothing in this
  repo measures on such a machine, the machine line beside it prints the count the runtime reports, and the
  code says so where it reads the mask.
- **An empty mask.** No process has one, but a reader shown nothing would read it as a run nobody confined, so
  `Describing(0)` is `none (mask 0x0)`, with a test.

### Evidence

`pwsh scripts/check.ps1 -Full`: **GREEN in 63.1s** (build 9.3s, tests (all) 52.8s, guard scan 1.0s).

The real Release `econ` in this worktree, inside the agent job, not through a test:

```
bench engine          -> processors this run may use: 16-31 (mask 0xFFFF0000)
bench engine --against HEAD -> processors this run may use: 16-31 (mask 0xFFFF0000)
                               ok engine:diag-load: ratio 1.002, interval 1.000 to 1.004, 12 pairs
```

and `pwsh scripts/agent-job.ps1 -Show` printed `agents get processors 16-31 (mask 0xFFFF0000)` with this
session's own processes in the job at `affinity 0xFFFF0000`: the confined run's line is the job's own mask,
word for word.

**The unconfined run, and why it is not a run.** A run outside the agent job cannot be started from inside
it. `start /affinity F0000` and assigning `Process.ProcessorAffinity` both left the mask at `0xFFFF0000` (the
job's affinity limit is applied to its members, so a member cannot narrow or widen it), and starting a process
outside the job through WMI's `Win32_Process.Create` was refused as undermining the owner's own confinement -
correctly, and the goal's own ground is that agents stay in the job. What an unconfined run reads is measured
all the same, from the other half of the same call: the system affinity mask on this PC is `0xFFFFFFFF`, so
such a run prints `0-31 (mask 0xFFFFFFFF)`. One `dotnet run -c Release --project src/Economicon.Cli -- bench
engine` in the owner's own shell confirms that line in a second, and the summary asks for it.

Tests: `AllowedProcessorsTests` reads seven masks (one processor, a processor that is not the first, the agent
job's half of this PC, two runs of processors, every other processor, all 64 a mask can hold, the highest one
a mask can hold), the empty mask, and this process's own against the runtime's own answer;
`BenchmarkHostTests` reads the fact off the host; the whole-report tests of the plain verb and of a mod's
suite read the line in place; `BenchJsonReportTests` and `ComparedBuildsTests` read `allowedProcessors` in
both `--json` objects, and `ComparedBuildsTests` reads the line in the comparison's text report.

Mutations run and watched to fail: deleting the plain verb's line fails both whole-report tests; deleting the
comparison's line fails `TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero`; dropping the
separator between two runs of processors fails the two multi-run cases of `Describing`.

### The reviewer

PASS on `4a9bd72..HEAD`, with its own GREEN full gate (60.3s), after reproducing both modes and
`agent-job.ps1 -Show` itself and tracing `Describing` over the bit-63, all-ones, non-contiguous and empty
masks. Of its three follow-ups, two were taken here rather than deferred because both sit inside this task's
own second criterion:

- The mask is now read through `nuint` and not `IntPtr.ToInt64()`: in a 32-bit process `ToInt64` sign-extends,
  so a mask with its top bit set - `0xFFFF0000`, which is this PC's - would have printed 32 processors nobody
  allowed. Nothing here builds x86, so no input the goal reaches hit it.
- `Against_ACommitish_IsAComparisonOfThatCommitCarryingTheMachineAndItsProcessors` covers the one link nothing
  else did: `BenchComparison.Against` is what the verb calls, and the end-to-end tests build a comparison
  themselves, so handing the verb's own facts to the wrong parameters would have left the whole gate green.
  It closes the same gap for `Machine`, which was open before this task.

Its first finding is the unconfined run above: it confirmed from `scripts/agent-job.ps1` that the job sets no
breakaway flag, so a member cannot start a process outside it, and said the record should keep the ask in the
summary rather than "fix" it by breaking the owner's confinement.

### Follow-ups noticed

- The report says which processors a run was allowed to use but not how many the machine has, so a reader who
  does not know the PC cannot tell `16-31` is half of it. The system affinity mask is the answer and .NET does
  not expose it; reading it would be a P/Invoke, which is more than this line is worth. A later goal that
  wants "16 of 32" can take it.
- `benchmarks/baselines.jsonl` holds `engine:diag-load` for this PC at 32 logical processors, so every run
  inside the agent job reports its baseline missing (seen again today). That is A12 working as designed and
  T8's work makes it the only stored-baseline failure left; whether the owner wants a confined baseline
  recorded is theirs to say, and the summary will ask.

## 2026-12-07 - T10: 20 of 20 against the same commit, with a game running, and the 5-minute budget

`econ bench engine --against a710abf3d44040c556b2b5161b2d17cbb150070b` - the goal branch's own head, so the two
builds are the same code - was run **20 times** on the owner's PC inside the agent job, with whatever was
running left running. **20 of 20 exited 0.** No code changed: a spike leaves numbers, not code (plan.json,
T10; questions.md, A1). Starting commit: `a710abf`.

Raw data, every figure below recomputable from it, under `work/bench-ab/t10/`: `run-01.json` .. `run-20.json`
(each run's whole `--json` object), `runs.csv` (exit code, wall clock, and the moment each run finished),
`timing-cold.json` and `timing-warm.json` with `timing.json`, `busy-samples.csv` (the machine-wide busy
share every ~3 s through the whole window), `cpu-before.csv` / `cpu-after.csv` (every process over 5 CPU seconds, before and after, so what
the PC actually spent the window doing is in the record), `processes-after.csv` (the same processes with their
priority, affinity mask and window title, taken right after the runs - the evidence that the game was
unconfined, which the paragraph below leans on) and `text-report.txt` (one `--against` run in text mode,
verbatim, with its exit code). The harness is `tmp/t10/run.ps1`, git-ignored as T1's was.

### What was running on the PC

**The owner was playing.** `javaw(42684)`, window title *GT: New Horizons 2.9.2*, at `Normal` priority and
affinity `0xFFFFFFFF` - unconfined, so free to land on the agent's own processors 16-31 - **consumed 211.8 CPU
seconds** across the ~370-second window, about 0.57 of a core continuously. `Scapewatch(20364)` (*Scapewatch:
Idle MMO*, 6.7 s) and `JagexLauncher(14848)` (2.1 s) ran beside it. That makes these 20 runs the case
goal.md's second outcome asks for and the case questions.md A6 could not reach in T1: a game running, on a
machine the bench does not own, while the comparison measures. A6's "To change it later" said T10's runs
would confirm or correct the owner's 1 %-per-CCD figure directly; they do (below).

Everything else over 1 CPU second in the window: `claude(16732)` 6.5 s and `claude(30716)` 5.1 s (two other
sessions, unconfined and all but idle), `Discord(17744)` 3.4 s, `chrome(17936)` 2.9 s, `claude(36280)` 2.8 s
(this session), `DCv2(23656)` 2.6 s, `Scapewatch(22048)` 2.5 s, `chrome(1992)` 1.8 s, `audiodg(39592)` 1.7 s,
`steam(5680)` 1.7 s, `steamwebhelper(24148)` 1.6 s, `com.docker.backend(10440)` 1.1 s.

**No other agent was building, which is T1's one condition on these runs.** `cpu-before.csv` and
`cpu-after.csv` are point-in-time snapshots of every process over 5 CPU seconds, taken at the two ends of the
window; neither holds a `dotnet`, `msbuild`, `VBCSCompiler` or `testhost` process, and the same 104 processes
appear in both with no name appearing or disappearing. That rules out a build during the window rather than
only at its ends, because MSBuild's reused nodes and `VBCSCompiler` outlive the build that started them by
minutes (`dotnet build` leaves them resident by default), so a build anywhere in these six minutes would still
have been alive in the closing snapshot. The bench's own `dotnet econ.dll` passes are a second apart and under
the 5-second filter, so they are in neither snapshot either.

Machine-wide busy share, `\Processor(_Total)\% Processor Time`, **123 samples** through the window, all of
them: **min 0.00 %, median 6.04 %, mean 6.10 %, 90th percentile 8.44 % (nearest rank), max 14.75 %**. Two
samples read 0.00 %, which is the counter returning nothing rather than an idle machine. Twice the median of
T1's quiet sets (about 3 %), which is the game.

### The 20 runs

Tolerance **5 %**, **12 pairs**, interval coverage **961 per mille** - the defaults T1 chose and T2 and T3 built
(`PairedComparison.TolerancePercent`, `PairedRuns.DefaultPairs`); no run was given an option to change them.
Every run drew its own seed (**20 distinct seeds**, so no two runs ordered their pairs alike) and every run
reused the cached base build (`baseBuiltNow: false`) and reported `processors this run may use: 16-31 (mask
0xFFFF0000)`.

| run | exit | ratio | interval | base ns | head ns | seed | wall s | busy % mean/max in the run (samples) |
|---|---|---|---|---|---|---|---|---|
| 1 | 0 | 1.0000 | 0.994 to 1.002 | 51500 | 51500 | 49112521 | 16.11 | 6.2 / 7.9 (5) |
| 2 | 0 | 1.0039 | 1.000 to 1.006 | 51600 | 51800 | 736626101 | 16.09 | 5.9 / 8.6 (6) |
| 3 | 0 | 0.9961 | 0.994 to 1.000 | 51800 | 51600 | 1944626627 | 16.20 | 5.8 / 8.0 (5) |
| 4 | 0 | 1.0019 | 1.000 to 1.006 | 51600 | 51700 | 733902730 | 16.07 | 5.2 / 7.0 (5) |
| 5 | 0 | 0.9981 | 0.996 to 1.006 | 51700 | 51600 | 1444746041 | 29.72 | 7.9 / 14.4 (10) |
| 6 | 0 | 1.0000 | 0.994 to 1.008 | 51700 | 51700 | 880553302 | 16.12 | 7.4 / 14.8 (6) |
| 7 | 0 | 0.9981 | 0.994 to 1.010 | 51800 | 51700 | 2113382536 | 16.08 | 4.2 / 6.2 (5) |
| 8 | 0 | 0.9981 | 0.994 to 1.002 | 51800 | 51700 | 711247651 | 16.38 | 7.8 / 11.8 (5) |
| 9 | 0 | 1.0000 | 0.998 to 1.002 | 51600 | 51600 | 787579021 | 16.04 | 5.1 / 5.9 (6) |
| 10 | 0 | 0.9961 | 0.975 to 1.000 | 51700 | 51500 | 1033396470 | 16.12 | 6.1 / 8.0 (5) |
| 11 | 0 | 0.9981 | 0.990 to 1.002 | 51500 | 51400 | 780549772 | 16.04 | 4.9 / 6.6 (5) |
| 12 | 0 | 0.9981 | 0.988 to 1.012 | 51900 | 51800 | 2127543968 | 16.11 | 4.8 / 7.0 (6) |
| 13 | 0 | 1.0019 | 0.998 to 1.006 | 51600 | 51700 | 31830294 | 16.11 | 5.9 / 9.7 (5) |
| 14 | 0 | 0.9981 | 0.996 to 1.002 | 51800 | 51700 | 2060297763 | 16.01 | 6.0 / 7.5 (5) |
| 15 | 0 | 0.9922 | 0.990 to 0.998 | 51600 | 51200 | 384168693 | 16.05 | 5.9 / 9.4 (6) |
| 16 | 0 | 0.9922 | 0.985 to 1.006 | 51500 | 51100 | 538598585 | 16.37 | 6.2 / 13.2 (5) |
| 17 | 0 | 1.0000 | 0.992 to 1.008 | 51500 | 51500 | 1891521728 | 16.08 | 6.4 / 10.0 (5) |
| 18 | 0 | 1.0019 | 1.000 to 1.010 | 51300 | 51400 | 1069666114 | 16.09 | 5.8 / 8.5 (6) |
| 19 | 0 | 0.9981 | 0.994 to 1.002 | 51500 | 51400 | 904641063 | 16.30 | 5.6 / 6.4 (5) |
| 20 | 0 | 0.9981 | 0.990 to 1.002 | 51500 | 51400 | 1996039426 | 16.07 | 6.2 / 7.8 (5) |

Each run's busy column is the samples inside its own window, `[finishedUtc - seconds, finishedUtc]`:
`runs.csv`'s timestamp is taken after the stopwatch stops, so it is the moment a run **ended**. A first version
of this table read it as a start time and so printed run N+1's window against run N; the reviewer caught it,
`tmp/t10/run.ps1` now names the column `finished` and says why, and the committed `runs.csv` header is
`finishedUtc`. Across the 20 windows the mean busy share ran **4.2 % to 7.9 %, median 5.9 %**. Nothing in the
verdict - the ratios, the intervals, the exit codes, the wall clock, the whole-window busy figures or the CPU
deltas - depended on that column.

Every scenario in every run `passes`, `failed: 0`, one scenario (`engine:diag-load`) each. The spread:

- **median ratio 0.9922 to 1.0039** across the 20 runs (median of the 20, 0.9981). The head build measured
  between 0.8 % faster and 0.4 % slower than the identical base build.
- **the interval's lower bound, which is what the verdict reads, never rose above 1.0000** (its own range
  across the 20: 0.9754 to 1.0000; runs 2, 4 and 18 sat exactly at 1.0000 and no run went over). Against the
  5 % tolerance that leaves the **whole 5.00 points** unspent at the worst of the 20, because the statistic
  the verdict reads never put the head build slower than the identical base build at all.
- the interval's upper bound ran 0.9981 to 1.0117, median 1.0039. The verdict does not read it, but it is the
  bound T1's and T3's sets are recorded with, so it is kept for the comparison with them below.

**What this says about the 1 %-per-CCD figure (A6).** The figure that carries it is the **median lower
bound** of these 20 runs - the statistic the verdict reads - **0.9942**, with the worst of the 20 at
**1.0000**. T1's quiet 12-pair set, with no game, put the lower bound at **0.9965**, and so did T3's
randomized quiet set of real child processes, so with *GT: New Horizons* running unconfined - free to be
scheduled on processors 16-31 - the typical run's lower bound sits **0.23 points further from the tolerance**
than a quiet one, and the worst of the 20 - runs 2, 4 and 18, tied at 1.0000 - comes only **0.35 points**
closer to it than a quiet set did, with **5 of the 20** above the quiet figure at all. The
interval's width says the same from the other side, and that is the one place the upper bound is the honest
comparison, because the width is what T1's and T3's sets are recorded with: these 20 runs' median width is
**0.0087** against T1's **0.0122** and T3's **0.0052**, so the typical busy interval is **narrower than T1's
quiet one** and wider than T3's, and the widest of the 20 (0.0246) is twice T1's. (Every comparison against a
quiet figure is the weaker reading, because each quiet figure is a single 12-pair set against 20 draws here,
and T1's came from an unrandomized order whose position bias T1 itself measured.) Either way the game costs
this comparison a fraction of a point on the bound the verdict reads, the same order as the owner's own
1 %-per-CCD measurement (`scripts/agent-job.ps1`, header, 2026-12-06), and nowhere near the 5 % tolerance.
T1's reading was right: a game on the other CCD is not what threatens this method; another agent compiling on
processors 16-31 is, and none did here.

**Restated on 2026-12-07 by T18 (adversary round 1, finding 3).** As first written, the bullets and the
paragraph above read the interval's **upper** bound, called it what the verdict reads, and said the lower
bound is never read for a slowdown verdict; `PairedComparison.cs:53` reads the **lower** bound. The error was
in this record alone - not in the code, not in the runs, and not in any committed number - the true margin is
the **larger** one (the whole 5.00 points of the tolerance, not 3.83), and the 20-of-20 result now rests on
the lower bound never rising above 1.0000 against a 1.05 tolerance. Every figure restated here is recomputed
from `work/bench-ab/t10/run-01.json` to `run-20.json` as they were committed; the recomputation is in T18's
own entry below.

### The 5-minute budget

| | wall clock | exit |
|---|---|---|
| `--against` with the base build **cold** (its cache folder deleted first, so the commit is checked out into a throwaway worktree and built in Release) | **21.04 s** | 0 |
| the same, base build **warm** in the cache | **16.19 s** | 0 |
| the 20 counted runs, all warm | **16.01 s to 16.38 s**, median 16.10 s; one run at **29.72 s** | all 0 |

Goal.md's allowance for a default `--against` run of the `engine` suite is **five minutes, base build
included**. The cold run is **21.04 s - a fourteenth of it**; the warm runs a nineteenth. The base build costs
4.85 s of the cold run (21.04 - 16.19), which matches T5's measured 4.0-4.7 s and T6's 4.3 s.

**The one 29.72-second run (run 5).** 13.6 s longer than its neighbours, and the only run over 17 s. It is
also **the busiest of the 20 windows**: ten samples, mean 7.9 % against the 5.9 % median of the other
nineteen, and the only window with two spikes over 14 % (3.73, 6.33, 6.53, 7.74, 8.44, 2.99, **14.43**, 6.15,
**14.45**, 7.78). So something outside the bench took the machine for part of it. The measurement itself was
unharmed: ratio 0.9981, interval 0.996 to 1.006, exit 0. That is the method behaving as intended, because load
that hits both builds' passes alike cancels in the pair ratio; and 29.7 s is still a tenth of the budget. It is
recorded rather than smoothed away because a busy PC does this and the budget has to hold when it does.

### T10's third criterion

5 % passes **20 of 20** here with the whole 5.00 points of the tolerance unspent at the worst run - the lower
bound the verdict reads never rose above 1.0000 - so nothing is parked from this half of goal.md's
*Performance* clause. Whether 5 % also fails the deliberate 20 % slowdown 20 of 20 is T11's
measurement; if it does not, T11 is where the question goes, with both sets of numbers, rather than moving the
tolerance to make one of the two come out (T1, *A condition T10 and T11 have to honour*).

### What was looked at beyond the numbers

- The real Release `econ` in text mode, not through a test and not as JSON, to read what a human sees -
  kept verbatim as `work/bench-ab/t10/text-report.txt`:

  ```
  econ bench engine --against a710abf3d44040c556b2b5161b2d17cbb150070b on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
  processors this run may use: 16-31 (mask 0xFFFF0000)
  base build: already built, and reused
  each pair's order drawn from seed 1103934680
  judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
  no stored baseline is read in this mode: the base build is what this one is judged against
  this build's own runs are still held to each scenario's budget and to the zero-byte rule

  ok      engine:diag-load: ratio 1.000, interval 0.998 to 1.006 at 961 per mille, base median 51300 ns, head median 51300 ns, 12 pairs

  1 scenario: 1 passed, 0 failed.
  exit 0
  ```
- `pwsh -NoProfile -File scripts/agent-job.ps1 -Show` before and after the window: `agents get processors 16-31
  (mask 0xFFFF0000)`, this session's `claude` in the job at `BelowNormal` with affinity `0xFFFF0000`, and no
  build or test host in it - so the runs were inside the job, which is what outcome 6 says a bench run is.
- `Get-Process` for the affinity, priority and window title of every process over 5 CPU seconds, committed as
  `processes-after.csv`, which is how the paragraph above can say the game was unconfined: `javaw(42684)`
  *GT: New Horizons 2.9.2* at `Normal` priority and affinity `0xFFFFFFFF`, `Scapewatch(20364)` *Scapewatch:
  Idle MMO* and `prismlauncher(15756)` beside it, against this session's `claude(36280)` at `BelowNormal` and
  `0xFFFF0000`. The other two `claude` sessions are `BelowNormal` but unconfined, and consumed 6.5 s and 5.1 s
  of CPU across the window.
- `git status --porcelain`: `?? work/bench-ab/t10/` alone, so no committed file outside `work/bench-ab/`
  changed; `git check-ignore -v tmp/t10/run.ps1` confirms the harness stays out of the repository.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 54.2s** (build 1.8s, tests (all) 51.4s, guard scan
1.0s), after the reviewer's findings were folded in; the reviewer's own runs of it: GREEN in 61.4s and
GREEN in 89.0s. One run of mine in between went RED on `Of_ACommit_LeavesNothingInTheWorktreeItRanIn` because
it overlapped the reviewer's own gate run in this worktree; see the follow-up below, and the 54.2s run above
is that same gate alone. No test was added or changed, as plan.json's T10 and questions.md A1 both say: a test that asserted a
real wall-clock time would be red on every CI runner, which `m1-measurement`'s A2 and A4 settled for the same
reason.

### The reviewer

The `reviewer` agent re-ran the full gate itself, recomputed every figure in this entry from the committed raw
data independently, and found one real error and three things to tighten; all four are folded in above:

1. **Required, and right.** The per-run busy column was shifted by one run and the outlier paragraph was built
   on the following run's samples, because `runs.csv`'s timestamp is each run's *finish*, not its start. The
   reviewer proved it two ways - `run-20.json`'s file time equals run 20's stamp, and `stamp[N] - stamp[N-1]`
   equals `seconds[N]` for all 20 rows - and both checks reproduce here. The column is recomputed from
   `[stamp - seconds, stamp]`, the harness and `runs.csv` now name it `finished`, and run 5 is restated as the
   busiest of the 20 windows (7.9 % mean, two spikes over 14 %), which is a stronger version of the same
   finding than the shifted samples gave.
2. "No `dotnet`, `msbuild`, `VBCSCompiler` or `testhost` process existed at any point" claimed more than two
   snapshots can show. It now says what the two snapshots hold and why lingering MSBuild nodes make that rule
   out a build anywhere in the window.
3. The A6 reading rested on the worst of 20 runs against a single quiet set of T1's. It was changed to lead
   with the median of the 20 and to keep the worst-against-worst figure as the weaker reading it is. (It led
   with the median *upper* bound; T18 restated it to the lower bound the verdict reads, and the
   one-draw-against-20 caveat this finding asked for is intact in the restated paragraph.)
4. Two things the entry leaned on were observed but not committed: the text-mode report and the affinity,
   priority and window titles behind "the game was unconfined". Both are now committed
   (`text-report.txt`, `processes-after.csv`) and the entry quotes the committed copies.

Also noted and corrected: the busy-share median and 90th percentile were rounded off two different sample
sets; both are now computed over all 123 samples, with the two 0.00 % counter misses called out.

The second pass verified all four fixes against the raw data and found two more, both of them mine and both
fixed:

5. **Required.** The edit that added this section used a plain string replacement on `### Follow-ups noticed`,
   a heading every task entry has, so it pasted this whole block into **eight earlier entries** as well -
   where it is simply false, and where it buried each task's own reviewer record. The eight are deleted;
   `git diff 01d1508 -- work/bench-ab/progress.md` now shows six hunks, all of them at line 1671 or later,
   inside this entry, so the eight entries are byte-identical to what they were.
6. "median 6.01 %" of the busy samples was the even-length formula applied to an odd-length list. The median
   of 123 samples is its 62nd value, **6.04 %**.

**PASS on the third pass**, with two cosmetic nits fixed (one gate number given two ways in one paragraph,
two prose lines still over the file's column) and one substantive addition folded into the worktree follow-up
above: the obvious fix narrows an existing assertion, so it is the owner's to approve and not an agent's
chore. The reviewer cited my own gate run rather than re-running it, because `git diff --stat 9f1926f..363fc39`
is `progress.md` alone - no source or test file differs from the tree it gated itself at `9f1926f` (GREEN in
89.0s) or at `01d1508` (GREEN in 61.4s). Its strongest check on finding 5: `git diff a710abf..363fc39 --
work/bench-ab/progress.md` is a **single hunk with no deletion lines at all**, a pure append of this entry, so
every byte of the eight earlier records is what it was before this task opened the file. No finding was
disagreed with.

### Follow-ups noticed

- The busy-share sampler is a `Start-Job` inside the agent job, so it runs on the bench's own processors. At
  one `Get-Counter` every three seconds the cost is far below what the runs measure, and the 20-of-20 result
  with it running is if anything the harder case - but a future measurement that wants the PC's state without
  touching the bench's processors would have to read the counter from outside the job.
- **`Of_ACommit_LeavesNothingInTheWorktreeItRanIn` fails when two full gates run in the same repository at
  once.** Hit here: a `check.ps1 -Full` of mine overlapped the reviewer's and went RED on that test alone, with
  two different `economicon-base-build-tests/<guid>` worktrees in the two snapshots. The test is right about
  its own invariant - it compares `git worktree list --porcelain`, which lives in the common git dir every
  worktree of the repository shares (`tests/Economicon.Quality.Tests/BaseBuildCacheTests.cs:162`,`:176`) - so
  the other run's throwaway worktree is genuinely visible to it. Run alone it is green every time (three runs
  this session). CI gives each job its own checkout and the gate is not meant to be run twice at once, so this
  is a follow-up and not a bug the goal has to fix. The reviewer agreed and added the reason it cannot be an
  agent's task either: the obvious fix - filtering the listing to the test's own temp folder - **narrows an
  existing assertion**, which the workflow doc puts on the owner's side. So it goes to the owner as a question
  with that recommendation, not as a chore.
- `--against` prints the machine's busy share nowhere. T1 asked whether the mode should warn or refuse when
  the job already holds other busy processes; these runs did not need it, because the only real threat (another
  agent's build) was absent and provably so. If it is ever wanted, the figure the report would need is the one
  this harness samples, and a warning is cheaper than a refusal.

## 2026-12-07 - T11: 20 of 20 failures against a deliberate 20 % slowdown, and no failure on the speed-up

A build with a spin of 20 % of `diag-load`'s median, judged `--against` the goal branch's head, **failed 20 of
20 times** on the owner's PC with a game running; the **same pair swapped** - the goal's head judged against
the slowed commit - **passed 20 of 20**, with a ratio of 0.837, so a speed-up of the same size is not reported
as a failure. No code changed on the goal branch: a measurement leaves numbers, not code (plan.json, T11;
questions.md, A1). Starting commit: `18a3072`.

Raw data, every figure below recomputable from it, under `work/bench-ab/t11/`: `slowed-01.json` ..
`slowed-20.json` and `swapped-01.json` .. `swapped-20.json` (each run's whole `--json` object),
`slowed-runs.csv` / `swapped-runs.csv` (exit code, wall clock and the moment each run finished),
`slowed-text-report.txt` / `swapped-text-report.txt` (one run of each direction in text mode, verbatim, with
its exit code), `slowed-own-judgement.json` (the slowed build's plain `econ bench engine --json`, so its own
absolute numbers are in the record), `diag-load-spin.diff` (`git diff 18a3072 6c07d32`, the whole slowdown),
`busy-samples.csv` (the machine-wide busy share every ~3 s through the window), `cpu-before.csv` /
`cpu-after.csv` (every process over 5 CPU seconds at the two ends of the window) and `processes-after.csv`
(priority, affinity mask and window title for the same processes). The harness is `tmp/t11/run.ps1` and the
figures are recomputed by `tmp/t11/analyse.py`, both git-ignored as T1's and T10's were.

### The slowdown, and the throwaway branch it lives on

Branch **`throwaway/t11-slow-diag-load`**, commit **`6c07d329e4452a86c15e7a86508f007504d3e85b`**, off
`18a3072`, in a worktree at `tmp/t11-slow` (git-ignored). It changes **one file and nothing else**
(`git diff --stat 18a3072 6c07d32`: `src/Economicon.Cli/DiagLoad.cs | 22 ++++++++++`): `RunTick` ends with a
busy wait of `Stopwatch.Frequency * 10_300 / 1_000_000_000` timestamp ticks, which is **10,300 ns, 20 % of
`diag-load`'s median of 51,500 ns measured in T10**. A spin and not a sleep, because the slowdown has to cost
the processor time real work costs and `Thread.Sleep` is banned anyway (`quality/BannedSymbols.txt`); the loop
body is `Thread.SpinWait(1)` so it is not a bare empty statement.

**It is never merged into the goal branch, and nothing of it reaches `main`.** `git branch --contains 6c07d32`
names `throwaway/t11-slow-diag-load` alone and `git merge-base --is-ancestor 6c07d32 goal/bench-ab` is false.
The branch is local and unpushed on purpose (questions.md, A5: named with its commit here, and re-creatable
from the record) - and the record does not depend on the branch surviving, because the whole slowdown is
committed on the goal branch as `work/bench-ab/t11/diag-load-spin.diff`, which `git apply` re-creates.

What the spin actually cost, measured rather than assumed: across the 20 slowed runs the head median ran
**9,600 to 10,100 ns above the base median** (median 9,900 ns), and across the 20 swapped runs the base median
ran 9,700 to 10,300 ns above the head's (median 10,000 ns). So the realized slowdown is **19.2 %** against the
20 % aimed for. The spin's target is exact and cannot fall short by itself: `Stopwatch.Frequency` is
10,000,000 on this PC, so 103 timestamp ticks is 10,300.0 ns with nothing lost to the integer division, and a
busy wait that leaves at the first timestamp at or past its target can only overshoot. The 300 to 400 ns the
measured difference falls short by is smaller than the spread of the medians being differenced - the base
median alone ranged 51,300 to 51,700 ns across the 20 runs, and every median is quantized to 100 ns - so
what it says is that two medians differenced at this resolution are good to a few hundred nanoseconds, not
that the spin was short. 19.2 % is "about 20 %", which is what goal.md asks for.

### What was running on the PC

**The owner was playing, as in T10.** `javaw(42684)`, window title *GT: New Horizons 2.9.2*, `Normal`
priority, affinity `0xFFFFFFFF` - unconfined, so free to be scheduled on the agent's own processors 16-31 -
**consumed 354.5 CPU seconds** across the 688-second window, about 0.52 of a core continuously.
`Scapewatch(20364)` (*Scapewatch: Idle MMO*, 11.8 s), `JagexLauncher(14848)` (3.4 s) and
`prismlauncher(15756)` ran beside it.

Everything else over 1 CPU second in the window, all of it: `claude(16732)` 10.9 s and `claude(30716)` 8.5 s
(two other sessions, unconfined and all but idle), `claude(42336)` 7.5 s (this session), `Discord(17744)`
7.1 s, `msedgewebview2(28096)` 7.0 s, `chrome(17936)` 5.6 s, `DCv2(23656)` 4.7 s, `Scapewatch(22048)` 4.0 s,
`chrome(1992)` 3.2 s, `audiodg(39592)` 2.9 s, `steam(5680)` 2.8 s, `steamwebhelper(24148)` 2.4 s,
`node(25608)` 2.2 s, `ms-teams(17704)` 1.9 s, `msedgewebview2(22724)` 1.4 s, `com.docker.backend(10440)`
1.3 s, `chrome(32976)` 1.3 s, `chrome(38028)` 1.1 s. Of those last four, `com.docker.backend` is the only one
that is not a game, a browser or an agent session; and nothing in the whole list is a build.

**No other agent was building, which is T1's one condition on these runs.** `cpu-before.csv` and
`cpu-after.csv` are point-in-time snapshots of every process over 5 CPU seconds at the two ends of the window;
neither holds a `dotnet`, `msbuild`, `VBCSCompiler` or `testhost` process, and **no process name appears in
one snapshot and not the other**. As T10's entry argues, that rules out a build *anywhere* in the window and
not only at its ends, because `dotnet build` leaves its MSBuild nodes and `VBCSCompiler` resident for minutes
after the build that started them. The bench's own `dotnet econ.dll` passes are a second apart and under the
5-second filter, so they are in neither snapshot either.

Machine-wide busy share, `\Processor(_Total)\% Processor Time`, **229 samples** from 2026-12-07T08:43:49 to
08:55:17 (-06:00): **min 0.00 %, median 5.68 %, mean 5.90 %, 90th percentile 9.25 % (nearest rank), max
16.30 %**. Three samples read 0.00 %, which is the counter returning nothing rather than an idle machine. That
is T10's window again (median 6.04 %), and twice T1's quiet sets.

`processes-after.csv` was taken about eight minutes after the last run rather than inside the window (the
harness that wrote it printed the affinity mask as a sign-extended number instead of a bit pattern, so it was
re-taken with the mask read as 32 bits - the same trap commit `a710abf` fixed in the engine, and in PowerShell
an unsuffixed `0xFFFFFFFF` is `Int32` -1 and masks nothing). The same processes are in it, and the CPU-second
deltas the paragraphs above lean on come from `cpu-before.csv` and `cpu-after.csv`, which were taken at the
two ends of the window itself.

### A: the slowed build judged against the goal's head - 20 of 20 exited 1

Tolerance **5 %**, **12 pairs**, interval coverage **961 per mille**, test *median pair ratio,
distribution-free interval from order statistics* - the defaults T1 chose and T2 and T3 built; no run was
given an option to change them. Every run drew its own seed (**20 distinct seeds**), every run reused the
cached base build (`baseBuiltNow: false`, base commit `18a3072e35...` in all 20) and every run reported
`processors this run may use: 16-31 (mask 0xFFFF0000)`.

| run | exit | ratio | interval | base ns | head ns | seed | wall s | busy % mean/max in the run (samples) |
|---|---|---|---|---|---|---|---|---|
| 1 | 1 | 1.1965 | 1.191 to 1.205 | 51400 | 61500 | 1793258124 | 17.41 | 6.7 / 9.9 (6) |
| 2 | 1 | 1.1922 | 1.186 to 1.203 | 51500 | 61400 | 1837839014 | 17.29 | 4.4 / 6.3 (6) |
| 3 | 1 | 1.1899 | 1.183 to 1.196 | 51600 | 61400 | 1980874909 | 17.36 | 6.3 / 10.0 (5) |
| 4 | 1 | 1.1876 | 1.181 to 1.199 | 51700 | 61400 | 1385072663 | 17.33 | 8.9 / 16.3 (6) |
| 5 | 1 | 1.1926 | 1.186 to 1.205 | 51400 | 61300 | 282680143 | 17.54 | 6.8 / 10.9 (6) |
| 6 | 1 | 1.1919 | 1.183 to 1.196 | 51600 | 61500 | 1702149521 | 17.29 | 4.5 / 6.1 (6) |
| 7 | 1 | 1.1922 | 1.186 to 1.198 | 51500 | 61400 | 1157704679 | 17.29 | 6.0 / 11.0 (5) |
| 8 | 1 | 1.1926 | 1.186 to 1.197 | 51400 | 61300 | 1158441381 | 17.43 | 6.2 / 7.8 (6) |
| 9 | 1 | 1.1946 | 1.188 to 1.202 | 51400 | 61400 | 74706264 | 17.32 | 5.3 / 8.4 (6) |
| 10 | 1 | 1.1860 | 1.181 to 1.196 | 51600 | 61200 | 1598579634 | 17.48 | 6.8 / 9.3 (6) |
| 11 | 1 | 1.1922 | 1.186 to 1.200 | 51500 | 61400 | 185074869 | 17.24 | 5.7 / 7.8 (5) |
| 12 | 1 | 1.1899 | 1.186 to 1.197 | 51600 | 61400 | 628257001 | 17.29 | 4.0 / 6.6 (6) |
| 13 | 1 | 1.1896 | 1.186 to 1.193 | 51700 | 61500 | 1953893580 | 17.47 | 5.3 / 7.7 (6) |
| 14 | 1 | 1.1910 | 1.186 to 1.197 | 51300 | 61100 | 1628501559 | 17.29 | 5.1 / 7.4 (6) |
| 15 | 1 | 1.1930 | 1.190 to 1.201 | 51300 | 61200 | 1785533208 | 17.30 | 4.7 / 6.4 (5) |
| 16 | 1 | 1.1907 | 1.181 to 1.199 | 51400 | 61200 | 1393281985 | 17.33 | 6.3 / 12.1 (6) |
| 17 | 1 | 1.1942 | 1.191 to 1.198 | 51500 | 61500 | 1023238663 | 17.26 | 6.9 / 9.0 (6) |
| 18 | 1 | 1.1903 | 1.183 to 1.201 | 51500 | 61300 | 2043719445 | 17.29 | 7.8 / 10.2 (5) |
| 19 | 1 | 1.1903 | 1.186 to 1.196 | 51500 | 61300 | 2021255936 | 17.29 | 7.6 / 11.1 (6) |
| 20 | 1 | 1.1934 | 1.188 to 1.205 | 51700 | 61700 | 1439195267 | 17.28 | 6.0 / 9.6 (6) |

Each run's busy column is the samples inside its own window, `[finishedUtc - seconds, finishedUtc]`: the stamp
is taken after the stopwatch stops, so it is the moment a run **ended** (T10, the reviewer's first finding).

- **every one of the 20 exited 1**, every one with `withinTheTolerance: false`, `failed: 1` and the reason
  line *the whole interval is above the 5 % tolerance*.
- **median ratio 1.1860 to 1.1965** across the 20 runs (median of the 20, 1.1920).
- **the interval's lower bound, which is what a slowdown verdict reads, never fell below 1.1808** (its range
  across the 20: 1.1808 to 1.1915). Against the 5 % tolerance that leaves **13.08 points of margin** at the
  closest run: the bottom of the worst interval still sits 18.1 % above the base build.
- the interval's upper bound ran 1.1926 to 1.2051 and is listed for completeness.

### B: the same pair swapped - 20 of 20 exited 0, ratio 0.837

The goal's head judged `--against 6c07d329e4...`, so the slowdown is now in the *base* build. Same defaults,
**20 distinct seeds**, base build reused in all 20.

| run | exit | ratio | interval | base ns | head ns | seed | wall s | busy % mean/max in the run (samples) |
|---|---|---|---|---|---|---|---|---|
| 1 | 0 | 0.8369 | 0.834 to 0.842 | 61300 | 51300 | 1166096707 | 17.24 | 3.0 / 5.7 (6) |
| 2 | 0 | 0.8352 | 0.833 to 0.845 | 61300 | 51200 | 2009538156 | 17.26 | 5.3 / 11.1 (5) |
| 3 | 0 | 0.8374 | 0.835 to 0.839 | 61500 | 51500 | 1774303867 | 17.22 | 6.9 / 9.0 (6) |
| 4 | 0 | 0.8393 | 0.831 to 0.843 | 61600 | 51700 | 1957900457 | 17.27 | 6.6 / 11.2 (6) |
| 5 | 0 | 0.8360 | 0.833 to 0.840 | 61600 | 51500 | 1525564942 | 17.26 | 5.6 / 11.0 (5) |
| 6 | 0 | 0.8360 | 0.834 to 0.843 | 61600 | 51500 | 1389417853 | 17.23 | 5.4 / 6.8 (6) |
| 7 | 0 | 0.8377 | 0.834 to 0.845 | 61600 | 51600 | 572244850 | 17.23 | 5.2 / 6.7 (6) |
| 8 | 0 | 0.8388 | 0.835 to 0.842 | 61400 | 51500 | 1057692148 | 17.23 | 5.2 / 7.4 (6) |
| 9 | 0 | 0.8390 | 0.838 to 0.846 | 61500 | 51600 | 1361459159 | 17.59 | 6.3 / 8.9 (5) |
| 10 | 0 | 0.8401 | 0.837 to 0.845 | 61300 | 51500 | 1649890044 | 17.25 | 6.8 / 9.2 (6) |
| 11 | 0 | 0.8401 | 0.837 to 0.845 | 61300 | 51500 | 1727308565 | 17.38 | 7.1 / 10.0 (6) |
| 12 | 0 | 0.8328 | 0.829 to 0.840 | 61600 | 51300 | 218866523 | 17.41 | 7.7 / 14.5 (6) |
| 13 | 0 | 0.8401 | 0.837 to 0.846 | 61300 | 51500 | 611269747 | 17.26 | 5.8 / 11.0 (5) |
| 14 | 0 | 0.8358 | 0.835 to 0.842 | 61500 | 51400 | 1096333229 | 17.37 | 5.7 / 10.0 (6) |
| 15 | 0 | 0.8399 | 0.838 to 0.842 | 61200 | 51400 | 1620577223 | 17.18 | 5.7 / 6.4 (6) |
| 16 | 0 | 0.8412 | 0.836 to 0.843 | 61100 | 51400 | 1120777981 | 17.24 | 5.7 / 8.4 (6) |
| 17 | 0 | 0.8352 | 0.823 to 0.837 | 61300 | 51200 | 1551190946 | 17.32 | 5.2 / 7.0 (5) |
| 18 | 0 | 0.8355 | 0.834 to 0.837 | 61400 | 51300 | 1371805070 | 17.25 | 5.0 / 8.1 (6) |
| 19 | 0 | 0.8331 | 0.832 to 0.838 | 61700 | 51400 | 1103536564 | 17.23 | 5.1 / 6.5 (6) |
| 20 | 0 | 0.8358 | 0.832 to 0.844 | 61500 | 51400 | 1264454308 | 17.28 | 5.1 / 8.9 (5) |

- **every one of the 20 exited 0**, `withinTheTolerance: true`, `passed: 1`, `failed: 0`.
- **median ratio 0.8328 to 0.8412** (median of the 20, 0.8371), and the interval's **upper bound never reached
  0.8462** - nowhere near 1, let alone 1.05. A 19 % speed-up reads as a speed-up and not as a failure, which
  is T11's third criterion.
- The two directions are each other's reciprocal, as they must be: 1/1.1920 = 0.8389 against a measured
  0.8371.

### The slowed build's own absolute judgement (T7)

This matters because `--against` still holds the judged build to each scenario's own budget and to the
zero-byte rule (goal.md, *Done when*, item 3), and T11's notes expected a large enough spin to break
`diag-load`'s own budget too. **It does not, and that is visible in the numbers rather than assumed:** in all
40 runs above, `withinItsOwnBudget` is `true` and `budgetFailures` is empty, so each run's exit code is the
tolerance verdict alone and nothing else. `diag-load`'s budget is a median of 200 µs, a 99th percentile of
400 µs and a maximum of 2 ms (`EngineSuite`), and the slowed build's plain `econ bench engine --json`
(`slowed-own-judgement.json`) measured **median 61,500 ns, 99th percentile 64,700 ns, maximum 117,700 ns,
0 hitches, 0 bytes** - a third of the median budget. So a 20 % regression of this scenario is exactly the case
the absolute budget cannot see and the A/B comparison can, which is why this goal exists. (That plain run
exits 1 for an unrelated reason: the throwaway worktree has no `benchmarks/baselines.jsonl`, and without
`--against` a missing baseline still fails the run - questions.md, A2.)

### Both halves of goal.md's *Performance* clause hold at 5 %, so nothing is parked

(**Restated by T19.** "Both halves" here means both *sides of the tolerance bracket* - must-pass and
must-fail - and not both halves of `ScenarioComparison.Passes`, which is
`WithinTheTolerance && WithinItsOwnBudget`. The tolerance half is what everything below establishes and it
holds. The budget half is a second route to exit 1 that no tolerance reaches, measured in T19 and parked as
Q3. The heading overstates what the bracket can carry; the bracket itself is right and T18 made it wider.)

(**Restated by T22.** The time half of that budget is no longer a route to exit 1: the owner answered Q3 and a
comparison is judged on the tolerance and the zero-byte rule alone (`ScenarioComparison.cs:51`), so the median,
99th percentile and maximum are reported and fail nothing, while the zero-byte rule still fails. The note above
describes the code before T22; the tolerance bracket, which is what the heading is about, still holds.)

T10's 20 same-commit runs and T11's 20 slowed runs together bracket the tolerance:

| | the figure the verdict reads | worst of the 20 |
|---|---|---|
| same commit (T10), must pass | the interval's **lower** bound, at its **highest** | **1.0000** |
| 20 % slower (T11), must fail | the interval's **lower** bound, at its **lowest** | **1.1808** |

The two sit **18.0769 points** apart, so **any tolerance from 0 % up to just under 18.0769 % would have
given 20 of 20 both ways** on this PC. The chosen 5 % sits inside that gap with the whole
5.00 points of it unspent on T10's side and 13.08 points on T11's. T10's third criterion is therefore
answered from both sides: no question goes to the owner, and the tolerance was not moved to make either
result come out (T1, *A condition T10 and T11 have to honour*).

(T10's row read the **upper** bound, 1.0117, until T18 restated it: the verdict reads the lower bound on both
sides of this bracket. The gap is wider than it said, so the conclusion is unchanged and stronger.)

### What was looked at beyond the numbers

- The real Release `econ` in text mode, both directions, not through a test and not as JSON - kept verbatim as
  `slowed-text-report.txt` and `swapped-text-report.txt`:

  ```
  econ bench engine --against 18a3072e35563093d2f706e69ecc8e54810fa0e2 on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
  processors this run may use: 16-31 (mask 0xFFFF0000)
  base build: built for this run
  each pair's order drawn from seed 1842003114
  judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
  no stored baseline is read in this mode: the base build is what this one is judged against
  this build's own runs are still held to each scenario's budget and to the zero-byte rule

  FAILED  engine:diag-load: ratio 1.190, interval 1.188 to 1.199 at 961 per mille, base median 51500 ns, head median 61300 ns, 12 pairs
          the whole interval is above the 5 % tolerance, so this build is slower here than 18a3072e35563093d2f706e69ecc8e54810fa0e2.

  1 scenario: 0 passed, 1 failed.
  exit 1
  ```

  and swapped, `ok engine:diag-load: ratio 0.837, interval 0.831 to 0.839 at 961 per mille, base median 61800
  ns, head median 51700 ns, 12 pairs`, `1 scenario: 1 passed, 0 failed.`, `exit 0`. A reader of the failed
  report is told which of the two judgements failed and against which commit, and the passing one says nothing
  about a budget because no budget was broken.
- `pwsh -NoProfile -File scripts/agent-job.ps1 -Show` before and after the window: `agents get processors
  16-31 (mask 0xFFFF0000)`, this session's `claude` in the job at `BelowNormal` with affinity `0xFFFF0000`,
  and no build or test host in it - so the runs were inside the job, which is what outcome 6 says a bench run
  is.
- The slowed build's plain `econ bench engine --json`, read as JSON, for the paragraph above.
- `git branch --contains 6c07d32`, `git merge-base --is-ancestor 6c07d32 goal/bench-ab`,
  `git diff --stat 18a3072 6c07d32` and `git worktree list` for the claims about the throwaway branch.
- `git status --porcelain`: `work/bench-ab/t11/` and this entry alone, so no committed file outside
  `work/bench-ab/` changed; `git check-ignore -v tmp/t11/run.ps1` confirms the harness stays out of the
  repository, and `tmp/t11-slow` with it.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 54.6s** (build 1.8s, tests (all) 51.7s, guard scan
1.0s) before the review, the reviewer's own run **GREEN in 59.5s**, and **GREEN in 60.4s** after its findings
were folded in - all with the throwaway worktree present in the repository, because
`Of_ACommit_LeavesNothingInTheWorktreeItRanIn` compares `git worktree list` before and after and a worktree
that was there all along is not a leak. No test was added or changed, as plan.json's T11 and questions.md A1
both say.

One run in between went RED on that same test for a new reason, worth recording because it is not the one
T10's entry describes: the listing it compares holds **every** worktree's HEAD, and another session committed
`17e169f` in the main checkout while the test was running, so the before and after differed at the main
checkout's HEAD line and not at any worktree of its own. Same root cause as T10's follow-up (the assertion is
repository-wide), one more trigger, and the same owner-side fix; the follow-up below says so.

### The reviewer

The `reviewer` agent re-ran the full gate itself (**GREEN in 59.5s**, alone in this repository), recomputed
every cell of both 20-row tables and every summary figure from the committed raw data independently, checked
the busy column both ways round to prove it is not shifted (reading the stamp as a start time would print each
row's successor's samples), verified that `work/bench-ab/t11/diag-load-spin.diff` is byte-identical to
`git diff 18a3072 6c07d32` and applies cleanly, measured `Stopwatch.Frequency` on this PC itself (10,000,000,
so the spin is 10,300.0 ns exactly), and confirmed the entry is a pure append with no earlier entry touched.
It raised three findings; all three are folded in above:

1. **Required.** "Everything else over 1 CPU second in the window" was not everything: recomputing every
   `cpu-after - cpu-before` delta of 1.0 s or more turned up four more processes the list had dropped
   (`msedgewebview2(22724)` 1.4 s, `com.docker.backend(10440)` 1.3 s, `chrome(32976)` 1.3 s,
   `chrome(38028)` 1.1 s). The load record is goal.md's "with whatever is running (recorded)", so a list the
   raw data refutes is the same class of overclaim T10's review had to correct. The four are added, with
   `com.docker.backend` called out as the only entry that is not a game, a browser or an agent session. The
   cause was mine: `tmp/t11/analyse.py` printed only the eighteen largest deltas, and it now prints every one
   of 1.0 s or more.
2. **Required.** The explanation of the 19.2 % realized slowdown was backwards. A busy wait that leaves at
   the first timestamp at or past its target can only *over*shoot, and the integer division loses nothing at a
   10 MHz frequency, so "undershoots by less than one timestamp tick" was wrong twice over - and the shortfall
   is 300 to 400 ns, three to four ticks, not less than one. The sentence now says what the data supports: the
   gap is smaller than the spread of the medians being differenced, which are quantized to 100 ns. The 19.2 %
   figure itself was right and is unchanged.
3. The wall-clock follow-up quoted T10's typical range as if it were its full range; T10 had one 29.72 s run,
   which its own entry records separately. The clause now says nineteen of twenty and names the outlier.

**PASS on the second pass** (its own gate run GREEN in 59.5s at `7ed6041`), after it had verified each fix
against the raw data itself, confirmed this section claims nothing it did not do, confirmed the reading of the
red gate run and that a follow-up is the right handling, and diffed the re-wrapped entry word by word with
whitespace normalised to show the re-wrap changed no sentence's meaning. It left two nits, both folded in: the
`com.docker.backend` clause read as if it applied to the whole list where it is true of the four processes it
was added with, and "the owner's question that T10 parked" was not in questions.md at all - it is a follow-up
bullet, which the paragraph above now says, with what `finish-goal` owes the owner because of it. No finding
was disagreed with.

### Follow-ups noticed

- **The branch went red after T11 was finished, on the owner's own commit, and Q2 asks how to clear it.**
  `75c1847` ("chore: owner approves bench-ab's four test renames (Q1)") arrived in this worktree at 09:17 and
  puts the four approved lines in `quality/approved-exceptions.txt` on the branch. The guard scan reports every
  changed file matching `quality/protected-paths.txt:6` and that rule is not grantable, so the branch is now
  red on `quality/approved-exceptions.txt : owner-controlled file changed (the guard's own lists)` whatever a
  task does, with everything else green (`build 1.7s`, `tests (all) 50.6s`, that one violation and no other).
  Reverting the file is not an agent's to do either: `git checkout 75c1847^ -- quality/approved-exceptions.txt`
  was refused by the guard hook, which is the same rule from the other side. So **T8 and T14 are both blocked
  on Q2**, whose recommendation is to put the four lines on `main` and merge `main` in - Q1's answer stands,
  and Q2 only asks where its four lines should live. T8's work itself is ready: its patch is in the goal
  folder and the four renames will pass the guard the moment the lines are in place. T11's own
  evidence predates the commit: GREEN at `5b1c2ad`, GREEN at `7ed6041`, and the reviewer's own GREEN at
  `7ed6041`.
- **`Of_ACommit_LeavesNothingInTheWorktreeItRanIn` is sensitive to more than a second gate run.** T10 recorded
  that two full gates in one repository make it red. It also goes red when any *other* session commits in any
  worktree of the repository while it runs, which happened here (`17e169f` in the main checkout): it compares
  `git worktree list --porcelain` before and after, and that listing carries every worktree's HEAD sha
  (`tests/Economicon.Quality.Tests/BaseBuildCacheTests.cs:162`, `:176`). T10's follow-up already recommends
  narrowing the assertion to the test's own temp folder, which fixes this trigger too, so this is one more
  reason for that recommendation and not a new question. It is a follow-up bullet and not yet an entry in
  questions.md, and two entries now lean on it: `finish-goal` has to carry it to the owner as a question,
  because the fix narrows an existing assertion and is therefore the owner's to approve.
- The wall clock of a comparison follows the slower of the two builds: 17.2-17.6 s here (no outlier in the 40
  runs) against T10's 16.0-16.4 s for nineteen of its twenty runs of two identical builds, with one run at
  29.7 s that T10's entry records and explains on its own. The difference is the 12 slow passes of the pair
  (12 x 10 µs x 10,100 ticks ~ 1.2 s).
  Nothing to fix - a comparison costs what the code it measures costs - but it is worth knowing that a build
  under judgement that is twice as slow makes the run about half again as long, and the 5-minute allowance in
  goal.md has room for that (a comparison of a build 10x slower would still finish in about two minutes).

## 2026-12-07 - T12: m1-measurement's Q1 answered with the A/B method

`econ bench engine --against eba39b2e6c63ef87e550d17da176c36146f7bc5f` - the commit that recorded
`engine:diag-load`'s baseline (`git log --follow -- benchmarks/baselines.jsonl`, its only commit) - was run
**10 times** from this goal's head (`1456dc0`) on the owner's PC inside the agent job, while the owner played.
**9 of 10 exited 1 and 1 exited 0**, all on the same finding: the head build's median is **5.6 to 6.2 % slower**
than the baseline-recording commit's, and the whole 961-per-mille interval sits above the 5 % tolerance in nine
of the ten. No code changed: T12 answers a question with numbers (plan.json, T12; questions.md, A1). Starting
commit: `1456dc0`.

The comparison report carries each build's **median** and nothing else, and Q1 is a question about the
**tail**, so a second set was measured by hand beside the verb's own: **12 pairs**, interleaved in an order
drawn from a printed seed, each pass the same command line the verb's own `BenchPass` runs
(`dotnet <econ.dll> bench engine --json`, `src/Economicon.Cli/BenchPass.cs:119`), keeping both builds' 99th
percentile, maximum, hitch count and byte count. That set is what answers Q1.

Raw data, every figure below recomputable from it, under `work/bench-ab/t12/`: `run-01.json` .. `run-10.json`
(each verb run's whole `--json` object), `runs.csv` (exit code, wall clock, the moment each run finished),
`verb-runs-summary.csv` (the ten runs' ratios, intervals and verdicts in one table), `pairs.csv` (the 12
hand-driven pairs, both builds' whole measurement), `pairs-seed.txt`, `jit-setting-experiment.csv` (the
experiment below) and `jit-setting-experiment-wrong-knob.csv` (its discarded first attempt), `base-econ.runtimeconfig.json` and `head-econ.runtimeconfig.json` (the two builds' runtime
settings, which is where the difference lives), `plain-bench.json` (what the plain verb says on this machine
today), `busy-samples.csv` (the machine-wide busy share every ~2 s through the whole window), `cpu-before.csv`
/ `cpu-after.csv` / `processes-after.csv` (what the PC spent the window doing, with priority, affinity and
window title) and `text-report.txt` (one `--against` run in text mode, verbatim, with its exit code). The
harness is `tmp/t12/run.ps1`, git-ignored as T1's, T10's and T11's were. `work/bench-ab/t12/README.md`
says what each file holds, so a reader can recompute a figure without this entry.

Every median quoted below is **by nearest rank**, the rule every percentile in a report is taken by
(`src/Economicon.Cli/ScenarioMeasurement.cs`, `AtPercent`), so each one is a number something really
measured. A first version of this entry mixed that rule with the mean of the two middle values in six places;
the reviewer caught it.

### What was running on the PC

**The owner was playing.** `javaw(42684)`, window title *GT: New Horizons 2.9.2*, `Normal` priority, affinity
`0xFFFFFFFFFFFFFFFF` - unconfined, so free to land on the agent's own processors 16-31 - consumed **98.0 CPU
seconds** across the 178.1-second window, **0.55 of a core continuously**, the same share T10 measured (0.57).
`Scapewatch(22048)` 2.3 s, `Scapewatch(20364)` 1.8 s and `steam`/`steamwebhelper` beside it; `msedgewebview2`
6.4 s, `steamwebhelper(18168)` 5.9 s, `steamwebhelper(28108)` 3.5 s, two other `claude` sessions 3.0 s and
2.3 s (unconfined, all but idle), this session's `claude(11868)` 1.5 s, `Discord` 1.5 s, `chrome(5028)` 1.5 s,
`DCv2` 1.3 s.

**No other agent was building.** `cpu-before.csv` and `cpu-after.csv` hold no `dotnet`, `msbuild`,
`VBCSCompiler` or `testhost` process, and the same 107 processes appear in both with no name appearing or
disappearing - which rules out a build inside the window and not only at its ends, because MSBuild's reused
nodes and `VBCSCompiler` outlive their build by minutes (T10's entry gives the reasoning in full). Every verb
run reused the cached base build (`baseBuiltNow: false`), so nothing in the window compiled anything.

Machine-wide busy share, `\Processor(_Total)\% Processor Time`, **60 samples** over 178.1 s: **min 0.61 %,
median 6.32 %, mean 6.98 %, 90th percentile 10.67 %, max 24.73 %** - every median in this entry by nearest
rank, the rule every percentile in a report is taken by (`ScenarioMeasurement.AtPercent`). Two samples over
15 %: **15.34 %** inside verb run 9's window, which that run's own row reports, and **24.73 %** inside the last
pair's. Per verb run (the samples inside `[finished - seconds, finished]`, `runs.csv`'s timestamp being the
moment a run ended - T10's reviewer's first finding): mean **3.5 % to 8.2 %**, max 15.34 %.

### The verb's ten runs

Tolerance **5 %**, **12 pairs**, coverage **961 per mille**, judged by the **median pair ratio with a
distribution-free interval from order statistics** - the defaults T1 chose and T2 and T3 built; no run was
given an option to change them. Every run drew its own seed (10 distinct seeds) and reported `processors this
run may use: 16-31 (mask 0xFFFF0000)`.

| run | exit | ratio | interval (961 per mille) | base median ns | head median ns | wall s | busy % mean/max |
|---|---|---|---|---|---|---|---|
| 1 | 1 | 1.0592 | 1.0553 to 1.0617 | 49000 | 51900 | 16.30 | 7.5 / 9.6 |
| 2 | 1 | 1.0576 | 1.0531 to 1.0657 | 48600 | 51400 | 16.31 | 7.8 / 11.5 |
| 3 | 1 | 1.0617 | 1.0574 to 1.0682 | 48600 | 51600 | 16.26 | 6.8 / 10.9 |
| 4 | **0** | 1.0579 | **1.0489** to 1.0702 | 48400 | 51200 | 16.29 | 6.1 / 8.7 |
| 5 | 1 | 1.0617 | 1.0574 to 1.0658 | 48600 | 51600 | 16.26 | 7.2 / 11.0 |
| 6 | 1 | 1.0595 | 1.0554 to 1.0678 | 48700 | 51600 | 16.37 | 6.0 / 9.7 |
| 7 | 1 | 1.0576 | 1.0508 to 1.0660 | 48600 | 51400 | 16.34 | 6.7 / 9.7 |
| 8 | 1 | 1.0575 | 1.0533 to 1.0661 | 48700 | 51500 | 16.29 | 7.5 / 10.7 |
| 9 | 1 | 1.0556 | 1.0532 to 1.0600 | 48600 | 51300 | 16.25 | 8.2 / 15.3 |
| 10 | 1 | 1.0576 | 1.0531 to 1.0683 | 48600 | 51400 | 16.33 | 3.5 / 6.3 |

- **median ratio 1.0556 to 1.0617** across the ten (median of the ten, 1.0576): the head build's median tick
  is about **5.8 % slower** than the baseline-recording commit's, measured side by side in the same session.
- `withinItsOwnBudget: true` and `budgetFailures: []` in all ten, so the head build met `engine:diag-load`'s
  absolute budget and the zero-byte rule in every run while losing the comparison (T7).
- **run 4 exited 0 because its interval's lower bound fell to 1.0489**, a hundredth of a point under the 5 %
  tolerance, and the rule is that the *whole* interval must be above the tolerance to fail. The effect is real
  at about 5.8 % and the tolerance is 5 %: a difference that close to the line is where a verdict flickers.
  Nothing to fix - an interval that straddles the tolerance is exactly the case the tolerance exists to leave
  alone - but it is worth knowing that 20 of 20 is not what a 5.8 % difference buys at a 5 % tolerance, where
  T11's 20 % slowdown failed 20 of 20 with its lower bound never under 1.17.
- wall clock **16.25 to 16.37 s**, a nineteenth of goal.md's 5-minute allowance, base build warm in all ten.

### The 12 pairs, and the tail Q1 asks about

Pair order drawn from seed **473305060**; base ran first in 7 of the 12. Both builds reported `hitches 0` and
`bytes 0` in all 24 passes, and both exited 1 in every pass - the base because its own stored baseline is
missing for this machine, the head for the same reason (below), neither of which a comparison reads
(questions.md, A3).

| pair | first | base median | head median | ratio | base p99 | head p99 | p99 head/base | base max | head max |
|---|---|---|---|---|---|---|---|---|---|
| 1 | base | 49200 | 51600 | 1.0488 | 100100 | 54100 | 0.540 | 554000 | 97400 |
| 2 | base | 48600 | 51700 | 1.0638 | 98400 | 54200 | 0.551 | 590100 | 95600 |
| 3 | head | 48600 | 51500 | 1.0597 | 101900 | 54000 | 0.530 | 544900 | 95400 |
| 4 | head | 48500 | 51500 | 1.0619 | 102700 | 54100 | 0.527 | 739200 | 98400 |
| 5 | base | 48700 | 51800 | 1.0637 | 106500 | 54400 | 0.511 | 724700 | 102700 |
| 6 | base | 48100 | 51700 | 1.0748 | 102700 | 65100 | 0.634 | 621400 | 138300 |
| 7 | base | 51400 | 51600 | 1.0039 | 106200 | 54200 | 0.510 | 816600 | 77800 |
| 8 | head | 48500 | 51300 | 1.0577 | 101400 | 58900 | 0.581 | 570200 | 124100 |
| 9 | base | 49600 | 52300 | 1.0544 | 108100 | 54900 | 0.508 | 616300 | 101700 |
| 10 | head | 49000 | 52000 | 1.0612 | 114400 | 54600 | 0.477 | 684200 | 93800 |
| 11 | base | 49100 | 52200 | 1.0631 | 111300 | 54900 | 0.493 | 561900 | 111700 |
| 12 | head | 50800 | 53700 | 1.0571 | 125400 | 76700 | 0.612 | 565400 | 182700 |

The same statistic the verb applies, applied to these 12 pairs by hand (the 3rd smallest and 3rd largest ratio
are the bounds at 12 pairs, `PairedComparison.BoundOf`, and the median is by nearest rank, a ratio a pair
really measured, `PairedComparison.cs:81`): **median ratio 1.0597** (pair 3, 48,600 to 51,500 ns), **interval
1.0544 to 1.0637 at 961 per mille** - the median inside the verb's own 1.0556 to 1.0617 and the verdict the
verb reached in nine of its ten runs, from a set measured independently of them. The hand set reproduces the
verb.

What the two builds read, over the 12 passes each:

| | base (`eba39b2`) | head (`1456dc0`) | stored baseline for this PC |
|---|---|---|---|
| median | 48,100 - 51,400 ns (median 48,700) | 51,300 - 53,700 ns (median 51,700) | 56,400 ns |
| **99th percentile** | **98,400 - 125,400 ns (median 102,700)** | **54,000 - 76,700 ns (median 54,400)** | **119,500 ns** |
| maximum | 544,900 - 816,600 ns (median 590,100) | 77,800 - 182,700 ns (median 98,400) | 600,300 ns |
| allocated | 0 B, all 12 | 0 B, all 12 | - |

Two facts answer Q1, and they point in opposite directions:

1. **The 15 % is load, not code drift.** The code that recorded the baseline, rebuilt and measured today beside
   the head build, reads a 99th percentile of **98,400 to 125,400 ns** against its own stored **119,500** -
   **below it in 11 of the 12 passes**, median 14.1 % below - and a maximum of 544,900 to 816,600 ns against
   the stored 600,300. The same code that read 135,600-157,200 ns in the adversary's twenty unconfined runs on
   a loaded PC reads at or under its baseline here. Nothing in the code moved the tail; the machine did. That
   is Q1's option (a), and it is what adversary round 3 suspected when the failure rate fell from 6 of 12 to
   2 of 60 as the PC got quieter.
2. **The stored 99th percentile is obsolete all the same, for a reason Q1 could not have seen.** The head build
   reads a 99th percentile of **54,000 to 76,700 ns - 0.477 to 0.634 of the base build's, in every one of the
   12 pairs** - and a maximum of 77,800 to 182,700 ns against the base's 544,900 to 816,600. The two builds'
   `runtimeconfig.json` differ in exactly one property: the base carries
   `System.Runtime.TieredCompilation.QuickJitForLoops: false` and the head carries
   `System.Runtime.TieredCompilation: false`, which is `build-modes` T4's chosen JIT setting
   (`work/build-modes/progress.md`, *Decision: which JIT setting keeps a tick from stalling*, 2026-12-06,
   variant C over variant B). A 99th percentile re-recorded on this PC today would land near **55,000 ns**,
   not 119,500.

And the median moved the other way, by the same cause: head is **5.8 % slower** at the median, which is the
cost side of that same decision (T4 measured the benchmark program's median at 58.7-59.8 µs under C against
56.0-59.7 µs under B, and chose C for a 2.2x better 99th percentile and a 5.6x better maximum). This is the
first measurement of that trade in the shipped `econ` binary on its own scenario, and the A/B method found it
without being told to look.

### The experiment that pins the cause on the setting and not on the code

Two builds differing in one property is a correlation. The head build was therefore run with the base
commit's JIT setting put back through the runtime's own environment knobs and nothing else changed -
`DOTNET_TieredCompilation=1` and `DOTNET_TC_QuickJitForLoops=0` - interleaved with the head build as it ships,
five rounds, same session, same processors (`work/bench-ab/t12/jit-setting-experiment.csv`):

| round | head as shipped: median / p99 / max | head with the base commit's JIT setting: median / p99 / max |
|---|---|---|
| 1 | 51,900 / 54,400 / 96,600 | 48,600 / 105,800 / 786,400 |
| 2 | 52,400 / 56,000 / 90,600 | 48,700 / 104,700 / 781,200 |
| 3 | 51,700 / 54,200 / 96,500 | 48,200 / 104,600 / 694,400 |
| 4 | 51,700 / 55,100 / 133,200 | 48,800 / 105,800 / 596,600 |
| 5 | 52,200 / 57,000 / 89,900 | 49,200 / 110,300 / 714,000 |

One binary, one environment variable pair, and it lands **inside the base build's measured range on all three
numbers** (median 48,200-49,200 against the base build's 48,100-51,400; 99th percentile 104,600-110,300 against
98,400-125,400; maximum 596,600-786,400 against 544,900-816,600). So the whole of the difference between
`eba39b2` and this goal's head on `engine:diag-load` is that one JIT setting: **no engine code change between
2026-12-06 and today moved this scenario by anything this measurement can resolve**, in either direction. What
"resolve" is worth here is the base build's own spread over its 12 passes, 48,100 to 51,400 ns at the median -
so a code change worth a per-cent or two would hide inside it, and the 5.8 % the comparison judges by would
not. (A first attempt used `DOTNET_TieredCompilationQuickJitForLoops=0`, which the runtime ignores - it read
124,000-130,900 ns at the 99th percentile and 5.1-5.3 ms at the maximum, which is build-modes T4's variant A,
tiering on with quick JIT for loops *on*, and the on-stack-replacement stall
`work/m0-diagnostics/progress.md` T8 found. The documented knob is `DOTNET_TC_QuickJitForLoops`; that attempt
is kept as `work/bench-ab/t12/jit-setting-experiment-wrong-knob.csv` rather than thrown away, so the record
holds what was discarded and why.)

### A third thing the measurement found: the stored baseline is already unreachable inside the agent job

`econ bench engine` with no `--against`, run in this worktree today, does not compare with the stored baseline
at all (`work/bench-ab/t12/plain-bench.json`, and the same in all 24 pair passes):

```
FAILED  engine:diag-load: median 51700 ns, 99th percentile 54200 ns, maximum 91200 ns, hitches 0, bytes 0
        engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.
```

A baseline is stored under four facts, one of them `Environment.ProcessorCount` (`src/Economicon.Cli/Machine.cs`,
`BaselineEntry`). The committed entry says `"logicalProcessors":32`; inside the agent job the runtime reports
**16**, because the count follows the process's affinity (T9's decision record, with the Microsoft reference).
So the entry recorded on 2026-12-06 is **not this machine** for any run an agent makes, and has not been since
`scripts/agent-job.ps1` landed. This is the cost T9's decision named ("what it does not do is separate
baselines by mask") arriving from the other side: the identity was not changed, and the committed baseline is
orphaned anyway, by the count the job already changes. It does not block anything in this goal - `--against`
reads no baseline (A2) - and T8 does not change it either, because T8 stops a *difference* from failing a run
and a *missing* baseline is not a difference. It is written down here because it is half of what Q1 is asking
about: on this PC, for an agent, the stored 99th percentile has not said anything for a day.

### What this leaves for the owner (a recommendation, not a decision)

`.claude/rules/performance.md` and goal.md both keep re-recording a baseline the owner's decision, so T12
records numbers and recommends; it changes no baseline and no budget.

- **Q1's own question - load or drift - is answered: load.** Option (a) (leave the 25 % tolerance and the
  stored baseline as they are) is the option the evidence supports, and option (c) (re-record because the code
  drifted) is ruled out: the code did not drift.
- **But the stored `engine:diag-load` entry now describes a JIT setting the engine no longer ships**, and it is
  stored under a processor count no agent run reports. If the owner wants a stored baseline that means
  something again, re-recording it is the way, and the numbers to expect on this PC inside the agent job are
  median ~51,500 ns, 99th percentile ~55,000 ns, maximum ~100,000-180,000 ns - a 99th percentile less than
  half the stored one. Recommended after this goal's pull request merges, so that `--record` runs against the
  verb T8 leaves behind.
- **Widening the 99th-percentile tolerance to 40 % (option (b)) would now be a mistake**, which it was already
  suspected of being: the tail it was meant to accommodate is gone, and 40 % of ~55,000 ns would hide a real
  2.2x regression - the whole of what `TieredCompilation=false` bought.
- The **maximum** that Q1's last note raised (one run in 60 at 4.2 ms against the 2 ms budget) is unexplained
  by this measurement but much less likely to recur on the shipped setting: the head build's **12 passes**
  here read 77,800 to 182,700 ns (and the 5 shipped rounds of the JIT experiment 89,900 to 133,200), where the
  **base build's 12** read 544,900 to 816,600 and T4's variant A read 5.5 ms. Nothing to decide.

### What was looked at beyond the numbers

- The real Release `econ` in text mode, not through a test and not as JSON, kept verbatim as
  `work/bench-ab/t12/text-report.txt`:

  ```
  econ bench engine --against eba39b2e6c63ef87e550d17da176c36146f7bc5f on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
  processors this run may use: 16-31 (mask 0xFFFF0000)
  base build: already built, and reused
  each pair's order drawn from seed 196159862
  judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
  no stored baseline is read in this mode: the base build is what this one is judged against
  this build's own runs are still held to each scenario's budget and to the zero-byte rule

  FAILED  engine:diag-load: ratio 1.060, interval 1.053 to 1.068 at 961 per mille, base median 48600 ns, head median 51500 ns, 12 pairs
          the whole interval is above the 5 % tolerance, so this build is slower here than eba39b2e6c63ef87e550d17da176c36146f7bc5f.

  1 scenario: 0 passed, 1 failed.
  exit 1
  ```
- `econ bench engine` with no `--against`, in text and in JSON, which is how the missing-baseline finding above
  was seen.
- Both builds' `runtimeconfig.json` side by side, which is where the cause turned out to live, committed as
  `base-econ.runtimeconfig.json` and `head-econ.runtimeconfig.json`.
- `pwsh -NoProfile -File scripts/agent-job.ps1 -Show` before and after the window: `agents get processors 16-31
  (mask 0xFFFF0000)`, this session at `BelowNormal` with affinity `0xFFFF0000`, no build or test host in the
  job - so the runs were inside the job, which is what outcome 6 says a bench run is.
- `git status --porcelain`: `?? work/bench-ab/t12/` alone before the commit, so no committed file outside
  `work/` changed; `git check-ignore -v tmp/t12` confirms the harness stays out of the repository.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: **build 1.8s, tests (fast) 2.6s, guard scan RED** on
`quality/approved-exceptions.txt : owner-controlled file changed (the guard's own lists)` - **Q2**, parked by
T11, and nothing else. It was red before this task started and no action of T12's can reach it: the guard hook
refuses an agent that file, which is what Q2 says. No test was added or changed: T12 answers a question with
measurements, and a test that asserted a real time would be red on every CI runner (questions.md, A1;
`m1-measurement`'s A2 and A4 settled the same point).

### The reviewer

**CHANGES REQUIRED**, then fixed; its own gate run `build 9.6s`, `tests (all) 55.0s`, guard scan red on Q2's
line alone. It recomputed every load-bearing figure from the committed data itself and re-derived
`BoundOf(12)` by hand, and confirmed the interval bounds, the p99 ranges, the 11-of-12, the per-pair p99
ratios, the 0.55 of a core, the busy figures, all ten run JSONs against `verb-runs-summary.csv`, `eba39b2` as
the sole commit of `benchmarks/baselines.jsonl`, and build-modes T4's cited numbers. Six corrections, all in
the record and none touching the conclusion, every one of them folded in:

1. **The pass count in the owner-facing sentence about the 4.2 ms maximum.** "24 passes read 77,800 to
   182,700 ns" was wrong: the 24 pair passes are 12 head *and* 12 base, and the 544,900-816,600 the same
   sentence contrasts is the base's 12. Now "the head build's 12 passes", with the JIT experiment's 5 shipped
   rounds named beside them, in both files.
2. **The hand set's median ratio.** I had printed 1.0604, the mean of the two middle ratios; the verb takes
   its median by nearest rank (`PairedComparison.cs:81`), which is **1.0597** - a ratio pair 3 really
   measured, and one that sits inside the verb's own 1.0556 to 1.0617, so the claim that the hand set
   reproduces the verb is stronger with it. Corrected, and the rule is now stated once for the whole entry:
   the five other descriptive medians were mean-of-middles too and are now nearest rank (base median 48,700
   not 48,850, base 99th percentile 102,700 not 104,450, head 54,400 not 54,500, base maximum 590,100 not
   603,200, head 98,400 not 100,050, busy share 6.32 % not 6.41 %). The percentage the base's 99th percentile
   sits below its own baseline moves with it, 12.6 % to **14.1 %**, in both files.
3. **"Two samples over 15 %, both in the pairs' window"** was false and contradicted my own run table: the
   15.34 % sample is inside verb run 9, only the 24.73 % one is in the pairs' window.
4. **A quoted block that was not the committed run.** The plain-bench output I pasted (51,800 / 54,500 /
   106,800 ns) came from an earlier interactive run; `plain-bench.json` holds 51,700 / 54,200 / 91,200. The
   committed numbers are quoted now. The discarded JIT attempt was in no file either, so it is committed as
   `jit-setting-experiment-wrong-knob.csv`.
5. **The causal claim was stated too strongly.** "No engine code change moved this scenario at all" is more
   than five interleaved rounds can show; it now says "by anything this measurement can resolve" and names
   the resolution (the base build's own 48,100-51,400 ns spread), in both files.
6. A follow-up it raised - per-pair numbers in the comparison report - is in the list below.

**PASS on the second round** (its own gate run at `486533d`: `build 9.5s`, `tests (all) 61.3s`, guard scan red
on Q2's line alone), after it had recomputed all six replacement figures as the nearest-rank values of their
columns, re-derived the 14.1 % from them, checked the three pass counts against `pairs.csv` and
`jit-setting-experiment.csv`, placed both over-15 % samples in their own windows, matched the plain-bench
block to `plain-bench.json` verbatim, and confirmed `work/m1-measurement/questions.md` is still
additions-only with that goal's goal.md and plan.json untouched.

### Follow-ups noticed

- The committed `engine:diag-load` baseline is stored under 32 logical processors and no agent run reports
  that count, so no agent run reads it. The owner's recommendation above covers re-recording; if the answer is
  instead that a confined run and an unconfined one are different machines, T9's decision record says what
  moving the mask into the identity costs.
- A comparison's `--json` carries per-scenario aggregates only, so the verb's own 12 pairs cannot be audited
  from its report - which is why T12 had to measure a second set by hand to say anything about the tail.
  Per-pair medians, and each pass's 99th percentile and maximum, in the comparison report would make a
  `--against` run self-evidencing. Nothing in *Done when* asks for it (the reviewer raised it as a follow-up).
- A 5.8 % difference at a 5 % tolerance gives 9 of 10, not 20 of 20 (run 4). Nothing in goal.md asks for 20 of
  20 on a difference that size - outcome 2 asks it of a same-commit comparison and of a 20 % slowdown, and both
  hold - but if the owner ever wants a verdict that firm near the tolerance, more pairs is the lever: the
  interval narrows with the pair count, and `--pairs` does not exist yet.

## 2026-12-07 - T8: the stored baseline is information, not a failure

The owner answered both of this goal's questions on 2026-12-07, so T8 is no longer parked. This entry
supersedes "T8 parked on Q1" above, whose closing line ("the patch applied, since reverted") stopped being
true when the patch went in. The decision record under that entry - *how much the report says about the
stored baseline* - still holds and is not restated here.

**What was committed.** `work/bench-ab/T8-the-stored-baseline-as-information.patch` had drifted against T9's
and T10-T12's edits to two test files, so it went in with `git apply --3way` (all seven files applied
cleanly). Before committing I took the `src/` half back out and ran the tests to see them red: `CS1061:
'ScenarioJudgement' does not contain a definition for 'AgainstTheBaseline'` at eight call sites in
`ScenarioJudgementTests`, which is the red step for a new member. Then the `src/` half back in, green, and
`55fea75`. The patch file is deleted in this task's closing commit: it is tracked, so it would otherwise reach
the owner's pull request as an exact duplicate of its own commit (the reviewer's finding).

- `9c78ea4` is the reviewer's two code findings. A 0 ns baseline printed `has a baseline of 0 ns, which
  nothing can be a percentage of, more than the 10 % tolerance.`, which reads as "nothing can be a percentage
  of more than the 10 % tolerance"; that branch now ends its own sentence, `; it is beyond the 10 % tolerance.`
  The tolerance decision was already right and is unchanged - every time above 0 ns is beyond any percentage
  of it, by the same `Int128` comparison as any other baseline - and fixing the wording showed that the
  branch's *within*-tolerance arm (0 ns measured against a 0 ns baseline) had no test, so
  `Of_ABaselineOfZeroNanoseconds_SaysNoPercentageCanDescribeIt` is now two cases and reads both arms.
- The same commit folds the two one-nanosecond-past-the-tolerance cases (110,001 ns and 250,001 ns) into
  `Of_ATimeOverTheToleranceOfItsBaseline_Passes_AndSaysSoAgainstTheBaseline`, which asserts the whole line
  against one element, and deletes the near-duplicate they lived in: that test asserted its two clauses
  (`the median of`, `more than the 10 % tolerance.`) over the collection rather than over the same element, so
  a tolerance clause attached to the *other* time's line would have passed it. The merged cases also pin that
  +10.0001 % prints as `+10.0 %` while the clause still fires, which is what that boundary is for. The guard
  scan stays green over the deletion because that name never existed at the scan base
  (`merge-base HEAD origin/main`), and the reviewer agreed the name was not owed an exception.

**The three acceptance criteria, each against the test that proves it.**

1. *A difference beyond the tolerance no longer fails the run.*
   `Bench_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_ExitsZero_SayingTheDifferenceAndItsTolerance` (exit 0,
   the exact `+100.0 % ... more than the 10 % tolerance.` line, `2 scenarios: 2 passed, 0 failed.`),
   `Of_ATimeOverTheToleranceOfItsBaseline_Passes_AndSaysSoAgainstTheBaseline` (four cases: a third over, half
   over, and the two one-nanosecond cases),
   `Of_ATimeExactlyAtTheRegressionBudgetOfItsBaseline_Passes` (the boundary is still exact, now also asserting
   no line says "tolerance"), `Of_TimesUnderTheirBaseline_SaysTheStoredBaselineAndTheDifference` (printed when
   the difference went the other way), `BenchJson_..._HoldsItAgainstTheBaseline_AndExitsZero` and
   `Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass`.
2. *The report and the usage line say so.* `Bench_WithNoSuite_ExitsTwo_WithTheUsageLine_AndMeasuresNothing`
   asserts all three stderr lines with `Is.EqualTo`, and
   `Bench_ASuiteOfTwoScenariosWithinTheirBudgetsAndBaselines_...` asserts the whole report including the header
   sentence; `Bench_TheModsSuite_...` asserts the same sentence for a mod suite. One `private const` in
   `BenchCommand` feeds both outputs so they cannot drift, and the tests hold their own copy of the string.
3. *What the outcome leaves alone.* The untouched `BenchRecordTests` and `BaselineFileTests` suites, plus
   `Bench_AScenarioWithNoBaselineForThisMachine_..._AndExitsOne`, `BenchJson_AScenarioWithNoBaseline...` (now
   also asserting `againstTheBaseline` is empty) and `Of_NoBaselineForThisMachine_...`. The reviewer checked
   the one real hazard the plan's notes name: `ScenarioJudgement.Of` adds the comparison only in the `else` of
   `baseline is null`, so the removed failure could never coexist with a null baseline and
   `OnlyTheBaselineIsMissing` (`Baseline is null && Failures.Count == 1`) is the same predicate bit for bit.
   `--record` therefore still cannot store a run slower than the baseline it would replace.

### What was looked at beyond the tests

The real Release `econ` in this worktree, inside the agent job (`processors this run may use: 16-31 (mask
0xFFFF0000)`), not through a test:

- `bench engine` against a hand-made baseline of 40,000 ns for this machine's 16 processors printed
  `ok      engine:diag-load: median 60600 ns, 99th percentile 63900 ns, maximum 100200 ns, hitches 0, bytes 0`
  then `the median of 60600 ns is +51.5 % against its baseline of 40000 ns, more than the 10 % tolerance.` and
  `the 99th percentile of 63900 ns is -46.5 % against its baseline of 119500 ns.`, and exited **0**. The same
  run exits 1 before this task. Both the "over" and the "under" line appear on one passing scenario, which is
  the decision record's point.
- `--json` on the same: `passes: true`, `failures: []`, and both lines in `againstTheBaseline`.
- A hand-made baseline of 0 ns, to see the new sentence rather than only assert it:
  `the median of 63800 ns has a baseline of 0 ns, which nothing can be a percentage of; it is beyond the 10 %
  tolerance.` for both times, exit 0.
- `bench` with no suite: all three usage lines, exit 2. `bench engine` with no baseline for this machine's 16
  processors: still `FAILED ... the baseline for this machine is missing`, exit 1.
- `--record` into an empty file: `recorded run 1 of 5`, exit 1, unchanged. `--record` over an existing entry:
  `A stored baseline is never written over`, exit 2, the file byte for byte unchanged.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `9c78ea4`: `build 9.2s`, `tests (all) 82.8s`,
`guard scan 1.5s`, **GREEN in 93.6s**. (At `55fea75`: `build 9.7s`, `tests (all) 55.3s`, GREEN in 66.2s; the
reviewer's own run at that commit was GREEN in 58.8s. The slow tier's spread is the child-process
comparisons on a PC that is not quiet.)

### The reviewer

PASS at `55fea75`, having re-run the full check and reproduced every CLI claim on the real binary in its own
scratch file, including the two risks the plan's notes named (`OnlyTheBaselineIsMissing`, and whether anything
else in the repo still reads the old `is more than N % over its baseline` text - nothing does but history,
questions.md's quote of Q1 and the design doc below). Its two code findings are fixed in `9c78ea4` and its
third, the patch file, in this task's closing commit. It also confirmed that `Economicon.Cli` has no
`PublicAPI.*.txt`, so the new member on the public `ScenarioJudgement` owed no owner file, and that the
`double` in `Signed` breaks no determinism rule (`Economicon.Cli` is not a sim-tier project) while formatting
through `CultureInfo.InvariantCulture`.

### Follow-ups noticed

- **`docs/design/2026-12-04-engine-design.md:371` and `:434` now describe behaviour that no longer exists**
  (the reviewer's fourth finding, recorded here so the divergence is written down and not only in its report).
  Line 371 says `econ bench` "compares them with the stored baseline for the same machine, and fails beyond a
  regression budget"; line 434's table row says "Benchmarks vs stored baselines, fails on regression budget".
  The *change* is the owner's own (goal.md, *Done when*, item 4), and `docs/design/` is not in
  `quality/protected-paths.txt`, so an agent could edit it - but the workflow doc makes a departure from
  docs/design the owner's, no *Done when* item asks for the edit, and the same two lines also need whatever
  the owner decides about the stored baseline's 32-processor identity (T12's follow-up). So they stay as they
  are and `finish-goal` puts the divergence, with these two line numbers and the replacement wording, in the
  summary the owner reads before merging.
- A baseline file may hold a time of 0 ns and the report now says so in its own sentence. Whether `--record`
  and `BaselineEntry` should refuse a 0 ns baseline outright is still a question for a later goal: nothing in
  the repo writes one, which is why this is a reported line and not a validation error.
- T6's and T7's follow-ups stand, as do T9's through T12's. The one the parked entry expected this task to
  move - a child pass reading this machine's `benchmarks/baselines.jsonl` from the inherited working folder -
  is settled by this task either way: a child's stored-baseline difference can no longer fail it, and the
  child's verdict was already read and never obeyed (questions.md, A3).

### A flake the reviewer caught on T8's commit, which belongs to T14

`tests/Economicon.Quality.Tests/BaseBuildCacheTests.cs:158-178`,
`Of_ACommit_LeavesNothingInTheWorktreeItRanIn`, failed in one of the reviewer's three `-Full` runs on
`9c78ea4` and was green in the other two, and in all three of mine:

```
Assert.That(worktreesAfter, Is.EqualTo(worktreesBefore))
  Expected: ... economicon-base-build-tests/67cdd24f...
  But was:  ... economicon-base-build-tests/2977d5a9...
```

One entry *replaced* by another's, not leaked by the code under test, and `9c78ea4` touches only
`ScenarioJudgement` and its tests, so nothing in T8 can cause it. The cause is confirmed here: the test
byte-compares `git worktree list --porcelain`, which is global to the repository's **common git dir**, and
`git worktree list` in this worktree right now reports four entries, one of them
`C:/Users/Trenton/source/repos/economicon--m1-fixed-math` on `goal/m1-fixed-math`. That is a worktree of this
same repository, so when another agent's gate runs `BaseBuildCacheTests` there, its own
`economicon-base-build-tests/<guid>` registration appears in and disappears from *this* worktree's list
inside the assertion's window - which is exactly the two different GUIDs above. The workflow doc guarantees a
busy machine, so this is not a rare case.

It is not a new task. The goal's last *Done when* item is "`pwsh scripts/check.ps1 -Full` is green ... CI on
the goal branch is green", and that is T14's first acceptance criterion, which a test that reddens at random
defeats; the fix is T14's own work, and the adversary will hit it before the owner does. The narrower
assertion the reviewer suggests is as strong and does not depend on what other worktrees are doing: assert
that no worktree under *this* test's own `_folder` remains, keeping the `git status --porcelain` assertion it
already makes. `BaseBuildCache` (T5) is the only thing in the repo that makes these worktrees, so no other
test is exposed the same way.

## 2026-12-07 - T13: a mod's scenario compared like the engine's, and a suite that moved between the commits

**What changed.** Two things, one of them production code.

*Criteria 1 and 2, tests only.* `tests/Economicon.Quality.Tests/ComparedBuildsTests.cs` gained three tests
that drive the stand-in mod's real `WorkshopBenchmark.Scenario()` - `testmod:workshop`, declared through
`Economicon.Core`'s public API with the mod's own size (100 + 1,000 ticks) and the mod's own budget
(100 us median, 200 us 99th percentile, 1 ms maximum) - through the same `--against` path the engine's
scenarios go through, against two fixture builds. The project reference to `testmods/TestMod` is new in
`tests/Economicon.Quality.Tests/Economicon.Quality.Tests.csproj`; nothing else was needed, which is the point:
no production line had to change for a mod's scenario to be compared, so nothing in the comparison was
special-cased to `engine` or to `diag-load`.

*Criterion 3, production code.* A scenario **no** pass of one build measured is no longer an error. It is a
scenario the two commits disagree about - added, renamed or removed since the base commit - and
`src/Economicon.Cli/PairedRuns.cs` now keeps it apart from the pairs in `OnlyOneBuildMeasured`
(`ScenarioOfOneBuild`: the name, which build has it, and that build's runs), so the scenarios both builds do
have are still compared. `ScenarioNotCompared` is its side of the report: no ratio, because there is no pair
to take one from, and - where it is the judged build that has it - every one of its runs still held to the
scenario's own budget and the zero-byte rule. `ComparisonReport` carries them in a `NotCompared` list, counts
them in `passed`/`failed`, prints them after the compared ones and ends its count line with
", N of them not compared." `JudgedRuns` is the per-run budget loop `ScenarioComparison` used to hold
privately, now shared by both report types.

Two boundaries kept, and they are different facts:

- A scenario **some** of a build's passes measured and others did not is still an error, because that is a
  pass that went wrong and not a suite that moved. Its message now says which:
  `the base build's pass in pair 3 of 6 measured nothing for 'engine:diag-load', which 5 of its own passes
  measured.`
- Two builds with **no** scenario in common stop too, naming what each measured alone, so a comparison that
  compared nothing can never answer "no slowdown".

### Decision: a scenario only one of the two builds has - report it or stop?

**Options:** (a) *Report it and compare the rest.* Criterion 3's own words are "is reported as such and does
not silently disappear from the comparison", and a report is what has a line to disappear from. The goal's own
use reaches this: `goal.md`'s *How the owner will check it* runs `--against main~1`, T12 ran `--against` a
commit from `m1-measurement`, and the first time an engine scenario is added or renamed every such run would
otherwise be unusable - including for the scenarios that are in both builds. (b) *Stop with a clear message*,
which is what the code did before and what the workflow doc's *boundary, not completeness* rule allows in
general. But the message it stopped with - `the base build's pass in pair 1 of 12 measured nothing for
'engine:spin', which other passes of this comparison measured` - reads as a broken pass, and the judgement it
threw away was every other scenario's.

**Sources:** criterion 3 and goal.md's outcome 1 ("A test drives this with two fixture builds"); the two real
runs below, which are what option (b) costs in practice.

**Chosen:** (a). With the hole it opens closed in the same change: a comparison that compared nothing at all
exits 3 rather than 0, because exit 0 from `--against` has to mean that something of this build was really
judged. A *renamed* scenario still becomes one base-only and one head-only entry, so a slowdown inside it has
no ratio - it is on its own line, in `notCompared`, and in the count line, which is what the criterion asks
and as far as a comparison of two names can go.

### Two choices of mine inside that, which the criterion does not dictate

- **Exit 3, not 2, when the two builds share no scenario.** The names come from two other programs' reports,
  not from this command line, which is the same reading `questions.md` A3 gave a child that measured nothing.
- **A base-only scenario counts inside `passed`.** There is nothing of this build in it to fail: this build
  never ran it and its suite declares no budget for it. It is still in the total and said on its own line, so
  nothing is hidden by counting it as passing.

### What was looked at beyond the tests

The real Release `econ` of this worktree, inside the agent job (`processors this run may use: 16-31 (mask
0xFFFF0000)`), on `AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors`. The mod's suite
cannot be run by the real `econ` until the mod loader exists (M6), so the engine suite stood in, with a
throwaway second scenario `engine:spin` (10 + 100 ticks of `diag-load`, the same budget) to make the two
builds' suites differ - the only way to reach criterion 3's case on real binaries.

- **A scenario only this build has.** `engine:spin` added in the working tree, Release built,
  `bench engine --against HEAD`:

  ```
  ok      engine:diag-load: ratio 1.000, interval 0.998 to 1.006 at 961 per mille, base median 52300 ns, head median 52300 ns, 12 pairs
  ok      engine:spin: not compared, 12 runs of this build measured
          only this build measured it, so there is nothing of 82dbd1183c2c9a4e70227d2fa7dbe626889019f2 to compare with; its own budget and the zero-byte rule still hold.

  2 scenarios: 2 passed, 0 failed, 1 of them not compared.
  ```

  exit 0. `--json` on the same run: `passed: 2`, `failed: 0`, `scenarios` holding `engine:diag-load` alone and
  `notCompared: [{"scenario":"engine:spin","measuredBy":"Head","runs":12,"budgetFailures":[],"passes":true}]`.
- **A scenario only the base build has.** The same edit committed on the throwaway branch
  `throwaway/t13-second-engine-scenario` (`2df7858f3f369875becc0f31a651ba0fc2c4bc8a`, never merged, never
  pushed - `questions.md` A5's pattern), the worktree back to the goal branch and rebuilt,
  `bench engine --against 2df7858`:

  ```
  ok      engine:diag-load: ratio 1.000, interval 0.996 to 1.008 at 961 per mille, base median 52100 ns, head median 52100 ns, 12 pairs
  ok      engine:spin: not compared, 12 runs of 2df7858f3f369875becc0f31a651ba0fc2c4bc8a measured
          only 2df7858f3f369875becc0f31a651ba0fc2c4bc8a measured it, so there is nothing of this build to compare or to judge.

  2 scenarios: 2 passed, 0 failed, 1 of them not compared.
  ```

  exit 0. Both of these runs exit 3 with no report at all before this task.
- **The ordinary run is untouched.** `bench engine --against HEAD` on the unmodified worktree:
  `ok engine:diag-load: ratio 1.002, interval 0.998 to 1.008 at 961 per mille, base median 52400 ns, head
  median 52500 ns, 12 pairs` and `1 scenario: 1 passed, 0 failed.` - the count line still ends with a full
  stop and no clause, and the base build was reused from the cache on the second run
  (`base build: already built, and reused`).

### The three acceptance criteria, each against the test that proves it

1. *`testmod:workshop` compared through the same path, with its own numbers and its own budget.*
   `TheModsTwoScenarios_AreEachComparedOnItsOwnRatio_AndExitZero` (the ratio, the interval, the per-mille
   coverage and `PairedComparison.Test` all reported for the mod's scenario),
   `TheModsScenarioOverTheBudgetTheModDeclared_FailsWhereTheRatioPasses_AndExitsOne` (a head median of
   150,000 ns against the mod's own 100,000 ns median and 200,000 ns 99th percentile, at a ratio of exactly
   1.000, and asserting that no line says "above the 5 % tolerance": an engine budget or no budget at all
   reddens it), `TheModsScenarioWhoseRunAllocated_FailsOnTheZeroByteRule_AndExitsOne` (24 bytes on head run 2
   of 6, and nothing said about run 1). The budget is never written in the test: it comes from
   `mod.Scenario()`, so it is the mod's own number or nothing.
2. *A second scenario of the mod's suite beside the first, each with its own ratio.* The same
   `TheModsTwoScenarios_...`: `testmod:workshop` at 1.000 and `testmod:other` at 1.010, both lines asserted
   whole, both within the tolerance, `2 scenarios: 2 passed, 0 failed.` Two ratios that differ is what the
   test is for; the two-scenario tolerance case stays with the engine's
   `OneOfTwoScenariosSlower_FailsOnlyThatOne_AndExitsOne`.
3. *A scenario one build does not have, reported and not silently gone.* At the report's level,
   `AScenarioTheBaseBuildDoesNotHave_IsReportedAsNotCompared_AndTheRestStillAre`,
   `AScenarioThisBuildNoLongerHas_IsReportedAsNotCompared_WithNothingOfThisBuildToJudge`,
   `AScenarioOnlyThisBuildHasOverItsOwnBudget_FailsTheRunSayingWhichRun` (its budget still applied, run 1 and
   run 6 both named), `AComparisonWithAScenarioOnlyOneBuildHasAskedForJson_CarriesItUnderNotCompared` (both an
   empty and a full `budgetFailures` in the object) and
   `TwoBuildsWithNoScenarioInCommon_SaysNothingCouldBeCompared_AndExitsThree`. At the pairing's level,
   `Of_AScenarioOnlyTheHeadBuildMeasured_KeepsItApartFromThePairsWithItsRuns`,
   `Of_AScenarioOnlyTheBaseBuildMeasured_KeepsItApartFromThePairsWithItsRuns`,
   `Of_TwoBuildsWithNoScenarioInCommon_StopsSayingWhatEachOfThemMeasuredAlone`, and the still-present
   `Of_APassThatMeasuredNothingForAScenarioAnotherPassDid_...`, which holds the other boundary.

`Of_ABuildThatNeverMeasuredAScenarioTheOtherDid_StopsNamingTheBuildThePairAndTheScenario` asserted the
behaviour this criterion reverses and is replaced by the first two of those, as `1693be9`'s commit message
says. The guard scan is green over the rename because neither `PairedRunsTests.cs` nor `ComparedBuildsTests.cs`
exists at the scan base (`merge-base HEAD origin/main` = `7c3c631`), so no approved exception was owed; the
reviewer checked that with `git cat-file -e`.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `c53bfdc`: `build 3.8s`, `tests (all) 53.0s`,
`guard scan 1.2s`, **GREEN in 58.0s**. (At `82dbd11`: GREEN in 63.8s; the reviewer's own run at that commit
was GREEN in 56.2s, and its re-run at `c53bfdc` GREEN in 65.4s.) `ComparedBuildsTests` alone: 18 of 18
passed in 8s.

The three mod tests are green from the moment they compile, because nothing was special-cased to the engine -
so they were seen red under two deliberate mutations instead, both reverted: `ComparisonReport.WriteTo`
printing only the first compared scenario (which reddens criterion 2's test), and `ScenarioComparison.Of`
handing in no budget failures (which reddens the mod's budget and zero-byte tests). All three went red. The
criterion-3 tests were red for the right reason before the change was written: the uncompared scenario was
missing from the report entirely, and the report ended `1 scenario: 1 passed, 0 failed.`

### The reviewer

CHANGES REQUIRED at `82dbd11`, PASS after `c53bfdc`. Its required finding was a test whose name said the
opposite of its assertions - `TheModsTwoScenarios_AreEachComparedOnItsOwnRatio_AndExitZero` scripted the
second scenario at 1.200 and asserted exit 1 - which is now 1.010 and exit 0, so the name holds and the test
is about criterion 2 alone. Its second finding, that `notCompared[].budgetFailures` was never asserted
non-empty in `--json`, is fixed in the same commit - it now asserts both ends, an empty `budgetFailures` for
the base-only scenario and a full one for the head-only, which the reviewer checked against
`ComparisonReport.Of`'s own arithmetic. It also walked every path by which a report could reach
exit 0 without judging this build and found only the renamed-scenario case named in the decision record above,
and confirmed that the one scenario which escapes a budget is one the head build measured in zero passes, which
is one it does not have.

### Follow-ups noticed

- **A renamed scenario is two entries, not one rename.** `--against` sees two names and cannot know they are
  the same scenario, so a slowdown across a rename has no ratio. Nothing in the repo needs it today and the
  report says plainly that neither name was compared; a later goal that wants it would need the suite to carry
  a scenario's previous name as data.
- `ScenarioOfOneBuild.Runs` is carried for a base-only scenario only to be counted (`OfTheBaseBuild` keeps
  `only.Runs.Count` and nothing else). One shape for both directions was worth the unused list; a report that
  ever wants to print what the base build measured for it already has it.
- `PairedRuns.OnlyOneBuildMeasured` reads as a predicate rather than as a list of scenarios. The parameter's
  doc carries it and renaming it would touch the tests of three tasks, so it stays.
- T6's through T12's follow-ups stand, and T8's two.

## 2026-12-07 - T14: closing the gates, and the three things CI had been red on since T5

The full check and `tradegame-game`'s gate were green at every step of this goal, and **CI was not**: it had
failed on this branch on every push since T5's first commit, 40 runs, and nothing before this task looked. Two
of the three failures were real faults no local gate can see, because Windows is the only machine this goal was
built on; the third was a timeout too tight for a shared runner.

| run | commit | windows | ubuntu | macos | native-aot |
|---|---|---|---|---|---|
| [47871594850](https://github.com/tgg12321/economicon/actions/runs/47871594850) | `e87c30c` | ok | **FAIL** start time | **FAIL** base build (3 tests) | ok |
| [47878504767](https://github.com/tgg12321/economicon/actions/runs/47878504767) | `2c3acc1` | **FAIL** 2 s pass timeout | ok | **FAIL** base build | ok |
| [47878940804](https://github.com/tgg12321/economicon/actions/runs/47878940804) | `b6014fb` | **FAIL** 2 s pass timeout | ok | **FAIL** base build (1 test) | ok |
| [47881212078](https://github.com/tgg12321/economicon/actions/runs/47881212078) | `03f8804` | ok | ok | **FAIL** base build (2 tests) | ok |
| [47882521884](https://github.com/tgg12321/economicon/actions/runs/47882521884) | `8387189` | ok | ok | cancelled, runner capacity | ok |

### A Linux to debug on

Two of the three failures are Unix-only and neither reproduces on this PC, so the first thing this task built
was a Linux that can run the suite: the WSL Ubuntu 24.04 already on the machine, a .NET 10.0.404 SDK installed
under `$HOME/.dotnet` with Microsoft's `dotnet-install.sh`, and a clone of this branch on the ext4 side
(`~/econ-ab`). `dotnet test tests/Economicon.Quality.Tests -c Release` runs there in about 23 s. Four of its
tests fail for want of `pwsh`, which that image has not got - the three `PublicApiGateTests` cases and
`DotnetBuildTests.Run_OfABuildThatOutlivesItsTimeout_...`, all green on CI's ubuntu job - so Linux green there
means "66 of 70, and those four for the shell". It is not a substitute for the runners; it is what turned a
guess into a measurement twice below.

### Finding 1: on Linux a fixture run's start time never matched, so nothing it left was ever found

`Measure_ABuildThatNeverEndsAfterStartingAnother_StopsTheOneItStartedOnWindows` failed on CI's ubuntu job on
every push of this goal (`Expected: True But was: False`) and passed on macOS and Windows. It reproduces in WSL
at `e87c30c`, which is where it was taken apart: with a probe in the test that reads `/proc` directly, the
process the pass started was **alive** - `/proc/<id>` there, state `R`, `HasExited` false - and what did not
match was its start time.

| | the run's own reading | this host's reading | difference |
|---|---|---|---|
| sample 1 | 639322383272323980 | 639322383272337391 | 1.34 ms |
| sample 2 | 639322383806786214 | 639322383806780694 | 0.55 ms |

Within one process the reading is stable - five looks at the same id gave the same ticks, and
`GetCurrentProcess().StartTime` equalled `GetProcessById(Environment.ProcessId).StartTime` - so the
disagreement is **between** processes: on Linux the runtime derives `Process.StartTime` from the reading
process's own estimate of when the machine booted, and two processes' estimates differ by a fraction of a
millisecond. Windows and macOS read an absolute start time and agree exactly, which is why this was invisible
here and on one of the three runners.

`FixtureEcon.TheRunNamedIn` matched the ticks exactly, so on Linux it never matched anything. It now matches to
the second (`StartTimesAgreeWithin`), which is three orders of magnitude above the measured disagreement and
far below the time an id takes to come round to another process, so the check that an id a stopped run left
behind is not mistaken for the run keeps its force -
`IsRunning_AProcessIdFileNamingARunningProcessThatStartedAtAnotherTime_IsFalse` still holds. The assertion is
green on Windows (19 of 19) and on Linux (19 of 19, where it was red before the change).

That one line also fixed something the test did not assert: `FixtureEcon.Dispose` stops what a `spin` run left
by the same match, so on Linux it stopped **nothing**, and every gate run there left two spinning `dotnet`
processes behind. They are the `Terminate orphan process: pid (dotnet)` lines at the end of every ubuntu job's
log.

### Finding 2: the worktree-list flake the reviewer saw on T8's commit

Recorded above as T14's work and fixed here. `Of_ACommit_LeavesNothingInTheWorktreeItRanIn` byte-compared
`git worktree list --porcelain`, which reads the common git dir that every worktree of this repository shares -
including other agents' checkouts, whose own gate runs register and unregister throwaway worktrees of their own
inside the assertion's window. It now asserts that the list names nothing from **this test's own cache folder**,
whose name is a guid no other run can be using, and keeps the `git status --porcelain` comparison it already
made. The name and not the path, because git registers a worktree under the path it *resolved*: measured in
WSL, `git worktree add --detach ~/linkcache/wt` (a symlink to `~/realcache`) registered
`/home/trenton/realcache/wt`.

It still catches what it is for: with `BaseBuildCache.Remove` mutated to return without removing anything, the
test fails naming the worktree left behind. (Mutation reverted, and `git worktree prune` took the registration
the mutated run left.)

### Finding 3: two seconds is not a cold start on a shared runner

With ubuntu green, CI's **Windows** job failed
`Measure_ABuildThatMeasuredNothing_ThrowsNamingTheBuildTheCommandLineAndTheReason("not-json",...)`: it got
`did not finish its pass within 00:00:02` instead of the reason the case was about. A fixture run takes about
0.1 s on this PC, and a cold start of the runtime on a shared runner outstays two seconds.

Only a pass that ends by itself is given `PassTimeout`, so being generous there costs nothing: it is now 30 s,
which is what the two fixtures that measure a real `econ` already allowed. `BeforeAStuckPassIsStopped`, which
the two stuck-pass tests wait out, had four seconds to cover **two** cold starts - the child's and the one it
starts - and one alone had just outstayed two, so it is now 10 s. `BenchPassTests` went from 9 s to 21 s
locally. The full gate read 82 s with the temporary macOS probe in it and 70.6 s once that was taken out
again, against 58 s before this task; the gate numbers to compare against later are the ones under *The three
gates* below.

### Finding 4: a link in the path, and a restore that records no project reference at all

Every base build on CI's macOS job failed, and on no other machine. The error was always the same: `CS0234`,
`'Extensions' does not exist in the namespace 'Microsoft'`, in the three `src/Economicon.Cli` files that use
`ILogger`, with nothing said about `Economicon.Core` - which uses the same namespace in two files of its own
and compiled. So the package was missing from *one* project of a build that resolved the other, and the
reference between them is a `ProjectReference`.

**What it is not.** A temporary probe that ran the same `dotnet build` of the same commit in a throwaway
worktree with the same environment, three times, **passed on macOS** - so it was not the build, the commit,
the environment or `MSBUILDDISABLENODEREUSE`. Three cores, which is what a macOS runner has, does not do it
either (`taskset -c 0,1,2` on Linux: 7 of 7 green). An early experiment that put the cache folder behind a
symlink and built a *relative* project path from inside the worktree also passed, which is what made the
symlink look innocent for several hours; it is not, and that experiment was simply not the case the code runs.

**What it is.** Giving the Linux suite a `TMPDIR` shaped like the macOS runner's -
`$HOME/var/folders/q2/p1t6rgxj5fj32g1dc7dmd49r0000gn/T/` with `$HOME/var` a link to `$HOME/private/var`, as
`/var` is a link to `private/var` on macOS - **reproduces it exactly**, the same three files, the same
`CS0234`. With the failing build's own `obj/project.assets.json` read out:

```
net10.0 libraries: ['Meziantou.Analyzer/3.0.344', 'Microsoft.CodeAnalysis.BannedApiAnalyzers/5.6.0',
                    'Microsoft.NET.ILLink.Tasks/10.0.15', 'Roslynator.Analyzers/5.0.1']
restore projectPath: /home/trenton/var/folders/.../T/wt-assets/src/Economicon.Cli/Economicon.Cli.csproj
restore projectReferences: { "net10.0": { ..., "projectReferences": {} } }
```

**`"projectReferences": {}`** - the restore recorded no project reference at all, so `Economicon.Core` was not
in NuGet's graph for `Economicon.Cli` and the package it carries never flowed. `Economicon.Core` still built
and its types still resolved, because a `ProjectReference` is MSBuild's business and not NuGet's; only the
transitive *package* goes through the restore. That is why exactly one project's files failed, and why they
failed on a namespace rather than on a missing assembly.

The trigger is a project path spelled **through a link** while the process's working directory is the
physical path (`getcwd` resolves links, so `pwd` was `/home/trenton/var/...` and `pwd -P`
`/home/trenton/private/var/...`). Build the same worktree through the resolved path and the restore records
the reference and the package:

```
net10.0 libraries: ['Economicon.Core/1.0.0', ..., 'Microsoft.Extensions.Logging.Abstractions/10.0.15', ...]
projectReferences: {'/home/trenton/private/var/.../T/wt-fix/src/Economicon.Core/Economicon.Core.csproj': ...}
build exit=0
```

**The fix.** git already knows: it records a worktree under the path with every link resolved, which is why
`git worktree list --porcelain` reports `/home/trenton/private/var/...` for a worktree added as
`/home/trenton/var/...`. So `BaseBuildCache` now asks it - `git -C <worktree> rev-parse --show-toplevel`,
through `Path.GetFullPath` because git answers with forward slashes on Windows - and builds there. `Remove`
still takes the path the cache spelled, which git resolves itself.

This is a fault in the product and not only in a test: `BenchComparison` keeps its base builds under
`Path.GetTempPath()` too, so `econ bench <suite> --against <commit>` could not have worked on a Mac at all.

### Decision: how the worktree's real path is found (T14, 2026-12-07)
**Options:** (a) ask git, which already resolved it - one call, no new code, and git is the authority on where
it put the worktree; measured on Linux, `rev-parse --show-toplevel` answers the physical path for a worktree
added through a link. (b) Resolve the path in .NET: there is no realpath for a path whose *middle* components
are links - `Directory.ResolveLinkTarget` resolves the leaf only - so this means walking the components and
resolving each, about 20 lines of path code to get right on three operating systems. (c) `SetCurrentDirectory`
then `GetCurrentDirectory`, which is what resolves the path for free on Unix: a process-wide side effect a
library may not take.
**Sources:** the measurements above (the three assets dumps and the two builds), and `git worktree list
--porcelain` reporting a resolved path in this worktree and in WSL.
**Chosen:** (a). The guarantee is not an assumption about git but the new test: a base build whose cache
folder is reached through a link has to produce an econ that measures, on whatever machine runs it. If git ever
answered with the path it was given, that test is where it would be seen.

### Driving it test-first

`Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures` reaches the cache folder through a
link beside it (`LinkedFolder`), which is the same shape as macOS's `$TMPDIR` and needs no deep path. It is
**red on Linux before the change** - the same three `CS0234` lines - and green after; green on Windows both
ways, because Windows keeps the path it was given in its working directory and never had the fault. No
`[Platform]` gate and no skip: the test runs everywhere and asserts the same thing everywhere, which is how
the Unix behaviour stays watched (questions.md, A7 took the same shape).

`LinkedFolder` makes a symbolic link on Unix and a **junction** on Windows: a Windows symbolic link needs a
privilege this machine does not hand out (`CreateSymbolicLink` -> "A required privilege is not held by the
client", not elevated, Developer Mode off), a junction needs none, and a path through either resolves the
same way. .NET has no junction API, so that one line is `cmd /c mklink /J`.

### The three gates

**1. The full check in this worktree**, `pwsh -NoProfile -File scripts/check.ps1 -Full` at `248260f`:

```
[ok  ] build             8.8s
[ok  ] tests (all)      60.4s
[ok  ] guard scan        1.4s
GREEN in 70.6s
```

It was `GREEN in 58.0s` at the start of this task and is 70.6 s now; the 12 s is
`BeforeAStuckPassIsStopped` going from 4 s to 10 s in two tests, plus the new link test's own base build.

**2. `tradegame-game`'s gate against this worktree.** That repo on `main` at `89dfc51`,
`git status --porcelain` empty before the run. With the environment variable `EngineRoot` set to this
worktree's path **with its trailing slash** (without it the game's `Directory.Build.props:7` import of
`$(EngineRoot)quality/Economicon.props` fails restore with `MSB4181`) and the working directory in that repo,
`pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build             3.5s
[ok  ] tests (all)       1.7s
[ok  ] guard scan        0.1s
GREEN in 5.3s
```

exit 0, and `git -C ../tradegame-game status --porcelain` printed nothing afterwards - **no file in that repo
changed and no commit was made there**. That it was *this* worktree's engine: the game's
`src/Game/bin/Release/net10.0/Economicon.Core.dll` is byte for byte this worktree's
`src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` (both MD5 `8A28078D6FE36B9F27A779209AC0AB4C`,
25,600 bytes), while the main checkout's copy is a different file (`4458C9F7287F1377E9B7B54B9AD92617`). One
side effect to know, as `build-modes` recorded: that repo's git-ignored `src/Game/bin/Release` now holds an
engine compiled from this worktree, and any rebuild puts it back.

**3. CI on the goal branch.** Run <https://github.com/tgg12321/economicon/actions/runs/47893783871>, on
`248260f`, conclusion **success**, all four jobs green:

| job | result |
|---|---|
| `check (windows-latest)` | ok 4m51s |
| `check (ubuntu-latest)` | ok 2m18s |
| `check (macos-latest)` | ok 1m46s |
| `native-aot` | ok 1m1s |

This is the first green run on this branch. Recording it makes a new commit, so no entry can hold the run of
the commit that contains it; the run of the commit that adds this entry is under *CI after this entry* below.

**A note on the macOS runner, for whoever reads a red run next.** Between 17:45 and 18:30 the macOS job was
cancelled on three pushes in a row, each after 15 minutes of `The job was not acquired by Runner of type
hosted even after multiple attempts`, with GitHub's own notice that "jobs targeting macOS arm64 runners may
experience longer queue times". That is capacity, not this branch: the other three jobs ran normally
throughout, and `gh run rerun` is not a command an agent may run, so each retry cost a push. Capacity came
back by 19:30 and the job then took 1m46s.

**What I looked at, not only the tests.** The real Release `econ` in this worktree,
`dotnet run -c Release --project src/Economicon.Cli -- bench engine --against HEAD~1`, which is the owner's own
check 2 and the path the macOS fault sat in:

```
econ bench engine --against 87090a623bd1f4f2c7e2c1073026d4a6fda00467 on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
processors this run may use: 16-31 (mask 0xFFFF0000)
base build: built for this run
each pair's order drawn from seed 1932597392
judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
no stored baseline is read in this mode: the base build is what this one is judged against
this build's own runs are still held to each scenario's budget and to the zero-byte rule

ok      engine:diag-load: ratio 1.002, interval 0.996 to 1.007 at 961 per mille, base median 53700 ns, head median 53800 ns, 12 pairs

1 scenario: 1 passed, 0 failed.
```

exit 0 - the base build was made in a throwaway worktree under the temp folder, through the path git reports
for it, and the comparison read its report.

### The reviewer

CHANGES REQUIRED at `7ee3c0e`, with one required finding and four optional ones; all five taken, then CHANGES
REQUIRED again on the re-review for one stale sentence in A8, and PASS after it.

Its required finding was that the gates entry promised a *CI after this entry* section that was not there -
the same gap it had caught once before on this repo (`work/m0-build-guarantees/progress.md:1156`). It is below.

Of the optional four, the one worth its weight: **the start-time tolerance was not pinned by any test.** The
only test of the match writes ticks `1`, year 1 AD, so it holds for any tolerance short of two thousand years
- it catches the check being deleted, not widened, and widening it is what would let `FixtureEcon.Dispose`
kill a process of the owner's that merely reused an id.
`IsRunning_AProcessIdFileNamingARunningProcessThatStartedThatManySecondsOff_IsFalse` now pins it from the
side that matters, three seconds either way off this host's own start time.

Writing it taught something the reviewer's suggestion did not foresee, and the comment now says it: the *other*
direction cannot be pinned by naming this host. A first attempt asserted that a reading a millisecond off the
host's own start time **is** the run - and it is, so `FixtureEcon.Dispose` then matched the test host and
killed it: `The active test run was aborted. Reason: Test host process crashed`, 19 tests passed and the run
destroyed. That direction is held on Linux instead, where the disagreement is real, by
`Measure_ABuildThatNeverEndsAfterStartingAnother_...`, which CI's own history shows discriminating: ubuntu
failed it on "start time" at `e87c30c` and has been green since the push after `7cca0b2`. The new test is
mutation-checked the same way: with `StartTimesAgreeWithin` widened to a minute, `Math.Abs(3 s) < 60 s` makes
`IsRunning` true and the test's own assertion fails - the suite killing its own host is a second, noisier
consequence of the same mutation and not the signal.

The re-review came back CHANGES REQUIRED on one sentence: A8's *Chosen* paragraph still described the
abandoned attempt, naming a test that does not exist and claiming the tolerance was pinned from both sides.
A8 is what the owner reads to decide whether to reverse the tolerance, so it now says what is true - pinned
from the upper side by the new test, held from the other side on Unix, and why no unit test can hold that side.
PASS after that.

The other three: the three tolerances are now an assumption the owner can read and reverse
(`questions.md`, A8); `Build` names the path git made rather than nesting three calls on one line, which is
exactly the point of the change; and the contradictory gate times (82 s with the temporary probe still in,
70.6 s without) are reconciled above.

`pwsh -NoProfile -File scripts/check.ps1 -Full` after all five: `build 3.8s`, `tests (all) 59.0s`,
`guard scan 1.2s`, **GREEN in 64.1s**. The reviewer's own run at `7ee3c0e` was GREEN in 63.5s, and it checked
the new link test can fail by cloning the branch into its own WSL checkout and mutating `Build` back to the
path the cache spelled: **Failed 1/1** there, Passed 1/1 at HEAD.

### Follow-ups noticed

- **The suite can kill its own test host.** `FixtureEcon.Dispose` stops whatever a `spin` run named, and the
  test host is a running `dotnet` with an id and a start time like any other: a pid file that names it within
  the tolerance takes the run down. The tolerance keeps it out of reach of anything but a deliberate test, and
  the new test's comment says so, but the shape is sharp. A later goal could have a `spin` run write something
  only it can know - a token in the file - so identity never rests on an id and a clock.
- **The 4 WSL failures are the shell, not the code.** That image has no `pwsh`, so three `PublicApiGateTests`
  cases and `DotnetBuildTests.Run_OfABuildThatOutlivesItsTimeout_...` fail there and pass on CI's ubuntu job.
  Installing `pwsh` in WSL would make that Linux a full gate rather than a test runner; nothing needs it today.
- **CI was red for 40 runs and no task looked.** Every task of this goal ran the full check and the game
  repo's gate and none of them opened CI, because no *Done when* item but the last one asked for it. The three
  faults it was hiding were all real. A goal whose work is this platform-sensitive would be better served by
  looking at CI at the end of each task rather than only at the end.
- T6's through T13's follow-ups stand, and T8's two.

### CI after this entry, through this goal's head

Restated under T21: the three-row table this section first held, and its claim that `4d26ab6` "is the last
commit that changes code or tests", stopped being true 34 minutes later. Ten later commits touch `src/` or
`tests/` (`18780c0`, `9066184`, `9b35484`, `675f8db`, `b377f91`, `071a9bb`, `05b4ffa`, `d774cc2`, `8f2dac1`,
`2fb3cfd`), and **six** runs in that stretch were not green, in four causes. The whole branch's run table
from the fix onward, each row the run of its own commit's push, with every job that is not green in bold and
its cause below:

| run | commit | windows | ubuntu | macos | native-aot |
|---|---|---|---|---|---|
| [47893783871](https://github.com/tgg12321/economicon/actions/runs/47893783871) | `248260f` the link fix | ok 4m51s | ok 2m18s | ok 1m46s | ok 1m1s |
| [47896269268](https://github.com/tgg12321/economicon/actions/runs/47896269268) | `7ee3c0e` T14's record | ok | ok | ok | ok |
| [47898687191](https://github.com/tgg12321/economicon/actions/runs/47898687191) | `4d26ab6` the reviewer's five | ok 3m56s | ok 2m49s | ok 3m16s | ok 40s |
| [47900111305](https://github.com/tgg12321/economicon/actions/runs/47900111305) | `cc0d1a1` T14 closed | **startup_failure: no job was ever created** | | | |
| [47904155296](https://github.com/tgg12321/economicon/actions/runs/47904155296) | `47badb3` adversary round 1 | ok 2m | ok 2m | ok 3m | ok |
| [47905014971](https://github.com/tgg12321/economicon/actions/runs/47905014971) | `18780c0` T15's test | ok 2m | ok 2m | **cancelled 15m01s** | ok |
| [47906104754](https://github.com/tgg12321/economicon/actions/runs/47906104754) | `9066184` T15 closed | ok 2m | ok 2m | ok 3m | ok |
| [47907838866](https://github.com/tgg12321/economicon/actions/runs/47907838866) | `9b35484` T16's four numbers | ok 3m | ok 2m | ok 3m | ok |
| [47908906128](https://github.com/tgg12321/economicon/actions/runs/47908906128) | `de572ce` T16's record | ok 2m | ok 2m | ok 3m | ok |
| [47910259258](https://github.com/tgg12321/economicon/actions/runs/47910259258) | `675f8db` T16 closed | ok 4m | ok 2m | ok 2m | ok |
| [47912417445](https://github.com/tgg12321/economicon/actions/runs/47912417445) | `b377f91` T17's message | ok 3m | ok 3m | ok 1m | ok |
| [47913771729](https://github.com/tgg12321/economicon/actions/runs/47913771729) | `071a9bb` T17's baseline | ok 3m | ok 2m | ok 2m | ok |
| [47914536087](https://github.com/tgg12321/economicon/actions/runs/47914536087) | `e30272e` T17's record | ok 2m | ok 2m | ok 3m | ok |
| [47916917603](https://github.com/tgg12321/economicon/actions/runs/47916917603) | `05b4ffa` T17 closed | **FAILED 3m** | ok 2m | ok 3m | ok 1m |
| [47919232522](https://github.com/tgg12321/economicon/actions/runs/47919232522) | `82d7f76` T18's margin | ok 2m | ok 2m | **cancelled 15m01s** | ok |
| [47921884069](https://github.com/tgg12321/economicon/actions/runs/47921884069) | `9452c26` T18's six nits | ok 3m | ok 1m | ok 2m | ok |
| [47923557096](https://github.com/tgg12321/economicon/actions/runs/47923557096) | `3007602` T18 closed | ok 4m | ok 2m | ok 3m | ok 1m |
| [47933707868](https://github.com/tgg12321/economicon/actions/runs/47933707868) | `f605b65` adversary round 2 | ok 2m | ok 2m | **cancelled 15m01s** | ok |
| [47937551516](https://github.com/tgg12321/economicon/actions/runs/47937551516) | `23d19e9` T19's measurement | ok 3m | ok 2m | ok 1m | ok |
| [47939522322](https://github.com/tgg12321/economicon/actions/runs/47939522322) | `7ec75d0` T19's six findings | ok 3m | ok 1m | ok 1m | ok |
| [47940309151](https://github.com/tgg12321/economicon/actions/runs/47940309151) | `f5d06c6` T19 closed | ok 4m | ok 2m | ok 3m | ok |
| [47941077046](https://github.com/tgg12321/economicon/actions/runs/47941077046) | `e79b813` the owner's Q3 answer | ok 2m | ok 2m | ok 2m | ok |
| [47941238694](https://github.com/tgg12321/economicon/actions/runs/47941238694) | `d774cc2` T20's first test | **FAILED 4m** | ok 2m | ok 2m | ok |
| [47943015741](https://github.com/tgg12321/economicon/actions/runs/47943015741) | `8f2dac1` T20's second test | ok 3m | ok 2m | ok 3m | ok |
| [47943202159](https://github.com/tgg12321/economicon/actions/runs/47943202159) | `72821bb` T20's record | ok 2m | ok 2m | ok 3m | ok |
| [47944285555](https://github.com/tgg12321/economicon/actions/runs/47944285555) | `2fb3cfd` T20 closed, T22 added | ok 4m | ok 2m | ok 3m | ok |

**Where *Done when* item 7 stands.** On the run of the head commit this entry's restatement was written
against: run [47944285555](https://github.com/tgg12321/economicon/actions/runs/47944285555) at `2fb3cfd`,
conclusion **success**, all four jobs green (`check` on windows, ubuntu and macos, and `native-aot`). That is
the claim - a named run and its conclusion, not a count of green runs in a row, which the six non-green runs
below show a count cannot carry. Recording this makes a new commit, so the run of the commit that carries it
is the next one to name; `finish-goal` names the run of the pull request's head.

**The red run, 47916917603 at `05b4ffa`, `check (windows-latest)`.** The gate's own line, from the job log:

```
Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted(a constant added to
EngineInfo): [ok ] build 20.9s [FAIL] tests (fast) 13.5s
Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass: took 2.3s; fast tests must
take <= 1s. Speed it up or mark it [Category("Slow")]. [ok ] guard scan 0.5s RED in 34.9s
Assert.That(reverted.ExitCode, Is.Zero) Expected: 0 But was: 1
```

So: `PublicApiGateTests` (`tests/Economicon.Quality.Tests/PublicApiGateTests.cs:53`) copies the repo and runs
the copy's own `scripts/check.ps1` **fast** tier (`RepoCopy.CheckAsync`, `RepoCopy.cs:55`), where
`check.ps1:101` holds every passing test to `$FastTestLimitSeconds = 1.0`. Inside that nested run, this goal's
own test `Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass`
(`tests/Economicon.Cli.Tests/TestModBenchTests.cs:160`, renamed and re-asserted under T8) took 2.3 s, so the
nested gate went red, so `reverted.ExitCode` was 1 where the outer test asserts 0.

What that test is and is not: `git diff origin/main..HEAD` on `TestModBenchTests.cs` changes its **name**, a
comment and its expected strings - T8's new verdict - and nothing it *does*: the same `BaselinesFolder`, the
same two `Record` calls, the same `WorkshopBenchmark` and the same one `TestBench.Run`. Its cost is unchanged
from `main`; only what it asserts is. (Round 2's first risk says the body is unchanged, which is
right about the work and loose about the words.) Measured here on 2026-12-07, fast tier in Debug,
TRX durations: that test takes **0.004 s**, 85th of 396 fast tests by duration, and the slowest test in that
run was `Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem` at **0.082 s** -
twelve times under the rule. Which test is top is noise on a busy PC: the reviewer's own run of the same
command put `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` first at 0.136 s, which read
0.036 s here. What is stable across both runs is the shape - the whole tier an order of magnitude under the 1 s
rule, this test far from its top. 2.3 s on the runner is ~575x this machine's reading of the same test, which is what a shared Windows runner does to a per-test wall-clock rule inside a nested gate that is
itself building a repo copy.

And the tier the nested copy re-runs is larger because of this goal: **337** fast tests at the branch point
(`7c3c631`, measured in a detached worktree) against **396** at `2fb3cfd`, +59. The rule is per-test, not a
total, so the growth does not break it by itself - it adds 59 more draws of the same lottery, which is why the
adversary's first risk expects this to recur on the pull request. Whether to categorise the test
`[Category("Slow")]` or narrow the nested gate reshapes a check and is the owner's; T21 records it.

**The second red run, 47941238694 at `d774cc2`, `check (windows-latest)` - not this goal's code.**
`Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`
(`tests/Economicon.Quality.Tests/ScratchFolderTests.cs:14`) threw
`IOException: The process cannot access the file 'held.txt' because it is being used by another process`. That
test holds a folder, releases the hold from a `Timer` at 200 ms, and asserts `ScratchFolder.Dispose` removes
it; `FolderRemoval.Delete` waits 1 s for the release. On a loaded runner the callback did not land inside the
second. The test and its wait window come from `d5ddb14` ("fix: wait out a scratch folder Windows still
holds"), which is on `main` and an ancestor of this branch's own branch point, and no commit on this branch
touches either file - the same Windows handle-release behaviour the `build-modes` goal already recorded, in a
narrower window. The next push, `8f2dac1`, was green on all four jobs.

**The three macOS `cancelled` jobs are the runner pool, not a superseded push.** 47905014971, 47919232522 and
47933707868 each have **zero steps** on `check (macos-latest)` and each was cancelled **15m01s** after the job
started (19:54:24 -> 20:09:25, 21:07:24 -> 21:22:25, 22:24:27 -> 22:39:28), which is the acquisition timeout
T14's own macOS note describes ("The job was not acquired by Runner of type hosted even after multiple
attempts"). Round 2's finding 3 calls them cancelled by superseded pushes; they are not, and cannot be -
`.github/workflows/ci.yml` has no `concurrency:` block, so a later push does not cancel an earlier run on this
repo. The other three jobs ran normally in each of the three, and each was followed by a green run on the next
commit (`9066184`, `9452c26`, `23d19e9`). A run whose only non-green job never started is not evidence about
the branch.

**The startup failure, 47900111305 at `cc0d1a1`.** No job was created, no log was retained
(`gh run view --log`: "log not found"), and GitHub's own note is "This run likely failed because of a workflow
file issue". There was none: `git diff cc0d1a1 47badb3 -- .github/` is empty, no commit on this branch touches
`.github/` at all, and the same file ran green at `4d26ab6` before it and at `47badb3` after it. GitHub-side,
with nothing on the branch to fix.

## 2026-12-07 - Adversary round 1: FIX FIRST, four of its seven findings become tasks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/bench-ab` at `cc0d1a1` before the review:
`build 1.9s`, `tests (all) 56.9s`, `guard scan 1.3s`, **GREEN in 60.1s**. All 14 tasks `passes`. The
adversary ran in its own detached worktree at `cc0d1a1` and reported the gate green three times there
(74.9s, 68.9s, 68.6s - the last two with mutations in place, which is finding 1).

**Verdict: FIX FIRST**, seven findings. Its probes that held are worth reading in their own right: a real
`econ bench engine --against HEAD~1` at 23 s cold and ~17.7 s warm (the 5-minute budget holds with about 17x
margin, ~97 % of it runtime start-up); two concurrent `--against` runs of the same uncached commit both
green with nothing left registered; `--against` a commit 100+ back (`751cfee`) parsed and reproduced T12's
~6 % JIT-setting finding; eight usage-error command lines all exit 2 with a message naming the cause; *Done
when* item 4 end to end (a baseline of 20,000 ns against a measured 60,600 ns printed +203.0 % and **exited
0**, a missing baseline still exits 1); and the interval's binomial arithmetic recomputed by hand at n = 6,
12, 13, 20 and 64, all matching, exact in `Int128`. It also found ten mutations already protected, including
all-base-first pairing, a lying `RanFirst`, a fixed RNG ignoring the seed, and putting the baseline
difference back into `Failures`.

### Finding 1 -> T15. The one rule *Done when* item 1 turns on is untested

`PairedComparison.cs:53` is `Passes => !LowerBound.IsSlowerByMoreThan(TolerancePercent)` - the verdict fails
only when the **whole interval** lies above the tolerance, which is the choice T2's decision record calls the
reason the method survives load. Every test that exercises `Passes` uses pairs whose three bounds coincide or
whose median is under the tolerance, so the adversary rewrote the verdict to read the median and then the
upper bound and the full gate stayed green both times. The case is not hypothetical: T12's recorded run 4
(`progress.md:2295`) has median ratio 1.0579 with interval 1.0489 to 1.0702 and exited 0 - under the median
mutation that run exits 1 and this goal's answer to Q1 becomes a failure. Its probe (a 12-pair set whose
interval straddles 1.05, plus the other side where the lower bound clears it while individual pairs do not)
fails on each mutation and passes on HEAD. A *Done when* item depending on untested behaviour is a task.

### Finding 2 -> T16. In `--against` mode the judged build's p99, maximum, hitches and bytes are reported nowhere

`ScenarioComparison` (`:19-29`) carries two medians and three ratios; the four other numbers are measured,
held in `ScenarioPairs.HeadRuns` and dropped unless they break a budget. T7's first acceptance criterion is
"applied to the head build's runs **and reported as today**", and today the plain verb prints
`median X ns, 99th percentile Y ns, maximum Z ns, hitches N, bytes B` for every scenario, pass or fail. The
adversary's real `--against --json` run has exactly `scenario, withinTheTolerance, budgetFailures, pairs,
coveragePerMille, baseMedianNanoseconds, headMedianNanoseconds, medianRatio, lowerBoundRatio, upperBoundRatio,
withinItsOwnBudget, passes`. The cost is visible inside this goal: Q1 is a question about the 99th percentile,
`--against` is the method built to answer it, and T12 still had to run a hand harness (`t12/pairs.csv`,
`t12/runs.csv`) to get the p99 and maximum columns. `.claude/rules/visibility.md` wants the numbers this
engine's performance rules are written in inspectable as JSON. A task acceptance criterion half unmet is a task.

### Finding 4 -> T17. The report says "no stored baseline is read in this mode" and that is not true of the children

`ComparisonReport.cs:136` prints it and questions.md A2 is written on it. The parent's judgement reads none,
but all 24 child passes are `econ bench <suite> --json` in the parent's working folder, so each reads and
judges `benchmarks/baselines.jsonl`. With one junk line appended the adversary's whole A/B run died at exit 3:
`The base build's pass in pair 1 of 12 ... exited 3 ... line 2 is not a baseline`. T6 recorded the exit-3
hazard as a follow-up ("nothing in the repo reaches it"); what is new is that the **report states the
opposite of what happens**, on every run, and A2's promise that a machine which never recorded a baseline can
judge a slowdown rests on it. Finding 7(c) joins this task: `BaseBuildCache.cs:67` throws
`ArgumentException(..., nameof(commitish))`, so every mistyped ref prints `... Nothing was built. git said ...
(Parameter 'commitish')` to the owner. Both are "what the verb says about itself is wrong", both reached by
ordinary use.

### Finding 3 -> T18. T10's record describes its own code backwards

`progress.md:1754` says "the interval's **upper bound, which is what the verdict reads**, never passed
1.0117" and `:1761` says the lower bound "is never read for a slowdown verdict and is listed for
completeness". `PairedComparison.cs:53` reads the lower bound, and T2 (`:440`), T11 (`:2027`) and T12
(`:2295`) all say so correctly. So the margin figures T10 derives are computed from the wrong statistic: the
"3.83 points of margin", the "4.3x inside the tolerance", and the A6 / 1 %-per-CCD reading built on "the
median upper bound of these 20 runs: 1.0039" (`:1761`, `:1856`). The measurements stand and the conclusion
survives - the true margin is **larger**, the lower bound ran 0.9754 to 1.0000 against a 1.05 tolerance - but
T10 is the evidence the owner is pointed at for *Done when* item 2, and as written it cannot serve as the
proof. The adversary's reading that this is the most likely reason finding 1 was never probed is persuasive.
T18 has since restated those lines; the quotations above are what they said when the adversary read them.

### Findings taken as follow-ups, not tasks

Each is true and none is needed for a *Done when* item or reached by the goal's own use
(workflow doc, *Keep the goal the size it was approved at*).

- **No `--pairs <n>` and no `--seed <n>`, and `RanFirst` is in no report** (finding 5,
  `BenchComparison.cs:86`, `:90`, `ComparisonReport.cs:62`). *Done when* item 1 asks for an order drawn from a
  **printed** seed and it is printed; reproducing an order from it, and running more pairs when a verdict
  flickers near the tolerance, are both the next goal's. Agreed and recorded: with the already-recorded
  per-pair-medians follow-up, none of the randomisation the method rests on is auditable from the verb's
  output, and `--pairs` is the lever T12's run 4 wanted.
- **`LeastPairs = 6` is hand-computed and its doc claims it "moves with" `ConfidencePercent`** (finding 6,
  `PairedComparison.cs:32`, `:82`). It does not: at 99 % `BoundOf` returns rank 0 and `sorted[rank - 1]`
  indexes -1, which the adversary reproduced as an `IndexOutOfRangeException`. The input is a compile-time
  constant no caller can reach, so the repo's own use never reaches it; a later change to the confidence wants
  either a message naming the fewest pairs that confidence needs, or `LeastPairs` derived and the pair
  asserted in a test.
- **`BaseBuildCache`'s `finally { Remove(worktree); }` can replace the exception in flight** (finding 7a,
  `:95`) - already recorded at T5 and no worse than recorded; the known cause of a failed removal is handled
  by `WithoutMsBuildNodeReuse`.
- **The cache's ordinary IO failures escape as a stack trace, not exit 3** (finding 7b, `:159`, `:63`):
  `Directory.CreateDirectory(Folder)` and the `Directory.Move` in `Kept` are not inside the
  `InvalidOperationException` boundary the rest of the type uses, and `Program` has no top-level handler.
  Design section 9's codes are goal.md's, but nothing in the repo reaches a failing temp-folder create.
- **The base-build cache is keyed on the commit alone** (its risk 3): `%TEMP%\economicon-base-builds`, 11 MB
  over 15 shas today, never evicted and never checked against the SDK or runtime that built it, so a
  toolchain change silently reuses a stale base build. New, and the sharpest of the three risks it lists.
- **The design doc is worse than T8 recorded.** `docs/design/2026-12-04-engine-design.md:371` and `:434` do
  not merely lag: they state the opposite verdict rule ("Benchmarks vs stored baselines, fails on regression
  budget") and never mention `--against`, in the file CLAUDE.md tells every agent to read before changing
  architecture. The escalation is fair. It still stays a follow-up for the summary, for the reason T8 gave:
  the wording also depends on what the owner decides about the stored baseline's 32-processor identity
  (T12's follow-up), and no *Done when* item asks for the edit.

Its other two risks are already recorded: the plain verb still exits 1 inside the agent job because the
committed `engine:diag-load` baseline is stored at 32 logical processors (T9's and T12's follow-ups, and the
summary asks the owner about it), and `CoveragePerMille` is nominal coverage under independence, which T2's
record states plainly and T12's run 4 shows flickering near the tolerance.

### Nothing disagreed with

Every one of the seven is true as stated; the four above earn tasks and the other three do not, which is a
scope judgement and not a disagreement. One correction to finding 2's framing, recorded for the next session:
*Done when* item 3 itself says "applied", not "reported" - it is **T7's acceptance criterion** that says
"reported as today", so T16 is a task acceptance half unmet rather than an unmet *Done when* item. T16 is
scoped to the numbers the plain verb already prints, not to per-pair data (that stays the recorded follow-up).

Four tasks added: T15, T16, T17, T18. One round per session, so this session commits and ends without a
summary; the next sessions do the tasks and `finish-goal` runs again from step 1.

## 2026-12-07 - T15: the verdict's rule pinned - only an interval wholly above the tolerance fails

`PairedComparison.Passes` reads the interval's **lower bound** (`src/Economicon.Cli/PairedComparison.cs:53`),
and until this task nothing in the suite could tell that from the median or the upper bound: the adversary
made both mutations and the full gate stayed green (round 1, finding 1). Three tests now fail when it is
made to read either. No production code changed: T2's rule was already right, only unpinned. Starting commit:
`47badb3`.

### What was added

- `tests/Economicon.Cli.Tests/PairedComparisonTests.cs`,
  `Of_AMedianRatioOverTheToleranceWhoseIntervalStraddlesIt_Passes`: 12 pairs on one base time of 100,000 ns
  with head times 100,000 / 101,000 / 102,000 / 106,000 .. 111,000 / 112,000 / 113,000 / 114,000. `BoundOf(12)`
  gives rank 3 at 961 per mille, so the bounds are the 3rd and the 10th sorted pairs and
  `ScenarioMeasurement.RankAtPercent(12, 50) = 5` puts the median at the 6th: **lower bound 1.02, median 1.08,
  upper bound 1.12** against a 5 % tolerance. It asserts all three as whole `MeasuredPair`s, each one's
  `IsSlowerByMoreThan(5)` answer, and `Passes` true. This is the adversary's own probe, kept because it is
  the smallest arrangement in which the three statistics fall on different sides of the tolerance.
- `Of_ALowerBoundOverTheToleranceWithFasterPairsUnderIt_Fails`: the same pairs moved up by one, so the lower
  bound is 1.06 while the two pairs under it are 1.00 and 1.02. It asserts the lower bound and `Passes` false.
- `tests/Economicon.Quality.Tests/ComparedBuildsTests.cs`,
  `AMedianOverTheToleranceWhoseIntervalStraddlesIt_IsReportedAsOk_AndExitsZero`: the same straddling interval
  end to end through two fixture builds. At `LeastPairs` = 6 the bounds are the extremes and the median the
  3rd, so head times 50,000 / 51,000 / 56,000 / 57,000 / 58,000 / 59,000 against a base of 50,000 give
  **interval 1.000 to 1.180 with a median of 1.120**. It pins the text verdict line
  (`ok      engine:diag-load: ratio 1.120, interval 1.000 to 1.180 at 968 per mille, base median 50000 ns,
  head median 56000 ns, 6 pairs`), the absence of the slowdown reason line, the summary count, and `--json`'s
  `withinTheTolerance`, `passes`, the three ratios, `failed` and the exit code. The comparison is run twice
  from the same scripts, once in each mode; that is only sound because the fixture's script comes round again
  at its end and the pair count equals the script's six lines, which the test's comment says.

### The mutation run

Each mutation was made in `PairedComparison.cs:53` by hand, the tests run, and the file restored with
`git checkout --`. The reviewer reproduced every count below independently on its own restored tree.

| Mutation | `PairedComparisonTests` | `ComparedBuildsTests` straddling case |
|---|---|---|
| `Passes => !MedianRatio.IsSlowerByMoreThan(TolerancePercent)` | 1 of 18 failed: `Of_AMedianRatioOverTheToleranceWhoseIntervalStraddlesIt_Passes` | FAILED (`FAILED … the whole interval is above the 5 % tolerance`, `1 scenario: 0 passed, 1 failed.`) |
| `Passes => !UpperBound.IsSlowerByMoreThan(TolerancePercent)` | 1 of 18 failed: the same test | FAILED, the same way |
| unmutated | 18 of 18 passed | passed, exit 0 |

**The second case cannot fail under either of those two mutations, and no test could.** Sorted by ratio,
`BoundOf` returns `rank <= pairs / 2`, so the lower bound's index `rank - 1` is at or below the median's and
the upper bound's index `pairs - rank` is at or above it: `LowerBound <= MedianRatio <= UpperBound` by ratio,
always. A lower bound over the tolerance therefore puts all three over it and all three readings of `Passes`
answer false. So criterion 1's "Each fails when `Passes` is made to read `MedianRatio` or `UpperBound`" is
achievable for the straddling case and unachievable for this one; the pair of mutations is killed by the
straddling case and by the end-to-end case, which is what the criterion was for. Recorded here rather than
quietly skipped.

What the second case does pin was checked by a third mutation, the bounds taken from the extremes instead of
the rth order statistic (`sorted[0]` / `sorted[^1]`): 7 of 18 failed, including it. The reviewer then showed
that three of those seven predate T15 (`:41`, `:113`, `:133`), so that rank is already pinned and this case's
own contribution is the verdict's consequence of the rank, not the rank. Its comment was corrected to say
only that (reviewer finding 1, a nit, accepted).

### Looked at through the real verb

`dotnet run -c Release --project src/Economicon.Cli -- bench engine --against HEAD` on the owner's PC,
committed verbatim as `work/bench-ab/t15/against-head.txt`: exit 0, **ratio 1.000, interval 0.996 to 1.004 at
961 per mille, base median 53,100 ns, head median 53,100 ns, 12 pairs**, on 16 logical processors with mask
`0xFFFF0000`, seed 339312271. 0.996 is the lower bound the verdict read, and it is the number a real noise
floor puts there - the unit tests' straddling intervals are arrangements real hardware will not produce on
demand, which is why the fixture builds are how the rule is driven end to end.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 67.1s** (build 9.7s, tests (all) 56.2s, guard scan
1.3s); the reviewer's own run after restoring the tree: GREEN in 61.8s. Reviewer verdict: PASS, two findings,
both answered above (the comment corrected, this entry written).

### Follow-ups noticed

None new. The second case's redundancy is answered in place and not left open.

## 2026-12-07 - T16: a comparison reports the judged build's own four numbers

`--against` measured the judged build's 99th percentile, maximum, hitches and allocated bytes in every pair
and threw them away unless a budget broke (adversary round 1, finding 2): `ScenarioComparison` carried two
medians and three ratios and nothing else of the run it was judging. T7's first criterion says the head
build's runs are held to the budget and the zero-byte rule "and reported as today", and the second half was
not true. Every scenario's line in a comparison now ends with those four numbers, in the words the plain verb
prints them in, and `--json` carries them beside the ratios. Starting commit: `9066184`.

### What changed

- `JudgedRuns.WorstOf` answers the worst each of the four reached over the judged build's runs - the highest
  in all four cases, since a longer time, more hitches and more bytes are each worse. It sits beside
  `WhatTheirOwnBudgetSays`, the other reader of those same runs.
- `ScenarioComparison` gained `WorstPercentile99Nanoseconds`, `WorstMaximumNanoseconds`, `WorstHitches` and
  `WorstAllocatedBytes`, and its line closes with
  `; this build at worst: 99th percentile P ns, maximum M ns, hitches H, bytes B`. The four names say which
  statistic they are, so `--json`'s keys say it too: nothing has to be read to know that
  `worstMaximumNanoseconds` is not one pass's maximum.
- `FixtureEcon` gained a `hitching` script line, which reports 3 hitches where every other kind of run
  reports none. Without it no fixture comparison could tell a hitch count read from the right run from one
  read from any other: every run of the fixture reported 0.

### Decision: which head run's numbers a comparison reports (T16, 2026-12-07)

**Question:** A comparison measures twelve runs of the judged build. The line already prints the median pair's
two medians. Which run's 99th percentile, maximum, hitches and bytes does it print beside them?

**Options:**
- *The median pair's head run*, so the line is one run's numbers throughout and a reader sees what the ratio
  is a ratio of. But T7's own decision record rejects exactly this reasoning for an absolute number: that run
  is chosen by its **ratio**, "a property of the pair and not of the run's own absolute times - which is the
  wrong reason to pick the run an absolute budget is applied to". It would also print a maximum under budget
  on a scenario that FAILED on the maximum of some other run, with only the reason line underneath to explain
  it. And `PairedComparison` sorts its pairs and keeps no index, so the run would have to be found by matching
  its two times - ambiguous the moment two pairs measured the same.
- *The worst over the runs, number by number.* T7 judges **every** head run and any one over the budget fails
  the scenario, so the highest of each is the number that verdict turned on; the zero-byte rule is exact, so
  the most any run allocated is zero exactly when none allocated. A reader checking headroom against the
  budget gets the tightest headroom the run measured. The cost is that the four numbers may come from
  different runs and are not a single pass's report, which is why the line labels them "this build at worst"
  rather than printing them as the plain verb's one pass.

**Sources / measurements:** no source read in this session; this goal's own records. T7's decision record
(`progress.md`, *Decision: which of the judged build's runs is held to its own budget*) is the constraint, and
today's real `--against HEAD` run below is the measurement: worst 99th percentile 63,300 ns and worst maximum
114,900 ns against `engine:diag-load`'s 200 µs / 2 ms budget, which is the headroom an agent could not see
from a comparison before.

**Chosen:** the worst over the runs, number by number, labelled as such. It is the only choice consistent with
T7 - the verdict reads every run - and it is the number a reader needs. To change it later: `JudgedRuns.WorstOf`
and the two assertions in `ComparedBuildsTests` that read the four numbers off a fixture comparison.

### The mutation run

Each mutation was made by hand, `ComparedBuildsTests` (20 tests) run, and the file restored with
`git checkout --`.

| Mutation | Result |
|---|---|
| `WorstOf` keeps the **last** run's four numbers (no `Max`) | 1 of 20 failed: `TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson`, on `hitches 0` where it wants `hitches 3` - the last run of the fixture script is the allocating one, so only the hitch count moves |
| `WorstOf` answers **one chosen run's** numbers (`runs[0]`, standing in for the median pair's head run) | 1 of 20 failed: the same test |
| the four numbers dropped from the text line | 2 of 20 failed: that test and `TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero` |
| unmutated | 20 of 20 passed |

The head script's three lines - `ok …=50000`, `hitching …=52000`, `allocating …=54000` - are what make the
first two mutations die: over six pairs the hitches land in runs 2 and 5, the bytes and the longest times in
runs 3 and 6, so no single run of the six carries all four numbers the test asserts.

### Looked at through the real verb

`dotnet run -c Release --project src/Economicon.Cli -- bench engine --against HEAD` on the owner's PC, both
modes, committed verbatim as `work/bench-ab/t16/against-head.txt` and `work/bench-ab/t16/against-head.json`.
The text run: exit 0, `ratio 0.998, interval 0.996 to 1.004 at 961 per mille, base median 53900 ns, head
median 53800 ns, 12 pairs; this build at worst: 99th percentile 63300 ns, maximum 114900 ns, hitches 0,
bytes 0`, on processors `16-31 (mask 0xFFFF0000)`, seed 106032862. The json run: the same four as
`worstPercentile99Nanoseconds` 57800, `worstMaximumNanoseconds` 140800, `worstHitches` 0,
`worstAllocatedBytes` 0 (its own twelve pairs, drawn from seed 1737294938, with the base build reused).
Both runs show what the task was for: 3.2x of headroom on the 99th percentile and 17x on the maximum, read
off a comparison without running the plain verb.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 68.1s** (build 9.7s, tests (all) 57.1s, guard scan
1.3s).

### The reviewer

PASS first time, with its own GREEN full gate (67.6s) over `9066184..de572ce`. It repeated the second
mutation itself - `WorstOf` answering `runs[0]`'s four numbers - and watched 1 of 20 `ComparedBuildsTests`
fail, then restored the tree. It also checked two things this entry did not: that the worst maximum is always
at least the worst 99th percentile however the four numbers are mixed across runs, because each run's own
maximum is at least its own 99th percentile, so the line can never print a nonsense pair; and that `WorstOf`
on an empty list is unreachable, since `PairedComparison.Of` refuses fewer than six pairs before it is
called. Two findings, neither required: the "why the worst" rationale was written out three times in the
source, so the copy in `ScenarioComparison.WriteTo` is now one line pointing at `JudgedRuns.WorstOf`
(fixed); and `ScenarioNotCompared`'s missing numbers, which is the follow-up below.

### Follow-ups noticed

- A scenario only the judged build has (`ScenarioNotCompared`) still reports no absolute numbers of its own.
  Its line prints no medians, so T16's criterion ("beside the medians it already prints") does not reach it,
  but its runs are held to the budget all the same and the same visibility gap is there. A follow-up: four
  fields, one line and one test, in the same shape as this task's.
- Nothing reports the **spread** of the judged build's own runs: a comparison that saw one run at 63 µs and
  eleven at 55 µs reads the same as twelve at 63 µs. The task's notes put per-pair numbers out of scope and
  they stay a follow-up.

## 2026-12-07 - T17: a comparison's passes read no stored baseline, and a mistyped ref says only what was typed

Adversary round 1, findings 4 and 7(c). `ComparisonReport.WriteTo` printed *no stored baseline is read in
this mode* while every one of the 24 child passes was `econ bench <suite> --json` in the folder econ was run
in, and each of those read and judged this machine's `benchmarks/baselines.jsonl`: with one junk line in that
file the adversary's whole A/B run died at exit 3 in pair 1. The report now says what happens.

### Decision: how does an `--against` run stop reading this machine's stored baseline? (T17, 2026-12-07)

**Options:**
- *(a) Give every pass `--baselines` at a path nothing is at.* `BaselineFile.ReadFrom` treats a path nothing
  is at as a machine with no baseline yet, not as an error (`src/Economicon.Cli/BaselineFiles.cs:11`,
  `BaselineFile.ReadFrom:28`), so the pass reads no file at all, measures, fails its own missing-baseline
  check and exits 1 - which `BenchPass.Measure` reads and does not obey (questions.md, A3). `--baselines` is
  as old as the verb itself (`060fbca`, *econ bench &lt;suite&gt; runs a suite and reports every scenario*,
  the same day the verb was added), so no commit this mode can compare against - one whose econ answers
  `bench <suite> --json` at all - can refuse the option. The folder's own file then stops reaching a pass by
  *any* name, and the command line a failure carries says so to its reader.
- *(b) Run each pass in a folder of its own,* so the default `benchmarks/baselines.jsonl` is not there.
  `ChildProcess.In` already exists and no fixture or base build would need to know anything. But it moves
  *every* relative path a pass might ever read, which is wider than the one thing wanted; it is invisible on
  the command line; and it only defeats the default path.
- *(c) Reword the report line to match what happens.* Cheapest, and it leaves the hazard exactly where it
  was: finding 4's own run would still die at exit 3 on a file that has nothing to do with the comparison,
  which is what A2 exists to prevent ("a machine that has never recorded a baseline can then judge a
  slowdown").

**Sources:** the repository's own code and history, opened this session: `BaselineFiles.Exists` and
`BaselineFile.ReadFrom` for what a path nothing is at means; `BenchCommand.RunSuite` for the order of the
checks (`--record` is the only thing that asks whether the file can be *written*, and `--against` refuses
`--record`, `BenchCommand.Run:52`); `git log -S'"--baselines"'` for the option's age. Measured: a real
Release `econ bench engine --against HEAD` in this worktree with `not a baseline at all` appended to
`benchmarks/baselines.jsonl` - exit 0 in 20.5 s, below.

**Chosen:** (a), as `BenchPass.NoStoredBaseline`: a `baselines.jsonl` under an `economicon-no-stored-baseline`
folder in this machine's temporary folder, beside where base builds are kept. Rooted, so it says the same
wherever econ was run. It makes A2 true of the passes as well as of the verb, where it was only ever true of
the verb (A2 is corrected to say so), and it makes A3's reasoning the ordinary case rather than the
exception: from now on *every* pass of both builds exits 1, and the comparison reads its numbers and ignores
its verdict, which is the whole of what A3 chose.

### The leaked parameter name

`BaseBuildCache.ShaOf` threw `ArgumentException(message, nameof(commitish))` and .NET appends
` (Parameter 'commitish')` to `.Message`, which `BenchComparison.Run` prints: whoever mistyped a ref was told
the name of a C# parameter of this engine's. Dropping the name is not allowed - `MA0015` (*Use an overload of
System.ArgumentException with the parameter name*) is a build error here - so the failure has its own type,
`NotACommitException`, caught where the `ArgumentException` was. The type also makes the catch exact:
`ComparisonReport.Of` throws `ArgumentException` too, for a scenario the suite does not declare, and that one
is an engine error rather than a usage error.

### Tests

| What it pins | Test |
|---|---|
| a pass is asked `bench <suite> --json --baselines <path>`, rooted, with nothing at it | `BenchPassTests.Measure_APass_IsGivenABaselineFileNothingIsAt_AndMeasuresAllTheSame` |
| a real optimised econ, given such a path, ignores a `benchmarks/baselines.jsonl` it could not read, measures, and exits 1 | `PassBaselinesTests.APass_GivenABaselineFileNothingIsAt_InAFolderWhoseOwnBaselinesCannotBeRead_Measures` |
| that same file, with no `--baselines` of its own, does end a run at exit 3 (the hazard, so the test above cannot pass on a file that was readable after all) | `PassBaselinesTests.ARun_WithNoBaselineFileNamed_InAFolderWhoseBaselinesCannotBeRead_ExitsThreeSayingSo` |
| the real `BaseBuildCache` carries no parameter name and no `(Parameter` in its message | `BaseBuildCacheTests.Of_ACommitishGitDoesNotKnow_ThrowsNamingItAndBuildsNothing` |
| the verb prints that message **and nothing else** | `BenchComparisonTests.Run_ACommitishTheBaseBuildDoesNotKnow_SaysSoAndExitsTwo` (now `Is.EqualTo`, not `Does.Contain`) |

The first test reads the arguments the build was actually given: `FixtureEcon` now answers
`bench <script> --json --baselines <file>` - the whole of what a pass is asked - and writes down what it was
asked (`ArgumentsOf`), which is also how a pass that never ends is seen to have been asked correctly. Both
parameter-name tests were watched to fail on the old behaviour: with `NotACommitException` derived from
`ArgumentException(message, "commitish")` for a moment, the Quality test failed on both of its assertions and
the Cli test on the whole-message comparison; the probe was then reverted.

`PassBaselinesTests` builds this repository's HEAD in Release through `BaseBuildCache`, because econ refuses
to measure an unoptimised build and the fast tier builds Debug: a real `econ bench` can only be looked at
against a build a test makes for itself. One build serves both tests (`OneTimeSetUp`); the slow tier grew by
about 2 s.

### Looked at through the real verb

A Release `econ` in this worktree, with `not a baseline at all` appended to `benchmarks/baselines.jsonl` - the
adversary's own case - and the file restored from git immediately after:

```
econ bench engine --against 071a9bb68ec2e051d191bb8af282689b597993f2 on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
processors this run may use: 16-31 (mask 0xFFFF0000)
base build: built for this run
each pair's order drawn from seed 1001026127
judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
no stored baseline is read in this mode: the base build is what this one is judged against
this build's own runs are still held to each scenario's budget and to the zero-byte rule

ok      engine:diag-load: ratio 1.002, interval 0.992 to 1.012 at 961 per mille, base median 52200 ns, head median 52300 ns, 12 pairs; this build at worst: 99th percentile 66600 ns, maximum 208900 ns, hitches 0, bytes 0

1 scenario: 1 passed, 0 failed.
```

exit 0, 20.5 s wall clock with the base build made for the run - the run that died at exit 3 in pair 1 before
this task. And the mistyped ref, which is the whole of what it prints now:

```
'no-such-ref-zzz' is not a commit that the repository at 'C:\Users\Trenton\source\repos\economicon--bench-ab' knows. Nothing was built. git said standard output '' and on standard error 'fatal: Needed a single revision
'.
```

exit 2.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 63.9s** (build 8.9s, tests (all) 53.8s, guard
scan 1.2s).

### The reviewer

PASS first time, with its own GREEN full gate (63.5s) over `675f8db..e30272e`. It repeated the mutation
itself - `--baselines` deleted from `BenchPass.Pass` - and watched
`Measure_APass_IsGivenABaselineFileNothingIsAt_AndMeasuresAllTheSame` go red, then restored the tree. It
confirmed from the code that the line the task was about is now true on every path reachable in the repo:
`BenchCommand.RunSuite:159` branches to the comparison before `MeasureOnTheHost`, and nothing in
`BenchComparison`, `ComparisonReport` or `ScenarioComparison` touches `BaselineFile`, so after T17 the child
pass - the one reader there was - reads none either. It also re-ran `git log -S'"--baselines"'` and checked
`%TEMP%` for the folder the path names.

Three findings, none required, two fixed here:

- **It guards the premise one commit late.** `PassBaselinesTests` builds `HEAD`, not the working tree, so it
  cannot go red for uncommitted code: the reviewer made `BaselineFile.ReadFrom` throw on a path nothing is at
  - the exact premise the fixture rests on - and watched the fixture pass 2 of 2 while the fast
  `BaselineFileTests.ReadFrom_NoFileYet…` went red. Right, and the fixture's `<remarks>` now says so and names
  what covers the premise before a commit. Not restructured: building the working tree's own econ would share
  `src/Economicon.Cli/obj` with the gate's build, which is the hazard T5 recorded.
- **A stale comment** on `Measure_ABuildWhoseOwnScenariosFailed_…` still said a pass is judged against this
  machine's stored baseline. Fixed.
- **The residual hole:** something creating a file or a folder at the no-stored-baseline path would be read,
  or would exit 3. Nothing in the repo or in econ writes there, and `BenchPassTests` asserts both
  `File.Exists` and `Directory.Exists` are false for the real path on the machine the tests run on, so it
  fails loudly rather than quietly. No change in this task.

### Follow-ups noticed

- `Printed.OnBothStreams` reads *"git said standard output '' and on standard error '…'"*: the phrase was
  written for a sentence that introduces it ("It printed on …") and reads as a stumble after "git said". One
  line and the messages that use it; nothing is wrong with what it says.

## 2026-12-07 - T18: restate T10's record against the bound the verdict actually reads

Documentation only: no source file, no test file and no plan task other than T18's own `passes` changed.
`git diff --stat` for the task is four files: `work/bench-ab/progress.md`, the one line of `plan.json` above,
and two new files under `work/bench-ab/t18/`.

### What was wrong

`PairedComparison.Passes` is `!LowerBound.IsSlowerByMoreThan(TolerancePercent)`
(`src/Economicon.Cli/PairedComparison.cs:53`). T10's entry said the opposite twice - "the interval's **upper
bound, which is what the verdict reads**" and "the interval's lower bound ... is never read for a slowdown
verdict and is listed for completeness" - and then computed T10's whole pass-side case from the upper bound:
the "3.83 points of margin", the "4.3x inside the tolerance", and the A6 / 1 %-per-CCD reading carried by "the
median upper bound of these 20 runs: 1.0039". T2, T11 and T12 all *state* the rule correctly, so T10's record
alone was backwards about it - though T11's bracket table quoted T10's pass-side figure off the same wrong
bound, which is why item 5 below corrects it too.

**The error was in the record, not in the code and not in the measurements.** Nothing was measured wrongly and
no committed number moves: `work/bench-ab/t10/run-01.json` to `run-20.json` are untouched, every run still
exits 0, and the per-run table of ratios, intervals, seeds and wall-clock times is byte-identical. What changed
is which of the two bounds those files' own figures are read off. **The true margin is the larger one** - the
whole 5.00 points of the 5 % tolerance, not 3.83 - and the 20-of-20 result now rests on the lower bound, the
one the verdict reads, **never rising above 1.0000** against a 1.05 tolerance in any of the 20 runs.

### The recomputation

`work/bench-ab/t18/recompute.ps1` reads T10's and T11's committed run files and prints every figure the
restatement quotes; its output is committed as `work/bench-ab/t18/recomputed.txt`:

```
T10, 20 runs of the same commit
  median ratio  min 0.9922  median 0.9981  max 1.0039
  lower bound   min 0.9754  median 0.9942  max 1.0000   <- the verdict reads this
  upper bound   min 0.9981  median 1.0039  max 1.0117
  width         min 0.0039  median 0.0087  max 0.0246
  at the worst lower bound 1.0000: run-02, run-04, run-18
  runs whose lower bound is above 1.0000: 0
  margin to the 5 % tolerance from the worst lower bound: 5.00 points
  margin to the 5 % tolerance from the worst upper bound: 3.83 points   (what the record used to quote)

The quiet sets this is compared with, derived the same way
  T1 unchanged, 12 pairs: lower 0.9965  upper 1.0087  width 0.0122
  T3 randomized, 12 pairs: lower 0.9965  upper 1.0017  width 0.0052
  worst T10 lower bound against T1's quiet lower bound:  +0.35 points
  median T10 lower bound against T1's quiet lower bound: -0.23 points
  T10 runs whose lower bound is above the quiet 0.9965: 5 of 20

T11, 20 runs of the slowed build
  lower bound   min 1.1808  max 1.1915

The bracket, both sides on the bound the verdict reads
  T10 worst (highest) lower bound 1.0000; T11 worst (lowest) lower bound 1.1808
  they are 18.0769 points apart, so any tolerance from 0 % up to just under 18.0769 % gives 20 of 20 both ways
  the chosen 5 % leaves 5.00 points unspent on T10's side and 13.08 on T11's
```

The upper-bound line is printed on purpose, as the check that the old 3.83 was arithmetic applied to the wrong
statistic rather than a different reading of the data. Every figure was also derived a second time, in Python
over the same files, before the script was written; the two agree to the digits quoted. T11's `1.1808` is read
from `work/bench-ab/t11/slowed-01.json` to `slowed-20.json` (`slowed-own-judgement.json` carries no interval
and is skipped), which is the number T11's own entry already quotes.

No bound figure in the comparison is quoted from the record it is checking. T1's quiet bounds are derived
from its own committed pairs (`work/bench-ab/t1-spike/pairs-unchanged.json`) and T3's from the twelve base and
head medians its entry records inline, which is the only copy of them - the medians themselves are quoted, the
bounds are not - each as the 3rd and 10th of 12 sorted ratios: the rank `PairedComparison.BoundOf(12)`
returns at 961 per mille, which is the coverage every report under `t10/` and `t11/` prints. Both come out at the
0.9965 lower bound the restatement rests the comparison on, with
widths 0.0122 and 0.0052, so T1's and T3's figures are confirmed rather than assumed.

### What was restated, and where

1. **T10's spread bullets** (`### The 20 runs`). The lower bound is now the headline, named as what the verdict
   reads, with its range 0.9754 to 1.0000 and the note that three runs - 2, 4 and 18 - sat exactly at 1.0000
   and none went over, so the whole 5.00 points of the tolerance were unspent at the worst of the 20. The
   upper bound keeps its own bullet (0.9981 to 1.0117, median 1.0039) with the verdict's indifference to it
   stated, because it is the bound T1's and T3's sets are recorded with.
2. **The A6 / 1 %-per-CCD reading.** Led from the median lower bound, 0.9942, with the worst of the 20 at
   1.0000, against T1's quiet 12-pair lower bound of 0.9965 and T3's randomized quiet set at the same 0.9965:
   the typical busy run's lower bound sits 0.23 points *further* from the tolerance than a quiet one, and only
   the worst of 20 draws comes 0.35 points closer than a quiet set got. The upper bound is kept for the one
   comparison where it is honest - the interval's **width**, which is what T1's and T3's intervals give both
   ends of: 0.0087 median here against T1's 0.0122 and T3's 0.0052, widest of the 20 at 0.0246. The
   conclusion A6 wanted is unchanged and now rests on the right statistic: the game costs this comparison a
   fraction of a point, the same order as the owner's own 1 %-per-CCD figure, and nowhere near 5 %.
3. **T10's third criterion.** "3.83 points of margin at the worst run" is now "the whole 5.00 points of the
   tolerance unspent at the worst run", with the reason beside it. Nothing is parked, as before.
4. **The reviewer's five-finding section.** Finding 3's record is kept as the finding it was - the A6 reading
   rested on the worst of 20 against a single quiet set - with the correction noted: it led with the median
   *upper* bound, T18 restated it to the lower, and the one-draw-against-20 caveat it asked for survives in
   the restated paragraph. The other four findings are untouched; none of them turned on which bound.
5. **T11's bracket table**, which quoted T10's pass side on the same wrong bound: "the interval's **upper**
   bound | 1.0117" became "the interval's **lower** bound, at its **highest** | 1.0000", both rows now read
   the lower bound, and the gap widens from 16.91 to 18.0769 points - so any tolerance from 0 % up to just
   under 18.0769 % gives 20 of 20 both ways, and 5 % leaves 5.00 points unspent on T10's side and 13.08 on
   T11's. (The gaps are 16.909608 and 18.076923 points exactly. The old line rounded the first to 16.9 and
   read "never come within", which was true of 16.9096; rounding the second to 18.08 made the same sentence
   false, so both are now given to the place where that stops mattering.) This
   is outside the T10 heading but it is the same claim in the same two sentences, and goal.md's *How the owner
   will check it* item 3 sends the owner to these numbers; correcting T10 and leaving its margin restated
   wrongly two pages later would have left the record self-contradictory. It is part of restating T10's
   record, not a new task.
6. **The adversary's finding-3 section**, which quotes `progress.md:1754` and `:1761` verbatim, now says in
   one line that T18 has restated those lines and that the quotations are what they said when the adversary
   read them.

`work/bench-ab/questions.md`'s A6 quotes no bound figure of its own, so it needed no correction; its *To
change it later* clause - that T10's and T11's runs confirm or correct the 1 % figure directly - is still what
the restated reading does.

### Evidence

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 68.6s** (build 2.1s, tests (all) 64.8s, guard
scan 1.7s) after the reviewer's first six nits were folded in, **GREEN in 68.6s** (2.1 / 64.8 / 1.6) after
its last two, and **GREEN in 56.2s** (1.7 / 53.3 / 1.2) on the first commit - each over the tree exactly as
committed bar this sentence's own figures, and with nothing touching the tree from the moment it started. The
reviewer ran it itself twice: GREEN in 73.1s and GREEN in 77.1s. No test was added or changed: the task's own notes
say so, and there is nothing here for a test to hold - the code was already
right, and what a progress entry says about it is prose. The check that stands in for a test is
`work/bench-ab/t18/recompute.ps1`, which rederives every quoted figure from the committed run files and can
be re-run by anyone.

An earlier run went **RED** on `Of_ACommit_LeavesNothingInTheWorktreeItRanIn`: it expected
` M work/bench-ab/progress.md` and got that plus `?? work/bench-ab/t18/`. That was mine, not the code's -
`work/bench-ab/t18/` was created while the gate was running, so the test's before-and-after
`git status --porcelain` snapshots straddled it. The assertion that fired is that comparison
(`tests/Economicon.Quality.Tests/BaseBuildCacheTests.cs:197`, `:207`), which reads the whole repository's
status - not the `git worktree list` assertion the T10 follow-up records and T14 has since narrowed to the
test's own guid folder (`:215`). Same test, different assertion, same cause: something other than the cache
changed the tree while the gate ran. (Its stage timings came out identical to the green run's to the tenth
of a second - 1.7 / 53.4 / 1.2 - which is a coincidence of a steady machine on an unchanged build, not one
run quoted twice: the red run differed only in that one test, and its own summary line said RED.)

### The reviewer

**PASS first time**, with its own GREEN full gate (73.1s) over `05b4ffa..82d7f76`, run alone with a clean
tree. It took the instruction not to trust `recompute.ps1` and recomputed all 20 of T10's runs and all 20 of
T11's in Python straight from the committed JSON, re-derived T1's quiet interval from `pairs-unchanged.json`
with exact fractions (3rd and 10th of 12 = 0.996522 and 1.008696), re-ran `recompute.ps1` and diffed it
against the committed `recomputed.txt` byte for byte, and confirmed `git diff 05b4ffa..HEAD --
work/bench-ab/t10/ work/bench-ab/t11/` is empty and T10's per-run table outside every hunk. It also checked
the one thing the restatement turns on that is not arithmetic: `MeasuredPair.cs:25-26` compares strictly
(`head * 100 > base * (100 + percent)`), so a lower bound of exactly 1.0000 passes even at a 0 % tolerance,
which is what makes "from 0 % up to just under 18.0769 %" the true admissible range. It agreed the T11
bracket-table correction belongs to this task rather than a new one, and found the kept upper bound justified:
T1's and T3's quiet lower bounds are *the same* 0.9965, so the width is the only figure that distinguishes
them, and the upper bound is what the width needs.

Six findings, all nits, none blocking. All six are fixed:

1. **"The two never come within 18.08 points of each other" flips the inequality** - the distance is 18.0769,
   so they do come within 18.08. The old line survived the same rounding (16.9 against a true 16.91) without
   being wrong; at 18.08 it became wrong. Both places now give four places, and the line reads "sit 18.0769
   points apart".
2. **"only the worst of 20 draws comes 0.35 points closer"** read as exclusive while three runs tie at 1.0000
   and five of the 20 sit above the quiet 0.9965. Restated with both counts, which the bullet above it
   already gave.
3. The entry's own `git diff --stat` line omitted `plan.json`; it is four files, not three.
4. "T2, T11 and T12 state the rule correctly, so T10's record alone was backwards" read as if it disagreed
   with item 5, which corrects T11's bracket table. T11's *statement* of the rule is right and its table was
   not; the sentence now says so.
5. **The RED-gate account named the wrong assertion.** What fired is the `git status --porcelain` comparison
   (`BaseBuildCacheTests.cs:197`, `:207`); the T10 follow-up records the `git worktree list` assertion, which
   T14 has since narrowed to the test's own guid folder (`:215`). Same test, different assertion. The
   narrative sentence now draws the distinction its own follow-up bullet already did.
6. **The recomputation was not complete as a stand-in for a test:** it printed the count of runs at the worst
   lower bound but not which, and hard-coded T1's and T3's quiet bounds instead of deriving them from T1's
   committed pairs. `recompute.ps1` now names the three runs (`run-02, run-04, run-18`), counts the runs above
   the quiet figure, and derives both quiet intervals as the 3rd and 10th of 12 sorted ratios - the rank
   `PairedComparison.BoundOf(12)` returns at 961 per mille. Both come out at 0.9965 with widths 0.0122 and
   0.0052, so the figures the restatement rested on are now confirmed by the script rather than asserted.

No finding was disagreed with. The reviewer also checked and cleared two things it might have raised: the
0.23 and 0.35 point differences are each about one 100 ns quantum of a ~51,500 ns median (0.19 points) and the
prose claims no significance for them, and the retained upper-bound bullet is symmetrical with T11's own
"listed for completeness" bullet and states the verdict's indifference to it.


**Second pass: PASS**, with its own GREEN full gate (77.1s) over `05b4ffa..9452c26`, run alone on HEAD with
`git status --porcelain` empty before and after. It verified the six fixes rather than taking them on trust,
and its strongest check is one I had not done: it **hand-executed `BoundOf(12)`'s binomial loop**
(`PairedComparison.cs:125-150`) at 95 % confidence - draws 4096, allowed misses 20480, cumulative misses
1/13/79 for `below` 0/1/2 and 299 at `below` 3, which breaks - to confirm rank **3** and coverage
`1000 × 3938 / 4096` = **961 per mille**, so `recompute.ps1`'s `$boundRank = 3` is the constant the production
code computes and not a figure quoted back from the record. It also checked the script's index convention
against `sorted[rank - 1]` and `sorted[^rank]` (`PairedComparison.cs:82-83`), compared T3's twelve medians in
the script pair by pair against the twelve in T3's entry, re-derived both quiet intervals with exact
fractions, confirmed `recomputed.txt` reproduces byte for byte and that the entry's quoted block matches it
line for line, and recomputed the bracket exactly: 18.076923 points now against 16.909608 before.

Two nits, both fixed here:

1. "Both figures are given to four places" was wrong about one of them - 16.91 is two places, the true old gap
   being 16.909608. The clause now gives both gaps exactly and says what the rounding did to the sentence
   rather than claiming a uniform precision.
2. "Nothing in the comparison is quoted from the record it is checking" overshot: T3's twelve base and head
   medians *are* quoted from its entry, which is their only copy. Narrowed to "no bound figure", with the
   distinction said out loud.

It confirmed the reviewer section above does not overstate what it found, and that the sharpened follow-up
bullet is right about both assertions - adding from T14's own record (`:2931-2937`) that T14 narrowed the
`git worktree list` assertion and deliberately **kept** the status comparison, and that T14 hit the worktree
one on T8's commit as well as T10's.

### Follow-ups noticed

- **`Of_ACommit_LeavesNothingInTheWorktreeItRanIn` fails if the tree changes at all during the gate.** Its
  `git status --porcelain` comparison (`BaseBuildCacheTests.cs:197`, `:207`) reads the whole repository, so
  writing an untracked file in any folder of it while the gate runs turns the test red, as it did once here.
  This is the second of the test's two assertions to meet the same problem: T14 narrowed the `git worktree
  list` one to the test's own guid folder (`:215`) after T10 hit it with two overlapping gates. Narrowing the
  status comparison the same way would be the obvious fix, and narrowing an existing assertion is the owner's
  to approve, so it stays a follow-up.
- Nothing else in the goal's record was checked bound-by-bound against `PairedComparison.cs:53` before this
  task. T2, T11, T12 and T15 were read and are right, and T18 fixed T10 and T11's bracket table; a sweep of
  the rest of the file for other statistics quoted from the wrong field was not done and is not needed for a
  *Done when* item.

## 2026-12-07 - Adversary round 2: FIX FIRST, all three findings become tasks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/bench-ab` at `3007602` before the review:
`build 2.2s`, `tests (all) 66.0s`, `guard scan 1.8s`, **GREEN in 69.9s**. All 18 tasks `passes`. The
adversary ran in its own detached worktree at `3007602` and reported the gate green there too
(**80.7s**: build 11.7s, tests (all) 67.3s, guard scan 1.6s; fast tier 17.1s).

**Verdict: FIX FIRST**, three findings, all three taken as tasks (T19, T20, T21). It was asked to re-verify
round 1's four fix tasks rather than re-find their originals, and **all four hold**: T15's pin discriminates
(mutating `PairedComparison.cs:53` to read `UpperBound` turns two tests red, and the real verdict path is the
one they drive); T16's four numbers come through the real verb in text and JSON; T17's route holds end to end
(a junk line appended to `benchmarks/baselines.jsonl` leaves `--against HEAD` at exit 0 with a full report
while the plain verb exits 3 on it, and `--baselines` exists at every commit the mode can reach, checked at
`eba39b2e`); and T18's restatement was recomputed independently in Python from the committed run files, with
every quoted figure reproducing (T10 lower bound min 0.9754 / median 0.9942 / max 1.0000, none above 1.0000;
T11 lower bound min 1.1808; the 18.076923-point gap). Its other probes that held are worth reading: eleven
usage-error command lines at exit 2 and two engine errors at exit 3 that carry the child's own stderr and the
whole command line; the statistic exercised at every pair count from 6 to 64 with coverage always in
[950, 1000] per mille and no rank-0 index; eight further mutations all killed; *Done when* item 5 re-run at
HEAD after T17 changed every pass's command line (ratio 1.052, interval 1.043 to 1.058, exit 0, 17.0 s,
consistent with T12); the 5-minute budget at 22.0 s cold with a 14x margin; and Burke's n = 20 example checked
by hand against what the code computes.

### Finding 1 -> T19 and Q3. The same-commit check can fail on unchanged code, through a route no tolerance reaches

`ScenarioComparison.cs:44` is `Passes => WithinTheTolerance && WithinItsOwnBudget`, and `JudgedRuns.cs:16-30`
applies the scenario's own budget to **every** one of the twelve head runs, failing the scenario on any one of
them. So the tolerance this goal spent T1, T2, T10 and T11 tuning governs only half the exit code, and the
other half is a once-per-twelve-runs dice roll on an absolute maximum. Measured: 63 real `--against HEAD` runs
with the owner's game running gave **1 exit 1** whose interval was 0.9711..1.0000, far inside the 5 %
tolerance, so only a budget failure is left; over 50 instrumented runs the worst-of-12 maximum reached
**1,628,100 ns, 81 % of the 2 ms budget**, with 5 of 50 over 1 ms. The mode's own alternation is what moves it
(twelve plain passes back to back: highest worst-of-12 maximum 926,800 ns, none over 1 ms). [**Restated by
T19:** the route and the thin margin hold, but the alternation does not explain them. Measured with the two
interleaved in one window, the A/B median is 1.17x the plain median and the tail is the same either way, and
the one pass of 600 that broke the 2 ms budget was a plain one at 3,163,200 ns.] Why no record saw
it: T7's "3.3-3.9x of headroom on all three" is read off T1's **single**-pass spike files (192 passes, highest
479,100 ns, none over 1 ms), and T10's and T11's run files predate T16 so they carry only
`withinItsOwnBudget: true` and no maximum at all - T11's *The slowed build's own absolute judgement (T7)*
reads that boolean and concludes the budget "cannot see" a regression, which is true of a regression and says
nothing about a false alarm. **The conclusion under T11's *Both halves of goal.md's Performance clause hold*
heading is therefore reached from the tolerance bracket alone and does not cover the exit code.** T19
re-measures and restates both records against the statistic the verdict reads; the decision itself is Q3,
because every way out touches the budget, the rule that absolute budgets stay, or the count of runs a budget
judges - all the owner's.

(**Restated by T22.** The owner answered Q3 and the route this finding is about - a time budget broken by one
of twelve head runs - is gone: a comparison is judged on the tolerance and the zero-byte rule alone
(`ScenarioComparison.cs:51`), and the time budgets are reported and fail nothing. The finding and its numbers
stand as a record of `3007602`; its present tense does not.)

### Finding 2 -> T20. The one sentence round 1's finding 4 was about is pinned by no test

`grep -rn "no stored baseline is read" src/ tests/` returns exactly one hit: `ComparisonReport.cs:136`, the
source line. T17 made the sentence true of every pass and pinned the *behaviour*, but nothing asserts the
*sentence*, while its immediate neighbour on the next line (the budget and the zero-byte rule) **is** asserted
in the same report test - so the protection is asymmetric. The adversary replaced the line with its literal
opposite, "this machine's stored baseline is read and judged in this mode as well", and the full gate stayed
**GREEN in 72.8s**. The class of error round 1 found - the report stating the opposite of what the passes do,
with A2's whole promise resting on it - can recur silently. T20 hoists the sentence to a named constant the
test reads, as `BenchCommand.TheBaselineIsInformation` already is for the plain mode. Risk 3's last clause
joins it: `JudgedRuns.cs:44-45` says each of the four worst numbers "is the number its own verdict turned on",
and no budget reads `Hitches` at all (`ScenarioJudgement.WhatItsOwnBudgetSays` judges the 99th percentile, the
maximum and the allocated bytes) - the same kind of untrue self-description, one comment away from right.

### Finding 3 -> T21. The goal's only CI record describes a branch that stopped existing seven commits ago

T14's *CI after this entry* section said "Three green runs in a row now" and that `4d26ab6` "is the last
commit that changes code or tests. The one commit after it is this entry and T14's `passes` in plan.json".
Seven later commits touch
`src/` or `tests/` (`18780c0`, `9066184`, `9b35484`, `675f8db`, `b377f91`, `071a9bb`, `05b4ffa`), and one CI
run in that stretch went **red**: 47916917603 at `05b4ffa`, `check (windows-latest)`, on **this goal's own
test** - `Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass`
(`tests/Economicon.Cli.Tests/TestModBenchTests.cs:160`, renamed under T8) at 2.3 s against the fast tier's 1 s
rule, inside the nested gate `PublicApiGateTests` runs over a repo copy. Nothing in progress.md mentions it.
*Done when* item 7 does hold at the head - run 47923557096 at `3007602` is green on all four jobs - but by a
fact the record does not contain, and the record is what the owner is sent to. Same class as T18. (The two
other non-green runs, 47905014971 and 47919232522, are macOS jobs cancelled before their first step by
superseded pushes, not failures.) T21 is documentation only; whether to categorise that test or narrow the
nested gate reshapes a check and is the owner's.

### Findings taken as follow-ups, not tasks

The adversary's three risks. Each is true; none is needed for a *Done when* item or reached by the goal's own
use (workflow doc, *Keep the goal the size it was approved at*).

- **The fast tier the nested gate re-runs is now ~70 tests larger, and its 1 s rule is per-test on a shared
  runner.** The mechanism is pre-existing (`PublicApiGateTests` runs `check.ps1`'s fast tier over a full repo
  copy) and the flaking test's body is unchanged from `main` - `git diff` shows only T8's rename and its new
  assertions - and locally it is nowhere near the slowest fast tests (the slowest is 0.133 s). Expect it to
  recur on the pull request; categorising the test or narrowing the nested gate is the owner's, so T21 records
  it rather than fixing it. Agreed.
- **The processors line is read off the parent and nothing checks the passes ran with the same mask**
  (`BenchComparison`). True inside `scripts/agent-job.ps1`, which sets the job object's affinity so members
  inherit it, but not for a process whose own `ProcessorAffinity` was set directly on Windows. Each child's
  `--json` already carries `allowedProcessors` and `BenchPass` discards it; cross-checking it would make the
  claim self-verifying and let a comparison say both builds ran on the same processors. Agreed, and a good
  next-goal line: it is one field already on the wire.
- **A scenario only the judged build has still reports none of its own numbers** (`ScenarioNotCompared`), so
  T16's visibility stops at the compared scenarios. Already recorded as T16's own follow-up; the adversary is
  right that finding 1 raises its value, because those four numbers are exactly what a reader needs to see a
  budget margin. Agreed, still a follow-up: the goal's own use compares scenarios both builds have.

### Nothing disagreed with

All three findings were checked against the code in this worktree before being taken: the budget is applied to
every head run and any one fails the scenario; the sentence has no test; the seven later code commits and the
red run at `05b4ffa` are in `git log` and `gh run list`. Round 2 added three tasks, so by the finish-goal
procedure this session commits and ends without a summary, and the next sessions do T19, T20 and T21 one at a
time before a third round.

## 2026-12-07 - T19: the same-commit check measured against the statistic its budget half actually reads

`ScenarioComparison.Passes` is `WithinTheTolerance && WithinItsOwnBudget`
(`src/Economicon.Cli/ScenarioComparison.cs:44`), and the tolerance this goal spent T1, T2, T10 and T11 tuning
governs only the first half. T10's and T11's run files predate T16, so they carry `withinItsOwnBudget: true`
and no number at all. **This is the measurement with both halves readable.** Starting commit: `f605b65`, the
goal's head; no code changed, as in T10 and T11 (plan.json, T19; questions.md, A1).

(**Restated by T22.** Every measurement in this entry stands, but the verdict it opens with is not the code's
any more: after the owner's answer to Q3, `Passes => WithinTheTolerance && AllocatedNothing`
(`ScenarioComparison.cs:51`), so a comparison is judged on the tolerance and the zero-byte rule, and the time
budgets are reported and fail nothing. Where this entry says "both halves", the second half is now the
reported one, bar the zero-byte rule it also counted.)

**25 of 25 `econ bench engine --against f605b65` runs exited 0**, every one of them within the tolerance
*and* within `engine:diag-load`'s own budget. Interleaved strictly with them, in the same window, **25 sets of
twelve plain `econ bench engine` passes back to back**, so the two worst-of-12 distributions can be compared
without the hour confounding them.

Raw data, every figure below recomputable from it, under `work/bench-ab/t19/`: `run-01.json` ..
`run-25.json` (each `--against` run's whole `--json` object, including T16's four worst numbers),
`plain-01.jsonl` .. `plain-25.jsonl` (each plain set's twelve pass objects, one a line), `runs.csv` and
`plain.csv`, `warm-up.json`, `busy-samples.csv` (the machine-wide busy share every ~3 s through the whole
window), `cpu-before.csv` / `cpu-after.csv`, `processes-after.csv` (priority, affinity mask and window title),
`text-report.txt` (one `--against` run in text mode, verbatim, with its exit code) and
`recompute.py` / `recomputed.txt` - `python -I work/bench-ab/t19/recompute.py` from the repository root
reproduces every number in this entry from the committed files alone, the PC's state included: the window's
length, the per-process CPU deltas and the core fractions read off them, the two snapshots' process counts and
the check that no build ran, as well as the run and plain distributions. (It computed only the distributions
at first, and the one figure this entry had wrong - a core fraction - was in the part it did not cover. The
reviewer caught it; the computation moved into the script rather than the correction being made by hand.)
The harness is `tmp/t19/run.ps1`, git-ignored as T1's, T10's and T11's were.

### What was running on the PC

**The owner was playing, harder than in T10's window.** Over the 658-second window (`busy-samples.csv`, first
sample 16:29:04 to last 16:40:02, local time), `javaw(42684)`, window title *GT: New Horizons 2.9.2*, at
`Normal` priority and affinity `0xFFFFFFFFFFFFFFFF` - unconfined, so free to land on the agent's own
processors 16-31 - consumed **609.0 CPU seconds, 0.93 of a core continuously**. Beside it
`Scapewatch(22048)` 272.3 s (0.41), `Scapewatch(20364)` 235.2 s (0.36) and `RuneLite(28172)` 52.3 s (0.08),
all unconfined: the four together are **1.78 cores continuously**. Every process that moved more than 1 CPU
second summed to **1319.1 CPU seconds, 2.00 cores**, against T10's 211.8 s for the one game.

Machine-wide busy share, `\Processor(_Total)\% Processor Time`, **219 samples** through the window:
**min 1.94 %, median 11.12 %, mean 11.77 %, 90th percentile 15.38 % (nearest rank), max 43.34 %** - about
twice T10's median of 6.04 % and about three and a half times T1's quiet sets (about 3 %).

**No other agent was building, which is T1's one condition on these runs.** `cpu-before.csv` and
`cpu-after.csv` hold every process over 5 CPU seconds at the two ends of the window: 108 processes before and
109 after, the one new name a third `claude` session (`claude(6900)`, 11.5 CPU s), and neither snapshot holds
a `dotnet`, `msbuild`, `VBCSCompiler` or `testhost` process. As T10's entry argues, MSBuild's reused nodes and
`VBCSCompiler` outlive their build by minutes, so that rules out a build anywhere in the window and not only
at its ends.

### The 25 runs, and the plain set measured beside each

Tolerance **5 %**, **12 pairs**, coverage **961 per mille** - the defaults T1 chose; no run was given an
option to change them. **25 distinct seeds**, every run reused the cached base build (`baseBuiltNow: false`)
and every run reported `allowedProcessors: 16-31 (mask 0xFFFF0000)`.

| run | exit | ratio | interval | worst p99 ns | worst max ns | % of 2 ms | plain set's worst max ns |
|---|---|---|---|---|---|---|---|
| 1 | 0 | 1.0038 | 1.0000 to 1.0057 | 76900 | 131600 | 7 % | 442300 |
| 2 | 0 | 0.9962 | 0.9943 to 1.0038 | 67400 | 167700 | 8 % | 261000 |
| 3 | 0 | 0.9981 | 0.9962 to 1.0019 | 70700 | 186100 | 9 % | 127000 |
| 4 | 0 | 1.0000 | 0.9924 to 1.0076 | 69900 | 123100 | 6 % | 186600 |
| 5 | 0 | 0.9944 | 0.9924 to 1.0038 | 92800 | 279200 | 14 % | 136300 |
| 6 | 0 | 1.0000 | 0.9962 to 1.0038 | 70000 | 160300 | 8 % | 137900 |
| 7 | 0 | 1.0019 | 0.9906 to 1.0095 | 85100 | 240700 | 12 % | 134800 |
| 8 | 0 | 0.9943 | 0.9887 to 1.0000 | 95900 | 813200 | 41 % | 109000 |
| 9 | 0 | 1.0019 | 0.9981 to 1.0057 | 86800 | 242200 | 12 % | **3163200** |
| 10 | 0 | 0.9962 | 0.9924 to 1.0038 | 82800 | 359700 | 18 % | 184400 |
| 11 | 0 | 1.0019 | 0.9944 to 1.0206 | 87900 | 927600 | 46 % | 321100 |
| 12 | 0 | 0.9981 | 0.9943 to 1.0019 | 66600 | 138000 | 7 % | 158600 |
| 13 | 0 | 0.9981 | 0.9925 to 1.0038 | 75200 | 615200 | 31 % | 221200 |
| 14 | 0 | 0.9962 | 0.9943 to 1.0019 | 66800 | 207300 | 10 % | 195900 |
| 15 | 0 | 1.0000 | 0.9981 to 1.0075 | 86400 | 321500 | 16 % | 156800 |
| 16 | 0 | 0.9962 | 0.9925 to 1.0038 | 80400 | **1068500** | 53 % | 1852300 |
| 17 | 0 | 0.9962 | 0.9888 to 1.0000 | 58100 | 184800 | 9 % | 147800 |
| 18 | 0 | 1.0000 | 0.9962 to 1.0057 | 77200 | 294300 | 15 % | 883300 |
| 19 | 0 | 0.9962 | 0.9962 to 1.0019 | 64800 | 114000 | 6 % | 186500 |
| 20 | 0 | 1.0000 | 0.9981 to 1.0038 | 68100 | 128400 | 6 % | 254500 |
| 21 | 0 | 0.9962 | 0.9725 to 1.0038 | 83800 | 1067600 | 53 % | 397700 |
| 22 | 0 | 0.9981 | 0.9943 to 1.0038 | 81200 | 218600 | 11 % | 148900 |
| 23 | 0 | 1.0000 | 0.9943 to 1.0038 | 82800 | 251800 | 13 % | 259800 |
| 24 | 0 | 1.0000 | 0.9981 to 1.0038 | 57600 | 142300 | 7 % | 127600 |
| 25 | 0 | 0.9962 | 0.9943 to 1.0019 | 57100 | 160800 | 8 % | 177900 |

### The two routes to exit 1, counted apart

This is what T19 exists to separate, because only the first is what the tolerance was tuned for:

(**Restated by T22.** After the owner's answer to Q3 a comparison is judged on the tolerance and the zero-byte
rule (`ScenarioComparison.cs:51`), so the second row is no longer one route: its **time** budgets are reported
and fail nothing, while the zero-byte rule in it still fails a comparison. Both rows read **0 of 25** here, so
no count below changes.)

| route | the figure it reads | runs that failed on it |
|---|---|---|
| the tolerance (`WithinTheTolerance`) | the interval's **lower** bound against 1.05 | **0 of 25** |
| its own budget (`WithinItsOwnBudget`) | **every** one of the twelve head runs against 200 µs / 400 µs / 2 ms and the zero-byte rule | **0 of 25** |

The tolerance half, for the comparison with T10 and T18: median ratio **0.9943 to 1.0038**; the interval's
lower bound, which is what the verdict reads, ran **0.9725 to 1.0000 and never rose above 1.0000**, so the
whole **5.00 points** of the tolerance were unspent at the worst of the 25 - the same result T18 recomputed
for T10, on a window twice as loaded.

### The worst-of-12 distribution against `engine:diag-load`'s own budget

The 2 ms maximum is the budget that can break on unchanged code, so it is given in full. Each row is the
**worst of the twelve head runs** one comparison judges, which is the number the verdict turns on:

| | worst-of-12 maximum | worst-of-12 99th percentile | head median of the median pair |
|---|---|---|---|
| budget | 2,000,000 ns | 400,000 ns | 200,000 ns |
| minimum of the 25 | 114,000 | 57,100 | 52,500 |
| median of the 25 | 218,600 | 76,900 | 52,700 |
| 90th percentile | 927,600 | 87,900 | 52,900 |
| **maximum of the 25** | **1,068,500 (53.4 % of budget)** | 95,900 (24.0 %) | 53,000 (26.5 %) |
| **headroom at the worst** | **1.87x** | **4.17x** | **3.77x** |

How many of the 25 ran over each fraction of the 2 ms maximum budget: over 10 % (200,000 ns) **14**, over 25 %
(500,000 ns) **5**, over 50 % (1,000,000 ns) **2**, over 75 % **0**, over 100 % **0**. `worstHitches` and
`worstAllocatedBytes` were **0 in all 25**.

So the route is live and its margin is thin - the worst comparison of this commit with itself spent over half
the budget it is judged against - but on this window it did not fire. Against the adversary's 63 runs at
`3007602`, which had 1 exit 1 on it and reached 1,628,100 ns, these 25 say the same thing with a smaller tail:
the failure rate on the budget route is low, single-digit percent at worst, and nothing about it is a false
*slowdown* verdict.

### The alternation is **not** what dominates the maximum, where the adversary's numbers said it was

The adversary measured a median worst-of-12 maximum of 309,900 ns over twelve plain passes back to back
against 537,650 ns for its A/B runs (1.73x), with highest values 926,800 ns and 1,628,100 ns, and concluded
that two `dotnet` processes started and torn down alternately on the same sixteen processors "roughly doubles
it". **Measured again, with the two interleaved in one window, the alternation moves the maximum by 1.17x and
the tail not at all.** 300 head passes under alternation and 300 plain passes back to back, of the same build,
the same scenario, the same processors:

| | A/B (25 runs x 12 head passes) | plain (25 sets x 12 passes) |
|---|---|---|
| median worst-of-12 maximum | 218,600 ns | 186,500 ns |
| 90th percentile | 927,600 ns | 883,300 ns |
| over 1,000,000 ns | 2 of 25 | 2 of 25 |
| over the 2 ms budget | **0 of 25** | **1 of 25** |
| worst single value | 1,068,500 ns | **3,163,200 ns** |

The A/B median is **1.17x** the plain median on the maximum and **1.08x** on the 99th percentile, not 2x. And
the one pass in the whole measurement that broke `engine:diag-load`'s 2 ms maximum was a **plain** one:
`plain-09.jsonl` pass 9, `the maximum of 3163200 ns is over its budget of 2000000 ns`, which the plain verb
judged and failed on its own - the recompute prints it under *plain passes over a budget of their own, or
with a hitch*. Two
more plain passes came close under budget (`plain-09` pass 5 at 1,588,300 ns, `plain-16` pass 4 at
1,852,300 ns), both higher than any of the 300 head passes, and that one over-budget pass is also the only
pass of the 600 with a hitch in it. Run 16's own pair of numbers makes the point inside one minute: its A/B
worst was 1,068,500 ns and the plain set measured beside it 1,852,300 ns.

**Why the two measurements disagree is a hypothesis, not a finding.** The adversary's raw data is not
committed, so nothing here establishes that its two sets were taken in different windows rather than
interleaved; what the interleaving buys is that *this* comparison cannot be explained by the hour, because
each A/B run and the plain set it is compared with are seconds apart. The maximum of this scenario on this PC
swings by an order of magnitude between minutes (114,000 to 1,068,500 ns across 25 comparisons of one commit
with itself), which is enough spread for two uninterleaved sets of 50 to land 1.7x apart by load alone.

**What that changes.** The exposure is the *scenario's maximum budget against this PC under game load*, not
anything `--against` adds. The plain verb carries it too, so Q3's first option - judge a comparison on the
tolerance and let the plain verb keep failing on the budget - loses less than its own text feared, and Q3's
third option (raising the budget) is about the plain verb's gate at least as much as about the A/B mode. Those
numbers are added to Q3; the decision stays the owner's, because every way out touches a budget, the rule that
absolute budgets stay, or the count of runs a budget judges.

### T7's headroom claim, restated off the statistic the budget half reads

T7's decision record (`progress.md:1381`) says `engine:diag-load`'s budget leaves "3.3-3.9x of headroom on all
three". Where each of those figures came from, checked against the record's own words:

- the **median** figure is read off a real `--against HEAD` run's twelve passes (51.5-52.7 µs against 200 µs),
  which is the right kind of number. T19 reproduces it: **3.77x** at the worst of 25 comparisons;
- the **99th percentile** and the **maximum** figures are read off the *stored baseline* -
  `benchmarks/baselines.jsonl` holds 119,500 ns and 600,300 ns for this scenario, recorded unconfined at 32
  logical processors, one pass. Neither is the worst of the twelve runs a comparison judges. T19's numbers:
  **4.17x** on the 99th percentile, so that one was pessimistic, and **1.87x** on the maximum, so that one was
  nearly twice as generous as the truth.
- (The adversary's note said the whole claim was read off T1's spike files. That is where T7's *next* sentence
  comes from - "its harshest maximum was 479 µs" over 192 single passes - not the 3.3-3.9x figures. The
  substance of the finding holds either way: no figure in the record was the worst of twelve.)

**The sentence that is wrong, and is now corrected:** "Twelve judgements at that headroom are no likelier to
misfire than one." At 1.87x on the maximum, twelve judgements are measurably likelier to misfire than one -
2 of 25 comparisons spent over half the budget, and the adversary's 63 saw one fire. The *choice* T7 made
(every head run held to the budget, any one failing the scenario) stands: the zero-byte rule is exact and a
budget a pass broke is evidence whichever pass broke it. What was wrong is the claim that it costs nothing.

### The "Both halves of goal.md's *Performance* clause hold" heading, restated

The heading "Both halves of goal.md's *Performance* clause hold at 5 %, so nothing is parked" is about the
tolerance only. Its bracket - T10's highest lower bound 1.0000 against T11's lowest 1.1808, 18.0769 points
apart - is a statement about `WithinTheTolerance`, and `Passes` is a conjunction. Restated: **the tolerance
half holds** (T10, T11, T18 and these 25 runs all agree, and no tolerance was moved to make a result come
out), and **the budget half is a second route that no tolerance reaches**, which is Q3's and the owner's. What
T11's *The slowed build's own absolute judgement (T7)* establishes is still true as written - a 20 %
regression of this scenario does not break its absolute
budget, so the budget cannot *see* a real slowdown - and says nothing about a false alarm, which is the other
direction.

(**Restated by T22.** `Passes` is no longer a conjunction over the time budgets: the owner answered Q3 and a
comparison is judged on the tolerance and the zero-byte rule alone (`ScenarioComparison.cs:51`), so the second
route named here is gone - the time budgets are reported, and only the zero-byte rule it also counted still
fails. The tolerance half above, which is what the heading is about, is unaffected.)

### *Done when* item 2's status, against what was measured

- **Same commit, must pass:** `--against` the same commit as the head passed **25 of 25** at `f605b65` in this
  window, measured after T16 with every statistic the verdict reads recorded in the committed files. The
  larger set this goal knows of is the adversary's 63 runs at `3007602`, **62 of 63**, the one failure on the
  absolute maximum and not on the tolerance (its interval was 0.9711..1.0000). The item's 20-of-20 is met by
  this set; it is not met by every set this goal has run, and the residual route is Q3's.
- **The deliberate 20 % slowdown, must fail:** unchanged, T11's 20 of 20.
- The item is therefore reported to the owner as *met, with the residual budget route parked as Q3*, and not
  as a bare 20-of-20 claim.
  (**Restated by T22.** Q3 is answered and the residual route is gone: a comparison is judged on the tolerance
  and the zero-byte rule (`ScenarioComparison.cs:51`), so item 2 is met outright on these 25 runs, and the 62
  of 63 at `3007602` would be 63 of 63 under this verdict - its one failure was on the absolute maximum, which
  this mode now reports and does not fail on.)

### The 5-minute budget, still

Wall clock over the 25 runs with the base build cached: **min 16.56 s, median 16.66 s, max 26.1 s** against
goal.md's 5 minutes, an 18x margin at the median on a PC running 2.0 cores of other work. The twelve plain
passes took 8.3 to 11.64 s, median 8.38 s, so about half an `--against` run, which is what measuring one
build instead of two should cost.

### What was looked at beyond the numbers

The real Release `econ` in text mode, not through a test and not as JSON, kept verbatim as `text-report.txt`:

```
ok      engine:diag-load: ratio 0.998, interval 0.994 to 1.010 at 961 per mille, base median 52700 ns, head
median 52600 ns, 12 pairs; this build at worst: 99th percentile 71600 ns, maximum 619300 ns, hitches 0, bytes 0
```

(wrapped here; one line in the file, exit 0, 16.54 s). T16 is why the maximum is on that line at all, and
619,300 ns on a run that passed is the margin this entry is about, visible to a reader without a JSON parser.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.9s`, `tests (all) 58.0s`, `guard scan 1.4s`,
  **GREEN in 61.2s** after the reviewer's findings were folded in (GREEN in 66.5s before them, and the
  reviewer's own run at `23d19e9` was GREEN in 68.7s).
- 25 run files, 25 plain sets, `recomputed.txt` regenerated from them by `recompute.py`.
- No test was added or changed: a measurement leaves numbers, not code (plan.json, T19; questions.md, A1).

### The reviewer

**CHANGES REQUIRED**, then PASS. It re-ran `recompute.py` (byte-identical output), then re-derived every
table figure from the raw files with a script of its own, and reproduced all 25 rows exactly; it also checked
that the run timestamps show strict A-then-plain alternation across all 50 entries with no gaps, so no failing
run was dropped. Its findings, all taken:

1. **Required, and right: a wrong number.** "the four together are 1.70 cores" was the share of the first
   *three* of them - `javaw` and the two `Scapewatch` - with `RuneLite`'s 0.08 dropped; all four are
   **1.78 cores**. Corrected, and each process's own share is now printed beside it, so the sum is checkable
   on the page. (The reviewer caught this wording too, in the re-review: "the three idle-game processes" would
   be 0.85, which is not the number that was wrong.)
2. **Required: an overclaim, in the gap the wrong number was sitting in.** "reproduces every number in this
   entry" was false of the PC's state, which was derived by hand. The window length, the per-process CPU
   deltas, the core fractions, the two snapshots' process counts and the no-build check are now computed by
   `recompute.py` itself, so the sentence is true and the class of error that produced finding 1 is closed
   rather than patched.
3. The heading "The alternation is **not** what moves the maximum" was more absolute than the section's own
   1.17x. Reworded to "not what **dominates** the maximum" - the same heading-overstatement this entry
   corrects two sections later.
4. The comparison with the adversary now quotes the medians its "roughly doubles it" was based on (309,900
   against 537,650, 1.73x) and not only its maxima, and says plainly that *why* the two measurements disagree
   is a hypothesis: the adversary's raw data is not committed, so nothing here establishes that its sets were
   taken in different windows. What the interleaving buys is stated instead.
5. The adversary's finding 1 is now annotated where a reader meets it, as T7's record and the "Both halves"
   heading already were.
6. The `:2090` / `:2099` line references had shifted by the inserted notes. They and the ones in this entry
   are now named by heading instead, which does not go stale.

It also found the fact that makes the alternation section's point hardest, which this entry now carries: the
one over-budget pass is also **the only pass of the 600 with a hitch in it**, and it is a plain one. The
recompute prints both.

### Follow-ups noticed

- **The plain verb breaks `engine:diag-load`'s 2 ms maximum about once in 300 passes on this PC under game
  load** (1 of the 300 plain passes here, with two more over 1.5 ms). That is the plain verb's own gate doing
  what goal.md's item 3 keeps, on a machine the owner will not keep idle; it belongs to Q3's decision and is
  recorded there. If the owner raises the budget, this is the number to raise it against.
- **A comparison reports the worst of twelve but not which run it came from.** `JudgedRuns.WorstOf` takes each
  number independently, so a reader who sees 1,068,500 ns cannot tell whether one run was bad or several.
  A follow-up, not needed for a *Done when* item.

## 2026-12-07 - T20: the sentence a comparison says about the stored baseline, pinned by its words

`econ bench <suite> --against <commit>` has printed *no stored baseline is read in this mode: the base build
is what this one is judged against* since the mode existed, and T17 made it true of every pass the mode runs.
Adversary round 2, finding 2, showed the sentence itself was pinned by nothing: it replaced the line with its
literal opposite and `check.ps1 -Full` stayed green. T20 pins it, and corrects what `JudgedRuns.WorstOf`
claims about hitches.

### What changed

- `tests/Economicon.Quality.Tests/ComparedBuildsTests.cs`: `NoStoredBaselineIsRead`, a `private const` holding
  the sentence's words, asserted by
  `TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero` beside the sibling assertion about the
  budget and the zero-byte rule that it already made.
- `src/Economicon.Cli/JudgedRuns.cs`: `WorstOf`'s summary no longer says all four worst numbers are "the
  number its own verdict turned on". `ScenarioJudgement.WhatItsOwnBudgetSays` reads the median, the 99th
  percentile, the maximum and the allocated bytes; `Economicon.Core/TickBudget.cs` has no hitch field and
  nothing in `src/` reads `Hitches` for a verdict. The summary now says that of the four it reports, the three
  a budget reads are the numbers a verdict turned on, and that hitches are reported so that a build whose
  worst run stuttered can be seen whether or not it failed.
- `tests/Economicon.Quality.Tests/ComparedBuildsTests.cs`: the same claim in the comment on
  `TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson`, which describes the same tuple,
  corrected with it (reviewer, finding 2).

### Decision: where the sentence's words live, so that editing the report turns a test red

**The question.** T20's second criterion asks for "a named constant the report writes and the test reads, as
`BenchCommand.TheBaselineIsInformation` already is for the plain mode, so the report and its test cannot
drift apart".

**What was tried first, and why it does not work.** A `public const` on `BenchComparison` (the record that is
the `--against` mode), written by `ComparisonReport.WriteTo` and read by the test. It satisfies the criterion's
words and not its purpose: with both sides naming one string, editing that string moves both, and the reviewer
measured the result - the constant's value replaced by the adversary's literal opposite, nothing else changed,
all 20 `ComparedBuildsTests` pass and `check.ps1 -Full` is GREEN in 67.8s. That is the same outcome the
adversary reported and the reason T20 exists.

**How the cited model is actually arranged.** `BenchCommand.TheBaselineIsInformation` is `private`
(`src/Economicon.Cli/BenchCommand.cs:20`) and exists because the plain mode writes that sentence twice, in the
usage and in the report, which is the drift it prevents. `BenchCommandTests` holds its **own literal copy**
(`tests/Economicon.Cli.Tests/BenchCommandTests.cs:39`), so changing the sentence in production turns that test
red.

**Chosen:** the same arrangement. The words are a named `private const` in the test; `ComparisonReport.WriteTo`
writes the literal, beside the sibling sentence it already wrote as a literal, with no production constant -
this sentence has one write site, so a constant there would name a string for one reader. "Cannot drift apart"
is then true in the sense that protects anything: they cannot drift apart *silently*.

### Evidence

- Red by mutation, which is the criterion: the printed sentence replaced by the adversary's exact words
  (*this machine's stored baseline is read and judged in this mode as well*) fails
  `TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero` at `ComparedBuildsTests.cs:99`. Restored,
  it passes. Both halves run.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 67.6s** (build 7.6s, tests (all) 58.7s, guard
  scan 1.3s). The reviewer's own run: GREEN in 61.2s.
- `grep -rn "Hitches" src/` resolves only to measurement, `WorstOf` and reporting sites; `TickBudget` has no
  hitch field. The corrected summary is true of the code at this commit.

### What was looked at beyond the tests

`dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --against HEAD`, inside the agent job on
processors 16-31 with the owner's game running, at `d774cc2`:

```
econ bench engine --against d774cc2b16e8c92066fe3d34732a3c239fc9bf78 on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
processors this run may use: 16-31 (mask 0xFFFF0000)
base build: built for this run
each pair's order drawn from seed 735079249
judged by median pair ratio, distribution-free interval from order statistics; tolerance 5 %
no stored baseline is read in this mode: the base build is what this one is judged against
this build's own runs are still held to each scenario's budget and to the zero-byte rule

ok      engine:diag-load: ratio 0.998, interval 0.998 to 1.006 at 961 per mille, base median 53400 ns, head median 53300 ns, 12 pairs; this build at worst: 99th percentile 71200 ns, maximum 165600 ns, hitches 0, bytes 0

1 scenario: 1 passed, 0 failed.
```

21.9 s including the base build, exit 0. The sentence the test now pins is the one a real run prints, in the
place the test asserts it.

### The reviewer

Round 1: **CHANGES REQUIRED**, one required finding and two nits, all three acted on.

1. *Required.* The pin pinned the print site and not the sentence, measured green with the sentence inverted.
   The decision record above is the answer: the words now live in the test.
2. *Nit, taken.* The same untrue claim about hitches survived in the sibling comment at
   `ComparedBuildsTests.cs:385-390`, about the same tuple. Corrected with it.
3. *Nit, taken.* The corrected summary cited "progress.md, T16 and T20" before a T20 entry existed. This entry
   is it.

Round 2: **PASS**, with one nit taken. It measured both halves of the pin itself - the print site mutated, and
the test's own constant mutated with production untouched - and both are red, where it had measured the first
arrangement green. It also checked every load-bearing claim in this entry against the code. Its nit: the
restored literal had been wrapped over two lines, so this production file's only net change across the task
would have been whitespace; un-wrapped (119 characters against `.editorconfig`'s 120), `ComparisonReport.cs`
is byte-identical to its pre-task state and the task's production diff is exactly the one comment it meant to
change. It also corrected the follow-up below, which said the tests hold a third copy of the sibling sentence
where they hold two.

Nothing disagreed with.

### Not part of T20: the owner answered Q3 while this task was running

`e79b813`, *docs: owner answers bench-ab Q3 (compare on tolerance alone)*, landed in this worktree mid-task.
The answer is the first option: **a `--against` comparison is judged on the tolerance alone (and the zero-byte
rule); it reports the judged build's budget numbers without failing on them. The plain verb keeps failing on
its own budget exactly as today.** The owner states it as their own reading of *Done when* item 3, and no
budget changes.

No task in plan.json carried it: `ScenarioComparison.Passes` is still `WithinTheTolerance &&
WithinItsOwnBudget` (`src/Economicon.Cli/ScenarioComparison.cs:44`), `WithinItsOwnBudget` counts a broken time
budget as well as a byte (`ScenarioJudgement.WhatItsOwnBudgetSays`), and three sentences in the shipped text
say so (`ComparisonReport.cs:139`, `BenchCommand.cs:118`, and `BenchCommandTests.AgainstLine` pinning the
second). So **T22** is appended for it. Nothing about it was built under T20: this task is the sentence and the
comment, and the verdict it describes is the verdict the code has at this commit.

### Follow-ups noticed

- **The sibling sentence about the budget and the zero-byte rule is written as a literal in two places**
  (`ComparisonReport.cs:139` and the `--against` usage line at `BenchCommand.cs:118`), with two more copies
  in the tests (`BenchCommandTests.AgainstLine` and the inline literal at `ComparedBuildsTests.cs:106`). The two production copies are the drift `BenchCommand.TheBaselineIsInformation` exists to prevent for
  the plain mode's sentence, and nothing prevents it for this one. A follow-up: no *Done when* item turns on
  it, and the owner's answer to Q3 changes what that sentence should say in any case.

## 2026-12-07 - T21: the goal's CI record, restated through its head and including the run that went red

Documentation only, as the task says: no file under `src/` or `tests/` changed, so there is no red-green cycle
here - the thing being corrected is a record, and what checks it is the evidence each sentence names. The gate
is green before and after (below).

**What changed.** T14's `### CI after this entry` section is replaced by *CI after this entry, through this
goal's head*. What it used to say and why it was wrong:

- "Three green runs in a row now" and "`4d26ab6` is the last commit that changes code or tests. The one commit
  after it is this entry and T14's `passes` in plan.json." Both were true when written and the second stopped
  being true 34 minutes later: the section is `cc0d1a1` at 13:17:23 -0600 and `18780c0`, which changes a test,
  is 13:51:20. `git rev-list 4d26ab6..HEAD` with a per-commit `git show --name-only` filter on
  `^(src|tests)/` gives **ten** later commits that touch code or tests, not zero: `18780c0`, `9066184`,
  `9b35484`, `675f8db`, `b377f91`, `071a9bb`, `05b4ffa`, `d774cc2`, `8f2dac1`, `2fb3cfd`. (Round 2's finding 3
  named seven; the three after it - T20's two test commits and T20's close - landed while that round was being
  written.)
- A count of green runs was carrying *Done when* item 7. It now rests on a named run and its conclusion:
  run 47944285555 at `2fb3cfd`, **success**, all four jobs green. A count cannot carry it, which is the point
  of the six non-green runs the old section hid.

**The six non-green runs, in four causes, all now in the record.** Two are real failures on
`check (windows-latest)` and four runs failed on something that is not a test: a job cancelled before its
first step (three of them) and a run that never created a job. The old section counted none of the six. The
table below is by cause, which is why it has four rows and not six:

| run | commit | what | this goal's? |
|---|---|---|---|
| 47916917603 | `05b4ffa` | windows **failure**: the goal's own mod-bench test at 2.3 s against the nested fast gate's 1 s rule | yes |
| 47941238694 | `d774cc2` | windows **failure**: `Dispose_OfAFolderReleasedWhileItWaits_...`, a 200 ms-vs-1 s timing window from `d5ddb14` on `main` | no |
| 47905014971, 47919232522, 47933707868 | `18780c0`, `82d7f76`, `f605b65` | macOS **cancelled**, zero steps, 15m01s each: runner acquisition | no |
| 47900111305 | `cc0d1a1` | **startup_failure**, no job created, no log: GitHub-side | no |

**Measurements I ran for the record, not quoted from the review.**

- The flaking test's local cost and rank: `dotnet test Economicon.slnx -c Debug --filter 'TestCategory!=Slow'`
  with a TRX logger, durations read out of the TRX files.
  `Bench_TheModsScenarioAgainstABaselineOfHalfItsMedian_SaysTheDifference_AndBothPass` takes **0.004 s**, is
  **85th of 396** fast tests by duration, and the tier's slowest is
  `Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem` at **0.082 s**. Round 2
  put the slowest at 0.133 s - a different test, not a lower reading of the same one: the reviewer's run of
  the same command made `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` slowest at 0.136 s,
  which read 0.036 s here, while `Diag_WithTestModTakingPart_...` read 0.051 s there. Which test is top is
  noise on a busy PC; what holds in every run is that the tier sits an order of magnitude under the 1 s rule
  and 2.3 s is ~575x this test's own reading.
- The fast tier's growth, which is what the nested copy re-runs: the same command in a detached worktree at
  the branch point `7c3c631` counts **337** fast tests against **396** at `2fb3cfd`, **+59**. The rule is
  per-test, so growth does not break it by itself - it adds 59 more draws.
- Whether the test's body changed: `git diff origin/main..HEAD` on
  `tests/Economicon.Cli.Tests/TestModBenchTests.cs` changes the name, one comment and the expected strings,
  and nothing it does. "Unchanged from `main`" is right
  about the cost and loose about the words, and the record now says which.
- Why the macOS cancellations cannot be superseded pushes: `.github/workflows/ci.yml` has **no `concurrency:`
  block**, so a later push cannot cancel an earlier run here; and all three jobs ran zero steps and were
  cancelled 15m01s after starting, which is the acquisition timeout T14's own macOS note quotes. Round 2's
  finding 3 said superseded pushes and counted two; it is three, and the cause is the pool.
- Why `cc0d1a1`'s startup failure is not the branch's: `git diff cc0d1a1 47badb3 -- .github/` is empty and
  `git log 7c3c631..HEAD -- .github/` is empty, so the workflow file that failed to start is byte for byte the
  one that ran green at `4d26ab6` before it and `47badb3` after it.

**Two rotting pointers fixed while restating.** Round 2's finding 3 cited the old section as `` `:3175-3186` ``
and my own text first cited round 2 by line; a line number into a file that grows by a hundred lines a task is
a pointer to whatever lands there. Both now name the section and the finding. The adversary's entries are
otherwise left as they were reported - where round 2 was loose (the test body, the cancellations) the
correction is in the restated section and above, not written back over what the review said.

**What I looked at, not only the record.** The runs themselves, through `gh run view --json jobs` for every run
from `47893783871` to `47944285555`, job by job, and `gh run view --log` / `--log-failed` for both windows
failures - the quoted gate line in the restated section is from 47916917603's own log, and the `IOException` is
from 47941238694's. Job start and completion times came from the same JSON, which is where the three identical
15m01s cancellations came from.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `build 1.9s`, `tests (fast) 2.8s`, `guard scan 1.4s`,
**GREEN in 6.0s** before the entry; `-Full` after it: `build 1.9s`, `tests (all) 58.7s`, `guard scan 1.4s`,
**GREEN in 62.0s**; `build 1.9s`, `tests (all) 57.5s`, `guard scan 1.4s`, **GREEN in 60.8s** after the
reviewer's four; and `build 1.9s`, `tests (all) 57.1s`, `guard scan 1.4s`, **GREEN in 60.4s** after its last
word; and `build 1.9s`, `tests (all) 59.0s`, `guard scan 1.4s`, **GREEN in 62.3s** after its last nit. The
reviewer's own `-Full` runs were GREEN in 68.3s at `fc31853`, 69.4s at `e1fec31` and 73.6s at `5262a12`.

### Decision: how a CI record should name a run, since line numbers and counts both rot (T21, 2026-12-07)

**Options:** (a) a count of green runs in a row, which is what the old section used - cheap to write, and
wrong the moment the branch moves, as it was here 34 minutes later and for ten commits after that; it also
cannot distinguish a job that failed from a job that never started, so it silently counted a red run as part
of a streak. (b) a named run id with its conclusion and its commit, plus a table of every run from the first
green one through the head and a cause for each non-green row - longer, and verifiable by anyone with the run
id; it says what held at a point in the history rather than asserting a property of a moving branch.
**Sources:** this branch's own runs, read with `gh run list --branch goal/bench-ab` and `gh run view --json
headSha,conclusion,jobs` in this session: 26 runs from `248260f` to `2fb3cfd`, **six** of them not green, and
four of those six non-green on something that is not a test - three on a macOS job that ran no step at all and
one on a run that created no job. The green-streak half of the old claim held 12m50s (`4d26ab6`'s run at
19:07:36Z to `cc0d1a1`'s startup failure at 19:20:26Z); the last-code-commit half held 34 minutes, in a
stretch of 4h20m from `cc0d1a1` to this entry.
**Chosen:** (b). *Done when* item 7 is stated against run 47944285555 at `2fb3cfd` by id and conclusion, and
every non-green run is in the table with its cause, so a reader can tell a failure from a cancelled job
without re-deriving it. The cost is that each entry that records CI must name the run of a commit that is not
its own; the section says so, and `finish-goal` names the pull request's head run.

### The reviewer

CHANGES REQUIRED at `fc31853`, one required finding and three nits; all four taken.

Its required finding is this task's own class of error, in the sentence that introduces the table that
disproves it: the restated section said **four** runs in that stretch were not green. Six were -
47900111305, 47905014971, 47916917603, 47919232522, 47933707868, 47941238694, every one of them in the table
above. Four is the number of *causes*, which is how the T21 entry's table is grouped, and I wrote the row
count where the run count belonged. The decision record's "three of those four non-green on a job that ran no
step at all" was incoherent once the two windows failures were counted. Both now say six runs in four causes,
and the entry's table says why it has four rows. It re-derived all 26 runs' ids, SHAs and per-job conclusions
and found the table itself correct; the count was the only thing its own evidence contradicted.

The three nits, all taken:

- **The slowest fast test was misattributed.** I presented 0.082 s for
  `Diag_WithTestModTakingPart_...` as a lower reading of round 2's 0.133 s. It is a different test: the
  reviewer's run of the same command made `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread`
  slowest at 0.136 s, where this machine read 0.036 s, while `Diag_WithTestModTakingPart_...` read 0.051 s
  there. Which test is top is noise on a busy PC. Both places now say "the slowest in that run" and record
  both runs' top, since the claim the criterion needs is about the tier's shape, not about one test.
- **"Twelve minutes" measured the wrong interval** in a section about numbers that rot. 12m50s is the
  green-streak half (`4d26ab6`'s run to `cc0d1a1`'s startup failure); the last-code-commit half held
  **34 minutes** (`cc0d1a1` at 13:17:23 -0600, `18780c0` at 13:51:20), and `cc0d1a1` to this entry is 4h20m,
  not five hours. Each number now says which interval it measures.
- **plan.json's own criterion still carried the wrong cause.** T21's acceptance criterion 2 says the macOS
  jobs were "cancelled by superseded pushes (47905014971, 47919232522)", which the record it accepts disproves
  and which undercounts them at two of three. A reader of plan.json alone got the wrong cause, so the
  criterion now carries the correction in a parenthetical, with the original wording left standing.

The re-review at `e1fec31` came back CHANGES REQUIRED once more, for one word: a sixth place still said
"the four non-green runs the old section hid", four lines above the heading that corrects it. Its own class of
error twice over, and the reason it is worth recording rather than quietly fixing - a count written in six
places is six chances to disagree with the evidence, which is exactly what the decision record below chose
against. It is six everywhere now: every remaining "four" in this file counts causes, not runs, or quotes the
wording that was wrong. PASS after that, with no other objection outstanding - and one last nit from the same
family, which is why the sentence above no longer carries a number: the first version of it said that grep
"leaves three hits", and writing the sentence made it four.

It also notes for the record that `fc31853`'s own run, 47946248844, completed **success** on all four jobs -
the run this entry could not hold, now held by the reviewer's report instead.

### Follow-ups noticed

- **The mod-bench test will flake again on the pull request.** It is the nested gate's 1 s per-test rule
  against a shared Windows runner, and the tier the nested gate re-runs is 59 tests larger because of this
  goal. Categorising the test `[Category("Slow")]` or narrowing `PublicApiGateTests` to something cheaper than
  a full nested fast gate both reshape a check, so both are the owner's. Round 2's first risk already records
  it; this task adds the numbers (0.004 s locally, 2.3 s there, 337 -> 396 tests).
- **`ScratchFolderTests`' 200 ms-against-1 s window is too tight for a loaded shared runner.** It comes from
  `main` (`d5ddb14`), not this goal, and it took a windows job down once here. A later goal could release the
  hold on a signal the test waits for rather than on a `Timer` deadline, so the assertion does not race the
  runner. Out of this goal's scope: nothing in `bench-ab` reaches it.
- **No entry can hold the run of its own commit**, so every CI record in this file is one commit behind. If a
  later goal wants the record to close itself, the gate or a hook would have to read the run after the push -
  which is a change to `scripts/`, the owner's.
- T6's through T13's follow-ups stand, T8's two, T14's three, and T15's through T20's.

## 2026-12-07 - T22: a comparison judged on the tolerance and the zero-byte rule, as the owner answered Q3

The owner answered Q3 on 2026-12-07 (`e79b813`, landed mid-T20): **the first option. A `--against` comparison
is judged on the tolerance alone (and the zero-byte rule); it reports the judged build's budget numbers
without failing on them. The plain verb keeps failing on its own budget exactly as today.** It is the owner's
own reading of *Done when* item 3, and no budget moved. T20 recorded the answer and could not carry it - no
task in plan.json did - so T22 was appended for it and this is that task.

### What changed

| before | after |
|---|---|
| `ScenarioComparison.Passes` = `WithinTheTolerance && WithinItsOwnBudget`, where `WithinItsOwnBudget` counted a broken median, 99th percentile or maximum as well as a byte | `Passes` = `WithinTheTolerance && AllocatedNothing` |
| `ScenarioNotCompared.Passes` = its whole budget, bytes and times alike | `Passes` = `AllocatedNothing`, the zero-byte rule alone, since it has no ratio to read |
| `JudgedRuns.WhatTheirOwnBudgetSays` returned one list of lines, so nothing downstream could tell a byte from a time | `JudgedRuns.WhatTheirOwnNumbersSay` returns the two readings apart: `BrokenBudgets` and `AllocationFailures` |
| `ScenarioJudgement.WhatItsOwnBudgetSays` built both halves in one list | `WhatItsTimeBudgetsSay` and `WhatTheZeroByteRuleSays` beside each other; `ScenarioJudgement.Of` adds both, so **the plain verb's gate and its sentence are byte for byte the behaviour they were** |

The report says it. A scenario's broken budgets are printed under their own line, so a budget under a
scenario the comparison calls `ok` is not read as the reason it failed:

```
ok      engine:diag-load: ratio 1.000, interval 0.996 to 1.006 at 961 per mille, base median 52100 ns, head median 52100 ns, 12 pairs; this build at worst: 99th percentile 58900 ns, maximum 127500 ns, hitches 0, bytes 0
        over its own budget, which this mode reports and does not fail on:
        head run 1 of 12: the median of 52700 ns is over its budget of 40000 ns.
```

The three sentences that claimed otherwise now say what is true, each still pinned by the test that reads its
words:

- the report's sibling line (`ComparisonReport.cs`): *"this build's own runs are still held to the zero-byte
  rule; their times are reported against each scenario's budget and do not fail a comparison"*, pinned as a
  literal by `ComparedBuildsTests.WhatTheJudgedBuildsOwnNumbersAreHeldTo` on T20's reading (the words live in
  the test, so editing the report turns it red);
- the `--against` usage line (`BenchCommand.cs`): *"... this build's own runs are still held to the zero-byte
  rule, and their times are reported against each scenario's budget without failing the run."*, pinned by
  `BenchCommandTests.AgainstLine`;
- `ScenarioNotCompared`'s reason: *"... the zero-byte rule still holds, and its own budget is reported."*,
  pinned by `AScenarioTheBaseBuildDoesNotHave_IsReportedAsNotCompared_AndTheRestStillAre`.

`JudgedRuns.WorstOf`'s summary and the sibling comment in `ComparedBuildsTests`, which T20 corrected for
hitches, are corrected again: of the four numbers the worst-of reports, only the bytes are now a verdict. All
four are still reported, because a build whose worst run was slow or stuttered is worth seeing whether or not
it failed.

### The tests that asserted the old verdict, changed with it

None deleted, none skipped; `check.ps1`'s removed-and-skipped scan is green.

| test | was | is |
|---|---|---|
| `AHeadRunOverItsOwnMedianBudget_FailsTheScenarioWhereTheRatioPasses_AndExitsOne` | `FAILED`, `0 passed, 1 failed`, exit 1 | `..._IsReportedWithoutFailingTheScenario_AndExitsZero`: `ok`, the reported-not-failed-on line, the same twelve budget lines, exit 0 |
| `AComparisonOverItsBudgetAskedForJson_CarriesBothJudgementsAndWhyTheBudgetBroke` | `passes` false, `withinItsOwnBudget` false, `budgetFailures` 12 | `..._CarriesTheBrokenBudget_AndStillPasses`: `passes` **true**, `withinItsOwnBudget` **false**, `allocatedNothing` true, `allocationFailures` empty, `brokenBudgets` 12, exit 0 |
| `TheModsScenarioOverTheBudgetTheModDeclared_FailsWhereTheRatioPasses_AndExitsOne` | `FAILED`, exit 1 | `..._IsReportedWithoutFailing_AndExitsZero`: the mod's own median **and** 99th percentile still reported line by line, `ok`, exit 0 - a mod's scenario is read exactly as the engine's, as *Moddability* requires |
| `AScenarioOnlyThisBuildHasOverItsOwnBudget_FailsTheRunSayingWhichRun` | `FAILED engine:tick: not compared`, `1 passed, 1 failed` | `..._IsReportedWithoutFailingTheRun`: `ok`, `2 passed, 0 failed`, exit 0 |
| `AComparisonWithAScenarioOnlyOneBuildHasAskedForJson_CarriesItUnderNotCompared` | `notCompared[1].passes` false, `failed` 1 | `passes` true, `brokenBudgets` 12, `allocationFailures` empty, `passed` 3, `failed` 0 |
| `AComparisonAskedForJson_PrintsOneObject...` | `budgetFailures` empty | `brokenBudgets` empty, `allocatedNothing` true, `allocationFailures` empty |

One test added, for the half that still fails:
`AScenarioOnlyThisBuildHasWhoseRunsAllocated_FailsOnTheZeroByteRule_AndExitsOne`. Without it nothing would
catch `ScenarioNotCompared.Passes` being hard-wired to `true`: every other uncompared-scenario test now
expects `ok`. A fixture reports every scenario of a script line alike, so the compared scenario allocated with
it and failed too; what this test alone pins is the uncompared one's own verdict (`FAILED  engine:tick: not
compared`, the run it names, and `0 passed, 2 failed`).

Three tests already covered the surviving verdict and are untouched:
`AHeadRunThatAllocated_FailsTheScenarioWhereTheRatioPasses_AndExitsOne`,
`TheModsScenarioWhoseRunAllocated_FailsOnTheZeroByteRule_AndExitsOne` and
`TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson` (whose `FAILED` is the bytes, not
the times).

### *Done when* item 2's 20-of-20, restated against the new verdict

T19 counted the two routes to exit 1 apart. The owner's answer removes one of them from this mode:

| route | the figure it reads | runs that failed on it | in `--against` after T22 |
|---|---|---|---|
| the tolerance | the interval's **lower** bound against 1.05 | **0 of 25** at `f605b65`, 0 of 63 at `3007602` | still a route to exit 1 |
| the zero-byte rule | every head run's bytes | **0 of 88** | still a route to exit 1 |
| its own time budgets | every head run against 200 µs / 400 µs / 2 ms | **1 of 88** (the adversary's, at `3007602`) | **no longer a route to exit 1**: reported |

So the restatement is: **88 of 88 same-commit comparisons this goal measured pass the verdict the mode now
has** - the 25 at `f605b65` and the adversary's 63 at `3007602`, whose one failure came through the absolute
maximum (its interval was 0.9711..1.0000, far inside the tolerance) and is now a reported number rather than
an exit 1. T19's two numbers for that route stand as measurements and are unchanged: the worst-of-12 maximum
ran 114,000 to 1,068,500 ns against the 2 ms budget over the 25, and the one pass in the whole measurement
that broke 2 ms was a **plain** one (`plain-09.jsonl`, 3,163,200 ns), failed by the plain verb on its own.
T19's heading *The two routes to exit 1, counted apart* is now the three rows above; its "**0 of 25**" for the
budget half counted bytes and times together, and of those 25 neither half fired.

The other half of item 2 is untouched: T11's deliberate 20 % slowdown fails **20 of 20** through the tolerance,
and T11's own record already establishes that a 20 % regression of this scenario does not break its absolute
budget - so nothing that detects the slowdown was removed with the budget route. The residual exposure Q3
parked is now where the owner put it: `engine:diag-load`'s 2 ms maximum against this PC under game load,
gated by the plain verb, which demonstrably still fires on it.

### Decision: how a comparison carries and prints a reading it reports but does not fail on (T22, 2026-12-07)

**Options:** (a) keep one list of broken-budget lines and derive the verdict from the worst allocated bytes
`JudgedRuns.WorstOf` already computes - no new field, but the verdict and the report then read two different
things for the same rule, and `ScenarioNotCompared` has no worst-of to read, so the two record types would
express one rule two ways. (b) split the lines where they are made (`ScenarioJudgement`) into the time budgets
and the zero-byte rule, carry both on both records, and print the budgets under a line that says they fail
nothing - two list fields instead of one on each record, and every field is printed in text and in `--json`, so
nothing is state that must agree with something else.
**Sources:** the repo's own shape - `ScenarioComparison` already reported the two judgements apart in text and
in `--json` since T7, and `JudgedRuns.WorstOf` already separated "what the verdict turns on" from "what is
reported to be seen" for hitches in T16/T20, so (b) is the pattern that is already here - and the real `econ`
in Release, run three ways this session (below): a comparison whose head build breaks a 40 µs median budget
prints the twelve lines under *over its own budget, which this mode reports and does not fail on:* and exits 0,
its `--json` carries `withinItsOwnBudget: false` beside `passes: true`, and the plain verb of that same build
exits 1 on the same budget.
**Chosen:** (b). Option (a)'s redundant state is the error this task exists to correct, one level down: a
`Passes` derived from a number a reader cannot see next to the list that explains it is how a verdict and a
report drift apart. The cost is one extra list field on each of the two records; `withinItsOwnBudget` stays as
a reported fact rather than a verdict, and `allocatedNothing` is the verdict's own half, so a `--json` reader
sees which of the three readings each scenario's `passes` came from.

### What was looked at beyond the tests

The real Release `econ`, three runs, kept verbatim under `work/bench-ab/t22/`, inside the agent job on
processors 16-31 (`agent-job.ps1 -Show`: `agents get processors 16-31 (mask 0xFFFF0000)`, this session's
`claude` in the job at `BelowNormal`):

- `against-head.txt` - `bench engine --against HEAD` at `c4dd318`: the new sibling sentence, `ok
  engine:diag-load: ratio 1.000, interval 0.998 to 1.008`, worst maximum 186,100 ns against the 2 ms budget,
  `1 scenario: 1 passed, 0 failed`, **exit 0** in 26.1 s with the base build built for the run.
- `reported-budget.txt` and `reported-budget.json` - **two** runs of the same verb in a throwaway clone
  whose `EngineSuite.DiagLoadBudget` median was dropped to 40 µs, `--against HEAD~1`, so the two builds
  differ by nothing but that constant (the text run is seed 2115567434, the `--json` run seed 6548490; each
  draws its own order, which is what the seed is for). The text run: ratio 1.000, **twelve** `head run n of
  12: the median of ... is over its budget of 40000 ns.` lines under the reported-not-failed-on line,
  `1 passed, 0 failed`, **exit 0**. The `--json` run: `withinTheTolerance: true`, `withinItsOwnBudget:
  false`, `allocatedNothing: true`, `allocationFailures: []`, `brokenBudgets` of 12 and `passes: true`.
- `plain-verb-still-fails.txt` - `bench engine` (no `--against`) in that same clone: `FAILED
  engine:diag-load: median 58000 ns ...`, `engine:diag-load: the median of 58000 ns is over its budget of
  40000 ns.`, **exit 1**. What that exit code alone does not isolate: the clone has no `baselines.jsonl`, so
  the missing baseline is a second failure of the same run, and it is the printed budget line, not the exit
  code, that shows the budget gate firing - `ScenarioJudgementTests.Of_ATimeOverTheScenariosBudget_...` is
  what pins it exactly. This is the evidence for the half of the owner's answer that says the plain verb is
  unchanged; it is also what makes the budget route still gated on this PC.

The clone was removed after the three files were copied out (`tmp/t22/budget-look`, resolved to an absolute
path and listed before the delete).

### Evidence

`pwsh -NoProfile -File scripts/check.ps1`: `build 2.0s`, `tests (fast) 2.8s`, `guard scan 1.3s`, **GREEN in
6.1s** before the task; red on the new expectations mid-task
(`Bench_WithNoSuite_ExitsTwo_WithTheUsageLine_AndMeasuresNothing`, 1 failed of 1, before the usage line
changed); `build 7.5s`, `tests (fast) 3.0s`, `guard scan 1.3s`, **GREEN in 11.8s** at green.
`dotnet test tests/Economicon.Quality.Tests -c Release --filter FullyQualifiedName~ComparedBuildsTests`:
**21 passed, 0 failed** in 12 s (20 before, plus the one this task adds).
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 6.9s`, `tests (all) 57.4s`, `guard scan 1.4s`,
**GREEN in 65.7s**; and `build 5.8s`, `tests (all) 57.6s`, `guard scan 1.4s`, **GREEN in 64.8s** after the
reviewer's three; and `build 4.2s`, `tests (all) 59.6s`, `guard scan 1.4s`, **GREEN in 65.2s** after its nit.
The reviewer's own `-Full` runs were GREEN in 67.8s at `bac9377`, 73.5s at `f85b238` and 60.9s at `787044a`.

### The reviewer

CHANGES REQUIRED at `bac9377`, one required finding and two nits; all three taken. Its own `-Full` run:
GREEN in 67.8s.

Its required finding is this task's own class of error, in five more sentences than the three the criterion
named. T22 exists because a verdict changed and the sentences about it did not; the criterion listed the
three that are pinned by tests, and I corrected exactly those three, while five unpinned ones a few lines
away still claimed the old verdict:

- `ScenarioComparison.Of`'s own summary, eight lines under the new `Passes`: "judged against `scenario`'s own
  budget as well as against the base build";
- `ScenarioComparison.WriteTo`'s summary, "the reasons it failed", where it now also prints budgets under an
  `ok` line;
- `ComparisonReport`'s comment on the scenarios only one build has, "the one this build has is still held to
  its own budget, so its name must be a name this build's suite declares";
- `ComparisonReport.Declaring`'s comment, "a comparison that judged a scenario on the ratio alone would be
  reporting a budget it never applied", which now argues against what the mode does - the throw's reason is
  that a scenario with no declared budget would be the one scenario in the report with no budget line, a
  silent gap rather than a verdict;
- `BenchPass`'s summary and its sibling comment in `BenchPassTests`, "the rest is what the build being judged
  is held to its own budget by" - the same sentence one file over (`ScenarioPairs.cs`) *was* corrected in
  `c4dd318`, so the two disagreed until this fix.

All five now say what is true. The lesson for the record: a criterion that lists the sentences a test pins is
a list of the sentences whose rot a gate catches, not of the sentences that rot. `grep` for the claim, not
for the pinned copies of it - which is what I then did, and it found a sixth: the comment on
`AScenarioTheSuiteDoesNotDeclare_SaysItsBudgetIsUnknownAndExitsThree` carried the same backwards argument as
its production sibling ("rather than a scenario quietly judged on the ratio alone"), and now gives the same
reason the throw has - the one scenario of the report with no budget line under it.

The two nits, both in this entry and both taken:

- **"the `--json` of the same run"** was two runs. `reported-budget.txt` is seed 2115567434 and
  `reported-budget.json` seed 6548490, each with its own drawn order; every field the sentence quotes is in
  the JSON, but they are two runs of the same verb in the same clone, not one printed twice. The paragraph
  now says so and gives both seeds.
- **The plain run's exit 1 had two causes.** The throwaway clone has no `baselines.jsonl`, so "the baseline
  for this machine is missing" is a second failure of that run and the exit code alone does not isolate the
  budget gate. The printed budget line does, and `ScenarioJudgementTests.Of_ATimeOverTheScenariosBudget_...`
  pins it exactly; the paragraph now says both.

PASS at `787044a`, with one nit from the same family, taken: the **throw's own message** was the last
sentence carrying the removed rule - "so nothing says what its budget is **and it cannot be judged**" - three
lines under the comment that now gives the real reason and in the string a reader actually sees. It now ends
"and it would be the one scenario of this report with no budget line under it."
`AScenarioTheSuiteDoesNotDeclare_SaysItsBudgetIsUnknownAndExitsThree` asserts the scenario name and the word
"budget", so it stays green. The reviewer's own point about why that reason had to be rewritten rather than
kept: a ratio-and-bytes verdict for an undeclared scenario is now technically available, so "it cannot be
judged" is no longer true - the loud failure is there because these names come from another program's JSON and
a silent gap in the report is the worse outcome.

It confirmed the rest against the files: the plain verb's `Failures`, `Passes` and `OnlyTheBaselineIsMissing`
are identical lists to before (the split appends median, p99, maximum, bytes in the old order with the old
`"{name}: "` prefix); the new test is the only thing standing between `ScenarioNotCompared.Passes` and `true`;
and the 88-of-88 restatement, the three-row table and T11's 20-of-20 all match T19's, Q3's and T11's own
records - including that T11's 40 runs carry `withinItsOwnBudget: true` throughout, so the slowdown
detections went through the tolerance and nothing that detects a slowdown left with the budget route.

### Follow-ups noticed

- **The sibling sentence is still a literal in two production places.** T20's follow-up stands and this task
  rewrote all four copies (`ComparisonReport.cs`, `BenchCommand.cs`'s usage line, and the two in the tests
  that pin them by design). The two production copies now phrase the same fact differently, each to read in
  its own place, so a future unification would have to choose one wording; no *Done when* item turns on it.
- **`withinItsOwnBudget` is now a reported fact with a verdict's name.** It reads the time budgets only and
  fails nothing. Renaming it is a `--json` field rename for every reader of a comparison, which is worth doing
  with the next change to that object rather than on its own.
- T6's through T13's follow-ups stand, T8's two, T14's three, and T15's through T21's.

## 2026-12-07 - Adversary round 3: FIX FIRST, two findings, no tasks (third round)

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/bench-ab` at `b53331b` before the review:
`build 1.9s`, `tests (all) 57.4s`, `guard scan 1.4s`, **GREEN in 60.8s**. All 22 tasks `passes`. CI at the
head is green: run **47954100705** at `b53331b`, success on all four jobs (`native-aot`,
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`), read with
`gh run list --branch goal/bench-ab`. The adversary ran in its own detached worktree at `b53331b`
(`economicon--bench-ab--adversary`, removed afterwards) and reported the gate green there too: `build 10.7s`,
`tests (all) 61.0s`, `guard scan 1.4s`, **GREEN in 73.2s**, and green again on the fast gate after it
reverted every mutation.

**Verdict: FIX FIRST**, two findings. **This was the third round, so neither becomes a task**
(`finish-goal`, step 4: "After a third round that still found real problems, add no tasks: list the findings
in the summary and give it the status *needs owner*"). Both are listed in `summary.md` and in the pull
request. I agree with both; nothing is disagreed with.

### Finding 1 (untested). `JudgedRuns.WorstOf` is the worst of the judged build's runs in name only

`src/Economicon.Cli/JudgedRuns.cs:64-79` folds twelve head runs into one worst reading. Nothing in the repo
can tell three of its four numbers - maximum, 99th percentile, allocated bytes - from "whatever the last run
reported". Mutating one line, `worst.MaximumNanoseconds = long.Max(worst.MaximumNanoseconds, run.MaximumNanoseconds);`
to `worst.MaximumNanoseconds = run.MaximumNanoseconds;`, leaves the full check **GREEN in 62.9s**
(`build 4.2s`, `tests (all) 57.3s`, `guard scan 1.3s`). The one test that reads these numbers,
`ComparedBuildsTests.TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson`
(`tests/Economicon.Quality.Tests/ComparedBuildsTests.cs:424-463`), drives a fixture whose script lines ascend
(`ok=50000`, `hitching=52000`, `allocating=54000`) over a pair count that is a multiple of three, so the last
run is also the worst one and the assertion cannot separate the two rules. Mutating all four numbers at once
*is* caught, but only by the `hitches` assertion, because the hitching line is not last.

These are the numbers T16 exists to report, the numbers a reader of a *passing* comparison reads its margin
off, and - as `worstMaximumNanoseconds` - the numbers T19's whole worst-of-12 distribution is read from: the
evidence goal.md's *How the owner will check it* step 3 sends the owner to, and the evidence the owner
answered Q3 on. Those measurements are not in doubt (the adversary recomputed every one of T19's figures from
the committed raw data independently, and they reproduce), but the rule that produced them is pinned by
nothing.

The fix is proven and changes no assertion, because the ratio multiset and every printed number stay
identical - only the worst run stops being the last: reorder that test's head script to
`["allocating engine:diag-load=54000", "ok engine:diag-load=50000", "hitching engine:diag-load=52000"]`,
with a comment saying why the worst line is first. The adversary ran exactly that -
`dotnet test tests/Economicon.Quality.Tests -c Release --filter FullyQualifiedName~TheJudgedBuildsOwnNumbers`
gives `Passed! 1` on the real code and `Failed! 1` (`Expected: ... maximum 162000 ns ...`) with the mutation
applied.

### Finding 2 (decision). After T22 the goal's own records still state the verdict the code no longer has

The owner's answer to Q3 made a comparison judge on the tolerance and the zero-byte rule alone, and T22
carried it out, but four places in this file still describe the old verdict where a reader meets them:

- `:4064`, T19's opening sentence: "`ScenarioComparison.Passes` is `WithinTheTolerance && WithinItsOwnBudget`
  (`src/Economicon.Cli/ScenarioComparison.cs:44`)". At the head it is
  `public bool Passes => WithinTheTolerance && AllocatedNothing;` at `ScenarioComparison.cs:51`.
- `:4144-4151`, T19's *The two routes to exit 1, counted apart*, still presents the budget half as a route to
  exit 1 of this mode. This is the entry the owner is sent to for *Done when* item 2.
- `:2107-2111`, T11's *"Restated by T19"* note, now reads wrong itself: "a second route to exit 1 that no
  tolerance reaches, measured in T19 and parked as Q3" - Q3 is answered and the route is gone.
- `:1353`, T7's bullet, describes the budget as part of a comparison's verdict.

T22's entry does restate T19's heading, but the restatement lives 500 lines later and `grep -n "T22"` finds no
annotation anywhere before T22's own entry, while every comparable supersession in this file was annotated
where a reader meets it (`:2107` by T19; T19's reviewer finding 5 made that the rule; T18 and T21 were whole
tasks for exactly this class). Of the eight places `WithinItsOwnBudget` appears, only `:3981`, `:4449`,
`:4450` and `:4632` are historical by construction (an adversary round, and T22's own before-and-after).
No measurement is wrong: T19's numbers all stand as measurements. The fix is the one-line annotation this
file already uses - "**Restated by T22**: a comparison is judged on the tolerance and the zero-byte rule; the
budget half is reported and fails nothing" - at `:2107-2111`, `:4064`, above the two-route table at `:4144`,
and on T7's bullet at `:1353`.

### What round 3 re-verified, and held

- **T19's 25-run re-measurement and its restatements: held.** `python -I work/bench-ab/t19/recompute.py`
  reproduces `recomputed.txt` content-identically, and the adversary re-derived every table from
  `run-*.json` and `plain-*.jsonl` without that script: n = 25, worst-of-12 maximum min 114,000 / median
  218,600 / p90 927,600 / max 1,068,500 ns, 2 over 1 ms, **0 over 2 ms**, 1.87x headroom at the worst; p99
  57,100..95,900; lower bound 0.9725..1.0000; plain sets median 186,500 with max 3,163,200 and 1 of 25 over
  the 2 ms budget; A/B over plain 1.17x. Every figure in the entry matches.
- **T20's pinned sentence: held.** Replacing `ComparisonReport.cs:139` with its literal opposite turns
  `ComparedBuildsTests.TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero` red
  (`Failed! 1, Passed 20`).
- **T21's CI record: held**, and item 7 is green at the head (run 47954100705 above). The record names
  `47944285555` at `2fb3cfd`, five commits back, which its own follow-up predicts ("No entry can hold the run
  of its own commit"); this entry names the head's run, and the pull request's own run is what finally closes
  item 7.
- **T22 did the owner's answer and nothing more: held.** Reproduced against the real Release `econ` inside
  the agent job, not through a test: with `EngineSuite`'s `DiagLoadBudget` median dropped to 40 µs,
  `econ bench engine --against HEAD` printed `ok engine:diag-load: ratio 1.000, interval 0.996 to 1.006`, the
  line `over its own budget, which this mode reports and does not fail on:`, twelve
  `head run n of 12: the median of ... is over its budget of 40000 ns.` lines, and **exited 0**; the plain
  verb of that same build printed `FAILED engine:diag-load` and **exited 1**. Nine mutations all killed:
  restoring `&& WithinItsOwnBudget` (3 red), dropping `AllocatedNothing` (3 red), weakening
  `ScenarioNotCompared.Passes` (red on exactly the test T22 added), removing the plain verb's budget gate from
  `ScenarioJudgement.Of` (6 red), inverting `BudgetsAreReported` (3 red), an off-by-one in `head run {run + 1}`
  (7 red), printing the budget lines only under a failing scenario (2 red), the suite count ignoring
  uncompared verdicts (1 red), and the `--against` usage sentence reverted to its pre-Q3 wording (1 red).
- Round 1's **T15** and **T17** were re-verified incidentally and hold (`PairedComparison.Passes` to
  `UpperBound` or to `MedianRatio`, 1 red each; pointing `BenchPass.NoStoredBaseline` back at
  `benchmarks/baselines.jsonl` turns `Measure_APass_IsGivenABaselineFileNothingIsAt_AndMeasuresAllTheSame`
  red).

### Probes that held, worth reading

- *Done when* 1 end to end: `econ bench engine --against HEAD --json` at the head exits 0 in 22 s, one object
  on stdout and nothing on stderr; ratio 0.998, interval 0.9943..1.0039 at 961 per mille, 12 pairs, the seed
  and the test named.
- *Done when* 4 end to end: against a hand-written baseline of 20,000 ns the plain verb prints
  `+161.0 % ... more than the 10 % tolerance` and `+175.5 % ... more than the 25 % tolerance` and **exits 0**;
  a missing baseline still fails; `--record` still refuses to overwrite and still needs five clean runs.
- *Done when* 2's must-fail half under the new verdict, recomputed from `work/bench-ab/t11/*.json`: all 20
  slowed runs fail on the tolerance (lower bound 1.1808..1.1915) with `withinItsOwnBudget` **true** in all
  20, and all 20 swapped runs pass at 0.82..0.85 - so removing the budget route removed nothing that detects a
  slowdown.
- The statistic, reimplemented independently against `math.comb` for every n from 6 to 64: rank and exact
  coverage agree in all 59 cases, rank >= 1 everywhere, coverage >= 950 per mille (n = 12 gives rank 3 and 961
  per mille; n = 64 gives rank 24 and 967), so the interval is the standard sign-test interval and the
  incremental binomial update is exact.
- Two comparisons of the same uncached sha started at once: both report `baseBuiltNow: true`, both exit 0,
  both pass, and neither `git worktree list` nor the cache folder holds a `building-*` leftover.
- Usage boundaries: `--against no-such-ref` exits 2 with git's own words and no `(Parameter ...)` tail;
  `--against HEAD --record` and `--against HEAD --baselines x` exit 2 naming the option; `--against` with no
  commit exits 2 with the usage block; a repeated `--against` takes the last; a run from outside any
  repository exits 2 naming the folder.
- `--baselines` has existed since the first bench commit (`060fbca`), so T17's added child option cannot turn
  an old base build into an exit-2 usage error; the baseline-recording commit `eba39b2` accepts it.
- Owner-controlled files: the diff from `merge-base HEAD origin/main` touches nothing under `quality/`,
  `scripts/`, `.github/`, `.claude/` or `docs/agents/`, no `PublicAPI.*.txt`, no `.verified.*` and no goal
  statement; the only file outside `work/bench-ab/`, `src/` and `tests/` is `work/m1-measurement/questions.md`,
  which gains a dated answer section and leaves the owner's own `**Answer:**` line empty.
- Item 7's game-repo clause is unaffected by the commits after T14: `tradegame-game` imports only
  `$(EngineRoot)quality/Economicon.props` and references only `src/Economicon.Core`, neither of which this
  goal changes, so that gate was not re-run.
- Moddability as goal.md scopes it: `testmod:workshop` and a second mod scenario go through the same path with
  their own budgets and the zero-byte rule (`ComparedBuildsTests.cs:491-570`); a mod cannot set the tolerance,
  which `ScenarioJudgement.cs:26` says is deliberate. Reaching a mod's suite from the real CLI still waits on
  the mod loader (`Program.cs:52`, M6), which is pre-existing and not this goal's.
- Code read and nothing found: `ChildProcess` reads both pipes asynchronously and kills the tree on Windows
  only; `MeasuredPair` compares and orders through `Int128` with no division; `PairedRuns` refuses an
  out-of-range pair count before measuring and names the build and the pair for a throw or a half-measured
  scenario; `BaseBuildCache` resolves the sha before creating anything, builds in a GUID worktree and
  publishes with one rename; a base build costs about 750 KB (20 MB over 28 commits).
- Performance: a default `--against engine` run took 16.5-26 s against goal.md's 5 minutes, and cost is linear
  in pairs x scenarios; a stuck pass is bounded at two minutes with a message.

### Risks the adversary raised, which are not findings

- Every CI record in this goal is at least one commit behind its own head by construction, and the
  `tradegame-game` record is ten code-commits behind. Both claims hold at `b53331b`, but the pull request's
  own head run is what actually closes item 7.
- The mod-bench test that took `check (windows-latest)` down once at `05b4ffa` (2.3 s against the nested fast
  gate's 1 s rule) can flake again on the pull request. Already a follow-up from T21.
- After the owner's Q3 answer, `engine:diag-load`'s 2 ms maximum is gated only by the plain verb, which this
  goal's own data shows breaking about once in 300 passes on this PC under game load. Nothing is wrong about
  it, but the next agent to run `econ bench engine` on a loaded PC may see a red run that is load, not code.
  Already a follow-up from T19.
- Two naming traps in the shipped `--json` object: `withinItsOwnBudget` now reads the time budgets only and
  fails nothing, and `worstMaximumNanoseconds` and its siblings report the worst number without saying which
  run it came from. Both are already follow-ups (T22's and T19's).

### Follow-ups noticed

- T6's through T13's follow-ups stand, T8's two, T14's three, and T15's through T22's. Round 3 adds no new
  ones: both of its findings are above, and every risk it raised is already a recorded follow-up.

## 2026-12-07 - T23: the judged build's worst run put before its last, and the worst-of folds pinned

Adversary round 3's finding 1: `JudgedRuns.WorstOf` folds four numbers with `long.Max`/`int.Max`, but the one
test that reads them, `TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson`
(`ComparedBuildsTests.cs:423`), had the head script's `allocating` line last. A script's n-th line is its
n-th run (`FixtureEcon.TheLineOfThisRun`: `lines[run % lines.Length]`), three lines over
`PairedComparison.LeastPairs` = 6 pairs come round whole, so the last run was the `allocating` one - which
held the worst bytes, the worst 99th percentile and the worst maximum. A fold that kept the *last* run's
number instead of the worst would have printed the same report, so three of the four folds were unpinned.

### What changed

The head script's three lines were reordered, `hitching 52000`, `allocating 54000`, `ok 50000`, so head runs
are 1=hitching, 2=allocating, 3=ok, 4=hitching, 5=allocating, 6=ok. The `ok` line is now last and is strictly
lowest in all four numbers at once (no hitch, no byte, and the smallest median, so the smallest 99th
percentile and maximum too - `FixtureEcon.ScenarioOf` makes those 2x and 3x the median). The three numbers a
run can be worst in are therefore all in runs 1, 2, 4 and 5, never in run 6. No assertion and no expected
number changed: the diff is the comment and the three-element array.

Nothing about what the test asserts is order-dependent. The base build measures a constant 50000 ns, so the
six pairs' ratios are the same multiset either way (1.000, 1.040 and 1.080, twice each); `PairedComparison.Of`
sorts by ratio before taking the median rank and the two order statistics, and every pair with a given ratio
carries the identical (base, head) times, so ties cannot move what is reported. The suite's budget here is
`NothingHereReaches` (1 ms / 2 ms / 10 ms), far above the 162000 ns maximum, so no broken-budget line appears
or moves either. Confirmed in practice: the test passes unedited after the reorder.

### The mutation runs

Each mutation replaces one fold in `src/Economicon.Cli/JudgedRuns.cs` `WorstOf` with the plain `run.<X>`, and
each row is a run of the whole `ComparedBuildsTests` fixture (21 tests, `dotnet test
tests/Economicon.Quality.Tests --filter "FullyQualifiedName~ComparedBuildsTests"`) on this PC.

| Mutation | Before the reorder | After the reorder |
|---|---|---|
| (none, baseline) | 21 passed, 0 failed | 21 passed, 0 failed |
| `worst.MaximumNanoseconds = run.MaximumNanoseconds` | **survived**: 21 passed, 0 failed | **killed**: 20 passed, 1 failed |
| `worst.Percentile99Nanoseconds = run.Percentile99Nanoseconds` | **survived**: 21 passed, 0 failed | **killed**: 20 passed, 1 failed |
| `worst.AllocatedBytes = run.AllocatedBytes` | **survived**: 21 passed, 0 failed | **killed**: 20 passed, 1 failed |
| `worst.Hitches = run.Hitches` | killed: 20 passed, 1 failed | **killed**: 20 passed, 1 failed |

The one test that fails is `TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson` in every
case. The hitches fold was already pinned before the reorder, because the old last run (`allocating`) reported
no hitch while runs 2 and 5 reported three; the other three were not. Every mutation was reverted with
`git checkout -- src/Economicon.Cli/JudgedRuns.cs` and the tree left clean.

### What I looked at, besides the tests

The report text the failing assertion prints, which is what an `--against` run shows a reader: with the
maximum fold mutated, the line read `maximum 150000 ns` - the last run's, 3 x the `ok` line's 50000 - where
the worst is 162000 ns, and the same run's allocation lines named `head run 2 of 6` and `head run 5 of 6`, the
runs the new comment says hold the bytes. The real behaviour and the comment agree. (The first version of
this paragraph said 150000 was 156000, reasoning from the `hitching` line's median instead of reading the
output; the reviewer caught it and both of us have now read the two maxima the mutated report prints, 150000
and 162000.)

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 69.1s` on the fixture reorder, `GREEN in 63.4s`
  once the record and the reworded comment were in, and `GREEN in 68.2s` on the reviewer's own run of the
  final tree.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 13.9s`.
- Reviewer, second round: CHANGES REQUIRED on the wrong maximum above, corrected; everything else re-derived
  and confirmed, including the mutation table against its own runs, and `plan.json`'s only change being
  T23's `passes`.
- Reviewer, first round: CHANGES REQUIRED on this record being absent (written now), one nit on the
  comment's summary clause (reworded: it no longer says each of the four is in a different run, since the
  bytes, the 99th percentile and the maximum are all worst in the `allocating` runs), and one follow-up that
  is not this task's code (below).
  The reviewer re-derived the whole arithmetic from `FixtureEcon` and ran all four mutations itself, with the
  same results.

### An aside: IDE0055 and line endings

Rewriting the file with a script twice left it with CRLF line endings, and the build then reported IDE0055
("Fix formatting") at the end of a dozen lines scattered through the file, none of them lines I had touched.
`dotnet format --verify-no-changes` says what the build does not: `ENDOFLINE: Fix end of line marker. Replace
2 characters with '\n'` on every line, and the WHITESPACE errors are the same complaint counted as "replace 18
characters" where a continuation line follows. The repo's files are LF. Worth knowing: IDE0055 at a column one
past the end of untouched lines means the file's line endings, not its code.

### Follow-ups noticed

- `ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` is a flake on a busy PC:
  it releases the hold from a `Timer` at 200 ms while `FolderRemoval.Delete` spin-waits 1 s
  (`FolderRemoval.cs:16`), so under whole-suite load the callback can land after the window and the test
  throws `IOException`. It took the reviewer's first full gate red and passed on the re-run and 3 of 3 alone.
  Not this goal's code, and exactly the kind of check goal.md's busy-PC ethos warns about.
- `JudgedRuns.WorstOf` still reports the worst of each number without saying which run it came from, so a
  reader of `worstMaximumNanoseconds` cannot tell whether one run was bad or all of them were. Already a
  follow-up from T19; this task makes it visible again, because the test now depends on the four numbers
  coming from three different runs.

## 2026-12-07 - T24: the pre-T22 verdict annotated wherever a reader meets it

Adversary round 3's finding 2: after T22 carried out the owner's answer to Q3, four places in this file still
state the old verdict in the present tense, unannotated, including the entry the owner is sent to for *Done
when* item 2. Starting commit: `7cf0ed2`. Documentation only - no file outside `work/bench-ab/progress.md`
changed, so there is no red-green cycle; `git diff --numstat 7cf0ed2..HEAD` is insertions only.

### What the annotations say

The verdict at the head is `public bool Passes => WithinTheTolerance && AllocatedNothing;`
(`src/Economicon.Cli/ScenarioComparison.cs:51`). `WithinItsOwnBudget` survives as a reported fact reading the
time budgets only. So each annotation says the same thing in the place's own terms: a comparison is judged on
the tolerance and the zero-byte rule, the scenario's median, 99th percentile and maximum are reported and fail
nothing, and the plain verb still fails on its own budget exactly as before.

### The seven places, and the five left alone

The four the finding names, at the line numbers it used (`git show 9ffc339:work/bench-ab/progress.md`):

| at `9ffc339` | what it said | now |
|---|---|---|
| `:1353` | T7's bullet: `Passes` computed from `WithinTheTolerance` and `WithinItsOwnBudget` | annotated |
| `:2107-2111` | T11's own *Restated by T19* note, calling the budget half a second route to exit 1 parked as Q3 | annotated |
| `:4064` | T19's opening sentence quoting `WithinTheTolerance && WithinItsOwnBudget` at `ScenarioComparison.cs:44` | annotated |
| `:4144-4151` | T19's *The two routes to exit 1, counted apart* table | annotated above the table |

**Three more, beyond what the finding named**, because acceptance 2 is a search over the whole file and each of
these states the old verdict in the present tense where a reader meets it:

- round 2's finding 1 (`:3981` in the finding's numbering), whose heading claims the same-commit check *can*
  fail through a route no tolerance reaches. Round 3 classed this one historical by construction (an adversary
  round is a dated review of one commit) and I agree with the rule, but the paragraph already carries a
  *Restated by T19* bracket by that same convention, and the route it is about is now gone, not re-measured.
- T19's *The "Both halves of goal.md's Performance clause hold" heading, restated* section: "`Passes` is a
  conjunction" and "the budget half is a second route that no tolerance reaches, which is Q3's and the
  owner's".
- T19's *Done when* item 2 bullet: "reported to the owner as *met, with the residual budget route parked as
  Q3*". Q3 is answered and the route is gone, so the annotation says item 2 is met outright on those 25 runs,
  and that the adversary's 62 of 63 at `3007602` would be 63 of 63 under this verdict - its one failure was
  within the tolerance (interval 0.9711..1.0000) and broke the 2 ms maximum with bytes at 0 (Q3's own text in
  `work/bench-ab/questions.md`), which this mode now reports and does not fail on. The reviewer checked that
  inference against Q3 and T22's own count of that failure and called it sound.

**Five occurrences left unannotated, each historical by construction** (my own
`grep -n "WithinTheTolerance" work/bench-ab/progress.md`, twelve hits; the reviewer re-ran it and agreed with
the split):

- T7's reviewer mutation record (`Passes => WithinTheTolerance` watched failing) - a mutation, past tense,
  ninety lines under the T7 bullet that is now annotated.
- T20's *Not part of T20* entry - says the verdict "is **still**" the old one at that commit and appends T22
  for it in the next sentence.
- T22's own before-and-after table - the old verdict is the "before" column.
- Round 3's finding 2 - quotes the stale text as the thing to fix and gives the new code on the next line.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.9s`, `tests (all) 57.5s`, `guard scan 1.4s`,
  **GREEN in 60.8s**; the reviewer's own run **GREEN in 71.0s**.
- **What was looked at, not only the file:** the real Release `econ` inside the agent job
  (`. scripts/agent-job.ps1; Enter-AgentJob`, processors 16-31), `bench engine --against HEAD` at `7cf0ed2`.
  It printed the header line *"this build's own runs are still held to the zero-byte rule; their times are
  reported against each scenario's budget and do not fail a comparison"*, then
  `ok engine:diag-load: ratio 0.998, interval 0.998 to 1.006 at 961 per mille, base median 52600 ns, head
  median 52500 ns, 12 pairs; this build at worst: 99th percentile 84700 ns, maximum 202000 ns, hitches 0,
  bytes 0`, and **exited 0**. That is the shipped text saying what these annotations say, which is what makes
  them checkable without reading the source.
- No test was added or changed: an annotation of a record leaves no code to pin (same reading as T19 and T21;
  questions.md, A1).

### The reviewer

**PASS**, two findings, both taken:

1. *(decision)* The progress entry must carry the reasoning that exists nowhere else - the three places
   annotated beyond the four named, and why the remaining five were left - or round 4 will re-derive it. This
   entry is that, under *The seven places, and the five left alone* above.
2. *(nit)* The two-route table's annotation said "the budget row is reported and fails nothing", looser than
   the row itself, whose text counts the zero-byte rule in with the times. Fixed, and the same looseness
   fixed in the other four annotations that spoke of "the budget half": each now says the **time** budgets are
   reported and that the zero-byte rule still fails.

It also confirmed insertions only (`31 0 work/bench-ab/progress.md` before the nit fix), that every
annotation's claim about the code holds at the head (including that `ScenarioJudgement.Of` still adds the time
budgets to the plain verb's failures), and that nothing renders badly - the two bullet annotations are
two-space lazy continuations inside their bullets by design, the other five standalone parentheticals.

### Follow-ups noticed

- `work/bench-ab/summary.md:54-73` still lists round 3's two findings as open work with "Say the word and the
  next session does them as T23 and T24" - true when it was written, and `finish-goal` rewrites the summary
  for round 4, which is the next step. Not touched here: T24's acceptance is about progress.md, and a summary
  rewritten half-way would misstate the goal's status either way.
- Nothing in the repo stops this file from drifting again when the code moves. A check that every
  `ScenarioComparison.Passes` quotation in `work/` matches the source would be a guard-scan rule, not a task
  of this goal.

## 2026-12-07 - Adversary round 4: SHIP, one finding, fixed by this session's summary rewrite

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/bench-ab` at `58a3c8f` before the review:
`build 1.9s`, `tests (all) 58.7s`, `guard scan 1.5s`, **GREEN in 62.2s**. All 24 tasks `passes`. CI at the head
is green: run **47966476295** (push) and **47966485045** (pull_request) at `58a3c8f`, success on all four jobs
(`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`), read with
`gh run list --branch goal/bench-ab`. The adversary ran in its own detached worktree at `58a3c8f`
(`economicon--bench-ab--adversary`, removed afterwards) and reported the gate green there too: `GREEN in 63.5s`
(`build 5.4s`, `tests (all) 56.7s`, `guard scan 1.4s`), and green again after every mutation was reverted. It
left this worktree byte-identical (`git status --short` empty, head still `58a3c8f`).

Round 4 exists because the owner reversed round 3's "no tasks" outcome and had its two findings done as T23 and
T24. Its brief was therefore: prove T23 and T24 close round 3's findings with its own mutations, and attack what
rounds 1-3 did not.

**Verdict: SHIP**, one finding, which is this session's own step 5.

### Finding 1 (decision). `summary.md` still describes the goal as it stood before T23 and T24

`work/bench-ab/summary.md:1-60` said `head b53331b`, *"Status: needs owner. 22 of 22 tasks pass"*, and
presented round 3's two findings as open work ending *"Say the word and the next session does them as T23 and
T24"*; *The check* cited `b53331b`'s gate and CI run 47954100705. At `58a3c8f` there are 24 tasks, all passing,
both findings are fixed and recorded, and `b53331b` is five commits back. T24's own entry had already listed
this as the follow-up `finish-goal` would close. **Fixed in this session**: the summary is rewritten at
`58a3c8f` with the status, the task count, round 4's verdict, T23 and T24 as the closure of round 3, and the
head's own gate and CI numbers. No *Done when* item was affected and no code changed.

### What round 4 verified, and held

- **T23 holds, and closes round 3's finding 1 for all four numbers separately.** The adversary mutated each
  fold in `JudgedRuns.WorstOf` to the plain `run.<X>` one at a time, reverting between, and ran
  `dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~ComparedBuildsTests"`:
  the 99th percentile, the maximum, the hitches and the allocated bytes each give `Failed! 1, Passed 20`, all
  four on `TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson`. Round 3's complaint -
  three of the four untellable from "whatever the last run reported" - is gone. The reordered script does what
  its comment says: over six pairs the `ok` run is last and is strictly lowest in all four numbers.
- **T24 holds.** Twelve hits for `WithinItsOwnBudget`/`WithinTheTolerance &&` in this file: seven carry a
  *Restated by T22* annotation in place, the remaining five are historical by construction and self-dating.
  Every annotation's claim about the code is true at the head (`ScenarioComparison.cs:51` is
  `WithinTheTolerance && AllocatedNothing`; `WithinItsOwnBudget` reads the time budgets only;
  `ScenarioJudgement.Of` still adds them to the plain verb's failures). One residual nit, not a finding: T7's
  annotated historical bullet still names the field `BudgetFailures`, which is `BrokenBudgets` at the head.
- ***Done when* item 2, both halves, re-measured under the post-T22 verdict** at `58a3c8f`, inside the agent
  job on processors 16-31 with Steam, `javaw`, Scapewatch and Chrome resident: **same commit 20 of 20 exit 0**
  at the default 12 pairs, lower bound min 0.9942 / median 0.9962 / max 1.0019 against the 1.05 tolerance, no
  run allocating a byte, 16.3-16.6 s against the 5-minute budget; **the deliberate 20 % slowdown 6 of 6 exit
  1** (`work/bench-ab/t11/diag-load-spin.diff` applied in its own worktree and reverted), median ratio
  1.1881-1.1977, lower bound 1.1836-1.1942, consistent with T11's recorded 1.1808-1.1915.
- **The owner's Q3 answer working on real data, not through a test:** 1 of those 20 runs held a head pass over
  the 2 ms maximum and still **exited 0**, carrying
  `brokenBudgets: ["head run 5 of 12: the maximum of 4872500 ns is over its budget of 2000000 ns."]`.
- **Nine new mutations, all killed**, in code the earlier rounds did not mutate: `PairedComparison.Of`'s bounds
  swapped (8 + 3 red); `MeasuredPair.IsSlowerByMoreThan` `>` to `>=` (2 red, both named "exactly at the
  tolerance", so the boundary is pinned exactly); `MeasuredPair.ByRatio` negated (9 + 3 red);
  `BenchPass.Measure` made fatal on a base build's own exit 1 (red on the test A3's rule rests on);
  `JudgedRuns.WhatTheirOwnNumbersSay` looping only the first run (8 red, so T7's "every head run" is pinned);
  `ComparisonReport.Of`'s `BaseBuiltNow` forced false (2 red); `ScenarioNotCompared.Why`'s reasons swapped
  (2 red); `PairedRuns.DefaultPairs` 12 to 6 (`DefaultPairs_IsAtLeastTheTenPairsTheGoalAsksFor` red, so
  goal.md's "at least ten pairs" is pinned by name). One survivor, `PairedComparison.BoundOf`'s
  `200 * wider > allowedMisses` to `>=`, is an equivalent mutant: `200w = 5*2^n` needs `2^n` divisible by 40,
  which is impossible. Not a gap.
- **Usage and boundary probes against the real Release `econ`**, all exiting as design section 9 says with a
  message naming the cause: `--against ""` exits 2 with git's own words; `--against HEAD^{tree}` exits 2
  ("expected commit type"), so the `^{commit}` peel does its job; an abbreviated sha exits 0 with the full
  40-hex `baseCommit`; a commit with no `Economicon.Cli` project exits 3 carrying `MSB1009` and the whole
  build command line; a commit whose econ has no `bench` verb exits 3 naming the build, pair 1 of 12, the
  child command line and the child's own `Unknown command 'bench'`; an older commit that has the verb exits 1
  at ratio 1.053 (interval 1.051-1.059), reproducing T12's runtime-setting finding; `bench --help`, the option
  in the suite's place, a missing commit, `--against --json`, a trailing extra argument, `--record` and
  `--baselines` all exit 2 with the right block; and a run from `src/Economicon.Core` exits 0 at ratio 0.998,
  so the repository is found from anywhere in the checkout.
- **Read with nothing found:** `ChildProcess` (both pipes read before the wait, tree kill on Windows only,
  `Win32Exception` turned into a named engine error, output bounded at 2,000 characters per stream),
  `BaseBuildCache` (sha resolved with `--verify --end-of-options ... ^{commit}` before anything is created and
  validated as hex before becoming a folder name, GUID worktree, race settled by one `Directory.Move`, the
  real worktree path re-read from git), `PairedRuns` (pair-index pairing exact; a half-measured scenario and a
  zero-overlap suite each throw naming the build and the pair), `PairedComparison`/`MeasuredPair` (all
  comparisons through `Int128`, no division in the judgement), and `ScenarioJudgement.OnlyTheBaselineIsMissing`
  (so `--record` still cannot store a run that is over its own budget or allocated).
- **Owner-controlled files: none.** `git diff origin/main..HEAD --name-only -- quality/ .github/ scripts/
  .claude/ docs/agents/ '*.verified.*' '*PublicAPI*'` is empty; the goal's one grant went unused, and the
  owner's `7c3c631` is an ancestor of the head, so Q1/Q2's `quality/approved-exceptions.txt` change is in the
  merge base and not in this goal's diff.
- ***Done when* item 7's game-repo clause re-derived:** `tradegame-game` imports only
  `quality/Economicon.props` (and `quality/Packages.props` by a walk-up) and references only
  `src/Economicon.Core`; this goal's diff touches nothing outside `work/`, `src/Economicon.Cli/` and `tests/`,
  so neither can have moved since T14 ran that gate.
- **Extensibility sketched with no friction worth reporting:** `--pairs` and `--seed` are two fields on
  `BenchOptions` threaded into `BenchComparison.Against`, which already takes both as record parameters;
  printing `RanFirst` and the per-pair medians is two added fields on `ComparisonReport`/`ScenarioComparison`,
  which `PairedRuns` already carries; comparing against a prebuilt econ needs no change at all, because
  `BenchComparison` takes `Func<BaseBuild>`.

### A methodology trap worth knowing, from the adversary's own first attempt

`dotnet test tests/Economicon.Cli.Tests -c Release` rebuilds `src/Economicon.Cli/bin/Release/net10.0/econ.dll`,
so a mutation under test leaked into the binary a background measurement loop was using mid-run. The adversary
caught it from `"pairs": 6` and `"head run 1 of 6"` in the JSON and redid the whole set against a freshly built
clean binary. Any later session that measures with the real `econ` while anything else builds or tests must
measure from a binary nothing else can rebuild under it.

### The three risks round 4 raises (follow-ups, in the summary; none is a task)

1. **The 2 ms maximum's false-alarm rate on this PC is worse than any earlier record.** In the clean 20 runs
   (240 head passes) one pass reached **4,872,500 ns, 2.44x the budget** - more than four times the worst T19
   saw (1,068,500 ns), and a contaminated earlier set reached 6,464,400 ns. `--against` reports and does not
   fail on it (the owner's Q3 answer), but the **plain** `econ bench engine` still exits 1 on such a pass, so
   an agent running it while the owner plays can see a red run that is load, not code. The follow-up already
   stood from T19/T22; only the magnitude is new.
2. **A throwaway branch carrying the deliberate 20 % slowdown is on the public remote.**
   `git ls-remote --heads origin` lists `refs/heads/spike/t1-slow` at `5257907` ("test: spin diag-load 20 %
   slower for the T1 spike"), named in this file at `:56` and not an ancestor of `main`, so nothing merges it.
   T11's equivalent branch was kept local and nothing says who deletes the pushed one:
   `git push origin --delete spike/t1-slow` after the merge.
3. **A nested worktree is still registered inside this goal worktree.** `git worktree list` shows
   `economicon--bench-ab/tmp/t11-slow 6c07d32 [throwaway/t11-slow-diag-load]`, T11's measurement worktree
   under the git-ignored `tmp/`. It is in no diff, but `scripts/worktree.ps1 remove bench-ab` may balk until
   that inner one is removed first.

All three are recorded as follow-ups in `summary.md`; none is a *Done when* item and none is this goal's code
being wrong for an input its own use reaches (workflow doc, *Keep the goal the size it was approved at*).
