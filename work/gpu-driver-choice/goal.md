# A backup graphics driver and a setting to choose

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-21, drafted by the orchestrator; plan approved by the owner 2026-12-21 in conversation
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Backup graphics driver
**Summary:** Your game keeps using Windows' own graphics driver. If that one can't start on a player's PC, the game tries the other one by itself, and players can pick either one in a setting.
**You'll get:**
- Games that still start when the usual graphics driver doesn't work
- A setting that lets players choose the graphics driver
- A clear message when neither driver works

## Why
The owner chose on 2026-12-21 to keep Direct3D 12 as the Windows default (`m4-d3d12-frame-budget`, Q2), with
Vulkan as the automatic backup and a player setting to switch.
`App` already takes a `gpuDriver` name and otherwise lets SDL pick the first backend that works. `GameHost`
passes none and offers a game no way to choose. SDL's own pick may already cover a backend that is missing;
whether it covers one that is present but fails to create a device is not established.

## Dependencies
- Starts after `m4-d3d12-frame-budget` reaches `main`. If its full runs still miss on Direct3D 12, the default
  goes back to the owner before this goal starts.

## Done when
- [ ] With no choice made, Windows uses Direct3D 12, and Vulkan when Direct3D 12 is missing or cannot create a
  device. Tests cover both failures; what SDL already does is reused, not rebuilt.
- [ ] A game can pass a player's choice through `GameHost`'s public API, and read which drivers this system offers.
- [ ] The choice is a saved, player-local setting outside the simulation: it never affects saves, hashes or
  multiplayer. It applies at the next start.
- [ ] A chosen driver that cannot start falls back to the others and says so, rather than keeping the game from
  starting. An unknown name is reported clearly. `SDL_GPU_DRIVER` still overrides, for tests and benchmarks.
- [ ] When no driver starts, the error names each one tried and why it failed.
- [ ] The driver asked for, the driver used and the reason for any fallback are in the log and in JSON from the CLI.
- [ ] Linux and macOS keep their current drivers. `scripts/check.ps1 -Full` is green here and in the unchanged game repo.

## Scope
**In:** driver choice at start-up, fallback, the stored setting and its reporting.
**Out:** the settings screen itself (M5 or the game), switching while running, new backends, performance work.

## Performance
Start-up only: no per-frame cost and no allocation per frame. Record start-up time for a normal start and a fallback.

## Agents decide / owner decides
**Agents decide:** the API shape, the setting's file and format, how the failures are simulated in tests.
**Owner decides:** changing the default driver, loosening any budget, new packages, process files.
