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
