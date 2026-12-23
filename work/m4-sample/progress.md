# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

The quick check no longer judges test times while the PC is busy (Q1, answered; merged from main). Lanes beside this
one: `m4-control-screenshots` (control server, screenshots) and the `m5` interface goals (`src/Economicon.UI`).
Only append to shared lists.

## Orchestrator note (2026-12-21): lanes running beside this one
`m4-game-host` is on `main` and in this branch. Three lanes run at once: `m5-table-spike`, `m4-sample` and
`m4-d3d12-frame-budget`. To keep merges clean:
- Put a new bench scenario in its own `src/Economicon.Cli/EngineSuite.<Scenario>.cs` (or
  `PresentationSuite.<Scenario>.cs`) partial.
- Only append lines to shared lists: the suites' scenario lists, public API files, `baselines.jsonl`,
  `.github/macos-gate.slnf`.
- One lane records baselines at a time. The other lanes share this PC's GPU and cores, so repeat a timing miss
  when they are quieter before believing it, and note what was running.
- `m4-d3d12-frame-budget` owns changes to frame pacing, fences and submission in `Economicon.Platform` and
  `Economicon.Render`. `m4-sample` uses the host as it is and logs a problem there instead of fixing it.

## 2026-12-22 UTC - Planned 8 tasks
Base commit `c0e9ffe` on `goal/m4-sample`. Every dependency the goal names is already merged and present in
this branch, so no task starts blocked: host views, leases, injected input and `HostFrameReport`
(`src/Economicon.Host/`), frame pacing (`FrameReport.SubmittedFrame`/`CompletedFrame`, used by
`src/Economicon.Cli/HostLoad.cs`), render core, pack art (`PackArt.cs`), meshes and materials (`Mesh*.cs`,
`PackMaterials.cs`), text (`src/Economicon.UI/`), publication (`Publication<T>`, `PublicationHandover<T>`) and
platform input (`InjectedInput.cs`, `ActionCommands.cs`, `InputBindingDef`).

Eight tasks, one per *Done when* item except that the reports-and-gates item is proved where its evidence is
produced: the capture report in T5, the input-response fields in T6 and the full gate plus multi-peer output
in T8. The risky parts come early: the sim-boundary separation that the architecture tests enforce is T1-T2,
and the two unknowns the goal names (how readiness is established and which publication a capture draws, and
whether a marker can be proved in the next picture at every speed) are T5 and T6, each proving its own answer
inside the task that needs it. T5's first acceptance criterion is the decision record for the readiness and
capture-selection mechanism.

Files outside `src/` that tasks are expected to change, each with a one-line reason when it happens:
`Economicon.slnx` and `.github/macos-gate.slnf` (new sample projects; append only, per the orchestrator note),
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` (the new presentation assembly and sample sim
module join its lists), per-project `PublicAPI.Unshipped.txt` for the new projects, and content-copy items in
the new `.csproj` files. No process file is planned. The sample's headless scenarios go in the root
`scenarios/` folder, which `.github/peered-scenarios.ps1` walks itself, so the multi-peer job needs no
workflow change.

### Decision: project names and layout are the agent's
Routine, recorded here rather than parked. The sample follows the existing precedents instead of inventing a
shape: a tier L sim pack beside `samples/SampleBasePack`, a presentation assembly modelled on
`testmods/TestMod.Presentation` (no `EconomiconSimTier`, its own public API files) and a small executable that
composes them the way `src/Economicon.Cli/HostLoad.cs` composes the host today. Exact project names are fixed
in T2 and recorded there.

### Follow-up noted at planning time
No `.png` is committed anywhere in the repo today; sprite scenes generate their art at runtime
(`src/Economicon.Cli/GeneratedArt.cs`), while `.ttf` fonts are committed. The goal needs pack art to ship as
content, so whether the sample's art bytes are committed PNGs or generated into the pack at build time is
decided in T3 and recorded there.

### Gate at planning time: every test passes, the fast-tier time limit does not hold under game load
Planning changed no code, only this goal's folder. The fast gate was run seven times in a row after the
commit: build and guard scan green every time, no test ever failed an assertion, but each run reported a
different handful of passing tests over the 3 s fast-tier limit (10, then 4, 1, 2, 6, 6, 6 of them; never the
same set twice). The slow ones move around the whole suite - host, render mesh, hot-reload, CLI, peers - which
is load, not a regression. `Get-Process` showed the owner's game and launcher plus Chrome as the heaviest
processes, and two other lanes share this PC. The limit is a gate setting and the tests belong to other lanes,
so neither is touched here: no test was marked `[Category("Slow")]`, no limit was raised and
`ECON_GATE_NESTED` was not set. Recorded for the owner; T1 starts from the same code.

## 2026-12-22 - T1: a synthetic sample entity world publishes what a view draws

A new module `sample:scene` lives beside `sample:base` in `samples/SampleBasePack`, with the entity side in
`SampleScene.cs`, the registration in `SampleSceneModule.cs` and the one command payload in `SceneRecolour.cs`.
It is a separate module, not an addition to `SampleModule`: a host that does not register it builds the world
it built before, so the pack's defs, IDs, rules, scenarios, fingerprints and content tests are untouched.
`econ`'s own catalog is deliberately not changed - `ModuleCatalog.OfTheEngine.IdsWithVersions` feeds the
content fingerprint (`src/Economicon.Cli/ContentFingerprintLoad.cs:96`), so adding the scene there would move
the number T1 has to keep. The sample's own executable registers it from T2 on.

**What the scene holds.** 8 figures (`SampleSceneModule.DefaultFigures`), spawned once on tick 0 by a
`PreUpdate` system and never removed, so the published row count is fixed. 4 colours
(`DefaultTints`). Both are constructor parameters, not constants in the mechanism, so a pack can set them
later without a rewrite.

**Fixed-point fields.** `sample:scene-east` and `sample:scene-north` are `Fixed64` (Q32.32); `sample:scene-kind`
and `sample:scene-tint` are `long`. No float exists anywhere in the pack: the only conversion is in the
reader's writer, on the publication boundary. A place is a pure function of `(tick, kind)`:
`east = ((kind % 8) + (tick % 64) / 8 whole units) % 8 whole units`, north the same over a span of 4 - one lap
of 64 ticks, a step of 1/8 unit east and 1/16 north. The tick is reduced modulo the lap before the multiply,
so the product cannot overflow however long a world runs. Only the tint is accumulated state, which is what
the command changes.

**Publication row layout.** `sample:scene`, `PreviousValues = true`, four columns in declaration order:
0 east (`Fixed64`), 1 north (`Fixed64`), 2 kind (`long`), 3 tint (`long`), plus the entity identity every
publication carries. The reader's row is `PublishedSceneFigure` (entity, float east, float north, long kind,
long tint) and `PublishedSceneWriter` fills it; both live in `tests/Economicon.Session.Tests` until T2 gives
them a presentation assembly of their own.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 71.2s` (build 31.9s, fast tests 36.6s,
guard scan 2.7s); no "Notes for review" line. Five tests in
`tests/Economicon.Session.Tests/SampleScenePublicationTests.cs`, all green in 201 ms:
`SampleScene_PublishedOnTheFirstTick_HoldsEveryFigureItWasBuiltWith` (acceptance 2: the first publication
holds all 8 figures at their starting values),
`SampleScene_AdvancedThroughItsSession_PublishesEveryFigureWithItsPreviousValues` (acceptance 2: entity IDs,
values, tick and previous tick, with the previous-tick values checked against the tick before),
`SampleScene_RecolouredByACommand_ChangesEveryTintFromTheTickItTargets` (the tick-scheduled command takes
effect on the tick it targets and not before),
`SampleScene_WithAndWithoutASubscriber_HasTheSameHashTrail` and
`SampleScene_AtOneAndAtEightWorkers_HasTheSameHashTrail` (acceptance 3). Acceptance 1's "no presentation
assembly" is already pinned by `PresentationArchitectureTests`: it sweeps every project under `samples/`
carrying an `EconomiconSimTier` stamp, so the scene is held to that rule without a new test.

**Looked at it, not only the tests.** A throwaway fixture in the test project ran the scene through its
session with a recolour of 3 scheduled, printed every published row as a JSON line and was then deleted. Ticks
1 to 4 each showed 8 rows: entities `0#1` to `7#1`, kinds 0-7, tints shifted by 3 from the targeted tick on
(`3,0,1,2,3,0,1,2`), east advancing 0.125 a tick and north 0.0625, and each row's previous values exactly the
tick before's. `World.CopyCountOf("sample:scene")` read 5 copies for the 5 ticks run, and the hash trail held
25 entries. That is what a view will draw.

### Decision: a place is a function of the tick, not a running sum (T1, 2026-12-22)
Routine, so one line rather than a research record. Chose a pure function of `(tick, kind)` over accumulating
a step each tick: it needs no wrap bookkeeping in the system, a view or a test that joins a run late sees the
same picture as one that watched from the start, and the test can restate the formula in its own numbers
instead of replaying the loop. Cheap to change later - it is four lines in one private method.

### Decision: the scene's tests live with the session, not with the sim (T1, 2026-12-22)
Acceptance 2 asks for the sample advanced "through its session", and `tests/Economicon.Session.Tests` already
owns the loopback network, the session builder and the hash-trail reader (`Plays.cs`).
`tests/Economicon.Sim.Tests` references the sample pack but not `Economicon.Session`, so putting the tests
there would mean duplicating that machinery. Chose one project reference over a second copy of `Plays`.

**Two wiring changes, each needed by that choice.** `tests/Economicon.Session.Tests` now references
`samples/SampleBasePack` (the module under test), and `WorldHost` takes a `threads` parameter defaulting to 1
so the 1-vs-8 worker sweep can build a world with 8 (every existing `new WorldHost()` call is unchanged).
Neither weakens a check; both are test-project wiring.

**The worker sweep is a guard, not a stress.** Publication copying is single-threaded today and the scene's
two systems run whole, so worker count can only reach this world through `context.Parallel`, which the scene
does not call. The test is there so that stops being true loudly rather than quietly.

### Follow-up: the scene is not in the engine CLI's catalog
`econ` cannot build a world of `sample:scene` yet, for the fingerprint reason above. The sample's own
executable is the entry point from T2 on, and T5 gives it the JSON report. If the scene should also be
reachable from `econ`, that is a separate change with a fingerprint move the owner sees.

### Gate note: the fast-tier time limit comes and goes with the PC's load
Six fast runs this session over the same code: `GREEN in 71.2s` (the run that gated the code commit),
`RED in 132.6s`, `GREEN in 50.5s`, then `RED in 142.4s`, `RED in 107.9s`, `RED in 81.0s` and `GREEN in 65.8s`.
Every red failed on the 3 s time rule alone, never on an assertion, and never on a test this task added: the
over-limit tests were other lanes' passing render, pump and host tests, a different set each run
(`PumpAndDrawDuringWaitAndTick` 6.6s, `ShutdownWhilePaused("close")` 3.6s, `SpeedControlsAtSlowTickBoundary`
3.4s, `FramesAlongsidePool(4)` 5.4s, `MappedOrder(0,False)` 5.6s and others). Build and guard scan were green
in all of them. Nothing was changed in response: no test marked `[Category("Slow")]`, no limit raised, no
setting touched. `Get-Process` during the red stretch showed the owner playing Elden Ring with a browser and
two more games' launchers up, which is the condition exactly: the planning entry recorded 7 of 7 runs red the
same way. Q1 is still open and still blocks no task.

