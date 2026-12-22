# Questions for the owner

## Q1 (T1, 2026-12-22): What should the quick check do when the PC is busy with a game?
**Decision:** The quick check calls steps too slow whenever you game. Should it stop judging speed on a busy PC?
**Why it matters:** Nothing can be handed over while that check is red, and it was red on timing alone in every
run tonight even though every step itself passed.
**Choices:**
- **Let the quick check skip speed when the PC is loaded** (recommended): it still runs every step and only
  stops timing them while your game holds the machine.
- **Leave it as it is**: agents re-run the quick check until a quiet moment, which can cost hours of waiting.
- **Give the slowest steps more time**: raises what counts as slow for everything, so a real slowdown hides.
**Recommendation:** Every step passed in thirteen runs; only the clock moved, and only while the game held the
machine. Speed is still judged by the long check and by the build service, which run on quiet machines.

**Task:** Not task-specific: it blocks finishing any session on this PC while the game runs, not the work
itself, so no task carries `blocked_by`.
**Technical:** `scripts/check.ps1` fails the fast tier when a *passing* test took more than
`$FastTestLimitSeconds = 3.0`. Thirteen consecutive fast runs on the planning commit (which changes no code)
were red on that rule alone, with a different set of 1 to 10 tests each time and no assertion failure in any
run; the slow ones move across host, render-mesh, hot-reload, CLI and peer suites. The heaviest processes were
the owner's game and launcher plus Chrome, and two other lanes share this PC. The script already has
`ECON_GATE_NESTED=1`, which keeps every check except the time limit, for gates run inside a gate; the same
switch driven by measured machine load would be the narrowest fix. Three ways out, all of which need the
owner: the gate script is a process file, raising the limit is loosening a budget, and marking the tests
`[Category("Slow")]` is weakening a check to get green on tests that belong to other lanes.

**Answer (owner, 2026-12-22):** Yes, the recommended choice. It is on `main` and merged here: `scripts/check.ps1` skips
the fast-test time limit while the PC is busy (`scripts/machine-load.ps1`). Every test still runs and must pass.

## Q2 (T3, 2026-12-22): May the sample program hold the engine's reader for look settings?
**Decision:** May the small sample program carry the engine's reader for colour and texture settings, as the
engine's own tool already does?
**Why it matters:** Without it, nothing but the engine's own tool can use the colour and texture settings a mod
would change, so the sample cannot show a shape you can recolour from a pack.
**Choices:**
- **Let the sample program carry the reader** (recommended): the sample reads colour and texture settings the
  same way the engine's tool and its picture check already do. One narrow exception, easy to undo.
- **Move the settings into the shared part of the engine**: every game and mod could then use them with no
  exception at all, but it changes a part of the engine another piece of work owns, and costs days.
- **Leave colour and texture settings out of the sample**: the shapes still draw, but one promised result goes
  unmet and the later step where a mod recolours a shape would have nothing to change.
**Recommendation:** Only a program would carry the reader, never a library, which is how the engine's own tool
and picture check already work. It is one line to undo if you later move the settings instead.

**Task:** T3 (`blocked_by: Q2`). Every later task depends on T3, so the goal waits on this answer.
**Question:** How should the sample register the `engine:material` def type, given that the only way to supply
its JSON metadata emits a static field and `PresentationAssembly_HasNoStaticFieldOfItsOwn` forbids static
fields in `samples/SampleScene.Presentation` and `samples/SampleScene.Run`?
**Context:**
- T3 acceptance 1 and the goal's *Done when* item require meshes "drawn with material defs through the merged
  material path", i.e. `PackMaterials` (`src/Economicon.Render/PackMaterials.cs:20`, whose own summary says
  "Register MaterialDef under this ID with the host's generated JSON metadata").
- `DefTypeRegistry.Add<TDef>` takes an `IJsonTypeInfoResolver`. `MaterialDef` has `required` and `init`-only
  properties (`src/Economicon.Render/PublicAPI.Unshipped.txt:309-316`), so a hand-written resolver cannot
  compile: a probe produced `error CS8852` on the `init`-only setter plus `error IL2026` and `error IL3050` on
  `JsonTypeInfo.CreateJsonTypeInfo<T>`/`CreateJsonPropertyInfo` (AOT), all errors in this repo.
