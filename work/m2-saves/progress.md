# Progress

## 2026-12-15 - Planned 10 tasks

Planned `m2-saves` from the approved goal.md. Ten tasks, above the usual six to eight: goal.md's own
*Approach* says "About 9 tasks", and its *Risks and unknowns* names the format, migrations, the remap, the
refusals, fuzzing, session state and the bench scenario as areas to keep in separate sessions for context's
sake. Splitting them any coarser would put two mechanisms with their own decision records in one session.
T1 (format) and T2 (reading it back) are the spine; T3 to T8 hang off T2 and can be worked in any order;
T9 (continuation and the full-size round trip) needs T8, T10 (the budget) needs T7.

Two findings from reading the code before planning, so no task re-does them:

- The engine version the save records is `EngineInfo.SimulationVersion` in `Economicon.Core` - the value
  `m2-replays` already writes into a replay's head and `econ info --json` reports. goal.md's *Agents decide*
  asks that both share one choice; this is it, settled in T1's decision record rather than re-opened.
- `m2-snapshots`' follow-up "`FinalStateHash` throws on a restored world that has not ticked" is already
  closed on `main`: `HashTrail.HashOfTheLatestTick()` returns the restored hash while no tick has closed, and
  `EngineSuite.AutosaveLoad` calls `World.FinalStateHash()` on exactly that world. T2 and T4 still take a
  hash right after a load and before any tick, which is what the outcome asks for.

The other `m2-snapshots` follow-ups are placed: crafted bytes with stores that disagree and the payload
fuzzer in T6, the ID table read under the limits passed in in T6, restoring into a ticked world in T2, the
36 MB round trip and the queued-command buffer watch in T9, and table grouping in T4 (where the decision
record settles remap against refusal, since the snapshot records no table layout today).

Files outside `src/` and `tests/` the tasks will change, each with its reason at the time:
`docs/formats/save-file.md` (new, T1), a `.verified.*` golden of the save's bytes and the `econ help --json`
golden (T1), `src/**/PublicAPI.Unshipped.txt` in Persistence (T1, T2, T6), Sim (T3) and Session (T8),
`benchmarks/baselines.jsonl` (T10, the load scenario's first baseline) and possibly
`.github/workflows/nightly.yml` (T10, only if the scenario does not land in a suite the job already runs).
No process file is planned.
