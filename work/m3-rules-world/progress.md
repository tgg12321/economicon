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

## Orchestrator review notes (2026-12-18, outside review of T1–T3 so far; verify before acting)
- `src/Economicon.Cli/ScenarioContent.cs:56` returns only `load.Database` and drops `load.Rules`, so scenario and replay worlds keep `CompiledRules.None()`. A module that calls `BindRuleValue` or looks up a loaded formula from the CLI path would find nothing. The CLI success test misses this because `DemandModule.Register` never binds or evaluates its value. Likely belongs with T7.
- `src/Economicon.Content/Rules/ValueModifiers.cs:133` (`ByValue`) keeps the incoming array order, but the doc says pack/file/line order. `DefRules` emits def-slot and C#-property order. Example: a later mod patching the first base def with ×0.5 sorts before ×3 on a second base def, so one raw Fixed64 step becomes 0 where the documented order gives 2. Field order in JSON can't change the order either. Sort by source place before grouping, and add load-path tests (patched defs, several modifier fields). The current ordering tests build the array directly. This belongs with T3.

## 2026-12-18 - T3: Combine add and multiply modifiers in a fixed order and measure modifier-load

**What changed.** A registered value's modifiers now combine into `(base + sum of adds) x product of
multipliers`, in one fixed order, with the order promised to modders in writing, proved through the real pack
load path, measured at a hundred thousand values a tick and shown to allocate nothing.

- `ValueModifiers` (`src/Economicon.Content/Rules/ValueModifiers.cs`) holds one value's modifiers, already
  grouped adds first, and `Combine` folds a run of rows with no allocation, writing each row's result and, for
  a row whose modifier failed, a `ModifierFailure` naming which modifier in the list it was.
  `CompiledRules.ModifiersOf(value)` is how a caller reaches them.
- `RuleChecker` refuses a modifier whose kind the value's registration does not permit and one whose target is
  a true-or-false value, naming the pack, the file and the line.
- `DefRules` sorts the modifiers it emits into load order before grouping them, so the order matches the
  promise whatever def or field a modifier was written on (see the decision below).
- `econ bench engine` gained `engine:modifier-load`: 100,000 values with 8 modifiers each, combined every tick
  on one thread over a pack written to a temporary folder and loaded through the real content path.

### Decision: what fixed order a value's modifier list is taken in (T3, 2026-12-18)
**Question:** adds and multiplies must be applied in some order that is the same on every machine, because
`Fixed64` multiplication rounds to nearest with ties to even, so the order changes the result. Which order?
**Options:**
- *Load order (pack in manifest load order, then file, then line).* Everything a modder can see about where a
  modifier is written decides its place, and nothing else does. A patch that lands later applies later, which
  is what a load order already means everywhere else in content.
- *A content-independent key (def id, then field name).* Stable too, but it makes a modifier's place depend on
  an id a modder picked for another reason, and a pack that adds a def with an early-sorting id silently
  reorders another pack's modifiers.
- *Sorted per tick by magnitude (largest multiplier first), for less rounding loss.* Rejected: a modifier's
  place would change from tick to tick with the numbers, so nothing a modder reads could predict the result,
  and the per-tick sort allocates or costs time in the hot loop.
**Sources:** Unreal's Gameplay Ability System aggregates modifiers in numbered channels
(`FAggregatorModChannelContainer::EvaluateWithBase`), with additive before multiplicative inside a channel but
no order at all defined among the modifiers of one kind; the RimWorld wiki's "Stat" order-of-operations
section likewise fixes the groups (offsets, then factors) and leaves the order among individual stat parts
unstated. Neither engine pins the order within a group, so pinning it is this engine's own
same-result-on-every-machine requirement rather than a convention to copy.
**Measurement (why it matters at all):** one raw `Fixed64` step multiplied by 3 and then by 0.5 is 2 raw steps;
the same two multipliers the other way round give 0. Pinned by
`Combine_MultipliesWhoseOrderChangesTheRounding_TakesThemInTheOrderTheyWereLoaded` and by the two load-path tests below.
**Chosen:** load order. Every add first, then every multiply; within each kind, by pack in load order, then by
file, then by the line in that file. Documented for modders in `docs/formats/modifiers.md`, which states
plainly that the order never depends on the def or the field a modifier was written on.
**To change it later:** the sort in `DefRules.InLoadOrder` and the doc; any save or replay taken before the
change would combine to different numbers, so it is a content-breaking change once a game ships.

**The load-order fix (in T3's scope).** The first cut grouped modifiers in the order the def-by-def,
field-by-field walk met them, which is not the documented order: a mod patching the first base def sorted
ahead of a modifier on a second base def that was loaded earlier. `ModifierOrderTests` pins the fix through
the real pack path - `ModifiersOf_AModPatchingADefTheBasePackWroteFirst_TakesTheBasePacksModifierFirst` (a base pack's x3 then a
mod's x0.5 gives 2 raw steps, where the old order gave 0) and
`ModifiersOf_TwoDefsOfOnePackInDifferentFiles_TakesThemByFileAndThenByLine`. `DefRules.Of` now takes the pack-to-load-index map
the def stage already keeps (`DefSet.ReadAt`), the same map that puts faults in read order, and sorts by pack,
file, line and column with the order met as the tie-break.

**Boundary.** T3 combines; it does not gate. A modifier's `when` condition is read in T4, and nothing applies
a combined value to a world yet (T5). `Combine` takes the rows it is given and the modifier list it was built
for; a run past the store's rows is already refused at the binding boundary (T2).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 54.2s (build 31.1s, fast tests 20.5s, guard
scan 2.6s). Tests: 12 in `tests/Economicon.Content.Tests/ValueModifiersTests.cs` (the arithmetic, the order,
the per-row abandonment and the failure report), the three refusal cases added to
`RuleStageTests.Of_ADefWhoseRuleCannotMeanWhatItSays_ReportsATypeFaultSayingWhy` (a kind the value does not
accept, a bool target, a kind that is no kind at all), each asserting the pack, the file and the line, 2 in
`ModifierOrderTests.cs` (the order through the load path), 2 in
`ValueModifiersAllocationTests.cs` (zero bytes over 600 rows, once with every modifier succeeding and once
with one failing on every row), 7 in `tests/Economicon.Cli.Tests/ModifierLoadTests.cs`, and in
`EngineSuiteTests` the scenario's fold pin `0x17D6B936204C1E80`, its budget and a slow whole-pass test.

**Measured (owner's PC, AMD Ryzen 9 9950X3D, 16 logical processors, Windows x64, Release, agent job).**
`engine:modifier-load`, 100,000 values with 8 modifiers each, 1 thread, 101 measured ticks: median 2,466,500 ns
(2.47 ms against a 3 ms budget), 99th percentile 2,754,900 ns, maximum 3,123,800 ns, hitches 0, allocated 0
bytes. First baseline committed in `benchmarks/baselines.jsonl` as the median of five `--record` runs: median
2,466,000 ns, 99th percentile 2,615,000 ns, maximum 2,744,800 ns. No budget was loosened and no stored
baseline was overwritten.

**Looked at.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:modifier-load
--json`: `"passes":true`, `"allocatedBytes":0`, `"bytesAllowed":0`, `"hitches":0`,
`"produced":"0x17D6B936204C1E80"` (unchanged by the ordering fix, because the generated bench pack writes its
modifiers in line order already, so the sort is a no-op there), and the median +0.0 % against its baseline.
`econ content rules <pack> --limit 2` over the folder the scenario writes
(`%TEMP%/economicon-bench-modifier-load`) reports `no def type 'modifierload:ruled' is registered`: the
binary's own module catalog does not carry the bench scenario's module, and that module is today the only one
in the engine that registers any rule value at all, so no pack the shipped binary can read has a modifier yet.
T7 is where that changes (its first acceptance item has the sample base pack's module register the values its
rules read and write), and from then on `econ content rules` lists every modifier with its pack, file, line and
column - which is the order this task fixed. Its doc comment was corrected in this task to say so.

