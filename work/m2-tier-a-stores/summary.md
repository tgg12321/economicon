# Decimal numbers in saved game state

## For the owner
**What changed for you:**
- Games can keep maps of decimal numbers in saved state
- Pictures and exact readouts of those maps, for checking them
- Multiplayer refuses such a world and says which part holds them

**Before you merge:**
- Four of the choices listed below are marked for your review; reverse any you dislike
- Re-run the checks on GitHub: its Apple machines never started, and I may not restart them

## Details

### What was built

A table store column (plain and grid-shaped) now holds `float` and `double` beside `long`, `Fixed64` and
`ContentRef`, and also the narrow whole-number widths a component already took (`sbyte` through `uint`), each
column at its own width in the saved bytes. A component may hold `float` and `double` fields, alone or in a
sequential struct with no padding. Decimal values are written, hashed, snapshotted, saved, migrated and
restored as their IEEE 754 bits, little-endian, with nothing normalised: NaN payloads, both zeros, the
infinities and subnormals come back bit for bit and hash as they went in. A world that holds any decimal state
says so through `World.StoresOfDecimalNumbers`, `econ run`'s report.json records the list, and the
session-start check refuses such a world for lockstep naming the store or component. A decimal grid column
draws as a field image with its value range and its NaN and infinite counts, and `econ inspect` prints decimal
values as the shortest text that reads back to the same bits, with NaN and the infinities as JSON strings. The
engine ships its own tier A module and scenario that write decimal state, and a tier A test mod registers a
decimal grid and a decimal component through the public module API.

