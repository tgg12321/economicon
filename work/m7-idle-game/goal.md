# The idle game in a window: screens, saves and time away

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m7-sample-game
- **Repo:** economicon

## For the owner
**Name:** The window, screens and saves
**Summary:** The idle game becomes something you can sit down and play: a window with screens for workshops, the market and upgrades, saves you can come back to, and progress for the time you were away.
**You'll get:**
- A small game you can start and play
- Save, close, and pick up where you left off
- Progress for the time you were away, with a summary

## Why
Child 2 of the epic. It is the first real program to use the engine's window, input, UI, saves and game host together, so it shows what a game author will meet.

## Dependencies
`m7-idle-rules`, `m5-layout-files`, `m5-widgets`, `m5-charts`, `m5-data-binding`, `m5-ui-control` for the driven test.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Playable by hand:** from a new game to the first restart using only the window, by mouse alone and by keyboard alone.
- [ ] **Screens:** workshops, market with a price chart, upgrades, and settings (interface size, window size, rebinding keys), each from the base pack's layout, theme and text files.
- [ ] **Drawn world:** a simple view of the workshops made with the engine's sprites and meshes, so the renderer is used beyond the UI.
- [ ] **Saves:** automatic and by hand, several slots, without stopping a frame. A test kills the program during a save and the previous save still loads. A damaged save is refused with a readable message.
- [ ] **Time away:** on load, missed time is run as ticks off the frame thread with progress shown and a way to stop; the result equals having played those ticks, checked by hash. Time away is capped, and a clock set backward gives nothing.
- [ ] **Settings survive a restart** of the program and are not part of the save's state hash.
- [ ] **Agents can play it:** a CI test on all three systems starts it hidden with `--control`, buys, upgrades, saves, restarts the program, loads and continues, all by widget ID.
- [ ] A warmed frame allocates 0 bytes on every screen. The game uses only the engine's public API.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the program, view models, screens, theme, text, icons and shapes, saving, settings storage, time away, the driven test.

**Out:** new mechanics (`m7-idle-rules` owns them); sound; art beyond simple shapes and free-licence images; mods; packaging.

## Decisions already made
The *Decisions already made* of `work/m7-sample-game/goal.md` hold. The ones that shape this goal:
- The wall clock is read only outside the sim: time away becomes a number of ticks, submitted as a recorded command or run setting, so replays stay exact.
- All art made here is AGPL-compatible or CC0, with its source noted.
- A gap in the engine is fixed in the engine with its own test, then used here.

## Approach
A window with one screen and one button first, then each screen with its driven test, then saves, settings and time away.

## Performance
| Scenario | Budget |
|----------|--------|
| A normal game (up to 1,000 workshops) at 2560x1440 | 99th percentile <= 6.9 ms, no frame over 13.9 ms, 0 bytes per frame |
| Autosave during play | no frame over 13.9 ms |

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
Every screen, colour, text and image is pack data; `m7-idle-mods` proves it from outside.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** screen layout, plain wording, colours, slot count, autosave interval, the time-away cap, where settings and saves live per system.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- Settings storage does not exist in the engine: add the smallest public piece a game needs, not a settings framework.
- The caught-up time could be long on a slow machine: measure early at small size and keep the way to stop.

## How the owner will check it
Start it with the command in the summary and play for ten minutes; close it, wait, and open it again.
