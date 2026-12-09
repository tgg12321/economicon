# Pictures of map-like data: a CPU rasterizer from grids of `long` or `Fixed64` to PNG, our own PNG encoder, and a grid shape for table stores

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (item 2). The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails and one named conditional (the bench's zero-byte rule, see *Performance*)
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Pictures of map-like data
**Summary:** Turns grid-shaped world data, such as heights, temperatures or prices across a map, into a picture file without needing a window or graphics card. Claude can look at map-like data long before the engine can draw anything, and you can open the same pictures yourself.
**You'll get:**
- Any grid of world data saved as a picture you can open
- The same picture from the same data on every computer, checked automatically
- A large map picture made in under a second
- Grids added by mods drawn the same way as the engine's own

## Why
Design §9 asks that Claude can see map-like state (elevation, temperature, prices by province) long before
the renderer exists (M4), and names the tool: a grid store rendered to a PNG by a small CPU rasterizer, with
no window or GPU. Two later children use it. `m2-queries-watches` adds `econ inspect --image`, and
`m2-control-api` adds the control API's field image method, which the epic's **Claude at the controls** item
checks pixel by pixel against a store's values under a documented colour mapping. This child builds that
rasterizer, the PNG encoder and the mapping, and makes the mapping callable on its own so those later tests can
check pixels against it. It also adds the one thing M1's table stores lack: a way to say that a store's rows
form a width × height grid. Most of the work needs nothing beyond what is already on `main`, so it can start
while M1 is still merging.

## Done when
Items marked *(waits on `m1-table-stores-hashing`)* need that child on `main`; see *Waiting on other lanes*.
- [ ] **PNG encoder.** Our own encoder writes an image as a PNG to a stream the caller owns: signature, `IHDR`,
      one or more `IDAT` chunks compressed with .NET's built-in zlib/deflate, `IEND`. The CRC-32 is written by
      hand, unless the project the encoder lives in already references `System.IO.Hashing` when the task
      starts (then its `Crc32` is used and progress.md says so; no `PublicAPI.*.txt` line names a
      `System.IO.Hashing` type, as `m1-table-stores-hashing` decided). Either way, tests check it against
      published check values, including CRC-32 of `"123456789"` = `0xCBF43926` and the `IEND` chunk's CRC
      `AE 42 60 82`. A test-side reader built for these tests parses every file the tests write. It checks the
      signature, the chunk order, each chunk's length and CRC, and the `IHDR` fields, then inflates the `IDAT`
      data with .NET's decompressor, reverses the row filters and gets back exactly the pixels that went in.
      That covers 1 × 1, 3 × 2 (not square), 2,048 × 2,048, and a width whose row length is not a multiple of 4
      or 8 bytes. Invalid dimensions (zero, negative, or a pixel count over the limit the decision record sets,
      which is at least 2,048 × 2,048) and a pixel buffer of the wrong length throw an exception naming the
      reason, with a test for each.
- [ ] **Rasterizer and colour mapping.** A public rasterizer takes a width, a height and the values in
      row-major order (row 0 is the top of the image, x grows to the right) as `long` or as `Fixed64`, and
      gives an image plus a description of how it was drawn. Each pixel's colour is a pure function of the
      value, the minimum and the maximum, computed in integers only, using one documented data ramp (a fixed,
      read-only list of colour stops in source, chosen by the decision record, not a game look). That function
      is public on its own, so `m2-queries-watches` and `m2-control-api` tests can check pixels against it. A
      `Fixed64` grid maps by its raw values, exactly as a `long` grid would. The minimum maps to the first stop
      and the maximum to the last. Tests at the edges: every value equal (one documented colour, no division
      by zero); a grid holding `long.MinValue` and `long.MaxValue` (no overflow, both ends of the ramp hit);
      `Fixed64` minimum and maximum raw values; negative values; a single cell; a 3 × 2 grid with distinct
      values, which pins the orientation; and the value halfway between the minimum and maximum, which gets the
      colour the documentation gives for it. Wrong input (values length ≠ width × height, zero or negative
      dimensions) throws an exception naming the reason.
- [ ] **Reported value range.** The description holds width, height, element type (`long` or `Fixed64`),
      minimum, maximum, the mapping's name and its colour stops. It serializes to JSON through
      System.Text.Json (source-generated or `Utf8JsonWriter`, no reflection), with `long` values written
      exactly (never through `double`) and `Fixed64` values in the culture-invariant ten-place text of
      `Fixed64.ToString()`. A test checks the JSON for one `long` grid and one `Fixed64` grid against expected
      text, under the invariant, `en-US` and `tr-TR` cultures. The colour mapping and the JSON fields are
      documented in the public API's XML docs, so `m2-queries-watches` and `m2-control-api` can point to them.
- [ ] **Same pixels on every machine.** A test folds the pixel bytes of a fixed set of generated grids
      (edges above included, both element types) into one fingerprint compared with a constant in the test
      (the fold is written in the test or uses what the test project already references; no new package). CI
      runs it on Windows x64, Linux x64 and macOS ARM64, all green with the same constant. progress.md shows it
      turning red when one colour stop is changed. Tests compare decoded pixels and headers, never the
      compressed bytes, since the compressor's output is not promised across .NET versions (decision record).
- [ ] **Golden pictures.** Two or three small PNG files are committed as goldens (at least one `long` grid
      and one `Fixed64` grid, the 3 × 2 orientation grid among them). A test re-renders each and checks that
      its decoded pixels and header equal the golden's. progress.md records that the agent opened each golden
      with its image viewer and what it saw, matching the mapping.
- [ ] **Benchmark.** `EngineSuite` has the `engine:field-image` scenario of *Performance*. On the owner's PC in
      Release, `econ bench` runs it within its budget under the bench's zero-byte rule (exactly 0 bytes
      allocated on the tick's thread over the measured runs), against a committed baseline for that PC, and
      exits 0. An allocation test (`Allocation.Measure` from `Economicon.Testing`, fast tier) shows a repeated
      render-and-encode into reused buffers allocates exactly 0 bytes after warm-up. The numbers are in
      progress.md. If the spike shows .NET's built-in compressor cannot be driven without allocating per
      image, that is parked as a question (see *Owner decides*) with the measurements, and the other items go
      on.
- [ ] **Grid shape on table stores** *(waits on `m1-table-stores-hashing`)*. Table store registration takes
      an optional width × height, a public API addition to M1's stores. It can be read back from the store
      through the public API. Width × height must equal the store's row count; a mismatch (or a zero or
      negative dimension) is refused at registration or at world build, whichever the shipped API allows, with
      an error naming the store's `pack:name`, the width, the height and the row count, with a test. The shape
      is registration data, not state. A test shows that a store's byte form and hash are the same with and
      without a shape. M1's fixed-input byte and hash constants are unchanged, and `engine:hash-load` still
      meets its budget against its stored baseline, which is not re-recorded.
