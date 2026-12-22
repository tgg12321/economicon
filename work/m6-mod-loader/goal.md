# Mod loader: a pack that carries code has its modules loaded into the run

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude under the owner's approval of 2026-12-22
- **Parent:** m6-code-mods
- **Repo:** economicon

## For the owner
**Name:** Loading a mod's code
**Summary:** The game can load code that a mod brings and run it next to its own. If the code is missing, broken or built for a different engine version, the player gets a clear message instead of a crash. The game can always list which mods carry code.
**You'll get:**
- Drop a mod folder in and its new mechanics run
- Clear messages when a mod's code can't be used
- A list of the mods that carry code, for the game to show the player

## Why
`PackManifest.CarriesCode` says "Its code is not loaded". A mod's module takes part only when a test or a game
compiles it in and hands it to `ModuleCatalog` or `Program.Run`. This goal builds the mod loader of design §7.1.

## Done when
- [ ] **A pack's module runs.** `econ run` on a scenario whose packs include a folder pack with a built mod
      assembly runs that pack's module; the final state hash equals the same module compiled into the catalog.
      No engine file names the mod.
- [ ] **The manifest says what to load.** `pack.json` names the assemblies the pack carries, by path inside the
      pack, and marks each as simulation or presentation. `carriesCode` without an assembly, and an assembly
      without `carriesCode`, are each a content fault with pack, file and line. Existing packs load unchanged.
- [ ] **Headless hosts skip presentation code.** `econ run` loads the simulation assemblies only; a presentation
      assembly is listed as skipped and its file is not opened.
- [ ] **No scanning.** An assembly declares its modules explicitly; the loader makes those and looks at no other
      type. An assembly that declares none is refused.
- [ ] **Order and dependencies.** Packs load code in the resolved load order. A mod may use types from a pack it
      declares a dependency on, and both see the same type. Using another pack's assembly without declaring the
      dependency is refused, naming both packs. Two mods that each ship a different version of one private
      library both work.
- [ ] **One engine.** A mod always gets the host's own copy of an engine assembly, also when the pack ships
      one (test: a mod folder with a stale engine assembly beside it).
- [ ] **Precise refusals**, each naming the pack and the file, each with a test, and no world built: missing
      file; a file that is not a .NET assembly; a path that leaves the pack folder; an engine member the mod needs
      and this engine lacks; a module whose constructor throws; a module ID outside the pack's own ID; two packs
      giving one module ID; a simulation assembly with no tier stamp; a native build of the host.
- [ ] **The host can show it.** A public read lists each code pack with its ID, version, assemblies, tier and
      whether each was loaded, before any of that code runs, so a game can ask the player first and leave a pack
      out. `econ content` prints the same as JSON.
- [ ] **One place loads code.** An architecture test shows `Economicon.Mods` is the only engine assembly that
      uses the runtime's assembly loading. The NativeAOT CI job stays green with no new suppression outside
      that project.

## Scope
**In:** `src/Economicon.Mods` and its tests, the manifest fields and schema, the catalog built from packs, the
`econ` verbs that take packs, folder packs and archive packs.
**Out:** hashing the code into the fingerprint (`m6-code-fingerprint`); the package (`m6-mod-sdk`); screens;
unloading; hot reload of code (a reload that changes an assembly is refused with a reason); a sandbox; a consent
screen (the game's own).

## Decisions already made
- `IModule` is the only entry to a world (§4.6); no second registration path for mods.
- Mod code is not sandboxed (§7.1). The docs say so plainly.
- The tier is read from the `[SimAssembly]` stamp (§5), never from the manifest, so the two cannot disagree.
- The bytes that are loaded are read once and kept available to hash, so what is hashed is what ran.

## Approach
Prove the risky part first: a spike with one load context per pack, engine assemblies resolved to the host's,
declared dependencies resolved to that pack's context. Then the manifest, the catalog, the refusals and the CLI.
**Rejected:** loading everything in one context (two mods could not ship different versions of a library);
finding modules by scanning types (§4.6 rules it out).

## Performance
Nothing per tick or per frame. A zero-allocation tick test runs with a loaded mod's system in the schedule. Load
time is reported in the run report, with no budget.

## Moddability
This is the way in for code. Tests load `testmods/` assemblies from pack folders rather than by reference.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** field names, how an assembly declares its modules, the
load-context design, message wording, file layout, public API shape, how `econ` keeps its native build.
**Owner decides:** a new package; a departure from the design. Take the recommendation and log it as
"Owner review:" (owner, 2026-12-22).

## Risks and unknowns
Trim and AOT analyzers are build errors everywhere, and loading code is what they forbid: settle in the first
task how the loader project is marked and how `econ` reaches it.

## How the owner will check it
`econ run` on the test scenario with the mod's pack folder: the report lists the pack, its code and its module.
