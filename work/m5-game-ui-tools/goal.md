# M5 game UI and dev tools: menus, tables and charts from pack data, fast and moddable, with in-game tools on top

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Repo:** economicon

## For the owner
**Name:** Game screens and developer tools
**Summary:** The engine's own menus, buttons, tables and charts, laid out and styled from files that mods can change. It starts by proving a 10,000-row table stays smooth, and adds in-game tools for looking inside a running game, which players can switch on for modding.
**You'll get:**
- A 10,000-row table that scrolls smoothly at 144 frames a second at 1440p
- Mods restyle a screen or add new ones without writing any code
- Claude reads and clicks through the screens without needing pictures
- In-game tools to look inside a running game, also for players who mod
**Parts:**
- `m5-table-spike`: A 10,000-row table, measured first
- `m5-layout-tree`: Screens that lay themselves out
- `m5-widgets`: Buttons, lists, tabs and tooltips
- `m5-keyboard-text-entry`: Keyboard control and typing
- `m5-data-binding`: Screens fed from the game's data
- `m5-themes-text`: Styles, fonts and text mods can change
- `m5-layout-files`: Screens described in mod files
- `m5-charts`: Line and bar charts
- `m5-ui-control`: Claude reads and clicks the screens
- `m5-sample-screen`: A sample screen full of menus
- `m5-devtools-console`: In-game console, tuning and speed
- `m5-inspector-profiler`: Looking inside the running game
- `m5-replay-scrubber`: Jumping around inside a replay
- `m5-mod-dev-mode`: A modding mode players can switch on
- `m5-acceptance`: The full proof on every system

## Why
After M4 the engine opens a window, reads input and draws sprites, meshes and text at 144 fps, but there is no
user interface: no layout, no widgets, no tables or charts, no themes, and no way for a screen to show sim data
or send a player's choice back as a command. The engine's target games are "menu-driven, deep strategy games"
(design §1) that "live or die on UI" (§10). Design §13 defines M5 as the retained UI framework (layout, widgets,
themes, data binding, tables and charts, keyboard navigation), layouts as pack data, UI scale, the UI tree and
input by widget ID, dev tools built on the UI, and mod-development mode. Its acceptance: a menu-heavy sample
screen built entirely from engine UI holds 144 fps with a 10,000-row table; a data mod restyles one screen and
adds another; Claude reads and drives the screen through the control API. Design risk 3 names the retained UI
the largest single piece, which must be fast and moddable at once, and says M5 starts with its hardest case,
the large table, as a benchmark. Design risk 7 says screens get the frame/sim separation from data binding,
because view models are the published data. M6's sample C# mod ("adds ... a screen") and M7's sample game
stand on this milestone.

## Done when
- [ ] All fifteen child goals are merged and CI on `main` is green: Windows x64, Linux x64, macOS ARM64, the
      NativeAOT job (which now also publishes the sample screen's program with trim warnings as errors) and
      the hash comparison. The architecture test shows that no project in the headless stack (the control
      API's library included) and no tier L or A assembly references `Economicon.UI` or
      `Economicon.DevTools`, and that `econ` verbs that neither render nor read UI content run without loading
      them.
- [ ] **10,000-row table at 144 fps.** `econ bench` on the M5 presentation suite, run on the owner's PC in a
      quiet window, exits 0. `ui-frame-load` (defined in *Performance*) renders offscreen at 2560×1440 for at
      least 10,000 frames while the sim in the same process runs M4's heaviest tick: 99th percentile frame
      time ≤ 6.9 ms, no frame over 13.9 ms, hitch count 0, frame time as the M4 epic defines it (GPU
      included). The frame report shows that only the table's visible rows were laid out and drawn (a count
      per frame). A fast test with the `Economicon.Testing` helper shows the frame thread allocates exactly
      zero bytes per frame after warm-up while the table scrolls, sorts and takes changed rows, and `econ
      bench` reports the same at full size. An architecture test shows the sample screen is built entirely
      from engine UI: the sample's presentation assembly calls no renderer API of its own.
- [ ] **Input on the next frame.** A test injects a click on a button, a click on a table header, a Tab key,
      an arrow key in the table and typed characters in a text field while the sample screen runs offscreen.
      The first frame begun after each event shows the UI's response in its pixels (pressed state, new sort
      order, moved focus, moved selection, the typed characters), at full speed and while paused, and the
      frame report records the frame each event arrived before and the frame that drew it. A button bound to
      a command shows the command's effect in the first frame after the tick that applies it. Run in CI on all
      three systems and once on the owner's PC.
- [ ] **One layout at every size.** The sample screen laid out at 1920×1080 with scale factor 1, at
      2560×1440 with 4/3 and at 3840×2160 with 2 (the same logical size) gives the same widget tree (same
      widgets, same visible rows), with every widget's bounds equal to its logical bounds times the scale
      within one pixel. A player scale multiplier of 1.25 passed in by the host makes every logical size 1.25
      times larger and the layout reflows. Each case renders and matches its reference image in CI on all
      three systems.
