---
name: work-task
description: Do the next task of a goal end to end, autonomously - pick it, build it test-first, verify, get it reviewed, commit, push, and log progress. Use for each session of autonomous goal work (the autopilot runs it), or when the owner says to continue a goal.
argument-hint: <goal-folder-name>
---

# Work one task

Goal folder: `work/$ARGUMENTS/`. You work alone; the owner is not watching. Decide what a careful senior
engineer would and keep going. Do one task per invocation.

Do the task yourself, in this session. Do not hand it to a subagent: that is only for a live session the
owner asked to continue a goal (see the last section). The `reviewer` runs in the foreground, and you wait
for its report. Never end your turn while a subagent or background command you started is still running:
an unattended session stops them ten minutes later and their work is lost.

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
- Commit at each green step that is a meaningful unit (`feat:`/`fix:`/`refactor:`/`test:`), and push right after
  each commit (`git push -u origin goal/$ARGUMENTS`) so the work is never only local. Never commit red.
- Owner-controlled files: edit only the ones goal.md lists under *Owner files this goal may change*, and only
  for the purpose it gives.
- If you are stuck after two genuinely different approaches, or the task needs something only the owner can
  decide (see *Decide, assume or park*), park it.

## 4. Verify
- `pwsh -NoProfile -File scripts/check.ps1 -Full` must be green.
- Check each acceptance criterion against a test that proves it.
- Look at what you built, not only at the tests: run it through the `econ` CLI or the control API (a scenario,
  a state query, a field image, a screenshot, the UI tree) and confirm it is what goal.md describes. Note what
  you looked at in the progress entry.

## 5. Review
- Run the `reviewer` agent with the goal folder, task id and commit range (`<starting commit>..HEAD`). Fix every finding it marks required, re-run the
  check, and re-run the reviewer until PASS. If you disagree with a finding, say why in the progress entry
  instead of silently ignoring it.

## 6. Finish
- Set the task's `passes` to true in plan.json (nothing else in existing tasks changes). Append newly
  discovered work as a new task at the end only when it earns one (workflow doc, *Keep the goal the size it
  was approved at*); otherwise write it down as a follow-up.
- Append to progress.md: date, task id, what changed, the evidence (check summary line, key test names), any
  decisions made and why, follow-ups noticed.
- Commit, then `git push -u origin goal/$ARGUMENTS`.

## Several tasks in one interactive session
Never in an autopilot session (`claude -p`, started by `scripts/autopilot.ps1`). When the owner asks a live session to continue a goal, that session only orchestrates, so its context stays
small however long the goal runs. (Unattended, `scripts/autopilot.ps1` does the same with a fresh session per
task.)
- For each task, start a fresh general-purpose subagent in the goal's worktree and tell it to follow this skill
  for `$ARGUMENTS` and do exactly one task. Run them one at a time: they share the checkout.
- Keep only its report: the task id, passed or parked, and the check summary line. Confirm it against
  plan.json, then start the next one.
- Don't read the task's code or build anything in the orchestrating session. If a subagent could not start the
  reviewer itself, run the reviewer on its commit range and send the findings back to that subagent.
- Stop when no task is workable, and tell the owner what passed and what is parked in questions.md.

## Decide, assume or park
The workflow doc has the rules (*Decide with evidence*, *Log and continue*, *Stop for the owner*). In a task:

**Choosing a mechanism:** research it first and append a decision record to progress.md:

```
### Decision: <the question> (<task id>, <date>)
**Options:** <at least two, each with what the sources and measurements say>
**Sources:** <links you opened in this session, or the experiment you ran and its numbers; never from memory>
**Chosen:** <the option and why it fits this project>
```

**A technical question the goal leaves open:** choose what the evidence supports, append to questions.md, and
keep going. The task is not blocked.

```
## A<n> (<task id>, <date>): assumed
**Question:** <one specific question>
**Options:** <the choices and the evidence for each>
**Chosen:** <what you did and why>
**To change it later:** <what would have to be redone>
```

**A question only the owner can answer** (a game-design or creative decision, weakening a check, an
owner-controlled file or a package goal.md does not grant, something under *Owner decides*, a departure from
docs/design): park it. Append to questions.md

```
## Q<n> (<task id>, <date>)
**Question:** <one specific question>
**Context:** <what you found, with file:line references>
**Options:** <the choices, with your recommendation first and why; for a creative question, the choices
only, with no recommendation>
**Answer:** _(owner)_
```

set the task's `blocked_by` to `Q<n>`, get back to green (revert the attempt with `git checkout -- <files>` and
delete new files; never `git stash`, worktrees share it), commit, and move on to
the next unblocked task. Questions never stop the goal unless every remaining task is blocked.
