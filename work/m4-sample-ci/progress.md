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

## 2026-12-22 — T1: one recorded capture specification per variant, and a helper that checks the run's report

**What changed.** `.github/sample-capture.ps1` runs one named variant of the sample through the built program
at the recorded specification, keeps everything the run did under names that say which machine and variant it
came from, and reads the run's own report as data before calling the capture held.
`tests/Economicon.Quality.Tests/SampleCaptureTests.cs` tests it against the real sample and against a stand-in
built from a real report, 15 tests, all green.

**The capture specification, for both variants.** The program is `samples/SampleScene.Run` (the merged
sample's capture path; nothing new composes, renders or runs a simulation). In this checkout, by hand:

```
SampleScene.Run --capture <picture> --seed 1 --tick 120 --size 2560x1440 --variant base
SampleScene.Run --capture <picture> --seed 1 --tick 120 --size 2560x1440 --variant modded --press
```

`--press` is on every modded capture and only on modded ones: the rebound key is what the data mod changes, so
a modded picture without it would not show the mod at work. It is the sample's existing input schedule, not a
new one. The run reuses the sample's own bounded readiness preparation (`DrawUntilTheSceneIsReady`) and its
`CaptureClock`, which has wall-clock interpolation off, so neither is reimplemented here.

**Both variants reproduced locally at that size (owner's PC, Windows 11, Direct3D 12, Release build).**
Three captures of each variant, straight from the built exe, then two more through the helper:

| Variant | Captures | SHA-256 | Bytes | Shown tick |
|---------|----------|---------|-------|------------|
| base | 3 direct + 1 via helper | `21a70e6f7b7af9cc5c856a5a09894d7d73eb9e090b4d770d7876a86dd99c4971` | 18735 | 120 |
| modded | 3 direct + 1 via helper | `d65cb70da1f43027ed6bb5df5a734101d3b71d8550c16d5f21d3bc9c8e301ecd` | 18704 | 121 |

Every capture of a variant is byte-identical to the others, the two variants differ, and the helper's command
line reproduces the by-hand one byte for byte. This is the evidence T2 chooses the comparison rule from: on one
backend, repeated captures of the same specification are exactly equal, so an exact-pixel rule needs no
tolerance to survive repetition on a machine. What it does not yet say is whether two *different* backends
agree; T2 settles the rule with the Linux and Mac numbers in hand.

**The shown tick is at or past the requested one, never equal to it.** The base report publishes at tick 120,
the modded one at 121: the pressed key is a command the simulation runs on a later tick. The helper therefore
requires `publicationTick >= --tick`, and checks `requestedTick` separately against what it asked for. A helper
that demanded equality would have failed every modded capture.

**Looked at what was built, not only the tests.** Ran the helper at the full 2560x1440 for both variants and
read its log and its four files per variant. Base: 2560x1440, seed 1, tick 120 of 120, 4 frames on
`direct3d12`, 8 figures, 11 sprites, 3 glyphs, 2 packs. Modded: tick 121 of 120, 12 sprites, 4 packs. Opened
both pictures: the base shows eight figures in two diagonal runs of four with the tick number drawn at the
bottom left; the modded one shows the same layout recoloured, a different font, the press marker at the top
right and the next tick number — the mod's effect is visible in the picture, which is what T7's deliberate
movement will later have to disturb.

**What the helper keeps, and what it refuses to make up.** In the folder it is given, named
`sample-<system>-<architecture>-<variant>`: `.png` and `.json` written by the sample itself, `.stdout.txt` and
`.stderr.txt` written by the helper. The two stream files are written on every run including a run that drew
nothing, because they are what a failure is read from; the report always reaches standard output even when the
sample writes no file beside the picture, so nothing is lost. The helper never writes a picture or a report of
its own, so a failed run leaves none to mistake for a good one, and it removes any file of those four names an
earlier capture left behind before it starts.

**Each failure has its own reason and a red exit.** Covered by a test each, against a stand-in built by
changing one thing in a real report: this machine cannot render (exit 3), the command line was refused (exit
2), a run that started and did not finish drawing (exit 1, which is what a resource failure leaves), a bounded
timeout (killed with its tree and named), a report that cannot be read, no picture written, a shown tick
earlier than requested, and a report that disagrees with the command line on width, height, seed, variant or
requested tick. One further test is not in the criteria and catches the bug that would make a whole run of the
check meaningless: an earlier capture's picture left in the folder must not be read as this run's.

### Decision: how the helper starts the sample and bounds it (T1, 2026-12-22)
**Options:** (a) `Start-Process -RedirectStandardOutput/-RedirectStandardError` with `WaitForExit(ms)`, the
usual pwsh way. Its `-ArgumentList` is joined into a single command string without quoting each element, so a
capture path containing a space would be split, and the streams have to be read back off disk to be parsed.
(b) `ProcessStartInfo` with `ArgumentList`, which escapes each argument for the platform it runs on, plus
`ReadToEndAsync` on both streams before `WaitForExit($ms)`. (c) `& $Sample @line` as
`.github/sample-validation.ps1` does, which cannot bound the run at all.
**Sources:** measured here — a probe with `Start-Process` and one with `ProcessStartInfo`, both against a pwsh
stand-in, in `tmp/t1/`; `.github/sample-validation.ps1` for (c)'s shape.
**Chosen:** (b). The capture path is built from a folder the caller names, which on a hosted runner or the
owner's PC may hold a space, and the report has to be parsed either way; reading both streams before the wait
is also what keeps a run from stopping on a full pipe, and a 1440p report is larger than a pipe holds. (c) is
out because T1's third criterion asks for a bounded timeout. One line in the script says why `Start-Process`
is not used, so the next reader does not switch it back.

**Notes for review (the reason, as the rules ask).** `.github/sample-capture.ps1` is a new file in `.github/`,
which `quality/protected-paths.txt` marks `open`: it is the CI step T3 to T7 all call, and CI helpers live
there beside `sample-validation.ps1` and `compare-trails.ps1`. No workflow file changed in this task.

**Follow-up noticed (not this goal's scope).** The helper names the machine from the system and architecture
alone, so two Windows x64 machines in one matrix would write to the same names. Nothing in the check matrix
does that today; T6 renders from the published output into its own folder rather than needing a second label.

### Decision: what rule a capture is compared by, and where the comparator lives (T2, 2026-12-22)
**Options (the rule):**
(a) **Exact pixel equality**, every decoded RGBA byte the same. Chromium's GPU pixel tests do this by default
("By default, Gold uses exact matching with support for multiple baselines per test"), and warn that tolerant
matching "introduces its own set of issues such as possibly causing a test to erroneously pass". T1 measured
four captures of each variant at 2560x1440 on this PC as byte-identical, so the rule needs no tolerance to
survive repetition on one backend.
(b) **Skia Gold's fuzzy matcher**: equal sizes, at most `MaxDifferentPixels` differing, and either a channel-sum
or a max-channel delta limit per pixel. Its own comment says "if MaxDifferentPixels = 0 this algorithm will
perform an exact image comparison. If that is intentional, consider using exact matching instead."
(c) **Unity's graphics-test thresholds**: an average error over the whole image
(`AverageCorrectnessThreshold`), a per-pixel perceptual delta (`PerPixelCorrectnessThreshold`, deltaE) and a
ratio of incorrect pixels (`IncorrectPixelsThreshold`).
**Sources (opened this session):**
- https://chromium.googlesource.com/chromium/src/+/main/docs/gpu/gpu_pixel_testing_with_gold.md
- https://skia.googlesource.com/buildbot/+/main/gold-client/go/imgmatching/fuzzy/fuzzy.go
- https://docs.unity3d.com/Packages/com.unity.testframework.graphics@8.5/api/UnityEngine.TestTools.Graphics.ImageComparisonSettings.html
**Measurements (this PC, Windows 11, Direct3D 12, Release, 2560x1440; probe in `tmp/t2probe/`):** the scene
covers almost none of the frame. Of 3,686,400 pixels only 4,206 are not the background colour (0.11 %), in four
regions. Moving the largest of those regions (64x80 px) right by 1, 2, 3 and 5 px changes 240, 480, 720 and
1,200 pixels (0.0065 % to 0.033 % of the frame) with a largest per-channel difference of 243, but a mean
absolute channel difference of only 0.0053, 0.0106, 0.0159 and 0.0264 out of 255. Base against modded differs
in 4,748 pixels (0.13 %).
**Chosen: exact pixel equality, tolerance zero.** Every whole-image averaged metric in (c) is blind here: a
3-pixel sprite move moves the average by 0.0159/255, which no threshold can tell from noise without also
accepting a frame that is wrong everywhere. A per-channel tolerance would have to stay under 243 to keep
catching the move, which is zero in all but name, and (b) reduces to (a) at that setting by its own
documentation. T1's repeated captures show nothing to spend a tolerance on. Cross-backend agreement is still
unmeasured, so the report carries the *measured* difference (how many pixels differ and the largest per-channel
difference) rather than a tolerance knob added before anything needs one; if T3 or T5 find a backend that
differs, the numbers to argue a tolerance from are in each run's report.
**Options (where it lives):** a new `econ` verb; a second mode of the sample program; a pwsh helper beside
`.github/sample-capture.ps1`; a test-only helper.
**Chosen: a new `econ` verb, `compare-pictures`.** The check job already builds `econ` and the native-AOT job
already publishes it, so every OS in the matrix and T6's published build get the comparator for free. It is the
only place that satisfies the visibility rule (`--json` and documented exit codes) and can reach `PngDecoder`
and `PngEncoder`; pwsh cannot decode a PNG at all, a test-only helper cannot run in CI against a published
binary, and the sample is a game composition, not a tool.

## 2026-12-22 — T2: compare a capture with its reference by decoded pixels

`econ compare-pictures <reference> <actual> [--json] [--difference <file>]` compares two PNGs by decoded
pixels and says how far apart they are. It decodes both with `PngDecoder` (never compression bytes), requires
equal dimensions, and reports the metric (`exact-pixels`), the tolerance (0 per channel), how many of how many
pixels differ and the largest per-channel difference. Exit 0 when every pixel is the same, 1 when the sizes or
any pixel differ, 2 for a bad command line, 3 when a picture is missing or unreadable or the difference
picture cannot be written. With `--difference`, a picture of the per-channel absolute difference (alpha
opaque) is written when, and only when, pixels differ; see A3 for why a size mismatch writes none.

New: `src/Economicon.Cli/ComparePicturesCommand.cs`, `PictureComparison.cs` (the report),
`PictureVerdict.cs`. Wired into `Verbs.cs` (alphabetically, with its four exit codes), `Verbs.Named.cs` and
`EconJsonContext.cs` (so the JSON shape stays source-generated, no reflection).

**Evidence**
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ComparePictures"`: 11 passed, 139 ms.
  They cover the same-pixels pass, a single channel nudged by 5, a sprite moved three pixels (24 differing,
  largest 188), different sizes, a missing reference, a missing render, a reference that is not a PNG, the
  report's fields, the difference picture's contents, no difference picture on a pass, and the usage error.
- The tests have teeth: blunting `Apart` to `(…) / 256` (every channel difference under 256 reads as 0) turned
  4 of the 11 red; restored, all 11 pass again.
- `EveryExitCodeTests` and `HelpAgreesWithTheBinaryTests`: 93 passed, 40 s. Each of the verb's four codes has a
  row that reaches it for real, and help lists exactly the options the verb's own usage writes.
- Looked at it, not only the tests. `econ compare-pictures tmp/t2/base.png tmp/t2/base.png` → exit 0,
  "0 of 3686400 pixels differ, largest channel difference 0". `econ compare-pictures tmp/t2/base.png
  tmp/t2/modded.png --difference … --json` → exit 1, `pixelsDiffering 4748`, `largestChannelDifference 255`,
  both 2560x1440. That count is exactly what the independent Python probe measured for the same two captures
  in the decision record, from a different decoder — two readings of the same difference agreeing.
  The written difference picture decodes to 1440x2560x4 with exactly 4748 non-black pixels and alpha 255
  throughout.
- `scripts/check.ps1`: see the line below.

**Decisions** The comparison rule and where the comparator lives have their decision record above (exact pixel
equality, tolerance 0, in an `econ` verb). Routine choices this entry covers: the report is a new record,
`PictureComparison`, because `ComparisonReport` is already `econ bench --against`'s; `Apart` subtracts by hand
rather than calling `System.Math`, which the simulation tier bans, so the same arithmetic reads the same
wherever it moves. A3 records why a size mismatch writes no difference picture.

**Notes for review** `.github/sample-capture.ps1 : changed (CI)` is T1's, with T1's reason. This task added no
new note.

**Follow-ups** The `verdict` field serializes as `PixelsDiffer`, not `pixelsDiffer`: the repo's JSON context
sets `UseStringEnumConverter` with a camel-case policy for property names only, and this is the first report
with an enum in it. Harmless and stable, but worth one decision if a later report adds another enum.

**The verb table, split** Adding the verb took `Verbs.cs` to 410 lines and the guard scan said so (limit 400,
"split it by responsibility"). It is now three files of the same partial class, one per what its verbs act on:
`Verbs.cs` (98) holds the verbs that answer out of the engine and assembles `All`, `Verbs.Worlds.cs` (180) the
verbs that run or talk to a world, `Verbs.Results.cs` (177) the verbs that read what a run left. Each group is
an initialized property; `All` is built in a static constructor, because a field initializer reading the other
files' properties sees them null (the compiler said so: CS8604) — partial-class initializers run in the order
the compiler was handed the files. `Verbs.Named.cs`'s `Names` became expression-bodied for the same reason.
`econ help --json` lists all sixteen verbs in ordinal order, so no verb was lost in the move.
`AcceptanceRecordTests.BinaryVerbs` read verb names out of `Verbs.cs` alone and so saw only five after the
split; it now reads every `Verbs*.cs`. That is a test the layout change invalidated, not one weakened to get
green: it failed loudly first ("econ has no inspect verb"), which is what a scrape of a moved table should do.

**Follow-up: a flaky stop in the served-world tests** One gate run after this task went red on
`ServedOrdersTests.SubmitCommand_OfWhatTheWorldCannotApply_IsRefused_AndNothingIsQueued` with "Unable to read
beyond the end of the stream" while stopping the served world (exit 3 where 0 was expected), on a PC other
programs were using half of. The gate was green before it and green again after, and the ten served-orders
tests pass on their own in 6s, so nothing in this task's change is implicated: the stop handshake reads the
reply stream without tolerating the server closing it first. The engine's own rule says a check that only
holds on an idle PC is wrong, so this belongs to whoever owns the serve verbs, not to a retry here.

## 2026-12-23 — T3: both variants captured on Windows and Linux x64, with evidence to download

The check job now draws the sample scene twice on every machine whose reference pictures are committed, and
uploads each capture on its own. Six steps at the end of the job: build `samples/SampleScene.Run` in Release,
capture `base`, capture `modded` (each `pwsh -NoProfile -File .github/sample-capture.ps1` into
`$env:RUNNER_TEMP/sample-captures`), then one `actions/upload-artifact@v7` per variant. No new driver setup and
no display server: the gate action already installs Mesa's software Vulkan driver on Linux and the sample draws
offscreen. Every step carries `if: ${{ matrix.captures && !cancelled() }}`, so a variant runs whatever the step
before it did and the evidence still uploads after a failed capture, but not after a cancelled run. Each capture
step has `timeout-minutes: 10` over the helper's own five-minute stop. Artifacts are
`sample-<trail>-<variant>` with path `sample-<trail>-<variant>.*`, so the name itself carries the system, the
architecture and the variant, and `if-no-files-found: error` makes a run that captured nothing red instead of a
warning nobody reads.

**Which machines capture** `.github/ci-machines.ps1` gained a `captures` flag per machine: `$true` on
windows-latest and ubuntu-latest, `$false` on ubuntu-24.04-arm (there for the x64/ARM64 comparison of the
engine's numbers, with no references of its own) and on macos-latest until T5 commits its references. Chose a
real JSON boolean over naming systems in each `if:`: one place says which machines capture, and a machine
joining or leaving the list is one line. Not a string flag — `"false"` is truthy in a GitHub expression, which
would have run captures on Linux ARM64 silently.

**Evidence** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 262.3s (build 63.1s, tests (fast) 166.4s,
guard scan 32.4s; the 3s fast-test limit was not judged, other programs used 50% of the PC).
27 tests over `SampleCaptureStepsTests`, `CiWorkflowTests` and `CiMachinesTests` pass. The new ones:
`CheckJob_CapturesBothSampleVariants_EachInAStepOfItsOwn`,
`CheckJob_CapturesEachVariant_WhateverTheStepsBeforeItDid`,
`CheckJob_CapturesOnTheMachinesThatHaveReferencePictures_AndNamesNoSystemItself`,
`CheckJob_BoundsEveryCaptureStep`, `CheckJob_PipesNothingOutOfACapture`,
`CheckJob_UploadsACapture_UnderANameCarryingTheSystemArchitectureAndVariant` and
`CheckJob_IsRedWhenACaptureUploadFindsNothing` (both variants each). The existing rendering, hash, fingerprint,
multi-peer and allowed-failure checks keep their coverage: `Workflows_LetNoStepOrJobFailWithoutFailingTheRun`
already bans `continue-on-error` anywhere in the workflows, which is criterion 4's "no allowed failure".
Teeth checked by mutating the workflow three ways at once (the base capture's condition and bound replaced by
`matrix.os == 'windows-latest'`, the modded capture's `-Variant modded` changed to `base`, the modded upload's
`if-no-files-found: error` deleted): five of the nine capture-step tests went red, one per mutation and more.

**What it looks like, not only the tests** Ran the two capture steps' own command locally against the Release
build: both exit 0 and print `2560x1440 seed 1`, the base at tick 120 of 120 with 11 sprites and 2 packs, the
modded at 121 with 12 sprites and 4 packs, 4 frames on direct3d12 each. Each left the four files the uploads
want — `sample-windows-x64-<variant>.{png,json,stdout.txt,stderr.txt}` — and each upload's glob matches exactly
its own variant's four and none of the other's. The two PNGs differ in size (18735 and 18704 bytes), so the
variants really do draw differently. The reports carry `width: 2560`, `height: 1440`, `variant` and `seed`.

**Routine choices** One artifact per variant over one per machine: a failed base capture's evidence downloads on
its own, and the helper's file names already are `sample-<trail>-<variant>`, so the glob needs no second naming
scheme. The workflow-reading helpers (`Lines`, `StepNamed`, `JobNamed`) moved out of `CiWorkflowTests` into a
new `CiWorkflow.cs` with a new `StepsOfTheJob`, because the new tests needed them and `CiWorkflowTests` was
already near the 400-line limit (precedent: `FullSizeAcceptanceJobTests.cs`). `StepsOfTheJob` skips comment
lines: a comment runs nothing, and the comment introducing a step sits above it, so read as part of the step
before it would say that step does what the next one does — that bug made four tests red until it was fixed.
`CiMachinesTests`'s expected machine strings gained the `captures` flag and now read each JSON value with
`ToString()` rather than `GetValue<string>()`, which throws on a boolean. That is a test the layout change
invalidated, not one weakened to get green.

**Reasons for the notes for review** `.github/ci-machines.ps1`: the `captures` flag says which machines render
the sample. `.github/workflows/ci.yml`: the six capture and upload steps this task adds. Both are CI, which
`quality/protected-paths.txt` marks `open`.

**Follow-ups** The capture steps build `samples/SampleScene.Run` with their own `dotnet build`; once T6
publishes the sample in the NativeAOT job, check whether the check job's gate already leaves that build behind
and the step can go. Nothing yet proves a capture step is red when the helper exits 1 — the helper's own exit
code is tested in `SampleCaptureTests`, and T7 proves the end-to-end red.

## 2026-12-22, T4: the committed references, their provenance, and a comparison that must pass

**What changed** `.github/sample-references/` now holds the four pictures the Windows x64 and Linux x64 checks
compare against — `sample-<system>-<architecture>-<variant>.png`, the helper's own naming — each with a
`sample-<system>-<architecture>-<variant>.provenance.json` beside it. The check job gained two comparison
steps, one per variant, between the captures and the uploads, so every capturing machine must match its own
reference or the job is red. `.github/sample-capture.ps1` now prints each picture's sha256 and length after
the report summary, which is what made the references provable (A4). `CiMachines.ChooseAsync` moved out of
`CiMachinesTests` into `CiMachines.cs` and gained `TrailsThatCaptureAsync()`, so the reference tests ask the
workflow's own machine list which references must exist rather than repeating it.

**Evidence** `scripts/check.ps1` GREEN in 102.9s (build 47.8s, fast tests 48.2s, guard scan 6.8s; the 3s
fast-test limit was not judged, other programs used 30% of this PC). 62 tests over `SampleReferenceTests`,
`SampleComparisonStepsTests`, `SampleComparisonTests`, `SampleCaptureTests`, `CiMachinesTests` and
`CiWorkflowTests` pass in 13 s. The new ones: `SampleReferences_AreCommittedForEveryMachineThatCaptures_InBothVariants`,
`SampleReferenceProvenance_SaysWhereEachPictureCameFrom_AndAnswersForThatPicture`,
`SampleReferences_HoldNothingBeyondThosePicturesAndTheirProvenance`, and the eight
`CheckJob_Compares…` step tests (one step per variant, run whatever the steps before did, only on machines
with references and naming no system itself, bounded, unpiped, no reference folder of its own, the captures
this run took, and before the uploads). Teeth: a provenance with an empty backend and a wrong `press`, a
picture replaced by the other variant's, and a stray file in the folder turned two of the three reference
tests red at once; the third checks only size, which that swap kept.

**The hashes that make the references references** Run 51226538172 (commit e4ebc995) captured both variants on
both machines. windows-latest printed `tick 120 of 120 asked for, 4 frames on direct3d12` and
`sha256 21a70e6f7b7af9cc5c856a5a09894d7d73eb9e090b4d770d7876a86dd99c4971 of 18735 bytes` for base, and tick
121 with `d65cb70da1f43027ed6bb5df5a734101d3b71d8550c16d5f21d3bc9c8e301ecd of 18704 bytes` for modded.
ubuntu-latest printed `4 frames on vulkan` (Mesa's software driver, installed by the gate action) and the same
two hashes. Both are the hashes of the two pictures captured on this PC (Windows 11 x64, a real Direct3D 12
card), so the committed bytes are each machine's own picture; see A4 in questions.md for why that is how the
Linux file was obtained and what would change if the pictures ever differ. The sample draws flat, unfiltered
sprite quads and glyph quads at integer positions, which is why three different drivers agree to the byte.

**What the pictures show** Base: a near-black 2560x1440 field; two diagonal chains of small coloured squares
(red, green, blue, yellow, grey, blue) near the top-left, the second offset about 70 px right; a third partial
chain at the top-right near the edge; "120" in small text at the bottom-left. Modded: the same two chains
recoloured pink and crimson by the mod's replacement texture, one extra sprite, a magenta dot in the very
top-right corner, and "121" at the bottom-left. Repeatability: two capture rounds on this PC gave byte-identical
pictures for both variants, and `econ compare-pictures` on both pairs printed
`measured: 0 of 3686400 pixels differ, largest channel difference 0`.

**It works, not only the tests** Ran the comparison step's own command against the committed references:
both variants printed `Same …`, `rule: exact-pixels, tolerance 0 per channel`,
`measured: 0 of 3686400 pixels differ` and exited 0. Then put the base picture where the modded capture goes:
exit 1, `PixelsDiffer`, `measured: 4748 of 3686400 pixels differ, largest channel difference 255`, with
`sample-windows-x64-modded.comparison.json` and `sample-windows-x64-modded.difference.png` written beside the
capture — the upload step's `sample-<trail>-<variant>.*` glob takes both with the picture, so a failure's report
and difference image leave with the other artifacts. Opened the difference picture: it shows exactly the two
sprite chains, the corner dot and the overlapping tick text, so the diagnosis is readable.

**Reproducing a capture and a comparison by hand** From the repository root, on the machine whose reference you
want (the four files live in `.github/sample-references/`):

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
prints the picture's sha256; the comparison helper finds this machine's reference itself (no argument points
at another machine's), writes `…comparison.json` beside the capture, draws `…difference.png` only on a
failure, and exits 0 or 1. The underlying command is
`econ compare-pictures <reference> <actual> --json --difference <file>`.

**Provenance format** One JSON object per reference: `picture`, `system`, `architecture`, `gpuBackend`, `gpu`
(what actually drew it, in words), `revision` (the 40-character commit), `capture` (the helper, the exact
arguments, `seed`, `tick`, `width`, `height`, `variant`, `press`, `publicationTick`), `sha256`, `bytes`,
`obtained` (where the bytes were written and how they were shown to be this machine's picture) and `reason`
(why this file is the reference). `SampleReferenceProvenance_…` holds every one of those fields to the capture
specification and to the picture beside it, so a provenance that stops answering for its file is red.

**Routine choices** Provenance as JSON beside each picture, not one index file: a reference and its account
move, change and are reviewed together, and the folder test is then a plain pairing check. Written by hand
rather than generated from the capture report, because `obtained` and `reason` are the parts no run knows.

**Reasons for the notes for review** `.github/sample-capture.ps1`: prints each picture's sha256, which is how a
reference is tied to the run that drew it. `.github/workflows/ci.yml`: the two comparison steps. The eight
`.github/sample-references/*` files: the references this task commits and their provenance. All are CI, which
`quality/protected-paths.txt` marks `open`.

**Follow-ups** The full-size acceptance job of run 51226538172 failed on
`AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_…` with "4 of 4 saves were written within
00:00:30" — a 30 s save budget missed on a loaded hosted runner, in a path no commit on this branch touches.
Watch whether the next run repeats it. Nothing yet proves the *comparison step* is red end to end in CI when a
picture changes; T7's deliberate red is where that is proved.

## 2026-12-23, T6: the sample published with NativeAOT, captured from its own output and compared both ways

**What changed** The `native-aot` job now publishes `samples/SampleScene.Run` for its Linux x64 runner with
`-p:PublishAot=true` and runs the published binary itself: four captures (both variants on the regular
runtime and both from the published output, the latter with the published folder as their working directory),
two comparisons of the native pictures with this machine's committed references, and two runs of a new
`.github/sample-builds.ps1`, which holds the native capture to the regular-runtime capture of the same run -
the pictures under the reference rule, and the two reports field by field. Both helpers gained a `-Build`
parameter: it marks a capture's four file names and the two files a comparison writes beside it
(`sample-linux-x64-aot-base.*`), never the reference, which stays one picture per machine and variant. Each
variant uploads as `sample-linux-x64-aot-<variant>` with both builds' files in it.

**Evidence** `scripts/check.ps1` GREEN in 160.5s (build 18.8s, fast tests 125.8s, guard scan 15.4s; the 3s
fast-test limit was not judged, other programs were busy on this PC). New tests: 22 in
`SampleNativeStepsTests` (the job publishes the sample for its own runner and keeps the four publication
checks it had; both variants captured from the published binary with the build marked and the published
folder as the working directory, with no `-Assembly`; both captured on the regular runtime too; no capture
asks for a seed, tick, width or height of its own; both native pictures compared with the committed
references with no `-References` of their own; both builds compared for pictures and reports; one capture
folder read by every comparison; every step unconditioned, bounded and unpiped; the driver installed before
the first capture; one artifact per variant carrying both builds, uploading after a failure, red when it
finds nothing; comparisons before uploads), 22 in `SampleBuildsTests` (ten fields that must agree - seed,
size, variant, both ticks, backend, a drawing count, the pass order, the packs loaded - and eight that may
differ - two kinds of elapsed time, both paths, four frame numbers - plus a missing capture and an unreadable
report), one in `SampleCaptureTests` and two in `SampleComparisonTests` for the `-Build` mark.

**What the shipped build actually drew** Published locally for `win-x64` with `-p:PublishAot=true`: exit 0
with no trim or ahead-of-time warning (every warning in this repository is an error), and the output holds
`SampleScene.Run.exe`, `SDL3.dll` and `samples/Sample*Pack/`, so publication supplies the packs, the font and
its notices. Ran the whole path by hand on this PC: both variants on the regular runtime, both from the
published folder as the working directory, both compared with the committed Windows references, both builds
compared. Eight exits of 0. The native captures printed
`sha256 21a70e6f7b7af9cc5c856a5a09894d7d73eb9e090b4d770d7876a86dd99c4971 of 18735 bytes` (base) and
`d65cb70da1f43027ed6bb5df5a734101d3b71d8550c16d5f21d3bc9c8e301ecd of 18704 bytes` (modded) - the bytes of the
two committed references, drawn by the build games ship as. The native run's report names
`tmp/sample-aot/samples/SampleBasePack/pack` as its content root against the regular build's
`bin/Release/net10.0/samples/SampleBasePack/pack`: the published copies are what it loaded. Teeth: put the
modded native picture where the base one goes and both the reference comparison and the builds comparison
exited 1, each with its own difference picture (`…aot-base.difference.png` and
`…aot-base.builds.difference.png`, 4748 of 3686400 pixels).

**On CI** Run 51248468083 (commit 97507794) is green in every job. The `native-aot` job published the sample
for linux-x64 with no trim or ahead-of-time warning and drew all four pictures through Mesa's software Vulkan
driver: the two native captures printed `tick 120 of 120` with `4 frames on vulkan` and
`sha256 21a70e6f…9c4971 of 18735 bytes` (base) and `tick 121 of 120` with `d65cb70d…301ecd of 18704 bytes`
(modded) - the same bytes as the committed Linux x64 references and as the regular-runtime captures of that
same job. All four comparison steps printed `measured: 0 of 3686400 pixels differ`, and both builds-agree
steps `held: the aot build drew and reported the same scene as the regular runtime`, so the reports agreed
field by field as well. Each upload found 10 files (the native picture, report, both streams, its reference
comparison and the builds comparison, plus the regular-runtime picture, report and both streams):
`sample-linux-x64-aot-base` (artifact 17627972866) and `sample-linux-x64-aot-modded` (17627228034). The whole
job took 11 minutes of its 45. The Windows and Linux check jobs of the same run are green too, so the `-Build`
parameter left the unmarked path the references are compared on alone. The full-size acceptance job, which
failed on a save budget in run 51226538172, passed here.

### Decision: how the shipped build's captures are told apart and proved equal (T6, 2026-12-23)
**Options:** (a) mark the native capture's name with the build and take both builds' captures in this one job,
into one folder - both pictures, both reports and every comparison result side by side, each named for the
build that drew it, and the job needs no other job to answer whether the two builds of this commit agree;
(b) one name per variant and a folder per build - no helper change, but two files called the same thing,
which the capture naming exists to avoid, and the two comparisons of the native capture would overwrite each
other's report; (c) capture only the native build here and download the check job's Linux captures - no
second capture, but `native-aot` would then wait on `check`, and a failure there would leave this comparison
saying nothing.
**Sources:** the experiment above, run in this session: the two builds' pictures were byte-identical on this
PC while their reports differed in exactly the four kinds of field a run may differ in (content root, capture
path, frame times, host frame number 10 against 73). The repository's own precedent for the word: the
`trail-linux-x64-aot` and `fingerprint-linux-x64-aot` artifacts of this same job.
**Chosen:** (a). The marked name is two lines in each helper, every file of a variant lands in one folder for
one upload glob, and the job stays self-contained, which is what makes a red native job readable on its own.

**Routine choices** The report comparison leaves out what may differ (paths, anything in milliseconds, the
host's frame numbers) and compares everything else, rather than listing the fields to compare: a field the
sample gains later is then held to agreement until someone says otherwise, instead of silently unchecked.
`Compare-Object` over one line per field path, so a disagreement names the field (`.host.render.passes[1].pass`).

**Reasons for the notes for review** `.github/workflows/ci.yml`: the sample's publication, four captures, four
comparisons and two uploads in the `native-aot` job, and that job's timeout raised from 30 to 45 minutes
because they were added to a job that took about 3 minutes (the two "removes a line" notes are that timeout
line and its comment). `.github/sample-capture.ps1` and `.github/sample-comparison.ps1`: the `-Build` mark.
`.github/sample-builds.ps1`: the new check that the two builds agree. All are CI, which
`quality/protected-paths.txt` marks `open`.

**Follow-ups** Publishing the sample into the worktree (`tmp/sample-aot`) turns `check.ps1` red:
`CommittedPackTests` reads every `pack.json` under the worktree except under `bin/` and `obj/`, so published
copies of the packs are read as committed content and fault as duplicate pack ids. CI publishes into
`$RUNNER_TEMP` and is unaffected; anybody publishing by hand should publish outside the worktree. The native
job now builds the sample twice (a regular build and an AOT publish), which is most of the time it added;
if the job grows too long, the regular-runtime capture is the part a downloaded check-job artifact could
replace, at the cost of a dependency between the jobs.

## Orchestrator note (2026-12-23): the Mac comparison is proved; how to finish T5 and T7
**Q1 is answered.** Run 51242771256 (commit 6dadae8b), its Mac job started again by hand, is green on every job.
`macos-latest` captured both variants and both comparison steps said "Same", 0 of 3,686,400 pixels differing. T5 can
be recorded as done on that evidence.

**Merge `origin/main` first, before T7.** `main` now runs a branch in full only on its pull request; a push to a branch
without one starts nothing. Its conflicts with this branch are `ci-machines.ps1`, `CiMachinesTests.cs`, `CiWorkflow.cs`
and `CiWorkflowTests.cs`: keep both sides' meaning (each machine keeps its `captures` value and its `gate-solution`;
the capture steps stay in the check job; keep one copy of the helpers both sides added).

**T7's runs are started by the orchestrator.** A run by hand is the only one with a Mac. Commit the moved sprite on a
throwaway branch `tmp/m4-sample-ci-moved-sprite`, push it, finish everything else T7 asks for, and then block T7 with
"waits on the orchestrator starting the moved-sprite run". Its result will be written here and T7 unblocked.

## 2026-12-23, T5: the Mac's two captures, its two references and the comparison that proved them

**What changed** No code: the Mac's half of the check job, its two committed references and the tests that
hold them were committed with the task's feature commit (19e2ca95), and this session closed the one thing
left - the proof that the comparison runs and bites on a Mac - and recorded it. Q1 is answered in
questions.md: the run by hand was started again on this branch and is green.

**Evidence** `scripts/check.ps1` GREEN in 235.8s (build 146.7s, fast tests 81.9s, guard scan 7.1s; the 3s
fast-test limit was not judged, other programs used 38% of this PC). The 32 tests that hold the Mac's half -
`SampleCaptureStepsTests`, `SampleComparisonStepsTests`, `SampleReferenceTests`, `CiMachinesTests`,
`GateSolutionTests` - pass. Run 51242771256 (`workflow_dispatch`, commit 6dadae8b, which has the references
of 19e2ca95 behind it) is green in every job, Mac check job 158328786030:

- `sample-macos-arm64-base  2560x1440 seed 1 variant base`, `tick 120 of 120 asked for, 4 frames on metal`,
  `8 figures, 11 sprites, 3 glyphs, 2 packs`, `sha256 21a70e6f…9c4971 of 18735 bytes`.
- `sample-macos-arm64-modded`, `tick 121 of 120 asked for, 4 frames on metal`,
  `8 figures, 12 sprites, 3 glyphs, 4 packs`, `sha256 d65cb70d…301ecd of 18704 bytes`.
- Both comparison steps: `Same against …/.github/sample-references/sample-macos-arm64-<variant>.png`,
  `rule: exact-pixels, tolerance 0 per channel`, `measured: 0 of 3686400 pixels differ, largest channel
  difference 0`.
- Both uploads found 5 files each (picture, report, both streams, comparison report):
  `sample-macos-arm64-base` (artifact 17634002846) and `sample-macos-arm64-modded` (17634122294).

The two hashes the Mac printed are the hashes of the two committed references, so the pictures the Mac drew in
this run are those files to the byte, and the comparison the goal asks for ran on a Mac against them.

**What the Mac's pictures show** `gh run download` is outside the allowed command set, so the pictures opened
are the committed references, which the run above proves are the Mac's own bytes. Base: a 2560x1440 near-black
field with two diagonal runs of small squares in the top-left corner - red, green, blue, yellow, grey, blue -
one repeated red square about three quarters of the way across the top, and `120` in small white text in the
bottom-left corner. Modded: the same arrangement and the same eight figures, recoloured - the blue and most
of the red squares are now crimson and pink, two green and two yellow squares remain, a small magenta square
appears in the very top-right corner (the twelfth sprite the modded report counts, which the base does not
have), and the corner text reads `121`. The two are plainly different pictures, and each matches its report:
11 sprites and 2 packs at tick 120 against 12 sprites and 4 packs at tick 121.

**Teeth** Two checks run in this session, each reverted at once. Deleting the modded capture step from the
check job turned `CheckJob_CapturesBothSampleVariants_EachInAStepOfItsOwn` red, so a Mac job that silently
dropped one of its two captures fails the quality checks. Setting the Mac's `captures` to `$false` in
`ci-machines.ps1` turned five tests red - `CiMachines_ThatCaptureTheSampleScene_AreWindowsLinuxX64AndTheMac`,
the three cases of `CiMachines_OnMainOrStartedByHand_HaveTheMacToo_RunningBothHalvesOfTheGate` and
`SampleReferences_HoldNothingBeyondThosePicturesAndTheirProvenance` - so the Mac cannot be taken off the
capture list, and its references cannot go missing, without the gate saying so. The solution filter cannot
leave a variant out either: `MacGateFilter_HoldsEveryProjectOfTheSolution_ButTheTestsThatNeedAGpuDevice`
holds the filter to every project of the solution but the seven test projects that need a GPU device, so both
sample packs and the sample runner are always in it.

**Notes for review** This session added none: it changed `questions.md`, `progress.md`, `plan.json` and
`status.md` only.

**Follow-ups** Two temporary branches from the capture work are still on GitHub
(`tmp/m4-sample-ci-mac-capture`, `tmp/m4-sample-ci-mac-capture-2`); deleting a remote branch needs the owner.
The Mac check job waited about 40 minutes for a hosted runner in this run, and an earlier dispatch was
cancelled by that queue after 29 minutes; the Mac's part of a run is slow for that reason alone, not for
anything the captures added (both captures and both comparisons together took 13 seconds).

## 2026-12-23, T7: the moved piece turns all three systems red, and the branch handed over clean

**What changed** `origin/main` merged into the goal branch (c5367e3c, 191 commits behind): the four conflicts
the orchestrator named were resolved keeping both sides' meaning - each capture machine now carries its
`captures` flag *and* main's `gate-solution`, `CiMachinesTests` holds both lists and both of main's and this
branch's tests, and the two sides' `CiWorkflow` helpers became one (main's nullable `JobNamed`/`StepNamed`
with this branch's `StepsOfTheJob` over a shared `LinesOfTheJob`; the callers in `CiWorkflowTests` go through
its own asserting wrappers). No engine code changed on the goal branch in this session.

The deliberate movement lives only on `tmp/m4-sample-ci-moved-sprite` (3db13253, one commit over the merge):
figure 7 of the sample scene stands `3 * WholeRaw / 16` further east, which is three pixels at the view's 16
pixels to a whole unit (`SceneView.FigurePixels`). Nothing else: no reference, no tolerance, no comparison
code, no new content, and the figure the capture's eight reach but the two-figure scenes the tests build do
not.

**The red run (every acceptance of "A deliberate sprite movement makes CI red")** Run 51303768210
(`workflow_dispatch`, commit 3db13253, branch `tmp/m4-sample-ci-moved-sprite`). The three capturing check
jobs each held both captures and then failed on their own two comparison steps, against their own machine's
reference pair, with the same measured difference everywhere:

| system | job | base | modded |
|---|---|---|---|
| Windows x64 | 158517647412 | 192 of 3686400 differ, largest channel difference 243 | 240 of 3686400, 200 |
| Linux x64 | 158517647472 | 192 of 3686400, 243 | 240 of 3686400, 200 |
| macOS ARM64 | 158517647409 | 192 of 3686400, 243 | 240 of 3686400, 200 |

Both captures held in every one of those jobs (`held: … with its report beside it`), so the red is the
comparison and not a capture, a build or a missing file; each comparison named the reference, the rule
(`exact-pixels, tolerance 0 per channel`) and the measured difference, and left its difference picture in the
variant's upload. The `native-aot` job (158517645956) is the same story for the build games ship as: its two
published-build captures failed against the Linux references with 192 and 240, while its check that the two
builds agree still printed `0 of 3686400 pixels differ` - the shipped build and the regular runtime drew the
same moved scene.

The gate step of those jobs is red too, on exactly the two tests that read the scene's published places -
`SampleScene_PublishedOnTheFirstTick_HoldsEveryFigureItWasBuiltWith` and
`SampleScene_AdvancedThroughItsSession_PublishesEveryFigureWithItsPreviousValues` (and
`Check_AfterEveryPublicApiChangeIsReverted_IsGreen` in the quality job, which runs that gate on a copy). They
are the engine's own tests catching the same movement, not an unrelated gate: both name figure 7 standing at
7.4375 where 7.25 was expected. `compare-trails` is red because the jobs that failed never wrote their trails.

**Proved on this PC first, before the run** With the branch built here: both captures held
(`tick 120 of 120`, `tick 121 of 120`, 4 frames on direct3d12) and both comparisons exited 1 with the same
192 and 240 pixels and the same largest channel differences as CI. The difference picture shows two bars
three pixels wide and sixteen tall in the top-left corner, where the figure and its patch of ground left and
arrived - nothing else in the 2560x1440 picture changed.

**The goal branch is clean** Its own captures on this PC are byte-identical to the committed Windows
references (`sha256 21a70e6f…9c4971` base, `d65cb70d…301ecd` modded) and both comparisons printed
`measured: 0 of 3686400 pixels differ, largest channel difference 0`. The merge commit c5367e3c carries
neither the movement nor any changed reference.

**Gates** Fast check GREEN in 131.7s after the merge (build 83.1s, fast tests 45.2s, guard scan 3.4s).
`../tradegame-game` (`main`, ea0ed96) built against this worktree with `EngineRoot` =
`C:/Users/Trenton/source/repos/economicon--m4-sample-ci/`: **GREEN in 45.7s** (build 19.6s, tests 25.3s,
guard scan 0.8s), no file changed there (`git status` empty), and its Release output carries this worktree's
`Economicon.Core.dll` to the byte (sha256 `434307E80141F408…`, which the main checkout's copy does not match).

**Full-gate time, before and after.** Before, `origin/main` (00450773) in a worktree of its own on this PC:
GREEN in 827.2s (build 35.8s, tests 788.6s, guard scan 2.8s), and a second run of the same worktree RED in
1,131.4s. After, this branch: 1,378.0s, 1,228.5s, 963.1s and 880.3s, every one of them red. On the quietest
measurement either side (no other check running, no game), main took 1,131.4s and this branch 880.3s, so the
goal's tests and twelve reference pictures do not make the full check slower; the spread is this PC's load.

**The full check is red here, on main as well (A7).** All four runs on this branch failed on the same
thirteen quality tests and nothing else: `BaseBuildCacheTests`, `PassBaselinesTests`, `EconsReleaseBuild*` and
`Check_AfterEveryPublicApiChangeIsReverted_IsGreen`, each of which spawns a whole repository build against a
fixed two-minute limit and each failing with `did not finish within 00:02:00`. They are not this goal's: the
`origin/main` worktree was red on three of those same tests in its own full run, and red on fourteen of them
with `-Tests Quality`. Run on their own the thirteen pass in 4m58s, and the whole quality project passes
alone (526 tests, 6m47s), so nothing in them is broken - the two-minute child build is what this PC cannot
always hold. CI gives those builds three times as long and main is green there. Recorded as A7 for the owner
rather than loosened: a timeout is a budget.

**Routine choices** Moved figure 7 rather than figure 0: the capture's eight figures reach it and the
two-figure scenes most tests build do not, so the movement shows in the picture while the smaller scenes stay
as they were. Put the movement in the scene's own place arithmetic rather than in the view: the goal asks for
the sample's synthetic data to move, and a view-only offset would leave the sim's published places saying the
figure had not moved.

**Notes for review** This session added none of its own. The merge brings main's `.github` changes into the
branch's list, and the "removes a line" notes under `.github/workflows/ci.yml` are main's own rewrite of the
concurrency comment and this branch's `native-aot` timeout line, both already explained in the T6 entry.

**Follow-ups**
- Three temporary branches are now on GitHub (`tmp/m4-sample-ci-mac-capture`, `tmp/m4-sample-ci-mac-capture-2`,
  `tmp/m4-sample-ci-moved-sprite`); deleting a remote branch needs the owner. The last one must never merge.
- The two-minute limit on the builds those quality tests spawn is marginal on this PC (A7). Worth a goal of
  its own: measure the fresh-copy `dotnet build src/Economicon.Cli` here and decide whether the limit, or the
  way the tests spawn builds, should change.

## finish-goal (2026-12-23)

**Adversary round 1 - SHIP, no findings.** The review ran against commit `9be66bc8` with `main` as the base.
It found no goal gap, no bug and no untested behavior: every *Done when* item it could test is met. What it
proved for itself, rather than took from progress.md: the six committed references each carry the sha256 its
own runner's log printed (runs 51226538172 for Windows and Linux, 51238874147 for the Mac), so no reference is
another machine's pixels; the Mac really compares (run 51242771256, `0 of 3686400 pixels differ` for both
variants on Metal); the deliberate red is the comparison itself and nothing else (run 51303768210, all three
check jobs and `native-aot` red on their own comparison steps after both captures held); and it reproduced the
documented capture and comparison commands at HEAD on this PC, six captures to the same two hashes. It tried
four ways to make the check pass vacuously - a 1280x720 capture in the base capture's place (`SizesDiffer`,
exit 1), a 5120x2880 capture (refused, exit 1 with both streams kept), a comparison that can never fail a job
(`$run.ExitCode -eq 0` to `$true`: 7 of 19 `SampleComparison*` tests red) and a build comparison that never
compares (`$disagreements = @()`: 10 of 22 `SampleBuilds*` tests red) - and each was caught. Its own full-gate
run was red on exactly the thirteen build-spawning tests A7 names, while five lanes were building; it could
not therefore confirm or deny A7 from a quiet PC.

Its nine notes, all non-blocking. Fixed here, no second review: three owner-text slips in questions.md (A2's
heading said "tier", Q1's heading was 86 characters and A7's 94, against the 80 and 90 the workflow doc sets).
The rest are follow-ups below, except two that need nothing: the `native-aot` job's growth from about 3 to 11
minutes is the two sample builds it now does, with its raised timeout and reason already recorded in the T6
entry; and every "Notes for review" line in the gate output is accounted for (the `.github/*` CI files, each
with a reason per task, and the two "removes a line" entries explained in the T6 entry) - no suppression, no
skipped, removed or renamed test, no loosened budget, no package, no process file.

**Follow-ups from the review**
- `.github/sample-builds.ps1:60-69` leaves `frames` and `spritesSkipped` out of the fields two builds may
  differ in, so the shipped and ordinary builds must have drawn the same *number* of frames. `frames` is the
  readiness loop's count, closer to timing than to the stable fields the goal lists; all of the review's and
  this session's captures reported 4, but a slow runner could turn that step red with identical pictures.
  Adding the two to the transient list is a line and a test, and is not what the goal's own use reaches.
- `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs:528` scrapes every `Verbs*.cs` with a pattern that
  also matches option names, so `--difference` and `file` sit in its "binary verbs" list. The assertion only
  goes one way, so nothing is wrong today; the list reads stricter than it is.
- The check job has no test pinning its capture steps to the recorded specification the way the native job's
  `NativeAotJob_CapturesAtTheOneRecordedSpecification` does. A step that passed its own `-Width` is caught
  only by the comparison's size mismatch - which the review proved does catch it - so the gap is in what the
  tests say, not in what CI does.

**The full gate at finish, twice (A7 again).** `pwsh -NoProfile -File scripts/check.ps1 -Full` at `9be66bc8`:
`RED in 1,202.1s` (build 103.2s ok, tests (all) 1,085.5s FAIL, guard scan 13.2s ok) and, re-run with no other
check running, `RED in 1,110.5s` (build 59.2s, tests (all) 1,044.2s, guard scan 7.0s). Both are red on the
thirteen build-spawning tests A7 names and nothing else of this goal's; no sample, capture, comparison,
reference or workflow test failed in either. The adversary's own run, in its own worktree, was red on exactly
the same thirteen. The second run also caught
`PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame`, which ran 1,000 frames and
landed 0 of 213 injected keys; it passes on its own in 44 ms, and this branch changes no file in
`src/Economicon.Platform` or `tests/Economicon.Platform.WindowAndInput.Tests` (`git diff --name-only
main...HEAD`), so it is another test this PC's load breaks, not this goal's. The second run was not in fact
quiet: 56 `dotnet` processes were up by the time it finished, other lanes having started meanwhile.

**Follow-up** `PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame` starves to
zero keys in 1,000 frames when several builds run beside it. It belongs with the two-minute-limit follow-up
above: the same goal that measures this PC's build time should decide what a window-pump test may assume about
a loaded machine.

**CI on the branch head is red, and the adversary's note 3 was right (T8).** The pull request (#73) is what
starts a run on this branch now, so it is the first full run of the merged head: run 51344846867 (commit
`91abdccf`). Every check job is green - Windows x64 and Linux x64 each captured both variants and both
comparisons printed `0 of 3686400 pixels differ` against their own references - and the `native-aot` job
published the sample, captured both variants from the published output and matched both against the Linux
references and against the same run's regular-runtime captures at `0 of 3686400 pixels differ`. Every picture
in the run is identical. What failed is the two steps that compare the two builds' *reports*: the aot build
reported `host.render.fenceObservation.frames = 7` against the regular runtime's 9 for the base scene, and 38
against 55 for both `host.render.fenceObservation.frames` and `host.responseSubmission` in the modded scene.

Those are the host's own frame counters, decided by how many frames the bounded readiness preparation needed
on that runner at that moment - the "transient frame identifiers" the goal's own *Done when* says need not
match, not the "drawing counts" it says must. The adversary named this exactly (note 3): `.github/
sample-builds.ps1:60-69` leaves `frames` out of the transient list, so the two builds must have drawn the same
*number* of frames. Every capture taken until now, on this PC and on the runners, happened to report the same
count, which is why it had never been red. Recorded as T8 rather than fixed in this session: a review session
that also builds outgrows its context.

**Follow-up closed.** The `frames`/`spritesSkipped` follow-up above is now T8; `host.responseSubmission`
belongs with it.

**Follow-up: a second load-sensitive fast test.** The stop gate's fast run after the finish commits went red on
`Call_CarryingATokenThatIsNotThisRuns_SaysTheTokenWasWhatWasWrong_AndExitsWithTheEngineCode`: 3.1s against the
3s fast-test limit, with the gate itself noting other programs on 6% of the PC. It runs in 92-109 ms on its
own (three runs), was last changed on `main` on 2026-12-15 (930447e4) and this branch touches no file near it,
so it is the same load story as A7 and the window-pump test, in a third place. The fast gate was GREEN in
94.8s ten minutes earlier on the same commit. It belongs with the goal that measures this PC's load.

**Follow-up: a fourth load-sensitive test, this one an allocation assertion.** The next stop-gate fast run went
red on `RunTick_FrameAfterFrameOverSortsAndScrolls_AllocatesNothing`
(`tests/Economicon.Cli.Rendering.Tests/DrawnTableLoadTests.cs:53`): the other threads allocated 24 bytes where
it requires zero, with the gate reporting other programs on 34% of the PC and 115 `dotnet` processes up. It
passes three times out of three on its own (41-71 ms). Its subject and its test came from `m5-widgets` on
2026-12-22 (0969ea1d) and are on `main`; this branch changes no file in `src/Economicon.Cli.Rendering` or its
tests. Four different tests have now failed the gate in this session under other lanes' load - thirteen
build-spawning quality tests (A7), a window-pump test, a 3s-limit CLI test and now an allocation assertion -
and the fast gate was GREEN twice on this same commit between them. The load, not the work, is what these
measure; the goal that measures this PC (A7's follow-up) should decide what such tests may assume.

## T8 (2026-12-23, the orchestrating session): the two builds may differ in how many frames a run took
**Decision.** Two more report fields may differ between the builds: `fenceObservation` and `responseSubmission`.
Both count the host's own frames, which grow with how long a run waits for its content. Evidence: runs 51303768210
(13 against 9) and 51344846867 (7 against 9; 38 against 55) disagreed on them with 0 of 3,686,400 pixels differing.
The seed, dimensions, variant, ticks, backend, pass order and drawing counts are still compared, one test each.
**Tests.** A case for each moved field, both red before the change, and `SampleBuilds_LetsTheBuildsDifferInTheseFieldsAlone`,
which holds the whole list. `main` (the widgets, the idle rules, the Mac packaging fix) is merged in.
**Open until the pull request's run is green:** T8's last acceptance is that run; the merge waits for it.
