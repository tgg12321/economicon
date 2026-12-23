# The sample checked on every system

## For the owner
**What changed for you:**
- The sample's picture is now checked on Windows, Linux and Mac
- Both the original and the modded picture, saved for you to look at
- Moving a piece three pixels was proved to turn all three red

**Before you merge:**
- Not ready yet: one check still compares how many frames each build needed
- The Mac is checked when work lands and nightly, not on this request
- Please delete the three throwaway branches; one must never be merged

## Details

### What was built

Three things, on top of the sample that merged earlier. A capture helper
(`.github/sample-capture.ps1`) runs one named variant of the sample at one recorded specification — seed 1,
tick 120, 2560x1440, base or modded — and refuses to invent a result: a resource failure, a timeout,
unavailable rendering, a missing picture, an unreadable report or a shown tick earlier than the one requested
each fails with its own reason and a nonzero exit, with the run's output and whatever report it wrote kept on
disk under a name carrying the system, architecture and variant. A comparator (`econ compare-pictures`, with
`.github/sample-comparison.ps1` around it) decodes both pictures with the engine's own PNG reader and compares
them pixel for pixel, writing a machine-readable report every time and a difference picture only on a failure.
And `.github/workflows/ci.yml` runs both captures and both comparisons on Windows x64, Linux x64 and macOS
ARM64, and in the `native-aot` job on the published sample executable as well, uploading every picture, frame
report, command output and comparison result as artifacts, including after a failure.

Six references are committed in `.github/sample-references/`, two per system, each with a
`.provenance.json` beside it recording the system, architecture, the GPU and backend that actually drew it,
the source revision, the exact capture arguments, the sha256 and how the file was obtained. CI reads them and
never writes them.

### How to see it working

From the repository root, on the machine whose reference you want:

```
dotnet build samples/SampleScene.Run -c Release --nologo
pwsh -NoProfile -File .github/sample-capture.ps1 -Sample dotnet `
  -Assembly samples/SampleScene.Run/bin/Release/net10.0/SampleScene.Run.dll `
  -Variant base -Into tmp/captures          # and again with -Variant modded
dotnet build src/Economicon.Cli -c Release --nologo
pwsh -NoProfile -File .github/sample-comparison.ps1 -Econ dotnet `
  -Assembly src/Economicon.Cli/bin/Release/net10.0/econ.dll `
  -Variant base -Captures tmp/captures      # and again with -Variant modded
```

The capture helper writes `sample-<system>-<architecture>-<variant>.{png,json,stdout.txt,stderr.txt}` and
prints the picture's sha256; the comparison helper finds this machine's reference itself — no argument can
point it at another machine's — writes `…comparison.json` beside the capture, draws `…difference.png` only on
a failure, and exits 0 or 1. Underneath it is
`econ compare-pictures <reference> <actual> --json --difference <file>`.

### Runs

- **Green, all six captures:** run 51242771256 (`workflow_dispatch`, commit 6dadae8b) is green in every job.
  Its Mac check job (158328786030) drew both pictures on Metal and both comparison steps printed
  `measured: 0 of 3686400 pixels differ` against the committed macOS ARM64 references.
- **References are each their own machine's pixels:** run 51226538172 (Windows, direct3d12; Linux, vulkan) and
  run 51238874147 (macOS, metal) each printed the sha256 of the files now committed.
