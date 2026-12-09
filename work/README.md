# Goals

Each folder here is one goal: a piece of work the owner hands to agents to complete autonomously.

## Starting a goal (owner)

1. In Claude Code, run `/new-goal <rough idea>`. It interviews you one question at a time, sizes the goal
   (tweak, feature or epic), proposes approaches, drafts `goal.md` from `docs/agents/goal-template.md` section
   by section with you, checks that every "Done when" item is concrete, and writes it only with your approval.
   Epics are split into child goals, each created the same way.
2. Run `pwsh scripts/autopilot.ps1 <goal-name>` (only approved, non-epic goals run), or open Claude Code in the
   goal's worktree (`pwsh scripts/worktree.ps1 new <goal-name>`) and say "work the goal <goal-name>".
3. Check in whenever you like: `status.md` says in one line what is happening now, `progress.md` says what
   happened, `questions.md` holds what is waiting on you (`Q` entries) and the technical assumptions agents
   made and carried on with (`A` entries).
   Answer a question by filling in its **Answer:** line and committing on the goal branch; agents pick it up on
   their next session.
4. When the goal is done you get a pull request with `summary.md` as its description. Merging is yours.

Agents ask you only for game-design and creative choices; design decisions with a significant trade-off in
performance, portability, moddability, multiplayer and determinism, or how the engine works for players, game
makers or modders, that would be costly to change later; something under the goal's *Owner decides*; and the
guardrails: weakening a check to get green, loosening a speed budget, the workflow's own files (hooks,
scripts, agent rules, goal statements), new packages, departing from the design doc. Settings, CI and golden
file changes the work needs are theirs, each with a reason; the summary lists the noteworthy ones.
Everything else is theirs to research, test, decide and list for you at the end.

Everything you read has a plain-language layer on top (`## For the owner` in goal.md and summary.md,
status.md, the plain fields of each question); the technical text beneath it is for agents. The fields and
their limits are in `docs/agents/workflow.md`, *Write for the owner*.

## Files in a goal folder

| File | Written by | Purpose |
|------|-----------|---------|
| `goal.md` | owner | What and why, with the plain `## For the owner` layer at the top. Agents never edit it. |
| `status.md` | agents | Three lines for the owner: **Now**, **Health** (`on-track`, `slowed`, `stuck`), **Updated**. Rewritten in every session before the task is marked done, when a question is parked, and at finish. |
| `plan.json` | agents (`plan-goal`) | Tasks with acceptance criteria. After planning, agents only set `passes` / `blocked_by` and append tasks. |
| `progress.md` | agents | Append-only session log: what changed, evidence, decisions, follow-ups. |
| `questions.md` | agents ask, owner answers | `Q` entries: decisions only the owner can make, parked without blocking other tasks. `A` entries: technical assumptions agents made and continued with, for the owner to review at the end. |
| `summary.md` | agents (`finish-goal`) | Hand-off: `## For the owner` (what changed for you, what to check before you merge), then what was built, how to see it, adversary verdict, open items. |

## Parallel work

Every goal runs on its own branch (`goal/<name>`) in its own worktree, a sibling folder `<repo>--<name>`.
Two agents never share a checkout, so they can't overwrite each other's work.