**Reasons for the "Notes for review" lines.** `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares
`ValueModifiers` with `Combine`/`InOrder`/`Adds`/`Value`/`FailureOf`, `ModifierScratch`, `ModifierFailure` and
`CompiledRules.ModifiersOf` - the surface a system combines a value's modifiers through.
`src/Economicon.Sim/PublicAPI.Unshipped.txt`: unchanged by this task beyond T1 and T2's lines (the note is the
same file still differing from `main`). Both are required by the public-API analyzer (RS0016).

**One more note on the baseline file.** Writing the new baseline re-sorted `benchmarks/baselines.jsonl`, which
moved the existing `engine:content-fingerprint` line from the end of the file into its sorted place. No entry
was changed or lost; the writer keeps the file sorted.

**Follow-ups noticed.**
- The first orchestrator review note above still stands and belongs to T7: `ScenarioContent` drops
  `load.Rules`, so a scenario or replay world carries no rules. The second note (the modifier order) is the
  fix recorded here.
- `ModifierScratch` is built per caller and sized from the modifier list. Nothing yet pools one per world; T5
  will need a place to keep it when effects start writing combined values every tick.

## 2026-12-17 - T4: Gate modifiers with conditions

A modifier's `when` rule now gates it row by row. `ValueModifiers.CombineOneBatch` evaluates the condition
into `ModifierScratch.Gates` before the amount; where no row of the batch passes, the amount rule is not
evaluated at all. `Fold` skips a rejected row without marking it failed, so a rejected row carries no failure
and keeps its value to the bit. `ModifierFailure` gained `InCondition`, and `FailureOf` reads a condition
failure through the condition's own compiled rule, so it names the condition's line and not the amount's.

- The condition and the amount share `ModifierScratch.Rule` (one rule is evaluated at a time) but not their
  results: the gate's results live in `Gates` and its failures in `GateFailures`, both one batch long.
  `ModifierScratch` now sizes `Rule` from the longest of every amount *and* every condition.
- Chose an empty `gates` span to mean "every row passes" over filling a batch with ones per ungated modifier:
  the fill would be 256 writes a modifier a batch in a path that does nothing with them.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 54.6s` (build 31.2s, fast tests 20.7s,
guard scan 2.7s). New tests, all in `tests/Economicon.Content.Tests/ModifierConditionTests.cs`:

- `Combine_AModifierGatedByACondition_ChangesTheRowsTheConditionAcceptsAndNoOther` - the gated and the
  ungated result of the same modifier over the same rows (acceptance 1).
- `Combine_AConditionFalseOnEveryRow_LeavesEveryBaseUnchangedToTheBit` - a multiply by a half over bases one
  raw step apart, so an applied modifier could not hide (acceptance 2).
- `Combine_AConditionRejectingTheRowsItsAmountCannotBeEvaluatedOn_AbandonsNoRow` and
  `Combine_AConditionNoRowOfTheBatchPasses_DoesNotEvaluateTheAmountAtAll` (the second counts the columns the
  rows were asked for) - the condition is read before the amount (acceptance 1).
- `FailureOf_AModifierWhoseConditionCannotBeEvaluated_NamesTheOperationInTheCondition` and
  `Combine_ARowAConditionAbandoned_IsNotTouchedByTheNextModifier` - assumption A3.
- `Combine_EightThreadsCombiningGatedModifiers_GiveWhatOneThreadGives` - acceptance 3, thread counts 1 and 8.
- `ModifiersOf_AModifierADefFileGated_GatesItOverTheRowsTheConditionAccepts` - the same through a loaded
  pack's `when` field, so the whole path a mod writes is covered.
- `ValueModifiersAllocationTests.Combine_GatedModifiersAfterWarmUp_AllocateNothing` - acceptance 3, zero
  bytes over 600 rows with a condition true on some rows, one true on none and an ungated modifier beside
  them.

**What I looked at.** `econ bench engine --only engine:modifier-load --json` on the owner's PC (Release,
Ryzen 9 9950X3D, 16 logical processors, agent cores 16-31): median 2,499,600 ns and 99th 2,552,400 ns on one
run, median 2,547,300 ns, 99th 2,615,900 ns and maximum 2,627,700 ns on the next, hitches 0, allocated 0, fold
`0x17D6B936204C1E80` unchanged against the T3 baseline of 2,466,000 ns - +1.4 % to +3.3 %, inside the 3 ms
budget, and the scenario's own numbers are the proof gating costs an
ungated load nothing. A gated modifier's condition is already visible as JSON wherever a modifier is
(`RulePrinter.ToJson(CompiledModifier)` writes `when`, pinned by `RulePrinterTests`), which is what
`econ content rules --json` prints; the engine binary ships no pack carrying modifiers yet, so seeing one
through that verb waits on T7, which registers them on the sample base pack's module.

**Measured, then changed.** With the gate-emptiness test inside the fold's row loop the scenario measured
2,606,000 and 2,627,300 ns over two runs (+5.7 %); reading it once a batch instead brought it back to
2,499,600 and 2,547,300 ns. The comment at that line records both numbers.

**Notes for review.** `src/Economicon.Content/PublicAPI.Unshipped.txt` changed: `ModifierFailure` gained
`InCondition`, so its constructor, its deconstructor and the property itself are redeclared.
(`src/Economicon.Sim/PublicAPI.Unshipped.txt` was already changed before this task, by T2.)

**Follow-ups.** `ModifierScratch` allocates `Gates` and `GateFailures` even for a value whose modifiers are
all ungated (two batch-long arrays, built once per scratch); worth skipping when T5 pools one scratch per
world. Still open from T3: `src/Economicon.Cli/ScenarioContent.cs:56` drops `load.Rules`, which T7 needs.

## 2026-12-18 - T5: Apply set and add effects within the system's declared writes

A registered writable value now carries the loaded content's effects, and the system that evaluates them
writes them into its own store. `ValueEffects` (new, beside `ValueModifiers`) holds one value's effects in
load order and applies them a batch of 256 rows at a time: each effect's condition gates the rows, its value
rule is evaluated into the scratch, and a `set` replaces or an `add` adds into the rows the caller passed.
`EffectFailure` reports an abandoned row the same way `ModifierFailure` does, condition failures included.
`ModifierScratch` became `RuleScratch`, built from either a value's modifiers or its effects and refusing a
call for the other value by reference, so one working space serves both paths. On the world side,
`WorldRules.Target(value, firstRow, count)` is the write seam: it resolves a registered writable value to its
store column and returns the rows as `long`s, through `TableStore.Write<T>`.

### Decision: What happens when modifiers and effects act on one registered value (T5, 2026-12-18)
**Options:** (a) Effects write the value's state; a later combine reads the new state as its base, so effects
come first and modifiers derive a number from what the state holds. (b) Combine first and let an effect write
the combined number back, which makes the combined number part of the state and the modifiers' result
depend on how often a system ran. (c) Give effects their own second pass after every modifier in the tick,
which would need a per-world ordering nobody declares.
**Sources:** `src/Economicon.Content/Rules/ValueModifiers.cs` (combining takes a base from the caller and
never writes), `src/Economicon.Sim/WorldRules.cs` (`Column` reads, `Target` writes, both per system run) and
`work/m3-rules-world/goal.md`'s "Effects belong to the evaluating system" line, all opened this session.
**Chosen:** (a). Combining is already a pure function of (base, modifiers, rows) and writes nothing, so the
only state an effect can touch is the store column; a system that wants the combined number applies its
effects first and reads the value afterwards. It needs no new ordering and no new state, and (b) would make
the same tick give different numbers depending on how many systems had run.

