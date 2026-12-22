# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

Lanes run in parallel, up to five at a time on this PC. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- `m6-mod-loader` is running beside this goal and owns the pack manifest, `ModuleCatalog`, module loading and how
  `econ` finds modules. Follow what is on `main`; do not change those files. If a task needs what the loader adds,
  mark it blocked with "waits on m6-mod-loader reaching main" and go on with the others.
- `m5-layout-tree`, `m5-data-binding`, `m7-idle-rules` and `m4-sample` own the UI, the idle sample and the sample scene.
- The engine will be renamed later. Define package IDs and the version in one place, as goal.md asks.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait
  for it; if a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**CI layout since 2026-12-22 (owner approved):** Windows, Linux and ARM Linux run on every push; the Mac runs only on
`main`, nightly and by hand (`.github/ci-machines.ps1`). Where goal.md says "all three systems", wire the check so the
Mac runs it in that same place; the Mac result comes after the merge and is not a wait or an owner question. Say so in
the summary. Quality tests are their own CI job (`check.ps1 -Tests Engine|Quality|All`); keep added CI time small, for
example by sharing one scratch build between assertions.

## 2026-12-22 — Planned 8 tasks

The eight tasks cover the eight *Done when* items one for one, and each is a slice a mod build can be seen
doing: pack (T1), build from the packages alone (T2), the determinism rules (T3), the house style staying
behind (T4), the tier stamp (T5), the output holding no engine assembly (T6), the pack folder (T7), CI
packing and the three systems (T8).

What the reading of the repo found, and what the plan rests on:

- **Nothing in the repo packs today.** `IsPackable` appears once, as `false`, in `quality/Economicon.Tests.props`;
  no project sets a package ID and no version is defined anywhere in `src/` or `quality/`. T1 therefore
  introduces the packaging settings, the IDs and the version, and goal.md leaves all three to the agent.
- **What a mod compiles against** is `Economicon.Core`, `Economicon.Content` and `Economicon.Sim` (Sim
  references the other two), plus the two packages they expose: `Microsoft.Extensions.Logging.Abstractions`
  and `System.IO.Hashing`. `Economicon.UI` is out of reach for now: it references `Economicon.Render`, which
  brings SDL.
- **The rules reach a project through `quality/Economicon.props`**, which hands every project the determinism
  analyzer assembly, `Economicon.globalconfig`, `BannedSymbols.txt`, `BannedSymbols.Sim.txt` and
  `CodeMetricsConfig.txt`, and sets the house style (warnings as errors, code style in build, the
  documentation file, Meziantou and Roslynator). T3 and T4 are the two halves of splitting that file: what a
  mod gets and what stays the engine's.
- **The risk goal.md names first** — the third-party banned-symbol analyzer arriving in a mod's build with the
  right licence and without the modder adding it — is proved in T2, the first task that produces a green
  package, by a `DateTime.Now` refusal in a project that names no analyzer package. If it cannot travel, the
  goal is in trouble while only one task has been spent.
- **The gate-time risk** is answered by the existing fixture machinery
  (`tests/Economicon.Quality.Tests`: `ScratchFolder`, `DotnetBuild`, `FixtureProject`, `RepoCopy`), which
  already builds dozens of scratch projects. Note that `ScratchFolder` writes under the repo's own `tmp/`, so
  a project there inherits `Directory.Build.props`, `Directory.Packages.props` and `global.json`: T2 needs a
  scratch folder outside the checkout, which is new machinery and part of that task.
- **`econ content validate <pack>...`** already exists (`src/Economicon.Cli/ContentCommand.cs`), so T7 proves
  the pack folder with the tool the owner would use.
