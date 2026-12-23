# Loading a mod's code

## For the owner
**What changed for you:**
- Drop a mod folder in and its new mechanics run
- Clear messages when a mod's code can't be used, never a crash
- The game can list which mods carry code before any of it runs

**Before you merge:**
- Four choices were made for you along the way; reverse any you don't like
- One unrelated check fails when the PC is busy; nothing to do now, worth watching

## Details

### What was built

`Economicon.Mods` is the engine's mod loader and the only engine assembly that touches the runtime's assembly
loading. A pack whose `pack.json` sets `carriesCode` and names its assemblies (each a path inside the pack,
each marked `simulation` or `presentation`) now has its modules made and handed to the run. Each pack gets one
`AssemblyLoadContext` of its own, loading from the bytes `ContentPack.Read` returns, so a folder pack and a zip
pack read through the same path and the loaded bytes stay in hand for the hashing goal that follows. Engine
assemblies always resolve to the host's own copy, so `IModule` and `NamespacedId` are one type for every pack,
even when a pack ships its own build of the engine beside the mod. A pack's own private libraries resolve
inside the pack, so two packs can each ship a different version of one library and each sees its own. An
assembly declares its modules in one assembly-level attribute; nothing is scanned, and a type the declaration
leaves out is never touched. Tier comes from the `[SimAssembly]` stamp, never from the manifest. Cross-pack use
is allowed exactly one step: a pack may be built on a pack it declares a dependency on, and not on that pack's
own dependencies.

Refusals name the pack and the file and build no world: a missing file, a file that is not a .NET assembly, a
path that leaves the pack folder, a missing engine member, a module whose constructor throws, a module ID
outside the pack's own ID, two packs giving one module ID, a simulation assembly with no tier stamp, a native
build of the host, `carriesCode` with no assembly named and an assembly named without `carriesCode`.

A host can see all of it before any of it runs: `LoadedCode` lists each code pack with its ID, version,
assemblies, tier and loaded-or-skipped state, and takes a `without` set so a game can ask the player first and
leave a pack out. A headless host loads simulation assemblies only; a presentation assembly is listed as
skipped and its file is never opened.

To see it working:

```
dotnet run --project src/Economicon.Cli -- content code testmods/packs/<pack>
dotnet run --project src/Economicon.Cli -- content code testmods/packs/<pack> --json --limit 3
dotnet run --project src/Economicon.Cli -- run <scenario with a code pack> --json
```

The run's JSON lists each code pack with its assemblies and says how long loading that code took.

### The adversarial review

Round 1 (commit `6efff247`) returned **FIX FIRST** with three findings, all accepted, no disagreements: a zip
pack's private library crashed after the host closed its packs (T9); *one engine* was asserted only against a
four-byte unloadable stub, so a loader preferring the pack's copy still passed (T10); the `assemblies` array
nested in a pack's listing was unbounded, 403 lines under `--limit 1` (T11).

Round 2 (commit `d90fe0e2`) returned **SHIP** with no findings. Each fix now has a test that fails when the fix
is reverted: reverting the eager reference walk reddens four tests with the original mid-`Register` crash for
both pack shapes; reverting the closed-pack fault reddens its Content test; defeating the lock reddens the
eight-thread race test on every run; round 1's own `PackAssemblies.Load` mutation, and a narrower variant of
it, now redden the real-engine test; removing the nested page bound reddens all three new CLI tests.

### Assumptions, for the owner to reverse

- **A1 (T2):** how a mod says which modules it brings - an assembly-level attribute listing the types, over
  reflection scanning and over a well-known entry type looked up by name.
- **A2 (T5):** the code a pack carries is shown by `econ content code`, a command of its own, rather than
  loading every pack's code inside the usual `content validate` check.
- **A3 (T6):** a dependency is honoured one step deep only - a pack must name every pack whose code it is
  built on, rather than inheriting its dependencies' dependencies.
- **A4 (T9):** a read from a pack the host already closed is reported as the existing "this file cannot be
  read" fault, not a new error kind, because no pack author can cause or fix it.

### Decision records

- **T1, how a pack's assembly is loaded and against which engine:** one non-collectible `AssemblyLoadContext`
  per pack with `Load` returning `null`, loading from the bytes `ContentPack.Read` gives, over `Assembly.LoadFrom`
  in the default context and over one shared context for every pack - the only option giving the host's own
  engine types, a private library per pack at its own version, one read path for folders and archives, and the
  loaded bytes still in hand to hash.
- **T1, how the loader is marked for the trim and AOT analysers:** no settings file changed at all; one
  `[UnconditionalSuppressMessage]` on the single method that calls `LoadFromStream`, over setting
  `IsAotCompatible=false` or excluding the project - the narrowest marking, with every analyser still on.
- **T2, how an assembly declares its modules:** an assembly-level attribute listing the module types, over a
  well-known entry type - the only option giving a precise message for every mistake a declaration can carry
  while reading no type the declaration did not name.
- **T3, how a manifest names the assemblies a pack carries:** a flat list, each entry a path and a required
  `runs` mark, with no shorthand string form and no default mark, so a typo is a fault rather than presentation
  code silently loaded into the simulation; two new error kinds over reusing the missing-field ones.
- **T4, where a run loads the code its packs carry:** the host opens the pack set a second time for code,
  before the defs, over threading code loading into `Economicon.Content` - it keeps the dependency cycle out of
  the content assembly, and one open can serve both later without changing this task's public surface.
- **T6, how a pack reaches another pack's assembly without the two becoming one:** the lending pack's own
  context serves the name, over copying or sharing one context - it keeps the isolation the goal is about, so a
  pack's code can only reach what its own context will serve it.
