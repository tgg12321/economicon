---
name: work-task
description: Do the next task of a goal end to end, autonomously - pick it, build it test-first, verify it works, commit, push, and log progress. Use for each session of autonomous goal work (the autopilot runs it), or when the owner says to continue a goal.
argument-hint: <goal-folder-name>
---

# Work one task

Goal folder: `work/$ARGUMENTS/`. You work alone; the owner is not watching. Decide what a careful senior
engineer would and keep going. Do one task per invocation.

Do the task yourself, in this session. Do not hand it to a subagent: that is only for a live session the
owner asked to continue a goal (see the last section). No review agent runs per task: the goal is reviewed
once, as a whole, at the end (`finish-goal`). Never end your turn while a subagent or background command you started is still running:
an unattended session stops them ten minutes later and their work is lost.

## 1. Orient
- Confirm you are on the goal branch `goal/$ARGUMENTS` in its own worktree (`git branch --show-current`).
  If another agent might be using the same checkout, stop and use `scripts/worktree.ps1`.
- Read `goal.md`, `plan.json`, `progress.md` (latest entries first) and `questions.md` (owner answers unblock
  tasks: clear `blocked_by` for answered questions).
- Run `pwsh -NoProfile -File scripts/check.ps1`. If red, making it green is the task. Check the branch's
  CI (`gh run list --branch goal/$ARGUMENTS --limit 3`). Act only on a failed job (cancelled by the hosted
  queue does not count) when no newer run is in progress or green. Reproduce it locally with the failing
  test's filter; if it reproduces, fix it, push, and then go on to pick a task in this same session.

## 2. Pick
- The first task with `passes: false`, `blocked_by: null`, and all `depends` passing. If none is left and some
  are blocked, write a progress entry saying so, rewrite `status.md` (Health `stuck`) and stop.

## 3. Build
- Follow the `tdd` skill: red, green, refactor, in small cycles.
- Commit at each green step that is a meaningful unit (`feat:`/`fix:`/`refactor:`/`test:`), and push right after
  each commit (`git push -u origin goal/$ARGUMENTS`) so the work is never only local. Never commit red.
- Settings, CI, golden (`.verified.*`) and declared public API files (`quality/protected-paths.txt` marks them
  `open`): change them when the work needs it, as narrowly as you can, never to get green, with a one-line
  reason in progress.md. `check.ps1` lists such changes under "Notes for review"; notes are not failures.
  The process files (`.claude/`, `CLAUDE.md`, `docs/agents/`, `scripts/`, licensing, goal.md, the guard's two
  lists) stay the owner's: the hook asks him and `check.ps1` is red.
- If you are stuck after two genuinely different approaches, or the task needs something only the owner can
  decide (see *Decide, assume or park*), park it. A technical choice is not the owner's unless it carries a
  significant trade-off (see *Stop for the owner*): decide it.

## 4. Verify
- `pwsh -NoProfile -File scripts/check.ps1` (the fast check) must be green. The full check runs on CI at every
  push and once locally at finish; run it here only when the task added or changed slow tests, and then run
  just those (`dotnet test tests/<Project> --filter "FullyQualifiedName~<Name>"`). If CI reports a red full
  check from an earlier push, fixing it comes first.
- Check each acceptance criterion against a test that proves it.
- Look at what you built, not only at the tests: run it through the `econ` CLI or the control API (a scenario,
  a state query, a field image, a screenshot, the UI tree) and confirm it is what goal.md describes. Note what
  you looked at in the progress entry.

## 5. Look over your own change
- Read your diff once, for what matters: does it do what the task asked, is there a bug on an input the goal
  reaches, is behavior the task adds untested, does it break the same-result-on-every-machine, speed,
  moddability or visibility rules, and does every mechanism it chose have its decision record.
  Fix what you find. Do not polish wording, comments or notes; nobody reviews them per task.
