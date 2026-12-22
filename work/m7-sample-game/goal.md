# M7 sample game: a simple idle game that uses every part of the engine

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-22, drafted by Claude from the owner's direction of 2026-12-22 ("just pick something simple that will test every part of our engine. Like an idle game"; "I approve them all, let's go with your recommendations")
- **Repo:** economicon

## For the owner
**Name:** A small idle game on the engine
**Summary:** A simple idle game: workshops turn materials into goods, goods sell for coins, and coins buy more workshops and upgrades. It is small on purpose, uses every part of the engine, and shows the engine is ready for a real project.
**You'll get:**
- A game you can start and play on Windows, Linux and Mac
- Progress that carries on for the time you were away
- Mods that add to the game, with and without code
- A guide for starting your own game on the engine
**Parts:**
- `m7-idle-rules`: The game's rules, without a window
- `m7-idle-game`: The window, screens and saves
- `m7-idle-mods`: Two mods for the idle game
- `m7-release-build`: Downloads for three systems
- `m7-new-game-guide`: Starting a real game on the engine
- `m7-acceptance`: Long runs and the full proof

## Why
Every subsystem has its own synthetic tests, but no program uses them all together the way a game does. Design
§13 defines M7 as that program ("a small trading/strategy sample using every subsystem, shipped as a base pack
plus modules (the engine's integration test)"). On 2026-12-22 the owner chose a simple idle game for it, and
wants the engine ready for a real project soon.

## Done when
- [ ] The six child goals are merged and CI on `main` is green on all three systems and the NativeAOT job.
- [ ] **Playable on three systems:** the release build starts, plays, saves, closes and carries on from the save on
      Windows, Linux and macOS (driven by widget ID in CI, and once by hand on the owner's PC).
- [ ] **Every subsystem is used.** A table in the sample's README names each engine subsystem of design §3 with
      the place the game uses it; a test fails when a public engine assembly is not referenced or listed there
      with a reason.
- [ ] **Soak bots pass invariants:** bots play for 1,000,000 ticks over 16 seeds with every invariant on.
- [ ] **Holds the section 9 targets** at the sizes in *Performance*. [waits: the owner lifting the performance pause]
- [ ] **A mod changes it:** a data mod and a C# mod each change the game with no game file edited.
- [ ] The game uses only the engine's public API.

## Scope
**In:** the game under `samples/`, its base pack, modules, screens, mods, release packaging and the guide.
**Out:** depth, story, art beyond simple shapes and free-licence images, audio (the engine has none), online
play, achievements, stores or accounts, balancing beyond "the bots can always progress"; anything in
`tradegame-game`.

## Decisions already made
- An idle game, simple, testing every part of the engine (owner, 2026-12-22). The details below are Claude's
  picks under that direction and are logged as "Owner review:" in `m7-idle-rules`.
- The base game is the first pack; its rules use the same module API as a mod.
- All sim state is tier L, so the game could be played by several machines later.
- Time away is caught up by running the missed ticks, never by a shortcut formula, so the result is the same as
  having stayed.

## Performance
| Scenario | Budget |
|----------|--------|
| A normal game (up to 1,000 workshops) in the window at 1440p | 144 fps, no hitches (§9) |
| The large save (100,000 workshops) at top speed | §9's tick budget; 0 bytes per tick and per frame |
| Catching up 8 hours away in a normal game | reported first; a budget is set by `m7-acceptance` from the measurement |

Timing runs on the owner's PC wait until the owner lifts the pause (2026-12-22). Allocation tests do not wait.

## Moddability
All goods, workshops, recipes, upgrades, text, screens and themes are pack data. `m7-idle-mods` proves it.

## Breakdown
1. `m7-idle-rules` (feature): base pack, modules, commands, bots, headless scenarios. Needs nothing beyond `main`.
2. `m7-idle-game` (feature): the windowed program, screens, saves, settings, time away. Depends on 1,
   `m5-layout-files`, `m5-widgets`, `m5-charts`, `m5-data-binding`.
3. `m7-idle-mods` (feature): a data mod and a C# mod. Depends on 1 and `m6-code-fingerprint`; its screen on 2.
4. `m7-release-build` (feature): self-contained builds for three systems from CI. Depends on 2.
5. `m7-new-game-guide` (feature): a starter project and guide for a new game repo. Depends on `m6-mod-sdk` and 2.
6. `m7-acceptance` (feature): soaks, budgets, the whole proof. Depends on all of the above and `m5-acceptance`.
