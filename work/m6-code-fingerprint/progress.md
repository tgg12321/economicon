# Progress

## Orchestrator note (2026-12-22): what this builds on, and lanes beside it
**What this builds on.** `m6-mod-loader` is finished and reviewed, and this branch already holds it (73709adf) while
its merge to `main` waits on CI. Its summary (`work/m6-mod-loader/summary.md`) says where the loaded bytes stay in
hand for this goal. Merge `main` in once the loader is there, not before.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Performance.** This goal has no budget; report the load-time hashing cost and leave `econ bench` suites alone.
Another lane may be recording frame timings.

**Who owns what, so the lanes do not collide:**
- `m6-mod-sdk` (finished, merging next) owns the SDK package and its pack layout. `m5-widgets` owns the widget
  files. `m4-frame-bench` owns the presentation bench. `m4-sample-ci` is editing the CI workflow file: if the
  fingerprint comparison on CI needs a change there, do that task last, after merging `main`.
- `m7-idle-rules` owns the idle sample.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

## 2026-12-22, plan-goal: planned 7 tasks

Seven tasks, in the order each builds on the last: the hash itself and the loader surface that carries it
(T1), the fingerprint part and its difference text (T2), then the three formats that compare fingerprints -
saves (T3), replays and session claims (T4) - the single-machine report (T5), the CLI and run report output
(T6), and last the committed code pack with CI's cross-machine comparison (T7).

**What the code already gives this goal.** `PackAssemblyResult.Bytes` holds the exact bytes each assembly was
loaded from, kept for this goal by `m6-mod-loader` (T9 there). A pack's private libraries are read eagerly in
`PackCodeSet.CannotBeBuiltOn`, in reference order, before the host closes its packs - so every byte the hash
needs is in hand at load, in an order that is the same on every machine. `PackAssemblies.Take` is the one
place a file's bytes become an assembly, which is where a hash per loaded path can be taken once.

**Why the risk sits in T1 and T7.** Two risks could stop the goal. The first is whether the loaded bytes of a
pack's private libraries can be gathered deterministically at all; they can (above), so it is proved inside T1
rather than as a spike. The second is cross-machine equality: `quality/Economicon.props` sets `Deterministic`
but no `PathMap`, so two machines' builds of one mod are not expected to be byte-identical. T7 therefore opens
with the decision record for how CI compares a code pack across Windows, Linux and macOS, and it is the last
task because `m4-sample-ci` owns the workflow file (orchestrator note) and `.github/` is touched only there.

**Nothing moves without code mods.** Every existing fingerprint number must survive, so the code part has to
fold into `ContentFingerprint.Value` only where a code pack exists. That is T2's first acceptance criterion,
read off the goldens and recorded sample fingerprints rather than asserted in prose.

**Files the tasks change that are the agent's with a reason**, each to be given its one line in this log when
it happens: `.verified.*` goldens for the `econ content code`, run report and validate shapes (T5, T6),
`PublicAPI.Unshipped.txt` for the new fingerprint surface (T1, T2), `Economicon.slnx` and
`.github/macos-gate.slnf` for the second build of the stand-in mod (T1), `CommittedPackTests`' load order for
the new committed pack (T7), and `.github/` for the fingerprint comparison (T7 only). No process file is
needed by any task.

**Still open, decided inside its task:** whether `econ content validate` loads a code pack's assembly bytes so
its fingerprint matches a run's (T6) - it reverses part of `m6-mod-loader`'s A2, which held that code is shown
by `econ content code` alone; and how the save and replay heads carry the part while older files still read
(T3, T4).

**Gate note (planning session).** The fast check came back red before this plan was committed, on two
`SampleScene.Run.Tests` failures that nothing in this goal touches: an earlier interrupted run had left the
sample packs under that assembly's build output renamed to `samples-aside`, which is what
`SampleSceneFailureTests` does for the length of one test and restores in its `finally`. With the folder still
aside, that test's own `Directory.Move` is refused and every other run in the assembly loads no pack. Renaming
it back made the check green in 102.5s with no source change. A follow-up, not a task: the fixture leaves the
packs aside whenever its process is killed mid-test, and nothing puts them back on the next run.
