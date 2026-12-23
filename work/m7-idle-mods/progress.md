# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `m7-idle-rules`, `m6-mod-loader`, `m6-mod-sdk` and `m6-code-fingerprint` are on `main`. Read
their `summary.md` files first. The screen parts (restyling a screen, the code mod's screen, driving widgets by ID)
wait on `m7-idle-game`, `m5-themes-text` and `m5-data-binding`: plan them last, blocked with "waits on `<goal>`
reaching main". Everything headless is workable now.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**The plan is fixed once written.** After planning, change only `passes` and `blocked_by` of a task, never its title
or acceptance. A task added later goes at the end of the list. A task too large for one session stays open with a
progress entry saying what is left.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. Only a run
started by hand, or one on `main`, has the Mac. If a task needs such a run, push, say in `questions.md` exactly
which run, set `blocked_by` and go on with other tasks. The orchestrator starts it.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Lanes beside this one:** `m6-sample-mod` is building `samples/SampleCodeMod` from the SDK package outside the solution
and its test harness for that: read its branch (`goal/m6-sample-mod`) before building your own, and reuse what
`ModOutsideTheRepositoryTests` on `main` already gives. `m5-data-binding`, `m5-keyboard-text-entry` and `m5-themes-text`
own the interface; `m4-frame-bench` owns the presentation bench. Before `check.ps1 -Full`, look for another one running
and wait. If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## Planned 8 tasks (2026-12-23)

Eight tasks, the top of the 6-to-8 band, because the goal has four separable bodies of work (the files-only
mod, the mod with code headless, the whole-game checks over both, and the screen work) and the screen work
cannot be worked at all yet.

**What the dependencies actually look like on `main` (checked this session against `origin/main`).** Present:
`m7-idle-rules` (`samples/IdleGame` plus `samples/IdleGameMod`, `scenarios/idle-mod.json`), `m6-mod-loader`
(`src/Economicon.Mods`, `econ content code`), `m6-mod-sdk` (the four packages, `ModOutsideTheRepositoryTests`)
and `m6-code-fingerprint` (the code part of the fingerprint on saves, replay heads and session claims).
Missing: `m7-idle-game`, `m5-themes-text`, `m5-data-binding`, `m5-ui-control`, `m5-layout-files` - no summary
on `main` and, for the last four, no planned goal folder either. So **T7 and T8 are planned blocked**; the
other six are workable now. `m5-mod-dev-mode` is also missing, so the *Risks and unknowns* item about editing
the data mod showing live is not checkable this goal; it does not hold the goal.

**Two things the engine does not yet give a mod, found while planning.**
1. *No console.* There is no in-game console on `main` (`m5-devtools-console` is not planned), and the control
   API's method table is assembled by the host in `src/Economicon.Cli/ServedWorld.Methods.cs` - a module cannot
   add to it. The goal's *Decisions already made* say what a mod cannot reach is an engine defect to fix with a
   test, so T4 fixes it there rather than waiting. T4's first criterion is the decision record.
2. *Themes and language are not in content yet.* Both arrive with `m5-themes-text`, which is why the data mod's
   restyle and its language sit in T7 rather than in T1.

**The lane beside this one.** `goal/m6-sample-mod` is building `samples/SampleCodeMod` from the SDK package
outside the solution with its own build harness (`SampleCodeModBuildTests`, `RestoreSettings`,
`docs/modding/code-mods.md`). T2 reads that branch before building its own and reuses the harness if it has
reached `main`, or `ModOutsideTheRepositoryTests` if it has not; that choice is inside T2's decision record.

**Where a built mod's pack comes from** is T2's other open end: a scenario and CI's cross-machine comparison
both need the pack on disk, and the repository's precedent is a committed built assembly
(`testmods/packs/testpack-rebuilt-code`, pinned hash compared byte for byte on three systems). T2 decides
between that and building in the test and CI step; T5 then uses whatever T2 chose.

**Files outside `src/` and `tests/` the tasks are expected to touch,** each the agent's own with a reason:
`.github/ci.yml` and `.github/sample-fingerprints.ps1` or `.github/sample-validation.ps1` under T5 (the new
scenario and its cross-machine lines), and `src/Economicon.Sim/PublicAPI.Unshipped.txt` under T4. No task needs
a process file.
