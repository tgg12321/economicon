# Decimal numbers in world state: table stores and components hold `float` and `double` for single-machine (tier A) worlds, saved, hashed and replayed like every other value

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-14, drafted by Claude under the owner's approval that day of the 2026-12-13 engine audit's
  finding 6: no decimal-number game state and no game-defined store can sit in the saved, hashed, same-result
  path, which the TradeGame planet port will need. The approach was researched and chosen here (see *Approach*);
  one scope question is left for the owner (see *Agents decide / owner decides*)
- **Repo:** economicon

## For the owner
**Name:** Decimal numbers in saved game state
**Summary:** Games can keep decimal numbers, like the values on a planet's maps, in the state the engine saves, checks and replays. A world that does is single-computer only, as the design already says. This is what the planet port needs to hold its maps.
**You'll get:**
- Maps of decimal values saved, loaded and replayed exactly
- Pictures and exact readouts of those maps for checking
- Multiplayer refusing such a world with a clear reason
- Mods adding decimal-valued state the same way the game does

## Why
Design §5 gives float-heavy simulations (planet generation, climate) their own tier, A: `float` and `double`,
identical across runs, thread counts and record/replay on the same binary and CPU family, and a single-machine
game (TradeGame) may run tier A systems live in its tick. Design §4.3 says the world's two storage kinds,
entity tables and grid tables, are "what the V3 planet sim already uses (`ISimStateBlock`)", and design §13 lets
the planet port start in the game repo, in tier A, after M3.

The 2026-12-13 audit (finding 6) found that nothing in the engine can hold that state. A table store column is
`long`, `Fixed64` or `ContentRef` only (`TableStore`, which refuses any other type at construction); a
component's fields are whole numbers, `Fixed64`, `EntityId` or `ContentRef` only (`ComponentLayout`); and a
game cannot register a store of its own (`ModuleBuilder` offers only table stores and components, and
`IWorldStore` is internal). So a tier A system has nowhere to keep its results that is saved, hashed and
replayed.

The V3 planet sim (its `WorldSim/State` files in the Unity TradeGame project, read for this goal) keeps its
state as fixed-size arrays per grid cell or per plate. Of the 137 typed-array mentions in its state files, 78
are `float` or `double`, 11 small `float`/`double` vectors and 48 `byte`, `ushort`, `int` or `uint`; beside them
are slot pools and plate lists that grow. Every block hashes its arrays bit for bit and counts NaN and infinite
values.

## Done when
Everything this goal uses is on `main` except the three goals named on the items marked [waits]. The items
without a mark are worked first; each [waits] item is worked once its goal is on `main` (see *Dependencies*).
- [ ] **Table store columns.** A table store (plain and grid) takes `float` and `double` columns, and also the
      whole-number widths a component already takes (`sbyte` to `uint`), read and written through the existing
      `Read<T>`/`Write<T>` by column. The construction refusal names the types a column holds. A table of only
      today's column types has today's byte form and hash, so every existing golden, recorded hash and
      baseline stays unedited. The byte form is documented (the `TableStore` remarks and `docs/formats/` if the
      table form is there) and frozen in a golden file for a table with one column of each type.
- [ ] **Component fields.** A component may hold `float` and `double` fields, alone or in a sequential struct
      with no padding (a three-number vector, for example), under the same layout rules as today. A test each
      for a lone `double`, a vector struct of `float`, and a struct refused for padding.
- [ ] **Saved and hashed as they lie.** A decimal value is written, hashed and restored as its IEEE 754 bits,
      little-endian, with nothing changed: NaN payloads, both zeros, infinities and subnormal values come back
      bit for bit and give the hash they went in with. A snapshot (in memory and read back from bytes) of a
      world with decimal columns and components restores to equal store hashes. Tests over those special
      values for both storage kinds and both widths.
- [ ] **The world knows it is single-machine.** A public read on `World` lists the stores and components that
      hold decimal numbers, by `pack:name`; it is empty for a world without any. `econ run`'s report.json
      records it. [waits: `m2-multi-peer-checks`] The session-start refusal of a world with a tier A system
      also refuses a world whose stores hold decimal numbers, naming the store (a test with a tier A store
      registered by a module with no tier A system).
