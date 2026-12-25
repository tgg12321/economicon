# Questions for the owner

No question is parked: both tasks that could not start are waiting on other goals reaching `main`, not on an
answer. The assumptions below were taken at planning time and can be reversed.

## A1 (T1, 2026-12-23): The game's own test mod grows into the mod you can copy
**Question:** Does this goal's data mod grow out of the mod the game's rules already ship, or is a second
data mod folder added beside it?
**Options:** The mod the rules goal shipped already adds a good, a recipe, a workshop kind and an upgrade and
changes prices, is written the way a player's mod would be, and a committed scenario already proves its
changes in a run; everything still missing is the readme, the restyle and the language. A second folder would
duplicate all of that, and the pack test that walks the sample data mods assumes one dependency per mod.
**Chosen:** Grow the existing mod. T1 adds what is missing instead of writing a near-copy, so there is one
data mod to read and one to keep working.
**To change it later:** Copy the mod's folder, give it a new ID and point the scenario and the readme at it.

## A2 (T4, 2026-12-23): Owner review: a mod's command is answered from outside the running game
**Question:** The goal says the mod with code adds a console command, and there is no in-game console yet.
How does the mod's command become reachable?
**Options:** (a) Wait for the console goal: it is not planned, so this goal item would never be met.
(b) Let the mod's own game code answer it: nothing outside the game could call it, and the console would have
to be taught about it again later. (c) Let a module register a named command that the control API already
answers from outside the game, which is the one registry the console goal says it will run its console over.
**Chosen:** (c), as a small engine addition with its own test, which is what the goal's *Decisions already
made* ask for when a mod cannot reach something. It costs a declared public engine API.
**To change it later:** The console goal would absorb the registry; a different shape there means moving the
mod's one registration and the engine test that covers it.

## A3 (T3, 2026-12-23): The mod's one rate is a constant in its code, not a number in its pack
**Question:** The mod's heap grows by a fixed amount each tick. Should that amount live in the mod's pack
data, so a player can change it without rebuilding the mod, or as a constant in the mod's code?
**Options:** (a) A def type of the mod's own, registered through `IModule.RegisterDefTypes`, with the rate in
`pack/defs/`. This is the moddable shape (.claude/rules/moddability.md), but `econ content validate` builds
its def types from the host's modules before a pack's code is read
(`src/Economicon.Cli/ContentCommand.cs:78`), so a def of a type only the mod brings is a fault: the mod's own
`ContentCheck_OfTheBuiltPackBesideTheGamesPack_AcceptsBoth` would fail, and the engine fix that is needed is
its own piece of work. (b) An engine tunable (`ModuleBuilder.AddTunable`), which lives in the world's tunables
store and is hashed and set by a command - but it needs the engine's tunables module named in every scenario
that loads the mod, which is a second thing to get right for a number nobody changes yet. (c) A named public
constant in the mod's code, with its unit and its bound in a comment.
**Chosen:** (c). The mod's *content* is already in data (the scrap good in `pack/defs/goods.json`); the rate
is the one number its own mechanism needs, no goal item asks for it to be data, and nothing in the repo reads
it from outside. The engine gap under (a) is written down as a follow-up in progress.md.
**To change it later:** Add the def type and move the rate into `pack/defs/`, once `econ content validate`
reads a pack's own def types; the mod's store and system do not change.

