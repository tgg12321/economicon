# Starting a real game on the engine

## For the owner
**What changed for you:**
- One command writes a whole new game you can run
- An eight-step guide from empty folder to first screen
- A map of the engine's parts, and how to update it

**Before you merge:**
- Follow the guide's first page: make a game folder and run it
- The guide's example content is a plain placeholder; your game replaces it

## Details

### What was built

`econ new-game <folder>` writes a complete game beside the engine checkout: its own solution, build and
package settings, three projects (a lockstep simulation, a host program, a test project), one content pack
with a def, a store, a system and a screen, its own check script, a CI workflow, agent instructions, a
licence note and an ignore file. The engine is reached by a project reference to the checkout beside the
game, pinned by commit, as `tradegame-game` does today.

`docs/guide/` holds eleven pages: eight numbered steps (first game, a def, a store and system, a command, a
screen, a bot, a save, a mod) and three side pages (updating the engine, the map of the parts, plus the
README link). Every command and code box on the numbered pages is executed by `GuideTests`, which applies each
block to a real created folder at the path the block names and builds the result, so a block that does not
compile fails the test; the guide is the single source, and the starter templates are what it edits.

**How to see it working**

```
pwsh -NoProfile -File scripts/check.ps1 -Whole
dotnet run --project src/Economicon.Cli -- new-game ../my-game --json
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~GuideTests"
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~NewGameBuildsTests"
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~EngineUpdateTests"
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~EngineMapTests"
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~UpdatePageTests"
```
Inside a created folder: `pwsh scripts/check.ps1`, then `dotnet run --project src/Game.Run -- --ticks 20
--json` for the world with no window, `--picture frame.png` for the screen as a file, `--window` for the
window.

### The adversary's verdict

Round 1 (commit `5efa8cf0`): **FIX FIRST** - one blocking finding, nine notes. The update page told a game
author the opposite of what the engine does about saves; taken as T9 and fixed.

Round 2 (commit `496f1363`): **SHIP** - no findings. It confirmed each of round 1's three fixes with a revert
test: reverting the page fails three of the four page tests, a vaguely-right page that drops the refusal still
fails, and neutralising the engine's refusal fails both save tests. It read the whole round-1-to-head diff for
a weakened check and found none.

No disagreements with either round are recorded; every finding was either fixed or accepted as a follow-up.

### Assumptions made (any can be reversed)

- **A1** (owner review) How a created game reaches the engine: the engine checkout beside it, pinned by
  commit, over the mod kit's packages - which are reference-only and cannot carry a game's run-time engine.
- **A2** (owner review) A created game is a simulation project plus a host program, and its content pack
  declares the simulation assembly, so engine tools read the game's content without the game.
- **A3** (owner review) The screen lives in the game's one content pack with the rest of its content, not in a
  pack of its own as the sample idle game keeps its screens.
- **A4** The window and the picture are one program told apart by one option, so the engine's slow test can
  draw a frame of a created game on every system CI runs.
- **A5** The guide's steps add a plainly named example (a thing, a boost, a count) across three pages rather
  than any game content; a reader deletes it in a minute and the guide says so.
- **A6** A created game loads mods from a folder its command line names, sorted by an ordinal comparison so
  the content loaded is the same on every machine.
- **A7** (owner review) The guide teaches a save that records a fingerprint of the content behind it and
  refuses a save made for other content, over the simpler save that does not.

### Decision records

- Where the starter's files live in this repo: template files under the CLI project, embedded in the tool.
- How a created game is written where `econ` was published: embedded resources with logical names.
- How a tool reads a game's content: `econ content` loads the set's code once, before its defs.
- Where a created game's screen lives and how it is drawn headless: one pack, one run.
- Where a created game's engine commit comes from: read off the engine checkout beside the game.
- How the guide's code and its test share one source: the guide *is* the source; the test applies its blocks.
- How the guide proves an invariant bites: content the game did not ship.
- How an engine update is tested: two commits of one repository, the later one raising the engine's version.

### Notes for review

`check.ps1 -Whole` printed no "Notes for review" section for this branch, in this session or for either
adversary round: no suppression, no changed analysis setting or package version, no golden file, no CI step
removed or allowed to fail, and no test removed, renamed or skipped.

### Questions still parked

None. Nothing is blocked.

### Follow-ups

- The update page is held by substring assertions, so a page that keeps the vocabulary and reverses the
  meaning would pass. The behaviour itself is held by the save tests; this needs a better idea than a word list.
- The new save probe's "writes no store" half is weak: both worlds are advanced identically, so a refusal
  moved after the store load would still pass. A differently-advanced world would make it bite.
- The starter ships no `--mods` option; a created game is mod-reachable only after the guide's page 8 adds it.
  `GameWorld.cs.template`'s comment reads as if it were already true.
- No harness self-test covers a `prints` block the game did not print (the behaviour is right; only the
  compile and `matches` failures have their own test).
- `check.yml.template` interpolates `${{ inputs.engine-ref }}` into a bash `run:` block in every created
  game's CI. An env var would close the usual injection hole for whoever can dispatch that workflow.
- A created game ships no `global.json`, so it builds locally with whatever SDK is installed while its CI
  takes the engine's pinned one. The update page mentions only the CI half.
- `econ content def`/`order` now load pack code, so a pack registering a def-type ID the host already has
  reaches an uncaught `ArgumentException`. `econ run` has had the same exposure; pre-existing and wider.
- 21 guide blocks target the starter's program template and 12 its module template, each matching context
  exactly, so one edit to those templates can invalidate many blocks and only a ~3-minute slow test says which.
- The map's prose count "a headless game references three" is unheld by a test (the six is held).
- The starter sets no GC or PGO properties, which `tradegame-game`'s game project does.
- The created game's CI runs one job on Ubuntu; the engine's own CI checks three systems.
- `docs/guide/` has no index page.
- The guide test runs the created game's gate twice and its tests six times, about three minutes of the slow
  tier.

### Risks recorded, not acted on

- *Done when* item 6 is half-evidenced locally: `tradegame-game`'s gate was run green against a worktree of
  this branch (fast 18.5s, full 50.1s, verified to have built against it), and the three-system run is the
  pull request's own. A failure there comes back as a task.
- "Opens a window" is proven only offscreen; the window path differs from the picture path by three fields.
- A game created beside an engine *worktree* rather than a folder named `economicon` fails with MSBuild's bare
  "imported project was not found" rather than a message of the starter's own. Documented in the guide.

### The check

`pwsh -NoProfile -File scripts/check.ps1` GREEN in 174.4s (build 129.2s, fast tests 37.5s, guard scan 7.7s),
no notes for review. The adversary's `-Whole` run: GREEN in 170.8s. Slow sets in Release: the guide walk, the
created-game builds, the engine update, the map and the save tests all green. The full gate runs on CI and on
this pull request.
