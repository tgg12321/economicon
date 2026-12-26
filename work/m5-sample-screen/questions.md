# Questions for the owner

No question is waiting on you: Q1, how the three kinds of machine are made to draw the screen, was settled
as the work went and its answer is recorded below. The decisions below were taken as the work went and are
marked for your review where they are worth one; reverse any of them and the work follows.

## A1 (planning, 2026-12-24): Owner review: the menu screen is its own sample program, beside the scene one

**Question:** Should the menu-heavy screen be a new program under `samples/`, or a second mode of the existing
`samples/SampleScene.Run`?

**Options:**
- **A new program and its own pack** (`samples/SampleScreen.*`). The scene sample's committed references stay
  untouched, so the menu screen's own captures can fail on their own; the two programs are independently
  publishable, which the NativeAOT item needs; the cost is one more project set in `Economicon.slnx` and in
  every `.github/*.slnf`, and one more build in CI.
- **A mode of `samples/SampleScene.Run`.** No new projects, one program to publish. But that program's whole
  surface is the 2D figure scene - its report (`SampleSceneReport.Figures`, `GlyphsDrawn`), its arguments, its
  `base`/`modded` variants and the six exact-pixel references in `.github/sample-references/` all describe that
  scene, and six references plus their provenance would have to be re-cut to carry a second screen's variants.
  `samples/SampleScene.Run/SampleScene.Run.csproj` also compiles the four `src/DrivenHost` files in, so a second
  mode would double that program's job rather than show what a game ships.

**Chosen:** a new program with its own base pack, data mod and presentation project. goal.md's *Scope* already
lists "the sample's sim modules, view models, base pack (layout, theme, text), program, sample data mod,
reference images, CI and NativeAOT wiring" as this goal's own, and *Done when* item 1 says "a program in
`samples/`". Keeping the scene sample's references untouched also means a failure in either sample points at
exactly one of them.

**To change it later:** merging the two programs would mean one argument surface, one report shape and re-cut
references on all three systems; splitting them later is the cheaper direction, which is why the split is taken
now.

## A2 (planning, 2026-12-24): Owner review: the screen's pictures are kept the way the scene sample's are

**Question:** How are this screen's reference pictures stored and compared, given the screen draws text at
three resolutions and two variants?

**Options:**
- **The scene sample's own arrangement**, which goal.md's *Decisions already made* names: one picture per
  system per case in `.github/sample-references/`, a `.provenance.json` beside each recording the system,
  architecture, GPU, backend, revision, capture arguments and sha256, compared pixel for pixel by
  `econ compare-pictures` through the engine's own PNG reader. It is proved to catch a widget moved a few
  pixels (`work/m4-sample-ci/summary.md`: a sprite moved three sixteenths of a unit turned all three systems
  red) and it already handles drawn glyphs, which is the risk goal.md names. The cost is one committed picture
  per system per case, each a few hundred kilobytes at full resolution.
- **A tolerance per picture, or a perceptual comparison.** Fewer failures from a driver update, but goal.md's
  *Risks and unknowns* says the tolerance must still catch a widget moved by a few pixels and must never be
  raised to pass, and a loosened comparison is exactly what that forbids.
- **A tree comparison instead of pictures for the extra sizes.** Cheaper in CI, but *Done when* item 3 says each
  case matches its reference image, so a tree alone would not meet it.

**Chosen:** the scene sample's arrangement, reused unchanged, with the number of full-resolution cases decided
by measurement inside T7 (its first acceptance criterion) so software rendering in CI stays affordable.

**To change it later:** a different comparison would mean re-cutting every committed reference on all three
systems and rewriting the comparison helper; the pictures themselves would still be usable.

## A3 (T4, 2026-12-24): Owner review: the big table reads a second set of data the simulation publishes

**Question:** The screen's big table needs ten thousand rows of four columns, and the list beside it shows one
column of sixteen. Should one set of simulated data feed both, or should the table have a set of its own?

