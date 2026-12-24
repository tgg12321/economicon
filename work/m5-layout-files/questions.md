# Questions for the owner

Nothing is waiting on you. Technical assumptions taken during the work are listed here as `A` entries as they
are made, each with what was chosen and why; the ones marked `Owner review:` are the ones worth a look.

## A1 (T1, 2026-12-23): Owner review: a screen is one file entry per widget, each naming the one that holds it
**Question:** How does a layout file describe a screen's widgets, so that the same file works for the engine's
own kinds and for a mod's, and a mod can reach one widget of a screen?

**Options:**
- *A screen written as one nested block of widgets.* The content loader refuses the shape outright: an entry
  that nests itself cannot be declared at all. Not available.
- *A screen written as one entry holding a list of its widgets.* Loads, but a mod changing one widget replaces
  the screen's whole list, and two mods changing one screen overwrite each other instead of both applying.
- *One entry per widget, each naming its screen and the widget that holds it.* Every widget has a name of its
  own, so a mod moves, changes, adds or removes exactly one and the rest of the screen is untouched. The same
  answer the look and wording work reached for styles, so a modder learns one way of writing both.

**Chosen:** one entry per widget. A test proves a widget three levels down is moved by a mod naming it and
nothing else, which was the risk the goal listed first. Each kind of widget reads the properties it wants from
the entry through one shared path, so a mod's own kind of widget is written exactly as the engine's are, and
nothing in the engine has a list of kinds to keep up to date. Order among the widgets one container holds is the
order they are written in, across the game's files and then each mod's; a widget that names no holder is at the
top of its screen.

**To change it later:** the written form of every layout file and every mod that patches one. Adding a way to
place a widget between two others later costs nothing already written.
