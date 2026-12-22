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
