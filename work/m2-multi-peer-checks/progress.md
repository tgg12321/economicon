# Progress

## 2026-12-14 — Planned 8 tasks

goal.md's nine *Done when* items became eight tasks (`plan.json`), the count its *Approach* proposes and
inside the skill's 6-to-8 range, so no justification is owed. One item maps to one task, in *Approach* order:

| *Done when* item | Task |
|---|---|
| Several peers in one process | T1 |
| Hashes compared at every checkpoint | T2 |
| Session-start refusals | T3 |
| Peer messages are untrusted input | T4 |
| `econ run --peers N` | T5 |
| A mod can use it | T6 |
| The `peers-load` budget | T7 |
| The multi-peer CI job | T8 |
| Gates | none — `finish-goal` runs the full check, the sibling repo's gate and CI once, at the end |

Order: peers first (T1), then what they are for (T2's comparison and T3's refusals), then the bytes those two
put on the wire (T4), then the verb (T5) and the mod (T6) that both need them, then the budget (T7) before the
CI job (T8). goal.md's *Approach* allows the budget to run before the CI work "if a miss would change the
design", and it would: a miss is an owner question, and the answer could change how a peer's world is built.
T8 depends on T5 and T6 because the job runs `econ run --peers` and the slow tier runs TestMod's scenarios.

Dependency state, checked on `origin/main` at `18804c7e` (this branch's merge base, and its tip):
every child goal.md names is there — `src/Economicon.Net/` (`ITransport`, `LoopbackNetwork`),
`src/Economicon.Session/` (`PlaySession`, `PlaySessionBuilder`), `scenarios/` with `core-load.json`,
`autosave-load.json` and `turn-order.json`, and `benchmarks/baselines.jsonl`. Nothing waits; no task carries
`blocked_by`.

Risks from goal.md, and where each is proved or disproved:

- **A turn that never arrives (a full inbox).** T1 sizes the inbox for N = 4 and the largest turn
  `turn-order.json` can produce and records the numbers; goal.md asks for a fix here only if a shipped
  scenario reaches it, and T8's sweep of every shipped scenario at 2 and 4 peers is what would show it
  (questions.md, A5). If one does, a task is appended for the session failing with the peer and the tick named
  instead of waiting, with a test.
- **CI time grows with every scenario shipped.** T8's third criterion prints each run's scenario, peer count
  and elapsed time, so the growth is visible per push.
- **A tier A system to refuse.** T3's second criterion builds a new test-only assembly stamped
  `<EconomiconSimTier>A</EconomiconSimTier>`; that is the one thing in T3 that could fail late, so it is proved
  inside the task that needs it rather than assumed.
- **The 1.1x budget leaves little room.** T7 pairs `peers-load` with a four-solo-world scenario and records
  both medians and their ratio, so a miss arrives with its numbers.
- **Context size.** Peers, comparison, refusals, the verb and the CI job are five separate tasks, as goal.md
  asks.

Owner-open files these tasks will change (`quality/protected-paths.txt` marks each `open`), with the reason:

- `src/Economicon.Session/PublicAPI.Unshipped.txt` (T1) — the multi-peer call is public API, so it must be
  declared there or the analyzer fails the build.
- `.verified.*` goldens for `econ run --peers --json` and `econ help --json` (T5) — they record the verb's new
  option and JSON fields, which is the intended change.
- `benchmarks/baselines.jsonl` (T7) — the first `peers-load` baseline for the owner's PC only; no existing
  line is re-recorded.
- `.github/workflows/nightly.yml` (T7) and `.github/workflows/ci.yml` (T8) — `peers-load` joins the nightly
  benchmark job and the multi-peer job is new; no existing step is removed or allowed to fail.

No task needs a process file. Seven choices are logged as assumptions in questions.md; nothing is parked for
the owner.
