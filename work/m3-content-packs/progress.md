# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the 13 *Done when* items of goal.md as outcomes, and 10 tasks whose acceptance
criteria trace back to them.

**Why 10 and not 6 to 8** (the `plan-goal` skill asks for a reason above 8): the goal has 13 *Done when*
items and its *Approach* already names eight steps of work, two of which cannot be one session each. Step 3
("manifests and folder packs") is two coherent pieces - the pack source every later task reads files through,
and the manifest on top of it - so it is T3 and T4. goal.md's risk *Context size* asks for the spike and the
reader's implementation as separate tasks, which is T1 and T2. The remaining steps are one task each. Nothing
was split into a layer: every task leaves the repo green with behaviour a test can see.

Order and why:

1. **T1** is the spike *Approach* step 1 asks for: two candidate readers measured on a `content-read`-size
   file and checked on the line cases, before any public surface. It is also the only task that can run now
   (see *Blocked on the empty project* below), and the one task that needs no project at all.
2. **T2** builds the chosen reader, its tree and the content error type together, because the error type is
   what the reader's fault tests assert on and every later child adds its kinds to that one type.
3. **T3** builds the folder pack source before manifests, because a manifest is read through a pack and the
   path rule, the sorted file list and the containment checks are what make two machines agree on what a pack
   holds. **T4** then reads manifests through it and puts the pack-part check in Core.
4. **T5** adds zip packs and proves folder and zip are the same thing, so T6 onwards never cares which kind a
   pack is. The three fuzz targets sit in the tasks whose readers they drive (T2, T4, T5) rather than in a
   task of their own: a fuzz target is a test of the thing beside it.
5. **T6** (the lookup) and **T7** (load order) are the two halves the public loading API hands back; T6 takes
   a list in load order from its tests, so the two only need T4's manifests, not each other.
6. **T8** puts both behind `econ content validate` with stage (a) split into reading then ordering, which is
   where the precise-error tests live, and **T9** proves through the public API alone that a mod pack loads
   the way the base game does.
7. **T10** is last: the `engine:pack-order` scenario and its baseline, the gate in `../tradegame-game`, and
   the `origin/main` merge for `m1-determinism-analyzers` if it has landed.

Risks taken early, as the skill asks: *Line numbers* and the reader's cost are T1 (a spike of its own, because
a reader with the wrong shape or too slow would cost the `m3-defs-binding` lane as well as this one);
*Different machines, different file systems* and *Link tests on every machine* are T3; *Untrusted archives*
and *Line ends in test files* are T5 (the line-end half also in T2, where the first committed-or-generated
test files appear); *The pack ID `engine`* is T4; *Analyzers land later* is T10's last criterion.

**Blocked on the empty project.** `Economicon.Content` is not on `main` yet
(`git ls-tree origin/main -- src/Economicon.Content` is empty at 80a2784), and goal.md, *Approach* step 0 says
that until it lands only the spike is worked. So T1 starts now and T2 to T10 carry
`blocked_by: "waits on the empty Economicon.Content project reaching main"`. The orchestrating session
restarts the autopilot when it lands; an agent clears the field then, and each task merges `origin/main`
first.

**Owner files this plan expects to be touched**, all of them granted by goal.md, *Owner files this goal may
change*: `src/Economicon.Content/PublicAPI.*.txt` (T2, T3, T6) and `src/Economicon.Core/PublicAPI.*.txt` (T4,
for the pack-part check). T10 commits a new baseline entry for the owner's PC, which is a golden file the work
needs; re-recording an existing baseline stays the owner's. No process file is touched by any task.

**One thing T10 has to settle that the plan could not.** `econ bench` fails any scenario that allocates a
byte (`src/Economicon.Cli/JudgedRuns.cs`, `ScenarioJudgement.WhatTheZeroByteRuleSays`), and
`BenchmarkScenario` has no way to say otherwise, but `engine:pack-order` reads files and builds trees, so it
must allocate. goal.md, *Performance* states that loading runs as a background job and may allocate, so the
narrowest change that keeps the zero-byte rule for tick scenarios is the agent's to make with a decision
record; if the shape it needs would change how an existing scenario is judged, that is parked as a question.
