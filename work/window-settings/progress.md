# Progress: window-settings

## Orchestrator note (2026-12-24): how to work here
- `m5-themes-text` is on `main` (the language setting can be planned as workable). `engine-audio` and `m5-layout-files`
  are being built now: a task that needs one of them is blocked with "waits on `<goal>` reaching main".
- `m4-control-screenshots` is being merged now and changes `src/Economicon.Host` (the frame loop, the session port, the
  control server moved to `Economicon.Session`). Do the headless registry and file first, as goal.md says, and merge
  `origin/main` before the first task that touches the host or the control API.
- `crash-reports` changes the host at the same time: keep the change to the host small and in files of its own.
- **Never show or focus a window on the owner's PC, and never change its display mode:** hidden or unfocusable windows
  only. What only a visible fullscreen window can prove goes in a last task, blocked with "waits on the owner trying it".
- Tests use a player folder of their own, never the real one.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24: Planned 9 tasks

Nine and not six to eight (plan-goal step 3): goal.md has eleven *Done when* items, and two of them can only
land after other work (the example screen waits on `m5-layout-files` reaching main, the owner's-PC timings wait
on a quiet window), so they are tasks of their own at the end rather than folded into the behavior they follow.
The other seven are vertical slices in goal.md's own order: the registry and file headless (T1, T2), window
modes against SDL (T3), the engine's settings through the host (T4), the restart (T5), the mod and determinism
proofs (T6), then the JSON commands (T7).

- **Risks first.** The two things that could stop the goal are proved inside the first task that needs them, not
  as spikes: the player's folder per system and the file's format in T1 (its first criterion is the decision
  record), and SDL's fullscreen behavior in T3, which is also where the display list and the placement rules
  are settled. T3 depends on nothing, so it can be taken early if T1 or T2 stalls.
- **Hidden windows only.** T3, T4 and T5 open windows; every one of them is hidden and unfocusable and no test
  changes a display's mode. What only a visible fullscreen window can show stays with the owner (goal.md, *How
  the owner will check it*).
- **Merge before the host.** T4 is the first task that touches `src/Economicon.Host` and T7 the first that
  touches the control API; both merge `origin/main` first (`m4-control-screenshots` and `crash-reports` are in
  the same files). T1, T2, T3 and T6 are clear of them.
- **Volumes.** T5 covers window mode, display, interface scale, bindings and language; `engine-audio` is not on
  main, so volumes are not a criterion anywhere. They join through the same registry when that goal lands.
- **Settings files this goal may change.** T7 adds a verb and a control method, so the CLI's declared public API
  file and `Economicon.Platform`'s and `Economicon.Host`'s change with the public members each task adds; T1 adds
  no project, so `Economicon.slnx` and the `.github/*.slnf` files stay as they are. Each change gets its reason
  here when it is made.
- **The last *Done when* item** (the full check green on all three systems and `tradegame-game` unchanged) is no
  task: `finish-goal` confirms the full check and the pull request's CI once, at the end.

## 2026-12-24: T1 - the player's folder and the settings registry

