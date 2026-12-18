# Data rules that change a running world

## For the owner
**What changed for you:**
- Mod rules now change what happens in a running world
- A broken calculation names the mod, file and line and keeps going
- The same results on Windows, Linux and Mac, with no memory used per tick

**Before you merge:**

## Details

### What was built

Rules written in content data now read and change a running world. A module declares, through the same
registration path it already uses for def types, which values a rule may read, write, add to and multiply;
a value a module did not register is refused when the pack loads, naming pack, file and line. Those
registered values are bound to the world's stores, so a system evaluates a compiled rule straight over a
contiguous run of a store's column with no allocation inside the tick. Modifiers combine as
`(base + sum of adds) x product of multipliers`, each list taken in load order (every add first, then every
multiply; within a kind by pack load order, then file, then line), documented for modders in
`docs/formats/modifiers.md`. Conditions gate both modifiers and effects; set and add effects go through the
evaluating system and are held to its declared writes by the world's existing store check, so nothing can be
written outside a tick. An overflow or a division by zero abandons that one evaluation, reports itself with
tick, system, pack, file, line and column, and leaves the world ticking. The sample data mod, loaded after
the base pack through the same public pack path, patches a base def's formula, adds a modifier and adds a
gated def that a base system evaluates, and the resulting world holds different state and a different hash
trail. TestMod registers one readable and one writable value through the public API alone.

See it working:

- `dotnet run --project src/Economicon.Cli -- run samples/SampleDataMod/scenarios/pack-and-mod.json --json`
  against `... -- run scenarios/pack-load.json --json`: different hash trails, the mod's changes in the state.
- `dotnet run --project src/Economicon.Cli -- hash-trail engine --out <file>`: the `engine:pack-rules` section
  holds two lines, `base-pack` and `base-pack-and-mods`, which differ.
- `dotnet run -c Release --project src/Economicon.Cli -- bench modifier-load --json`: 100,000 values with 8
  modifiers each per tick, median 2.47 ms against a 3 ms budget, 0 bytes allocated, 0 hitches, 99th percentile
  2.75 ms, maximum 3.12 ms. First baseline committed for this PC.
- A rule that divides by zero: the run's `report.json` holds
  `ruleFailures: {total, limit, dropped, rows, failed[...]}`, each entry naming the pack, file, line and column.

### Adversary verdict

**Round 1** (commit e619e8fb): FIX FIRST, two findings, both real, both became tasks (T9, T10) and both are
fixed. **Round 2** (commit e92f7ef0): **SHIP**, no findings; each fix is guarded by a test that fails when the
fix is reverted (the golden test goes red in a fresh tree when the newline join is reverted; the CLI's
bounded-total tests go red when the total is reverted to counting occurrences). No disagreements with either
round: every finding was accepted.

### Assumptions made (reverse any of them)

- **A1:** How CI proves the mod's rules give the same result on three systems - chose adding a section to the
  engine hash trail CI already compares, with two lines (base pack alone, base pack plus the mod), over a new
  CI job or the content fingerprint trail.
- **A2:** Which report carries run-time rule failures - chose the run report a run already writes, bounded with
  a total and paging, over a new `econ rules failures` verb or the log alone.
- **A3:** A modifier condition that overflows or divides by zero - chose abandoning that row and reporting the
  failure against the condition's own line, over silently treating the condition as false.

### Decision records

- **T1, how a module declares its rule values:** a registry type handed to the module pass, as def types
  already work, over an attribute or a returned list; per-value read/write/add/multiply permissions are this
  engine's addition because rule expressions are untrusted pack data.
- **T2, how a registered value reaches a store's column:** a contiguous run of one column, with a set of rows
  that is not one run **refused** (naming value, store, first row, count and row count) rather than compacted;
  the binding API cannot express a scattered set.
- **T3, the fixed modifier order:** load order - every add, then every multiply; within a kind by pack load
  order, then file, then line. Documented in `docs/formats/modifiers.md`; never depends on the def or field a
  modifier was written on.
- **T5, modifiers against effects on one value:** combining stays a pure function that writes nothing, so a
  system that wants the combined number applies its effects first and reads afterwards - no new ordering, no
  new state.
- **T5, order of several effects:** the same load order as modifiers, by generalizing `DefRules.InLoadOrder`
  over the rule kind, so a modder learns one ordering rule rather than two; a pack that wants its set to beat
  another's add loads after it.
- **T5, holding an effect to declared writes:** the world's existing store check, which already names system
  and store and covers "no system is running" for free, over a second check inside the rule layer.
- **T6, what a rule failure does to the run:** the run still passes - the world kept ticking, so it did what
  the scenario asked; the failure is in the bounded report.
- **T7, threading loaded rules through every file-based verb** over compiling rules only in the scenario verb,
  so `replay`, `bisect` and `inspect` can load a module that binds a value.