- [ ] **A grid store to a picture** *(waits on `m1-table-stores-hashing`)*. Given a world between ticks, a
      store's `pack:name` and a column of type `long` or `Fixed64`, one public call gives the image and its
      description, which also names the store and the column. A test fills a grid store and checks that pixel
      (x, y) is the colour of row `y × width + x` under the mapping. Clear errors, each with a test: an
      unknown store ID, a store that is not a table store, a table store with no grid shape, a column that
      does not exist, and a column of another element type. Each names the store and what is wrong. Making a
      picture writes nothing to the world: the store's hash count (M1's public count) does not move, and the
      world's hash trail is the same with and without it.
- [ ] **A mod can use it** *(waits on `m1-table-stores-hashing`)*. `testmods/TestMod` registers its own grid
      table store (`testmod:...`, public API only) with a system that writes it. A test, run in-process,
      renders it by its `pack:name` and checks its pixels and description as above. A second test calls the
      rasterizer directly on a plain array from TestMod's code. No engine file names the mod.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job. Once `m1-determinism-analyzers` is on `main`, every project this child touches builds
      clean under its rules, with no suppression.

## Scope
**In:**
- The rasterizer over plain 2D data (`long` and `Fixed64`, row-major) with one documented colour ramp, the
  value range found from the data, the public per-value mapping, and the JSON description; its declared public
  API.
