# Progress: mod-development mode

## 2026-12-25 - Orchestrator: what is here already
- `m5-devtools-console`, `m5-layout-files` and `m5-themes-text` are on `main`. `goal/held-measurements` is reviewed, green and on its
  way to `main`, so it is merged here: a screen's widgets are now built on any thread (`ScreenLibrary.Build`) and bound on the frame
  thread (`BuiltScreen.Bind`). A live reload of a layout should use that split.
- `goal/theme-font` is close behind: switching to a theme with another font file needs `Restyle(theme, face)`, and
  `PresentationSwitch.Begin` takes the screens to warm. Expect that shape for a reloaded theme; do not fix it here.
- `m5-sample-screen` is not on `main` yet. Only a task that needs that screen itself waits on it; use the sample scene and a
  small data-mod pack for the rest.
- Keep scratch scripts in a folder named after this goal, never at a shared name directly under `/tmp`: another lane's script
  was overwritten that way today.

## 2026-12-25 - Planned 8 tasks
Order follows goal.md's *Approach*: the switch and the off-proof first (T1), then text, themes and layouts
(T2, T3) with the error surface over them (T4), then defs through the host (T5), then the save patterns (T6),
then the data mod on three systems (T7), and the held measurements last (T8).

What the repo already gives this goal, read this session:
- The tools are composed by the game's own program, not by the engine
  (`samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`, gated by `EconomiconDevelopmentTools` in
  `samples/SampleScene.Run/SampleScene.Run.csproj`), and `tests/SampleScene.Run.WithoutTheTools.Tests`
  already proves a build that leaves them out loads no assembly of theirs. T1 turns that compile-time gate
  into a runtime one for the build that keeps the reference, and the existing test keeps proving the other
  case. CI already publishes the sample with the tools in it under NativeAOT
  (`.github/workflows/ci.yml:747`), so the goal's AOT risk is already held down; T1 keeps it that way.
- `PackWatch` (`src/Economicon.HotReload/PackWatch.cs`) already coalesces a save burst, folds an editor's
  rename-over into one edit, and restarts the watcher when the system loses track. T2 reuses it; T6 adds what
  it has not got, the file-time comparison when a burst ends.
- `PresentationSwitch` (`src/Economicon.UI/PresentationSwitch.cs`) already loads off the frame thread, warms
  glyphs over following frames and publishes a whole set with one write, and each library's `Load` stage
  publishes nothing when it reports a fault (`ThemeLibrary.Load`, `TextLibrary.Load`, `ScreenLibrary.Load`).
  That is most of "never load a half-written file" and "a mistake is safe" for the presentation side.
- `econ serve` already runs the whole def-reload loop (`src/Economicon.Cli/RunReloads.cs`: watch, prepare in
  the background, stage on the world, submit the command, record the attempt). T5's first job is to decide
  between lifting that into the engine and writing a second one; `SessionPort`'s per-tick callback
  (`src/Economicon.Host/SessionPort.cs`) is the tick-boundary seam a host would drive it from.
- The tools' screens are pack data (`packs/economicon.devtools/defs/tools.json`) with a view model of three
  text fields, so T4's message is a field and a widget, reachable by a mod like any other.

Eight tasks rather than six: the three content kinds reload by two different mechanisms (a theme and a text
are a set published by one write; a screen is rebuilt and rebound), and the def side goes through M3 and the
host instead, so each is its own vertical slice.

`m5-sample-screen` is not on `main`, so every task above uses the sample scene, its settings screen pack and a
small data-mod pack instead; no task waits on it.
