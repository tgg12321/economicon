# Progress

## 2026-12-18 - Planned 7 tasks

Planned from `goal.md` (approved 2026-12-17). The eight *Done when* items are `plan.json`'s `outcomes`,
copied verbatim; item 8 (Gates) gets no task of its own because `finish-goal` runs the full check and
confirms CI once at the end.

**Coverage.** T1 and T2 cover outcome 1 (watch and prepare); T3 covers 2 and 7 (apply through a command, a
mod can use it); T2 covers the failure half of 3 and T5 the refusal half; T6 covers 4 (control API); T7
covers 5 (replay and save boundary); T4 covers 6 (reload under load).

**Nothing waits.** Every prerequisite goal.md names is on `main`. `m3-rules-world` is approved but unbuilt
and is not a prerequisite of this goal: nothing here adds a rule operator, and `ContentLoad.Of` already
produces the compiled rules a rebuilt database needs. So no task is marked **[waits]**.

**Order.** The epic asks for the speed scenario early, so T4 sits directly after T3, as soon as a reload can
actually be applied and there is something to measure. T5 (refusals), T6 (control API) and T7 (persistence)
all depend only on T3, so they can be taken in any order after it; they are listed in the order goal.md's
*Approach* lists them. T1 and T2 are adjacent and in the same area, so one session may take both if T1
comes in small.

**Risks and where they are proved.** Editor saves and overlapping edits - T1 and T2 decision records, with
tests driving events and time directly. Shared databases and command payload or candidate lifetime - T3's
decision record. Failed-attempt reports - T2's decision record, used again by T5 and T6. Post-reload saves -
T7's decision record, which also states the boundary with `m3-save-pack-changes`. Timing proof - T4's
decision record defines the three measurement points.

**Where the watcher lives is T1's decision, not the plan's.** It cannot be a tier L assembly: `FileSystemWatcher`
needs wall-clock time and a background thread, both banned by `quality/BannedSymbols.Sim.txt`. That leaves a
host-side home (an existing untiered project or a new one), which T1 decides with evidence and records.

**Owner files tasks will change** (each with a one-line reason here when it happens): `src/**/PublicAPI.Unshipped.txt`
in T1, T2, T3, T6 and T7; a run report golden in T3; a served-method golden in T6; the replay golden and, if its
head changes, its format version in T7; one new line in `benchmarks/baselines.jsonl` in T4. No task needs a
process file.

No questions are parked: every open item above is an implementation choice that belongs to the task that
makes it.
