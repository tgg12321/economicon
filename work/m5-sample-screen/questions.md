# Questions for the owner

No question is parked: nothing in this goal is a creative choice, a weakened check or a process file. The two
decisions below were taken at planning and are marked for your review; reverse either and the work follows.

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
