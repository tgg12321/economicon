# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `m7-idle-rules`, `m6-mod-loader`, `m6-mod-sdk` and `m6-code-fingerprint` are on `main`. Read
their `summary.md` files first. The screen parts (restyling a screen, the code mod's screen, driving widgets by ID)
wait on `m7-idle-game`, `m5-themes-text` and `m5-data-binding`: plan them last, blocked with "waits on `<goal>`
reaching main". Everything headless is workable now.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**The plan is fixed once written.** After planning, change only `passes` and `blocked_by` of a task, never its title
or acceptance. A task added later goes at the end of the list. A task too large for one session stays open with a
progress entry saying what is left.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. Only a run
started by hand, or one on `main`, has the Mac. If a task needs such a run, push, say in `questions.md` exactly
which run, set `blocked_by` and go on with other tasks. The orchestrator starts it.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Lanes beside this one:** `m6-sample-mod` is building `samples/SampleCodeMod` from the SDK package outside the solution
and its test harness for that: read its branch (`goal/m6-sample-mod`) before building your own, and reuse what
`ModOutsideTheRepositoryTests` on `main` already gives. `m5-data-binding`, `m5-keyboard-text-entry` and `m5-themes-text`
own the interface; `m4-frame-bench` owns the presentation bench. Before `check.ps1 -Full`, look for another one running
and wait. If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## Planned 8 tasks (2026-12-23)

Eight tasks, the top of the 6-to-8 band, because the goal has four separable bodies of work (the files-only
mod, the mod with code headless, the whole-game checks over both, and the screen work) and the screen work
cannot be worked at all yet.

**What the dependencies actually look like on `main` (checked this session against `origin/main`).** Present:
`m7-idle-rules` (`samples/IdleGame` plus `samples/IdleGameMod`, `scenarios/idle-mod.json`), `m6-mod-loader`
(`src/Economicon.Mods`, `econ content code`), `m6-mod-sdk` (the four packages, `ModOutsideTheRepositoryTests`)
and `m6-code-fingerprint` (the code part of the fingerprint on saves, replay heads and session claims).
Missing: `m7-idle-game`, `m5-themes-text`, `m5-data-binding`, `m5-ui-control`, `m5-layout-files` - no summary
on `main` and, for the last four, no planned goal folder either. So **T7 and T8 are planned blocked**; the
other six are workable now. `m5-mod-dev-mode` is also missing, so the *Risks and unknowns* item about editing
the data mod showing live is not checkable this goal; it does not hold the goal.

**Two things the engine does not yet give a mod, found while planning.**
1. *No console.* There is no in-game console on `main` (`m5-devtools-console` is not planned), and the control
   API's method table is assembled by the host in `src/Economicon.Cli/ServedWorld.Methods.cs` - a module cannot
   add to it. The goal's *Decisions already made* say what a mod cannot reach is an engine defect to fix with a
   test, so T4 fixes it there rather than waiting. T4's first criterion is the decision record.
2. *Themes and language are not in content yet.* Both arrive with `m5-themes-text`, which is why the data mod's
   restyle and its language sit in T7 rather than in T1.

**The lane beside this one.** `goal/m6-sample-mod` is building `samples/SampleCodeMod` from the SDK package
outside the solution with its own build harness (`SampleCodeModBuildTests`, `RestoreSettings`,
`docs/modding/code-mods.md`). T2 reads that branch before building its own and reuses the harness if it has
reached `main`, or `ModOutsideTheRepositoryTests` if it has not; that choice is inside T2's decision record.

**Where a built mod's pack comes from** is T2's other open end: a scenario and CI's cross-machine comparison
both need the pack on disk, and the repository's precedent is a committed built assembly
(`testmods/packs/testpack-rebuilt-code`, pinned hash compared byte for byte on three systems). T2 decides
between that and building in the test and CI step; T5 then uses whatever T2 chose.

**Files outside `src/` and `tests/` the tasks are expected to touch,** each the agent's own with a reason:
`.github/ci.yml` and `.github/sample-fingerprints.ps1` or `.github/sample-validation.ps1` under T5 (the new
scenario and its cross-machine lines), and `src/Economicon.Sim/PublicAPI.Unshipped.txt` under T4. No task needs
a process file.

## T1 (2026-12-23): the data mod is the example a modder copies

The mod the rules goal shipped is now a folder a modder can be handed: a readme beside its pack, and three
tests that hold it to being files alone and the readme to being true.

**What changed.** `samples/IdleGameMod/README.md`, new: what the mod is, its two files, the four operations a
data mod has (add, replace, patch, remove), the one command that checks it, the one that plays it, and the
four steps to make it your own. `tests/Economicon.Quality.Tests/IdleGameModPackTests.cs`, new: the committed
manifest says it carries no code and declares no assembly; no file anywhere under the folder opens with the
two bytes a PE image opens with, read over the bytes rather than the extension so a renamed assembly is found
too; every path the readme names leads somewhere; the readme names both of the mod's own files and both
commands. `tests/Economicon.Cli.Tests/IdleGameModValidateTests.cs`, new: the readme's first command through
the shipped binary - the game's pack with the mod over it - exits 0, reads the defs, lists the two packs in
load order with the mod following the game it depends on, and reports neither as carrying code.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 71.4s, no "Notes for review" lines.
`IdleGameModPackTests` 5 passed, `Economicon.Cli.Tests --filter IdleGameMod` 3 passed.

**What I looked at, not only the tests.**
- `econ content validate samples/IdleGame/pack samples/IdleGameMod/pack --json` by hand: `ok` true,
  `defsChecked` true, no errors, `idle` then `idle.mod` with `reason` `follows-dependency` and `follows`
  `idle`, both `carriesCode` false, both with no assemblies.
- `econ run scenarios/idle-mod.json`: "Ran 'idle:play-the-mod': 400 of 400 ticks of 7 systems, seed 7. Pass."
  and "World built from 2 packs: idle 1.0.0, idle.mod 1.0.0". Every claim of the file passed.
- The report's own numbers, to check which row is whose rather than trusting a comment: `econ content ids`
  over the two packs gives the content slots (plate 2, gem 7, ore 12; pressworks 4, cutter 6, digsite 11), and
  `DefDatabase.AllOf<TDef>` (src/Economicon.Content/DefDatabase.cs:165) walks slots in order, so the stores'
  rows are plate, gem, ore and pressworks, cutter, digsite. The run's `idle:kinds/1/0` is 2 cutters standing
  and `idle:sales/1` is 136 gems sold for 7,825 coins: the mod's own workshop making and selling the mod's own
  good. Nothing but the mod's recipe makes a gem.

### Decision: does this goal's data mod grow out of the game's existing mod, or is a second folder added? (T1, 2026-12-23)
**Options:**
- *Grow the mod the rules goal shipped.* Read this session: `samples/IdleGameMod/pack/defs/changes.json`
  already adds a good, a recipe, a workshop kind and an upgrade, replaces four defs whole, patches four more
  (a price ceiling among them) and removes four; `tests/IdleGame.Tests/IdleGameModTests.cs` already proves
  each of those and that the fingerprint differs with the mod on; `scenarios/idle-mod.json` already plays it
  for 400 ticks with every claim passing. What the goal asks for and the folder did not have was the readme,
  the files-only proof, and the validate run. The restyle and the language cannot be built at all yet
  (`m5-themes-text` is not on `main`), so they wait for T7 whichever folder they land in.
- *Add a second data mod folder beside it.* Would duplicate all of the above, and two sample data mods that
  both depend on `idle` change what `CommittedPackTests` records as the committed load order
  (tests/Economicon.Quality.Tests/CommittedPackTests.cs:30, where the idle packs' places are already
  explained by which mod sorts ahead of which). It buys nothing: the goal wants one data mod to read.

**Sources:** the files above, all opened in this session; the two runs quoted under *What I looked at*.

**Chosen:** grow the existing mod, which is what assumption A1 proposed at planning time and what the folder
on disk supports. T1 added only what was missing.

### Decision: where does the scenario that runs the data mod live? (T1, 2026-12-23)
**Options:**
- *Move it into the mod's folder* (`samples/IdleGameMod/scenarios/`), which is what the sample data mod does
  (`samples/SampleDataMod/scenarios/pack-and-mod.json`) and what `src/Economicon.Cli/Economicon.Cli.csproj:43`
  describes as the place for "the scenarios a sample pack ships of its own". The readme would then name only
  the mod's own files. Against it: `.github/peered-scenarios.ps1:34` walks a folder and plays **every file
  directly in** `scenarios/` as 2 and 4 peers, and `src/Economicon.Cli/Economicon.Cli.csproj:22` says the same
  ("every file directly in scenarios/ is also played as peers and replayed by the NativeAOT build"). Moving
  the file out of that folder drops it from the peer sweep - a check weakened to tidy a path, which is the
  owner's call, not mine.
- *Leave it at `scenarios/idle-mod.json`.* The readme names one file the game ships rather than one of the
  mod's own. The precedent is already there: `scenarios/pack-mod-load.json` is an engine-tree scenario over
  the sample data mod's pack (tests/Economicon.Cli.Tests/SampleDataModShippedScenarioTests.cs:34).

**Sources:** `.github/peered-scenarios.ps1`, `src/Economicon.Cli/Economicon.Cli.csproj`,
`samples/SampleDataMod/scenarios/pack-and-mod.json`, all read this session.

**Chosen:** leave it where it is. Keeping the mod's run in the peered sweep is worth more than a tidier path
in a readme, and the readme's run command names a file that ships beside the game anyway, so a modder still
types one command and nothing of his own. If T4's work on "no game or engine file names either mod" wants the
file moved, the peer sweep has to be taught the new folder in the same change.

**Follow-ups noticed (not tasks).**
- The readme says a code mod "has its own example"; that example is T2's and the readme does not link it yet.
  Worth a line once T2 lands.
- `IdleGameModScenarioTests` explains which store row is which good in prose. The rows are right (checked
  above), but a reader has to trust the comment. A `econ inspect` over a saved run would show the IDs; not
  worth a task.
