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
