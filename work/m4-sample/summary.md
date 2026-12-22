# A sample scene to look at

## For the owner
**What changed for you:**
- A sample you can open in a window or save as a picture
- Keys and clicks show a response in the very next picture
- A mod swaps a picture, a colour, a font and a key binding

**Before you merge:**
- One decision is marked for your review: the sample program reads colour and texture settings
- The two Mac checks never got a machine; they need starting again on GitHub

## Details

### What was built

`samples/` gained the sample scene: a tier L sim module (`SampleSceneModule`) that spawns and updates eight
figures from integers and fixed-point values and publishes their identity, kind, tint and position (with the
previous tick's values for interpolation); a presentation assembly (`samples/SampleScene.Presentation`) whose
writer converts the published rows at the Publish boundary and whose `SceneView` draws them as pack-backed
sprites, the ground as instanced meshes from a material def, and the tick's digits in a pack-loaded font, all
in one frame through the merged renderer's cameras, passes, sorting, depth and blending; and a program
(`samples/SampleScene.Run`) that runs that one composition either in a window or into a PNG plus a
machine-readable report. Content ships beside the executable, so a run started anywhere finds its packs. The
data mod (`samples/SampleDataMod`, plus the look pack `samples/SampleScenePack`'s mod) replaces the figure
texture, patches the ground material's colour, replaces the pack font and rebinds the key, all through pack
ordering, layered file lookup and def patching, with no engine library naming it and no mod-only branch. The
same world plays headless as `scenarios/sample-scene.json` and `scenarios/sample-scene-modded.json` through the
existing peers path.

### How to see it working

From the repo root, with the program built in Release:

- A window: `dotnet run -c Release --project samples/SampleScene.Run -- --window --seed 3 --size 1280x720`
  (closing it ends the run through the host's own lifetime handling and prints the report).
- A base picture at full size:
  `dotnet run -c Release --project samples/SampleScene.Run -- --capture out-base.png --size 2560x1440 --variant base --seed 3 --tick 2 --press`
- The modded one: the same with `--capture out-modded.png --variant modded`.
- Both variants as peers: `econ run scenarios/sample-scene.json --peers 2 --threads 2 --json` and the same
  with `--peers 4` and with `scenarios/sample-scene-modded.json`; or the CI command itself,
  `pwsh ./.github/peered-scenarios.ps1 -Econ src/Economicon.Cli/bin/Release/net10.0/econ.dll -Folder scenarios -Peers 2,4 -Threads 2`.

**The pictures the agent opened** (`--seed 3 --tick 2 --size 2560x1440 --press`, both variants, zoomed with a
crop script): the base picture shows the eight figures as flat squares in their tint colours standing on blue
(40, 90, 200) ground tiles; the modded picture shows the same eight figures in the same places, each now a
thick black frame around a small tinted centre, over crimson (200, 40, 90) ground tiles. Both write the tick
`3` at the bottom left, the modded one in the visibly heavier, squarer face the mod ships, and both carry the
press marker in its own colour (255, 0, 255, 255) in the top right corner, drawn through each run's own figure
picture. Tick 3 is the tick the pressed key's command was scheduled for, so the rebound key's simulation effect
is the tick those pictures are of. Both exit 0 and report `figuresDrawn: 8`, `spritesDrawn: 10`,
`glyphsDrawn: 1`, `spritesSkipped: 0`, pass rows `shadows` 0 / `scene` 8 (8 mesh instances, 1 mesh batch) /
`overlays` 0 / `ui` 2, `drawCalls` 4 over 4 batches.

**The visible window and input latency** (native Windows, Release, on a busy PC): `--window --seed 3
--size 1280x720` drew for 14 seconds, 1,367 frames, 8 figures, 3 glyphs, backend `direct3d12`, reaching tick
317 with no refused orders. Six pressed captures at 2560x1440 each reported `pumpedFrame == responseFrame ==
hostFrame` with response latencies of 2.27, 2.30, 3.56, 4.50, 5.21 and 8.70 ms, all inside the inherited
13.9 ms bound for a pumped event reaching its response frame's GPU completion.

**Multi-peer output:** `pwsh ./.github/peered-scenarios.ps1 ... -Peers 2,4` -> `Every peered run passed`, with
`Ran 'sample:scene-base' as 2 peers at turn delay 2: 8 of 8 ticks of 5 systems, seed 1. Pass. / Compared 8
checkpoints of every peer's state: they agree.` and the same for 4 peers and for `sample:scene-modded`. Both
variants as JSON: `pass: true`, `turnDelay: 2`, `checkpointsCompared: 8`, `checkpointsAgreed: true`,
`mismatches: []`, `ticksRun: 8`, 4 claims and 0 failed for every peer. The variants are different worlds, as
they should be: final hashes `378bf52b3989c7b7` (base) and `8d5913a715b2fe17` (modded); no equality is demanded
between them anywhere.

### The adversary's verdict

**Round 2: SHIP**, at `36c2a7b4`, with no findings. Round 1 (at `5c66391c`) was **FIX FIRST** with two real
bugs, both in `samples/SampleScene.Run`: the capture report counted the press marker as a figure (so a pressed
run short a figure could still exit 0 and write its picture), and an unwritable capture destination threw an
unhandled `UnauthorizedAccessException` and exited 127. They became T9 and T10 and are fixed; round 2 confirmed
each against the case round 1 broke it on and showed the named test goes red when the fix is reverted.

**Disagreements:** none. Round 1 recorded one judgement for the owner's eye rather than as a finding: it agrees
the narrowed static-field exception for `samples/SampleScene.Run` is not a crossed guardrail, because this same
branch added the rule and no pre-existing check was loosened, with a guard test proving other statics still
fail. That is A1 below.

### Assumptions (the `A` entries in questions.md; any can be reversed)

- **A1 (T3) — marked `Owner review:`.** How should the sample register the material def type, when the only way
  to supply its JSON metadata emits a static field the presentation rule forbids? Chosen: the program
  `samples/SampleScene.Run` declares the generated serializer context, as `econ` and the render smoke program
  already do, and that program alone is held out of the static-field rule for generated metadata; libraries get
  no exception and any other static field there still fails. Departure to review: design principle 4 says
  presentation "adds no statics of its own"; the doc is left unchanged. Cheap to undo once the engine ships the
  material def's metadata.
- **A2 (T3).** Which pack carries the material def the ground is drawn with? Chosen: the scene's look ships as
  a small pack of its own (`samples/SampleScenePack`) beside the sample's content pack.
- **A3 (T3).** Where does the drawing side get a renderer to create its mesh and prepare its materials with?
  Chosen: the view asks for its geometry and its pictures on its first frame; the caller hands it its look
  loaded but unprepared, and nothing new is added to the host.
- **A4 (T5).** Where does a capture's machine-readable report go, now that it carries the picture's path?
  Chosen: beside the picture, under the picture's name.
- **A5 (T6).** When a bound key is pressed, what draws the answer the picture shows? Chosen: the marker is
  drawn from the frame's own input state and the recolour from the simulation's publication, so the two proofs
  stay apart.
- **A6 (T7).** Where do the data mod's four replacements live, given that one of its packs is already loaded?
  Chosen: the mod ships as two packs, one of files and one of defs, keeping each pack's def types inside the
  registries its loaders have.
- **A7 (T7).** How does a capture show a bound key's effect in the simulation, when the press's command applies
  at a later tick? Chosen: a pressed capture runs the simulation on to the tick the key's command was scheduled
  for, which makes the picture a picture of a known tick.
- **A8 (T8).** Which packs should the headless scenarios load, when the rendered modded run loads four?
  Chosen: the content the simulation reads, not the look packs, whose def types live in the render and platform
  assemblies.

### Decision records (progress.md, one line each)

- **T4 — pack order.** An explicit player order over load order by name: without an order the data mod did not
  land last and a modded run drew the base content.
- **T5 — which publication a capture draws.** The capture clock, over free-running until a frame's shown tick
  matches the target (the view buffer can overwrite the target's publication, so the run could never finish) and
  over freezing the clock and bumping it per tick (each tick would cost a real interval of wall time). Six
  captures at the same seed and tick came back byte-identical.
- **T5 — resource readiness.** A prepare loop plus one final captured frame, with readiness asked of the view
  as an allocation-free value naming the figure art, the ground mesh and material and the tick's glyphs, over
  blocking the frame path (which the windowed run shares) and over drawing a guessed number of extra frames.
- **T6 — which key a capture presses.** `InputBindings.TryKey(action, out key)`, one binary search over the
  sorted action table, so the test never names a key the pack chose.
- **T7 — when a glyph page stops saying it is waiting.** Clear the flag only once the glyph's pixels have
  landed, not when the sender takes the rows: the race is measurable (eight pressed captures wrote no tick digit
  at all before the fix, all eight write it after), and option 1 keeps the report's claim true for every caller
  at the cost of one volatile write per send.
- **T8 — which packs the headless scenarios load.** See A8.
- **T9 — how figures are counted.** The scene pass's own sprite row over subtracting the markers as well: a
  count built from subtractions has to learn every new kind of sprite the view draws; the pass row does not.
- **T10 — an unwritable destination.** A check before the run over opening the destination up front: opening it
  first would create or truncate the file before the scene is drawn, leaving an empty picture behind on a failed
  render, and would change the message of the case where another program holds the destination open.

### Notes for review (not failures), with their reasons

- `.github/macos-gate.slnf` changed (CI): the new test project `tests/SampleScene.Run.Tests` has to run on that
  gate too (T4).
- `samples/SampleScene.Presentation/PublicAPI.Shipped.txt` and `.Unshipped.txt`,
  `samples/SampleScene.Run/PublicAPI.Shipped.txt` and `.Unshipped.txt`,
  `src/Economicon.Host/PublicAPI.Unshipped.txt` changed (the declared public API): the declared surface of the
  sample's presentation assembly, its program's entry point and report, and the view's tick constants the host
  test reads (T3, T4, T5).
- `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed (the declared public API): the new
  `InputBindings.TryKey`, the engine's answer to which key a pack bound an action to (T6's decision above).
- Not a guard-scan note but worth recording: `tests/Economicon.Quality.Tests/SampleSceneContentTests.cs` was
  rewritten in T4, because its old expectations predated the scene's second pack and the program's command line,
  and its modded case had named the data pack by name, which no test but the pack's own may do.

No test was removed, skipped, renamed to dodge a failure or loosened, no budget was raised and no suppression
was added on this branch; round 2 checked the whole diff for it.

### Parked questions

None. Q1 (what the quick check should do when the PC is busy with a game) was answered by the owner and is on
`main`; Q2 (whether the sample program may hold the engine's reader for look settings) was decided by the
orchestrator under the owner's 2026-12-15 rule and is recorded as A1 above, marked for his review.

### Follow-ups (none a task; recorded in progress.md)

- No engine-supplied registration of the material def type exists, so the sample's program carries the
  generated metadata. When the engine ships it, A1's exception can be deleted.
- `--window --press` is accepted and the press silently ignored, while the parser refuses other bad
  combinations; a repeated option silently takes its last value (`--variant base --variant modded` -> modded).
- The data mod's replacement font is linked into its pack at build time from `testmods/`, so no font file is
  tracked under `samples/` and the mod pack is not self-contained on disk.
- `ContentRootsFor` and `LoadOrderFor` hard-code the four pack roots, so a new pack root needs a C# edit. Mod
  discovery is Scope *Out* here and is the feature that rewrites them.
- The capture report carries only the last frame's `frameTimeMilliseconds`, with no median, p99 or maximum, so
  this goal's output cannot show a frame-time distribution; `m4-frame-bench` owns that.
- `SampleScenePublicationTests` re-implements `PlaceOf` as `PlaceOn` for deliberate independence, and
  `WhereTheTickIsInked` reads a fixed band of rows because a test cannot ask a pack's face how tall its line is;
  both can drift silently.
- The two scenarios and the window's world builder each carry the figure count (8) separately, with nothing
  tying them together. A def the scene reads for its figure count would.
- `catch (UnauthorizedAccessException)` in the program has no test of its own: with the pre-run refusal in
  place, no portable test can reach it (an ACL-denied target cannot be set up on all three OSes and a skipped
  test fails the check). A capture to `C:/Windows/System32` shows it is reached in practice.
- A capture path with a character the file system refuses draws the whole scene before failing at the write
  (right code and message, but the pre-run refusal cannot see it); a path whose folder does not exist still
  succeeds, the save creating the parent (pre-existing and deliberate).
- One capture in five at `2560x1440 --tick 2` exited 1 with the tick's text still missing after the 30 s
  readiness wait, on a PC other programs were loading heavily. Nothing in CI reaches it (the gate's captures are
  small), but that wait is wall-clock.
- `Economicon.Cli.Tests/HelpAgreesWithTheBinaryTests.Help_AdvertisesOneFormatForEveryWriterTheEngineHas` took
  5.5 s against the 3 s fast-test limit on a cold build in a fresh worktree, and well under on a warm one. It
  belongs to no task here, but it can make a fresh clone red by itself.
- The engine text fix T4 and T7 found argues for a headless text-settling check in the UI tests, so the next
  one of these does not need a 2560x1440 capture to catch.
- `CommittedPackTests.Manifests()` scans the whole worktree for `pack.json`, skipping only `/bin/` and
  `/obj/`, so any build output or scratch copy left under the repo makes those tests red with a duplicate pack
  ID. Skipping what the repo ignores would make them say what they mean. Pre-existing and untouched here.

### The checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` at `36c2a7b4`, the commit the second review read, run alone
  on this PC: **GREEN in 1,099.6s** (build 53.0s, tests 1,033.5s, guard scan 13.1s), with the seven notes above.
- After that, `origin/main` was merged into the branch to pick up `3e481f34`, the fix for an art-load test
  this goal does not touch that was failing CI (progress.md, 2026-12-22, *the merge with main*). On the merged
  head the gate went red four times on this PC and never on the goal's own code: three runs on a child
  `dotnet build --configuration Release` or a nested gate exceeding a fixed cap, and one on build output I had
  left at `tmp/timecheck`, which `CommittedPackTests` counts as a committed pack. Removing that folder fixed
  the pack tests; the cap failures fail the same way when run alone (Failed 3, Passed 8) while the owner is
  playing, with the CPU at 62%% and this session held below normal priority and off the game's cores. The caps
  were left alone: raising one is the owner's call. The branch touches none of them.
- The full gate on the merged head is green on CI instead, which is the same gate on a quiet machine:
  `.github/workflows/ci.yml:101` runs it with `Full = $true`, and both `check (windows-latest)` and
  `check (ubuntu-latest)` passed.
- Full-gate time before and after the goal, in the same worktree with nothing else running: `GREEN in 861.5s`
  at the commit before the last task, `GREEN in 1,032.6s` after it. The difference is the machine, not the
  work: the four cases this goal adds to the slow sweep take 0.30 s together in Release.
- `../tradegame-game`'s gate against this worktree, that repo on `main` at `ea0ed96` and clean before and
  after: **GREEN in 14.1s**, exit 0, with no file there changed and no commit made there. That it really built
  against this worktree: the game's engine library is byte for byte this worktree's build
  (MD5 `0e26600cd35ad9bb2e2a67eda9591a6a`, where the main checkout's is `5cf31e66cc811939a7fc1d597de461fc`).
- CI on the branch head (run 51115174425): six jobs green -- `check (windows-latest)`,
  `check (ubuntu-latest)`, `multi-peer (ubuntu-latest)`, `multi-peer (windows-latest)`, `native-aot` and
  `full-size-acceptance`. **Needs owner:** `check (macos-latest)` and `multi-peer (macos-latest)` were
  cancelled by the hosted queue after about nineteen minutes waiting, with no step started, on both runs of
  this branch; `compare-trails` then failed only for want of the trail the macOS job makes. Neither is a test
  result. `gh run rerun` is outside the set of `gh` commands an agent may run, so starting them again is
  yours; the push that finishes this goal starts a fresh run, which may get them a machine.
