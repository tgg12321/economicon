---
name: new-goal
description: Brainstorm a new goal with the owner and turn it into an approved work/<goal>/goal.md - an interactive interview, never autonomous. Use when the owner wants to start, scope or plan new work of any size (a tweak, a feature, an epic), says "new goal", "let's build X", or asks to turn an idea into a goal.
argument-hint: [rough idea]
---

# Create a goal with the owner

The owner wants to end this conversation with a goal so clear that agents can complete it without asking
anything. This is a conversation, not a document dump. You never write or approve a goal on your own: the owner
confirms every section, and writing goal.md requires their approval (the guard hook asks them).

The template and the concreteness checks are in `docs/agents/goal-template.md` (in the engine repo; from a game
repo, `../economicon/docs/agents/goal-template.md`). Read it first.

Starting idea from the owner (may be empty): $ARGUMENTS

## 1. Understand the context (before asking anything)
- Read CLAUDE.md, the design doc sections the idea touches, `work/*/goal.md` and their status (existing and
  finished goals), and the code involved.
- Give the owner a short summary (a few lines): what exists today that's relevant, and anything in the design or
  earlier goals that already decides part of this.

## 2. Clarify, one question at a time
- Ask **one question per message**. Prefer multiple choice (AskUserQuestion) with your recommendation first and
  a one-line reason; use open questions only when the options aren't knowable.
- Work through, in roughly this order: the purpose (what problem, for whom, why now); what done looks like to
  the owner (what they will run or see); constraints and decisions already made; the performance budget (what
  must stay fast, at what world size, measured how); how a mod will reach what the goal adds (which parts are
  data, what a mod can add, patch, replace or remove); what is out of scope.
- Follow up on vague answers until they're observable ("fast" → how fast, measured how; "supports mods" → which
  mod operations).
- Stop asking when you could fill in every required section yourself. Don't interview the owner about
  technical minutiae: implementation choices (algorithms, exact rounding rules, which helper functions to
  include, naming, file layout, test method) are the agents' to research and decide, unless one carries a
  significant trade-off (see *Stop for the owner*). List them under *Agents decide*. Ask him only what passes
  the bar in the workflow doc, *Stop for the owner*: game-design and creative choices (always his: ask, and
  never suggest an answer), and design decisions with a significant trade-off in performance, portability,
  moddability, multiplayer and determinism, or how the engine works for players, game makers or modders,
  that would be costly to change later. Ask those in plain words, with the
  consequences of each option for him, not in the engine's terms. The test: would a reasonable owner who
  doesn't read code care about the consequence? If not, don't ask.
- Work out which owner-controlled files the work must change (`quality/protected-paths.txt`) and list them
  under *Owner files this goal may change*, so an unattended run does not stall on them.

## 3. Size it
- Propose a size (tweak / feature / epic, as defined in the template) with a reason, and confirm it.
- An epic gets a Breakdown into child goals, each a feature or tweak, with order and dependencies. Agree the
  breakdown with the owner. Only the epic's goal.md is written now; each child gets its own new-goal session
  later (offer to start the first one right after).

## 4. Choose an approach (feature and epic)
- Present two or three approaches with trade-offs and your recommendation. Keep them to a few lines each.
- Apply YAGNI: strip anything not needed for the *Done when* list.

## 5. Draft, section by section
- Present the draft in short pieces (one or two sections at a time) and ask whether each is right before moving
  on. Revise until the owner says yes.
- *Done when* gets the most care: every item checkable, each one something the adversary could try to falsify.
- *For the owner* comes first in the file and is what the owner reads on his phone: `**Name:**` (at most 40
  characters), `**Summary:**` (2 to 3 sentences, at most 280 characters), `**You'll get:**` (2 to 4 bullets,
  at most 80 characters each) and, for an epic, `**Parts:**` (one bullet per Breakdown child, in order,
  `` - `<child goal name>`: <plain name of at most 40 characters> ``). Plain words only, by the style rules
  in the workflow doc, *Write for the owner*. It restates what the owner approved and adds nothing to it.
- *Owner decides* holds only what passes the bar above, plus the guardrails (budgets, packages, owner files,
  weakened checks, departures from the design). Everything else goes under *Agents decide*.

## 6. Check it
- Run the concreteness checks from the template against the full draft and show the owner the result (one
  line per check). Fix every failure with the owner before going on.
- Show the complete goal.md once more and ask for explicit approval. On approval, set **Status: approved**.

## 7. Write it and hand it off
- Pick the goal name with the owner: short plain words, lowercase-hyphenated, no milestone codes (e.g.
  `exact-math`, not `m1-fixed-math`). It is the folder and branch name. Existing goals, and children an
  approved epic's Breakdown already names, keep their ids.
- Create its worktree: `pwsh scripts/worktree.ps1 new <name>`. Write `<worktree>/work/<name>/goal.md` (the owner
  approves the write) and its `status.md` (workflow doc, *Write for the owner*; e.g. `**Now:** Approved and
  waiting for an agent to start`, `**Health:** on-track`), then from the worktree:
  `git add work/<name>/goal.md work/<name>/status.md`, `git commit -m "docs: goal <name>"`,
  `git push -u origin goal/<name>`.
- Ask the owner how to start: run it unattended now (`pwsh scripts/autopilot.ps1 <name>` from the main checkout,
  started in the background), work it interactively in the worktree, or leave it for later.

## Changing an approved goal
If the owner wants to change a goal that is already approved (or being worked), run the same steps on the
existing goal.md: discuss the change, show the diff, re-run the checks, get approval. Note in the goal's
progress.md what changed and why, so working agents re-read it.
