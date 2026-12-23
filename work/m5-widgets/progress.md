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

## 2026-12-22 — Planned 9 tasks

`m5-layout-tree` is on `main` and this branch already holds it, so nothing in the goal waits on a dependency.
The plan's eight outcomes are goal.md's *Done when* items verbatim.

**Why nine tasks and not eight** (the skill's range is six to eight, up to ten with a reason). goal.md's own
*Risks* says "Six widgets plus routing fill eight tasks". The ninth is the held measurement (T9), which goal.md
requires to be its own last task, blocked, and never counted as passed. The eight that do work are: the type
registry with text and button (T1), pointer routing (T2), the host's input step and claiming (T3), list and
checkbox (T4), tabs and tooltip (T5), the table's clicks and selection (T6), next-frame pixels in a running
host with the mod's widget (T7), and `widgets-load` with its allocation tests (T8). Nothing could be folded
further without a task of more than five acceptance criteria: T4 and T5 together are nine criteria, and T3
touches a different assembly from T2.

**Order and risk.** The three risks goal.md names are proved inside the first task that needs the answer, as
the skill asks, not as spikes:
- *The interface is guessed too early* — T1 writes text, button and `TestMod.Presentation`'s own type through
  the interface before anything else uses it, and its first acceptance criterion is the decision record
  comparing an abstract class per type against a delegate table.
- *Widgets removed mid-press* — identity across a tree rebuild is settled in T1 (criterion 4) and exercised by
  T2's removal cases.
- *Hover causing layout* — T2's last criterion brings the counter with the first hover.
- *Changing the order of a host frame* — T3's second criterion runs `Economicon.Host.Tests` unchanged with no
  input step set.

**Files the tasks change that are the agent's with a reason:** `PublicAPI.Unshipped.txt` in
`src/Economicon.UI` and `testmods/TestMod.Presentation` (T1), `src/Economicon.Host` (T3). No process file is
needed. The widget-type registry and `UiDrawList`'s add methods going public are the only public-surface
widenings the goal asks for by name.

*Done when* 8 (the full gate and CI on three systems) has no task of its own: `finish-goal` confirms it once,
at the end, as the skill requires.

**Gaps `m5-layout-tree` left that this goal reaches** (its summary, *Follow-ups*): `WidgetTree` has no public
`Remove` or `Clear` — T1 adds what a rebuild needs; `WriteDrawList` walks table widgets in registration order
rather than descending the tree — T5's "a tooltip above everything" and the general widget draw both need the
descent, so it changes there; `UiDrawList.ClipTo` searches its clips linearly, which T8's 2,000 widgets will
show if it matters.