**Options:**
- *A set of its own, in a table store, published on its own.* A bound list shows a row type whose fields are
  its columns, so one row type cannot be both the list's one column and the table's four. A store rather than
  entities because the set is dense, fixed in size and never spawns or is removed, which is what a table store
  is for; the world's live entity ids stay at the sixteen the lines need. It costs a second publication, a
  second view the program opens, and a second subscribe and unsubscribe.
- *Grow the lines' set to ten thousand rows of four columns and bind both widgets to it.* One publication and
  one subscription, but the list would then show ten thousand rows, which is not the list goal.md describes,
  and the list's own tests would be rewritten around a row type it shows one field of.
- *Let the table work its rows out from the row number instead of reading a publication.* The cheapest of all
  and the table already reads cells on demand, but the rows would not be the simulation's, which goal.md
  settles: the screen sees only published view models.

**Chosen:** a set of its own. It is the only one that keeps both widgets showing what goal.md describes, and
reading two publications in one screen is what a real game's screen does. The measurements and the full
reasoning are in the decision record in progress.md (T4).

**To change it later:** the store, the publication and the view model's writer would change together; the
layout file, the table and the bound list would not.

## A4 (T6, 2026-12-24): The run is told the display's scale and the player's scale apart
**Question:** The program has to be run at 1920x1080 scaling nothing, at 2560x1440 scaling by 4/3 and at
3840x2160 scaling by 2, and again with a player scale of 1.25. How does a command line say that?

**Options:**
- *One combined scale, written as an exact ratio.* The three cases become `1`, `4/3` and `2` and the player
  case `5/4`, because a player scale of 1.25 on a display that scales nothing is exactly the scale 5/4. One
  option, one parser. Against it: the run could never tell a 3x display from a player at 300 percent, and the
  engine's own range for the player's multiplier (50 to 300 percent) would have nothing to hold.
- *The two apart: a display scale as a ratio and a player scale as a percentage.* This is what
  `UiScale.Of(float, int)` already takes, and each gets the refusal it deserves: a display never scales a
  screen down, a player's percentage is the engine's own range. The ratio is written out rather than taken as
  a float, because a display 4/3 of the way up reaches a game as 1.3333334f and a command line cannot write
  that back; 1.333 would read as 1333/1000 and lay the screen out a pixel out in places.
- *A float for the display scale.* Refused: the float that means 4/3 cannot be typed, and the one that can be
  typed does not mean 4/3.

**Chosen:** the second, as `--display-scale <whole number or numerator/denominator>` and
`--player-scale <percentage>`. The one scale a frame uses is the two multiplied, in its lowest terms, and the
report carries it as `"scale": "4/3"` so a picture can be named after the case that drew it (T7 needs that).

**To change it later:** the two options, the one computed `Scale` they make and the `scale` field of the run's
report. Nothing in the screen or the engine reads them apart.

## A5 (T6, 2026-12-24): Owner review: the screen keeps its own size when the player scales the interface up
**Question:** At a player scale of 1.25 the screen has 1536 by 864 logical units instead of 1920 by 1080. The
column holding everything now follows the screen's width, so the heading, the toolbar and the tabs reflow with
it. The list, the table and the chart inside the first tab are written at fixed widths adding to 1920, and the
column is written 1080 tall, so the right-hand chart and the bottom of the screen are cut off instead of
shrinking to fit. Should this goal make the screen shrink its content?

**Options:**
- *Leave it: reflow as far as the layout file can say it, and record the limit.* A layout file today can say
  only how wide and how high a widget is. Whether a widget shares the space its container has left over or is
  short of (`WidgetLayout.Grow` and `WidgetLayout.Shrink`) is reachable only from code, and `m5-layout-files`
  decided on purpose to leave it out and hand it to the style classes of `m5-themes-text` (its A6). Taking
  that decision back inside this goal would settle another goal's open design question from here.
