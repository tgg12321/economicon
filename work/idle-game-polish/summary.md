# Idle game cleanup

## For the owner
**What changed for you:**
- Every table row now says what it is
- Prices and settings read in plain wording
- The game stays whole from half to three times normal size

**Before you merge:**
- The yard is now a sample add-on's screen, so a plain game has four screens, not five
- Buttons are a little wider so every word fits; what they say is unchanged

## Details

### What was built
Eleven tasks against the eight *Done when* items of `work/idle-game-polish/goal.md`.

- **T1, the cut-off at 200 per cent.** The fault was the sample's, not the engine's: `GameScreens.Draw`
  converted the frame's pixels to logical units and handed them to `WidgetTree.LayOut`, which converts again,
  so the screen was laid out for the window divided by the scale twice. At 100 per cent the two conversions
  cancel, which is why nothing caught it. One line fixes it. At 200 per cent in an 840x1240 window the root
  went from 420x620 pixels to 840x1240, and every widget is now drawn and clickable.
- **T2 and T3, named rows.** A bound row carries a cell of text (`CellWords`), and the goods, workshop-kind and
  upgrade tables name each row from the def's own label, so a good, workshop or upgrade a mod adds is named
  with no game code knowing it.
- **T4, prices as money.** `Fixed64.TryFormat` with a count of places, rounding for display only: the
  simulation, saves, sort order, charts and state hashes hold the exact number. Checked against a BigInteger
  reference over about 220,000 cases.
- **T5, nothing that does not apply.** A new `ShownWhile` on a widget def hides a widget by a reading, with no
  space or gap left behind: the carrying-on line and its stop button show only while a game catches up. The
  yard screen and its four buttons moved into a sample mod, so the button shows only with that mod loaded.
- **T6, plain settings.** Actions have wordings looked up by the action's own ID, and the interface-size field
  starts with the size in use rather than empty and drawn as a fault.
- **T7, T9 and T10, readable at a glance.** A picked row draws in an ink kept for picked text in every theme
  the game ships, a cell's text is cut at its own column's edge, a text field draws its selection in that same
  ink, and every button is wide enough for its label at 50, 100, 200 and 300 per cent.
- **T8, looked at.** Sixteen pictures of all four screens new, mid-game and with each sample mod, plus two of
  the C# mod's own screen, and the pack author's page updated.
- **T11, the CI drive.** The script that drives the game in CI reads the four columns it needs by name, since
  T3 moved every number one column along.

### How to see it working
```
dotnet run --project samples/IdleGame.Run -- --control runs/look --size 480x700
dotnet run --project src/Economicon.Cli -- call --run runs/look world:pause
dotnet run --project src/Economicon.Cli -- call --run runs/look ui:tree
dotnet run --project src/Economicon.Cli -- call --run runs/look world:screenshot
dotnet run --project src/Economicon.Cli -- call --run runs/look ui:click --id idle.screens:to-settings
```
`ui:tree` names every widget with whether it is shown, whether it holds its whole label and the ink it draws
in; `world:screenshot` writes the window as it stands into the run folder. Start the run with
`economicon:interface-scale` at 50, 200 or 300 in the player's settings, or type a size into the settings
field while it runs, to see the enlarged interface whole.

### The review
**Adversary round 1: SHIP** at `cb5a5d33`, ten findings, all notes. Beside it, `check.ps1 -Full` was red on one
case: the CI drive script still read the table columns T3 had moved, and it died at once but left the game run
it started holding the output pipe, so the gate spent its whole 45-minute patience on it. That became T11.

**Adversary round 2: SHIP** at `b619117f`, no findings. It confirmed each of round 1's fixes by reverting it and
watching a test go red: the whole script reverted turns all five probe cases red, the indices alone reverted
turns the four column cases red and leaves the naming case green, a fifth read with no name turns the naming
case red, and the stand-in driven test under reverted indices fails with exactly CI's error. All five
`IdleControlTests` cases pass at HEAD, including the case that timed out.

**No disagreements.** Nothing either round raised was rejected.

### Assumptions (reversible; the full text is in questions.md)
- **A1, owner review.** Where the yard screen and its buttons live, now that they showed with no mod loaded.
  Chosen: move them into a sample mod, which is what the goal asks in plain words and needs no engine change.
  Moving them back is one file and no code.
- **A2.** Where a row's name comes from: the def's own label, not a wording in the pack's text file, so a mod
  that adds content gets its name on screen with no further file.
- **A3.** A price that rounds to nothing reads as `0.00`, with no minus in front of it; the exact value is
  still in the reading, the save and the hash.
- **A4.** The game's own pack words the engine's actions, not the engine's pack: a pack must carry only defs
  its hosts can read, and wording them in the engine's pack broke eleven fixtures.
- **A5, owner review.** Six button labels were wider than their boxes. Chosen: wider buttons at the engine's
  own side padding, rather than smaller text or shorter words. What each button says is unchanged, and every
  width is a number in a pack's own file.

### Decision records in progress.md
- The cut-off is the sample's double conversion, fixed with one line rather than by changing `LayOut`'s
  parameters, which would move the same conversion into every caller.
