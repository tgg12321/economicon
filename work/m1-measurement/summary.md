# m1-measurement: every goal can prove its speed

## For the owner

**What changed for you:**
- A speed check now times the engine and flags slowdowns against earlier runs
- A memory check proves code wastes no memory while a game runs; mods can use both
- While you play, the speed check can raise false alarms; one question is open

**Before you merge:**
- Nothing; already merged.

**Status: ready for you.** Adversary verdict **SHIP** on the third round. 26 tasks, all passing.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 27.4s** (build 1.2s, tests (all) 24.8s, guard
scan 1.4s). CI on the branch head `e4e8d2a`: [run 47743038980](https://github.com/tgg12321/economicon/actions/runs/47743038980),
success, all four jobs (windows, ubuntu, macos, native-aot).

## What was built

**An allocation-test helper.** `Economicon.Testing` is a new engine assembly with one public call,
`Allocation.Measure(warmUpRuns, measuredRuns, run)`, which returns the bytes the measured runs allocated on
the calling thread. It refuses to measure at all in a test host that collects in the background, or on an
NUnit worker that serves fixtures in parallel — the two ways M0 found the byte counter reading wrong — each
with a message naming the remedy. The five M0 tests that read the runtime's counter by hand now take their
count from it, keeping their names and their exact-zero assertions byte for byte; `git grep -n
GetAllocatedBytes -- tests` prints nothing. `TestMod` reaches the helper through its declared public API
alone, with no friend assembly.

**A benchmark verb.** `econ bench <suite>` runs every scenario of a suite in one new process, one pass, and
prints per scenario the median, 99th percentile and maximum tick time in nanoseconds, the hitch count and the
bytes allocated on the tick's thread. It judges each scenario against its own declared budget, against exact
zero bytes, and against a stored baseline for *this* machine (median more than 10 % over, or 99th percentile
more than 25 % over, is a regression). Exit codes follow design §9: 0 all pass, 1 a scenario fails, 2 a usage
error or a build that is not optimised, 3 an engine error (a baseline file it cannot read or write, a CPU
model it cannot read, a scenario that throws). `--json` prints one object with the same numbers, the machine
and the baseline file. `--record` takes a baseline a run at a time: five recording runs, then the median of
the five, each number on its own, written only where no entry exists.

**A scenario API a mod can reach.** `BenchmarkScenario` and `TickBudget` are public in `Economicon.Core`, so
a mod declares a scenario exactly as the engine does. `diag-load` is the engine's first scenario,
`engine:diag-load`, at its M0 size and warm-up; `TestMod` declares `testmod:workshop` through the same API and
the verb reports it the same way.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full                                  # green
dotnet run -c Release --project src/Economicon.Cli -- bench engine             # exit 0, the text report
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json      # exit 0, one object
```

The suite's name is **`engine`**. The baseline file is **`benchmarks/baselines.jsonl`** (the default, resolved
under the folder `econ` was run in, and the report's header prints which file it used). It holds one entry,
for this PC and `engine:diag-load`: median 56,400 ns, 99th percentile 119,500 ns, maximum 600,300 ns. Halve
`medianNanoseconds` in it and run the command again: exit 1, naming `engine:diag-load` and the median. Undo
the edit.

**One caveat on step 2, and it is the open question below.** `econ bench engine` is clean twenty times in a
row on a quiet PC, but on a PC with a game resident its 99th-percentile check fires on unchanged code. Over
four sets of runs the rate tracks how busy the machine is: 0 of 20 quiet (T19), 3 of 20 and 6 of 12 with Elden
Ring running, 2 of 60 with only RuneLite and Discord (adversary round 3) — the medians stayed within 1 % of
baseline and `bytes 0` throughout, so it is the tail alone that moves. If step 2 exits 1 on the 99th
percentile, that is **Q1** and not a regression. Run it on a quiet PC.

## Adversary

Three rounds, each in its own detached worktree, none touching this branch.

- **Round 1:** 5 findings → tasks T22 (any I/O failure on the baseline path is an engine error, exit 3, not an
  escaped stack trace) and T23 (the optimizer mark is read on every anchor, not only the first); the
  99th-percentile question parked as Q1 with one recorded disagreement; one extensibility finding as a
  follow-up.
- **Round 2:** 7 findings → tasks T24 (the reported times come from the first pass, never the warmed second
  one), T25 (a scenario that throws is an engine error naming it, not an escaped stack trace) and T26 (the
  optimizer-mark test asserts something in Release, where the full gate runs). Four follow-ups.
- **Round 3: SHIP.** No *Done when* item unmet; it could not make the shipped code give a wrong answer for any
  input the goal's own use reaches. **20 mutations across the verb, the helper and the scenario API, 19
  killed** — both tolerances loosened, the second-pass byte confirmation dropped, the median rank moved, the
  helper's warm-up loop dropped, both refusals broken, a failing run recorded as a baseline, the baseline
  looked up by CPU model alone, the maximum-over-budget check dropped, and more. Rounds 1 and 2's fixes all
  hold under mutation, including T23/T26's now dying **in Release**. Its three findings are follow-ups and one
  note to you, listed below. The full round is in progress.md under *Adversary round 3*.

**Disagreements with the adversary:** one, from round 1 and unchanged since — it proposed widening the 99th
percentile's tolerance to 40 % so the *Done when* item reads true on a busy PC. We disagree: `econ bench` is
never part of the gate, so a false alarm costs a re-run on a quiet PC and never a blocked developer loop,
while widening spends half the check's remaining sensitivity on the one number that already catches the least
(sure-catch moves from 32 % to about 48 %) — and if the shift is drift, widening hides it permanently. Round 3's
quieter data (2 of 60) supports that reading. It is yours to reverse: Q1 option (b).

Round 3's own three, none made a task (a third round adds none — workflow doc):

1. **The five-run boundary of `--record` is unprotected, and no test runs `--record` twice.**
   `BaselineRecording.cs:75` survives the mutation "write the baseline after four runs" with every test green,
   because the multi-run tests hand-write their runs file instead of letting production write it. The
   behaviour ships correct (T17 and T19 both looked at the real five-process sequence on real files); the gap
   is a test that cannot fail on the constant. The adversary wrote the probe that kills it — quoted in
   progress.md, ready to paste.
2. **`--json` carries the missing-baseline advice on a recording run** while the text report deliberately
   suppresses it, so the two reports disagree about the same run and the JSON's "Record it on a quiet machine"
   is wrong for a run that is recording. Agreed and real; a few lines plus a test.
3. **A second way a busy run exits 1: the maximum, not only the 99th percentile.** One of 60 runs read a 4.2 ms
   maximum against the approved 2 ms (the other 59: 0.56–1.45 ms). No code fault — the tick really took that
   long — but Q1's options are all about the 99th percentile, so option (b) would not cover it. Added to Q1.

## Assumptions (reverse any of them; full text in questions.md)

| | Question | Chosen |
|---|---|---|
| A1 | What is a hitch for a sim scenario? | A measured tick over the scenario's own maximum budget |
| A2 | What proves the things no test can (the runs on your PC, CI, the sibling repo)? | The commands run and their output recorded in progress.md |
| A3 | What does a research spike leave in the repo? | Its decision record and measurements; the prototype is throwaway under git-ignored `tmp/` |
| A4 | Which clock, machine and baseline do the verb's tests use? | A fake clock, their own machine and a temporary baseline file, so every tick is exact on every machine |
| A5 | How is a baseline taken from noisy runs, and do 10 % / 25 % hold? | The median of 5 runs, each number on its own, on a quiet PC; tolerances stay 10 % and 25 % |
| A6 | Can the report say a run was disturbed? | The machine-wide busy share is the reading worth having; this goal builds none — a failed run is re-run on a quiet PC |
| A7 | What about the bytes nobody allocated, and does the helper depend on NUnit? | Two refusals before anything runs (batch collector, non-parallel worker); yes, `Economicon.Testing` references NUnit |
| A8 | A process per scenario, or all in one? | One process, one pass over the suite in a fixed order; a baseline belongs to a scenario at its place in its suite |
| A9 | Keep `diag-load`'s 100-tick warm-up, where the JIT dominates the tail? | Keep M0's definition; each scenario states its own warm-up, so later ones may choose otherwise |
| A10 | `econ.exe` or `dotnet econ.dll` — which does a baseline mean? | The executable, shadow stacks on (11 % slower, but how anything is really started) |
| A11 | How does the verb know it is not an optimised build? | The compiler's mark on `econ`, `Economicon.Core` and each scenario's assembly; no mark counts as optimised, so every NativeAOT binary does |
| A12 | What identifies a machine? | CPU model, architecture, OS family and the processor count the process may use. This PC under Linux is another machine |
| A13 | When is `--record` a usage error? | Only when no scenario of the suite has anything left to record; the rest are recorded and the ones with a baseline compared |
| A14 | What does the verb do with a byte count it cannot stand behind? | Confirm any count above zero by running the pass again, and report the second pass's bytes beside the first pass's times |
| A15 | Does the 99th percentile's 25 % stand after 11 of 35 runs failed on a busy PC? | Yes, 25 % stands — see Q1, which is this question put to you |

## Decision records (progress.md, one line each)

- **T1** — how a baseline is taken from noisy runs: the median of 5 runs, each number on its own.
- **T1** — the regression tolerances: 10 % and 25 % stand; tighter wants spread measured across days.
- **T1** — what the verb reports about a disturbed run: nothing in this goal; the busy share is the follow-up.
- **T2** — how bytes are counted and the code handed over: one call, `Measure(warmUpRuns, measuredRuns, Action<int>)`.
- **T2** — how the helper stays exact beside parallel fixtures: two refusals before anything runs.
- **T4** — where a test gets a background-collecting host: its own project, with the setting stated, not defaulted.
- **T6** — which project holds the mod's allocation test: one file reaching the public API alone.
- **T7** — how scenarios are kept apart: one process, one pass, a fixed order, each scenario made new.
- **T7** — how a tick is timed: the host's `TimeProvider`, read either side of each tick; `Economicon.Core` reads no clock.
- **T7** — a build that is not optimised: `IsJITOptimizerDisabled` on three assemblies; name it, measure nothing, exit 2.
- **T8** — what identifies a machine: four facts (A12).
- **T8** — how each fact is read per OS: CPUID on x86, `sysctl` on an ARM64 Mac, the runtime for the other three.
- **T8** — a fact that cannot be read: only the CPU model can fail; read once, in `bench` alone, before any scenario.
- **T9** — which assembly holds the scenario API: `Economicon.Core` holds `BenchmarkScenario` and `TickBudget`; the measuring loop stays outside it.
- **T11** — the baseline file: one `benchmarks/baselines.jsonl`, JSON Lines, one flat object per line, sorted, `\n`, no BOM.
- **T13** — suite names and how a suite gets its scenarios: the suite is the pack; engine scenarios first, then those handed in-process.
- **T13** — how the in-process entry is handed the clock, the machine and the file: the host's `TimeProvider`, the machine read in the `bench` arm, `--baselines <file>`.
- **T13** — the text report's layout: nanoseconds throughout, the unit on every number, nothing culture-dependent.
- **T14** — `diag-load`'s name and its suite: `engine:diag-load`, suite `engine`.
- **T14** — how a pass's parts are kept: `EngineSuite` holds its latest pass; the verb disposes the suite after it.
- **T15** — the order the verb reads things: command line, suite, host, baseline file, pass — a usage error never reads the host or the file.
- **T16** — the shape of the JSON report: no `context` wrapper; `machine` carries exactly the four fields the baseline stores.
- **T16** — what `--json` prints on exit 2 and 3: nothing — an object exactly when it measured.
- **T17** — how recording is asked for: `--record` stores one run of five; the fifth writes the median and drops the runs file.
- **T20** — whether 25 % stands after the disturbed runs: yes (A15, Q1).
- **T21** — a byte count it cannot stand behind: confirm with a second pass, report that pass's bytes and the first pass's times (A14).
- **T22** — whether the default baseline path keeps depending on the current folder: yes, and the report now says which file it used and relative to what.
- **T23** — assert the stored value, not a second call to the same method.
- **T25** — where the bench verb lives: `Program.cs` is the entry point and dispatch; `BenchCommand.cs` is the verb; `ExitCode.cs` holds design §9's four codes.
- **T26** — how to assert the optimizer mark past the first anchor in Release: a test project built unoptimised unconditionally.

## Owner-controlled files changed

The goal grants `src/**/PublicAPI.*.txt` and nothing else. Exactly three were touched, and the adversary
verified no other owner-controlled path is in the diff:

- `src/Economicon.Core/PublicAPI.Unshipped.txt` — +23 lines, declaring `BenchmarkScenario` and `TickBudget`.
- `src/Economicon.Testing/PublicAPI.Shipped.txt` — new, `#nullable enable` alone (the assembly ships nothing yet).
- `src/Economicon.Testing/PublicAPI.Unshipped.txt` — new, +3 lines: `Allocation` and `Allocation.Measure`.

Not owner-controlled, but worth naming: `benchmarks/baselines.jsonl` (new, the one committed baseline),
`Economicon.slnx` (+4, the new projects), `.gitignore` (+3, the transient runs file and the scratch folders).

## Still open for you

**Q1 (the only parked question).** `econ bench engine`'s 99th-percentile check fires on your PC in the state
it is normally in, and the stored baseline may simply be stale — load or drift, and we cannot tell apart
without twenty runs on a genuinely quiet PC. Four options in questions.md: (a) leave both as they are, what
ships; (b) widen to 40 %, which we recommend against; (c) re-record the baseline on a quiet PC; (d) build the
busy-share reading first and then decide. **Our recommendation:** run step 2 of *How the owner will check it*
twenty times on a quiet PC. A 108–128 µs p99 band means it was load — take (a). Clustered near 136–157 µs
means drift — take (c). Round 3's note adds the maximum as a second failure mode your answer should cover.

## Follow-ups (one line in progress.md each, none a task)

Most useful first:

- **The `--record` five-run boundary test** (round 3, finding 1), with the probe already written.
- **`--json`'s stale missing-baseline advice on a recorded run** (round 3, finding 2).
- **A6's busy-share reading** — one per-OS read and one field in both reports; it would turn "was this run
  trustworthy?" from a guess into a number, and it is what Q1 keeps running into.
- **`BenchmarkHost.OfThisProcess` reads only `econ` and `Economicon.Core`**, so a game or mod measuring its own
  scenario gets no optimizer check on its own assembly. A11's rule names each scenario's assembly.
- **`Allocation.Measure`'s run counts are `int`** and overflow: `Measure(int.MaxValue, 1, …)` runs the code
  2.1 billion times, measures none and returns 0. Nothing in the repo comes near those counts; one guard fixes it.
- **Nothing runs `econ bench` from the NativeAOT binary.** The AOT job publishes `econ` and runs `info` and
  `diag` on it, so an AOT failure in the CPUID read or the mark read would ship unseen. Round 3 suggests a
  smoke test that judges no time: `bench engine --record --baselines "$RUNNER_TEMP/none/b.jsonl"` reads both,
  then exits 3 without running a tick.
- **Duplicate scenario names in one suite are accepted**; the in-process scenario overload *replaces* the
  engine's scenarios instead of adding to them; a baseline records no scenario position even though A8 makes
  position matter; a `--baselines` path under a folder that does not exist reads as "no baseline yet" on a
  plain run.
- **Two `--record` processes at once can lose a run** (the runs file is read-modify-write with no lock).
- **`econ bench` will under-report allocation from `m1-jobs` on**: it reads the calling thread's counter only,
  and the next children put sim work on other threads. `TickBudget`, `ScenarioMeasurement` and the stored
  baseline format are what those children will reopen; the budget and baseline are valid at 10,000 measured
  ticks only.
- **`.claude/rules/performance.md` and `.claude/rules/tests.md` still say "until `econ bench` exists"** and
  point at the old benchmark program. They are yours — this goal could not touch them, and they now describe a
  world that is gone.
- **`benchmarks/baselines.jsonl` is not in `quality/protected-paths.txt`**, so nothing but convention stops an
  agent re-recording a baseline to make a regression disappear. Worth a line there.
- **Two commits on this branch are red on CI** — the TDD red steps of T25 and T24 were committed and pushed,
  against the workflow's "never commit red". The head is green and it cannot be fixed in place; noted in case
  the history matters to you.

The rest (53 lines in all) are in progress.md under each task's *Follow-ups noticed*.
