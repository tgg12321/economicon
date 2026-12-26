# Speed scenes for the developer tools, the idle game and the report flow

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-26, drafted by the orchestrator from the open measuring tasks of merged goals; approved under
  the owner's standing instruction to work through the remaining items on the orchestrator's recommendations
- **Parent:** m5-acceptance
- **Repo:** economicon

## For the owner
**Name:** The last speed measurements
**Summary:** Several finished parts have speed promises nobody has measured yet, because the test scenes for them were never built. This builds the scenes, so one quiet spell on your PC can settle them all.
**You'll get:**
- A repeatable speed test for each developer tool
- Speed numbers for the idle game on every screen
- One command that runs every measurement still open

## Why
Merged goals left their timing task open: `m5-devtools-console` T9, `m5-inspector-profiler` T10, `m5-mod-dev-mode`
T8, `m5-ui-control` T9, `m7-idle-game` T10, `report-hotkey` T10 and `m5-replay-scrubber` T8. Each task's acceptance in
its own `plan.json` is the statement of what is to be measured and against which budget. Most have no scene that
measures it. `m5-acceptance` and `m7-acceptance` need the numbers.

## What is already known
- The presentation scenes live in `src/Economicon.Cli` (`PresentationSuite.*.cs`, `BindLoad`, `ChartLoad`,
  `ThemeSwitchLoad`, `UiScene`); `benchmarks/README.md` says how rows, shapes, budgets and baselines work.
- `goal/speed-test-isolation` is moving each scenario of an acceptance run into a process of its own, in the same
  files, and is not merged. Put new scenes in new files, keep edits to shared ones small, and expect to merge it.
- The replay scrubber may merge to main just after this goal starts: merge main before working on its scene.
- `m5-ui-control` T9 and `m7-idle-game` T10 may already be measurable with what is there. Check before building.

## Done when
- [ ] **Every open measurement has a scene.** For each of the seven tasks above there is a scene or a documented
      command that measures every number its acceptance names, against the budget it names, and says in its output
      whether each limit held. Where a scene existed already, progress.md names it.
- [ ] **The scenes measure what they say.** Each new scene has a test that needs no quiet PC and no wall clock: it runs
      a short version and holds the counts that make the scene the one asked for (rows, plots, systems, commands per
      frame, widgets, workshops), and 0 bytes per frame where the acceptance asks for it.
- [ ] **One command runs them all.** A documented command runs every scene of this goal, one after another, keeps
      going after a miss, and leaves a result per scene.
- [ ] **Measured on a quiet PC.** Each scene is run in Release on the owner's PC in the quiet window the orchestrator
      arranges; the machine, command and numbers are in progress.md, a miss is recorded as a miss, and a scene inside
      all its limits gets its first baseline from five recorded runs.
- [ ] **Gates and handoff**: checks green, final review passed, summary written, listing for each of the seven tasks
      whether its acceptance is met.

## Out of scope
Making anything faster: a missed limit is reported with its evidence and a suspected cause, not fixed here. The
windowed frame pacing (`even-frames`). The process isolation (`speed-test-isolation`). Marking other goals' tasks as
passing: the orchestrator does that from this goal's summary.

## Permissions
New scenes, tests, fixtures and docs of this repo, and first baselines for rows that have none. No change to
`scripts/`, `.claude/`, workflow documents or other goals' text. No budget is loosened, no existing baseline is
recorded again.

## How to work here
- Scenes that draw run offscreen. Where an acceptance asks for a visible window, build and test it hidden, and leave
  the visible run to the quiet window.
- The heavy timing runs wait for the quiet window the orchestrator arranges: give that task `blocked_by` that text and
  go on with the rest. Short runs that check a scene works are fine at any time.
- Never stop another program to make the PC quieter.

## How the owner will check it
1. Read the table in the summary: one line per part, its limit, its number, and whether it held.
