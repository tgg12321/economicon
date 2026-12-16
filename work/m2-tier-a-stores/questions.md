# Questions for the owner

None parked. Assumptions taken while working are recorded here as they are made.

## A1 (T2, 2026-12-16): Owner review: each column type gets its own number in the saved form, 1 to 11
**Question:** How should a table store's saved bytes say what a column holds and how wide its values are?
**Options:** A widened one-byte-per-column code table (no new bytes, the three lockstep types keep their
numbers so existing saves and hashes are untouched, width follows from the code); a parallel width table (one
more byte per column in every table, which would change today's bytes, and a code and width that can disagree);
a flags byte splitting type and width across one byte (same cost, same disagreement to check for). The evidence
and the full comparison are in progress.md under the T2 decision record.
**Chosen:** the widened code table, blocks packed with no padding between them.
**To change it later:** the numbers are part of the saved form, so changing their order or meaning would need a
new form version and a reader for the old one. Saved worlds written before the change would have to be read
through that reader or re-created.

## A2 (T6, 2026-12-16): Owner review: decimal cells are coloured by the tool, not by the engine's own grid code

**Question:** A colour scale over decimal cells needs arithmetic on decimals, which a lockstep-tier simulation
assembly may not do (`.claude/rules/determinism.md`, design section 5). `GridStoreImage` and `FieldRamp`, which
draw every other grid column, are in tier L assemblies. Where does the decimal drawing live, and how does the
engine's grid drawing reach it?

**Options:**
- **A seam the caller fills (chosen).** `GridStoreImage.Of` takes an optional public delegate
  (`Economicon.Sim.DecimalFieldDrawing`); a decimal column with no drawing given is refused by a message
  naming the store and the column. The engine ships one drawing, `Economicon.Cli.DecimalFieldImage`, and both
  tool paths (`econ inspect --image`, `world:field-image`) hand it in. Evidence it is reachable: the drawing
  is an untiered assembly's ordinary code against the public `TableStore` API, so a game or a mod's own tool
  writes one the same way, and `PresentationArchitectureTests` already allows no untiered library but the CLI
  to reference `Economicon.Sim`, so there is no library to put it in without widening that rule.
- **Integer bits inside tier L.** Order the IEEE bits as integers and reuse today's integer ramp with no new
  seam. Rejected on the picture: over [0, 100] the bits of 1.0 are 99.36% and of 50.0 are 99.90% of the bits
  of 100.0, so 1 to 100 occupies 0.64% of the ramp (measured this session) - an effectively logarithmic,
  range-dependent picture, not the linear one every other column gets.
- **Exact normalisation inside tier L.** Decompose each value by hand into `Int128` and mix in value space
  with integer arithmetic only. Same picture as the chosen option, but 80 to 100 lines of bit code in the
  deterministic tier to avoid naming a type, for a tool path that does not need to be bit-identical.

**Chosen:** the seam, with the engine's one drawing in `Economicon.Cli`. goal.md (*Agents decide*) puts the
decimal arithmetic in "an assembly with no tier", and the CLI is the only untiered assembly that may reach a
world's stores today. The colour of a decimal cell is therefore not part of a world's hashes and never could
be, which is the right side of the line for presentation.

**To change it later:** the delegate's default is `null`, so nothing breaks if the drawing moves. Moving it
into a new untiered library means a new project, a line in `PresentationArchitectureTests`, and the two CLI
call sites pointing at it; the drawing itself and its tests move unchanged. Dropping the seam for integer bits
would change every decimal picture.
