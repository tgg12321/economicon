# Progress

## Orchestrator note (2026-12-22): what this builds on, and lanes beside it
**What this builds on.** `m5-layout-tree` is on `main`. This branch also holds the batch that is on its way to `main`
(0580877f: the mod loader, the mod SDK, and `m4-d3d12-frame-budget`, which split `Renderer.cs` into several files), so
line drawing is written against the code it will merge with. Merge `main` in once that batch is there.

**What waits.** Tooltip and pointer work wait for `m5-widgets` on `main`; binding waits for `m5-data-binding`, which
itself waits for `m5-widgets`. Plan them as late tasks and mark them blocked with "waits on `<child>` reaching main".
Everything else can be done now.

**Performance.** The PC has been quiet since 22:00 on 2026-12-22, so a timing run while you develop is fine, one at a
time, noting how busy the PC was. Recording baselines and adding `chart-load` to the presentation suite still wait for
`m4-frame-bench` to reach `main`: keep them as the last task, blocked with that reason, never counted as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Online checks.** From this branch on, GitHub runs the full check on the finished goal's pull request and not on
each push. A branch push starts nothing; that is intended. The local checks carry the work until then.

**Who owns what, so the lanes do not collide:**
- `m5-widgets` owns the widget registry, pointer routing, tooltip and widget files: use them after it merges.
- `m4-frame-bench` owns the presentation bench and its suite; `m7-idle-rules` owns the idle sample;
  `m6-code-fingerprint` owns the content fingerprint. Keep line code in new files in `src/Economicon.Render`.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.
