# Progress: panel-look

## 2026-12-25 - Orchestrator: how to work here

- Up to five other agents share this PC. Pass `-m:8` to every build and test you start: without it one build takes a
  helper per processor and the PC runs out of memory.
- `m5-sample-screen`, `m7-idle-mods` and `report-hotkey` also touch `src/Economicon.UI` and merge first or beside this
  goal: keep the change narrow, and merge `origin/main` before the final review.
- Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and delete only what you
  made; stop and ask if it holds anything you do not recognise.

## 2026-12-25 - T1: a container's backdrop

A row, a column or a scroll view whose resolved style names a `backdrop` is painted across its whole box by
the tree (`WidgetTree.Drawing.WriteTheBackdrop`), before its children and under the clip of the scroll
containers above it; one whose style names none draws nothing, as every container did before. The field runs
the whole style path a colour already runs - `StyleDef` -> `ThemeLibrary.Load` (`TheColour`) -> `PackStyle` ->
`ThemeLibrary.Resolve` -> `ResolvedStyle`, with `StyleField.Backdrop` appended last so every earlier field
keeps its number - so a theme switch, a presentation reload and the `SourceOf` trail in the resolved theme's
JSON came free. A container drawing one reports `backdrop` in the screen's own state
(`WidgetTree.Reading.WriteTheStateOf`), beside a scroll container's offset; a container drawing none reports
nothing, so no existing screen's JSON changed.

### Decision: how a pack asks for a container's backdrop (T1, 2026-12-25)

**Options:**
- A widget property (`WidgetDef.Backdrop`, a truth) with the colour taken from the style's `background`. The
  ask would sit in the screen file, where the author knows which column is a panel. Against it: a container
  has no `WidgetType` (`src/Economicon.UI/WidgetTypes.cs:27-30`) and every check of a written widget's
  properties runs through one (`WidgetType.ReportWhatItCannotUse`, `src/Economicon.UI/WidgetType.cs:274`), so a
  container-only widget property would have to be special-cased in exactly the reporting T2 adds; and a pack
  that only reskins a game could not turn a panel on or off at all.
- A style field (`backdrop`, a colour), resolved per widget kind and style class as a container's `gap`,
  `padding` and alignments already are (`src/Economicon.UI/WidgetTree.Styling.cs`, `LaidOutUnderItsStyle`). No
  widget property, so T2 is untouched; the theme switch, the reload and the source trail come free
  (`ThemeLibrary.Resolve.cs`, `ResolvedThemeJson.cs`); no shipped theme writes `backdrop`, so every existing
  picture stays as it was by construction rather than widget by widget; and the style class that gives a panel
  its margin gives it its backdrop in the same place.

**Sources:** the surfaces opened this session, all in `src/Economicon.UI`: `WidgetTypes.cs` (only the three
containers have no type, and `Register` refuses a null one, so "no type" is exactly "container"),
`WidgetType.cs:274` (`ReportWhatItCannotUse`, the one path a written property is checked on),
`WidgetTree.Styling.cs` (`LaidOutUnderItsStyle`, how a container already takes gap, padding and alignment from
its style), `WidgetTree.Drawing.cs` (the descent that clips and draws), `ThemeLibrary.Resolve.cs` and
`ResolvedThemeJson.cs` (field-by-field resolve and the per-field source), `ScreenCopy.cs` and
`ReportedState.cs` (what a screen's JSON carries), and `samples/IdleGameScreens/defs/themes.json` (every
shipped container style sets `background`, which is why that colour cannot be the ask).

**Chosen:** the style field. Recorded as the `Owner review:` assumption A1 in questions.md.