### Decision: The order several applicable effects are applied in (T5, 2026-12-18)
**Options:** (a) Load order - pack load index, then file, then line, then column - the same order T3 fixed for
modifiers and documented in `docs/formats/modifiers.md`. (b) Set effects before add effects, so a set never
erases an add that ran first. (c) An explicit priority number on the def.
**Sources:** `docs/formats/modifiers.md` (the load order as modders read it) and
`src/Economicon.Content/Rules/DefRules.cs` (`InLoadOrder`, already written for modifiers), both opened this
session.
**Chosen:** (a), by generalizing `DefRules.InLoadOrder` over the rule kind. A modder already has to know one
ordering rule to predict a value's modifiers; giving effects a second rule would mean two. (b) hides which
pack won behind a kind, and (c) is a number every pack would have to coordinate on. A pack that wants its set
to beat another pack's add loads after it, which is the lever pack order already gives.

### Decision: How the system context holds an effect to the system's declared writes (T5, 2026-12-18)
**Options:** (a) Write through `WorldRules.Target` into `TableStore.Write<T>`, so the store access check the
world already runs is what refuses an undeclared write and a write outside a tick. (b) Have `Economicon.Content`
consult the running system's declared writes before applying an effect, which puts the world's access model
in the content assembly and duplicates the check. (c) Let the system pass whatever span it likes to `Apply`,
which checks nothing at all.
**Sources:** `src/Economicon.Sim/SystemStoreAccess.cs:205-325` (`Writing` already throws `StoreAccessException`
for a store the system did not declare, for one it declared read-only, and when no system is running) and
`src/Economicon.Sim/TableStore.cs` (`Write<T>` goes through that check), both opened this session.
**Chosen:** (a). The check exists, names the system and the store, and covers "no system is running" for free,
so an effect cannot change state outside a tick; `ValueEffects` stays a function over rows and knows nothing
about worlds. (c) was rejected because it would leave the goal's declared-writes rule unenforced, and (b)
because two checks over one rule drift apart.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 55.6s` (build 32.1s, fast tests 20.7s,
guard scan 2.8s). New tests:

- `tests/Economicon.Content.Tests/ValueEffectsTests.cs` (18): `Apply_ASetEffect_PutsItsResultOnEveryRow` and
  `Apply_AnAddEffect_AddsItsResultToWhatEachRowHeld` (acceptance 2),
  `Apply_AnEffectGatedByACondition_ChangesOnlyTheRowsTheConditionAccepts` with the gated and the ungated
  result of the same effect over the same rows (acceptance 4),
  `Apply_SeveralEffectsOnOneValue_AppliesThemInLoadOrder`, `Apply_ARowAnEffectAbandoned_IsNotTouchedByTheNextEffect`,
  `FailureOf_AnEffectWhoseConditionCannotBeEvaluated_NamesTheOperationInTheCondition`, and
  `Apply_WorkingSpaceMadeForAnotherValue_IsRefused`.
- `tests/Economicon.Content.Tests/ValueEffectsAllocationTests.cs` (3): zero bytes over a run of rows for set,
  add and gated effects after warm-up.
- `tests/Economicon.Content.Tests/RuleStageTests.cs`: a case for an `add` effect on a bool, refused at load
  naming pack, file and line (acceptance 2; a readable-only target was already covered there).
- `tests/Economicon.Sim.Tests/RuleEffectBindingTests.cs` (5):
  `Tick_ASystemApplyingEffects_ChangesTheRowsOfTheValueTheyTarget` (set, add and the gate through a real
  world: the first five rows 4, the rest 7),
  `Tick_ASystemThatDeclaredOnlyToReadItsStore_IsRefusedWhenAnEffectWrites` (acceptance 3, the exception naming
  the system and the store, every row still zero),
  `Target_OutsideAnySystemsRun_IsRefusedAndWritesNothing` (acceptance 3, "no system is running"),
  `Tick_ApplyingEffectsOverARunOfRows_AllocatesNothing`, and
  `Advance_AWorldApplyingEffects_HashesTheSameAtOneAndEightThreadsAndOverTwoRuns` (acceptance 5).

The Sim tests apply the effects through a pack: `PricingPack` writes a `defs/stocking.json` whose def type
`PricingModule` registers, and `StockingSystem` is an ordinary `ISystem` holding a `ValueEffects`, a
`RuleScratch` and a failure buffer - the path a game's module would take. Its store declaration is what the
tests vary, not any check of their own.

**What I looked at.** `econ content rules samples/SampleBasePack/pack --json`: one rule, `"errors":{"total":0}`
- the listing path still compiles and prints the base pack's formula with effects now in the same compile
pass. `econ rules samples --json`: 10,000 samples, 82,912 rows, fingerprint `0x73AC6E0BC80181A4`, unchanged.
As with modifiers at T4, no pack the binary ships carries an effect yet, so seeing a compiled effect through
`econ content rules` waits on T7, which registers rules on the sample base pack's module;
`ContentCommand.cs:178` already prints an effect under kind `effect` when a loaded def carries one. What I
looked at for the effects themselves is the world: the stock column read back after a tick (4 on the gated
rows, 7 on the rest) and the state hash at thread counts 1 and 8.

**Notes for review.** `src/Economicon.Content/PublicAPI.Unshipped.txt` changed: `ModifierScratch` is now
`RuleScratch` and the new public surface (`EffectFailure`, `ValueEffects`, `CompiledRules.EffectsOn`) is
declared. `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: `WorldRules.Target` is the seam a system
writes effects through, so it is public like `Column`.

**Follow-ups.** Nothing pools a `RuleScratch` per world yet: `StockingSystem` builds its own at registration,
which is where a game's module would too, but a world applying effects to many values will want one place to
keep them. `RuleScratch` still allocates `Gates` and `GateFailures` for a value whose rules are all ungated
(from T4). Still open from T3: `src/Economicon.Cli/ScenarioContent.cs:56` drops `load.Rules`, which T7 needs.

## 2026-12-18 - T6: Report a rule that fails at run time while the world keeps ticking

A rule that overflows or divides by zero now abandons its rows without wrapping and without faulting the
world, the world keeps ticking, and every such failure comes back in the run's own report naming tick, system,
pack, file and line.

**What changed.** `WorldRules` gained a fixed-size collector (`RuleFailures`, built by `WorldBuilder` at
`RuleFailureCapacity`, default 64) and two `ReportAbandonedRows` overloads a system calls after applying a
value's effects; both return how many rows were abandoned, so the system decides what follows (carry on or
throw). An entry is a `WorldRuleFailure(System, Rule, FirstTick, LatestTick, Rows)`. The CLI prints a bounded
page of them from `econ run`, puts `ruleFailures` in `report.json` and in the `--json` summary
(`RunRuleFailures`/`FailedRule`), and gives every peer of a peered run its own entry (`PeerRuleFailures`).

**The blocker this task had to clear first.** `ScenarioContent.LoadedFor` dropped `load.Rules` and no CLI
world-building site set `WorldBuilder.Rules`, so no `econ run` could evaluate a pack's rules at all and none of
this task's criteria could be met through the CLI. `ContentRead` now carries `Rules`, `LoadedFor` returns a
`ScenarioWorldContent(Defs, Rules)` and both world-building sites (`ScenarioRun.Start`, `ScenarioPeers`) set
`Rules`. Chose a two-field record struct over a second `out` parameter: `Opened` and `TheWorldOf` keep their
parameter counts. This was the open follow-up from T3; T7 inherits a working path.

