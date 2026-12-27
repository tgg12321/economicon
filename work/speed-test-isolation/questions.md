# Questions for the owner

## Q1 (planning, 2026-12-26): May the check accept that your goal was written in two steps?
**Decision:** Should the check accept the goal statement as it stands, or should its two versions become one?
**Why it matters:** Until this is settled every session of this goal ends with the check red, whatever the
session built, and nothing can be handed to you as finished.
**Choices:**
- **Put the goal statement on the main line** (recommended): you place the approved text there and the branch
  takes that copy; the check then keeps watching the statement for later changes.
- **Let the check accept this one file**: one line added to the list of things you have approved; the check
  then stops watching the statement for the rest of the goal.
- **Make the two steps one**: the branch's history would have to be rewritten and overwritten, which agents
  are not allowed to do.
**Recommendation:** The first keeps the check watching the goal statement, so nothing can change it unnoticed
later; the second switches that watch off for the whole goal.
**Answer:** The first (owner, 2026-12-26): the statement is on `main` as `4717ec27`, and this branch has merged it.

**Question:** The guard scan fails with `work/speed-test-isolation/goal.md : owner-controlled file changed`.
`Test-OwnGoalStatement` (`scripts/check.ps1`) allows a goal branch to hold the owner's goal.md only when the
branch's commits hold exactly one version of it. This branch holds two: `42176fd1` added it and `087dfd37`
revised it ("docs: say what the owner approved and leave the baselines to them"). Both are already on
`origin/goal/speed-test-isolation`, and no session since has touched the file. Checked again on 2026-12-26
after T7: the scan base is `fecb642e`, `main` holds no copy of the file there, and the branch's commits hold
two blobs of it (`7f876f2a`, `c73b4126`), so the function still sees two versions and will until one of the
answers below is taken.
**Options:**
- The function returns true when `main` already holds the file at the scan base and the branch's copy is
  identical to it: the file is then not in the changed set at all, and the guard goes on watching it for any
  later difference. This is the state the function's own comment describes ("the owner amends a goal on main;
  the branch takes that copy by merging"). It needs a commit of the current goal.md onto `main`, which is the
  owner's, after which an agent merges `main` into this branch.
- `quality/approved-exceptions.txt` with the line `work/speed-test-isolation/goal.md|changed` silences this
  one file and key. The list is the guard's own, so only the owner writes it; it would also stop the guard
  noticing a real edit to this goal statement for the rest of the goal.
- Squashing `42176fd1` and `087dfd37` into one commit would leave one version, but both are pushed, so it
  needs a force push: blocked outright by the workflow.
**What is blocked:** nothing of the work itself. Tasks T1 to T7 are all built, committed and pushed, each
with its own tests green; every session ends with the guard red on this one line until this is answered, so no
session can report green and `finish-goal` cannot hand over a green branch. Only T8 is left, and it waits for
a quiet PC rather than for this.
**To change it later:** either answer is one commit and costs nothing to reverse.

## A2 (T3, 2026-12-26): Owner review: a speed comparison measures both builds whole, not test by test

**Question:** Should `econ bench --against <commit>` measure each scenario in a process of its own, as a plain
suite run now does, and how is that reconciled with a base build of a commit from before this change?

**Options:**
- *Both builds measure the suite as one pass, asked for in the environment* (chosen). `BenchPass` starts every
  pass with `ECONOMICON_BENCH_IN_ONE_PROCESS=1`, which an econ built before this change never reads and so
  never refuses, and which an econ that has this change honours by measuring every scenario in the process it
  was started in. Both sides of a comparison are then measured the same way whichever commit the base build is
  of. Evidence: `BenchPass.Pass` starts `dotnet <econ.dll> bench <suite> --json --baselines <none>`, which for
  this build resolves a launch (`EconLaunch.OfThisBuild`) and would have started one child per scenario, while
  a base build of an older commit has no such code. `benchmarks/README.md` records differences of 10 to 15 %
  between ways of measuring, so a pass of one shape against a pass of the other would carry that difference
  into every ratio the comparison judges.
- *An option of the verb instead of a variable.* An econ built before this change refuses an option it does
  not know (`BenchOptions.Of` answers none, the verb prints its usage and exits 2), so `--against` would stop
  working against every commit in the repository's history before this one. Rejected: that is most of what a
  comparison is for.
- *One pass per scenario on both builds, using `--only`.* Every econ that has ever had `--only` understands it,
  and a run of one scenario measures in the process it was started in, so both sides would be isolated and
  nothing would break. It is the better measurement, and it is what this assumption gives up: it needs
  `BenchComparison` reworked from one pass per build per pair into one per scenario, and it adds a cold start
  per scenario per build per pair - about 72 s to a comparison of the engine suite's 40 scenarios over three
  pairs, roughly doubling one.

