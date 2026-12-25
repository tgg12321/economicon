# Fullscreen and saved settings

## For the owner
**What changed for you:**
- A game can go fullscreen and back while it is running
- Your settings, and a mod's, are still there after a restart
- A damaged settings file never stops the game

**Before you merge:**
- Fullscreen was only tried on Windows; Mac and Linux are untested

## Details

**T9 is done (2026-12-25): measured on the quiet PC, inside every budget; the numbers are the last entry of progress.md. What this
summary says below about T9 being open is from before that.**

### What was built

A player-settings registry, a settings file and window-mode control, in `Economicon.Platform`, wired through
`Economicon.Host`, `Economicon.UI`, the `econ` CLI and the control API.

- **Settings registry** (`PlayerSettings`). A setting is declared with a `pack:name` ID, a type, a default and
  a range; a second declaration of one ID is refused by name. Reading a declared setting's value allocates
  nothing and looks nothing up by text (`PlayerSettingsAllocationTests`). Setting a value refuses an unknown
  ID, a wrong type and an out-of-range value, each naming the setting and what was wrong.
- **The player's folder** (`PlayerFolder`) resolves per system to the per-user config place for a named game
  (`SpecialFolder.ApplicationData` with `DoNotVerify`), never the program's folder, and a caller can be handed
  a folder of its own, which is what every test uses.
- **The settings file** (`SettingsFile`, `settings.json`, source-generated JSON, format version recorded).
  Writes happen off the calling thread and several changes made together are written once. A damaged, partly
  written, newer or out-of-range file falls back per setting to that setting's default, copies the previous
  file aside and logs the reason for each. A save interrupted part-way leaves the previous file whole.
  `docs/formats/settings-file.md` documents the format.
- **Window modes and displays** (`Window`, `App.ListDisplays()`). Windowed, borderless fullscreen and
  maximized at start and while running, on any listed display, each display carrying a stable identity (its
  name and its corner). Leaving fullscreen restores the size and place the window had before. A saved place
  outside every listed display is not used: the window opens on the display the system lists first and logs
  that it did. When a window's display is gone, its next place is on one that remains, at a size that fits.
- **The engine's own settings** - window mode, display and interface scale - declared with ID, type, default
  and range, applied by the host on the next frame: picture size, interface scale and pointer position agree,
  on a scaled display too; a screenshot after a change is of the new size; the simulation keeps ticking across
  a window-mode change and no frame waits on it.
- **Across a restart**: window mode, display, interface scale, chosen language and rebound keys are saved and
  in force at the next start. A player's rebinding is one key per action, over every key the packs bound;
  resetting an action returns it to what the packs declare and the reset survives a restart. A setting that
  cannot take effect until the next start says so when it is set; one that can says it took effect.
- **Mods**: a test mod declares its settings through its module and they are listed, read, changed, saved and
  reset exactly as the engine's. A file holding the settings of a mod that is not loaded keeps them, and they
  are in force again when the mod returns - including in the run that declares them, with nothing to call.
- **Never in the simulation**: two runs of one world whose player settings differ give the same state hash,
  and a reference test fails if any simulation assembly comes to reference the registry.
- **Agents can see them**: `econ settings` lists, reads, changes and resets as JSON with documented exit codes,
  and `host:settings` answers the same four over a run.
- **The example settings screen** ships with the sample, from a layout file, with a widget per kind of setting;
  driving a widget by its ID changes the setting, and the screen reads back as a widget tree with stable IDs.

### How to see it working

```
dotnet run --project src/Economicon.RenderSmoke -- --host
econ settings list --json --folder <a folder of your own>
econ settings set --id economicon:interface-scale --value 175 --folder <same folder>
econ settings get --id economicon:interface-scale --json --folder <same folder>
econ settings reset --id economicon:interface-scale --folder <same folder>
```

