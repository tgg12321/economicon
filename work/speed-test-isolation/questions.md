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
**Answer:**

**Question:** The guard scan fails with `work/speed-test-isolation/goal.md : owner-controlled file changed`.
`Test-OwnGoalStatement` (`scripts/check.ps1`) allows a goal branch to hold the owner's goal.md only when the
branch's commits hold exactly one version of it. This branch holds two: `42176fd1` added it and `087dfd37`
revised it ("docs: say what the owner approved and leave the baselines to them"). Both are already on
`origin/goal/speed-test-isolation`. Nothing in this session touched goal.md; the commit this session made
(`8765b009`) holds plan.json, progress.md, questions.md and status.md only.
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
**What is blocked:** nothing of the work itself. Tasks T1 to T7 can all be built and committed; every session
ends with the guard red on this one line until this is answered, so no session can report green and
`finish-goal` cannot hand over a green branch.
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
