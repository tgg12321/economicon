# A modding mode players can switch on

## For the owner
**What changed for you:**
- Modders edit a screen, a style, wording or a value and see it live
- A mistake keeps the old version and says what is wrong
- Switched off, the mode costs the finished game nothing

**Before you merge:**
- The speed checks on your PC still wait on your pause; everything else is done
- Four choices are marked for your review below; you can reverse any of them
- Macs are only checked overnight after the merge, as you decided

## Details

### What was built
Mod-development mode is a switch a finished game turns on, by launch option (`--mod-development`) or by the
public engine API `ModDevelopmentMode`, which a game's settings screen can call. In the mode the sample
composes the development tools over its scene, watches every pack folder it opened, and feeds what was saved
to the engine's presentation reload: a saved theme, text file or screen layout reaches the running screen
within about 1 to 2 seconds on this PC, read and validated off the frame thread and put in use by one
reference swap, with focus, scroll position and typed text kept where the widget still exists. Saved def
values go through M3's own reload (`Economicon.HotReload.PackReloads`, now in the engine's public API and
driven by both `econ serve` and the game host) and land at a tick boundary. A failed reload keeps the content
in use, shows pack, file and line in the tools' own screen (pack content, so a mod can restyle it), writes one
log line, and clears when the file is fixed; a save written in pieces, a rename over the old file and many
files at once each give one reload with complete files. With the mode off, a Release run loads neither
development-tools nor hot-reload assembly and opens no watcher, and its frames allocate 0 bytes more than a
build without the tools at all.

**How to see it working.**
- `pwsh -NoProfile -File .github/sample-reload.ps1` - saves a data mod's layout over the running scene three
  times (one of them a mistake) and prints what the screen showed and when.
- `dotnet run --project samples/SampleScene.Run -- --mod-development --variant modded --open-the-tools --control`
  then `dotnet run --project src/Economicon.Cli -- ui:tree` and `econ`'s report (`presentationReloads`).
- `dotnet test tests/SampleScene.Run.WithTheModeOff.Tests -c Release` - the off-means-absent proof.

### Final review
**Round 2: SHIP, no findings.** Round 1 (FIX FIRST) found three blocking problems - "off means absent" held
only in Debug, the "no file watcher" check could never fail, and the "still being written" probe was
Windows-only - which became tasks T9 and T10. Round 2 reverted each fix and watched a test fail for it. No
disagreements with either round are recorded.

### Choices made for you to review or reverse
- A1 (owner review): the settings switch takes effect at the next start of the game, not at once.
- A2 (owner review): the game's own program watches the folders; the engine reads them again.
- A3: a reloaded wording arrives in the same frame as the look it was saved beside.
- A4: the tools keep showing a bad edit until a reload of that file succeeds.
- A5 (owner review): the reload report was written in the engine now rather than in the sample.
- A6: the sample's world now runs on the content its own packs were read into.
- A7: a reload reads its candidate in the order its host read its packs.
- A8: on Windows a save waits two seconds for whoever still holds the file open.
- A9: a file nobody can open at all is reported rather than waited for.
- A10 (owner review): only Windows can tell a save that is still being written; on Linux and macOS such a save
  is read and refused rather than waited for, so a modder there may see a refusal a Windows modder does not.

### Decision records in progress.md
- T1: how the mode is switched on - a runtime switch as a declared player setting, with the compile-time build
  kept as the release default, over a compile-time-only mode and a plugin.
- T2: what the watcher reuses of M3's pack watch - the game's program owns the watcher and the engine reads
  what it reports, over the engine owning it.
- T5: the reload driver - `econ serve`'s driver lifted into the engine as `PackReloads` and shared, over a
  second driver written for the host.
- T6: how to tell a save has finished - ask who holds the file, and compare sizes and write times for what no
  event named, over a fixed delay or waiting for the file to stop growing.
- T10: what to do where share mode cannot tell a writer apart - declare the boundary in one place with a test
  that asks the operating system itself, over a per-system probe through `/proc`.
