# Questions for the owner

Nothing is parked. The assumption below was made while planning; it can be reversed.

## A1 (T1, 2026-12-26): Owner review: the playback of a recording lives with the tools, not in the game host
**Question:** Which assembly holds the mechanism that plays a recording back under a game host and jumps it to
a tick, given that it needs both the recording reader (`src/Economicon.Persistence/ReplayedRun.cs:29`, the same
runner `econ replay` uses) and the host's own session port (`src/Economicon.Host/SessionPort.cs:6`)?
**Options:**
- `Economicon.DevTools`, which the epic already allows to reference the headless stack beside the host
  (`work/m5-game-ui-tools/goal.md`, *Owner decides*, the DevTools dependency proposal). It is where every
  other tool lives, it is loaded only by a program that composes the tools, and the game host keeps the three
  references it has today (`src/Economicon.DevTools/Economicon.DevTools.csproj:19`).
- `Economicon.Host`, which would mean the game host of every game - one that never opens a recording included -
  references the recording reader and the simulation assemblies behind it. Playing a recording is a developer's
  job, not a game's, so that would widen what a shipped game loads for a tool it does not have.
**Chosen:** `Economicon.DevTools`. The epic grants it the headless stack for exactly this kind of work, and it
keeps the host and the headless stack untouched by a feature only the tools use.
**To change it later:** the playback type and its tests move to another assembly; the project reference moves
with them and the declared public API files of both change. Nothing of the recording reader, the host's session
port or the tools' own screens changes, so the move is a day's work, not a redesign.
**Still open inside this choice:** how re-simulation is actually driven - the host's simulation thread in slices,
a thread of the playback's own, or a job of the pool - is T1's first acceptance criterion, researched and
recorded there. That research may also overturn this assembly choice, and then this entry is rewritten with
what it found.