**Chosen:** the first. A comparison is a ratio between two builds, not an absolute number read against a
baseline, so what it needs is that both builds are measured alike; isolation is what makes an absolute number
mean the same alone as in its suite, which is what the baselines and budgets are read against. The variable
keeps every existing comparison working and every existing comparison test green.

**To change it later:** the third option is the way to bring isolation to a comparison, and it is a rework of
`BenchComparison`'s pairing loop plus the run time above. Nothing recorded or stored changes with it: a
comparison reads no stored baseline and records none.

## A3 (T4, 2026-12-26): Owner review: a row measured alone keeps its meaning, a crowded one is marked

**Question:** How does a stored baseline say which way the run that recorded it measured the scenario, now
that a suite run measures each scenario in a process of its own while some runs still measure the whole suite
in one process?

**Options:**
- *The plain identity for a pass measured in a process of its own, a mark for a pass that shared it* (chosen).
  A row recorded by a run that measured the scenario alone is stored under the scenario and the machine, as
  every one of the 82 committed rows is; a run that measured the whole suite in one process stores and looks
  its rows up under `measured under beside the rest of its suite` (`BenchCommand.ShapeOf`, appended to
  whatever shape the scenario itself declares). The committed rows therefore stay the rows a suite run is read
  against, and no row is rewritten by this task.
- *Mark every row with the way it was measured, the plain identity meaning nothing.* Reads more evenly: no row
  is privileged and nothing is implied by an absent mark. Rejected: every committed row would stop being found
  by the run that is meant to read it, so all 82 would have to be re-recorded on the owner's PC - which only
  the owner may do - before `econ bench` judged anything again, and this goal is not allowed to re-record one.
- *Mark the crowded rows and move the committed rows under the mark they were measured with.* Honest about
  history, and the next suite run would then find no baseline for anything. Rejected for the same reason: it
  is a re-recording of every row by another name.

**Chosen:** the first. It is the only one of the three that leaves the committed rows meaning what they say
and keeps the verb judging something on the day this lands. An absent mark reads as "measured on its own",
which is what a suite run now does and what a run of one scenario always did; the mark names the exception.
Each scenario of a report says which of the two it was, whatever it is read against: `measured in a process of
its own` or `measured in one process with the rest of its suite` in the text report, `measuredIn` in `--json`.

