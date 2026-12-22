# Themes and text: styles, fonts, icons and wording as pack content a data mod can patch

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude from the approved epic; approved by the owner 2026-12-22 (approved the epic's children together, with Claude's recommendations; reviews decisions after the fact)
- **Parent:** m5-game-ui-tools
- **Repo:** economicon

## For the owner
**Name:** Looks and wording kept in files
**Summary:** Colours, fonts, spacing, icons and every piece of text move out of code and into content files. A game can switch its look or language while running, and a mod can change either without any programming.
**You'll get:**
- Restyle every screen by editing files, no code needed
- Several languages, with a fallback when a line is missing
- Switching look or language in play without a stutter
- Mods can change one colour or one sentence on its own

## Why
Widgets from `m5-widgets` take their colours and sizes as plain values and their text as strings, both set
in code. Design section 10 wants themes, fonts, icons and text to be pack content reached by ID, so that a
data-only mod restyles a game. This is child 6 in the epic's *Breakdown*
(`work/m5-game-ui-tools/goal.md`), and `m5-layout-files` and the developer tools build on it.

## Dependencies
**Start once `m5-layout-tree` reaches `main`,** with the models and defs, which touch no widget. **Applying
styles and text to widgets waits on `m5-widgets`,** and **filling placeholders from a view model waits on
`m5-data-binding`** reaching `main`.

| Child | What this goal uses |
|-------|---------------------|
| `m3-content-packs` | packs, load order, `ContentLookup` |
| `m3-defs-binding` | `DefTypeRegistry.Add<TDef>`, `ContentLoad.Of` with `ContentStage`, `BoundDef.WhereOf`, `ContentError` |
| `m3-inheritance-patching` | `add`, `replace`, `patch`, `remove`, and `parent` |
| `m4-text` | `FontLibrary.RegisterFromPacks`, `Load`, `TryFace`; `GlyphSupply` |
| `m4-pack-art` | `PackArt`, `IRenderer.LoadTexture(NamespacedId)`, `ArtTexture` |

The pattern to copy is `InputBindingDef` with `InputBindings.Load` in `src/Economicon.Platform`: an
immutable record, a JSON context, and a load stage that checks values and reports pack, file and line.

**Missing on `main`, or shaped differently from what the epic assumed. This goal deals with each one:**

- **Def fields have a fixed set of kinds** (`DefFieldKind`): whole numbers, `Fixed64`, truth, text, references, lists, nested records, and three rule kinds. There is no colour, enum, map or float. A colour is written as text and checked by this goal's stage; so is a choice such as alignment.
- **A patch merges fields but replaces a list whole** (`MergedFields`). A theme or language held as one def with a list inside could not be patched one entry at a time. Hence one def per style and one per text and language.
- **The host gives its renderer no art source.** `GameHost`'s constructor creates `Renderer` without the optional `ArtSource`, so `LoadTexture` by ID throws in a hosted game. Icons need that parameter.
- **`FontLibrary.Load` reads every new font on the thread that calls it.** During a switch it must be called off the frame thread; the frame thread only asks `TryFace`. Check that registering a font while a load runs is safe before relying on it.
- **`econ content` reports `defsChecked: false`** for def types its own registry lacks. Checking themes and text there belongs to `m5-layout-files`; do not add it here.

**Clearing a wait.** Merge `origin/main` into the goal branch first. If the dependency is still absent, mark
the task blocked with "waits on `<child>` reaching main" and go on. It is not an owner question.