- Smaller choices are recorded in the T3, T4 and T7 entries.

### Notes for review in the check output, with their reasons
- `samples/SampleScene.Run/SampleScene.Run.csproj` compiles one more file out of a release build without the
  tools: the new reload wiring reaches the tools.
- `Capture_OfADevelopmentBuild_HoldsTheToolsOwnPackInItsLoadOrder` renamed: it now asserts the whole load order.
- `.github/workflows/ci.yml`: the NativeAOT publish job runs the published binary with the mode, and a new
  step drives the live edit on all three systems.
- `.github/gate-rest.slnf`: the new test project needs a GPU device, so it joins that filter.
- `.github/sample-reload.ps1`: new, the script that step runs.
- Seven `PublicAPI.Unshipped.txt` files: each declares what the goal added (`ModDevelopmentMode`,
  `PresentationReload`, `ScreenReload`, `PresentationReloadJson`, `StateListing<T>`, `PackReloads`,
  `WatchFolder`, the tools' new methods and the sample's mod ids).

All twelve notes predate the final review and each has its reason in progress.md. Nothing in the review's fix
commits adds a suppression, a skipped test, a loosened budget, a re-recorded baseline or a package.

### Still open
- **T8, the held measurements.** Blocked by the 2026-12-22 pause on heavy performance runs. Budget: editing a
  layout, a theme and a text file while the sample screen runs is visible within 1 s with no frame over
  13.9 ms; with the mode off, 0 bytes per frame and no watcher. Command:
  `pwsh -NoProfile -File .github/sample-reload.ps1` on a quiet PC, with the allocation tests of
  `tests/SampleScene.Run.Tests` and `tests/Economicon.DevTools.Tests`. goal.md's *Performance* section allows
  the goal to merge without them.
- **macOS.** A push to a goal branch starts no CI run, so Windows and Linux first run on this pull request;
  macOS joins only the nightly or a hand-started run, which the owner settled on 2026-12-22. *Done when* item
  8's macOS half is met by the first nightly after the merge.
- No questions are parked unanswered.

### Follow-ups (not tasks)
- The frame thread polls the watch for a settled burst: measured over a 1000-file pack folder, 1.5 ms median
  and 513 KB on the frame thread per settle. Today's packs hold 2 to 8 files (~0.4 ms), so no budget is
  crossed, but a large pack folder would need that poll moved off the frame.
- A pack folder deleted or renamed while the game runs throws out of the watch (predates this goal; the goal
  is what puts that poll on a frame thread).
- A fourth member of the sample's tools wiring could name a tools type without the no-inlining attribute; only
  the Release off-means-absent test catches that, and the fast check builds Debug.
- A change a file system never reports, landing between an edit settling off the sweep thread and the next
  sweep, is not noticed.
- On Linux and macOS a save written in pieces more than a quarter of a second apart is read once per piece.
- The sample starts a thread per read; nothing pools them, which is fine for a development run.
- `.github/sample-reload.ps1` busy-spins while it waits for the screen, burning a core.
- Every reading of the screen in that script is a whole client process, so its milliseconds are the save's own
  time plus a poll.
- One real-folder watch test is timing-sensitive at the margin; the fast unit tests are the reliable guard.

### The check
`pwsh -NoProfile -File scripts/check.ps1` (fast): **GREEN in 267.5s** on this branch, and the adversary's own
run **GREEN in 323.7s**. `scripts/check.ps1 -Full` was run twice here and came back red both times, on
*disjoint* sets of tests - none of them in a file this branch changed, every one of them passing standalone in
Release afterwards - while a sibling worktree's session held this PC at 76 to 100 per cent CPU with 40 to 65
build processes (the second run's build alone took 271.9s against the first's 93.4s, and the fast check itself
reported "other programs used 78% of this PC during the tests"). The branch's own slow tests pass: the Release
off-means-absent run 4 of 4, the whole hot-reload suite 55 of 55 five times over, the rendering and quality
tests that flaked. This pull request's own full run on Windows and Linux is the arbiter for the gate as a
whole, and nothing merges until it is green.
