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
