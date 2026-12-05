---
name: plan-goal
description: Turn an owner's goal (work/<goal>/goal.md) into plan.json, a list of small tested tasks. Use when a goal folder has a goal.md but no plan.json, or the owner asks to plan a goal.
argument-hint: <goal-folder-name>
---

# Plan a goal

Input: `work/$ARGUMENTS/goal.md`, written by the owner. Never edit goal.md.

1. Read goal.md, CLAUDE.md, the relevant parts of `docs/design/`, and the code the goal touches.
2. Write down what "done" means for the owner as concrete, checkable outcomes. Every outcome must be provable
   by a test or a CLI run.
3. Split the work into tasks that each take one focused session or less and leave the repo green and useful:
   vertical slices, not layers. Order them so each builds on finished ones.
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
6. Anything in the goal that is ambiguous and that a sensible default can't settle: add it to questions.md
   (see the work-task skill for the format), make the default choice, note it in the task, and carry on.
7. Commit: `docs: plan <goal>`.

After planning, `plan.json` is a contract: implementing agents may only set `passes` and `blocked_by`, and may
append new tasks at the end when work is discovered. They never edit or delete existing tasks' acceptance
criteria; if a criterion is wrong, that is a question for the owner.
