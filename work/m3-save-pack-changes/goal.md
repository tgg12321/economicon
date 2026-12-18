# Saves that survive mod changes: save metadata, content-reference and command-log remapping, precise refusals, the sample save demo and the remap bench

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-17, drafted from the approved epic's Breakdown (child 11); approved by the owner 2026-12-17
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Saves that survive mod changes
**Summary:** Your saves load after you add a mod, keeping every reference tied to the same named content. If removing a mod leaves needed content missing, loading stops and tells you exactly what is missing and how often it is used.
**You'll get:**
- Saves that keep working after you add a mod
- A complete list of missing content when a needed mod is removed
- A report showing the mods used when saved and when loaded
- A save that still loads when a removed mod supplied nothing it uses

## Why
The approved epic requires saves to outlive changes to the pack list. Dense content IDs can change when
packs change, so restoring their saved integers directly can silently point state and commands at different
defs. The saved ID table supplies the stable `pack:name` identity needed to remap them.

M2 already supplies snapshots, `ContentRef`, the ID table, command persistence, save metadata slots, the
load path and state diff. The M3 prerequisites supply loaded packs, dense IDs, worlds built from content,
the fingerprint and the sample data mod. This child fills the save metadata and connects those pieces to
remapping or a precise refusal. It does not require a saved fingerprint to match the current one.

## Done when
The direct prerequisites named in the epic are on `main`: `m3-world-content`, `m3-fingerprint` and
`m3-inheritance-patching`. The required M2 children and all of M1, including `m1-acceptance`, are also
available. Planning checks their current public surfaces before assigning implementation tasks.

- [ ] **Save metadata filled.** Saves record the loaded pack list and content fingerprint in M2's existing
      slots, alongside its module versions and ID table. Tests read the metadata back and show it describes
      the world saved. A changed fingerprint alone does not refuse a save.
- [ ] **State references remapped.** Loading with a changed pack list remaps content references in table
      stores and entity components through the save's ID table: saved dense ID to `pack:name`, then to the
      current dense ID. Every loaded state reference names the same content as before.
- [ ] **Command log remapped.** Content references in the command log since the snapshot are remapped
      through the saved ID table before those commands replay. Tests exercise commands whose referenced
      content receives a different dense ID.
- [ ] **Save after a mod is added.** A world running the sample base pack is saved and loads after the
      sample data mod is added. The fixture ensures at least one saved content reference gets a different
      dense ID, and the test asserts that it does. Every reference in loaded state keeps its original
      `pack:name`; M2's diff by `pack:name` between the saved snapshot and the loaded world shows no
      difference. The command log since the snapshot replays with remapped IDs, and the world then ticks
      with the mod's content in use.
- [ ] **Save after a needed mod is removed.** A save whose state refers to the sample data mod's content
      is refused when that mod is removed. Through M2's save-load path, `econ run` loads nothing and exits
      3. Its JSON lists every missing pack and every missing `pack:name`, with the number of state
      references to each missing content ID, exactly those and no more. The public load call returns the
      same missing list, so a game can decide what to do.
- [ ] **Removing an unused pack still permits loading.** A save that refers to nothing from a removed
      pack loads. The recorded pack list and changed fingerprint do not by themselves make that pack
      mandatory.
- [ ] **Visible load result.** A loaded save's report lists the packs it was saved with and the packs
      now loaded. Refusal output exposes the missing list above. JSON listings are bounded, with a total
      and paging as required by the epic; paging does not lose the complete refusal result.
- [ ] **The remap budget.** `econ bench` measures the scenario in *Performance* on the owner's PC in
      Release and exits 0 within budget, with a first stored baseline for that PC. The summary records the
      measurements and the full gate's time before and after.
- [ ] **A mod can use it.** The two save proofs load the sample data mod as a pack through the public
      loading path. No engine file, test helper or base-pack file names the mod; the summary includes
      `git grep` evidence.
- [ ] **Save demo and gates.** The summary gives reproducible steps and results for loading with the
      sample data mod added and refusing with exit 3 after needed content is removed. Here,
      `pwsh scripts/check.ps1 -Full` and the goal branch's Windows x64, Linux x64, macOS ARM64, NativeAOT
      and cross-machine comparison jobs are green. The `tradegame-game` compatibility proof is that
      game's own CI run against engine `main`, with the engine commit and run recorded and no game-repo
      change required by this goal.

## Scope
**In:**
- Filling the existing save pack-list and fingerprint slots.
- Remapping content references in stores and entity components through the saved ID table.
- Remapping the command log since the snapshot.
- Precise missing-content refusal through the public load call and `econ run`, with exit 3.
- Loading when a removed pack supplied no content the save refers to.
- Saved-versus-current pack lists in the load report and bounded JSON refusal visibility.
- The sample save demo, its changed-dense-ID assertion and M2 diff proof.
- The remap benchmark and its first baseline.

