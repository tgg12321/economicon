# Progress: m5-devtools-console

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main` except **`m5-layout-files`**, which is in its last two fixes and is
  expected today. Plan every tool screen as a layout file in the tools' pack from the start; do not build one in code to
  replace later. A task that needs layout files is blocked with "waits on `m5-layout-files` reaching main". Put first what
  does not need them: the registry and the control API moved onto it, a module's commands, tunables changed by command and
  replayed, time controls, history and completion by name.
- `m5-ui-control` (screens read and driven by widget ID), `m5-keyboard-text-entry` and `m5-themes-text` are on `main`: read
  their `summary.md`. A widget opened from a layout file carries its def's own ID.
- Other goals change the host and the control service at the same time: `window-settings` (settings, window modes, restart),
  `engine-audio`, `crash-reports`, `m7-idle-game`. Read `work/window-settings/plan.json` on `goal/window-settings` for the
  player's rebindable keys. Keep edits to shared files small and commit them on their own.
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. No two tasks may depend on each other in a circle. A task that proves too big stays open with a progress entry
  that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## Planned 9 tasks (2026-12-24)

Nine rather than the usual six to eight, because goal.md names eight *Done when* items and holds the timings
on the owner's PC in a task of their own (its *Performance* section). The split keeps each one a vertical
slice: T1-T4 need no screens at all, T5-T8 are the screens and the mod proofs, T9 is the held measurement.

- **T1-T4 first, because they need no layout files.** The orchestrator note above says to plan every tool
  screen as a layout file from the start and never to build one in code to replace later, and
  `m5-layout-files` is not on `origin/main` yet (checked at planning: no screen or layout-file loader there).
  So the registry, the console session, the tunables and the time controls come first, all headless, and the
  screens follow. T5-T8 are not pre-blocked: goal.md's *Dependencies* says the task itself merges
  `origin/main` at its start and marks itself blocked with "waits on `m5-layout-files` reaching main" only if
  layout files are still missing then. The first session to reach T5 does that check.
- **T9 is blocked from the start**, with the reason goal.md's *Performance* section gives: the owner's pause
  on heavy performance runs of 2026-12-22, plus a quiet window. It is never run early and never counted as
  passed; the goal may merge without it, with its command and budget listed as open in the summary.
- **Two assumptions logged at planning**, both headed "Owner review:" as goal.md asks - A1, the tools as an
  assembly of their own that the game's program adds (the epic's section 3 proposal); A2, the registry built
  headless with the control API moved onto it (the goal's *Approach*). Neither stops any task.
- **The risk goal.md names is inside T1.** Moving the control API onto the registry must not change any
  existing method's name or answer, so T1's last acceptance criterion is exactly that: the control API's own
  tests pass unchanged and the shipped method listing still lists each method with its arguments.
- **What this goal reads as already built** (so no task re-does it): tunables are a world mechanism already
  (`ModuleBuilder.AddTunable`, the tunable command, `world:set-tunable`), the host already has pause, resume,
  step and a queued tick rate, the six `ui:*` methods already read and drive a screen by widget ID, and
  `packs/economicon.ui` is the precedent for an engine pack of input binding defs. `TestMod` already registers
  tunables; T1 adds only its console command.
- **Settings files tasks will touch**, each with its reason at the time: `Economicon.slnx` and every
  `.github/*.slnf` (the new project, T2), `src/Economicon.DevTools/PublicAPI.Unshipped.txt` (T2 onward), and
  the control API's method listing golden if moving the methods onto the registry changes its text (T1).

## T1 (2026-12-24): one registry for the control API's methods and modules' console commands

**What changed.** The control API's declarations - what a method is called, what it does and what it takes -
moved out of `src/Economicon.Cli` into `src/Economicon.Core` as `ConsoleEntry`, `ConsoleArgument` and
`ConsoleArgumentKind` (`ServedMethod`, `ServedArgument`, `ServedArgumentKind` deleted; `ServedMethods` and
`ServedScreen` keep their names and their contents). A module now registers a console command through
`ModuleBuilder.AddConsoleCommand(id, means, takes)` (`src/Economicon.Sim/ModuleBuilder.Console.cs`); the
world holds what its modules registered in ordinal name order (`WorldConsoleCommands`, read as
`World.ConsoleCommandCount` and `World.GetConsoleCommand(i)`), and two modules claiming one name fail the
world's load naming both. `ConsoleRegistry` (`src/Economicon.Session`) answers the one ordered list: the
control API methods a host answers and the console commands of its world, merged in one ordinal name order,
refusing a name the two sides share. `TestMod`'s dispatch desk registers `testmod:crates` with its help and
its `lane` argument; no engine file names the mod.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 392.2s` (build, fast tests, guard scan).
New tests: `WorldConsoleCommandTests` (5: the list with each command's name, meaning and arguments; name
order against registration order; two modules on one name; one module on one name twice; an index the world
has no command at), `ConsoleRegistryTests` (4: the two sides merged in name order, a module's help and
arguments kept, a world with no console command, a name both sides hold refused),
`RunConsoleEntriesTests` (2: the real `ServedMethods.All` merged with `TestMod`'s own command, in ordinal
order, with the mod's help and argument). The control API's own tests passed unchanged:
`CallCommandTests` 38/38 after the move, with no edit to any test file.

**Looked at.** `dotnet run --project src/Economicon.Cli -- call --json`: the shipped listing still answers
all 23 methods, each with its arguments, their kinds and their meanings, in the same JSON shape as before
(`name`, `takes[].name/kind/means/optional`, `means`). The registry itself has no CLI or control API surface
yet: T2 wires it into both ("the control API runs the same entries"), and this task's own list is read
through the tests above.

**Notes for review.** Three declared public API files changed, each because this task adds public API:
`src/Economicon.Core/PublicAPI.Unshipped.txt` (the three declaration types), 
`src/Economicon.Sim/PublicAPI.Unshipped.txt` (`AddConsoleCommand`, `ConsoleCommandCount`,
`GetConsoleCommand`) and `src/Economicon.Session/PublicAPI.Unshipped.txt` (`ConsoleRegistry`).

**Two routine choices.** `ConsoleArgument` is a `readonly record struct` rather than a record class: the
repo's own analyzer (ECON0102) refuses a static of a mutable reference type in a simulation-tier assembly, so
a mod could not declare its arguments beside its IDs as `TestMod` does. `RegisterEveryModule` now makes and
returns the world's console commands: `WorldBuilder.Build` was at its 50-line limit, and the commands are
only a list once every module has had its turn, which is exactly where that method ends.

### Decision: where the one registry lives, and how an entry declares its name, help and arguments (T1, 2026-12-24)
**Options:**
- *The declarations in `Economicon.Core`, the registry in `Economicon.Session`* (chosen). `ModuleBuilder`
  (`Economicon.Sim`) must name the argument type to take one, and `Economicon.Sim` references
  `Economicon.Core` and nothing above it, so the declaration types can live no higher than Core. The merge
  of "a host's methods" with "a world's commands" is neither a primitive nor a world's business: it belongs
  with `ControlMethod`, `ControlRequest` and `ControlServer`, which are `Economicon.Session`. Session already
  references Sim and Core, so nothing new had to be referenced anywhere; `Economicon.DevTools` will reference
  Session in T2. Costs: three public types in Core that Core itself never uses.
- *Everything in `Economicon.Core`.* The registry would need no new reference at all and every front end
  reaches Core. But the registry would then have to be handed two lists (it cannot name `World`), and a
  "what this run answers" type in the engine's primitive layer puts a host-and-console concern under the
  simulation. Rejected for layering, not for cost.
- *The registry on the `World`, in `Economicon.Sim`.* The world already answers what its modules registered
  (`World.GetTunable`, `World.GetCommandType`), so the list would read like the rest. But a world cannot name
  a host's control API methods at all - `Economicon.Sim` is below `Economicon.Session` - so the "together"
  the goal asks for could not be built there, and a simulation assembly would carry a tools concern.
- *The registry in `Economicon.DevTools`.* Ruled out at planning (A2): the control API would then not run a
  module's console command, which the goal's second *Done when* item requires.
**Sources:** the repo as it stands, read this session: the project references of Core, Sim, Session, Cli,
Host, Render and UI (`src/*/Economicon.*.csproj`); `src/Economicon.Cli/ServedMethods.cs` and
`src/Economicon.Cli/ServedScreen.cs` (the declarations as they were); `src/DrivenHost/HostControl.cs:63-110`
(a game host's own methods, named there as string literals beside those declarations - the drift this task
ends); `src/Economicon.Sim/WorldTunables.cs:130-230` (how a world holds what its modules registered, in
ordinal ID order, and how a second registration fails the load naming both modules);
`src/Economicon.Sim/World.cs:232-246` (`TunableCount`/`GetTunable`, the shape `ConsoleCommandCount`/
`GetConsoleCommand` follows). No outside source was opened: the question is which of this repo's assemblies
may name which, and another engine's console says nothing about that.
**Chosen:** declarations in `Economicon.Core`, the registry in `Economicon.Session`. An entry declares itself
as `ConsoleEntry(Name, Takes, Means)` with `ConsoleArgument(Name, Kind, Means, Optional)` - the shape the
control API's methods already declared, so `econ call`'s listing is unchanged byte for byte and no method's
name or answer moved. **To move it later:** the registry is one 75-line file with one constructor and one
property; moving it to Core costs handing in the world's commands as a list instead of the world, and moving
the declaration types anywhere above Core costs `ModuleBuilder.AddConsoleCommand` its argument type, which
every pack that registers a console command would have to be rebuilt against.

### Decision: a registration declares a console command in T1; running it comes in T2 (T1, 2026-12-24)
**Options:**
- *Declaration alone* (chosen). `AddConsoleCommand` takes the name, the help and the arguments, and nothing
  else. This is exactly what T1's list asks for, and it follows what the control API already does in this
  repo: `ServedMethods` declares every method's name, help and arguments, `ServedWorld.TheMethodsOverTheRun`
  holds the code that runs them, and the two are joined by name
  (`src/Economicon.Cli/ServedWorld.Methods.cs:43-74`). Costs: `AddConsoleCommand` gains a parameter in T2.
- *Declaration and body together now.* A module would hand in what its command does as well. But the values
  of its arguments only exist once a typed line has been read, which is T2's work and T2's syntax decision,
  so a body built now would either not see its arguments or would fix the shape of a parser that does not
  exist. Rejected as building a caller's parameter before the caller.
**Sources:** `src/Economicon.Cli/ServedMethods.cs`, `src/Economicon.Cli/ServedWorld.Methods.cs:43-74`,
`src/Economicon.Cli/CallCommand.cs:41-110` (declarations checked against the command line before a request is
sent), read this session.
**Chosen:** declaration alone in T1. T2 adds what a command does and the values it is given in one step, with
the console session that reads them.

**Follow-up noticed (not a task).** `tests/Economicon.Cli.Rendering.Tests` failed once at the start of this
session (`Screenshot_OfAModsOwnView_HoldsTheWarmthTheModsWorldPublished`: "econ serve did not end" after the
5-second `Serving.Patience`) while other programs used 51% of the PC; it passed on its own and the whole fast
suite passed later at 55% load. Nothing in this task touches it. If it fails again, the shutdown patience,
not the test, is what to look at.
