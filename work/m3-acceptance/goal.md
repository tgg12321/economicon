# The full content proof on every system

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-17, drafted from the approved epic's Breakdown (child 12); approved by the owner 2026-12-17
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** The full content proof on every system
**Summary:** You get proof that content packs, mods, rules and saves work together on every supported system. The full speed checks have recorded comparisons for your PC, and the trading game's own checks show it still works with the engine.
**You'll get:**
- Content and mods checked together on Windows, Linux and Mac
- The same content code on every machine and in the build games ship as
- Full size speed checks with recorded comparisons for your PC
- Proof from the trading game's own checks against the latest engine

## Why
The epic's final child proves the milestone as a whole: every performance scenario at full size with its
baseline, sample content validation and a multi-peer content scenario in CI, the cross-machine fingerprint
gate, and the trading game's gate against engine `main`.

The earlier children own the mechanisms and their individual proofs. This goal checks that those proofs
cover the approved epic together and that the required gates run them. Existing work is reused; a missing
proof is addressed only where the epic requires it.

The owner's 2026-12-17 answer in `work/m2-tooling-acceptance/questions.md`, Q2, settles the trading-game
gate's ownership: `tradegame-game` runs its own CI, pinned to its engine version, plus a nightly run against
engine `main`. This goal uses that game's own run against engine `main` as the proof.

## Done when
This child depends on every other M3 child reaching `main`. Existing summaries are evidence of delivered
work, not a substitute for the final integrated checks.

- [ ] **The milestone's proofs are accounted for.** Record where each approved epic *Done when* item is
      proved: round trip, precise staged errors, the data mod in the database and world, both changed-pack
      save cases, each child's **Mods** and **Visibility** proof, and **Speed**. Reuse existing tests and
      recorded evidence; close only gaps needed to meet those items.
- [ ] **Samples validated in CI.** CI runs `econ content validate --json` on the sample base pack and on the
      base pack with the sample data mod. Both exit 0, with no content errors, the packs in load order and
      the fingerprint and its parts. The proof checks the content, rather than merely opening manifests.
      The epic's seeded-fault checks run through the full gate: one fault is reported exactly once, every
      fault of a failing stage is reported, and later stages do not produce follow-on errors.
- [ ] **The round trip remains in the full gate.** The sample base pack loads, its loaded defs are written
      back out as def files, and those files load to an equal database, def by def and field by field, with
      the same fingerprint. The test runs in `check.ps1 -Full` and CI on Windows x64, Linux x64 and macOS ARM64.
- [ ] **The content scenario runs as peers.** CI runs the sample content scenario as several in-process
      peers. Preserve the prerequisite's pack- and module-mismatch refusals and replay checks, with the
      differing pack or module named. The data-mod rules proof changes the world's hash trail from the
      base-only run and produces the same trail on all three operating systems.
- [ ] **The fingerprint gate is complete.** The cross-machine comparison fails unless the sample pack's
      fingerprint is byte-identical on Windows x64, Linux x64, macOS ARM64 and the NativeAOT build. Preserve
      the existing comparison for the base pack with and without the data mod, including failure when a
      required value is missing.
- [ ] **Changed-pack saves complete the proof.** The full gate includes the save child's two epic cases:
      adding the data mod changes at least one saved reference's dense ID while preserving every reference's
      `pack:name`, gives no difference through M2's diff by `pack:name`, replays the post-snapshot command log
      with remapped IDs, and then ticks with mod content in use. Removing a needed mod loads nothing and
      makes `econ run` exit 3, listing exactly every missing pack and missing `pack:name` with its state
      reference count; the public load call returns the same list. A save referring to nothing from a
      removed pack still loads.
- [ ] **Every scenario runs at full size with a baseline.** `econ bench` on the M3 scenarios exits 0 on the
      owner's PC in Release. Every scenario in *Performance* has a stored baseline for that PC and meets its
      governing budget. Def lookup, rule evaluation and modifier combining allocate exactly zero bytes per
      tick after warm-up, with small fast tests using `Economicon.Testing`. While content reloads,
      `core-load` at 8 threads has no tick over 13.9 ms. Record the measurements and baseline coverage.
