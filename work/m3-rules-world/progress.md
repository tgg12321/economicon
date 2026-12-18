# Progress

## 2026-12-17 - Planned 8 tasks

Planned from `work/m3-rules-world/goal.md` (approved 2026-12-17). The nine *Done when* items are the plan's
outcomes, copied verbatim. goal.md's *Approach* suggested about seven tasks; the split came out at eight
because *Conditions and effects* is one outcome over two distinct mechanisms (gating a modifier's value, and
writing through a system's declared writes) with different risks, and each is a session's work on its own.
Task 7 instead pairs the two mod proofs (the sample data mod and TestMod) that the Approach lists together,
and the gates are `finish-goal`'s, not a task.

**State of the prerequisites.** Both direct prerequisites are on `main`: `67ba0f03 docs: finish
m3-rules-compile` and `7f9118a7 docs: finish m3-world-content` are in `origin/main`, and
`src/Economicon.Content/Rules/` is present in this worktree. Approach step 0 (the blocking rule) is therefore
satisfied and no task starts blocked.

**The gap the goal closes.** Nothing binds rules to a world today. `grep -rl "RuleValue\|IRuleValues\|
CompiledRule" src/Economicon.Sim/` returns no file, and all ten callers of `ContentLoad.Of` hand it
`new RuleValueCatalogue([])` (`ContentCommand.cs:67`, `ContentFingerprintLoad.cs:85`, `ContentReadLoad.cs:102`,
`ContentTrail.cs:51`, `CoreLoadWorldsContent.cs:57`, `DefsLookupLoad.cs:143`, `InputFrameBindings.cs:62`,
`PatchedContentLoad.cs:170`, `ScenarioContent.cs:55`, `WholeContentLoad.cs:108`) - `m3-world-content`'s
assumption A6 ("a run registers no rule values"). A world also receives only `DefDatabase`
(`WorldBuilder.cs:42,80`, `World.cs:120`), never the load's `CompiledRules`. T1 and T2 close both halves.

**Where the risks sit.** *Risks and unknowns* in goal.md maps onto the tasks that must answer it, each as that
task's first acceptance criterion (the decision record):

- Filtered values against the batch layout -> T2. `CompiledRule.Evaluate` takes `firstRow`/`count` and
  `IRuleValues.Column` returns one contiguous span (`RowsPerBatch = 256`), which `TableStore.Read<T>(column)`
  satisfies for a whole column but not for a scattered set of rows; `m3-rules-compile` left this as its
  follow-ups 6 and 26, explicitly for this goal. T2's criterion allows either compaction into the batch's
  columns or a clear refusal, whichever the research supports, and demands a test for that boundary - a
  mechanism whose inputs cannot all be listed gets a boundary, not completeness.
- Rounding and modifier order -> T3, which also measures `modifier-load` early, as the Approach asks.
- Write boundaries -> T5: effects must go through `SystemStoreAccess`/`DeclaredAccess` (the scheduler's
  existing contract), never a second mutation path.
- Failure context -> T6: `DefRule`/`DefModifier`/`DefEffect` already carry `RulePosition` (pack, file, line)
  and `CompiledRule.FailureOf` decodes a packed failure without allocating; the tick and system come from
  `SystemContext`. The bounded shape follows the repo's existing `RunBrokenRules(Total, Limit, Listed)`.
- Unspecified sequencing -> T5 (modifier against effect on one value, and the order of several effects).
- Scope growth -> the plan adds no rules-layer surface without a consumer in the same task.

**Files outside src that tasks will change, each with its reason at the time:** `benchmarks/baselines.jsonl`
(T3, the first `modifier-load` baseline for the owner's PC), `src/**/PublicAPI.Unshipped.txt` (T1, T2, T7 for
the registration and binding API), a `.verified.*` golden (T6, the bounded failure report's shape), and a new
shipped scenario under `scenarios/` (T8). No task needs a process file. goal.md allows a
`.github/workflows/*.yml` change; the plan avoids needing one (see A1).

**Where the bench goes (routine choice).** `modifier-load` gets its own `EngineSuite.ModifierLoad.cs` plus
`ModifierLoad.cs`, as `rules-load` did, over adding it to `EngineSuite.cs`: that file is 377 lines against a
400-line limit (`m3-rules-compile` follow-up 12 says the same).

**Note for T3.** `rules-load`'s committed baseline came from an unusually quiet pass
(`m3-rules-compile` follow-up 20), and the owner games on this PC while agents work. A `modifier-load` median
over the 3 ms budget is a parked question for the owner (loosening a budget is his), not a plan change; the
other tasks keep moving while it waits.

## 2026-12-18 - T1 Register the values rules may read and write through IModule

**What changed.** A module now declares the values its rules may name through `IModule` alone. New
`RuleValueRegistry` (`src/Economicon.Content/Rules/RuleValueRegistry.cs`): internal constructor, public
`Add(RuleValue)`, internal `Registering(NamespacedId)` and `Close()`. New
`IModule.RegisterRuleValues(RuleValueRegistry)` with an empty default body, so a module whose content has no
rules is untouched. New `ModuleRuleValues.Of(params ReadOnlySpan<IModule>)` (`src/Economicon.Sim/`) runs one
pass over a module list in module order, closes the registry and hands back the `RuleValueCatalogue`. Two
modules registering one name are refused with both module IDs in the message; an `Add` after the pass is
refused as well.

The CLI's hosts now build their catalogue from their own modules: `ModuleCatalog.RuleValues()` beside
`DefTypes()` (both over a new private `OneOfEach()`), `ScenarioContent.LoadedFor`/`LoadedFrom` and
`NamedPacks.Read` take the catalogue, and `ContentCommand.Run` takes it as `RuleValueCatalogue? values`.
`econ run` gets the scenario's modules' catalogue; `econ content validate`/`rules` get
`host.Catalog.RuleValues()`. The empty `new RuleValueCatalogue([])` and its "nothing registers one yet"
comment are gone from both.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 32.7s` (build 8.4s, tests (fast) 21.6s,
guard scan 2.6s). Tests: `tests/Economicon.Sim.Tests/ModuleRuleValuesTests.cs` (7, covering module order,
what each registration says a rule may do, the two-module name clash naming both, `Add` after the pass, and
that `RuleValueRegistry` has no public constructor) and
`tests/Economicon.Cli.Tests/ContentRuleValuesTests.cs` (4: validate and run each with and without the module
that brings `demand.rate`, the refusals asserting pack, file and line).

**Looked at it through `econ`** (scratch pack under `tmp/t1-look/`, since removed):
`econ content validate samples/SampleBasePack/pack --json` -> `"ok":true`, 1 pack, fingerprint
`0x1C6B718E74CE60AF`, no errors: a run naming no rule-value module loads exactly as before.
`econ content rules samples/SampleBasePack/pack --json` -> the one shipped rule still compiles
(`defs/things.json:17`, 4 steps). A mod def whose `output` is `self.rate * demand.rate` over that same pack ->
exit 1 and `{"stage":"rules","kind":"rule-type","pack":"lookmod","path":"defs/ruled.json","line":12,
"column":28,"message":"no value named 'demand.rate' is registered"}` - pack, file and line, as the criterion
asks.

### Decision: how a module declares its rule values and how the catalogue is gathered (T1, 2026-12-18)
**Options:**
- *A registry type a module writes into, gathered by one helper over the module list, then closed* - what this
  repo already does for def types (`DefTypeRegistry` + `ModuleDefTypes.Of`): internal constructor so only the
  module pass can make one, public `Add`, internal `Close`. Factorio's data lifecycle has the same shape at a
  larger grain: mods get one load order (dependency depth, then a natural sort of internal names) and
  registration runs as consecutive rounds over all mods per stage, after which "prototypes can no longer be
  modified, and the global `data` variable is no longer accessible" - registration is closed by the end of the
  stage, not reopened. Bevy's `App::register_type` is the same single ordered pass into one registry, with no
  permission argument and no documented sealing.
- *Add `Add`/`Close` to the existing immutable `RuleValueCatalogue`* - no new type, but `Values` is an
  `ImmutableArray` built in the constructor, so it would have to be materialised at `Close`, and the public
  `IEnumerable<RuleValue>` constructor (20+ call sites, including every test) would be left with a public
  `Add` that throws on every catalogue built that way.
- *Hand `RegisterRuleValues` a bare `ICollection<RuleValue>`* - no new type either, but one module could read
  or remove another module's entries, there is nowhere to record which module registered which name (so a
  clash cannot name both), and nothing closes the pass.
**Sources:** https://lua-api.factorio.com/latest/auxiliary/data-lifecycle.html (docs 2.1.28; load order,
the three rounds per stage, and the stage-end closure quoted above; it documents neither duplicate-name
behaviour nor any per-registration permission - access is governed by stage).
https://docs.rs/bevy/latest/bevy/app/struct.App.html#method.register_type (Bevy 0.20.1; read through the
page's extracted summary, not verbatim, as the page is ~432k characters - weaker evidence: the generic is the
only argument, nothing documents sealing, and duplicate registration is undocumented, in contrast to
`register_function`, which documents a panic on a duplicate name).
https://docs.godotengine.org/en/stable/classes/class_classdb.html (Godot 4.8; read-only reflection, no
registration call - no evidence either way). https://rimworldwiki.com/wiki/Modding_Tutorials/Def_classes
(oldid 71540; a C# tutorial on Def classes only - nothing on load order, closure or access control).
Plus this repo's own `DefTypeRegistry`/`ModuleDefTypes.Of`, which the def-type tests already prove.
**Chosen:** the registry type. It is the shape the repo already proves and the one a modder already knows from
def types, it keeps the module pass the only place a value can be added, and it is the only option that can
name both modules in a clash. The per-value read/write/add/multiply permissions are this engine's own
addition, not something either prior art has: rule expressions here are untrusted pack data, so a value has to
say what a rule may do with it rather than leave every registered value writable and multipliable.

**Reasons for the "Notes for review" lines.** `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares
`RuleValueRegistry` and its `Add`, the type a module registers into. `src/Economicon.Sim/PublicAPI.Unshipped.txt`:
declares `IModule.RegisterRuleValues` and `ModuleRuleValues.Of`, the registration call and the catalogue
helper the criterion asks for. Both are required by the public-API analyzer (RS0016) for the new surface.

**Follow-ups noticed.**
- `econ inspect`, `econ bisect` and `econ replay` also read packs through `NamedPacks.Read`, so they were
  given `host.Catalog.RuleValues()` too (one argument each). T1 names only `run` and `content validate`;
  leaving the other three on an empty catalogue would have made the same pack load in one verb and fail in
  another, which is not a state worth shipping between tasks. Their behaviour is covered by the existing
  tests of those verbs, not by a new one.
- No engine module registers a rule value yet, so the positive path (`a pack whose rule names a registered
  value loads`) is proven by test modules, not by the shipped `econ` catalog. T2 binds the first real values.

## 2026-12-17 - T2: Bind the registered values to the world's stores and the evaluating system

A load's rule values now reach a world's own state. `WorldRules` (new, `src/Economicon.Sim/WorldRules.cs`) is
one per world: it carries the load's `CompiledRules`, holds one binding a registered value, and implements
Content's `IRuleValues` by handing a rule the raw 64 bits of a run of the column a value is bound to. A module
binds its values while it registers (`ModuleBuilder.BindRuleValue(name, store, column)`), finds the rule
written on a def's field through `builder.Rules.Compiled.TryFind(def, field)`, and keeps it and its scratch in
the system that evaluates it. `WorldBuilder.Rules` takes the load's compiled rules (no rules unless a host
names them) and `World.Rules` carries the bound result.

The Content half went in first (commit 381b9c18): `CompiledRules` now carries the load's `RuleValueCatalogue`
and a `(def, field)` lookup built once at compile time (a `Dictionary` that is only ever looked up, never
enumerated, so nothing of a world's state depends on its order), `CompiledRule.ValueNumbers` became public
(what a host binds before a world runs), and `RuleValueCatalogue.TryNumberOf` gives a host the number a value
was registered under.

### Decision: how a registered value reaches a world's rows (T2, 2026-12-17)

**The question:** what a row is for a rule in a world, how a registered value reaches a store's column, where
the evaluator's scratch lives, and what happens to a set of rows that is not one contiguous run.

**Options:**
- *A run of one store's rows, bound column by column (chosen).* A value is bound to one column of one table
  store at registration; "the rows a rule is evaluated over" are rows `firstRow` to `firstRow + count` of that
  store. `IRuleValues.Column` returns a `ReadOnlySpan<long>` over the store's own memory
  (`MemoryMarshal.Cast<Fixed64, long>`), so a batch copies nothing and reads what the previous tick wrote.
  A `Fixed64` column is one `long` wide and holds nothing else, which is what makes the cast free.
- *Compact a scattered set of rows into the batch's columns.* DuckDB and Velox, the two vectorized engines whose
  internals are published, do not copy filtered rows: they carry a selection vector or a dictionary index
  beside the column and let the operators follow the indirection, because copying is the expensive part
  (Ngom et al. on DuckDB's selection vectors, https://www.pdl.cmu.edu/PDL-FTP/Database/ngom-damon2021.pdf;
  Velox's vector layouts, https://facebookincubator.github.io/velox/develop/vectors.html and
  https://facebookincubator.github.io/velox/develop/dictionary-encoding.html). This engine's
  `CompiledRule.Evaluate` has no indirection to carry: it hands each step a contiguous `Span<long>`, so
  compaction here would mean copying every named column of every batch into a world-owned buffer each tick -
  the one thing the performance rule forbids. Adding a selection vector instead would change the evaluator's
  inner loop, which the epic fixes as Content's and independent of `World`.
- *Scratch in a world-owned buffer handed through `SystemContext`.* Rejected: a parallel chunk copies the
  context, so two chunks of one system would share one scratch buffer - a race, and different results on
  different thread counts. Scratch is made once by the module that registers the system, sized from
  `CompiledRule.ScratchLength`, and belongs to that system alone.

**Sources:** the two engine write-ups above, read this session; plus this repo's own
`CompiledRule.Evaluate` (`src/Economicon.Content/Rules/CompiledRule.cs`), whose buffers are plain spans, and
`TableStore.Read<T>` (`src/Economicon.Sim/TableStore.cs`), whose column is already contiguous.
**Measurement:** 20 ticks of one rule over 300 rows (two of the evaluator's 256-row batches) after 5 warm-up
ticks allocate exactly 0 bytes (`Tick_EvaluatingOverARunOfRows_AllocatesNothing`).
**Chosen:** the contiguous run, with a set of rows that is not one run **refused**, not compacted. The binding
API cannot even express a scattered set - a value is bound to a column, and a system asks for a run of it - so
the boundary that remains is a run that reaches past the store's last row, which `Column` refuses with the
value, the store, the first row, the count and the store's row count
(`Column_RowsOutsideTheStoresRows_RefusesNamingWhatWasAsked`). If a later goal needs per-row selection, it
arrives as a selection vector in the Content evaluator, not as a copy in the Sim binding.

**Other choices made (routine).** A `Fixed64` value binds to a `Fixed64` column and a `Whole` value to a
`long` column; a `Bool` value is refused at bind time, because no column of a table store holds a bool and a
condition is a rule of its own. A rule naming a value no module bound fails the load rather than the tick,
checked after every module has registered (a value may be bound by a module that registers after the one whose
def carries the rule), over rules, modifiers and effects including modifier and effect targets. Each refusal
names the module, the value, the store and the column. Chose a `RuleValueBinding[]` indexed by value number
over a dictionary: a rule's own `ValueNumbers` are those numbers, so a tick's read is one array read.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 33.2s (build 9.6s, fast tests 20.7s, guard
scan 2.8s). Nine new tests in `tests/Economicon.Sim.Tests/RuleBindingTests.cs`, all passing:
`Tick_ASystemEvaluatingARuleOverItsStoresRows_GivesTheSameResultsAsOutsideAWorld` (the same compiled rule over
the same values, once through the world's stores and once over plain arrays with no world, row for row),
`Build_AWorldBuiltFromALoad_CarriesItsRulesAndFindsADefsRuleByDefAndField`,
`Tick_EvaluatingOverARunOfRows_AllocatesNothing`, `Column_RowsOutsideTheStoresRows_RefusesNamingWhatWasAsked`,
and five refusals at bind time (a name no module registered, a column of another type, a true-or-false value,
the same value bound twice, and a rule whose value no module bound). Two new Content tests from the first
commit, `RuleStageTests.TryFind_*`.

**Looked at.** `dotnet run --project src/Economicon.Cli -- content rules samples/SampleBasePack/pack --json`:
one compiled rule, `{"def":"sample:thing-001","field":"output",...}` with its steps and their pack, file and
line, and `"values":[]` - the sample rule reads only `self.` fields, which the compiler folds into constants,
which is why a `ValueNumbers`-indexed binding array is safe to index. That is the same `(def, field)` key a
module now looks a rule up by.

**Reasons for the "Notes for review" lines.** `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares
`WorldRules` and its `Compiled`/`Column`, `ModuleBuilder.Rules`/`BindRuleValue`, `WorldBuilder.Rules` and
`World.Rules` - the surface a module binds and evaluates through.
`src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `RuleValueCatalogue.TryNumberOf`,
`CompiledRules.TryFind`/`Values`/`None()` and `CompiledRule.ValueNumbers`, which a host needs to bind a value
before a world runs. Both are required by the public-API analyzer (RS0016) for the new surface. The Content file's
existing lines were alphabetised in the same commit (no declaration removed), which is why its diff is larger
than the four new lines.

**Split.** `WorldBuilder.cs` reached the guard's 400-line limit, so how the modules and parts register moved
to `src/Economicon.Sim/WorldBuilder.Registration.cs` (a partial, no behaviour changed).

**Follow-ups noticed.**
- The `econ` scenario path does not hand `load.Rules` to the worlds it builds yet (`ScenarioContent.LoadedFor`
  returns the defs alone), so a scenario world carries no rules. Nothing in the engine or the sample pack
  binds a rule value yet, so nothing is lost today; T7 needs it, because that is where a data mod's rules must
  reach a running world through the CLI.
- `WorldRules.Column` validates its value number, its binding and its run on every call. That is the public
  API boundary, and the allocation test shows the cost is no bytes, but if a profile ever shows the branches
  mattering, a system could take a bound column once per tick instead.