### Decision: which report carries run-time rule failures, and how a repeated failure is represented (T6, 2026-12-18)
**Options:** (a) The run report the run already writes: `report.json` gains a `ruleFailures` object and the
`--json` summary a matching field, bounded with a total and a page exactly as `brokenRules` and `claims` are
(`RunBrokenRules.Of(..., pageSize)`, `RunClaims.Of(..., pageSize)`), and the printed page follows
`SayWhatWasBroken`. Nothing new to discover: a reader already opens one file per run. (b) A new
`econ rules failures` verb reading the run folder: a second surface for the same data, and goal.md's
*Visibility* says this goal does not prescribe another command. (c) The structured log alone: unbounded, and
nothing a tool can assert a total against.
**How a repeat is represented:** (a) one entry per `(system, rule)` with `FirstTick`, `LatestTick` and a row
count folded into it, so a rule failing on 100,000 rows of 10,000 ticks is still one line; (b) one entry per
failing row, which floods any page and makes the total useless; (c) a count only, with no position, which
fails the "says where" rule. Chose (a): the lookup is a linear scan of at most `Capacity` entries, taken only
on the failing path, and the position strings are reference-equal so `==` takes the reference fast path.
**A page:** the world holds at most `RuleFailureCapacity` entries and counts the rest as `dropped`; the
printed page and the `--json` summary cut to the scenario's page size and say the total. `report.json` carries
every entry the world held, so nothing is lost by what is printed.
**Sources:** the repo's own bounded reports, read this session: `src/Economicon.Cli/RunBrokenRules.cs`,
`src/Economicon.Cli/RunCommand.cs:265` (`SayWhatWasBroken`), `src/Economicon.Sim/Watches.cs` (the ring that
counts what it dropped), and A2's answer in questions.md. The shape of both outputs is pinned by
`RunRuleFailuresJson.verified.txt`.
**Chosen:** (a) throughout. Run pass/fail is not changed by a rule failure: the world kept ticking, so the run
did what the scenario asked.

Chose a plain `+=` for the long counters over `checked`: `Watches.Logged++` is the house pattern and no
project in the repo sets `CheckForOverflowUnderflow`.

**Evidence.** `scripts/check.ps1`: GREEN in 50.0s (build 25.4s, fast tests 21.4s, guard scan 3.2s). Tests:
`RuleFailureTests` (6, Sim) covers rows that had a result keeping it, the world ticking on, the reported tick,
system, pack, file and line, a repeat folded into one entry, dropped entries when there is no room, and a
system that stops instead. `RuleFailureAllocationTests` (2) measures 1,000 runs after 100 warm-up runs and
asserts zero bytes, both with room to hold the failure and with none; injecting an allocation into
`RuleFailures.Add` turned both red ("But was: 24000"), so they catch a regression. `RunRuleFailureTests` (5,
CLI) runs a real pack whose second effect divides by a stock the first made zero and holds the run to exit 0,
every tick run, the five named fields, one entry counting 9 rows over 3 ticks, the golden shape of both JSON
outputs, and two peers agreeing on every checkpoint while reporting the identical entry.

**Looked at.** Ran the failing scenario through `econ run` (the test prints the real command line and output):
exit 0, `Ran 'test:rule-failures': 3 of 3 ticks of 2 systems, seed 5. Pass.`, then
`Rule failed at tick 0 spoilage:spoiling: DivideByZero in FloorDivideLong at spoilage/defs/spoiling.json:6
(9 rows)`. Read `report.json`'s `ruleFailures`: total 1, limit 64, dropped 0, rows 9, one entry with
firstTick 0, latestTick 2, line 6, column 64.

**Notes for review, with reasons.** `src/Economicon.Sim/PublicAPI.Unshipped.txt`: 29 lines for the failure
surface a game's module needs (`WorldRuleFailure`, `WorldRules`'s counters and `ReportAbandonedRows`,
`WorldBuilder.RuleFailureCapacity`). `src/Economicon.Content/PublicAPI.Unshipped.txt`: unchanged by this task
(T2 and T5 declared it, with their reasons). `tests/.../RunRuleFailuresJson.verified.txt`: the new golden this
task's first criterion asks for. `tests/.../RunPeersJson.verified.txt`: the peered summary gained the per-peer
`ruleFailures` list, which is the intended change. Also `tests/Economicon.Cli.Tests/DemandModule.cs` gained a
store and bound its value: once the CLI carries compiled rules, a world whose module registers a value but
binds no column is refused, so the fixture became a realistic module rather than the assertion being loosened.

**Follow-ups.** No `ReportAbandonedRows` overload yet for a modifier failure (`ModifierFailure`) or a bare
rule evaluated outside effects (`Span<int>`); nothing in the repo reaches them. A scenario naming no pack
whose module declares rule values would still be refused by `WorldRules.Bind`: `CompiledRules.None()` is the
only overload the CLI can reach and its catalogue is empty (the catalogue overload is internal to Content).
Still open from T5: nothing pools a `RuleScratch` per world, and `RuleScratch` allocates `Gates` and
`GateFailures` for a value whose rules are all ungated.

## 2026-12-18 - T7: Prove a data mod and a C# module change a running world through rules

**What changed.** Three commits, one per acceptance criterion.

`fc6cc4c7` (criterion 1): the sample base pack's module now registers two rule values (`sample.rate`,
readable and open to add and multiply; `sample.stock`, readable and writable), owns a four-column
`sample:things` store, binds both values to columns of it, and runs a `sample:rating` system that combines the
modifiers on the rate and applies the effects on the stock row by row (`samples/SampleBasePack/SampleModule.cs`,
`SampleRating.cs`). `ThingDef` gained the optional `Modifiers` and `Effects` lists. So that a module's rules
can run at all from the CLI, every file-based verb now builds its world with the rules it loaded, and a world
with no packs gets `CompiledRules.None(catalogue)` against its own modules' catalogue instead of an empty one
(`ScenarioContent`, `ReplayCommand`, `BisectCommand`, `InspectCommand`, `SnapshotWorld.Rules`,
`ReplayWorldHost.Rules`). `SampleRulesTests` (4, Sim) is the base-pack-alone baseline.

`3610cf30` (criterion 2): the sample data mod now changes that world with files alone
(`samples/SampleDataMod/pack/defs/changes.json`): it patches the formula one thing carries
(`self.rate * 3.0 + sqrt(self.rate)`), writes a modifier on `sample.rate`, a value the pack below it
registered in code, and brings a new def whose gated effect (`sample.stock` += 5 when `sample.rate > 1.0`) the
base pack's own system applies per row. `SampleDataModRulesTests` (4, Sim) holds the patched formula, the
modifier reaching every row, the gated effect landing only where its condition holds, and the rates left
alone. No code of the pack below, and no code at all, knows the mod is there.