- *Add `grow` and `shrink` to the widget def now and give the screen's containers their shares.* The screen
  would then shrink to fit at any player scale. It pre-empts the style-class design above, and a pack that
  wrote the shares on the widget would have to be rewritten if they land on a style class instead.
- *Have the sample's own code set the shares.* Refused outright: the layout would stop being data, which is
  the one thing this sample exists to show.

**Chosen:** the first. The screen reflows as far as data can say it today, the limit is recorded here, and the
decision about where a share is written stays with the goal that owns it. What the owner sees meanwhile: at a
player scale above 1 the picture is right down the left and top and cut off on the right and at the bottom.

**To change it later:** two fields on `WidgetDef`, two lines in `ScreenLibrary.TheBox`, and a share on each
container of the sample's layout file. Nothing already written would have to change at 1920 by 1080, because
a share only bites where a container has space left over or is short of it.

## A6 (T9, 2026-12-25): Owner review: keyboard moves are asked for by what they do, never by which key
**Question:** How does an agent or a check press Tab or an arrow key on a running screen, when the way into a
screen from outside names a widget and a keyboard move names none?

**Options:**
- Name the key (`ui:key --key Tab`). Nothing else in the engine knows which key does what: the interface is
  told what a press *meant*, and which key means it lives in a content pack
  (`src/Economicon.UI/NavigationAction.cs`, `src/Economicon.Cli/TypingLoad.cs:180-208`). This would make the
  one way in from outside the exception, and every test driving a key would break the day a pack rebinds it.
- Name what the key does (`ui:navigate --action economicon.ui:focus-the-next`), which is what a real keyboard
  reaches the screen as. Twelve such moves exist and the set is closed, as the keyboard's own moves are.
- Press the key through the host's own input injection, as a run already does for a game action bound to a
  key. That cannot reach a keyboard move at all: those are the screen's and never go through the host's map
  of actions to commands, so there is nothing to bind.

**Chosen:** the second. A press reaches the screen as "move to the next widget", not as "Tab", and the way in
from outside now says the same thing. A pack that puts those moves on other keys changes nothing here.

**To change it later:** the method name and its one argument would change, and with them the two lines of the
sample screen's own check that drive Tab and an arrow key. Nothing stored anywhere carries it, so the cost is
a rename.

## Q1 (T7, 2026-12-25): How should the three machines be made to draw the screen?
**Decision:** Shall I open this goal's pull request now so the three machines draw the screen on every push?
**Why it matters:** The stored pictures the screen is checked against have to come from each of the three
kinds of machine. Until those machines have drawn it once, there is nothing to store and nothing to check.
**Choices:**
- **Open the pull request now** (recommended): the three machines draw the screen from here on, the pictures
  get stored and proved in the next sessions, and the rest of the goal carries on. You see it early.
- **Start a check by hand when you next look**: nothing changes about how the goal reaches you; everything
  that needs those machines waits until then, and so do the two later pieces of work.
- **Leave the pictures for the very end**: the goal is handed over with the pictures and their proof done in
  one last session, after you start a check.
