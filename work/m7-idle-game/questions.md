# Questions for the owner

None parked. Technical choices are recorded here as assumptions as the tasks make them, those that settle
something the owner would want to read marked "Owner review:" (goal.md, *Agents decide / owner decides*).

## A1 (T3, 2026-12-24): The price chart follows the one good the market screen is showing

**Question:** The market has a price chart and the game has several goods. Which prices does one chart line
follow?

**Options:**
- *One line for the good the screen shows*, which the screen points at a good and the chart follows. The
  engine's chart series takes one number by the name a view model binds it under
  (`src/Economicon.UI/BoundValues.Charts.cs:30`), and a name is fixed when the code is built, so one bound
  value is one line.
- *A line per good*, which needs one bound value per good and so a name per good at build time: a pack that
  brings a good of its own would get no line, which the moddability rule refuses
  (`.claude/rules/moddability.md`, no closed sets of content).
- *A line per good through a bar chart's rows*, which the engine does support over a list
  (`BoundValues.Charts.cs:70`), but a bar chart shows one moment rather than a history.

**Chosen:** one line, following the price of the good the market screen shows
(`GameReadings.ShownPrice`, chosen by `GameReadings.ChosenGood`). A pack that brings a good of its own is
shown like any other, because the screen points the chart at a row and not at a name in code.

**To change it later:** the task that builds the market screen (T6) could keep a history of every good and
plot several lines by holding a series per row rather than per bound value; the publication already carries
every good's price, so nothing of the simulation would change.

## A2 (T3, 2026-12-24): What an upgrade costs is read from the game's files, not sent every tick

**Question:** A screen shows each upgrade with its cost and whether it is bought. The cost never changes
while a game runs. Is it published every tick beside whether it is bought, or read once when the game loads?

**Options:**
- *Read once from the content*, handed to the view model when the game opens. One number less per upgrade
  per tick, and the cost is a def's own field (`samples/IdleGame/UpgradeDef.cs:18`) that no system writes.
- *Published every tick*, which would need the cost in a store so a publication could copy a column of it;
  the game keeps no such column, so this would add one that never changes.

**Chosen:** read once. The upgrades' publication carries whether each is bought, and the costs are handed to
the view model as a list when the game is opened.

**To change it later:** an upgrade whose cost a rule effect could change would need the cost in a store and a
second column in the publication; the view model's row already holds the field, so only where it is filled
from would move.

## A3 (T4, 2026-12-24): Owner review: the saving test proves the save costs no frames, not the frame limit itself

**Question:** T4 is to show that no frame goes over 13.9 ms while a save of a thousand-workshop game is
written. On this PC the frames pass that limit with no save asked for at all - the owner games on it while
agents work, and the gate's own report said other programs used 40 to 67% of it during these runs. What does
T4's test assert?

**Options:**
- *The limit itself, 13.9 ms, in T4.* What the goal's own wording says, but it fails here for a reason that
  has nothing to do with saving: measured with the save taken out, the longest frame of the same stretch was
  still 34 to 57 ms. A test that is red whenever the owner is playing something is a test the gate cannot
  keep, and getting it green would mean a looser number, which is his to decide and not mine.
- *That the save costs the frames nothing, in T4, and the limit on a quiet PC, in T10.* The test plays a
  thousand-workshop game for 2,000 frames with no save, asks for one, plays 2,000 more, and compares the two
  stretches' middle frame with a millisecond of slack. It is red if saving ever starts costing the frames,
  whatever the PC is doing, and it is the question T4 is really about. The limit is already the second thing
  T10 measures, word for word, on the quiet PC the orchestrator arranges.
- *Mark T4's frame test slow and skip it here.* It would assert the right number and never run until T10's
  window, so nothing would be proved either way in between.

**Chosen:** the second. T4's `SavingWhileItPlaysTests` asserts the comparison: middle frame 1.03, 1.03 and
1.14 ms with no save against 1.16, 1.15 and 1.16 ms while saving, over three runs. The limit of 13.9 ms is
not loosened anywhere and nothing stored is re-recorded; it stays exactly as the goal states it and is
proved in T10, whose second acceptance item is already this same sentence.

**To change it later:** nothing would have to be rebuilt - the test keeps both stretches' longest frames and
prints them, so asserting the absolute limit instead is one assertion, on a PC quiet enough to hold it.

