# M2 proven together at full size, with the trading game checked in CI

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-15, approved by the owner 2026-12-16
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** The full proof on every system
**Summary:** Proves saving, replaying and inspecting large worlds work together on your PC and every supported system. Checks mods through the whole process and checks the trading game automatically, so engine changes cannot quietly break it.
**You'll get:**
- Large-world checks run automatically on every supported system
- Proof that mods work through saving, replaying and inspection
- Recorded speed and memory results from your PC
- The trading game checked automatically against engine changes

## Why
The earlier M2 children prove individual capabilities; the milestone also promises that they work together at full size. This child implements the final acceptance work in the [M2 epic](../m2-commands-persistence/goal.md), Breakdown item 14, including its first and last *Done when* items and **Mods**. It reruns the other exit proofs rather than treating their earlier green runs as current evidence. It also closes [follow-up 18](../../docs/status/follow-ups.md): the trading game has no CI job, and its package versions come from the engine checkout.

## Done when
- [ ] **Every proof accounted for and rerun.** progress.md has a proof matrix mapping every *Done when*
      item and subclause in the M2 epic and the preceding M2 child goals to a test, command or artifact,
      its inputs, expected result and actual result. It includes the proof families below, with no missing,
      skipped or reduced-size acceptance case. Each executable proof passes on the owner's PC and in CI;
      platform-specific proofs run on their applicable platform, and the three-platform checks run on
      Windows x64, Linux x64 and macOS ARM64. Historical measurements and deliberate-failure demonstrations
      are linked and their checks rerun against the integrated build. progress.md records the tested commit,
      SDK, platform, sizes, seeds, thread counts and artifact paths. The matrix fails acceptance if a required
      proof has no result.

      | Child | Proofs this acceptance reruns |
      |-------|------------------------------|
      | `m2-binary-format` | Primitive and generated round trips, canonical bytes, bounds and allocation checks, 100,000-case slow fuzz runs, golden bytes across platforms, generator diagnostics and caching, NativeAOT generated serialization, `serialize-load`, and TestMod's generated struct. |
      | `m2-field-images` | PNG structure and CRCs, decoded pixels and orientation, mapping edges and culture-independent descriptions, pixel fingerprints and goldens, 2,048 × 2,048 rendering, grid registration and unchanged hashes, reused-buffer allocation, and TestMod images. |
      | `m2-run-reports` | Catalog and scenario refusals, selectors and assertions, complete reports and logs, repeat-run equality, every exit path, bounded hitch capture including 10,000 captured hitches, 32-world `sweep-load` for 100 ticks on one 8-worker pool with solo-trail equality, regular/native equality, and TestMod runs and sweeps. |
      | `m2-commands-events` | Command ordering, queue limits, actions and access checks, deterministic rejection and reporting, same-tick and outbound events, tunables, generated payloads and fuzzing, entity targets and structural changes, and full `command-load`: 1,000 commands per tick, 10% rejected, 10,000 events published and read. |
      | `m2-play-sessions` | Transport ordering, limits and isolation; next-tick and delayed turns; waiting for a turn; 100,000-case message fuzzing; runs inside sessions; scripted-command refusals; identical logs and bounded buffering for 1,000,000 commands; the four-slot order-sensitive scenario; and full-size session overhead and allocation. |
      | `m2-multi-peer-checks` | Every eligible shipped scenario as 2 and 4 peers at k = 2, checkpoint and assertion equality, injected table/component mismatches, module and tier refusals, message fuzzing, TestMod peers, and full `peers-load` against four solo worlds on one 8-worker pool. |
      | `m2-snapshots` | Boundary-copy measurements, content-reference and ID-table bytes, every store and non-store state item, tick-boundary refusals, cross-thread continuation, bounded chunks and fuzzing, compression and background progress, continued ticking during writing, and full `autosave-load` with all ten snapshots restored and checked. |
      | `m2-saves` | Save bytes and metadata, ID remapping, migration chains and refusals before mutation, inconsistent-store rejection, 100,000-case fuzz runs over both the file and uncompressed payload, background progress, full-size save round trip and staged load timing. |
      | `m2-replays` | Hash intervals, bounded replay bytes and fuzzing, recordings of every sample, checkpoint verification at 1 and 8 threads in both directions, changed-command mismatch, version/module refusals, snapshot-start replay, regular-to-NativeAOT replay, and the 1,000-tick replay budget. |
      | `m2-diff-bisect` | Exact and paged table/component/entity diffs, all three desync files, tick 537 and exact field discovery through the binary entry point, no divergence, checkpoint edges and refusals, full snapshot diff, and 10,000-tick bisect counts for D = 1, 99, 100, 101, 5,037 and 9,999. |
      | `m2-invariants-bundles` | Registration, order, intervals, read-only checks, overflow on sim and worker threads, unchanged trails with checks on/off, ten-invariant overhead, report and sweep exit codes, bounded failure bundles, exactly one reconstruction, and one-command reproduction of every failure kind. |
      | `m2-queries-watches` | Query grammar and refusals, complete stable paging, a default page and total from 1,000,000 rows, exact values across cultures, equal live/snapshot JSON, snapshot retention and inspection, decoded image pixels, watch attribution and removal, and query/watch budgets. |
      | `m2-control-api` | The epic's complete `econ serve` sequence: authenticated startup, step, run to tick 100, paged table/entity queries, grid PNG, attributed watch change, next-tick tunable and command application, snapshot and equal inspection JSON; token refusal, listener restrictions, bounded/fuzzed requests, and serve overhead. Its approved child goal supplies the final tests and counts. |
      | `m2-tier-a-stores` | Floating-point table/component layouts, unchanged existing integer-store bytes, exact IEEE bit preservation including special values, snapshot/save/migration round trips, store-based multi-peer refusal, repeated and 1/8-thread same-machine replay equality, exact inspection and images, zero allocation, million-row hashing cost, and its tier A test mod. |
      | `m2-decimal-math` | Every specified function's allocation and source restrictions, million-input fingerprints per function in Debug/Release and NativeAOT across platforms, 100,000-input accuracy tests within 1 ULP, special values and fixed NaNs, unfused arithmetic, analyzer coverage, both full-size benchmarks, and tier A mod replay. |
      | `m2-faulted-world` | Fault sources and diagnostics, refused mutations without further changes, allowed reads, restore clearing the fault, unchanged hash semantics, 1/8-thread recovery equality, zero-allocation recovery, healthy-world cost, and host/TestMod failure behavior. |