**Recommendation:** The first. It costs nothing but an early sight of the goal, and without it the work that
is left all waits on the same thing, so the goal stops here until you look.
**Question:** How is a check run started on `goal/m5-sample-screen` so the Windows, Linux and macOS runners
capture the four size cases and print each picture's sha256?
**Context:** `.github/workflows/ci.yml` runs on `push` to `main`, on `pull_request`, nightly on `main` and on
`workflow_dispatch`. A push to a goal branch starts nothing (`ci.yml:6-13`, owner 2026-12-22), and
`gh workflow run` is outside the set of `gh` commands a session may use; `gh pr create` is inside it. The same
need was met in `work/m4-sample-ci/progress.md:525` by the orchestrator starting the runs by hand.
**Options:** opening the pull request early (every push then runs in full, and the goal's own pull request
exists sooner than `finish-goal` would make it); the owner or an orchestrating session starting a run by hand
on this branch, which is what `m4-sample-ci` did; or leaving every reference and the deliberate-red proof to
one session after a run exists, with T8 and T10 reordered in front of them.
**Answer:** Settled by the orchestrating session on 2026-12-25 under the owner's standing word to take the recommendation at a
blocker; the owner may reverse it. No early pull request: a pull request's run has no Mac. The orchestrator starts
the runs by hand instead. Run 51755783928, on 7360e7b9, drew all four cases on Windows and Linux; its Mac was still
queued. The orchestrator also starts the run for the deliberate move, on a throwaway branch a session pushes.
That branch is `try/m5-sample-screen-moved` (pushed 2026-12-25, `fbe78f1c`): it holds the committed references and one
widget moved four pixels, with the layout golden updated so the gate is green and the capture steps run. Its four
comparison steps on each machine must be red. It is never merged.
The Mac was refused a runner on its first attempt and ran at the second, in the same run: it drew all four cases on
Metal and uploaded them. Fetching a runner's uploaded files is still outside a session's set of commands, so the
orchestrator downloads those four the way it downloaded the Windows and Linux ones.
T8 (2026-12-25) added a fifth case, the modded screen, to the same capture, comparison and upload steps, so the
same mechanism covers it: the next run of this branch draws and uploads `screen-<machine>-modded.png` on all three
machines, and its three modded comparison steps are red (`The reference picture ... is not there.`) until those three
pictures are committed with their provenance, exactly as the first run's four were. The deliberate-red proof for the
modded case was measured locally instead, with the real comparator (progress.md, T8).
Run 51786546928, on af7740f4, drew the modded case on all three machines and uploaded it; those three pictures are
now committed with their provenance (2026-12-25), so every one of the fifteen comparison steps has a reference and
the mechanism this question settled has nothing left outstanding.

## A7 (T7, 2026-12-25): Owner review: a captured picture is now of one tick, with the chart's whole history
**Question:** A capture of the screen gave a different picture nearly every time it was taken, because the
world went on ticking while the run drew. What should a capture be a picture of?
**Options:** the tick the line asks for, with the run let through the ticks before it one at a time so the
chart is handed every reading the world published; the tick the line asks for, reached as fast as the machine
can, which repeats exactly but leaves the chart with two points instead of a hundred and twenty; or whatever
the run was showing when its words had settled, which is what it did before and never repeats.
**Chosen:** the first. It is the only one that both gives the same picture on every run and draws the screen
the goal describes, a chart of a published history. The cost is that a capture waits out the world's own tick
interval at each tick, about six seconds of a ten-second capture, and that a capture's cost therefore barely
follows how big the picture is.
**To change it later:** one clock given to the simulation and one loop in the sample's own program
(`samples/SampleScreen.Run/SampleScreenRun.cs`); nothing in the engine and nothing in the pack. Every stored
reference would have to be taken again, because the pictures would change.

## A8 (T8, 2026-12-25): Owner review: a button can name the screen a press on it opens
**Question:** The goal's data-only mod has to add "a button of its own that opens a second screen the mod
declares". A mod carrying no code cannot add a view-model command, and a button's `command` field must name
one (`ScreenLibrary.Load.cs`, the command/view pairing), so before this task nothing in the engine let data
say "pressing this opens that screen". `WidgetTree.Navigate` is focus movement between widgets, not screens.
**Options:**
- *A widget field naming the screen a press opens* (`opens` on `engine:widget`, chosen). The load checks the
  name against the screens every pack of the load declares and reports the pack, file and line when it names
  none; `WidgetTree.ScreenOpenedBy` answers which screen a press on a widget opens, and the host opens it.
  Any widget kind can answer (a mod's own kind included), and the field reaches every pack, not the sample.
- *A command the sample's view model exposes* ("open this screen", taking the screen's ID). No engine change,
  but then screen navigation is each game's own code and a data-only mod of another game cannot reach it -
  a feature a mod cannot reach is unfinished (CLAUDE.md, moddability).
