# Two mods for the idle game

## For the owner
**What changed for you:**
- Two example mods: one made of files only, one with code
- Both run together, and the game keeps saves and joining honest
- No file of the game itself mentions either mod

**Before you merge:**
- Try each mod with the commands below and see the new good, screen, button and language
- The language a mod adds is chosen in a settings file, not yet on a screen
- A mod now gets the drawing tools too, even one that only changes how the game plays

## Details

### What was built

**The data mod** (`samples/IdleGameMod`) is the example a modder copies: with no code at all it adds a good, a
recipe, a workshop kind and an upgrade, changes one price, restyles one of the game's screens through a style
class, and adds a language. It ships as two pack folders, the simulation content and the screens, which is the
shape the game's own content already has.

**The mod with code** (`samples/IdleGameCodeMod` and `samples/IdleGameCodeMod.Screens`) is built outside the
solution from the packed mod kit alone, names no engine project and no repository path, and adds: a module, a
table store of its own (the scrap heap), a system that writes it every tick, a player command the game has not
got (`idle.code:take-scrap`), a console command of its own (`idle.code:yard`), and a screen bound to its own
view model. Its build lays out a pack that carries its manifest, its assembly under the pack's code folder and
its own content.

**Together** they run in one world from a scenario of the mod's own (`samples/IdleGameCodeMod/both-mods.json`):
bots play 100,000 ticks with every invariant on, the state hash is the same at 1, 2, 8 and 32 worker threads
and the same when the run is recorded and replayed, and a CI job runs the same scenario on Windows, Linux x64,
Linux ARM64 and macOS and compares what each printed byte for byte. A warmed tick with both mods on allocates
0 bytes. A save made with both mods loaded is refused with the missing mod named, carries on to the same hash
when both are present, and the content fingerprint differs when the data mod's content changes, when a
version changes and when the mod's code is rebuilt; two peers whose mods differ are refused at the start of a
shared game with the mod that differs named.

**To see it working:**

```
# the data mod, with its screens, in the game's own program
IdleGame.Run --mod samples/IdleGameMod/pack --mod samples/IdleGameMod/screens --screen idle.screens:market

# what the mod did to one definition, with the pack, file and line it came from
econ content def --id idle.screens:sell samples/IdleGame/pack samples/IdleGameScreens samples/IdleGameMod/pack samples/IdleGameMod/screens --json

# the mod with code: build the project that lays out the pack, then validate it beside the game's
dotnet build samples/IdleGameCodeMod.Screens/IdleGameCodeMod.Screens.csproj -c Release
econ content validate samples/IdleGame/pack samples/IdleGameScreens <the built pack> --json
econ content code <the built pack>

# its own console command, from outside the running game
econ serve samples/IdleGameCodeMod/both-mods.json --runs runs
econ call idle.code:yard --units 20
econ call world:console

# its store changing from tick to tick
econ inspect world.snapshot idle.code:heap --pack samples/IdleGame/pack --pack <the built pack>

# the both-mods CI job, exactly as CI runs it
dotnet build src/Economicon.Cli -c Release
pwsh -NoProfile -File .github/idle-mods-trail.ps1 -Econ src/Economicon.Cli/bin/Release/net10.0/econ.dll -Work <tmp> -Out <tmp>/trail.txt
```

Each mod's folder has a readme that takes a modder from an empty folder to that mod running, and the code mod's
says plainly that a mod's code is trusted and not sandboxed.

### Adversary verdict

**Round 1** (commit `8a104d78`): FIX FIRST, two blocking findings - the both-mods CI job could not pass
anywhere after T8 moved the code mod's pack, and the "no game or engine file names either mod" test swept only
two of the game's seven folders. The same session's full check added two more: the committed code-mod pack
broke the sample-pack fuzz sweep, and a test host crashed. They became T10 to T13.

**Round 2** (commit `76116e11`): **SHIP**, no findings. Each of the four fixes was confirmed by reverting it to
its exact pre-fix source and watching a named test go red, and the round swept the round 1 to HEAD diff for a
weakened check and found none. It also ran the CI job verbatim and got the final hash `0x99036c8d9d3f19a6`,
bit for bit the same as the run T10 recorded in a different folder.

**Disagreements:** none. The only finding the round recorded as settled rather than fixed is that commit
`ec90b3da` (a test fixture waiting for a file to be readable, not only to exist) has no test of its own, which
the round judged acceptable: it is a bounded retry in fixture plumbing that changes no asserted behaviour.

### Assumptions (reversible; the full text is in questions.md)

- **A1 (T1):** does this goal's data mod grow out of the mod the game's rules already ship, or is a second
  folder added? Chose to grow the existing one.
- **A2 (T4, owner review):** with no in-game console yet, how is a mod's console command reached? Chose a
  command registry answered over the control API, rather than waiting for a console goal that is not planned.
- **A3 (T3):** is the heap's growth rate a number in the mod's pack or a constant in its code? Chose a
  constant, so the mod needs no def type of its own.
- **A4 (T5):** which run gives the same hash at four thread counts, the scripted scenario or the bots' long
  one? Chose the scenario, the only run with a hash to compare.
- **A5 (T6, owner review):** a save with the data mod, reopened without it, loaded silently and then broke the
  game's own rules; the game now records which good or workshop each row of its state is for.
- **A6 (T6):** a mod rebuilt in another folder is a different build to a save and to a peer, because the build
  path is in the code fingerprint. Reversible with `PathMap` in the kit.
