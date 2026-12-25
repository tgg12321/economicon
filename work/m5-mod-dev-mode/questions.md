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
