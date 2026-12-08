# `econ bench` judges a slowdown on a busy PC: old and new code measured side by side

- **Goal:** `work/bench-ab/` - **Branch:** `goal/bench-ab`, head `b53331b`
- **Status: needs owner.** 22 of 22 tasks pass, the full gate and CI are green, and all seven *Done when*
  items are met. The third adversary round still found two real problems (below), and `finish-goal` step 4
  says a third round adds no tasks: they are listed here for you to decide.

## What was built

`econ bench <suite> --against <commit>` builds that commit in a throwaway worktree in Release, then measures
the two builds' scenarios alternately in separate processes - 12 pairs, the order inside each pair drawn from
a printed seed - and judges each scenario on the **median of the per-pair ratios** new/old with a
distribution-free confidence interval from the order statistics (961 per mille at 12 pairs). A scenario fails
when the interval sits wholly above the 5 % tolerance, or when any of the judged build's runs allocated a
byte; the judged build's own median, 99th percentile, maximum, hitches and bytes are reported with its budget
either way, and are not a route to exit 1 in this mode (your answer to Q3). Base builds are cached per commit
in the OS temp folder, about 750 KB each and 4.2 s cold. Without `--against` the stored baseline is still read
and shown, but a difference beyond the tolerance no longer fails the run - it says so in the report and in the
help - while a missing baseline still fails and `--record` is unchanged. Every report says which processors
the run was allowed to use. A mod's scenario is compared through exactly the same path as the engine's.

The numbers from this PC, with your game running, inside the agent job on processors 16-31:

- **Same commit, 88 of 88 comparisons pass** the verdict the mode now has (25 at `f605b65`, 63 the adversary
  ran at `3007602`). The one exit 1 among them came through the absolute maximum, which after T22 is reported
  and not failed on; its ratio interval was 0.9711..1.0000.
- **The deliberate 20 % slowdown fails 20 of 20**, lower bound 1.1808..1.1915, and the same pair swapped
  passes 20 of 20 at 0.82..0.85 - so the tolerance alone carries both halves of *Done when* item 2.
