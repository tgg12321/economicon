# Progress: m5-layout-files

## Orchestrator note (2026-12-23): start before themes is merged
On `main` already: `m5-widgets`, `m5-keyboard-text-entry`, `m5-data-binding`. `m5-charts` merges within the hour.
`m5-themes-text` is in final review and is **not** on `main` yet: order the plan so that everything that needs no style or
text ID comes first (the def shape and parser, how a widget kind declares the properties a file may set, one container and
one text widget end to end, the other kinds, bindings, commands, patching, screens by ID). Tasks that need themes get
`blocked_by: "waits on m5-themes-text reaching main"` and come after; the orchestrator clears it.

**What themes changes, so nothing is built on what it removes.** On its branch (`goal/m5-themes-text`, readable with
`git show`) `WidgetLooks` is gone: widgets draw from a style resolved by widget kind and style class, and
`ReportPointer` and `WriteDrawList` take no looks. Styles, themes, texts and languages are defs in packs, and
`econ content` already reads them there: extend that path for screens rather than writing a second one. Do not merge that
branch in.

**How to work here.**
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges".
- Deleting files: only what you made, by absolute path, after listing it.

## 2026-12-23: Planned 10 tasks

Planned from goal.md's seven *Done when* items. **Ten tasks, not eight**, because three of the items each need a
proof of their own that nothing else carries (the fault set reported in one run, the data-only mod's four patch
operations, the listing in the validate report), two more are held behind `m5-themes-text` reaching main (T8, T9)
and one behind the pause on heavy performance runs (T10). T9 is small on purpose and sits beside T8, which is held
by the same thing, so one session may take both.

**Order.** The orchestrator note above governs it: everything that needs no style and no text ID comes first - the
def shape and the parser (T1), bindings and commands (T2), the remaining widget kinds (T3), the load-time faults
(T4), screens by ID off the frame thread (T5), the data mod (T6) and the C# mod's widget (T7). Style classes and
text IDs (T8) and the presentation listing (T9) are marked `waits on m5-themes-text reaching main`; the
orchestrator clears them.

**Two things for the sessions that get there.**
- T1 decides the def shape, and M3's def model bounds it hard: a def record cannot contain itself
  (`DefTypeRegistry.ReasonAFieldTypeCannotBind`) and a list field is replaced whole rather than merged item by
  item (`DefSchema.OmitRequired`, `MergedFields.Written`). A screen written as one nested record of widgets
  therefore cannot be a def type at all, and a screen written as one list of widgets cannot be patched item by
  item. That is why T1's second criterion proves the patch-by-ID question with a test before the shape is fixed,
  and why *Risks* puts it first.
- The path to extend is the themes work's: style, theme, language and text defs are loaded by a library's
  `Load(ImmutableArray<BoundDef>, ICollection<ContentError>)` stage in `Economicon.UI` and registered by one
  presentation def module in the command line (`PresentationDefsModule`, `PresentationDefs`). Until that branch
  is on main a session here registers the screen def types itself; T8 reconciles the two into one module.

**Held measurements.** T10 alone: the timings on the owner's PC and the scene's first baseline. The functional run
of the 5,000-widget screen, the allocation tests and the counts are measured now, in T5.
