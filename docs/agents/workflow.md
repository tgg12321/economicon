# Agent workflow (shared by Economicon and every game repo built on it)

## How work happens

The owner hands over goals and expects agents to work for long stretches without checking in.

- Goals live in `work/<goal>/` (see `work/README.md` in the engine repo): `goal.md` (owner), `plan.json`,
  `progress.md`, `questions.md`, `summary.md`. Skills: `new-goal` (always with the owner) → `plan-goal` →
  `work-task` (repeat) → `finish-goal`. Never start work the owner hasn't approved as a goal; if the owner asks
  for something new and non-trivial in conversation, offer to run `new-goal` for it.
- Every change is test-driven (`tdd` skill): red, green, refactor. Commit at each green step; never commit red.
- Every task is checked by the `reviewer` agent before it is marked done; every goal by the `adversary` agent
  before it goes to the owner as a pull request.
- **Your own branch, your own worktree, always.** Agents never work in the main checkout or on `main`, and never
  share a checkout. A goal gets branch `goal/<name>` in its own worktree (`pwsh scripts/worktree.ps1 new <name>`);
  so does any other change the owner asks for in a session.
- **Commit and push often.** Commit at every green step and push your branch right after each commit, so no
  work exists only in one folder. Pushing your own branch never waits for a review.
- **`main` is the owner's.** Work reaches `main` only through a pull request the owner merges, after the full
  check and the adversarial review. That is where the serious review happens. An agent pushes to `main` only
  when the owner tells it to in that session.
- You cannot end a turn while the repo is red (Stop hook). Fix it or revert to green.
- **The owner games on this PC while agents work.** `scripts/autopilot.ps1` runs every session inside a
  Windows job that keeps it and everything it starts off the game's cores and below normal priority
  (`scripts/agent-job.ps1`). Never assume a quiet machine: a check that only holds on an idle PC is wrong.
- The owner gives a goal and expects to hear back at the end. Technical decisions are yours: make them with
  evidence, log them and keep working. Stop a task only for the short list under "Stop for the owner". Don't
  ask permission for things these rules already allow.

## Decide with evidence

Whenever you choose how to build a mechanism (a tick loop, metrics gathering, a serialization format, a data
layout), research it before you choose. A first instinct from memory is not a decision.

- Look at how it is actually done: official documentation, the source of established libraries and engines,
  write-ups and postmortems, published measurements. Run a small experiment yourself when one would settle it.
- Compare at least two real options against this project's constraints (determinism, zero allocation, AOT,
  moddability, readability).
- Write a decision record in `progress.md`: the question, the options, the sources (links), any measurements,
  the choice and why. Cite only what you opened in this session, never a link from memory. Where no source
  exists, an experiment you ran and its numbers are the evidence.
- Prior art is evidence about trade-offs. Never copy another game's mechanics, content or design.
- **Build or adopt.** When an established package is the usual way to do a job and building it here is more
  than a small, closed piece of work (roughly: over 150 lines, or inputs you cannot list, such as every C#
  construct or every file a user might write), do not build it only because a package needs the owner. Park
  the package as a question with your recommendation and the evidence, and work on other tasks meanwhile.

## Keep the goal the size it was approved at

Work discovered on the way becomes a new task only when a *Done when* item is not met without it, or when
what the goal built is wrong for an input the goal's own use reaches. Everything else (a case nothing in the
repo reaches, a nicer design, more coverage of a helper) is a follow-up: one line in `progress.md`, listed in
the summary for the owner.

- A mechanism whose inputs cannot all be listed gets a boundary, not completeness: handle what the repo uses
  and fail with a clear message on anything else, with a test for that failure.
- When a goal has grown by more than half the tasks it was planned with, say so in `progress.md`. From then
  on only a *Done when* item that is not met earns a new task.
- Seconds of build, gate or test time are not worth a task or a question; minutes are. Frame, tick and
  allocation budgets stay exact.

## Log and continue (technical questions)

A technical question the goal leaves open does not stop the work. Choose what the evidence supports, record it
in `questions.md` as an assumption (the question, the options, what you chose and why, what it would cost to
change later) and carry on. The owner reads the full list at the end and may reverse any of them.

## Stop for the owner (park the task, keep working on others)

Park a question in `questions.md` and leave the task blocked only when a change would

- make a **game-design or creative decision**: what the game is, its mechanics, content, balance, names, text,
  look or feel. Never decide or suggest these. Implement what the goal says and ask where it is unclear;
- **weaken a check**: delete, skip or loosen a test, suppress an analyzer, loosen a performance budget or
  re-record a baseline, or change an existing golden (`.verified.*`) or declared public API (`PublicAPI.*.txt`) file the goal does
  not grant;
- edit an **owner-controlled file the goal does not grant**. The engine's `quality/protected-paths.txt` lists
  them (quality settings, build props, `.claude/`, `CLAUDE.md`, `docs/agents/`, `scripts/`, CI, licensing,
  golden files, declared public API files, goal statements). A goal.md grants specific ones under *Owner files this goal may change*; the
  guard hook and `check.ps1` allow exactly those on that goal's branch (and in a review worktree detached at
  one of its commits), and still hold a granted file to the
  build guards: it may gain package versions, jobs and settings the goal needs, never lose or switch off an
  existing one. Hooks, scripts, agent guidance, licensing, goal statements and the guard's own two lists
  (`quality/protected-paths.txt`, `quality/approved-exceptions.txt`) can never be granted;
- add a package the goal does not grant;
- change something goal.md lists under *Owner decides*, or depart from the design doc.
