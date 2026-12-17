# An example consumer: a small, mechanic-free program inside this repo that uses only the public API end to end (content packs, world and schedule, commands, ticks, save and load, replay, queries, an offscreen frame, text and injected input), run headless on CI

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-14, drafted by Claude under the owner's approval of 2026-12-14 (relayed by the orchestrator; he reviews decisions after the fact), from the 2026-12-13 engine audit, finding 7 ("no integrated consumer") and its priorities 3 and 4. Named without a milestone prefix because it spans M2 to M4, as `bench-ab` and `build-modes` do, and without "game" because it holds no gameplay
- **Parent:** none (cross-cutting). Related: the M4 epic's `m4-sample` and the M7 sample game (see *Scope*, *Out*)
- **Repo:** economicon

## For the owner
**Name:** Test program using the whole engine
**Summary:** A small program in the engine's own repo uses the engine only the way a real game would: it loads content, runs the world, gives orders, saves, loads, replays and draws a picture with text. It has no gameplay. Every change is checked by running it on all three systems.
**You'll get:**
- Proof the engine's parts work together, not just one by one
- A break in how a game uses the engine caught before the game sees it
- The same result on Windows, Mac and Linux, checked on every change
- Your trading game left exactly as it is

## Why
Every engine goal so far proves its own part through its own tests, and `tradegame-game` still uses only a
sliver of the engine (Core). The audit found no program that strings the public pieces together the way a
game will: load packs, build a world from them, register modules, take commands through a session, tick,
save, load, replay, query, publish and draw. Gaps between the parts (a type that is internal where a game
needs it, two parts that disagree on an ID, a save that cannot carry what a session holds) only show up
there. The M4 sample comes late (after the game host, meshes and text) and the M7 sample game has a design of
its own; this goal is the small, mechanic-free harness that can run as soon as the parts it uses have merged,
and that CI runs on every change.

## Done when
- [ ] **A game's shape, outside the solution.** A program (proposed `samples/ExampleConsumer/`, agents may
      choose the folder) built the way `tradegame-game` is: its own build props that find the engine root and
      import `quality/Economicon.props`, project references to engine projects only, not listed in
      `Economicon.slnx`, its own test project. A test reads its project files and fails on any reference to a
      test project, on any `InternalsVisibleTo` an engine assembly grants it, and on reflection over
      non-public engine members. Its sim assembly is tier L and builds clean under the determinism analyzers.
- [ ] **No gameplay.** Its content is the synthetic `samples/SampleBasePack` (defs that "mean nothing",
      loaded as the first pack) and `samples/SampleDataMod` as a mod, plus at most one generated test image
      and one font file for drawing; its one module keeps, per entity, a number advanced each tick by values
      read from its def, and its one command changes which def an entity uses. Nothing is named or tuned as a
      game would be; anything beyond this that seems to need a gameplay choice is parked for the owner.
- [ ] **Content to world.** The program loads both packs through the public pack and def calls, builds a world
      from the database (as `m3-world-content` provides), registers its module, store, system and command
      through the public module API, and creates entities from the defs. The mod's patch shows in the run: a
      test compares a run with and without the mod and finds exactly the patched def's entities different.
- [ ] **Commands, ticks, save, load, replay.** Through a loopback play session it submits a scripted list of
      commands over at least 200 ticks; saves at tick 100 (the save file of `m2-saves`), loads that save into a
      new process-local world and runs both to tick 200 with equal state hashes at every tick; writes the
      run's replay and plays it back with every checkpoint compared (the public replay call, checking its own
      verdict). A save or replay with the mod removed is refused with the missing pack named.
- [ ] **Queries.** It reads its own store and entities through the public query API of `m2-queries-watches`
      and writes a bounded JSON report; `econ inspect` (or the control API) answers the same query over the
      example's world with the same values.
- [ ] **A frame with text, and input.** Offscreen, it publishes its entities (`m4-publication`), draws one
      sprite per entity with the pack image (`m4-pack-art`) and a line of text with the pack font (`m4-text`)
      through the public renderer, and reads back the target: a pixel test finds each sprite and the text's
      bounding box where expected. An injected key bound through a pack binding becomes the example's command
      at the next tick (`m4-platform-input`), and the frame after shows its effect.
- [ ] **CI headless, three systems.** A CI job on Windows, Linux and macOS builds and runs the example headless
      to completion, exits 0, uploads its JSON report and PNG, and fails if the final state hash differs
      between the three systems or from the recorded value. Drawing follows the arrangement `m4-gpu-spike` and
      `m4-render-core` already use per runner (no new way to leave a check out). A slow-tier test also builds
      and runs it, so the full local check covers it.
- [ ] **Steady and allocation-free.** After warm-up the example's tick loop and frame loop allocate 0 bytes
      (allocation tests); `tradegame-game` is untouched (`git diff` of that repo is empty at finish).