## A4 (T5, 2026-12-24): Owner review: a game carries on for at most an hour of the time it was away
**Question:** How long an absence should the game carry on for, given that the missed ticks are really run?
**Options:** A catch-up runs the missed ticks for real, twenty a tick-second, so the cap is what a player
waits at load. Measured on this PC while it was busy: a full hour of absence is 72,000 ticks, caught up in
about 15 seconds, with 4,674 frames drawn while it ran. A night of eight hours would be 576,000 ticks and a
wait of minutes; ten minutes would be a wait under three seconds but almost no progress to come back to.
**Chosen:** an hour, as the default, with `--away-cap-seconds` naming another on the line. It is the longest
absence whose catch-up stays in seconds rather than minutes at the game's normal size, the frames go on being
drawn throughout, and the player can stop it and keep what it has run. goal.md hands the cap to agents
(*Agents decide*); this is logged for review because a different cap changes what a returning player gets.
**To change it later:** one number (`TimeAway.DefaultCapSeconds`); nothing is rebuilt and no save changes.

## A5 (T5, 2026-12-24): The missed ticks are run through the game's session, not straight onto the world
**Question:** How do the missed ticks reach the world: through `CatchUp`, which the game's rules already
hold, or through the host's own step control?
**Options:** `CatchUp` advances a `World` directly, which only the thread that owns the world may do; in the
running game that thread is the simulation's and it advances through the play session, which gathers and
records every tick's turn. Advancing the world beneath the session would leave the command log short of those
ticks and the ordering peer behind its world, so a replay of the run would no longer play the same game -
the one thing goal.md's wall-clock decision asks for. Asking the host for exactly the missed ticks
(`GameHost.QueueStep`) runs them through the same session as every other tick of the game.
**Chosen:** the host's step control, a slice of 200 ticks at a time from the thread that draws, with the
schedule paused while it runs so the only ticks that run are the ones the game missed. `CatchUp` stays what
m7-idle-rules built it as: the catch-up for a host that owns its world outright, which that goal's tests use.
**To change it later:** the slicing is 60 lines (`CatchingUp`); the alternative needs the engine to let a
host run a session's ticks from outside its own thread, which it does not.

## A6 (T6, 2026-12-24): The game names which reading fills each gap in a wording
**Question:** A wording in the pack's text file has gaps in it ("Coins: {Purse}"), and the layout file names
the text a widget says, but nothing in either file says which reading fills a gap. Where does that go?
**Options:** The engine fills a gap from a bound value given in code (`BoundValues.Fills`), and a layout entry
has no field for it: `engine:screen` widgets carry `says`, `bound`, `command` and `columns`, and nothing that
names a fill (src/Economicon.UI/WidgetDef.cs). A number shown on its own would be a second option - a widget
bound to the reading with no wording around it - but `engine:text` takes only text bindings, so the number
would arrive with no words beside it and no pack could word it. Writing the gaps into the layout file would be
an engine change: a new field on the widget def, read and checked by the load, which is m5 work and not this
goal's.
**Chosen:** three lines in the game's own screen code, each naming a widget by the ID its layout entry gave it
and a reading by its property name, in one table with a comment saying why it is there
(samples/IdleGame.Presentation/GameScreens.cs). A pack that renames a widget or moves it to another screen
keeps working as long as the ID stays; a pack that adds a widget with a gap of its own cannot fill it without
the game being rebuilt, which is the part a layout field would fix.
**To change it later:** the three lines go when the widget def grows a field for it; nothing else changes,
because the engine already fills gaps the same way underneath.

## A7 (T7, 2026-12-24): A widget's file names the screen a press on it opens
**Question:** A player must reach every screen and the yard from the window alone. Nothing in the engine lets
a pack say that a press on a widget opens another screen: a widget def carries `command` (a view model command
that reaches the simulation) and nothing else a press leads to (src/Economicon.UI/WidgetDef.cs).
**Options:**
- *A command per screen on the game's own view model* (`ShowMarket`, `ShowUpgrades`, ...), with the screen
  switch done in the game's code. It needs no engine change, but it is a closed list over something a pack can
  add: a mod that adds a screen could not put a button to it on any screen
  (.claude/rules/moddability.md, *No closed sets of content*).
- *One command that walks the screens in turn*, which a mod's screen joins without code. It is moddable, but a
  player gets no way to the screen he wants, only to the next one.
- *A field on the widget def, `opens`*, naming the screen a press on that widget opens, with the load checking
  that a pack of the same load declares it and the kind answering whether a press on it leads anywhere at all.
  The game reads the screen off the widget a press landed on and opens it between frames.