- A source-generated `JsonSerializerContext` is therefore the only option, and it emits a static field. A
  probe adding one to `samples/SampleScene.Presentation` built with 0 warnings and failed
  `PresentationAssembly_HasNoStaticFieldOfItsOwn` (Failed: 1, Passed: 6 of 7).
- `MaterialDef` lives in `Economicon.Render`, so tier-L `SampleBasePack` cannot name it, and the headless
  assemblies cannot reference Render. No production assembly registers `engine:material` today: the only
  registration in the repo is the test fixture `tests/Economicon.Cli.Tests/PackMaterialFixture.cs`.
- Precedent: `src/Economicon.Cli/InputFrameModule.cs:29` registers `InputBindingDef` (declared in the
  presentation assembly `Economicon.Platform`) with a context declared in the Cli, and
  `src/Economicon.RenderSmoke/SmokeJsonContext.cs:13` does the same. Neither program is in
  `PresentationProjects` in `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`; T2 added the
  sample's two projects to that list.
- Design principle 4 says presentation "holds their handles in one explicit `App` instance and adds no statics
  of its own" (`docs/design/2026-12-04-engine-design.md:62-66`), so narrowing the rule is a departure from the
  design doc as well as a check change: both are the owner's.
**Options:**
1. (recommended) Hold only `samples/SampleScene.Run` — a composition root, not a library — out of the
   static-field rule, keeping it under every other presentation rule, and declare the generated context there.
   Matches how `econ` and the render smoke program already carry generated metadata. One list change, reverted
   by deleting the exception and the context file. Cost: the rule's wording no longer matches principle 4
   exactly until the doc says "a library adds no statics; a program's composition root may carry generated
   serialization metadata".
2. Move the `MaterialDef` record to a headless assembly (`Economicon.Content`) so `EngineDefs` ships its
   metadata and any module can register the type with no exception. The real fix and the one that makes the
   material path reachable by every game and mod, but it moves public API owned by the renderer lane, which
   this goal lists as out of scope, and needs that lane's agreement.
3. Draw the sample's meshes with `MeshMaterial` values built in code instead of material defs. Nothing to
   decide and no rule touched, but T3 acceptance 1 and the *Done when* item go unmet, and T7's "replace a
   colour" has no def to replace.
**Answer:** Decided by the orchestrator on 2026-12-21, not by the owner: option 1, narrowed. See A1.

## A1 (T3, 2026-12-21): Owner review: The sample program carries the reader for look settings
**Decided by:** the orchestrator, under the owner's rule of 2026-12-15 (big trade-offs are decided and logged).
**Question:** Q2, how the sample registers `engine:material` when its generated JSON metadata has a static field.
**Chosen:** option 1, narrowed. `samples/SampleScene.Run` declares the generated `JsonSerializerContext`, as `econ`
and the render smoke program do. It stays in `PresentationProjects` and under every presentation rule. In
`PresentationAssembly_HasNoStaticFieldOfItsOwn`, for that program alone, the static fields a source-generated
`JsonSerializerContext` declares are allowed; any other static field there still fails, and a test proves it does.
Libraries, `samples/SampleScene.Presentation` included, get no exception.
**Why:** on `main` no program is held to this rule; this branch's T2 added the sample's program to it, so no
existing check is loosened. The generated field is immutable serialization metadata, not the SDL handles or
mutable state principle 4 is about. Option 2 changes public API outside this goal; option 3 leaves a *Done when* item unmet.
**Departure to review:** principle 4 says presentation "adds no statics of its own". The doc is left unchanged.
**Cost to change later:** small: delete the context and the exception once the material def's metadata ships
with the engine. List that gap (no engine-supplied registration of `engine:material`) as a follow-up in the summary.

## A2 (T3, 2026-12-21): The scene's look ships as a small pack of its own beside the sample's
**Question:** Which pack carries the material def the ground is drawn with?
**Options:**
1. (chosen) A pack of its own, `samples/SampleScenePack`, whose folder is itself the pack root: the manifest
   at its top and a defs folder beside it, with no inner pack folder and no project file. Only
   `samples/SampleScene.Presentation` copies it next to the binaries.
2. The sample's own base pack. Tried first and it turns the gate red: `tests/Economicon.Content.Tests` builds
   its own def type registries and cannot reference the renderer, so `engine:material` is unknown there. One
   change, about 20 failures, all `unknown-def-type`.
