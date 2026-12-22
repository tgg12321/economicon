# Code fingerprint: saves, replays and sessions know which mod code they ran with

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude under the owner's approval of 2026-12-22
- **Parent:** m6-code-mods
- **Repo:** economicon

## For the owner
**Name:** Saves that know the mod's code
**Summary:** Saves and replays record exactly which mod code they were made with. If a mod was rebuilt, even under the same version number, the game says so instead of quietly playing out differently.
**You'll get:**
- A clear message when a mod's code changed since the save was made
- Players with different mod code can't start a game together by mistake
- Old saves and replays without code mods keep working

## Why
`FingerprintedModule` holds an ID and a version, and a modder can rebuild without changing the version. Design
§7.1 puts the assembly's hash in the fingerprint, which saves, replays and session starts already compare.

## Done when
- [ ] The fingerprint lists, for each code pack, its simulation assemblies with a hash over the exact bytes that
      were loaded, private libraries included. Presentation assemblies are left out, as other presentation
      content is.
- [ ] **Nothing moves without code mods:** every existing fingerprint, golden, save and replay fixture stays
      unedited and still loads.
- [ ] Two builds of one mod with the same version give different fingerprints. The same file gives the same
      fingerprint on Windows, Linux and macOS (CI's fingerprint comparison covers a pack that carries code).
- [ ] **Saves:** a save made with one build and loaded with the other follows the engine's existing rule for a
      changed module, and the message names the mod and says its code changed. A save whose code mod was removed
      is refused with the existing precise list.
- [ ] **Replays and sessions:** a replay and a session start with different code are refused, naming the mod.
- [ ] **Single-machine worlds:** a loaded tier A mod's world is refused at a two-peer session start, naming the
      mod's system, and the run report of that world says it is single-machine.
- [ ] `econ content` and the run report print the code hashes; a test mod proves each item through a pack folder.

## Scope
**In:** the hash, the fingerprint's parts and difference text, the save, replay and session claim formats, the
CLI and report output.
**Out:** signing or trust (the hash identifies code, it does not vouch for it); hashing the engine's or the
game's own assemblies; the loader itself.

## Decisions already made
- The fingerprint is compared as one number first and by its parts to explain a difference (`ContentFingerprint`).
- What the sim does not depend on stays out: file paths and load times never enter it.
- Format changes are versioned, and the previous version still reads.

## Approach
Extend the existing parts rather than adding a second check beside them, so every place that compares
fingerprints gets the new part at once. **Rejected:** making the modder bump the version (nothing enforces it).

## Performance
Hashing happens once at load over bytes already in memory; reported, with no budget. Nothing per tick.

## Moddability
A mod gets this without doing anything. The test mod is built twice to prove it.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the hash (the engine's existing one unless evidence says
otherwise), where the part sits in each format, the wording of messages.
**Owner decides:** nothing expected; take the recommendation and log it as "Owner review:" (owner, 2026-12-22).

## Risks and unknowns
A stricter rule could make players' saves fail after every mod update: follow the existing changed-module rule,
and log what it means for a player as an "Owner review:" entry.

## Dependencies
`m6-mod-loader` on `main`.

## How the owner will check it
Load a save after rebuilding the test mod: the message names the mod and says its code changed.
