# Idle game rules: the whole game playable without a window

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the owner's direction of 2026-12-22
- **Parent:** m7-sample-game
- **Repo:** economicon

## For the owner
**Name:** The idle game's rules
**Summary:** The idle game itself, before it has a window: workshops make goods, goods sell for coins, coins buy workshops and upgrades. Bots play it to prove it always moves forward and gives the same result on every machine.
**You'll get:**
- A complete small game that bots can play from start to finish
- Every price, recipe and upgrade in files a mod can change
- The same result on every machine, every time

## Why
The first child of `m7-sample-game`. Everything it needs is on `main`, so it can be built while the UI milestone
is still going, and it is the first program to use the sim, content, rules, commands, saves and tools together
as a game does.

## The game
Claude's picks under the owner's "just pick something simple"; the plan logs them once as "Owner review:".
- **Goods** in a short chain: a raw material, a part made from it, and a finished item made from the part.
- **Workshops** each run one recipe: take inputs from the shared store, work for some ticks, add the output. A
  workshop without its inputs waits.
- **Market:** each good has a price that falls as it is sold and recovers over time, with a small seeded random
  drift inside fixed limits.
- **Spending:** coins buy another workshop (each costs more than the last) or an upgrade (faster work, more
  output, better price).
- **Auto-sell** per good, on or off, so the game runs when nobody is playing.
- **Restart:** once enough has been earned, start over with a permanent bonus.

## Done when
- [ ] `econ run` plays a shipped scenario from an empty start through a restart with scripted commands, and the
      report shows coins, stock and workshops over time.
- [ ] Every good, recipe, workshop kind, upgrade, price limit and cost curve is a def or a rule in the base pack;
      a test pack changes, adds and removes one of each and the run shows it.
- [ ] Player actions are commands (buy, upgrade, sell, auto-sell, restart); each invalid one is refused with a
      rejection event and changes nothing (a test each).
- [ ] The same seed gives the same state hash at 1, 2, 8 and 32 threads, on all three systems, from JIT and
      native builds, when replayed, and between two in-process peers.
- [ ] A save in the middle loads and continues to the same hash as the run that never stopped.
- [ ] **Bots** (a greedy one and a random one) play 100,000 ticks on 4 seeds in the slow tests with invariants
      on: nothing negative, no overflow, goods and coins fully accounted for, and the greedy bot always reaches a
      restart. The 1,000,000-tick soak belongs to `m7-acceptance`.
- [ ] A tick allocates 0 bytes after warm-up, with 1,000 and with 100,000 workshops.
- [ ] Missed time is caught up by running ticks in bounded slices with progress reported, and gives the same hash
      as playing them live.
- [ ] A test shows the game's assemblies use only the engine's public API.

## Scope
**In:** the base pack, the modules, commands, bots, invariants, metrics, scenarios and tests, under `samples/`.
**Out:** any window, screen or art (`m7-idle-game`); mods (`m7-idle-mods`); more mechanics than *The game* lists;
balance beyond the bots' check; timing runs.

## Decisions already made
- Tier L throughout: `long` for coins and counts, `Fixed64` for prices and rates (§5).
- Workshops are entities and are worked in parallel jobs, so the job system and ordered reductions are used.
- The rules layer holds what it can express (upgrade effects, conditions); modules hold the rest.
- Large numbers stay in `long`: the cost and income curves are bounded by data so that the greedy bot cannot reach
  overflow within the soak, and overflow stays an invariant failure.

## Approach
One slice at a time, each playable: one good and one workshop, then the chain, market, spending, restart. **Rejected:**
extending `samples/SampleBasePack` (it is synthetic test content other goals rely on).

## Performance
0 bytes per tick after warm-up. The large save is registered as a benchmark scenario; its timing run on the
owner's PC is a separate, last task that stays blocked until the owner lifts the performance pause, and the goal
can merge without it.

## Moddability
The base game is a pack and a module list like any mod's; the test pack above proves it.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** plain names for goods and workshops, numbers, curves, tick
rate, bot logic, file layout. Keep to *The game*; add no mechanic.
**Owner decides:** the theme and mechanics, reviewed after the fact (owner, 2026-12-22: "I will revisit the
decision later on"). Where the public API falls short, add the smallest public member with a test and list it in
the summary.

## Risks and unknowns
An idle game's numbers grow quickly: settle the curves against `long` in the first tasks, with the greedy bot.

## Dependencies
None beyond `main`.

## How the owner will check it
`econ run` on the shipped scenario; the report shows a full game from empty start to restart.
