# The full-size proof on every system

## For the owner
**What changed for you:**
- A world of 100,000 things steps in about 2 ms, taking no new memory
- The same result on Windows, Linux and Mac, with 1, 2, 8 or 32 cores
- A mod adds its own parts to that world the same way the engine does

**Before you merge:**
- The speed numbers were taken while your games ran; worth one re-run in a quiet hour
- One leftover branch on GitHub is yours to delete; agents are not allowed to delete it

## Details

### What was built

The last M1 child. It builds the epic's `core-load` world at full size and runs every whole-system proof on
it, so the epic can close.

The load moved out of `src/Economicon.Cli` into `src/Economicon.Sim`, the tier L project, where the six
determinism rules reach its systems. `CoreLoadModule` registers through the same `IModule` call a mod uses, and
takes every number from its caller: the entity count, the churn per tick, the field rows, the chunk size, the
worker count and the hash interval. Nothing is read from the machine. The scenario's shape is the epic's -
100,000 entities in 4 archetypes, 10 systems that each visit every entity once in parallel chunks with
`Fixed64` arithmetic and one `RandomSource` draw per visit, a 65,536-row table store, 1,000 spawns and 1,000
removals a tick through command buffers, hash interval 1 so every store is hashed every tick through the normal
path, with the unwritten-store skip left on.

