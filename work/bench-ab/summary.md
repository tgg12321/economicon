# `econ bench` judges a slowdown on a busy PC: old and new code measured side by side

## For the owner

**What changed for you:**
- Speed checks now compare old and new code side by side, even while you play
- Unchanged code was never flagged; a deliberate 20% slowdown was always caught
- Older stored speed numbers are shown for reference and no longer fail a run

**Before you merge:**
- Nothing; already merged.

- **Goal:** `work/bench-ab/` - **Branch:** `goal/bench-ab`, head `58a3c8f` - **PR:** #7
- **Status: ready for you to merge.** 24 of 24 tasks pass, the full gate and CI are green at the head, all
  seven *Done when* items are met, no question is parked, and nothing in any of the four adversary rounds is
  disagreed with. The fourth round says **SHIP**; its one finding was that this summary still described the
  goal as it stood five commits back, which this rewrite is.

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

- **Same commit: 108 of 108 comparisons pass** the verdict the mode now has - 25 at `f605b65` (T19), 63 the
  first adversary ran at `3007602`, and **20 of 20 at the head**, re-measured by the fourth adversary under
  the post-T22 verdict with Steam, `javaw`, Scapewatch and Chrome resident. At the head the ratio's lower
  bound ran 0.9942 to 1.0019 against the 1.05 tolerance. The one exit 1 in all of them, at `3007602`, came
  through the absolute maximum, which after T22 is reported and not failed on; its ratio interval was
  0.9711..1.0000.
- **The deliberate 20 % slowdown fails every time**: 20 of 20 at T11 (lower bound 1.1808..1.1915) and 6 of 6
  again at the head (1.1836..1.1942); the same pair swapped passes 20 of 20 at 0.82..0.85. The tolerance alone
  carries both halves of *Done when* item 2.
- **Your Q3 answer working on real data, not through a test:** one of the head's 20 runs held a head pass over
  the 2 ms maximum and still **exited 0**, carrying
  `brokenBudgets: ["head run 5 of 12: the maximum of 4872500 ns is over its budget of 2000000 ns."]`.
- A default `--against engine` run takes **16.3-26 s** against goal.md's 5-minute budget.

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

