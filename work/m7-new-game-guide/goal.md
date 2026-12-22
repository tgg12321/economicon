# New game guide: a starter project and the steps to build a game on the engine

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m7-sample-game
- **Repo:** economicon

## For the owner
**Name:** Starting a real game on the engine
**Summary:** A starter project and a step-by-step guide for beginning your own game: copy it, run it, and add the first good, rule and screen. Every step in the guide is run by the tests, so it cannot go out of date.
**You'll get:**
- A starter project that runs from the first minute
- A guide from empty folder to first screen
- Instructions agents can follow in your game project

## Why
Child 5 of the epic, and the owner's aim of 2026-12-22: "Id like this engine to be ready to use in a real project soon".

## Dependencies
`m7-idle-game`, `m6-mod-sdk`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **The starter works:** one command creates a new game folder outside the engine; it builds, passes its own check, and opens a window with one screen, one module and one pack.
- [ ] **The guide is run:** a test follows the guide's steps in order (add a def, a store and system, a command, a view model and screen, a bot, a save) and each code block in the guide is the code the test compiled.
- [ ] **The game's own repo is set up:** CI, checks, agent instructions and licence notes come with the starter, using the shared files the engine already provides.
- [ ] **Updating the engine** in a game is documented and tested from one engine version to a later one.
- [ ] **A map of the engine:** one page listing each subsystem, what it is for, where the idle game uses it and which `econ` command shows it.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the starter, its create command, the guide, the test that runs it, the subsystem page.

**Out:** a website; video; changing `tradegame-game`; publishing packages.

## Decisions already made
The *Decisions already made* of `work/m7-sample-game/goal.md` hold. The ones that shape this goal:
- The starter follows how `tradegame-game` uses the engine today, unless the mod kit's packages make a simpler way work; record the comparison.
- The starter carries no game design: neutral names and one placeholder of each thing.
- Plain words in the guide: its reader may be new to the engine.

## Approach
Read how `tradegame-game` is set up, build the starter with a failing create-and-build test, then write the guide step by step from what the test does.

## Performance
Creating and building the starter takes a few minutes at most in the gate; otherwise it runs in the slow tier.

## Moddability
The starter's content is a pack from the first minute, and the guide's last step adds a small mod to it.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** names, folder layout, how the guide's code and the test share one source.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- `docs/agents/` and `.claude/` are process files: put the starter's agent instructions in the starter's own folder.

## How the owner will check it
Follow the guide's first page: create a game folder and run it.
