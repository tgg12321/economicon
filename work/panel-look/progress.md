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

## 2026-12-25 - T3: a margin and a backdrop on the idle game's four panels

The pack's theme gained one style, `idle.screens:dusk-panel`: a `panel` class of `engine:column` that sets a
`padding` of 8 pixels on every side and a `backdrop` of `#14141e`. The four panel columns
(`workshops-panel`, `market-panel`, `upgrades-panel`, `settings-panel`) carry `"styleClass": "panel"`; the
yard's own column of buttons does not, so the workshops still show through it. Nothing was written in code:
both the margin and the backdrop reach the screens through the pack's own files, which is the path a mod
patches them by. The `padding` those four columns used to be written with was already gone (T2).

`Chose a class of the column style over a style of its own kind: a class falls back to the plain style of the
kind field by field (ThemeLibrary.Resolve, RecordTheSlot), so the panel style says only what differs, and a
column without the class is untouched.`

`Chose 8 pixels over 12: the market panel's children come to 596 pixels of its 620, so a margin of 12 top and
bottom would fit exactly with nothing to spare, and the screens must keep fitting at every size the tests
cover.`

`Chose #14141e for the backdrop, the colour this theme already names as a container's background, over a new
one: the look is the owner's and this takes no new decision.`

**Evidence:**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 154.3s`, one note for review (the same
  `PublicAPI.Unshipped.txt` note T1 and T2 recorded; this task changed no code).
- `dotnet test tests/IdleGame.Rendering.Tests --filter "~Run_OfAPanelScreen|~ScreensFitTheirPanels"`:
  13 passed. Before the two data files changed, the 8 new cases were all red
  (`'idle.screens:upgrades-panel' paints nothing of its own, so the yard shows through its text`).
- Key tests: `Run_OfAPanelScreen_PaintsOutTheYardBehindThePanel` and
  `Run_OfAPanelScreen_KeepsWhatThePanelHoldsAMarginFromItsEdge`, one case per panel screen; the margin test
  reads every widget the panel holds out of the tree the run reports and fails any that comes within 8
  pixels of an edge, which is what catches a panel grown past its box.
  `Run_AskedForTheYard_ShowsTheDrawnWorldWithOnlyTheWayBackOverIt` now also asserts the yard's column paints
  no backdrop, so the class cannot spread to the one screen that must stay see-through.
  `ScreensFitTheirPanelsTests` holds unchanged at the size and the wording it covers (480x700, the pack's
  own English table): all five screens pass.

**Looked at, not only tested.** Four screens pictured before and after, through
`IdleGame.Run --control <folder> --screen <id> --size 480x700` and
`econ call world:screenshot --run <folder>` (`tmp/panel-look/before`, `tmp/panel-look/after`):

- *Before.* Every screen's text began at x=0, hard against the window's edge, and the yard's three coloured
  workshops were drawn over the first line of each heading: "WORKSHOPS", "MARKET", "UPGRADES" and "SETTINGS"
  each had a red, a green and a yellow square sitting in the letters. Below the last button the window was
  the bare dark of the yard.
- *After.* Each panel is one solid dark box 420 by 620 with a clear edge where the yard begins, the headings
  read whole with nothing behind them, and every line starts 8 pixels in from that edge. The market's price
  chart and the three tables sit inside the same margin; the buttons stretch to 404 pixels instead of 420.
  Nothing moved vertically far enough to leave its panel: the market's is the fullest and still ends well
  above the bottom margin.
- The yard screen is unchanged: no panel, the workshops drawn, the four buttons over them.

`econ content validate samples/IdleGame/pack samples/IdleGameScreens` reads the new field back on each panel
(`styleClass text panel at idle.screens defs/screens.json:213`) and ends `no faults`. The running game's own
tree JSON carries `"state": {"backdrop": true}` on `idle.screens:workshops-panel`, whose first child's bounds
are `{"x": 8, "y": 8, "width": 404, ...}`, so an agent can see both the backdrop and the margin without a
window.

The wrong follow-up line of `work/m7-idle-game/summary.md` now says what is really so: a widget's own
`padding` is still read by nothing but a tooltip and a column written with one is refused by name, a
container's style can name a backdrop, and the four panels take both from the theme.

**Notes for review:** none of this task's own. The `PublicAPI.Unshipped.txt` note the check still prints is
T1's and T2's, and has its reason in their entries.

**Follow-ups noticed:**
- Three button labels are wider than the 124-pixel buttons that hold them ("WORKSHOPS" on the settings and
  upgrades screens, "ANOTHER KEY" wrapping to two lines). Pre-existing, visible in the before pictures too,
  and about the wording and the button width rather than the panel; not this goal's.
- **A flaky test, not this task's.** After T3 was committed, one gate run went red on
  `ProgramsLeftRunningTests.WaitAsync_OnAProgramThatEndedButLeftAnotherHoldingItsOutput_StopsTheOneItLeft`
  with `IOException: The process cannot access the file '...\holding.pid' because it is being used by
  another process` at `ProgramsLeftRunningTests.cs:117`. The scratch program writes its ID and renames the
  file into place, so the content is never half-written; the read right after that rename can still meet a
  sharing violation from whatever else on Windows opens a file the moment it appears, and the run said other
  programs were using 56% of this PC. The test alone passed straight away (3 passed) and the whole fast
  check was green again (`GREEN in 115.2s`), as it had been before the commit (`GREEN in 154.3s`). Nothing
  of this goal touches that test or the code under it; a retry round the read would settle it, which is the
  quality tests' to do and not this goal's.

## 2026-12-26 - T4: the page for pack authors, and the cost beside `main`

**The page.** `docs/formats/screen-styles.md` tells a pack author how a panel gets its margin and its
backdrop: where a container's look comes from (the style fields a row, a column and a scroll view read, the
margin among them), that a container is see-through until a style names a `backdrop` and that `background`
on a container changes nothing, where the backdrop is painted (the whole box, the margin included, before
the children, inside the clip of a scroll view above it), how a mod patches either without touching the
screen, how to look at both without a window, and what a field the widget's kind reads none of does, with
the fault quoted. Three of its examples are marked `// example: <name>` on their first line, which is a
comment of the def file itself, and `DocumentedPanelTests` reads them out of the page and loads them as a
pack: the panel paints one backdrop over its whole box, holds its text 8 pixels off every edge, and the
example written with a widget's own `padding` is refused naming the field and the kind. A field renamed in
the engine turns those red instead of leaving the page telling a modder to write something the load refuses.