## Scope
**In:** the example program, its one module, its test project, the CI job, the report; small public API
additions the example proves are missing (each with a test and a public API file entry, and listed in the
summary as "found by the example").

**Out:**
- Any gameplay, theme, names or balance; changes to `SampleBasePack`'s meaning.
- The game host, its frame thread and windowed play (`m4-game-host`); the example drives frames itself,
  offscreen.
- The M4 sample's meshes, materials, input-latency test and per-OS reference images (`m4-sample`,
  `m4-sample-ci`), and the M7 sample game.
- Floating-point (tier A) state; the audit's finding 6 (no public path for tier A stores) stays its own
  follow-up.
- Multi-peer runs (`m2-multi-peer-checks`), diff and bisect (`m2-diff-bisect`), the control API's network
  server (`m2-control-api`).
- `tradegame-game` in any way.

## Decisions already made
- Games use only the engine's public API (CLAUDE.md); the base game is the first pack (moddability rule).
- Tier L state is identical on every OS and CPU (design §5), so a cross-OS hash compare is a fair check.
- Budgets: §9's zero allocation per tick and per frame; no new time budget (see *Performance*).

## Approach
1. Build the skeleton the way a game repo is laid out and add the reference test first.
2. Add each stage (content, world, session, save, replay, query, frame, input) as its own task, each with
   its test and an end-to-end run, in the order the dependencies merge.
3. Where the public API cannot do what the example needs, add the smallest public member with a test, or
   park it if it is a design trade-off. Never reach into internals.
**Rejected:** extending `tradegame-game` (the owner keeps it unchanged); a test-only harness inside an engine
test project (it would see internals and would not prove the game's shape).

## Performance
| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| the example's tick loop and frame loop after warm-up | 0 bytes per tick and per frame | §9 (allocation) |

No time budget: the engine's own scenarios carry the speed budgets, and CI runners are not the owner's PC.
The run's wall time is reported, not judged.

## Moddability
The example is the proof: its content is a pack, a mod patches it, and its logic uses the public module API a
mod would use. The with-and-without-mod test is the mod test.

## Visibility
The JSON report (packs, tick count, final hash, store values within a limit, the replay verdict, the save and
load result, the frame report, the readback PNG path); its world answers `econ inspect`.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the folder and project names; the module's arithmetic
within *No gameplay*; the scripted command list; the test image and font (a free licence compatible with
AGPL, or a generated image); the report's shape; how the CI job compares hashes; small public API additions.
**Owner decides (park in questions.md):** any gameplay or content meaning; any package; loosening any budget
or check; process files; how this relates to the M4 sample (Q1 below).

**To park at planning, Q1: Should the later M4 sample grow out of this example?** The epic's `m4-sample` also
builds a small program with a base pack, tier L modules and a host. Choices: (a, recommended) the M4 sample
starts from this example and adds the host, meshes and the mod's art changes, so there is one consumer to
keep green; (b) the two stay separate, which costs a second program to maintain. Until answered, this goal
goes on and leaves the M4 sample's plan untouched.

## Owner files this goal may change
None. CI workflow changes are the agents' with a reason (workflow doc).

## Dependencies and blocked work
- **On `main` now:** M1; `m2-binary-format`, `m2-commands-events`, `m2-play-sessions`, `m2-replays`,
  `m2-snapshots`, `m2-run-reports`; `m3-content-packs`, `m3-defs-binding`, `m3-defs-database`,
  `m3-inheritance-patching`, `m3-pack-dependency-versions`, `m3-rules-compile`; `m4-gpu-spike`,
  `m4-platform-input`, `m4-render-core`, `m4-publication`.
- **Starts after these merge:**
  - `m2-saves` (approved, not started): the save file and load;
  - `m2-queries-watches` (in progress): the query API and `econ inspect`;
  - `m3-world-content` (in progress): a world built from the defs database;
  - `m3-fingerprint` and `m3-schema-session-checks` (in progress): saves and replays that name their packs;
  - `m4-pack-art` (in progress): the image from the pack;
  - `m4-text` (in progress): text from the pack font.
- **Not needed, used if merged first:** `m4-frame-pacing`, `m2-invariants-bundles`.
- **Waiting on this goal:** nothing formally; `m4-sample` if the owner picks (a) in Q1.

## Risks and unknowns
- **Missing public API** is the likely finding; it may grow the goal. Past half the planned tasks again, only
  a *Done when* item that is not met earns a task (workflow doc).
- **Rendering on CI runners** inherits the existing per-OS limits (macOS drawing held out of the gate); the
  hash, save and replay stages still run everywhere.
- **Dependencies may ship different names** than guessed here; follow what merged.

## How the owner will check it
1. GitHub Actions on the branch: the example job green on all three systems, with its report and picture as
   downloads.
2. `pwsh scripts/check.ps1 -Full`: green.
3. Open the uploaded picture: one small image per entity and a line of text.
