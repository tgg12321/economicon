# Looks and wording kept in files

## For the owner
**What changed for you:**
- Every colour, size, font and sentence now lives in files
- A pack with no programming in it restyles and rewords a game
- A game swaps its look or language between two frames
**Before you merge:**
- Open the five pictures saved with this goal: two looks, two languages, one modded
- Twenty choices are written up for you to reverse; six are marked for your eye
- One speed measurement on your PC is still waiting on you to lift the pause

## Details

### What was built

Themes, styles, fonts, icons and every piece of player-facing text are now content, reached by ID and
patchable by a data-only mod.

- **Styles and themes are defs** in the existing content JSON: one def per style (one widget kind, an
  optional style class), one def per theme collecting them, a theme may name a parent. Colours are written
  `#rrggbb`/`#rrggbbaa` and premultiplied as the PNG decoder does. A bad colour, an unknown field or an
  unknown choice is a load fault naming pack, file and line, and a load that faulted publishes nothing.
- **Style resolution is two levels** — widget kind, then style class over it, field by field — resolved once
  per theme change into arrays. `WidgetTree.StyleOf(widget)` is an array read, not a dictionary lookup, and
  every value can be asked which pack it came from.
- **Texts are one def per text and language**, held in a dense `slot * languages + language` array, with a
  fallback to the default language and a missing ID shown and logged once. `{name}` placeholders are parsed
  at load into literal parts and slots, filled from code or from a view model, `{{`/`}}` escape a brace, and
  a filled text over 512 characters is cut and counted.
- **Numbers print the same on every machine**: the default formatter ignores the OS culture (proven with
  `WhileTheCultureIs`), a language may register its own, and `Fixed64` prints exactly.
- **Switching is off the frame thread and whole.** `PresentationSwitch` loads and validates on a background
  thread, warms the new set's glyphs a bounded share per frame, and publishes with a single write between
  frames, so a frame draws the whole old set or the whole new one — never a mix. Proven by thread, not by
  time. Text lookup by ID and warmed frames allocate 0 bytes over 2,000 measured frames.
- **Fonts and icons resolve by ID** through the host's art source, which `GameHost` now passes to its
  renderer; an icon no pack holds is a load fault with its place, not a blank corner.
- **Every widget and the table take their style from the theme**, the mod's own widget kind by its
  registered type ID, and the line and bar charts take their plot, grid and label colours from it too.
  The per-frame `WidgetLooks`/`ListTints`/`TabTints`/`CheckboxLooks`/`TooltipLooks` records are gone.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet test tests/Economicon.UI.Rendering.Tests          # writes the five pictures below
dotnet run --project src/Economicon.Cli -- content def --id testpack.themes:plain-table \
    testmods/packs/testpack-themes-base testmods/packs/testpack-themes-mod --json
dotnet run --project src/Economicon.Cli -- content validate testmods/packs/testpack-themes-base --json
dotnet run --project src/Economicon.Cli -- compare-pictures \
    work/m5-themes-text/pictures/widgets-pale-theme.png work/m5-themes-text/pictures/widgets-deep-theme.png --json