`Chose a page of its own over a section of canonical-def-files.md: that page is about how any def file is
written, not about what a widget or a style means, and nothing in docs/ documented screens at all.`

`Chose the pack id 'sample' for the examples over a game-like one: canonical-def-files.md already writes its
examples as 'sample', so a reader who has both pages open reads one pack.`

**Evidence (the page):**
- `dotnet test tests/Economicon.UI.Tests --filter "FullyQualifiedName~DocumentedPanel"`: 3 passed. Before the
  page existed all three were red (`docs/formats/screen-styles.md shows no example 'the screen'`).
- `ScreenPacks.WrittenWithTheLook` grew a last parameter, the pack ID, defaulted to the one it always used,
  so the page's examples load under their own namespace.
- **Looked at, not only tested:** the page's examples written out as a pack by hand and read by
  `econ content validate tmp/panel-look/doc-pack`: the good pair ends `no faults` with `1 screen`,
  `1 theme`, and the panel's own fields read back line by line; the refused example gives exactly the fault
  the page quotes, which is where the page's wording of it comes from:
  `checks sample/defs/screens.json:7:16: field-the-widget-kind-has-not: A widget of kind 'engine:column'
  reads no 'padding' ... That kind reads none of a widget's own fields.`

**The cost beside `main`.** `econ bench presentation --against main` (Release, the owner's PC, AMD Ryzen 9
9950X3D, 32 logical processors, other agents using about 70% of it), pairs interleaved so both builds meet
the same load:

| Scenario | Ratio | Interval (961 per mille) | `main` median | this build | Bytes |
|----------|-------|--------------------------|---------------|------------|-------|
| `presentation:layout-load` | **1.562** | 1.061 to 2.500 | 23,500 ns | 36,700 ns | 0 |
| `presentation:layout-load-frame` | 1.009 | 0.991 to 1.356 | 148,400 ns | 149,700 ns | 0 |
| `presentation:widgets-load` | 1.017 | 0.983 to 1.100 | 758,200 ns | 771,400 ns | 0 |

