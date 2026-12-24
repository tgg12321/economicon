# Fullscreen and saved player settings

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-23, drafted by Claude; the owner approved adding it the same day ("Yes go ahead", to sound, fullscreen with saved settings, and crash reports) and reviews decisions after the fact
- **Parent:** none
- **Repo:** economicon

## For the owner
**Name:** Fullscreen and saved settings
**Summary:** A game can fill the screen and remember how each player likes it. Window mode, interface size, language, volume and changed keys are all still there the next time they start the game.
**You'll get:**
- Fullscreen and back again while the game runs
- Player settings that survive a restart
- Your own settings, and a mod's, saved the same way
- A damaged settings file never stops the game

## Why
The host only opens an ordinary window, and the M5 epic left saving settings out until a game needs it. Every real game does.

## Dependencies
The platform layer, input bindings, UI scale and the game host are on `main`. `m5-themes-text` for the language setting,
`engine-audio` for volumes, `m5-layout-files` for the example settings screen: only the tasks that need them wait.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Window modes.** Windowed, borderless fullscreen and maximized can be chosen at start and changed while running, on a chosen display, from code and through the host. Leaving fullscreen restores the window's earlier size and place.
- [ ] **Nothing breaks on a change.** Drawing, input positions, interface scale and screenshots are right after each change, on a scaled display too, and the simulation does not stop.
- [ ] **A display that goes away** leaves the window visible on one that remains, and a saved place that is off every screen is not used.
- [ ] **Settings are declared.** The engine, a game and a mod each declare settings with a namespaced ID, type, default and range. A value set through the API reaches whoever uses it without a restart where that is possible, and says so where it is not.
- [ ] **They survive a restart.** Window mode, display, interface scale and changed key bindings are saved in the player's own folder for that game and are in force on the next start; language and volumes join when their goals are on `main`.
- [ ] **A bad file never stops the game.** A damaged, partly written, newer or out-of-range file falls back per setting to its default, keeps the old file beside it and logs why. A crash during saving leaves the previous file whole.
- [ ] **A missing mod's settings are kept,** and are in force again when the mod returns.
- [ ] **Never in the simulation.** Two runs with different player settings give the same state hash; a setting that would change the world is not declared here but is a tunable or a command.
- [ ] **Agents can see and set them:** list, read, change and reset as JSON through `econ` or the control API, with a clear error for an unknown ID or a bad value.
- [ ] **An example settings screen** from a layout file changes each kind of setting (this item may land last).
- [ ] The full check is green on all three systems, and `tradegame-game`'s check passes unchanged.

## Scope
**In:** window modes and display choice; the player's folder; the settings registry, file and versioning; engine settings; saved rebinding on top of pack bindings; the JSON commands; the example screen.

**Out:** exclusive fullscreen with a changed screen resolution, HDR, more than one window, cloud saves, per-save settings, choosing the graphics driver (`gpu-driver-choice`), the look of a real game's options screen.

## Decisions already made
- Borderless fullscreen at the desktop's own resolution, because switching away from it is instant and it needs no mode change.
- A player's changed key wins over every pack; packs still supply the defaults, and a reset returns to them.
- The player's folder comes from the platform layer, never the program's own folder, and tests always use a folder of their own.

## Approach
The registry and file first, headless; then window modes against SDL with hidden windows in tests; then engine settings
and bindings, the commands, the mod proofs and the screen. **Rejected:** settings as pack defs, because the player's
choices are not content and must not change the content fingerprint.

## Performance
| Scenario | Budget |
|----------|--------|
| Reading a setting in a frame | 0 bytes; no lookup by text |
| Saving after a change | written off the frame thread; no frame over 13.9 ms because of it |
| Changing window mode | the picture is right within 1 second; those frames are exempt from the frame limit |

Measured now: allocation tests, every count, and small functional runs in the test suite. Timings on the owner's PC go
in the last task, blocked with "waits on a quiet window the orchestrator arranges"; they are never run early and never
counted as passed. The goal can merge without them when everything else is done, and its summary lists them as open with
command and budget.

## Moddability
A mod declares its own settings through its module and they are saved, listed and reset like the engine's. A data mod changes default key bindings as today.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the file's format and name, how writes are batched, the setting types, how a change is announced, command names.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other open
choice take the recommended option and log it as an assumption headed "Owner review:" (owner, 2026-12-22: "if you hit
blockers just go with your recommendation").

## Risks and unknowns
- Fullscreen differs between Windows, macOS spaces and Linux window managers, and CI has virtual displays: say in the summary what was only checked on Windows.
- Tests must never put a window over what the owner is doing: hidden or unfocusable windows only. A visible fullscreen check waits for the owner.

## How the owner will check it
Run the sample, switch to fullscreen, change the interface size, close it and start it again.
