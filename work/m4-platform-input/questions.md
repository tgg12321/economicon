# Questions for the owner

No question is waiting on you. Below are the technical assumptions agents made and carried on with; you may
reverse any of them.

## A1 (planning, 2026-12-09): Most steps are marked as waiting until the graphics groundwork lands
**Question:** Should the tasks that need `Economicon.Platform` be marked blocked now, or left open for the
session that picks them to discover?
**Options:** (a) Mark T2 to T6 `blocked_by "waits on m4-gpu-spike reaching main"` now: `main` has no
`src/Economicon.Platform` (`git ls-tree origin/main src/`), so the fact is already known and `status.md`
reads honestly from the first day; the cost is that the autopilot stops at T1 until a session clears the
field. (b) Leave `blocked_by` null and let each session merge `origin/main` and mark it blocked if the
project is not there (the literal flow of goal.md *Approach* 0); the cost is a session that starts, finds
nothing to build and stops anyway.
**Chosen:** (a). `m4-gpu-spike` has all eleven tasks passing and reads "In the second and last review pass
before it comes to you" (`work/m4-gpu-spike/status.md` on its branch), so the wait should be short, and T1
can be worked meanwhile. Each blocked task's notes say to merge `origin/main` first and clear `blocked_by`
once `src/Economicon.Platform/App.cs` is there, so no session has to be told again.
**To change it later:** set `blocked_by` to null on T2 to T6; nothing else in the plan depends on it.

## A2 (planning, 2026-12-09): Which other goals the last three steps wait for
**Question:** Which M2 and M3 children deliver what the binding, mod and command tasks need?
**Options:** The M3 epic's *Breakdown* (`work/m3-content-data-mods/goal.md`) splits content across eight
children: `m3-content-packs` brings packs, the layered file lookup and load order; `m3-defs-binding` the def
registry, binding to typed records and field-level errors with pack, file and line; `m3-inheritance-patching`
add, replace, patch and remove across packs in load order, which is what a data mod changing a binding uses.
The M2 epic's *Breakdown* (`work/m2-commands-persistence/goal.md`) puts command types, the queue by target
tick and validation in `m2-commands-events`, and the loopback transport with the one-player session applying
commands at the next tick in `m2-play-sessions`.
**Chosen:** T7 waits on `m3-content-packs` and `m3-defs-binding`; T8 on `m3-inheritance-patching` (a
different child than T7's, because patching across packs is what the mod test needs); T9 on
`m2-commands-events` and `m2-play-sessions`. goal.md asks for the epics' own folder names in blocked reasons.
**To change it later:** edit the `blocked_by` text of the three tasks. If what those children ship differs
from what the epics expect, the tasks follow what shipped (goal.md *Risks and unknowns*).
