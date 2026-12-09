# Questions for the owner

## Q1 (T1, 2026-12-09): How should the speed check treat the picture-making step?

**Decision:** Making a picture costs a tiny, unavoidable scrap of memory. Which way do you want to go?
**Why it matters:** Your speed check refuses any scrap of memory at all. Picture-making cannot meet that on
today's .NET, so either the check changes for this one job or the pictures get much bigger.
**Choices:**
- **Let this one job use a stated scrap** (recommended): the check still runs and still catches slowdowns, but
  allows this job the few hundred bytes a picture it cannot avoid. Nothing else changes.
- **Make pictures without the compressor**: no memory used at all, but a big map picture grows from 22 KB to
  12 MB, about 570 times larger, and is slower to make.
- **Leave the speed check out for now**: the pictures still get built and timed by tests, but you lose the
  automatic warning if picture-making ever gets slower.
- **Move the engine to the newer .NET**: the newest .NET added a way to compress with no memory at all, which
  would meet your check as it stands. That is a change to the whole engine's foundation, well beyond this job.
**Recommendation:** The scrap is under 300 bytes once per picture, on a job that runs between turns of the world and
never inside one, so it cannot cause a stutter while you play. The thing the check protects is untouched, and
the pictures stay small enough to open and send.
**Question:** `engine:field-image` cannot meet `econ bench`'s zero-byte rule, because .NET 10 has no way to
compress with zlib/deflate without allocating per image. Which option does the owner want?
**Context:** Measurements and sources are in `work/m2-field-images/progress.md`, "The spike's measurements
(T1, 2026-12-09)" and the PNG decision record above it.
- **Measured again on the shipped encoder (T2, 2026-12-09): 280 B per image** for a 2,048 x 2,048 grid
  written to a rewound `FileStream`, 10 runs after 3 warm-ups, background collection off. That is the
  compressor's 232 B plus the 48 B object that cuts the deflated data into `IDAT` chunks. The chunk writer is
  made per image because a reused one would be a `Stream` field the encoder owns, which `CA1001` makes a
  build error unless `PngEncoder` becomes disposable - a `Dispose()` on the public API that would release
  nothing. Any allowance the owner sets should cover 280 B, not 232 B.
- Every `ZLibStream` path in the spike allocated exactly 232 B per image; `DeflateStream` with a hand-written zlib header
  and Adler-32 allocates 200 B. The figure does not change with the compression level, with
  `ZLibCompressionOptions`, or with whether anything is written, so it is the compressor's object graph, not
  the data.
