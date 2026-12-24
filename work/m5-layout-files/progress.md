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