- [ ] **The engine gates are green.** `pwsh scripts/check.ps1 -Full` passes. All preceding M3 children are
      merged before final acceptance; this child completes the epic's twelve-child set when merged.
      Final CI on `main` is green: Windows x64, Linux x64, macOS ARM64, NativeAOT and the cross-machine hash
      comparison. Record the full gate's time before and after this goal.
- [ ] **The trading game's own gate is green against engine main.** Record the game's CI run proving
      `pwsh scripts/check.ps1 -Full` passes against engine `main`, identifying the tested engine commit.
      No file in `tradegame-game` is changed by this goal. A run against only the game's pinned engine
      version does not establish this acceptance item.

## Scope
**In:**
- The milestone-wide acceptance check against the epic's existing criteria.
- CI validation of the sample packs and the sample content scenario as several peers.
- The round-trip and cross-machine fingerprint gates, including NativeAOT.
- The existing rules scenario's cross-OS hash proof.
- All epic performance scenarios at full size, baseline coverage and zero-allocation proofs.
- The changed-pack save proofs as part of the completed milestone.
- Recorded evidence from `tradegame-game`'s own CI against engine `main`.

**Out:**
- New content mechanisms, rule operators, effects, mechanics, balance or real game content.
- General cleanup of prerequisite follow-ups unrelated to an epic acceptance item.
- C# mod assembly loading, the mod SDK and assembly hashes in fingerprints.
- Network handshakes beyond in-process peers.
- Loading saves while dropping missing content.
- Hot reload that adds or removes defs, changes world settings or tunable defaults, or replays across a reload.
- Changes to `tradegame-game`, its visibility, credentials or CI ownership.

## Decisions already made
- **Acceptance depends on every other M3 child.** The epic starts this child once the others are on `main`.
- **The sample content is synthetic**, with no game meaning. The base pack uses the same loading path as a mod.
- **Individual children own their mechanisms.** This child proves the approved milestone together and at
  full size; it does not replace their public APIs or invent parallel loading, reporting or testing paths.
- **Validation is staged**, reports every fault of a failing stage and stops before later stages. Errors
  retain pack, file, line and the IDs involved.
- **The fingerprint covers resolved sim content, packs in load order with versions, and modules with
  versions.** It must match for peers and replays. Saves record it but use remapping rather than require a match.
- **Performance is measured on the owner's PC.** Existing baselines are preserved; re-recording one or
  loosening a budget remains an owner decision.
- **The trading game owns its CI** (owner, 2026-12-17, tooling acceptance Q2). Its nightly run against engine
  `main` supplies this goal's cross-repo proof. No engine-side private-repository checkout is required.
- **No new package is approved by this goal.**

## Approach
0. **Blocking rule.** Check the prerequisite state on `main`. Work depending on an absent child is blocked
   with “waits on `<child>` reaching main”, rather than treated as an owner question. The implementation
   start condition remains the epic's requirement that every preceding child be on `main`.
1. **Acceptance inventory:** map the epic's criteria to existing tests, CI steps, scenarios and evidence.
   Identify only missing proofs required by the approved epic.
2. **Samples and peers:** verify or complete CI's sample validation and multi-peer scenario coverage.
3. **Round trip and machine comparisons:** verify the full-gate round trip, fingerprint comparison across
   all four builds and rules trails across all three operating systems.
4. **Save and visibility coverage:** verify the integrated changed-pack save cases and the required
   diagnostics through the existing surfaces.
5. **Full-size performance:** run every required scenario, check stored baselines and zero-allocation
   proofs, and record reload-under-load measurements.
6. **Final gates and evidence:** run the full engine gate, record CI on `main` and the game's own CI against
   engine `main`, and write the milestone acceptance result.

The planner sets the task split from the inventory without adding scope.

**Rejected by the epic's constraints:**
- **Replacing full-size scenarios with smaller acceptance loads.** The final child explicitly requires full size.
- **Comparing fingerprints on fewer builds.** NativeAOT and all three operating systems are required.
- **Treating manifest-only validation as the content proof.** The epic requires loaded defs, rules and faults.
- **Adding an engine-side game checkout gate.** The owner's answer assigns that check to the game.

