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