- *A screen-stack or router type in the engine* (push, pop, back). Much more surface for the one thing this
  goal needs, and the goal's screen has no history or back behaviour to design against.
**Chosen:** the widget field. It is the smallest piece that makes the goal's item reachable from data, it is
checked at load like every other name the content database resolves, and it keeps navigation in the engine
where every game and every mod gets it (goal.md: fix a missing engine piece in the engine, never in the
sample). `ScreenOpenedBy` returning null means "this press opens no screen", so nothing else changed.
**To change it later:** the field is public API on `WidgetDef` and `ButtonWidget` plus one method on
`WidgetTree`; dropping it would mean removing those, the load check and its five tests, and the mod's button
would need another way to reach a second screen. A stack or router could be built over the field later
without changing it, since the field says only which screen a press names.

## A9 (T8, 2026-12-25): Owner review: the mod replaces the screen's font with its own file
**Question:** The goal asks the mod to patch "the screen's colours and its font". The colours are style
fields the mod patches through the theme. For the font, the question was whether to make a theme style carry
a font and wire that through the draw path, or to use pack layering: the mod ships a font file at the same
path the base pack's font lives at, so the layered pack lookup resolves the mod's copy.
**Options:**
- *The mod ships its own file at the base pack's font path* (chosen). This is the mechanism the engine
  already has and tests (`FontLibrary.RegisterFromPacks` through `packs.Lookup`, proved in
  `tests/Economicon.UI.Tests/PackFontTests.cs`), and the scene sample's data mod already replaces art this
  way. No engine change; the mod carries data only.
- *A font named by a theme style* (`ThemeArt` holds per-style art already, but nothing in the repo draws
  text from it). That would mean carrying a face per style through layout and the text pipeline - a sizeable
  engine change, with its own budget and allocation work, for a goal item the layering mechanism already
  meets.
**Chosen:** pack layering. The modded capture is drawn with the mod's face, and a test holds the registered
font's file to the mod's pack at the base pack's path, so the replacement is proved rather than assumed.
**To change it later:** nothing is in the way. Styling a font per widget would be a new engine capability on
top of this one; the mod would then name a face instead of shipping a file, and the theme patch would grow a
field. The mod's own `.ttf` and its licence files would be removed.

## A10 (T13, 2026-12-25): A capture can be told to start drawing late, so a fast machine draws as a slow one
**Question:** The hold that keeps a capture's chart whole only matters on a machine whose frames fall behind
the simulation. How should a test make frames fall behind, on a machine that draws fast and without waiting
on luck?
**Options:**
- *An option on the sample's own program* (`--late-first-frame <milliseconds>`, chosen). The run holds before
  its first frame for as long as the line asks, which is what a cold machine's first frame costs it anyway.
  The sample already carries a deliberate-fault option of this kind in the scene's `--crash`, and the test
  then reads the same way a person would check it by hand: take one picture, take another with the frames
  started late, and hold the two together.
- *Load the machine instead* (run the capture while something else keeps the processor busy). Nothing to add
  to the program, but a test that depends on how busy a machine is passes or fails by luck, and the owner's
  PC is never quiet.
