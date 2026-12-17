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

## A3 (T7, 2026-12-16): Owner review: decimal values are turned into text by the tool, not by the engine core

**Question:** Printing a decimal number as the shortest text that reads back to the same bits is floating-point
work, which a lockstep-tier assembly may not do, yet the stored-value printer and the state-answer writer both
live in tier L assemblies. Where does that formatting run, and how do they reach it?

**Options:**
- **A seam the caller fills (chosen).** `StoredValue` keeps the bits plus the text the caller formatted;
  `Economicon.Core.DecimalNumberText` is a public delegate the state writers take as an optional parameter and
  refuse a decimal field without, naming the store and the field. The engine ships one implementation,
  `Economicon.Cli.DecimalNumberPrinter`, and every tool path hands it in. Reachable by a mod: the delegate is
  public and the implementation is ordinary code against the public API, so a game's own tool writes one.
- **Format it in tier L with integer arithmetic only.** Shortest-round-trip formatting is a Ryu/Grisu
  implementation: over a thousand lines of long arithmetic and digit tables in .NET's own source, where any
  error shows up as a save or an answer that disagrees with what reads it back.
- **Hand the whole JSON writer to the caller.** Rejected: it would let a tool decide the shape of a state
  answer, not just how one value prints.

**Chosen:** the seam, matching what A2 already settled for drawing a decimal grid column. The special values
are still classified inside tier L with integer bit masks, so a tool cannot make a NaN print as a number.

**To change it later:** the two new stored-value kinds and the optional parameter on the four public write
entry points are declared public API; moving the formatting inside the engine would remove them and replace the
refusals, so a game or tool that prints decimals itself would have to be rebuilt. The refusal messages and the
tests naming them would change with it.

## A4 (T9, 2026-12-16): Owner review: the engine gets its own authority-tier project for the decimal demo

**Question:** Where should the engine's own decimal-grid module live, so that `econ run` can play a tier A
scenario without the engine naming the test mod?

**Options:**
- **A new tier A engine assembly, `src/Economicon.Authority` (chosen).** It carries
  `<EconomiconSimTier>A</EconomiconSimTier>`, so the build stamps it `[assembly: SimAssembly(SimTier.A)]` and
  the determinism bans that apply to tier A apply to it. `Economicon.Cli` references it and
  `ModuleCatalog.OfTheEngine` lists `DecimalLoadModule`, so the module is the engine's, reachable by any
  scenario, and `PeerGroup` refuses it for lockstep by its tier, which is the behaviour the goal wants shown.
- **Host the module in `Economicon.Cli`.** The CLI is untiered: a module living there carries no tier stamp
  and gets no determinism analysis at all, so the engine would ship a decimal-writing module nothing checks,
  and the tier refusal the scenario demonstrates would be an accident of the store types rather than the tier.
- **Point the catalog at `TestMod.Authority`.** Ruled out by goal.md: no engine file names the test mod.
- **Leave the engine without one until mods can be loaded from the CLI (M6).** The goal's own check is that
  `econ run` plays a tier A scenario today, so this does not meet it.

**Chosen:** the new assembly. `Economicon.Core` and `Economicon.Sim` are tier L, and ECON0100 errors on any
mention of `double` in a tier L assembly, so the module could not live in either; tier A is exactly what it is.

**To change it later:** the project would have to be removed from `Economicon.slnx`, the macOS gate's project
list, the presentation-architecture pin and the CLI's project reference, and its two declared public API files
deleted; the module and its scenario would have to find another home, and the four CLI tests that run the
scenario would move with it. No new test project was added: the module is tested from
`tests/Economicon.Cli.Tests`, the same way `DiagModule` (which lives in `src/Economicon.Cli`) is.

## A5 (T9, 2026-12-16): The decimal scenario ships in a single-machine scenario folder

**Question:** Where does a scenario that cannot be played as peers, nor recorded on one build and replayed on
another, belong among the committed scenarios?

**Options:**
- **A `scenarios/single-machine/` subfolder with a README (chosen).** Every file directly in `scenarios/` is
  also swept as a 2- and 4-peer run and as a JIT-record/AOT-replay pair. A decimal world is refused for peers
  by design, and tier A promises the same answers only on the same binary and CPU family, so neither sweep can
  hold for it. All three sweeps (`.github/peered-scenarios.ps1:34`, `ci.yml:179`, `ci.yml:270`) are
  non-recursive over `scenarios/`, so the subfolder is invisible to them and no CI file had to change.
- **Add the scenario to `scenarios/` and exclude it by name in the sweeps.** That is a CI edit for every sweep
  and a name list to keep in step; the next such scenario repeats the work. goal.md also says no tier A
  scenario is added to the CI hash comparison.

**Chosen:** the subfolder. `CommittedScenarioTests` keeps only files whose parent folder is named exactly
`scenarios`, so the pinned list of shipped scenarios stays as it was, and the CLI copies the subfolder to its
output with its own `Content` item so the tests and the owner can run it by path.

**To change it later:** moving the scenario up a folder would make all three sweeps pick it up and need the
by-name exclusions above.

## A6 (T10, 2026-12-16): Decimal columns are held to the existing hashing speed check, not a new one

**Question:** Does hashing a column of decimal numbers need its own benchmark scenario, or does the existing
whole-number one already measure it?

**Options:**
- **Keep the existing scenario only (chosen).** The hash resets the hasher, appends the header, then appends
  each column's bytes; it never looks at what a column holds. A decimal column and a whole-number column of the
  same width therefore produce byte forms of the same length, hashed by the same call, and the tier L
  floating-point rule makes a decimal-aware branch impossible to compile in that assembly at all. Measured on
  the owner's PC over 32,000,024 bytes, hashing decimal columns came out 0.9% to 2.4% faster than the same
  whole-number columns, inside the 5% two builds are compared by.
- **Add a decimal copy of the scenario.** It would measure the same code over the same number of bytes, add
  about 25 seconds to every engine-suite run and a second stored baseline per machine, and go stale in the
  same ways the existing one already catches.

**Chosen:** no new scenario, plus a test that keeps the claim honest:
`Hash_OfADecimalColumn_TakesTheSamePathAsAWholeNumberColumn` pins that the two forms differ at exactly the
type-code bytes and that each hash is the hash of its own form, so it fails the moment the hash starts treating
a decimal column differently. No baseline was recorded, since none was added.

**To change it later:** adding the scenario is a new entry in the engine suite plus a first baseline recorded on
each machine; nothing already built would have to change.
