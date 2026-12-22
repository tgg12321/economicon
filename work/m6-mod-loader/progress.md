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

Lanes run in parallel. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- Put a new bench scenario in its own partial file.
- `m7-idle-rules` owns `samples/IdleGame*` and may add small public members to the sim; `m6-mod-sdk` owns packing. Stay in
  the loader, the manifest, the module catalog and the `econ` verbs that take packs.

## Planned 8 tasks (2026-12-22)

Read goal.md, CLAUDE.md, docs/agents/workflow.md, design sections 4.6, 5 and 7.1, and the code this touches:
`PackManifest` and its reader, `ContentPack`/`FolderPack`/`PackSet`/`PackOrder`, `IModule`,
`SimAssemblyAttribute`, `ModuleCatalog`, `PackListing`/`PackListed`, `ScenarioFile`, the `econ content` verbs,
`quality/Economicon.props` (IsAotCompatible is on everywhere) and the architecture tests in
`tests/Economicon.Quality.Tests`. There is no `src/Economicon.Mods` yet; T1 creates it with its test project.

The eight tasks are vertical slices in dependency order: T1 loads an assembly out of a pack against the host's
own engine (the risky part, with the load-context and trim/AOT-marking research goal.md asks for first), T2
makes the modules an assembly declares, T3 adds the manifest fields, T4 builds a run's modules from a pack set
so `econ run` runs a pack's module, T5 shows the code packs before the code runs and skips presentation
assemblies, T6 covers dependencies between packs' code and two versions of one library, T7 sweeps the refusals
earlier tasks did not already cover, T8 holds the loader to one place and proves the per-tick budget. T3 has no
dependency on T1 or T2, so a session may take it alongside whichever of them is next.

Where the recurring pieces went: the zero-allocation tick test with a loaded mod's system is in T8 beside the
architecture test (it needs a loaded system, which only exists after T4); the load time in the run report is in
T5 with the rest of what a host sees; no task re-runs the gates, which `finish-goal` does once.

Open technical choices are planned into the task that needs them rather than parked: the load-context design and
how the loader project is marked for the trim and AOT analysers are T1's first acceptance criterion, how an
assembly declares its modules is T2's, and the manifest's field names are T3's. Nothing here is a creative or a
guardrail question, so questions.md starts empty (owner, 2026-12-22: do not stop on an open choice).

Settings, golden and declared-API files these tasks will touch, each the agent's own with a reason in
progress.md when it happens: `Economicon.slnx` and `.github/macos-gate.slnf` (the new project, appended), the
trim/AOT marking in `src/Economicon.Mods` and whatever narrow setting it needs, `PublicAPI.Unshipped.txt` for
`Economicon.Content` and the new assembly, and the canonical-form golden files for the new manifest field.