**Out:**
- Loading anyway and dropping orphaned content. The engine returns the missing list; an override waits
  for a game that asks for it.
- Save-format migrations across format versions, owned by M2.
- Replacing M2's save, snapshot, command-log or diff mechanisms.
- Requiring saves to match the current content fingerprint.
- Session-start and replay fingerprint checks (`m3-schema-session-checks`).
- Hot reload and replay across a reload.
- New rules, game mechanics, real game content or balance.
- Mod code loading, mod assembly hashes, browsing, downloading, signing or Workshop.
- Changes to `tradegame-game` or engine-side access to its private repository.

## Decisions already made
- **M2 owns the formats and load path.** It defines `ContentRef` and the ID table, snapshots carrying the
  table, command payload content fields identifiable through that reference type, save metadata slots,
  the save-load path and exit codes. M3 fills dense IDs, the fingerprint and pack list, then implements
  this child's remap and refusal.
- **Content identity survives dense-ID changes.** State uses dense integer IDs through `ContentRef`;
  the ID table maps them back to `pack:name`.
- **Saves record the fingerprint but do not require it to match.** The epic explicitly resolves the
  design's conflicting wording in favour of saves surviving pack changes.
- **A missing needed mod refuses the load.** The engine loads nothing, returns the exact missing list
  through the public API and reports exit 3 through `econ run`.
- **An unused removed pack does not prevent loading.**
- **Defs are immutable shared inputs.** Their values are not snapshot state; this child remaps state
  references and uses the currently loaded content.
- **Sample content is synthetic**, with no game meaning.
- **No new package line is named by the epic.**
- **The game owns its CI.** The owner's 2026-12-17 answer in
  `work/m2-tooling-acceptance/questions.md` Q2 places pinned-engine and nightly engine-main checks in
  `tradegame-game`. Its own run against engine main supplies the epic's game-gate proof.

## Approach
0. **Dependency check.** Confirm the prerequisite summaries against `main` and inspect the existing save,
   command-log and diff interfaces. A task needing new prerequisite work is blocked “waits on
   `<child>` reaching main”; independent tasks go first. Merge `origin/main` before using work that lands.
1. **Metadata and load boundary.** Fill the pack-list and fingerprint slots through the existing save
   path; establish how missing-content checks reach the public result before anything restores.
2. **State remap and early measurement.** Remap stores and components through the saved ID table.
   Measure the full-size remap early against the approved allowance.
3. **Command-log remap.** Locate typed content fields through the existing command persistence path and
   prove replay after dense IDs change.
4. **Missing-content result.** Collect the exact missing packs, names and state-reference counts;
   connect refusal to the public load call and `econ run`.
5. **Reports and save proofs.** Expose both pack lists and bounded refusal JSON; prove the added-mod,
   needed-mod-removed and unused-pack-removed cases, including M2 diff.
6. **Benchmark and demo.** Store the new scenario's first baseline, document reproducible demo commands,
   and complete the full gate, CI and game-owned compatibility evidence.

About 6 to 8 tasks; the planner resolves the technical questions below without expanding the approved scope.

**Rejected by the epic's requirements:**
- **Restoring dense IDs unchanged.** An added pack can give the same integer to different content.
- **Refusing every fingerprint difference.** Saves must load across pack changes.
- **Refusing every absent saved pack.** Removing a pack unused by the save must still permit loading.
- **Dropping missing references and continuing.** The engine returns the list and refuses; a game's
  override is outside this goal.

## Performance
| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| Loading a `core-load`-size save with a changed pack list, 100,000 content references remapped | Remap ≤ 20 ms on top of M2's load time, in the background; no running world's tick over budget | The approved epic, provisional |

Measure on the owner's PC in Release through `econ bench`. Background loading may allocate; tick paths
retain the epic's zero-allocation requirement after warm-up. Keep running worlds within their existing
budgets; `core-load` retains median ≤ 4 ms, 99th percentile ≤ 6.9 ms and maximum ≤ 13.9 ms per tick.

Measure early. A met budget stands and may be tightened, never loosened. Re-measure a miss once the shared
PC is quieter before it counts, then park a remaining miss with the numbers. Commit only the new scenario's
first baseline; do not re-record an existing baseline. No new developer-loop time limit is introduced.

## Moddability
The sample data mod proves both save outcomes through normal pack loading: adding it preserves saved
content identities while allowing the world to use its content, and removing needed content produces the
same exact missing list for a game as for the CLI. An absent pack unused by the save does not prevent
loading. No mod-specific branch belongs in engine code, test helpers or the base pack.

