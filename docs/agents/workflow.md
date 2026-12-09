# Agent workflow (shared by Economicon and every game repo built on it)

## How work happens

The owner hands over goals and expects agents to work for long stretches without checking in.

- Goals live in `work/<goal>/` (see `work/README.md` in the engine repo): `goal.md` (owner), `plan.json`,
  `progress.md`, `questions.md`, `status.md`, `summary.md`. Skills: `new-goal` (always with the owner) → `plan-goal` →
  `work-task` (repeat) → `finish-goal`. Never start work the owner hasn't approved as a goal; if the owner asks
  for something new and non-trivial in conversation, offer to run `new-goal` for it.
- Every change is test-driven (`tdd` skill): red, green, refactor. Commit at each green step; never commit red.
- **Review once per goal, for whether it works.** A task is done when its tests and the fast check are green
  and its author has seen it working; there is no per-task review. The full check runs on CI at every push
  and once locally when the goal finishes. Each goal is reviewed once, as a whole, by
  the `adversary` agent before it goes to the owner as a pull request. Reviews block only on what changes
  whether the work functions (a goal item not met, a bug, important untested behavior, a broken speed budget,
  different results on different machines, something a mod cannot reach or an agent cannot see, a guardrail
  crossed). Wording, comments, naming and notes never
  block and never cost another review round.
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

## Write for the owner

The owner follows goals on a phone board that mirrors `work/<goal>/`, and does not read code. Each file he
reads has an owner layer written for him; the technical text beside it stays for agents. The layer:

| Field | Where | Limit |
|-------|-------|-------|
| `**Name:**` | goal.md, `## For the owner` (right after the header block) | 40 characters |
| `**Summary:**` | same | 2 to 3 sentences, 280 characters |
| `**You'll get:**` | same, bullets | 2 to 4 bullets, 80 characters each |
| `**Parts:**` (epics only) | same, bullets `` - `<child goal folder>`: <plain name> `` in Breakdown order | names 40 characters |
| `**Now:**` | status.md | 100 characters, present tense |
| `**Health:**` | status.md | `on-track`, `slowed` or `stuck` |
| `**Updated:**` | status.md | ISO 8601 UTC time, e.g. `2026-12-07T14:05:00Z` |
| `## Q<n> (<task>, <date>): ` heading | questions.md | a plain question, 80 characters |
| `**Decision:**` | questions.md, each `Q` entry, before the technical fields | 120 characters, ends with "?" |
| `**Why it matters:**` | same | 200 characters |
| `**Choices:**` | same, 2 to 4 bullets `- **<label>**: <what it means for you>`, the recommended one first and marked `- **<label>** (recommended): ...` (none for a creative question) | label 50, meaning 160 characters |
| `**Recommendation:**` | same (left out for a creative question) | 200 characters: why the recommended choice |
| `## A<n> (<task>, <date>): ` heading | questions.md | a plain statement of what was chosen, 90 characters |
| `**What changed for you:**` | summary.md, `## For the owner` (right under the title) | 1 to 3 bullets, 80 characters each |
| `**Before you merge:**` | same, followed by `## Details` (the technical summary) | 0 to 3 bullets, 100 characters each; the label with no bullets means nothing to check by hand |

The formats in full are in the `new-goal`, `work-task` and `finish-goal` skills. Style rules for every field:

- Written to the owner: "you", plain words, what he gets or has to choose. Sentence case.
- None of: milestone codes (M0, M1), design-doc references (§13, "principle 8"), task, question or assumption
  ids (T6, Q1, A2), file names or paths, code identifiers or anything in backticks, commit hashes, tool and
  package names he does not use himself (GitHub is fine), test jargon ("passes", "golden", "tier"). Say "the
  same result on every machine", not "deterministic"; "the build games ship as", not "NativeAOT". The ids the
  format itself requires are not breaches: the goal folder in backticks on each `**Parts:**` line, and the
  `Q<n> (<task>, <date>):` or `A<n> (<task>, <date>):` prefix of a question or assumption heading.
- Numbers only when they mean something to him ("1 comparison in 60", not "1,628,100 ns").
- No creative or game-design content: the layer restates what he approved; it never adds to it.
- The test for a line: would he understand it without opening another file?

status.md is the agents' file: rewrite it in every session (`work-task`, before marking the task done), when you
park a question, and at finish (`finish-goal`, before the adversary runs and again at the end, when the
parent epic's status.md is rewritten too). It holds the three lines and nothing else:

```
**Now:** Building the basic sums; the speed check came in under budget
**Health:** on-track
**Updated:** 2026-12-07T14:05:00Z
```

`on-track`: tasks are passing. `slowed`: work goes on, but something costs time (a parked question, a task
that needed a second approach, the goal growing past its plan). `stuck`: no task can be worked until the
owner answers, or the repo cannot be made green.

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

A technical question the goal leaves open does not stop the work, and does not go to the owner. Implementation
choices are yours (algorithms, exact rounding rules, which helper functions to include, naming, file layout,
test method) unless one carries a significant trade-off (see *Stop for the owner*). Research it, choose what the evidence supports, prove it with tests, record it in
`questions.md` as an assumption (the question, the options, what you chose and why, what it would cost to
change later) and carry on. The owner reads the full list at the end and may reverse any of them.

When unsure whether a choice is the owner's, ask yourself: would a reasonable owner who doesn't read code care
about the consequence? If not, decide.

## Stop for the owner (park the task, keep working on others)

Park a question in `questions.md` and leave the task blocked only when a change would

- make a **game-design or creative decision**: what the game is, its mechanics, content, balance, names, text,
  look or feel. Never decide or suggest these. Implement what the goal says and ask where it is unclear;
- make a **design decision with a significant trade-off** in performance, portability, moddability,
  multiplayer and determinism, or how the engine works for players, game makers or modders, **and** would be
  costly to change later. Bring the options with their consequences and your recommendation;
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
