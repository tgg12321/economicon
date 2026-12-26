# Progress: idle-game-polish

## 2026-12-25 - Orchestrator: how to work here
- This branch starts from `goal/panel-look`, finished and on its way to `main`.
- The game can be driven hidden with `--control <folder> --player-folder <folder> --saves <folder>`; `econ call` reaches
  `ui:tree`, `ui:click`, `world:screenshot`. `.github/idle-control.ps1` drives it in CI by widget ID.
- Read *What was seen* in goal.md first; every line of it came from the running game.
- Pass `-m:8` to every build and test you start; up to five other agents share this PC. Commit before running tests that
  copy the repository. Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and
  delete only what you made.

## 2026-12-25 - Planned 8 tasks
Read goal.md, the idle game's packs (`samples/IdleGameScreens/defs`, `samples/SettingsScreenPack`), its
presentation (`samples/IdleGame.Presentation`), and the engine pieces each fault touches: `UiScale`,
`WidgetTree.Layout`, `RowSource`/`RowsOf`/`CellText`, `ColumnKind`, `TableTints`, `WidgetDef` and the view
model generator (`src/Economicon.Analyzers/ViewModelMembers.cs`, `ViewModelSource.Rows.cs`).

What the plan is shaped by, found while reading:

- **The cut-off is first (T1), because every other task's screenshots are taken at a scale.** The reading
  points at a double conversion: `GameScreens.Draw` hands `WidgetTree.LayOut` logical units
  (`scale.LogicalAt(width)`) where that method takes pixels and converts again (`WidgetTree.Layout.cs:114`),
  which at 200 per cent gives a quarter of the window and at 100 per cent gives exactly the right answer, so
  nothing caught it. T1 confirms or disproves that with the tree's own pixel bounds before it fixes anything,
  and checks the engine side of the call rather than only the sample's.
- **A row cannot carry text today**, so the name column is engine work before it is content work (T2 before
  T3). `RowsOf<TRow>` takes an unmanaged struct and `ViewModelMembers.ColumnsOf` refuses any field that is
  not `long` or `Fixed64`, while `ColumnKind.Text`, `RowSource.Text` and `CellText` already read, lay out and
  sort a text column: the gap is only how a view model's rows publish one. Each def already carries a
  `Label`, so the wording is there to read. The mechanism has a real trade-off (text in the row against an
  identity the source words), so T2's first criterion is the decision record.
- **Three faults need the same kind of new field in a layout file**: places for a number (T4), a reading that
  says whether a widget is shown (T5), and the selected row's two colours (T7). `turnedOff` is the nearest
  thing that exists and is a value a file sets once, not a reading, so T5 is a new field rather than a reuse.
  Each of those tasks updates `docs/formats/screen-styles.md` with its own field; T8 reads the result through
  once, which is what the goal's documentation item asks for.
- **The yard is content, not code**: the sample code mod already adds its own button to another pack's screen
  (`idle.code:workshops-to-salvage`), so moving the yard screen and its four buttons into a sample mod needs
  no engine change. Recorded as an assumption for the owner, since it leaves a game with no mod loaded
  showing four screens, which is what the goal's own picture item counts.
- Eight tasks, inside the six-to-eight range. T5 carries the carrying-on line and the yard together because
  the yard is content-only and short; T8 is the goal's own "looked at, not only tested" item, which is real
  work in four states rather than a doc record.

## 2026-12-25 - Split WidgetType so the branch builds green
The gate was red at hand-over, on two things this branch inherited rather than wrote (`git diff main...HEAD`
shows both arrived with the merge of `goal/panel-look`, before the planning commit):

- `src/Economicon.UI/WidgetType.cs` stood at 407 lines, over the 400-line guard limit. Neither branch that
  fed the merge was over it; the merge added both sides' members to the one file, so no branch's own gate saw
  it. Split along the convention the repo already uses for a long kind (`TextFieldType.Written.cs`,
  `WidgetTree.Pointer.cs`): the pointer, keyboard and wheel members moved to `WidgetType.Input.cs`, leaving
  the laying out, the drawing and what a layout file may write in `WidgetType.cs` (294 and 125 lines). No
  member changed, so no test changed; `using Economicon.Platform` moved with the one member that used it.
- `work/panel-look/goal.md` is flagged as an owner-controlled file changed, and no agent can clear it: the
  guard exempts only the branch's own goal statement, and panel-look's reaches this branch by the merge while
  `main` does not have it yet. Parked for the owner as Q1; the gate stays red on that one line until
  panel-look is merged.

The gate's one note, `src/Economicon.UI/PublicAPI.Unshipped.txt` changed, is panel-look's too and came with
the same merge: its reason is in that goal's own progress.md, and nothing in this goal has declared public
API yet.

Health is `stuck` rather than `slowed`: the workflow doc gives `stuck` for a repo that cannot be made green,
which is this branch until panel-look reaches `main` (Q1). Every task is otherwise ready to start; nothing in
the plan waits on the answer. The guard's pattern for the file is `(^|/)work/[^/]+/goal\.md$`
(quality/protected-paths.txt:15), and the only two ways to clear it, merging the pull request and adding a
line to `quality/approved-exceptions.txt`, are both the owner's.

