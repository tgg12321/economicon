# Progress

## Orchestrator note (2026-12-22): lanes beside this one, Mac runs, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional captures are fine.
- Build and test everything else. A task that needs owner-PC timing goes last, marked blocked with "waits on the
  owner's PC being free for performance runs". That is a wait, not an owner question, and it never counts as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

**CI layout since 2026-12-22 (owner approved), and what it changes here:** Windows, Linux and ARM Linux run on every
push; the Mac runs only on `main`, nightly and in runs started by hand (`.github/ci-machines.ps1`). Where goal.md says
"every push on all three systems", wire the Mac's captures into that same Mac job; do not add the Mac back to pushes.
- This goal still needs Mac pictures before it merges: the two macOS references, and the Mac's half of the deliberate
  sprite movement. They come from a run started by hand on the branch. If your tools refuse to start one, push the
  branch, mark the task blocked with "waits on a Mac run of <branch>, started by the orchestrator", and go on with the
  others. That is a wait, not an owner question. Gather what needs the Mac into as few runs as you can.
- Never take a Mac reference from another system, and never let a missing reference pass.
- Quality tests are their own CI job (`check.ps1 -Tests Engine|Quality|All`); keep added CI time small.

Lanes run in parallel, up to five at a time on this PC. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `.github/macos-gate.slnf`.
- `m6-mod-sdk` also edits `.github/workflows/ci.yml` (packing). Keep your steps together and leave other steps alone.
- `m4-d3d12-frame-budget` owns the drivers and the bench host rows. `m6-mod-loader` owns the pack manifest and module
  loading. `m7-idle-rules` owns the idle sample. `m5-layout-tree` is merging; `m5-widgets` follows it.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait
  for it; if a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.
