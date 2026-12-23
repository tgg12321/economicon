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

### Decision: how a pack's assembly is loaded, and against which engine (T1, 2026-12-22)

**Options:**
- *One `AssemblyLoadContext` per pack whose `Load(AssemblyName)` returns `null`, fed the bytes `ContentPack.Read`
  returns.* The API docs say `Load` "provides the first chance for the AssemblyLoadContext to resolve, load, and
  return the assembly", and that when it returns `null` "the loader tries to load the assembly into the
  `AssemblyLoadContext.Default`" — so every engine assembly the mod references resolves to the host's own copy and
  nothing in the pack folder is probed. Type identity follows from that: types "are the same type if and only if
  they come from the same `Assembly` instance", and the documented plugin shape is "an interface defined in an
  assembly that's only loaded into the default load context", with shared dependencies "loaded into
  `AssemblyLoadContext.Default`". A context "is limited to loading exactly one version of an `Assembly` per simple
  assembly name", but there is one context per pack, so two packs each shipping their own version of one private
  library get one each — the docs call this "multiple versions of the same assembly ... loaded within a single
  process", isolated "by not finding each other by name". Loading from bytes means the bytes that run are the
  bytes `ContentPack.Read` produced, which an archive pack and a folder pack produce the same way, and which stay
  in hand for `m6-code-fingerprint` to hash. Cost: `LoadFromStream` is `[RequiresUnreferencedCode]` (see the
  marking decision below), and a non-collectible context cannot be unloaded — unloading is out of this goal.
- *One shared context for every pack.* Same `Load`-returns-`null` trick, one object instead of many. Fails the
  one-version-per-simple-name limit the docs state: two mods shipping different versions of one private library
  collide, and the docs add that resolution "will succeed only if the loaded version is equal or higher to the
  requested version", so the loser silently binds against a version it was not built against. goal.md already
  rejects this.
- *`Assembly.LoadFrom` into the default context.* Loads by file path, so an archive pack cannot be read the same
  way a folder is (it would have to be unpacked to disk first), the bytes that run are not the bytes the loader
  read, and `LoadFrom` probes the assembly's own directory — which is exactly how a stale engine assembly sitting
  beside a mod would win over the host's. Also one version per simple name, process-wide.
- *`AssemblyDependencyResolver` beside a per-pack context.* The tutorial describes it as resolving "based on the
  `*.deps.json` file for the class library whose path was passed to the ... constructor", so every pack would have
  to carry a generated `deps.json` the loader cannot verify, and it resolves to paths, not bytes. It also carries
  `[UnsupportedOSPlatform]` for android, browser, ios, tvos. T6 takes cross-pack dependencies from the manifest,
  which the loader already reads and can check, so the resolver buys nothing here.

**Sources:** <https://learn.microsoft.com/en-us/dotnet/api/system.runtime.loader.assemblyloadcontext>,
<https://learn.microsoft.com/en-us/dotnet/core/dependency-loading/understanding-assemblyloadcontext>,
<https://learn.microsoft.com/en-us/dotnet/core/tutorials/creating-app-with-plugin-support>,
<https://learn.microsoft.com/en-us/dotnet/api/system.runtime.loader.assemblydependencyresolver>.

**Chosen:** one non-collectible `AssemblyLoadContext` per pack, `Load` returning `null`, loading from the bytes
`ContentPack.Read` returns. It is the only option that gives all four of: the host's own engine types (so
`IModule` is one type), a private library per pack at its own version, one read path for folders and archives,
and the loaded bytes still in hand to hash. What `econ` does differently under the others: with `LoadFrom` it
would have to publish engine assemblies beside every mod and could not refuse a stale one; with one shared
context it could not let two mods ship different library versions; with `AssemblyDependencyResolver` every pack
would need a generated dependency file the loader has no way to trust. Determinism is unaffected either way (a
load is not simulation), and the per-pack context allocates once per pack at load, never per tick.

### Decision: how `src/Economicon.Mods` is marked for the trim and AOT analysers (T1, 2026-12-22)

**Options:**
- *No settings change; one `[UnconditionalSuppressMessage]` on the single method that calls `LoadFromStream`.*
  Measured in this session: a probe project under the repo's inherited `IsAotCompatible=true` raised exactly one
  error for a `LoadFromStream` call — `IL2026` (trimming) — and **no** `IL3050`, so the AOT analyser has nothing
  to say about loading from bytes and `econ`'s native publish is untouched. A second probe confirmed the
  per-member suppression clears that one error while leaving the analysers on: `GetTypes`, `GetType` and
  `Activator.CreateInstance` each still raised their own `IL2026`/`IL2067` in the same build (those belong to T2).
  `RuntimeFeature.IsDynamicCodeSupported` raised nothing.
- *`[RequiresUnreferencedCode]` on the loader's public method.* The documented "bubble up" route: the AOT page
  says annotating "silences all AOT warnings in the annotated method but will produce a warning whenever someone
  else calls it", which is the point for a library — but here `Economicon.Sim` and `Economicon.Cli` are the
  callers and warnings are build errors, so the errors spread out of `src/Economicon.Mods`, which T1 forbids.
- *`<EnableTrimAnalyzer>false</EnableTrimAnalyzer>` or `<IsTrimmable>false</IsTrimmable>` on the project.* The
  trimming page names `EnableTrimAnalyzer` as the switch for analysis, and the native-AOT page lists
  `IsTrimmable`, `EnableTrimAnalyzer`, `EnableSingleFileAnalyzer` and `EnableAotAnalyzer` as what
  `IsAotCompatible` turns on. Either one turns analysis off for every line of the project, including the
  reflection T2 will add — far wider than the one call that needs it.

