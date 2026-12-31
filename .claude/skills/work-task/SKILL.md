---
name: work-task
description: Do the next task of a goal end to end, autonomously - pick it, build it test-first, verify it works, commit, push, and log progress. Use for each session of autonomous goal work (the autopilot runs it), or when the owner says to continue a goal.
argument-hint: <goal-folder-name>
---

# Work one task

Goal folder: `work/$ARGUMENTS/`. You work alone; the owner is not watching. Decide what a careful senior
engineer would and keep going. Do one task per invocation, or two when the plan allows it (see *Pick*).

Do the task yourself, in this session. Do not hand it to a subagent: that is only for a live session the
owner asked to continue a goal (see the last section). No review agent runs per task: the goal is reviewed
once, as a whole, at the end (`finish-goal`). Never end your turn while a subagent or background command you started is still running:
an unattended session stops them ten minutes later and their work is lost.

## 1. Orient
- Confirm you are on the goal branch `goal/$ARGUMENTS` in its own worktree (`git branch --show-current`).
  If another agent might be using the same checkout, stop and use `scripts/worktree.ps1`.
- Read only what the task needs; context is the main cost of a session.
  - plan.json: the task list as one line each (id, passes, blocked_by, title), then the full entry of the task
    you pick, e.g. `python -c "import json;t=json.load(open('work/$ARGUMENTS/plan.json'))['tasks'];[print(x['id'],x['passes'],x.get('blocked_by'),x['title']) for x in t]"`.
  - goal.md: the *Done when* items and the sections the task names, found with `grep -n`, not the whole file.
  - progress.md: the last three or four entries (`tail`), plus any decision record the task builds on (grep
    for it).
  - questions.md: grep for open questions and owner answers (owner answers unblock tasks: clear `blocked_by`
    for answered questions).
- Read code the same way: `grep -n` for the symbol, then the line range you need. Open a whole file only when
  you are about to change most of it.
- Where the `codex` skill is available, hand it broad code searches and small, closed checks ("where is X
  used", "does this diff break Y"), and verify what it returns. It is optional: an autopilot session without it
  does the work itself.
- For searches and fact-gathering that would otherwise pull many files into your context, use the `scout`
  agent (read-only, cheaper model) and read only the lines it points to. Never use it to decide, review or
  write code, and never treat its "not found" as proof something is absent; check that yourself.
- Run `pwsh -NoProfile -File scripts/check.ps1`. If red, making it green is the task. Check the branch's
  CI (`gh run list --branch goal/$ARGUMENTS --limit 3`). Act only on a failed job (cancelled by the hosted
  queue does not count) when no newer run is in progress or green. Reproduce it locally with the failing
  test's filter; if it reproduces, fix it, push, and then go on to pick a task in this same session.

## 2. Pick
- The first task with `passes: false`, `blocked_by: null`, and all `depends` passing. If none is left and some
  are blocked, write a progress entry saying so, rewrite `status.md` (Health `stuck`) and stop.
- **A second task in the same session:** when the first task was small, and the next workable task is small
  too and works in the same files or area, do it next in this session after the first is finished (steps 3 to
  6, its own commit and progress entry). Never more than two, and never a second one after a task that needed
  a second approach, parked a question, or left the session's context large. When in doubt, stop after one.

## 3. Build
- Follow the `tdd` skill: red, green, refactor, in small cycles.
- Commit at each step whose touched projects' fast tests are green and that is a meaningful unit
  (`feat:`/`fix:`/`refactor:`/`test:`), and push right after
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
- `pwsh -NoProfile -File scripts/check.ps1` (the fast check) must be green. Run it once here, when the work is
  done, and again only after a change it asked for. It builds and tests what changed since it was last green
  in this checkout. Run it in the foreground with the longest timeout; never start it in the background and
  sleep, because a sleep goes on after the check has ended. The full check runs on CI, on the
  goal's pull request; run it here only when the task added or changed slow tests, and then run
  just those (`dotnet test tests/<Project> --filter "FullyQualifiedName~<Name>"`). If CI reports a red full
  check from an earlier push, fixing it comes first.
- Check each acceptance criterion against a test that proves it.
- Look at what you built, not only at the tests: run it through the `econ` CLI or the control API (a scenario,
  a state query, a field image, a screenshot, the UI tree) and confirm it is what goal.md describes. Note what
  you looked at in the progress entry.

## 5. Look over your own change
- Read your diff once, for what matters: does it do what the task asked, is there a bug on an input the goal
  reaches, is behavior the task adds untested, does it break the same-result-on-every-machine, speed,
  moddability or visibility rules, and does every trade-off it chose have its decision record.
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

## A realism mark that will not be met
A realism mark compares what a simulated world came out like with a published figure of the real one: how much land,
how much rain in a band, how round an orbit. Make two honest tries at one, by different causes, counting the tries of
earlier sessions. If it is still missed (owner, 2026-12-30):
- Keep the better try. Don't tune another number to hide the miss and don't move the mark.
- Write the gap in progress.md under `### Marks missed`: the mark and its source, what was reached, the two tries, the
  likely cause. Print the figure beside the published one in the test; assert only what holds from a source.
- The task passes with that mark missed when everything else in it holds. Say the miss in the goal's summary, in
  plain words. Open no new task for it.
This is never for a crash, a number that breaks, a wrong equation, matter or energy lost, a run that does not repeat,
a missing feature or a time budget. Those are bugs or the owner's to decide, as before.

## Decide, assume or park
The workflow doc has the rules (*Decide with evidence*, *Log and continue*, *Stop for the owner*). In a task:

**Choosing a mechanism with a real trade-off** (a data layout, a format, a loop, an algorithm where the
options differ in speed, determinism, moddability or what is hard to change later): research it first and
append a decision record to progress.md:

```
### Decision: <the question> (<task id>, <date>)
**Options:** <at least two, each with what the sources and measurements say>
**Sources:** <links you opened in this session, or the experiment you ran and its numbers; never from memory>
**Chosen:** <the option and why it fits this project>
```

**A routine choice** (one option clearly fits and the rest of the repo already does it that way, or it is
cheap to change later): no research, no record beyond one line in the progress entry: `Chose <x> over <y>:
<why>.`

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

A design decision with a significant trade-off that is costly to change later, or a package goal.md does not
name, is an assumption too: take your recommendation and start its heading `A<n> (<task>, <date>): Owner
review:` (workflow doc, *Big trade-offs*).

**A question only the owner can answer** (a game-design or creative decision; weakening a check to get green,
loosening a performance budget or re-recording a baseline; a process file; something under *Owner decides*;
a departure from docs/design): park it.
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