- [ ] **Same result, run after run.** A tier A test module's system that updates a `double` grid and a `float`
      component with basic arithmetic gives equal hashes for the same seed twice, at 1 and 8 worker threads,
      and when recorded then replayed (on the same machine). The analyzers stay as they are: `Economicon.Sim`
      and `Economicon.Core` remain tier L with no suppression and no rule change, so the engine holds and
      copies decimal values without arithmetic on them.
- [ ] **Looking at it.** A grid store's `float` or `double` column draws as a field image (the picture and its
      value range, NaN and infinite cells drawn in a colour of their own and counted in the description).
      Scenario assertions and publications refuse a decimal column with a message naming the store, the column
      and why (a test each). [waits: `m2-queries-watches`] `econ inspect` prints decimal values exactly, as the
      shortest text that reads back to the same bits, and NaN and the infinities as JSON strings, live and from
      a snapshot.
- [ ] **Saves.** [waits: `m2-saves`] A save holding decimal columns and components loads with every store hash
      unchanged, and a store holding decimal values migrates from one store version to the next through the
      public migration API.
- [ ] **Cost and mods.** Zero-allocation tests: `Read<T>`/`Write<T>` of a decimal column, hashing it, and
      `SnapshotWriter.TrySave` of a world holding decimal stores allocate 0 bytes after warm-up. Hashing a
      1,000,000-row `double` column runs within `econ bench`'s tolerance of `hash-load`'s per-byte time on the
      owner's PC (numbers in progress.md). A test mod assembly stamped tier A registers a decimal grid and a
      decimal component through the public module API, and its system writes them (see *Moddability*).

## Scope
**In:**
- In `Economicon.Sim`: the new column types in `TableStore`, the new field types in `ComponentLayout`, the byte
  form and hashing of both, and the world's public list of stores and components holding decimal numbers.
- In `Economicon.Core` (or wherever the rasterizer is): drawing decimal columns as field images.
- The multi-peer refusal, `econ inspect` printing and save loading as the [waits] items above.
- `econ run`'s report.json line, the refusals in scenario assertions and publications.
- A tier A test module and a tier A test mod assembly under `tests/`.

**Out:**
- `DMath` for `double` (the tier A transcendentals of design §5, also out of `m1-fixed-math`). The planet port
  needs it; whether it comes here or as its own goal is the owner's question below. Until answered, this goal
  does not build it, and its test systems use basic arithmetic only.
- A public interface for a game's own store (its own byte form, hash and restore). Rejected under *Approach*;
  if the port meets state that fits neither storage kind, it comes back as its own goal with that evidence.
- Decimal values in publications to the presentation side, and in scenario assertions (both refuse, as above).
  Follow-ups once a game needs them.
- Table columns of a struct type; a table holds one number per column, so a vector is one column per element.
- The tier A cross-platform hash report of design §5 (out of `m1-ci-hash-compare` too). No tier A scenario is
  added to the CI hash comparison, which is a gate for tier L.
- Marking a tier A world's replays as playable only on the platform that recorded them (design §5). A replay
  played elsewhere still runs and reports where it diverges; a follow-up line in the summary.
- Scanning for NaN or infinite values each tick. A game that wants it writes an invariant
  (`m2-invariants-bundles`); the field image and the inspect output show them.
- Porting the planet sim, or any game decision about what it stores.

## Decisions already made
- **Tier A is the design's home for this state** (design §5, §4.3, §13): `float`/`double` with basic operations,
  identical on the same binary and CPU family; a world running it is single-machine (principle 6) and is refused
  for a multi-peer session (§8).
- **The engine's own two storage kinds hold it** (design §4.3: "both go through `IStateStore`"), so saves,
  snapshots, hashes, store hash intervals, unwritten stores not rehashed (§6), field images and queries all
  reach it with no work per game.
- **Tier L stays as it is.** Existing worlds keep their byte forms and hashes; `Economicon.Sim` and
  `Economicon.Core` stay tier L, and the float rule (ECON0100) is not loosened or suppressed. If the engine
  cannot hold decimal values without a float expression in a tier L assembly, that is parked for the owner,
  never suppressed.