Because `Economicon.Core` and `Economicon.Sim` stay tier L (no floating-point expression, no suppression, no
rule change), the engine holds and copies decimal values without ever doing arithmetic on them: colouring a
decimal field and turning a decimal value into text are public seams the tool fills, and the engine's own
filling of both lives in `Economicon.Cli`.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run --project src/Economicon.Cli -- run scenarios/single-machine/decimal-load.json --threads 1 --snapshot --runs runs/decimal
dotnet run --project src/Economicon.Cli -- inspect runs/decimal/RUN/world.snapshot --json --limit 4
dotnet run --project src/Economicon.Cli -- inspect runs/decimal/RUN/world.snapshot engine:decimal-field --json --limit 6
dotnet run --project src/Economicon.Cli -- inspect runs/decimal/RUN/world.snapshot engine:decimal-field --image runs/decimal/RUN/field.png --column 1
```

`RUN` is the timestamped folder the run leaves. Its report.json holds the single-machine store list; `--image`
writes the field picture and prints its value range and NaN and infinite counts.

### The adversarial review

- **Round 1** (commit `76132a53`): FIX FIRST, one finding — the whole-form-length guard in
  `TableStore.OfTheFormIn`, which this goal rewrote, had no test, and a `||` to `&&` mutation left the check
  green; it is reached from the public store migration path on untrusted save bytes. Became T11.
- **Round 2** (commit `5a8730d8`): **SHIP**, no findings. It re-applied the mutation and a second one that
  drops the same clause, and both of T11's tests fail on each for the right reason; unmutated the fast check is
  green with the same eleven notes and no new ones, and the fix's commits touch no source, setting, golden,
  baseline or process file.
- **Disagreements:** none. Round 1's "about 16 GB" was overstated (the crafted header dies in the per-column
  byte bound instead of allocating), but a row count between 3 and about 268 million is still allocated
  without the guard, so the finding and its fix stand.

### Assumptions, for you to reverse (questions.md)

- **A1** — How do a table's saved bytes say what each column holds and how wide it is? Chose a widened
  one-byte-per-column code table (codes 1 to 11), the three existing codes unchanged, over a parallel width
  table or a flags byte. Marked for owner review.
- **A2** — Where does the arithmetic that colours a decimal grid column live, since tier L may not do it?
  Chose a public seam the caller fills, with the engine's own drawing in the CLI, over moving the grid drawing
  out of tier L. Marked for owner review.
- **A3** — Where does a decimal value become text, for the same reason? Chose the same kind of seam, matching
  A2. Marked for owner review.
- **A4** — Where does the engine's own decimal module live? Chose a new tier A project,
  `src/Economicon.Authority`, over hosting it in the untiered CLI (which gets no determinism analysis) or
  pointing the catalog at the test mod (goal.md forbids it). Marked for owner review.
- **A5** — Where does a scenario that cannot be played as peers nor recorded on one build and replayed on
  another belong? Chose a `scenarios/single-machine/` subfolder, which all three CI sweeps skip because they
  are non-recursive, over excluding it by name in each sweep.
- **A6** — Does hashing a decimal column need its own benchmark scenario? Chose no new scenario plus a test
  pinning that the two forms differ only at the type-code bytes, since the hash never looks at what a column
  holds (measured 0.9% to 2.4% faster than the same whole-number bytes).

### Decision records (progress.md)

- **T1** — How does a tier L assembly hold, copy and hash decimal values with no floating-point expression?
  Type-code dispatch over `Array.CreateInstance` plus raw byte spans, against carrying the bits in an existing
  whole-number column type; the first compiles clean under ECON0100 with no suppression.
- **T1** — Tier A arithmetic repeats: the same `float` and `double` loops gave bit-identical hashes across
  repeated runs and at 1 and 8 worker threads on this machine; the same under the build games ship as is
  recorded as a fact, not gated.
- **T2** — How the byte form marks each column's type and width (the A1 comparison, with the evidence that
  today's tables keep their exact bytes).
- **T6** — How a decimal grid column is coloured and where that arithmetic runs: mixing in value space in an
  untiered assembly, against ordering the IEEE bits as integers and reusing the integer ramp; value space wins
  on a real range, with its own colour for NaN and infinite cells.
- **T7** — How a decimal value becomes text when the formatting may not run in tier L (the A3 seam), printing
  the shortest round-trip text and quoting NaN and the infinities.
- **T9** — The tier A project and scenario folder (A4, A5); a paraboloid rather than a linear ramp for the
  field's starting shape, so the picture shows a map.
- **T10** — Whether a decimal column needs its own bench scenario (A6), with the hashing numbers: at four
  times the tested size, hashing stays linear in bytes (max/median 1.23) and allocates 0 bytes.

### Notes for review in the check output, with their reasons

- `tests/Economicon.Sim.Tests/TableStore.EveryColumnType.Bytes.verified.txt` — **new** golden freezing the 132
  bytes of a table with one column of each of the eleven types; the acceptance item asks for it and it is the
  only test that catches a reordering of the new codes. No existing golden changed.
- `tests/Economicon.Core.Tests/goldens/decimal-bowl.verified.png` — **new** golden picture; no committed
  picture held decimal cells, so none of the three existing ones changed.
- Two `TableStoreTests`/`WorldStoreTests` cases changed: they named `int` and `double` as types off the list
  and now name `ulong`, `decimal` and `string`, which still are.
- A `ComponentRegistrationTests` case whose struct held a `double` is gone (it loads now), replaced by one
  holding a `decimal`; a padding case was added for a struct whose four-byte field leaves a gap before an
  eight-byte one.
- `TryAdvance_PeersOfOneModuleListAndNoAuthorityTierSystem_...` renamed to
  `..._PeersOfWholeNumberStoresAndNoAuthorityTierSystem_...`: the condition it stands for is now both halves of
  the session-start check. Same world, same assertions.
- `PublicAPI.Unshipped.txt` changed in `Economicon.Core`, `Economicon.Sim` and `Economicon.Persistence`, and
  `Economicon.Authority` has new API files: the decimal store list, the two drawing and printing seams, the
  field-ramp description surface, the two new stored-value kinds and the new project's module.
- `.github/macos-gate.slnf` changed: the new `Economicon.Authority` project added to the gate's project list.
- `TierLEngineKeepsTheFloatingPointRuleTests.cs:21` flags as a suppression marker: it is the literal array of
  markers the test searches the engine's project files for. Nothing is suppressed; the line exists to catch one.
- `WorldStateJson.cs` reached 425 lines over the guard's 400-line limit, so the series writers moved verbatim
  into `WorldStateJson.Series.cs`, the repo's usual partial-class split.
- `InspectImageTests` has one changed `[TestCase]`: "a column the store has not" moved from column 3 to 4,
  because the fixture's store now has a column 3.

### Parked questions

None. Every question raised was decided in session; the list above is assumptions only.

### Follow-ups (not this goal's work)

- A watch over a decimal field is refused rather than printed; printing one belongs to whatever goal gives
  watches their own formatting.
- The engine's one decimal drawing and printer are `internal` to the CLI, so a game on the public API alone
  writes its own; the seams are public, the fillings are not.
- Both tier A systems do their decimal arithmetic in plain single-threaded loops, so no committed test runs
  decimal arithmetic inside a chunked job. Worth a test when a real tier A system needs one.
- The engine's decimal module keeps its grid size and five rate constants as C# constants, not pack data.
- `StoredValue`'s two decimal writers trust the caller's text, so a host printer returning e.g. `ToString("N2")`
  would produce malformed JSON. Nothing in the repo reaches it.
- Tier A equality between the JIT and the build games ship as is stays untested by design (the single-machine
  scenario folder is outside the record-then-replay sweep).
- No `econ` verb reads a save file's head; `--json` on the run summary does not print the decimal store list.
- `engine:live-query` measures 2 to 5 microseconds, too few timer ticks for its paired comparison to be stable;
  and a budget broken during an `--against` run reports without failing, which is worth deciding.
- No repo test pins the module list of `ModuleCatalog.OfTheEngine`.
- The fast tier's 3 second per-test limit has no headroom on a loaded PC: several unrelated tests tripped it
  across this goal's sessions and passed on the next run, most recently `NoTestFileButTheSampleDataPacksOwn_...`
  at 4.3s during the adversary's round 2. Nothing was changed for it; the limit is the owner's.
- The slow render test `EndFrame_OfAFrameWhoseGpuWorkIsHeavy_...` compares a frame against its own CPU submit
  time, so concurrent build load fails it too (see the check below). It wants either a warm-up that waits for a
  quiet CPU or a measure that does not divide by a CPU time this small.

### CI

**All eight jobs were green on `76132a53`** (run 49870112824: both other `check` jobs plus macOS, all three
`multi-peer` jobs, `native-aot` and `compare-trails`). That commit holds **every source change this goal
makes**; everything pushed after it is the T11 test file (+67 lines, additions only) and this goal folder's own
documents. So CI has passed on the branch's code.

The two runs since then are red for hosted-runner reasons, not for the code:

- Both macOS jobs sat queued for exactly 15 minutes and were **cancelled with no step executed** - GitHub never
  gave them a machine. `compare-trails` then failed on arithmetic alone ("Expected 4 trail files, 3 arrived");
  the three trails that did arrive (linux-x64, linux-x64-aot, windows-x64) are byte-identical at 458,945 bytes,
  sha256 `D7589B6F...F43E6EF4`.
- On the second run `check (windows-latest)` also failed, on
  `CallCommandTests.Call_OfAMethodItLists_IsAnsweredByAServedWorld("world:step")`: the served world's
  subprocess wrote no connection file inside the helper's patience. That runner took 2,199.6s over the test
  suite against 716.3s locally, and this goal changes neither `Serving.cs` nor `CallCommandTests.cs` (an empty
  diff against main). The same job passed on `76132a53`.

`gh run rerun` is outside the set of `gh` commands an agent may run, so the cancelled jobs could not be
restarted from here; a push is the only re-run available to me, and the newest push's run is on the pull
request.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `5a8730d8`: **GREEN in 739.0s** (build 18.6s, tests 716.3s,
guard scan 4.0s), 11 notes for review, each reasoned above.

The run before it went red on one slow render test,
`EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`, which this goal does not touch: it
needs the frame time to be 8 times the CPU's own submit time, and under the load of a concurrent review build
the submit took 2.56 ms against the 0.14 ms its own comment records for an idle PC. Alone it passes in 17 ms,
and the full run above is green. Nothing was changed for it; it is the same loaded-PC timing class as the
follow-up above.