## Done when
- [ ] **The format question is logged on day one** as an "Owner review:" assumption (see *Decisions already made*), with one short example each of a style, a text and a patch, and what a change would cost later.
- [ ] **Themes load from packs and resolve.** Tests load a theme with colours, fonts, sizes and spacing per widget type and style class, and check the resolved style of each widget for: type only, type and class, a class that overrides some fields, a missing class, and a theme built on another. Each value's source pack can be asked for.
- [ ] **Bad content is refused with its place.** An unknown style value, a malformed colour, an unknown field, an unknown font or icon ID, a duplicate text for one language, an unclosed placeholder, and a translation using a placeholder its fallback lacks are each an error naming pack, file and line. A failed load leaves the current theme and language in use.
- [ ] **Text is reached by ID and language.** Tests cover the chosen language, fallback to the default language, a text missing everywhere (its ID is shown and logged once), `{name}` filled from code and from a view model, escaped braces, and a bound value changing rebuilding only the texts that use it.
- [ ] **Numbers print the same on every machine.** The default formatter ignores the operating system's culture, proven with `WhileTheCultureIs`; a formatter registered for a language replaces it, and `Fixed64` values print exactly.
- [ ] **Switching while running is smooth and complete.** On a running host with a table, switching theme and language loads and validates off the frame thread (proven by thread, not by time), shows old values until everything is ready, and then changes every widget in one frame with no mixed picture. Text lookup by ID and warmed frames allocate 0 bytes.
- [ ] **A data mod restyles and rewords.** A test pack with no code patches one colour and one font of a base theme and replaces one text; removing the pack restores the base. Tests check resolved values and pixels. `TestMod.Presentation`'s own widget type gets its style by its type ID.
- [ ] The full gate is green in `economicon`, and in `tradegame-game` unchanged; CI is green on all three systems. The summary states full-gate time before and after, and lists every held measurement as open.

## Scope
**In:** style and theme defs, style resolution, applying them to the widgets and the table; fonts and icons
by ID; text defs per language, fallback, placeholders, number formatting; choosing language and theme from
the host; loading off the frame thread and switching; the art source on `GameHost`.

**Out:** screens in files, and `econ content validate` for UI content (`m5-layout-files`); noticing edited
files (`m5-mod-dev-mode`); the developer tools' theme. Also out: plural and gender rules, right-to-left
text, rich text inside one string, fonts chosen per character, animated or gradient styles, images as
stretchable frames, styles that depend on parent widgets, translating engine error messages, and any game's
real theme or wording.

## Decisions already made
- **The file format is the epic's proposal, taken without waiting.** Themes and text are defs in the existing content JSON: comments, trailing commas, pack, file and line in every error, patched with the existing operations, with `{name}` placeholders in text. The alternative, a markup format of our own, was not chosen. Log it on day one as an "Owner review:" assumption, because a modder-facing format is costly to change once mods ship.
- **One def per style, and one def per text and language.** That is the only shape in which a mod can patch a single entry.
- **Style lookup has two levels:** widget type, then style class over it, field by field. No selectors that depend on a widget's parents. Styles resolve once per theme change, not per frame.
- **Loading never runs on the frame thread,** and a new set replaces the old one whole.
- **The engine ships neutral defaults only.** Greys, one accent for the pressed state, the M4 test font. A game's look belongs to its own packs.
- **Themes and text are outside the simulation:** not saved, not hashed. Whether such packs count when players join each other is a question for `m5-layout-files`; change nothing there.
- **No culture from the operating system.** The host passes the language by ID.
- **No new package.** An openly licensed font is the owner's decision; use the test font.

## Approach
Six to eight tasks, in this order:

1. **Log the format decision; theme defs, checks and style resolution** in code, with no widget involved.
2. **Text defs, languages, fallback, placeholders and number formatting,** filled from code.
3. **Loading off the frame thread and swapping whole sets,** fonts included.
4. **Fonts and icons by ID,** and the art source on `GameHost`.
5. **Apply styles to every widget and the table.** Waits on `m5-widgets`.
6. **Texts on widgets, placeholders from view models.** Waits on `m5-widgets` and `m5-data-binding`.
7. **Switching in a running host, the data mod, allocation tests** and the gates.
8. **Held:** timing and baselines (see *Performance*).

**Switching.** A new font means new glyphs, and `GlyphSupply` has a pixel budget per frame, so a table full
of new glyphs takes several frames to appear. Compare: warming the needed glyphs before the swap, and
swapping at once with text missing for some frames. The first is recommended, within a bounded number of
frames and without evicting glyphs still on screen. A theme that changes sizes causes a full re-layout; the
layout goal's 13.9 ms limit for that covers it.

**Placeholders.** Parse a text once into literal parts and slots when it loads. Filling writes into a fixed
buffer; decide what a too-long result does (cut and count it) and test it.

