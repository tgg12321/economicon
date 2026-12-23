# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `main` holds `m5-widgets` (515a06bf): the widget registry (`WidgetTypes.Register`, `WidgetType`,
`StateOf<T>`, `WidgetLooks`), pointer routing, and the interface's input step in `GameHost.Input.cs`. Read
`work/m5-widgets/summary.md` first. Everything this goal depends on is on `main`.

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

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Who owns what, so the lanes do not collide:**
- `m5-themes-text` is running: it owns style and text defs, how styles reach `WidgetLooks`, and `TextLayout`. Keep a
  text field's looks to one small record of its own, and change `TextLayout` only by adding to it.
- `m5-data-binding` is running: it owns view models, bindings and `GameHost.Frames.cs`. Put host input code in
  `GameHost.Input.cs`.
- `m5-charts` owns the chart and line files; `m4-frame-bench` owns the presentation bench and its suite.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## Planned 10 tasks (2026-12-23)

Ten tasks, two past the six-to-eight the planning skill asks for, which goal.md foresaw (*Risks and
unknowns*, "Goal size"): the goal carries two halves that barely touch (text in `Economicon.Platform`, focus
and fields in `Economicon.UI`) and eight *Done when* items, one of which is the gate. The split follows
goal.md's own *Approach* almost exactly; where it differs:

- The platform half stayed one task (T1) rather than splitting the clipboard off, because all of it is the
  same file set and the clipboard object is what the field's copy and paste in T5 is written against.
- goal.md's task 5 ("text editing model ... then the text field on the tree") became T5 and T6: the model is
  testable with no tree and the field on the tree pulls in the mouse, the draw list and the host's keyboard
  claiming, which is more than one session.
- goal.md's task 7 bundled the number field, the rebinding mod, the typing scene, the allocation tests and
  the gates. The rebinding mod moved into T3, beside the default pack it patches, because together they are
  *Done when* 3; the number field is T8 on its own; the scene, the allocation tests and the mod's focusable
  widget are T9. `finish-goal` runs the full gate and CI once at the end, so no task re-runs them.
- The held measurements are T10 alone, blocked from the start with goal.md's reason, never counted as passed.

**What each task proves.** T1 → *Done when* 4. T2 → 1. T3 → 3. T4 → 2. T5 and T6 → 5 (T6 also 7). T7 → 4, 5
and 7. T8 → 6. T9 → 7 and *Moddability*. T10 → the full-size half of 7, held. *Done when* 8 is the gate and
CI, which `finish-goal` confirms.

**Risks planned early.** Each risk sits inside the first task that needs its answer, as the skill asks, and
none is big enough to stop the goal, so none is a spike of its own:

- *Clusters* (what `TextLayout` reports per glyph) is T5's first acceptance criterion. It is the one risk that
  could reshape a model: `LaidOutGlyph` is `(Glyph, X, Y)` with no character index, and `LaidOutText` says a
  space gets no glyph, so turning a caret index into an x needs a decision before the model is written.
- *Focus after a rebuild* is T2's first criterion; `WidgetHandle` already exists for exactly this, so the
  decision is which of handle or index the focus field holds.
- *Injected text needs memory that outlives the push* is T1's first criterion, together with the ordered
  buffer's size and overflow rule.
- *Composition differs by system* is proved by injection in T7; a check with a real input method stays a
  follow-up in the summary, as goal.md directs.
- *Tests and the owner's clipboard* is T1's fourth criterion: the in-memory clipboard is the only one tests see.

**A constraint the plan is built around.** `Economicon.UI` references `Economicon.Core`, `Economicon.Content`
and `Economicon.Render`, and deliberately not `Economicon.Platform` (m5-widgets, A4), so the widget tree can
see neither `InputState` nor `Key` nor a resolved action. Navigation therefore has to reach the tree as a
value the interface owns, beside `PointerFrame`; that is T4's first decision record, and it is why T3 (the
bindings and the pack) comes before T4 rather than after it.

**Files outside src this plan expects an agent to change, each with its reason in progress.md when it happens:**
the `PublicAPI.Unshipped.txt` files of `Economicon.Platform` (T1), `Economicon.UI` (T2, T5, T6, T8) and
`Economicon.Host` (T6), a new default-bindings data pack and a new test pack under `testmods/packs` (T3), and
`TestMod.Presentation` with its own public API file (T9). No process file is needed by any task.