- **T9, how a pack's bytes stay reachable for the life of its code:** read every assembly the pack's code is
  built on while the pack is open and serve later resolutions from what was loaded, over making the loaded code
  own the pack set - no public ownership change, no archive handle held for the run, no file I/O on a worker
  thread mid-tick, and reversible if hot reload ever needs the pack kept open.
- **T11, how the nested assembly page is bounded:** the same `--skip`/`--limit` as the outer pack list, over a
  limit of its own - that is what a def's `fields` listing already does, and `--limit` then bounds the whole
  answer.

### Notes for review, with their reasons

- `src/Economicon.Mods/PackAssemblies.cs:107`, `PackCode.cs:173`, `PackCode.cs:191`, `PackCodeSet.cs:87` - four
  `[UnconditionalSuppressMessage]` lines over trimming rules, each on the one method that loads or reflects
  over loaded code, inside the loader and nowhere else. The one trimmed build the engine ships refuses code
  packs before any of this runs (T1, T6 entries).
- `.github/macos-gate.slnf` - the new `Economicon.Mods` projects and the new stand-in mod projects appended, as
  the lane note requires (T1, T6, T7).
- `src/Economicon.Content/PublicAPI.Unshipped.txt`, `src/Economicon.Mods/PublicAPI.Shipped.txt` and
  `.Unshipped.txt`, `src/Economicon.Sim/PublicAPI.Unshipped.txt` - the declared public API of the manifest's new
  fields, the loader's own surface and the module-declaration attribute (T3, T4, T5, T7).
- `tests/Economicon.Cli.Tests/ContentValidate.SampleBasePack.Json.verified.txt` and
  `SampleDataMod.ValidateJson.verified.txt` - two goldens recording intended shape changes: first the new
  `carriesCode` and `assemblies` fields (T3), then `"assemblies":[]` becoming
  `{"total":0,"skipped":0,"limit":50,"shown":[]}` (T11).
- Renamed and rewritten tests, each because the task changed exactly that behavior:
  `PacksBuiltOnPacksTests`' late-library test (T9) and `Load_AnEngineAssemblyBesideTheMod_NeverOpensThePacksCopy`
  (T10, split in two so each half states the claim it actually proves).
- `tests/Economicon.Mods.Tests` turns concurrent garbage collection off and references
  `src/Economicon.Testing`, because the allocation test counts one thread's bytes exactly (T8).

The adversary read every one of these and found none that hides a failure and no process file touched.

### Parked questions

None. No question had to wait for the owner.

### Follow-ups (not tasks; nothing the goal's own use reaches)

- `samples/SampleBasePack` still compiles its module in, so the shipped sample does not walk the new path.
- Only *direct* references are checked for undeclared cross-pack use (A3): a lent private library that itself
  references a third pack goes unchecked.
- Duplicate paths in one manifest's `assemblies` are not refused by the reader; they surface later as a
  `duplicate-module-id` fault that names one pack twice.
- `econ content code` has no `--without`, so leaving a pack out is reachable through the module API only, and
  it loads the code of every pack in the set.
- The nested assembly page reuses the outer `--skip`, so `--skip 1` passes over the first pack and the first
  assembly of every pack it shows - the behavior a def's `fields` listing already has.
- The reference walk reads a private library even when the pack's code never uses it.
- `ContentPack.Files` still lists a closed pack's files, and `ContentPack._closed` is a plain `bool`, not
  volatile.
- `PackCodeSet.At`/`LenderOf` and `PackAssemblies.FileNamed` are linear scans; 100 code packs listed in 3.7s.
- `docs/formats/pack-code.md` says the listing shows "every assembly each one brings"; a pack's private
  libraries are not listed, so the wording overstates it.
- `PackAssemblies` uses `isCollectible: false` while plan.json T1 says "collectible"; unloading is out of
  scope, so only the plan text is stale. Hot reload would need that flag to become a parameter.
- `PackCode.Declared` would throw `AmbiguousMatchException` on an assembly carrying two `DeclaredModules`
  attributes (reachable by IL weaving only).
- A declared module type that is nested or generic is caught only if it happens to have no parameterless
  constructor.
- The fault for a private library the runtime refuses names the asking mod's file, not the library's own path,
  because a resolve handler can only throw.
- `CommittedPackTests` scans gitignored folders too, so a scratch pack under `tmp/` turns the fast check red
  until it is deleted.
- The `+n` tail on a pack's one-line `content validate` output is not itself asserted by a test.

### The check

`pwsh -NoProfile -File scripts/check.ps1` - **GREEN in 367.1s** at this head in a clean worktree (build 131.3s,
fast tests 193.5s, guard scan 37.2s).

`pwsh -NoProfile -File scripts/check.ps1 -Full` - **RED in 2,172.0s** (build ok 88.9s, all tests FAIL 2,038.6s,
guard scan ok 44.4s). All eight failures are in code this goal does not touch and are the owner's game and the
adversary's build sharing the PC: five are the pre-existing two-minute cap on a nested Release build
(`BaseBuildCache` and the quality gate's own check-runs-red test), two are a read-beyond-end-of-stream flake in
the served world, and one is the served control-path latency budget read at 94.3ms against 5ms. The same build-cap
failures made round 1's full gate red, and `BaseBuildCacheTests` ran 8/8 green in isolation in Release that
session.

CI on the branch head (run 51224168146, commit `38ed1687`): every job green - the full gate on Windows, macOS
and Linux, the NativeAOT job, the full-size acceptance run, the trail comparison, and multi-peer on Windows and
Linux. One job, `multi-peer (macos-latest)`, never reached a runner: it sat 21 minutes in the hosted queue and
was cancelled with no step run. Re-running a job is outside what an agent may do, so the push that adds this
summary starts a fresh run that covers it; the same job was green on Windows and Linux in this run.
