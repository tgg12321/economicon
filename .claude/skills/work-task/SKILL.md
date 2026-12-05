---
name: work-task
description: Do the next task of a goal end to end, autonomously - pick it, build it test-first, verify, get it reviewed, commit, push, and log progress. Use for each session of autonomous goal work (the autopilot runs it), or when the owner says to continue a goal.
argument-hint: <goal-folder-name>
---

# Work one task

Goal folder: `work/$ARGUMENTS/`. You work alone; the owner is not watching. Decide what a careful senior
engineer would and keep going. Do one task per invocation.

## 1. Orient
- Confirm you are on the goal branch `goal/$ARGUMENTS` in its own worktree (`git branch --show-current`).
  If another agent might be using the same checkout, stop and use `scripts/worktree.ps1`.
- Read `goal.md`, `plan.json`, `progress.md` (latest entries first) and `questions.md` (owner answers unblock
  tasks: clear `blocked_by` for answered questions).
- Run `pwsh -NoProfile -File scripts/check.ps1`. If red, making it green is the task.

## 2. Pick
- The first task with `passes: false`, `blocked_by: null`, and all `depends` passing. If none is left and some
  are blocked, write a progress entry saying so and stop.
- Note the starting commit (`git rev-parse HEAD`): the reviewer needs it.

## 3. Build
- Follow the `tdd` skill: red, green, refactor, in small cycles.
- Commit at each green step that is a meaningful unit (`feat:`/`fix:`/`refactor:`/`test:`). Never commit red.
- If you are stuck after two genuinely different approaches, or the task needs something only the owner can
  decide (see Escalate), park it.

## 4. Verify
- `pwsh -NoProfile -File scripts/check.ps1 -Full` must be green.
- Check each acceptance criterion against a test that proves it.

## 5. Review
- Run the `reviewer` agent with the goal folder, task id and commit range (`<starting commit>..HEAD`). Fix every finding it marks required, re-run the
  check, and re-run the reviewer until PASS. If you disagree with a finding, say why in the progress entry
  instead of silently ignoring it.

## 6. Finish
- Set the task's `passes` to true in plan.json (nothing else in existing tasks changes). Append newly
  discovered work as new tasks at the end.
- Append to progress.md: date, task id, what changed, the evidence (check summary line, key test names), any
  decisions made and why, follow-ups noticed.
- Commit, then `git push -u origin goal/$ARGUMENTS`.

## Escalate (park, don't stop)
Park instead of guessing when the task would need: weakening/skipping/deleting a test or changing a golden
file; editing an owner-controlled file (quality/, build props, hooks, CI); a new package; a public API or
determinism or save-format change the design doesn't cover; a deviation from docs/design; or a decision the
goal leaves open that a sensible default can't settle.

To park: append to questions.md

```
## Q<n> (<task id>, <date>)
**Question:** <one specific question>
**Context:** <what you found, with file:line references>
**Options:** <the choices, with your recommendation first and why>
**Answer:** _(owner)_
```

set the task's `blocked_by` to `Q<n>`, get back to green (revert the attempt with `git checkout -- <files>` and
delete new files; never `git stash`, worktrees share it), commit, and move on to
the next unblocked task. Questions never stop the goal unless every remaining task is blocked.