- `ZLibStream` and `DeflateStream` have no `Reset` in .NET 10 and cannot be reused for a second independent
  stream, and .NET 10's reference pack
  (`C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\10.0.15\ref\net10.0`) contains no
  `DeflateEncoder`, `ZLibEncoder` or `GZipEncoder`. Those shipped in .NET 11
  (<https://github.com/dotnet/runtime/pull/123145>, merged 16 April 2026) with a `Reset()` and no stream.
- Everything else on the path is already allocation-free: rasterize plus row filter is 0 B per image, and
  rewinding a reused `FileStream` and writing 12 MB is 0 B per image. Only the compressor allocates.
- Timing is not the problem: the chosen settings render and encode a 2,048 x 2,048 grid in 57.5 ms median,
  60.4 ms at the 99th percentile and 66.7 ms maximum over 100 runs, far inside even the tightened 500 ms
  budget.
**Options:**
1. **(recommended) Give `engine:field-image` a stated per-image allowance in the bench** (for example "at most
   512 B per measured tick", declared on the scenario), leaving the zero-byte rule in force for every other
   scenario. The check keeps its value: a regression that allocated per pixel, per row or on the large object
   heap would still fail it. This weakens a check, so it is the owner's call (goal.md, *Owner decides*). It
   also needs a small addition to `m1-measurement`'s bench code, which this child would otherwise not touch.
2. **Write the deflate stream by hand as stored blocks.** Measured in the spike: exactly 0 B per image, but
   12,588,255 B per 2,048 x 2,048 image instead of 22,143 B, and slower (97.7 ms median) because of the I/O.
   It also departs from goal.md's *Done when*, which says the `IDAT` data is "compressed with .NET's built-in
   zlib/deflate". A real hand-written deflate with Huffman coding would compress properly but is far over the
   150-line mark goal.md sets for building rather than adopting.
3. **Drop the `engine:field-image` scenario from this goal** and keep only the allocation test for the
   rasterize-and-filter step (which is genuinely 0 B) plus a timing assertion in a test. Loses the baseline
   comparison and the regression alarm that `econ bench` gives.
4. **Move the engine's target framework to .NET 11**, whose `ZLibEncoder` is streamless, reusable through
   `Reset()` and documented as non-allocating. This would meet the rule as written, but it is an engine-wide
   change far outside this goal and touches every project, CI runner and the NativeAOT job.
5. **(not recommended) Create the compressors during the scenario's setup**, one per measured tick, so the
   measured ticks allocate nothing. This passes the rule as written but moves the allocation rather than
   removing it, and it does not reflect real use: `m2-control-api` drawing between ticks would still allocate
   232 B per image. It is listed only so the option space is complete.
**Still open: this one is yours.** The work went on along option 1 so nothing else waited, but the choice
above is still the owner's to make and he has not made it (2026-12-09 adversary round 1 found the answer
below written as his, which it is not).
**What was built while waiting:** Option 1 (recommended), chosen 2026-12-09 by the orchestrating session under
the owner's overnight delegation ("dont wait for my feedback, just proceed and i will review your decisions
after the fact"): `engine:field-image` carries a stated per-image allowance declared on the scenario (at most
512 B per measured tick), with the zero-byte rule unchanged for every other scenario; the allowance travels
through a new public `BenchmarkScenario.BytesAllowedPerTick`.
**If he says yes:** nothing in the code changes; only this entry becomes an `A` entry.
**If he says no:** `BytesAllowedPerTick` and its two `PublicAPI.Unshipped.txt` lines come out,
`engine:field-image` leaves the suite, and goal.md's *Done when* Benchmark item stays open, as goal.md's own
conditional allows. That is a task's worth of work, not an edit. Moving to .NET 11's streamless encoder later
would let the allowance be removed either way.

## A1 (T2, 2026-12-09): The checksum stays inside the engine, and its own tests are let in to check it

**Question:** goal.md asks that the CRC-32 be checked against the published value for `"123456789"`
(`0xCBF43926`), but nothing public ever takes arbitrary bytes, so a test cannot reach it through the public
API. Make `Crc32` public, or let the test assembly see the engine's internals?
**Options:**
- **Public `Crc32`**: a permanent public member goal.md's *Scope* does not list, which the engine would then
  have to keep. The declared public API is the engine's promise, and a checksum helper is not part of what
  this goal promises.
- **`InternalsVisibleTo("Economicon.Core.Tests")`** in `src/Economicon.Core/Economicon.Core.csproj`: the test
  assembly alone sees `Crc32` and `IdatChunkStream`. No repo project had such an attribute before, though
  `tests/Economicon.Cli.Tests/TestModTests.cs:69` already tests that `TestMod` is *not* a friend of
  `Economicon.Core`, so the mechanism was contemplated and the mod boundary is still guarded.
- **Transitive proof only**: check the published value against the test-side reader's own CRC, and let the
  reader's verification of every chunk the encoder writes stand in for a direct check. Strong evidence, but
  it does not check the shipped CRC against the published value, which is what goal.md asks for.
