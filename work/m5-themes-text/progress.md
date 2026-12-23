# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `main` holds the layout tree, the mod loader, the mod SDK, the Direct3D 12 goal and the idle
game's rules.

**What waits.** Applying styles and text to widgets waits on `m5-widgets`, which is in its final review and close to
`main`. Filling placeholders from a view model waits on `m5-data-binding`. Plan them as late tasks and mark them
blocked with "waits on `<child>` reaching main". The style and text defs, their loading, patching, checks and language
fallback touch no widget: do those now.

**Performance.** The PC has been quiet since 22:00 on 2026-12-22, so a timing run while you develop is fine, one at a
time, noting how busy the PC was. Recording a baseline in the presentation suite waits for `m4-frame-bench` to reach
`main`: keep it as the last task, blocked with that reason, never counted as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. The local
checks carry the work until then.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Who owns what, so the lanes do not collide:**
- `m5-widgets` owns the widget registry, pointer routing and widget files; `m5-charts` owns the chart and line files.
- `m4-frame-bench` owns the presentation bench and its suite; `m6-code-fingerprint` owns the content fingerprint.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.
