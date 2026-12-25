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

## 2026-12-23: T1 - the layout def shape, and one container and one text widget from a pack

**What changed.** A screen is now pack content. `ScreenDef` (`engine:screen`) and `WidgetDef` (`engine:widget`)
are the two def types; `ScreenLibrary` in `src/Economicon.UI` reads them as a loading stage and builds a screen
into a `WidgetTree`. Two new members on `WidgetType` carry the one path every kind goes down:
`ReportWhatItCannotUse` (what the kind refuses of what a file wrote, reported at load) and `StateFrom` (the
state the kind keeps, built after a clean load). `TextType` is the first kind to use both. `econ` registers the
two def types through `ScreenDefsModule` and attaches `ScreenLibrary.Load` to every content load that knows def
types, so `econ content validate` checks screens.

**Evidence.** `GREEN in 69.5s` (build, fast tests, guard scan). New tests:
`ScreenLoadTests` (9) - the tree from a pack equals the tree the equivalent code builds, widget by widget,
including the text and its size; a mod patching the holder of a widget three levels down moves it; an
unregistered kind, a holder on another screen, a circle of holders, a text widget with no text, nesting past the
limit and nesting right at it; and the screen listed with the pack and file it came from.
`ContentValidateScreenTests` (2) - `econ content validate` exits 0 over a screen pack and reports an
unregistered kind with its pack, file and line.
`SdlStaysUnloadedTests` - the validate run now runs first in that fixture and shows the retained UI loaded and
nothing of SDL (slow tier; run on its own: `dotnet test tests/Economicon.Quality.Tests --filter
"FullyQualifiedName~SdlStaysUnloaded"` passed).

**What I looked at, not only the tests.** `econ content validate <pack> --json` over a pack of one column and
one text widget: exit 0, the screen and both widgets listed with pack, file and line, and each field with the
line it was written on. Then `"engine:text"` broken to `"engine:txet"` and the plain run:
`checks screens/defs/screens.json:5:13: missing-reference: 'engine:txet' is no kind of widget this game
registered. Registered: engine:row, engine:column, ...` - exit 1, which is what goal.md's *How the owner will
check it* asks for.

**Decisions.** The shape is the decision record above. Two smaller ones:
- Chose `holder` over `parent` for the field naming a widget's container: `parent` is reserved by the loader for
  its own def inheritance, and a tabs widget holds children without laying them out as a container does.
- Chose to hand the font face and pixel size into `Build` and `StateFrom` over reading a font by ID from the
  layout file: a widget's font belongs to the style its theme resolves, themes are not on `main`, and two
  parameters are a smaller thing for T8 to remove than a field every layout file would have written.

**Notes for review, with reasons.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: the screen and widget def types, `ScreenLibrary`,
  `PackScreen`, `WrittenWidget` and the two new `WidgetType` members are the engine's API, which a game's host
  and a mod's widget kind both need (T1's fifth criterion).
- `EconInfoAndEconBenchEngine_LoadNoSdl_WhereTheInputFrameScenarioLoadsIt` renamed to
  `EconInfoEconContentValidateAndEconBenchEngine_LoadNoSdl_WhereTheInputFrameScenarioLoadsIt`: the one
  process-wide SDL fixture now also runs `econ content validate`, because a second fixture asserting the same
  process-wide state would depend on which ran first. Nothing it asserted was removed.

**Other changes the work needed.** `tests/Economicon.UI.Tests` now references `Economicon.Sim` and compiles
`TestFolder.cs` and `TestPacks.cs` from `Economicon.Content.Tests`: a def type reaches a load only through a
module, so the screen tests register the two the way a game's host does. Adding `engine:screen-defs` to the
engine's module catalog changes the content fingerprint of every `econ` run, as adding any def type does.

**Follow-ups.**
- A widget whose own fields are faulted is left out of the checked list, so the widgets it holds are then also
  reported as held by nothing: one mistake can read as several. T4 is where the fault set is settled; fold it in
  there.
- `Build` assumes a tree the caller emptied, because a tree keeps each parent's children in one span. T5 opens
  and closes screens and is where that becomes the library's own business.

### Decision: how a layout file's property and command names reach a view model's generated accessors (T2, 2026-12-24)

**The problem.** A view model's by-name lookup is written by the build as `static abstract` members of
`IBoundView` (`IBoundView.cs:14-37`), and `BoundValues<TView>` is generic over it. The content loader knows no
view model type at all: `econ content validate` runs no game, and a screen arrives as defs with two strings on
it. So the names in a file have to reach a lookup whose type nothing on that path can name.

**Options:**
1. *The screen names its view model in the file, and the load resolves names against a registry of lookups.*
   What Avalonia does, moved from build time to load time because a pack is not compiled: `x:DataType` goes on
   the root of a XAML file, once, and "If the property you bind to is not found, you get a compile-time error
   to aid debugging"; a reflection binding instead "reports it at runtime, as a binding error in the log". The
   type is declared *in the file*, so the names can be checked without running the UI. For a pack the same
   declaration (`view` on the screen) makes the check part of the content load, which is where every other
   reference of a pack is checked, and it is what lets a data-only pack add a screen over view-model data the
   game already has (goal.md, *Done when*, third item).
2. *The host hands the loader its one view model, and names resolve when the screen is built.* No ID in the
   file and no registry: `Build<TView>` would take the `BoundValues<TView>` and resolve each name through it.
   Cheapest, but a name no view model has is then found when the screen opens, not by `econ content validate`,
   which *Done when*'s second item requires; and a mod cannot add a screen over existing view-model data,
   because nothing in its file says which view model it reads.
3. *Reflection over the view model's members at load.* What Unity's runtime binding does: paths are
   `PropertyPath` values resolved against property bags, members opt in with `[CreateProperty]`, and the page
   says nothing about any author-time check of a path. Refused here: the generator already wrote an exact
   lookup, reflection is what NativeAOT trims, and Avalonia's own page says "Reflection is known to be slow."

**Sources** (opened this session):
- https://docs.avaloniaui.net/docs/data-binding/compiled-bindings - `x:DataType` on the root, one per file; an
  unresolved path is a build error; a reflection binding reports it at runtime in the log.
- https://docs.unity.com/en-us/engine/current/manual/uitoolkits/uielements/uie-data-binding/uie-runtime-binding/define-data-source
  - `dataSource` and `PropertyPath` set in code, members marked `[CreateProperty]`, property bags generated
  from C# type information; the page states no author-time validation of a path.

**Chosen: option 1.** `ScreenDef.View` names the view model by `pack:name`; a game registers one
`ViewModelType` per view model in a `ViewModelTypes` and hands that to `ScreenLibrary`. `ViewModelType.Of<TView>`
is the only generic thing: it closes over `TView`'s three static lookups as delegates, so everything after it is
non-generic and holds no view model instance - which is what lets a tool that runs no game check the same names
a running game binds through. At build the game hands over a `ScreenBindings`, made from its `BoundValues<TView>`
and the view model's own readers, and each widget's kind binds its own state through a `WidgetBinding` that
carries the checked names. Every binding call a file makes is the call a code-built screen makes
(`BoundValues.Shows`, `BoundValues.Gives`), so there is one path and not two.

**Why a registry and not one view model per library:** a screen names its view model, so two screens of one game
may read different ones, and a mod's module registers its own through the same call (`.claude/rules/moddability.md`).

**To change it later:** the file field and the registry would both go; screens would be built against whatever
view model the host passed, and the binding checks would move from the load to the open.

## 2026-12-24: T2 - bindings and commands by name from a layout file

**What changed.** A screen written in a pack now binds to a view model. `ScreenDef.View` names it;
`WidgetDef.Binding` and `WidgetDef.Command` name the property a widget shows and the command a click on it
gives. `ViewModelType` (made by `ViewModelType.Of<TView>`) carries one view model's generated lookup without
its type, `ViewModelTypes` is the registry a game and a mod register into, `ScreenBindings` carries a screen's
`BoundValues` and the view model's readers with the type erased, and `WidgetBinding` hands one widget's checked
names to its kind. Three new members on `WidgetType` are the one path every kind goes down: `ShowsBoundValue`
(the kind of value this kind shows when a file binds one), `GivesACommand` and `Bind`. `TextType`,
`CheckboxType` and `ButtonType` use them; the checkbox and the button also build from a file now, with the
`text` field as their label, which is what T2 needed of them (T3 does the rest of their properties and the
remaining kinds).

**Evidence.** `GREEN in 91.3s` (build, fast tests, guard scan). New tests:
`ScreenBindingTests` (14) - a bound text and a bound checkbox start at what the view model holds and are
refreshed only where a version moved; the button the file named a command on gives that command and a widget
with no command gives nothing; a binding and a command name no view model has, a text widget bound to a truth
property, a binding on a container, a binding on a screen that names no view model, a view model nothing
registered, a view model written as no ID reported once rather than twice, and a screen built against another
view model's bindings refused with both IDs.
`ScreenBindingAllocationTests` (3) - over a screen built from a pack: frames in which every bound property
moved, frames in which none did, and frames clicking the bound button each allocate 0 bytes
(20 warm-up frames, 2,000 measured).

**What I looked at, not only the tests.** A pack of one screen naming `screens:warmth` and one text widget
bound to `Place`, through `econ content validate`: `checks screens/defs/screens.json:3:13: missing-reference:
'screens:warmth' is no view model this game registered. Registered: none.`, exit 1, and the same kind, pack,
path, line and column in the `--json` run's `errors.shown`. That is the right answer for the engine's own CLI,
which runs no game and so registers no view model; see the assumption below and T4.

**Decisions.** The record above is the shape. Two smaller ones:
- Chose to carry the checked names in a `WidgetBinding` handed to the kind over passing the kind the def and
  letting it read `binding` itself: the kind then cannot bind a name the load never checked, and the "a widget
  the file bound nothing to is left alone" case is handled once rather than in every kind.
- Chose `ContentErrorKind.MissingReference` and `WrongFieldType` for the new faults over new kinds of their
  own: a binding is a reference to a name, and a kind mismatch is the same mistake as a field of the wrong
  type. T4 is where the fault set and its kinds are settled.

**Notes for review, with reasons.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `ViewModelType`, `ViewModelTypes`, `ScreenBindings`,
  `WidgetBinding`, the three `WidgetType` members, the two `WidgetDef` fields, `ScreenDef.View`,
  `PackScreen.View` and the new `ScreenLibrary` constructor and `Build` overload are the engine's API, which a
  game's host and a mod's widget kind both need.
- `ScreenLibrary.ScreenLibrary(WidgetTypes)` and the four-parameter `Build` were replaced rather than kept
  beside the new ones: a library that knows no view models could not check a binding, and every call site is in
  this repo.

**Other changes the work needed.** `src/Economicon.UI/ScreenLibrary.Load.cs` passed the 400-line file limit, so
the binding checks moved to `ScreenLibrary.Bindings.cs`. `TextType` no longer refuses a text widget with no
`text` when the file bound one instead, and its test's expected message changed with it.

**Follow-ups.**
- A widget built from a file carries no size of its own yet, so the click test hands the button to the
  bindings rather than pointing at it. T3 gives widgets a layout; a pointer-driven click on a file-built button
  belongs there.
- `PackScreen.View` is read by nothing outside the library yet. T9 lists screens in the validate report and is
  where the view model a screen reads becomes visible to an agent.

