# Agent workflow (shared by Economicon and every game repo built on it)

## How work happens

The owner hands over goals and expects agents to work for long stretches without checking in.

- Goals live in `work/<goal>/` (see `work/README.md` in the engine repo): `goal.md` (owner), `plan.json`,
  `progress.md`, `questions.md`, `status.md`, `summary.md`. Skills: `new-goal` (always with the owner) → `plan-goal` →
  `work-task` (repeat) → `finish-goal`. Never start work the owner hasn't approved as a goal; if the owner asks
  for something new and non-trivial in conversation, offer to run `new-goal` for it.
- Every change is test-driven (`tdd` skill): red, green, refactor. Commit at each green step; never commit red.
- **Review once per goal, for whether it works.** A task is done when its tests and the fast check are green
  and its author has seen it working; there is no per-task review. The full check runs on CI, on
  the goal's pull request, and nothing merges until it is green; a push to a branch without one starts nothing. It also
  runs once locally at finish when the goal changed what the graphics card draws (`src/Economicon.Render`,
  `src/Economicon.UI`, `src/Economicon.Host`, a shader or a presentation bench), because CI draws in software (owner,
  2026-12-23). Each goal is reviewed once, as a whole, by
  the `adversary` agent before it goes to the owner as a pull request. Reviews block only on what changes
  whether the work functions (a goal item not met, a bug, important untested behavior, a broken speed budget,
  different results on different machines, something a mod cannot reach or an agent cannot see, a guardrail
  crossed). Wording, comments, naming and notes never
  block and never cost another review round. The first round is the thorough one; a second round only
  confirms the first round's fixes, each with a test that fails when the fix is reverted, and sweeps nothing new.
- **Spend context on the task, not the repo.** A session reads its own task from plan.json, the latest
  progress entries and the goal.md sections the task names, and reads code by search and line range rather
  than whole files. Two small tasks in the same area may share a session; never more.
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

Whenever you choose how to build a mechanism with a real trade-off (a tick loop, metrics gathering, a
serialization format, a data layout), research it before you choose. A first instinct from memory is not a
decision. A routine choice, where one option clearly fits and the repo already does it that way or it is cheap
to change later, needs no research and gets one line in the progress entry: what you chose over what, and why.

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
- **weaken a check to get green**: delete, skip or loosen a test, suppress an analyzer or lower a rule,
  or switch a setting off because the work does not pass it; or **loosen a performance budget or re-record a
  baseline**, whatever the reason;
- edit a **process file**: `.claude/` (hooks, settings, skills, agents, rules), `CLAUDE.md`, `docs/agents/`,
  `scripts/`, licensing (`LICENSE`, `CLA.md`), a goal's `goal.md`, or the guard's own two lists
  (`quality/protected-paths.txt`, `quality/approved-exceptions.txt`). The guard hook asks the owner before
  any write to them and `check.ps1` is red on a goal branch that changes them;
- change something goal.md lists under *Owner decides*, or depart from the design doc.

**Big trade-offs: decide, log, keep going (owner, 2026-12-15).** The owner does not want work waiting on him
unless it is a showstopper. A design decision with a significant trade-off that would be costly to change
later, or a new package goal.md does not name (its licence must be AGPL-compatible), is not parked: research
it, take your recommended option, and record it in `questions.md` as an assumption whose heading starts
`A<n> (<task>, <date>): Owner review:` so it stands out when he reads the list. Prefer the option that is
cheaper to reverse when the evidence is close.

## Settings and test changes are yours, with a reason

A legitimate change the work needs is not a question for the owner: a quality or analyzer setting
(`quality/`, `.editorconfig`, `Directory.Build.*`, `global.json`), CI, a golden (`.verified.*`) file that
records an intended change, a declared public API file, an analyzer that must configure generated-code
analysis, a test renamed or rewritten because the task changes that behavior. `quality/protected-paths.txt`
marks these files `open`: the guard hook lets the writes through. Make the change as narrow as you can and
give a one-line reason in progress.md.

`check.ps1` lists such changes, and every line its guard scan finds worth a look (a suppression, a skipped,
removed or renamed test, a changed analysis setting or package version, a CI step removed or allowed to fail,
a generated-code file), under "Notes for review (not failures)" with the file and line. Notes never make the
check red. The adversary reads them at finish: a note with no reason, or one that hides a real failure (a
removed test that was catching a bug, a suppression over a real defect, a loosened budget), is a guardrail
finding; the rest go to the owner as a list in the summary's Details. A line the owner approves in
`quality/approved-exceptions.txt` gives no note.

What stays blocked outright: history-destroying git (force push, pushing to or deleting `main`,
`reset --hard`, `git clean`, force-deleting branches, expiring the reflog), merging pull requests, `gh` commands
outside a read-and-create-PR set (those go to the owner), writes outside the repo, the process files above,
and in a goal worktree `.claude/settings.local.json` (it can switch the hooks off) and `*proj.user` files
(MSBuild imports them unseen). Tests must pass: a skipped or inconclusive test fails the check.