## 2026-12-26 - The cut-off proved before T1 starts
Ran the game twice from the built sample, same window, two scales, and read the tree it reports
(`--ticks 2 --size 840x1240 --screen idle.screens:workshops`, with `economicon:interface-scale` in a scratch
player folder):

| Scale | Root, logical | Root, pixels | Panel, logical |
|-------|---------------|--------------|----------------|
| 100   | 840 x 1240    | 840 x 1240   | 420 x 620      |
| 200   | 210 x 310     | 420 x 620    | 420 x 620      |

So the hypothesis holds and T1 starts from a known cause rather than a search. `GameScreens.Draw`
(samples/IdleGame.Presentation/GameScreens.cs:616) turns the frame's pixels into logical units with
`scale.LogicalAt(width)` and hands them to `WidgetTree.LayOut`, whose parameters are pixels and which divides
by the scale again (src/Economicon.UI/WidgetTree.Layout.cs:114). At 200 per cent the root comes out at half
the window in logical units, while the panel keeps the 420 x 620 the layout file writes, so the panel is four
times its own root: the draw list is started on the root's rectangle
(`_list.StartFrame(_tree.RectangleOf(WidgetTree.Root))`), which is why everything past 420 x 620 pixels is
neither drawn nor hit. At 100 per cent the two conversions cancel and the root is the whole window, which is
why nothing caught it.

The one-line fix is to hand `LayOut` the pixels it asks for. Whether the engine should also refuse or stop
needing that conversion is T1's to decide and record; `src/Economicon.Cli/LayoutLoad.cs:231` is the only other
call that passes a scale, and it passes pixels, so no second screen is cut off the same way.

## 2026-12-26 - T1: the enlarged interface is whole
**Decision record.** The fault was the sample's, not the engine's. `GameScreens.Draw` turned the frame's
pixels into logical units and handed them to `WidgetTree.LayOut`, whose two size parameters are pixels and
which converts again, so the screen was laid out for the window divided by the scale twice. Measured on the
running game, window 840 x 1240, workshops screen:

| | Root, logical | Root, pixels | Panel, pixels | Every widget inside the window |
|---|---|---|---|---|
| At 200 per cent, before | 210 x 310 | 420 x 620 | 840 x 1240 | no |
| At 200 per cent, after | 420 x 620 | 840 x 1240 | 840 x 1240 | yes |

The draw list is started on the root's own rectangle, so everything past the root was neither drawn nor hit:
that is the corner the recording showed. At 100 per cent the two conversions cancel exactly, which is why the
game looked right and no test caught it.

**The fix.** One line: `_tree.LayOut(width, height, scale)`, the pixels the frame reports. Considered and
rejected: changing `LayOut` to take logical units, which would move the same conversion into every caller and
break `src/Economicon.Cli/LayoutLoad.cs:231`, the only other caller that passes a scale and which passes
pixels correctly; and adding a refusal to `LayOut` for sizes that look like logical units, which cannot be
told apart from a small window. `UiScale.LogicalOf` already documents that it takes pixels, and the parameters
are named `widthInPixels` and `heightInPixels`; the sample ignored both.

**Tests** (`tests/IdleGame.Rendering.Tests/TheInterfaceAtEverySizeTests.cs`): the screen is laid out over the
whole window at 50, 100, 200 and 300 per cent, started at each; the lowest button but one answers a click at
each; and a size typed into the settings field of a running game lays the next frame out over the whole
window, read back from the tree that game serves a client. Six of the nine fail when the fix is reverted and
all nine pass with it. Each window is the panel's own 420 x 620 times the percentage, so every widget fits it:
the goal asks for every widget *that fits the window*, and a panel written at a fixed size genuinely does not
fit a smaller window at three times the size.

**Looked at.** The tree of the running game at 200 per cent in a window of 840 x 1240: root 840 x 1240 pixels,
the panel filling it, the heading 808 wide at 16 pixels in, and the lowest button at y 728 inside the window.

**A second fault the same merge left, fixed here because the goal cannot be finished without it.** The sample
code mod's screen (`samples/IdleGameCodeMod.Screens/screens/defs/screens.json`) wrote a `padding` on a plain
`engine:column`, which panel-look's new check refuses, so the whole pack failed to load: every test that loads
that mod was red, and the goal needs it for the yard (T5) and for its pictures (T8). The mod's panel now names
the `panel` style class the game's own screens use, which carries the padding and the backdrop; its padding
goes from 12 to the 8 that class sets, which T8 looks at. Those tests are `[Category("Slow")]`, so the fast
check was green and only the full check would have caught it.

Follow-up for whoever touches the engine's layout: nothing stops a caller handing `LayOut` logical units, and
at 100 per cent the mistake is invisible. A second kind of test - the engine's own, over a tree laid out at a
scale - would catch it in the engine rather than in one game.

## 2026-12-26 - Green
`main` moved while T1 was being built (origin/main at 9d6901d8) and now carries the panel work, so the guard
scan's base holds `work/panel-look/goal.md` and the one violation this branch could not clear is gone. The
fast check is green: build, fast tests and guard scan. Q1 needed no answer in the end. The notes the scan
lists (the declared public API of several projects, one golden file, the build settings) all came with the
same merge and have their reasons in panel-look's own progress.md; nothing in this goal has touched them.