`Economicon.Platform` gained `PlayerFolder` (where one player's files for one game live) and `PlayerSettings`
(every declared setting of a run), with `WholeSetting` and `ChoiceSetting` as the handles a declarer keeps and
reads through. Headless: no SDL, no window, nothing in the simulation's reach.

- `PlayerFolder.ForGame(game)` answers the per-user place under the game's name and touches no disk;
  `PlayerFolder.At(path)` hands any caller a folder of its own, which is how every test and a portable install
  stay away from the real one. A game name that is a path, blank, `.` or `..`, or holds a character the system
  refuses in a name, is refused.
- `PlayerSettings` holds one row per declared setting and one column of `long` values: a whole setting's number,
  a choice's option index. A declarer reads through its handle, so a read is an array index and never a lookup
  by text; a set works by ID, because only a player's own action sets one and that never happens on a frame.
- Refusals name the setting: a second declaration of one ID (saying what it was declared as), a default or a
  maximum that contradicts the range, a choice with no options or a default that is not one of them, a set of an
  ID nobody declared, a set of the wrong kind ("is a choice and cannot be set as a whole number"), a number
  outside the range and an option that was not declared (the message lists the options). A refused set changes
  nothing.
- Two kinds and not three: `Whole` and `Choice` cover every setting this goal names (display and interface scale
  are whole numbers, window mode and language are choices). An on/off setting has no consumer yet, so it is not
  built (code-quality rule).

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 255.3s` (build, fast tests, guard scan).
27 new tests in `tests/Economicon.Platform.Tests`: `PlayerFolderTests`, `PlayerSettingsTests`,
`PlayerSettingsAllocationTests.Value_ReadingBothKindsOfSetting_AllocatesNothing` (0 bytes over 1,000 reads of
both kinds after 20 warm-ups). Each new behavior was proved to bite: with the range check in `SetWhole` removed
the two out-of-range tests fail, and with the folder pointed at the program's own folder
`ForGame_AGameName_IsUnderTheUsersOwnPlaceAndNotTheProgramsFolder` fails.

**Looked at it:** `[Environment]::GetFolderPath('ApplicationData','DoNotVerify')` on this PC answers
`C:\Users\Trenton\AppData\Roaming`, so `PlayerFolder.ForGame("tradegame")` lands at
`C:\Users\Trenton\AppData\Roaming\tradegame` and the folder was not created. `econ` has no settings verb yet
(bench, bisect, call, compare-pictures, content, diag, diff, hash-trail, help, info, inspect, replay, rules,
run, serve, sweep): listing and setting from the CLI and the control API is T7, which is where this gets its
agent-visible surface.

**Notes for review:** `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed because the task adds the
settings registry, the two handles and the player's folder to the engine's public API, which a game and a mod
both call. `tests/Economicon.Platform.Tests/Economicon.Platform.Tests.csproj` gained
`ConcurrentGarbageCollection=false` and a reference to `Economicon.Testing`, both of which the allocation test
needs (`Allocation.Measure` refuses a host that collects in the background).

**Follow-ups (not tasks):** nothing guards `PlayerSettings` against two threads, because nothing yet sets a
setting off the frame thread; T4 decides which thread a set runs on and adds what that needs. `SettingKind` is
internal until something public has to name a setting's kind, which is likely T7's JSON.

### Decision: where the player's folder sits on each system (T1, 2026-12-24)
**Options:**
- `Environment.GetFolderPath(SpecialFolder.ApplicationData)`, one call in the runtime, which answers the roaming
  application-data folder on Windows, the application-support folder on macOS and the XDG config home on Linux.
  The runtime's Unix source reads `XDG_CONFIG_HOME` and falls back to `$HOME/.config` for `ApplicationData`
  (`LocalApplicationData` is the data home, `$HOME/.local/share`), and on macOS both members answer
  `NSApplicationSupportDirectory`. `SpecialFolderOption.DoNotVerify` returns the path without an access check
  and without creating anything; the default option returns an empty string where the folder cannot be read,
  and `Create` makes it.
- SDL's `SDL_GetPrefPath(org, app)`, which SDL is also the source of truth for. Its wiki documents the Windows
  result as `C:\Users\bob\AppData\Roaming\My Company\My Program Name\`, and the Windows source builds it from
  `CSIDL_APPDATA` and creates the directory. But its Linux example is `/home/bob/.local/share/My Program Name/`,
  the XDG *data* home, which is the wrong half of the spec for settings; it creates the folder at the moment it
  is asked where the folder is; it returns an unmanaged string the caller frees; and it would put SDL under a
  registry that has to work headless, where the tests run without a display.
- A hand-written path per system (`%APPDATA%`, the application-support folder, `$XDG_CONFIG_HOME`). It is what
  the runtime already does, so it would be the same three branches written twice, with our own bugs in them.

**Sources:** learn.microsoft.com/en-us/dotnet/api/system.environment.specialfolder;
github.com/dotnet/runtime, `src/libraries/System.Private.CoreLib/src/System/Environment.GetFolderPathCore.Unix.cs`
(the `XDG_CONFIG_HOME` and `NSApplicationSupportDirectory` branches and the `DoNotVerify`/`Create` handling);
wiki.libsdl.org/SDL3/SDL_GetPrefPath; github.com/libsdl-org/SDL, `src/filesystem/windows/SDL_sysfilesystem.c`;
specifications.freedesktop.org/basedir/latest (`XDG_CONFIG_HOME` defaults to `$HOME/.config`).

**Chosen:** `GetFolderPath(SpecialFolder.ApplicationData, SpecialFolderOption.DoNotVerify)` joined with the
game's name. It is the only option that lands in the config place and not the data place on Linux, it is free of
SDL and of the file system, and it is one line the runtime maintains per system. The folder is created by
whoever first writes to it (T2), not by asking where it is, which is what keeps a test that only asks from
leaving anything behind.

### Decision: the settings file's format and name (T1, 2026-12-24)
**Options:**
- JSON, `settings.json`, through `System.Text.Json` with a source-generated context. Already in the repo
  everywhere a file is read or written (`src/Economicon.Cli/EconJsonContext.cs` and every `*Json.cs` beside it),
  AOT-safe through source generation, and an agent and the control API read it with no new code. Comments are
  not part of the format, so nothing in the file can explain itself to a player who opens it.
- TOML, `settings.toml`. Easier for a player to edit by hand and it keeps comments, but no TOML reader ships
  with .NET: it would need a package the goal does not name, which the workflow doc would have us park for the
  owner rather than build, for a file a player is not meant to edit by hand.
- An INI or a key-per-line file of our own. No package and trivial to write, but it cannot nest, every value is
  text that each reader parses itself, and a second format in a repo that already reads and writes JSON
  everywhere is a cost with nothing bought.

**Sources:** the repo's own use of `System.Text.Json` source generation (`src/Economicon.Cli/EconJsonContext.cs`,
`src/Economicon.Platform/InputStateJson.cs`); the workflow doc's *Build or adopt* rule for a package the goal
does not name.

**Chosen:** JSON in `settings.json` in the player's folder, written through a source-generated context, which
T2 builds. It is the format the repo already uses, it needs no package, and the same file an agent reads through
the CLI is the one on disk. A player who wants to change a setting uses the game or the CLI, not an editor, so
losing comments costs nothing.