**Chosen:** the field on the widget def, which goal.md's *Decisions already made* asks for ("a gap in the
engine is fixed in the engine with its own test, then used here"). Opening the screen stays the caller's step
and never the tree's, because building a screen reads the loaded defs and allocates, which never belongs on
the thread that draws. The game's four screens are now reached by buttons the pack's own file declares, and a
mod adding a fifth adds a button to it the same way.
**To change it later:** the field is about 40 lines across the widget def, the button kind, the load's checks
and the tree's reader; a pack that uses it would have to say where its buttons lead some other way.

## A8 (T7, 2026-12-24): One button both starts and stops selling a good on its own
**Question:** The market screen has one button bound to the standing-order command, and what that command
asked for was a separate choice nothing on the screen set, so a press could only ever ask for what the game
already had: a new game has selling on its own off, so no press from the window could ever turn it on.
**Options:** A second widget to set the choice with - a checkbox bound to it, pressed before the button - which
is how the screen picks a row of a table, but two widgets for one switch. Or the command itself turns the
choice round, so the first press starts the standing order and the next stops it.
**Chosen:** the command turns it round, which is what the pack's own wording already says the button does
("Switch selling on its own"). One press from a new game starts selling, a second stops it, and nothing
outside the window is needed either way. The unit test of that command was rewritten for it, and a second was
added for the press that turns it off again.
**To change it later:** two lines in the game's view model, plus the two tests.

## A9 (T9, 2026-12-25): A button of the pack saves the game, through the program and not the world
**Question:** The driven game has to save to a slot by widget ID, and a player at the window had no way to
save at all: the four screens of the pack reach the five commands of the simulation, and saving is none of
them. What does a press on a save button reach?
**Options:**
- *A command of the world like the other five*, which the view model already maps. But a save is not something
  a tick does: a world that knew it had been saved would hash differently for having been saved, and the save
  is taken by the thread that owns the world and written by a thread of its own, neither of which a command
  reaches.
- *A control method of the run*, asked for from outside the window. It saves nothing for a player at the
  window, which is what *Saves* under *Done when* asks for.
- *A command of the view model that the program wires to its own saving*, bound to a widget exactly as the
  other five are, so the pack declares the button and the program says where the save goes.
**Chosen:** the view model's own command, wired by the program. The pack's workshops screen gained a "Save the
game" button, the view model a `SaveGame` it refuses until a program says where a save goes, and the program
points it at the slot the line names or at the first slot a player chooses. A press reaches the program, never
a tick, so two runs of one world still hash alike whether or not either was saved.
**To change it later:** the button and its wording in the pack, two methods on the view model and one line in
the program.

## A10 (T9, 2026-12-25): The game serves the engine's own control methods and none of its own
**Question:** A served run could answer anything a game wanted to publish - what it has played, saved and
caught up on - under a name of its own, such as `game:report`. Should it?
**Options:**
- *A method of its own.* It was written and it works, but the client that ships refuses it before it ever
  reaches the run: `econ call` holds a closed list of method names (src/Economicon.Cli/ServedMethods.cs) and
  answers "no served world answers 'game:report'". An agent could reach it only with a client of its own,
  which is the opposite of what the visibility rule asks for.
- *The engine's methods alone*, with everything else read where it already is: the purse and every widget
  from `ui:tree`, the tick and the state hash from the world's own methods, the saves from the slot files the
  game writes, and what a run played from the report it prints and from `--report`.
**Chosen:** the engine's methods alone. Nothing a driven game needs is out of reach, and no part of this game
is reachable only through a client nobody has.
**To change it later:** nothing here; the engine's own gap is a follow-up (the shipped client cannot reach a
method a game serves, so a game that needs one needs a change to `econ call` first).

## A11 (T8, 2026-12-24): A rebound key is kept by the engine's own rebinding, not by a setting per key
**Question:** The task says the game declares "the keys it lets the player rebind" through the settings
registry, "each with its ID, type, default and range". A key could be a choice setting of its own
(`idle:key-for-sell`, options A to Z), or the engine's existing rebinding could keep it.
**Options:**
- *A choice setting per action.* It reads literally, and each key then has an ID, a type, a default and a
  range of its own. But it is a second place a key lives: the host resolves a press through
  `InputBindings`, so every setting would have to be copied into the table at start and on every change, and
  the two could disagree. It also closes the set: a mod that binds an action of its own gets no setting,
  because the game's code would have to declare one for it.
