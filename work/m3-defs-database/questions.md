# Questions for the owner

## A1 (plan, 2026-12-10): Proof that needs your PC, the build server or the game repo is recorded output
**Question:** Parts of three *Done when* items cannot be proven by a test in the suite: the two bench
scenarios against their budgets and first baselines on the owner's PC (item 6, re-run in item 7), and the
gates in `../tradegame-game` and on CI (item 9). What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T4
and T5 for the baselines, T7 for the re-run, `finish-goal` for the gates), as `m3-rules-compile` (its A1),
`m1-fixed-math` and `m1-determinism-analyzers` did. (b) Tests in the suite that shell out to the owner's
hardware or to the CI API: they would fail or be skipped on any other machine, and a skipped test fails the
check.
**Chosen:** (a). The recorded command, machine and numbers are exactly what the owner's own check reads
(goal.md, *How the owner will check it*, steps 4 and 6). The `../tradegame-game` gate is already a slow
quality test the full check runs, so it needs no separate recording.
**To change it later:** nothing in the engine; the evidence would move from progress.md into a test project
that needs the owner's hardware.

## A2 (plan, 2026-12-10): Speed trials are throwaway code; each baseline is recorded once, when the check is new
**Question:** goal.md's *Approach* starts with a spike that times two database layouts, two indexes and three
slot orders before any of them exists in the engine. Is the spike's code committed, and when is each
scenario's baseline recorded?
**Options:** (a) The prototype lives under a git-ignored scratch folder and is not committed; T1's record in
progress.md carries the measured loop's source and every number T2, T4 and T5 need. Each scenario joins
`econ bench` built on the real database (T4, T5) and its first baseline is recorded there; T7 re-runs both and
records the numbers without touching the baselines. (b) Commit the spike as the scenario and record a baseline
in T1: the real database would later replace what the baseline measured, and re-recording a baseline is the
owner's decision. (c) Commit the spike as real types in `Economicon.Content`: that builds the read path before
the slot order and index that decide its shape, and T2 would rewrite it.
**Chosen:** (a), as `m3-rules-compile` (its A2) and `m1-fixed-math` did. Nothing is re-recorded, and no
scenario sits in `econ bench` without a baseline.
**To change it later:** the spike would have to be rewritten; the baselines would stand as recorded.

## A3 (plan, 2026-12-10): Checking links between content items is a step of its own, added after the existing steps
**Question:** The epic calls the reference checks "stage (c)", but `m3-defs-binding` shipped the loading
stages as reading, ordering, binding and rules, numbered in that order, with their names written into the
output `econ content --json` produces and a tool matches on. Does the reference stage take the number (c)
would imply, renumbering rules, or a new number after it?
**Options:** (a) A new stage of its own after rules, so the existing stage names and numbers - declared public
API and matched-on output - do not move. goal.md's only ordering requirement is that a binding fault beats a
broken reference, which holds either way. (b) Insert it before rules, renumbering rules: every shipped stage
value and the declared public API change, and a saved or scripted comparison of the output breaks, for an
ordering nothing in goal.md asks for.
**Chosen:** (a). T3 revisits it only if an ordering requirement turns up that (a) cannot meet.
**To change it later:** cheap while nothing outside the repo reads the output; after that it changes a public
enum and the text of every fault report.
