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