## 2026-12-22 - T2: the sample draws its published figures as pack-backed sprites

The scene a player sees now exists: `samples/SampleScene.Presentation` (the reader's side a game writes) and
`samples/SampleScene.Run` (the small program that composes it), both in `Economicon.slnx` and in the macOS
gate's solution filter, neither carrying an `EconomiconSimTier`. `PublishedSceneFigure` and
`PublishedSceneWriter` moved there from `tests/Economicon.Session.Tests`, which is the handover T1's entry
left open. `SceneView` registers as a host view, caches the one `ArtTexture` it needs on its first frame, and
draws one sprite per published row at the position that row published, tinted by the colour it published.
It reads `ViewLease<PublishedSceneFigure>` only; it never touches a store.

**Evidence.** Fast check `GREEN in 51.3s` (build 9.8s, tests 38.5s, guard scan 3.0s). New tests:
`SampleSceneView_DrawsOneTintedSpritePerPublishedFigure_AndFollowsTheValuesItPublishes`
(`tests/Economicon.Host.Tests`, offscreen pixel readback: the corner pixel is the published tint's colour;
after publishing a new position and tint the corner is background again and the figure's colour stands a
whole unit away, and the view's shown tick moved 0 to 1),
`SamplePackBesideTheProgram_HoldsTheFileThePackNames` (five cases: manifest, figure picture, font, font
licence, font notice) and `SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndDrawsEveryFigure`
(`tests/Economicon.Quality.Tests`, `[Category("Slow")]`: the built program run from a temp folder outside the
checkout, asserting the content root it found, the one pack, 8 sprites drawn, 0 skipped).
`PresentationArchitectureTests` now lists both sample projects, so they are held to the tier stamp, static
field and unreachability rules the engine holds itself to; the 53 architecture and content tests pass.

**What was looked at, not only tested.** The program was run by hand from the checkout and from
`C:/Users/Trenton`, both printing the same line and exiting 0:
`{"contentRoot":"...\\samples\\SampleBasePack\\pack","packs":["sample"],"width":256,"height":128,"frames":4,"spritesDrawn":8,"spritesSkipped":0,"publicationTick":0}`.
Timed from a temp folder: 0.9 s. The macOS entry point was run the way CI runs it
(`dotnet run --project tests/Economicon.Host.Tests -c Release`): exit 0, no exception in its output.

**Routine choices, each one line.**
- Project names `SampleScene.Presentation` and `SampleScene.Run` over plain `SampleScene`: the dotted
  convention `testmods/TestMod.Presentation` already uses, and plain `SampleScene` would shadow the internal
  `SampleBasePack.SampleScene`.
- T1's publication tests stay in `tests/Economicon.Session.Tests` and reference the new presentation assembly,
  rather than moving to a project of their own: moving them would have to share `Plays.cs` (~300 lines, tied
  to Content, Net, Persistence and two modules) for no gain.
- The pixel test lives in `tests/Economicon.Host.Tests` over a new GPU project: it is the GPU project all
  three OS jobs already run, macOS through its hand-written `Main`, which the test was added to.
- The sample's report JSON is written by hand with `Utf8JsonWriter` (the `HostFrameReport.ToJson()` shape)
  rather than a source-generated context: a generated context adds static fields, which the presentation rule
  forbids these assemblies.
- The font ships linked from `src/Economicon.Cli/fonts/syncopate` rather than committed a second time, as
  `tests/Economicon.UI.Tests` already does. Consequence: the pack folder in the checkout has no font; only the
  copy beside a built program is complete. T2 ships it; T3 draws with it.
- `SceneView.Open` has a second overload taking `subscribe`/`unsubscribe` delegates so the pixel test can
  publish exact ticks itself; the program uses the `World` overload. Two overloads, two real callers.

**Reasons for the notes for review.**
- `.github/macos-gate.slnf`: the two new projects must be in the macOS gate's filter, which is what acceptance
  1 asks for; two inserted lines, nothing reordered.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: `GameHost` had no way to take a pack art source, so a view
  could not draw a picture from a pack. The constructor gained `ArtSource? art = null` as its last parameter,
  so every existing caller is unchanged; the declared API line follows it.
- `samples/SampleScene.Presentation/PublicAPI.*.txt` and `samples/SampleScene.Run/PublicAPI.*.txt`: new
  projects declaring their surface, as acceptance 1 asks. The program's is empty (its three types are
  `internal`), the presentation assembly's lists the view, the row type and the writer.

**Gate note, again: the fast-tier limit comes and goes with the PC's load.** The first run of the fast check
after this work was `RED in 62.9s` on the 3 s time rule alone: `ModPosts_ChangeShapeAndUseBothPackMaterials`
(another lane's passing render test, not one this task touched) took 4.9 s. The next run of the same code was
`GREEN in 51.3s`. Nothing was changed in response: no test marked slow, no limit raised. Q1 covers this and
still blocks no task.

**Follow-up.** The sample pack now carries a font and its notices but nothing draws text yet; T3 is where the
font is read. Nothing else was found.

## 2026-12-22 — T3 parked on Q2 (no code written)

**What happened.** T3 asks for three drawing paths in one frame: pack-backed sprites (T2 ships these),
generated instanced meshes drawn *with material defs through the merged material path*, and text from a
pack-registered font. The mesh and text halves are buildable today. The material-def half cannot be built from
any assembly this goal owns, so the task is parked on Q2 and no code was written.

**The evidence, gathered by two probes on a clean tree (both files deleted afterwards).**
- `PackMaterials` is reached by registering `MaterialDef` under `engine:material`, and
  `DefTypeRegistry.Add<TDef>` takes an `IJsonTypeInfoResolver`.
- Probe 1, a hand-written resolver in `samples/SampleScene.Presentation` using
  `JsonTypeInfo.CreateJsonTypeInfo<MaterialDef>` and `CreateJsonPropertyInfo`: build **failed with 5 errors** —
  `error CS8852` (the `init`-only `MaterialDef.Shader` cannot be assigned from a resolver's setter) plus
  `error IL2026` and `error IL3050` ("Use System.Text.Json source generation for native AOT applications").
  Warnings are errors here, so this route does not exist.
- Probe 2, a source-generated `[JsonSerializable(typeof(MaterialDef))]` context in the same project: build
  **succeeded, 0 warnings**, and `dotnet test tests/Economicon.Quality.Tests --filter
  "FullyQualifiedName~PresentationAssembly_HasNoStaticFieldOfItsOwn"` was **Failed: 1, Passed: 6, Total: 7** —
  the generated context's static field is exactly what the rule forbids.
- Nowhere else to put it: `MaterialDef` lives in `Economicon.Render`, so tier-L `SampleBasePack` cannot name
  it (the presentation-reference rule), the headless assemblies cannot reference Render, and T2 added both
  `samples/SampleScene.Presentation` and `samples/SampleScene.Run` to `PresentationProjects` in
  `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`.
- A grep of every production `JsonSerializerContext` (Cli ×4, Content, RenderSmoke, SampleBasePack, TestMod)
  found none in a presentation assembly, and no production registration of `engine:material` at all: the only
  one in the repo is `tests/Economicon.Cli.Tests/PackMaterialFixture.cs`. The engine's own precedent for a
  presentation-declared def type is `src/Economicon.Cli/InputFrameModule.cs:29`, where the *composing program*
  declares the context — which works only because `econ` is not in `PresentationProjects`.

**Why this is the owner's and not mine.** Every route changes something on the *Stop for the owner* list:
excluding the sample's program from the rule is a check change and departs from design principle 4
("Presentation … adds no statics of its own", `docs/design/2026-12-04-engine-design.md:62-66`); moving
`MaterialDef` into a headless assembly moves public API the renderer lane owns and this goal puts out of
scope; dropping material defs leaves a *Done when* item unmet. Q2 carries all three with the recommendation
(exclude only the program, as `econ` and the render smoke program already are).

**Goal health.** T4 to T8 all depend on T3, so nothing is workable until Q2 is answered: `stuck`. The mesh and
text halves of T3 need no decision and are ready for the next session — font `sample:syncopate` already ships
in the pack from T2, the mesh worked example is
`tests/Economicon.Cli.Rendering.Tests/PackMaterialTests.cs:108-177`, and the pack-font one is
`tests/Economicon.UI.Rendering.Tests/PackFontDrawingTests.cs:216-290`. `SampleScene.Presentation` will need a
project reference to `Economicon.UI`, which it does not have yet.

**Gate.** Fast check before the probes: GREEN in 55.5 s (build 10.4 s, fast tests 41.9 s, guard scan 3.2 s),
with only T2's notes for review, all already reasoned above. The tree is byte-for-byte unchanged by the
probes; this session adds no code and no new notes for review.

**Follow-up.** The merged material path has no production user: no game or mod can register `engine:material`
today, only the engine's own tool and a test fixture. By the moddability ethos that is an engine-level gap
whichever way Q2 is answered, and option 2 in Q2 is the shape of its fix.

**Gate, as run in this session.** First fast run `RED in 126.7s` on the 3 s rule alone, under heavy load (build
45.3 s against 9.3 s on a quiet machine): `Between_TwoShortRunsThatPartWays_...` 3.8 s and `MappedOrder(10,False)`
7.9 s, both passing tests of other lanes. Nothing was changed in response. The next run of the same tree:
`GREEN in 54.8s` (build 9.3 s, fast tests 42.1 s, guard scan 3.4 s). Q1 again, and still blocking no task.

## 2026-12-21 — T3 (part 1 of 4): the ground, drawn from a material def

The scene now draws a ground quad under every figure as one instanced mesh batch, with its colour read from
a committed def rather than written in code.

**What changed**
- `samples/SampleScenePack` is a new pack whose folder is itself the pack root: `pack.json` (id `sample.scene`,
  depending on `sample`) and `defs/materials.json` with one `engine:material` def, `sample.scene:tile`, on the
  `engine:mesh` shader. Why that shape and not the base pack or an inner pack folder: questions.md A2.
- `SceneView` takes a `PackMaterials` and, on its first frame, creates a 4-corner mesh, starts the upload of a
  unit quad and prepares the materials (questions.md A3). Later frames observe the finished upload once and
  from then on issue one `DrawMesh` per figure, all before the sprite calls, so the renderer batches them into
  a single draw call.
- `SampleScene.Run` loads both packs and builds the look itself; its reader for the material def is the
  generated JSON context declared in the program (A1), with the quality rule exempting exactly that program's
  reader and a test proving any other static there still fails.

**Fixture (acceptance 5):** a unit quad — positions (0,0,0), (1,0,0), (1,1,0), (0,1,0), indices 0,1,2,0,2,3 —
built inline on the first frame, scaled and translated per figure by the instance transform. No mesh file
format, no third geometry source. Chosen because the acceptance asks for plain fixtures and the screen test
only needs a filled cell whose pixels can be read back; a patterned tile would need a texture, which
`PackMaterials.Validate` forbids on `engine:mesh`. The arrays are allocated inside the first-frame branch, not
as `static readonly` fields, because presentation assemblies may hold no static of their own.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1` → GREEN in 54.6s (build 15.6s, fast tests 35.4s, guard scan 3.6s).
- `SampleSceneView_DrawsTheGroundUnderEveryFigureInOneBatch_AndFollowsTheValuesItPublishes`: with two figures,
  `MeshInstancesSkipped` 0, `MeshInstancesDrawn` 2, `MeshDrawCalls` 1; the pixel under the first figure is
  exactly the def's colour (40, 90, 200, 255) and the figure's own colour sits above it; both move east when
  the figure does. That is the test that fails if the colour stops coming from the def, if the ground stops
  batching, or if the quad is placed in the wrong cell.
- `StaticFieldsOfAGeneratedJsonReader_OfAnAssemblyThatAlsoHoldsStaticsOfItsOwn_AreTheReadersAlone`: the
  exemption returns the reader's statics only, and an ordinary static in the same assembly is still seen.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~StaticField"` → 8/8;
  `--filter "FullyQualifiedName~CommittedPackTests"` → 4/4;
  `dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~SampleSceneView"` → 2/2.

**A test expectation changed, with its reason:** `CommittedPackTests.TheOrderWithTheSamplesDataMods()` assumed
every sample pack of files alone sits straight after `sample` and so is loaded `FollowsDependency sample`. With
a second such pack that is no longer true: `src/Economicon.Content/PackOrder.cs:284-299` reads the reason off
the pack loaded just before, so only the first gets `FollowsDependency` and each later one gets `IdTieBreak -`.
The helper now expects that. Nothing was loosened: the assertion is still the exact ordered list with exact
reasons, and it fails if either pack moves or its reason changes.

**An earlier run of the gate was red for load, not for this change.** With the PC heavily loaded, eleven fast
tests unrelated to this work went over the 3 s limit (worst: `MappedOrder(20,True)` 14.9 s,
`OrderSurvivesHeldTickAndReturnsSessionTarget` 8.8 s, `MappedOrder(10,False)` 8.0 s). The same suite is green
in 35.4 s on the quiet machine. This is the subject of the already-open Q1 and needed no change here.

**Notes for review added by this part:** `samples/SampleScene.Presentation/PublicAPI.{Shipped,Unshipped}.txt` —
the view's constructor now takes the loaded look and it publishes the material id it draws the ground with, so
a test and a mod can name the same def. (The other four notes are T2's and already have reasons above.)

**Decisions logged as assumptions:** A2 (where the look pack lives) and A3 (the view asks for its geometry and
pictures on its first frame).

**Follow-ups noticed**
- A data mod patching `engine:material` cannot sit in a pack folder inside a sample project either (same reason
  as A2's option 3); T7 needs the same pack shape. Noted in A2.
- The sample program's report does not yet mention the ground. T4 owns the report, and no test drives the
  program until then, so it was left alone.

**Still to do in T3:** the pack-font text in the same frame (commit 2), the allocation and pending-resource
tests (commit 3), and the program and command-line wiring (commit 4).

## 2026-12-21 — T3 (part 2 of 4): the tick's digits in a pack font, in the frame the scene draws

The view now draws text in the same frame as the sprites and the ground: the tick it is showing, in the font
the base pack ships (`sample:syncopate`), in the UI pass over the scene. Rasterizing happens off the frame
thread, as design section 4.2 requires.

**What changed**
- `SceneLook` (new, presentation): the loaded material defs, the glyph supply, the font number and the font
  face, all read before a frame and handed to the view. The view's constructor takes one of these instead of
  the bare materials, so what the packs give the scene arrives in one piece.
- `SceneView` lays the tick out into a reused `LaidOutGlyph[20]` buffer only when the tick changes, builds its
  `TextDrawer` on the first frame (A3's reason: the host hands a renderer over nowhere else), points the UI
  pass at the same camera and draws. It also exposes `SendGlyphsToTheGpu()` and `TextReport` so a caller can
  do the glyph work between frames and see what reached the picture.
- `SceneLoadingThread` (new, in the sample program): one background thread that does a pass of glyph work when
  woken. Modelled on the repo's own `src/Economicon.Cli/TextWorkThread.cs`, with a `ManualResetEventSlim`
  rather than a poll because `Thread.Sleep` is a banned symbol. `Once` runs the one-off font read before the
  first frame, which `FontLibrary.Load` refuses to do on the frame thread.
- The sample program reads the font from the packs, builds the atlas and glyph supply, wakes the loading
  thread after each frame, and waits for the tick to be drawn as well as for the sprites.
- The report gained `glyphsDrawn` and `glyphsPending`, so an agent reading the one JSON line can see whether
  the text reached the picture at all (visibility rule). It is also what found the exit-code bug below.

**Evidence**
- New test `SampleSceneView_DrawsTheShownTickInPackFontTextOverTheScene_AndRewritesItWhenTheTickChanges`
  (Economicon.Host.Tests): reads the pixels of the band under the figures, asserts there is ink for tick 7 and
  for tick 8, that the two bands are different pictures, and that the scene above is untouched. The counts are
  never the assertion. `dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~SampleSceneView"`
  → Passed: 3, Failed: 0, 650 ms.
- Looked at the thing itself: `dotnet run --project samples/SampleScene.Run` printed
  `{"...","spritesDrawn":2,"spritesSkipped":0,"publicationTick":-1,"glyphsDrawn":2,"glyphsPending":0}` and
  exited 0 — the two digits of the tick reached the GPU with none pending.
- `scripts/check.ps1` GREEN in 118.4s (build 72.2s, fast tests 42.4s, guard scan 3.7s) on a quiet machine. Two
  later runs were red on fast-test durations alone, with no failed assertion and a different set of unrelated
  tests each time, while the owner's game was the busiest process on the PC. That is the already-open Q1 and
  needed no change here.

**A bug this part found and fixed:** `Program.Main` decided the exit code with
`report.SpritesDrawn == DefaultFigures`. Glyphs come out of the same per-frame sprite budget, so a correct run
that drew the tick would have exited 1. The figures are now a floor, and the glyph counts are checked beside
them.

**The sprite budget is shared.** `RendererSettings.SpritesPerFrame` covers glyphs too
(`src/Economicon.Render/RendererSettings.cs:26`), so a renderer for this view needs
`figures + SceneView.MostTickCharacters`. `MostTickCharacters` is public for exactly that reason; a caller that
sized its renderer by the figures alone threw "A frame of this renderer draws at most 2 sprites".

**Routine choices:** the text is the tick's digits and nothing else (no wording, so nothing creative is being
decided here); the layout is cached and redone only when the tick changes, because a per-frame layout would
allocate nothing but would cost work for an unchanged string; `SceneLook` is a record of four loaded things
rather than four constructor parameters, which keeps the view's constructor at three.

**Notes for review added by this part:** `samples/SampleScene.Presentation/PublicAPI.Unshipped.txt` — the new
`SceneLook` record, the view's new constructor, `SendGlyphsToTheGpu`, `TextReport`, `TickFont`, `TickPixels`
and `MostTickCharacters` are the surface a caller needs to load the look and do the glyph work off the frame.
`tests/Economicon.Host.Tests/Economicon.Host.Tests.csproj` links `ThreadOfItsOwn.cs` from the UI tests rather
than growing a second copy of a six-line helper.

**Follow-up noticed:** `SceneView` owns renderer resources (the ground mesh, and now a `TextDrawer` whose
`Dispose` releases its atlas page textures) and is not disposable, so they are released only when the process
ends. Making it disposable needs the right order against the host that owns the renderer, which no test
reaches today; it is a shutdown question, not a drawing one, so T3 left it and it goes to the owner as a
follow-up.


## 2026-12-21 — T3 (part 3 of 4): a frame that costs nothing, and resources it never waits for

Two tests, and the allocation one found a real per-frame allocation in the view.

**What changed**
- `SampleSceneFrame_WithItsGlyphsStillPending_DrawsTheRestOfTheSceneWithoutWaitingForThem`: with no thread
  rasterizing, the frames still draw both figures and both patches of ground, the glyphs stay pending, and the
  tick's band of the picture is empty. The empty band is the proof that no frame rasterized a glyph itself:
  had the frame thread done the work, the digits would be there without anyone asking for them. The same view
  draws them once the work is done elsewhere, so the frames were short of a resource, not waiting on one.
- `SampleSceneFrame_AfterTheSceneIsDrawnOnce_AllocatesNothingOnTheThreadThatDraws`: `Allocation.Measure(10, 32)`
  over publish, draw and report, asserting exactly 0 bytes on the drawing thread. Each measured frame lays the
  tick out again (every tick differs), submits the ground, the figures and the text, reads the published
  figures through the lease, and collects both the frame report and the host's. The entity ids are read from
  their text before the measurement, because reading one allocates and that is the test's cost, not a frame's.

**The bug the allocation test caught.** `SceneView.Draw` named the ground's material as `GroundMaterial`, a
property that reads a fresh `NamespacedId` from its text. An ID keeps the text in pieces
(`src/Economicon.Core/NamespacedId.cs:50-54` cuts the pack and the name out of it), so every frame allocated
two strings: **80 bytes per frame**, measured, enough for a collection every few seconds of play. The view now
reads the ID once into a field, and the measured frames allocate 0.

**Evidence** (probe measurements from this session, taken with `Allocation.Measure(10, 32, ...)` on this PC):
frames alone 2560 bytes over 32 frames before the fix, 0 after; the ground's draw was the whole of it (with
the mesh batch switched off the same measurement read 0, with the text switched off it still read 2560).
`dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~SampleScene"` → Passed: 5, Failed: 0.

**The gate.** Green earlier in this session at 118.4s; the runs since have been red on fast-test durations
alone, with no failed assertion and a different set of unrelated tests each time, while the owner's game is
the busiest process on this PC. That is the already-open Q1.

## 2026-12-21 — T3 (part 4 of 4): all three paths in one picture, and what the fixtures are

**What changed.** `SampleSceneView_DrawsTheShownTickInPackFontTextOverTheScene_AndRewritesItWhenTheTickChanges`
now also reads back the ground in the frame it read the digits and the figure from. The three paths each had a
pixel test of their own, but nothing asserted that one picture holds all three; the frame that proves it is
the one with text in it, so the assertion belongs there rather than in a sixth near-duplicate fixture (tests
rule: extend before duplicating). Red first with the background colour as the expectation, which reported the
ground's colour (40, 90, 200) at that pixel, then corrected.

**Where the acceptance stands.** Sprites, the instanced ground with its material def and the pack font's text
are drawn in one frame, the scene pass carrying the world's camera and the UI pass the text; the ground test
reads the figure standing over its own patch, and the text test reads the scene and the ground untouched
under the overlay, which is the sorting, depth and blending contract the item asks for. The immediate input
marker named in the same acceptance line is T6's: there is no input in the sample yet, and the pass it will
be drawn in (`RenderPass.Ui`, with the camera already set there) is the one this task established.

**Fixture choice (acceptance item 5), and where the art bytes come from.**
- The figure's picture: an 8x8 opaque white RGBA PNG of 72 bytes, committed in T2 at
  `samples/SampleBasePack/pack/art/sample/figure.png`. White because the view tints every sprite from the
  published value, so the readback equals the published colour exactly and the test needs no tolerance.
- The ground's geometry: generated in code, a unit square of four corners and two triangles built in
  `SceneView.PrepareTheGround` and uploaded through the renderer's own background copy. No mesh file format
  was introduced, and none is needed for a square.
- The ground's look: the def `sample.scene:tile` in `samples/SampleScenePack/defs/materials.json`, colour
  (40, 90, 200, 255). Nothing in code names a colour, which is what lets T7's mod repaint it.
- The font: `Syncopate-Regular.ttf`, the one font already in the repository
  (`src/Economicon.Cli/fonts/syncopate`, SIL Open Font License, its LICENSE and README copied beside it),
  linked into the pack as `fonts/sample/syncopate.ttf` rather than copied, so there is one copy of the bytes.

No new fixture was made for this task: a patterned tile would say nothing the flat material def does not, and
a second mesh would only repeat the batch the ground already proves.

**Evidence.** `dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~SampleScene"` -> Passed: 5,
Failed: 0, Total: 5, 1 s. The sample program still reports what it drew without a window:
`{"contentRoot":"...SampleBasePack\\pack","packs":["sample","sample.scene"],"width":256,"height":128,"frames":4,"spritesDrawn":2,"spritesSkipped":0,"publicationTick":-1,"glyphsDrawn":2,"glyphsPending":0}`, exit 0.

**The gate.** Three runs at the close of T3 were red on fast-test durations alone (160.7s, 204.5s and 340.0s),
each naming a different set of unrelated tests over the 3s limit and no failed assertion, with the owner's game
and its launcher the busiest processes on the PC throughout. Nothing was loosened for it; that is the already
parked Q1. The sample's own tests are green in every run.

**Not in T3.** The windowed and offscreen runs, the command line and the report's mesh and ground fields are
T4's; the program here is only what the tests and an agent need to see the three paths working.

## 2026-12-22 — T4: one program runs windowed or to a picture, and says what failed

**What changed.** `samples/SampleScene.Run` became a real program. It reads a command line
(`SampleSceneArguments`), runs the scene either in a window or into a PNG, prints a machine-readable report of
what it drew, and exits with the engine's own codes: 0 when the picture is complete, 1 when a check or the
content failed, 2 for a bad command line, 3 when rendering is unavailable. `--window` and `--capture <file>`
are exclusive and one is required; `--seed`, `--tick`, `--size <w>x<h>` and `--variant base|modded` take the
rest. The report (`SampleSceneReport`) carries the content root, the packs loaded in order, the variant, seed,
size, frame count, the tick asked for and the tick published, and the sprite, figure, glyph and pending counts;
`Complete` is true only when all eight figures and the tick's glyphs were drawn, nothing is still waiting for a
resource, and the published tick reached the one asked for. The windowed run loops on the host's own
`StopRequested`, so closing the window ends it through the host's existing lifetime handling.

Also in this task: T3's figure count was wrong once text shared the sprite pass (the glyphs were counted as
figures); it is now `FiguresDrawn = SpritesDrawn - GlyphsDrawn`.

**The bug the task found: the tick was falling out of the picture.** `SceneView` put the text pen at
`height - 2`, on the assumption that a drawing's origin is the baseline of its first line. It is not:
`TextPen` adds the face's ascent into every glyph's Y (`src/Economicon.UI/TextPen.cs:48`), so the origin
`TextDrawer` is given is the *top* of the first line. At 1440p nobody noticed; on a small target the digits
hung off the bottom edge and left two rows of their tops behind. Red first
(`SampleSceneView_WritingTheTickUnderTheScene_DrawsEveryRowOfTheDigitsInsideThePicture`, expected 9 rows, got
2), then `Open` was changed to place the pen a whole line height above the bottom, which writes the tick inside
the frame at any size. The test counts the rows the digits ink against the height the font gives a `7`, so it
fails again if the origin convention is ever misread the same way.

**Chose an explicit player order over load order by name.** `PackSet.Open` was given the three pack ids and
the same ids again as `playerOrder`, because without an order the data mod did not land last and a modded run
drew the base content. One line, and it is what a game's own save would carry.

**Looking at the real thing (Release, from the repo root).**
- `dotnet run -c Release --project samples/SampleScene.Run -- --capture out.png --size 2560x1440 --variant base --tick 40`
  -> `packs ["sample","sample.scene"]`, 10 sprites, 0 skipped, 8 figures, 2 glyphs, 0 pending, published tick 40, exit 0.
- the same with `--variant modded` -> `packs ["sample","sample.scene","sample.mod"]` and identical counts.
- Opened both: eight figures in two clusters of four (yellow, green, red, grey) each standing on the blue
  ground tile, and the digits `40` written whole at the bottom left. The two 1440p pictures are pixel-identical
  at the same tick (0 pixels differ), which is right for today's content: the data mod only patches
  `sample:thing` defs, world settings and a tunable, none of which the scene reads. The four visible
  replacements it promises (a texture, a material colour, the font, a key) are the later goal item, not T4.
- Windowed: the program showed a window titled "Economicon sample scene" drawing the figures and the live tick,
  and a close request ended it with exit 0 and the full report on stdout. The operating system's resize had no
  effect because the host creates a non-resizable window — the host's own existing behaviour, covered by the
  platform window tests.

**Evidence.** `dotnet test tests/SampleScene.Run.Tests` -> 33 passed (arguments, content failure, rendering
unavailable). `dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~SampleScene"` -> 6 passed.
`dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~SampleSceneProgram_StartedOutsideTheCheckout"`
-> 2 passed: both start the built program from a temp folder outside the checkout and read back its report and
its decoded PNG. `--filter "FullyQualifiedName~SamplePackNames"` -> 4 passed.

**Notes for review, one reason each.**
- `.github/macos-gate.slnf`: the new test project `tests/SampleScene.Run.Tests` has to run on that gate too.
- `samples/SampleScene.Presentation/PublicAPI.*.txt`, `samples/SampleScene.Run/PublicAPI.*.txt`,
  `src/Economicon.Host/PublicAPI.Unshipped.txt`: the declared surface of what this task added (the run's
  entry point and report, the view's tick constants the host test reads).
- `tests/Economicon.Quality.Tests/SampleSceneContentTests.cs` was rewritten: its old expectations predated
  T3's second pack and this task's command line. The modded case first listed the data pack by name, which
  breaks the rule that no test but the pack's own may name it (`SamplePackNamesTests`); it now knows the modded
  run by the one further pack it loads after the sample's own two, with the pack's name nowhere in the file.

**The gate.** Seven fast runs at the close of T4 (58.2s to 395.2s) were red on fast-test durations alone,
bar the one real failure below: each names a different set of unrelated tests over the 3s limit (render mesh,
hot reload, CLI, peer, control API, session, persistence), from 1 to about 40 of them, with the owner's game
launcher, Chrome and Discord on the PC. The last four runs were 1, 8, 1 and 2 such tests, and a run taken with
the processor at 2% still had one. That is the already parked Q1; nothing was loosened for it, and the sample's
own tests are green in every run.

**A flake the gate caught, fixed in the test.** One gate run failed
`SampleSceneView_DrawsTheShownTickInPackFontTextOverTheScene_AndRewritesItWhenTheTickChanges` on the ground
pixel (background instead of the material's colour). `DrawUntilTheTickIsOnScreen` waited only on the text
report, but the figures' picture and the ground's geometry upload in the background just as the glyph pages
do; on a loaded PC the digits reached the picture a frame before the scene did. The helper now waits for the
frame to hold both ground patches and both figures as well, which is what the two earlier tests already wait
for through `DrawUntilUploaded`. Five consecutive runs of the sample's six host tests pass after it.

**Follow-ups.**
- The scene draws at a fixed pixel size, so a 2560x1440 picture is mostly empty background. Scaling the scene
  to the target is nothing the goal asks for, but it is what would make a large capture worth looking at.
- The tick's pen is computed once in `Open` from the height the host was created with, so a resizable window
  would leave it stale. Nothing resizes today (the host's windows are not resizable).
- Base and modded captures stay pixel-identical until the mod task adds its visible replacements.

### Decision: How a capture chooses the publication it draws (T5, 2026-12-22)
**Options:**
- *A capture clock the run owns.* `GameHost.StartSimulation` already takes a `TimeProvider`
  (`src/Economicon.Host/GameHost.cs:78`), and the driver reads it only on its own thread
  (`src/Economicon.Host/SimulationDriver.cs:38-64`, the `Run` loop). A clock that jumps a whole interval per
  read while the session's next tick is at or before the target, and freezes once it passes it, makes the sim
  run exactly to the target and stop there, whatever the frame thread is doing. No frame ever waits, the clock
  allocates nothing and is a plain `sealed` class (AOT-safe). It must follow the session's own tick, not
  `GameHost.Tick`: `_driver` is assigned only after the driver's constructor returns, while the sim thread is
  already running, so `host.Tick` reads 0 for the first ticks and would let the sim run past the target.
- *Pause the session at the target with `QueueSpeed(0)`.* The speed change applies at the next session
  boundary and the frame thread can only notice the tick after it has been published, so the sim keeps running
  while the frame thread decides; there is no step API to advance exactly one tick.
- *Free-run and capture the frame whose shown tick equals the target.* The view buffer holds one publication
  and overwrites it (`src/Economicon.Host/ViewReader.cs`), so at 20 ticks a second the target's publication can
  be replaced before any frame reads it, and the run would never finish.
- *Freeze the clock and bump it one interval per tick.* The driver waits on its event for the remaining
  **real** milliseconds, so each tick would cost a real interval (~50 ms) of wall time.
**Sources:** Read this session: `SimulationDriver.cs` (the `Run` loop's `remaining`/`_wake` logic and the
constructor's ordering), `GameHost.cs:78-104`, `ViewReader.cs`, `World.cs:183-188` (`Tick` is the tick
`Advance` runs next, so running tick T publishes T). Experiment, Debug build, `--variant base --seed 3`:
six captures at `--tick 20 --size 320x192` were byte-identical, six at `--tick 1 --size 2560x1440` were
byte-identical, and four at `--tick 0` taken while twelve busy loops loaded the PC all reported the requested
tick. So today's rule (stop at the first frame whose shown tick is at or past the target) wins its race on
this machine; it is not guaranteed to, and it is the rule, not the race, that lets a capture overshoot.
**Chosen:** the capture clock. It is the only option that makes the drawn tick a fact of the run rather than
the outcome of a race, it keeps the frame path non-blocking, and it is confined to the sample's own program.

### Decision: How a capture establishes that its art, meshes and glyphs are ready (T5, 2026-12-22)
**Options:**
- *A prepare loop outside the capture, then one final frame that is the picture.* Frames are drawn in a loop
  that never blocks, until the view reports every resource ready and the shown tick is the target, bounded by
  a timeout that names what is unfinished or failed. The captured picture is one further frame, submitted
  strictly after the last atlas write landed.
- *Trust the frame report of the last drawn frame* (today's rule: glyphs drawn, none pending, no page waiting).
  The report is read after `NextFrame` returns, but a glyph added to a settled page "draws straight away"
  (`src/Economicon.UI/TextFrameReport.cs`, doc on `PagesWaitingForTheGpu`), so the page write can reach the GPU
  after that frame's draws sampled the page. The experiment caught exactly this: of six captures at
  `--tick 0`, one differed from the other five in 50 of 61440 pixels, with the tick's digit missing from the
  picture while its report said no glyph was pending and no page was waiting.
- *Wait for readiness on the frame path.* Blocking `NextFrame` on uploads breaks the non-blocking frame policy
  that the windowed run shares with the capture, for a guarantee only the capture needs.
- *Draw a fixed number of extra frames.* Cheap, but it is a guess: a slow texture decode or font read on a busy
  PC still captures an unfinished picture, and there is no error naming what was not ready.
**Sources:** the experiment above (1 capture in 6 wrong, 50 pixels, the digit absent) and, read this session,
`TextFrameReport`'s own documentation of the settled-page case, `TextDrawer.cs:118-160` (a glyph counts as
drawn once its page may be drawn from), `PackMaterials.cs:49-79` (`TryResolve` fails while a texture is
pending or failed, `Failure` names it), `ArtTexture.cs` and `Mesh.cs:33-45` (`IsReady`, `Failure`).
**Chosen:** the prepare loop plus one final captured frame, with readiness asked of the view as a value
(`SceneReadiness`) that names the figure art, the ground mesh and material, and the tick's glyphs. It is the
only option that both fixes the picture the experiment caught and keeps every frame non-blocking; reading it
allocates nothing, so the allocation test can read it inside its measured region.

## 2026-12-22 - T5: Capture a repeatable picture and frame report at a requested tick

A capture run now stops the simulation on the tick it was asked for, proves every resource it draws with has
arrived before the picture is kept, and writes the picture together with a report of what drew it.

- `samples/SampleScene.Run/CaptureClock.cs`: the clock a capture hands the simulation. Time runs freely while
  the next tick to run is at or before the target and stands still afterwards, so the session stops on the
  target's publication however long the frames take. It follows the session's own tick, taken inside the
  builder that runs before the simulation thread starts; the host's tick cannot be used, because it reads zero
  until the driver's constructor has returned, by which time ticks have run.
- `samples/SampleScene.Presentation/SceneReadiness.cs` and `SceneView.Readiness`: a value naming whether the
  figures' picture, the ground they stand on and the tick's text are there, with the failure of whichever
  resource failed. `Unfinished()` is what the capture's error message prints.
- `samples/SampleScene.Run/SampleSceneRun.cs`: the draw loop runs until the scene is ready and shows the tick
  asked for (bounded by the existing 30 s wait, and ended at once by a failed resource); a capture then throws
  with what was missing, or draws **one further frame** as the picture. The report gained the picture's path,
  the GPU backend and the host's own frame report nested whole; the report is written beside the picture under
  the picture's name (assumption A4) as well as to stdout.
- Both decision records for this task were written before the code (see the two entries above).

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 134.8s (build 59.7s, fast tests 65.7s, guard scan 9.3s).
- `dotnet test tests/SampleScene.Run.Tests`: 39 passed, including `CaptureClockTests` (time moves on at the
  target, stops past it, moves before a session is followed) and `SampleSceneReportTests` (the capture's path
  and backend, their absence on a windowed run, and the host's report nested whole).
- `dotnet test tests/Economicon.Quality.Tests --filter SampleSceneContentTests`: 8 passed, with the slow
  capture tests now asserting `publicationTick == requestedTick`, a non-empty backend, and the report beside
  the picture agreeing with it on path, variant, dimensions and shown tick; plus a new
  `SampleSceneProgram_RunTwiceAtTheSameSeedAndTick_WritesTheSamePicture`.
- `GameHostTests.SampleScene`: readiness names the picture, the ground and the tick before any frame and
  nothing once the scene is drawn; a failed resource names itself and why; the per-frame allocation test now
  reads `Readiness` inside its measured region and still allocates nothing.
- Three captures at `--tick 0 --size 320x192 --seed 3` wrote byte-identical pictures, matching the five good
  pictures of the six-run experiment rather than the one that lost the tick's digit.
- Looked at the output: base and modded at `2560x1440 --tick 1 --seed 3` both exit 0, both report
  `publicationTick` 1, backend `direct3d12`, 9 sprites, 8 figures, 1 glyph, 3 draw calls over the pass order
  shadows/scene/overlays/ui, submitted frame 13 against completed frame 12. Decoding both pictures gives the
  same bytes and the same content: eight 16x16 figures in four tints stepping down to the right from the top
  left corner, the blue ground band behind them, and the tick's digit in light grey at the bottom left. Base
  and modded stay identical until T7, as T4 recorded; the content sits in the corner because the scene draws
  at a fixed pixel size (T4 follow-up).
- The failure path was seen for real: a run whose report file was held open by another program exited 1 and
  said which file it could not write.

**Notes for review**
- `samples/SampleScene.Presentation/PublicAPI.Unshipped.txt`: the new `SceneReadiness` value and
  `SceneView.Readiness`, which is how a capture asks whether the scene it is about to keep is complete. The
  other notes (the macOS gate slnf and the four other API files) are T4's and have their reason there.

**Follow-ups**
- The report's `frames` field still carries the number of frames the run was asked for, not the number it
  drew; the nested host report's `hostFrame` now carries the true count.
- `CaptureClock` steps a whole second per read, which is longer than the slowest tick interval the driver
  waits out. If a slower speed is ever added the constant has to grow with it.

### Decision: where the program learns which key to press (T6, 2026-12-22)
**Question:** A capture asked to answer a press has to press something. Where does the key come from?
**Options:**
1. The program names `Key.Space` itself. Nothing new on the engine's surface, and it matches the def the
   sample's look pack ships today (`samples/SampleScenePack/defs/bindings.json`). But the next task (T7)
   rebinds that action to another key through a data mod, so a modded run would press a key nothing is bound
   to and the capture would answer nothing: the hard-coded key is a mechanism a mod cannot reach, which the
   moddability rule forbids.
2. Inject through the action rather than the key. There is no such path: `InjectedInput` feeds the device
   state (`src/Economicon.Platform/InjectedInput.cs`) and `InputBindings.Resolve` reads that state, so an
   action is an output of the binding table, never an input to it. Adding one would be a second input
   mechanism, which this task's first acceptance item rules out.
3. (chosen) The engine answers which key a loaded pack bound the action to, and the program presses that.
   `InputBindings` already holds the table; it exposed the resolved `ActionState` and the action list, but
   nothing about the inputs behind an action.
**Sources:** the binding def above and `src/Economicon.Platform/InputBindings.cs` as they stood this session;
the CLI's own press path, `src/Economicon.Cli/HostLoad.cs:110-130`, which hard-codes `Key.Space` because
nothing it drives is ever rebound.
**Chosen:** option 3, as `InputBindings.TryKey(action, out key)`: one binary search over the sorted action
list and a scan of that action's bindings for the first one a key binds, false and `Key.Unknown` when none
does. It is the smallest surface that keeps the press following the data, and T7 will exercise it for real.
A program that has to name a key for a player to see is the other caller this answers.

## 2026-12-22 — T6: injected input answered in the next picture and at its scheduled tick

**What changed**
- The scene answers two bound actions. `sample:scene-recolour` on a key and `sample:scene-point` on a mouse
  button are binding defs in the sample's look pack; nothing in code names a key or a button. `SceneView`
  draws a press marker in the top right corner and a point marker where the click was, both from the action
  state of the frame being drawn, and `SceneView.MapTheRecolour` maps the recolour action to the scene
  module's recolour command so a press reaches the sim through the host's existing command handoff.
- `InputBindings.TryKey` answers which key a pack bound an action to (decision above), and the sample program
  grew `--press`: a capture that presses the bound key just before the frame it keeps, so the one picture a
  capture writes is a picture of a press being answered. The capture now also waits for that frame to finish
  on the GPU, which is what makes the report's response latency a measurement rather than null.
- `InputBindings` became a partial class split into the frame half and `InputBindings.Load.cs`, the loading
  half, when the file passed the guard's 400-line limit.
- The main-thread smoke entry point (`tests/Economicon.Host.Tests/GameHostTests.Orders.cs`) now runs the two
  new scene-input checks and the recolour check at all four speeds. That entry point is the only way the host
  tests run on macOS (`.github/macos-gate.slnf` excludes the project because a GPU device there has to be
  created on the process main thread), and every OS job runs it, so these GPU checks now run in all three.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 104.0s (build 54.2s, fast tests 43.4s, guard scan 6.4s).
- `GameHostTests.SampleSceneInput` (two tests, 10 cases): a press and a click injected before a frame are
  answered in that frame's picture, and injected from inside a frame, after its pump, leave that frame's
  picture unmarked and mark the next one; the recolour case repeats this at speeds 0, 10, 20 and 40 with a
  tick in progress, asserts one command however long the key is held (`refusedOrders` 0 and a single order),
  and reads the pixels: the new colour is absent from every picture before the tick the session returned and
  present in the first picture that takes it.
- `InputBindingTests.TryKey_*` (4 cases): the key a keyboard binding names, and false with `Key.Unknown` for
  an action bound to a mouse button, to a gamepad button, or not bound at all.
- `SampleSceneContentTests.SampleSceneProgram_AskedToPressTheBoundKey_AnswersItInTheCapturedPicture`: two
  child runs of the real program, one with `--press` and one without. The pressed run's report has
  `pumpedFrame == responseFrame == hostFrame`, a response latency above zero and no refused orders, and the
  marker's own colour sits in the picture's marker pixel; the unpressed run's same pixel is the background.
  Reverting the press made it fail, which is the bug it catches.
- `dotnet run --project tests/Economicon.Host.Tests -c Release` (the step every OS job runs): exit 0, 63
  frame reports, with the new input checks included.
- Looked at the output on this PC (native Windows, Release, while the PC was otherwise busy):
  - Windowed, `--window --seed 3 --size 1280x720`: the window titled "Economicon sample scene" drew for 14
    seconds, 1367 frames, 8 figures, 3 glyphs, backend `direct3d12`, tick 317, no refused orders, and closing
    the window ended the run through the host's own lifetime handling and printed its report.
  - Six captures, `--capture <file> --seed 3 --tick 20 --size 2560x1440 --press`: every one reported
    `pumpedFrame == responseFrame == hostFrame`, `publicationTick` 20 and no refused orders, with response
    latencies of 2.27, 2.30, 3.56, 4.50, 5.21 and 8.70 ms — all inside the inherited 13.9 ms bound for a
    pumped event reaching its response frame's GPU completion, worst case 8.70 ms. Decoding one of those
    pictures gives the marker's own colour (255, 0, 255, 255) at the marker pixel of a 2560x1440 frame.
  - A press on a run's sixth frame, before the pipeline is warm, measured 181 ms. The bound is a steady-state
    frame-path budget, so the warm runs above are the measurement; the cold first frames of a process are not.

**Notes for review**
- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: the new `InputBindings.TryKey`, the engine's answer to
  which key a pack bound an action to (decision above). The other API-file notes and the macOS gate note are
  T3's, T4's and T5's and have their reasons there.

**Follow-ups**
- One capture in five at `2560x1440 --tick 2` exited 1 with "the tick's text" still missing after the 30 s
  readiness wait, on a PC other programs were using heavily. Nothing in CI reaches it (the gate captures are
  small), but the readiness wait is wall-clock and a loaded machine can miss it.
- One fast-check run between writing these notes and committing them came back red while other programs were
  using half the PC, and its failure line was lost; the four runs after it, with the same tree, were green
  (64, 99, 65 and 61 s). Nothing in that window changed code. Worth watching: if it returns, the gate should
  keep the failing run's test results instead of deleting them.
- `SceneView` now holds both markers and the recolour mapping; if a third bound action is added it is worth
  giving the markers their own file.

## 2026-12-22 — T7: the data mod replaces a picture, a colour, a font and a key

**What changed**
- `samples/SampleDataMod/pack` gained the two file replacements: `art/sample/figure.png` (8x8, an opaque
  black border around a white centre, so the mod's figures are unmistakable beside the base pack's plain
  square) and `fonts/sample/syncopate.ttf` replaced by the Ultra face with its licence notice beside it, at
  the path the look pack's font def names. Nothing in either pack's manifest or in any engine assembly says
  which file a mod replaced: the layered lookup resolves the path to whichever pack loaded last.
- `samples/SampleSceneModPack` (`sample.scene.mod`, no code) patches two defs: the ground material's colour
  to (200, 40, 90, 255) and the recolour action's binding to the R key.
- `samples/SampleScene.Run` loads both after the base packs for `--variant modded`; the base and modded runs
  are the same executable, the same modules and the same presentation code, and differ only in pack order.
- `--press` now runs the simulation on to the tick the pressed key's command was scheduled for before it
  keeps a picture (assumption A7), so a capture shows the key's effect in the simulation and not only the
  marker the frame draws.
- Engine fix in the text pipeline, found through this task's captures (decision below).

### Decision: when does a glyph page stop counting as one a frame is waiting for? (T7, 2026-12-22)
**Options:**
1. (chosen) A page counts as waiting from the moment a glyph is rasterized onto it until its rows have been
   handed to the renderer. `GlyphAtlas` now holds a per-page flag that `MarkWritten` sets and a new
   `RowsSentToTheGpu` clears, which `TextDrawer.Send` calls after `CreateTexture`/`WriteTexture`; the write
   the renderer is carrying keeps the page waiting from there (`Texture.IsCarryingAWrite`), so the wait is
   unbroken from the glyph's placement to its pixels landing.
2. Clear the flag when the sender takes the rows (`TryTakeWrittenRows`), which is where this task first put
   it. Between taking the rows and handing them over the page says it is waiting for nothing while its
   newest glyph exists only in the atlas, and a frame thread that reads readiness in that window gets a
   picture without the glyph in it.
3. Leave the readiness report alone and have the sample draw extra frames after it is ready. It would hide
   the same race behind a number of frames, and any other program that waits for the text to settle - a
   screenshot tool, a game's loading screen - would still be told the text had landed when it had not.
**Evidence:** the race is measurable, not theoretical. Before the fix, eight `--press` captures at
320x192 wrote no tick digit at all (`0 ink px below y=160` in 4 base and 4 modded runs), while the same runs
with a line of stderr tracing in the sending path - which perturbs the timing - wrote it in 4 of 4. After the
fix, the same eight runs all write it (49 ink px base, 52 modded; the two fonts ink the digit differently).
`TextDrawerRefillTests.Report_WhileAGlyphsRowsAreHandedToTheRenderer_CountsThatPageWaiting` pins it: a
renderer that passes everything through to the real one reads the drawer's own report at the moment a write
is handed over, and counted 0 pages waiting before the fix and 1 after.
**Chosen:** option 1. It keeps the claim the report makes ("no page is waiting") true for every caller, and
it costs one volatile write per send.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 90.6s (build 46.9s, fast tests 36.2s, guard scan 7.5s).
- `GameHostTests.SampleSceneView_LoadedWithTheDataMod_DrawsTheModsPictureAndThePatchedGroundColour`: the
  mod's border pixel and the patched ground colour are both in the frame's picture.
- `GameHostTests.SampleSceneView_LoadedWithTheDataMod_WritesTheTickInTheFontTheModShips`: the widest tick is
  laid out to a different width than the base face gives it, and every row the mod's face gives the digit is
  drawn - a run that read the base font by mistake fails both halves.
- `GameHostTests.SampleSceneRecolour_LoadedWithTheDataMod_AnswersTheKeyTheModBindsAndNotTheOneItReplaced`:
  the mod's key produces the recolour at its scheduled tick and the key it replaced submits nothing.
- `SampleSceneContentTests.SampleSceneProgram_AskedToPressTheBoundKey_AnswersItInTheCapturedPicture`, both
  variants: each run is given the same command line and presses whichever key its own packs bind. The
  pressed picture carries the marker, the quiet one does not, the figures one colour covers in a quiet
  picture of the same tick are exactly the ones the next colour covers in the pressed one, and the pressed
  picture inks the tick in the same pixels as the quiet picture of that tick.
- All 17 `Economicon.UI.Rendering.Tests` pass, including the two text-settling tests this task added.

**The pictures I opened**
Commands (from the repo root, the program built in Debug):
`dotnet run --project samples/SampleScene.Run -c Debug -- --capture tmp/t7h/<variant>.png --seed 3 --tick 2
--size 2560x1440 --variant <base|modded> --press`, then `python -I tmp/crop.py <picture> <crop> x y w h scale`
to zoom. Both runs exited 0 and reported `publicationTick` 3, `figuresDrawn` 9, `spritesSkipped` 0,
`refusedOrders` 0 and `pumpedFrame == responseFrame == hostFrame`; the modded run's `packs` are
`["sample", "sample.scene", "sample.mod", "sample.scene.mod"]`.
- `tmp/t7h/base.png` and `tmp/t7h/base-figures.png` (0,0 180x100 at 6x): figures as flat squares in their
  tint colours over blue (40, 90, 200) ground tiles.
- `tmp/t7h/modded.png` and `tmp/t7h/modded-figures.png`: the same nine figures at the same places, each now
  a thick black frame around a small tinted centre - the mod's picture - over crimson (200, 40, 90) ground
  tiles. Two of the three visual replacements in one picture.
- `tmp/t7h/base-tick.png` and `tmp/t7h/modded-tick.png` (0,1405 150x32 at 6x): both write "3", the tick the
  press's command ran in, and the modded one is visibly the heavier, squarer face the mod ships. The third
  visual replacement.
- `tmp/t7h/base-marker.png` and `tmp/t7h/modded-marker.png` (2544,0 16x16 at 12x): the press marker in its
  own colour (255, 0, 255, 255) in the top right corner of both, drawn through each run's own figure picture,
  so the modded marker carries the mod's border and the base one does not.
- The rebound key's effect in the simulation is the tick these pictures are of: tick 2 was asked for and both
  reports say the picture is of tick 3, the tick the pressed key's command was scheduled for.

**Notes for review**
- No new ones. The API-file notes and the macOS gate note are T3's, T4's and T5's and have their reasons
  there; this task changed no public API (the atlas and drawer changes are internal).

**Follow-ups**
- `WhereTheTickIsInked` in the content test reads the bottom two text-sizes' worth of rows, because the test
  cannot ask a pack's face how tall its line is without loading the pack. If a scene ever writes something
  else down there, the helper needs the face.
- The engine fix is the sample's bug as much as the text drawer's: nothing but a capture, which reads a
  picture the instant it is ready, is tight enough to see it. A headless text-settling check in the UI tests
  would catch the next one of these without a 2560x1440 capture.

## 2026-12-22 - T8: the sample scene played headless as two and four peers

**What changed.** The sample scene's world now ships as two headless scenarios, `scenarios/sample-scene.json`
(`sample:scene-base`, the base content) and `scenarios/sample-scene-modded.json` (`sample:scene-modded`, the
base content with the data mod over it). Both name `engine:defs`, `sample:base` and `sample:scene`, seed 1,
8 ticks, 1 slot, and the one recolour command the window's key submits
(`sample:scene-recolour`, step 1, after tick 1) - the same module, seed, content and tick-scheduled command
the rendered sample composes in `samples/SampleScene.Run/SampleSceneRun.cs`. `SampleSceneModule` joined
`ModuleCatalog.OfTheEngine`, which is what lets a scenario name `sample:scene`; it is a lockstep-tier module
whose project references Core, Content and Sim alone, so nothing of the scene's look is in the headless path.
Nothing was added to the multi-peer job, the peers runner, the hash comparison or the session transport: both
jobs that sweep the shipped folder (the multi-peer job and the NativeAOT replay loop) walk it themselves and
picked the two files up with no workflow change.

**Why 8 ticks and a late claim.** A command submitted after tick 1 applies at tick 2 in a single run and at
tick 3 in a peered one, because a peered run uses the session's longest turn delay (2). The claims therefore
read the tint of figure `3#1` at tick 0 (3, the colour the fill gives it) and at tick 7 (0, the colour the
recolour moves it to), so they hold under either delay and still fail if the recolour never applied.

**Decision: which packs the headless scenarios load.** Recorded as A8 in questions.md: the packs the
simulation reads, not the look packs, because the look packs' def types (`engine:material`,
`engine:input-binding`) live in Render and Platform and loading them headless would need render modules in
`econ`'s catalog (A2) - and `samples/SampleScenePack` is deliberately shaped so the CLI's pack trail never
finds it.

**Evidence**
- `EveryScenarioAsPeersTests.TheSweep_PlaysBothContentVariantsOfTheSampleScene_AtEveryPeerCount` (new, fast):
  the set the in-process sweep plays holds both files at 2 and at 4 peers. Red before the files existed
  (`Missing items: <("sample-scene-modded.json", 2), ... ("sample-scene.json", 4)>`), green after.
- `CommittedScenarioTests` gained the two file names, so a file that stopped being published or was renamed
  fails rather than shrinking the sweep silently. That is the one test-list change this task makes, and the
  task is what adds the two files.
- `Run_WithAScenarioTheRepoShips_AsPeers_AgreesAtEveryCheckpoint` for the four new cases: all pass, in
  61 ms, 118 ms, 11 ms and 109 ms in Release (`dotnet test -c Release --filter ~EveryScenarioAsPeers -v n`).
  The whole sweep is 29 tests, green in 1 m 09 s in Debug.
- The CI command itself, against the Release output of `econ`:
  `pwsh ./.github/peered-scenarios.ps1 -Econ src/Economicon.Cli/bin/Release/net10.0/econ.dll -Folder
  scenarios -Peers 2,4 -Threads 2` -> `Every peered run passed`, with
  `Ran 'sample:scene-base' as 2 peers at turn delay 2: 8 of 8 ticks of 5 systems, seed 1. Pass. / Compared 8
  checkpoints of every peer's state: they agree.` and the same for 4 peers and for `sample:scene-modded`.
- `econ run <file> --peers 2|4 --threads 2 --json` for both files: `pass: true`, `turnDelay: 2`,
  `checkpointsCompared: 8`, `checkpointsAgreed: true`, `mismatches: []`, `ticksRun: 8`, and 4 claims with
  0 failed for every peer (2 peers and 4 peers alike).
- The replay loop's own path, run locally the way the NativeAOT job runs it (record with the Release JIT
  build, play back with the packs read out of the scenario file): both replays `pass: true` with 8 of 8
  checkpoints compared. The variants are different worlds: final hashes `378bf52b3989c7b7` (base) and
  `8d5913a715b2fe17` (modded). No equality is demanded between them anywhere.

**What I looked at**
`econ run scenarios/sample-scene.json --runs tmp/inspect --snapshot --json`, then `econ inspect` on the
`world.snapshot` that run wrote, asking for `sample:scene-kind/0#1/0` and `sample:scene-tint/0#1/0` and the
same for figures 1, 2, 3 and 7, with `--pack samples/SampleBasePack/pack`. They read back kind 0, 1, 2, 3, 7
and tint 1, 2, 3, 0, 0 - every figure one colour on from the fill's `kind % 4`, which is the recolour of
step 1 having applied to all eight. A watch cannot be used here and the scenarios do not try: `econ run
--watch` is refused for an entity that is not alive when the watch is set, and the scene spawns its figures
in tick 0.

**The gate**
- Fast check: `GREEN in 48.9s` (build 12.0s, fast tests 33.8s, guard scan 3.1s).
- Full check on this worktree, after: `GREEN in 1,032.6s` (build 45.8s, tests 983.8s, guard scan 3.1s).
- Full check at the commit before this task (`2bee2f10`, detached in the same worktree, nothing else running):
  `GREEN in 861.5s` (build 58.5s, tests 800.0s, guard scan 3.0s).
- The 171 s between them is the machine, not this task: the four cases this task adds to the slow sweep take
  0.30 s together in Release (times above). The owner games on this PC while the gate runs, and the two runs
  were 20 minutes apart.
- `../tradegame-game`'s gate against this worktree: that repo on `main` at `ea0ed96`, `git status --porcelain`
  empty before the run, the environment variable `EngineRoot` set to this worktree's path with its trailing
  slash, `pwsh -NoProfile -File scripts/check.ps1 -Full` from that repo -> `GREEN in 14.1s` (build 8.7s,
  tests 5.2s, guard scan 0.1s), exit 0, and `git -C ../tradegame-game status --porcelain` empty afterwards:
  no file there changed and no commit was made there. That it was this worktree's engine: the game's
  `Economicon.Core.dll` under its Release output is byte for byte this worktree's build (both MD5
  `0e26600cd35ad9bb2e2a67eda9591a6a`), where the main checkout's copy is `5cf31e66cc811939a7fc1d597de461fc`.

**Notes for review**
- No new ones. The seven notes the fast and full checks print are T3's, T4's and T5's (the macOS gate file and
  six public-API files) and have their reasons in those entries; this task changed no public API, no setting
  and no analyzer.

**Follow-ups**
- The two scenarios' `settings` ask for `maximumEntities: 8`, the scene's figure count, and the rendered
  sample sets the same limit in code. If the scene ever spawns more figures, both files and the window's
  world builder have to learn the new number, and nothing ties them together. A def the scene reads for its
  figure count would.
- The NativeAOT replay loop now plays both files, which this goal did not plan for (the goal leaves the AOT
  publication job to `m4-sample-ci`). It needs nothing: the loop reads each file's packs itself. The first
  CI run on this branch is what proves it on Linux, and it is the one thing in this task no local run covers.

## 2026-12-22 - Adversary round 1

**Verdict: FIX FIRST.** Reviewed at `5c66391c` (plus the status commit `docs: mark the sample scene as in
final review`). The review played both scenarios at 2, 4 and 8 peers, captured at 320x192, 2560x1440 and
4096x4096 in both variants, mutated the engine's glyph-page fix to prove the test catches it, modded the
Release output with no source at hand, and probed the argument and tick boundaries. Thirteen probes held; two
findings are real bugs, both in `samples/SampleScene.Run`. They become T9 and T10.

**Finding 1 (bug, a task: T9). `FiguresDrawn` counts the press marker as a figure.**
`SampleSceneRun.FiguresDrawn` is `report.SpritesDrawn - view.TextReport.GlyphsDrawn`, and its comment says the
tick's glyphs share the figures' sprite pass. The press marker is a sprite too, and it is not subtracted, so
every `--press` run reports `figuresDrawn: 9` for an eight-figure scene. The same reports already carry the
right number in their pass rows (`scene` 8 sprites, `ui` 2). Worse than a wrong number: `SampleSceneReport.Complete`
gates the exit code on `FiguresDrawn >= Figures`, so a pressed run that drew 7 figures and 1 marker exits 0 and
writes its picture - the "no rendering failure reported as a successful empty picture" item of *One program runs
windowed and offscreen*, and the counts of *Reports and gates make the result reviewable*. The slack is bounded
at 2 (`MostMarkers`). Untested on both sides: the pressed-capture test in `SampleSceneContentTests` asserts the
marker pixel, the recolour and the tick ink but never `figuresDrawn`, and `Complete` has no test of its own.

**Finding 2 (bug, a task: T10). An unwritable capture destination throws instead of reporting.**
`Program.Run` catches `DllNotFoundException` and `PlatformException` (exit 3) and `InvalidOperationException`
and `IOException` (exit 1), but not `UnauthorizedAccessException`, which `File.WriteAllBytes` throws for a
directory path or a denied target. `--capture <a folder> --size 320x192` printed an unhandled exception and a
stack trace and left the process on exit code 127, outside the program's own 0/1/2/3 scheme. The neighbouring
case, a destination colliding with an open file, is handled cleanly with a readable message and exit 1, so the
handling was meant to cover this. Against the "clear errors and nonzero exits" item of *One program runs
windowed and offscreen*.

**The full gate: red on a loaded PC, and why that is not a finding.**
`check.ps1 -Full` on this worktree went `RED in 1,541.0s`, with two failures in the pre-existing
`Economicon.Quality.Tests/BaseBuildCacheTests`: `Of_ACommit_LeavesNothingInTheWorktreeItRanIn` and
`Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree`, both a `System.TimeoutException` from
the child `dotnet build` the cache shells out to with a two-minute limit. The adversary's own full gate was
running on the same PC, and it saw five such timeouts in the same family. All eight tests of that class pass
alone in Release on this worktree (`dotnet test tests/Economicon.Quality.Tests -c Release --filter
~BaseBuildCacheTests` -> `Failed: 0, Passed: 8`, 7 m 10 s), and the whole class is 7 minutes even on a quiet
machine, so the child's two-minute limit is what gives way first under load. This goal touches none of it. The
gate has to be seen green at the head before the summary; that run belongs to the next finish session.

**Findings I am not turning into tasks** (true, but the goal's own use does not reach them; follow-ups below):
the `--window --press` combination is accepted and the press silently ignored while the parser rejects other
bad combinations; a repeated option silently takes its last value (`--variant base --variant modded` ->
modded); the data mod's replacement font is linked into its pack at build time from `testmods/`, so no font
file is tracked under `samples/` and the mod pack is not self-contained on disk; `ContentRootsFor` and
`LoadOrderFor` hard-code the four pack roots, so a new pack root needs a C# edit (goal.md's Scope *Out* lists
mod discovery, and this is the place a discovery feature rewrites); the capture report carries only the last
frame's `frameTimeMilliseconds`, with no median, p99 or maximum, so this goal's output cannot show a frame-time
distribution (`m4-frame-bench` owns that); and `SampleScenePublicationTests` re-implements `PlaceOf` as
`PlaceOn`, which is deliberate independence but can drift silently.

**The A1 exception, for the owner's eye.** The review agrees the narrowed
`PresentationAssembly_HasNoStaticFieldOfItsOwn` exception for `samples/SampleScene.Run` is not a crossed
guardrail: the rule only ever covered the sample program because this same branch added the rule, so no
pre-existing check was loosened, and a guard test proves other statics still fail. It stays an `Owner review:`
assumption and goes in the summary.

**Follow-ups from this round**
- `--window --press` accepts an argument it ignores; the parser should refuse the pair as it refuses the others.
- A repeated option silently takes its last value instead of being refused.
- The data mod's font is linked from `testmods/` at build time, so `samples/SampleDataMod/pack` is not
  self-contained on disk.
- `ContentRootsFor` and `LoadOrderFor` hard-code the pack roots; mod discovery (Scope *Out*) will rewrite them.
- The capture report has no frame-time distribution, only the last frame.
- `SampleScenePublicationTests.PlaceOn` and `SampleSceneModule.PlaceOf` can drift apart with nothing to catch it.

## 2026-12-22 - T9: the capture report counts only the scene's figures

Adversary finding 1. `SampleSceneRun.FiguresDrawn` was `frame.SpritesDrawn - view.TextReport.GlyphsDrawn`, so
every sprite that was neither a figure nor a glyph counted as a figure. The press and click markers are sprites
of the interface pass, so a pressed run reported `figuresDrawn: 9` for an eight-figure scene, and worse, a run
that drew 7 figures and 1 marker passed `SampleSceneReport.Complete` and wrote its picture.

**What changed.** `FiguresDrawn(FrameReport)` is now `report.Passes[(int)RenderPass.Scene].SpritesDrawn`: the
scene pass holds the figures' sprites and nothing else (`SceneView.Draw` draws the figures into
`RenderPass.Scene`, the ground as mesh instances, and the tick's glyphs and both markers into `RenderPass.Ui`).
The view is no longer passed to it. The same count still gates the readiness loop
(`DrawUntilTheSceneIsReady`), the missing-scene message (`WhatTheSceneIsMissing`) and `Complete`, and skipped
sprites are still excluded, so an early frame is still early. Chose the pass row over subtracting the markers
as well: the pass row is what the renderer already reports per pass, and a count built from subtractions has to
learn every new kind of sprite the view draws, while the pass row does not.

**Evidence.**
- Red first: the pressed capture test failed `Expected: 8 But was: 9` before the fix.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~SampleSceneProgram_AskedToPress|
  FullyQualifiedName~SampleSceneProgram_StartedOutsideTheCheckout"` -> `Failed: 0, Passed: 4` (4 s): the
  pressed capture now asserts `figuresDrawn` on both the pressed and the quiet report, and fails again if the
  marker is counted.
- `dotnet test tests/SampleScene.Run.Tests --filter "FullyQualifiedName~SampleSceneReportTests"` ->
  `Failed: 0, Passed: 5` (76 ms). `Complete` has two tests of its own now:
  `Complete_OfARunThatDrewTheWholeSceneAndItsTick_IsTrue` and
  `Complete_OfARunShortAFigureWhoseMarkerMakesUpItsSprites_IsFalse`, the second a report of 9 sprites, 7
  figures and 1 glyph, which is what a pressed run short a figure looks like.
- `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 60.3s`.

**Looked at it.** Release build of the program, pressed, at 2560x1440 in both variants
(`--capture ... --size 2560x1440 --press --variant base|modded`). Both exit 0 and write their picture, and both
report `figuresDrawn: 8`, `spritesDrawn: 10`, `glyphsDrawn: 1`, `spritesSkipped: 0`, with pass rows `shadows` 0
sprites, `scene` 8 sprites (8 mesh instances, 1 mesh batch), `overlays` 0 and `ui` 2 sprites (the one tick glyph
and the press marker), `drawCalls` 4 over 4 batches. Before the fix the same runs said `figuresDrawn: 9`. The
pass rows, sprite, instance and glyph counts and their order are untouched.

**Notes for review**
- No new ones. The seven the check prints are T3's, T4's and T5's and have their reasons in those entries.

**Follow-ups**
- None new.

## 2026-12-22 - T10: a destination the sample cannot write is reported, not thrown

**What changed.** Asking for a picture at a path that is a folder, or at a file marked read-only, used to
end in an unhandled `UnauthorizedAccessException` from `File.Create` (exit code 127 and a stack trace) after
the run had already drawn its scene. Two changes:

- `SampleSceneRun.Draw` now refuses such a destination before it opens a pack or a device
  (`RefuseADestinationItCannotWrite`): an existing folder, or an existing file whose read-only attribute is
  set, throws `InvalidOperationException` naming the path, which the program already turns into a message and
  `ExitCode.CheckFailed`. Nothing on disk is touched and no frame is drawn.
- `Program.Run` gained `catch (UnauthorizedAccessException)` beside the existing `catch (IOException)`, both
  writing the same "drew its scene but could not write '<path>'" line through one `CouldNotWrite` helper, so
  a destination the file system refuses only when it is opened cannot throw out of the program either.

**Chosen:** a check before the run over opening the destination up front. Opening it first would have caught
every refusal in one place, but it would truncate or create the file before the scene is drawn (so a failed
render would leave an empty picture behind) and it would change the message of the case where another program
holds the destination open, which this task had to leave alone. The pre-run check reads the path only.

The `UnauthorizedAccessException` catch has no test of its own: what reaches it now is a target denied by an
access list or a path that turns into a folder mid-run, neither of which a test can set up on Windows, Linux
and macOS alike (a platform-gated test would be skipped, and a skipped test fails the check). It is the
boundary for destinations that cannot be listed; the two cases a run actually meets are tested.

**Evidence.** Red first: both new cases ended in `UnauthorizedAccessException ... at File.Create` out of
`Program.Run`. Green after: `SampleScene.Run.Tests` 44 passed, 0 failed (128 ms), including
`Run_CapturingToAFolder_SaysSoAndDrawsNothing` and
`Run_CapturingOverAFileItMayNotWrite_SaysSoAndLeavesTheFileAlone`. The fast check: `GREEN in 74.3s`
(build 36.2s, tests 34.9s, guard scan 3.1s), the same seven notes for review as before, none new.

**Looked at the program itself** (Release build, `SampleScene.Run.exe`), four destinations:

| Destination | Exit | Message |
|---|---|---|
| an existing folder | 1 | `The sample cannot write its picture to '<path>': that path is a folder.` |
| a read-only file | 1 | `The sample cannot write its picture to '<path>': that file is read-only.` |
| a file another process holds open | 1 | `The sample drew its scene but could not write '<path>': The process cannot access the file ...` (unchanged) |
| a writable path | 0 | the report, `figuresDrawn: 8`, and the picture on disk |

No stack trace in any of them. The first two wrote no report to standard output and left the folder and the
read-only file untouched; the third keeps the code and the wording it had before this task.

**Notes for review:** No new ones.

**Follow-ups:** None new.

## 2026-12-22 - Adversary round 2

**Verdict: SHIP.** Reviewed at `36c2a7b4` (the T9 fix `00c685ff`, the T10 fix `b40eece9` and the status
commit). A confirming round only: it re-probed round 1's two findings and the behaviour the two tasks had to
leave alone, and raised nothing new. Both fixes hold against the concrete case round 1 broke them on, and each
is guarded by a test that goes red when the fix is reverted.

**Finding 1 (T9, the press marker counted as a figure): confirmed fixed.** A pressed capture at 320x192,
seed 3, tick 2 reports `spritesDrawn: 10, figuresDrawn: 8, glyphsDrawn: 1, glyphsPending: 0`, exit 0, pass rows
`shadows 0 / scene 8 / overlays 0 / ui 2` in that order; round 1 saw `figuresDrawn: 9`. Checked at the source
that the scene pass holds the figures' sprites alone (`SceneView.Draw` into `RenderPass.Scene`, `Mark` and the
tick's glyphs into `RenderPass.Ui`) and that the pass index is in range. Reverting `FiguresDrawn` to the old
subtraction turns both pressed-capture tests red with the round-1 symptom (`Expected: 8 But was: 9`); mutating
`SampleSceneReport.Complete` to count all sprites turns
`Complete_OfARunShortAFigureWhoseMarkerMakesUpItsSprites_IsFalse` red.

**Finding 2 (T10, an unwritable destination threw): confirmed fixed.** `--capture <a folder>` prints
`The sample cannot write its picture to '<path>': that path is a folder.` and exits 1, no stack trace, no
report on standard output; round 1 saw an unhandled exception and exit 127. Removing both halves of the fix
turns `Run_CapturingToAFolder_SaysSoAndDrawsNothing` and
`Run_CapturingOverAFileItMayNotWrite_SaysSoAndLeavesTheFileAlone` red with the `UnauthorizedAccessException`.
The new catch is reached in practice beyond the tests: a capture to `C:/Windows/System32` gives
`...could not write '<path>': Access to the path ... is denied.` and exit 1.

**Neighbouring behaviour intact.** The quiet capture's counts (`spritesDrawn: 9, figuresDrawn: 8,
glyphsDrawn: 1`), the pass rows and their order, and the existing failure cases (rendering unavailable, bad
arguments, content failures, a destination another process holds open) keep their codes and wording.
`tests/SampleScene.Run.Tests` 44/44 and `SampleSceneContentTests` 10/10. No test was removed, skipped, renamed
or loosened in `5c66391c..HEAD`, no budget raised, no suppression added; the seven check notes are the same
seven round 1 saw. Round 1's recorded non-task findings and the `A1` exception stand as they were.

**The full gate at the head, green.** `pwsh -NoProfile -File scripts/check.ps1 -Full` run alone on `36c2a7b4`:
`GREEN in 1,099.6s` (build 53.0s, tests 1,033.5s, guard scan 13.1s), with the seven known notes for review.
Round 1's red was two full gates on one PC, as that entry said; nothing in this goal was at fault.

**Follow-ups from this round** (non-blocking notes, none a task)
- `catch (UnauthorizedAccessException)` in `Program.Run` has no test of its own: with the pre-run refusal left
  in, reverting the catch alone keeps all four failure tests green. The T10 entry records why (an ACL-denied
  target cannot be set up portably and a skipped test fails the check); a future refactor could drop it silently.
- A capture path with a character the file system refuses (`ba|d.png`) draws the whole scene before failing at
  the write. The code and message are right; the pre-run refusal simply cannot see it.
- A capture path whose folder does not exist still succeeds, `Save` creating the parent. Pre-existing and
  deliberate, untouched by T10.
- `Economicon.Cli.Tests/HelpAgreesWithTheBinaryTests.Help_AdvertisesOneFormatForEveryWriterTheEngineHas` took
  5.5s against the 3s fast-test limit on a cold build in a fresh worktree and well under on a warm one. It
  belongs to no task here, but it can make a fresh clone red by itself.

## 2026-12-22 - Finishing: the merge with main, and the full gate on a PC running a game

CI on `264790b0` failed one job, `check (ubuntu-latest)`:
`ArtLoadScenario_OnceEveryTextureHasReachedTheGpu_DrawsThemAllAndSaysWhatEachCost` reported "Only 92 of 100
textures reached the GPU in 1000 frames" (`tests/Economicon.Cli.Rendering.Tests/ArtLoadScenarioTests.cs:140`),
and `compare-trails` then failed for want of the trail that job produces. That test is not this goal's:
`git diff --stat origin/main...HEAD -- tests/Economicon.Cli.Rendering.Tests/` is empty. `main` already carried
the fix (`3e481f34 test: wait for the art load by arrivals, not a frame count`) and this branch forked before
it (merge base `fb10b2a1`). Merged `origin/main` into the branch rather than cherry-picking, as
`c5d32241` did for `goal/m5-table-spike`: clean, no conflicts. `check (ubuntu-latest)` is green on the merged
head, so the merge was the fix.

**The macOS jobs never got a runner.** `check (macos-latest)` and `multi-peer (macos-latest)` were cancelled by
the hosted queue on both runs (51091616831 and 51115174425) after ~19 minutes queued, with an empty step list:
they never started a step, so neither is a test result. `compare-trails` fails downstream of that, wanting four
trail files and getting the three that arrived. `gh run rerun` is outside the set of `gh` commands an agent may
run, so re-running them is the owner's; the push that finishes this goal starts a fresh run, which is the other
way they get a runner.

**The full gate locally.** Green on `36c2a7b4` before the merge: `GREEN in 1,099.6s` (build 53.0s, tests
1,033.5s, guard scan 13.1s). After the merge it went red three times on this PC, and no run shares a failure
with the goal's own code:

- Run 1, `RED in 1,385.4s`: five `OneTimeSetUp` failures, all `System.TimeoutException` on a child
  `dotnet build --configuration Release` capped at 00:02:00.
- Run 2, `RED in 1,569.7s`: three, the same `EconsReleaseBuild_*` child-build timeout.
- Run 3, `RED in 1,500.1s`: the two `CommittedPackTests` and the nested gate in `PublicApiGateTests`.
  `CommittedPackTests` was my own doing: `Manifests()` scans the whole worktree for `pack.json`, excluding only
  `/bin/` and `/obj/`, and the throwaway build output I had made at `tmp/timecheck` while timing a child build
  held copies of the sample packs, so two packs called themselves `sample`. Removing that folder fixed it; the
  pack tests pass. The scan's reach is pre-existing and untouched here (`Manifests()` is not in this branch's
  diff), but it is worth knowing that any build output left inside the worktree turns those tests red.
- Run 4, `RED in 1,170.4s`: three left, all the cap family -- two `BaseBuildCacheTests` on the 00:02:00 child
  build and `PublicApiGateTests` on its nested gate's 00:05:00.

Those three fail the same way when run alone (Failed 3, Passed 8, 15m52s for eleven tests), so it is not other
tests in the gate competing with them. The machine is: the owner is playing, with the CPU at 62% across
Jagex Launcher, Steam, Discord and Chrome, and `agent-job.ps1` holds this session below normal priority and off
the game's cores. Each of these tests spawns a cold Release build of a fresh clone in a temp folder, or a whole
nested gate, against a fixed cap; under that load the caps are unreachable. Raising a cap to get green is the
owner's call (workflow doc, *Stop for the owner*), so they stay as they are and nothing was changed.

The evidence that the merged tree passes the full gate is CI: `.github/workflows/ci.yml:101` runs the gate with
`Full = $true`, and `check (windows-latest)` and `check (ubuntu-latest)` are both green on the merged head.
This branch touches none of the caps (`BaseBuildCache.cs`, `RunningCommand.cs`, `BaseBuildCacheTests.cs` and
`PublicApiGateTests.cs` are all absent from `origin/main...HEAD`).

Follow-up (not a task): `CommittedPackTests.Manifests()` scanning the whole worktree makes those tests red for
anything that leaves a pack under it -- a build output, a scratch copy, an unpacked archive. Excluding paths
the repo ignores, rather than only `/bin/` and `/obj/`, would make them say what they mean.
