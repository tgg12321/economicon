# Mod SDK: one package that builds a mod under the engine's own rules

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude under the owner's approval of 2026-12-22
- **Parent:** m6-code-mods
- **Repo:** economicon

## For the owner
**Name:** The package modders build with
**Summary:** A modder adds one package to an empty project and can build a mod. The package brings the parts of the engine a mod may use and the engine's own checks, so code that would make two players' games drift apart fails to build on the modder's machine.
**You'll get:**
- A mod project that needs one package and no engine source
- Unsafe code caught when the mod is built, not when it is played
- A built mod folder that is ready to drop into the game

## Why
The analyzers, the banned-symbol lists and the build settings reach a project today only by importing
`quality/Economicon.props` from an engine checkout, and no project can be packed. Design §12 publishes them as
one package so that a C# mod builds under the same rules as the game (§7.1).

## Done when
- [ ] `dotnet pack` produces the SDK package and the engine packages it depends on, with the same version and an
      AGPL-3.0-only licence expression. CI packs them on every push and uploads them; nothing is published.
- [ ] **A mod builds from packages alone.** A test creates a project in a temporary folder outside the
      repository, with one package reference, a local feed and no path into the checkout, and builds a tier L
      module with a store and a system. Run in CI on all three systems.
- [ ] **The rules travel.** In that project, each of these fails the build with the same diagnostic ID as in the
      engine: a banned call (`DateTime.Now`), `float` in tier L state, enumerating a `Dictionary` in sim code,
      mutable static state, `async` in sim code. The same float code builds as tier A.
- [ ] **The tier is stamped** on the assembly from the project's one property; a simulation mod without it fails
      with a message that says what to add.
- [ ] **The engine's house style does not travel:** a mod with its own naming, no documentation comments and a
      compiler warning still builds. Only the determinism rules are errors.
- [ ] **No duplicate copies.** The build output holds the mod's own assembly and private libraries, and no engine
      assembly.
- [ ] **A pack comes out.** Building lays out a pack folder (manifest, content, assemblies) that `econ content
      validate` accepts.
- [ ] **One source.** The package takes the analyzers and the banned-symbol lists from the files the engine
      builds with, and a test fails if they differ. Package IDs and the version are each defined in one place.

## Scope
**In:** packing metadata, the SDK package's props and targets, the packages a mod compiles against (their public
API only), the test project, the CI step.
**Out:** publishing to any feed; a `dotnet new` template; the loader (`m6-mod-loader`); packages for the CLI, the
test helpers or the renderer's internals; IDE extensions; the rename to Mercator.

## Decisions already made
- The game repos keep importing `quality/Economicon.props`; this goal does not move them.
- Everything a mod compiles against is declared public API (§12).
- A package the engine ships carries no secret and no path from the build machine.

## Approach
Start with the out-of-repo build test, failing, then make the smallest package that turns it green, then add the
rules one by one. **Rejected:** a custom MSBuild SDK (a normal package reference does it and is easier for
modders); copying the rule files into the package project (they would drift).

## Performance
Not applicable: nothing here runs in a game.

## Moddability
The package is the modder's way in; the out-of-repo build is the test mod.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** how many packages, their IDs under today's engine name, the
version scheme, where the props live, how the pack folder is laid out.
**Owner decides:** publishing anything; a new third-party package; the licence. Take the recommendation where
the choice is reversible and log it as "Owner review:" (owner, 2026-12-22).

## Risks and unknowns
- The banned-symbol rules come from a third-party analyzer package; it must arrive in the mod's build with the
  right licence and without the modder adding it.
- The full gate runs many scratch builds already; use the existing fixture machinery and keep the added time to
  minutes at most.

## How the owner will check it
The CI run lists the packages as a download, and the out-of-repo build test shows a banned call refused.
