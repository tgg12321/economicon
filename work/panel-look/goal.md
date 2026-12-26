# Panels with a margin and a backdrop, and no silently ignored property

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-25, drafted by the orchestrator from the idle game's own picture; approved under the owner's
  standing instruction to work through the remaining items on the orchestrator's recommendations (2026-12-25)
- **Repo:** economicon

## For the owner
**Name:** Readable panels
**Summary:** Panels in a game get a margin and a solid background, so text no longer touches the edge or mixes with the world behind it. A pack that sets something a widget cannot use is told so.
**You'll get:**
- Any panel can have its own background and margin
- The idle game's four screens are easy to read
- Mods can use both, and are told about settings that do nothing

## Why
The idle game's screens have no margin and the yard shows through their text. Its panels do ask for a margin, on
`engine:column`, and the engine ignores it without a word: only tooltips read a widget's own `padding`.

## What is already known
- A column, row and scroll view take gap, padding and alignment from the theme style only
  (`WidgetTree.Styling.cs`, `LaidOutUnderItsStyle`); a style class of the theme works today.
- `WidgetDef.Padding` is read by tooltips only. `samples/IdleGameScreens/defs/screens.json` sets it on four columns.
- Containers have no `WidgetType`, so a style's `background` and `surface` are never drawn on one
  (`WidgetTree.Drawing.cs`). Shipped themes already set `background` on them, so drawing it for every container would
  repaint every screen, the root included. The backdrop must be asked for.

## Done when
- [ ] **A pack can give a container a backdrop.** Drawn under its children and inside the clip above it, only where it
  is asked for, so no existing picture changes by itself. A mod reaches it through packs alone, and it shows in the
  tree's JSON.
- [ ] **A property a widget's kind does not read is reported.** `econ content validate` and a normal load both name the
  pack, the screen, the widget and the field, for the engine's kinds and a mod's own alike. Every shipped pack is clean.
- [ ] **The idle game's four panel screens use both**: margins through a style class of the theme, and a backdrop that
  hides the yard behind them. Everything still fits its holder, and the pictures were looked at.
- [ ] **It costs nothing when unused**: 0 bytes allocated per frame, and the interface and layout scenarios are no
  slower than `main` on the same machine.
- [ ] **Gates and handoff**: checks green, review passed, documentation for pack authors updated, summary written.

## Out of scope
Rounded corners, borders, shadows, pictures as backdrops, and a new layout model.

## Permissions
Public API additions, defs, samples and docs of this repo. No changes to `scripts/`, `.claude/`, workflow documents or
existing goals' text, except the one wrong follow-up line of `work/m7-idle-game/summary.md` named in the plan. No
existing performance baseline is recorded again, and no check or budget is loosened.

## How the owner will check it
1. Start the idle game and open each panel: the text has a margin and the yard does not show through.
2. Add `"padding"` to a column in a pack and run `econ content validate`: it names the widget and the field.
