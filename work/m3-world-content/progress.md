# Progress

## 2026-12-12 — Planned 9 tasks

Planned from `goal.md` (approved, feature, parent `m3-content-data-mods`, child 7). The ten *Done when* items
are copied verbatim into `plan.json`'s `outcomes`; every task's acceptance criteria trace back to one of them.

**Why 9 tasks and not 8.** goal.md's *Approach* sketches ten steps and its *Risks and unknowns* asks for
registration, the builder, scenarios, references, settings, tunables and the data mod as separate tasks for
context size. Two steps were folded to keep the count at nine:

- content references in stores and components (*Approach* step 4) are already supported types —
  `TableStore` has `ContentRefCode = 3` and `ComponentLayout` accepts `ContentRef`, with
  `tests/Economicon.Sim.Tests/ContentRefInStateTests.cs` covering the round trip and the bytes — so what is
  missing is the state-hash evidence. That is one criterion, not a session, and it rides with T2, the task
  that has a system reading defs by reference anyway;
- the `core-load` budget with settings read from content is measured in T2 (goal.md's *Performance* asks for
  the budget early, with the builder task), leaving T8 the new bench scenario, its first baseline and the
  nightly job.

World settings (T4) and tunable defaults (T5) stay separate tasks even though they are one *Done when* item:
they touch different code (`WorldBuilder`'s settings versus `WorldTunables`' registered defaults, which are
fixed at `Add` time today) and the risk list asks for them apart.

**The state-query item is blocked, as goal.md says.** Checked this session: `work/m2-queries-watches/` holds
only `goal.md` (not planned, not started; the `goal/m2-queries-watches` branch has no work on it), there is no
`work/m2-control-api/` folder at all, and `git ls-tree main src/Economicon.Cli/` has no inspect, query or watch
file. T9 therefore carries `blocked_by` and is ordered last, after every task that needs nothing new
(*Approach* step 0). A blocked task is not an owner question.

**Risks placed early.** The two that could change the shape of everything else sit in T1 and T2. T1 moves def
types onto `IModule` and takes the registry out of `VerbHost` — `econ content validate` has no world, so where
the registration call runs without one is its first decision. T2 hands `WorldBuilder` a database: there are
about 38 `new WorldBuilder` sites (13 in `src/` and `testmods/`, 25 across 24 test files), and goal.md's risk
list says no committed hash trail may move, so T2's last criterion lists anything that does move with its
reason and checks `../tradegame-game` green against this worktree. The scenario format grows in T3, where a
format-2 file still reading as before is a criterion (`ScenarioFile.CheckTheFormat` refuses anything but the
current number today, so accepting both is deliberate work).

**Owner files the plan expects to change**, each narrow and with a one-line reason here when it happens:
`PublicAPI.Unshipped.txt` in `Economicon.Sim` and `Economicon.Content` (T1, T2, T5); the `.verified.*` goldens
for `econ content validate --json` (T1, T4, T5), `econ help --json` and the scenario format (T3),
`econ run --json` (T3) and `econ inspect --json` (T9); `benchmarks/baselines.jsonl` for the new scenario's
first baseline on the owner's PC only (T8); and `.github/workflows/nightly.yml` only if T8's evidence shows
the new scenario does not join the nightly bench job through the `engine` suite it already runs. No task needs
a process file.

## 2026-12-12 - T1: def types come from the modules

A module now declares its def types, and that is the only way a def type reaches the engine.
`IModule.RegisterDefTypes(DefTypeRegistry)` is a second registration call, made over a module list before
anything is loaded and with no world in sight; `ModuleDefTypes.Of(params ReadOnlySpan<IModule>)` in
`Economicon.Sim` runs it and hands back the registry those modules filled. `DefTypeRegistry`'s constructor is
now internal (`Economicon.Content` plus its tests and `Economicon.Sim`) and the registry is closed when the
pass ends, so `Add` outside the pass throws: there is no second door.

Everything that registered a def type by hand now has a module. The engine's own: `ContentReadModule` (the
four `contentread` def types `ContentReadLoad` used to register itself) and `InputFrameModule`
(`InputBindingDef` for the input benchmark). The sample base pack: `SampleModule`. The stand-in mod:
`WidgetModule`. A test pack: `BindingModule` in the window-and-input tests. `ContentReadLoad.DefTypeRegistry()`
is gone; its four callers go through `ModuleDefTypes.Of(new ContentReadModule())`.

`econ` takes its def types from the run's module catalog and nothing beside it: `VerbHost.DefTypes` is gone,
`Program.Run(args, out, err, DefTypeRegistry?)` is gone, `ContentCommand.Run` takes a non-null registry, and
`ModuleCatalog.DefTypes()` builds the catalog's modules and runs the pass over them. The eleven Cli test
files that used to hand a registry in now hand a `ModuleCatalog` of the modules whose def types they want,
which is also what let the verb's "no def types" case be written as what it really is: a run whose modules
bring none. `ModuleCatalog.OfTheEngine` is exactly that run today, so the three tests that used to pass
`null` now pass the engine catalog.