```

The pictures in `work/m5-themes-text/pictures/`: `widgets-pale-theme.png` and `widgets-deep-theme.png` (the
same screen in two neutral themes), `themes-base-pack.png` and `themes-base-pack-second-language.png` (the
base test pack in two test languages), `themes-with-the-mod.png` (the same screen with the data mod loaded —
its green cell fills, its wider font and its orange chart grid). Editing a colour in
`testmods/packs/testpack-themes-base/defs/themes.json` and re-running the rendering tests changes the
picture; `compare-pictures --json` answers `"verdict":"PixelsDiffer"` with the count.

### Adversary verdict

**Round 1** (2026-12-23, on `80937ab0`): **FIX FIRST**, two blocking findings, both in
`src/Economicon.UI/PresentationSwitch.cs`, both reproduced with a probe. F1: frames drawn while the off-thread
load still ran counted against the warming bound, so a slow load published the new look with none of its
glyphs warmed — *Done when* 6. F2: `Begin` did not reset `_failure`, so a load that threw was re-thrown out
of the first frame of the *next* switch, escaping the frame callback. Both became tasks T12 and T13 and were
fixed. Nothing was disagreed with.

**Round 2** (2026-12-24, on `ddf9161f`): **SHIP**, no findings. It reverted each fix and showed the matching
test goes red (F1: `GlyphsWarmed` 0 of 6; F2: the stale `ArgumentException`), restored both to green, and read
every writer and reader of the two fields for a second path to either defect — there is none. It also reviewed
T14 (the charts merge and styling, which landed after round 1) and found nothing: the `FieldCount` guard
tracks the enum itself, the colour composition survived three mutations, and the merge kept both sides.

**Disagreements:** none, in either round.

### Choices made, any of which you can reverse

Each is an `A` entry in `work/m5-themes-text/questions.md` with its options and what reversing it would cost.
Six are marked **Owner review** because they are costly to change once mods ship.

1. **A1 (Owner review)** — looks and wording sit in the game's own content files, in the format the epic
   proposed, rather than a markup format of our own.
2. **A2 (Owner review)** — a look built on another changes its headings too (a parent theme's style classes
   are inherited, not only its kinds).
3. **A3** — a gap in a line of text shows its own name instead of going blank.
4. **A4** — a price shows only the digits that mean something, not ten places every time.
5. **A5** — a number handed to a line of text carries no decimal point of its own; the language decides.
6. **A6** — a look can name a small picture beside its colours, sizes and font.
7. **A7** — a look that needs more letters than fit arrives with some text a moment late, rather than
   holding the old look on screen for good.
8. **A8** — a look sets the resting, hovered and unavailable colours as three colours of its own.
9. **A9 (Owner review)** — a look sets the size of its text, and the font stays one per screen.
10. **A10** — a look's spacing fills in only where the screen's author asked for none.
11. **A11 (Owner review)** — a placeholder in a wording names a value the screen publishes.
12. **A12** — a said text is filled into 512 characters, and a longer wording is cut and counted.
13. **A13** — a screen is told its wordings changed; its bindings do not notice by themselves.
14. **A14** — the fonts a look needs are read from the styles that name them.
15. **A15** — the engine's look and wording def types travel with the `econ` binary.
16. **A16 (Owner review)** — the focus mark is styled by a slot of its own, not by a widget kind.
17. **A17** — four style fields are new, and the delay is also a field's double-click time.
18. **A18** — the core's number reader is qualified where the interface has a name of its own.
19. **A19 (Owner review)** — a chart's colours come from its look unless the screen set them.
20. **A20 (Owner review)** — a look can name the grid a chart draws across its plot.

### Decision records

Each is a `### Decision:` entry in `progress.md` with its options, sources and evidence.

- **How a colour is written** (T1): hexadecimal `#rrggbb`/`#rrggbbaa`, over four whole numbers as
  `MaterialDef.Colour` has them — a theme full of colours still reads by eye, and it patches as one field.
- **How an optional number is written** (T1): one record per size, with `padding` the one grouped field, so
  a class that wants only a bigger font overrides only that.
- **How the wordings of every text and language are held** (T3): one dense array built at load, over a
  dictionary per language — the fallback becomes a property of the loaded set, so a frame can never see a
  half-swapped language.
- **How code hands a number to a text** (T4): a value carrying the number's bits and its kind, over
  formatting to a string first — the only option that is both allocation-free per frame and the same on
  every machine.
- **How an unknown icon ID becomes an error with its place** (T5): look the picture up in the load's packs
  first, over asking the renderer and reporting what it failed with — only the former can name the file a
  modder has to open.
- **How a new set's glyphs are warmed** (T6): warm before the swap, over swapping at once, with two bounds —
  at most 256 glyphs a warming frame (a quarter of the intake) and a bounded number of warming frames.
- **Which thread turns a character into a glyph** (T6): the frame thread while it warms, over the load's own
  thread — nothing promises a font face is safe on a third thread, and the answers cache after the first
  warming frame, so a warmed frame allocates nothing.
- **Ten thousand wordings** (T9, the risk goal.md named): a generated pack of 10,000 wordings loads in
  **Release 490 ms holding 7.7 MB** (810 bytes a wording) on this PC while it was in use. Reported, not
  judged — a timing on a PC being played on judges nothing.

### Notes for review from the check (each with its reason)

- Three tests renamed because this goal changed the behavior they covered; each replacement asserts strictly
  more than the one it replaced (verified in round 1).
- Four changes to declared public API lists (`PublicAPI.Unshipped.txt`): the `WidgetLooks`, `CheckboxLooks`,
  `ListTints`, `TabTints`, `TextFieldLooks` and `TooltipLooks` removals (widgets take their style from the
  tree now), plus the new theme, text and switch API, `PresentationContent.RegisterTheFontsTheStylesName`
  among them, because a host is what reads a look's fonts out of its packs.
- Test project wiring: `Economicon.Host.Tests` links the two pack-writing helpers and `Economicon.Cli.Tests`
  copies the two committed look packs beside the tests, so a hosted switch and the content verbs read packs
  the way every other test does.

No suppression, no skipped or removed test, no loosened budget and no re-recorded baseline anywhere in this
goal. No note hides a failure.

### Still open

**Measured 2026-12-26: `theme-switch` is inside every limit and its first record is stored (progress.md). Its
entries below are closed.**


**Held measurement (T10), by your own pause on heavy performance work.** goal.md allows the goal to merge
without it and list it here. It also waits on `m4-frame-bench` reaching `main`.