## Performance
The epic's row for this child is “all of the above at full size, with baselines”, with the same budgets.
Use the governing child goals and recorded owner answers where a provisional epic number was subsequently
settled; this draft does not reset those decisions.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `pack-order`: 200 manifests, 3 dependencies each, read and ordered | median ≤ 50 ms; retain the child's settled additional limits | epic row 1 and the pack child's recorded decisions |
| `content-read`: 20,000 defs of 4 types, 10 fields and 2 references each, 1 thread | median ≤ 300 ms | epic row 2 |
| `content-load`: the same load plus reference resolution and database construction | median ≤ 400 ms | epic row 3 |
| `defs-lookup`: 1,000,000 def-field reads by dense ID inside a tick | median ≤ 2 ms, 0 bytes | epic row 3 |
| Patched `content-load`: 2,000 patches, 1,000 replaces, 500 removes, 5,000 defs inheriting 3 levels deep | median ≤ 600 ms | epic row 4 |
| Fingerprint of the patched `content-load` | median ≤ 70 ms | fingerprint child's owner answer of 2026-12-12, settling the epic's provisional 50 ms |
| 8 `core-load` worlds built from one database | defs held once per process; `core-load` remains within its M1 budget | epic row 7; retain the child's eight-world measurement contract |
| `rules-load`: 100,000 evaluations per tick of a 16-node formula and a 4-term condition, 1 thread | median ≤ 2.9 ms, 0 bytes | compiler child's tightened limit; epic row 8 provisionally allowed 3 ms |
| `modifier-load`: 100,000 values with 8 modifiers each combined per tick, 1 thread | median ≤ 3 ms, 0 bytes | epic row 9, provisional |
| One edited file of patched `content-load` while `core-load` runs on 8 threads | new content in use ≤ 2 s after save; tick-boundary swap ≤ 100 µs; no tick over 13.9 ms | epic row 10, provisional except the design's hitch line |
| A `core-load`-size save with 100,000 content references remapped after a pack change | remap ≤ 20 ms on top of M2 load time, in the background; no running world's tick over budget | epic row 11, provisional |

Check any later settled limits in the remaining children's approved goals and owner answers before planning
measurements. `core-load`'s M1 limits are median ≤ 4 ms, 99th percentile ≤ 6.9 ms and maximum ≤ 13.9 ms per tick.

Loading may allocate; warmed-up tick paths allocate zero bytes. Small fast allocation proofs use
`Economicon.Testing`; full-size runs belong in the appropriate slow tier. Preserve existing baselines.
A missing first baseline is recorded for the owner's PC; an existing baseline is not re-recorded without
the owner's decision. A miss under competing lane load is re-measured once the PC is quieter before it
counts. The schema/session child adds no performance scenario.

## Moddability
Reuse the epic's existing sample data mod and TestMod proofs through packs and the public module API.
The acceptance record covers each child's required mod proof, including data changes reaching a world,
registered rule values, reload and save remapping.

Preserve the requirement that no engine file names either mod and no test helper or base-pack file names
the data mod. Record the existing proof locations and `git grep` evidence. This goal adds no mod hooks or
content ideas.

## Visibility
Verify the epic's existing JSON surfaces, with bounded output, totals and paging: pack order and its reasons,
staged errors, resolved defs with field provenance, the ID table, fingerprint parts, schemas, mismatch
refusals, state queries, compiled rules, run-time rule failures, reload reports and changed-pack save reports.

The acceptance record names the commands, tests and CI runs demonstrating those surfaces. This draft
prescribes no additional command or report format.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- how existing evidence is mapped to the epic's acceptance items;
- CI step placement and artifact wiring within the existing jobs;
- test organization and reuse of existing sample scenarios;
- CLI sub-options and output shapes beyond the epic's required fields;
- internal naming, file layout and task split.

**Open technical questions for the planner:**
- Which acceptance requirements already have complete executable coverage, and which need a narrow
  integration proof?
- Which current scenario files and commands supply the sample peers and rules comparisons?
- Do CI's sample validation calls use the registered sample def types and actually validate defs and rules?
- Which scenarios lack a first baseline, and which remaining children have settled provisional budgets?
- How will the final evidence identify the engine `main` commit tested by the game's own CI?

