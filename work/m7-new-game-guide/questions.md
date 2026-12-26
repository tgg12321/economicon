# Questions for the owner

Nothing is parked: no task is blocked.

## A1 (T1, 2026-12-25): Owner review: the starter uses the engine folder beside it

**Question:** How does a game created by the starter reach the engine: a project reference to the engine
checkout beside it (as `../tradegame-game` does today), or the mod kit's packages?

**Options:**
- *The engine checkout beside it.* What `../tradegame-game` already does and what the engine's own tests
  already cover: `Directory.Build.props` finds the engine by walking up for a folder named `economicon` and
  imports `quality/Economicon.props`; `Directory.Packages.props` imports `quality/Packages.props`;
  `engine-version.txt` pins the commit; CI checks both out side by side. `GameOutsideTheSolutionTests` and
  `FixtureGame` in `tests/Economicon.Quality.Tests` prove this shape builds in Release with an optimised
  engine beside the game, including the `EngineRoot` traps (trailing slash, global property versus ambient
  environment variable) already solved there.
- *The mod kit's packages.* `src/Economicon.ModSdk/Economicon.ModSdk.csproj` is build-only
  (`IncludeBuildOutput=false`) and references `Economicon.Sim` with `ExcludeAssets="runtime"`, deliberately,
  so nothing of the engine is ever copied beside a mod. It therefore carries Sim, Content and Core as
  reference assemblies only, and no Host, Render, UI, Platform, Audio or Persistence at all, and no SDL
  natives. A game is a program that must ship the engine beside it, so this package cannot give a game what
  it needs; and goal.md puts publishing packages out of scope, so there is no published engine package to
  reference instead.

**Chosen:** The engine checkout beside the game. It is what goal.md's *Decisions already made* names as the
default, the mod kit demonstrably cannot carry a game's run-time engine, and the engine's own slow tests
already hold that shape to a Release build.

**To change it later:** the starter's build props, package props and pinned-version file, the created repo's
CI workflow, and the engine-update page. Nothing in the game's own code or content changes, because the
reference is a build-time matter only.
