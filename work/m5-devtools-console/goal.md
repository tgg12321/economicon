# Developer console: an in-game console, tunables and time controls on the engine's own UI

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** In-game console, tuning and speed
**Summary:** Press a key and developer tools open over the running game: a console to type commands, sliders for the game's tunable numbers, and controls to pause, step or speed up time. They are ordinary screens, so mods can restyle them.
**You'll get:**
- A console inside the running game
- Live tuning of any number a game marks as tunable
- Pause, single step and speed controls

## Why
Child 11 of the epic. It creates `Economicon.DevTools`, the home of the inspector, profiler, replay scrubber and modding mode that follow.

## Dependencies
`m5-layout-files`, `m5-keyboard-text-entry`, `m5-ui-control` for the driven test; commands, tunables and the control API are on `main`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **The tools open over a running screen** on a rebindable key in development builds, and a release build has neither the key nor the assembly loaded.
- [ ] **One registry.** The console runs control API methods and commands modules register through `IModule`, and the control API runs the same entries. A test runs one of each from both sides, `TestMod`'s command included, with results, errors, history and completion by name shown.
- [ ] **Tunables.** A panel lists each tunable with type, range and value; a change is submitted as a command, applied at the next tick, recorded in the command log and replayed to the same hash. An out-of-range value is refused with the reason.
- [ ] **Time controls.** Pause, step one tick and speeds 1 to 5 go through the host's own controls and work while paused.
- [ ] **Driven by widget ID.** A test drives every tool through `m5-ui-control` without graphics.
- [ ] **Restyled by a data mod:** the tools' screens and theme are an engine pack, and a test pack changes both.
- [ ] The tools allocate 0 bytes per frame closed, and 0 bytes per warmed frame open with the console running one command per frame.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** `Economicon.DevTools` with its pack, tests and declared API; the overlay; the console and registry; the tunables panel; time controls.

**Out:** inspector, plots, profiler (`m5-inspector-profiler`); replay scrubber; the release-build switch and reloading (`m5-mod-dev-mode`); a new `econ` verb.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- `Economicon.DevTools` references the UI, renderer, platform and game host; the host never references it. The game's program adds the tools. This is the epic's section 3 proposal: log it as "Owner review:".
- Anything that changes the world is a command, so replays stay faithful.
- The tools are screens in a pack the engine ships, with a plain theme. The pack has its own ID (for example `economicon.devtools`): `engine` is reserved, so no pack can use it.

## Approach
Registry first, headless, with the control API moved onto it; then the overlay and console screen, tunables, time controls, and the mod proofs.

## Performance
| Scenario | Budget |
|----------|--------|
| Open over `table-load`, one console command per frame | 99th percentile <= 6.9 ms, no frame over 13.9 ms; 0 bytes per frame |
| Closed | 0 bytes per frame; at most 0.05 ms added to the median |

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
`TestMod` registers a console command and a tunable through its module and both appear in the tools; a data mod restyles them; no engine file names the mod.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** command syntax, history length, completion, the default key, what counts as a development build, the panel layout.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- Moving the control API onto the registry must not change any existing method's name or answer: its tests stay as they are.

## How the owner will check it
Run the sample in a development build, press the key from the summary, type a command and change a tunable.
