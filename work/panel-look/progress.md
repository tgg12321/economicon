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