- A bound row carries its text inline as `CellWords`, rather than a parallel array beside the numbers.
- The name is written beside each column a publication carries, rather than once per publication.
- A count of places written on a column of whole numbers or of text is ignored rather than refused.
- The pack writes the number of places, not the game's code.
- `ShownWhile` is one field with the collapsed meaning: a hidden widget takes no space and no gap.
- The tree reads `ShownWhile` for every kind of widget, which is how the repo already answers that question.
- The action wording is looked up at the engine seam, with the reading still holding the ID for the tests and
  the control API.
- The change-acts line was fixed inside T6 rather than left as a follow-up, as a *Done when* item names it.
- A table clips a cell per column with the runs grouped by column, bounded by the columns a layout file
  declares.
- A field draws its selection as three runs split by glyph index: one extra draw entry whatever the text.
- The picked ink applies to a disabled field as well as an enabled one, and no run is written for an empty
  part of the split.
- Pictures are taken as `world:screenshot` of the window rather than of one named view, and the mid-game is
  pictured by driving the served run rather than loading a save.
- T11 names the script's columns rather than moving the numbers back: the name first is what T3 was for, and a
  named column is changed in one place.

### Notes for review in the check output (each with its reason)
- Seven tests removed or renamed: `Click_OfTheStopButtonOnANewGame_...` and
  `Click_OfTheStopButtonAfterTheWholeTimeAwayWasCarriedOn_...` became the three tests over the carrying-on
  line's `shownWhile`; `Click_OnTheWayButtonsOfEachScreen_MovesBetweenTheScreensAndTheYard` became the same
  walk over the four screens the game now has; `Run_AskedForTheYard_ShowsTheDrawnWorldWithOnlyTheWayBackOverIt`
  was replaced by the two tests over the mod that now provides the yard; `Take_AButton_ReportsWhetherItIsBeingPressed`
  and `Take_ATextFieldWithASelection_ReportsItsCaretAndBothEndsOfTheSelection` were renamed as those reports
  gained the label-fits and selected-ink fields; and `WriteDrawList_ATableAtTheTopOfItsRows_WritesOneGlyphRunPerCellInRowThenColumnOrder`
  was renamed for T9's per-column grouping. Each is a test the task changed that behaviour of.
- `.github/idle-control.ps1 : changed (CI)` - the CI drive had to read the columns T3 moved; it is T11 itself.
- Three `PublicAPI.Unshipped.txt` files - the declared public API gained `Fixed64.TryFormat` with its two
  constants, `WidgetDef.ShownWhile`, `BoundValues.ShowsWhile`, `SelectedForeground` on the three style records,
  `CellWords`, and the sample's `GameReadings.CatchingUp`, `AChangeWasMade` and the three rows' `Name`.
- `ScreenCopyJson.verified.txt` and `ScreenCopyRowsJson.verified.txt` - the copied screen gained the fields the
  tasks added (a text field's `refused`, a button's label-fits, the rows' names).
- `ViewModelGenerator.WarmthView.verified.txt` - one line from T2's change to the row writer; the generated
  code for that view model is otherwise unchanged.
- Also in this session: the byte-order marks ten files had gained are off again, as `.editorconfig` asks for
  `charset = utf-8` and not `utf-8-bom`. Nothing else in those files changed.

### Parked questions
None. Q1 (whether the screen-panel work could be merged first) lapsed on 2026-12-26 when that work reached
`main`; there is nothing to answer.

### Follow-ups (not part of this goal)
- `GameReadings.Settings.cs` never clears `AChangeWasMade`, so a settings screen opened again later in the same
  run still shows "That change takes effect ..." for a change made on an earlier visit.
- A terminating error in `.github/idle-control.ps1` exits the shell without stopping the game run it started,
  so the orphan holds the output pipe and the gate spends its whole 45-minute patience on a failure the script
  knew in its first seconds. A `try/finally` stopping every run it opened would make any later failure fast.
- `TheInterfaceAtEverySizeTests.cs:103` clicks one button under a name that says every button of the screen,
  and its layout case leaves the settings screen out; the behaviour holds (the adversary's own probe over all
  four screens at all four sizes passed), only the test under-covers its name.
- `TextLibrary.Wording` allocates a string per call for a wording with placeholders, and
  `BoundValues.SaidTexts.TheWordingOf` two substrings per refill: per reading-change, not per frame.
- The column-naming test pins the set of names used, not which name is used at which call site; if the two row
  structs ever diverge, that cross-check is worth adding. The same test reads the script as text, so a read
  written as direct cell indexing would slip past it.
- T9's clip decision record reasons from "a renderer starts a batch wherever the clip moves", but
  `src/Economicon.Render/IRenderer.cs:152` says a clip never splits a batch. The chosen option is still the
  cheaper one, so nothing follows from the slip.

### The checks
`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 184.6s** (build 87.8s, 28 of 40 test projects, tests
(fast) 90.6s, guard scan 6.2s). The adversary's own run in a detached worktree at `b619117f`: GREEN in 324.6s.
`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 1,315.4s** (build 240.2s, tests (all) 1,060.2s,
guard scan 15.0s) at the tree of `12362503`, whose only change since is the removal of ten byte-order marks.
CI on the pull request runs it again.