These questions remain open in this draft; they do not authorize new behavior.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
- loosening any budget or re-recording an existing baseline;
- any package or process-file change;
- anything that weakens a check;
- any departure from the design or approved epic;
- any growth of the rules layer without a consumer;
- any game-design or creative content.

Follow the current workflow for significant technical trade-offs: research, decide and record an
**Owner review** assumption unless a showstopper requires the owner's answer.

## Owner files this goal may change
- `.github/workflows/*.yml`: the epic's expected acceptance wiring, limited to the required samples, peers,
  machine comparisons and full-size checks.
- `benchmarks/baselines.jsonl`: only a missing scenario's first baseline for the owner's PC, if the inventory
  finds one. No existing baseline is re-recorded.

Existing working gates need no change merely to demonstrate acceptance. Process-file changes remain
subject to the owner's decision and the repository's protected-path rules.

## Dependencies and blocked work
**Prerequisites with summaries on `main`:**
- `m3-content-packs`: reader, packs, ordering, layered lookup and `pack-order`.
- `m3-defs-binding`: exact numbers, registered def types, binding, staged field errors and `content-read`.
- `m3-defs-database`: dense IDs, references, shared database, lookup and ID-table printing.
- `m3-inheritance-patching`: operations, inheritance, provenance and the sample data mod.
- `m3-fingerprint`: canonical writer, round trip, fingerprint parts and the four-build comparison.
- `m3-schema-session-checks`: schemas, session/replay refusals and sample runs as 2 and 4 peers in CI.
- `m3-world-content`: worlds from packs, settings and tunable defaults, state queries and shared-world proof.
- `m3-rules-compile`: compiler, evaluator, stage-(d) validation and `rules-load`.

`m3-pack-dependency-versions` also has a summary on `main`; preserve its delivered manifest and dependency
behavior without turning it into additional acceptance scope.

**Not yet built:**
- `m3-rules-world`: approved goal; world-bound rules, modifier proof and cross-OS rules trail.
- `m3-hot-reload`: reload command, visibility, refusals and reload-under-load proof.
- `m3-save-pack-changes`: remap, missing-content refusal and save proofs.

Recheck these states before implementation. This goal waits on every preceding child, including its
transitive M1 and M2 foundations. Historical limitations and follow-ups in summaries are planning context;
later work may already have resolved them.

## Risks and unknowns
- **Stale prerequisite evidence.** Earlier summaries describe earlier engine states. Verify the current
  integrated paths rather than copying old success claims or old limitations.
- **Validation that checks only packs.** Earlier summaries recorded `defsChecked:false`; world-content later
  supplied catalog registration. The acceptance proof must establish actual content validation.
- **Budget drift.** Some provisional epic values were settled or tightened in children. Use their recorded
  decisions without silently relaxing a limit or refreshing a baseline.
- **Missing machine results.** A comparison is incomplete when a required artifact or fingerprint is absent.
- **Incomplete dependencies.** Approved rules-world work is not delivered work; reload and save acceptance
  cannot be claimed before their children land.
- **Game CI tests a different engine commit.** Record the run against engine `main`, not only the game's
  pinned-version run.
- **Scope growth.** Fix or add only what an approved epic acceptance item requires.

## How the owner will check it
1. Run `pwsh scripts/check.ps1 -Full` in the engine: green.
2. Run the sample validation and multi-peer commands recorded in the summary: valid content loads and peers
   agree; the required fault cases retain their precise diagnostics.
3. Run the M3 benchmark commands recorded in the summary in Release on the owner's PC: exit 0, every
   full-size scenario within its governing budget and carrying its stored baseline.
4. Read the save proof: adding the mod remaps IDs without changing saved references; removing needed content
   refuses with exit 3 and the exact missing list.
5. Check CI on engine `main`: all three OS jobs, NativeAOT and the cross-machine comparison are green.
6. Open the recorded `tradegame-game` CI run against engine `main`: its full gate is green and the tested
   engine commit is identified.
7. Read the acceptance record and the children's summaries, including decisions made for owner review.