## A4 (T5, 2026-12-23): The thread sweep runs the scripted run of both mods, not the bots' long one
**Question:** Which run of both mods has to give the same hash at 1, 2, 8 and 32 worker threads: the
scripted scenario, or the hundred thousand ticks the bots play of that scenario's world?
**Options:** *The scenario (chosen).* It is the run with a hash to compare at all: `econ run` records a
checkpoint trail and a replay, so the four thread counts and the record-and-replay check are the same
comparison over the same file, and that comparison is what CI then repeats on three systems. Six runs of
2,000 ticks take 6 s on the owner's PC. *The bots' run.* A bot plays in-process, so a hash of it would have
to be taken by the test rather than by the engine's own trail, and four of them at a hundred thousand ticks
each would be the one slow case that costs minutes on a hosted runner, over the same systems and the same
stores the scenario already covers. The bots' run is what proves the world holds up for a run's length;
splitting its work over thread counts is what the scenario proves.
**Chosen:** the sweep is over the shipped scenario, at its own 2,000 ticks, in
`Run_OfTheScenarioTheModShips_EndsOnOneHash_AtOneTwoEightAndThirtyTwoThreads`; the bots' hundred thousand
ticks run with the rules checked every tick and are held to never going backwards.
**To change it later:** a test that plays the bots' run at each thread count would need a deterministic bot
schedule and a hash taken in-process; nothing of the mods or the scenario would change.

## A5 (T6, 2026-12-24): Owner review: the game now records which good or workshop each row of its state is for

**Question:** A save of the idle game with the data mod on, reopened with that mod uninstalled, loaded with no
word of warning and then broke the game's own rules on the next tick. The mod adds one good, recipe, workshop
kind and upgrade and takes one of each away, so the stores either side have exactly the same number of rows
and those rows stand for other content. Who is at fault, and where is it fixed?

**Options:**

- *The game (chosen).* Its stores keep one row per def, in the content's own order, and nothing in the state
  said which def a row was for. The engine's rule for a missing pack is the one `m3` settled and the owner
  approved: a pack is gone only when the saved state still refers to content it held, and a pack nothing
  needs may be uninstalled (`src/Economicon.Sim/ContentRemap.cs:181`). With no reference in the state there
  was nothing for the rule to find. The design doc already requires what was missing: state refers to content
  by dense integer ID "and every snapshot therefore carries the table that maps them back to `pack:name`"
  (section 4.3). The game carried the numbers and not the table.
- *The engine, by refusing any save whose pack list has lost a pack.* Shorter, and it would protect every game
  on the engine however it lays its state out. It reverses the `m3` decision above (a pack nothing needs could
  no longer be uninstalled), and it would hide the precise list of missing content that design section 6
  promises behind a refusal taken from the head, so the six cases of `SampleDataModSaveTests` would be
  rewritten to expect a different refusal. A rule change of that size, over an approved one, is not T6's.
- *Leave it and write the rule down.* Not honest: neither of the two outcomes T6's acceptance allows happens.
  The save neither refuses nor loads under a stated rule - it loads into a world playing somebody else's
  numbers, and the first tick breaks a rule with no word about why.

**Chosen:** The game's four stores that keep a row per def - prices (a good), kinds (a workshop kind),
upgrades (an upgrade) and restarts (a restart) - each gained a last column naming the def that row stands for,
written once as the world is built and never again. A save now carries those names in its ID table, and a load
over content any of them is gone from is refused by the engine's own rule, naming the pack
(`tests/IdleGame.Tests/IdleGameModSaveTests.cs`).

**To change it later:** The four columns and the loop that fills them are about thirty lines of the game's
module. Taking them out again would restore the silent load; moving the check into the engine instead would
mean the second option above, with the `m3` decision and the six sample cases reopened.

## A6 (T6, 2026-12-24): A mod rebuilt in another folder is a different build to a save and to a peer

**Question:** T6 asks that the fingerprint differ "when the C# mod is rebuilt from the same source". Does it?

**Options:** Measured here, in two scratch folders outside the repository: the same sources built twice in the
*same* folder give an assembly that is identical byte for byte (sha256
`f73fac31160f2a98f6776a45e4fb7d9cd4d8e8476776458c4132a730b1fbb63b` both times), because the compiler's build
is deterministic. Built in two *different* folders they differ (`f73fac31...` against `737c5bc3...`), because
the paths of the sources go into the compilation. A modder rebuilding in place therefore keeps the same
fingerprint; a second person who builds the same sources in their own folder does not.