On top of it: the 1/2/8/32-thread sweep and the eight-worlds-on-one-pool proof (slow tier, and so in CI on all
three runners); exact zero-byte allocation on the tick thread *and* every worker thread, which needed a new
`Economicon.Testing.Allocation` member and a `WorkerBytes` reading job in `Economicon.Core`; the bench
report's system order, per-system median/99th/maximum and final state hash for every world scenario;
`Economicon.Sim` at tier `L` in `econ info --json` and in the NativeAOT job; a sixth `engine:core-load`
section of the engine hash trail feeding `m1-ci-hash-compare`'s cross-machine and NativeAOT comparison; and
`testmods/TestMod` gaining a module that joins a `core-load` world through the public API alone.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- info --json
dotnet run -c Release --project src/Economicon.Cli -- hash-trail engine --out trail.txt
```

The bench report lists `engine:core-load` with its numbers, its baseline, 0 bytes, its twelve systems in run
order with each one's times, and its final state hash. `info --json` shows
`{"name":"Economicon.Sim","tier":"L"}`. The trail file holds 768 `engine:core-load` lines - every store's hash
over 128 ticks - and is byte-identical run to run and machine to machine.

### The adversary's verdict

**SHIP**, round 1, no findings. It reproduced the cross-machine trail hash independently, measured the load at
four times the tested size (still 0 bytes on every thread, cost growing about linearly), and confirmed by
mutation that the barrier in the worker byte count, the worker allocation test and the float/double rule all
bite. No disagreements: there was nothing to disagree with. Its eight notes are below - two were fixed in the
finish session, six are follow-ups. Full record: progress.md, *Adversary round 1*.

### The scenarios and their baselines

`econ bench engine --json` in Release on this PC exits 0 with all seventeen scenarios carrying a baseline for
this machine. Medians from that run against the stored baseline line for this machine (median / 99th /
maximum, nanoseconds):

| scenario | median measured | baseline (median / 99th / max) |
|---|---|---|
| `core-load` | 2,055,600 | 2,056,900 / 2,253,500 / 2,424,100 |
| `core-load-8-worlds-no-diagnostics` | 21,521,400 | 18,941,900 / 23,150,400 / 23,150,400 |
| `core-load-8-worlds-capture-off` | 20,641,500 | 19,236,000 / 20,345,700 / 20,345,700 |
| `core-load-8-worlds-capture-on` | 20,383,500 | 19,348,100 / 20,383,000 / 20,383,000 |
| `diag-load` | 61,100 | 59,400 / 66,500 / 186,000 |
| `fixed-math` | 1,372,700 | 1,355,100 / 1,382,100 / 1,403,800 |
| `dmath` | 4,432,700 | 4,235,800 / 4,347,100 / 4,366,800 |
| `rng-draws` | 2,519,600 | 2,346,900 / 2,410,000 / 2,435,600 |
| `entity-ids` | 7,700 | 7,300 / 10,400 / 80,100 |
| `schedule-load` | 13,800 | 11,500 / 13,700 / 59,700 |
| `hash-load` | 1,904,300 | 1,675,700 / 1,817,300 / 1,844,600 |
| `entity-load` | 262,600 | 230,500 / 270,500 / 329,200 |
| `jobs-load-1-thread` | 4,103,300 | 3,168,500 / 3,266,200 / 3,274,400 |
| `jobs-load-8-threads` | 779,000 | 437,000 / 475,400 / 486,300 |
| `field-image` | 65,741,700 | 58,092,200 / 102,695,100 / 114,790,400 |
| `serialize-load` | 14,800 | 14,600 / 16,700 / 64,100 |
| `pack-order` | 18,650,300 | 17,106,300 / 22,709,300 / 22,709,300 |

`core-load`'s budget - median 4 ms, 99th percentile 6.9 ms, maximum 13.9 ms - is met: 2.06 ms median, 2.28 ms
99th, 2.59 ms maximum, 0 bytes. The median was at most 2.230 ms in every one of sixteen measurement runs. The
only new baseline line is `engine:core-load`'s; **it is marked for re-recording in a quiet window**, because
every run behind it was taken while your games and the other lanes ran. No existing baseline was re-recorded.

The verb exits 1 when a scenario is slower than its baseline by more than the regression budget:
`ComparedBuildsTests.AHeadBuildAFifthSlowerThanTheBase_FailsTheScenarioSayingWhy_AndExitsOne`
(`tests/Economicon.Quality.Tests`), unchanged. A scenario with no baseline for this machine also exits 1
(`BenchJsonReportTests`). The full `--json` report is in progress.md, T2.

### The gates

- `pwsh -NoProfile -File scripts/check.ps1 -Full` here, on the branch head: **GREEN in 292.1s** (build 31.8 s,
  tests (all) 258.3 s, guard scan 2.1 s), with your games and the other lanes on the PC.
- `../tradegame-game` built against this worktree, with no file of that repo changed (`git status --porcelain`
  empty before and after, `EngineRoot` pointed here): **GREEN in 10.4s**.
- CI on the goal branch: run 48556395880 was **green on all five jobs** - Windows x64, Linux x64, macOS ARM64,
  the NativeAOT job and the trail comparison with `core-load` in it. The run after it (48561624878, the chunk-count
  fix) had its macOS job **cancelled by the hosted queue** after 15 minutes without a runner, with no step ever
  started, which left the comparison with three of four trails and so red on a missing file. The three that did
  arrive - Linux x64, Windows x64 and the Linux NativeAOT build - are byte-identical at 458,945 bytes,
  sha256 `D7589B6F…F43E6EF4`, the same hash every green run and the local run produce. Agents are not allowed to
  re-run a job, so this finish commit starts a fresh run; its result is the one to read.
- The other nine M1 children are on `main`; progress.md, T1 lists each merge commit.

### The grep evidence the goal asks for

- `git grep -in testmod -- src/` prints nothing (exit 1): no engine file names the mod.
  `EngineSourcesNameNoModTests` pins it.
- `git grep -nE "pragma warning|SuppressMessage|NoWarn" -- src/Economicon.Sim testmods/TestMod` prints nothing
  (exit 1), and neither the approved-exception list nor `.editorconfig` lowers any of the six determinism
  rules. `double x = 1.5;` added to a method of `Economicon.Sim` fails the build with `error ECON0100`; the
  line was reverted (progress.md, T1, re-run by the adversary).

### Assumptions made (questions.md; any can be reversed)

- **A1** - Which case the watching-cost scenario is in: case (a). `m1-jobs` already shipped the three
  eight-world variants on `core-load` worlds with the budget from your own answer and baselines on this PC, so
  nothing was built, measured or parked here.
- **A2** - How the smaller size reaches the equality tests on a build server: a named variable in the workflow
  file (`ECONOMICON_CI_ENTITIES`), not the generic build-server flag, so the count sits in one visible place
  and a developer machine can never silently run a smaller world.
- **A3** - The task order: the goal's own - move the load into the checked tier, measure at full size, then
  build the proofs - because a budget miss or a slow earlier piece is the risk that costs most if found last.
- **A4** - How the mod's measurement reaches the engine: declared in the mod's own pack and handed to the verb
  in process, which is the path the goal's own text names and the mod's three existing measurements use, not a
  new engine registry with one caller.

### Decision records (progress.md, one line each)

- **Where `core-load` lives** (T1): `src/Economicon.Sim`, the tier L project that already holds `World`, the
  schedule, the stores and the hash trail, against leaving it in `econ`'s untiered project where its systems
  would escape the six rules.
- **How the single-world scenario gets its eight worker threads** (T2): share the suite's existing
  eight-thread pool rather than start a second one.
- **Where a world scenario's chunk count comes from** (T2): one method on the module,
  `ChunksPerTick(chunkSize)`, since the module knows its systems, entities and field rows.
- **The CI entity count and how it reaches the proofs** (T3): `ECONOMICON_CI_ENTITIES=10000` set in
  `.github/workflows/ci.yml`, with the full 100,000 used wherever it is unset and a floor that refuses
  anything under 10,000.
- **How worker-thread allocation is counted** (T4): a reading job over the pool's own threads (option C),
  against the whole process's count (A) and counting inside the work itself (B) - A catches another thread's
  unrelated work, B cannot see allocation the work did not expect.
- **The final state hash's fold** (T5): the one `m1-table-stores-hashing` shipped, `World.FinalStateHash()` =
  `HashTrail.HashOfTheLatestTick()`. Nothing new chosen here.
- **How an eight-world scenario reports the three fields** (T5): system times added up over the worlds, hashes
  folded by seed.
- **How the trail reaches the comparison** (T6): a sixth section of the engine trail, `engine:core-load`,
  written by the verb that already runs in the comparing jobs - no new verb and no CI mechanism changed.
- **The section's world** (T6): 10,000 entities, 1,000 churned a tick, 8,192 field rows, chunks of 1,024, two
  threads, seed 1, 128 ticks; a tick costs 377 bytes, the section 4.6% of the file's 1 MB bound.
- **Which platform-dependent line to prove the comparison with** (T7): `Environment.NewLine.Length` in a
  spawn's weight - it reads the machine, is not banned in sim code, and so needed no suppression.
- **Where the mod's bench scenario is declared** (T8): in the mod's own pack, handed to `econ bench`
  in-process (see A4).
- **Which two engine systems the mod's system goes between** (T8): the load's last two visit systems,
  `engine:core-load-visit-8` and `engine:core-load-visit-9`.

### Notes for review from `check.ps1 -Full`, each with its reason

- `.github/workflows/ci.yml:120-121`, two lines removed from the native job: the single-tier `grep` for
  `Economicon.Core` became a two-`grep` step checking `Economicon.Core` **and** `Economicon.Sim` (T5). Nothing
  is checked less.
- Test renamed: `Scenarios_TheDiagnosticsVariantsBeforeAPass_CountNothingAndFoldNoState` - the fold it read is
  no longer a scenario field, and the new behaviour (no systems and a refusal) is what it asserts now (T5).
- `.github/workflows/ci.yml` changed (CI): the `core-load` trail fed to the comparison (T6), the
  `Economicon.Sim` tier check in the native job (T5), and `ECONOMICON_CI_ENTITIES` (T3).
- `src/Economicon.Core/PublicAPI.Unshipped.txt`, `src/Economicon.Sim/PublicAPI.Unshipped.txt`,
  `src/Economicon.Testing/PublicAPI.Unshipped.txt` changed (the declared public API): `core-load`'s surface for
  the bench, the tests and TestMod (T1), the worker-thread byte reading (T4) and the `Allocation` extension
  (T4).

### The throwaway branch, and the red run it proves

`throwaway/core-load-platform-line` added `Environment.NewLine.Length` to a `core-load` spawn's weight and
turned CI's trail comparison **red**; the same branch without the line is **green**. Both runs are linked in
progress.md, T7, with the line, the file, the two platforms whose trails differed and where they first
differed. The branch is never merged and nothing of it reaches this goal branch. **The guard does not allow an
agent to delete a remote branch**, so `throwaway/core-load-platform-line` is left on GitHub for you to delete.

### Questions still parked

None. No question is open; the four entries in questions.md are all assumptions, listed above.

### Follow-ups (none is a task; nothing the goal's own use reaches needs them)

Opened by the adversary's round:
- `CoreLoadShapeTests` asserts the per-tick hash count as `HashTrail.Count == ticks * StoreCount`, which
  `HashTrail.Record` makes true by construction; the stores' own `HashCount` is never read. The real counts
  were probed and hold, but a store that stopped being written would not move the test - and in the shipped
  engine a *declared* write store counts as written.
- `CoreLoadAllocationTests` does not assert a worker actually ran a chunk, so the 8-thread result could in
  principle become vacuous. It is not today.
- `WorkerBytes.Reading` throws after a bounded spin if a pool thread never takes a chunk; on a
  hard-oversubscribed machine an `econ bench` pass would fail rather than report a number.
- `ScenarioMeasurement` reports pass 1's times beside pass 2's systems and hashes when a byte count needs the
  second pass. Harmless today (`core-load` counts 0 bytes, so no second pass runs).
- `testmod:night-shift` has no stored baseline. Nothing reaches it until the mod loader arrives.
- `CoreLoadExtent` stays internal, so a mod sees the extent store's hash but not its values.

Noticed while building:
- `core-load`'s maximum budget of 13.9 ms is 5.8x its quiet worst tick; three of sixteen runs on this busy PC
  had a worst tick over it (14.0-19.6 ms) while none came near the median. A provisional budget may be
  tightened and never loosened, and the number is yours - worth your attention in a quiet window, since an
  eight-thread pass is the most exposed to the operating system taking a core away.
- `FixtureGame.BuildTimeout` and `FixtureProject.BuildTimeout` are flat one-minute stuck detectors over builds
  the hosted runners measure at over a minute; one turned a Windows job red once under this goal's load and
  was green on the next commit. Derive them from the machine, as `PassTimeLimit` is.
- The gate's flat one-second fast-test limit tripped once in five runs on two of `m1-jobs`' scheduler tests in
  a run whose whole fast tier took 18.6 s instead of 8.2 s. The same shape of finding.
- `JobScheduler` does not say how many threads it was made with, so `WorkerBytes` is handed the count. A
  mismatch is refused rather than wrong, but a thread count on the scheduler would make it impossible - the
  scheduler's own public surface, so your call.
- The three eight-world diagnostics scenarios `m1-jobs` shipped count no worker bytes.
- `WorldThreadSweepTests` runs a fixed 10,000 rows everywhere and does not read the new variable; it needs no
  size from the machine today.
- The mod names `engine:core-load`, `engine:core-load-visit-8` and `engine:core-load-visit-9` as strings, as a
  mod must, and nothing in the engine pins those IDs as a published contract - one line of thought for the
  mod-loader goal.
- `econ`'s `Extent` is now read by `entity-load` alone; a later goal moving `entity-load` into a tier L
  project could rename it and drop the near-duplicate.
