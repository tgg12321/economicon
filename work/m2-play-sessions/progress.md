# Progress

## 2026-12-10 — Planned 10 tasks

goal.md's nine *Done when* items became ten tasks (`plan.json`). The skill's range is 6 to 8, with up to 10
when a goal needs them and the reason is recorded. Why ten here:

- Seven of the nine items carry three to six sub-bullets of their own, each with its own tests. Grouping two
  items into one task put nine or more acceptance criteria on it, past the five a task may hold.
- goal.md's *Risks and unknowns* ends with "**Context size.** Plan the spike and its implementation as
  separate tasks", so T1 (the research spike and the early measurement) is a task of its own and T2 builds the
  transport it decided.
- The item "Gates" gets no task: `finish-goal` runs the full check, the sibling repo's gate and CI once, at
  the end.

Dependency state, checked on `origin/main` at `626860e`:

| Child this goal needs | On `main`? | What depends on it |
|---|---|---|
| The empty `Economicon.Net` and `Economicon.Session` projects | yes (`626860e`) | T2, T3 |
| `m2-commands-events` (with `m2-binary-format`, `m1-table-stores-hashing`) | yes (`a56aa8e`) | T3, T4, T5 |
| `m1-acceptance` (`core-load`) | yes (`10cb3ba`) | T6 |
| `m2-run-reports` (`econ run`, `econ sweep`, scenario files, the run folder, `report.json`, the module catalog) | **no** — `work/m2-run-reports/` holds only goal.md; the CLI has no `run`, `sweep` or `help` verb | T7, T8, T9, T10 |

So T1 to T6 can be worked now, and T7 to T10 carry `blocked_by` "waits on `m2-run-reports` reaching main"
(goal.md, *Approach*, step 0; questions.md, A6). More of the goal is runnable than the [waits] marks suggest,
because the command log's layout, writer and reader need only `m2-commands-events` and `m2-binary-format`
(questions.md, A3) and the session's own proofs can run on test-only worlds (A4).

Order: the spike (T1), the transport (T2), the session with turns and k (T3), waiting on a turn with the fuzz
and allocation proofs (T4), the command log (T5), the bench scenario and its baseline (T6); then, once
`m2-run-reports` lands, runs inside a session with the log in the run folder (T7), scripted commands with
their refusals and the report's command section (T8), the multi-slot scenario (T9) and TestMod's scripted
command (T10). The chain is linear because each task's tests run on the piece before it.

Six assumptions are logged in questions.md (A1 to A6); none passes the bar for an owner question. One is
worth repeating here: `m2-commands-events` shipped no text form for command payloads, only the byte reader and
writer, so scripted payloads use goal.md's documented hex stopgap (A5). **Follow-up for a later goal:** give
command types a text form so a scenario's payloads are readable by a person, not only by tools.