**Evidence:**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 372.2s` on the final tree (`GREEN in 232.1s` before the last test was added), one note for review (below).
- `dotnet test tests/Economicon.UI.Tests --filter FullyQualifiedName~ContainerBackdrop`: 17 passed. The whole
  theme, screen-copy and container neighbourhood (`~Theme|~ScreenCopy|~ContainerBackdrop`): 141 passed.
- Taking the drawing out (`WriteTheBackdrop` not called) turns 9 of the 17 red, the allocation tests among
  them: each asserts the panels did paint, so a frame that stopped painting them fails rather than passing on
  zero bytes.
- Key tests: `WriteDrawList_AContainerWhoseStyleNamesABackdrop_FillsItsWholeBox` (column, row and scroll
  view), `..._AContainerWithAMarginAndABackdrop_FillsTheMarginToo`,
  `..._AContainerStyledWithABackgroundAndNoBackdrop_DrawsNothingOfItsOwn` (what keeps every shipped picture),
  `..._ABackdropInsideAScrollContainer_IsDrawnUnderTheClipAboveIt`,
  `..._APanelInsideATabNobodyChose_PaintsNothing`, `Restyle_ToAThemeThatNamesNoBackdrop_StopsDrawingIt` and
  its opposite, `Load_AModPatchingThePanelStyle_PaintsTheBackdropItNames` (two packs, the second patching the
  first, loaded through the content loader), `Take_AContainerDrawingABackdrop_ReportsThatItDoes`, and
  `WriteDrawList_AScreenOfPanelsPaintingTheirBackdrops_AllocatesNothing` (64 panels, 2,000 frames, 0 bytes;
  and 0 bytes again under a theme that names no backdrop).

**Looked at, not only tested:** `econ content validate <pack> --json` on a pack whose column style sets
`"backdrop": "#1e2030ea"` reads the field back as
`{"path":"backdrop","kind":"text","value":"#1e2030ea","pack":"look.backdrop","file":"defs/themes.json","line":6}`
with no faults; the same pack with `"backdrop": "dusky grey"` gives
`checks look.backdrop/defs/themes.json:6:17: wrong-field-type: 'dusky grey' is no colour...`. The painted
picture and the running game's tree JSON are looked at in T3, which is the task that gives the idle game's own
theme a backdrop: nothing shipped asks for one yet, which is the point of this task.

**Notes for review:** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed - the new style field is a public
API addition on `StyleDef`, `PackStyle` and `ResolvedStyle` and a value appended to `StyleField`, which is
what goal.md's *Permissions* allows.

**Follow-ups noticed:**
- A style may name a `backdrop` on a kind that is not a container (a button, a table); nothing draws it there
  and nothing says so. T2 reports properties a *widget's kind* does not read, not style fields a kind does not
  read, so this stays a follow-up rather than a new task.

## 2026-12-25 - T2: a field the widget's kind reads none of

Every widget kind now says which fields of a widget def it reads (`WidgetType.FieldsItReads`, a
`[Flags] WidgetFields` over the fifteen fields of `WidgetDef` a kind reads for itself), and the load reports
anything a layout wrote past that (`ScreenLibrary.Fields.cs`, `ReportTheFieldsItsKindReadsNone`) as
`field-the-widget-kind-has-not`, naming the pack, the file, the line, the screen, the widget, the field and
the fields that kind does read. A container has no kind object at all, so it reads none and the idle game's
`padding` on four columns is now a fault: those four lines are gone, and T3 gives those panels their margin
through a style class of the theme. A kind a mod registers declares what it reads through the same member
(`GaugeType` in the UI tests does, and a field it does not name is reported exactly as the engine's kinds'
are).

The six fields the tree reads for every kind (screen, kind, holder, width, height, style class) belong to no
kind and are in neither the enum nor the check; `binding`, `command`, `opens` and `belongsTo` already have a
member each (`ShowsBoundValue`, `GivesACommand`, `OpensAScreen`, `BelongsToAnotherWidget`) and are reported
through those, so nothing is reported twice. `TextFieldType.ReportARangeWrittenOnATextField` was deleted:
the number field declares both ranges and the text field declares neither, so the general check is what
reports a range on a text field now, and the existing test for it passes unchanged.

A widget with a field nothing reads is still a widget of its screen. The first cut dropped it, and one
padded column turned into nine more faults about the widgets it holds; design section 7 says no fault of a
layout is a follow-on of another, so the check runs after the widget is read and the value alone is the
fault. Proved by `Load_APaddedColumnHoldingATextWidget_ReportsThePaddingAndNothingAboutWhatItHolds` and by
the experiment below.

`Chose an instance field over a static one for the field table: a presentation assembly holds no static
field of its own (PresentationArchitectureTests.PresentationAssembly_HasNoStaticFieldOfItsOwn), so one
process can run many games; the table is built once per ScreenLibrary.`

**Evidence:**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 394.2s`, one note for review (below).
- `dotnet test tests/Economicon.UI.Tests --filter FullyQualifiedName~WidgetFieldsReadTests`: 23 passed, and
  with `~ScreenLoadThreadTests` beside it 25 passed.