3. A pack folder inside the sample's own presentation project. Loads in tests, but `src/Economicon.Cli`
   copies every such pack folder under the samples folder into its own output and
   `src/Economicon.Cli/PackRulesTrail.cs:95-135` loads each of them with the simulation modules alone, which
   cannot register the def type, and throws on a load that is not ok.
**Chosen:** option 1. The shape matches none of the copy rules that take a pack folder inside a sample
project, is not found by the command line's pack trail, and adds no scenarios folder, so the two sample-pack
quality tests that take the single pack of files alone (`SampleValidationTests`, `SamplePackNamesTests`) and
the one that takes the single scenarios folder (`PackAndModScenarioTests`) each skip it for their own stated
reason. Pack id `sample.scene`, depending on `sample`; def id `sample.scene:tile`.
**To change it later:** small: move two files and one copy rule. Whoever makes the engine ship the material
def's reader (the follow-up in A1) can fold the def back into the base pack.
**Follow-up for T7:** a data mod patching `engine:material` cannot sit in a pack folder inside a sample
project either, for the same reason as option 3. It needs the same shape as this pack.

## A3 (T3, 2026-12-21): The view asks for its geometry and its pictures on its first frame
**Question:** Where does the drawing side get a renderer to create its mesh and prepare its materials with?
**Options:**
1. (chosen) On the view's first frame, inside the draw call, as `src/Economicon.RenderSmoke/InputMarker.cs`
   already does for its own renderer resources. Neither call waits: creating a mesh reserves room, preparing
   materials only asks for the pictures the defs name, and copying the geometry and sending it to the GPU is
   the renderer's own background work.
2. Hand the view a renderer when it is opened. `src/Economicon.Host/PublicAPI.Unshipped.txt` exposes no
   renderer on the host and no hook between frames, so this means new public API on the host.
**Chosen:** option 1, so the caller hands the view its look loaded but unprepared and nothing new is added to
the host's API. The frames before the geometry arrives draw the figures alone, which a test covers.
**To change it later:** small: the two calls move to wherever the renderer is handed over.

## A4 (T5, 2026-12-22): A capture leaves its report beside the picture, under the picture's name
**Question:** Where does a capture's machine-readable report go, now that it carries the picture's path?
**Options:**
1. (chosen) Beside the picture, under the same name with a `.json` ending, and still printed to stdout. A
   reviewer who is handed the two files has everything the run knew; a program that starts the run reads
   stdout as before. No new option on the command line.
2. A `--report <file>` option. More control, but every caller (the content test, the goal's own checks, a
   future gate) has to pass it, and a run started by hand leaves nothing beside its picture.
3. Stdout only, as before. Smallest, but the picture is then the only artefact a reviewer has, and nothing
   says which seed, tick or backend drew it.
**Chosen:** option 1. The goal asks the capture output to carry the picture's path, its dimensions, the seed,
the ticks, the variant and the backend; keeping the report with the picture is what makes that readable later
without re-running the program. Writing both happens after the last frame, never on the frame path.
**To change it later:** small: one line in the run writes the file, and an option would be added to name it.

## A5 (T6, 2026-12-22): The press marker is drawn from the frame's own input, the colour from the sim
**Question:** When a bound key is pressed, what draws the answer the picture shows?
**Options:**
1. (chosen) Two answers, each in its own place. The marker is drawn by the view from the action state of the
   frame being drawn, so it appears in the first frame begun after the event is pumped and costs no tick; the
   colour change is a command the press submits, which the sim applies at the tick it schedules and the view
   sees only in the publication that carries it. This is the split the design asks for (presentation answers
   the player at once, the simulation stays in lockstep), and it is what lets the task prove both halves
   separately: a marker in the next picture, and a colour that is absent before the returned tick.
2. One answer through the sim. Every visible reaction waits for the tick the command lands in, so a press on a
   paused or slow run shows nothing until it resumes. Simpler to reason about, far worse to play, and it
   would leave the frame-to-picture latency this task measures unmeasurable.
3. One answer in presentation. The colour would never reach the sim, so nothing in a multiplayer run would
   agree about it.
