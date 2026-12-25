# Questions for the owner

## A1 (T1, 2026-12-25): Owner review: the settings switch takes effect at the next start of the game
**Question:** When a game's settings call turns mod-development mode on, must the tools appear in the run
that is already going, or at the next start?
**Options:**
- *At the next start.* The mode is read once, where the program composes its host: the launch option sets it,
  and a settings screen writes the value the next start reads. The tools' two packs
  (`packs/economicon.devtools`, `packs/economicon.ui`) join the load order there
  (`samples/SampleScene.Run/SampleSceneRun.cs:103`), so nothing has to change about a load that already ran.
- *In the run that is going.* Turning the mode on would have to add those two packs to a load that has
  already happened. Design section 7 puts the whole pack list in the content fingerprint, and M3 refuses a
  reload that changes it (`src/Economicon.HotReload/ReloadPreparation.cs`, `Economicon.Sim.ReloadLimits`), so
  this needs the presentation-only-packs departure the epic has parked as an owner question
  (`work/m5-game-ui-tools/goal.md`, *Owner decides*). It would also mean composing the tools, their glyph
  atlas and their view on a frame thread that is already drawing.
**Chosen:** the next start. It keeps the fingerprint rule the design states and does not pre-empt the parked
question, and a modder who switches the mode on is about to restart anyway. The launch option covers the
same-run case for whoever wants it now.
**To change it later:** the switch's public API would gain a second path that re-runs the presentation load
with the extra pack folders and composes the tools between frames; nothing written for the next-start path
would be thrown away, and the parked fingerprint question would have to be answered first.

## A2 (T2, 2026-12-25): Owner review: the game's own program watches the folders, the engine reads them again
**Question:** Should the engine itself watch a modder's pack folders, or should a game's own program do the
watching and tell the engine that something was saved?
**Options:**
- *The engine watches.* The file watcher the engine already ships sits in the part of the engine that reloads
  a world's numbers, which the parts that draw are not allowed to reach: a rule the engine holds itself to and
  checks with a test. Taking this would mean moving the watcher out of there first, which moves published
  engine interfaces between parts and rewrites the rule's own lists.
- *The game's program watches (chosen).* A game's program is allowed to reach both halves, and it is already
  the place where the development tools are put together, so the watching sits beside them. The engine offers
  one call that says "something was saved" and does everything after it. The next task that reloads game
  numbers needs the same arrangement for the same reason.
**Chosen:** the game's program watches. It keeps the engine's layering as the design states it and costs a
game one short loop in the program it already writes; the move is still open later, and nothing written for
this arrangement would have to be thrown away.
**To change it later:** the watcher and the edit it reports would move into a part of the engine that draws,
and the test that holds the layering would list that part differently. The engine's own reload call and
everything built on it stays as it is.

## A3 (T2, 2026-12-25): A reloaded wording arrives in the same frame as the look it was saved beside
**Question:** When a reload reads new wording, should it come into use where it was read, off the drawing
thread, or wait for the frame that brings the new look in?
**Options:**
- *Where it was read.* How the wording was put in use before this goal, which is fine at startup when nothing
  is on screen yet. During a reload it would land several frames before the look, so a frame could show new
  words in the old colours, and two words on one frame could even come from different saves.
- *With the frame that brings the look (chosen).* The reading and the checking still happen off the drawing
  thread; only the moment of putting it in use moves to the frame that swaps the look. A look and a wording
  saved together then arrive together, and no frame is ever half of each.
**Chosen:** with the frame that brings the look. It is what the goal asks for ("put in use by one swap") and
it costs one extra step in a path that already had one.
**To change it later:** the reading and the putting in use would be one call again; the content load's own
path is unchanged either way, so nothing else would move.