**Considered and not taken:** one large def per theme or language (a mod could only replace it whole);
.NET resource files (compiled in, out of a mod's reach); a style cascade like the web's (costly to resolve
and hard for a modder to predict).

## Performance
Budget from the epic, on the owner's PC in Release at 2560×1440. It may not be loosened.

| Situation | Budget |
|-----------|--------|
| Switching theme and language while drawn `table-load` runs | loading and validation off the frame thread; no frame over 13.9 ms during the switch; text lookup by ID 0 bytes |

Warmed frames stay at 0 managed bytes. Style and text lookups per frame are array reads, not dictionary
lookups by string.

**Measured now:** allocation tests, the thread that loads, the count of frames a switch takes, the number of
styles resolved and texts rebuilt, and a small-size functional run of the switch in the test suite.

**Held until the owner lifts the pause on heavy performance work:** every timing on his PC, every baseline,
and adding the switch scene to the `presentation` suite of `econ bench` (which also waits on
`m4-frame-bench`, held for the same reason). These are the last task or tasks and stay blocked with that
reason. No agent runs them early, and none is ever counted as passed.

**Merging without them.** When everything else is done this goal can finish and merge. The summary then
lists each held measurement as an open follow-up with its command and budget. That is a deferral, not a pass.

## Moddability
Everything here is data. A mod adds, patches, replaces or removes a style, a theme, a text or a language
with the operations it already uses for other content; fonts and icons are replaced by shipping a file at the
same path. The test packs live in `testmods/packs`, next to `testpack-rebinding-mod`. A code mod's widget type
is styled by its registered type ID, and a mod may register a number formatter for a language. Two mods
patching different fields of one style both take effect; on the same field the later in load order wins.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** def type IDs and field names; how a colour is written;
which style fields exist (only those a widget reads today); how theme, type and class form an ID; escape for
braces; formatter interface; how glyphs are warmed; which language is the default when a pack names none.

**Owner decides (park in questions.md):** loosening the budget; a new package; adding a licensed font; a
departure from the design document. For any other significant trade-off take the recommended choice, log it
in questions.md as `A<n> (<task>, <date>): Owner review: ...`, and carry on. Any wording a player would read
beyond test text, and any look beyond neutral test values, is his: do not invent it.

## Owner files this goal may change
None. Declared public API files, project wiring, tests, test packs and settings are agent changes with a
recorded reason.

**Areas this goal owns:** theme, style and text code in `src/Economicon.UI` (new files); the art source
parameter in `src/Economicon.Host/GameHost.cs`; new test packs in `testmods/packs`.

**Shared at the same time:**
- `m5-widgets` owns the widget files. Do not edit them until it is merged; tasks 5 and 6 are blocked until then.
- **Task 5 edits every widget and the table.** `m5-keyboard-text-entry` edits lists, tabs and the table for navigation in the same period. Of the two, whichever merges second takes the other's version and adapts. Commit task 5 in small steps, one widget at a time.
- `m5-charts` adds colours for lines and axes. It keeps them as plain parameters; the goal that merges second gives charts their style entry.
- `m5-data-binding` owns property lookup by name. Use it; do not write a second one.
- Keep both sides of `PublicAPI.Unshipped.txt` conflicts.

## Risks and unknowns
- **The format is reviewed after the fact.** Keep parsing behind the def layer, so that another format would cost the parsing tasks and not style resolution, fallback or switching.
- **Glyph refills during a switch.** After an atlas refill a page is missing until its upload lands, so a language with many new glyphs could blank the table. Test with a second test font and a text of many distinct characters.
- **One def per text means many defs.** A game may hold tens of thousands. Record load time and memory for 10,000 generated texts at small scale and state it in the summary.
- **Text that grows.** Translations are longer than their source. Every widget must cope with text wider than its box; the widget tests already cover it, so rerun them with a long language.

## How the owner will check it
- `pwsh scripts/check.ps1 -Full` is green.
- The summary links the same test screen in two neutral themes and two test languages, and with the test mod loaded.
- Edit a colour in the base test pack, run the named test command from the summary, and see the picture change.
- After the pause is lifted: the switch scene in `econ bench` stays inside the budget above.
