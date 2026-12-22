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

Lanes run in parallel. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- Put a new bench scenario in its own partial file.
- `m6-mod-loader` owns the pack manifest, `ModuleCatalog` and how `econ` finds modules; `m4-sample` owns its own
  sample folder. Put the game in a folder of its own under `samples/`, and register its modules with the smallest
  change to `ModuleCatalog`.

## Orchestrator note (2026-12-22, later): five lanes now share this PC
Also running: `m4-sample` (finishing), `m5-layout-tree` (finishing), `m5-data-binding` (`src/Economicon.Analyzers`,
`src/Economicon.UI`, the event hand-over in `src/Economicon.Host`). Two full gates at once have caused a false red:
before `check.ps1 -Full`, look for another one running and wait for it; if a timing limit fails while the PC is
busy, re-run alone before treating it as a fault. Never loosen the limit. Push at green steps, but group small
commits into one push where you can: the hosted Mac machines are scarce.