- **A7 (T7):** how does a mod's pack reach the game's program? Chose a repeatable option on the command line
  over a folder the game searches.
- **A8 (T7, owner review):** where does a player choose the language the mod adds? Chose the settings file;
  no screen for it yet.
- **A9 (T8, owner review):** the screen contract lives in the mod loader, so the one mod kit package now
  carries the engine's drawing assemblies to every mod, compile only. Splitting the kit in two would undo it.
- **A10 (T8):** a mod that adds a screen ships two packs and a player installs both, because a headless run
  refuses a layout def.
- **A11 (T8):** a game drives a pack's screen through three members on the handle it opened the screen with,
  so it needs no knowledge of the pack's view model type.

### Decision records (progress.md)

- **T1:** grow the game's existing data mod rather than add a second folder beside it.
- **T1:** leave the data mod's scenario where it is, keeping its run in the peered sweep over a tidier path.
- **T2:** the mod builds against the packed kit alone, names the game by ID, and its pack is read where the
  build lays it out.
- **T3:** the mod's store is one row rather than one row per good, since a mod cannot enumerate the game's
  goods.
- **T4:** a mod's console command is reached through the command registry, with `world:console` on the control
  API as the way in.
- **T4:** two arguments (`--command` and `--argument`) over one typed console line.
- **T5:** the code mod's own scenario file lives beside its pack and readme.
- **T5:** the CI script packs the whole solution into a feed, as the fixture already does, over packing the
  four kit projects.
- **T6:** saves are made honest in the game's own module through four appended columns, not by reopening an
  engine rule.
- **T6:** append those columns rather than insert them, so no committed scenario's field indexes move.
- **T7:** a mod restyles one screen through a style class, leaving the game's own look untouched.
- **T8:** the contract between a game and a pack's screens lives in the mod loader (A9).
- **T8:** a game drives a pack's screen through the bindings handle (A11).
- **T8:** a two-project mod ships two packs (A10).
- **T10:** the mod's layout - its folder names, the project a modder builds and the pack path - lives in one
  place a test holds the CI script to.

### Notes for review, with their reasons

- `.github/workflows/ci.yml:882`, a line removed from a workflow: the trail-comparison job's wait list, which
  now also waits for the new `idle-mods` job (T5).
- `.github/workflows/ci.yml` changed: adds the `idle-mods` job over the same machines the check job uses, and
  one comparison step; the mod is built the way a modder builds it, which the check job should not wait for.
- `.github/idle-mods-trail.ps1` changed: the new job's script, repointed in T10 at the project whose build
  lays out the pack.
- `.github/gate-cli.slnf`, `gate-rest.slnf`, `gate-values.slnf`, `macos-gate.slnf` changed: they add the two
  new stand-in mod projects, which `GateSolutionTests` requires of every project of the solution.
- `Directory.Build.props` changed: records the five newly packed packages and the kit's second dependency.
- `src/Economicon.Mods/PackCode.cs:274` and `:291`, two trimming suppressions: a type declared by an assembly
  loaded at run time from a pack was never seen by a trimmer; the same pair the module half already carries.
  Both adversary rounds confirmed they hide no real defect.
- `tests/Economicon.Quality.Tests/ModOutsideTheRepositoryTests.cs:49`, "skips or retries a test": a false
  positive - the guard pattern matches an assembly-name list, and no test in the file is ignored or retried.
- `PublicAPI.Unshipped.txt` in `Economicon.Content`, `Economicon.Mods`, `Economicon.UI`,
  `samples/IdleGame.Presentation` and `testmods/TestMod.Presentation`: the new members, chiefly the screen
  contract and the three members a game drives a pack's screen with.

### Questions still parked

None. Every entry in questions.md is an answered assumption.

### Follow-ups (not tasks)

- A save of a build whose code mod is gone exits 2 where `docs/formats/save-file.md` says 3.
- `GameScreens.Draw` refreshes a pack's screen only after the game's own readings publish.
- `econ content validate` reads a pack's screens against the engine's view models alone, so a mod's own view
  model is reported as unregistered; and a second code mod with a def type of its own cannot be validated.
- `econ content code` does not list what a pack's presentation assembly declares.
- A mod's module cannot read a store another module registered.
- Appended content references catch content that is gone but not a pack that is added and shifts def slots.
- Two players who each build the code mod in their own folders get different code fingerprints (A6).
- `samples/IdleGameCodeMod.Screens/screens` is a committed pack of files alone but sits outside the
  committed-pack load-order sweep.
- `IdleModsTrailTests` pins the CI script by five literal strings, so a break outside those names would again
  show only in CI.
- `DefResolvingFuzzTests.IsAPackOfFilesAlone` also skips a folder with no manifest at all, wider than the
  stale build output it was added for.
- `FrameLoad.Dispose` releases its GPU resources before the host, so one resource that refuses to be released
  leaves the host's SDL open and reports as dozens of failures instead of one.
- `FrameLoad.DrawUntilTheGpuHasEverything` bounds its drain at 4,096 frames rather than at progress.
- `check.ps1` reports a crashed test host without naming the project, because a host that dies writes no trx.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` at commit `76116e11`: **GREEN in 1,069.6s** (build 131.9s,
tests 930.7s, guard scan 7.0s), with the notes above and no others. The full check was run here because the
goal changed what the graphics card draws. No CI run has started on the branch yet; the pull request's own run
is the proof on Windows, Linux and macOS.