**Chosen:** Tested as a modder meets it: the mod is built a second time in a second modder's folder, and a save
made with the first build, read over the second, reports the pack whose code moved and the two hashes
(`Save_OfBothMods_ReadOverARebuildOfTheCodeMod_SaysThatPacksCodeMoved`). That is the promise
`docs/formats/save-file.md` makes - a mod rebuilt under the version it already had is a different fingerprint,
reported beside a run that passed and never a refusal - and it holds. The conservative side effect is real and
worth the owner knowing: two players who each built the same sources themselves cannot join each other's game,
because their builds are not the same bytes. Shipping the built pack, as a mod site would, gives both players
one build and one fingerprint.

**To change it later:** Making two builds of one source agree would mean mapping the source paths out of the
compilation (`PathMap`) in the mod kit's own settings, which is a change to what the kit ships, not to the
game or the engine.

## A7 (T7, 2026-12-25): The game is handed a mod's folders on its own line, not a folder it searches

**Question:** How does a pack of a mod reach the game's own program, which until now loaded four folders it
knew by name?

**Options:** *A repeatable option naming a folder (chosen).* `--mod <folder>`, each folder loaded after the
game's own in the order the line names them. The game knows no mod, no install place and no naming rule; a
mod built anywhere is played by naming where it is, which is also how every test and the control API reach
one. *A folder the game searches for mods at every start.* Closer to how a player with a mod manager installs
one, and it is what the epic will need the day a mod browser exists - but it decides, now and for every game
on this engine, where mods live and in what order a folder's contents load, and it is the kind of decision the
goal puts out of scope ("Out: a mod browser, downloads, publishing").

**Chosen:** The option. It is the smaller claim: the line says which packs load and in what order, nothing is
searched, and a line naming a folder with no pack in it is refused by the loader with the folder in the
message (`Run_WithAModFolderThatHoldsNoPack_NamesThatFolderAndWritesNothing`).

**To change it later:** A searched folder can be added beside the option without taking it away: the option
stays the exact way a test, an agent or a developer names one pack, and the search becomes what a player's
install writes into that list.

## A8 (T7, 2026-12-25): Owner review: a language is picked in the settings file, not yet on a screen

**Question:** Where does a player choose the language the mod adds?

**Options:** *The engine's own player setting (chosen).* The engine already declares the language a player
chose as one of their settings, kept beside the window size and the keys, read at the next start and kept even
in a run whose packs do not hold it. The game now declares it, so a mod that adds a language adds an option to
a setting the player's own file holds. *A row on the game's settings screen.* A player would pick the language
without leaving the game, which is what he would expect of a finished game. It needs a reading, a command and
a widget on a screen the owner approved as it stands, and the goal asks for neither.

**Chosen:** The setting alone. What the goal asks for is that a mod can add a language and that the game is
read in it, and both hold: a run opens in the language the file names and falls back to English line by line
where the mod worded nothing. No code of the game names a language any more.

**What this means for the owner:** a player cannot pick the language from inside the game yet - the choice is
made in the settings file the game keeps beside its saves. Adding the row to the settings screen is listed as
a follow-up and is a small piece of work; it was left out because it adds to a screen you approved.

**To change it later:** The row reads the same setting this already declares, so nothing here is undone: a
reading, a command and a widget in the screens pack are added beside it.

## A9 (T8, 2026-12-25): Owner review: the mod kit now hands every mod the drawing half of the engine too
**Question:** Where can the contract between a game and the screens a mod's code brings live, and what does
shipping it cost?

**Options:**