`053c85a5` (criterion 3): one of the stand-in mod's modules registers `testmod.price` (readable) and
`testmod.takings` (writable) through `IModule`, binds them to its own two-column `testmod:till` store, and runs
a `testmod:tilling` system that applies the effects written on its own widget defs
(`testmods/TestMod/TillModule.cs`; `WidgetDef` gained the same optional `Effects` list the sample def types
carry). A rule in the mod's pack data, `{ "target": "testmod.takings", "kind": "set", "value":
"testmod.price * 2.0" }`, names both. `TestModRuleValuesTests` (2, CLI) writes that pack at test time, runs a
scenario naming it, and holds the till at 1.0 and 3.0 against prices 0.5 and 1.5; the second test is the
control - the same pack with the rule taken out leaves the written value at the zero its column was made with,
so the first test is not reading the column or the price beside it. Everything goes through the public API of
Core, Sim and Content alone.

**Criterion 4, the evidence.** No engine file, test helper or base-pack file names the data mod:
`git grep -n -i -e 'sample\.mod' -e 'SampleDataMod' -- src samples/SampleBasePack quality` finds nothing. Every
file that names it at all is the mod's own pack, a test whose subject is the mod (`SampleDataMod*Tests`, four
projects) or `.github/sample-fingerprints.ps1`, which only joins the pack's path for the CI fingerprint. The
shared test helpers (`ContentChecked.cs`, `SamplePackTypes.cs`, `SampleContent.cs`) take the modules' def types
and rule value catalogue, never the mod. No engine file names TestMod:
`git grep -l -i 'testmod' -- src samples quality scripts docs/design` finds nothing, so the mod's values,
store, system and def type are reached only through `IModule` and pack data.

**Checks.** Fast check GREEN in 36.2s (build 12.5s, fast tests 20.2s, guard scan 3.5s) at `053c85a5`; it was
GREEN at 38.5s and 38.2s for the two earlier commits. `SampleRulesTests` 4/4 in 18ms, `SampleDataModRulesTests`
4/4 in 19ms, `TestModRuleValuesTests` 2/2 in 238ms.

**Looked at.** For criteria 1 and 2:
`econ content rules samples/SampleBasePack/pack samples/SampleDataMod/pack` printed 3 rules with no faults,
attributing the patched formula to `sample.mod defs/changes.json:64:39`, the modifier to `21:9` and the gated
effect to `40:9` - the engine naming the mod's own file and line for every rule it loaded. For criterion 3 the
same verb cannot help: a scratch copy of the mod's pack gave
`unknown-def-type: no def type 'testmod:widget' is registered`, since the shipped `econ` catalogue holds no
test-mod def types (that is the verb working correctly, not a gap). The look there is the run's own report:
`Ran 'test:till': 2 of 2 ticks of 3 systems, seed 5. Pass.` and
`World built from 2 packs: sample 1.0.0, testmod 1.0.0`, with the four assertions on `testmod:till` rows 0 and
1 of both columns passing inside it.

**Decisions.**
- Chose threading the loaded rules through every file-based verb over compiling rules only in the scenario
  verb: a module that binds a value is otherwise refused by `WorldRules.Bind` in `replay`, `bisect` and
  `inspect`, so the sample module could not have registered values at all. Cheap: each verb already carried the
  loaded content.
- Chose an optional `RuleValueCatalogue? values = null` parameter on `Program.Run` over widening
  `ContentChecked`'s `ModuleCatalog`: the fingerprint goldens pin that catalog's module list, so widening it
  would have moved goldens that record content, not code.
- Chose writing the stand-in mod's pack at test time (`PackFolder`) over committing a pack folder, as
  `TestModWorldDefsTests` already does.
- Chose passing the failures array whole in `Tilling.Run` over `_failures.AsSpan(0, rows)`: the array is
  exactly `RowCount` long, and `AsSpan` pulled a `System.Memory` reference into TestMod that
  `TestMod_ReferencesTheEngineAssembliesAModSeesAndNoOther` refuses. The test was not touched.

**Notes for review, with reasons.** `src/Economicon.Content/PublicAPI.Unshipped.txt`: the new
`CompiledRules.None(RuleValueCatalogue)`, which a world with no packs needs to bind its own modules' values.
`src/Economicon.Persistence/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt`:
`SnapshotWorld.Rules` and `ReplayWorldHost.Rules`, the rules a rebuilt world is given.
`tests/Economicon.Cli.Tests/InspectIdsJson.verified.txt`: the sample module now adds the `sample:things` store,
so the ids table has one more entry. `SampleDataMod.CanonicalForm`, `SampleDataMod.Validate` (fingerprint
`0x4CB026265CD0AB51` to `0x905327ADA7ACDE99`) and `SampleDataMod.ValidateJson` (content hash `0xE24A658FB5534095`
to `0xED10FB0BFDDE17DB`) goldens: the mod carries one more def and a longer file, so the def list, the
fingerprint and the line numbers the engine defs came from all move; the CanonicalForm diff was read line by
line before accepting. `RunPeersJson` and `RunRuleFailuresJson` goldens: T6's, unchanged here. Test premises
changed because the subject changed, not to get green: `ModuleRuleValuesTests` uses `EngineDefsModule` for
"registers nothing" (the sample module now registers two values), `ContentValidateRulesTests` seeds
`nobody.rate` (`sample.rate` is now registered), `SampleDataModScenarioTests` counts the base pack's defs and
both packs' defs apart (the mod adds two defs and takes one away, so the two counts differ),
`SampleDataModTests.WhatTheSetLeaves` and `TheDataModsOwnDefs` list the new gated def, and
`SampleDataModDefPrintTests` moved its line numbers 52 to 77 and 60 to 85.

**Follow-ups.** `econ content rules` cannot read a pack whose def types live in a test or game module; a
`--modules` switch naming an assembly's catalogue would let an agent look at any mod's rules from the CLI.
Adding rules to the shipped `samples/SampleBasePack/pack/defs/things.json` turns about 28 golden and
fingerprint tests red at once: the base pack's data is pinned in many places, so a future base-pack rule
belongs in a new file or wants those goldens accepted in one pass.

## 2026-12-18 - T8: Compare the data-mod rules trail across the three operating systems

**What changed.** `econ hash-trail engine` gained a last section, `engine:pack-rules`, built by
`src/Economicon.Cli/PackRulesTrail.cs`. It loads and ticks the sample world twice at seed 1 for 16 ticks:
once from the base pack alone, once from the base pack with every other sample pack over it, and writes one
line per load holding the pack count, the def count, the tick count and the final state hash. The two lines
differ, which is the proof that the data over the base pack changes the world. The CI matrix already writes
the engine trail on windows-x64, linux-x64 and macos-arm64 and from the NativeAOT build and compares all four
(`compare-trails -Expected 4`), so no workflow step was added, removed or allowed to fail; the section is
appended last so every earlier section keeps its byte offsets.

The second sample pack and its scenarios now publish beside the binary (`Economicon.Cli.csproj`, two `Content`
globs over `samples/*/pack/**/*.json` and `samples/*/scenarios/*.json`), so the trail and the owner's own
commands find them in a checkout, in the test output and in `dotnet publish` output (checked in Release: both
packs present under `samples/`). The shipped scenario pair is `samples/SampleDataMod/scenarios/pack-and-mod.json`
beside the engine's own `scenarios/pack-load.json`: the same modules, seed and ticks, differing only in the
packs they name, and in the grid values they expect (23 against 11, 22999980 against 10999992) - that
difference is the mod's effect, recorded in the file.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 33.1s (build 7.9s, fast tests 21.4s, guard
scan 3.7s), with the nine notes already explained in T6 and T7 and none new. New tests:
`PackRulesTrailTests.Section_HoldsOneLinePerLoad_TheBasePackAloneThenTheSamePackWithTheOnesOverIt` (pins both
lines), `...Section_TheLineOfTheLoadWithThePacksOverIt_EndsOnAnotherHashThanTheBasePacksOwn`,
`...ThePacksOverTheBasePack_AreFoundBesideTheBinary_SoNeitherLineIsWrittenOverNothing`,
`...Section_WrittenTwiceInOneProcess_HoldsTheSameLines`,
`PackAndModScenarioTests.Run_OnBothShippedScenarios_ExitsZeroOnEach_AndTheirHashTrailsDiffer` and
`...TheShippedScenarioOfBothPacks_NamesTheSameModulesAsTheBasePacksOwn_AndBothAreTheBinarysOwn`.
`EngineTrailTests` and `HashTrailJsonTests` list the new section.

**Looked at it.** `econ hash-trail engine --out` wrote 9303 lines ending on
`engine:pack-rules base-pack packs=1 defs=10 ticks=16 ok 8c7e6113e17d8b1d` and
`engine:pack-rules base-pack-and-mods packs=2 defs=11 ticks=16 ok 99ae1c0cb578a4c1`.
`econ run samples/SampleDataMod/scenarios/pack-and-mod.json --json` passed with trail
`5f24fed9...`, `f2c178c2...`, `f5c13160...`, `90f30b09...`, `03f82d6c...` (the trail is in the run folder's
`report.json` under `hashTrail`); `econ run scenarios/pack-load.json --json` passed with `84ece47b7790906f`
five times. Different trails, by hand, from two commands.

**Time (the 60-second CI budget).** Whole engine trail in Release on the owner's PC: 4.467s, 4.450s, 4.458s
over three runs, against 4.4s before the section, so the section's own cost is about 15ms - the four
per-test durations of `PackRulesTrailTests` in Release were 15ms, 15ms, 20ms and under 1ms. The trail stays
an order of magnitude inside its budget.

Chose to find the other sample packs beside the binary (`PackRulesTrail.ThePacksOverTheBasePack`, and the same
route for the scenario in `PackAndModScenarioTests`) over naming the mod's folder: goal.md's *Done when* says
no engine file, test helper or base-pack file names the data mod, and `SamplePackNamesTests` enforces it.

**Notes for review, with reasons.** None new. `tests/Economicon.Cli.Tests/CommittedScenarioTests.cs`'s shipped
list gained `pack-and-mod.json`: that test exists to say which scenarios are published beside the binary, and
this task publishes one more.

**Follow-ups.** `PackRulesTrail` ticks its two worlds inside the trail command, which is why the section costs
milliseconds rather than microseconds; if the trail ever grows several such sections, they could share one
job scheduler instead of building one per load.

## Adversary round 1 (2026-12-18, commit e619e8fb)

**Verdict: FIX FIRST.** Two findings, both confirmed in this session; both become tasks.

1. *(goal gap / bug, now T9)* `tests/Economicon.Cli.Tests/RunRuleFailureTests.cs:122` joins the two JSON
   blocks it verifies with `Environment.NewLine`, which is CRLF here, while `Golden.Verify` compares
   ordinally and documents `\n` line ends (`src/Economicon.Testing/Golden.cs:20`) and `.gitattributes`
   (`* text=auto eol=lf`) checks the golden out with LF. Confirmed: the working copy of
   `RunRuleFailuresJson.verified.txt` holds 1 CR, the committed blob holds 0, so the test only passes in this
   worktree and is red in every fresh checkout. This is the goal's *Gates* item: my own
   `check.ps1 -Full` on e619e8fb came back RED, and CI run `50262894019` failed on `check (windows-latest)`
   at "Check (full), with main's gate".
2. *(bug, now T10)* `src/Economicon.Sim/RuleFailures.cs:51-55` counts dropped *occurrences*, so once the
   world's failure capacity is full, the `dropped` and `total` fields of the bounded JSON report grow by one
   per tick for ever. Both doc comments in `src/Economicon.Cli/RunRuleFailures.cs:11,13` say "distinct", and
   goal.md's *Run-time failures* item asks for bounded JSON visibility with a total. The existing test
   advances one tick, so it cannot see it. The adversary's three-tick probe got `dropped` 3 where 1 was
   documented.

**Probes that held** (so these are not in doubt): identical 5-tick trails at thread counts 1, 2, 4, 8 and 16;
`econ hash-trail engine` reproduced both recorded hashes; `engine:modifier-load` passed at median 2.45 ms of
its 3 ms budget with 0 bytes allocated, still 0 bytes and linear at four times the size; a third data-only
pack both added a multiply and removed the data mod's add through pack data alone; the naming greps for the
data mod and TestMod return nothing; no process file changed; three mutations (load order comparison,
modifier gate, failure row accumulation) each broke tests.

**Follow-ups from the round (not tasks).**
- goal.md's *Gates* item names the `../tradegame-game` gate; the adversary ran it green (`GREEN in 7.9s`, that
  repo still clean) but no progress entry here records a run of it. T9 should record one.
- That repo's `scripts/check.ps1` hardcodes the sibling `economicon/` checkout, so building it against a
  worktree needs the `EngineRoot` environment variable. Worth knowing for the next goal.
- `RuleValueRegistry` defers name-validity and "a bool accepts no modifier" refusals to `Close()`, so a
  module author's mistake is reported without naming the module that made it.
- `PackRulesTrail` finds the sample packs by enumerating directories beside the binary, which is what keeps
  the engine from naming the mod, but a stale sample folder in `bin` would quietly change the trail section.
- A third modifier kind would have to be threaded through `ValueModifiers.Fold`, `ByValue`'s two-pass `Take`,
  the registry's accepts-flags and `docs/formats/modifiers.md` together, and `ValueEffects` mirrors
  `ValueModifiers`, so an ordering change has to be made twice.
- `RuleFailures.Add` linear-scans up to the capacity (64 by default) per failing rule per tick. Nothing in the
  repo reaches a size where that costs anything.

**Flakiness seen in the two full-gate runs, not caused by this goal.** The adversary's run failed
`ARun_WithNoBaselineFileNamed_...` and `APass_GivenABaselineFileNothingIsAt_...` with "Making a base build
took longer than 00:02:00" (`BaseBuildCache`); mine failed the nested gate inside
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_...` on
`DecimalQueryTests.Inspect_OfASnapshotOfDecimalStateAsText_...` with "Unable to read beyond the end of the
stream". Different tests each time, neither touched by this goal, both on a loaded PC. Listed for the owner.

## 2026-12-18 - T9: the rule-failure golden now matches in a fresh checkout

`tests/Economicon.Cli.Tests/RunRuleFailureTests.cs:122` joined the two JSON blocks it verifies with
`Environment.NewLine`, which is CRLF on Windows, while `Golden.Verify` compares ordinally and documents `\n`
line ends (`src/Economicon.Testing/Golden.cs:20`) and `.gitattributes` (`* text=auto eol=lf`) checks the
golden out with LF. The join is now a literal `"\n"`, with a comment saying why. The committed golden was not
re-recorded: `git diff HEAD` for `RunRuleFailuresJson.verified.txt` is empty, 485 bytes, 0 CR, 1 LF, the same
bytes as before the task.

**Why it looked green here.** The working copy of the golden held the CRLF form (486 bytes, 1 CR) because an
earlier session wrote it from a Windows run, and `text=auto` normalises CRLF to LF on the commit side, so
`git status` called the worktree clean while the committed blob had LF. The test therefore passed only in a
worktree that had already written that file, and was red in every fresh checkout.

**Evidence.**
- Red first: restoring the disk golden to the committed bytes made
  `Run_AScenarioWhoseEffectDividesByZero_PrintsTheFailuresInTheShapeTheGoldenHolds` fail with
  "Line 1 is '...rows":9}]}' but the test produced '...rows":9}]}\r'". Green after the join changed.
- Fresh checkout that had never run it: `git checkout-index -a --prefix=tmp/t9-fresh/` (no `git stash`, which
  worktrees share), then
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~PrintsTheFailuresInTheShapeTheGoldenHolds"`
  there - `Passed! - Failed: 0, Passed: 1`. Putting `ed2dd0cf`'s version of the test file back into that same
  fresh tree made it fail again (`Failed! - Failed: 1, Passed: 0`), so the join is what fixes it. The scratch
  tree was removed afterwards.
- `git grep -n "Environment.NewLine"` over `src` and `tests`, read against every `Golden.Verify` call site:
  line 122 of `RunRuleFailureTests.cs` was the only place a machine's line end reached `Golden.Verify`, and it
  is gone. The other 25 `Environment.NewLine` uses are all `Does.Contain`/`Is.EqualTo` assertions on console
  output, which the console writes with the machine's line end; none goes to a golden file.
- Fast check: `GREEN in 33.0s` (build 8.0s, tests (fast) 21.3s, guard scan 3.8s).
- Full check on this branch (Release, slow tests): `GREEN in 763.0s` (build 41.4s, tests (all) 717.8s, guard
  scan 3.8s). None of the flakiness the adversary and the previous run hit (`BaseBuildCache` timeouts, a
  nested-gate stream read) came back.
- The `../tradegame-game` gate against this worktree: that repo's `scripts/check.ps1` walks up for a sibling
  folder named `economicon`, so the worktree is reached by running this worktree's `scripts/check.ps1` from
  that repo with `EngineRoot` set to this worktree (its `Directory.Build.props:5` takes the override).
  `GREEN in 10.5s` (build 6.7s, tests (fast) 3.7s, guard scan 0.1s) at its commit `ea0ed96`, and
  `git status --porcelain` there is empty before and after, so that repo is unchanged.

**What I looked at, not only the tests.** The failing run printed the whole `econ run <scenario> --json`
summary, whose `ruleFailures` object is the first of the two blocks the golden holds:
`{"total":1,"limit":20,"dropped":0,"rows":9,"failed":[{"firstTick":0,"latestTick":2,"system":"spoilage:spoiling","kind":"DivideByZero","operation":"FloorDivideLong","pack":"spoilage","file":"defs/spoiling.json","line":6,"column":64,"rows":9}]}`
- a bounded report that names the pack, file, line and column of the rule that divided by zero, which is what
goal.md's *Run-time failures* item asks an agent to be able to see. I also read the golden's bytes directly
(485 bytes, 0 CR) rather than trusting the editor's view of them.

Chose a literal `"\n"` over normalising inside `Golden.Verify`: the helper's contract already says the text it
is handed uses `\n` (`Golden.cs:20`), and a helper that silently rewrote line ends would stop a golden from
freezing them, which is part of what these formats must keep the same on every machine.

**Notes for review, with reasons.** None new. `RunRuleFailuresJson.verified.txt` still appears under the
branch's notes because the goal created it in an earlier task; this task did not change its committed bytes.

**Follow-ups.** The other `.verified.txt` goldens that are handed `run.Output` pass because the CLI writes
`\n` itself; nothing in the repo asserts that, so a future change to how the CLI ends its lines would break
several goldens at once rather than one test with a clear message.

## 2026-12-18 - T10: a dropped rule failure is counted once, not once a tick

**What changed.** The bounded rule-failure report's `total` is now `WorldRules.FailureCount` alone - the
distinct failures the world holds - instead of `FailureCount + FailuresDropped`, which grew by one a tick for
every failure the world had no room for and so could not stay meaningful over a long run. `dropped` keeps
counting occurrences (every time a failure is turned away, on every tick it happens), and the doc comments of
all four places that describe it now say so: `src/Economicon.Sim/RuleFailures.cs:26`,
`src/Economicon.Sim/WorldRules.cs:44`, `src/Economicon.Cli/RunRuleFailures.cs:7` and
`src/Economicon.Cli/RunReport.Rules.cs:64`. The console page gained its own line for them
(`RunCommand.cs:302`), because what the total no longer carries a reader still needs to see: `64 rules failed
over 240 rows, 20 of them listed.` then `48 failures had no room to be held.` The `(int)(...)` narrowing at
`RunRuleFailures.cs:31` is gone with the addition that needed it, so nothing can wrap (T10 acceptance 4, by
construction: `FailureCount` is an `int` bounded by the world's capacity).

**Evidence.** Red first:
`Run_AScenarioWithMoreFailingRulesThanTheWorldHolds_CountsWhatItHoldsAsTheTotal` failed with
`Expected: 64, But was: 112` on the old total (80 distinct failures a tick, 64 held, 16 turned away a tick over
3 ticks). Green after the change, with `Run_AScenarioWithMoreFailingRulesThanTheWorldHolds_SaysHowManyItHadNoRoomFor`
pinning the new console line. `Advance_AWorldWithNoRoomToHoldAFailureFailingEveryTick_CountsItOnEveryTick`
(`tests/Economicon.Sim.Tests/RuleFailureTests.cs`) advances a world with no room three ticks and asserts the
number the field's doc comment now promises: 0 entries, 3 dropped, three ticks' worth of abandoned rows
(acceptance 2). The golden `RunRuleFailuresJson.verified.txt` is byte-identical: in its scenario the world
holds its one failure and drops none, so `total` 1 and `dropped` 0 mean the same under both readings
(acceptance 3). `RuleFailureAllocationTests` (both cases, including `failureCapacity: 0`) still measure zero
bytes after warm-up - `Passed! - Failed: 0, Passed: 2` - and nothing in `RuleFailures.Add` changed
(acceptance 5). Fast check `GREEN in 32.6s` (build 8.1s, tests (fast) 20.7s, guard scan 3.8s).

**The test harness.** `tests/Economicon.Cli.Tests/SpoilageModule.cs` now takes a row count and registers a
second, read-only rule value `spoilage.row` bound to a column its registration numbers, so a pack's effect *n*
can divide by `(spoilage.row - n)` and abandon row *n* alone. That was needed because `SpoilageSystem` holds
one `EffectFailure` per row, so at most one failure is recorded per row per tick: with the old three-row store
a run could never meet more distinct failures than the world holds, whatever the pack wrote.

### Decision: how a turned-away rule failure is counted (T10, 2026-12-18)
**Question:** acceptance 1 - does `Dropped` fold a repeat the way a held entry folds its rows, or stay a count
of occurrences with `Total` changed instead, so the bounded report's total stays meaningful over a long run?
**Options:**
- *Fold the repeats into `Dropped`*: it would then be "how many distinct failures were turned away", which
  makes `FailureCount + FailuresDropped` a true count of distinct failures. Infeasible as designed:
  recognising a repeat needs somewhere to keep its identity (system + rule + position), which is exactly the
  room the capacity has already run out of. Paying for it would mean a second, unbounded store of identities -
  the thing the capacity exists to prevent.
- *Keep `Dropped` an occurrence count and bound `Total` to what is held* (chosen): one counter, no storage, no
  per-tick work added, and `total` is bounded by the capacity however long the run. It costs a reader the
  ability to learn how many *distinct* rules broke once the world is full; the console and JSON say plainly
  that failures were turned away, and the fix for a full report is to raise the world's capacity.
**Sources:** OpenTelemetry's attribute, event and link limits work this way: the spec records dropped items as
their own count beside the retained list, never as part of a total
(https://opentelemetry.io/docs/specs/otel/common/#attribute-limits,
https://opentelemetry.io/docs/specs/otel/trace/api/#add-events,
https://opentelemetry.io/docs/specs/otel/trace/sdk/#span-limits), surfaced as separate
`otel.dropped_attributes_count`-style keys and only when non-zero
(https://opentelemetry.io/docs/specs/otel/common/mapping-to-non-otlp/#dropped-attributes-count). OTLP's own
schema has `dropped_attributes_count`, `dropped_events_count` and `dropped_links_count` each as a `uint32`
next to the retained `repeated` field, with no combined total anywhere
(https://github.com/open-telemetry/opentelemetry-proto/blob/main/opentelemetry/proto/trace/v1/trace.proto).
No published counter of this kind de-duplicates what it dropped, for the reason above.
**Chosen:** the occurrence count with a bounded total. It also matches this repo's own convention for `total`:
`invariants.total` is `world.InvariantCount`, "how many exist", not "how many were ever seen"
(`src/Economicon.Cli/RunReport.Rules.cs:22`).

**What I looked at, not only the tests.** The overflowing run through the CLI's own run path printed
`"ruleFailures":{"total":64,"limit":64,"dropped":48,"rows":240,"failed":[...64 entries...]}` with the first
entry at `defs/spoiling.json:5` and the last at line 68 - a report whose total equals the world's room for
failures, whose dropped count is exactly the 16 turned away on each of 3 ticks, and whose rows are the 80
effects' one abandoned row each over 3 ticks. The console above it read `64 rules failed over 240 rows, 20 of
them listed.` and `48 failures had no room to be held.`

**Notes for review.** None new: no setting, golden, public API or test expectation changed. The branch's
existing notes are unchanged by this task.

**Follow-ups.** A run cannot ask for more room than the default 64: `RuleFailureCapacity` is settable on
`WorldBuilder` but no scenario setting reaches it, so a world that fills its failure list can only be
re-measured by a code change. Worth a scenario setting if a real game ever fills it.

## 2026-12-18 - CI on the branch head (T9 acceptance 5, T10)

Run 50277273637 on `4c687c41` (the head after both review fixes): `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `full-size-acceptance`, `compare-trails`,
`multi-peer (windows-latest)` and `multi-peer (ubuntu-latest)` all **success** - the full gate, the build games
ship as, the full-size acceptance and the cross-machine trail comparison are green on all three operating
systems, which is the proof T9 asked for that the rule-failure golden matches in a fresh checkout on every
machine.

`multi-peer (macos-latest)` is **cancelled** and the run's overall conclusion is therefore failure. The job
never started: it was queued at 10:34:58Z and cancelled at 10:49:59Z, exactly fifteen minutes later, with no
steps and no log - GitHub's hosted macOS queue giving up before a runner was free, the same thing that
cancelled this branch's three earlier runs (workflow doc: cancelled by the hosted queue does not count as a
failed job). `check (macos-latest)` ran the whole gate on macOS in the same run and passed, so macOS is
covered; only the three-peer variant is missing. Rerunning one job needs the owner (`gh run rerun` is outside
the agent's allowed set), so this is for the owner to re-run from the pull request if he wants that job's tick
before merging.

## Adversary round 2 (2026-12-18, commit e92f7ef0)

**Verdict: SHIP.** No findings. Round 2 only confirmed round 1's two fixes, and both hold with a test that
fails when the fix is reverted.

1. *(T9, the golden's line ends)* All three claimed parts verified independently: the join is a literal
   `+ "\n"`, the committed golden is byte-identical across `e619e8fb..HEAD` (same blob `5c33706858...`, 0 CR),
   and no `Golden.Verify` call site in the repo is handed `Environment.NewLine` - all 30 call sites read
   against the 25 remaining uses, which are console-output assertions. All 29 committed `.verified.txt` files
   now hold 0 CR on disk, so the stale CRLF working copy is gone as well. Probe in a detached worktree that
   had never run the test: green; reverting only the join there: `Failed: 1`, failing inside
   `Golden.Verify` at `src/Economicon.Testing/Golden.cs:49`; restored: green.
2. *(T10, the unbounded total)* `total` is `rules.FailureCount` in both writers, the field means what its doc
   comment says, the golden still reads `"total":1,...,"dropped":0` (consistent under the new meaning, so the
   shape was not re-recorded), the `(int)(FailureCount + FailuresDropped)` narrowing is gone and no place in
   `src/` adds the two any more, and the drop path still allocates zero bytes. The adversary's own probe runs
   the overflowing 80-failure scenario at 3 and at 12 ticks and asserts `total` is identical, equals `limit`
   and bounds the `failed` array: green at HEAD, and on revert it fails with `Expected: 112, But was: 256` and
   `Expected: 64, But was: 256`, alongside our own
   `Run_AScenarioWithMoreFailingRulesThanTheWorldHolds_CountsWhatItHoldsAsTheTotal`.
   Worth knowing: the Sim-level `Advance_AWorldWithNoRoomToHoldAFailureFailingEveryTick_CountsItOnEveryTick`
   is *not* a guard for the fix (it asserts the occurrence count, which the old code also produced); the two
   CLI tests are.

**Diff sweep since round 1** (`e619e8fb..HEAD`, which round 2 is allowed to do over the fixes only): no test
removed, skipped, renamed or loosened, no `[Ignore]`, no suppression, no budget or setting change;
`plan.json` changed only by the two new tasks; the guard-scan notes are the same six goldens and three
PublicAPI files as before round 1, and T9/T10 add none. Neither fix introduced a defect: the new
`spoilage.row` column and row count in `tests/Economicon.Cli.Tests/SpoilageModule.cs` reach only
`RunRuleFailureTests`.

**Owner text and records** checked with the rest: status.md holds the three lines, 36 characters on `**Now:**`,
no ids, paths or jargon; the T9 and T10 entries record every acceptance item.

**Notes from the round (not findings, not tasks).**
- The console's first line reads "<n> rules failed over <m> rows", and the rows include rows abandoned by
  failures the world had no room to hold, so the two numbers come from slightly different populations. The
  doc comment says so and the dropped line follows it.
- No scenario setting reaches `WorldBuilder.RuleFailureCapacity`, so a world that fills its 64 slots can only
  be re-measured by a code change (already a T10 follow-up).
- The other goldens handed `run.Output` rely on the CLI writing `\n` rather than the machine's line end, and
  nothing asserts that; a change to how the CLI ends lines would break several goldens at once rather than one
  with a clear message (already a T9 follow-up).
- `Help_AdvertisesOneFormatForEveryWriterTheEngineHas` crossed the 3-second fast-test limit again in the
  adversary's cold throwaway worktree (5.4s, against 5.3s recorded in
  `work/m2-tooling-acceptance/progress.md:2049`), green on the next run. Pre-existing, untouched by this goal,
  and it will keep turning the fast check red for whoever works in a cold worktree.

## 2026-12-18 - Finishing the goal (the full gate and CI at the head)

**CI, run 50285606763 on commit e92f7ef0 - all nine jobs green.** `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)`, `native-aot`, `full-size-acceptance`, `compare-trails`,
`multi-peer (windows-latest)`, `multi-peer (ubuntu-latest)` and `multi-peer (macos-latest)`. The macOS
three-peer job, which every earlier run of this branch had queue-cancelled with no steps, ran in full this
time, so nothing is left for the owner to re-run and the earlier note about it is withdrawn.

**The local full gate took three attempts; the third is the real one.** `GREEN in 740.2s` (build 14.6s,
tests (all) 721.8s, guard scan 3.8s). Both earlier reds were outside the work and neither touched a file this
goal changed.

- Attempt 1, `RED in 868.2s` on
  `BaseBuildCacheTests.Of_TheSameCommitTwice_ReusesTheBuildWithoutBuildingAgain`: the test builds the base at
  HEAD twice and asserts the second call reuses the first, and I committed the round-2 review notes
  (`db87cde5`) while it was running, so its first build was at `e92f7ef0` and its second at `db87cde5`. All six
  assertions failed on that one sha difference, including the "that is a second build" timing one.
  Self-inflicted by committing mid-run, not a defect; the lesson for the next session is to hold HEAD still
  for the thirteen minutes the full gate takes.
- Attempt 2, `RED in 765.8s` on
  `KeyboardInputTests.PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame`: 0 of
  213 injected key presses arrived, at the 1000-frame cap. `git log main..HEAD` over
  `src/Economicon.Platform.WindowAndInput` and its test project is empty, so this goal never touched that
  code, and the same test had passed in attempt 1 forty minutes earlier on the same commit. Re-running the
  whole project afterwards gave `Passed! - Failed: 0, Passed: 175` in 11s, and `check (windows-latest)` passed
  on CI on this exact code. Intermittent and environmental (the injection reaches a real window on the owner's
  desktop); nothing was changed, skipped or loosened for it. Worth knowing that running it alone with
  `--filter` also failed in 45ms while the whole project passes, so whatever it needs is set up by the project
  run.

**Notes for review at the head** - the nine the guard scan lists are the same nine as before the review
rounds, each already carrying its reason in the T1, T6, T7 and T3 entries above, and repeated in summary.md
for the owner. T9 and T10 added none.
