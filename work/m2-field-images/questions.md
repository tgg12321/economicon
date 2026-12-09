# Questions for the owner

## Q1 (T1, 2026-12-09): How should the speed check treat the picture-making step?

**Decision:** Making a picture costs a tiny, unavoidable scrap of memory. Which way do you want to go?
**Why it matters:** Your speed check refuses any scrap of memory at all. Picture-making cannot meet that on
today's .NET, so either the check changes for this one job or the pictures get much bigger.
**Choices:**
- **Let this one job use a stated scrap** (recommended): the check still runs and still catches slowdowns, but
  allows this job the 232 bytes a picture it cannot avoid. Nothing else changes.
- **Make pictures without the compressor**: no memory used at all, but a big map picture grows from 22 KB to
  12 MB, about 570 times larger, and is slower to make.
- **Leave the speed check out for now**: the pictures still get built and timed by tests, but you lose the
  automatic warning if picture-making ever gets slower.
- **Move the engine to the newer .NET**: the newest .NET added a way to compress with no memory at all, which
  would meet your check as it stands. That is a change to the whole engine's foundation, well beyond this job.
**Recommendation:** The scrap is 232 bytes once per picture, on a job that runs between turns of the world and
never inside one, so it cannot cause a stutter while you play. The thing the check protects is untouched, and
the pictures stay small enough to open and send.
**Question:** `engine:field-image` cannot meet `econ bench`'s zero-byte rule, because .NET 10 has no way to
compress with zlib/deflate without allocating per image. Which option does the owner want?
**Context:** Measurements and sources are in `work/m2-field-images/progress.md`, "The spike's measurements
(T1, 2026-12-09)" and the PNG decision record above it.
- Every `ZLibStream` path allocates exactly 232 B per image; `DeflateStream` with a hand-written zlib header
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
   256 B per measured tick", declared on the scenario), leaving the zero-byte rule in force for every other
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
**Answer:** _(owner)_