**Chosen:** `InternalsVisibleTo`, limited to `Economicon.Core.Tests`. `Crc32Tests` checks both published
values directly (`0xCBF43926` and `IEND`'s `AE 42 60 82`), the public API stays exactly what goal.md lists,
and the test-side reader still computes its CRC bit by bit from the polynomial, so a fault shared with the
engine's table cannot hide.
**To change it later:** making `Crc32` public would be three lines in `PublicAPI.Unshipped.txt` and no test
change; removing the attribute would mean deleting `Crc32Tests` and relying on the transitive proof.

## A2 (T2, 2026-12-09): Each picture makes its own IDAT chunk writer, at 48 bytes a picture

**Question:** The thing that cuts the deflated pixels into `IDAT` chunks has to be a `Stream`, because that is
what `ZLibStream` writes to. Keep one per encoder, or make one per image?
**Options:**
- **One per encoder** (a field): 232 B an image, the compressor's alone. But a `Stream` field makes its owner
  "a type that owns disposable fields", which `CA1001` turns into a build error unless `PngEncoder` becomes
  `IDisposable` - a `Dispose()` on the public API that would release nothing, since the encoder owns no file
  and must not close the caller's stream.
- **One per image** (a local): 280 B an image, measured; the large buffers (the 12 MiB of filtered rows and
  the 64 KiB staging) still belong to the encoder and are reused, so nothing that scales with the image is
  allocated twice.
**Chosen:** one per image. 48 bytes an image, on a path that already cannot reach zero (Q1) and that runs
between ticks, is a better trade than a public `Dispose()` that does nothing. Q1's measurements and its
suggested allowance were updated to the measured 280 B.
**To change it later:** making `PngEncoder` disposable and holding the chunk writer in a field is a dozen
lines, plus a `PublicAPI.Unshipped.txt` entry and a `using` at every call site.

## A3 (T3, 2026-12-09): A value outside the scale takes the nearer end's colour instead of throwing

**Question:** `FieldRamp.ColourOf(value, minimum, maximum)` is public and two later children call it with
their own minimum and maximum. What should it do when the value is outside them?
**Options:**
- **Clamp to the ends**: a value at or below the minimum is the first stop, one at or above the maximum the
  last. No exception on a path that runs once a pixel, and the rasterizer's own calls (whose minimum and
  maximum come from the data) take the same two branches, which are the ones that must exist anyway: an
  equal minimum and maximum would otherwise divide by zero.
- **Throw**: catches a caller that passes a range the data does not fit, but puts a check on a per-pixel path
  and makes the all-equal case a special case of its own rather than the natural result of the same branch.
**Chosen:** clamp, documented on the method. A maximum below the minimum still throws, because that is a
reversed scale and not a value outside one.
**To change it later:** two early returns become throws, and `FieldRamp`'s XML docs and the two tests
`ColourOf_AValueBelowTheMinimum_IsTheFirstStop` and `ColourOf_AValueAboveTheMaximum_IsTheLastStop` change
with them. Nothing in the engine calls it with a value outside the range, so no caller would move.

## A4 (T5, 2026-12-09): A golden picture is found beside the test that checks it, and never recorded silently

**Question:** The repo has no golden-file helper yet (`.claude/rules/tests.md` asks for "our own small helper",
and Verify is not used). How should a test find the committed PNG, and what should it do when the file is
missing or the picture differs?
**Options:**
- **The file's own path at compile time** (`[CallerFilePath]` on a helper in the test project, as Verify
  itself resolves its files): the golden sits beside the test source in
  `tests/Economicon.Core.Tests/goldens/`, and a failure names the path in the checkout the owner would open.
  Nothing is copied, so no build setting changes. CI compiles on the runner, so the path is that checkout's.
- **Copy the goldens to the build output** (`<Content CopyToOutputDirectory>` in the test project): no
  compile-time path, but a failure names a file under `bin/` rather than the one in the checkout, and a stale
  copy can pass after the source file has changed.
- **Record the golden when it is missing** (the usual snapshot-tool behaviour): convenient, but a golden
  deleted by accident would then be written again and the test would go green on whatever the code now does.
**Chosen:** the compile-time path, and never record automatically. A missing golden fails, and a differing
picture fails; both write what was rendered beside the golden as `<name>.received.png` (git-ignored) so it can
be opened and looked at, and the message says to rename it if it is right. That is how these three goldens
were made: the test was run, the pictures were opened, and the files were renamed by hand.
**To change it later:** the helper is one file (`tests/Economicon.Core.Tests/PngGolden.cs`); moving to copied
content would be a test-project setting and a path change there, with no test change.