- *In `Economicon.Mods`, the mod loader, which gains a reference to `Economicon.UI` (chosen).* The contract
  has to name a view model registry (`Economicon.UI.ViewModelTypes`) and a world
  (`Economicon.Sim.World`) in one interface, because a mod's screens register the first and read their numbers
  out of the second. The loader is the only engine project that may: an engine presentation project is checked
  against reaching the simulation at all (`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:264`,
  `PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState`), and no headless project references the
  loader (only `Economicon.Cli` and the loader's own tests do), so nothing headless gains the interface library.
- *In `Economicon.UI`, which would gain a reference to `Economicon.Sim`.* One fewer project reference, and the
  contract would sit beside the bindings it hands back. Rejected: it fails the rule above, whose reason is
  that a type of presentation then cannot name the world or one of its stores however the code is written.
- *A new engine project referencing both.* Clean on paper, but it would be a presentation project in `src/`
  and so held to the same rule, which it would fail for the same reason.

**Chosen:** the loader. The cost is in the package: `Economicon.ModSdk` is one package, so the four
presentation assemblies it now carries (`Economicon.Mods`, `Economicon.UI`, `Economicon.Render`,
`Economicon.Platform`, and `Economicon.Audio` beneath them) are handed to every mod, a mod the simulation
ticks included. Compile only, as the simulation half already is, so nothing of the engine travels beside a mod
and a mod's own output is unchanged. What keeps a simulation mod out of presentation is then what its code
names rather than what it may reference, which is now a test on the built file
(`ModTheSimTicks_NamesNoPresentationAssemblyOfTheEngine`).

**To change it later:** splitting the kit into two packages (a simulation kit and a drawing kit) would move
the reference list without touching a line of the contract or of any mod that uses it; a mod's project file
would name the second package. Moving the contract itself out of the loader would need a project that may
name both halves, which the architecture rule currently forbids.

## A10 (T8, 2026-12-25): A mod that adds a screen ships two packs, and a player installs both
**Question:** Where do a code mod's screen, wording and style files live, given that the pack carrying its
code must stay loadable by a run that draws nothing?

**Options:**

- *A second pack of files alone, beside the one the build lays out (chosen).* The pack a mod's build produces
  carries its code and its simulation content; its layout, wordings and styles go in a second pack folder the
  modder commits and a player copies. A run that plays the simulation and draws nothing registers no screen
  def type, so a layout def in the first pack makes every headless run of that mod refuse the whole load - 14
  `unknown-def-type` faults when it was tried this way, one per def.
- *One pack with everything in it, read only by a game that draws.* One folder for a player to install. It
  would take the mod's own headless tools away: `econ run`, `econ inspect`, the scenario the mod ships and
  every bot and save case of this goal read the mod's pack without a window.
- *Registering the screen def types in every run.* Would put the interface library in every headless host,
  which the engine's own layering forbids.

**Chosen:** two packs. It is what the game's own content already does (`samples/IdleGameScreens`) and what the
data mod does (`samples/IdleGameMod/screens`), so a modder reading either example finds the same shape, and
the mod stays readable by the tools an agent checks it with.

**To change it later:** merging the two would need the content loader to be told which defs a headless run may
skip, which is a change to how every pack is read, not to this mod.

## A11 (T8, 2026-12-25): A game drives a pack's screen through the bindings alone
**Question:** How does a game refresh, reword and click the screen a pack brought, without knowing that
pack's view model type?

**Options:**

- *Three members on the handle a screen is already opened with (chosen).* `ScreenBindings` is the type-erased
  handle `ScreenLibrary.Open` takes, so `Refresh`, `Reword` and `Clicked` on it let a game keep one field for
  whatever screen is on view and no branch on whose view model it reads.
- *Asking the pack to do it.* The pack hands back a fresh set of bindings each time it is asked, so a screen
  opened twice would bind its widgets twice; and the game would hold both the pack and the bindings and keep
  them in step.
- *A field per view model type.* The game would have to know every view model a pack might bring.

**Chosen:** the handle. Three one-line forwards in the engine and three declared public API lines.

**To change it later:** the calls would move back behind a generic field in the game, and the three members
would come off the engine's public API - a day at most, and no mod sees them either way.
