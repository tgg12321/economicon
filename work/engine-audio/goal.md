# Audio: sounds and music from packs

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-23, drafted by Claude; the owner approved adding it the same day ("Yes go ahead", to sound, fullscreen with saved settings, and crash reports) and reviews decisions after the fact
- **Parent:** none
- **Repo:** economicon

## For the owner
**Name:** Sound and music
**Summary:** Your games can play sounds and music. Sounds live in packs like everything else, so a mod can add or replace them. The game stays smooth while they play, and still runs on a PC with no sound device.
**You'll get:**
- Sound effects, and music that loops and fades
- Separate volumes, such as one for music and one for effects
- Sounds a mod can add or replace without code
- A sample you can run and hear

## Why
The design gives the engine an `Economicon.Audio` project (sections 3 and 10), but no milestone scheduled it and no code
exists. A real game needs sound, and packs should carry it from the start.

## Dependencies
Packs, defs, the platform layer and the game host are on `main`. Nothing here waits on another goal; UI sounds from a
layout file or theme are a follow-up.

If something listed here is missing on `main`, merge `origin/main` first; if it is still missing, mark the task
blocked with "waits on `<goal>` reaching main" and go on with the others. That is not an owner question.

## Done when
- [ ] **A sound plays from a pack.** A sound def with a stable ID names a file in its pack; the host plays it by ID, once or looping, with volume and pitch, and stops or fades it.
- [ ] **Music streams.** A track of several minutes plays without being decoded whole into memory, loops without a gap, and cross-fades into another.
- [ ] **Buses are data.** Volume buses (at least master, music and effects) are defs; a sound names its bus, and a bus's volume or mute changes what is already playing.
- [ ] **The simulation never knows.** Sounds are played from presentation code, including in answer to published sim events. A run with sound and one without give the same state hash, and the headless stack does not load the audio project.
- [ ] **No device is not a failure.** With no sound device, or one unplugged or changed while playing, the game goes on, the log says so once, and sound returns on the new default device. CI proves this without a sound card.
- [ ] **Mistakes are caught at load.** `econ content validate` reports a missing file, an unreadable format, an unknown bus and a duplicate ID with pack, file and line, all in one run.
- [ ] **Agents can hear by reading.** What is playing, on which bus, at what volume, and what was refused is readable as JSON. A test renders the mix to memory and checks the samples, so sound is verified without anyone listening.
- [ ] **Mods.** A data-only pack replaces one sound and adds another; `TestMod.Presentation` plays its own through public API.
- [ ] 0 bytes allocated per warmed frame with 64 sounds and a music track playing.
- [ ] The full check is green on all three systems, and `tradegame-game`'s check passes unchanged.

## Scope
**In:** `Economicon.Audio` with its tests and declared API; WAV and one compressed format; the sound and bus defs; streaming; mixing; device changes; the JSON view; a sound in the visible sample, made by code or under a free licence recorded beside it.

**Out:** 3D positioning, reverb and other effects, microphone input, voice chat, UI sounds from themes or layouts, a volume screen, any creative choice of sound for a real game.

## Decisions already made
- SDL3 audio behind the engine's own interface (design sections 10 and 11).
- Presentation tier: floating point is fine, and nothing in the simulation may read anything back from it.
- Sound files are pack content under the same override and patch rules as other defs.

## Approach
A sound def and a mix rendered to memory first, headless; then the device, streaming, buses, device changes, the mod
proofs and the sample. Research the compressed format's decoder first (build or adopt, licence AGPL-compatible): SDL3
itself reads only WAV. **Rejected:** a sound library with its own editor and asset format, which mods could not reach.

## Performance
| Scenario | Budget |
|----------|--------|
| 64 sounds and one music track, frame thread's share | median at most 0.1 ms per frame, 0 bytes per frame |
| Starting a sound already loaded | the frame thread never waits on a file, a decoder or the device |
| 10 minutes of the above | 0 underruns on the owner's PC |

Measured now: allocation tests, every count, and small functional runs in the test suite. Timings on the owner's PC go
in the last task, blocked with "waits on a quiet window the orchestrator arranges"; they are never run early and never
counted as passed. The goal can merge without them when everything else is done, and its summary lists them as open with
command and budget.

## Moddability
Sounds, buses and their volumes are defs a data mod adds, patches, replaces and removes; code mods use the same public API as the game.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the compressed format and decoder, def names, the voice limit and which sound gives way, fade shapes, buffer sizes.

**Owner decides (park in questions.md):** loosening a budget, weakening a check, a process file. For every other open
choice take the recommended option and log it as an assumption headed "Owner review:" (owner, 2026-12-22: "if you hit
blockers just go with your recommendation").

## Risks and unknowns
- Device behaviour differs by system: use SDL's dummy driver in CI and never let a test need a sound card.
- The decoder must work on ARM64 and under NativeAOT.
- Tests on the owner's PC must be silent: they never open the real device.

## How the owner will check it
Run the sample with the command in the summary, hear the sound and the music, and turn one volume down.