- *The engine's own rebinding* (`InputBindings.Rebind`, kept in the registry and written to settings.json by
  the engine). One place holds a key, the player's key already survives a restart, and the screen walks the
  binding table, so a mod's own bound action appears on the screen with no change here. What the registry
  holds for it is the engine's shape, not an `idle:` setting of the game's.
**Chosen:** the engine's own rebinding. The game declares its own settings for the interface size, the window
size and the window mode - each with its ID, type, default and range - and the rebindable actions are
whatever the loaded packs bound a key to, which is the set a mod can add to. The settings screen reads and
changes both through the same widget IDs.
**To change it later:** a declaration per action in the game's own settings and a copy step at start and on
every change; the screen itself would read the settings instead of the table.

## A12 (T8, 2026-12-24): The screen moves an action onto a letter key, one key at a time
**Question:** A player rebinding a key would press the key they want. No widget in the engine's UI takes a
key press as its value, so what does the settings screen offer?
**Options:**
- *A widget that listens for the next key pressed.* It is what a player expects, but it is a new widget kind
  in the engine's UI with its own layout, theme and text handling, which is a goal of its own.
- *A field the key is typed into by name.* It needs no new widget, but "Numpad7" typed into a text field is
  worse to use than a list, and every misspelling is a refusal to word.
- *Buttons that step through the keys*, which is how the screen steps through the window sizes and modes
  beside it. The screen shows one action and the key it answers to, and three buttons move that action onto
  the next letter key, put the pack's own key back, or show the next action the packs bound.
**Chosen:** the stepping buttons, over the letter keys A to Z. Every rebindable action is reachable, nothing
new is needed in the engine, and the screen reads back as a widget tree an agent drives by ID.
**To change it later:** the new widget kind in the engine, and three widgets of the pack's layout replaced by
one.

## A13 (T8, 2026-12-24): The window sizes the game offers live in the game's code, not in its pack
**Question:** The game offers three window sizes. A mod can read and change the setting by its ID, but it
cannot add a fourth size, because the list is declared in the game's code.
**Options:**
- *A def in the pack*, which a mod would add to as it adds a good. But a setting must be declared before the
  settings file is read, and the file must be read before the window opens, which is before any pack has been
  loaded. The load would have to be split in two for the sizes alone.
- *The game's code*, as the engine itself declares the window modes it offers.
**Chosen:** the game's code. The set of window sizes is the shape of a setting's range rather than content of
the game, every setting is reachable by ID, and the rebindable actions - the part of this screen a mod really
does add to - come from the loaded packs already.
**To change it later:** the content load split so that one pass reads the defs a setting's range needs before
the window opens.

## A14 (T12, 2026-12-25): The live half of the time-away proof is stepped, not left to the clock
**Question:** The hash equality behind *Time away* compares a caught-up game with the same game "played
live". Holding the live world still to compare it at an exact tick means its ticks are asked for by a step
rather than by the game's own twenty-a-second schedule. Does that weaken what the test proves?
**Options:**
- Hold it and step it (chosen): the comparison lands on its tick on any machine, however busy. What is lost
  is that the live ticks no longer run under the wall-clock schedule.
- Leave it free-running and keep asking: the live side plays exactly as a player's does, but the test misses
  its tick whenever the frame thread is held longer than a tick, which is what reddened the reviewer's gate.
- Let it run free and pause it a few ticks short, then step the rest: keeps most of the schedule, but the
  pause still has to land before the compared tick, so the race is narrowed, not closed.
**Chosen:** Held and stepped. A tick does the same work whoever asks for it: the schedule decides when a tick
runs, never what it changes, and the wall clock is read on the frame thread and never inside the simulation
(`samples/IdleGame.Run/IdleGameRun.cs`, `Frame`). What the test is for - that a catch-up takes no shortcut,
runs no tick twice and loses no session - is carried entirely by the live side running those ticks outside a
catch-up, which the test now asserts (`Away().TicksMissed` is zero). CI's driven game holds its worlds the
same way for the same comparison (`.github/idle-control.ps1`), so the suite and CI now agree.
**To change it later:** the live run would go back to drawing frames until it reached the tick, and the test
would be load-dependent again; the third option above would need a slack constant chosen against the slowest
machine the gate runs on.

## A15 (T14, 2026-12-25): What a tick of play earns is measured in the driven run, not assumed to be nil
**Question:** How should the driven game's purse check allow for the coins the tick that carries a buy earns,
without letting a buy that charges too little through?
**Options:**
- *Measure a tick of play in the run and allow it* (chosen). The run is stepped with nothing bought until one
  of those steps earns, and what that step earned is what the check allows over the buy's own tick. The game
  earns 2 coins every fourth tick and nothing on the other three (measured over 2,500 ticks of a seed-1 game,
  `IdleGame.Tests`), so a single step would measure nil three times in four and still be followed by a tick
  that earns: stepping until a step earns is what makes the measurement the earning tick's.
