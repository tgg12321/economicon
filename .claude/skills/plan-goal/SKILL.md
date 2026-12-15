---
name: plan-goal
description: Turn an owner's goal (work/<goal>/goal.md) into plan.json, a list of small tested tasks. Use when a goal folder has a goal.md but no plan.json, or the owner asks to plan a goal.
argument-hint: <goal-folder-name>
---

# Plan a goal

Input: `work/$ARGUMENTS/goal.md`, written by the owner. Never edit goal.md.

1. Read goal.md, CLAUDE.md, the relevant parts of `docs/design/`, and the code the goal touches. Only an
   approved goal is planned (`Status: approved`); an epic is never planned directly, only its child goals.
2. The outcomes are goal.md's *Done when* items, copied verbatim into `outcomes`. Every task's acceptance
   criteria trace back to one of them, and together the tasks cover all of them. Follow *Decisions already
   made* and *Approach*; what goal.md lists under *Owner decides* is never decided by an agent.
3. Split the work into **6 to 8 tasks** (a goal that truly needs more may have up to 10; say why in
   progress.md). A task is a coherent piece of behavior one session finishes in about 30 to 45 minutes: up to
   five acceptance criteria, related changes grouped together. A small task (one or two criteria, about 15
   minutes) is fine when it stands on its own; the session may pair it with the next small task in the same
   area, so order such tasks next to each other. Every task pays a fixed cost (a fresh session,
   reading the goal, the checks), so a task that is only a test, a doc record or a single helper belongs
   inside the task whose behavior it proves. Fold the recurring pieces in too: measuring a new speed scenario
   and recording its first baseline go with the work they measure, a spike goes with the first task that uses
   its answer unless the risk is big enough to stop the goal. Do not plan a task that only re-runs gates or
   waits on CI: `finish-goal` confirms the full check and CI once, at the end. Each task leaves the repo green
   and useful: vertical slices, not layers. Order them so each builds on finished ones.
4. Write `work/$ARGUMENTS/plan.json`:

```json
{
  "goal": "<goal folder name>",
  "outcomes": ["<checkable outcome from step 2>"],
  "tasks": [
    {
      "id": "T1",
      "title": "<imperative, specific>",
      "acceptance": ["<observable behavior a test will prove>"],
      "depends": [],
      "passes": false,
      "blocked_by": null
    }
  ]
}
```

5. Create `work/$ARGUMENTS/progress.md` (`# Progress` plus a dated "Planned N tasks" entry) and
   `work/$ARGUMENTS/questions.md` (`# Questions for the owner`).
6. Plan the risky parts first: anything under *Risks and unknowns* is proved or disproved early, inside the
   first task that uses the answer, or as a spike of its own only when the risk could stop the goal (step 3). A task that has to choose a mechanism starts with the research: its first acceptance
   criterion is the decision record (workflow doc, *Decide with evidence*). When a task must change a settings,
   CI, golden or public API file, say which in the task; that is the agent's to do, with a reason in
   progress.md. A task never needs a process file (`.claude/`, `CLAUDE.md`, `docs/agents/`, `scripts/`,
   licensing, goal.md): that is a question for the owner.
7. If something technical is still open, choose what the evidence supports, log it in questions.md as an
   assumption (see the work-task skill for the format), note it in the task and carry on. Implementation
   choices are yours unless one carries a significant trade-off (see *Stop for the owner*). Park a question
   only when it passes the bar in the workflow doc, *Stop for the owner* (a creative choice; a significant
   trade-off in performance, portability, moddability, multiplayer and determinism, or how the engine works
   for players, game makers or modders, that is costly to change later; or a guardrail), with the plain
   fields the work-task skill gives, and set `blocked_by` on the tasks that need the answer.
8. Write `work/$ARGUMENTS/status.md` for the owner (workflow doc, *Write for the owner*; e.g. `**Now:**
   Planned in 12 steps; starting with a speed test`). Write it after any questions are parked, so its
   **Health** counts them (`slowed` with a parked question, `stuck` if no task can start).
9. Commit: `docs: plan <goal>`.

After planning, `plan.json` is a contract: implementing agents may only set `passes` and `blocked_by`, and may
append new tasks at the end when discovered work earns one (workflow doc, *Keep the goal the size it was
approved at*). They never edit or delete existing tasks' acceptance
criteria; if a criterion is wrong, that is a question for the owner.
