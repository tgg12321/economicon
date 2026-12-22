# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

Lanes run in parallel, five at a time on this PC. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- Put a new bench scenario in its own partial file.
- `m5-layout-tree` is in final review and will reach `main` soon: put new UI types in new files. `m6-mod-loader` owns
  the pack manifest, `ModuleCatalog` and how `econ` finds modules. `m7-idle-rules` works in its own folder under
  `samples/`. `m4-sample` owns the sample scene.
- `m5-table-spike` is on `main`, so list properties can start at once. `m5-widgets` has not started: mark the tasks
  that bind widgets or a button blocked with "waits on m5-widgets reaching main".
- Two full gates at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait
  for it; if a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen
  the limit. Group small commits into one push where you can: the hosted Mac machines are scarce.