- [ ] **The milestone scenarios work together.** At full `core-load` size, every eligible shipped sample
      records and replays with every checkpoint and final trail equal at 1 and 8 worker threads in both
      directions. The regular build's recordings replay successfully in NativeAOT. Multi-peer discovery
      includes all eligible scenario files and fails if none are found; each passes as 2 and 4 peers on all
      three operating systems. The multi-slot and TestMod worlds, snapshotted and saved at tick 300, match
      uninterrupted ticks 301–600 after cross-thread-count restoration, including a case with commands
      already received for tick 301 or later. The non-store state checklist from the snapshot/save children
      passes. Desync, failure-bundle and control-API sequences in the matrix pass end to end.

- [ ] **TestMod reaches every M2 path through the public API.** In-process tests use the normal CLI entry
      point with TestMod added to the catalog and show its accepted and rejected commands recorded and
      replayed identically, with rejection events in the reports; another module reads its event in the
      same tick; its tunable is set over the control API and replayed; its invariant failure produces a
      bundle replaying at the same tick; its version 1 store migrates to version 2; and a missing TestMod
      refuses a save naming its module and version. Its stores appear by `pack:name` in diffs, live and
      snapshot queries, watches and decoded field images, and its passing scenarios pass as 2 and 4 peers.
      The tier A test mod separately passes its storage/math proofs and is refused for multi-peer play.
      `git grep -in testmod -- src/` returns no matches; the result is recorded in summary.md.

- [ ] **Help describes the actual binary.** A test compares `econ help --json` with every verb and
      subcommand the binary dispatches, including verbs added outside M2 before this goal starts. No verb,
      option, applicable exit code or advertised format version is missing or stale. Tests exercise every
      code each M2 verb can return: 0 success, 1 assertion/check failure, 2 usage error and 3 engine error
      where applicable. Tests also check bounded JSON listings, totals and paging, complete run artifacts,
      system times attributed to modules, hitch details and one-command failure reproduction. A deliberately
      missing help entry makes the comparison fail; progress.md records that failure and the restored pass.

- [ ] **Full-size measurements and baselines.** Release runs on the owner's PC pass every budget in
      *Performance*, including exact allocation checks. `econ bench` exits 0 for the engine scenarios
      covering the M1 and M2 suites, with every required scenario present and a stored baseline for that PC
      in `benchmarks/baselines.jsonl`. summary.md lists each scenario's shipped name, size, measurements,
      budget and baseline line; progress.md retains the full JSON reports and whether the PC was busy.
      Existing baselines are not silently replaced. The nightly benchmark job includes every M2 benchmark,
      including the added tier A and decimal-math proofs.