- **Bits, not values.** A decimal value is stored, hashed and compared as its bits: two runs that differ in a NaN
  payload or the sign of a zero differ, which is the divergence a hash is there to catch. Tier A promises no
  more than the same binary and CPU family, where those bits repeat.
- **Zero allocation per tick** and the performance rule's allocation tests.

## Approach
**The choice: `float` and `double` as column and field types of the engine's existing table stores and
components, allowed in any world, which then reads as single-machine.** Three options were compared against
the V3 state, the design and this project's constraints.

1. **`Fixed64` and whole numbers for the planet state** (no engine change). Rejected: `Fixed64` is Q32.32,
   about ±2.1 billion with steps of about 2.3 × 10⁻¹⁰ (design §5), and the V3 state mixes physical quantities
   in SI units (areas in square metres, yearly supplies in moles, held as `double` for their range) with small
   fractions that need fine steps; porting a float-tuned physical simulation to fixed
   point is a rewrite and a retune, and the design already gives this simulation tier A. Fixed point stays the
   tier L answer for economies.
2. **A public custom-store interface** (a game registers a store with its own byte form, hash and restore).
   Rejected: the engine's tools would see only opaque bytes, so field images, `econ inspect`, scenario
   assertions, store diffs and migrations would each need the game to supply a reader, against the visibility
   rule ("a new store shows up in state queries with no extra work per feature"); each game would own its own
   byte form, hash and access checks, which is where same-result bugs come from; and the design keeps storage to
   two engine-owned kinds. The V3 state does not need it: it is fixed-size typed arrays, which a table store
   holds, and growing pools and lists, which entities hold.
3. **IEEE `float`/`double` in the engine's own stores** (chosen). It matches the V3 state's shape one array to
   one column, keeps every tool working, needs no new storage kind, and is what design §5 prescribes. The
   narrower whole-number columns come with it because the same change gives each column its own width, the V3
   state mentions 48 such arrays, and a byte grid kept as `long` costs eight times the memory and hash time.

**Steps.**
0. **Blocking rule.** Planning starts now. The items with no [waits] mark are worked first; a [waits] item is
   worked only once its goal is on `main`, rebasing on it first. The goal finishes when every item is met.
1. **An experiment first**: confirm, on this machine under JIT and NativeAOT, that basic `float` and `double`
   arithmetic in a tier A assembly repeats bit for bit across runs and thread counts, and that the analyzers let
   the engine hold the values in a tier L assembly without a float expression. The record goes in progress.md
   with the numbers; if either fails, stop and park it.
