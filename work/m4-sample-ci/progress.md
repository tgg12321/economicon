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

## 2026-12-22 — Planned 7 tasks

The goal's seven *Done when* items are plan.json's outcomes, copied as written. Seven tasks cover them:
T1 the capture specification and a helper that checks a run's report, T2 the decoded-pixel comparator and its
focused checks, T3 both captures on Windows and Linux x64 in the check job with downloadable evidence,
T4 the four committed references with provenance and mandatory comparison, T5 the Mac's captures, comparisons
and two references, T6 the sample published and rendered from NativeAOT output, T7 the deliberate sprite
movement and the clean, green handover. Each task leaves the repo green; T3 to T6 each add working CI steps
rather than a layer.

Which outcome each task answers: T1 the capture specification; T2, T4 and T5 the six references and the
comparison rule; T3 and T5 the per-push rendering on the three systems; T3, T4 and T6 the failure artifacts;
T6 the NativeAOT job; T7 the deliberate red run and the gates and handoff. `finish-goal` runs the full gate and
writes the summary; no task only re-runs a gate or waits on CI.

**Orientation facts read this session (no lane wait left):** `m4-sample` is on `origin/main` -
`samples/SampleScene.Run` (the capture program, `--capture <file.png> --seed --tick --size <w>x<h>
--variant base|modded --press`, exit codes 0/1/2/3), `samples/SampleScene.Presentation`, the base and look
packs and the data mod, plus `scenarios/sample-scene*.json` and `tests/SampleScene.Run.Tests`. The run writes
its report JSON beside the picture and only when the capture completed, while the same report always goes to
standard output - so a failed capture's evidence is its captured output, which is why T1 preserves it. The
check matrix comes from `.github/ci-machines.ps1`; `.github/workflows/ci.yml` holds `check`, `quality`,
`multi-peer`, `full-size-acceptance`, `native-aot` and `compare-trails`; `tests/Economicon.Quality.Tests`
already tests the workflow and the `.github/*.ps1` helpers (`CiWorkflowTests`, `CompareTrailsTests`,
`SampleValidationTests`), which is the pattern T3 to T6 extend.

**Risks placed early.** The sample's real interface is read in T1 (its first criterion is the recorded
specification, reproduced locally), and the tolerance question is settled in T2 from T1's repeated captures
before any reference is committed, so no reference encodes a guessed rule. The readiness and shown-tick risk
is T1's report check; the macOS filter risk is T5's workflow test; the AOT content risk is T6's run from the
published output; the "an average hides a small movement" risk is T2's sensitivity criterion and T7's proof.

**The Mac needs runs started by hand.** Since 2026-12-22 the Mac runs only on `main`, nightly and in runs
started by hand, so T5's references and T7's Mac half come from `workflow_dispatch` runs of the branch.
Starting one is outside an agent's `gh` set: push the branch, mark the task blocked with "waits on a Mac run
of <branch>, started by the orchestrator", and work the other tasks. Gather what needs the Mac into as few
runs as possible - T5 wants one run for the candidate references and one for the green confirmation, T7 one on
the throwaway branch.

**Planning decision — the ARM Linux machine gets no sample reference.** Recorded as A1 in questions.md: the
goal names Windows x64, Linux x64 and macOS ARM64 and exactly six references, and `ubuntu-24.04-arm` is in the
check matrix for the x64/ARM64 hash comparison, not for pixels. Two more references would be new scope; adding
them later costs two files and a matrix flag.