- [ ] **CI runs the full acceptance cases.** CI on the goal branch is green for the three OS gates,
      NativeAOT, cross-machine hash comparison, multi-peer checks and full-size M2 acceptance. Full-size
      acceptance explicitly uses 100,000-entity `core-load` and the million-row autosave/query stores rather
      than inheriting `ECONOMICON_CI_ENTITIES=10000`. It preserves required tick, seed, peer, thread and fuzz
      counts. CI uploads the proof results and measurement reports, fails on missing cases or artifacts,
      and checks deterministic equality, allocation and algorithmic counts. PC timing budgets are judged
      on the owner's PC; CI records runner timings without substituting them for PC measurements.

- [ ] **The trading game has a working CI job.** An engine CI job checks out `tradegame-game` beside the
      engine and runs its existing `pwsh scripts/check.ps1 -Full` against the exact engine commit under
      test, on pushes and pull requests. Logs identify both repository commits and show that the game
      resolves its engine references and shared package versions from that checkout. The game gate passes
      locally against this worktree and in CI, with no tracked game file changed. A controlled failing
      game-gate run makes the CI job red; progress.md links it and the subsequent green run. This supplies
      the compatibility check missing in follow-up 18.

- [ ] **Closure is reviewable.** All of M1 and every preceding M2 child listed above are on `main` before
      acceptance finishes; progress.md lists their merge commits. `pwsh scripts/check.ps1 -Full` passes here
      and in the trading game against the tested engine revision. summary.md links the proof matrix, CI
      runs, benchmark reports and baselines, states gate time before/after, and lists remaining follow-ups
      without treating an unmet acceptance criterion as complete. The owner checks green CI on `main`
      after this child merges; that closes the epic's fourteen-child merge criterion.

## Scope
**In:**
- Connecting existing child proofs into one full-size acceptance run, retaining their negative cases.
- Small integration fixes with regression coverage where the combined proofs expose defects.
- Full-size CI wiring, artifact collection, benchmark coverage and missing first baselines.
- TestMod integration, help/dispatch agreement and the engine-side trading-game CI job.

**Out:**
- New game rules, content, sample-game design or trading-game features.
- Packs, a mod loader, new multiplayer transports, UI automation or rendering acceptance.
- Replacing the persistence, session or tooling architecture.
- Independent audit cleanups unrelated to a failing acceptance proof.
- Editing trading-game files, re-recording existing baselines, weakening checks or loosening budgets.
- Changes to process files without the owner's decision.

## Decisions already made
- **Start last.** The epic's *Parallel lanes* starts this child once every preceding dependency is on
  `main`. The added tier A, decimal-math and faulted-world contracts are included in the integrated proof.
  Missing dependency work is blocked as “waits on `<child>` reaching main”, not sent to the owner as a question.
- **Full size is an acceptance input.** Breakdown item 14 requires full-size proofs on the PC and in CI.
  Routine smaller CI cases may remain, but do not count as the full-size acceptance result.
- **Tier boundaries remain intact.** Tier L trails compare across machines and builds. Tier A world
  replay is checked on its recording machine; decimal-math function fingerprints compare across platforms.
  Tier A scenarios prove multi-peer refusal rather than successful lockstep play.
- **Existing contracts win.** Use the child goals' approved formats, IDs, intervals, budgets and public
  APIs, including later approved decisions recorded with those goals. No budget is loosened here.
- **Baselines are evidence, not a substitute for budgets.** Preserve existing baseline entries and the
  shipped benchmark comparison behavior; add missing first entries only.
- **No new package.** Existing test, serialization, image and CI tools are sufficient.
- **No owner-operated proof is required.** Agents run the existing gates and benchmarks on his PC.
  Owner review uses saved results and CI links.

## Approach
1. Build the proof matrix from the merged goals and summaries, resolve shipped names, and measure the
   largest cases first. This finds missing coverage and budget failures before CI wiring is finished.
2. Reuse child tests and normal entry points, adding integration coverage only where separate child
   tests do not prove the combined path. Keep costly cases in the slow tier.
3. Run the same explicit full-size inputs locally and in CI, collect evidence, then run both repository
   gates. Use the engine's workflow for the game job so the game repository needs no edits.

## Performance
Measured on the owner's PC in Release through `econ bench`, using the full shapes in the epic and child
goals. This goal adds no production tick path. The measurement acceptance item proves these inherited
budgets; later approved tighter child budgets also apply.