- A default `--against engine` run takes **16.5-26 s** against the 5-minute budget.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --against HEAD
dotnet run -c Release --project src/Economicon.Cli -- bench engine --against main~1 --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine          # the plain verb, baseline as information
dotnet run -c Release --project src/Economicon.Cli -- bench --help
```

The raw data behind every number is committed: `work/bench-ab/t1-spike/` (the spike), `t10/` and `t11/` (the
20-of-20 sets), `t12/` (Q1's answer, with a `README.md` naming every file), `t18/` and `t19/` (the
recomputations, `t19/recompute.py` reproducing `t19/recomputed.txt`), and `t15/`, `t16/`, `t22/` (reports from
the real verb, verbatim with their exit codes). The entry in progress.md for each task says what its files
hold.

## The final adversary verdict

**Round 3: FIX FIRST**, two findings, recorded in progress.md under *Adversary round 3*. Rounds 1 and 2 were
FIX FIRST too and produced T15-T18 and T19-T21 plus Q3; round 3 re-verified T19, T20, T21 and T22 and
**all four hold** - including reproducing your Q3 answer against the real Release `econ` (exit 0 with twelve
reported budget lines, while the plain verb of the same build exits 1 on the same budget) and killing nine
mutations of T22's code. It also recomputed T19's whole 25-run table from the committed raw data and every
figure reproduced. **I agree with both findings; nothing is disagreed with, in any round.**

1. **`JudgedRuns.WorstOf` is "the worst of the judged build's runs" in name only**
   (`src/Economicon.Cli/JudgedRuns.cs:64-79`). Nothing in the repo can tell three of its four numbers -
   maximum, 99th percentile, bytes - from "whatever the last run reported": mutating
   `long.Max(worst.MaximumNanoseconds, run.MaximumNanoseconds)` to `run.MaximumNanoseconds` leaves the full
   gate GREEN in 62.9s. The one test that reads them
   (`tests/Economicon.Quality.Tests/ComparedBuildsTests.cs:424`) uses a fixture whose script lines ascend over
   a pair count that is a multiple of three, so the last run is also the worst and the assertion cannot
   separate the two rules. These are the numbers T16 exists to report and the numbers T19's worst-of-12
   distribution - your step-3 evidence, and the evidence you answered Q3 on - is read from. Those
   measurements reproduce; the rule that produced them is pinned by nothing. **The fix is one reordered
   fixture script and a comment, with no assertion changed** (every printed number stays identical, only the
   worst run stops being the last); the adversary ran it and it passes on the real code and fails under the
   mutation.
2. **After T22 the goal's own records still state the verdict the code no longer has**, unannotated, in the
   entry you are sent to for *Done when* item 2: `work/bench-ab/progress.md:4064` quotes
   `Passes => WithinTheTolerance && WithinItsOwnBudget` as current (it is `&& AllocatedNothing` at
   `ScenarioComparison.cs:51`), `:4144-4151` still presents the budget half as a route to exit 1 of this mode,
   `:2107-2111`'s own earlier restatement now reads wrong, and `:1353` says the same of T7. No measurement is
   affected. The fix is the one-line "**Restated by T22**" annotation this file already uses, in four places.

Each is about half an hour of work and neither touches anything of yours. Say the word and the next session
does them as T23 and T24 with the usual red-green-review; or merge as it stands and they become follow-ups.

## Assumptions made (questions.md `A` entries) - reverse any of them

- **A1:** What proves a *Done when* item no test can reach (20-of-20, the 5-minute budget, the sibling repo's
  gate, CI)? -> Run the commands and record their output, the machine and what was running on it, in
  progress.md, as three earlier goals did.
- **A2:** Does `--against` still consult the stored baseline, and does a missing one still fail? -> No to both
  in that mode; the plain verb is unchanged. Corrected at T17 to be true of every child pass, not just the verb.
- **A3:** What does the driver take from a child run, and when is a child's exit code fatal? -> The numbers
  come from the child's `--json` and the verdict is the driver's; an exit 1 with a readable report is not
  fatal, a child that measured nothing is an engine error naming the build and the command line.
- **A4:** The statistic is a job packages do (perfolizer, MathNet) and a package is yours to approve - build
  or adopt? -> Build it here: 188 lines over two files, of which 91 are code, against the rule's 150-line
  mark, so no statistics package waits for you.
- **A5:** Where does the deliberately 20 %-slower build live? -> A throwaway branch off the goal branch, never
  merged, named with its commit in progress.md - not a switch in `src/`.
- **A6:** You were not playing while the spike measured, and a game cannot be reached from inside the agent
  job. What stands in for game load? -> Measure the PC as it was *and* a contended regime (eight cache-hungry
  threads on the agent's own processors), and read the game case off your own measurement in
  `scripts/agent-job.ps1`. It found the bimodal ±18 % step the whole method had to survive.
- **A7:** What stops a stuck pass, given that `Process.Kill(entireProcessTree: true)` took CI's macOS job down
  once? -> The tree kill on Windows, the child alone on Unix, both halves tested on every OS with no skip.
- **A8:** Closing CI needed three tolerances widened (a fixture run's start time matched to the second, 2 s to
  30 s for a pass that ends by itself, 4 s to 10 s for a stuck one). How wide? -> All three, with the
  measurements; none is a budget, a golden file or an expectation, and no test expects a different result.

## Decision records (progress.md, one line each)

- **T2** How to judge the paired ratios: the median of the per-pair ratios with the distribution-free interval
  from their order statistics (Burke's STAT COE derivation), over Mann-Whitney/TOST, Welch on log times and a
  bootstrap - the only candidate that assumes nothing about a distribution the spike measured to be bimodal.
- **T3** How the order inside a pair is drawn: alternate inside the pair from a seeded draw; a fixed order
  would hand the second build a free 0.35 %, and dropping the pairing breaks the method.
- **T4** How a pass of another build is started: through the `dotnet` muxer, not the apphost.
- **T4** The timeout is the caller's property with no default, and `Measure()` is synchronous; both streams
  are still read concurrently so a child cannot fill a pipe and hang.
- **T5** Where a base build is cached: the OS temp folder, one sub-folder per sha, only the build kept, the
  worktree named `building-<guid>` and removed as soon as the build is, and the race settled by a rename
  rather than a lock. 4.2 s cold, 0 s warm.
- **T6** How the command line reaches the comparison: `--against` refuses `--record` and `--baselines` at exit
  2 rather than guessing.
- **T7** Which of the judged build's runs is held to its own budget: every head run, each failure naming which
  run of how many broke what. (The owner's Q3 answer later made this a report, not a verdict, in `--against`.)
- **T8** How much the report says about the stored baseline: always, a line per time, not only when it fires.
- **T9** Where the processors a run may use are said: the report, not the baseline's machine identity, because
  `--against` reads no baseline at all.
- **T13** A scenario only one build has: report it, and close the hole that opens - a comparison that compared
  nothing exits 3, not 0.
- **T14** How the worktree's real path is found: resolve it and let the new test, not an assumption about git,
  carry the guarantee.
- **T16** Which head run's numbers a comparison reports: the worst over the runs, number by number, labelled
  as such - the only choice consistent with a verdict that reads every run.
- **T17** How an `--against` run stops reading this machine's stored baseline: every pass is given
  `--baselines` at a rooted path under `economicon-no-stored-baseline` in the temp folder, where nothing is.
- **T20** Where the pinned sentence's words live: a named `private const` in the test, with the report writing
  the literal beside the sibling sentence it already wrote that way.
- **T21** How a CI record names a run: by run id and conclusion, with every non-green run and its cause in the
  table, because line numbers and counts both rot.
- **T22** How a comparison carries a reading it reports but does not fail on: derive it where it is printed
  rather than store a second verdict-shaped flag.

## Owner-controlled files changed under the goal's grant

**None.** The goal granted `src/**/PublicAPI.*.txt` and no public API was declared, so that grant went unused.
The diff from `merge-base HEAD origin/main` touches nothing under `quality/`, `scripts/`, `.github/`,
`.claude/` or `docs/agents/`, no `.verified.*` file and no goal statement. The only file outside
`work/bench-ab/`, `src/` and `tests/` is **`work/m1-measurement/questions.md`**, which gains a dated answer
section under its Q1 (*Done when* item 5) and leaves your own `**Answer:**` line empty.

Two things you did yourself, for the record: the four `tests|removed:` lines you approved in Q1 are on `main`
as `7c3c631`, merged into this branch (Q2), and your Q3 answer is `e79b813`, one line in
`work/bench-ab/questions.md`.

## Q1 answered with the new method (*Done when* item 5)

**The 15 % in `work/m1-measurement/questions.md` Q1 is load, and the stored 99th percentile is obsolete
anyway.** `--against eba39b2` (the commit that recorded `engine:diag-load`'s baseline) from this goal's head,
10 times while *GT: New Horizons* ran: 9 of 10 exited 1 on the head build being **5.6-6.2 % slower** in the
median, with the whole interval above the 5 % tolerance in nine. A hand-driven set of 12 interleaved pairs
carries the tail Q1 asks about. T12 also pinned the cause on a **runtime setting**, not the code, by
experiment - the two builds' `runtimeconfig.json` files are committed with the data - and found that the
stored baseline is already unreachable inside the agent job, which is a third reason it says nothing.

## Questions still parked

**None.** Q1, Q2 and Q3 are all answered, and every other open question in this goal was logged as an
assumption (A1-A8 above) rather than parked.

## Follow-ups (not tasks; nothing in *Done when* needs them)

The full list is in progress.md under each task's *Follow-ups noticed*. The ones worth your attention:

- **No `--pairs <n>` and no `--seed <n>` on the command line**, and `RanFirst` is in no report, so a reader
  cannot reproduce one pair's order or ask for more pairs.
- **`engine:diag-load`'s 2 ms maximum is now gated only by the plain verb**, which this goal's own data shows
  breaking about once in 300 passes on this PC under game load (one pass at 3,163,200 ns). The next agent to
  run `econ bench engine` while you play may see a red run that is load, not code.
- **Two naming traps in the shipped `--json`:** `withinItsOwnBudget` reads the time budgets only and now fails
  nothing, and `worstMaximumNanoseconds` and its siblings do not say which run the worst number came from.
  Renaming either is reader-visible, so both were deferred.
- **`docs/design/2026-12-04-engine-design.md:371` and `:434` describe behaviour that no longer exists** (the
  stored baseline failing a run). The design doc is yours; this goal did not touch it.
- **The mod-bench test can flake on a shared runner**: 2.3 s against the nested fast gate's 1 s per-test rule
  took `check (windows-latest)` down once at `05b4ffa`. `ScratchFolderTests`' 200 ms-against-1 s window is
  tight for the same reason.
- **A renamed scenario reads as two scenarios, not one rename**, so a slowdown inside it is reported as a
  base-only and a head-only entry rather than compared.
- **A scenario only the judged build has reports none of its own numbers**, and nothing reports the *spread*
  of the judged build's runs.
- **The base-build cache is keyed on the commit alone** (11 MB over the goal's own runs, ~750 KB a commit) and
  its ordinary IO failures escape as a stack trace rather than exit 3; a build abandoned by a killed process
  can leave its `building-<guid>` worktree registered.
- **`LeastPairs = 6` is hand-computed** and its doc claims it moves with `ConfidencePercent`, which it does
  not.
- **CI was red for 40 runs before T14 and no task looked.** Fixed, but nothing makes a task look.

## The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/bench-ab` at `b53331b`: `build 1.9s`,
`tests (all) 57.4s`, `guard scan 1.4s`, **GREEN in 60.8s**. CI at the head: run **47954100705**, success on
all four jobs (`native-aot`, `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`).
`tradegame-game`'s full gate was green against this worktree with no file in that repo changed at T14, and
nothing since then touches what that repo imports (`quality/Economicon.props`) or references
(`src/Economicon.Core`).