**Chosen:** option 1. The view reads `frame.Bindings.Action(...)` for the marker and maps the recolour action
to the scene module's command for the colour; which key and which button do either is the look pack's
binding defs, so a mod moves both without touching code.
**To change it later:** small for the marker (it is one read inside the view's frame), larger for the colour:
a command mapping removed is a command the sim no longer sees.

## A6 (T7, 2026-12-22): The sample's mod ships as two packs, one of files and one of defs
**Question:** Where do the data mod's four replacements live, given that one of its packs is already loaded
by checks that register simulation def types alone?
**Options:**
1. (chosen) Two packs. The existing data-only pack (`samples/SampleDataMod/pack`) gains the file
   replacements - the figure picture at the base picture's path and the heavier font at the look pack's font
   path, with its licence notice - and a new pack beside the look pack (`samples/SampleSceneModPack`, id
   `sample.scene.mod`) carries the two def patches: the ground material's colour and the recolour action's
   key. The modded run loads both after the base packs.
2. One pack, the existing one, carrying the def patches too. Fewer folders, but `PackRulesTrail` and the
   scenario `samples/SampleDataMod/scenarios/pack-and-mod.json` open that pack with simulation def
   registries alone, where a material or a binding def is an unknown def type and the load fails outright.
   Every one of those callers would have to register presentation def types it has no use for.
3. One new pack carrying everything, leaving the old one as it was. Nothing would then show that file
   replacement and def patching reach the same run from different packs, and the pack the engine's own
   checks already exercise would stop being the mod the sample ships.
**Chosen:** option 1. It keeps a pack's def types inside the registries its loaders have, and it is closer to
how a player's mod folder looks: one mod may replace files, another may patch defs, and the run layers both.
**To change it later:** small: the def file moves into whichever pack the callers can load, once they
register the def types it holds.

## A7 (T7, 2026-12-22): A pressed capture runs the simulation on to the tick the key's command was scheduled for
**Question:** How does a capture show a bound key's effect in the simulation, when the command the press
submits runs some ticks later and the capture clock stops at the tick that was asked for?
**Options:**
1. (chosen) The run presses the key, reads the tick the session scheduled the command for, raises the capture
   clock's target to that tick, draws until the scene has published it, and then presses once more for the
   picture it keeps. The report's `publicationTick` says which tick the picture shows, so what the key did is
   readable beside it.
2. Draw a fixed number of extra frames after the press. Shorter, but nothing says the command had run when
   the picture was taken: at a different speed or on a busier PC the picture would be of an earlier tick and
   the proof would be silent about it.
3. Leave the picture at the tick asked for and prove the effect from the report alone. The capture would then
   show the marker a frame draws and never the simulation's own answer, which is half of what the goal asks a
   picture to show.
**Chosen:** option 1. It makes the picture a picture of a known tick, which is also what lets the test
compare it against a quiet capture of that same tick: the figures walk every tick, so two pictures of
different ticks differ everywhere and prove nothing.
**To change it later:** small: the run-on lives in the capture path of the sample program alone.

## A8 (T8, 2026-12-22): The headless scene scenarios load the content the simulation reads, not the look packs
**Question:** The rendered sample loads four packs in its modded variant (the base content, the scene's look,
the data mod, the look mod). Which of those should the headless scenarios the multi-peer job plays load, so
that they are the same world as the rendered sample and still load no graphics library?
**Options:**
1. (chosen) The packs the simulation itself reads: `samples/SampleBasePack/pack` for the base variant and
   that plus `samples/SampleDataMod/pack` for the modded one, with the same module (`sample:scene`), the same
   seed (1) and the same recolour command the window's key submits. The look packs are left out.
2. Load all four packs and teach the engine's catalog the def types the look packs hold
   (`engine:material`, `engine:input-binding`). Those types live in Render and Platform, so the headless
   binary would then have to register render modules: it contradicts A2 and the goal's "loads no graphics
   library", and `econ` would refuse every one of those packs today with `unknown-def-type`.
3. Ship a third, trimmed copy of the scene's content for headless use. A second content source for one world,
   which would drift from the one the window draws and prove nothing about it.
**Chosen:** option 1. The look packs hold only material colours, a font face, a figure picture and a key
binding - nothing a tick reads - so a peered run that loaded them would compare the same checkpoints it
compares now, and `samples/SampleScenePack` is deliberately shaped so the CLI's pack trail never finds it
(A2). Evidence that the two variants are different worlds all the same: the data mod changes the simulation,
and the replay of the base variant ends at hash `378bf52b3989c7b7` where the modded one ends at
`8d5913a715b2fe17`.
**To change it later:** small, and only worth doing when a def type of the look belongs to the simulation: the
scenarios' `packs` lists are two lines of JSON.