- Our own PNG encoder (8-bit colour, filter choice by decision record) writing to a caller's stream, on .NET's
  built-in compression, and the CRC-32 written by hand under the rule in *Decisions*.
- The test-side PNG reader, the cross-machine pixel fingerprint and the golden pictures.
- The `engine:field-image` bench scenario, its allocation test and its baseline.
- The optional grid shape on table store registration, and a grid store (one column) to an image.
- TestMod's grid store and its use of the rasterizer.
- Decision records for: the colour ramp and how a value maps to it (integer method, rounding, the all-equal
  case), the PNG colour type, bit depth and row filter, the compression level and `IDAT` chunk size, how
  buffers are reused so a repeated image allocates nothing, the CRC-32 method, the pixel-count limit, which
  project hosts the rasterizer, the encoder and the grid-store call (within the dependency rule), and how the
  grid shape is passed at registration.

**Out:**
- `econ inspect --image` and snapshot sources (`m2-queries-watches`); the control API's field image method
  (`m2-control-api`). This child adds no `econ` verb.
- A caller-chosen value range, legends, axes, labels, scaling or resampling (one pixel per cell), overlays,
  several layers in one image, more than one ramp, transparency, or reading PNG files in the engine (the
  reader exists only in tests).
- Images of entity data or of non-grid stores; column element types other than `long` and `Fixed64`.
- Any game look: palettes, map styles or colours chosen for a game (design §10, M4 and the games).
- Screenshots and any window or GPU work (M4).
- Changing M1's store byte form, hashing or trail.
- Any change to `tradegame-game`.

## Decisions already made
- **Field images come from a small CPU rasterizer, with no window or GPU** (design §9). The PNG encoder is our
  own, on .NET's built-in compression. Its CRC-32 is written by hand (about 20 lines, checked against
  published values) unless the project it lives in already references `System.IO.Hashing` (epic,
  *Decisions*).
- **The colour mapping is a documented data ramp with the value range in the JSON, not a game look** (epic,
  *Agents decide*). No creative or game-design content.
- **The grid shape is an optional width × height at table store registration** (epic, *Scope*), a public
  API addition to M1's stores. It is not part of the store's byte form or hash: M1 fixed that form, and M2's
  snapshots reuse it as it is (epic, *Byte form*).
- **Stores are reached by `pack:name`** (`NamespacedId`, design §4.3, §4.4). A mod's grid store needs no
  registration beyond the store and its shape (epic, *Moddability*).
- **Dependency rule:** Core → Content → Sim → Persistence → Net → Session; code goes only into projects the
  design §3 diagram names. Which one hosts each piece is the agents' choice within that rule (the grid-store
  call needs `Economicon.Sim` or a project above it; the rasterizer and encoder can sit lower); a new project is
  the owner's.
- **No static mutable state** (design principle 4). The ramp is read-only and fixed in source. Code placed in a
  tier L project (`Economicon.Core` and `Economicon.Sim` both are) follows `.claude/rules/determinism.md`:
  integers and `Fixed64` only, no `System.Math`, culture-invariant formatting.
- **`econ bench` judges every scenario by the zero-byte rule** (M1, `m1-measurement`): a scenario whose
  measured ticks allocate any byte on the tick's thread fails. This child's scenario is held to it like any
  other; exempting it would weaken a check, which is the owner's call.
- **No new packages** (design §11, epic). Compression and JSON are part of .NET.
- **What this goal assumes from `m1-table-stores-hashing`** (approved, being built on its branch, not on `main`
  when this was written): only what its goal.md promises. That is a public store interface (design §4.3's
  `IStateStore` or the name it records) and a public table store type in `Economicon.Sim` with dense columns,
  one plain array per column handed out as a span; a row count set when it is created; element types that
  include `long` and `Fixed64`; registration by `pack:name` through the module builder `m1-world-schedule`
  ships; a public per-store hash count. Use the names it ships, not the ones guessed here. If its
  registration call cannot take a shape without changing the byte form, add the shape beside it (for example a
  separate registration option) and record why.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*): the PNG specification, the
  zlib/deflate format notes, .NET's compression APIs (what each allocates), and how established data-plot tools
  build their ramps, as evidence, never copied looks.