**Round 4: SHIP**, recorded in progress.md under *Adversary round 4*. Four rounds ran: 1 (7 findings, which
became T15-T18), 2 (3 findings, which became T19-T21 and parked Q3 for you), 3 (2 findings, which you told a
session to do as T23 and T24 after `finish-goal`'s third-round rule had declined to make them tasks), and 4,
whose brief was to prove T23 and T24 with its own mutations and to attack what the earlier rounds had not.
**I agree with every finding of every round; nothing is disagreed with.**

- **Round 3's two findings are closed, verified by round 4's own mutations and not by their records.** For
  T23, mutating each of `JudgedRuns.WorstOf`'s four folds to the last run's value in turn - the 99th
  percentile, the maximum, the hitches, the bytes - now turns
  `TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson` red in all four cases, where
  three of the four survived before. For T24, twelve quotations of the old verdict in progress.md split into
  seven annotated in place and five historical by construction, and every annotation's claim about the code
  holds at the head.
- **Nine mutations in code no earlier round had touched were all killed**, including the tolerance boundary
  (`>` to `>=` fails two tests named "exactly at the tolerance"), the confidence interval's bounds swapped,
  "every head run" in `JudgedRuns`, and `DefaultPairs` 12 to 6, which fails a test named for goal.md's "at
  least ten pairs". The one survivor is a provably equivalent mutant.
- **The command's boundaries behave as design section 9 says** on everything tried: an empty `--against`, a
  tree-ish instead of a commit, an abbreviated sha, a commit with no CLI project (exit 3 carrying MSBuild's
  own error), a commit whose econ has no `bench` verb at all (exit 3 naming the build, the pair, the child
  command line and the child's words), a run from a subdirectory, and every usage error at exit 2.
- Round 4 also re-derived *Done when* item 7's `tradegame-game` clause rather than re-running it: that repo
  imports only `quality/Economicon.props` and references only `src/Economicon.Core`, and this goal's diff
  touches nothing outside `work/`, `src/Economicon.Cli/` and `tests/`, so neither can have moved since T14 ran
  that gate green.

### The one finding of round 4

**This summary was stale.** It said `head b53331b`, "22 of 22 tasks", status *needs owner*, and presented
round 3's two findings as open work offering to do them as T23 and T24 - all true when it was written and none
of it true at the head. Fixed by this rewrite; no code was involved and no *Done when* item was affected.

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
  run of how many broke what. (Your Q3 answer later made this a report, not a verdict, in `--against`.)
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
- **T23** How the worst-of rule is pinned without changing an assertion: reorder the fixture's head script so
  the lowest run is last, which makes "the worst run" and "the last run" different numbers for all four
  readings at once. The ratio multiset and every printed number stay identical.
- **T24** Where a superseded verdict is annotated: in place, wherever a reader meets it, keeping the
  historical-by-construction occurrences (mutations, before-and-after tables, a dated review) untouched.

## Owner-controlled files changed under the goal's grant

**None.** The goal granted `src/**/PublicAPI.*.txt` and no public API was declared, so that grant went unused.
`git diff origin/main..HEAD --name-only -- quality/ .github/ scripts/ .claude/ docs/agents/ '*.verified.*'
'*PublicAPI*'` is empty, checked again by round 4. The only file outside `work/bench-ab/`, `src/` and `tests/`
is **`work/m1-measurement/questions.md`**, which gains a dated answer section under its Q1 (*Done when* item
5) and leaves your own `**Answer:**` line empty.

Two things you did yourself, for the record: the four `tests|removed:` lines you approved in Q1 are on `main`
as `7c3c631`, merged into this branch (Q2) and now in this branch's merge base, so they are not in the diff;
and your Q3 answer is `e79b813`, one line in `work/bench-ab/questions.md`.

## Q1 answered with the new method (*Done when* item 5)

**The 15 % in `work/m1-measurement/questions.md` Q1 is load, and the stored 99th percentile is obsolete
anyway.** `--against eba39b2` (the commit that recorded `engine:diag-load`'s baseline) from this goal's head,
10 times while *GT: New Horizons* ran: 9 of 10 exited 1 on the head build being **5.6-6.2 % slower** in the
median, with the whole interval above the 5 % tolerance in nine. A hand-driven set of 12 interleaved pairs
carries the tail Q1 asks about. T12 also pinned the cause on a **runtime setting**, not the code, by
experiment - the two builds' `runtimeconfig.json` files are committed with the data - and found that the
stored baseline is already unreachable inside the agent job, which is a third reason it says nothing. Round 4
reproduced the effect independently against an older commit: ratio 1.053, interval 1.051..1.059.

## Questions still parked

**None.** Q1, Q2 and Q3 are all answered, and every other open question in this goal was logged as an
assumption (A1-A8 above) rather than parked.

## Follow-ups (not tasks; nothing in *Done when* needs them)

The full list is in progress.md under each task's *Follow-ups noticed* and under *Adversary round 4*. The ones
worth your attention:

- **`engine:diag-load`'s 2 ms maximum is now gated only by the plain verb, and this PC breaks it harder than
  any record said.** Round 4's clean 20 runs (240 head passes) held one pass at **4,872,500 ns, 2.44x the
  budget**, where the worst T19 ever saw was 1,068,500 ns. `--against` reports and does not fail on it, as you
  decided in Q3, but the next agent to run plain `econ bench engine` while you play may see a red run that is
  load, not code.
- **A throwaway branch carrying the deliberate 20 % slowdown is on the public remote:**
  `refs/heads/spike/t1-slow` at `5257907`, named in progress.md and not an ancestor of `main`, so nothing
  merges it. `git push origin --delete spike/t1-slow` after you merge. (T11's equivalent branch was kept
  local.)
- **A nested worktree is registered inside this goal's worktree:** `economicon--bench-ab/tmp/t11-slow`
  (T11's measurement worktree, under the git-ignored `tmp/`). It is in no diff, but
  `pwsh scripts/worktree.ps1 remove bench-ab` may balk until that inner one is removed first.
- **No `--pairs <n>` and no `--seed <n>` on the command line**, and `RanFirst` is in no report, so a reader
  cannot reproduce one pair's order or ask for more pairs. Round 4 sketched both: two fields on `BenchOptions`
  and two on `ComparisonReport`, with the data already carried.
- **Two naming traps in the shipped `--json`:** `withinItsOwnBudget` reads the time budgets only and now fails
  nothing, and `worstMaximumNanoseconds` and its siblings do not say which run the worst number came from.
  Renaming either is reader-visible, so both were deferred.
- **`docs/design/2026-12-04-engine-design.md:371` and `:434` describe behaviour that no longer exists** (the
  stored baseline failing a run). The design doc is yours; this goal did not touch it.
- **The mod-bench test can flake on a shared runner**: 2.3 s against the nested fast gate's 1 s per-test rule
  took `check (windows-latest)` down once at `05b4ffa`. `ScratchFolderTests`' 200 ms-against-1 s window is
  tight for the same reason.
- **A measurement with the real `econ` must use a binary nothing else can rebuild under it.** Round 4's first
  20-run set was contaminated because `dotnet test tests/Economicon.Cli.Tests -c Release` rebuilt the very
  `econ.dll` a background loop was measuring; it caught the leak from `"pairs": 6` in the JSON and redid the
  set. Nothing in the repo warns a session about this.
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
- **Nothing stops progress.md drifting from the code again** when a verdict moves; a guard-scan rule that
  checked every `ScenarioComparison.Passes` quotation under `work/` against the source would, and is yours.

## The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/bench-ab` at `58a3c8f`: `build 1.9s`,
`tests (all) 58.7s`, `guard scan 1.5s`, **GREEN in 62.2s**. The fourth adversary's own run in its own worktree
at the same commit: **GREEN in 63.5s**, and green again after every mutation was reverted. CI at the head:
runs **47966476295** (push) and **47966485045** (pull_request), success on all four jobs (`native-aot`,
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`). `tradegame-game`'s full gate was
green against this worktree with no file in that repo changed at T14, and nothing since then touches what that
repo imports (`quality/Economicon.props`) or references (`src/Economicon.Core`) - re-derived by round 4 from
the diff.
