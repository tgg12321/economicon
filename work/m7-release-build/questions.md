# Questions for the owner

## A1 (T1, 2026-12-25): The packing step ships as shared build settings, not a workflow script
**Question:** Where does the packing step live, given that `scripts/` is the owner's and the step must be
reusable by a game repo and drivable from a test?
**Options:** `scripts/` is a process file in `quality/protected-paths.txt`, so every change to it needs the
owner and reddens a goal branch's check; goal.md's *Risks* says to put the step elsewhere for that reason.
`.github/` is open but is CI's own folder, which a game repo does not take from here. `quality/` is open, is
already "shared build and analyzer settings (also used by game repos)" (CLAUDE.md, *Layout*), and MSBuild
targets there are callable by `dotnet publish` from a test and from any game project that imports the
engine's settings.
**Chosen:** the step is MSBuild targets under `quality/`, invoked with a game project as its input. Which
publish shape those targets produce (plain folder, single file, trimmed), the archive format and the folder
layout stay open and are decided with measurements in T1.
**To change it later:** moving the file and the line that imports it; the tests call the step by its target
name, so a move costs a path in two places.