- *Drive it from a test harness in the process* (call the run's frame loop directly and starve it). The
  capture's picture comes from a real device and a real program; a loop driven from a test is no longer the
  thing CI runs.
**Chosen:** the option on the program. It costs one option and one small hold, it is reachable from the
command line like everything else an agent needs to see, and it makes the check exact rather than likely. The
hold spins rather than sleeps, because sleeping is banned here (`quality/BannedSymbols.txt`), and it runs
before the run's own wait starts, so lateness asked for on purpose never eats the wait budget.
**To change it later:** one option in `SampleScreenArguments`, one method in `SampleScreenRun` and the slow
test that uses it. Nothing in the engine, no pack and no committed picture depends on it.

## A11 (T12, 2026-12-25): The engine's navigation keys load as a pack beside the sample's own
**Question:** The screen is walked by the keyboard only where something says which key means what. Where do
those keys come from for a sample whose packs, until now, were its own screen and its data mod?
**Options:**
- *The engine's navigation pack, named in the sample's load order* (chosen). `packs/economicon.ui` ships the
  engine's own moves and edits as an ordinary data pack with no code in it, which is exactly how the idle game
  on `main` takes them (`samples/IdleGame.Run/IdleGameRun.cs`, `TheNavigationRootUnder`). It travels beside the
  program through the presentation project, as the data mod's files already do, and sits first in the order,
  under everything, so the sample's own packs and a player's rebinding both land over it.
- *Keys written in the sample's C#*. Nothing to copy or ship, but then no mod and no player could move a key,
  and the engine's own rule is that no file it ships names one of these keys in code.
- *A keys pack of the sample's own*. The sample would then declare moves the engine already declares, and a
  pack of its own saying the same thing twice is content a mod would have to patch in two places.
**Chosen:** the engine's pack. It is the one path a game has, it needed no new content, and the picture it
draws is unchanged: this PC's full HD capture is `0cce79f0...3c09a64d` with the pack loaded, byte for byte the
hash T13 recorded without it, because the pack declares keys and nothing that is drawn.
**To change it later:** one folder in `SampleScreenPacks.RootsFor`, one ID in `LoadOrderFor`, the copy in
`SampleScreen.Presentation.csproj`, and the three expectations of the loaded pack list.

## A12 (T12, 2026-12-25): The window's keys are read into the load's own bindings, not the host's
**Question:** The engine's connection from a window to a screen reads a player's bindings, and a game usually
hands it the host's. The sample reads its content before it builds its host, because a screen name no pack
publishes must be refused before a machine that can make no device reports rendering as what failed. Which
bindings does the connection get?
**Options:**
- *The bindings the load read, built beside the screens* (chosen). One content load reads the keys, the look
  and the screens together, as every other stage of this run does, and the order of the run is unchanged. The
  sample keeps no player settings, so the host's own bindings hold nothing and refuse a rebinding anyway.
- *The host's bindings, with the host built first*. What a game with a settings screen does, and what the idle
  game does. It would move the screen-name check behind the host, so a machine with no graphics device would
  report rendering as what failed and hide a mistake in the command line, which T1 deliberately put first.
**Chosen:** the load's own bindings. It keeps the run's order and its failure messages as they are, and it
costs nothing a run of this sample can reach, because this sample has no settings screen and no player file.
**To change it later:** build the host before `WhatThePacksSay` and pass `host.Bindings` to it, which is two
lines and a reordering; nothing in the engine and no pack changes.

## A13 (T15, 2026-12-25): A run can be pointed at any folder of packs, not only the sample's own
**Question:** A pack beside the program is the only content a run could load, and the tests that had to put a
third-party pack in front of the screen had no way to do it but write files into the sample's own folders.
Should the program take a folder of packs on its command line?
**Options:**
- *A `--content <folder>` option* (chosen). One case in the option reader, and it replaces a parameter only
  tests passed, so a run from the command line and a run from a test now find their packs the same way. It is
  also the only way a pack that is nobody's business but its author's reaches this screen without being
  written into the sample's own folders.
- *Leave it, and have each test copy the whole program beside its packs*. Nothing new on the command line, but
  every such test copies some sixty megabytes of binaries to change one file, and a person who wants to see
  their own pack drawn still has to put it inside the sample's folders.
- *An environment variable*. The same reach with nothing added to the usage line, but content that moves
  without anything on the command line saying so is exactly what makes a run hard to reproduce.
**Chosen:** the option. A sample whose whole point is that a pack can change the screen should be able to be
shown a pack, and the usage line says so where anyone can read it.
**To change it later:** one case in the option reader, one line in the usage text, one property of the
arguments, and the one test that names the option.
