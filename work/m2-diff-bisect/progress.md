# Progress

## 2026-12-16 — Planned 8 tasks

Planned `econ diff`, the desync demo, `econ bisect` and the budget as 8 tasks in the order goal.md's
*Approach* gives: the diff call with its decision record (T1), the verb with paging, `--json` and exit codes
(T2), the demo module and its three scenario files (T3), the diff budget in `econ bench` with its first
baseline and the TestMod diff proof (T4), bisect (T5), its edges, refusals and snapshots at the split (T6),
the whole demo through the binary's entry point (T7), and the bisect count with the TestMod bisect proof (T8).

**No task is blocked.** goal.md marks the bisect items **[waits: `m2-replays`]**, but that work is already on
`main`: `src/Economicon.Persistence/Replay.cs`, `ReplayedRun.cs`, `ReplayWorldHost.cs` and the `replay` verb
are in this worktree's history, and `work/m2-replays/plan.json` has every task passing. `ReplayedRun.PlayTo`
is resumable and the playback world hashes every store every tick, which is exactly what bisect walks, so
*Approach* step 0's blocking rule is satisfied and the waits items keep their planned order without a
`blocked_by`.

**Risks placed in the tasks that answer them.** Stepping two replays together is T5's first acceptance
criterion (a decision record, with any small public extension to the replay API named and reasoned). The diff
budget is T4, measured on the owner's PC with its own baseline. The demo's exactness is T3's last criterion:
the hash trails must differ from tick 537 on and not before, which fails if nothing reads the changed value.
The tick numbering convention is pinned by T3's hash-trail test and T7's end-to-end test.

Where tasks must touch owner-open files, the task says so: `PublicAPI.Unshipped.txt` (T1, T5),
`.verified.*` goldens for `econ diff --json`, `econ bisect --json` and `econ help --json` (T2, T5),
`benchmarks/baselines.jsonl` (T4, one new baseline line). No task needs a process file.

### Follow-ups
- None yet.