**Evidence.** `scripts/check.ps1`: `[ok] build 22.6s`, `[ok] tests (fast) 18.8s`, `[ok] guard scan 2.0s`,
`GREEN in 43.4s`. Key tests: `ModuleDefTypesTests` (five tests - the def types a module brings, a module that
brings none, two modules claiming one def type ID refused, `Add` after the pass refused, and
`DefTypeRegistry` having no public constructor at all),
`TestModDefsTests.ContentValidate_ThePacksDefsOfATypeNoModuleBrings_ReportsThatDefTypeUnknownByName` (the
mod's pack validated without `WidgetModule` in the catalog gives one `unknown-def-type` fault naming
`testmod:widget`, and exits 0 once the module is there),
`ContentValidateDefsTests.ContentValidate_WithNoModuleBringingDefTypes_ExitsZero_AndSaysTheDefsWereNotChecked`.

**Looked at through the CLI.** `dotnet run --project src/Economicon.Cli -- content validate
samples/SampleBasePack/pack --json` exits 0 with `"ok":true`, `"defsChecked":false`, one pack shown and no
errors - the same report as before the change, because the engine catalog's five modules bring no def types.
No `.verified.*` golden exists for this report (checked: `find . -name "*.verified.*"`), so none was updated.

### Decision: where a module declares its def types, when no world is being built (T1, 2026-12-12)
**Options:**
- *On `ModuleBuilder`, inside `Register`.* `ModuleBuilder` is built per world out of a world's collaborators,
  and `econ content validate` has no world at all; a pack's def types have to be known before its files can be
  read, which is before any world exists. Would mean building a throwaway world to validate a pack.
- *A second `IModule` member with a default implementation.* MS Learn gives default interface implementations
  exactly this job - adding a member to a released interface without breaking its implementors - and this
  interface has 71 implementations in the repo, almost none of which bring content. The caveat (the member is
  reachable only through the interface, and a `ref struct` implementer must declare it) does not apply here.
  Prior art: NeoForge registers content in a per-mod callback at mod-load time, before any level is loaded,
  and treats the registry as settled once registration has finished.
- *A separate registration interface a module may also implement.* Two interfaces and a type test at the
  gathering site, for no gain over an empty default body.
**Sources:** https://learn.microsoft.com/en-us/dotnet/csharp/advanced-topics/interface-implementation/default-interface-methods-versions,
https://docs.neoforged.net/docs/concepts/registries/ (both read this session); `grep -c ": IModule"` over the
repo: 71 implementations in 68 files.
**Chosen:** the second `IModule` member, `RegisterDefTypes`, with an empty default body, gathered by
`ModuleDefTypes.Of`. It matches how the engine already thinks of a module (one object that declares what it
brings), needs no change to the 71 modules that bring no content, and runs where there is no world. The
registry closing at the end of the pass is what makes "a module or not at all" true rather than a convention:
the constructor is internal to the pass's own assembly and `Add` throws afterwards, so a pack cannot sneak a
def type in later. `ModuleCatalog.DefTypes()` builds the modules a second time (once for the def types, once
for a world) rather than holding instances: the catalog's whole design is that a module is made fresh per
world, and a verb that only reads content never builds the world ones.

**Owner files changed, with reasons.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: three members a module needs to declare its def types -
  `IModule.RegisterDefTypes`, `ModuleDefTypes` and `ModuleDefTypes.Of`.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `DefTypeRegistry()` dropped (the constructor is internal
  now, so the pass is the only place a registry is made) and `DefTypeRegistry.Count` added (the CLI asks a
  registry whether any module brought a def type, which is what "the defs were not checked" means).
- Two renamed tests in the guard's notes,
  `ContentValidate_WithNoDefTypesHandedIn_ExitsZero_AndSaysTheDefsWereNotChecked` and
  `ContentRules_WithNoDefTypesHandedIn_SaysTheDefsWereNotCheckedAndListsNoRule`: nothing is handed in any
  more, so both now say `WithNoModuleBringingDefTypes`. Same assertions, same packs.

**Follow-ups.** `samples/SampleBasePack` and `testmods/TestMod` still expose `BasePack.Register` and
`WidgetPack.Register`, which the `Economicon.Content` tests use to fill a registry they own; the modules call
them. Once no test outside `Economicon.Content` needs a registry of its own, those two calls can fold into
their modules.

**Gate flakiness seen this session (follow-up, not T1's doing).** The fast gate came back red once on
`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` at 4.6s against the 3s fast limit, then
green on an immediate re-run (`[ok] tests (fast) 22.3s`, `GREEN in 34.9s`). Run on its own the test takes
67ms: it reads the 754 files under `tests/` (4.6 MB) and the first red was a cold file cache while every
other test project was hammering the same disk. Nothing in T1 touched it. Follow-up: the scan reads whole
files to ask four `Contains` questions, so it is I/O-bound by design and will sit near the limit on a busy
PC again; reading each file once into a span and testing the four names against it, or moving the test to
the slow tier, would settle it. Left alone here because it is outside this goal.
