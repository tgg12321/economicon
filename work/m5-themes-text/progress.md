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

## 2026-12-23: Planned 10 tasks

Ten rather than eight, and why: the goal carries eight *Done when* items, three of which cannot be touched
until `m5-widgets` (and for one of them `m5-data-binding`) reaches `main`, so the widget work splits into
three tasks of its own; and the held measurements must stand alone as a last task that is never counted as
passed (*Performance*, "Held until the owner lifts the pause"). T4 is a small task on purpose and sits next
to T3 in the same area, so one session may take both.

**Order changed from the goal's approach, one step.** Fonts and icons by ID (approach item 4) come before
loading off the frame thread and swapping (item 3), as T5 then T6: the swap warms the glyphs of the fonts the
new theme names, so a style's font ID has to resolve to a registered face before the swap can be built.
Nothing else in the order moved.

**Checked while planning, against `origin/main` (ed12dca9):**
- `GameHost` already takes `ArtSource? art = null` and passes it to its `Renderer`
  (`src/Economicon.Host/GameHost.cs:51,75`), so the gap the goal lists under *Missing on main* is closed.
  T5 keeps the item: it proves a hosted game loads a themed icon by ID through that parameter rather than
  throwing. If that holds, no change to `GameHost` is needed and this goal touches no file it owns there.
- Widgets are not on `main` yet: `src/Economicon.UI` holds the layout tree, the table and the text stack, and
  no button, list, tab, checkbox or tooltip. T7, T8 and T9 start blocked with that reason.
- The pattern to copy is in place: `InputBindingDef` with `InputBindings.Load` reporting through
  `ContentError` at `ContentStage.Checks` with `BoundDef.WhereOf(field)`. `TableTints` is today's example of
  colours handed in as plain values, so it is what T7 moves onto the theme.
- `TestMod.Presentation` already registers a widget type of its own, `testmod:widget-banner`
  (`testmods/TestMod.Presentation/WidgetShopfront.cs:55`), which is what T7's mod-type criterion styles.
- Test packs sit in `testmods/packs` (ten of them today, `testpack-rebinding-mod` the model for a data-only
  mod); the M4 test fonts are in `testpack-base-game-fonts` and `testpack-mod-fonts`, so T6's "second test
  font" has somewhere to come from.

**Files outside src and tests this plan expects to change** (agent changes, each with a reason in the task's
progress entry): `PublicAPI.Unshipped.txt` in `Economicon.UI` and, if T5 needs it, `Economicon.Host`; new
test packs under `testmods/packs`; and, should a new project appear, `Economicon.slnx` with the solution
filters under `.github/`. No process file and no `goal.md` is touched.