- *Allow a fixed slack of a coin or two.* A number nothing in the run measures, and it would have to be
  re-chosen whenever the content's prices, recipes or upgrades change; a workshop charging a coin less than
  the table says would pass under it.
- *Switch selling off for the buy tick and on again after.* Exact, and it holds the buy to the cost with no
  allowance at all - but the driven game is the proof that a player's own clicks play this game, and two
  clicks nothing in the goal asks for would be in the middle of it.
**Chosen:** the first. It reads what the game itself earns in the run that is being checked, so it holds on
any content a pack brings, and the check still fires on a workshop stood for nothing (both halves are proved
in `IdleControlTests` against a stood-in game and client).
**To change it later:** the two steps and the measuring function come out of `.github/idle-control.ps1`, and
the two probe tests with them; the check would go back to one purse reading either side of the buy.

## A16 (T16, 2026-12-25): Owner review: the connection from a window's input to a screen lives in the interface
**Question:** Where does the engine's one ready connection from a window's real input to a widget screen
live, and what shape does it take, given that the host assembly does not reference the interface assembly
and the interface assembly does not reference the host?

**Options:**
- **In the interface assembly (`Economicon.UI`), as a plain class a game assigns to `GameHost.InputStep`.**
  The interface already references everything the connection needs: the widget tree is its own, and the
  frame's input, the player's bindings, the key set, the clipboard and the answer the host wants
  (`InputState`, `InputBindings`, `KeySet`, `Clipboard`, `TakenInput`) are all in `Economicon.Platform`,
  which it references. `GameHost.InputStep` takes a delegate (`TakeInput`), and a method group converts to
  it in the game's own assembly, which references both. No new project reference, no change to the
  architecture tests' list of projects held apart (`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:128`).
- **In the host assembly (`Economicon.Host`).** The delegate it fills lives there, so it would sit beside
  its own contract; but `Economicon.Host` does not reference `Economicon.UI` (`src/Economicon.Host/Economicon.Host.csproj`),
  and making it do so would put the whole widget system behind every headless host and would have to be
  argued past the architecture tests.
- **In a new assembly of its own.** A third project for one 180-line class, which every game would then
  have to reference as well; nothing else would go in it.

**Chosen:** the interface assembly, `src/Economicon.UI/ScreenInput.cs`, with one delegate seam
(`src/Economicon.UI/KeyTheOwnerKeeps.cs`) for a key the screen's owner acts on itself and one `Showing`
switch for whether the screen is in front of the player. The seam and the switch exist because the
development tools need them: the tools open and close on a key of their own, read inside the frame's own
walk over its keys so that a key which arrived before that press still belongs to the game. Both are used
by a real caller today; neither was added on speculation.

**To change it later:** the type is public and declared in `src/Economicon.UI/PublicAPI.Unshipped.txt`, so
moving it later is a public API change that every game using it would follow. Nothing outside it knows where
it lives, so moving the file within the interface assembly costs nothing.

## A17 (T15, 2026-12-25): The game's screens copy and paste within themselves, not to the PC's clipboard

**Question:** What does the idle game hand its screen connection as the clipboard that copying, cutting and
pasting in a text field go through?

**Options:**
- **A clipboard of the game's own** (`InMemoryClipboard`, `src/Economicon.Platform/InMemoryClipboard.cs`):
  cutting and pasting work inside the game's own fields, which is what the settings screen's interface-size
  field needs; nothing crosses between the game and the rest of the PC. No engine change.
- **A new seam on the host to the PC's clipboard.** `GameHost` has no clipboard of its own today
  (`grep -rn "Clipboard" src/Economicon.Host` finds none) and `Economicon.Platform.Clipboard` has only the
  in-memory implementation in the repo, so this would mean a new SDL-backed clipboard, a new host property,
  and the public API change on both. T15 asks for the window's input on the screens, not for a new engine
  capability, and no goal item needs text to travel between the game and other programs.

**Chosen:** the clipboard of the game's own, built in `samples/IdleGame.Run/IdleGameRun.cs` and handed to
`GameScreens.TakeTheWindowsInput`. The code says so at the field.

**To change it later:** the game would pass the host's clipboard instead of its own - one argument at one
call site - once the engine has one. Nothing else in the game would change.
