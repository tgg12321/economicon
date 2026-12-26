# Questions for the owner

## A1 (T3, 2026-12-26): The shell's driver beats a player's choice, and a named driver never falls back
**Question:** When a driver comes from more than one place, which wins, and which of them may fall back to
another driver?

**Options:**
- The environment first, then the player's choice, then the platform's default order, with the player's choice
  falling back and an exactly named driver refusing to: `SDL_GPU_DRIVER` is what the gate, the benchmarks and
  the render smoke program already use to measure one backend
  (`work/m4-gpu-spike/progress.md`, T3 and T6; `src/Economicon.RenderSmoke/SmokeRun.cs:44`), and a measurement
  that silently moved to another backend would be worthless.
- One path for every source, with fallback for all of them: simpler, but a benchmark pass that cannot reach
  the driver it names would quietly measure the other one and a comparison between the two backends would be
  wrong without saying so.
- One path for every source, strict for all of them: a player whose saved choice stopped working would be
  unable to start the game, which the goal forbids.

**Chosen:** The first. `App`'s existing `gpuDriver` argument stays exactly as it is - an unknown name throws
and leaves SDL shut down - and the player's choice arrives as its own input that may fall back, with
`SDL_GPU_DRIVER` over both. goal.md's *Done when* asks for exactly this pair: the environment still overrides
for tests and benchmarks, and a chosen driver that cannot start falls back and says so.

**To change it later:** The precedence lives in one place in `Economicon.Platform` and is covered by one test,
so reordering it is a small change; the three existing `App` driver tests would have to be rewritten if the
strict argument gained a fallback.

## A2 (T5, 2026-12-26): The choice is kept in the player's existing settings file as one more setting
**Question:** Where does the chosen driver live, and under what name?

**Options:**
- The player's existing settings file (`settings.json` in the player's own folder), declared as a choice
  setting with the id `economicon:gpu-driver` over the drivers the system offers, taking effect at the next
  start: the registry already carries a declared effect of "at the next start"
  (`src/Economicon.Platform/PlayerSettings.cs:85`), already hands a setting declared later the value the file
  kept for it (`src/Economicon.Platform/SettingsFile.cs:80-92`), is already saved off the frame thread, and is
  already listed, read, set and reset by `econ settings`, which is what makes the choice visible with no
  window.
- A small file of its own, read before the settings file: nothing to declare and nothing to order, but a
  second place a player's choices live, a second format to keep readable, and no CLI or screen reaches it.

**Chosen:** The first. It reuses the whole settings path, including the kept-value behaviour a choice of a
driver this system does not offer needs, and the goal only has to add one declaration.

**To change it later:** The id appears in the declaration, in the saved file and in the tests; moving the
choice elsewhere would strand the saved value in players' files, which is why it reuses the file that already
keeps one.

## A3 (T5, 2026-12-26): The driver setting has a "leave it to the system" option, which is its default
**Question:** What does the graphics-driver setting stand at when the player has chosen nothing, given that a
choice setting's default has to be one of its own options?

**Options:**
- An option of the engine's own, `automatic`, first in the list and the default, with every driver SDL offers
  behind it. A player who has chosen nothing hands the host no driver at all, so the start-up keeps exactly
  the behaviour goal.md asks for under *Done when*: the engine's order on Windows (Direct3D 12, then Vulkan)
  and SDL's own pick on Linux and macOS, which is what keeps those two on the driver they have. It also gives
  a player a way back to that behaviour besides a reset, and leaves the setting declarable where SDL names no
  driver at all (`econ` with SDL unloadable, `tests/Economicon.Cli.WithoutSdl.Tests`), where the list would
  otherwise be empty and the declaration refused.
- The first driver the system offers as the default. Nothing extra to name, and on Windows it is the same
  walk (`direct3d12` then `vulkan`, `GpuStart.OrderFor`). But on Linux and macOS it names a driver where the
  engine names none today, so "Linux and macOS keep their current drivers" would rest on SDL's enumeration
  order matching its own pick, and a system offering no driver could not declare the setting at all.

**Chosen:** The first. `GpuDriverSetting.TheSystemsOwnPick` is `automatic`, the option a fresh registry stands
at, and `GpuDriverSetting.Chosen` answers null for it, which is the "no choice" the host already takes. A test
holds that no driver SDL names collides with it.

**To change it later:** The name is in the declaration, in players' saved files and in the CLI's listing;
dropping the option would mean choosing a driver name as the default for every platform and re-reading what
that does to Linux and macOS.

## A4 (T5, 2026-12-26): The drivers are handed to the declaration rather than read inside it
**Question:** Does the declaration read the drivers from SDL itself, or take them from whoever declares it?

**Options:**
- Take them as an argument, as the engine's other settings take the displays (`EngineSettings`). A game passes
  `App.GpuDrivers`; `econ settings` passes those too, or none where SDL will not load, which is the case that
  decided it: `econ` must list and change a player's settings on a machine with no SDL at all, and a
  declaration that called SDL itself ended that verb with a missing-library failure.
- Read `App.GpuDrivers` inside the declaration. One argument fewer for a game, but then the only place that
  can answer for a machine without SDL is the engine, by swallowing the missing library for every caller,
  including a game whose host is about to fail on it for real.

**Chosen:** The first. The CLI catches the missing library where it is the CLI's business
(`SettingsCommand.TheDriversThisSystemOffers`) and the engine's API stays honest about what it needs.

**To change it later:** One argument at two call sites and the tests that pass a list of their own.

## A5 (T6, 2026-12-26): The graphics driver report is an option of the engine's existing "info" command

**Question:** Which CLI surface carries the driver asked for, the driver used and every fallback?
**Options:**
- `econ info --gpu`, an option on the verb that already answers "which engine is this and what would it run
  on": the GPU start is the same question about the same machine, `econ help` lists the option beside
  `--json` by construction (`Verbs.cs` is both the dispatch table and help's source), and no verb is added to
  a list of 20. Its exit codes grow by one, the engine error a start with no device leaves.
- A verb of its own, `econ gpu`: a clearer name for a reader scanning `econ help`, but a second verb that
  answers about the machine, and the same exit-code work either way.
- The reports that already carry the backend and the device (`HostLoad`, `FrameLoad`,
  `HeaviestWorldLoad`): no new surface at all, but all three are benchmark scenarios reached through
  `econ bench`, so an agent asking "which driver did this PC come up on" would have to measure frames to
  find out, and a machine whose driver does not work cannot run them.

**Chosen:** `econ info --gpu`, with `--driver <name>` for the driver it asks for first. The acceptance asks
for an option `econ help` names, and the question it answers is the one `info` already answers. The three
benchmark reports keep their own backend and device fields; nothing was moved.
**To change it later:** a new verb would be a table entry, a command file and the same report type, with the
`info` option kept or removed; the report itself (`GpuStartReport`) would not change.