| What | Command | Budget |
|------|---------|--------|
| The switch scene in the presentation bench | `dotnet run -c Release --project src/Economicon.Cli -- bench presentation --only presentation:theme-switch` (the scene is added on `goal/held-scenes`; not measured yet) | no frame over 13.9 ms during the switch; loading and validation off the frame thread; text lookup by ID 0 bytes |

Everything else the goal measures is tested here: the thread that loads, the count of frames a switch takes,
the styles resolved and texts rebuilt, 0 allocated bytes on warmed frames, and a functional run of the switch
at small size.

**For you, from round 1, not this goal's doing.** `econ bench engine --only engine:table-load` fails its own
budget and its recorded baseline on this PC — on this branch *and* on the merge base alike (median ~12–13 µs
against a 6.5 µs baseline), while a paired comparison of the two heads is 0.91 (0.81–1.03) with 0 allocated
bytes. So this goal did not slow it: something before it, or this machine's state, has drifted from the
recorded number. No baseline was re-recorded here — that is yours to decide.

**Parked questions:** none. Every question this goal raised was decided and logged as an assumption above.

**Follow-ups, none of which the goal's own use reaches:**

1. `ThemeLibrary.Resolve` is quadratic in the number of loaded styles (1.4 ms at 400, 22.9 ms at 1,600,
   440 ms at 6,400). It runs off the frame thread, so no budget breaks.
2. The per-frame glyph share (256) is not pinned by a test; the supply's own pixel budget covers the frame cost.
3. `Premultiplied` truncates rather than rounding to nearest, so its claim to match the PNG decoder is
   untested for a channel where the two differ.
4. "A language a host chose before this load stays chosen" is unprotected by a test; nothing in the repo
   reloads content mid-run yet.
5. `LoadedTextsJson.WriteTexts` is O(n²) over wordings with no output limit — slow and large at 10,000 texts.
   It belongs with the resolved-theme verb in (10).
6. `ThemeLibrary._loaded` is read and written without `Volatile`, unlike the text library's equivalent;
   reference writes are atomic, so the only effect is a possibly stale read on a weak memory model.
7. Text numbers are rebuilt per content load, so a number a game cached itself across two loads would read
   another text; `BoundValues.Reword` re-asks, which covers every path in the repo.
8. `ThemedBy` is `internal`, so a mod hosting an engine chart inside its *own* widget kind cannot hand it the
   theme; a mod that puts the engine kind in the tree is styled for free, and a mod's own kind reads
   `tree.StyleOf(widget)`, so nothing is out of reach today.
9. A host that starts a new switch before drawing a frame never learns *why* the one before was refused; the
   log line is still written.
10. `ResolvedThemeJson`, `LoadedTextsJson`, `ThemeArtJson` and `PresentationSwitchJson` have no `econ` verb
    calling them: the CLI reads the defs a pack wrote but not what they resolve to.
11. `RegisterTheFontsTheStylesName` registers fonts for every declared theme, not only the one in use.
12. `TestMod.Presentation`'s spark kind still paints from mod constants rather than its style; the *Done
    when* for a mod's widget kind is met by its warmth bar, which is styled by its type ID.
13. The `econ` chart scene draws with no theme, so its charts are the neutral look.
14. `ChartStyle.Neutral` rebuilds the whole record on each read.
15. `MaterialDef` could take the same colour spelling, which would leave the engine with one.
16. `InfoCommandTests.InfoJson_ExitsZero_...` compares a core count read in the test host against one read in
    the child `econ` it runs, so it is fragile to this PC's affinity mask moving mid-run (see the check below).

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `ddf9161f`: **GREEN in 637.3s** (build 37.7s, tests (all)
591.3s, guard scan 8.3s), with the seven notes listed above and nothing else. Run locally as well as on CI
because this goal changed what the graphics card draws. Full-gate time on this branch is **637.3s**; the
longest recorded run of the same gate during this goal was 1,447.4s at T9, on a PC that was in use — the gate
grew no measured cost here, and the spread between those numbers is the machine, not the code.

CI has not run on the branch: the workflow starts on a pull request, a push to `main`, the nightly schedule or
a manual dispatch, and `gh workflow run` is outside the set agents may use. The pull request this finish opens
is what starts it, and nothing merges until that run is green.

**One red run before the green one, on a test this goal does not touch.** The first complete full gate failed
only `InfoCommandTests.InfoJson_ExitsZero_...`, which expected 23 job threads and was told 15. That test reads
`Environment.ProcessorCount - 1` in the test host and compares it with the same number read in a child `econ`
process; the agent job's affinity mask narrowed from 24 logical processors to 16 during the 20 minutes the
test tier took, so the two readings disagreed. The test passes on its own, `econ info --json` and the shell
agree when asked together, and the goal's diff contains no job, thread, scheduler or info-verb file. It is
follow-up 16 above, not a defect of this work. (An earlier attempt at the gate was also stopped at a time
limit without finishing, while the review agent had the machine; it produced no verdict.)