- **T8, finding the sample packs beside the binary** over naming the mod's folder, which is what keeps the
  engine from naming the data mod.
- **T9, a literal `"\n"` in the test** over normalising line ends inside `Golden.Verify`: a helper that
  rewrote line ends would stop a golden from freezing them.
- **T10, `dropped` counts occurrences and `total` is what the world holds** (not a combined ever-seen number),
  matching the repo's own `invariants.total` convention and published counters of this kind.

### Notes for review, with reasons

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`, `src/Economicon.Content/PublicAPI.Unshipped.txt`,
  `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: the registration call, the catalogue helper,
  `CompiledRules.None(RuleValueCatalogue)` and the rules a rebuilt world is given - the goal's own declared
  public API (T1, T7).
- `SampleDataMod.CanonicalForm`, `SampleDataMod.Validate` and `SampleDataMod.ValidateJson` goldens: the mod
  carries one more def and a longer file, so the def list, fingerprint and engine-def line numbers move. The
  canonical-form diff was read line by line before it was accepted (T7).
- `tests/Economicon.Cli.Tests/InspectIdsJson.verified.txt`: the sample module adds the `sample:things` store,
  so the ids table has one more entry (T7).
- `RunRuleFailuresJson` and `RunPeersJson` goldens: recorded when the failure report was added (T6), and not
  re-recorded by either fix - the committed bytes are identical across both adversary rounds.
- `benchmarks/baselines.jsonl`: the first baseline for `modifier-load` on this PC, the median of five record
  runs; writing it re-sorted the file, and no existing baseline was overwritten (T3).
- `tests/Economicon.Cli.Tests/CommittedScenarioTests.cs`: one more shipped scenario, `pack-and-mod.json`,
  which the goal publishes (T8).
- Test premises changed because the subject changed, not to get green (T7): `ModuleRuleValuesTests` uses a
  different module for "registers nothing" now that the sample module registers two values,
  `ContentValidateRulesTests` seeds an unregistered name, the sample-mod scenario tests count the two packs'
  defs apart, and `SampleDataModDefPrintTests` moved its line numbers.

### Parked questions and follow-ups

No question is parked: everything open was decided and recorded as an assumption above.

Follow-ups (not tasks, none of them reached by this goal's own use):

- `econ content rules` cannot read a pack whose def types live in a test or game module; a `--modules` switch
  naming an assembly's catalogue would let an agent look at any mod's rules from the CLI.
- Adding rules to the shipped base pack's `things.json` turns about 28 golden and fingerprint tests red at
  once, so a future base-pack rule belongs in a new file or wants those goldens accepted in one pass.
- No scenario setting reaches `WorldBuilder.RuleFailureCapacity`, so a world that fills its 64 failure slots
  can only be re-measured by a code change.
- `RuleValueRegistry` defers name-validity and "a bool accepts no modifier" refusals to `Close()`, so a module
  author's mistake is reported without naming the module that made it.
- A third modifier kind would have to be threaded through `ValueModifiers.Fold`, `ByValue`'s two-pass `Take`,
  the registry's accepts-flags and `docs/formats/modifiers.md` together, and `ValueEffects` mirrors
  `ValueModifiers`, so an ordering change has to be made twice.
- The other goldens handed `run.Output` rely on the CLI writing `\n` rather than the machine's line end, and
  nothing asserts that directly.
- `PackRulesTrail` finds the sample packs by enumerating directories beside the binary, so a stale sample
  folder in `bin` would quietly change that trail section.
- `PackRulesTrail` builds a job scheduler per load; several such sections could share one.
- `Help_AdvertisesOneFormatForEveryWriterTheEngineHas` crosses the 3-second fast-test limit on a cold or
  loaded machine (5.4s and 5.3s seen, in this goal's review and in an earlier goal). Pre-existing and
  untouched here, but it turns the fast check red for whoever works in a cold worktree.

### Checks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch: **`GREEN in 740.2s`** (build 14.6s, tests (all)
721.8s, guard scan 3.8s).

The `../tradegame-game` gate against this worktree: `GREEN in 10.5s`, that repo unchanged before and after.

CI on the branch head (run 50285606763, commit e92f7ef0): **all nine jobs green** - `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `full-size-acceptance`, `compare-trails`,
`multi-peer (windows-latest)`, `multi-peer (ubuntu-latest)` and `multi-peer (macos-latest)`, which earlier runs
of this branch had kept queue-cancelling and which ran in full this time. The only commits after e92f7ef0 are
this file and the review notes beside it.

Two earlier attempts at the local full gate went red for reasons outside the work, both recorded in
progress.md: the first because a commit landed while the base-build-cache test was comparing two builds of
HEAD, the second on a Windows key-injection test that landed none of its keys and then passed with its whole
project (175 of 175) and in CI on the same code.
