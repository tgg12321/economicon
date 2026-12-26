# Progress

## Planned 7 tasks (2026-12-26)

The goal's seven *Done when* items are the outcomes, copied verbatim into plan.json.

**Order.** T1 settles the one unknown goal.md names - whether SDL's own backend selection already covers a
backend that is present but fails to create a device - before anything is built on it, and gives the list of
drivers the system offers that both the fallback order and the saved setting need. T2 builds the fallback and
the record of what was tried; T3 puts the environment, the player's choice and the platform default in order
and is small enough for the same session to take after T2. T4 carries the choice and the record through the
host and into the log, T5 makes it a saved setting, T6 makes it readable as JSON with no window, and T7 walks
the whole path a player's choice takes and checks the game repo against this worktree.

**Dependency.** goal.md starts this goal after `m4-d3d12-frame-budget` reaches `main`. Its work is on `main`
(`src/Economicon.Cli/PressResponses.cs` is there), and its summary records the four host rows and the drawn
rows holding 13.9 ms on Direct3D 12, so the Windows default stays Direct3D 12 and nothing goes back to the
owner before the work starts.

**Measurements.** goal.md asks for start-up time for a normal start and for a fallback. That is start-up work,
not a per-tick or per-frame path, so it is measured and recorded in this file in T2 rather than becoming a
bench scenario with a baseline: the bench suites measure per-frame budgets (`src/Economicon.Cli/
PresentationSuite.Host.cs`) and nothing in this goal runs on a frame.

**Files an agent changes with a reason.** T1 and T4 add lines to the declared public API files
(`src/Economicon.Platform/PublicAPI.Unshipped.txt`, `src/Economicon.Host/PublicAPI.Unshipped.txt`). No process
file is touched by any task.

**Assumptions logged at planning:** A1 (the order of precedence and the split between the strict driver
argument and the player's choice) and A2 (the setting's id and file). No question is parked.
