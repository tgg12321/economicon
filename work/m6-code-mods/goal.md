# M6 C# mods: a mod's own code loads beside the game through one loader, under the game's own rules

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-22, drafted by Claude under the owner's approval of 2026-12-22 ("I approve them all, let's go with your recommendations ... I will revisit the decision later on")
- **Repo:** economicon

## For the owner
**Name:** Mods with their own code
**Summary:** Mods can already change the game's data. This lets them bring their own code: new things to track, new rules that run every step, and new screens. The game loads that code in one place, tells the player about it, and holds it to the same rules as the engine.
**You'll get:**
- A mod adds new mechanics and a screen without touching the game's own files
- One package a modder installs to build a mod under the engine's rules
- Saves and replays that know exactly which mod code they were made with
- The game shows the player which mods carry code
**Parts:**
- `m6-mod-loader`: Loading a mod's code
- `m6-code-fingerprint`: Saves that know the mod's code
- `m6-mod-sdk`: The package modders build with
- `m6-sample-mod`: A sample mod, proved on every system

## Why
The module API is already public (`IModule`, design §4.6), but a mod's module can only reach a run by being
compiled into the program that hosts it: `ModuleCatalog` and the `Program.Run` overloads say "until the mod
loader exists (M6)". `pack.json` has `carriesCode`, and nothing acts on it. Design §7.1 defines the second layer
of mod logic as C# modules loaded by a mod loader, unsandboxed, shown to the player, tiered, built with the
engine's analyzers from a package (§12) and hashed into the fingerprint. Design §13 defines M6 as that row. M7's
sample game stands on it.

## Done when
- [ ] The four child goals are merged and CI on `main` is green on Windows x64, Linux x64 and macOS ARM64, the
      NativeAOT job included.
- [ ] **The sample C# mod** adds a store, a system, a def type and a screen. It is built from the SDK package
      outside the engine's solution, it is loaded from its pack folder, and no engine or base-pack source names
      it (test).
- [ ] **A tier A mod makes the world single-machine:** a session of two peers that loads one is refused at the
      start, naming the mod's system; the same world runs alone.
- [ ] **A mod that calls a banned API fails its own build**, with the engine's error, using only the package.
- [ ] **The loaded code is in the fingerprint:** two builds of one mod with the same version give different
      fingerprints, and a save, a replay and a session start each name the mod that differs.
- [ ] **One loader.** An architecture test shows `Economicon.Mods` is the only engine assembly that loads code
      at run time.

## Scope
**In:** the loader, the manifest fields it needs, the code hash, the SDK package, the sample mod, the modder's
guide.
**Out:** a sandbox or permission system; a script interpreter (rejected, §7.1); unloading or hot-reloading code
in a running world; publishing the package to a public feed (the owner's action); a mod browser, download or
Steam Workshop; signing; mods inside a NativeAOT build.

## Decisions already made
- One path for the game and for mods: a mod's module uses the same `IModule` API as the base game (§4.6).
- Code is not sandboxed; the manifest declares it and the game shows it (§7.1).
- Games ship on the regular .NET runtime so that mods load; NativeAOT stays a CI check (§12). A native build
  refuses a code pack with a clear message.
- The engine will be renamed Mercator. Every new package ID and manifest name is defined in one place, so the
  rename stays a mechanical change.
- No heavy performance runs until the owner lifts the pause (2026-12-22).

## Performance
Loading happens once, before a world exists; nothing here runs per tick or per frame. A system from a loaded mod
runs at the cost of the same system compiled in: the zero-allocation tick test runs with the loaded sample mod.
Load time is reported, with no budget.

## Moddability
The whole goal is moddability: `m6-sample-mod` is the test mod.

## Breakdown
1. `m6-mod-loader` (feature): the loader project, manifest fields, dependency and tier checks, `econ` running
   packs that carry code. Depends on nothing outside `main`.
2. `m6-mod-sdk` (feature): the package a mod builds with. Depends on nothing outside `main`; may run beside 1.
3. `m6-code-fingerprint` (feature): assembly hashes in the fingerprint, saves, replays and session starts.
   Depends on `m6-mod-loader`.
4. `m6-sample-mod` (feature): the sample mod and the milestone's acceptance on three systems. Depends on 1 to 3;
   its screen waits on `m5-layout-files`.