**Amended (T11, 2026-12-27): what the mark means.** As first written this answer said the shared-process runs
were "the ones nothing is judged on: a build that cannot start a child of itself, scenarios handed in by code
(a mod's, until the mod loader exists) and a comparison of two builds". The second of those is judged on: the
stand-in mod's three rows and the acceptance's eight engine rows are read by a run that hands its scenarios in
by code, and seven of the eight *fail* a run when they are not found. Marking such a run put every one of
those rows out of reach (round 1, finding 2). The mark now says one thing only: **this pass was asked to
measure the whole suite in one process** (`ECONOMICON_BENCH_IN_ONE_PROCESS`, `BenchCommand.BesideTheRestOf`).
A pass that shares one process because the engine could never have isolated its scenarios - handed in by code,
or a build with no assembly beside it to start a child from - was asked for nothing and keeps the plain
identity, which is what every committed row is stored under. Each row of a report still says which process it
was measured in, because that is a fact about the pass; only the identity it is stored and looked up under
turns on the ask.

**To change it later:** moving to a mark on every row is a re-recording of every row on the owner's PC, which
is his to approve; the code change is one line in `BenchCommand.ShapeOf`. Reading the mark is already in the
baseline file's identity, so nothing about the file's format would change.

## Q4 (T8, 2026-12-26): Shall the stored speed numbers be measured again after this?

**Decision:** Most stored speed numbers are out of date. Shall they be measured again once this work is merged?
**Why it matters:** The stored numbers are what a run is compared against to see whether the engine got slower. Over half now sit a tenth or more away from what the engine does today, nearly all of them because it got faster.
**Choices:**
- **Measure them all again on a quiet PC** (recommended): one fresh set to compare against, so nothing is held against a months-old engine. Half an hour of a quiet machine.
- **Leave them as they are**: nothing to do now, but runs keep reporting differences that are months old, which hides a real slowdown among them.
- **Measure again only the two that read slower**: least time, but the set then mixes fresh numbers with old ones.

**Recommendation:** This work does not need it and changed no number: the gap is engine work done since. A fresh set costs one quiet half hour and would make the next real slowdown stand out instead of sitting among thirty stale differences.
**Question:** Which stored baselines, if any, should be recorded again now that a suite run measures every scenario in a child of its own?
**Context:** No baseline was recorded again in this goal, and none was read or written outside a scratch folder. The identity a child-measured row is stored under is unchanged (A3), so every committed row is still the row a suite run is judged against: a quiet whole-suite run on 2026-12-26 passed 52 of 53 scenarios against them, and the four failures of a second run were budget and added-cost limits, not baseline differences. The rows below are from the quiet child-per-scenario run of `engine` on this PC (`econ.exe`, processors 16-31, BelowNormal), measured as `benchmarks/README.md` says the stored rows were.
| scenario | stored median | this run | share of the stored one |
|---|---|---|---|
| `engine:content-load` | 350,283.1 us | 176,625.4 us | 0.50 |
| `engine:defs-lookup` | 1,304.8 us | 682.2 us | 0.52 |
| `engine:publish-load` | 1,035.1 us | 633.1 us | 0.61 |
| `engine:content-fingerprint` | 57,890.6 us | 37,917.6 us | 0.65 |
| `engine:save-load` | 110,232.2 us | 73,626.7 us | 0.67 |
| `engine:core-load-invariants` | 2,395.0 us | 1,616.1 us | 0.67 |
| `engine:core-load` | 2,056.9 us | 1,448.6 us | 0.70 |
| `engine:core-load-in-session` | 2,011.2 us | 1,445.0 us | 0.72 |
| `engine:core-load-run-report` | 2,024.6 us | 1,465.5 us | 0.72 |
| `engine:command-load` | 2,258.5 us | 1,639.0 us | 0.73 |
| `engine:autosave-load` | 2,135.3 us | 1,559.6 us | 0.73 |
| `engine:core-load-8-worlds-no-diagnostics` | 18,941.9 us | 13,839.1 us | 0.73 |
| `engine:sweep-load-solo` | 112,086.7 us | 82,021.3 us | 0.73 |
| `engine:core-load-debug-run` | 1,982.6 us | 1,458.4 us | 0.74 |
| `engine:peers-load` | 8,790.9 us | 6,497.3 us | 0.74 |
| `engine:core-load-4-worlds` | 8,774.7 us | 6,488.1 us | 0.74 |
| `engine:core-load-8-worlds-capture-off` | 19,236.0 us | 14,262.0 us | 0.74 |
| `engine:watch-load` | 1,903.6 us | 1,443.0 us | 0.76 |
| `engine:core-load-invariants-off` | 1,970.4 us | 1,499.5 us | 0.76 |
| `engine:watch-load-no-watch` | 1,892.6 us | 1,445.5 us | 0.76 |
| `engine:core-load-8-worlds-capture-on` | 19,348.1 us | 14,986.6 us | 0.77 |
| `engine:core-load-8-worlds-from-content` | 17,373.1 us | 13,699.3 us | 0.79 |
| `engine:snapshot-diff` | 267,225.8 us | 210,954.4 us | 0.79 |
| `engine:reload-under-load` | 1,870.4 us | 1,476.9 us | 0.79 |
| `engine:sweep-load` | 113,113.7 us | 89,518.8 us | 0.79 |
| `engine:pack-order` | 17,106.3 us | 13,580.9 us | 0.79 |
| `engine:content-read` | 212,250.5 us | 176,741.5 us | 0.83 |
| `engine:hash-load` | 1,675.7 us | 1,416.4 us | 0.85 |
| `engine:patched-content-load` | 274,377.4 us | 240,302.5 us | 0.88 |
| `engine:field-image` | 58,092.2 us | 50,940.4 us | 0.88 |
| `engine:screen-open-under-load` | 668.8 us | 748.4 us | 1.12 |
| `engine:schedule-load` | 11.5 us | 13.6 us | 1.18 |

32 of 53 rows are more than a tenth away from the row stored for them.

Thirty of them read faster than their stored row, two slower. `engine:content-load` at 0.50 and
`engine:defs-lookup` at 0.52 are the content-loading work merged to `main` in December; the core-load family
at 0.70 to 0.79 is of a piece with it. `engine:schedule-load` (13.6 us against 11.5 us) and
`engine:screen-open-under-load` (748 us against 669 us) are the two that read slower; both are far inside
their budgets, and `benchmarks/README.md` already records schedule-load as a possible small change.
**Options:**
- Record every row again once, on a quiet PC, after this merges: one `--record` pass of each scenario, which
  only you may approve. The set then describes today's engine, measured the way a suite run measures.
- Leave them: nothing breaks, because a baseline difference is information and never fails a run; but a real
  slowdown has to be spotted among thirty stale differences.
- Record again only `engine:schedule-load` and `engine:screen-open-under-load`: cheapest, but the set keeps
  mixing engines.

**The four suites the first list left out (T12, measured by the orchestrator on 2026-12-26):** `engine-render`, `idle`,
`presentation` and `presentation-acceptance`, one quiet run each, a child per scenario. 30 rows were compared with their
stored row: 15 medians are more than a tenth away, 14 of them faster and one slower, `presentation:widgets-load` (911.1 us
against 788.0 us, 16 %, far inside its budget). Every row below has a median or a 99th percentile more than a tenth away.

| scenario | stored median | this run | share | stored 99th | this run | share | result |
|---|---|---|---|---|---|---|---|
| `engine-render:sprites-load` | 3,745.8 us | 2,095.0 us | 0.56 | 4,887.6 us | 2,180.4 us | 0.45 | passed |
| `engine-render:art-load` | 4,541.3 us | 2,262.4 us | 0.50 | 6,065.1 us | 2,657.9 us | 0.44 | passed |
| `presentation:input-frame` | 4.4 us | 2.8 us | 0.64 | 7.8 us | 4.4 us | 0.56 | passed |
| `presentation:mesh-load` | 981.0 us | 986.8 us | 1.01 | 2,351.0 us | 1,131.3 us | 0.48 | passed |
| `presentation:mesh-upload` | 946.2 us | 942.5 us | 1.00 | 2,076.0 us | 978.2 us | 0.47 | passed |
| `presentation:text-load` | 1,455.2 us | 1,031.5 us | 0.71 | 2,929.9 us | 1,073.5 us | 0.37 | passed |
| `presentation:text-load-refill` | 1,788.9 us | 780.7 us | 0.44 | 2,814.5 us | 997.5 us | 0.35 | passed |
| `presentation:host-10` | 61.3 us | 25.8 us | 0.42 | 387.9 us | 68.5 us | 0.18 | passed |
| `presentation:host-20` | 60.9 us | 27.0 us | 0.44 | 353.8 us | 97.0 us | 0.27 | passed |
| `presentation:host-40` | 61.3 us | 26.9 us | 0.44 | 355.2 us | 97.7 us | 0.28 | passed |
| `presentation:host-paused` | 61.3 us | 26.0 us | 0.42 | 359.0 us | 97.6 us | 0.27 | passed |
| `presentation:layout-load` | 21.8 us | 23.8 us | 1.09 | 41.3 us | 30.9 us | 0.75 | passed |
| `presentation:drawn-table-load` | 174.1 us | 137.5 us | 0.79 | 277.6 us | 235.1 us | 0.85 | passed |
| `presentation:theme-switch` | 187.3 us | 185.8 us | 0.99 | 382.2 us | 268.9 us | 0.70 | passed |
| `presentation:widgets-load` | 788.0 us | 911.1 us | 1.16 | 843.1 us | 978.7 us | 1.16 | passed |
| `presentation-acceptance:heaviest-world` | 46.1 us | 34.1 us | 0.74 | 317.8 us | 77.6 us | 0.24 | passed |
| `presentation-acceptance:sprites-load` | 3,040.4 us | 2,159.0 us | 0.71 | 4,595.0 us | 3,020.2 us | 0.66 | passed |
| `presentation-acceptance:art-load` | 3,139.4 us | 2,187.2 us | 0.70 | 4,823.0 us | 3,024.3 us | 0.63 | passed |
| `presentation-acceptance:mesh-load` | 1,003.2 us | 993.4 us | 0.99 | 2,652.2 us | 999.7 us | 0.38 | passed |
| `presentation-acceptance:mesh-upload` | 968.6 us | 958.5 us | 0.99 | 2,981.3 us | 978.1 us | 0.33 | passed |
| `presentation-acceptance:text-load` | 1,068.5 us | 1,022.9 us | 0.96 | 2,459.2 us | 1,707.2 us | 0.69 | passed |
| `presentation-acceptance:text-load-refill` | 722.7 us | 773.2 us | 1.07 | 2,013.5 us | 1,295.6 us | 0.64 | passed |
| `presentation-acceptance:frame-load` | 4,312.9 us | 3,665.4 us | 0.85 | 5,273.0 us | 4,522.6 us | 0.86 | passed |

Not read: `presentation:heaviest-world` and `presentation:frame-load` have no row stored on this machine, so there is
nothing to compare. The rows a mod's own suite recorded (`testmod:*` and `presentation-acceptance:testmod-floor-frame`)
are measured by a caller that hands the scenario in by code, and no `econ bench <suite>` run measures them.

**Answer:** Measure them all again on the owner's quiet PC once this is merged (owner, 2026-12-26). It is done after
the merge, as a change of its own, not in this goal.
