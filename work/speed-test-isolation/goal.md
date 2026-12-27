# Each speed scenario measured in a process of its own

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-26, drafted by the orchestrator; the owner approved running each scenario in its own process
  on 2026-12-25 ("Just go with your recommendations on those questions")
- **Repo:** economicon

## For the owner
**Name:** Fairer speed tests
**Summary:** The speed tests run one after another in one program, so an early one can make a later one look slower than it is. After this each one starts fresh, so a result means the same alone or in the full set.
**You'll get:**
- The same answer from one test alone or in the full set
- One crashed speed test no longer hides the others
- No limits changed

## Why
`docs/status/follow-ups.md` and `benchmarks/README.md` record that a scenario can read differently inside its suite
than on its own: what an earlier one left in the runtime (compiled code tiers, heap size, the graphics driver's state)
is in its numbers. Every baseline and budget is meant to describe the scenario alone.

## Done when
- [ ] **A suite run measures each scenario in its own process.** `econ bench <suite>` starts one child per scenario, one
      after another and never two at once, and puts their results together in the scenarios' order. The JSON keeps its
      schema; anything added is additive and documented. A run of one scenario may stay in the process it was started in.
- [ ] **It means the same.** `--only`, `--record`, `--against`, the baselines' comparison, the exit codes and the text
      output behave as before, shown by the existing tests without weakening one. A mod's scenario handed in by code
      that has no program of its own to start still runs, in-process, and the report says which way it was measured.
- [ ] **A child that dies is one failed scenario.** Its name and what it printed are in the report, the rest still run,
      and the exit code says a scenario failed. A stuck child is stopped at a time limit with everything it started, and
      a parent that is stopped leaves no child behind (tested on Windows).
- [ ] **It is shown to help.** An alternating comparison on the owner's PC of at least three scenarios that read
      differently in the suite today, alone against in the suite, before and after, is in progress.md; the time a whole
      suite takes before and after is beside it.
- [ ] **Old baselines are kept, and the misfits listed.** `docs/status/follow-ups.md` item 38 expects the baselines to
      need recording again, and the owner has not been asked that yet: no existing baseline is recorded again here. Every
      scenario whose numbers no longer fit its baseline, slower or faster, is listed with both numbers in questions.md as
      one question for the owner, with a recommendation. How a baseline says which way it was measured is decided here.
- [ ] **Gates and handoff**: checks green, final review passed, `benchmarks/README.md` and the follow-up line updated,
      summary written.

## Out of scope
New scenarios, new budgets, faster scenarios, and the simulation's own measurement tests.

## Permissions
`src/Economicon.Cli`, its tests, `benchmarks/README.md`, docs of this repo. Reuse `ChildProcess.cs` and `BenchPass.cs`
where they fit. No change to `scripts/`, `.claude/`, workflow documents, or `.github/`; if a CI job needs one, write the
exact change in questions.md and go on. Never stop a program this goal did not start.

## How to work here
Drawn scenarios open hidden windows only. Another goal (`even-frames`) edits the host's frame report: keep out of
`src/Economicon.Host`. The comparison on the owner's PC waits for the quiet window the orchestrator arranges: give that
task `blocked_by` that text and go on with the rest.

## How the owner will check it
1. Run `econ bench presentation --only` with one scenario, then the whole suite: that scenario's numbers agree.