2. **Table columns**, test first: widths per column, the byte form (today's tables unchanged), the golden.
3. **Component fields**, then the special-value tests, snapshot round trips and allocation tests.
4. **The world's single-machine read** and report.json; the field images; the refusals in assertions and
   publications.
5. **The tier A test module and test mod**, determinism tests, `econ bench` numbers.
6. **[waits] items** as their goals land: the session refusal, `econ inspect`, saves.

## Performance
- **Per tick:** nothing new runs per tick. Writing a decimal column costs what writing a `long` column does: one
  flag per column handed out.
- **Hashing:** a decimal column is hashed as its bytes where they lie, like today's columns; hashing a
  1,000,000-row `double` column stays within `econ bench`'s tolerance of `hash-load`'s per-byte time on the
  owner's PC. A `float` column is half the bytes of a `double` one.
- **Allocation:** 0 bytes per call after warm-up for `Read<T>`/`Write<T>`, hashing and `TrySave` with decimal
  stores (fast-tier allocation tests).
- **Snapshots and saves:** cost grows with bytes as today; no new budget.
- **Developer loop.** No new limit; each fast test stays within the gate's 3 s.

## Moddability
A mod reaches decimal state exactly as the game does: through `ModuleBuilder.AddTableStore` and `AddComponent`
with `float` or `double` column and field types, its stores named by `pack:name` and saved, hashed, pictured
and queried by the same paths. A mod assembly that does arithmetic on them is stamped tier A
(`<EconomiconSimTier>A</EconomiconSimTier>`), and a tier A mod makes the world single-machine (design §7). The
proof: a test mod assembly stamped tier A, under `tests/`, registers a `double` grid and a `float` component
and runs a system writing them, loaded in-process the way TestMod is; the world lists its stores in the
single-machine read and they restore from a snapshot with equal hashes. No engine file names the test mod.

## Visibility
- The world's single-machine read and its report.json line name every decimal store and component.
- A decimal grid column is a picture (`m2-field-images`' rasterizer), with NaN and infinite cells shown and
  counted.
- `econ inspect` prints decimal values exactly [waits: `m2-queries-watches`].
- Every refusal (a column type a store does not take, an assertion or publication over a decimal column, a
  multi-peer session) names the store, column and reason.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- how the byte form marks each column's type and width while keeping today's tables byte for byte;
- how the engine holds decimal values in a tier L assembly (for example as raw bits handed out reinterpreted),
  within "no float expression, no rule change";
- the field image's colour scale for decimal values and where its float arithmetic runs (an assembly with no
  tier), and the colour of NaN and infinite cells;
- the names of the single-machine read and its report.json field;
- whether hashing a decimal column needs its own bench scenario: none if it is the same code path as a `long`
  column's (shown by a test), with the `hash-load` comparison recorded either way;
- test structure, internal naming and file layout.

**Owner decides (park in questions.md):**
- **Asked when this goal was drafted:** should the math functions for decimal numbers (sine, powers, roots and
  the like, which the planet sim uses and the engine does not yet have) be part of this goal, or a goal of their
  own? The engine bans the system versions in game simulation code, so the port needs them either way. A goal
  of their own is recommended: this one stays the size approved, and those functions need their own research on
  accuracy and on giving the same result run after run. Adding them here gives the port everything in one goal
  but roughly doubles it.
  **Answer:** owner, 2026-12-14: a goal of their own, `m2-decimal-math`.
- loosening any budget or re-recording an existing baseline;
- any package;
- anything that weakens a check, including any change to the float rule or a suppression of it;
- any departure from the design, such as letting a world with decimal state join a multi-peer session.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: the single-machine read and anything the field image of a decimal column adds.
- `.verified.*` golden files: the new table byte form golden and report.json's new line. No existing golden of a
  table's bytes or hash changes.
- `benchmarks/baselines.jsonl`: only a first baseline, on the owner's PC, if a new bench scenario is added.

## Dependencies and blocked work
- **On `main` now:** all of M1, `m2-binary-format`, `m2-run-reports`, `m2-snapshots`, `m2-field-images`,
  `m2-replays`.
- **[waits] items, each worked once its goal is on `main`:**
  - `m2-multi-peer-checks` (not started): the session-start refusal this goal extends to decimal stores;
  - `m2-queries-watches` (in progress): `econ inspect`, whose value printing this goal extends;
  - `m2-saves` (not started): the save and store migrations this goal's saves item uses.
- **Lands after:** those three. It does not wait on `m2-faulted-world` or `m2-invariants-bundles`, and touches
  no file they change except possibly report.json's writer.
- **Waiting on this goal:** the TradeGame planet port (design §13), together with the decimal math functions of
  the owner's question.

## Risks and unknowns
- **The float rule in tier L engine code.** Holding `double` values in `Economicon.Sim` without a float
  expression may be harder than reinterpreting bits; the first step's experiment finds out before anything is
  built on it.
- **NativeAOT and JIT.** Tier A promises the same binary; a JIT run and a NativeAOT run of the same code are not
  the same binary. The experiment records whether they agree, as a fact for the summary, not a gate.
- **Growing state.** The V3 slot pools and plate lists map to entities, whose components gain decimal fields
  here; if the port finds a shape neither storage kind holds, that is new evidence for a custom store, as a
  later goal.
- **Three goals to wait on.** The [waits] items may hold the goal open for a while; the summary says which are
  met.

## How the owner will check it
1. `pwsh -NoProfile -File scripts/check.ps1 -Full` is green, and CI is green on all jobs with no recorded hash
   changed.
2. `econ run` of the tier A test scenario named in the summary exits 0, and its report.json lists the world's
   decimal stores.
3. The field image of that scenario's decimal grid, at the path the summary gives, shows the map.