## Waiting on other lanes
The epic's *Parallel lanes* rule (owner, 2026-12-09) applies.
- The branch starts from `main`, where `Fixed64`, `NamespacedId`, `econ bench` (`EngineSuite`) and
  `Allocation.Measure` already are. Tasks 1 to 5 of *Approach* need nothing else.
- Tasks 6 to 8 need `m1-table-stores-hashing` on `main` (which itself lands only after `m1-world-schedule`,
  whose module builder and `World` they also use). Plan them last. Each merges `origin/main` first; if that
  child is not on `main` yet, the task is marked blocked with the reason "waits on `m1-table-stores-hashing`
  reaching main". That is not an owner question.
- **Clearing a wait.** At orientation, a session merges `origin/main` and clears `blocked_by` on each task
  whose "waits on" work is now on `main`. The autopilot skips blocked tasks and exits when none is workable, so
  the orchestrating session does the same merge and clearing on the goal branch, and pushes it, before it
  restarts the autopilot.
- **Health while waiting.** When the only tasks left wait on another lane, status.md says Health `slowed`, not
  `stuck`, with a `**Now:**` line saying the work waits for another part of the engine to land.
- **`m1-determinism-analyzers`**: when it reaches `main`, the next session merges `main` in and fixes what its
  rules find (*Done when*, Gates).

## Approach
1. Research and a spike: the PNG layout (colour type, filter, chunk size), the compression level timed on a
   2,048 × 2,048 grid, what .NET's zlib/deflate APIs allocate per image and how buffers can be reused, the
   CRC-32 method, and the ramp and integer mapping. Decision records before the public surface is built.
2. CRC-32 and the PNG encoder, with the test-side reader, test-first.
3. The rasterizer, the public mapping and its edges, and the JSON description.
4. The cross-machine pixel fingerprint and the golden pictures (opened and described in progress.md).
5. The `engine:field-image` bench scenario, its allocation test and its baseline.
6. *(waits on `m1-table-stores-hashing`)* The grid shape on table store registration, with the
   hash-unchanged test.
7. *(waits on `m1-table-stores-hashing`)* A grid store (one column) to an image, with its errors.
8. *(waits on `m1-table-stores-hashing`)* TestMod's grid store and its tests.

