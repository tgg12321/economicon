# Progress

## 2026-12-19: Planned 8 tasks

Eight tasks: one per approved *Done when* item apart from T1, which opens the acceptance record every other
task writes into, and T8, which closes items 8 and 9 together because both are final evidence that can only be
gathered once everything else is accounted for.

What the plan is built on, all checked in this planning session:

- **Every preceding child has a summary on the main branch.** Reading each child's summary.md out of
  origin/main succeeds for all eleven, m3-rules-world, m3-hot-reload and m3-save-pack-changes included (the
  last merged at 47ccf7ba). Nothing is blocked on an absent child; T1 records the merge commits and T8
  rechecks the merge state before acceptance is claimed.
- **The full gate runs every test.** scripts/check.ps1 applies the TestCategory!=Slow filter only when not
  given -Full, so any test in a test project is in check.ps1 -Full and in all three CI gate jobs; macOS runs
  the subset in .github/macos-gate.slnf, which carries the Content, Cli, Persistence, HotReload, Session, Sim
  and Quality test projects. The round-trip, staged-fault and save proofs therefore need verifying and naming
  in the record, not re-running in a new gate.
- **The fingerprint comparison already spans four builds.** .github/sample-fingerprints.ps1 appends the sample
  base pack's and the base-pack-plus-data-mod's fingerprint lines to each machine's artifact, and the
  compare-trails job compares four of them with -Expected 4. T3 verifies the missing-artifact and
  missing-value failures rather than building a comparison.
- **The peers job already walks the scenario folder.** .github/peered-scenarios.ps1 plays every file in
  scenarios/ as 2 and 4 peers on all three systems, and pack-load.json and pack-mod-load.json are in it. The
  cross-system data-mod rules trail is the engine trail's pack-rules section
  (src/Economicon.Cli/PackRulesTrail.cs), which ticks the sample world with the base pack alone and with every
  other sample pack over it, and is compared across the four builds. T5 verifies and records.
- **Every *Performance* scenario already has a baseline for the owner's PC.** benchmarks/baselines.jsonl holds
  pack-order, content-read, content-load, defs-lookup, patched-content-load, content-fingerprint,
  core-load-8-worlds-from-content, rules-load, modifier-load, reload-under-load and save-remap for the
  9950X3D, each recorded median inside its budget. T2 is a measuring and accounting task, and the goal's
  owner-file allowance for a first baseline is expected to stay unused.
- **The one plain gap found while planning:** CI runs econ content validate on both sample pack sets only
  inside sample-fingerprints.ps1, which throws on a non-zero exit or a missing fingerprint and looks at
  nothing else, not the error list, not the load order, not whether defs were checked rather than manifests
  read. That is T4, and it is the only task expected to change .github/workflows/ci.yml.
- **The game's own CI is reachable.** Listing runs for the tradegame-game repository shows scheduled check
  runs on its main branch succeeding on 2026-12-18 and 2026-12-19, which is the nightly against engine main
  the owner settled on 2026-12-17 (work/m2-tooling-acceptance/questions.md, Q2). T8 reads the run itself for
  the engine commit it tested, rather than trusting the pinned version file.

Risk order: budget drift and any missing baseline are T2, the second task, because a budget miss is the one
finding that could need the owner. The stale-evidence risk is answered by the shape of the whole plan, which
re-verifies the current integrated paths and names them in a record a test reads, instead of copying older
summaries' success claims.

Three technical questions were decided rather than parked, and are logged as assumptions A1 to A3 in
questions.md: the reload-under-load maximum (the owner's 2026-12-18 answer supersedes the literal frame figure
in this goal), the acceptance record's form and location, and how the final evidence identifies the engine
commit the game's CI tested. None meets the bar for stopping, so no task is blocked.

## Orchestrator notes (2026-12-19, outside gap check of main at 4f2914df; verify before relying on them)
- m3-save-pack-changes is now merged (47ccf7ba); its items are no longer 'arriving'.
- The owner set engine:reload-under-load its own ~100 ms maximum on 2026-12-18 (work/m3-hot-reload/questions.md Q1); that answer supersedes any literal 13.9 ms reload requirement in this goal.
- Likely gaps per the check: a consolidated proof inventory per child (Mods/Visibility mapping, integrated Speed evidence); consolidated full-size Release measurements (ordinary CI cuts core-load to 10,000 entities, so it is not full-size proof); a trade-game CI run against engine main (the earlier evidence is only a local sibling gate).
- Known noise: reload-under-load exceeded 100 ms in 2 of 40 runs on a busy PC (hot-reload A6); GPU frame timing, Windows key injection and a help test have flaked before.
