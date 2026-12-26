# Questions for the owner

## A1 (T5, 2026-12-25): Owner review: The yard becomes a mod's screen, so a plain game has four
**Question:** Where should the yard screen and the buttons that open it live, now that they show with no mod
loaded?
**Options:** Leave the yard in the game's own pack and hide a button whose screen no pack declares - but the
game's pack does declare the yard, so its button would still show on every screen, which is the fault.
Move the yard screen and its four buttons into a sample mod, which is how the sample code mod already adds
its own screen and its own button to another pack's screen.
**Chosen:** Move them into a sample mod. It is what the goal asks for in plain words ("the yard's button only
when a loaded mod provides that screen"), it needs no engine change, and it leaves the game's own pack with
the four screens the goal counts pictures of. The consequence is that the workshops the renderer draws are
only reached with that mod loaded; the renderer itself is untouched.
**To change it later:** Moving the screen and its buttons back into the game's pack, one file, no code.

## Q1 (T1, 2026-12-25): Can the finished screen-panel work be merged first?
**Decision:** Shall I carry on with the checks red on one line until the screen-panel work reaches the main copy?
**Why it matters:** Until then every automatic check on this work reports a fault it cannot clear, so a real fault of this work's could hide behind it.
**Choices:**
- **Merge the finished panel work first** (recommended): You merge the screen-panel work that is already finished, and the next check on this work comes back clean.
- **Carry on and look past that one line**: Work goes on as planned, but every check reports a fault that is not this work's, and a new one is easy to miss among them.
**Recommendation:** The panel work is finished and reviewed already, so merging it costs you one step and leaves every later check on this work clean.
**Question:** Can `goal/panel-look` be merged to `main`, so the guard scan stops failing on
`work/panel-look/goal.md` for this branch?
**Context:** This branch starts from a merge of `goal/panel-look` (f9f3024e), which brings
`work/panel-look/goal.md` with it; `origin/main` is still at 32dc98e0 and does not have it. `check.ps1`
exempts only the branch's own goal statement (`Test-OwnGoalStatement`, scripts/check.ps1:276), so the file
reads as an owner-controlled file changed and the guard scan is red. `git diff --stat main...HEAD` shows it
arrived with that merge, before any commit of this goal.
**Options:** Merge panel-look to main: the scan base then already holds the file, the violation goes away with
no change to this branch, and merging a pull request is the owner's in any case. Approve a line for it in
`quality/approved-exceptions.txt`: that file is the guard's own list and needs the owner too, and the
exception would outlive the reason for it. Delete the file on this branch: never - it is the owner's goal
statement, and the guard is right to refuse it.
**Answer:** Nothing to answer: the panel work reached the main copy on 2026-12-26, so this lapsed.
**No longer blocking (2026-12-26):** `main` now carries the panel work (origin/main at 9d6901d8), so the scan
base holds that goal statement and the guard scan is green with no change to this branch. Nothing to answer.

## A2 (T3, 2026-12-26): A row is named by the label content gives it, not by a separate wording
**Question:** Where does the name a table row shows come from: the def's own label, or a wording in the
text file beside the screens?
**Options:** The def's label (`GoodDef.Label`, `WorkshopKindDef.Label`, `UpgradeDef.Label`): one place per
thing, already written for every def the game and its mods ship, patchable and replaceable like any other
field, and the load has it before the first tick. A wording in the pack's text file, looked up by the def's
ID: it would translate with the rest of a screen's text, but every mod that adds content would have to write
a wording for it in every language or show nothing, and the engine's text library words `pack:name` texts and
knows nothing of a def's label (work/idle-game-polish/progress.md, T2 decision record).
**Chosen:** the def's label, carried into the row where the publication's columns are turned into rows. A
mod that adds or patches a def gets its name on the screen with no further file, which is what the goal asks
for; a label is not translated, which no def of this game is today.
**To change it later:** the three readers would ask a text library for the wording of each def instead of
copying the label, and every pack would need a wording per def; the row, the column and the layout file stay
as they are.

## A3 (T4, 2026-12-26): A price that rounds to nothing reads as zero, with no minus in front of it
**Question:** How is a negative value that rounds to zero at the places shown written: with its sign, as .NET
writes it, or without?
**Options:** With the sign, as `(-0.004).ToString("F2")` gives `-0.00` in .NET: it says the value was below
zero, which a reader working to the second place cannot otherwise tell. Without it, `0.00`: what is shown is
zero and reads as zero, which is what the goal asks a price to read as; the exact value is still in the
reading an agent and a chart read, so nothing is lost where it matters.
**Chosen:** without the sign. The goal's words are that numbers read as money, and `-0.00` on a market screen
reads as a fault rather than a price. Only the text is affected: the value, the sort order, the chart, the
save and the state hash all hold the exact number.
**To change it later:** one condition in `Fixed64.WrittenRounded` and the two test cases over it; nothing
else reads the sign.

## A4 (T6, 2026-12-26): The game's own pack words the engine's actions, not the engine's pack
**Question:** Where does the wording of an action a key answers to live: in the engine's own interface pack,
beside the bindings it declares, or in the pack of the game that shows a key?

**Options:**
- *The engine's pack words its own actions* (`packs/economicon.ui/defs/texts.json`): every game that loads it
  reads `Act on what is chosen` with nothing of its own. Tried, and it broke eleven fixtures: a host that
  loads that pack for its bindings alone registers no text def types, and a pack carrying a def type the host
  has not registered is a load fault by design (`SampleScreen.Run.TheScreensOf` registers only
  `ScreenDefsModule`). Making it work means every host that loads the interface pack also registering a text
  library it may never use, and a run that draws a picture and answers no keyboard has no use for one.
- *The game's pack words the actions it shows* (`samples/IdleGameScreens/defs/texts.json`): nothing changes
  for a host that loads the interface pack for keys alone, and a game that shows no key writes nothing. The
  cost is 26 wording defs in each game that does show keys.

**Chosen:** the game's pack. A pack must carry only defs its hosts can read, and the engine's interface pack
is declared as bindings and nothing else; the alternative taxes every host, including ones with no text at
all, for words only a settings screen reads. The lookup itself is by the action's own ID either way, so a mod
words its own action in its own file (tested: `idlegame.own-key`).

**To change it later:** move the 26 wording defs into a pack of the engine's and add a text library to every
host that loads it, or ship them as a second engine pack a game adds to its load order. The lookup, the
engine API (`TextLibrary.Wording`, `BoundValues.FillsWithTheWordingOf`) and every screen stay as they are.

## A5 (T7, 2026-12-26): Owner review: Buttons are wider and their words sit closer to the edge
**Question:** The labels of six buttons are wider than the boxes they are drawn in. What gives way: the
buttons' width, the room their style leaves inside them, the size of their text, or the words themselves?

**Options:**
- *Wider buttons, and the engine's own padding inside them.* The twelve buttons that lead between screens go
  from 124 to 129 logical units and keep one width between them, so a row of three still reads as a row of
  three; the three that move a key take 142, 120 and 124, which is what each of their own words needs. The
  button style's side padding goes from 10 to 6, which is what the engine's own neutral look uses: at 10 the
  widest word a button of this game says ("Workshops", 116 units at this font) cannot fit three to a row of
  the 420-unit panel at any width. The two long buttons of the C# sample mod's own screen ("Back to the
  workshops" at 243 units and "To the market" at 147) take a line each instead of sharing one, because
  together they need 422 units of a 404-unit row whatever their padding.
- *Smaller text on buttons.* One number in the look and nothing else moves, but every button's text is then
  smaller than the text beside it, which is a change to the look of every screen rather than to six boxes.
- *Shorter words.* The shortest change on screen and the one nobody may make here: what a button says is the
  owner's, and the goal's own wording is what the screens were approved with.

**Chosen:** wider buttons with the engine's own padding. It changes only what the goal asked to be readable,
keeps every row of ways looking like one row, and leaves what each button says exactly as it was. Every width
is a number in a pack's own file, so nothing about it is hard to undo.

**To change it later:** the widths and the padding are three files of pack data
(`samples/IdleGameScreens/defs/screens.json`, `.../themes.json` and the C# mod's own `screens.json`); a test
over the tree says which buttons hold their labels at each interface size, so another set of numbers is
judged the same way.
