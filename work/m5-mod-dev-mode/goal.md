# Mod-development mode: developer tools and live reload in a release build

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** A modding mode players can switch on
**Summary:** A switch in the finished game that turns on the developer tools and live reloading. A modder edits a screen, a style, a text or a game value, saves the file, and sees it change in the running game within a second.
**You'll get:**
- Modders see their changes without restarting
- A mistake keeps the old version and says what is wrong
- No cost at all when switched off

## Why
Child 14 of the epic, and design section 9's promise that modders get the same tools as the engine's authors.

## Dependencies
`m5-devtools-console`, `m5-layout-files`, `m5-themes-text`, `m5-sample-screen` for the test screen; M3's hot reload is on `main`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **The switch** works by launch option and by a public API a game's settings can call, in a release desktop build.
- [ ] **Off means absent.** A test on the release build shows no developer-tools assembly loaded, no file watcher, and 0 bytes per frame added.
- [ ] **Screens, themes and text reload live:** saving each in an unpacked pack folder shows the change within 1 second, and focus, scroll position and typed text survive where the widget still exists.
- [ ] **Game values reload** through M3's hot reload, now reaching the game host, at a tick boundary and within M3's rules; a refused reload shows M3's reason.
- [ ] **A mistake is safe.** An edit with an error keeps the old content and shows pack, file and line in the tools and the log; fixing it clears the message.
- [ ] **Editors' habits are handled:** a save that writes in several steps, a rename over the old file and many files at once give one reload with complete files.
- [ ] A data mod's layout edited live is the test pack, on all three systems in CI.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the switch; loading the tools on demand; the watcher; presentation-side reload; M3's reload in the host; showing errors.

**Out:** reloading textures, fonts, meshes or C# code; editing files from inside the game; multiplayer sessions.

## Decisions already made
The *Decisions already made* of `work/m5-game-ui-tools/goal.md` hold. The ones that shape this goal:
- Presentation reload needs no tick-boundary swap; def reload goes through M3's path unchanged.
- Never load a half-written file: read, validate fully off the frame thread, then swap.

## Approach
The switch and the off-proof first, then text, themes and layouts, then defs through the host, then the save patterns.

## Performance
| Scenario | Budget |
|----------|--------|
| Editing a layout, a theme and a text file while the sample screen runs | visible within 1 s; no frame over 13.9 ms |
| Mode off | no watcher; 0 bytes per frame |

Measured now: allocation tests, every count, and small functional runs of the scene in the test suite. **Held
until the owner lifts the 2026-12-22 pause on heavy performance runs:** each timing on his PC and each baseline.
Those go in the last task, blocked with that reason; they are never run early and never counted as passed. The goal
can merge without them when everything else is done, and its summary lists them as open with command and budget.

## Moddability
This goal is for modders; the live-edited data mod proves it.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the option's name, how long to wait for a save to settle, what state survives a reload beyond the list above.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- File-change events differ per system and can be lost: also compare file times when an event burst ends.
- The tools must publish under NativeAOT without warnings since they ship in release builds.

## How the owner will check it
Start the release build with the option from the summary, edit a colour in the sample pack, save, and watch it change.