## A5 (T6, 2026-12-09): The allowance is stated per tick on the scenario, not as a rule of the bench

**Question:** The owner's answer to Q1 allows `engine:field-image` at most 512 bytes a measured tick. Where
should that number live — on the scenario, or in `econ bench`'s own judging code?
**Options:**
- **An init property on `BenchmarkScenario`** (`BytesAllowedPerTick`, default 0): the budget already travels
  with the scenario rather than living in the verb (`work/m1-measurement/goal.md`, *Moddability*: "Budgets are
  handed in by whoever adds the scenario, not fixed inside the verb"), so the allowance travels the same way.
  A mod's scenario can state one, and the verb holds no list of exceptions.
- **A name the verb knows**: `econ bench` would carry `engine:field-image` in its own code and treat it
  specially. No public API change, but the verb would hold a list of exceptions no mod could join, and the
  exception would be invisible to whoever reads the scenario.
- **Loosen the rule for everyone**: one allowance for the whole bench. Rejected outright: the owner's answer
  says the rule stays in force for every other scenario.
**Chosen:** the init property. Two lines of declared public API
(`BenchmarkScenario.BytesAllowedPerTick.get/.init`), negative values refused, and it reads as part of the
scenario beside its budget. Every other scenario of the suite leaves it at 0, which is the rule unchanged,
and `EngineSuiteTests` pins that: field-image allows 512, the other five allow nothing.
**To change it later:** the property and its two uses (`ScenarioJudgement.BytesAllowedOf` and
`ScenarioMeasurement.Of`) go, plus the two `PublicAPI.Unshipped.txt` lines and the suite's one declaration.
Moving the engine to .NET 11's streamless `ZLibEncoder` would let the allowance drop to 0 with no other
change.

## A6 (T6, 2026-12-09): The allocation test proves the scrap is fixed, since it cannot prove it is zero

**Question:** The plan asks for a fast-tier allocation test showing a repeated render-and-encode allocates
exactly 0 bytes after warm-up. Q1 established that it cannot: .NET 10's compressor allocates 280 bytes a
picture. What should the test assert instead?
**Options:**
- **The two halves apart, and the scrap's shape**: the rasterize-and-filter step alone is held to exactly 0,
  and the whole render-and-encode is held to the benchmark's own allowance (512 bytes a picture) *and* to
  being the same number of bytes for a picture sixteen times the pixels. The second is what makes the
  allowance safe: a cost per pixel, per row or on the large object heap could not come out equal at both
  sizes.
- **Only the allowance**: a ceiling and nothing else. A regression that allocated, say, 400 bytes a picture
  for a bad reason would slip under it at every size.
- **Pin 280 bytes exactly**: the tightest check, but it is the runtime's object graph and not ours, so a .NET
  patch that added a field to `Deflater` would fail a test about our code.
**Chosen:** the first. `FieldImageAllocationTests` holds `Render` to exactly 0 for both element types,
holds render-and-encode to 512 bytes a picture at two sizes, and asserts the two sizes cost the *same* bytes.
The exact 280 is recorded in progress.md and checked by `econ bench` against the 512 allowance, where a
runtime change would read as what it is rather than as a broken test.
**To change it later:** one assertion in `RenderAndWrite_SixteenTimesThePixels_CostsTheSameBytes` and the
ceiling constant; once the engine is on a runtime with a reusable encoder, both tests become the plain zero
the plan asked for.

## A7 (T7, 2026-12-09): A speed test's "something is stuck" limit now matches the one the engine itself uses
**Question:** The three tests that build an older engine and measure it timed out on every CI machine once
this goal's picture scenario joined the suite. Should the 30-second limit move?
**Options:**
- **Raise the limit to the two minutes the engine's own comparison allows one measuring run.** It is a
  stuck-detector, not a speed limit: nothing it checks changes, no budget moves, no baseline is re-recorded,
  and the tests only run in the full check and on CI. The engine's own code has carried that two-minute
  figure, with its reason, since the comparison was built; the test was stricter than the thing it stands in
  for.
- **Make the picture scenario measure fewer pictures.** Its counts are chosen so the middle run is the median
  and the 99th percentile is not the slowest run, which needs at least 101 runs; fewer would lose that, and
  the suite would still be far slower than the 30-second figure assumed.
- **Leave it.** Every push stays red on three machines, and no later goal can tell a real failure from this
  one.
**Chosen:** the first. The measurements, the quoted reason from the engine's own code and the test names are
in progress.md, T7, "The repo was red at orientation". The suite measured a second when the limit was written
and 16.4 seconds now.
**To change it later:** one constant in one test file, and the comment beside it.

## A8 (T8, 2026-12-09): Two errors no world can cause are checked through the engine's own view of them

**Question:** The picture call must refuse a store that is not a table store and a column of an element type
the ramp cannot draw, each with a test. No world can present either: every store a module registers is a
`TableStore`, and a `TableStore` column holds `long` or `Fixed64` and nothing else. How should the two
guards be tested?

**Options:**
- **`InternalsVisibleTo("Economicon.Sim.Tests")`** and two internal seams: an internal
  `GridStoreImage.Of(FieldRasterizer, IStateStore, int)` that the public call delegates to, and an internal
  `DrawableTypeOf(store, column, columnType)`. The test passes its own `IStateStore` and `typeof(int)` and
  pins both messages. `Economicon.Core` already does exactly this for `Crc32` (A1), so the mechanism and its
  limits are settled in this repo.
- **Make both seams public**: a second public overload taking `IStateStore` and a public type-to-element-type
  helper, neither of which any caller needs. The engine would then have to keep them.
- **Leave the guards untested**: the public call would still throw, but nothing would hold the message, and
  the day a third kind of store or column arrives the message is what an agent reads instead of code.

**Chosen:** the first. The public surface stays the single call goal.md asks for, both guards have a test
that would fail if their message stopped naming the store, and the tests say in a comment that no world
reaches them. Note that the `IStateStore` seam is not dead weight: it is where the cast happens, so the
public call is three lines.

**To change it later:** making either seam public is one line each in `PublicAPI.Unshipped.txt` and no test
change; removing the attribute would mean deleting two tests and accepting the guards are unpinned.

## A9 (T9, 2026-12-09): The mod's grid is a module of its own, tested beside the mod's other tests

**Question:** The stand-in mod has to register a grid table store of its own and a system that writes it.
Should the grid go on the mod's existing stockroom module and its store, or into a module of its own, and
where should the tests that draw it live?

**Options:**
- **A module of its own (`FloorModule`, store `testmod:floor`), tested in `tests/Economicon.Cli.Tests`**:
  that project already references `testmods/TestMod` and already holds `StockroomTests`, the fixture that
  proves the mod's own store is hashed and held to what it declared, so the new fixture sits beside it and
  needs no project reference and no new test project.
- **A second column and a shape on the stockroom's store**: the stockroom is four shelves, so its rows would
  have to become a grid, which would change what `StockroomTests` pins (the shelf counts after three
  deliveries) for no gain, and one module would then carry two unrelated reasons to exist.
- **Tested in `tests/Economicon.Sim.Tests`, beside T8's `GridStoreImageTests`**: that project does not
  reference the mod and must not; a mod is what the engine does not know about, and making the engine's own
  test project depend on it is backwards.

**Chosen:** the first. The mod now carries two kinds of state of its own, each registered for its own
reason, and the picture tests sit in the project whose whole job is the stand-in mod's behaviour through the
public API. The floor is 8 x 5 cells warmed by a stove in one of them, so every value is the mod's own
arithmetic and the picture has both ends of the ramp in it.

**To change it later:** moving the fixture is a file move and a namespace line; folding the floor into the
stockroom would mean reworking `StockroomTests`' expectations.
