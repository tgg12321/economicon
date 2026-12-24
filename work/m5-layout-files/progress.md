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
