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
