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
