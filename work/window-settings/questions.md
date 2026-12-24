# Questions for the owner

Nothing is waiting on you. The entries below are choices agents made and carried on with, for you to read at
the end; reverse any of them and the work is redone.

## A1 (T1, 2026-12-24): Owner review: player settings live beside the window, not in a project of their own
**Question:** Which assembly holds the settings registry, the player's folder and the settings file?
**Options:**
- `Economicon.Platform`, with the window and the input bindings. The projects that need settings all see it
  already (`Economicon.Render` → `Economicon.Platform`, and `Economicon.UI` and `Economicon.Host` through it),
  the player's folder is a platform question goal.md already puts there, and the registry is headless: its
  tests go in `tests/Economicon.Platform.Tests`, which runs without a display, while window work goes in
  `tests/Economicon.Platform.WindowAndInput.Tests`.
- A new `Economicon.Settings` project. It would keep settings off SDL, but every consumer would gain a
  reference, and it costs a line in `Economicon.slnx`, in all four `.github/*.slnf` files, a test project and
  a declared public API file before a single setting exists. No second consumer needs the separation: nothing
  in `src/` that wants settings is upstream of `Economicon.Platform`.
- `Economicon.Core`. Rejected: `Economicon.Core` is referenced by the simulation assemblies, and goal.md's
  *Never in the simulation* wants the opposite - a settings type the sim cannot reach (T6 proves it with a
  reference test, which is only meaningful if settings sit downstream of the sim).
**Chosen:** `Economicon.Platform`. It is where goal.md already puts the player's folder, it is downstream of
every simulation assembly, and it needs no new project, solution entry or filter line.
**To change it later:** moving the types to a new project and repointing the references; the public API is
`Economicon.Platform`'s either way, so a game or mod written against it would have to change its `using` lines.

## A2 (T2, 2026-12-24): A change is written when the game hands it over, not the moment it is set
**Question:** What gathers several settings changed together into one write of the file?
**Options:**
- The run hands them over: a set marks the registry changed and costs nothing, and the owner of the loop
  calls one method that gives every change since the last call to the write thread as one whole file. Every
  set made between two of those calls is written once, whatever order or speed the disk runs at, so the
  "written once" guarantee is a fact of the design rather than a race a test has to catch.
- A wait after each set (a debounce): the set itself starts the clock and the write happens some
  milliseconds later, gathering whatever else arrives meanwhile. It needs nobody to call anything, but how
  many writes a burst of sets costs then depends on timing, which no test on this PC can pin down (the owner
  games while agents work), and a run that ends inside the wait loses the change.
- A write per set: simplest, but a player dragging a slider would write the file on every step.
**Chosen:** the run hands them over (`SaveAnyChange`). The host calls it once a frame, which is what T4
builds, and the command line calls it before it exits. Nothing touches a file on the thread that set the
setting either way: the bytes go to a thread of the file's own.
**To change it later:** the debounce would be a timer inside the settings file and the host would stop
calling it; the public method would go. Nothing outside the engine depends on it yet.

## A3 (T2, 2026-12-24): A file that could not be read whole is copied aside, not moved
**Question:** How is a damaged settings file kept, so the next save does not take the player's choices with it?
**Options:**
- Copied to `settings.json.unreadable` beside the live file, which is left where it is. The run goes on
  reading nothing more from it, the next save replaces the live file, and the copy stays for the player or an
  agent to look at.
- Renamed aside, leaving no live file until the next save. It keeps one file instead of two, but a run that
  reads a file with one bad value and then never saves would have thrown away a file whose other settings it
  did read.
**Chosen:** copied. Keeping the live file costs one copy of a file of a few hundred bytes, once, at start.
**To change it later:** one call; no format or API changes.
