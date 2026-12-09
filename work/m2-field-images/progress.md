# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the ten *Done when* items of goal.md as outcomes, and 9 tasks whose acceptance
criteria trace back to them.

**Why 9 and not 6 to 8.** Two reasons, both goal.md's own. First, it asks under *Risks and unknowns*,
*Context size*, that "the research spike and each implementation step" be separate tasks, so T1 stays a task
of its own rather than folding into T2; it also carries the one risk that can stop the goal (whether .NET's
compressor can be driven without allocating per image), whose answer may have to go to the owner. Second,
three tasks (T7 to T9) wait on `m1-table-stores-hashing` reaching `main` and are unworkable until then, so
they cannot be merged into the six that are workable now.

Order and why:

- **T1** is the spike and the decision records: the PNG layout, the compression level and what .NET's
  zlib/deflate APIs allocate per image, the CRC-32 method, the colour ramp and its integer mapping, the
  pixel-count limit, and which design §3 project hosts each piece. It settles the provisional time budget and
  the `long.MinValue`/`long.MaxValue` overflow method before any public surface exists. Both risks goal.md
  calls out as able to stop the goal are proved or disproved here.
- **T2** (encoder plus the test-side reader) and **T3** (rasterizer plus the public mapping) are the two
  halves of a picture, each useful alone and each testable alone. The reader goes with the encoder because it
  is the only way to prove the encoder; nothing but tests ever reads a PNG.
- **T4** is the description's JSON and the public API docs, split from T3 because T3's edge coverage already
  fills a task and because the JSON brings its own three-culture test. T3 gives the description its fields;
  T4 gives it its text.
- **T5** is the cross-machine fingerprint and the goldens together: both compare decoded pixels, both need
  T2's reader, and the goldens are the human-readable half of what the fingerprint pins.
- **T6** is the bench scenario, its allocation test and its baseline, the last task workable before the other
  lane lands. It also takes the part of the Gates outcome that can be checked at that point, including the
  `../tradegame-game` cross-build.
- **T7 to T9** wait on `m1-table-stores-hashing`: the grid shape at registration, a grid store to a picture,
  and TestMod's proof that a mod reaches all of it. T9 closes the Gates outcome, including CI's three OS jobs
  and the NativeAOT job, and the `m1-determinism-analyzers` merge once that child is on `main`.

Observations from the code read while planning, for whoever picks up T1:

- `src/Economicon.Sim` holds only its project file today; `src/Economicon.Core` references no
  `System.IO.Hashing`. By goal.md's rule that means a Core encoder writes its CRC-32 by hand.
  `m1-table-stores-hashing` adds `System.IO.Hashing` to `Economicon.Sim`, so an encoder placed there later
  may switch to its `Crc32`, with no `PublicAPI.*.txt` line naming its types.
- Both projects are `<EconomiconSimTier>L`, so `.claude/rules/determinism.md` binds the mapping: integers and
  `Fixed64` only, no `System.Math` (it is banned outright in `quality/BannedSymbols.Sim.txt`),
  culture-invariant formatting. Streams and `System.IO.Compression` are not banned there.
- `Economicon.Core` already writes JSON with `Utf8JsonWriter` (`MetricJson.cs`, `ChromeTrace.cs`), which is
  the no-reflection pattern T4 needs; `Economicon.Cli` uses a source-generated context (`EconJsonContext`).
- `benchmarks/baselines.jsonl` holds one line per scenario and machine; T6 adds one and touches no other.
- CI already runs the full gate on `windows-latest`, `ubuntu-latest` and `macos-latest` plus a NativeAOT job,
  so T5 and T9 should need no workflow change.
- `quality/protected-paths.txt` marks `*.verified.*` an open golden path, so T5's goldens are named
  `*.verified.png` to keep a later intended re-record inside that rule.

Open items for the tasks, not for the owner: every *Agents decide* choice in goal.md (the ramp and its stops,
the integer mapping, the all-equal colour, the PNG colour type and bit depth, row filters, compression level,
`IDAT` chunk size, the pixel-count limit, buffer reuse, placement, API and JSON names, exception types, how
the goldens and fingerprint grids are generated, the bench's tick counts) is a T1 decision record or a choice
inside the task that builds the surface. Nothing is parked for the owner at planning time.
