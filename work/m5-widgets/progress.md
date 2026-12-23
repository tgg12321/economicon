# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional captures are fine.
- Build and test everything else. A task that needs owner-PC timing goes last, marked blocked with "waits on the
  owner's PC being free for performance runs". That is a wait, not an owner question, and it never counts as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

**What this builds on:** `m5-layout-tree` is on main; its summary (`work/m5-layout-tree/summary.md`, Follow-ups) lists
gaps this goal may reach: no public `Remove` or `Clear` on `WidgetTree`, table widgets drawn in registration order,
text size fixed at construction so letters do not grow with the scale. Its own drawn speed test still waits on a
quiet PC. `m5-data-binding` is paused with two tasks waiting for this goal to be on main; read its goal.md before
fixing how a widget takes its values.

**Who owns what, so the lanes do not collide:**
- `m4-d3d12-frame-budget` owns the drivers and the bench host rows. `m4-sample-ci` owns the sample's CI captures and
  the workflow file. `m6-mod-loader` owns the pack manifest and module loading. `m7-idle-rules` owns the idle sample.
- Text entry, themes, charts, the layout files and control by agents are later goals; leave them out.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait
  for it; if a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.