- `dotnet test tests/Economicon.Cli.Tests --filter "~ContentValidateScreenTests|~ContentValidateLayoutPackTests"`:
  22 passed.
- Key tests: `Load_AColumnWrittenWithAPadding_NamesTheScreenTheWidgetAndTheField`,
  `Load_AColumnWrittenWithAnyFieldAKindReads_ReportsThatFieldByName` (one case per field of `WidgetFields`),
  `EveryFieldAKindCanRead_IsWrittenByOneOfTheseCases` (a field added to the enum with nothing to write it
  turns this red, so a new field cannot go unreported unnoticed),
  `Load_AModsOwnKindWrittenWithAFieldItSaysNothingAbout_ReportsItAsTheEnginesKindsAre`,
  `Load_AModsOwnKindWrittenWithTheFieldItSaysItReads_ReportsNothing`,
  `Load_ATextFieldGivenANumberFieldsRange_ReportsThatItReadsNoRangeAtAll`,
  `Load_AColumnWrittenWithTwoFieldsNothingReads_ReportsBothInTheOneRun`, and
  `ContentValidate_AColumnGivenAPadding_NamesThePackTheScreenTheWidgetAndTheFieldBothWays` (the text run and
  the `--json` run).
- **Every pack in the repo is clean, and the sweep goes red when one gains such a field.** Experiment: one
  `"padding"` put back on `idle.screens:workshops-panel` turned
  `ContentValidate_ALayoutPackThisRepoCommits_EndsAndListsItsScreensTheWayItSaysHere(samplepacks/IdleGameScreens)`
  red with `"errors":{"total":1` and the fault at `defs/screens.json:46`; the pack was then put back. That
  test finds layout packs on disk rather than listing them, and `packs/economicon.devtools` is read with the
  restyle mod's case, so every committed pack of widgets is covered.

**Looked at, not only tested:** `econ content validate tmp/panel-look/look.padding`, a scratch pack of a
column written with `padding` and a text widget written with `rowHeight` (removed afterwards; a pack under
`tmp/` is nobody's committed pack, which `CommittedPackTests` is what taught me). The text run:

```
2 faults
  checks look.padding/defs/screens.json:5:16: field-the-widget-kind-has-not: A widget of kind 'engine:column' reads no 'padding', so nothing would read the one widget 'look.padding:panel' of screen 'look.padding:main' is written with. That kind reads none of a widget's own fields.
  checks look.padding/defs/screens.json:8:71: field-the-widget-kind-has-not: A widget of kind 'engine:text' reads no 'rowHeight', so nothing would read the one widget 'look.padding:heading' of screen 'look.padding:main' is written with. That kind reads 'text', 'says'.
```

and the `--json` run says the same with `"pack":"look.padding"`, `"path":"defs/screens.json"`, `"line":5`,
`"column":16` and `"ids":["look.padding:panel"]`.

**Assumption for the owner:** A2 in questions.md - a refusal, not a warning. Evidence: every field a kind
cannot use is already a refusal under this same fault kind, and `ContentError` has no severity at all.

**Notes for review:** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed - `WidgetFields` and
`WidgetType.FieldsItReads` are public API additions, which goal.md's *Permissions* allows (a kind a mod
registers has to be able to say what it reads).

**Follow-ups noticed:**
- A field of a mod's own derived def record is the mod's kind to report; nothing here checks those, which is
  right, but no test of the repo shows a mod reporting one beside the general check.
- The comment above `TabsType.ReportWhatItCannotUse` describes `TakesPointer`, which is 50 lines below it.
  Pre-existing; left alone.