## Visibility
A loaded save's report shows its saved pack list and the current loaded pack list. A refusal shows all
missing packs and missing `pack:name` IDs with their state-reference counts, exactly those and no more;
`econ run` exits 3, and the public load call supplies the same list.

JSON listings have a total and paging with bounded output. The summary records the concrete demo commands,
the changed-dense-ID assertion, the empty diff by name, benchmark results and gate evidence.

## Agents decide / owner decides
**Agents decide (research and record the choice in progress.md):**
- The remap algorithm and where it fits into M2's existing background load and restore stages.
- How typed references are located in store bytes, component bytes and command payloads using existing
  public mechanisms, including module-registered data.
- The shape and ordering of the public missing list and JSON pages, while preserving the exact contents
  and counts the epic requires.
- How M2's existing diff compares content by `pack:name` when dense IDs differ.
- The benchmark name, measurement method for added remap cost, fixtures and internal file layout.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
- Loosening a budget or re-recording an existing baseline.
- Adding a package, changing a process file or weakening a check.
- Departing from the design or approved epic.
- Any game-design or creative choice, or a request to load while dropping missing content.

The epic specifies no additional product choice for this child. Unspecified technical behaviour remains
open for the planner; it is not approved by this draft.

## Owner files this goal may change
Expected changes remain as narrow as the implementation needs, with a one-line reason in progress.md.

- `src/**/PublicAPI.*.txt`: declare the remap and public missing-content result where needed.
- `benchmarks/baselines.jsonl`: the remap scenario's first baseline for the owner's PC only.
- `.verified.*` golden files: save metadata, load reports and refusal output where the existing tests use
  goldens.

This list does not authorize process-file changes or weaker checks. No game-repo change is included.

## Dependencies and blocked work
- **On `main`:**
  - `m3-world-content`: worlds built from packs; content references in table stores and components;
    immutable shared defs; state-query access.
  - `m3-fingerprint`: the public fingerprint and its pack, module and content-hash parts.
  - `m3-inheritance-patching`: sample base pack and data mod, with deterministic resolved content.
  - `m2-snapshots`: snapshots, `ContentRef`, saved ID tables and restore checks.
  - `m2-commands-events`: commands and typed payloads; use the existing command persistence supplied by M2.
  - `m2-saves`: metadata slots, background reading, checked restoration and the save-load path.
  - `m2-diff-bisect`: public snapshot diff and CLI comparison by named stores.
  - All of M1, including `m1-acceptance`'s full-size `core-load` and budget.
- **Not a prerequisite:** `m3-rules-world` is approved but not yet built. This child introduces no rules
  behaviour and does not wait for it.
- **Waiting on this goal:** `m3-acceptance`, for the changed-pack save proof and full-size remap scenario.

The prerequisite summaries establish the available pieces; the planner verifies the current interfaces
and identifies any missing integration required by this child's acceptance items.

## Risks and unknowns
- **Reference discovery.** The planner must establish how the existing persistence and generated payload
  code exposes every content field reached by these save proofs. Do not infer references from arbitrary
  integers or introduce reflection-based serialization.
- **Refusal completeness.** Determine how missing-pack reporting distinguishes an absent unused pack
  from content actually needed by saved state, while returning precisely the epic's required list.
- **Command-only missing content.** The epic requires log remapping but specifies refusal counts as state
  references. How missing IDs reached only by commands are represented is an open technical question for
  the planner, not a new policy chosen here.
- **Diff by content name.** The existing diff matches stores by name. Confirm how content-valued fields
  compare across different dense IDs so the required empty diff proves identity preservation.
- **Restore ordering.** Metadata checking, remapping and refusal must meet “loads nothing” on failure.
  The planner must locate the existing validation boundary before choosing the integration.
- **Measurement separation.** The benchmark must distinguish remap cost from M2's load time and observe
  concurrently running worlds without changing their budgets.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. Follow the summary's save demo: save with the sample base pack, add the data mod, load successfully,
   see at least one dense ID change, an empty diff by `pack:name`, remapped commands and continued ticks.
3. Save state that uses the data mod, remove it and load through `econ run --json`: exit 3, nothing loaded,
   and the exact missing list with counts. Removing an unused pack permits loading.
4. Inspect the loaded save's report: both the saved and current pack lists are present.
5. Run the summary's Release `econ bench` command: exit 0, 100,000 references remapped within the added
   20 ms allowance, a stored baseline and running worlds within budget.
6. Check the engine CI jobs and `tradegame-game`'s own CI run against engine `main`; the summary records
   the tested engine commit and results.