### Decision: How a list's and a table's columns are declared in a file (T3, 2026-12-24)
T1 settled how a kind declares the properties a file may set (one `WidgetDef` carrying the union of what the
engine's kinds read, each kind reading its own through `StateFrom`); this settles the one question T1 left to
T3, the columns, and extends that union with what the remaining kinds need.

**Options** (each weighed against M3's def model and the kinds as they already are)
1. *A column def of its own, one per column, naming its table.* The shape T1 chose for widgets themselves, and
   the one that lets a mod patch a single column by ID. Rejected here: a table's columns are read whole as the
   table is made (`TableWidget` takes one span of widths and one of headers,
   `src/Economicon.UI/TableWidget.cs:58-88`), nothing in *Done when* asks a mod to patch one column, and a
   third def type doubles the load's walk for a case no use of the goal reaches. Additive later if one does.
2. *Two parallel lists, `headers` and `columnWidths`.* Reads straight into the two spans the widget takes, but
   a file can write three of one and two of the other, and the pairing is only implied by position.
3. *One list of column records, each with its name and its width.* `ColumnDef` in `WidgetDef.Columns`, in
   column order. M3 binds a list of nested records and reports each field's own place in it
   (`DefBinderTests.GroupOfTwoMeasures`, `tests/Economicon.Content.Tests/DefBinderTests.cs:39-52`), and a
   patch replaces the list whole (`MergedFields.Written`), which is what a table's columns are: one unit.

**What a column holds is not in the file at all.** The kind of each column comes from the rows the widget is
bound to (`RowSource.KindOf`), as the code-built table's does, so a file cannot say a column is text where the
view model publishes a number, and the two sets of kinds (`ColumnKind`, `BoundKind`) never have to be
translated. What the file could still get wrong is the *number* of columns, and that would have thrown as the
screen opened (`TableWidget` refuses widths that are not the source's columns, :70-78; `ListWidget` refuses a
source of more than one, `ListWidget.cs:39-49`) - a bad mod crashing at open rather than being reported at
load, which `.claude/rules/moddability.md` rules out. So the load checks it: `WidgetType.ColumnsShown` answers
how many columns a kind shows (a table its written columns, a list always one), `IBoundView.ColumnsOf` answers
how many a bound list property holds a row of, and `ScreenLibrary.Bindings` compares them.

**Sources** (opened this session)
- M3's binder and registry: `DefFieldType.cs:16-106` (the kinds a def file writes: no `int`, no enum, no
  nullable number), `DefTypeRegistry` (a non-nullable, non-required field is refused outright - the error this
  session hit on a plain `long headerHeight`), `DefBinding.cs:181-191` (a required field a file left out is
  reported with its own path), `DefSchema.cs:199-210` (required fields inside a list are asked for even in a
  patch).
- The sibling goal's answer to the same problem, shipped: `PixelsDef` and `PaddingDef`
  (`git show origin/goal/m5-themes-text:src/Economicon.UI/PixelsDef.cs`), "a def file has no optional number,
  only an optional record". Copied byte for byte into this branch rather than written again under another
  name, so the two goals merge into one type; T8 is where their wording is reconciled.
- The widgets themselves, which fix what each kind must be given: `TabsWidget.cs:30-52`, `TooltipWidget.cs:28`,
  `TableWidget.cs:58-99`, `ListWidget.cs:37-55`, `NumberFieldWidget.cs:48-54`.

**Chosen:** option 3, with the kinds of the columns coming from the bound rows and the count checked at load.

**The rest of the union, and why each field is shaped as it is**
- `headers` (a list of text), `headerHeight`, `headerPadding` for tabs; `widestLine` and `padding` for a
  tooltip; `rowHeight` for a list and a table; `columns` for a table. Every size is a `PixelsDef` and not a
  number, for the reason above.
- A number field's range is two optional records, `wholeRange` and `stepRange`, exactly one of them written.
  The record that was written is what says which of the engine's two exact numbers the field is read as, so no
  file spells a number kind out and none can name a third; their bounds are typed as that kind's own
  (`long` against `Fixed64`), which one shared record could not do.
- No `mostCharacters` and no `enabled`: the code-built equivalents take the kind's own default for both, and
  nothing in *Done when* asks a file for either. Additive when a task needs them.
- `belongsTo` is new and is not a size: a tooltip is about another widget, and code puts it beside that widget
  rather than inside it (`TooltipWidgetTests.cs:56-74`), so the holder cannot carry it. It is resolved at load
  like `holder` - a widget of the same screen - and handed over by `WidgetType.BelongsTo` once every widget of
  the screen is in the tree, because the widget a tooltip is about may be declared after the tooltip.

## 2026-12-24: T3 - every remaining engine widget kind from a layout file

**What changed.** All twelve kinds the engine registers can now be built from a pack. `TabsType`,
`TooltipType`, `TextFieldType` (under both of its IDs), `ListType` and `TableType` gained `StateFrom` and
`ReportWhatItCannotUse`; the containers and the three kinds T1 and T2 did already needed nothing new.
`WidgetDef` carries nine more properties and `belongsTo`; `ColumnDef`, `WholeRangeDef`, `StepRangeDef` and
(from the themes branch) `PixelsDef` and `PaddingDef` are the records they are written in.
`WrittenWidget.ReportASizeItCannotUse` is the one place a size a kind cannot use is reported, so every kind
says the same thing about a missing, negative or oversized one. `StateFrom` now takes the widget's
`WidgetBinding` as well, because a table and a list are built over their rows rather than given them
afterwards; `ScreenBindings` carries a rows reader and `WidgetBinding.Rows()` reads it. `WidgetType` has three
new members: `ColumnsShown`, `BelongsToAnotherWidget` and `BelongsTo`.

**Evidence.** `GREEN in 252.9s` (build, fast tests, guard scan). 19 new tests in `ScreenWidgetKindTests`:
a scroll container holding a text field, a tab strip whose headers' glyphs are the code-built strip's, a
tooltip holding its note and the widget it is about, number fields over each kind of number, a table over the
bound two-column readings (its columns' widths from the file, their kinds from the rows, a header strip) and
sorted by one of them, and a list over the one-column stations; and the faults - a number field with no range
and with both, a text field given a range, a strip with no headers and with no header height, a tooltip about
a widget no pack declares and with no widest line, a button said to be about another widget, a table one
column short of its rows, a list over rows of two columns, and a table bound to no rows at all.
`Build_OneWidgetOfEveryKindTheEngineRegisters_BuildsEveryOneOfThemFromTheFile` is the last criterion: it walks
`WidgetTypes` and asserts every registered ID is built from one pack. Checked that it catches what it is for by
taking the scroll widget out of that pack: `Missing (1): < engine:scroll >`.

**What I looked at, not only the tests.** A pack of a tab strip, a scroll container, a column, a text field, a
number field and a tooltip about it, through `econ content validate`: `no faults`, exit 0, and every field
listed with its pack, file and line (`widestLine.pixels whole 180 at testpack.kinds defs/screens.json:17`,
`padding.left whole 6 ... :18`, `belongsTo text testpack.kinds:count ... :19`). Then the same pack with three
mistakes in it - a header height of -4, a number field with no range, a tooltip about a widget nothing
declares - reported all three in one run with pack, file, line and column, exit 1:
`checks testpack.bad/defs/screens.json:5:43: field-out-of-range: ... this one is -4.`,
`:6:3: missing-field: ... a 'wholeRange' or a 'stepRange' ...`,
`:11:18: missing-reference: 'testpack.bad:missing' is no widget any pack of this load declares.`

**Decisions.** The record above. Two smaller ones:
- Chose to give `StateFrom` the widget's binding over adding a second member for kinds built on their rows: a
  table reads its column count and kinds off its source as it is made, so the source has to be there first,
  and one member stays one path for every kind.
- Chose to report the field's name in the message of a missing size rather than only point at the def: a field
  a file never wrote has no place of its own for a fault to point at, so the def's line is as close as the
  position gets and the name has to carry the rest.

**Notes for review, with reasons.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: the five new def records and `WidgetDef`'s new fields
  are what a pack writes, `WidgetType`'s three new members and `WrittenWidget.ReportASizeItCannotUse` are what
  a mod's own widget kind reads them through, and `ScreenBindings.Of` and `WidgetType.StateFrom` were replaced
  rather than kept beside the old ones (a screen's rows could not be bound at all without the first, and every
  call site of the second is in this repo).
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed: one line, the `ColumnsOf` the view model
  generator now writes into every view model.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` changed: the same generated
  member, which the golden file records; the change is the eighteen lines of `ColumnsOf` and nothing else.
- `src/Economicon.UI/TextFieldType.cs` passed the 400-line file limit, so the half that reads what a layout
  file wrote moved to `TextFieldType.Written.cs`, as `ScreenLibrary` is already split.

**Follow-ups.**
- A widget built from a file still carries no size, padding, gap or alignment of its own
  (`WidgetLayout`), so a screen from a pack lays out as a plain stack. Nothing in T3's criteria needs one - the
  tests assert the state each kind holds, and a table's or a strip's own layout is called directly - but a
  screen a player would use does. It belongs with T8, which is the next task to touch what a file writes about
  how a widget looks.
- `PixelsDef` and `PaddingDef` are byte-identical copies of the themes branch's, whose summaries say "a style":
  T8 reconciles the two branches and is where that wording should cover a widget as well.
- A table bound to rows of the right number of columns cannot be wrong about their kinds, because the kinds
  come from the rows; a table whose column *order* does not match what a modder meant is not a fault anything
  can see, and no task asks for one.

## 2026-12-24: T4 - every mistake in a layout reported at load, in one run, with exit 1

**What changed.** The layout checks now have their own names. Nine kinds of fault were added beside M3's
(`ContentErrorKind` 73 to 81, named in `ContentError.Names`): `unknown-widget-kind`, `unknown-view-model`,
`screen-not-declared`, `widget-not-on-the-screen`, `widgets-hold-each-other`, `widget-nested-too-deep`,
`unknown-binding`, `binding-of-another-kind` and `field-the-widget-kind-has-not`. Every layout fault that used
to borrow one of M3's generic kinds (`missing-reference`, `unknown-field`, `wrong-field-type`, `parent-cycle`,
`field-out-of-range`) now reports under one of these, so a tool can match on what is wrong and a modder reads
one name per sort of mistake. A value that is no `pack:name`, and a size a kind cannot use, keep M3's own
`wrong-field-type`, `missing-field` and `field-out-of-range`: those are faults of a field and not of a layout.

`ScreenLibrary.Load` gathers its faults into a list of its own and reports them sorted by pack, file, line and
column (`ReportInFileOrder`), because the stage walks the defs once per thing it checks and so finds them
grouped by check rather than by place; a modder fixes a file from top to bottom. A circle of widgets is now one
fault rather than one per widget of it (`TheCircleFrom` keeps the widgets of a circle already reported).

**Evidence.** `GREEN in 113.4s` (build, fast tests, guard scan), and `GREEN in 351.1s` on the run before the
circle fix below. New: `ScreenFaultTests` (5 tests) - a pack of five mistakes in one layout reports all five in one run,
each under its own kind and at the line of the value that is wrong (7, 9, 11, 14, 16); two widgets under one
ID, two screens under one ID, a widget with no ID at all and a `kind` written as a number each report the
pack, file and line, from the def loader's own stage. `ContentValidateScreenTests` gained three: the same five
mistakes through `econ content validate` exit 1 with `5 faults` and every kind, pack, file and line in the one
run; a duplicate widget ID and a value of the wrong type reported together in the run before; and the
`--json` run's kind, pack, file, line and column for each fault matched against the text run's over the same
pack. `ScreenLoadTests` gained a container held by itself, and its circle and depth tests now assert the kind
and the line the holder was written on.

**What I looked at, not only the tests.** A pack of six mistakes (`tmp/t4/badpack`, since deleted) through
`econ content validate`: five faults in file order, exit 1, each naming pack, file, line and column -
`:3:13: unknown-view-model`, `:5:41: field-the-widget-kind-has-not`, `:7:13: unknown-widget-kind`,
`:9:37: widgets-hold-each-other`, `:12:68: screen-not-declared`. The circle of two widgets is one fault, not
two, which is what the fix above is for. The same pack with `--json` printed the same five kinds and the same
five places, which is the criterion the two runs are compared on.

**Decisions.** Two are in questions.md as A4 and A5, both headed `Owner review:`: that the engine's own tool
registers no view model of its own (so what it cannot check is whether the data a screen names has the property
a widget names, and it says so once per screen), and that mistakes found by different loading stages come in
consecutive runs rather than one, because a stage runs only when every stage before it found nothing (design
section 7). Smaller ones:
- Chose nine kinds over one `layout-fault` kind and over a kind per message: a kind is what a tool matches on
  and what a modder looks up, so it names the sort of mistake (an unknown kind of widget, a name the data has
  not), not the sentence. Sizes and malformed IDs stayed on M3's kinds rather than gaining layout copies.
- Chose to sort the stage's own faults by place rather than to sort every check's faults in `ContentLoad`:
  the loader's stages each report in their own fixed order already, and changing that gate would change every
  stage of the engine for one stage's benefit.
- Chose to report a circle once, at the widget of it the file wrote first, over once per widget: one mistake
  reads as one fault, which is what the screen library already does for a view model written wrongly. A widget
  nested too deep is still one fault per widget, because each of those widgets is itself too deep.

**Notes for review, with reasons.**
- `src/Economicon.Content/PublicAPI.Unshipped.txt` changed: the nine new error kinds, which are what a game, a
  tool or a mod's own tooling matches a layout fault on.
- The three `PublicAPI.Unshipped.txt` and golden-file notes from T3 are unchanged and keep their reasons there.
- Kind assertions in `ScreenBindingTests`, `ScreenWidgetKindTests` and `ScreenLoadTests` were changed from
  M3's generic kinds to the new ones: this task is what changed which kind each of those faults is reported
  under, and each test still asserts the same message and place.

**Follow-ups.**
- `econ content validate` cannot check a binding against real game data because it registers no view model
  (A4). A pack's own code could bring its view models to the tool the way T7 brings its widget kinds; nothing
  in this goal asks for it.
- A chain of widgets nested far past the bound reports one fault per widget past it, bounded in print by the
  verb's own limit of 50. Fine as it is; a single "this chain is too deep" fault would need the stage to work
  out which chain a widget belongs to.

## 2026-12-24: T5 - screens open and close by ID, and a 5,000-widget screen opens off the frame thread

**What changed.** `ScreenLibrary.Build` became `ScreenLibrary.Open`: it empties the tree, builds the screen's
widgets into it and tells the tree which screen it is showing (`WidgetTree.Screen`, a new property; emptying a
tree closes whatever it showed). `ScreenLibrary.Close(tree, screen)` closes the screen the tree is showing and
refuses any other with the one that is open, and `Open` still refuses an ID no pack declared with the IDs that
are there. A widget now says how wide and how high it is in the file (`WidgetDef.Width`, `WidgetDef.Height`,
both `PixelsDef`), checked as the screen loads and handed to the tree as the widget's box; see A6 for why that
came into this task.

The scene the goal's budget is written against is `engine:screen-open-under-load`
(`src/Economicon.Cli/ScreenOpenUnderLoad.cs`, its pack in `ScreenOpenPack.cs`, its wiring in
`EngineSuite.ScreenOpen.cs`): a generated pack of a screen of 5,000 widgets - a column of rows of text
widgets, every one of them with a box - read, parsed and checked on a reading thread of its own while the
frames of `table-load` keep running at its own size, built into a tree on the first frame after the checking
finished, and laid out and drawn every frame after that. The scene paces its frames to 144 a second, reports
what the opening cost and refuses a pass whose screen never opened, came later than the goal's 250 ms or was
read on the frame thread.

**Evidence.** `GREEN in 90.4s` (build, fast tests, guard scan). New tests: `ScreenOpenTests` (7) - a screen
opens by its ID and the tree says which one it shows, closes by it and holds none of its widgets after,
refuses the wrong ID with the one on view and refuses closing a tree showing none, replaces a screen already
open, empties to no screen, and lays widgets out in the boxes the file wrote and draws their text;
`ScreenLoadThreadTests` (1) - a 500-widget screen read and checked on a thread of its own while the thread
drawing frames of the screen on view drew 18,000 of them, with the load's own thread asserted not to be the
frame thread; `ScreenFaultTests` gained a height of -4 reported as `field-out-of-range` at its line;
`ScreenBindingAllocationTests` gained `Frame_WarmedFramesOfAnOpenPackScreen_AllocateNothing` - 2,000 frames of
laying an open pack screen out and writing its draw list allocate 0 bytes and draw quads every frame;
`ScreenOpenUnderLoadTests` (5) - the 5,000-widget screen built whole in a functional run of the scene, the
frames drawn while it was read, the reader's own thread, the screen's first frame and the frames after it, the
scene's JSON (screen, widgets, what the opening and the reading cost, the glyph runs drawn and the table load
under it) and its counts, and the JSON before any screen is open.

**What I looked at, not only the tests.** A pack of a column and a text widget with boxes through
`econ content validate --json`: `"ok":true`, exit 0, and every size listed with its pack, file and line
(`width.pixels whole 2400 at t5pack defs/screens.json:4`, `height.pixels whole 1200 ... :4`,
`width.pixels whole 180 ... :6`). The same pack with a width of -6: one fault, exit 1,
`checks t5pack/defs/screens.json:6:59: field-out-of-range: A widget is as wide as its 'width' asks. It is
written as 0 to 2147483647 logical pixels, and this one is -6.` The scene's own numbers, printed by its
functional test in debug: `5000 widgets open 691 ms after the request, 29 frames drawn while the pack was
read, 3 frames of the screen`, the reading itself 423 ms. Debug and on a busy PC, so they are what the wiring
does and not a measurement: `econ bench` refuses a build without optimization, and the release pass on a quiet
PC is T10's.

### Decision: how the opening scene paces its frames (T5, 2026-12-24)
**Options:** Run frames flat out, as `table-load` and `art-load` do, which is how every engine-suite scene
works and needs no clock in the scene: but a frame before the screen arrives costs microseconds while reading
and checking 5,000 widget defs costs hundreds of milliseconds, so tens of thousands of frames fall inside the
goal's 250 ms and the pass's length depends on how fast the machine reads a pack - measured here, 18,517
frames of a small table ran during one read, and the frames after the screen opens cost a hundred times what
the frames before it do, so no fixed frame count serves both halves of the pass. Or pace the frames to the
rate the budget is written for, 144 a second (design section 9), waiting out the rest of each slot outside the
frame the bench times: 1,008 frames then cover seven seconds, the 250 ms the screen has to be there in is
about 36 frames, and the pass is the same length on every machine.
**Sources:** the scene's own run, printed above: 18,517 frames while reading unpaced against 29 paced, with
the same 423 ms read. `BenchmarkScenario.BeforeEachTick` is outside the timing and inside the byte count
(`src/Economicon.Cli/ScenarioMeasurement.cs:55-71`), which is where the wait goes.
**Chosen:** pace them. The budget is two numbers about a game running at 144 frames a second, and a frame
thread spinning flat out is not that game. The wait gives the rest of the slot back to the machine rather than
spinning it out, because the owner games on this PC while a pass runs, and it waits on the clock reaching the
slot rather than sleeping blind (`Thread.Sleep` is banned in this repo).

**Decisions.** A6 in questions.md, headed `Owner review:`, on a widget's own size coming from the file in this
task. Smaller ones:
- Chose one screen per tree, opened by emptying it, over a stack of screens in one tree: the tree keeps a
  parent's children in one span (`WidgetTree.Add`), so a screen cannot be taken out of the middle of one, and
  a game showing two things at once gives each its own tree. `Close` is `static` because it needs nothing of
  the library the screen came from, which is what the analyzers ask of a method that uses no instance state.
- Chose to report a widget's box as the library's own check rather than each kind's: the tree lays every
  widget out in it, whatever the kind, so one check covers kinds a mod registers as well
  (`ScreenLibrary.ReportABoxNoTreeCanLayOut`). A width or a height nothing wrote is a widget asking for none,
  so neither field has to be there.
- Chose a budget of the goal's one figure - no frame over 13.9 ms - with no median or 99th percentile, as
  `art-load` has none for the same reason: what the goal asks of this scene is that no frame hitches while a
  screen opens and that the screen is there within 250 ms, not what a typical frame of it costs. The first
  median and 99th percentile are the owner's to measure (T10). The 250 ms is checked as a fault of the pass
  rather than as a tick budget, as `reload-under-load` checks its own save-to-use limit.
- Chose a generated pack on the disk over a pack written into the repo: it is the same bytes on every machine,
  it is written through `BenchPackFixture` as the other bench packs are, and a test runs the scene in a folder
  of its own so nothing writes over the machine's fixture.

**Notes for review, with reasons.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: `Build` became `Open` (a screen now opens and closes by
  ID, which is what T5 is), `Close` and `WidgetTree.Screen` are the closing and the reading of what is open,
  and `WidgetDef.Width` and `WidgetDef.Height` are what a pack writes for a widget's box (A6).
- The tests of T1 to T3 call `Open` where they called `Build`: the method was renamed, and each test still
  asserts the same tree. `ScreenBindingAllocationTests`'s pack gained boxes on its three widgets, because a
  frame of a screen with none of them draws nothing to measure.
- `src/Economicon.UI/WidgetTree.cs` and `src/Economicon.Cli/EngineSuite.Budgets.cs` passed the 400-line file
  limit, so what the tree knows about the screen it shows moved to `WidgetTree.Screen.cs` and the budgets of
  the scenes whose tick is a frame to `EngineSuite.FrameBudgets.cs`, as `EngineSuite.CoreLoadBudgets.cs`
  already is.
- The three `PublicAPI.Unshipped.txt` and golden-file notes from T3, and the renamed test from T2, are
  unchanged and keep their reasons there.

**Follow-ups.**
- A layout file still says nothing about a widget's padding, the gap between its children, how it grows or
  shrinks, its smallest and largest size or how it aligns its children (A6). T8 is where style classes decide
  those.
- The scene's opening frame allocates - 5,000 widgets' state and the tree's arrays - so the scenario is
  marked as one that may allocate and the bench judges no byte of it. The frames after it are held to zero
  bytes by `ScreenBindingAllocationTests` and not by the pass.
- In debug on a busy PC the screen's first frame came 691 ms after the request, against the 250 ms the goal
  allows; 423 ms of that was the reading. A release pass on a quiet PC is T10's, and if it misses the budget
  there, that is a finding for T10 and not a number to loosen.

## 2026-12-24: T6 - a data-only pack changes a game's screen through the loader's own operations

**What changed.** No engine code: the shape T1 chose - one def per screen and one per widget, each widget
naming its screen and its holder - already carries every operation, so this task is the proof that it does,
and the proof is packs on disk rather than strings in a test. Five folder packs are committed under
`testmods/packs`, none of them carrying code and none of them named by any file under `src/`:
`testpack-layout-base` stands in for a game's own screens (a screen bound to a view model, a heading, a row
holding a column holding a bound run of text four levels under the root, and a footer);
`testpack-layout-mod` is the data-only mod, which moves the deepest widget under the screen's body by
patching its `holder` and nothing else, patches the heading's text, removes the footer and adds a whole screen
of its own over the game's view model; `testpack-layout-later-mod` patches the heading again and depends on
the mod, so it loads after it; `testpack-layout-clashing-mod` patches the widget the mod removed; and
`testpack-layout-broken-mod` moves a widget under a container no pack declares.

**Evidence.** `GREEN in 97.4s` (build, fast tests, guard scan). New tests, all in `ModdedScreenTests` (7),
each reading the result off the widget tree the load builds:
`Load_AModMovingAWidgetFourLevelsDownByItsIdAlone_HoldsItUnderTheContainerItNames`,
`Load_AModPatchingOneWidgetsText_ChangesThatTextAndLeavesTheWidgetsBesideItAlone`,
`Load_AModRemovingAWidget_BuildsTheScreenWithoutIt` (compared against the same screen loaded without the mod,
so the count is the game's own minus one), `Load_AModAddingAScreenOverTheGamesViewModel_PublishesItAndBindsItsWidgets`,
`Load_TwoModsPatchingOneWidget_LeavesTheOneThatLoadsLaterShowing`,
`Load_TwoPacksWhoseOperationsClashOnOneScreen_ReportsItTheWayTheLoaderReportsItForAnyDef` (asserted on
`ContentErrorKind.OperationOnMissingDef`, `ContentStage.Resolving`, the patching pack's file and line, the
removing pack beside it and the def type, ID and operation in `Ids` - the loader's own reporting for a def of
any type, not a sentence this stage writes), and
`Load_AModThatBrokeAScreen_ReportsItsPackFileAndLineAndLeavesTheScreensAlreadyInUseInUse`.

Each test was checked to catch what it is for: with the mod pack's def file emptied to `[]`, five of the
seven fail (the move, the patch, the remove, the add and the clash); the other two are held by their own
packs - the later mod's test fails if the two mods load the other way round, and the broken mod's fails if a
faulted load replaces the screens already published.

**What I looked at, not only the tests.** `econ content validate` over the committed sets. The clashing set
(base, mod, clash) prints the load order with each pack's reason and one fault, exit 1:
`resolving testpack.floor-clash/defs/screens.json:2:3: operation-on-missing-def: this entry would patch
'testpack.floor:footer', and the pack 'testpack.floor-mod' removed it`. The broken set (base, broken) reports
`checks testpack.floor-broken/defs/screens.json:3:26: widget-not-on-the-screen: 'testpack.floor:nowhere' is
no widget any pack of this load declares` - at the mod's own file and line and not at the base pack's, which
is a patched field keeping the place the pack that wrote it wrote it at. Both sets also report
`unknown-view-model` for `testpack.floor:warmth` on every screen that names it, which is A4: the tool
registers no view models, so a screen bound to game data cannot validate clean through it. That is why a
committed layout pack bound to a view model can never be `"ok":true` from the tool alone, and it is a
consequence of an assumption the owner is already reviewing rather than something this task could fix.

**Decisions.** All routine, one line each:
- Chose committed folder packs under `testmods/packs` over def text written into a test folder: the first
  *Done when* item asks for a data-only pack, these are the same bytes on every machine, and the engine is
  held to naming none of them (`TestPackNamesTests`). The written-pack tests of T1 to T5 stay as they are.
- Chose a removed widget patched by the next pack as the conflict to prove, over two packs adding one ID:
  both are the loader's own faults, and a remove against a patch is the clash a player meets when two mods
  change one screen, which is what the goal item is about.
- Chose to prove the remove by loading the same screen twice, once without the mod, over counting the
  widgets the file wrote: the count then comes from the game's own pack rather than from a number this test
  would have to be kept in step with.
- Chose to share `ScreenPacks.Views` by giving it the view ID as an argument rather than writing a second
  registration: the committed packs name their view model something else, and that was the only difference.

**Notes for review, with reasons.** My change added none. The five the check lists are T3's and T5's and
keep their reasons in those entries.
- `tests/Economicon.Quality.Tests/TestPackNamesTests.cs` and `CommittedPackTests.cs` gained the five new
  packs' names and their places in the committed load order: both tests read what is on disk and compare it
  against a list, so a pack committed by this task belongs in both lists. Neither is a loosened check.

**Follow-ups.**
- The committed layout packs cannot validate clean through `econ content validate` while the tool registers
  no view models (A4, already an owner-review assumption). A pack's own code bringing its view models to the
  tool, the way T7 brings its widget kinds, would close it.

### Decision: how a mod's widget kind declares the properties the engine has no name for (T7, 2026-12-24)
T1 settled that one `WidgetDef` carries the union of the properties the engine's own kinds read, and recorded
that "nothing in *Done when* needs a mod kind to carry a property the engine has no name for - T7 asks only
that a mod's kind be used by ID". T7's second acceptance item asks for more than that: *the mod declares the
properties its kind takes, with no engine file naming that kind or its properties*. The stand-in mod's bar is
full at a warmth (`WarmthBar(face, pixelSize, warmest)`), and no field of `WidgetDef` means that.

**Options**
1. *Read a field of the union that is close enough.* `wholeRange` (`WholeRangeDef`, the numbers a number field
   accepts) would hold a coldest and a warmest, and nothing in the engine would change. But the engine would
   then be the thing that named the bar's property, under a name written for another kind, and the next mod
   whose kind needs two numbers of its own would be back here. It also reads wrongly in a file: a bar is not a
   field of whole numbers.
2. *An open bag of name-and-value pairs on `WidgetDef`.* One field (`properties`) a kind reads by name. It
   needs no def type per kind, but every value arrives as text to be parsed by hand, nothing is checked until
   the kind looks, and the loader's own refusals - a field of a type a def file cannot hold, a reserved name,
   a field neither required nor nullable (`DefTypeRegistry.ReasonItCannotBind`,
   `src/Economicon.Content/DefTypeRegistry.cs:138-152`) - would stop at the bag's edge.
3. *A def record of the mod's own, deriving from `WidgetDef`, registered as a def type beside the kind.* The
   mod writes `WarmthBarDef : WidgetDef` with `required long Warmest`, registers it under
   `testmod:warmth-bar-widget` with a serializer context of its own, and reads it back in `StateFrom`. The
   engine's only change is that `WidgetDef` is no longer sealed: `ScreenLibrary.Load` already matches
   `case WidgetDef written` (`src/Economicon.UI/ScreenLibrary.Load.cs:65`), `PackWidget.Written` already holds
   a `WidgetDef`, and `WidgetType.StateFrom` already takes one, so a derived record travels the whole path
   unchanged.

**Sources** (opened this session)
- The loader's own rules for a def record: `DefTypeRegistry.ReasonItCannotBind` and `ReasonAFieldCannotBind`
  (`src/Economicon.Content/DefTypeRegistry.cs:133-186`), `DefFieldType.Of`
  (`src/Economicon.Content/DefFieldType.cs:15-38`) - a nullable `long` is not a field a def file can hold,
  which is why `Warmest` is `required`.
- T1's own decision record above, which weighed a def type per widget kind and set it aside as additive:
  "Adding per-kind def types later is additive: `WidgetDef` keeps serving the engine's kinds." This task is
  that addition, for one mod kind, and the engine's kinds are untouched.
- The experiment that settled it: `System.Text.Json`'s generator writes metadata for a derived record's
  inherited fields. Registering `WarmthBarDef` produced generated metadata for `PixelsDef`, `ColumnDef`,
  `PaddingDef`, `StepRangeDef`, `WholeRangeDef` and `IReadOnlyList<ColumnDef>` - every nested record of the
  base - and the load binds `screen`, `kind`, `holder`, `width` and `height` off the mod's record
  (`ModWidgetLayoutTests.Load_TheModsOwnWidgetInAFile_IsLaidOutInTheBoxThatFileAsksFor` reads the box the
  tree gave it). Under option 1 or 2 that evidence is not needed and not had.

**Chosen:** option 3. A kind whose properties the engine has no name for declares a record of its own; a kind
whose properties the union already carries writes `engine:widget` and declares nothing, which is every engine
kind and every data-only pack of T6. The two IDs a file then writes - the def type in `type` and the kind in
`kind` - answer different questions: the def type says what fields the entry has, the kind says what code
builds and draws it. Reversible in one direction only: unsealing a record cannot be undone without breaking
whatever derived from it, which is why the engine's change is one word and no new member.

## 2026-12-24: T7 - a C# mod's own widget kind, by ID, in its own pack's layout file

**What changed.** One word of engine code and the rest in the mod. `WidgetDef` is no longer sealed, so a
widget kind can declare a def record of its own carrying what the engine has no name for (the decision above);
nothing else in `src/` moved, and no engine file names the mod, its kind, its def type or its field. The
stand-in presentation mod gained `WarmthBarDef` (the engine's widget fields plus `warmest`), an internal
serializer context for it, a module registering that def type through the one public call, and two overrides
on `WarmthBarType`: `StateFrom`, which builds the bar from the warmth its own record wrote, and
`ReportWhatItCannotUse`, which reports an entry written under another def type and a warmth no bar can be
full at. The pack `testmods/packs/testpack-mod-screens` (ID `testmod.floor`) is the mod's own data: a screen,
a column and a heading of the engine's kinds, and a bar of the mod's, named by the ID the mod registered it
under.

**Evidence.** `GREEN in 229.8s` (build, fast tests, guard scan). Six new tests in `ModWidgetLayoutTests`,
each reading the result off the widget tree the load builds or off the faults it reports:
`Load_TheModsOwnPackNamingItsOwnWidgetKind_BuildsThatKindOnTheScreenItDeclares`,
`Load_AWarmthBarWrittenUnderTheModsOwnDefType_IsFullAtTheWarmthThatFileAsks` (a click at the bar's right-hand
end reads back the 20 degrees the file wrote, so the property reached the kind through `StateFrom`),
`Load_TheModsOwnWidgetInAFile_IsLaidOutInTheBoxThatFileAsksFor` (the engine's own `width` and `height` bind
off the mod's record and the tree lays the widget out in them),
`Load_AWarmthBarWrittenUnderTheEnginesOwnDefType_ReportsThatItCarriesNoWarmestAtItsOwnLine`,
`Load_AWarmthBarFullAtNoWarmthAtAll_ReportsThatWarmthAsOneNoBarCanBeFullAt` (a bar the mod's own code would
throw over is refused where it is read instead), and
`Load_ALayoutNamingAKindNothingRegistered_ReportsItAndNamesTheModsOwnKindsAmongTheRegistered`. One new guard
test, `ModWidgetKindNamesTests.NoFileTheEngineShips_NamesTheModsOwnWidgetKindsOrWhatOnlyTheyRead`, scans every
file under `src/` for the mod's two kind IDs, its registrant, its def type and the field only its kind reads.

Each test was checked to catch what it is for: with `StateFrom` taken off the kind, three of the five fail
(the two that read the bar's state and the one that lays it out, which the tree reaches through
`StartLayout`); with `ReportWhatItCannotUse` taken off, the two fault tests fail with no fault at all. The
last is held by the registry it loads against: it names the mod's own kinds in the message, which only a load
carrying the mod's code can print. The guard test fails the moment any engine file names one of those five strings.

**What I looked at, not only the tests.** `econ content validate` over the committed pack. The engine's own
tool registers no def type of the mod's, so it reports
`binding testmod.floor/defs/screens.json:12:13: unknown-def-type: no def type 'testmod:warmth-bar-widget' is
registered, so nothing says what fields a def of it has`, exit 1 - at the mod's own file and line, which is
A3 and A4 again: checking a mod's screens needs the mod's code, and the engine's tool has none. A scratch pack
naming the mod's kind under the engine's own def type gives the third acceptance item straight from the CLI:
`checks scratch.look/defs/screens.json:4:44: unknown-widget-kind: 'testmod:warmth-bar' is no kind of widget
this game registered. Registered: engine:row, engine:column, ... engine:tooltip.` - pack, file, line, and
every kind that is registered.

**Decisions.** The def-record question has its record above. The rest were routine, one line each:
- Chose a committed folder pack under `testmods/packs` over def text written into a test folder, as T6 did:
  the acceptance asks for the mod's own pack, and these are the same bytes on every machine. The two fault
  tests still write their pack, because a pack committed to be wrong would have to be left out of the
  committed-pack sweep.
- Chose `carriesCode: false` on that pack: the mod's assembly reaches a load as a project reference, the way
  every other test of this mod's code reaches it, and the one pack committed with an assembly in it
  (`testrebuilt`) is committed that way only because CI compares its fingerprint across three machines.
- Chose to name the engine's `WidgetDef` in full inside the mod and its test project: this mod's simulation
  side declares a `WidgetDef` of its own (a widget in the shop's sense) and the enclosing namespace finds that
  one first.
- Chose `internal` for the mod's serializer context: only the mod's own module hands it to the registry, and a
  public one would put a generator's whole output in the mod's declared API.

**Notes for review, with reasons.** The four the check lists are earlier tasks' and keep their reasons in
those entries; `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` is T5's note and now also this task's.
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetDef`'s record members are declared `virtual` now rather
  than sealed, which is what unsealing the record means to the API analyzer. No member was added or removed.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: the mod declares its new def record, its module and
  its def-type ID, as it declares everything else it makes public.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the exemption that lets a presentation
  assembly carry the statics a JSON source generator writes now names two assemblies rather than one. See A7 -
  a mod that declares a def type can only carry that type's metadata itself, and the check still fails on any
  static the mod's own code declares.
- `tests/Economicon.Quality.Tests/TestPackNamesTests.cs` and `CommittedPackTests.cs` gained the new pack's
  folder, its ID and its place in the committed load order: both read what is on disk and compare it against a
  list, so a pack committed by this task belongs in both. Neither is a loosened check.
- `EngineFiles` and `RepoPathOf` moved out of `TestPackNamesTests` into `EngineSource`, because the new guard
  test scans the same files; nothing about either changed.

**Follow-ups.**
- A mod's screen cannot be looked at through `econ`: the tool registers neither the mod's widget kinds nor its
  def types, so it reports the def type as unknown (A3, A4). A pack's own code bringing its def types and
  kinds to the tool would close it, and would close T6's follow-up about view models at the same time.
- A widget kind whose properties the engine has no name for now needs a def type of its own; a kind that only
  wants one extra number pays for a record, a serializer context and a module. If several kinds ever want
  that, a shared way for a mod to declare one is the thing to look at, not a field on `WidgetDef`.

## Orchestrator note (2026-12-24): a merge of main is IN PROGRESS here; do T11 first
- `origin/main` (themes, charts, `m4-control-screenshots`, disabled widgets blocking the pointer) is merged into this
  worktree and **staged but not committed** (`MERGE_HEAD` is set). Every conflict is resolved and the solution builds.
  **Do not abort or reset the merge.** A copy is kept at the local ref `refs/backup/layout-files-merge`.
- One test is red, and rightly: `Build_OneWidgetOfEveryKindTheEngineRegisters...` now finds `engine:line-chart` and
  `engine:bar-chart`, which no layout file can build. *Done when* item 1 says every engine widget kind, so that is T11,
  added at the end of the plan. **Do T11 before T8 and T9**; when the fast check is green, commit the merge and T11
  together (`git commit` finishes the merge), and push.
- `check.ps1`'s guard scan is red about owner files while a merge is uncommitted (they look changed). If that is all
  that is left, and each named file equals `origin/main`'s, commit and run the check again.
- What the merge reconciled: the new fault kinds of this goal are numbered 76 to 84, after the three themes brought;
  `WidgetTree.Clear` lives in `WidgetTree.Screen.cs` and styles the root again; `WidgetLooks` is gone;
  `BoundValues.Refresh` takes the publication's tick; `ModuleCatalog` lists `PresentationDefsModule` and
  `ScreenDefsModule`, which T8 makes one.
- `WidgetTree.Add` takes `styleClass` as its fifth argument. `m5-ui-control` adds `string? id` after it: always name both.
  A widget opened from a file should later carry its def's ID; whichever goal reaches `main` second does that.

## 2026-12-24: T11 - a line chart and a bar chart from a layout file

**What changed.** Both chart kinds now build from a pack, which closes the first *Done when* item's "for every
engine widget kind" against the two kinds the merge of `main` brought. A line chart is written with how long a
history it keeps and a list of series, each naming a view model property and, if it likes, a colour; a bar
chart is written with the list property its bars stand for, which column of those rows a bar is, and a colour.
Four new fields on `WidgetDef` (`series`, `pointsHeld`, `column`, `colour`) and three new def records
(`SeriesDef`, `PointsDef`, `ColumnIndexDef`, each a record because a def file has no optional number - the T1
decision). `LineChartType.Written.cs` and `BarChartType.Written.cs` hold each kind's `ReportWhatItCannotUse`
and `StateFrom`, as `TextFieldType.Written.cs` does for the fields. One new hook on `WidgetType`,
`ColumnReadOfTheRows`, for a kind that reads one column of rows of several: `ColumnsShown` could not serve,
because it is checked for equality with the bound rows' column count and a bar chart reads one of many.

`ScreenBindings` gained the two number readers (`whole`, `point`) and the chart calls behind them, so a
file-built chart goes down the same `BoundValues.Charts` a code-built one does; it now keeps the
`ViewModelType` itself rather than only its ID, because picking the whole-number or the fixed-point reader for
a series means knowing which kind that property holds. `WidgetBinding` gained `Charts` for each chart kind.

**Colours written in the file or left to the theme.** A colour left out is the accent of the chart's own
resolved style, over `NeutralLook.PlotInk` where no theme sets one, read through the new `ChartPlot.Ink` -
the same `Over(own, neutral, themed)` idiom the plot background, the grid and the labels already use, so a
theme that changed reaches a series in the same frame it reaches the plot behind it. The three colour
parameters on the widgets' own API (`LineChartWidget.Add`, `BarChartWidget.Show`, `BoundValues.Charts`) became
`Rgba?` rather than gaining an overload each: `Rgba` converts to `Rgba?` implicitly, so every code-built
caller compiles unchanged, and "or left to the theme" is visible in the type instead of in a second member.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build ok, and
`Build_OneWidgetOfEveryKindTheEngineRegisters_BuildsEveryOneOfThemFromTheFile` passes with both chart kinds in
its pack and nothing loosened in it. Six tests in the new `ScreenChartTests`:
`Build_APackWritingALineChartOfTwoSeries_RecordsBothPropertiesAsPublicationsArrive`,
`Build_APackWritingABarChartOverAListProperty_StandsOneBarForEachRowOfTheColumnItNames`,
`Build_AChartWrittenWithNoColour_DrawsItInTheAccentOfTheThemesStyleForItsKind`,
`Load_ALineChartWithNoSeriesAndNoHistory_ReportsBothOfThemAtTheirOwnWidget`,
`Load_ABarChartWithNoListAndNoColumn_ReportsBothOfThemAtTheirOwnWidget` and
`Load_APackWhoseChartsAreWrongInFiveWays_ReportsAllFiveOfThemInOneRun`. Two in the new
`ScreenChartAllocationTests`: `Frame_WarmedFramesOfAnOpenPackScreenOfCharts_AllocateNothing` (2,000 warmed
frames of a screen holding both charts, 0 bytes) and
`Refresh_PublicationsReachingAPackScreensCharts_AllocateNothing` (0 bytes with a point appended to each series
and the bar chart's rows read again every frame, rings already full).

Each test was checked to catch what it is for, by breaking the code and watching it fail: with the series'
`binding.Charts` call taken out, the two-series test fails; with `ColourOf` reading `NeutralLook.PlotInk`
instead of the plot's themed ink, the colour test fails; with the series-kind check widened to let text
through, and separately with the column range read as `reads <= holds`, the five-ways test fails. The
every-kind test is the one that was already failing when this task started.

**What I looked at, not only the tests.** `econ content validate` over a scratch pack. A line chart written to
keep no readings at all and with a series colour of `lime`, beside a bar chart written with neither a list nor
a column, gives four faults in one run and exit 1, each at its own line and column:
`checks scratch.charts/defs/screens.json:5:19: field-out-of-range: A line chart keeps from 1 to 1048576
readings of each of its series, and this one is written to keep 0.`,
`6:50: wrong-field-type: 'lime' is no colour...`, and two `missing-field` at the bar chart's own line for its
`binding` and its `column`. A clean pack whose screen names no view model reports each series' binding
separately, at `6:30` and `6:76` - two series on one line, each pointed at where it was written, which is what
the per-series field path (`series[0].binding`) buys.

**Decisions.** Mostly routine, one line each:
- Chose `Rgba?` parameters over an overload per widget call: see above. Reversible either way.
- Chose four fields on `WidgetDef` over a def type per chart kind, which is T1's decision carried on: the
  union is what the engine's kinds use, and a per-kind def type stays open to a mod (T7).
- Chose a plot of one column as what a series starts at, named `ColumnsUntilTheFirstLayout`, over a width in
  the file: the chart narrows every series to its own plot as it draws (`LineChartWidget.Drawing.cs`), so a
  width written in the file would never be drawn with. No field for a modder to get wrong.
- Chose a longest history of 2^20 readings. A ring is allocated at load and a mod asking for more is asking
  for memory rather than for a chart; the number is named and easy to raise.
- Chose *not* to check at load that a bar chart's column holds a number rather than text, after looking for
  where a text column could come from: the view model generator refuses a row field of any type but `long` and
  `Fixed64` outright (`ViewModelMembers.cs:203-234`), so every column of a bound `RowsOf<T>` is a number and no
  layout file can reach `BoundValues.Charts`'s text-column throw. Checking it would have meant a new
  `ColumnKindOf` on `IBoundView` and in the generator for a case nothing can write. What a file *can* get
  wrong - a column those rows have not - is checked, and has its test.
- The two bad colours of the five-ways pack sit on charts of their own, because a widget whose kind refused a
  property of it is left out of the binding pass (`ScreenLibrary.Load.cs:179`). That is T4's shape, not this
  task's: faults of different widgets still all arrive in one run, which is what the test shows.

**Notes for review, with reasons.** With the merge committed, the check's note list is four lines. Two came in
from `main` and keep their reasons in the goals that made them: the renamed
`EconInfoAndEconBenchEngine_LoadNoSdl_...` test and `ViewModelGenerator.WarmthView.verified.txt`, neither of
which this branch touched. `src/Economicon.Content/PublicAPI.Unshipped.txt` is T4's, with its reason in that
entry. The fourth is this task's:
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: the three new def records, the four `WidgetDef` fields, the two
  `WidgetBinding.Charts` calls, `NeutralLook.PlotInk`, `WidgetType.ColumnReadOfTheRows`, the two new optional
  parameters on `ScreenBindings.Of`, and the three colour parameters that became `Rgba?`. No member was
  removed and no caller's source had to change.
- `tests/Economicon.UI.Tests/ScreenWidgetKindTests.cs`: its `Bound` helper now hands over the view model's two
  number readers, because the every-kind pack it loads holds a line chart. Nothing in the test was loosened.

**Follow-ups.**
- A chart's geometry (line width, bar gap, gutters, how many ticks an axis aims for) is still only settable in
  code, through `ChartStyle`. Nothing in *Done when* asks for it and the theme already carries every colour;
  a `chartStyle` record on `StyleDef` would be where it goes.
- `econ` registers no view models, so a chart pack cannot be loaded clean by the engine's own tool - the same
  follow-up T6 and T7 left, for the same reason.
- A field a widget's kind does not read is ignored rather than reported: `series` on a text widget loads
  clean, as `headers` on one already does (`TabsType.cs:63`, and no kind sweeps for fields of other kinds).
  Not this task's: every kind reports only its own fields, which is the shape T1 chose. A sweep over the
  fields each kind declares would close it for every kind at once.

## 2026-12-24: T8 - style classes and text IDs in layout files, and what they name

**What changed.** A widget in a layout now carries `styleClass`, which goes straight to `WidgetTree.Add`'s
fifth argument, so a file-built widget resolves its look through the same theme path a code-built one does.
A widget that shows a run of text now also carries `says`, the `pack:name` of a text a wording def of the
load words: the three kinds that keep a `TextWidget` (`engine:text`, `engine:button`, `engine:checkbox`) say
the wording of the language in use and say it again when the game rewords the screen, because the ID goes
down `BoundValues.Says` - the very call a screen written in code makes. `ScreenBindings.Of` gained an
optional `texts` parameter for the library the wordings went into, and `WidgetBinding` gained `Said` and
`Says`. Two new fields on `WidgetDef`, one new field on `PackWidget`.

Three new load checks, all reported in the same run as the rest of T4's faults and in file order:
a style class no style of the load sets on that kind of widget (`style-class-nothing-styles`, 85), a text no
pack of the load words (`text-nothing-words`, 86), and a widget written with both a `text` and a `says`
(reported as T4's `field-the-widget-kind-has-not`, since no kind reads both). `engine:text` also reports a
`binding` and a `says` together, for the same reason. The two new checks read the load's own `StyleDef` and
`TextDef` values out of the bound defs the stage is already handed, so they need no new dependency between
the libraries and work in `econ content validate`, which attaches no theme or wording stage at all
(`ContentCommand.cs:110`).

**One presentation def module, not two.** `ScreenDefsModule` and `ScreenDefs` are gone; `PresentationDefsModule`
and `PresentationDefs` now bring all six def types (theme, style, language, text, screen, widget), which is
what acceptance item 4 asked for. What the merge of `main` had left side by side is reconciled: the catalog
lists one module where it listed two, and `ScreenOpenUnderLoad` builds its def types from that one. This is
also what makes the new checks work from the tool: one module means a pack's screens and the look and wording
they name are always read against each other.

`ScreenLibrary.Load.cs` passed the 400-line guard once the new checks went in, so it was split by
responsibility: `ScreenLibrary.Look.cs` holds the look-and-wording checks and `ScreenLibrary.Nesting.cs` the
depth-and-circle walk (`MostNesting` moved with it). No behaviour moved with either.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build ok, fast tests ok, guard scan ok. Six tests in
the new `ScreenLookTests`:
`Build_AWidgetCarryingAStyleClass_IsStyledByTheThemeAsACodeBuiltOneOfTheSameClassIs` (compares the file-built
widget's resolved foreground against a widget added in code under the same class),
`Build_AWidgetCarryingNoStyleClass_IsStyledByThePlainStyleOfItsKind`,
`Build_ATextWidgetNamingATextById_SaysTheWordingOfTheLanguageInUse` (and the other language's wording after
`Choose` and `Reword`), `Build_AButtonAndACheckboxNamingATextById_SayTheWordingOnTheirLabels`,
`Load_AWidgetNamingAStyleClassAndATextNothingDeclares_ReportsBothOfThemInOneRun` (three faults in one run,
each at the line its own value was written on, the third a class the theme sets on another kind) and
`Load_AWidgetWrittenWithBothARunOfTextAndATextId_ReportsThatItSaysTwoThings`. Two in
`ContentValidateScreenTests`: `ContentValidate_AWidgetStyledAndWordedByWhatThePackDeclares_ExitsOkAndNamesNoFault`
and `ContentValidate_AWidgetNamingAStyleClassAndATextNothingDeclares_ExitsOneAndReportsBoth`.

Each test was checked to catch what it is for by breaking the code and watching it fail: with `styleClass`
not passed to `tree.Add`, the class test fails; with `binding.Says` taken out of `TextType.Bind`, the wording
test fails; with the class check dropping the widget kind from its comparison, the three-faults test fails;
with the text check reading `said.Name` without its pack, all four build tests fail (the check is exercised
both ways); with the two-things check inverted, its own test fails; with `ScreenDef` dropped from the one
presentation module, all seven `ContentValidateScreenTests` fail.

**What I looked at, not only the tests.** `econ content validate` over a scratch pack holding a theme, a
style under class `header`, two languages, one worded text and three text widgets. The two wrong ones give
three faults in one run and exit 1, each at its own line and column:
`checks scratch.look/defs/screens.json:12:42: style-class-nothing-styles: No style of any theme of this load
sets class 'bannre' on a widget of kind 'engine:text', so nothing would style this widget by it.`,
`12:60: text-nothing-words: 'scratch.look:subtitle' is no text any pack of this load words, ...` and
`14:56: field-the-widget-kind-has-not: A widget says a run of text of its own or the wording of a text it
names, not both...`. Correcting the two widgets gives exit 0 and `--json` reports 0 faults.

**Decisions.** The two with a real trade-off are A8 and A9 in questions.md (A8 headed "Owner review:"): a
text ID is bound through the screen's own bindings rather than resolved once at open, and a style class is
checked against the kind it is written on but not against a theme. The rest were routine, one line each:
- Chose `says` as the field name over `textId`: it is what the call behind it is called (`BoundValues.Says`),
  and `text` beside it is the run a widget says itself.
- Chose to read `says` on the three kinds that keep a `TextWidget`, not on `engine:text` alone: a button's
  and a check box's label is a line a player reads, and each kind costs one line in its `Bind`.
- Chose to report a `text` and a `says` together under T4's existing `field-the-widget-kind-has-not` rather
  than a kind of its own: it is the same thing that kind already reports, a field the widget cannot use.
- Chose to collect the load's styles and wordings in the stage's own pass over the defs rather than ask the
  theme and text libraries: the engine's tool runs the screen stage without those stages, and a stage that
  needed them could not check a pack the tool reads.

**Notes for review, with reasons.** The check's note list is unchanged in shape; two of its five lines are
this task's:
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: the two new fault kinds, 85 and 86. T4's reason stands for
  the rest of that file.
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetDef.Says`, `WidgetDef.StyleClass`, `WidgetBinding.Said`,
  `WidgetBinding.Says`, and the `texts` parameter added to `ScreenBindings.Of`. No member was removed and no
  caller's source had to change.

**Follow-ups.**
- `engine:tooltip` reads no `says`: it builds its note into a widget of its own at `StateFrom` rather than
  keeping a `TextWidget` the binding can write into, so wording one means giving `TooltipWidget` a settable
  note. Nothing in *Done when* asks for it; a tooltip's note is still written in the file.
- A style class is checked against the styles of the load, so a pack whose screens name classes a *later*
  pack styles would be refused. Nothing in the repo writes one; load order already puts a mod's styles in the
  same load, so the case needs a pack set that deliberately splits them.
- `BoundValues.Says` ties a said text to the screen's view model, so a screen naming no view model cannot say
  one (A8). The registry could move off `BoundValues<TView>` if a game ever wants a wholly static screen.

## 2026-12-24, T9: every screen, theme and text table in the validate report

`econ content validate` now lists the presentation content of a load beside the packs, the engine defs and the
faults: `presentation.screens`, `presentation.themes` and `presentation.textTables` in `--json`, and three
counted sections in the text run. Each is a page of its own with a total, what was passed over and the limit,
so `--skip` and `--limit` page them as they page every other listing (.claude/rules/visibility.md). A screen
line carries the view model it reads, a theme line the theme it is built on, and a text table line its
language code, how many wordings of the load are in it and whether it is the fallback.

A text table is one language's wordings, which is what the epic's goal.md calls a text table
(`work/m5-game-ui-tools/goal.md:142`): the language def is what the table is listed by and the pack it came
from, and the wording count is over every pack of the load, because a mod wording a base game's lines adds to
that language's table rather than bringing one of its own.

**Read off the bound defs, not the libraries.** The listing walks `ContentLoad.Defs` and matches `ScreenDef`,
`ThemeDef`, `LanguageDef` and `TextDef`, as T8's look-and-wording checks do. The tool attaches only the screen
stage (`ContentCommand.cs:110`), so a listing that asked the theme and text libraries could not name a pack's
themes or wordings at all. A def declared again by a later pack is in the load twice; the last of them took
the slot, so `TheDefThatTookEachSlot` keeps that one, at the place it was written, which is how
`econ content def` already reads a def (`ContentCommand.Def.cs`). A load that found a fault leaves
`ContentLoad.Defs` empty, so the three listings are empty for it, as `engineDefs` is.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: build ok, fast tests ok, guard scan ok (the run
before it was red on `Load_AScreenReadAndCheckedOnAThreadOfItsOwn_DrewFramesOfTheScreenOnViewWhileItRan`,
T5's frame-thread test, with 53% of the PC used by other programs; it passes on its own and in the next whole
run, so nothing of this task touches it). Four tests in the new `ContentValidatePresentationTests`, over a
two-pack set where the base pack brings a screen, a theme and English with two wordings and the mod brings a
second screen, a theme built on the first and French with one:
`ContentValidate_APackSetOfScreensThemesAndTextTables_ListsEachWithThePackItCameFrom`,
`ContentValidate_APackSetOfScreensThemesAndTextTables_SaysWhatEachOneNamesBesideIt`,
`ContentValidate_AskedForOneOfEachPastTheFirst_BoundsEveryListingAndSaysWhatItPassedOver` and
`ContentValidate_TheSamePackSetAsText_PrintsTheSameScreensThemesAndTextTables` (the text run asserted against
the JSON run's own entries, so the two cannot drift).

Each was checked to catch what it is for by breaking the code and watching it fail: listing only the default
language fails all four; counting every wording of the load instead of each language's own fails the
"says what each one names" test; starting each page at 0 rather than at what was skipped fails the bounding
test. Two further breaks the analyzers catch before a test runs (dropping the text writer leaves it unused,
dropping `asked` from the page leaves the parameter unused).

**What I looked at, not only the tests.** `econ content validate` over `testmods/packs/testpack-themes-base`
with `testpack-themes-mod`: `2 themes` with `testpack.themes:dark ... on testpack.themes:plain`, and
`2 text tables` reading `en testpack.themes:english at testpack.themes defs/texts.json:4, 4 wordings, the
fallback` and `xx ... 2 wordings`. Then a scratch pack of two screens beside the theme pack: the `--json` run
named both screens with their pack, file and line and a null view, and `--skip 1 --limit 1` gave
`2 screens (showing 2 to 2)` with only the second of each listed. A pack set the reading stage refused prints
`screens, themes and text tables: not read, no def types reached this run`, the line the other listings print
in the same case.

**Decisions.** Both routine, one line each:
- Chose one `presentation` object holding three listings over three listings at the report's root: the three
  are built in one pass over the defs, and `Report` is already at the cyclomatic complexity the analyzers
  allow, which three properties would have broken.
- Chose to print the three counts always, including `0 screens` on a pack set that brings none, over leaving
  the section out when empty: `engine defs` and `no faults` print the same way, and a reader of the check
  wants to know a pack set brings no screens too.

**Notes for review, with reasons.** Four of the check's nine lines are this task's, all the same change:
- `tests/Economicon.Cli.Tests/ContentValidate.SampleBasePack.verified.txt`,
  `ContentValidate.SampleBasePack.Json.verified.txt`, `SampleDataMod.Validate.verified.txt` and
  `SampleDataMod.ValidateJson.verified.txt`: the three new counts and the `presentation` object in the
  validate report. The sample pack brings no presentation content, so every one of the four records three
  empty listings and nothing else changed.

**Follow-ups.**
- `engineDefs` already lists every def whose type the engine brings, which since T1 includes every widget of
  every screen: a pack set with a 5,000-widget screen has 5,000 entries in that total. Nothing in *Done when*
  asks for it to be split and its page is bounded, but a reader of the engine's own numbers now pages past the
  layouts to reach them.

## finish-goal (2026-12-24): the full gate is red, so no review round ran

`pwsh -NoProfile -File scripts/check.ps1` is green on the branch (build ok, fast tests ok, guard scan ok, nine
notes). The full gate, run here because the goal changed `src/Economicon.UI` (workflow doc, *Review once per
goal*), is **RED in 1,018.7s**: build ok, `tests (all)` failed on one test, guard scan ok.

**The failure.** `SdlStaysUnloadedTests.EconInfoEconContentValidateAndEconBenchEngine_LoadNoSdl_WhereTheInput
FrameScenarioLoadsIt` fails at `tests/Economicon.Quality.Tests/SdlStaysUnloadedTests.cs:91`, the line that
asserts the retained UI is not loaded before the screen check runs. It is of the slow tier, so the fast gate
never runs it, and it passes on its own: `dotnet test tests/Economicon.Quality.Tests --filter
"FullyQualifiedName~ModWidgetKindNamesTests|FullyQualifiedName~SdlStaysUnloadedTests"` passes both tests. A
whole run of the assembly (`dotnet test tests/Economicon.Quality.Tests --no-build`, 568 tests, 6m52s) fails it
every time: an earlier fixture of the assembly has already loaded `Economicon.UI` into the test process, so the
precondition of what the test proves no longer holds. What the test asserts of the process (loaded, and no SDL)
cannot be read in a process another fixture has loaded the retained UI in. The engine suite's screen-opening
scenario this goal added (`src/Economicon.Cli/EngineSuite.ScreenOpen.cs`), run in process by the pass fixtures
(`PassBaselinesTests`, `EngineSuitePass`), is the first suspect; the fixing session confirms which fixture it is.

This is the goal's own doing: on `main` the test made no claim about `Economicon.UI`, and the claim is goal.md's
*Visible* item ("a test shows it loads `Economicon.UI` and never SDL"). So it is a *Done when* item that is not
met in a whole run, and it becomes a task rather than a follow-up (workflow doc, *Keep the goal the size it was
approved at*): **T12** in plan.json. Dropping the "not loaded before" check to get green is not open to an agent
(workflow doc, *Stop for the owner*, weakening a check); the fix is to read that proof in a process whose loads
are the verb's own doing.

No adversary round ran this session: the skill's step 1 wants the gate green before the review, and a review
session does not do tasks. The next session does T12, then `finish-goal` starts again from step 1.

## T12 (2026-12-24): the screen check's loads are read in a load context of its own

**What changed.** `SdlStaysUnloadedTests` no longer asks whether the default load context had
`Economicon.UI` before the screen check ran. It runs the verb out of a context of its own - the new
`tests/Economicon.Quality.Tests/EconOfItsOwn.cs`, an `AssemblyLoadContext` over the `econ.dll` the build
leaves beside the tests, resolving every engine assembly through an `AssemblyDependencyResolver` over
`econ.deps.json` - and reads that context's `Assemblies`. Three asserts replace the old pair: the context
loaded `Economicon.UI`, nothing it loaded names SDL, and nothing in the process names SDL. The native-module
reading is unchanged, because a native library is loaded per process however many contexts there are, and
nothing else in the assembly starts SDL (the fixture's first assert still holds in a whole run).

**What was wrong.** Not the engine suite's screen-opening scenario, the task's first suspect. The precondition
cannot hold in this assembly at all: 567 tests run before this fixture in a whole run and more than one of
them brings the retained UI into the default context. `InterfaceKeysStayInThePackTests` alone settles it - it
calls `Enum.GetValues<NavigationAction>()`, which cannot run without `Economicon.UI` loaded - and the suite's
screen-opening scenario reaches it too whenever a pass runs in process. Which one gets there first does not
matter and was not pinned down: a reading taken from the default context is not this verb's own doing whoever
took it there, which is why the fix moves the reading rather than the fixture.

**Evidence.**
- Red before, in the state the goal was handed over in: `dotnet test tests/Economicon.Quality.Tests
  --no-build`, 569 tests, 7m08s, **2 failed** -
  `SdlStaysUnloadedTests.EconInfoEconContentValidateAndEconBenchEngine_LoadNoSdl_WhereTheInputFrameScenarioLoadsIt`
  at line 91 ("the retained UI was loaded before this"), and `EconProcessTests.InfoJson_ExitsZero_...`, which
  read 23 job threads in this process and 15 in the one it started, the owner's own game taking cores between
  the two readings. The second is not this goal's: it is the one fact about the machine in that line, and it
  passed in the run after it on the same binaries.
- Green after: the same whole run, 569 tests, 13m58s, **all passed** (the PC was busier, which is why it took
  twice as long).
- `pwsh -NoProfile -File scripts/check.ps1`: build ok, fast tests ok, guard scan ok, GREEN in 146.4s.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: build ok, guard scan ok, **RED in 883.1s** on
  `EconProcessTests.InfoJson_ExitsZero_...` alone, 23 job threads against 15 again. This fixture's test passed
  in it, which is what T12 is about; the one that failed is the job-thread reading below, now **T13**.

**Each assert was broken to see it fail.**
- `econ.Loaded` contains `Economicon.UI`: with the verb changed to `help`, a verb that reaches no
  presentation, the context holds `econ`, `Economicon.Content`, `Economicon.Sim`, `Economicon.Core`,
  `Economicon.Authority`, `SampleBasePack` and `IdleGame` and the assert fails. So the reading discriminates,
  and a verb that stopped going through the retained UI would fail it.
- Nothing names SDL: with a frame of the presentation suite started before the screen check, the assert fails
  on `SDL3-CS.dll`, `SDL3.DLL` and `SDL3-CS`. So SDL coming in with the verb still fails the test.
- A pack holding a def of an unknown type fails the exit-code assert (exit 1), so the pack the test writes is
  read as a pack of screens and not passed over.
- One break the test does **not** catch, worth knowing: the verb loads `Economicon.UI` for a pack that holds
  no defs at all, because the presentation def types are registered before any pack is read. The assert
  proves the verb loads the retained UI, which is what goal.md's *Visible* item claims; that a layout is read
  and checked through it is what T1 to T9's own tests prove.

**What I looked at, not only the tests.** `econ content validate` over a scratch pack holding the same screen
the test writes (a column holding a text widget): `1 screen / screens:main at screens defs/screens.json:2`,
`0 themes`, `0 text tables`, `no faults`, with the two widgets listed with their fields and lines above it.

**Decisions.** The one choice with a real trade-off is recorded as A10 in questions.md: where to read what the
verb loaded. A child `econ` process, the task's first suggestion, cannot be read on macOS (the runtime can
name only the executable of another process there) and production code cannot report it either, since
`AppDomain.CurrentDomain` is banned outside the mod loader; a test project of its own would mean a fifth
project in all four gate filters. The load context reads both claims on every system the gate runs on.

**Notes for review, with reasons.** One new line:
- `tests/Economicon.Quality.Tests/EconOfItsOwn.cs:51` suppresses `IL2026` on the context's `Load` override:
  an override may not carry `[RequiresUnreferencedCode]` when the base member does not
  (`AssemblyLoadContext.Load` does not), so the annotation sits on the two callers instead - the constructor
  and `Run` - and on the two test members that reach them. `src/Economicon.Mods/PackAssemblies.cs` suppresses
  the same rule for the same reason. No test of this project is trimmed.
- The older `tests : test removed or renamed` line for this fixture's test is T1's rename, with its reason
  above at the T1 entry; nothing renamed a test here.

**What is left red, and why it is a task.** `EconProcessTests.InfoJson_ExitsZero_...` compares the whole JSON
line `econ info --json` writes against one built in the test process, and the only fact about the machine in
that line is the job-thread count - `Environment.ProcessorCount - 1` (`src/Economicon.Cli/JobThreads.cs:16`),
which on Windows is the processors a job lets the process use. The agent job changes that set while the owner
plays (`scripts/agent-job.ps1`), so the test process read 24 processors and the `econ` it started read 16: a
check that holds only while the set stands still, which is the one thing the workflow says a check on this PC
may not be. It is not of this goal - it fails the same way on the commit the goal started from - but goal.md's
*Done when* asks for a green full gate, so it earns a task rather than a follow-up: **T13**.

## T13 (2026-12-24): econ info's line holds while the PC's cores are taken away

**What changed.** The test that compares the whole `econ info --json` line
(`tests/Economicon.Quality.Tests/EconProcessTests.cs:39`) now starts that econ knowing how many logical
processors it may use, and builds the count in the expected line from the same reading. `RunningCommand.Start`
takes the environment to set in the program it starts (one more argument, defaulted to none, so its other
call sites are unchanged). No production code changed; the test still asserts the whole line, exit code and both streams, the
job-thread count included.

**Why it was red.** The count is the one fact about the machine in that line
(`src/Economicon.Cli/JobThreads.cs:16`, the processors the process may use less one). The processors a process
may use are fixed as it starts, so the test process and the econ it starts seconds later each read their own.
On this PC they disagree: the agent job confines agent work to a set of processors, and the set it would be
made with now is not the set the job that holds the running sessions was made with --
`pwsh scripts/agent-job.ps1 -Show` printed `agents get processors 16-31 (mask 0xFFFF0000)` over members
running at `affinity 0xFFFFFF00`, which is 16 against 24: exactly the two readings in the failure.

**Decision record below**; three probes, each run in this session:
- *The two readings differ, fix not yet in.* With every started program given 8 processors fewer
  (`DOTNET_PROCESSOR_COUNT` in `RunningCommand`), the test failed on `"jobThreads":15` against an expected
  `"jobThreads":23` -- the owner's failure, to the number.
- *The pin beats what the machine would tell the child.* Inside the agent job, which allows 24 processors,
  `econ info --json` reports `"jobThreads":23`; the same econ given 32 reports `"jobThreads":31`, and given 16
  reports `"jobThreads":15`. So the count the test hands over wins over the job's own limit, in both
  directions, which is what makes the line stand still. (Plain process affinity does not move the reading at
  all on this machine: a pwsh at affinity `0xFFFF` started a child that still read 24. The job object is the
  mechanism, not process affinity.)
- *econ reporting a count that is not the default.* With `EngineDescription` reporting
  `Environment.ProcessorCount` instead of `JobThreads.Default`, the test failed on `"jobThreads":24` against
  an expected `"jobThreads":23`. So the assert still holds econ to the default for the processors it may use.

**Evidence.**
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput"`:
  1 passed, 205 ms.
- `pwsh -NoProfile -File scripts/check.ps1`: build ok, fast tests ok, guard scan ok, GREEN in 125.4s.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: build ok, **all tests ok in 965.1s**, guard scan ok,
  **GREEN in 1,111.3s**. This is the run the goal's *Done when* asks for, and the first green one on the
  branch; the two runs before it failed on this one test.

**What I looked at, not only the tests.** `econ info` by hand: `Runtime: .NET 10.0.16, 24 logical cores` /
`Job threads by default: 23 (the logical cores less one, at least one)`, and the same econ told it may use 6
printing `6 logical cores` / `Job threads by default: 5`. So the count follows the processors the process may
use, through the runtime's own reading, with nothing in econ that knows it is under test.

**Notes for review, with reasons.** One new line:
- `tests/Economicon.Quality.Tests/EconProcessTests.cs:55 : skips or retries a test` is the guard scan matching
  its own pattern `\[.*\b(Ignore|Explicit|Platform|Retry)\b` against the expected JSON line, which lists
  `Economicon.Platform` inside a `[`. Nothing is skipped, ignored, retried or made conditional; the line is in
  the diff only because the count in it is now built from the reading handed to the child.

**Follow-up noticed.** `Machine.OfThisProcess()` (`src/Economicon.Cli/Machine.cs:32`) reads the same count for
the four facts a benchmark baseline is stored under, so a baseline recorded while the job holds 16 processors
is filed under a different machine than one recorded at 24. Nothing reads it in the gate today; it is worth
knowing for the measurements T10 waits on, which are taken on this PC.

### Decision: how to make a line holding a machine fact stand still (T13, 2026-12-24)
**Options:**
- *Tell the child how many processors it may use* (`DOTNET_PROCESSOR_COUNT`). The runtime answers
  `Environment.ProcessorCount` with it and leaves affinity and any CPU quota out of the answer, so the two
  readings cannot drift apart. The whole line stays compared, the count included, and production code and the
  verb's own path are untouched. Costs one argument on the test's process helper.
- *Read the count out of the child and compare against that.* Needs a second fact in the JSON line or a second
  process to ask, which is a change to a public line for a test's sake.
- *Take the count out of the comparison, or widen the matcher.* Ruled out by the task and by the rule on
  weakening a check: the count is the only evidence in the gate that the verb reports what it reads.
**Sources:** `dotnet/runtime` `src/coreclr/inc/clrconfigvalues.h`, read this session:
`RETAIL_CONFIG_DWORD_INFO_EX(EXTERNAL_ProcessorCount, W("PROCESSOR_COUNT"), 0, "Specifies the number of
processors available for the process, which is returned by Environment.ProcessorCount",
CLRConfig::LookupOptions::ParseIntegerAsBase10)`, with the header's rule "CLRConfig will look in environment
variables (adding DOTNET_ to the name) for this value"; and `src/coreclr/vm/util.cpp`, where
`GetCurrentProcessCpuCount` takes a configured value of 1 to 65535 *before* process affinity, CPU groups and
the Windows job CPU rate cap ("If the configuration value has been set, it takes precedence. Otherwise, take
into account process affinity and CPU quota limit."). No learn.microsoft.com page documents the variable;
`https://learn.microsoft.com/en-us/dotnet/api/system.environment.processorcount` does say the value "is fixed
at .NET runtime startup for the process lifetime", which is why two processes read different counts at all.
Measured here, inside the agent job that allows 24 processors: no pin -> 23 job threads, pinned to 32 -> 31,
pinned to 16 -> 15.
**Chosen:** tell the child. It is the only option that keeps the whole line under comparison without touching
what econ prints, it works the same on every system the gate runs on (the override sits ahead of the
platform split in `util.cpp`), and this test always starts the JIT build through `dotnet`, so no NativeAOT
question arises. To change it later: drop one argument at one call site.

## Adversary round 1 (2026-12-24): FIX FIRST

The branch was handed over green: `pwsh -NoProfile -File scripts/check.ps1 -Full` at `0a8dd01f` is **GREEN in
956.0s** (build 101.2s, tests (all) 839.5s, guard scan 15.3s) with the eleven notes and nothing else, and the
adversary's own fast check in its worktree was green in 216.8s. Its verdict is **FIX FIRST** on three findings.
Both of the blocking ones were re-run here before anything was written down, because a review that only one
session has seen is not evidence.

**1. The 5,000-widget screen blows the frame budget, and the cost grows faster than the screen (task: T14).**
`econ bench engine --only engine:screen-open-under-load --json` in Release on this PC: maximum frame
**155,938,200 ns against a budget of 13,900,000 ns**, one hitch, and the screen's first frame **525 ms after
the request against the 250 ms goal.md allows**; `passed:0, failed:1`. The adversary's two passes read 128 ms
and 135 ms with first frames of 409 ms and 622 ms, so the 9x to 11x gap is not this PC being busy. Its cause is
measured, not guessed: opening at 1,250 / 2,500 / 5,000 / 10,000 widgets costs 9.0 / 51.6 / 181.5 / 659.3 ms,
about 3.6x per doubling, because `ScreenLibrary.AddTheWidgets` (`src/Economicon.UI/ScreenLibrary.cs:127`)
rescans every widget of the screen once per holder, and the load's `TheWidgetNamed`
(`src/Economicon.UI/ScreenLibrary.Load.cs`) is a linear scan called per widget and per nesting level. Grouping
the widgets by holder once took 5,000 widgets from 181.5 ms to 38.2 ms and 10,000 from 659.3 ms to 8.5 ms in
the adversary's probe, so the scan is the whole of it. Warmed frames are linear and fine (0.3 ms at 5,000) and
the zero-allocation proofs are untouched.

This is *Done when* 6 ("Opening does not stall a frame") and goal.md's own *Performance* budget, at the goal's
own size, in the scene the goal built: a task, not a follow-up. It is also why it must be fixed before T10
rather than by it - T10 records a baseline, and a baseline recorded now would bake in a 150 ms hitch, after
which the only move left is loosening a budget, which is not an agent's to make.

**2. The five mistakes *Done when* 2 names are reported in two runs, not one, and an unknown binding is never
named as one (owner question Q1, and T15 for the half that is ours).** A pack holding exactly the five faults
the item lists reports two of them - the repeated widget ID and the value of the wrong type, both of the def
stage - and only after those are fixed does a second run report the unknown widget kind, the unknown style
class and the screen's view model. The test that stands for this item
(`ContentValidateScreenTests.ContentValidate_APackOfFiveMistakesInOneLayout_ExitsOneAndReportsEveryOneOfThem`)
uses five faults that all sit inside the layout stage, so nothing in the suite notices. Every one of the five
does carry its pack, file and line and does exit 1; what fails is "all are reported in one run" for a pack that
mixes the stages.

The cause is the stage gate `ContentLoad.Complete`, which design section 7 gives every loading stage of the
engine, and which A5 already recorded as an `Owner review:` assumption. Closing it means either changing that
gate for every stage - a departure from the design doc - or restating the item in goal.md. Both are the
owner's (workflow doc, *Stop for the owner*), so it is parked as **Q1** and no task guesses at it. The half
that is ours is the binding: a property no view model has should be its own fault with its own line, which it
can be once the tool knows a view model at all - that is T15.

**3. Neither layout pack this goal committed can be read by `econ content validate` (task: T15).** Confirmed
here: `econ content validate testmods/packs/testpack-layout-base --json` exits 1 with one fault,
`unknown-view-model: 'testpack.floor:warmth' is no view model this game registered. Registered: none.`, and
`presentation.screens` is `{"total":0,...,"shown":[]}`; `testpack-mod-screens` exits 1 on
`unknown-widget-kind: 'testmod:warmth-bar'`. A bind-free pack lists correctly, so the T9 listing itself works -
it is the goal's own packs the tool cannot read. That matters twice over: goal.md's *How the owner will check
it* is exactly this command on exactly these packs, and *Done when* 5 asks the tool to list every screen with
its pack. A4 chose to leave the tool knowing no view models and named the one-line change that would undo it
(`src/Economicon.Cli/ContentCommand.cs`, `TheDefsOf`); the review is what shows that choice was wrong for the
goal's own use, so T15 reverses it and A4 is rewritten when it does.

**Nothing is disagreed with.** All three findings reproduce.

**Notes the adversary read.** All eleven gate notes have a reason, and it judged that none hides a failure: the
`IL2026` suppression is on an `AssemblyLoadContext.Load` override in a test, and the renamed SDL test is the
same test with the screen check added. T12 and T13 were probed directly and both hold - the screen check really
runs in a load context of its own and asserts the retained UI loaded there with no SDL, and `econ info`'s whole
JSON line including the job-thread count is still compared exactly, with only the test changed.

**Probes that held, worth knowing they were tried.** Registering a fifteenth engine widget kind with no file
path fails the every-kind test with "Missing (1): engine:another-field". The committed data mods really move a
widget four levels down by ID alone, patch, remove, add a screen, apply in load order, and report a clash as
`OperationOnMissingDef` at the patching pack's line. `testmod:warmth-bar` is named by ID in the mod's own pack
with its extra property under the mod's own def type, with no engine file naming either. Faults carry pack,
file and line for every kind tried from the CLI. Screens publish sorted by ID and faults re-sort by pack, path,
line and column with ordinal comparisons; nothing new reads a clock, a core count or a hash order. Zero bytes
per warmed frame is measured over 2,000 frames with quads asserted drawn. All three new `--json` listings are
bounded and page with `--skip/--limit`.

**The derivation nobody had written down.** *Done when* 7's "`tradegame-game`'s gate passes unchanged" has no
line in this file. The derivation: that repo is not on this machine, this branch changed nothing under
`quality/` (the shared build and analyzer settings a game repo consumes) and removed no public member - every
`PublicAPI.Unshipped.txt` line of this goal is an addition, and the two replacements (`ScreenBindings.Of`,
`WidgetType.StateFrom`) have every call site inside this repo. So nothing a game repo compiles against moved.
It is still the pull request's CI that proves it.

**Follow-ups from the review (not tasks).**
- A data mod that removes a container reports `widget-not-on-the-screen` against the *base game's* file rather
  than the mod's, and the modder must remove every descendant by hand. The owner's line says "remove a panel".
- A widget may be held by a kind that holds no children (a text widget inside a text widget) with no fault; it
  is built and never laid out. A tooltip may name itself in `belongsTo` with no fault.
- A widget dropped for its own fault produces a follow-on fault for each of its children, which is the thing
  A5's staging argument says the engine avoids.
- `ScreenLibrary._loaded` is a plain field written by the loading thread and read by the frame thread. The
  bench scene publishes it safely through its own `volatile bool _read`; a game calling `Load` off-thread has
  no barrier of its own.
- The read stage is quadratic as well (164 ms at 5,000 widgets, 642 ms at 10,000), so `econ content validate`
  gets slow on big packs even once the opening is fixed. T14 covers the read path for that reason.
- The bench scene is `MayAllocate = true`, so no pass catches a steady-state allocation of a pack screen;
  `ScreenBindingAllocationTests` and `ScreenChartAllocationTests` carry that proof instead.

## 2026-12-24 — Main merged after adversary round 1 (orchestrator)

`origin/main` (38ecda50, with the widget tree served over the control channel) is merged. Every widget a screen file
declares is now added under its own `pack:name` (`ScreenLibrary.AddTheWidgets`), so an agent reads and clicks it by the ID its
author wrote; emptying the tree forgets those IDs too. Two tests in `ScreenOpenTests` hold both. T14 rewrites that method:
keep the ID on the add. T14 and T15 are what stands between this goal and its second review.

`ScreenLoadThreadTests` counted the frames that happened to land beside a load and got none on a busy PC. It now holds one
widget's check open until a frame that started after it was drawn, so it asks the same question whatever the PC is doing.

## 2026-12-24 — T14: a screen costs the same per widget however big it is

**What changed.** Four scans over the whole screen, one per widget, are gone.

- `ScreenLibrary.AddTheWidgets` grouped the screen's widgets by their holder once (`TheWidgetsByTheirHolder`)
  instead of walking the whole screen again for every holder it filled. The walk is still breadth-first,
  holder by holder, and each group keeps the order its packs declared it in, so the tree a screen builds is
  the same tree, widget for widget and ID for ID, as before.
- The load's three per-widget lookups now read a dictionary built once: `TheWidgetsByTheirId` for the holder
  and tooltip checks (`ReportAWidgetThatIsNotThere`) and the nesting walk (`ScreenLibrary.Nesting.cs`), and
  `TheScreensByTheirId` for "is this screen declared" and for the binding checks, which had a `screens.Any`
  and a `TheScreenNamed` walk per widget. `TheWidgetNamed` and `TheScreenNamed` are deleted.

Two defs of one ID are the content database's own fault to report, so both indexes keep the first of each,
which is the widget a walk would have found. No dictionary is ever enumerated: order comes from the widget
list and from the queue, so a load reports the same faults in the same order on every machine.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` — `GREEN in 134.2s`, the same eleven review notes as
before and no new ones. `ScreenScaleTests` (new, `[Category("Slow")]`, `tests/Economicon.UI.Tests`):
`Load_AScreenOfTwiceTheWidgets_CostsAboutTwiceAsMuchAndNoMore` is the probe and
`LoadAndOpen_ScreensOfEverySizeTheGoalNames_HoldEveryWidgetAndSayWhatTheyCost` the four-size report. Every
other screen test — kind by kind, bindings, the data mod, the C# mod, the allocation passes — is unchanged and
green, so a warmed frame of an open screen still allocates 0 bytes.

**The numbers, Release, this PC, with the owner's machine busy (the gate reported other programs using 43% of
it).** Each figure is the shortest of five attempts; an opening is the shortest of five runs of ten openings,
measured from a settled heap, because a single opening of a millisecond or two is close to the clock's noise.

| Widgets | Read before | Read after | Open before | Open after |
|---------|-------------|------------|-------------|------------|
| 1,250 | 23.5 ms (0.0188 a widget) | 12.4 ms (0.0099) | 8.3 ms (0.0066 a widget) | 0.2 ms (0.0002) |
| 2,500 | 51.1 ms (0.0204) | 15.1 ms (0.0061) | 33.7 ms (0.0135) | 0.4 ms (0.0002) |
| 5,000 | 138.1 ms (0.0276) | 24.5 ms (0.0049) | 131.4 ms (0.0263) | 0.9 ms (0.0002) |
| 10,000 | 517.0 ms (0.0517) | 44.2 ms (0.0044) | 576.2 ms (0.0576) | 2.0 ms (0.0002) |

Before, the cost per widget tripled from 1,250 to 10,000 widgets in both stages. After, opening costs 0.0002 ms
a widget at every one of the four sizes and reading *falls* per widget (0.0099 to 0.0044) as the pack's own
fixed cost spreads over more of them. A 5,000-widget screen is built in 0.9 ms, against a 13.9 ms frame.

**The probe, and that it catches the revert.** The probe reads 10,000 and 20,000 widgets, not 5,000 and
10,000: the arrays a tree of 5,000 widgets keeps are small enough for the runtime to hold beside short-lived
objects and those of 10,000 are not, so a doubling from 5,000 measures that crossing as much as the work (it
read 4.6 at one point with the fix in). Past it the doubling is steady: three runs in a row gave 1.98, 1.95
and 1.98 for reading and 2.47, 2.47 and 2.41 for opening, against a limit of 3.2 (`MostOfTwice` 1.6, twice
over). With `src/Economicon.UI` reverted to `HEAD` and the test left as it is, both assertions fail: reading
3.83 (1692.9 ms against 441.7) and opening 4.06 (2183.0 ms against 538.2). The limit sits a quarter below the
4.0 a cost that grows with the screen gives and a quarter above the 2.5 it gives now, which is why the probe
takes the shortest of several attempts rather than an average: another program on the PC can only ever make a
pass longer.

**What was looked at, not only the tests.** A pack of a 5,000-widget screen (a column, 250 rows of 20 text
widgets) written into a scratch folder and read by the engine's own tool:
`econ content validate <pack> --json` exits 0, reports `"ok":true`, no faults, and
`"screens":{"total":1,...,"shown":[{"id":"bigscreen:main","pack":"bigscreen","file":"defs/screens.json","line":2,"view":null}]}`.
On the way there, a stray comma in the generated file came back as
`binding / stray-character / bigscreen / defs/screens.json / line 2 / column 55`, so a big pack's faults still
carry their place. The scratch folder was removed afterwards.

**The budget verdict is still T10's.** T14's first acceptance item asks for
`econ bench engine --only engine:screen-open-under-load --json` against 13.9 ms and 250 ms. goal.md's
*Performance* holds every timing on this PC until the owner lifts the 2026-12-22 pause and says those are
never run early, so the bench was not run; the item's own work — the fix, the probe, the before-and-after
numbers — is done and above. Recorded as **A11**.

**Follow-ups noticed (not tasks).**
- `ScreenLibrary.Open` still asks `loaded.Widgets.Where(widget => widget.Screen.Equals(screen))` of every
  widget of every screen in the load. That is linear in the load, not in the screen, so it costs nothing at
  the sizes here; a game with a hundred screens open and close pays for all of them on each open.
- `ReportLooksAndWordingsNothingDeclares` asks `AnyStyleSets` per widget, which walks every style def of the
  load. It grows with widgets times styles, so a themed 5,000-widget screen would pay for it; nothing the goal
  loads has enough styles for it to show.

## 2026-12-24 — T15: the engine's own tool reads the packs of screens

**What changed.** A pack now says in data what its screens read, so a run with no game behind it checks the
whole of a layout. `econ content validate testmods/packs/testpack-layout-base --json` exits 0 and lists
`testpack.floor:ledger` with its pack, file, line and view; before this it exited 1 with no screens listed, on
`unknown-view-model: 'testpack.floor:warmth' ... Registered: none.`

- `ViewDef` (`engine:view`), with `BoundValueDef` and `ColumnCountDef`: an ID, the values it holds (a name, a
  kind of `text`, `whole`, `fixedPoint`, `truth` or `rows`, and for rows how many columns each holds) and the
  names of the commands it gives. Registered beside the other six presentation def types in
  `PresentationDefsModule`, so every verb that reads content knows it.
- `ScreenLibrary.Views.cs` reads those declarations before the screens, because a declaration may be written
  after the screen naming it, and turns each into a `ViewModelType.Declared`: the same four lookups a
  generated view model gives, over the names the pack wrote. `TheScreen` takes a registration first and a
  declaration only where there is none, so a running game is checked against the view model it actually binds
  through and nothing about a game's load changed.
- Nothing is ever bound through a declaration. `ScreenLibrary.Open` now refuses a screen written against a
  view model when it is handed no bindings at all, naming the view model it needs. That hole was there before
  (the guard only compared two IDs and let null through), and a declaration widens what reaches it, so it is
  closed here: a declaration says what the names are and holds no value of any of them.
- `ScreenLibrary.Load.cs` passed 400 lines with the new reading in it, so the view-model half moved to its own
  partial, the way the binding, look and nesting halves already sit in theirs.

**Why in data and not in the tool or from a pack's code.** Recorded as **A4**, rewritten: registering a view
model inside the tool invents game content that exists only for the tool, and a pack's own code bringing its
view models wants a way for a pack to carry presentation code, which this engine has none of. A declaration
beside the screens is read by whoever reads the files and costs a game nothing. Its one cost: a declaration
and a game's own view model are two statements of one shape and nothing compares them. The game's own load
still catches a real mismatch, against the real registration.

**The committed packs are now read by the tool, every one of them.**
`ContentValidateLayoutPackTests` finds every pack under `testmods/packs` whose files declare a screen or a
widget and runs `econ content validate` over it with the packs its manifest depends on, against a written-down
ending, screen list and fault kind. The folders found on disk must be exactly the ones the list covers, so a
layout pack committed later fails the first test rather than going unread. Today: the base pack and the two
data mods over it exit 0 and list their screens; the clashing mod exits 1 on `operation-on-missing-def`, the
broken mod on `widget-not-on-the-screen`, and the C# mod's own pack on `unknown-def-type` (**A12**: a verb
that reads content runs no game, so neither the mod's widget kind nor the def type it declares is among the
ones such a run knows; the pack is read by the game that loads it, and that is now written down as its
expected ending rather than left as a surprise). `tests/Economicon.Cli.Tests` copies every committed pack to
its output for this, as `tests/Economicon.UI.Tests` already did.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` — `GREEN in 173.6s`, the same eleven review notes as
before and no new ones. Reverting the declaration from the base pack and leaving the tests as they are fails
four of the seven new cases. New tests: `ContentValidateLayoutPackTests` (7 cases, fast),
`ContentValidateScreenTests.ContentValidate_AScreenBoundToAValueItsOwnPackDeclares_ExitsOkAndNamesNoFault`,
`...ABindingTheDeclaredViewHasNoNameFor_ReportsThePackTheFileAndTheLine` (`unknown-binding`, with the pack,
the file and the line the binding was written on, which is *Done when* 2's "unknown binding" reached through
the tool for the first time), `...AViewDeclaringAKindOfValueTheEngineHasNone_ReportsTheLineItWasWrittenOn`,
and `ScreenBindingTests.Build_AScreenWrittenAgainstAViewModelGivenNoBindings_IsRefusedNamingTheOneItNeeds`.
Every screen test that was green stayed green, the C# mod's 51 included.

**What was looked at, not only the tests.** `econ content validate testmods/packs/testpack-layout-base --json`
reports `"ok":true` and
`"screens":{"total":1,...,"shown":[{"id":"testpack.floor:ledger","pack":"testpack.floor","file":"defs/screens.json","line":15,"view":"testpack.floor:warmth"}]}`,
with the declaration itself among the engine defs, every one of its 26 values at the line it was written on.
That is goal.md's *How the owner will check it*, run as it is written there.

**One review note's reason.** `src/Economicon.UI/PublicAPI.Unshipped.txt` gains the three new def records and
`ScreenLibrary.ViewDefType`; every line is an addition, and a pack declaring no view loads as it did before.
`tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj` copies the committed packs so the new test can read
them.

**Follow-ups noticed (not tasks).**
- Nothing compares a pack's declaration with the view model a game registers under the same ID. A check that
  every declared value is a value of the registration, with the same kind and column count, would make the
  tool's verdict say something about the game as well as about the files.
- `ScreenLibrary.Open` still has no way to open a screen whose view model is only declared, which is right,
  but a tool that wanted to lay such a screen out for a picture could not.
- The scale probe `Load_AScreenOfTwiceTheWidgets_CostsAboutTwiceAsMuchAndNoMore` read 14.5 ms against a 13.7
  limit in a **Debug** run on a PC 66% busy, and passes in Release, which is where the gate and CI run it. It
  is a Debug-build artifact of a timing probe, not a regression.

## Adversary round 2 (2026-12-24): FIX FIRST — confirms both fixes, finds the guard itself unreliable

The branch went into round 2 at `860ce9bc` with `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in
1,260.0s** (build 95.2s, tests (all) 1,145.9s, guard scan 18.8s) with the same eleven notes and nothing else.
Round 2 confirms round 1's fixes only; it swept nothing new.

**Both of round 1's own findings are fixed, reproduced by the adversary in its own worktree.**

- *Finding 1 (T14), the screen that cost more than its size.* Opening 1,250 / 2,500 / 5,000 / 10,000 widgets
  now costs **0.2 / 0.4 / 0.9 / 2.3 ms** — 0.0002 ms a widget at every size — against round 1's
  9.0 / 51.6 / 181.5 / 659.3 ms. A 5,000-widget screen is built in 0.9 ms inside a 13.9 ms frame. Reverting
  only `ScreenLibrary.AddTheWidgets` to its per-holder rescan puts opening back to 8.3 / 32.0 / 109.2 / 512.4 ms,
  and reverting only the by-ID lookups puts reading at 5,000 back from 25.1 ms to 287.4 ms and at 10,000 from
  42.8 ms to 915.4 ms; the probe fails on the opening assertion in the first case and the reading assertion in
  the second, so each half of the fix is guarded separately. The widget IDs still enter the control tree as
  `pack:name` inside the regrouped loop, and `ScreenOpenTests`, `ModdedScreenTests` and
  `ScreenBindingAllocationTests` are 21 of 21 green in Release.
- *Finding 3 (T15), the goal's own packs the tool could not read.* `econ content validate
  testmods/packs/testpack-layout-base --json` exits **0**, `"ok":true`, no faults, and lists
  `{"id":"testpack.floor:ledger","pack":"testpack.floor","file":"defs/screens.json","line":15,"view":"testpack.floor:warmth"}`
  — goal.md's *How the owner will check it*, run as it is written. Deleting the pack's `engine:view` def fails
  4 of `ContentValidateLayoutPackTests`' 7 cases with the old `unknown-view-model … Registered: none.`, so the
  on-disk sweep really guards every layout pack the repo commits. Finding 2's half that was ours holds too:
  changing `"binding": "Place"` to `"Plaice"` in a copy of the pack exits 1 with one fault,
  `unknown-binding … has no bound property called Plaice. It has Place, Warmth, average, Freezing, Readings,
  Stations.` at `defs/screens.json:31:16`. `src/Economicon.UI/PublicAPI.Unshipped.txt` gains 40 lines, all
  additions; `unknown-binding` was an existing fault kind, so no new kind was needed; A4 is rewritten.

**The one finding: T14's probe test is not a reliable guard (`tests/Economicon.UI.Tests/ScreenScaleTests.cs:63`,
`Load_AScreenOfTwiceTheWidgets_CostsAboutTwiceAsMuchAndNoMore`).** The adversary ran it 18 times in Release and
it **failed 7 of 18 with the fix in place**; the doubling ratio it compares against its 3.2 limit came in at
0.94, 1.22, 2.49, 2.87, 3.28, 3.40, 4.73, 4.78, 4.86, 5.83 and 6.16, straddling the limit rather than sitting
under it. Re-run here before it was written down, 6 times in Release on this PC: **2 failures of 6**, one on
the opening assertion (`Expected ≤ 6.42 / But was 9.73`, 20,000 widgets opening in 9.7 ms against 10,000's
2.0 ms) and one on the reading assertion (`Expected ≤ 299.2 / But was 315.7`). The test's own premise is what
breaks: its comment argues another program on the PC can only make a pass longer, but a 20,000-widget screen
allocates about twice what a 10,000-widget one does, so load and collection lengthen the larger size
disproportionately and the ratio is not load-neutral. Shortest-of-5 does not settle it at these sizes. Because
the test is `[Category("Slow")]`, this makes `check.ps1 -Full` and the pull request's CI red at random — the
full run above passed on one sample and two of my six runs since did not.

This is **not** the fix being wrong: at the four sizes goal.md's own scenario names, the per-widget cost is flat
and the reverted fix is 7.8x worse, so a probe that asserts the per-widget opening cost at 1,250 / 2,500 /
5,000 / 10,000 stays within a factor of the smallest would separate fixed from reverted by a wide margin and
would not ride on a doubling in the noise. That is what the fix should be. **Round 2 adds no task for it**
(finish-goal, step 4: after a second round that still found real problems, the findings go to the owner), so it
goes to him in the summary with the status "needs owner".

**Nothing is disagreed with.** The finding reproduces here.

**Round 2's notes (non-blocking).**
- `econ bench engine --only engine:screen-open-under-load --json` is still over budget on a PC running ten
  other worktrees: best of three is a maximum frame of 18,497,400 ns against 13,900,000 ns and a first frame
  270 ms against 250 ms, against round 1's 155,938,200 ns and 525 ms — about 8x better and within sight of the
  budget, but unproven until T10's quiet window. In that same pass the frames with no screen on them
  (`table-load` alone) reached 15,541,600 ns while `table-load` benched on its own reads 2,674,700 ns with no
  hitch, so part of the screen scenario's maximum is the reading thread's garbage pausing the frame thread.
  Opening 5,000 widgets allocates about 6 MB in one frame and the bench scene is `MayAllocate = true`, so no
  pass catches that; `ScreenBindingAllocationTests` and `ScreenChartAllocationTests` carry the per-frame proof.
- `testmods/packs/testpack-mod-screens` still exits 1 from the tool, now on `unknown-def-type:
  'testmod:warmth-bar-widget'` at `defs/screens.json:12` rather than `unknown-widget-kind`; T15's fourth
  acceptance item allows this and A12 records why, and the new pack test writes that ending down as expected.
- `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj` now copies `testmods/packs/**/*` wholesale on top of
  the five per-pack `Content` items that were already there; it builds and the duplicates resolve, but those
  five items are redundant now. Follow-up.
- A pack's `engine:view` declaration and a game's real view model are two statements of one shape and nothing
  compares them (A4 says so plainly); a declaration that drifts from the code leaves the tool's verdict silent
  about the drift. Follow-up.
- `ScreenLibrary.Open` still asks `loaded.Widgets.Where(widget => widget.Screen.Equals(screen))` of every
  widget of the whole load, which is linear in the load rather than in the screen. Already a follow-up above;
  it bites a game with many screens before it bites this goal.
- The eleven gate notes are unchanged from round 1, which cleared every one of them; nothing since removes,
  skips or loosens a test, raises a budget or adds a suppression.
- One flake seen and dismissed: the adversary's first fast check went red on
  `Economicon.Host.Tests.GameHostTests…BoundRowsShowTheNewestPublicationAndReportOnlyTheRowsThatMoved`
  (`TimeoutException` at tick 1), which passes alone, predates this goal and is untouched by the diff.

## 2026-12-24 — Round 2's finding: the scale test no longer rides on a doubling (orchestrator)

`ScreenScaleTests` now compares a widget's cost at 1,250 and at 10,000 widgets, eight times apart, the shortest of ten
attempts, with a limit for each stage: opening may cost 6 times as much per widget, reading 1.5 times. Readings, Release, this
PC under six agents: sound, opening 2 to 4 times over 24 runs and reading 0.2 to 0.9; with every holder looking through the
whole screen again, opening 7.0 to 8.0 (2 of 2 red); with every nesting check doing so, reading 3.3 to 4.6 (2 of 2 red).
The limits are the test's own, not goal.md's: its frame budgets are T10's and stay as they are.

## 2026-12-24 - T10: measured on the quiet PC; the opening frame is at its limit, so T10 stays open (orchestrator)

**Conditions.** `main` at `cb31560b`, Release, 23:36 to 23:46, owner away nine hours, no game, every agent paused, 3 % of
the PC in use, inside the agent job (16 logical processors), Direct3D 12.

`econ bench engine --only engine:screen-open-under-load --json`, three passes:

| | 1 | 2 | 3 | limit |
|---|---|---|---|---|
| slowest frame, ms | **13.921** | 12.844 | 11.937 | 13.9 |
| screen open after the request, ms | 204.8 | 202.9 | 201.9 | 250 |

The opening time is met. The slowest frame is one frame, the one the screen opens on (over
the limit in the first pass only; 6.1 MB allocated over the pass); the 99th percentile is 0.76 to 0.81 ms. One pass in three is over by 0.02 ms, so the budget is not held and no baseline was recorded:
a first baseline of a scene that fails would be wrong. What is left is making that one frame cheaper.

## 2026-12-25 - T10: the frame a screen opens on no longer builds it (held-measurements)

**What the frame spent its time on.** Timed stage by stage in Release with other agents at work, runs of 18.4 and 18.0 ms
that no collection landed in: `ScreenLibrary.Open` 12.9 to 13.3 ms, the first layout 2.4 to 2.5, the first draw list
1.2 to 1.3, a second layout and draw list of the same frame 0.4, the table load 0.2. About 12 ms of it is the runtime
compiling the opening's 29 methods on their first call, and the frame thread allocates 6.08 MB. In other runs a
collection landed inside `Open` and added 26 to 326 ms.

**What changed.** The scene's reading thread now also builds the widgets, into a tree no frame uses, and a frame takes the
finished tree whole. The scene also laid out and drew the screen twice on that frame; it does so once now, as every other
frame does. `ScreenLibrary.Open` needed no code: it touches only the tree it is given, its summary now says a game may
call it on the loading thread for a tree no frame uses yet, and
`ScreenLoadThreadTests.Open_IntoATreeOfItsOwnOnTheLoadingThread_...` holds it to the same picture. A screen bound to a view
model that a frame is changing is still opened on the frame's thread, because binding reads the view model; nothing here
makes that case cheaper. `RunFrame_TheFrameTheScreenOpensOn_...` was red at 6,077,944 bytes on the opening frame against
64 KB.

**Chosen over** building over several frames (the tree adds a parent's children in one go and would need a half-built state
that is not drawn) and compiling the opening ahead by opening a small screen first (it hides the cost and leaves the
6 MB on the frame).

**Before and after, not quiet-PC numbers.** Ten pairs in alternation, inside the agent job, other agents working:

| | before | after |
|---|---|---|
| the opening frame, ms | 13.3 to 61.4, median 29.0 | 3.2 to 6.1, median 4.1 |

The slowest *other* frame of a run went from 1.7 to 71 ms in both builds with no collection in the slowest, so a pass still
fails on a busy PC and its overall maximum says nothing there. Building took 11 to 17 ms on the reading thread in six of the
eight earlier runs that reported it and more in two; it counts towards the 250 ms, which was over in most runs of both builds here.

**Still to run on the quiet PC** (T10 stays open, no baseline recorded):
`dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:screen-open-under-load --json`, three
times. Read `maximumNanoseconds` against 13,900,000 and `counts.openNanoseconds` against 250,000,000.
`counts.openingFrameNanoseconds` and `counts.buildNanoseconds` are new: the opening frame alone, and what was moved off it.

## 2026-12-25 - T10: a bound screen is built off the frame too (held-measurements)

Supersedes the entry above where it says a bound screen must open on the frame's thread and the engine needed no code.

**What changed.** `ScreenLibrary.Build` makes every widget on any thread and reads no view model; `BuiltScreen.Bind`, on
the frame thread, binds them, reads each value as it is then and has the tree show the screen. `Open` is the two in one call.
A tree built and not yet bound refuses to be laid out or drawn, so no frame can show blanks. A kind says with
`WidgetType.StateReadsTheViewModel` whether its state needs the view model; true is the default, so a mod's existing kind
is made on the frame thread as before. Tables, lists and charts stay there too, because they are made over the view
model's rows or series; a screen of thousands of *those* still makes their states in `Bind`. The methods say which thread
may call each and that one `IFontFace` may not be used from two threads at once.

**The scene.** 4,760 of its 5,000 widgets (every text widget; the other 240 are its column and rows) show one of five
live values, and one value moves every frame, so 952 widgets change in a frame. The screen has a font face of its own.

**Is the first binding still the runtime compiling methods?** Yes in a development build, no in the build games ship as.
Stages of the opening frame, Release, three runs and four, with other agents working:

| ms | development build | of it compiling | NativeAOT |
|---|---|---|---|
| bind | 8.4, 19.3, 9.4 | 7.0, 15.0, 8.1 (14 methods) | 1.1, 0.6, 0.5, 0.5 |
| first refresh, layout and draw list | 4.0, 7.8, 5.9 | 2.8, 3.8, 3.9 (13 methods) | 1.0, 1.2, 0.9, 1.1 |
| binding the same screen again | 0.3 to 0.8 | 0 | 0.3 to 0.8 |

**Remedy: none in the engine.** The shipped build has the remedy already (design doc, *Shipping compilation*), so both builds are
measured instead. Chosen over compiling the binding ahead in `Build` (`RuntimeHelpers.PrepareMethod` over a list of methods
to keep in step, for development runs only) and over opening a small screen first (it hides the cost from the measurement).

**Before and after, not quiet-PC numbers.** The bound scene, `Open` on the frame against the split, ten rounds in alternation
of all four, inside the agent job, other agents working. The opening frame, table load included:

| ms | `Open` on the frame | built off it |
|---|---|---|
| development build | 18.5 to 421.4, median 30.5 | 9.6 to 72.2, median 14.7 |
| NativeAOT | 2.6 to 152.5, median 7.9 | 1.6 to 4.8, median 2.4 |

So on this busy PC five of ten development passes had an opening frame over 13.9 ms and no NativeAOT one did. The slowest *other*
frame of a pass reached 195 ms, so a pass's overall maximum says nothing here. The screen opened within 250 ms in 3 of 10
development passes and 10 of 10 NativeAOT ones. The opening frame allocates 1.1 MB (room for each value's characters and
glyphs); `RunFrame_TheFrameTheScreenOpensOn_TakesATree...` now allows 1.4 MB where it allowed 64 KB, because the
widgets it opens are bound now; building them on the frame too costs 2,045,880 bytes in the same tree and more in a new one.

**Still to run on the quiet PC** (T10 stays open, no baseline recorded), three times each:

- the development build:
  `dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:screen-open-under-load --json`
- the build games ship as: `dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true -o artifacts/econ-aot`
  once, then `artifacts/econ-aot/econ.exe bench engine --only engine:screen-open-under-load --json`

Read `maximumNanoseconds` against 13,900,000 and `counts.openNanoseconds` against 250,000,000. `counts.bindNanoseconds` is
new: the binding alone, inside `counts.openingFrameNanoseconds`.

Declared public API: `ScreenLibrary.Build`, `BuiltScreen` and `WidgetType.StateReadsTheViewModel`, so a game and a mod reach
the split through the same calls.

## 2026-12-25 - T10: a reloaded screen's button gave the old screen's command (held-measurements)

**The review's bug.** `BoundValues` kept a command by its widget's index and serial, and every tree counts serials from the start.
A screen built again into a new tree and bound through the same `BoundValues` had the old button's entry match first: the
button said Cool and a click ran `warm`. An entry now keeps its tree and `Clicked` passes over those of another.
`Clicked_AButtonOfAReloadedScreenInATreeOfItsOwn_...` was red at warmth 1 against -1.

**Anything else kept that way?** No. Every use of `WidgetHandle` in `src`, `samples` and `testmods` was looked at: what is hovered,
pressed, held and focused is a field of the tree itself; a tooltip's and a chart note's owner is in the state of a widget of the
tree it is asked of. Shown texts and truths, `Says`, `Fills` and the charts keep the widget objects, not numbers.

**One `BoundValues` for each building of a screen**, now said on the class and on `BuiltScreen.Bind`: a reused one keeps the old
widgets alive and refreshes them every frame. Chosen over a call that drops one tree's bindings, because the texts, truths and
charts do not know their tree and a new object already does it.

**The allocation limit is 1.4 MB**, not 2 MB, which let a rebuild on the frame into the same tree pass: red at 2,045,880 bytes with
that put in by hand, 1,089,704 as written.

**Follow-up, not done:** about 390 KB of that is the list of bound texts doubling as it fills, of which about 115 KB is needed. Sizing
it up front needs a count passed through `ScreenBindings`, which hides the view model's type, so it is more than one line.

## 2026-12-25 - T10: measured on the quiet PC, done

Taken 2026-12-25, 03:15 to 03:32, on the owner's PC (Ryzen 9 9950X3D, Direct3D 12) in Release at `86876e76`, on processors 16 to 31,
with the owner away for 13 hours, every agent paused and the processor 0 to 1% busy before the first pass.

Three passes a build, a screen whose 4,760 values are bound to a live view model, built off the frame thread and bound on it:

| Build | Slowest frame (at most 13.9 ms) | Screen open after the request (at most 250 ms) |
|---|---|---|
| Development | 9.65, 11.67, 9.25 ms | 200, 186, 199 ms |
| The one games ship as | 1.64, 2.07, 1.59 ms | 50, 51, 50 ms |

First baseline recorded over five quiet runs (`benchmarks/baselines.jsonl`: one new line a scenario, nothing stored before was changed), and the pass after it exited 0.
The figures hold for a screen built with `ScreenLibrary.Build` off the frame thread. One opened whole on the frame thread with
`Open` was 13.92, 12.84 and 11.94 ms in the window before (unbound), so a very big screen should use the split.
