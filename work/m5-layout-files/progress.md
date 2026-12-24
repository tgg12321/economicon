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

### Decision: How a layout file describes a screen's widgets (T1, 2026-12-23)
One shape answers T1's three questions at once: how a widget kind declares the properties a file may set, how
children are written, and how a screen's root is chosen. M3's def model is the hard boundary.

**Options** (each weighed against the def model as this branch has it)
1. *A screen as one nested record of widgets.* Refused by the loader outright: a def record that nests itself
   cannot be registered at all (`DefTypeRegistry.ReasonAFieldTypeCannotBind`,
   `src/Economicon.Content/DefTypeRegistry.cs:183-227`, the self-nesting case at :192; the refusal is tested at
   `tests/Economicon.Content.Tests/DefTypeRegistryTests.cs:133`). Dead on arrival.
2. *A screen as one def holding a list of widget records.* Registers, but cannot be patched widget by widget: a
   list field is replaced whole by the upper value (`MergedFields.Written`,
   `src/Economicon.Content/MergedFields.cs:92-109`), and an operation addresses a def by ID alone - there is no
   field path and no array-element addressing (`DefOperation.cs:10-29`, `DefOperations.cs:76-159`; a list body
   for `patch` is refused, `tests/Economicon.Content.Tests/DefOperationTests.cs:442`). A mod moving one button
   would have to rewrite the screen's whole widget list, and two mods touching one screen would overwrite each
   other instead of merging.
3. *One def per widget, each naming its screen and the widget that holds it.* Every widget carries a
   `pack:name` of its own, so `add`, `patch`, `replace` and `remove` reach a widget nested any number of levels
   down by that ID, with M3 unchanged. Moving a widget to another container is a patch of one field.

**Sources** (opened this session)
- M3's own code and tests, cited above: `DefTypeRegistry.cs`, `MergedFields.cs`, `DefOperation.cs`,
  `DefOperations.cs`, `DefSet.Entries.cs`, `ReservedFieldNames.cs:40-43`.
- The sibling goal reached the identical conclusion for themes and shipped it: a style is a def of its own that
  names its theme, "because a patch replaces a list whole and a theme holding its styles in a list could not be
  changed one style at a time" (`git show origin/goal/m5-themes-text:src/Economicon.UI/ThemeDef.cs`, and
  `StyleDef.Theme` beside it). Screens and themes now read the same way to a modder.
- The experiment that settles *Risks*' first unknown, written before the shape was fixed:
  `ScreenLoadTests.Load_AModPatchingTheHolderOfAWidgetThreeLevelsDown_MovesItInTheTreeItBuilds`. It comes out
  **yes**: a widget three levels down is addressed by its ID and moved by one patch, because option 3 makes
  depth a field rather than nesting. Under options 1 and 2 the same mod is impossible, which is what the shape
  does about it.

**Chosen:** option 3. `ScreenDef` (`engine:screen`) is the screen; `WidgetDef` (`engine:widget`) is one widget,
with `screen`, `kind`, `holder` and the properties a kind reads. The field is `holder`, not `parent`, because
`parent` is reserved for the loader's own def inheritance (`ReservedFieldNames.cs:40-43`) and because a tabs
widget holds children without being a container.

**The three questions, answered**
- *How a kind declares the properties a file may set.* One `WidgetDef` carrying the union of the properties the
  engine's kinds read, every one of them optional, and each kind reads the ones it wants through one new member
  on `WidgetType` (`StateFrom`). The engine's kinds and a mod's kind go down that one member; nothing anywhere
  switches on a kind. Weighed against *a def type per widget kind*, registered beside the kind: that types each
  kind's own properties exactly, but it needs a def type, a serializer context and a reverse map per kind, an
  interface over every such record to read `screen` and `holder` generically, and a special case for row,
  column and scroll, which have no `WidgetType` instance at all (`WidgetTypes.cs:25-27`). Nothing in *Done when*
  needs a mod kind to carry a property the engine has no name for - T7 asks only that a mod's kind be used by
  ID - so the union is what the goal is sized for, and it is what `StyleDef` already does for the same reason.
  Adding per-kind def types later is additive: `WidgetDef` keeps serving the engine's kinds.
- *How children are written.* By the `holder` field, and their order among one holder's children is the order
  the defs were declared in - pack by pack in load order, file by file, entry by entry (`DefOperations.cs:8-12`),
  which is the same on every machine. No order field: a mod appends to a container by declaring one def, and
  nothing in *Done when* asks a mod to insert between two existing children. Weighed against an explicit order
  number, as CSS flexbox's `order` does it: that buys insertion between siblings at the cost of a field every
  author must think about, and a def field cannot be an optional number at all without a record wrapping it
  (nullable numbers do not bind, `DefFieldType.cs:16-106`), which is why themes needed `PixelsDef`. Reversible:
  an optional order field can be added later without touching anything already written.
- *How a screen's root is chosen.* It is not chosen. A tree always has its own root at index 0, a column
  (`WidgetTree.cs:16`, `Clear()` at :327), and a widget def that names no holder is one of that root's children,
  in declaration order. So a mod adds a widget at the top of a screen with one def and no patch, and no def in
  the file can be mistaken for the tree's root. A screen-wide padding, gap or alignment belongs on `ScreenDef`
  as a field of the screen when a task needs one.