- [ ] **A data mod restyles one screen and adds another.** With the sample data mod loaded (data only, no
      C#), the sample screen shows the mod's patched theme colours and font and one widget moved to another
      container, and a second screen the mod adds over existing view-model data opens from a button the mod
      adds; screenshots match their references and the UI tree shows the new screen's widgets and bindings.
      A test pack with a layout that names an unknown widget type, an unknown binding, an unknown style
      value and a duplicate widget ID fails `econ content validate` with exit 1 and each error names pack,
      file and line.
- [ ] **Claude reads and drives the screen.** The sample's program started windowed with `--control`, and
      `econ serve` running the sample world with its presentation modules handed in, answer the control API's
      UI methods. A test, run in CI on all three systems (hidden window) and once on the owner's PC with a
      visible window, reads the UI tree as JSON (each widget's ID, type, text, bounds, binding and state),
      bounded by default (a widget limit, totals, paging; the table gives its visible rows, its row total
      10,000 and a way to page rows), then by widget ID clicks a button, types into a text field, moves focus,
      scrolls the table and sorts a column. Each input shows in the next frame's UI tree and screenshot, and
      the button's command shows in a state query after the tick that applies it. No frame goes over 13.9 ms
      while the tree is read. On a machine that cannot render, `econ serve` still answers the UI tree and
      input (layout needs no GPU) and only screenshots fail, with code 3 as in M4.
- [ ] **Dev tools.** In a dev build of the sample, a bound key opens the dev tools over the running screen. A
      test drives each tool by widget ID through the control API: the console runs a module-registered
      command (one of `testmods/TestMod`'s among them) and a control API method (a state query), and shows
      each result; the inspector shows an entity's components, a store's rows paged from a 1,000,000-row
      store, a def with the pack each field came from, and an inspector view a module registered; a metric
      plot shows a live series; the profiler view lists systems by module with their tick times and the
      frame's passes with theirs; the tunables panel sets a tunable, which is applied as a command at the next
      tick and is in the command log; time controls pause, step one tick and change speed; the replay
      scrubber opens a recorded run, jumps to a tick, and the world's hash at that tick equals the
      recording's. The same release build without mod-development mode shows no dev tools and starts no file
      watcher.
- [ ] **Mod-development mode.** A release desktop build of the sample with mod-development mode switched on
      (by launch option and by the public API a game's settings call) shows the dev tools; editing a layout,
      a theme and a text file in an unpacked pack folder shows each change within 1 s with no frame over
      13.9 ms; editing a def's value reloads through M3's hot reload, now reaching the game host, within M3's
      reload rules (a refused reload shows M3's reason); an edit with an error keeps the old content and
      shows the error with pack, file and line in the dev tools and the log.
- [ ] **Mods.** `testmods/TestMod.Presentation` (no tier) registers a generated view model over a store
      `testmods/TestMod` publishes, a widget type of its own that a layout file uses by ID, a screen in its own
      test pack bound to its view model, a dev tools panel and a theme style class, and adds its own UI bench
      scene that appears in the `econ bench` report; `testmods/TestMod` registers a console command and an
      inspector view through its module. A data-only test pack restyles the dev tools through the same theme
      path. Tests prove each. No engine file names either mod.
- [ ] **Visibility.** `econ bench --json` reports, for each UI scene, the M4 frame-report fields plus widgets
      laid out, rows laid out and drawn, glyph runs rebuilt and view-model changes applied per frame. `econ
      info --json` lists `Economicon.UI` and `Economicon.DevTools` as presentation assemblies with no sim
      tier, each with its declared public API files (§12). `econ content validate --json` lists every screen,
      theme and text table loaded, by ID, with its pack.
- [ ] `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built against `main`, with no file in that
      repo changed.

## Scope
**In** (the M5 row of design §13 and the §4.6, §9 and §10 items it names, nothing more):
- `Economicon.UI` grows into the retained UI (§10): a widget tree, flex-like layout in logical units with a
  scale factor (display scale times a player multiplier passed in by the host), layout cached and recomputed
  only for what changed, hit testing, clipping and scrolling, drawing in the UI pass batched through M4's
  renderer, glyphs through M4's atlas.
- Widgets (§10): text, button, list, table, tabs, tooltip, chart, plus the text field, checkbox and number
  field the dev tools need, and scroll containers. Tables draw only their visible rows, sort by a column and
  select rows.
- Keyboard navigation (§10, §13): focus, focus order, Tab and arrows, activation and cancel keys as input
  binding defs (M4's mechanism) so they are rebindable. Text entry, IME composition events, key repeat as text
  and clipboard copy and paste, added to `Economicon.Platform` (left to M5 by the M4 epic).
- Lines in the renderer (§10 *Drawn things*; left to M5 by the M4 epic), used by charts. Line and bar charts.
- Data binding through source-generated view models (§10): a generator in `Economicon.Analyzers`; view models
  filled only from M4's published view data (risk 7); bindings by property name; commands a view model exposes
  by name, submitted through the host's session (principle 5); outbound sim events delivered to presentation
  (§4.7; left to M5 by the M4 epic).
- Pack content (§10 *Moddable*): screens as layout files bound by name to view models; themes; fonts and icons
  by ID (M4's pack art and fonts); text by ID in text tables per language with a fallback language, the
  localization hooks of §10 (widget text by ID, a language chosen by the host, a number formatter a game
  replaces per language, culture-independent by default).
- The UI as data (§9): the widget tree as JSON and input by widget ID (click, type, navigate, scroll, sort),
  as control API methods in `econ serve` and in a game host started with `--control`, with bounded output.
- A new `Economicon.DevTools` (§3) with the in-game dev tools of §9, built on `Economicon.UI` and themselves
  pack content: console (one registry holding the control API's methods and the console commands modules
  register through `IModule`, §4.6), world inspector (entities, stores, defs, and the inspector views modules
  register through `IModule`, §4.6), metric plots (with the downsampling of old metric data that design §9
  describes and `m2-run-reports` left to M5), profiler view with per-module timing, tunables panel, time
  controls, replay scrubber.
- Mod-development mode (§9, §7): in release desktop builds, a switch that turns on the dev tools and hot reload
  (M3's for defs, wired into the game host, which M3 did not reach; M5's own for layouts, themes and text).
- A sample screen in `samples/` (synthetic, no game meaning) and the sample data mod's restyle and new screen.

**Out:**
- Gamepad navigation in the UI (§13: built when a game needs it).
- HarfBuzz shaping, right-to-left and complex scripts (§10: when localization needs them); rich text with
  mixed styles inside one text widget; per-culture number and date formats beyond the formatter hook.
- Chart types other than line and bar; pie, scatter, area and stacked forms wait for a game that asks.
- Column resizing and reordering by the player, row filtering inside the table widget (a view model filters),
  multi-select, drag and drop, UI animation and transitions.
- A visual UI or scene editor (§1 non-goal).
- Map views, lit 3D, audio (UI sounds), more than one window, fullscreen switching.
- Reloading textures, fonts or meshes while running (left out by the M4 epic; art reload follows when a goal
  asks). Mod-development mode reloads layouts, themes, text and defs only, and def reloads keep M3's
  refusals (added or removed defs, world settings, tunable defaults, sessions with more than one peer).
- Saving player settings (UI scale, language, bindings) to disk: the host passes values in; storage (SDL
  storage, §10) is built when a game needs it.
- The mod loader and mod SDK (M6): C# mods are handed in in-process, as in M1 to M4. The dev tools never list
  packs that carry code.
- Faster backward scrubbing through snapshots kept inside replays (left out by the M2 epic).
- Any game screen, game theme, art, wording or layout. The sample screen and the engine's dev-tools theme are
  plain test data.
- Leaving presentation-only packs out of the content fingerprint (an owner question, see *Owner decides*;
  until answered the design's rule holds and every pack is in the pack list).
- Network multiplayer and server-authoritative sessions. Any change to `tradegame-game` beyond keeping its
  gate green.

## Decisions already made
- **The retained UI, its layout and charts, and the dev tools are our own** (§10, §11). No new package is
  granted by this epic. FontStashSharp arrives with M4; the view-model generator uses the compiler packages
  `m1-determinism-analyzers` added. Any other package is an owner question.
- **Presentation is tier P** (§5): floats allowed, nothing hashed, no `EconomiconSimTier`. `Economicon.UI` and
  `Economicon.DevTools` hold no statics of their own (principle 4); SDL handles stay in M4's `App`.
- **Who creates `Economicon.UI`**: whichever of `m5-table-spike` and `m4-text` reaches `main` first creates it
  (presentation, no sim tier, with its test project and declared public API files); the other adds to it. The
  same holds for `testmods/TestMod.Presentation` between M4's `m4-render-core` and any M5 child that needs it
  first.
- **Layout, binding, the UI tree and input by widget ID need no window and no GPU.** Text is measured from font
  metrics on the CPU. Fast tests, `econ serve` on a machine that cannot render, `econ content validate`
  (which loads `Economicon.UI` to check layouts, never SDL) and agents reading screens all use this path;
  drawing is a separate step over the laid-out tree.
- **The control API's library stays headless**: the UI tree and UI input methods, and the console's registry,
  are registered into it from the presentation side (the game host, or `econ serve` with presentation modules
  handed in), so nothing headless references `Economicon.UI` or `Economicon.DevTools`.
- **Fast by design** (§10): layout cached and recomputed only for what changed; long lists and tables lay out
  and draw only their visible rows; glyphs cached in M4's atlas; draw calls batched; text of a cell is rebuilt
  only when its value changes. Sorting, formatting and binding allocate nothing per frame.
- **View models are the published data** (risk 7, §4.2): a view model is filled only from M4's publications,
  taken without waiting; the frame never reads live sim state and never waits for the sim. UI-local state
  (scroll position, focus, selected tab, text being typed, sort order) lives in presentation.
- **Presentation never writes back** (§4.7): a widget's action submits a command that a view model exposes by
  name, through the host's session (principle 5, principle 6). Tunable changes, speed and pause, and console
  commands that change the world are commands too, so replays stay faithful (§9 *Tunables*).
- **Source-generated view models, no reflection** (§10, principle 8): bindings resolve property and command
  names to generated accessors at load, and an unknown name is a load error with pack, file and line.
- **Screens, themes, fonts, icons and text are pack content by ID** (§10, principle 3): a data-only mod
  restyles, rearranges or adds a screen over existing view-model data; a new view-model property needs a C#
  mod. Every widget in a layout carries an ID unique in its screen, so mods and the control API address it.
- **Resolution-independent** (§10): sizes are logical units times the scale factor; one layout serves 1080p,
  1440p and 4K.
- **Keyboard navigation keys are input binding defs** (M4's mechanism), so players and mods rebind them.
- **"Visible on the next frame"** follows the M4 epic's reading of §9: the first frame begun after the event
  shows the UI's own response; a command's effect follows at the tick that applies it.
- **The §9 frame targets are not provisional**: 144 fps at 2560×1440 (6.9 ms at the 99th percentile) in every
  sample scene and screen, the dev tools included, no frame over 13.9 ms, hitch count 0 in benchmark scenes,
  zero managed allocations per frame, input visible on the next frame. Frame time is the M4 epic's definition
  (GPU included). Measured on the owner's PC.
- **Dev tools are built on `Economicon.UI`** (§9) in `Economicon.DevTools`; their screens and theme are an
  engine pack, so a data mod restyles them like any screen. They exist in desktop dev builds, and in release
  desktop builds only when mod-development mode is on. Profiler zones stay compiled out of retail (§9), so the
  release profiler view shows system timing (always on) and frame passes, not zones.
- **The console's registry** (agents' reading of §9 "same command registry as the CLI" with §4.6, for the
  owner's review): one registry holds the control API's methods (step, run to a tick, query, snapshot, set a
  tunable, submit a command) and the console commands modules register through `IModule` (§4.6); the in-game
  console and the control API (so `econ serve` and `--control`) run the same entries; no new top-level `econ`
  verb.
- **While a replay is being scrubbed the world accepts no new commands**; the inspector, plots and profiler
  view show the replayed world.
- **UI content outside the sim**: layouts, themes and text do not affect the sim and are reloaded on the
  presentation side without a tick-boundary swap; def reloads go through M3's path unchanged.
- **Sample and test content is plain test data** (as in M4): numbered rows, generated values and series,
  neutral colours, the M4 test font. How any game looks is that game's own theme.
- **The owner games on this PC** (workflow doc): the GPU is shared. As in M1 and M4 (owner, 2026-12-09), new
  baselines may be recorded on a busy PC and re-recorded later in a quiet window; a budget measured while other
  lanes run or while he plays is judged as measured (a pass stands, a miss is re-measured on a quieter PC).
  The 144 fps *Done when* item is judged in a quiet window.
- **Code stays AOT-compatible** (principle 8): `IsAotCompatible` on every new library; the NativeAOT job
  publishes the sample screen. **Native Windows only** for builds, tests and measurements; Linux and macOS
  are checked in CI. **Implementation choices are researched** and recorded (workflow doc, *Decide with
  evidence*).

## Approach
The hardest case first, then the framework under it, then data, then the tools, then the proofs.
1. `m5-table-spike` settles design risk 3 before anything else is built: a 10,000-row table with changing
   rows, scrolling and sorting, measured as a CPU benchmark (layout and the UI draw list) with a test font. It
   needs nothing from M4, so it can merge early, and its storage and change-tracking choices become the base
   the layout child generalizes. The drawn run of the same scene follows in `m5-layout-tree`, where UI drawing
   is built, as soon as M4's renderer and text allow.
2. Layout, widgets and keyboard navigation build out from the table, each proving the next-frame input rule.
3. Data binding, themes and text, then layout files: what makes screens moddable and fed from the sim. The
   file-format question is parked on the first day of `m5-themes-text` and work goes on under the proposal.
4. Charts, then the UI as data through the control API, then the sample screen with its data mod.
5. Dev tools on the finished framework, then mod-development mode, then the full proof at size.
Rejected: one large UI goal (M0's first goal grew from 9 tasks to 24); widgets first and the table last (risk 3
puts the table first); a spike that also waits for M4's drawing before it can merge (it would hold every M5
child behind M4's last children); an adopted UI library or immediate-mode dev tools (§10 and §11 make the UI
and dev tools ours, and §9 makes the dev tools moddable screens); reflection-based binding (principle 8);
binding to live sim state with a lock (§4.2); a scripting layer in layout files (§7.1 rejects interpreters;
logic lives in view models and commands).

## Performance
Every number is measured on the owner's PC in a Release build by `econ bench`, offscreen at 2560×1440 unless
stated, with frame time as the M4 epic defines it. Every frame path allocates exactly zero bytes after warm-up.
CPU-only scenarios run through `econ bench`'s existing scenario mechanism (`m1-measurement`); drawn scenes join
the presentation suite `m4-frame-bench` adds, and record their baselines, once it is on `main`. The design
gives the frame budget, the hitch line, the input rule, zero allocation, the 10,000-row table and the three
resolutions; it gives no widget counts, change rates or tool sizes, so those are provisional, as in M1 and M4:
each child measures its scene early; a provisional budget that is met stands; one that cannot be met is parked
as a question with the measurements while tasks that do not depend on it go on. A child may tighten a
provisional number, never loosen one.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 1 `m5-table-spike` | `table-load` CPU-only: one table of 10,000 rows × 8 columns (text, `long` and `Fixed64` values), 1,000 rows' values changing every frame, scrolling one row per frame, re-sorted by a changing column once per second; layout and UI draw list only, fixed-advance test font, at least 10,000 frames | median ≤ 1 ms; 0 bytes per frame; rows laid out ≤ visible rows + 2 (a count) | §13 (10,000 rows); §9 (allocation); §10 (visible rows only); provisional (scene, median) |
| 2 `m5-layout-tree` | `table-load` drawn: the same scene on the general layout tree with real glyphs, at least 10,000 frames | median ≤ 2 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms; 0 bytes per frame; rows laid out and drawn ≤ visible rows + 2 (a count) | §9 (6.9 / 13.9 ms, allocation); §10; provisional (median) |
| 2 `m5-layout-tree` | `layout-load`: 5,000 widgets in nested rows and columns, one widget's text changing every frame; then a scale change | median ≤ 0.3 ms per frame for layout and UI draw list; widgets re-laid out per frame ≤ the changed widget, its ancestors and the siblings they move (a count; 0 when nothing changed); the full re-layout after a scale change causes no frame over 13.9 ms | provisional (scene, median); §10 (cached layout); §9 (hitch) |
| 3 `m5-widgets` | `widgets-load`: 2,000 widgets of every kind, pointer hover moving every frame, a tooltip opening every 30 frames | median ≤ 1 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms; 0 bytes per frame; a click's response in the first frame begun after it | provisional (scene); §9 |
| 4 `m5-keyboard-text-entry` | typing into a text field of up to 256 characters and moving focus across `widgets-load` | the typed character and the focus move in the first frame begun after the event; 0 bytes per frame after warm-up | §9 (input, allocation); provisional (256) |
| 5 `m5-data-binding` | `bind-load`: a view model of 10,000 rows × 8 columns published from 10,000 entities, 1,000 rows changed per tick | sim side median ≤ 0.5 ms and 0 bytes per tick; frame side taking a publication median ≤ 0.5 ms and 0 bytes per frame; the frame waits 0 times; rows re-laid out = changed visible rows (a count) | §4.2; provisional (as M4's `publish-load`) |
| 6 `m5-themes-text` | switching theme and language while `table-load` runs | loading and validation off the frame thread; no frame over 13.9 ms during the switch; text lookup by ID 0 bytes | §4.2, §9 (hitch) |
| 7 `m5-layout-files` | loading and opening a screen of 5,000 widgets from a pack while `table-load` runs | parsed and validated off the frame thread; no frame over 13.9 ms; first frame of the new screen ≤ 250 ms after the request | §4.2, §9 (hitch); provisional (250 ms) |
| 8 `m5-charts` | `chart-load`: 16 line series of 100,000 points, one point appended to each every frame, plus a bar chart of 200 bars | median ≤ 1 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms; 0 bytes per frame; points drawn per series ≤ 2 per pixel column (a count) | provisional (scene); §9 |
| 9 `m5-ui-control` | the UI tree of the sample screen read every frame for 1,000 frames over the control API; inputs by widget ID | no frame over 13.9 ms (serialization off the frame thread); answer within 100 ms; default answer ≤ 200 widgets with totals; each input's response in the next frame; 0 bytes per frame when no tree is asked for | §9 (hitch, input, bounded output, allocation); provisional (100 ms, 200) |
| 10 `m5-sample-screen` | the sample screen windowed and offscreen at 1920×1080, 2560×1440, 3840×2160; CI | renders and matches its references on 3 OS; the input rule of row 3; no time budget on CI runners | §13 acceptance; §10 (resolution); §9 (input) |
| 11 `m5-devtools-console` | dev tools open over `table-load`, the console running one command per frame; dev tools closed | open: 99th percentile ≤ 6.9 ms, no frame over 13.9 ms, 0 bytes per frame; closed: 0 bytes per frame and median added ≤ 0.05 ms | §9 (budget, hitch); provisional (0.05 ms) |
| 12 `m5-inspector-profiler` | inspector paging a 1,000,000-row store, plots of 32 series and the profiler view of 200 systems, open over `table-load` while the sim runs M4's heaviest tick | 99th percentile ≤ 6.9 ms, no frame over 13.9 ms; queries answered at the tick boundary (while paused too), never from live state on the frame thread; each metric series uses the same memory after 1,000 and 1,000,000 ticks (downsampling) | §9; §4.2; provisional (sizes) |
| 13 `m5-replay-scrubber` | jumping to tick 9,000 of a 10,000-tick `core-load` replay with 8 threads | no frame over 13.9 ms; re-simulation off the frame thread with progress each frame; its tick median within 10 % of `core-load`'s `econ bench` median at 8 threads | §4.2, §9 (hitch); provisional (10 %) |
| 14 `m5-mod-dev-mode` | editing a layout, a theme and a text file while the sample screen runs; mode off | change visible ≤ 1 s after the save; no frame over 13.9 ms; mode off: no file watcher and 0 bytes per frame | §9 (hitch); provisional (1 s) |
| 15 `m5-acceptance` | `ui-frame-load` (below) while the sim runs M4's heaviest tick, at least 10,000 frames | 99th percentile ≤ 6.9 ms, no frame over 13.9 ms, hitch count 0; 0 bytes per frame | §13 acceptance; §9 (budget); provisional (scene shape, frame count) |
| 15 `m5-acceptance` | regression budget, all UI scenes, owner's PC | fail when median is over baseline by 10 %, or 99th percentile by 25 % | provisional (owner, 2026-12-06, as in M1 and M4) |
| 15 `m5-acceptance` | nightly CI, all UI scenes | as M4's nightly row: every scene completes with 0 bytes per frame; CPU-side frame time against the runner's own baselines with a looser budget; GPU times reported, not judged | §9 (nightly); provisional (looser budget) |

**`ui-frame-load`** (provisional shape): the sample screen with its 10,000-row table bound to published sim
data, 1,000 rows changing per tick, the table scrolling continuously and re-sorting once per second, a line
chart appending a point per tick, tabs and tooltips on screen, dev tools closed. **Heaviest tick** is the M4
epic's definition.

Developer-loop time: no new limit. UI fast tests lay out without a GPU or render small offscreen targets (each
fast test at most 1 s); full-size scenes are slow tests or `econ bench` runs. Each child's summary states the
full gate's time before and after.

## Moddability
M3 gives packs, defs and patching; M4 gives art, fonts and bindings in packs; M6 gives the mod loader, so C#
mods are still handed in in-process (`testmods/TestMod` for sim code, `testmods/TestMod.Presentation` for UI).
What a mod reaches in M5:
- **Screens** are layout files in packs by ID: a data mod adds a screen, or adds, patches, replaces, moves or
  removes a widget of an existing screen by its ID, through M3's patch operations.
- **Themes** are pack content: a data mod patches colours, fonts, sizes and spacing per widget type or style
  class, or adds a style class.
- **Text** is pack content by ID per language: a data mod replaces text or adds a language.
- **Fonts and icons** are pack files by ID (M4's path).
- **Navigation and dev-tools keys** are input binding defs (M4's path).
- **View models**: a data mod binds to existing property and command names only; a C# mod adds a generated
  view model or property over its own published stores.
- **Widgets**: a C# mod registers a widget type by ID that layout files use like an engine widget.
- **Dev tools**: their screens and theme are an engine pack a data mod restyles; a module's console commands
  and inspector views (§4.6), and its metrics, systems, tunables, stores, entities and defs, appear in the
  tools through the same registries as the engine's; a C# mod adds a dev tools panel as a screen.
- **Benchmarks**: a mod's presentation assembly adds its own UI bench scene with its own baseline.
- **UI as data**: every widget, a mod's included, is in the UI tree and takes input by its ID.
- Engine numbers a game or mod would tune (row height defaults, tooltip delay, scroll step, plot memory per
  series) are theme data or passed in by whoever builds the host, so they can move into content without a
  rewrite.
- No hooks, callbacks or options are added for modders. Not in M5: mod-supplied shaders (§10), C# mod loading
  (M6).
Proof: the **Mods** and **A data mod restyles** items in *Done when*, and one such item in every child except
the spike (as in M4, the spike proves speed; a mod's table arrives with `m5-layout-tree`).

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** every implementation choice the design leaves open, with a
decision record: the widget tree's storage and change tracking, the layout algorithm within "flex-like", how
virtualization works and whether rows in one table may differ in height, the sort method and its tie-break,
caching of cell text, the generator's attribute shape and change-version scheme, focus order rules, IME
candidate placement, line drawing, chart axis and tick placement, the plot downsampling method, the UI tree's
JSON shape and paging within the bounded-output rule, the console's command syntax, the shape of an inspector
view registration, the default dev-tools key (a rebindable binding), what a "dev build" is, how
mod-development mode is switched on beyond a launch option and a public API, how the scrubber shows progress,
the reference-image comparison and tolerance (it must catch a widget moved by a few pixels), scene shapes
within the provisional sizes, and the shapes of theme, text and layout defs under the proposal below until the
owner answers.
**Owner decides (park in questions.md):**
- **The file formats modders write screens, themes and text in, parked by `m5-themes-text` on its first day;
  work goes on under the proposal and he reviews it after the fact.** Proposal: defs in the JSON format the M3
  epic already settled for defs (its position-carrying reader: comments, trailing commas, pack, file and line in
  every error), patched with M3's operations, with `{name}` placeholders in text. The alternative is a markup
  format of our own for layouts. A modder-facing format is costly to change once mods ship.
- **Presentation-only packs and the content fingerprint, parked by `m5-layout-files` on its first day.** Design
  §7 puts the whole pack list in the fingerprint (`m3-fingerprint`), so a restyle mod would stop players without
  it from joining a multiplayer session. Leaving packs that hold only layouts, themes, text, art and fonts out of
  the pack list is a departure from §7. Until answered, the design's rule holds.
- **Departure from §3 for `Economicon.DevTools`, parked by `m5-devtools-console` on its first day unless the
  owner's answer to M4's presentation-order question already covers it; work goes on under the proposal.**
  Extending the M4 proposal: `Economicon.DevTools` references `Economicon.UI`, `Economicon.Render`,
  `Economicon.Platform`, the game host project and the headless stack; the host never references DevTools; a
  game's composition root (the sample's program here) adds the dev tools to its host.
- The look of the engine's dev-tools theme beyond plain test data; any wording a player would read beyond test
  text.
- Loosening any budget, provisional or not; re-recording a baseline; any new package; an OFL-licensed font.
- Anything that weakens "renders on 3 OS" or the UI tree check on a machine that cannot render.
- Any owner-controlled file a child's goal.md does not grant; any other departure from the design; a design
  decision with a significant trade-off that is costly to change later (workflow doc, *Stop for the owner*).

## Risks and unknowns
- **The table may not fit the frame** (risk 3). Text for 8 columns of changing values, sorting 10,000 rows and
  layout are each a few hundred microseconds. The spike measures each on the CPU before anything is drawn, so a
  miss is found while the design can still change; a miss is parked with the measurements. Drawing cost is
  measured by `m5-layout-tree` as soon as M4's renderer and text are on `main`.
- **M4 is far from done.** `m4-gpu-spike` and `m4-platform-input` are in flight, `m4-render-core` is drafted,
  and the other M4 children are not yet drafted. M5 names them by the M4 epic's folder names; drawing, text,
  binding to publications, bench-scene and control API tasks are ordered last in each child and marked blocked
  until those reach `main`.
- **Text measurement without a GPU** depends on `m4-text`'s font interface. Until it is on `main`, the spike
  and the layout child measure with a fixed-advance test font and swap to the real interface when it lands; if
  FontStashSharp's dependencies are still unanswered, M4's generated test rasterizer serves.
- **The file-format and fingerprint questions** change modder-facing behaviour. A different format answer
  costs the parser tasks of `m5-themes-text` and `m5-layout-files`; the patch and binding model on top stays.
- **IME on three systems.** SDL3 reports composition events; CI tests them by injection only. A check with a
  real IME on the owner's PC is listed as a follow-up if none is installed there.
- **The view-model generator is a second source generator** after M2's binary one: incremental generation, AOT
  and the public API analyzer must agree; `m5-data-binding` spikes the generator first.
- **Replays have no checkpoint snapshots** (M2 *Out*), so scrubbing backward re-simulates from the start; long
  replays scrub slowly. A replay that crosses a recorded hot reload stops there, as M3 decided. Kept as M2 and
  M3 chose; faster scrubbing is a follow-up.
- **Dev tools ship in release builds** (behind mod-development mode): the assembly must trim and publish under
  NativeAOT with no warnings, and must cost nothing when the mode is off.
- **The GPU is shared with the owner's games**: fast tests stay small; one lane at a time across all epics
  records a baseline (M4's rule).
- **Agent rules mention no UI work** (`.claude/rules/performance.md`, `tests.md`, `visibility.md`,
  `moddability.md`). Agents cannot edit them; the owner updates them as children land.
- **Context size.** Each child's goal is long; plan each widget, tool and format piece as its own task.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
2. Run the sample screen with the command in `m5-sample-screen`'s summary.md: scroll the 10,000-row table,
   sort a column, switch tabs, hover for a tooltip, Tab through the screen; everything responds at once.
3. Run it again with the sample data mod: the screen is restyled and a button opens the mod's new screen.
4. Press the dev tools key: the console, inspector, plots, profiler view, tunables, time controls and replay
   scrubber each open over the running screen.
5. In a quiet window: `dotnet run -c Release --project src/Economicon.Cli -- bench <the M5 UI suite> --json`:
   exit code 0, every scene listed with its frame times, hitch count 0 and its baseline.
6. Start the sample with `--control` and run the steps in `m5-ui-control`'s summary.md: the UI tree comes
   back as JSON and a click by widget ID shows on screen.
7. Start the release build with mod-development mode on, edit a layout file in the sample pack, and see it
   change on screen.
8. Read the answers to the parked questions (the file formats, the fingerprint, the dev tools' place) and each
   child's `summary.md`: numbers, assumptions, follow-ups.

## Breakdown
"On main" lists the M1 children each child needs merged; everything from M0 is assumed. "Waits on" lists M2, M3
and M4 children by folder name; tasks that need them come last in the child. Every drawn scene waits on
`m4-render-core` for drawing and on `m4-frame-bench` for its place in `econ bench`'s presentation suite and its
baseline, and those tasks come last. "Depends on" lists the M5 children that must be merged before this child
merges. Every child that creates a project adds its declared public API files. Each child is a feature goal
sized for 6 to 8 tasks.
1. `m5-table-spike` (feature): creates `Economicon.UI` unless `m4-text` already has (see *Decisions*); the
   smallest retained widget tree; a table widget over a row source (rows by index, changed-row ranges) with row
   virtualization, column layout, sort by a column with a stable tie-break, cell text rebuilt only on change,
   and the UI draw list (quads and glyph runs) it would hand the renderer; text measured with a fixed-advance
   test font; the CPU-only `table-load` scenario with its allocation test and baseline; decision records on
   storage and change tracking for `m5-layout-tree` to build on. Proves no exit criterion alone; no mod item
   (a spike, as in M4). On main: `m1-measurement`. Waits on: nothing. Depends on —.
2. `m5-layout-tree` (feature): the general widget tree and flex-like layout (rows, columns, sizes, padding,
   gaps, grow and shrink, alignment, min and max) in logical units; the scale factor from display scale times
   a player multiplier; cached layout with change propagation; hit testing, clipping, scroll containers; the
   table moved onto it without leaving its CPU budget; `layout-load`; the three-resolution layout test on the
   CPU; then the UI pass batched through the renderer with real glyphs and the drawn `table-load`. Mods:
   `TestMod.Presentation` shows a table over its own rows inside a container of its own. On main:
   `m1-measurement`. Waits on: `m4-render-core` (drawing), `m4-text` (real glyphs and metrics),
   `m4-platform-input` (display scale), `m4-frame-bench` (drawn scenes in `econ bench`). Depends on
   `m5-table-spike`.
3. `m5-widgets` (feature): text, button, list, tabs, tooltip and checkbox; pointer hover, press, click and
   wheel routed by hit testing; table row selection and header sorting by click; widget state for the UI tree;
   the next-frame response test for each; the C# widget-type registry by ID; `widgets-load`. Mods:
   `TestMod.Presentation` registers its own widget type. Waits on: `m4-platform-input` (real pointer events;
   injected state first), `m4-game-host` (the next-frame test in a running host). Depends on `m5-layout-tree`.
4. `m5-keyboard-text-entry` (feature): focus, focus order, Tab and arrow navigation in lists, tabs and tables,
   activate and cancel; navigation actions as binding defs; text entry, IME composition, key repeat as text
   and clipboard events added to `Economicon.Platform` with test injection; the text field (caret, selection,
   copy, paste) and the number field in fixed buffers; the typing budget. Mods: a data mod rebinds a
   navigation key. Waits on: `m4-platform-input` (the platform events and binding defs), `m3-defs-binding`
   (binding defs). Depends on `m5-widgets`.
5. `m5-data-binding` (feature): a generator spike, then the view-model generator in `Economicon.Analyzers`
   (properties and commands by name, change versions, list properties for tables, no reflection); binding
   widgets by name, with an error for an unknown name (pack, file and line come with `m5-layout-files`); view
   models filled from M4's publications without waiting; a button's command submitted through the host's
   session; outbound sim events delivered to presentation; `bind-load`. Mods: `TestMod.Presentation`
   generates a view model over `TestMod`'s published store. On main: `m1-determinism-analyzers` (generator
   tasks), `m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities` (`bind-load`). Waits on:
   `m4-publication`, `m4-game-host`, `m2-commands-events` (commands, outbound events), `m2-play-sessions`.
   Depends on `m5-table-spike`, `m5-widgets`.
6. `m5-themes-text` (feature): on day one parks the file-format question; themes (colours, fonts, sizes,
   spacing per widget type and style class) and style resolution; fonts and icons by ID; text tables by ID per
   language with fallback, `{name}` placeholders filled from bindings, the number formatter hook, the language
   chosen by the host; loading off the frame thread; themes and text as pack defs with M3's patching; the
   switch budget. Mods: a data mod patches a theme colour and font and replaces a text. Waits on:
   `m3-content-packs`, `m3-defs-binding`, `m3-inheritance-patching`, `m4-text` (fonts by ID), `m4-pack-art`
   (icons by ID). Depends on `m5-widgets`.
7. `m5-layout-files` (feature): on day one parks the fingerprint question; screens as layout files in packs
   (under the parked format) building the widget tree; widget IDs unique per screen; widget types, bindings and
   style classes checked at load with pack, file and line; adding, patching, moving and removing widgets and
   screens through M3's operations; opening screens by ID; screens, themes and text tables listed by `econ
   content validate` (loading `Economicon.UI`, never SDL); the opening budget. Mods: a data mod moves a widget
   and adds a screen over existing view-model data. Waits on: `m3-content-packs`, `m3-defs-binding`,
   `m3-inheritance-patching`. Depends on `m5-widgets`, `m5-keyboard-text-entry`, `m5-data-binding`,
   `m5-themes-text`.
8. `m5-charts` (feature): lines in `Economicon.Render` (width in logical units, batched); series reduced to at
   most two points per pixel column; line and bar charts with axes, labels and a hover tooltip, bound to
   view-model series; `chart-load`. Mods: `TestMod.Presentation` charts its own series. Waits on:
   `m4-render-core` (lines; reduction and axes first), `m4-frame-bench`. Depends on `m5-widgets`,
   `m5-data-binding`.
9. `m5-ui-control` (feature): the UI tree as JSON (ID, type, text, bounds, binding, state) with the bounded
   default, totals and paging, table rows paged; input by widget ID (click, type, navigate, scroll, sort),
   first as an in-process test API without a GPU, then as control API methods registered from the
   presentation side into `econ serve` (presentation modules handed in, answering on a machine that cannot
   render) and into a host started with `--control`; serialization off the frame thread; the control budget.
   Mods: `TestMod.Presentation`'s widget in the tree and driven by ID. Waits on: `m2-control-api`,
   `m4-control-screenshots`. Depends on `m5-widgets`, `m5-keyboard-text-entry`, `m5-layout-files`.
10. `m5-sample-screen` (feature): the sample screen in `samples/` (tier L sim modules publishing 10,000 rows, a
    presentation assembly with its view models and no drawing of its own, layout, theme and text in the
    sample's base pack, synthetic data); tabs, lists, the table, a chart, buttons that submit the sample's
    commands, tooltips, a text field; the architecture test that the sample draws only through engine UI; the
    sample data mod's restyle, moved widget and added screen; the input test; the three-resolution and
    player-scale renders in CI on all three systems with reference images; the sample added to the NativeAOT
    job. Proves "one layout at every size" and "a data mod restyles one screen and adds another". Waits on:
    `m4-sample`, `m4-sample-ci` (host program and CI render pattern). Depends on `m5-layout-files`,
    `m5-charts`, `m5-ui-control`.
11. `m5-devtools-console` (feature): on day one parks the §3 question unless M4's answer covers it; the new
    `Economicon.DevTools` (screens and theme as an engine pack); the dev tools overlay on a bound key, in dev
    builds; the console over one registry of the control API's methods and module-registered console
    commands (`IModule`), the same entries the control API runs; the tunables panel (typed, ranged; changes as
    commands); time controls (pause, step one tick, speeds 1 to 5, as commands at a scheduled tick); the open
    and closed budgets. Mods: `TestMod`'s console command and tunable; a data mod restyles the dev tools. On
    main: `m1-world-schedule`. Waits on: `m2-commands-events` (tunables), `m2-control-api`, `m4-game-host`
    (speed and pause), `m4-frame-bench`. Depends on `m5-layout-files`, `m5-keyboard-text-entry`.
12. `m5-inspector-profiler` (feature): the downsampling of old metric data in the series ring buffers (bounded
    memory however long a run, in the headless diagnostics); metric plots over live series; the world
    inspector (entities, stores paged, defs with each field's pack, and inspector views modules register
    through `IModule`) through state queries answered at the tick boundary; the profiler view (systems by
    module with tick times, frame passes, captured hitches with their zones in dev builds, system timing only
    in release); the inspector budget. Mods: `TestMod`'s store, metric, systems and inspector view in the
    tools; `TestMod.Presentation`'s own panel. On main: all of M1. Waits on: `m2-queries-watches`,
    `m2-run-reports` (per-module time), `m3-defs-database`, `m3-inheritance-patching` (field provenance),
    `m4-frame-bench` (frame hitch capture). Depends on `m5-devtools-console`, `m5-charts`.
13. `m5-replay-scrubber` (feature): opening a recorded run in the host; play, pause, step; jumping to a tick by
    re-simulating off the frame thread with progress; checkpoint hashes checked while scrubbing; M3's stop at a
    recorded hot reload shown with its reason; no new commands while scrubbing; the inspector, plots and
    profiler on the replayed world; the scrub budget. Mods: a replay of `TestMod`'s scenario scrubbed with its
    stores in the inspector. On main: all of M1, `m1-acceptance` (`core-load`). Waits on: `m2-replays`,
    `m4-game-host`. Depends on `m5-devtools-console`, `m5-inspector-profiler`.
14. `m5-mod-dev-mode` (feature): the switch (launch option and public API) in release desktop builds; dev
    tools loaded only when on; presentation-side reload of layouts, themes and text, with the old content kept
    on an error; M3's def hot reload wired into the game host, within M3's refusals; errors with pack, file and
    line in the dev tools and the log; nothing watching and nothing loaded when off; the reload budget; the
    release build check. Mods: a data mod's layout edited live. Waits on: `m3-hot-reload`, `m4-game-host`.
    Depends on `m5-devtools-console`, `m5-layout-files`, `m5-themes-text`.
15. `m5-acceptance` (feature): `ui-frame-load` with the heaviest tick in the same process; its baseline on the
    owner's PC; the regression check and the nightly CI rows; the end-to-end control API test on all three
    systems and the owner's PC, the sample screen and each dev tool driven by widget ID; every *Done when*
    proof at full size; `TestMod.Presentation`'s scene and screen end to end; the `tradegame-game` gate.
    Proves "holds 144 fps with a 10,000-row table", "Claude reads and drives the screen" and the first and
    last *Done when* items. On main: all of M1. Waits on: `m4-frame-bench` (heaviest tick, hitch count),
    `m2-snapshots` (the autosave in the heaviest tick). Depends on every other M5 child.

### Parallel lanes (delegated, 2026-12-09)
Up to five autopilots run at once across all epics, each in its own worktree. M1 to M4 lanes keep their
slots; an M5 lane takes a slot only when no earlier-milestone child that could run is waiting for one. Starting
M5 children before M4 is merged is a scheduling choice under the owner's 2026-12-09 delegation, for his review;
no M5 child merges anything M4 still lacks. Merging to `main` follows the dependencies above, but a child may
**start** before what it depends on is merged, when most of its work does not need it:
- **Start at once:** `m5-table-spike` (all of it: it needs only `m1-measurement`, already on `main`; it creates
  `Economicon.UI` unless `m4-text` has). `m5-data-binding` may start its generator spike and generator tasks
  at once (`m1-determinism-analyzers` is on `main`); its list binding waits on `m5-table-spike`, widget binding
  and the button's command on `m5-widgets`, publications on `m4-publication`, commands on
  `m2-commands-events` and `m4-game-host`. `m5-inspector-profiler` may start its downsampling task (headless,
  needs only what is on `main`) when a lane is free.
- **Once `m5-table-spike` is on `main`:** `m5-layout-tree` (layout, caching, hit testing and the
  three-resolution test on the CPU first; drawing and the drawn `table-load` wait on `m4-render-core` and
  `m4-text`, the bench place on `m4-frame-bench`, display scale on `m4-platform-input`).
- **Once `m5-layout-tree` is on `main`:** `m5-widgets` (widget logic over injected pointer state first),
  `m5-themes-text` (format question on day one, theme and text models in code first; pack loading waits on
  `m3-defs-binding` and `m3-inheritance-patching`, fonts on `m4-text`, icons on `m4-pack-art`) and
  `m5-charts` (series reduction and axes first; lines wait on `m4-render-core`, the tooltip on `m5-widgets`,
  binding on `m5-data-binding`).
- **Once `m5-widgets` is on `main`:** `m5-keyboard-text-entry` (focus and navigation first; platform text and
  clipboard events wait on `m4-platform-input`, binding defs on `m3-defs-binding`).
- **Once `m5-widgets`, `m5-keyboard-text-entry`, `m5-data-binding` and `m5-themes-text` are on `main`:**
  `m5-layout-files` (fingerprint question on day one; the parser waits on `m3-content-packs`).
- **Once `m5-layout-files` is on `main`:** `m5-ui-control` (tree and input in process first; control API
  methods wait on `m2-control-api` and `m4-control-screenshots`) and `m5-devtools-console` (§3 question on day
  one unless already answered; the overlay, console registry and panels first; tunables and time controls
  wait on `m2-commands-events` and `m4-game-host`).
- `m5-inspector-profiler`'s tool tasks start once `m5-devtools-console` and `m5-charts` are on `main`.
- `m5-replay-scrubber` and `m5-mod-dev-mode` start once `m5-devtools-console` is on `main`; `m5-sample-screen`
  once `m5-layout-files`, `m5-charts` and `m5-ui-control` are; `m5-acceptance` once everything else is.
- One lane at a time, across all epics, records a baseline (M4's rule), so GPU work and CPU benchmarks do not
  skew each other.

A task that needs another child's work merges `origin/main` first. If that work is not on `main` yet, the task
is marked blocked with the reason "waits on `<child>` reaching main" (not an owner question); the orchestrating
session restarts the autopilot when it lands. No child's dependencies lead back to itself, so no two lanes wait
on each other. Speed budgets measured while other lanes run or while the owner plays are judged as measured: a
pass stands; a miss is re-measured once the PC is quieter before it counts.
