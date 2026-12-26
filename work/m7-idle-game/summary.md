# The window, screens and saves

## For the owner
**What changed for you:**
- A game you can open in a window and play with the mouse or the keyboard
- Four save slots, by hand or on a timer, safe if the game is killed
- Progress for the time you were away, shown on screen and stoppable

**Before you merge:**
- Start it in a window, play ten minutes, drag its border, then close and open it again
- The screens have no margin or backdrop yet, so the heading sits over the workshops; that comes next
- The speed measuring is still waiting on a quiet hour on this PC with nothing else running

## Details

### What was built

The idle game is now a program of its own with a window a person can see, click and type into, five screens,
saves and time away. It runs as two projects beside the engine (`samples/IdleGame.Presentation`, the drawing
side, and `samples/IdleGame.Run`, the program), both reaching the engine only through its public API and both
covered by the public-API probe.

- **The window.** `--window` opens a visible, focusable window titled "Economicon idle game" that plays frame
  after frame until the window is closed or the game asks to stop - no tick count and no time limit end it.
  Without `--window` every run stays hidden and unfocusable, as agents and CI need; `--window --control`
  shows the window of a driven run. The report says truthfully whether a window was asked for.
- **The window's input reaches the screens.** The engine gained one public, shared connection from a
  window's real input to a widget tree (`src/Economicon.UI/ScreenInput.cs`): the pointer with its buttons and
  wheel, Tab and the arrows, activation, typed text, an input method's composition, the clipboard, and every
  key the player rebound, all through the player's own bindings, with an answer to the host saying what the
  interface used so a press on a button does not also reach the game. The development tools now use it and
  lost their own copy of all three pieces; the game sets it as its input step. No game writes this itself.
- **The view.** The workshops are drawn with the engine's sprites and meshes from the game's own publication,
  never live simulation state, with the look shipped as a pack of its own (`samples/IdleGameLook`).
- **Numbers and commands.** A bound view model fills the purse, each good's stock and price, the workshops by
  kind and each upgrade from four publications; bound buttons carry all of the game's player commands; the
  market's price history is a chart series with one point per publication.
- **Screens from pack files.** Workshops, market with its chart, upgrades, settings and the catch-up wording
  are layout, theme and text files in `samples/IdleGameScreens`, with the keys the player may move in
  `samples/IdleGameKeys`. No screen is built in code, every widget a player uses carries a stable ID, and
  every colour, label and number comes from the pack by ID. The game loads `packs/economicon.ui` first, so
  the engine's own navigation and editing bindings are the game's and a pack can patch them.
- **Saves.** Four slots, slot 0 the timer's, written off the frame thread every minute or on request,
  replaced through a `.writing` file and a move so a killed program loses nothing, and a damaged, truncated
  or foreign save is refused by name with what is wrong while the program plays on.
- **Time away.** On load the missed ticks are worked out from the wall clock outside the simulation and run
  in slices of 200 off the frame thread, capped at an hour, with how far it has got on the opening screen and
  a button that stops it on a whole tick. A clock set back gives nothing; the state hash after catching up
  equals a world that played those ticks live.
- **Settings.** The game declares its window size beside the engine's window mode and interface scale; they
  survive a restart over the player's own folder and are not part of the save's state hash.
- **Driven in CI.** `.github/idle-control.ps1` starts the game hidden with `--control` on all three systems,
  buys, upgrades, sells, saves, restarts the program, loads, carries on and hashes the carried-on run against
  a live replay, all by widget ID.
- **Played by hand in the tests.** Two playthroughs run a whole game to the first restart with input injected
  into the same SDL queue the event pump reads - at pixel positions and by key, never by widget ID - once by
  mouse alone, once by keyboard alone, plus the settings screen driven at pixels and at the keyboard. A
  table now reports the box its first row is clicked in, so a click at a row's pixels picks that row instead
  of landing in the header strip.

### How to see it working

