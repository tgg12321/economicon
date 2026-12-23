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

### Decision: How a widget type plugs in (T1, 2026-12-22)
**Question:** A widget kind has to supply its own measure, draw and pointer handling, and a mod's kind has to
do it from another assembly holding its own state. Does a kind come in as an abstract class the engine and a
mod subclass, or as a table of delegates registered per kind?

**Options:**
- *An abstract class per type, state in per-kind arrays.* One object per kind, registered under its ID; the
  engine's text and button and a mod's kind are subclasses of the same base; each holds its own state as
  ordinary fields (its own arrays indexed by the widget's payload slot). Measured below: 0 bytes per frame,
  3 virtual calls per widget per frame, 0.08 bytes per widget standing. A mod writes plain C#: fields, a
  constructor, three overrides, no capture rules to learn. Fixing the member list is a public-API commitment:
  adding an abstract member later breaks every mod, so new phases have to arrive as virtual members with a
  default (nothing has shipped yet, so T2 to T6 can still widen it freely).
- *A table of delegates per kind.* Three arrays of delegates indexed by the kind, filled at registration.
  Measured: 0 bytes per frame, 3 delegate calls per widget per frame, 0.50 bytes per widget standing, and the
  fastest of the dispatches that keep state out of the closure. A new phase is a new table, so widening costs
  mods nothing. But the delegates have nowhere to keep state: either each kind still keeps per-kind arrays a
  closure captures (the same storage, reached less directly), or a mod does the natural thing and captures a
  widget's own state in the closure, which is 208.1 bytes per widget standing (416 KB at 2,000 widgets) and
  one closure allocation per widget on every rebuild of the tree. Nothing in the API stops that, and the
  allocation tests in task 8 would only catch it if a rebuild happened inside the measured frames.

**Sources:** an experiment written and run in this session (`tmp/t1-widget-type/`, deleted afterwards): 2,000
widgets over 4 kinds, 2,000 frames, measure plus draw plus pointer for every widget on every frame, allocation
from `GC.GetAllocatedBytesForCurrentThread()` after a 200-frame warm-up and a forced collection, time as the
best of seven runs (this PC is busy, so only the comparison is evidence, not the absolute times; the goal's
timings on the owner's PC are held until the performance pause lifts):

| Shape | Bytes per frame | ns per frame (2,000 widgets, 6,000 calls) | Standing bytes per widget |
|-------|-----------------|-------------------------------------------|---------------------------|
| Abstract class per type, four real subclasses | 0 | 17,240 | 0.08 |
| Abstract class, one concrete type (dispatch floor) | 0 | 6,762 | 0.08 |
| Delegate table per kind, state in per-kind arrays | 0 | 10,323 | 0.50 |
| Delegates per widget, state captured | 0 | 8,617 | 208.1 |

**Chosen:** the abstract class per type (`WidgetType`), state in each type's own per-kind arrays. Both shapes
hold 0 bytes per frame, which is what the budget asks, and the dispatch difference between them is 6.9 µs per
frame at 2,000 widgets - 0.1% of the 6.9 ms frame, against 2,000 widgets being about ten times what a real
screen shows. What separates them is where a mod's state ends up: the abstract class gives a mod's type an
object of its own to hold it in, so the cheap layout is the obvious one to write, while the delegate table
leaves the state homeless and makes the 208-bytes-per-widget closure layout the obvious one. The megamorphic
call site (17,240 ns against the 6,762 ns floor) is the price and it is affordable. Per-widget byte cost of
the choice: **0.08 bytes of type object per widget plus the 4-byte serial per widget** that task 1 adds to
`Widget` for identity across a rebuild, so 4.08 bytes per widget, 8.2 KB at 2,000 widgets, all of it standing
storage allocated when the tree grows and none of it per frame.
