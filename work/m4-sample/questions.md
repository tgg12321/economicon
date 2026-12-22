# Questions for the owner

## Q1 (T1, 2026-12-22): What should the quick check do when the PC is busy with a game?
**Decision:** The quick check calls steps too slow whenever you game. Should it stop judging speed on a busy PC?
**Why it matters:** Nothing can be handed over while that check is red, and it was red on timing alone in every
run tonight even though every step itself passed.
**Choices:**
- **Let the quick check skip speed when the PC is loaded** (recommended): it still runs every step and only
  stops timing them while your game holds the machine.
- **Leave it as it is**: agents re-run the quick check until a quiet moment, which can cost hours of waiting.
- **Give the slowest steps more time**: raises what counts as slow for everything, so a real slowdown hides.
**Recommendation:** Every step passed in thirteen runs; only the clock moved, and only while the game held the
machine. Speed is still judged by the long check and by the build service, which run on quiet machines.

**Task:** Not task-specific: it blocks finishing any session on this PC while the game runs, not the work
itself, so no task carries `blocked_by`.
**Technical:** `scripts/check.ps1` fails the fast tier when a *passing* test took more than
`$FastTestLimitSeconds = 3.0`. Thirteen consecutive fast runs on the planning commit (which changes no code)
were red on that rule alone, with a different set of 1 to 10 tests each time and no assertion failure in any
run; the slow ones move across host, render-mesh, hot-reload, CLI and peer suites. The heaviest processes were
the owner's game and launcher plus Chrome, and two other lanes share this PC. The script already has
`ECON_GATE_NESTED=1`, which keeps every check except the time limit, for gates run inside a gate; the same
switch driven by measured machine load would be the narrowest fix. Three ways out, all of which need the
owner: the gate script is a process file, raising the limit is loosening a budget, and marking the tests
`[Category("Slow")]` is weakening a check to get green on tests that belong to other lanes.
