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

## A2 (T4, 2026-12-25): The licence of every library ships from a copy kept in the repository
**Question:** Where does the licence text a download carries come from - the libraries' own packages, or a
copy kept in this repository?
**Options:** Eight of the nine packages the download ships declare their licence as a name only and carry no
text, and the one that ships a native library declares the licence of its own code rather than that
library's, so taking the text out of the packages would be wrong where it worked at all. Keeping a copy in
the repository is the only way to be right for every library; it costs an update by hand when a library
changes its terms, which nothing checks.
**Chosen:** A copy per library, taken from each project's own licence file, with a note of where each came
from. The packing step refuses to build a download for a library it has no copy for, so a new library is
noticed the first time it is added rather than after a player has the build.
**To change it later:** The step reads the copies from one folder it is told the path of, so a later task
could point it somewhere else or fill that folder from the packages instead; the test that proves every file
in a build has its licence would not change.
