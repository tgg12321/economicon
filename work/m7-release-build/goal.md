# Release builds: the idle game as a download for Windows, Linux and macOS

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m7-sample-game
- **Repo:** economicon

## For the owner
**Name:** Downloads for three systems
**Summary:** The idle game packed the way a finished game ships: one folder per system that runs without installing anything else. Every change builds and starts all three, so you always know a release would work.
**You'll get:**
- A ready-to-run folder for Windows, Linux and Mac
- Checked automatically that each one starts and plays
- A packing step your own game can reuse

## Why
Child 4 of the epic. The engine is ready for a real project only when a game built on it can leave the developer's PC.

## Dependencies
`m7-idle-game`; the mod item waits on `m7-idle-mods`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Three builds from CI**, each self-contained, with the native libraries, the base pack and the licences of everything inside; uploaded as CI artifacts, not published.
- [ ] **Each one runs.** On each system CI unpacks the build in an empty folder on a machine step without the .NET SDK on its path, starts it, plays through the control API, saves, restarts and loads.
- [ ] **Mods work in it:** the release build loads the data mod and the C# mod from a mods folder.
- [ ] **Native build checked:** the NativeAOT build of the headless game gives the same hashes as the normal one.
- [ ] **Reusable:** the packing step takes a game project and works on a second small project in a test, with nothing idle-game-specific in it.
- [ ] No build contains a path, name or file from the machine that made it, and debug symbols are kept as a separate artifact.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the packing script or targets, licence collection, CI jobs, the start-and-play check.

**Out:** code signing, notarization, installers, stores, automatic updates, publishing a release.

## Decisions already made
The *Decisions already made* of `work/m7-sample-game/goal.md` hold. The ones that shape this goal:
- The desktop build is JIT, because C# mods need it (design section 7); NativeAOT stays checked for the headless game.
- macOS is ARM64, matching CI.
- Unsigned builds show a warning on macOS and Windows: note it in the readme.

## Approach
Windows first, end to end through the start-and-play check, then Linux and macOS, then the reuse test. Compare plain folder, single file and trimmed output, and record sizes and why.

## Performance
Report size and start time of each build; no budget yet.

## Moddability
The mods folder item above.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** archive format, folder layout, names, whether files are ready-compiled.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- The workflow files are a CI change agents may make with a reason; process scripts are not. Put the packing step outside `scripts/` if it would otherwise need the owner.
- CI minutes: run the full three-system packing on `main` and nightly if it adds more than a few minutes per push.

## How the owner will check it
Download the Windows build from the CI run, unpack it anywhere and start it.