Rejected: an image package (design §11 and the epic: no new packages; a PNG writer is a small, closed piece of
work); `System.Drawing` (Windows only, and a window-system dependency the headless stack must not have);
comparing compressed PNG bytes in tests (the compressor's output is not promised across .NET versions);
storing the grid shape in the store's byte form (it would change every M1 hash and the snapshot form); an
encoder that opens its own file (a new file handle per image allocates, so the bench could not meet its rule;
the caller hands in the stream).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `engine:field-image`: a 2,048 × 2,048 plain `long` grid whose values span the whole ramp, rasterized and encoded into a file in a temporary folder that the scenario opens at setup and rewinds each run; one measured tick is one image | median, 99th percentile and maximum each ≤ 1 s; 0 bytes allocated on the tick's thread (the bench's rule) | time provisional (epic, set by Claude under the owner's delegation of 2026-12-09); zero bytes: `econ bench`'s existing rule |

The time budget is provisional on the epic's terms. Agents measure it in the spike, may tighten it, and never
loosen it. If it cannot be met, it is parked as a question with the measurements, and the tasks that do not
depend on it go on. Making a picture is a tool path between ticks, never part of a tick; reusing its buffers
keeps it from causing collections when `m2-control-api` later draws between ticks. The decision record notes peak
memory for 2,048 × 2,048. The grid shape adds nothing per tick: `engine:hash-load` stays within its budget
against its stored baseline (*Done when*). Developer loop: no new limit. Each fast test stays within the
gate's 1 s; the 2,048 × 2,048 round trip goes in the slow tier if it needs to. The summary states the full
gate's time before and after.

## Moddability
No packs until M3, no mod loader until M6. A C# mod reaches exactly what the engine's own code reaches. The
rasterizer, the per-value mapping, the description and the grid-store call are public, and the grid shape is
part of the public table store registration. A mod's grid store is drawn by its `pack:name` with no extra
registration. A mod can also draw any plain array of its own. Nothing here is a number a game or mod would tune
per world. The pixel limit and compression level are engine constants recorded in the decision records. Colour
ramps for a game's look belong to presentation (M4) and are not added here. No hooks, callbacks or options for
modders. Proof: the *Done when* item "A mod can use it".

## Visibility
This goal is itself an agent-visibility tool (design §9, *Agent visibility*; `.claude/rules/visibility.md`,
"Grids can be pictures"). Its output is a PNG that Claude can open with its image viewer, plus a JSON
description stating the value range and the mapping, so a picture is never read without its scale. It adds no
`econ` verb. `m2-queries-watches` exposes it as `econ inspect --image` and `m2-control-api` as a control API method;
both document the colour mapping by pointing to this goal's API docs. Errors name the store, column and reason
so an agent can correct its request without reading code.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- Mapping and pixels: the colour ramp and its stops, the integer method that maps a value to a colour, the
  all-equal colour.
- PNG: colour type and bit depth, row filters, compression level, `IDAT` chunk size, the pixel-count limit (at
  least 2,048 × 2,048), how buffers are reused.
- Placement: which diagram project hosts the rasterizer, the encoder and the grid-store call (within the
  dependency rule).
- API shape: how the shape is passed at registration, public type and member names, exception types (default:
  `ArgumentException` or `ArgumentOutOfRangeException` for bad input, the world build's own error type for a
  bad shape), the JSON field names.
- Tests and bench: how the fingerprint grids are generated, which goldens are committed, the bench scenario's
  warm-up and measured counts, whether it reports extra numbers (for example encode time apart).

**Owner decides (park in questions.md):** loosening the budget; re-recording a baseline; any package; anything
that weakens a check, including exempting `engine:field-image` from the bench's zero-byte rule if .NET's
built-in compressor cannot be driven without allocating per image (bring the spike's measurements and the
options); any change to M1's byte form or hashes; a new project outside the design §3 diagram; any departure
from the design doc.

## Risks and unknowns
- **`m1-table-stores-hashing` is not on `main` yet.** Tasks 6 to 8 wait on it (see *Waiting on other lanes*).
  If it ships a different surface than its goal describes, follow what shipped.
- **The zero-byte rule and .NET's compressor.** Creating a `ZLibStream` or `DeflateStream` allocates; whether a
  reusable, allocation-free path exists in .NET 10 is the spike's first question. If none does, the bench
  cannot pass without an owner decision (*Owner decides*); everything else goes on.
- **Compressor output is not stable across .NET versions or platforms.** All checks compare decoded pixels
  and headers. Only the pixel fingerprint is cross-machine.
- **Overflow in the mapping.** `max − min` over the full `long` range does not fit in a `long`. The exact
  difference fits in a `ulong` (an unchecked subtraction cast to `ulong`, commented as deliberate), and
  scaling it may need `UInt128`; neither is banned in tier L. Check early with the `long.MinValue` /
  `long.MaxValue` test.
- **Memory for large pictures.** A 2,048 × 2,048 RGB image is about 12 MB raw, on the large object heap.
  Reused buffers avoid repeated large allocations; the decision record reports peak memory. `m2-control-api` owns
  its own round-trip budget.
- **The CRC-32 rule depends on placement.** `m1-table-stores-hashing` adds `System.IO.Hashing` to
  `Economicon.Sim`. If the encoder lives there (or the project gains it later), switching to its `Crc32` is
  allowed with the same tests, and no public API line names its types.
- **The shape must not leak into hashes.** The hash-unchanged test and M1's fixed-input constants catch it.
- **Context size.** Plan the research spike and each implementation step as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit 0, `engine:field-image`
   listed with its numbers, 0 bytes allocated, and its baseline.
3. Open the golden pictures (the summary names their paths) and compare them with the colour mapping described
   in progress.md.
4. Read in `work/field-images/progress.md`: the decision records, the spike's timings and allocation findings,
   the fingerprint turning red when one colour stop changes, and what the agent saw in each golden.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