```
dotnet run --project samples/IdleGame.Run -- --window
dotnet run --project samples/IdleGame.Run -- --window --size 900x700 --report tmp/window.json
dotnet run --project samples/IdleGame.Run -- --ticks 600
dotnet run --project samples/IdleGame.Run -- --control --player-folder <a folder of your own>
econ call ui:tree ; econ call ui:click --widget idle.screens:buy-workshop
pwsh -NoProfile -File .github/idle-control.ps1
dotnet run --project src/Economicon.Cli -- content validate --json
```

### The review

**Adversary round 1 (`27ba4f6c`): FIX FIRST**, two findings, both accepted and fixed as tasks - a fast-tier
test that raced the frame loop (T12) and a catch-up that was neither shown nor stoppable (T13). The full gate
then found a red of its own in the driven game's purse check (T14). **Round 2 (`3c3adecb`): SHIP, no
findings** - all three fixes confirmed, each with a revert probe that reddens.

**The merge was then stopped, not by a review but by the orchestrator:** the first *Done when* item was not
in fact met. No option showed the window, every run stopped by itself within 30 seconds, and nothing
connected the window's input to a screen, so the by-hand tests proved the screens answered and not that a
player could reach them. T16 (the engine's shared connection) and T15 (the window and the real input) closed
that.

**Adversary round 3 (`fc06b125`): SHIP, no blocking findings.** A full first review of the new work. It
re-made every red proof by reverting the fix in its own worktree and all held: cutting the game's input step
reddens 9 of the 10 by-hand tests and both settings tests; cutting the engine's connection reddens 44 of 184
host tests and 12 of 61 development tools tests; cutting the focus-loss fix lets alt-tabbing while holding a
button run what the button was bound to; cutting the keyboard claim lets a key typed into a field sell the
goods. It confirmed the playthroughs drive only injected system events at pixels and by key, that their
assertions sit downstream of the input path, and that zero bytes a frame still holds at 1920x1080 over 512
measured frames. **No disagreements with any round.**

### Assumptions (reversible; the full text is in questions.md)

- A1: the price chart follows the one good the market screen is showing, not every good at once.
- A2: what an upgrade costs is read from the game's files, not sent every tick.
- A3 (owner review): the saving test proves the save costs no frames, not the frame limit itself; the limit
  is T10's to measure on a quiet PC.
- A4 (owner review): a game carries on for at most an hour of the time it was away.
- A5: the missed ticks are run through the game's session, not straight onto the world.
- A6: the game names which reading fills each gap in a wording.
- A7: a widget's own file names the screen a press on it opens.
- A8: one button both starts and stops selling a good.
- A9: a button of the pack saves the game, through the program and never the world.
- A10: the game serves the engine's own control methods and none of its own.
- A11: a rebound key is kept by the engine's own rebinding, not by a setting per key.
- A12: the screen moves an action onto a letter key, one key at a time.
- A13: the window sizes the game offers live in the game's code, not in its pack.
- A14: the live half of the time-away proof is stepped, not left to the clock.
- A15: what a tick of play earns is measured in the driven run, not assumed to be nil.
- A16 (owner review): the connection from a window's input to a screen lives in the interface assembly,
  because the host does not reference the interface and should not start to.
- A17: the game's screens copy and paste within themselves, not to the PC's clipboard.

### Decision records in progress.md

- T1: the sample's two-project shape (a drawing side and a program) over one project or three.
- T1: `--ticks` bounds a run, with the report carrying both the ticks asked for and the tick reached.
- T1: the public-API probe finds the game's drawing folders by name through a second case source.
- T2: the look ships as a pack of its own (`idle.look`) rather than inside the program.
- T2: a frame tells one kind of workshop from another by a tint derived from the kind's number.
- T2: the publication carries the kind alone, which is the floor a mod gets.
- T3: four publications, one per store shape, each with a reader of its own inside the view model.
- T3: the view model is filled by methods with the callbacks over them, so a test can fill it.
- T4: saves live under the per-user local application data folder on each system.
- T4: a save gets off the frame thread by copying into one kept snapshot in the host's after-a-tick hook.
- T4: four slots, numbered, slot 0 the timer's.
- T4: a slot is replaced through a sibling `.writing` file and a move, so the move stays on one volume.
- T4: the game saves itself every minute, as a seconds count on the line.
- T5: the missed ticks are asked for 200 at a time from the frame, with the schedule paused.
- T5: an hour is the time-away cap, with a line option for a gate or an agent.
- T6: the screens ship as a pack of their own, which is what a modder replacing the interface would ship.
- T7: the screen a press leads to is a field on the widget def, the only one of the three a mod can reach.
- T9: a driven game proves it carried a saved game on by comparing two loaded runs at one tick.
- T9: the driven sequence is one script with its own tests, run by both CI and a human.
- T12: two agreeing state-hash answers tell that the world has stopped, not the speed acknowledgement.
- T12: the live half of the headline hash test is stepped, not scheduled (A14).
- T13: seconds, not ticks, are what the player reads; the exact ticks stay in the report an agent reads.
- T13: the press is wired in the run's constructor, so a screen, a key and an agent share one path.
- T13: the catch-up widget sits on the opening screen alone; a pack that wants it elsewhere moves it.
- T14: the purse check allows what the buy tick itself earned, measured in the run (A15).
- T16: the connection takes a clock handed in rather than one of its own, so a test can name the time.
- T16: the two deliberately minimal input steps in the smoke and host tests stay, having no tree to share.
- T15: the engine's `economicon.ui` pack is loaded rather than its navigation keys copied into the game's.
- T15: a row's box is read off the table's reported state, not computed from the table's height, which is
  wrong for every table with headers and is how this was found.

### Notes for review in the gate's output, with their reasons

- Three renamed `DeclareWhereThereIsNoScreen_*` cases (T8): a pure rename plus two added tests, checked line
  by line by round 1. Nothing removed.
- The five solution filter files under `.github/` (T1, T11): the new projects must be in every gate.
- `.github/workflows/ci.yml` (T9): three additive steps for the driven game, with `if-no-files-found: error`
  and no `continue-on-error`.
- `.github/idle-control.ps1` (T14): the purse check allowed no earnings at all over the tick it measured,
  which is the red the full gate found; it now measures that tick's earnings in the run and allows them.
- Nine `PublicAPI` files (T1-T16): declared public API, unshipped-only but for the two game projects' own
  shipped files. The interface assembly's file reads as 1,716 changed lines only because it was re-sorted;
  a sorted diff shows 12 additions and no removals.
- `tests/Economicon.UI.Tests/ScreenCopyRowsJson.verified.txt` (T15): regenerated for the five row-geometry
  fields a table now reports. Nothing was removed from it.
- `Run_HasNoWayToShowItsWindow_AndReportsThatItWasHidden` replaced by
  `Run_OfALineThatDoesNotAskForAWindow_PlaysHiddenAndReportsThatItWasHidden` (T15): the swap T15's acceptance
  asks for, saying the narrower thing that is now true. No automated test or check shows or focuses a window.

### Still open

**No parked questions.** **T10 is the one task that does not pass:** it holds every timing on this PC (the
99th-percentile frame budget on every screen, a frame during an autosave, and the cost of catching up eight
hours) and is blocked by the 2026-12-22 pause on heavy performance runs plus the quiet window the
orchestrator arranges. Nothing in the goal claims a budget it has not measured; rounds 2 and 3 both
re-checked that. The frame budget on a *shown* window is T10's too: the one manual start ran 18 frames in six
seconds inside the agent job, below normal priority and off the game's cores, which is no measurement.

The last *Done when* item, `tradegame-game`'s gate passing unchanged, holds by construction (it pins an
engine commit and names none of this goal's code) but has no run of its own recorded.

**Left for the owner's eye:** dragging the window's border by hand and watching the layout follow it live.
Closing the window, choosing another window size, window mode and interface size are all held by tests in a
hidden run, and the engine's smoke suite holds resizing and the window modes on a real hidden window, but
nothing on this PC may show a window, so the live drag is untested here.

### Follow-ups (not tasks; the goal's own use does not reach them)

- **The clipped button** was fixed after the review: the fourth button of four screens has a line of its own,
  and `ScreensFitTheirPanelsTests` finds any widget that runs over the edge of what holds it.
- **Panels ignored `padding` and `background`.** Fixed by `work/panel-look`: a widget's own `padding` is
  still read by nothing but a tooltip, and a column written with one is now refused at load by name; a
  container's style can name a `backdrop`, which is painted under its children where a pack asks for it. The
  four panel screens take their margin and that backdrop from a `panel` class of the pack's theme, so their
  text no longer starts at the window's edge and the yard no longer shows through it.
- The engine reports the pointer as having left only when the window loses the focus; the pointer *leaving*
  the window is not read from SDL, so a screen keeps its hover.
- The development tools' own buttons act on clicks only; a player at the keyboard alone cannot press them.
- `ScreenInput` names the widget a key pressed only for activation; widening it to every non-cancel
  navigation leaves all twelve matching host tests green, so only the sample catches it. Worth one host test.
- In the game's screens the window's input step and the control API's serve point both write one "clicked"
  slot, the serve point later in the frame, so a driven click could replace a real one in a `--window
  --control` run. Nothing in the repo drives both at once.
- `TableWidget.TheTopmostRowShown` returns the first cell's row background, so at a fractional scroll its
  midpoint can sit in the header strip. No idle-game table scrolls, so nothing reaches it.
- `ListType` reports no row geometry, so a list's rows cannot be clicked the way a table's rows now can.
- `IdleGameReport.Visible` reports the `--window` argument, not a window state, because the window exposes
  no such property. It is the truest value available.
- `src/Economicon.Cli/UiScene.cs` and `TypingLoad.cs` still drive widget trees with loops of their own,
  rather than the engine's new connection.
- A pack standing more than 1,000 workshops kills the run with no cause named; the base pack caps at 360.
  The boundary message belongs in `m7-idle-mods`.
- The idle program installs no crash guard and prints only the message of a simulation fault, losing the
  inner cause.
- `IdleGame.Run` takes no content, mods or pack-order option, so a modder with no source access can only
  edit the base pack's files. `m7-idle-mods`' job.
- A refused slot still reports ticks missed and left above zero for a game that in fact started fresh.
- `SavedGamesTests.AskIfItIsTime_OnTheFramePath_AllocatesNoBytes` uses a clock that never moves, so it
  measures the early return only.
- `SavedGames.Failure` is written on the saving thread and read on the frame thread with no barrier.
- The catch-up wording says nil of nil seconds on a game that was away no time, because no binding turns a
  widget off.
- A number whose digits a frame has never drawn costs that frame the glyph's trip to the GPU; the engine
  could warm a font's digits with the rest of a look's switch.
- `econ content validate` over all four idle packs together reports six `unknown-def-type` on
  `engine:material` and `engine:input-binding`; the sample packs do the same, so it is the engine's today.
- A UTF-8 BOM was added to the `PublicAPI` files and the two screen pack files by whichever tool rewrote
  them; the packs load and validate, so it is cosmetic.
- The purse check bounds "charged roughly the cost", not "charged exactly the cost": an undercharge of 1 or
  2 coins out of 17 can pass when the measured step earned and the buy tick did not (A15's trade-off).
- An unnamed "Test host process crashed" red has appeared under heavy external load in four sessions now,
  naming no case. The engine's to chase; a fixture owning the window's `App` would stop one starved scene
  failing a dozen unrelated cases.
- `.github/idle-control.ps1` gives the live run 60 seconds of headroom over the carried-on run's tick; a
  macOS runner slower than that fails the step loudly rather than passing it silently.

### The checks

`pwsh -NoProfile -File scripts/check.ps1` on `fc06b125`: **GREEN in 149.3s** (build 7.8s, fast tests 132.0s,
guard scan 9.3s), and **GREEN in 296.0s** in the reviewer's own worktree at the same commit.
`pwsh -NoProfile -File scripts/check.ps1 -Full` on the branch with T15's code: **GREEN in 1,044.0s** (Release
build 111.4s, all tests 925.3s, guard scan 7.3s); it was run here as well as on CI because the goal changed
what the graphics card draws. Everything committed since is goal documents only. The fast check's
three-second test-time limit was judged on none of these runs - other programs held 51% to 78% of this PC
throughout - so that one claim rests on CI, which runs the full gate on all three systems on the pull
request.
