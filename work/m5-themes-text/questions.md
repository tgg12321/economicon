# Questions for the owner

None parked. The format decision is the owner's, already made in goal.md under *Decisions already made*; T1
records it here as assumption A1, headed `Owner review:`, with examples.

## A1 (T1, 2026-12-23): Owner review: Looks and wording sit in the game's own content files

**Question:** In what format do a game and its mods write themes, styles and wording: the content files the
rest of the game's content already uses, or a markup format of the engine's own?

**Options:**
- **The existing content files** (the epic's proposal, chosen). A style, a theme and a text are each a def in
  the same JSON the engine already loads: comments and trailing commas allowed, every fault reported with its
  pack, file and line, and `add`, `replace`, `patch`, `remove` and `parent` already working over them. No new
  parser, no second error path, and `econ content` reads them the day a def type is registered. The cost is
  verbosity: one def per style and one per text and language, and a format no designer would call pretty.
- **A markup format of our own** (not chosen). A style sheet reads more like a designer's file and nests
  naturally. It would need its own reader, its own positions for faults, its own patching, and its own place
  in the content fingerprint, and a modder would learn two formats instead of one.

**Chosen:** the existing content files. The format is the only part of this goal a mod author is locked into,
and everything that makes a mod's life bearable (pack, file and line in every fault; the four operations;
one load order) already exists for defs and would have to be rebuilt for a format of our own.

One style, as a pack writes it:

```json
{
  "type": "engine:ui-style",
  "id": "testpack.themes:dark-table",
  "theme": "testpack.themes:dark",
  "widget": "engine:table",
  "background": "#1b1b1bff",
  "foreground": "#e6e6e6ff",
  "font": "testpack.fonts-base:body",
  "fontSize": { "pixels": 14 },
  "padding": { "left": 8, "top": 4, "right": 8, "bottom": 4 }
}
```

One text (the shape T3 loads, written here so the whole format is in front of the owner on day one):

```json
{
  "type": "engine:ui-text",
  "id": "testpack.themes:greeting.en",
  "text": "testpack.themes:greeting",
  "language": "en",
  "value": "Welcome back, {name}."
}
```

And a data-only mod patching one colour of that style, with no code at all:

```json
{
  "type": "engine:ui-style",
  "id": "testpack.themes:dark-table",
  "patch": { "foreground": "#ffd080ff" }
}
```

**To change it later:** the parsing stays behind the def layer on purpose (goal, *Risks and unknowns*), so a
different format would cost the two loading tasks and the def records, and leave style resolution, language
fallback, placeholder filling and switching untouched. What it would cost outside this repo is the part that
cannot be undone: every mod and every game pack written against this format would have to be rewritten, so
the time to reverse this is before mods ship.