| Scenario | Full-size budget |
|----------|------------------|
| `core-load`, 100,000 entities, 8 workers | Median ≤ 4 ms, p99 ≤ 6.9 ms, maximum ≤ 13.9 ms |
| Serialization, 1,000 records with 32-byte payloads | Median ≤ 100 µs; 0 bytes per record |
| Field image, 2,048 × 2,048 | ≤ 1 s; shipped reused-buffer allocation rule |
| Run/report/hitch capture; serve without a client | Within the M1 regression budget of the corresponding `core-load` measurement |
| Sweep, 32 worlds × 100 ticks, 8-worker shared pool | ≤ 1.1 × summed solo time; equal solo trails |
| Commands, 1,000/tick, 10% rejected, 10,000 events | Adds ≤ 1 ms to median tick |
| One-player loopback session | Adds ≤ 50 µs to median tick |
| Four peers × 100 ticks, k = 2, 8-worker shared pool | ≤ 1.1 × four solo worlds |
| Autosave, 1,000 ticks, save every 100, additional 1,000,000 × 4 × 8-byte store | Every tick ≤ 13.9 ms; non-save median ≤ 4 ms and p99 ≤ 6.9 ms; no generation 2 collection; background allocation reported and not growing with world size |
| Load one full autosave save | ≤ 2 s, stages reported |
| Replay 1,000 `core-load` ticks | ≤ 1.1 × recorded-run time |
| Bisect 10,000 ticks, checkpoints every 100 | Each run reconstructed at most once, no later than D + 100; no other reconstruction |
| Diff two full autosave snapshots | ≤ 10 s |
| Ten invariants checked every tick | Adds ≤ 10% to median tick |
| Default-page live/snapshot query on the specified million-row stores | ≤ 100 ms |
| One watch | Adds ≤ 5% to median tick; off path retains one flag check per system |
| Control step round trip, tick excluded | ≤ 5 ms |
| Tier A million-row `double` column hashing | Within the child's `hash-load` per-byte tolerance |
| Decimal math, 110,000 `double` calls / 70,000 `float` calls | Median ≤ 6.9 ms / ≤ 4.4 ms; 0 bytes |

Every steady-state simulation path allocates exactly 0 bytes on the sim thread and tick workers after
warm-up, including autosave ticks and command/replay recording. Preserve the child-specific allocation
checks for serialization, images, storage and math. Record GC counts and total pause during autosave.

A pass on a busy PC stands; a miss is measured again when the PC is quieter before it counts. Agents do
not loosen a provisional budget. Record full-gate duration before and after; this goal sets no new
developer-loop timing limit.

## Moddability
This goal adds no new mod registration or content format. TestMod reaches commands, events, tunables,
invariants, stores, migrations, scenarios and tooling through the same public APIs as engine modules.
Store and command IDs remain `pack:name`; tests hand the mod into the catalog in-process. The separate
tier A test mod proves floating-point storage and math without weakening tier L rules. The TestMod
acceptance item proves these paths; adding, replacing or removing another module's registrations is
outside this goal.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Proof-matrix format, evidence layout, test grouping and full-size CI job partitioning.
- Exact test and command selection using the merged children's shipped names.
- Workflow checkout layout, artifact names, timeouts and game-revision pinning.
- Full-size configuration in CI without changing the existing workflow scripts.
- Synthetic test values, controlled failure injections and integration-test structure.
- Narrow fixes that restore an already approved contract without a significant design trade-off.

**Owner decides (park in questions.md):**
- Loosening a budget, reducing required coverage or re-recording an existing baseline.
- A new package, a process-file change or a departure from the approved design.
- A significant architecture, portability, determinism, security or moddability trade-off.
- Repository-access authorization if the game checkout needs access CI does not already have.

## Risks and unknowns
- **Unfinished children:** saves, tier A stores, decimal math, diff/bisect and control API must supply their
  final contracts before execution begins. Read their merged goals and summaries before choosing commands.
- **CI cost:** full-size runs exceed today's reduced equality size. Partition jobs and retain complete
  inputs; a timeout is a failed proof, not permission to shrink it.
- **Expected refusals:** failing TestMod scenarios and tier A worlds need their declared expected outcomes,
  rather than being treated as passing multi-peer samples.
- **Busy-machine measurements:** preserve raw results and repeat misses in a quieter window.
- **Game checkout and shared packages:** verify the actual engine revision and package source early, so a
  green game job cannot accidentally test another checkout.

## How the owner will check it
1. Read `work/m2-tooling-acceptance/summary.md`: every proof has a result, every benchmark has numbers and
   a baseline, and both repository gates passed against the named engine commit.
2. Open its linked CI run: the three operating systems, NativeAOT, hash comparison, multi-peer,
   full-size acceptance and trading-game job are green.
3. Optionally run `dotnet run --project src/Economicon.Cli -- help --json` and compare a verb with the
   documented output.
4. After merge, check the same jobs are green on `main`.

The full gates and benchmarks are agent-run evidence; the owner does not need to rerun them to review
this goal in a few minutes.