- Rewrite `status.md` for the owner (workflow doc, *Write for the owner*): `**Now:**` what is happening,
  present tense, at most 100 characters (e.g. "Building the basic sums; 3 of 9 steps done"), `**Health:**`
  (`on-track`, `slowed` or `stuck`) and `**Updated:**` (the current time in ISO 8601 UTC; read it from the
  clock, e.g. `date -u +%Y-%m-%dT%H:%M:%SZ`, never guess it).

## 6. Finish
- Set the task's `passes` to true in plan.json (nothing else in existing tasks changes). Append newly
  discovered work as a new task at the end only when it earns one (workflow doc, *Keep the goal the size it
  was approved at*); otherwise write it down as a follow-up.
- Append to progress.md: date, task id, what changed, the evidence (check summary line, key test names), any
  decisions made and why, a one-line reason for each "Notes for review" entry your change added, follow-ups
  noticed.
- `status.md` was rewritten in step 5; rewrite it too at the end of any session that ends
  early, and when you park a question.
- Commit, then `git push -u origin goal/$ARGUMENTS`.

## Several tasks in one interactive session
Never in an autopilot session (`claude -p`, started by `scripts/autopilot.ps1`). When the owner asks a live session to continue a goal, that session only orchestrates, so its context stays
small however long the goal runs. (Unattended, `scripts/autopilot.ps1` does the same with a fresh session per
task.)
- For each task, start a fresh general-purpose subagent in the goal's worktree and tell it to follow this skill
  for `$ARGUMENTS` and do exactly one task. Run them one at a time: they share the checkout.
- Keep only its report: the task id, passed or parked, and the check summary line. Confirm it against
  plan.json, then start the next one.
- Don't read the task's code or build anything in the orchestrating session.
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
keep going. The task is not blocked. This covers every implementation choice (algorithms, exact rounding
rules, which helper functions to include, naming, file layout, test method) unless one carries a significant
trade-off (see *Stop for the owner*). Research it, prove it with tests, record it; the owner sees the list at
the end.

```
## A<n> (<task id>, <date>): <what was chosen, in plain words, at most 90 characters>
**Question:** <one specific question>
**Options:** <the choices and the evidence for each>
**Chosen:** <what you did and why>
**To change it later:** <what would have to be redone>
```

**A question only the owner can answer** (a game-design or creative decision; a design decision with a
significant trade-off in performance, portability, moddability, multiplayer and determinism, or how the
engine works for players, game makers or modders, that would be costly to change later; weakening a check to
get green, loosening a performance budget or re-recording a baseline; a process file; a package goal.md does
not name; something under *Owner decides*; a departure from docs/design): park it.
When unsure, ask yourself whether a reasonable owner who doesn't read code would care about the consequence;
if not, it is an assumption above, not a question. Append to questions.md, the plain fields first (workflow
doc, *Write for the owner*: no ids, codes, file or code names, design references or jargon):

```
## Q<n> (<task id>, <date>): <the decision as a plain question, at most 80 characters>
**Decision:** <at most 120 characters, a question ending with "?">
**Why it matters:** <at most 200 characters: what it changes for the game, the engine or him>
**Choices:**
- **<label, at most 50 characters>** (recommended): <what it means for you, at most 160 characters>
- **<label>**: <what it means for you: speed, what players or modders notice, cost, what is hard to change later>
**Recommendation:** <at most 200 characters: why the recommended choice>
**Question:** <one specific technical question>
**Context:** <what you found, with file:line references>
**Options:** <the choices in technical terms, the recommended one first, with why, and the evidence for each>
**Answer:** _(owner)_
```

Two to four choices, exactly one marked ` (recommended)` and listed first. For a creative question, mark
none and leave the recommendation out: the choices only.

set the task's `blocked_by` to `Q<n>`, rewrite `status.md` (Health `slowed`, or `stuck` if no task is left to
work), get back to green (revert the attempt with `git checkout -- <files>` and
delete new files; never `git stash`, worktrees share it), commit, and move on to
the next unblocked task. Questions never stop the goal unless every remaining task is blocked.