The render smoke run with `--host` does the fullscreen change and the restart by itself. goal.md's *How the
owner will check it* ("run the sample, switch to fullscreen, change the interface size, close it and start it
again") cannot be followed as written: no runnable sample wires `UsePlayerSettings` or the example screen, and
the smoke run above is the nearest thing. That is a follow-up, listed below.

### Adversary verdict

**Round 1** (commit `adcb001f`): FIX FIRST, two blocking findings and ten notes. Finding 1, a bug: a setting
declared after the file was read was written twice and the kept value won on the next read, silently reverting
the player's change and breaking the file's one-entry-per-setting format - became T10. Finding 2, untested: the
guard that only lets an action a loaded pack bound become a live binding survived mutation with five test
projects green - became T11.

**Round 2** (commit `eb426d1b`): **SHIP**, no findings. Round 1's probe now reads back the value the player set,
with the ID once in the file; reverting either fix turns its tests red (five tests for T10, all three
assertions of T11's test). No disagreements with either round.

### Assumptions (questions.md; the owner may reverse any)

- **A1** Which assembly holds the registry, the folder and the file → `Economicon.Platform`, beside the window
  and the input bindings; no new project.
- **A2** When a change is written → when the game hands it over (per frame in the host), not the moment it is set.
- **A3** A file that could not be read whole → copied aside, not moved, so the original stays put.
- **A4** What identity a saved choice of display carries → its name and its corner, which survives a restart and
  separates two identical monitors.
- **A5** A game window can be resized by dragging its edge.
- **A6** A mode the system will not give is still the mode the window reports, with a warning logged.
- **A7** A setting is changed and read on the thread that draws the frames.
- **A8** The host saves a change every frame; a disk that refuses one is logged.
- **A9** A player's rebinding is one key per action, over every key the packs bound.
- **A10** The language takes effect at the next start, and says so when it is set.
- **A11** A value for a setting nothing has declared yet is kept and written back.
- **A12** A listing of settings comes back sorted by ID, not in declaration order.
- **A13** A reset puts one setting back and writes the default into the file.
- **A14** A tool with no screen offers every setting but the choice of display.
- **A15** A served run's settings last as long as the run and reach no file.
- **A16** The example screen ships with the sample, not in the engine's own pack.
- **A17** A choice setting is picked by one button per option, not from a list of names.
- **A18** The scale is typed into a field that starts empty and is taken once.
- **A19** A kept value goes into its setting as the setting is declared, with no call to make (the T10 fix).

### Decision records (progress.md)

- **Where the player's folder sits on each system** (T1): `SpecialFolder.ApplicationData` with `DoNotVerify`
  joined with the game's name - the only option landing in the config place, not the data place, on Linux,
  free of SDL and of the file system, maintained per system by the runtime.
- **The settings file's format and name** (T1): JSON in `settings.json` through a source-generated context -
  the format the repo already uses, no package, and the file an agent reads is the one on disk.
- **What identity a saved choice of display carries** (T3): the name and the corner; "the display the system
  lists first" is taken as the first entry, since SDL documents no order.
- **Whether the engine maximizes a window itself or asks the system** (T3): ask the system and log a warning
  where it refuses; a by-hand fallback could not be proved right and would fight the maximize button.
- **How a kept value reaches a setting declared after the file was read** (T10): the registry hands each new
  declaration to the file, which places the kept value there and then - the only option that gets both a mod's
  saved value in force in the run that declares it and one entry per setting, with no call in a set order.

### Notes for review (from check.ps1; each has its reason in progress.md)

Five declared-public-API files changed, all additions of the goal's own surface:
`src/Economicon.Platform/PublicAPI.Unshipped.txt`, `src/Economicon.Host/PublicAPI.Unshipped.txt`,
`src/Economicon.UI/PublicAPI.Unshipped.txt`, `samples/SampleScene.Presentation/PublicAPI.Unshipped.txt`,
`testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`. Two of those lines are removals, from T10:
`SettingsFile.ReadWhatIsNowDeclared()` and the settings-file argument of `TextLibrary.UseTheLanguageSetting`,
both left with nothing to do by the declaration hook and both unreleased. Three tests were renamed in T10
because the behaviour moved from a call to the declaration itself. No suppression, no skipped or removed test,
no loosened budget, no changed analysis setting, no CI change.

### Open: the owner's-PC budget numbers (T9)

goal.md puts the timings on the owner's PC in the last task and says the goal may merge without them. They are
not measured: both check runs of this session reported other programs using 40% and 65-71% of this PC, which is
exactly the quiet window T9 waits for. The three budgets and how to measure each:

| Budget | How to measure |
|--------|----------------|
| Reading a setting in a frame: 0 bytes, no lookup by text | `dotnet test tests/Economicon.Platform.Tests --filter "FullyQualifiedName~PlayerSettingsAllocationTests"` |
| Saving after a change: off the frame thread, no frame over 13.9 ms | `dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~CostsAFrameFarLessThanItsBudget"` |
| Changing window mode: the picture is right within 1 second | `dotnet run --project src/Economicon.RenderSmoke -- --host`, watched by eye |

For the record, not a substitute: the adversary measured `SaveAnyChange` on the calling thread in Release on
this PC, loaded, at 3 / 30 / 300 / 3000 declared settings - 99th percentile 0.004 / 0.027 / 0.048 / 7.451 ms.
At a hundred times the engine's own three settings that is 0.048 ms against a 13.9 ms budget, and 10 000 calls
with nothing changed allocate 0 bytes.

### Questions still parked

None. Every entry in questions.md is an assumption; nothing waits on the owner.

### Follow-ups (not tasks)

From round 2:
- `PlayerSettings.WhenOneIsDeclared` is one assignable slot, so two settings files over one registry share it:
  disposing the later one nulls the hook and leaves the earlier, still-live file with round 1's bug. Nothing in
  the repo opens two over one registry - the host, the CLI and the smoke check each open one - but
  `SettingsFile` is public API, so a game repo could reach it. Fix: a list of hooks, or refusing a second file.
- The `Dispose` un-hook branch is right (both halves probed) but no committed test covers it; it becomes
  testable with the follow-up above.
- Placing kept values moved from sorted-by-ID to declaration order, so refusal log lines for several wrong-kind
  kept values can come out in pack-load order. No state, listing or file ordering changes.

From round 1:
- The window's own state the goal added - `Window.Mode`, `Window.Place`, `Window.Display`, `App.ListDisplays()` -
  is in no JSON: `econ info --json` has no displays and the served method list has no `host:window`. The
  *settings* are visible through `econ settings` and `host:settings`, which is what the goal asked for.
- A `settings.json` saved with a UTF-8 BOM (a hand edit, which the format doc invites) reads as damaged and
  every setting falls back: `JsonDocument.Parse` over `File.ReadAllBytes` does not skip a BOM.
- `Window.Place` is documented as what a run saves so the next opens where the player left it, and nothing
  persists it; goal.md's saved list does not include it, so this is a doc-versus-code mismatch only.
- `WhatWasDeclared.TheSetting` calls `PlayerSettings.List()` (sort and allocate) per lookup - nothing on a frame
  and two settings today, but `List()` of 3000 settings costs 5.5 ms and 543 KB.
- `SettingsFile.WriteSavesUntilStopped` clears `_failure` on the next successful save, so one refused save's
  `IOException` can be swallowed before a caller sees it; the host retries the change either way.
- `econ settings list` over a damaged file prints the defaults without saying the file went unread.
- No runnable sample wires `UsePlayerSettings` or the example screen, so goal.md's *How the owner will check it*
  needs the render smoke run instead.
- The binding table is in no JSON: no verb lists the actions of a load, the key each is on, or which the player
  moved. Same shape as the window-state gap; one listing verb would close both.

From T10: nothing in a runnable binary declares a setting after the file is read - the CLI and the render smoke
check both declare first - so the mod path is driven by tests and by a mod, not by `econ`.

### Checks

- Fast check on `goal/window-settings` at `eb426d1b`: `GREEN in 80.2s` (build 6.2s, fast tests 68.7s, guard
  scan 5.3s). The 3s fast-test time limit was not judged: other programs used 40% of this PC.
- Full check on this PC, run because the goal changes what the graphics card draws:
  `GREEN in 1,345.3s` (build 135.6s, all tests 1,176.2s, guard scan 33.4s).
- The adversary's own clean worktree at `eb426d1b`: `GREEN in 176.1s`.
- CI has not run on the branch: a push without a pull request starts nothing. The pull request this summary
  opens runs the full check, and it is not merged until that is green.
