# Goals

Each folder here is one goal: a piece of work the owner hands to agents to complete autonomously.

## Starting a goal (owner)

1. Create `work/<goal-name>/goal.md` (lowercase-hyphenated name, e.g. `m0-foundations`). Write what you want and
   why, what done looks like to you, and anything you already know you don't want. Plain language is fine;
   agents plan from it but never edit it.
2. Run `pwsh scripts/autopilot.ps1 <goal-name>`, or open Claude Code in the goal's worktree
   (`pwsh scripts/worktree.ps1 new <goal-name>`) and say "work the goal <goal-name>".
3. Check in whenever you like: `progress.md` says what happened, `questions.md` holds anything waiting on you.
   Answer a question by filling in its **Answer:** line and committing on the goal branch; agents pick it up on
   their next session.
4. When the goal is done you get a pull request with `summary.md` as its description. Merging is yours.

## Files in a goal folder

| File | Written by | Purpose |
|------|-----------|---------|
| `goal.md` | owner | What and why. Agents never edit it. |
| `plan.json` | agents (`plan-goal`) | Tasks with acceptance criteria. After planning, agents only set `passes` / `blocked_by` and append tasks. |
| `progress.md` | agents | Append-only session log: what changed, evidence, decisions, follow-ups. |
| `questions.md` | agents ask, owner answers | Decisions only the owner can make. Parked, never blocking other tasks. |
| `summary.md` | agents (`finish-goal`) | Hand-off: what was built, how to see it, adversary verdict, open items. |

## Parallel work

Every goal runs on its own branch (`goal/<name>`) in its own worktree, a sibling folder `<repo>--<name>`.
Two agents never share a checkout, so they can't overwrite each other's work.