**Sources:** <https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/fixing-warnings>,
<https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/prepare-libraries-for-trimming>,
<https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/>,
<https://learn.microsoft.com/en-us/dotnet/api/system.runtime.compilerservices.runtimefeature.isdynamiccodesupported>,
plus the two probe builds above (the rule pages for IL2026 and IL3050 both 404'd and are not cited).

**Chosen:** no settings file changes at all — `src/Economicon.Mods` inherits `IsAotCompatible=true` like every
other project, and one `[UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", ...)]` sits
on the one method that calls `LoadFromStream`. That is the narrowest marking available: one attribute on one
method, inside the loader, with every analyser still on everywhere including inside this project, and nothing for
a reviewer to find in `quality/` or the csproj. The honest residual, which the justification states: the
suppression is sound because the only trimmed build the engine ships is the native one, and that build refuses a
pack carrying code before this call is reached (`RuntimeFeature.IsDynamicCodeSupported`); a hypothetical
trimmed-but-JIT build would reach it with the mod's own types possibly trimmed away. No such build exists or is
planned. `Economicon.Cli` does not reference `Economicon.Mods` until T4, so T1 leaves the native publish job
exactly as it was.

## 2026-12-22 — T1: load a pack's assembly in a context of its own

New projects `src/Economicon.Mods` and `tests/Economicon.Mods.Tests`, both appended to `Economicon.slnx` and
`.github/macos-gate.slnf`. `PackCode(ContentPack)` loads the assembly at a path inside the pack from the bytes
`ContentPack.Read` gives (so a zip pack loads the same way a folder does) into a `PackAssemblies`
`AssemblyLoadContext` of its own whose `Load` returns null, which sends every engine assembly to the default
context. `PackAssemblyResult` carries the assembly, those exact bytes (for the fingerprint goal to hash) and
the refusal; `TypeNamed` is the one way into a loaded assembly's types.

Evidence: `GREEN in 81.2s` — build 44.7s, fast tests 34.3s (3s limit judged, 8% of the PC in other use),
guard scan 2.2s. Tests (`dotnet test tests/Economicon.Mods.Tests --filter FullyQualifiedName~PackCode`, 6
passed): `Load_AssemblyInThePack_GivesBackItsTypes`,
`Load_AssemblyInThePack_KeepsTheBytesItLoadedFrom`,
`Load_AModBuiltAgainstTheEngine_BindsToTheHostsOwnTypes` (the mod's `IModule` and `NamespacedId` are
reference-equal to the host's `Type` objects),
`Load_AnEngineAssemblyBesideTheMod_TakesTheHostsCopyAndNeverOpensThePacks` (a bogus `Economicon.Sim.dll` sits
beside the mod held with `FileShare.None`, and the load still succeeds, so the pack's copy was never opened),
`Load_OnAHostThatLoadsNoCode_RefusesNamingThePackAndTheFile`,
`Load_AFileThatIsNotInThePack_RefusesWithoutLoadingAnything`.

Looked at it through the CLI: `econ content validate` over the pack folder the tests load from reports
`manifest-missing` as JSON, and with a minimal `pack.json` added `econ content ids` reports `ok` with no IDs —
a pack carrying only an assembly is a valid content pack whose assembly the content side does not see. That is
exactly the hand-off T3 (assemblies named in `pack.json`) and T5 (`econ content` listing the code packs) pick
up; T1 adds no CLI surface of its own, and the loader's own refusal is not yet reachable from `econ` because
nothing yet tells `econ` which file in a pack is code.

Notes for review, one reason each:
- `PackCode.cs:65`, `PackAssemblyResult.cs:34` and `:39` — three `UnconditionalSuppressMessage`, the narrowest
  marking the analyser probe found (decision record above): loading a run-time assembly and reading its types
  cannot be seen by a trimmer, and the only trimmed build the engine ships refuses mod code before reaching
  them. They are the only suppressions in the change: every analyser stays on everywhere, including in the
  tests, which is why `TypeNamed` exists rather than the tests reflecting for themselves.
- `.github/macos-gate.slnf` — the two new projects appended, so the macOS lane builds them (append only: lanes
  run in parallel).
- `src/Economicon.Mods/PublicAPI.{Shipped,Unshipped}.txt` — the new project's declared API, Shipped empty.
- `src/Economicon.Content/PublicAPI.Unshipped.txt` — one line for the new `ContentErrorKind.HostLoadsNoCode`.

Routine choices: the refusal is a `ContentError` with a new `HostLoadsNoCode` kind at `ContentStage.Reading`,
over a kind of the loader's own, so a host and `econ` report a code fault beside a content fault without a
second shape (T7 holds every refusal to that shape). `PackCode`'s internal constructor takes
`dynamicCodeSupported` and the public one passes `RuntimeFeature.IsDynamicCodeSupported`, so the native-build
test drives the decision the loader makes rather than naming a build. The tests reach the stand-in mod through
a `ReferenceOutputAssembly="false"` project reference plus a `GetTargetPath` copy into a pack folder, chosen
over a hard path into `testmods/*/bin`: it orders the build without putting the mod on any compile reference
list, so no type of it is known at compile time.

Follow-ups: a corrupt or non-.NET file in a pack still throws `BadImageFormatException` out of `Load`; T7
turns it into a refusal naming the pack and the file. `TypeNamed` may be redundant once T2 gives the modules
an assembly declares, and should be deleted then if nothing else uses it.

## 2026-12-22 — T2: the modules an assembly declares, with the tier from its stamp

A pack's assembly now says what it brings. `[assembly: DeclaredModules(typeof(WidgetModule), ...)]`
(`src/Economicon.Sim/DeclaredModulesAttribute.cs`) lists the module types; `PackCode.Load` reads that one
attribute, resolves exactly those types and hands back a `Func<IModule>` factory each, in declaration order.
It also reads the assembly's `[SimAssembly]` stamp and reports its tier. `PackAssemblyResult` grew `Tier`
(nullable: `SimTier`'s default is `L`, which must never be what a refusal reports) and `Modules`, and lost
`TypeNamed` — the T1 follow-up said to delete it once the declaration existed, and nothing else used it.
`Economicon.Mods` now references `Economicon.Sim` (no cycle: Sim references Core and Content only).

Three refusals, each naming the pack and the file and building nothing:
`AssemblyNotStampedWithTier` (62), `AssemblyDeclaresNoModule` (63), `DeclaredModuleUnusable` (64). The order
inside `Load` is stamp, then declaration, then the declared types: an assembly with no stamp is not a
simulation assembly at all, so it is refused before its modules matter. Every unusable declared type goes into
one message rather than one load per fault, so a modder sees all of them at once.

### Decision: how an assembly declares its modules (T2, 2026-12-22)
**Options:**
- *Type scanning* — enumerate the assembly's types and keep those implementing `IModule`. The .NET plugin
  tutorial is exactly this (`assembly.GetTypes().Where(t => typeof(ICommand).IsAssignableFrom(t))`, throwing
  when none is found). Design section 4.6 rules out reflection scanning at startup; it also costs a walk of
  every type, cannot tell an abstract or half-finished type apart from one a mod meant to register, and gives
  a modder no way to keep a public `IModule` out of the run.
- *A well-known entry type* looked up by name (`YourMod.Modules`). One lookup, no walk, but the name is magic,
  a typo fails with "no such type" rather than with what was wrong, and a mod must add a type purely to point
  at its other types.
- *An assembly attribute* — chosen. ASP.NET Core's `HostingStartup` does the same for the same reason: the
  host reads one attribute off the assembly rather than looking for a type. One line for a modder, no extra
  type, no magic name, and the loader never holds anything but the types the line named.

**Sources:** <https://learn.microsoft.com/en-us/dotnet/core/tutorials/creating-app-with-plugin-support> (the
scanning option verbatim); <https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/platform-specific-configuration>
(`[assembly: HostingStartup]`, the attribute option as prior art).

**Chosen:** the assembly attribute. It is the only option that gives a precise message for every mistake a
declaration can carry (not a module, no parameterless constructor, a hole where a type should be) while
reading no type the declaration did not name.

**Evidence.** Fast check GREEN in 121.3s (build 66.2s, fast tests 51.5s, guard scan 3.5s). New and rewritten
tests in `tests/Economicon.Mods.Tests`: `Load_AssemblyInThePack_GivesBackTheModulesItDeclaresAsTheyAreCompiled`
(all eight modules of the stand-in mod, each `Id`, `Version` and `DependsOn` as the compiled code reports
them), `Load_ATypeTheDeclarationLeavesOut_IsNeverMade` (`UndeclaredModule`, a public `IModule` of the same
assembly whose constructor throws), `Load_AStampedAssembly_ReportsTheTierOfItsStamp` (tier L and tier A test
mods), `Load_AnAssemblyWithNoTierStamp_RefusesNamingThePackAndTheFile`,
`Load_AnAssemblyThatDeclaresNoModule_RefusesNamingThePackAndTheFile`,
`Load_ADeclarationNamingTypesThatCannotBeModules_RefusesSayingWhatIsWrongWithEach`, and
`PackCodeReachTests.TheLoader_CanCallNothingThatWalksTheTypesOfAnAssembly`, which reads the loader
assembly's own member references and shows it cannot call `Assembly.GetTypes`, `GetExportedTypes`,
`DefinedTypes`, `GetType`, `GetModules` or `Module.FindTypes` at all — a behavioural test alone would pass
for a loader that enumerated every type and then filtered.

**Looked at.** The loader is not reachable from `econ` yet (T4 builds the run's modules from the packs and T5
prints the code packs), so the look was through the public loader API over all five stand-in pack folders,
printing what each load produced: the stand-in mod tier=L with its eight modules and their versions and
dependencies (`testmod:widgets 1.0.0`, `testmod:mod 2.1.0 depends=[diag:load]`, `testmod:nights 4.2.0
depends=[engine:core-load]`, …); the authority mod tier=A with `authority:climate` and `authority:thaw`; the
no-declaration mod refused `AssemblyDeclaresNoModule`; the bad-declaration mod refused
`DeclaredModuleUnusable` with all three faults in one message; the presentation mod refused
`AssemblyNotStampedWithTier`. Each refusal carried its pack ID and the assembly's path inside the pack.

**Fixtures.** The stand-in mod gained a declaration and `UndeclaredModule`; nothing else about it changed.
`testmods/TestMod.NoDeclaration` and `testmods/TestMod.BadDeclaration` are new one-fault fixtures.
`TestMod.Presentation` is the no-stamp fixture rather than a sixth project: it is the genuine case, a
presentation assembly a manifest might call simulation, and the solution builds it anyway. The test project
copies all five into a pack folder each through one `ModInAPackFolder` item list; none is referenced, so no
test knows a mod's type at compile time.

Notes for review, with reasons:
- `src/Economicon.Mods/PackCode.cs` three `UnconditionalSuppressMessage` lines (IL2026 on the load, IL2070 on
  reading a declared type's constructor, IL2067 on `Activator.CreateInstance`): a type declared by an assembly
  loaded at run time was never seen by a trimmer, and the one trimmed build the engine ships refuses mod code
  before any of this (T1's record has the full reasoning).
- `.github/macos-gate.slnf`: the two new fixture projects must build on the macOS lane like every other test
  mod; appended, nothing removed.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `DeclaredModulesAttribute`, the new public surface a
  mod writes against.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares the three new `ContentErrorKind` members.
- `src/Economicon.Mods/PublicAPI.Unshipped.txt`: `PackAssemblyResult` gained `Tier` and `Modules` and lost
  `TypeNamed`.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the list of simulation assemblies held
  apart from presentation gained the two new fixtures; that test exists so a simulation assembly added later
  cannot go unchecked, and these two are simulation assemblies.

Follow-ups: a declared module type that is nested or generic is caught only if it happens to have no
parameterless constructor; nothing in the repo declares one, and T7 is where the refusal kinds are enumerated.
`DeclaredModulesAttribute` lives in `Economicon.Sim` beside `IModule`; if a later goal splits the module API
out, it moves with it.

## 2026-12-22 - T3: pack.json names the assemblies a pack carries

`pack.json` now reads an `assemblies` field: a flat array whose entries are
`{ "path": "<path inside the pack>", "runs": "simulation" | "presentation" }`, both fields required. It reads
through the position-keeping reader, so every entry keeps its own line and column, and the order written is
the order kept (`PackAssembly(string Path, PackAssemblyRuns Runs, ContentLocation Where)`, mirroring
`PackDependency`). Reading lives in a new `PackManifest.Assemblies.cs`; the canonical writer writes the array
after `carriesCode`; `econ content validate` lists it per pack in JSON and on the text line as
`code:<path>@<runs>,...`.

Faults, each with a test: `code-with-no-assembly-named` (new kind 65) when `carriesCode` is true and nothing
is named, at the line `carriesCode` was written on; `assembly-named-without-code` (new kind 66) when an
assembly is named without `carriesCode`, at the first entry's line; `path-not-inside-pack` for an absolute
path, a drive path, a rooted path, `..`, a backslash or an empty path; `file-not-in-pack` when the pack holds
no file there (checked in `ReadFrom`, by binary search over `ContentPack.Files`, which is in ordinal order);
and the shape faults (missing `path`, missing `runs`, an unknown `runs` word, an unknown entry field, wrong
types).

**Evidence:** `scripts/check.ps1` green in 43.4s (build 13.8s, fast tests 32.8s, guard 2.6s).
`PackManifestTests` 83/83, `tests/Economicon.Content.Tests --filter "CanonicalContentTests|ContentErrorTests|PackManifestTests"`
100/100, `ContentCommandTests` 51/51. Key tests: `Read_APackCarryingCode_ReadsTheAssembliesItNames`,
`Read_CarriesCodeWithNoAssemblyNamed_IsAFaultAtTheFieldsLine`,
`Read_AnAssemblyNamedWithoutCarriesCode_IsAFaultAtTheEntrysLine`,
`ReadFrom_AnAssemblyThePackDoesNotHold_IsAFaultNamingThePath`,
`Of_APackNamingTheAssembliesItCarries_WritesAManifestThatReadsBackToTheSameAssemblies`.

**Looked at it through the CLI:** `econ content validate testmods/packs/testpack-base-game testmods/packs/testpack-mod-sorting-last --json`
reports `"ok":true` with the mod's one assembly listed as `code/testpack.z-mod.dll` / `simulation`; the text
form prints `2 testpack.z-mod 0.3.1 follows-dependency testpack.base code:code/testpack.z-mod.dll@simulation needs:testpack.base`.
A hand-made pack saying `carriesCode: true` with nothing named gave
`{"stage":"reading","kind":"code-with-no-assembly-named","pack":"badpack","path":"pack.json","line":5,"column":3,...}`,
so the fault names the pack, the file and the line a player would look at.

### Decision: how a manifest names the assemblies a pack carries (T3, 2026-12-22)
**Options:**
- *Scan a folder for DLLs* (RimWorld: `About.xml` never names a DLL; "The `Assemblies` folder can be used to
  add custom code to RimWorld... Properly compiled assemblies will be automatically loaded"). Ruled out by the
  goal's *No scanning* item and design §4.6, and it gives no place to mark presentation code.
- *Group by side* (Fabric: `fabric.mod.json` keys `entrypoints` by side and has a mod-level `environment` of
  `*`/`client`/`server`; nested jars are `"jars": [{ "file": "..." }]`). Loses the written order across groups,
  which is the load order, and needs an extra fault for a path listed in both groups.
- *A flat list, each entry marked* (chosen). Mirrors `dependencies`, which this reader already handles the same
  way; every entry keeps its own line, so a fault points at the entry; written order is load order.
**Sources:** https://wiki.fabricmc.net/documentation:fabric_mod_json_spec,
https://rimworldwiki.com/wiki/Modding_Tutorials/About.xml, https://rimworldwiki.com/wiki/Modding_Tutorials/Assemblies
(both opened this session).
**Chosen:** the flat marked list. Both fields are required: no shorthand string form and no default mark, so a
typo in `runs` is a fault rather than presentation code silently loaded into the simulation.

Chose two new error kinds (`code-with-no-assembly-named`, `assembly-named-without-code`) over reusing
`MissingField`/`UnknownField`: the fault is the two fields disagreeing, not one field being absent, and a mod
screen wants to say which. Path faults reuse the existing `PathNotInsidePack` and `FileNotInPack` rather than
new kinds, because they mean exactly what they already mean elsewhere.

**Notes for review, with reasons:**
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: 22 declarations for the new public surface
  (`PackAssembly`, `PackAssemblyRuns`, `PackManifest.Assemblies` and the widened constructor) - a manifest
  field a host and a mod screen read has to be public.
- `tests/Economicon.Cli.Tests/ContentValidate.SampleBasePack.Json.verified.txt` and
  `SampleDataMod.ValidateJson.verified.txt`: re-recorded, one line each. The only change is an
  `"assemblies":[]` per listed pack, which is the field this task adds; neither sample pack carries code. The
  canonical-form goldens did not change, because no pack whose canonical form is pinned carries code.
- `testmods/packs/testpack-mod-sorting-last/pack.json` now names the assembly it already held. It is the only
  committed pack that says `carriesCode: true`, and the agreement rule (itself an acceptance item) makes a
  manifest that says it carries code and names nothing a fault. Every other committed pack loads unchanged
  with no new field, which `CommittedPackTests` proves.
- `src/Economicon.Content/PackManifest.Reading.cs` grew past the 400-line guard limit, so the assembly reading
  moved to `src/Economicon.Content/PackManifest.Assemblies.cs` (a new file of the same partial class); the
  reading file is back to 363 lines. No behavior moved with it.

A9 applies to paths: the reader keeps a string's escapes as written, so a manifest writing `"bin\\Mod.dll"`
is a `path-not-inside-pack` fault that quotes the two-character sequence back as written. That is what the
pack author typed, so the message still points at the typo.

Follow-ups: the same path named twice in one manifest is not yet a fault (T7 enumerates the duplicate-ID
refusals and is the natural place for it); `PackListing` spells the two `runs` words again rather than sharing
`PackManifest.NameOf`, which is internal to `Economicon.Content` - if a third writer of those words appears,
make one of them public.

## 2026-12-22 - T4: a run's modules come from the packs, in load order

`Economicon.Mods` gained `PackModules.Of(PackSet)`: for each open pack, in the resolved load order, it loads
every assembly marked `simulation` through that pack's own `PackCode` context and gives back
`PackModule(string Pack, NamespacedId Id, Func<IModule> New)` per declared maker, in pack order and then in
the order the assembly's `[assembly: DeclaredModules(...)]` line names them. `PackSet` gained a public
`Opened` property (the open `ContentPack`s in load order, empty when the set has faults), because loading a
pack's code needs the open pack, not just its manifest.

Two packs whose code declares one module ID are refused with one `duplicate-module-id` fault (new kind 67)
per twice-claimed ID, naming the first pack in `Where` and the second in `Also`, and `Modules` is then empty,
so nothing of a world is built. Faulting is two-step, as in `PackSet`: load faults come back alone, and the
duplicate check runs only when every assembly loaded.

`econ run` now builds the run's catalog from the host's modules and the packs': `ScenarioCode.AddedTo` opens
the scenario's packs, loads their code and hands the makers to the new `ModuleCatalog.With`, before
`RefuseWhatItHasNot` and before any run folder exists. A pack module whose ID the host's catalog already has
is refused as a `duplicate-module-id` content fault naming the pack, instead of escaping `new ModuleCatalog`
as an unhandled `ArgumentException` - a crash on mod input, which the moddability rule forbids. (T7's rule
that a module ID must sit under the pack's own ID makes that unreachable from a well-formed pack; the refusal
stays, because the engine never trusts a pack's code to be well-formed.)

**Evidence:** `scripts/check.ps1` green in 123.3s (build 62.9s, fast tests 50.1s, guard 10.2s; the fast-test
time limit was not judged, because other programs were using 30% of this PC). `PackModulesTests` 6/6,
`Economicon.Mods.Tests` 19/19, `PackSetTests` 26/26, `EngineSourcesNameNoModTests` 6/6,
`ScenarioModPackTests` 3/3. Key tests: `Of_ThreePacksWhoseDependencyOrderDiffersFromTheOrderHandedIn_GivesTheModulesInLoadOrder`,
`Of_TheSamePacksTwice_GivesTheSameModulesInTheSameOrder`,
`Of_TwoPacksWhoseCodeDeclaresOneModuleId_IsRefused_NamingBothPacks`,
`Run_WithAScenarioWhosePackCarriesItsModule_ExitsZero_AndTheRunsModuleListNamesThatModule`,
`Run_WithItsModuleFromAPack_EndsAtTheStateHashOfTheSameModuleCompiledIn`,
`Run_WithAPackBringingAModuleTheProgramAlreadyHas_IsRefused_NamingThePack`,
`TheLoadersOwnSources_NameTheStandInModNowhere`.

**Looked at it through the CLI:** a hand-made folder pack (`pack.json` with `carriesCode: true` and one
`simulation` assembly, the stand-in mod's built DLL copied in as `code/mod.dll`) and a scenario naming it in
`packs` and `testmod:dispatch-desk` in `modules`. `econ run` printed
`Ran 'test:dispatch-from-a-pack': 4 of 4 ticks of 2 systems, seed 7. Pass.` and
`World built from 1 pack: carrier 1.0.0`, and the run folder's `report.json` has
`scenario.modules == ["testmod:dispatch-desk"]` with the last hash-trail entry at tick 3. `econ`'s own catalog
(`ModuleCatalog.OfTheEngine`) holds no such module, so the module, its two systems and its commands can only
have come from the pack.

### Decision: where a run loads the code its packs carry (T4, 2026-12-22)
**Options:**
- *One pack-set open serving both code and content.* Cheapest: a folder is opened once and the modules and the
  defs come from the same `PackSet`. It does not work as the code stands, because the content read needs the
  def types, the def types come from the modules, and the modules come from the code in those packs. The
  `PackSet` would have to hand its open packs out mid-read, which puts the loading order (code, then defs)
  into `PackSet` itself, where neither `Economicon.Content` nor a game host can see it.
- *A second open for the code, before the content read* (chosen). `ScenarioCode.AddedTo` opens the scenario's
  packs, loads their simulation assemblies, disposes the set, and the existing content read then opens the
  same folders again for the defs. The cost is reading each pack's file list twice at load.
**Sources:** the experiment above - the CLI run over a real folder pack, 4 ticks, start to finish, including
both opens. `PackSet.Open` reads manifests and file lists only (`src/Economicon.Content/PackSet.cs`), so the
second open costs a directory walk per pack, not a parse of any content.
**Chosen:** the second open. It keeps the cycle out of `Economicon.Content` entirely: the host decides that
code comes before defs, which is the host's business, and both opens happen at load with no world in
existence. If a measurement ever shows the double walk mattering for a large pack list, one open can serve
both without changing any of this task's public surface.

Routine choices, each one line: the module's ID comes from making one instance, over trusting a word in the
manifest, because the manifest's claim could contradict the code and `ModuleCatalog` already makes an instance
to learn an ID. Only `simulation` assemblies load in this task, over loading everything, because a
presentation assembly carries no tier stamp and has nothing to declare to a run (T5 reports what it skipped).
Host modules go first in `ModuleCatalog.With` and pack modules after, over interleaving, because a module is
looked up by ID and the scenario's own `modules` list fixes the order a run builds them in. The hash test uses
the declared `testmod:dispatch-desk`, over `testmod:stockroom`, because a declared module must have a
parameterless constructor and the stockroom one takes an argument (the stand-in mod was not touched). The
run's "own module list" in acceptance 2 is read as the report's `scenario.modules`, because the report has no
world-module list; the real proof is the run passing its dispatch assertions with an empty host catalog.
`RunCommand.Run` was split into `Run` and `TheRunOf`, with the peered-run refusals extracted into
`WhatAPeeredRunCannotAlsoBeAskedFor`, to stay inside the 50-line method limit; no message changed.

**Notes for review, with reasons:**
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `PackSet.Opened.get` and
  `ContentErrorKind.DuplicateModuleId = 67`. Loading a pack's code needs the open pack, and the host reports
  the new fault kind like any other.
- `src/Economicon.Mods/PublicAPI.Unshipped.txt`: the `PackModule` and `PackModules` surface. This is the call
  a host (and a game) makes to turn resolved packs into modules, so it has to be public.

Follow-ups: one pack-set open could serve both the code and the content read (see the decision above); T5 is
where a presentation assembly that was skipped gets reported; `ScenarioCode` refuses a pack module colliding
with a host module ID at the manifest's line 0, because a module ID is declared in code and no file position
exists for it - a code-declared fault may deserve a location shape of its own if more of them appear.

## 2026-12-22 - T5: the code packs listed before their code runs, and the presentation left unread

**What changed.** `LoadedCode.Of(PackSet, without)` is the listing stage of the loader: it loads each code
pack's simulation assemblies, reads the tier off the `[SimAssembly]` stamp and records every assembly as
`CodeAssembly(Path, Runs, Tier, Skipped)` under `CodePack(Id, Version, Assemblies)`, without resolving any
`[DeclaredModules]` declaration. `PackCode` is split in two for this: `Load` gets the assembly and its tier,
`Declared(PackAssemblyResult)` resolves the declaration, and `PackModules.Of(LoadedCode)` is the second stage a
host calls once the player has seen the list. A presentation assembly is listed with `Tier` null, `Loaded`
false and the reason it was left alone, and its file is never opened. `ScenarioCode` now goes through both
stages, so `econ run` loads the simulation assemblies only.

`econ content code <pack>... [--json]` prints that listing: each code pack with its version, and under it one
line per assembly with its path, the half it runs in and either its tier or why it was skipped, bounded and
paged by `--skip`/`--limit` like the pack listing (`CodeListing`, `CodePackListed`, `CodeAssemblyListed`,
`ContentCommand.Code.cs`). It is the one verb of the tool that loads a pack's code.

The run report's `run.codeLoadNanoseconds` says what reading the packs' code cost: `ScenarioCode.AddedTo`
returns `ScenarioModules(Catalog, LoadNanoseconds)`, measured around the whole read and zero for a scenario
that names no pack, and `RunCommand` carries it to `ScenarioRun.Start` and `RunReport.Opened`. No budget
stands over it (goal.md, *Performance*); it is load time, once, before the first tick.
`docs/formats/report-file.md` documents the field; `formatVersion` stays 1, because the field is additive.

**Evidence.** `GREEN in 118.8s` (build 39.6s, fast tests 73.8s, guard scan 5.5s; the fast-test time limit was
not judged, other programs used 58% of this PC). Key tests: `LoadedCodeTests` (six, among them
`Of_APackCarryingAModAndItsScreens_ListsBoth_WithoutOpeningThePresentationFile` and the `without` case, which
asserts on the file never being opened rather than on a flag), `PackCodeTests.Declared_*`,
`ContentCodeTests` (five, covering the JSON shape, paging, the text lines, a set carrying no code and the
usage error) and
`ScenarioModPackTests.Run_WithItsModuleFromAPack_ReportsWhatLoadingThatCodeCost_AndNoneWhereNoPackCarriesIt`.

**Looked at.** Built a pack in `tmp/t5/carrier` carrying the stand-in mod's assembly twice, once as
`code/mod.dll@simulation` and once as `code/screens.dll@presentation`, and ran `econ content code` on it both
ways. The JSON shows `"tier":"L","loaded":true,"skipped":null` for the simulation half and
`"tier":null,"loaded":false` with the skip reason for the presentation half - a null tier is the proof the
file was never read, since the same bytes report `L` when they are. The text output reads `1 code pack`, then
`1 carrier 1.0.0` with one line per assembly. `econ content validate` over the same pack still prints the pack
line with both assemblies and no fault.

**Decisions.** The code listing is a verb of its own (`econ content code`), not part of `validate`: see
questions.md A2. Chose a trailing optional `codeLoadNanoseconds = 0` on `ScenarioRun.Start` over threading it
through every caller, because the sweep, serve and suite callers load no pack code and twelve tests call
`Start` directly. Chose `AddedCost.NanosecondsOf(time.GetElapsedTime(started))` over a stopwatch, because the
run already takes its time from the injected `TimeProvider`, which is what lets the test assert on the number.
`ContentCommand.cs` reached 428 lines (limit 400), so the code and rules halves moved into
`ContentCommand.Code.cs` and `ContentCommand.Rules.cs` beside `ContentCommand.Ids.cs`, which was split out for
the same reason; no behavior changed.

**Notes for review, with reasons:**
- `src/Economicon.Mods/PublicAPI.Unshipped.txt`: regenerated for the listing stage (`LoadedCode`, `CodePack`,
  `CodeAssembly`, `PackModuleDeclaration`, `PackCode.Load`/`Declared`, `PackModules.Of(LoadedCode)`). A host
  shows the list before the code runs, so all of it has to be public.
- `tests/Economicon.Mods.Tests/PackCodeTests.cs`: its `Load_*` tests are renamed `Declared_*`. They test the
  same behavior, which is now the second stage's; the guard reports them as renamed tests.

Follow-ups: `econ content code` loads the code of every pack in the set, with no way to leave one out from the
command line, because no caller needs it yet - `LoadedCode.Of` takes `without` and the host API has it; a
non-program file in a code pack still throws `BadImageFormatException` out of the listing stage, which is
T7's work and is why `validate` does not load code.

## 2026-12-22 - T6: a pack built on a pack it declares, and private libraries kept apart

Every pack's code now loads into a set of contexts that stands for the whole run, so a pack can name the types
of a pack it declared a dependency on and still keep the library it ships to itself. New:
`src/Economicon.Mods/PackCodeSet.cs` (the run's contexts side by side: which pack lends which file, and
whether a reference was declared) and `src/Economicon.Mods/PackAssemblies.cs` (one pack's load context, moved
out of `PackCode` and given a by-path cache so one file's bytes are never loaded twice).
`LoadedCode.Of` builds one set per run and hands it to each `PackCode`; `PackCode.Load` now asks the set, after
the tier stamp and before any of the pack's code runs, whether the assembly is built on a pack the manifest
never named, and refuses with the new `ContentErrorKind.CodeFromAnUndeclaredPack`, which carries both pack IDs
and the lending pack's file in `Also`.

Five stand-in projects under `testmods/`, reached only as bytes from pack folders:
`TestMod.Shelf` (a module type another mod extends), `TestMod.WideShelf` (extends it), `TestLibrary.One` and
`TestLibrary.Two` (two builds of one `TestLibrary.dll` at versions 1 and 2, no engine reference, no tier), and
`TestMod.NeedsLibrary` (built against the library, reporting the version it actually got). The mods are staged
into pack folders by the existing test target; the two library builds go to `libraries/one` and `libraries/two`
beside the tests by a new target, so a test copies one build into a pack folder and the other into another.

**Evidence.** `scripts/check.ps1` GREEN in 130.5s (build ok, fast tests ok, guard scan ok). New tests, all
passing: `PacksBuiltOnPacksTests.Of_APackNamingTypesOfThePackItDependsOn_GivesBothPacksOneType` (the widened
shelf's base type is the same `Type` object as the shelf pack's own module type),
`Of_APackUsingAnotherPacksAssemblyItNeverDeclared_RefusesNamingBothPacksAndTheFile`, and
`Of_TwoPacksCarryingTheirOwnBuildOfOneLibrary_GivesEachPackItsOwnVersion` (module versions 1.0.0 and 2.0.0,
read out of each pack's own copy of the library).

**Looked at it.** Built four pack folders by hand under `tmp/t6/` from the staged builds and ran the CLI over
them. `econ content code <wideshelf> <shelf> --json` with the dependency declared: `"ok":true`, both packs
listed, tier `L`, `"loaded":true`, exit 0. The same two packs with the dependency taken out of the manifest:
`"ok":false`, one fault, `"kind":"code-from-an-undeclared-pack"`, `"pack":"testwideshelf"`,
`"path":"code/TestMod.WideShelf.dll"`, `"also"` the shelf pack and its file, `"ids":["testwideshelf",
"testshelf"]`, no code listed, exit 1. The two packs carrying different builds of one library: `"ok":true`,
both loaded, exit 0.

### Decision: how a pack reaches another pack's assembly without the two becoming one (T6, 2026-12-22)
**Options:** (a) one load context for every pack that declared something, which makes a shared type identical
for free but also makes two packs' private libraries collide: the first build of `TestLibrary.dll` wins and the
second pack silently runs against code it was not built on. (b) a context per pack, `Load` returning null so
the default (host) context answers first, plus a `Resolving` handler that serves the asking pack's own file
first and otherwise the file out of the context of the pack that carries it. The lending pack's own context
holds the assembly, so a declared type is one `Type` in both packs, while a library each pack ships stays that
pack's own.
**Sources:** a spike I ran in this session over two packs each shipping `Shelf.dll` at a different version
(`tmp/t6/spike`), printing every resolution: `Load() asked for System.Runtime` went to the default context and
`Resolving` never fired for it, so the host's assemblies always win and a pack cannot shadow the engine; both
packs' mods reported their own version ("the mod says: one" / "the mod says: two"); a `Resolving` handler that
returns a different version than the name asked for is accepted by the runtime, which is what makes two builds
of one name possible at all.
**Chosen:** (b). It is the only one of the two that satisfies both halves of the task, and it keeps the
isolation the goal is about: a pack's code can only reach what its own context will serve it.

**Notes for review, with reasons:**
- `src/Economicon.Mods/PackCodeSet.cs:98`: `UnconditionalSuppressMessage` over `IL2026` for
  `Assembly.GetReferencedAssemblies()`. Only assemblies this set loaded itself are asked, and those come from
  a pack's bytes at run time, never from the build, so nothing about them is trimmable; the one trimmed build
  the engine ships is the native one, which refuses a pack carrying code before this is reached.
- `src/Economicon.Mods/PackAssemblies.cs:88`: the `IL2026` suppression over `LoadFromStream`, moved
  unchanged out of `PackCode` with the rest of the context (same reason as T1's).
- `.github/macos-gate.slnf`: the five new `testmods/` projects added, so the macOS gate builds the same
  solution the local gate does.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: one line for `ContentErrorKind.CodeFromAnUndeclaredPack`.
  The kind is part of the public fault surface a host reports.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the three new tiered stand-in mods added
  to the list of projects held apart from presentation. That list is deliberately exhaustive so a simulation
  assembly added later cannot go unchecked; a new sim test mod belongs in it.

Follow-ups: a dependency is honoured one step deep only, not transitively (questions.md A3); a non-program
file carried as a pack's private library still lets `BadImageFormatException` out, the same gap the listing
stage has, which is T7's work.

## 2026-12-22 - T7: every refusal names its pack and its file, and builds no world

Every way the loader can refuse a pack is now one `ContentError` with a pack and a file, and three refusals
that had no fault at all got one.

- Four new kinds in `ContentErrorKind`: `FileIsNotAnAssembly` (the runtime refuses the bytes),
  `ModuleIdOutsideItsPack`, `ModuleThrewWhenMade` and `CodeNeedsAMissingMember`.
- `PackCode.Load` catches the runtime's `BadImageFormatException` around `context.Take` and reports it as
  `FileIsNotAnAssembly`, keeping the runtime's own sentence ("Bad IL format.") as the cause. Truncated bytes,
  a source file under a built file's name and a real zip all arrive here.
- `PackModules.ModulesOf` holds a boundary around a mod's first lines: `declaration.New()` **and** asking the
  made module its `Id`. Either throwing is that pack's fault, reported with the pack, the file and the module
  named, and the cause's type and message kept. `CouldNotBeMade` unwraps `TargetInvocationException` and
  splits the kind: a missing member, type, file or bad image is `CodeNeedsAMissingMember` ("needs something
  this run does not have"), anything else is `ModuleThrewWhenMade`. That closed T6's follow-up: a pack
  shipping a text file under its private library's name used to let `BadImageFormatException` out of
  `PackModules.Of`, because the module's `Id` getter reached the library outside the old boundary.
- A module whose ID is not under its own pack's ID is refused naming the ID it would have had to be
  (`'<pack>:<name>'`). These are gathered, not returned at once, so a duplicate ID is still reported first.
- `src/Economicon.Mods/DeclaredModule.cs`: a declaration now carries the declared type's name beside the way
  to make it, so a module that cannot be made can be named in the fault.

Evidence:
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 107.3s` (an earlier run was red only on the two
  quality fixtures that list the stand-in projects; see the reasons below).
- `dotnet test tests/Economicon.Mods.Tests`: 51/51 in 541 ms. Key tests:
  `PackCodeTests.Load_AFileThatIsNotAnAssembly_RefusesNamingThePackAndTheFile` (three cases),
  `PackModulesTests.Of_APackWhoseModuleThrowsWhenMade_RefusesNamingThePackTheFileAndTheModule`,
  `PackModulesTests.Of_APackWhoseModuleNeedsAMemberItsLibraryHasDropped_RefusesSayingWhatIsMissing`,
  `PacksBuiltOnPacksTests.Of_APackWhoseLibraryIsNotAnAssembly_RefusesNamingThePackAndWhatWentWrong`,
  `LoaderRefusalsTests.EveryRefusalOfTheLoader_NamesItsKindThePackAndTheFile` (12 staged refusals) and its
  guard `TheLoadersSource_NamesNoRefusalKindWithoutAScenarioHere`.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ScenarioModPack"`: 5/5.
  `Run_WithOneBrokenCodePackBesideAGoodOne_IsRefused_NamingTheBrokenPackAndBuildingNoWorld` is acceptance 4.
- Looked at it: a scratch set with a good pack and a broken one run through
  `dotnet run --project src/Economicon.Cli -- run <scenario> --runs <dir> --threads 1` printed
  `Cannot run '...': the packs it names hold 1 fault, so no world was built.` and
  `reading brokenmod/code/mod.dll: file-is-not-an-assembly: this file is not a .NET assembly the runtime can
  load: Bad IL format.`, exit 1, and the runs folder stayed empty. The good pack is not named in the fault.

Decisions (all routine, one line each):
- Stood in for "an engine member the mod needs and this engine lacks" with the two `TestLibrary` builds the
  repo already has: `TestLibrary.One` gained a member, and `TestMod.NeedsWithdrawn` is compiled against it
  while the pack ships build two, which has no such member. Chose that over publishing a second engine build
  (minutes of gate time, and the engine itself would have to change) because the mechanism under test is the
  runtime failing to resolve a member, which is the same either way.
- A test that enumerates the refusal kinds can only prove it covers them all by reading the loader's source,
  so `LoaderRefusalsTests` scans `src/Economicon.Mods/*.cs` for `ContentErrorKind.<name>` and asserts that set
  is a subset of the staged scenarios. Proved the guard by deleting one case: it failed naming
  `ModuleThrewWhenMade`. Chose a source scan over a hand-kept list because a hand-kept list is exactly what
  would go stale.

Notes for review, with reasons (this task's additions):
- `src/Economicon.Content/PublicAPI.Unshipped.txt`, `src/Economicon.Mods/PublicAPI.{Shipped,Unshipped}.txt`,
  `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the four new fault kinds, `DeclaredModule`, and
  `PackModuleDeclaration.Modules` retyped to it. All are part of the public fault and loader surface.
- `.github/macos-gate.slnf` and `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the two new
  stand-in mods (`TestMod.Throws`, `TestMod.NeedsWithdrawn`) registered, so the macOS gate builds the same
  solution as the local gate and the exhaustive list of projects held apart from presentation stays complete.
  Both fixtures were red on exactly this until they were added.
- `Economicon.slnx` and `tests/Economicon.Mods.Tests/Economicon.Mods.Tests.csproj`: the same two projects.
- The stand-in packs' IDs were renamed to match the module IDs their code reports (`authority`, `testmod`,
  and `carrier` to `testmod` in the CLI tests), because a module ID outside its pack's ID is now a refusal and
  those stand-ins were relying on it being allowed.

Follow-ups: the fault for a private library the runtime refuses names the pack and the asking mod's file, not
the library's own path, because the resolve handler cannot report a fault - only throw; naming the library
would mean carrying the attempted path out of `PackCodeSet.Lend`.

## 2026-12-22 - T8: one place loads code, a loaded system costs nothing per tick, and the docs say so

Three checks and one document, no engine code changed.

- `tests/Economicon.Quality.Tests/AssemblyLoadingStaysInTheLoaderTests.cs`: scans every `src/<project>` but
  `Economicon.Mods` for the ten ways the runtime loads assemblies (`AssemblyLoadContext`, `Assembly.Load`,
  `ReflectionOnlyLoad`, `UnsafeLoadFrom`, `AppDomain.CurrentDomain`, `LoadFromStream(`,
  `LoadFromAssemblyPath(`, `LoadFromAssemblyName(`, `LoadFromNativeImagePath(`, `LoadUnmanagedDllFromPath(`)
  and expects none, with a companion test that expects the loader's own sources to match, so the search
  cannot silently stop finding anything. Acceptance 1.
- `tests/Economicon.Mods.Tests/LoadedSystemAllocationTests.cs`: builds a pack folder, loads
  `testmod:workshop-floor` through `LoadedCode.Of` and `PackModules.Of`, puts the loaded system in a real
  world's schedule and asserts 0 bytes over 10,000 ticks after 100 warm-up ticks. Acceptance 2.
- `docs/formats/pack-code.md`: what a pack declares to carry code, what the assembly itself must say, what the
  loader does and in what order, what a host can see before any code runs, and the full table of refusals -
  opening with "Mod code is not sandboxed": it runs with the game's permissions, with no sandbox, no
  permission list and no restricted API surface (design section 7.1). Acceptance 3.

Evidence:
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 51.2s (build 10.5s, fast tests 36.6s, guard scan 4.1s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 2,601.4s (build 52.4s, all tests 2,529.2s, guard
  scan 19.8s), exit 0. Acceptance 4, first half.
- `dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true -o tmp/econ-aot` (the CI recipe
  at `.github/workflows/ci.yml:261` with this PC's runtime id): exit 0, `econ.exe` produced, no trim or AOT
  warning. Output folder deleted afterwards. Acceptance 4, second half.
- `git diff c6429af8~1..HEAD | grep "^+.*\(SuppressMessage\|pragma warning\|NoWarn\)"`: empty. The four
  `[UnconditionalSuppressMessage]` lines in the repo are all inside `src/Economicon.Mods` and all predate this
  task. Acceptance 4, third clause.
- Red-proofs. Acceptance 1: a scratch `src/Economicon.Core/ScratchProbe.cs` using `AssemblyLoadContext.Default`
  made the first test fail, listing the four real loader lines by file and line; pointing the companion test at
  `Economicon.FloatMath` made it fail with "Expected: not <empty>". Acceptance 2: `GC.KeepAlive(new long[1]);`
  inside `FloorModule.Heating.Run` made the allocation test fail with "Expected: 0 / But was: 320000" (32 bytes
  x 10,000 ticks). All three probes reverted; both fixtures green afterwards (2/2 in 197 ms, 1/1 in 353 ms).
- Looked at it: a scratch pack set run through `dotnet run --project src/Economicon.Cli -- content code <dir>`
  printed `1 code pack / 1 testmod 1.0.0 / code/TestMod.dll@simulation L loaded / no faults` for a good pack and
  `0 code packs / 1 fault / reading brokenmod/code/BrokenMod.dll: file-is-not-an-assembly: ...` for a broken
  one, with the same shape under `--json`. Both outputs are quoted in the document, which is how a modder
  checks their own pack.

Decisions (all routine, one line each):
- The architecture test reads source text rather than IL, because the rule is about which project may name
  these members at all, and `EngineSourcesNameNoModTests` in the same project already works that way.
- Chose `FloorModule` (`testmod:workshop-floor`) for the allocation test over the orders, dispatch, catalogue
  and till modules: it needs no defs, tunables or module dependencies, so the test measures the loaded
  system's tick and nothing else.
- Put the allocation test in `Economicon.Mods.Tests` with a small private `WorldUnderTest` rather than in
  `Economicon.Sim.Tests`, whose `WorldHost` is internal to that project; the loader is what is under test.
- Used `TimeProvider.System` rather than copying `FakeTime` into a third test project: the test asserts bytes
  and tick count, not times.
- Wrote the docs as a new `docs/formats/pack-code.md` rather than extending design section 7.1, which already
  states the policy: `docs/formats/` is where per-format, modder-facing docs live.

Notes for review, with reasons (this task's additions): none. The two changes to
`tests/Economicon.Mods.Tests/Economicon.Mods.Tests.csproj` produced no note, and are here for the record:
`<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>`, because `Allocation.Measure` counts one
thread's bytes exactly and a background collector moves them (the test refuses to run without it); and a
project reference to `src/Economicon.Testing`, which is where `Allocation` lives.

Follow-ups: `CommittedPackTests` scans gitignored folders too, so a scratch pack under `tmp/` turns the fast
check red until it is deleted - it found 13 packs instead of 11 while this task's CLI scratch set existed.

## Adversary round 1 (2026-12-22, commit 6efff247)

Verdict: **FIX FIRST**. Three findings, all accepted; no disagreements.

Findings and how each is routed:

1. **Bug, a task (T9).** A mod shipped as a **zip** pack that carries its own private library crashes instead
   of giving a named fault. `PackCodeSet.Undeclared` skips references the pack carries itself, so a private
   library is never read eagerly: it is resolved lazily through the `Resolving` handler, which calls
   `PackAssemblies.Take` -> `ContentPack.Read` at whatever later moment the mod's code first touches it. But
   `ScenarioCode.WithTheCodeOf` (`src/Economicon.Cli/ScenarioCode.cs:44`) disposes the pack set as soon as the
   modules are made; only `PackModule.Id` is read while the pack is open. `FolderPack` survives by accident
   (empty `Dispose`, a `FileStream` per read); `ZipPack` disposes its archive, so the late read throws
   `ObjectDisposedException`, which `ContentPack.Read` does not catch, and it escapes the handler as
   `FileLoadException` mid-`Register` or mid-tick. Zip packs are first-class everywhere else
   (`PackSet.OpenAs`, `econ content --help`, `docs/formats/scenario-file.md:49,59`) and no test loads code
   from one. This makes goal.md's "a clear message instead of a crash" untrue for an input the goal's own use
   reaches, and breaks *Precise refusals*' "no world built" (the throw lands after the world exists).
2. **Untested behavior a *Done when* item depends on, a task (T10).** *Done when* item 6 ("one engine") is
   right in the code but no test protects it. The only test that stages an engine assembly in a pack writes a
   4-byte stub and locks it with `FileShare.None`, so a loader that *did* prefer the pack's copy still falls
   back to the host's when that read fails. The adversary mutated `PackAssemblies.Load` to prefer the pack's
   own file and the suite stayed green, 52/52.
3. **Goal gap, a task (T11).** T5's acceptance says `econ content` prints the code-pack listing "bounded and
   paged the way the pack listing already is". The pack list is paged, but the `assemblies` array inside each
   pack is not, in `econ content code` and in `econ run --json`'s `packs` block alike. A manifest with 400
   assemblies printed 403 lines / 77,037 JSON bytes under `--limit 1`.

Probes that held (recorded so a later round does not redo them): determinism of module order and of the final
hash across 1, 2 and 8 threads and across a folder and a zip pack of the same scenario; the zero-allocation
tick test (mutation caught, 320,000 bytes); "no scanning" (five mutations each caught); two packs each with
their own version of one private library; both architecture tests non-vacuous; "file never opened" asserted on
the file (the file is deleted after the set opens); suppressions confined to `src/Economicon.Mods`; twelve
staged refusals each naming pack and path.

Notes for review: the adversary judged every line and found none that hides a failure and no process file
touched - the four `[UnconditionalSuppressMessage]` lines (T1/T6), the `PublicAPI` files (T4/T5/T7), the
`macos-gate.slnf` additions (T6/T7) and the two goldens (the new `carriesCode` and `assemblies` fields) each
have their reason above.

Follow-ups this round added (not tasks, nothing in the repo reaches them):
- `PackAssemblies` uses `isCollectible: false` while plan.json T1 says "collectible"; unloading is out of
  scope, so only the plan text is stale. Hot reload would need that flag to become a parameter.
- Only *direct* references are checked for undeclared cross-pack use (assumption A3): a lent private library
  that itself references a third pack goes unchecked.
- `docs/formats/pack-code.md` says the listing shows "every assembly each one brings", but a pack's private
  libraries are not listed; the wording overstates it.
- Duplicate paths in `assemblies` are not refused by the manifest reader; they surface later as
  `duplicate-module-id` faults worded "the code of 'x' and the code of 'x'", naming one pack twice.
- `econ content code` has no `--without`, so the leave-a-pack-out path (A2) is visible through the module API
  only.
- `PackCodeSet.At`/`LenderOf` and `PackAssemblies.FileNamed` are linear scans; 100 code packs listed in 3.7s.
- `PackCode.Declared` would throw `AmbiguousMatchException` on an assembly with two `DeclaredModules`
  attributes (reachable by IL weaving only).
- `samples/SampleBasePack` still compiles its module in, so the shipped sample does not walk the new path.
- `PackAssemblies._taken` is an unsynchronized `Dictionary` mutated from the `Resolving` callback; two systems
  of one pack first touching two private libraries on different worker threads could race. Same root cause as
  finding 1; T9's eager read removes it.

Full gate this session: `pwsh -NoProfile -File scripts/check.ps1 -Full` came back **RED in 1,715.8s** (build
ok 101.0s, all tests FAIL 1,608.5s, guard scan ok 6.3s). Every failure is the same pre-existing 2-minute cap
on a nested `dotnet build --configuration Release` in `Economicon.Cli.BaseBuildCache` and in
`Economicon.Quality.Tests`, hit because the owner's game and the adversary's own build were on the machine at
once; neither `BaseBuildCache.cs` nor its tests are touched by this goal, and the adversary ran
`BaseBuildCacheTests` in isolation in Release to 8/8 green. The fast check on a clean worktree at this head is
GREEN in 110.1s. The same gate was GREEN in 2,601.4s at T8 on a quieter machine. CI on the branch head is the
tiebreak and is still running.

## 2026-12-22 - T9: a zip pack's private library loads for the life of its code

The first of the three problems the final review found. A pack's private library was read lazily, from the
`Resolving` callback, which fires the first time the code *uses* a type out of that library. A host closes its
packs as soon as its modules are made (`src/Economicon.Cli/ScenarioCode.cs`), so for a zip pack the file was
gone by then and the load failed with `The object has already been disposed`; a folder pack happened to work
because the folder is still on disk, which is why no test had caught it.

What changed:
- `PackCodeSet.CannotBeBuiltOn` now walks an assembly's references transitively and resolves each through the
  pack's own context *while the pack is open*, so every private library a pack's code is built on is read and
  loaded before the pack closes. The walk is breadth-first over references in order, each assembly once, so a
  run reports the same fault on every machine.
- `ContentPack.Read` after `Dispose` answers with a fault instead of throwing (acceptance 4): the two pack
  shapes used to behave differently here - a folder pack read the file as if the pack were still there, a zip
  pack threw out of its closed archive - and both are the same host mistake.
- `PackAssemblies`'s record of what it has taken is guarded by a `Lock` (acceptance 5). The follow-up written
  at T8 guessed that T9's eager read would make the race unreachable; it does not. A mod can call
  `Assembly.Load` at tick time, so the `Resolving` path stays live on the scheduler's worker threads. The test
  below is red without the lock (`ArgumentException` out of `Dictionary.Add`, every run).

Evidence:
- `pwsh -NoProfile -File scripts/check.ps1` - **GREEN in 155.0s** (build 73.6s, fast tests 72.2s, guard 9.2s).
- `Of_APackCarryingAPrivateLibrary_BuildsAWorldOnItsCodeAfterTheSetIsClosed` (folder and zip): makes the
  modules, closes the pack set, then reads `Id`, `Version`, `DependsOn` and builds a world whose shelf is as
  wide as the private library says and ticks three times.
- `Run_WithAZipPackCarryingTheLibraryItsModIsBuiltOn_EndsAtTheStateHashOfTheSamePackAsAFolder`: proven red
  against the pre-fix loader (`git checkout 51f8928f^ -- src/Economicon.Mods/`) with exactly the reported
  fault, then green again.
- `Read_AfterThePackWasClosed_GivesTheSameContentErrorForBothKinds` (Content.Tests): both shapes give the same
  `file-unreadable` error with the pack and the file.
- `Take_WithThreadsFirstTakingTwoOfThePacksFilesAtOnce_LoadsEachFileOnce`: eight threads, two files, eight
  rounds behind a barrier; two assemblies per round.
- Looked at it through the CLI, not only the tests: staged a zip pack carrying `code/mod.dll` and
  `code/TestLibrary.dll` by hand and ran `econ run <scenario> --json` over it - `"pass":true`, 4 ticks, 2
  systems, 1 code pack listed with its assembly, 0 errors, 0 failed assertions, the shelf column at 4 on the
  last tick. So the whole path works outside the test harness too.

### Decision: how a pack's bytes stay reachable for the life of its code (T9, 2026-12-22)
**Options:** (a) The loaded code owns the pack set: `LoadedCode` keeps it open and the host disposes it once
the world is gone. Lazy resolution keeps working unchanged, and a pack's files stay available for anything
later (a hash, a reload). It costs a public ownership change (`PackSet` passes to `LoadedCode`, every host
changes), holds an archive handle open for the whole run, and leaves a mod's first use of a library doing file
I/O on a worker thread mid-tick. (b) Read every assembly the pack's code is built on while the pack is open,
and serve later resolutions from what was loaded. No API change, no handle held, no I/O after load; it costs a
reference walk at load and loads a library the code might never have used.
**Sources:** `src/Economicon.Cli/ScenarioCode.cs` (the host closes its packs as soon as the modules are made),
goal.md *Done when* (the bytes are read once and kept so a later goal can hash them),
`docs/design/2026-12-04-engine-design.md` section 5 (no I/O on the tick path), and the experiment in this
session: the pre-fix loader fails the zip scenario with `The object has already been disposed`.
**Chosen:** (b). goal.md already decides the bytes are read once at load, so reading a pack's own libraries at
that same moment is the shape the goal asks for, and the later hashing goal hashes what was read rather than
re-opening a pack. (a) would make the pack set's lifetime part of the public API, which is the expensive thing
to reverse; (b) is reversible - if hot reload ever needs the pack open, the walk stays correct and the set can
be kept open as well. Resolution goes through `context.LoadFromAssemblyName`, not "load every file the pack
carries", so the host still wins for engine assemblies and a pack's staged `Economicon.Sim.dll` is never read.

Reasons for the "Notes for review" lines this session added or moved:
- `src/Economicon.Mods/PackAssemblies.cs:107` - the same trimming suppression as before, moved down by the
  lock field; its reason is in the T1 entry (the one trimmed build the engine ships refuses code packs first).
- `tests/Economicon.Mods.Tests/PacksBuiltOnPacksTests.cs` - the late-library test was renamed and rewritten
  (it used to read the library's own module id; it now builds a world after the set is closed) because T9
  changes exactly that behavior, and the stand-in mod `TestMod.LateLibrary` was rewritten to touch its library
  only in `Register`, which is the only moment that is after the packs close.
- `tests/Economicon.Cli.Tests/PresentationArchitectureTests` expected project list gained
  `TestMod.LateLibrary`: a new stand-in mod project must be listed there.
- The other notes (`macos-gate.slnf`, the PublicAPI files, the two goldens, the three older suppressions) are
  from earlier tasks and have their reasons in those entries.

Follow-ups noticed (not tasks):
- The reference walk reads a private library even when the pack's code never uses it. A pack shipping a large
  library it only sometimes needs pays for it at load. Nothing in the repo ships one.
- `ContentPack.Read` after close is a fault, but `ContentPack.Files` still lists the closed pack's files; a
  host could enumerate a closed pack and get paths that no longer read.

## 2026-12-23 - T10: a real engine assembly beside a mod, and the mod still gets the host's own

The second of the three problems the final review found. *One engine* was proven only against a four-byte stub
named `Economicon.Sim.dll`: a file no runtime could load, so the test could never tell "the host's copy won"
from "the pack's copy was unloadable". The claim the goal makes needs a pack shipping a *real, readable*
engine build.

What changed (tests only; the loader needed no change, which is what the task set out to find out):
- `New_WithRealEngineAssembliesStagedBesideTheMod_BindsTheModuleToTheHostsOwn` stages the host's own builds of
  `Economicon.Sim.dll` and `Economicon.Core.dll` inside the pack beside the mod, loads the mod, makes its first
  declared module, and asserts: the load itself is clean, the made module is the host's own `IModule` (a type
  implements only the interface its own code was built against), its `Id` arrives as the host's `NamespacedId`,
  and - asked the way the runtime asks when it binds one of the mod's references - the pack's own context
  resolves both engine names to the very assembly instances the test is compiled against.
- `Load_AnEngineAssemblyBesideTheMod_NeverOpensThePacksCopy` is the old stub test, renamed and given a real
  staged assembly, with its narrower claim written at the top: it holds the pack's engine file with no sharing
  for the whole load, so it proves the file is never opened - on the file, not on a flag the loader sets - and
  it says in the test that it cannot show which copy won, because a loader that tried the pack's file and fell
  back when the read failed would still pass it. The two sit beside each other and make the two halves of the
  claim.

The assertions are written without reflecting over the loaded type on purpose: `Type.GetInterfaces` and
`Type.GetProperty` off `object.GetType()` are IL2075 errors in this repo, and the only ways to silence that are
a suppression (forbidden to get green) or the trim-safe forms used here - `typeof(IModule).IsAssignableFrom`,
which the loader itself already uses, and `AssemblyLoadContext.LoadFromAssemblyName`, which is the binder's own
question. `Assembly.Location` is likewise IL3000, so the staged files are copied from `AppContext.BaseDirectory`.

**The mutation (acceptance 2), run in this session:** `PackAssemblies.Load` changed from `=> null` to
`=> FileNamed($"{assemblyName.Name}.dll") is { } path ? Take(path) : null`, so a pack's own file beats the
host's. The new test went red at `Assert.That(loaded.Error, Is.Null)` - the mod's load is refused outright with
`AssemblyNotStampedWithTier` on `code/TestMod.dll` ("this assembly carries no tier stamp"), because
`SimAssemblyAttribute` is itself an engine type: once the mod is bound to the pack's `Economicon.Sim`, the
host's `GetCustomAttribute<SimAssemblyAttribute>()` no longer finds the stamp the mod carries. That is exactly
the two-of-every-engine-type fault the goal guards, surfacing at the first place the host reads a mod's
metadata. `Declared_AModBuiltAgainstTheEngine_BindsToTheHostsOwnTypes` and the never-opened test stayed green
under the mutation (no readable copy to prefer, and an unreadable one falls back), which is why the new test
was needed. The mutation was reverted with `git checkout -- src/Economicon.Mods/PackAssemblies.cs`.

Evidence:
- `pwsh -NoProfile -File scripts/check.ps1` - **GREEN in 386.5s** (build 140.3s, fast tests 175.7s, guard
  70.5s; the fast-test time limit was not judged, other programs used 51% of this PC).
- `PackCodeTests` 18/18 green at this head; 1 failed under the mutation, 17 passed.
- Looked at it through the CLI, not only the tests: staged a folder pack `testmod` carrying `code/mod.dll`
  (the stand-in mod) *and* real `code/Economicon.Sim.dll` and `code/Economicon.Core.dll`, and ran
  `econ run <scenario> --json` over it. `"pass":true`, 4 of 4 ticks, 2 systems, 1 code pack listed with its one
  assembly, 0 errors, 0 failed assertions, 4 invariant checks clean. A pack shipping the engine runs exactly as
  one that does not.

Reason for the "Notes for review" line this session added: none. The guard scan reports the same eleven lines
as at T9 and no new one; the renamed test (`Load_AnEngineAssemblyBesideTheMod_TakesTheHostsCopyAndNeverOpensThePacks`
to `..._NeverOpensThePacksCopy`) is renamed because T10 splits its two claims in two, and the half it keeps is
the narrower one its new name states.

Follow-ups noticed (not tasks):
- The staged engine copies are read from the test run's own output folder, so the pack ships the *same* build
  the host runs. A genuinely stale build (an older engine with a member the mod's code no longer has) would
  test the same path harder; building one would mean a second engine build in the test tree, which nothing
  else needs.

## 2026-12-23 - T11: Bound the assemblies a code pack listing prints

The `assemblies` array nested inside each pack of `econ content code --json`, `econ content validate --json`
and the `packs` block of `econ run --json` was unbounded: a manifest naming a hundred assemblies printed all
hundred however small `--limit` was. It is now a page of its own with a total beside it, exactly as a def's
`fields` already is (`FieldListing` inside `DefPrinted`, printed by `ContentCommand.Def.cs`).

What changed:
- `AssemblyListing` (new) and `CodeAssemblyListing` (new): `Total`, `Skipped`, `Limit`, `Shown`, each with a
  static `Of(...)` doing the bounded walk, named and shaped like every other listing this tool prints.
- `PackListed.Assemblies` and `CodePackListed.Assemblies` now hold those listings instead of a bare array;
  `PackListing.Of` and `CodeListing.Of` build them with the same `skipped`/`limit` the outer list uses.
- `WriteCode` prints the counted line over each pack's assemblies and then the page, indented under it.
- `ContentCommand.OneLineOf(PackListed)` writes the page of assemblies on the pack's one line and then a
  `+n` word for the ones it does not name, so that line is bounded too.
- `Counted.Line` gained an overload taking the plural word, because "assemblys" is not a word.

Chose the same `skipped`/`limit` for the nested list as for the outer one over a separate option for it: that
is what `DefPrinted.Fields` already does, it needs no new flag, and `--limit` then bounds the whole answer,
which is what the task asks. Cheap to change later if a per-list limit is ever wanted.

Evidence:
- `pwsh -NoProfile -File scripts/check.ps1` - **GREEN in 324.0s** (build 161.0s, fast tests 140.4s, guard
  22.5s; the fast-test time limit was not judged, other programs used 50% of this PC).
- New tests: `ContentCode_APackNamingMoreAssembliesThanAPageHolds_PagesThemUnderTheirPack`,
  `ContentCode_WithoutJsonAndMoreAssembliesThanAPageHolds_SaysHowManyThePackNamesAndPrintsAPage`,
  `Run_WithJsonOfAScenarioWhosePackNamesManyAssemblies_PagesThatPacksAssemblies`. Each was red before the
  source change (the JSON ones on `assemblies` being an array, the text one on the missing counted line) and
  names a pack with 40 or 10 presentation assemblies beside its mod, built by the new
  `PackFolder.PackCarryingManyAssemblies`.
- Looked at it through the CLI, not only the tests: staged a folder pack `manyscreens` carrying the stand-in
  mod and eight presentation assemblies. `econ content code <pack> --limit 3` printed
  `9 assemblies (showing 1 to 3)` with three under it; the same with `--json` gave
  `"assemblies":{"total":9,"skipped":0,"limit":3,"shown":[...3 items...]}`; with no `--limit` all nine were
  printed, so nothing is hidden by default. `econ content validate <pack> --limit 3` printed the pack's line
  as `code:code/mod.dll@simulation,code/screens-0.dll@presentation,code/screens-1.dll@presentation,+6`.

Reason for the "Notes for review" lines this session added: the two Cli golden files
(`ContentValidate.SampleBasePack.Json.verified.txt`, `SampleDataMod.ValidateJson.verified.txt`) record the
intended change of shape - `"assemblies":[]` became `"assemblies":{"total":0,"skipped":0,"limit":50,"shown":[]}`
for the packs that carry no code. No other note is new.

Follow-ups noticed (not tasks):
- The nested page reuses the outer `--skip`, so `--skip 1` passes over the first pack *and* the first assembly
  of every pack it shows. That is the behavior `DefPrinted.Fields` already has and nothing in the repo reaches
  it; a per-list `--skip` would be the fix if it ever matters.

## Adversary round 2 (2026-12-23, commit d90fe0e2)

Verdict: **SHIP**. No findings. Round 2 only confirmed round 1's three fixes, each with a probe that fails
when the fix is reverted and passes at this head; it swept nothing new, as the skill requires.

1. **Finding 1 (a zip pack's private library) holds**, and all three parts of the T9 fix are independently
   guarded. Reverting only the eager reference walk
   (`git checkout 6efff247 -- src/Economicon.Mods/PackCodeSet.cs src/Economicon.Mods/PackCode.cs`, which still
   builds, so it is a true mutation) reddens four tests with the original defect - a `FileNotFoundException`
   mid-`Register`, after the world exists - for the folder pack as well as the zip one. Reverting only
   `src/Economicon.Content/ContentPack.cs` reddens `Read_AfterThePackWasClosed_GivesTheSameContentErrorForBothKinds`.
   Defeating the `Lock` without removing its syntax (a fresh lock object per call) reddens
   `Take_WithThreadsFirstTakingTwoOfThePacksFilesAtOnce_LoadsEachFileOnce` on every one of three runs, so the
   race test is not probabilistic in practice and T8's guess that T9's eager read would make the race
   unreachable was indeed wrong.
2. **Finding 2 (*one engine* proven only against a stub) holds.** Round 1's own mutation - `PackAssemblies.Load`
   from `=> null` to `=> FileNamed($"{assemblyName.Name}.dll") is { } path ? Take(path) : null`, which survived
   the suite at round 1 - now reddens `New_WithRealEngineAssembliesStagedBesideTheMod_BindsTheModuleToTheHostsOwn`.
   A narrower variant round 1 did not run (serve the pack's copy for `Economicon.Core` only, leaving
   `Economicon.Sim` to the host) reddens it too, so the test does not rest on one coarse failure mode, and its
   assertions were read as non-vacuous: the pack's own context is asked to bind both engine names and must
   answer with the very assembly instances the test is compiled against.
3. **Finding 3 (an unbounded `assemblies` array) holds.** Round 1's own probe re-run at this head against a
   pack naming 401 assemblies, where round 1 measured 403 lines and 77,037 JSON bytes under `--limit 1`:
   `econ content code --json --limit 1` now prints 363 bytes on one line, `econ content code --limit 1` five
   lines, `econ content validate --json --limit 1` 987 bytes, and `econ run --json` 938 bytes with the pack's
   assemblies as `{total:401, skipped:0, limit:1, shown:[1]}`. Dropping `&& shown.Count < limit` from the loop
   in `AssemblyListing.Of` and `CodeAssemblyListing.Of` reddens all three new CLI tests.

The adversary's own fast check at this head: **GREEN in 367.1s** in a clean worktree (build 131.3s, fast tests
193.5s, guard scan 37.2s; the 3s fast-test time limit was not judged, other programs were on 53% of the PC).
It also reviewed the round-1-to-head diff for weakened checks and found none: no test removed, skipped or
loosened, no budget changed, no suppression beyond the four round 1 already judged.

Non-blocking notes it recorded, with what was done about each:
- A one-run red in `ServedReloadTests.Reloads_AnEditThatAddsADefId_IsRefusedSayingWhatTheLimitWas` ("Unable to
  read beyond the end of the stream") that passed 3/3 in isolation and was green on the next whole-suite run.
  Nothing in this goal's diff touches serve or reload code. The same shape shows up in this session's full
  gate below; it is a loaded-machine flake in pre-existing code and goes to the owner as a thing to watch, not
  a task of this goal.
- The `+n` tail on a pack's one-line `content validate` output is not asserted by a test (the bound it reports
  is, through `AssemblyListing.Of`). Cosmetic, a follow-up.
- `ContentPack._closed` is a plain `bool`, not volatile; nothing in the repo disposes a pack concurrently with
  a read. A follow-up.
- An extra robustness probe on T9's new `Resolve` try/catch: a 0-byte private library and a truncated real one
  each give the clean `file-is-not-an-assembly` fault through `econ content code`, not a throw.

### The full gate this session

`pwsh -NoProfile -File scripts/check.ps1 -Full` came back **RED in 2,172.0s** (build ok 88.9s, all tests FAIL
2,038.6s, guard scan ok 44.4s). Every one of the eight failures is in code this goal does not touch
(`git diff $(git merge-base HEAD origin/main)..HEAD` reaches none of `src/Economicon.Cli/BaseBuildCache.cs`,
the serve path, `ServedQueryTests`, `ServedRoundTripTests` or `PassBaselineTests`; its only edits under
`tests/Economicon.Quality.Tests` are the three architecture tests), and every one is the machine being busy:
five are the pre-existing 2-minute cap on a nested `dotnet build --configuration Release`
(`BaseBuildCache`, the quality gate's own check-runs-red test at its 5-minute cap), two are the
read-beyond-end-of-stream flake in the served world, and one is the served control-path latency budget read at
94.3ms against 5ms while the owner's game and the adversary's build shared the PC. The same five build-cap
failures made round 1's full gate red for the same reason, and `BaseBuildCacheTests` ran 8/8 green in isolation
in Release that session. The fast check is green at this head twice over (this session's adversary, 367.1s,
and T10's 386.5s). CI on the branch head is the tiebreak.

CI on the branch head (run 51224168146, commit `38ed1687`) settled it: every job green - the full gate on
`windows-latest`, `macos-latest` and `ubuntu-latest`, `native-aot`, `full-size-acceptance`, `compare-trails`
and `multi-peer` on Windows and Linux. So the eight local failures were the loaded machine, as judged. One job,
`multi-peer (macos-latest)`, never reached a runner (21 minutes in the hosted queue, cancelled with no step
run); `gh run rerun` is outside what an agent may do, so the finish commit's own run covers it.
