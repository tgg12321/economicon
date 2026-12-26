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
