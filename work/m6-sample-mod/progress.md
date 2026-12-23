# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `m6-mod-loader` and `m6-mod-sdk` are on `main`. `m6-code-fingerprint` is reviewed and is
merging now; this branch already holds it (bc04944b). Count all three dependencies as met. Read the three
`summary.md` files first. The *Screen* item waits on `m5-layout-files` and `m5-sample-screen`: plan it as the last
task, blocked with "waits on `<goal>` reaching main".

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**The plan is fixed once written.** After planning, change only `passes` and `blocked_by` of a task, never its title
or acceptance. A task too large for one session stays open with a progress entry saying what is left.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. Only a run
started by hand, or one on `main`, has the Mac. If a task needs such a run, push, say in `questions.md` exactly
which run, set `blocked_by` and go on with other tasks. The orchestrator starts it.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Lanes beside this one:** `m5-charts`, `m5-data-binding`, `m5-keyboard-text-entry` and `m5-themes-text` own the
interface; `m4-frame-bench` owns the presentation bench. Before `check.ps1 -Full`, look for another one running and
wait. If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## 2026-12-23: planned 9 tasks

Nine and not six to eight, because the goal's *Done when* spreads one item over four separate proofs and fixes
two tasks in place:

- Item 5 (one state hash at four thread counts, on three systems, replayed, a save that loads, two peers equal)
  is five proofs over two kinds of work: a scenario with local checks (T5) and a CI run on three machines plus
  the in-process peers (T6). One task would run past a session.
- goal.md's *Decisions already made* makes the screen "its own last task"; it waits on `m5-layout-files` and
  `m5-sample-screen`, neither of which has started (goal.md only, no plan), so T9 is planned blocked.
- Item 8 (the guide) is split where the approach asks it to be: its opening steps are T1's failing test, which
  is what drives the mod's layout, and the whole arc is only runnable once T4 and T5 exist (T8).

**Risk first (step 6).** *Risks and unknowns* names the first real use of the package and the loader together.
T1 is that use, and it is the one task carrying a decision record: how a committed project outside the solution
is built from the packed SDK feed and where the tests and CI read its laid-out `pack/` from. The repository
already holds the pieces to compare (`PackedFeed`, `FixtureProject` and `BaseBuildCache` in
`tests/Economicon.Quality.Tests`, and `ModOutsideTheRepositoryTests` building 13 mod projects from a local feed
in a temp folder) against a build step committed in CI; T1 chooses between them with its own measurements.

**What each task may touch beyond `src/`, `samples/` and `tests/`.** T6 changes `.github/workflows/ci.yml` and
adds a CI script beside `.github/sample-fingerprints.ps1`; T1 and T8 write `docs/modding/code-mods.md`, which is
new. T8 may add the smallest public engine member the guide proves is missing, which changes a declared
`PublicAPI.*.txt` file. Each is the agent's own change with a one-line reason here, not a question (workflow
doc, *Settings and test changes are yours, with a reason*). No task needs a process file.

**Not in the solution.** `samples/SampleCodeMod` is deliberately outside `Economicon.slnx` and its filters -
that is outcome 1 - so the usual "a new project also goes in the solution filters" note does not apply to it.