- **Deliberately red:** run 51303768210 on `tmp/m4-sample-ci-moved-sprite` (commit 3db13253, one sprite three
  sixteenths of a unit east in the sample's synthetic scene data, no reference and no tolerance touched). All
  three check jobs and `native-aot` failed on their own comparison steps, against their own reference pairs,
  after both captures held: base `192 of 3686400 pixels differ, largest channel difference 243`, modded
  `240 of 3686400, largest channel difference 200`.

### Adversary verdict

**Round 1: SHIP, no findings.** No goal gap, no bug, no untested behavior. It verified the reference
provenance, the Mac comparison and the deliberate red from the run logs rather than from progress.md,
reproduced the capture and comparison commands at HEAD (six captures, same two hashes), and tried four ways to
make the check pass vacuously — a 1280x720 capture in the base capture's place (`SizesDiffer`, exit 1), a
5120x2880 capture (refused, exit 1, both streams kept), a comparison that can never fail a job
(`$run.ExitCode -eq 0` → `$true`: 7 of 19 `SampleComparison*` tests red) and a build comparison that never
compares (`$disagreements = @()`: 10 of 22 `SampleBuilds*` tests red). Each was caught. No disagreements were
recorded; its nine notes are non-blocking, three owner-text slips were fixed here and the rest are follow-ups
below.

Its three standing risks, for the record: every reference is exact-pixel, so a runner-image or driver update
can turn all three systems red at once (goal.md accepts this, but a reference-review goal is likely
eventually); the fallback when a backend diverges is the owner downloading artifacts by hand (A4, A5); and it
could not confirm A7 from a quiet PC, because its own full gate was red on the same thirteen tests.

### Assumptions (reversible; the `A` entries in questions.md)

- **A1** — the ARM Linux machine gets no sample reference of its own; it keeps its existing checks and renders
  no sample picture.
- **A2** — the capture helper's own tests run with the slow checks, not the quick ones, because each spawns the
  sample.
- **A3** — no difference picture is drawn when the two pictures are of different sizes; there is nothing to
  subtract.
- **A4** (owner review) — the Linux reference is the Linux machine's own picture, copied here from its run,
  proved by the sha256 its log printed.
- **A5** (owner review) — the Mac reference is the Mac's own picture, obtained the same way.
- **A6** — the shipped build's pictures carry its name (`sample-linux-x64-aot-…`) and are taken in the same job
  as the ordinary build's, so the two sit side by side in one download.
- **A7** (owner review) — the full check is red on this PC on finished work as well, so the goal is not held
  for it; the thirteen failing tests each spawn a whole repository build against a fixed two-minute limit this
  PC cannot always hold.

### Decisions recorded in progress.md

- The comparison rule: exact pixel equality, tolerance zero. Every averaged whole-image metric considered was
  blind to the real signal — a few pixels moved in a 3.7 M-pixel frame — while repeated captures on one backend
  were byte-identical, so a tolerance would only have bought false confidence.
- Where the comparator lives: a new `econ` verb, `compare-pictures`, rather than a second mode of the sample or
  a pwsh helper doing the decoding. Both jobs already build `econ`, and the verb is AOT-safe and testable.
- How the helper runs the sample: `ProcessStartInfo` with its own reader threads rather than `Start-Process`
  redirection, measured here, because the capture path is a caller-named folder.
- The shipped build's captures are named after it and taken in the same job (A6), measured against the ordinary
  build's on this PC first: identical pictures, reports differing only in paths, timings and the host's frame
  number.
- Provenance as one JSON object beside each picture rather than a single index, so a reference and its account
  move together.
- Which machines capture: a `captures` flag per machine in `.github/ci-machines.ps1`, one place.
- One artifact per variant rather than one per machine, so a failed base capture's evidence downloads on its
  own.
- The moved sprite for the red proof is figure 7, in the scene's own place arithmetic rather than in the view,
  so the simulation's published positions agree with the picture.

### Notes for review in the gate output, with their reasons

- `.github/workflows/ci.yml` — changed (CI): the sample's publication, four captures, four comparisons and
  their uploads (T3, T5, T6).
- `.github/workflows/ci.yml:307-308` — removes a line: the `native-aot` timeout line and its stale "about 3
  minutes" comment, raised 30 → 45 because the job now builds the sample twice (T6).
- `.github/ci-machines.ps1` — changed (CI): the `captures` flag that says which machines render (T3).
- `.github/sample-capture.ps1`, `.github/sample-comparison.ps1`, `.github/sample-builds.ps1` — changed (CI):
  the three new helpers (T1, T2, T6).
- The twelve `.github/sample-references/*` files — changed (CI): the six references and their provenance, each
  from its own machine's run (T4, T5).

No suppression, no skipped, removed or renamed test, no loosened budget, no new package and no process file:
`git diff --name-only main...HEAD` over `scripts/`, `.claude/`, `docs/agents/`, `CLAUDE.md`, licensing and
`quality/` is empty.

### Parked questions

None. Q1 (start a Mac run by hand) and Q2 (start a run on the throwaway branch) were both answered by the owner
on 2026-12-23, and both runs are recorded above.

### Follow-ups

- `.github/sample-builds.ps1:60-69` leaves `frames` and `spritesSkipped` out of the fields the two builds may
  differ in, so they must have drawn the same *number* of frames. `frames` is the readiness loop's count, more
  timing than stable state; every capture so far reported 4, but a slow runner could redden that step with
  identical pictures.
- `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs:528` scrapes `Verbs*.cs` with a pattern that also
  matches option names, so `--difference` and `file` sit in its "binary verbs" list. Harmless — the assertion
  only goes one way — but the list reads stricter than it is.
- The check job has no test pinning its capture steps to the recorded specification the way the native job's
  does; a step that passed its own width is caught only by the comparison's size mismatch, which does catch it.
- The capture steps build the sample with their own `dotnet build` rather than reusing the solution build.
- Publishing the sample into the worktree (`tmp/sample-aot`) turns `check.ps1` red, so the publication goes
  elsewhere.
- The two-minute limit on the builds those thirteen quality tests spawn is marginal on this PC (A7), and
  `PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame` starves to zero keys
  under the same load. Both want one goal that measures this PC and decides what such tests may assume.
- Three throwaway branches are on GitHub (`tmp/m4-sample-ci-mac-capture`,
  `tmp/m4-sample-ci-mac-capture-2`, `tmp/m4-sample-ci-moved-sprite`); deleting a remote branch needs the
  owner, and the last must never be merged.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `9be66bc8`: `RED in 1,202.1s` and, re-run, `RED in
1,110.5s` — both on the thirteen build-spawning tests A7 names and nothing of this goal's, plus one window-pump
test in the second run that passes on its own in 44 ms and lives in a project this branch does not touch. The
fast gate is green. `../tradegame-game` built against this worktree is green in 45.7s with no file changed
there. Full-gate time is unchanged by this goal: on the quietest measurement either side, `main` took 1,131.4s
and this branch 880.3s.

### Still to do before this merges (T8)

CI on the branch head runs on this pull request - branch pushes have started nothing since the owner's
2026-12-22 trigger change, and `gh workflow run` is outside what an agent session may call - so run
51344846867 (commit `91abdccf`) is the first full run of the merged head, and it is **red in one job**.

Every picture in it is right. Both check jobs captured both variants and compared them at `0 of 3686400
pixels differ` against their own references, and `native-aot` published the sample, captured both variants
from the published output and matched them both against the Linux references and against the same run's
regular-runtime captures, again at `0 of 3686400`. What failed is the two steps that compare the two builds'
*reports*: the native build reported `host.render.fenceObservation.frames = 7` against the regular runtime's 9
for the base scene, and 38 against 55 for both `host.render.fenceObservation.frames` and
`host.responseSubmission` in the modded scene. Those are the host's own frame counters, set by how many frames
the bounded readiness preparation needed on that runner at that moment - the transient frame identifiers this
goal's *Done when* exempts, not the drawing counts it requires. The adversary named this risk as its note 3
before the run proved it.

T8 in plan.json fixes it: move those counters to the fields the two builds may differ in, with a test per
moved field and a test holding the list, keeping every field that does prove the two builds drew the same
scene. This summary stands for everything above it; the goal is not finished until T8 is green on this run's
successor.