The first run's interval on `layout-load` was too wide to judge on its own, so it was run again alone:
**ratio 1.690, interval 1.660 to 1.715, `main` median 42,200 ns, this build 71,300 ns, 12 pairs, 0 bytes**.
That interval is 3% wide and sits wholly above the 5% tolerance, so the machine was busy but the slowdown is
judgeable, and it is real: this build is about 1.6 times slower than `main` at laying out and writing the
draw list of 5,000 nested widgets. The two scenarios whose budgets the run reported as broken
(`widgets-load`'s median, several maxima) are the busy machine and not this change: the mode reports budgets
and judges only ratios, and the ratios of those two are inside tolerance.

`layout-load` times `WidgetTree.LayOut` plus `WidgetTree.WriteDrawList` over a scene that is mostly
containers (`LayoutLoad`, "rows inside columns inside rows"), which is exactly where T1 added work: the
drawing descent now reads each container's resolved style to ask whether it names a backdrop, where before
it did nothing for a container at all. **Goal.md's *It costs nothing when unused* is therefore not met**, so
this earns a task: T5 makes a theme that names no backdrop cost the descent nothing again.

**Re-measuring on a quiet machine.** The numbers above were taken with other agents on the PC. The command
to repeat any of this in a quiet window, from the goal worktree:

```
dotnet build -c Release src/Economicon.Cli -m:8
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench presentation --against main \
  --only presentation:widgets-load --only presentation:layout-load --only presentation:layout-load-frame
```

**Notes for review:** none of this task's own; the `PublicAPI.Unshipped.txt` note is T1's and T2's.

**Follow-ups noticed:** none new.

**The full check** (T4's own acceptance): `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in
1,454.0s` (build 163.2s, all tests 1,284.0s, guard scan 6.8s), one note for review, the
`PublicAPI.Unshipped.txt` one T1 recorded.

## 2026-12-26 - T5: a theme that names no backdrop costs the drawing nothing

T4 measured this build 1.6 times slower than `main` at `presentation:layout-load`, the scene of 5,000 nested
widgets that is mostly containers. The cause was T1's drawing descent: it read every container's resolved
style to ask whether that style named a backdrop, where before a container cost the descent nothing at all.
A resolved theme now answers that once, while it is resolved (`ResolvedTheme.NamesABackdrop`, a pass over
the styles the theme flattened), and `WidgetTree.WriteDrawList` reads the answer once a frame instead: a
theme that names no backdrop skips the style read for every container, and a theme that names one pays for
the read only then. No shipped theme but the idle game's own names a backdrop, so every screen in the repo
is back to what the descent cost before this goal.

`Chose the answer on the resolved theme over a flag on the tree, kept at Restyle: the theme is what knows,
it is computed where the styles are already in hand, and a tree that switches themes cannot be left holding
a stale answer.`

**Evidence:**
- `econ bench presentation --against <the branch before this fix> --only presentation:layout-load` (Release,
  the owner's PC, other agents on it): **ratio 0.609, interval 0.595 to 0.680, base median 38,600 ns, this
  build 23,500 ns, 12 pairs, 0 bytes.** The fix is worth 1.64 times, which is exactly what T4 measured as
  lost, measured against the same tree with and without it.
- `econ bench presentation --against main --only presentation:layout-load --only presentation:widgets-load`:
  **`layout-load` ratio 0.955 (interval 0.933 to 1.017), `widgets-load` ratio 0.955 (0.911 to 1.227)**, both
  inside the 5% tolerance and both at 0 bytes. `main` had moved on while this goal ran (401ccac8, 58 commits
  past this branch), which is why the fix was measured against the branch's own previous commit as well: that
  pair isolates this change and nothing else.
- `dotnet test tests/Economicon.UI.Tests --filter "~ContainerBackdrop|~ThemeResolve|~DocumentedPanel"`:
  35 passed. The new test is
  `NamesABackdrop_AThemeWhoseStyleNamesOne_IsTrueAndAThemeWithNoneSaysSo`: a theme whose panel class names a
  backdrop answers yes, a theme whose containers only set a background answers no, and so does the theme a
  screen carries before a host gives it one. The eight painting tests of `ContainerBackdropTests` and the
  idle game's rendering tests are what hold the shortcut honest: a theme that does name one still paints
  every panel, and a wrong answer there turns them red.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 354.4s`, the one `PublicAPI.Unshipped.txt` note.
- **Looked at, not only tested:** the idle game run again under the control API with this build
  (`IdleGame.Run --control tmp/panel-look/t5 --screen idle.screens:workshops --size 480x700`), its tree read
  with `econ call ui:tree` and its picture taken with `econ call world:screenshot`. The panel is the same
  solid 420 by 620 box with `"state": {"backdrop": true}`, its heading still at `{"x": 8, "y": 8,
  "width": 404}`, the yard not showing through it, and the frame still 2 draw calls and 173 sprites in the
  interface pass, as T3's own run reported. The run was stopped with `econ call host:stop`.

**Notes for review:** none of this task's own; `NamesABackdrop` is internal, so the declared public API is
unchanged by it.

**Follow-ups noticed:**
- The same once-a-frame answer would let a theme that names no focus mark skip that work too; nothing
  measures it today, so it is a follow-up and not a task.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` after the fix: `GREEN in 1,308.5s` (build 101.7s, all
  tests 1,188.2s, guard scan 18.5s), the same one note for review.

## 2026-12-26 - Finish: merged `main`, Adversary round 1

**Merged `origin/main` first.** The branch was 102 commits behind (`main` at `d146bdb2`), which the
orchestrator's own note at the top of this file said to do before the final review. The merge
(`7a2fa2bd`) took no conflicts. `main` had brought in the devtools inspector, profiler and plots, the
presentation and screen reload work, and mod development mode, all of which touch `src/Economicon.UI`, so the
review was asked to sweep the merged tree for semantic conflicts rather than the goal's twelve commits alone.

**Adversary round 1: SHIP.** No blocking findings. It attacked the T5 shortcut for staleness, the merge for
semantic conflicts, T2's refusal as a breaking change for packs, the drawing order and clipping, the
moddability path and the *Done when* items, and mutated the code to check the tests hold:

- Mutation `var anyBackdrop = false` in `WidgetTree.WriteDrawList` turned 12 of 21 backdrop tests red, both
  allocation tests among them, so the T5 shortcut is guarded.
- Mutation `FieldCount = (int)StyleField.Grid + 1` turned 66 of 105 theme tests red, so the appended style
  field cannot silently run the per-field source arrays short.
- `ResolvedTheme` is immutable, `NamesABackdrop` is computed in its constructor from the array it keeps, and
  every path that yields one re-resolves (`PresentationContent.Switching`, which the presentation reload and
  the tools screen's reload both go through, and `ResolvedTheme.Nothing`); no path leaves a tree holding a
  theme whose answer disagrees with its styles.
- All 25 `WidgetDef` properties checked against `WidgetFields` and against every field actually read in
  `src/Economicon.UI`, including `main`'s changed `LineChartType.Written` and `SeriesDef`: every kind's
  `FieldsItReads` matches what it reads.
- `econ content validate` over every committed pack of widgets in the merged tree - `packs/economicon.devtools`,
  `packs/economicon.ui`, `packs/economicon.audio`, the idle game's pair, the sample tools mod pack,
  `samples/SettingsScreenPack` and `testmods/packs/testpack-layout-base` - is `no faults` throughout, so T2's
  refusal breaks nothing `main` added.
- 1,024 panels on a 40,000-pixel screen, 500 measured frames on a PC at 100%: painting `quads=2048`,
  `allocated=0`; not painting `quads=1024`, `allocated=0`. Linear in panels, no steady-state allocation
  either way.
- Guardrails: the diff touches no `scripts/`, `.claude/`, `docs/agents/` or licensing file and no other
  goal's text beyond the one `work/m7-idle-game/summary.md` line goal.md allows; no suppression, skipped test,
  loosened budget or re-recorded baseline anywhere in it; `PublicAPI.Unshipped.txt` is additions only, with
  `StyleField.Backdrop` appended so no existing field is renumbered. One note for review, the
  `PublicAPI.Unshipped.txt` one T1 and T2 give their reasons for.
- Owner text in status.md and questions.md follows *Write for the owner*.

**Fixed in this session (a note, no second review):** `docs/formats/screen-styles.md` now says that a patch
cannot write a field back to nothing (`"backdrop": null` is refused) and gives the two ways a mod does take a
panel's backdrop away - patch `#00000000`, or remove the style and declare one without a `backdrop`. The
adversary found both work and said `null` is what a reader tries first.

**A load flake, twice, in code this goal does not touch.** The first `-Full` run on the merged tree went
`RED in 1,424.8s` on two tests:
`Economicon.Audio.Tests.MusicTrackTests.Ready_OverATrackFarLongerThanItsRing_HoldsItsRingRatherThanTheTrack`
(a GC-pressure allocation assertion: 317,416 bytes against a 262,144 limit) and
`Economicon.DevTools.Tests.Plots_AskedToStopPlottingASeries_LeaveItsChartEmptyAndFreeThePlotForAnother`
(a `SpinUntil` of 2,000 ms waiting for a tick). Both passed alone straight away, and both whole projects
passed under moderate load: `Economicon.Audio.Tests` 173 passed, `Economicon.DevTools.Tests` 130 passed. The
adversary's own independent fast check in its own worktree went red on the same audio test and no other, with
check.ps1 reporting other programs using 60% of the PC, and it too passed alone afterwards. Neither test's
code is touched by this goal (`Economicon.Audio` does not reference `Economicon.UI` at all), both arrived with
the merge from `main`, and the implementers' two earlier `-Full` runs on the unmerged tree were green. The
gate was run again on the quieter machine; its result is the check summary in summary.md.

**Follow-ups from the review (none a task: the goal's own use reaches none of them).**
- `MusicTrackTests.Ready_OverATrackFarLongerThanItsRing_HoldsItsRingRatherThanTheTrack` is load-flaky on this
  PC, as `ProgramsLeftRunningTests` already is. Unlogged anywhere in `work/` before this entry; the quality
  tests' to settle, not this goal's.
- Nothing guards `WidgetDef` -> `WidgetFields`: a field added to `WidgetDef` tomorrow and forgotten in the
  enum would go unreported again, which is the thing this goal removed.
  `EveryFieldAKindCanRead_IsWrittenByOneOfTheseCases` only guards the enum against the test cases. A
  reflection check over `typeof(WidgetDef)` would give it the protection `ResolvedTheme.FieldCount` has.
- `ScreensFromThePackTests.Run_OfAPanelScreen_PaintsOutTheYardBehindThePanel` asserts `state.backdrop`, which
  is what the style names rather than that a quad was written, so its name claims more than it checks. The
  painting is properly held by `ContainerBackdropTests`; this is naming, not a gap.
- The general fault's sentence ("That kind reads none of a widget's own fields") says less than the deleted
  `ReportARangeWrittenOnATextField` did ("A field read as a number is of kind 'engine:number-field'"): it
  names the fields the kind does read but not the kind the value belongs on.
- `engine:tooltip` declares no `says`, so a tooltip's note cannot be a worded text and a pack writing `says`
  on one is now refused rather than ignored. A pre-existing limitation this goal made visible; no pack in the
  repo writes it.
- A style naming `backdrop` on a kind that is drawn (a button, a table) is still ignored without a word. This
  is T1's own follow-up, restated: the check reports fields a *widget's kind* reads none of, not style fields.
- A new style field costs five edits in lockstep (`StyleField`, `StyleDef`, `PackStyle`, load and resolve,
  `ResolvedStyle`, `ResolvedThemeJson`) and only `FieldCount` fails when one is missed; borders and rounded
  corners, the named out-of-scope next steps, will each pay that.
- A game whose theme names a backdrop on the plain `engine:column` style pays T1's per-container style read
  across its whole tree, which is the 1.6x T4 measured. The idle game has one panel per screen, so nothing in
  the repo feels it.
- The bench against `main` was taken on a busy PC; the command to repeat it in a quiet window is in the T4
  entry above. The adversary could not re-run it (the gate held the PC at 100% all session) and accepted T4's
  and T5's numbers plus the structure of the fix, which it did verify: with `NamesABackdrop` false the descent
  runs exactly the branches it ran before T1, and the per-frame cost is one bool read.

**Disagreements:** none. Every finding is a note or a follow-up above.

**The gate, third run, quiet machine:** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 922.9s`
(build 30.7s, all tests 881.2s, guard scan 10.9s), the same one note for review. Run locally because this
goal changed what the graphics card draws. The second run had gone `RED in 1,541.4s` on a different set
again - the nested six-minute build limit of the base-build and release-build quality tests, and two devtools
frame waits - none of the first run's two, which is what settled both as load and not as this goal's.
