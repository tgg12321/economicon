# The idle game's screens read well, and an enlarged interface is not cut off

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-25, drafted by the orchestrator from a recording of the game; the owner approved the cleanup on
  2026-12-25 ("Sure go ahead and clean that up")
- **Repo:** economicon

## For the owner
**Name:** Idle game cleanup
**Summary:** Fixes what looked wrong in the recording of the idle game: rows without names, raw numbers, messages and buttons that should not be there, text that is hard to read, and a screen cut off at double size.
**You'll get:**
- Tables that say what each row is
- Prices and settings in plain wording
- The game usable at half to three times the normal size

## Why
The idle game is the example people copy when they start a game. Each part works, but the screens do not explain
themselves, and one fault may be the engine's.

## What was seen (2026-12-25, `main` at `32dc98e0`)
- The goods, workshop-kind and upgrade tables have no column naming the row.
- Prices show ten decimals (`1.9041704354`).
- A new game shows "Carrying on from where you left off: 0 of 0 seconds" and a "Stop carrying on" button.
- "The yard" button is on every screen with no mod loaded. It belongs to `samples/IdleGameCodeMod.Screens`.
- The settings screen shows a raw action ID (`economicon.ui:activate answers to Return`), and its interface-size field
  is empty and drawn as a fault before anyone types.
- The selected row's text nearly disappears on the green highlight, and "Workshops" is wider than its button.
- With `economicon:interface-scale` 200 in the player's settings at start-up and `--size 840x1240`, everything outside
  420x620 pixels is neither drawn nor clickable (`ui:click` answers `covered`). Typing 200 into the settings field in
  a running game changed `pixelBounds` to 840 wide; whether that path also clips was not checked.
- The yard drawn over the headings is `panel-look`'s fix, which this branch starts from. Check it, do not redo it.

## Done when
- [ ] **The enlarged interface is whole.** The cause of the cut-off is found and fixed where it is, in the engine if it
  is the engine's, with a test that fails without the fix. Started at 50, 100, 200 and 300 per cent, and changed while
  running, every shown widget that fits the window is drawn and can be clicked.
- [ ] **Every table row names what it is**, in the wording the content gives it, so a good, workshop or upgrade a mod
  adds is named too with no game code knowing it.
- [ ] **Numbers read as money**: prices are rounded for display only. The simulation, saves and hashes are unchanged.
- [ ] **Nothing shows that does not apply**: the carrying-on line and its button only while a game is catching up, and
  the yard's button only when a loaded mod provides that screen.
- [ ] **The settings read plainly**: actions have wordings, and the size field starts with the size in use.
- [ ] **Readable at a glance**: a selected row's text stands out from its highlight in every theme the game ships, and
  every label fits its button at every size above.
- [ ] **Looked at, not only tested**: pictures of all four screens, new game, mid-game and with each sample mod.
- [ ] Gates green, review passed, documentation for pack authors updated, summary written.

## Out of scope
New game rules, content, balance, sounds or artwork, and a new layout model.

## Decisions already made
- Wording, looks and layout stay in packs, reachable by a mod. No mod's name goes into the game's own code or packs.
- Zero bytes allocated per frame still holds, and rounding for display allocates nothing per frame.
- Technical choices are the agent's, logged as "Owner review:".

## Permissions
Engine, sample and test code, public API additions, defs and docs of this repo. No changes to `scripts/`, `.claude/`,
workflow documents or existing goals' text. No existing performance baseline is recorded again, and no check or budget
is loosened. Existing picture references may change only where a fix above changes that picture, each one looked at.

## How the owner will check it
1. Start the idle game: every row has a name and prices are short.
2. Set the interface to 200 per cent in the settings: every button can still be seen and clicked.
