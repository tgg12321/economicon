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
- When something genuinely needs the owner, park it in `questions.md` and keep working on other tasks. Don't
  stop to ask. Don't ask permission for things these rules already allow.

## Escalate to the owner (park a question) when a change would

- weaken, skip or delete a test, or change a golden (`.verified.*`) file;
- edit an owner-controlled path (listed in the engine's `quality/protected-paths.txt`: quality settings, build
  props, `.claude/`, `CLAUDE.md`, `docs/agents/`, `scripts/`, CI, licensing, golden files, goal statements).
  The guard hook asks the owner; `check.ps1` flags any such change on a goal branch;
- add a package not already listed in the engine's `quality/Packages.props`;
- change public API, the determinism contract or a save format in a way the design doesn't cover, or deviate
  from the design doc;
- or needs a decision the goal leaves open that a sensible default can't settle.

Everything else: decide as a careful senior engineer would, record the decision and why in `progress.md`.
