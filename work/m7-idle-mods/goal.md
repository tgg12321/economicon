# Two mods for the idle game: one with data only, one with code

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; the owner approved the epic's children together on 2026-12-22 ("I approve them all, let's go with your recommendations") and reviews decisions after the fact
- **Parent:** m7-sample-game
- **Repo:** economicon

## For the owner
**Name:** Two mods for the idle game
**Summary:** Two small example mods for the idle game. One adds a good, a workshop and a restyled screen using files only; the other adds a new rule and a screen with code. Neither changes a single file of the game.
**You'll get:**
- An example mod made only of files
- An example mod with code
- Proof that mods and saves work together

## Why
Child 3 of the epic: moddability shown on a real game rather than on test content, and two examples modders can copy.

## Dependencies
`m7-idle-rules`, `m6-mod-sdk`, `m6-code-fingerprint`; the screens wait on `m7-idle-game`.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **Data mod:** adds a good, a recipe, a workshop and an upgrade, changes one price, restyles one screen and adds a language, with no code.
- [ ] **C# mod:** built outside the engine's source from the mod kit alone, it adds a system with its own store and command, a console command, and a screen bound to its own view model.
- [ ] **Together:** both mods run at once, bots play 100,000 ticks with invariants on, and the hash is the same at 1, 2, 8 and 32 threads and on all three systems.
- [ ] **Saves are honest:** a save made with the mods refuses to load without them, or loads under M3's stated rules, with a message naming the missing mod.
- [ ] **Fingerprints differ** when a mod, its version or its code changes, so two players with different mods cannot join.
- [ ] **No game or engine file names either mod**, checked by a test.
- [ ] A driven test uses the mods' widgets by ID.
- [ ] The full gate and CI are green on all three systems, and `tradegame-game`'s gate passes unchanged.

## Scope
**In:** the two mods, their tests, a short readme in each.

**Out:** a mod browser, downloads, publishing, sandboxing of code mods.

## Decisions already made
The *Decisions already made* of `work/m7-sample-game/goal.md` hold. The ones that shape this goal:
- C# mods are trusted code, as design section 7 says; the readme says so plainly.
- Whatever the mods cannot reach is an engine or game defect: fix it there with a test.

## Approach
The data mod first, then the code mod headless, then its screen, then the save and fingerprint checks.

## Performance
0 bytes per warmed tick and frame with both mods on. No timing of its own.

## Moddability
This goal is the proof.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** what the mods add within the list above, plain names, folder layout.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other
open choice, the epic's *Owner decides* proposals included, take the recommended option and log it as an assumption
headed "Owner review:" (owner, 2026-12-22: "if you hit blockers just go with your recommendation").

## Risks and unknowns
- If `m5-mod-dev-mode` is on `main`, also check that editing the data mod shows live; it does not hold this goal.

## How the owner will check it
Start the game with each mod using the commands in the summary and see what changed.
