# Progress

## Planned 8 tasks (plan, 2026-12-11)

`plan.json` holds the plan: the 8 *Done when* items of goal.md as outcomes, and 8 tasks whose acceptance
criteria trace back to them. The *Approach*'s seven steps map to T1 to T8, with step 7 split in two (see
below), and the *Gates* outcome is checked inside T8 and again by `finish-goal`.

**Why the spike is a task of its own.** goal.md's risk *Context size* asks for the spike, the reader and its
errors, and each waiting task to be planned separately, and the spike's answers decide the public surface
before it is written: the supported forms, the reader's project, the limit values, how decode buffers are
reused, and whether .NET's zlib stream checks its own checksum. The last of those could change the whole
approach - if .NET will not report a wrong checksum or data longer than the header implies, the reader has to
check both itself - so it is proved before the reader is built, not alongside it. T1 builds no public surface,
as `m3-content-packs`' T1 did.

**Why step 7 of *Approach* is two tasks.** It carries two different proofs: textures resolved through the
layered lookup with a mod replacing one (T8's first three criteria) and the scene's baseline recorded from a
generated pack (T8's fourth). Both need the same pack plumbing, so they stay one task; what *was* split out of
step 7 is the scene itself (T7), which is measurable from generated files as evidence before packs land and so
is workable one lane earlier.

Order and why:

1. **T1** is the spike: the forms, the placement, the limits, the buffer reuse and the zlib questions, with
   numbers from a 1024 by 1024 RGBA decode in Release.
2. **T2** builds the reader the record chose - chunks, CRCs, the header, inflate and all five row filters -
   with the test-side writer every later test needs and the file an outside encoder made.
3. **T3** adds every refusal: the unsupported forms and the fourteen malformations goal.md lists, one error
   type, the source's name in the message. Kept apart from T2 because the error surface is as large as the
   happy path and goal.md's *Context size* risk asks for it.
4. **T4** closes the untrusted-input item: the limits enforced by counting produced bytes, the two
   declared-size tests with `Allocation.Measure`, and the CsCheck target at 10,000 cases in the slow tier.
5. **T5** to **T8** are the tasks that wait on another lane, in goal.md's order: the readback and the bench
   option, textures by ID, the scene, then packs and the mod replacement with the baseline.

**What is on `main` and what is not** (checked 2026-12-11 on `origin/main`): `m4-gpu-spike` is there
(`OffscreenTarget`, `TexturedQuad`, `CompiledShader`), `m2-field-images` is there (`PngEncoder` and `Crc32` in
`Economicon.Core`), and `m3-content-packs` is there (`ContentLookup`, `ContentError`, `ContentLimits`,
`FolderPack`, `ZipPack`). `m4-render-core` is **not**: `src/Economicon.Render` holds only the spike's types, no
`IRenderer`, staging, frame report, sprites scene or `TestMod.Presentation`. So T5 to T8 are marked
`blocked_by` "waits on `m4-render-core` reaching main", which goal.md, *Waiting on other lanes*, says is not an
owner question. T1 to T4 need nothing else and can run now. Each waiting task's session merges `origin/main`
first and clears its own `blocked_by` when the work has landed.

**Two limits already in place that the reader's numbers must fit.** `PngEncoder.MaxPixels` is 16,777,216
(4096 by 4096 is 16,777,216, so the reader's pixel limit can equal it), and `ContentLimits.MaxFileBytes`
defaults to 64 MiB, which comfortably admits a 4096 by 4096 RGBA PNG; T8 records the comparison goal.md's risk
asks for.

**Settings, golden and declared-API files tasks will touch**, each with a reason when it happens: the reader's
project's `PublicAPI.Unshipped.txt` (T2, the reader's surface; T3 and T4 if a refusal or a limit type is
public), `src/Economicon.Core/PublicAPI.Unshipped.txt` (T5, only if the readback decision keeps alpha and
`PngEncoder` gains RGBA input), and `src/Economicon.Render/PublicAPI.Unshipped.txt` (T5 and T6). No process
file is needed by any task; the field images' goldens and fingerprint are not changed (T5 proves they are
untouched).

## T1: the spike (2026-12-11)

No public surface was built in this task. Everything below comes from a throwaway prototype under
`tmp/png-spike/` (git-ignored, deleted at the end of the session) and from the pages listed under *Sources*,
all opened in this session.

**The machine, and what was running on it.** AMD Ryzen 9 9950X3D, 16 cores / 32 threads, 31.1 GB RAM,
Windows 11 Pro 10.0.26300, .NET 10.0.16 x64, workstation GC with background collection, the process holding
16 logical cores (the agent job's affinity). The owner's PC was in normal use: Chrome (several processes,
1,831 s of CPU on the largest), Discord, Steam's web helper, MSI Afterburner, a Jagex launcher and
Scapewatch. CPU load 1% at the time of the runs, 7.6 GB free. Every number below is "as measured on a busy
PC" (workflow doc: a pass stands as measured).

### Decision: which PNG forms the reader accepts (T1, 2026-12-11)

**Options:**
- *(a) Bit depth 8, non-interlaced, colour type 2 (truecolour) and 6 (truecolour with alpha).* The set
  goal.md defaults to. Windows' own PNG codec, asked on this PC to save a 32-bit ARGB bitmap and a 24-bit RGB
  one, wrote exactly these two forms and nothing else: `gdi-argb.png` came out bit depth 8, colour type 6,
  interlace 0; `gdi-rgb24.png` bit depth 8, colour type 2, interlace 0. `PngEncoder` writes colour type 2.
  So every PNG the repo itself produces, and every PNG Windows produces from a truecolour source, is in this
  set.
- *(b) The same plus colour type 3 (palette) and colour type 0 (8-bit greyscale).* Asked to save an 8-bit
  indexed bitmap, Windows' codec wrote colour type 3 with a 768-byte `PLTE` and a 40-byte `tRNS`; a GIMP
  forum thread reports GIMP's default PNG export picking "the most compact format possible based on the
  file's content", which can be a palette image even from an RGB source. So a modder exporting with some
  tools' defaults can land outside (a). Palette costs a `PLTE`/`tRNS` read and an index expansion;
  greyscale costs a channel expansion.
- *(c) Add 16-bit depths and interlace (Adam7).* 16-bit doubles every buffer for precision no 8-bit RGBA
  texture uses; Adam7 is seven passes and cannot be decoded a row at a time, so it would force the whole
  image into a scratch buffer and undo the shape chosen below.

**Sources:** W3C PNG Specification Third Edition, https://www.w3.org/TR/png-3/ — §6.1/§11.2.1 (colour type is
a sum of flags: 1 palette, 2 truecolour, 4 alpha; type 2 allows depths 8 and 16, type 6 allows 8 and 16),
§8.1 ("Other values of interlace method are reserved"), §11.2.2 (`PLTE` optional for types 2 and 6, forbidden
for 0 and 4), §4.4.2 (a suggested palette "may be constructed even when the PNG image is not
indexed-color"), §13.2 ("Unexpected values in fields of known chunks ... shall be checked for and treated as
errors"). Experiment on this PC: three bitmaps saved through `System.Drawing`'s PNG codec and their `IHDR`
bytes read back (quoted above). GIMP default-export behaviour: https://gimpchat.com/viewtopic.php?f=8&t=13677
(a forum thread, several years old — weak evidence, and it argues for the message, not for the set).

**Chosen: (a).** goal.md's *Scope → Out* keeps palette, greyscale, 16-bit and interlaced out "unless the
repo's own art reaches one", and nothing in the repo reaches one: the base art is written by `PngEncoder`
(type 2) and the generated test art is type 6. The boundary is the one goal.md's risk section already
accepted, and goal.md notes that adding a form later breaks no pack. What the GIMP evidence changes is not
the set but the error: the refusal names the form found *and* the forms supported, so a modder who exported a
palette image knows to re-export as RGBA rather than being told only "unsupported".

One thing the prototype got wrong is worth recording for T3: handed `gdi-indexed8.png` it did not check the
colour type and failed later with "inflated data shorter than the header implies" — an accurate-sounding but
useless message. The colour type, bit depth and interlace checks belong in the header read, before a byte of
pixel data is touched.

### Decision: where the reader lives (T1, 2026-12-11)

**Options:**
- *(a) `Economicon.Core`, beside `PngEncoder`.* Tier L (`<EconomiconSimTier>L</EconomiconSimTier>`), headless,
  no project references of its own. `Crc32` is `internal` to this project and the reader needs it for every
  chunk, so here it needs no new public surface; anywhere else `Crc32` would have to become public API, which
  its own doc comment argues against ("the engine's API is the encoder, not a checksum").
- *(b) `Economicon.Content`.* Also tier L and headless, and it is where pack reading lives, which is where
  the art comes from (T8). But it references `Economicon.Core`, so `Crc32` would have to go public, and the
  reader is not content-shaped: it decodes bytes and knows nothing about packs.

**Sources:** `src/Economicon.Core/Economicon.Core.csproj` (tier L, `InternalsVisibleTo` for its own tests),
`src/Economicon.Core/Crc32.cs:12` (`internal static class Crc32`), `src/Economicon.Content/Economicon.Content.csproj`
(references Core), `quality/BannedSymbols.Sim.txt`.

**Chosen: (a) `Economicon.Core`.** It is goal.md's default, it keeps the encoder and the reader together, and
it is the only placement that needs no new public surface for the checksum. Tier L binds the reader: no
`System.Math` (the prototype's `Math.Min` becomes an integer comparison; the Paeth predictor is already
written with integer comparisons, which is also what the specification's pseudocode is), no
`System.Diagnostics.Stopwatch`, no `System.Random`, culture-invariant messages via `FormattableString.Invariant`
as the encoder's refusals already do. Nothing the reader needs is on either banned list: `Stream` and
`ZLibStream` are already used by `PngEncoder` in this project.

### Decision: the reader's shape, and how decode buffers are reused (T1, 2026-12-11)

This is the question goal.md's risk *Garbage collection from large decode buffers* asks about ("100 files of
4 MB each land on the large object heap; a full collection can pause the frame thread").

Measured on the file below: a generated 1024 x 1024 RGBA image (64-pixel tiles over a per-pixel gradient,
alpha varying by tile, so it compresses like art rather than like a flat colour), Sub-filtered, written with
`ZLibStream` at `CompressionLevel.Optimal`: **71,264 bytes** on disc, 4,194,304 bytes of pixels (4.00 MiB),
a ratio of 58.9:1. Its filtered rows inflate to 4,195,328 bytes. Release build, after warm-up.

**Options, each measured:**

| Shape | One decode (11 runs) | Allocated per decode | Scratch held | On the large object heap |
|-------|---------------------|----------------------|--------------|--------------------------|
| Buffer every filtered row, a fresh buffer each time | 2.49 ms | 8,461,224 bytes | — | 4 MiB + 4 MiB, churned |
| Buffer every filtered row, kept at the largest seen | median 1.78 ms (min 1.77, max 2.33, spread 0.56) | 312 bytes | 4 MiB per reader | yes, 4 MiB per reader |
| Buffer every filtered row, `ArrayPool<byte>.Shared` | 1.70 ms | 312 bytes | pooled | yes, and shared process-wide |
| **Stream the rows: two row buffers and two 64 KiB staging buffers** | median 4.36 ms (min 4.33, max 6.68, spread 2.35) | 568 bytes | **136 KiB per reader** | **no** |

Over 100 decodes of that file:

- fresh buffers each time: 249 ms, **807.0 MiB allocated**, 23 gen0 / 23 gen1 / **23 gen2** collections,
  2.42 ms of GC pauses, the large object heap growing 28.3 -> 40.3 MiB.
- buffers kept at the largest seen: 175 ms, **0.0 MiB allocated**, 0 collections of any generation, 0.00 ms
  of GC pauses.
- `ArrayPool<byte>.Shared`: 170 ms, 0.0 MiB allocated, 0 collections.

With the pixels handed on rather than reused — the loader's real shape, 100 textures each keeping its own
4 MiB buffer for the uploader, 400 MiB of pixels alive at the end:

- buffering the filtered rows: 303 ms (3.03 ms a texture), 2 gen2 collections, **0.26 ms** of GC pauses in
  total, **worst pause inside one load 0.15 ms**, large object heap 20 -> 368 MiB. No load paused over 1 ms;
  none over 13.9 ms.
- streaming the rows: 368 ms (3.68 ms a texture), 2 gen2 collections, 0.34 ms of pauses, worst inside one
  load 0.19 ms, the same heap growth (it is the pixels, not the scratch).

A spin loop on a second thread at above-normal priority, standing in for the frame thread while 100 textures
(400 MiB of pixels) decoded on this one, saw a **worst interval of 0.84 ms over 398 iterations and nothing
over 13.9 ms**. That is not a frame time — it is what the collector did to another thread — but it says the
pauses this work causes are an order of magnitude inside the frame budget.

**Chosen: stream the rows.** The reader walks the chunks without ever holding one, reads the consecutive
`IDAT` chunks as one byte stream through a 64 KiB staging buffer (the mirror of the encoder's
`IdatChunkStream`), inflates a row at a time into a two-row window — the filter byte travelling with its row,
so it is one read a row through the inflater, not two — unfilters against the previous row and writes RGBA
straight into a buffer the caller owns. The two row buffers are kept at the largest seen, as `PngEncoder`
keeps its own.

Why, against a shape that is 2.4 times faster: **the largest buffer the reader ever holds is 64 KiB, under
the 85,000-byte large object heap threshold, whatever the file declares.** For the biggest image the limits
allow, 4096 x 4096 RGBA, the buffering shape would hold **64 MiB** of scratch per loader thread for the life
of the process; streaming held **160 KiB** and still decoded it exactly (33.92 ms, min 33.78, max 34.43 over
5 runs; the file is 0.92 MiB, the pixels 64 MiB). The risk goal.md names stops existing by construction
rather than by a buffer-reuse policy, and so does a whole class of untrusted-input problem: a file cannot
make the reader hold memory in proportion to the size it declares, which is what "never by trusting the
sizes a file declares" asks for. Decode time is explicitly "recorded as evidence, not budgeted" (goal.md,
*Performance*), the frame budget is untouched, and 2.6 ms more per texture lands on a background thread.

`ArrayPool<byte>.Shared` was rejected for the scratch even in the buffering shape: it allocates no less than
a kept buffer (312 bytes either way), and `Shared` is process-wide, so what a loader thread holds would
depend on what else in the process rented and returned — worse for predictability, for no gain. Streaming
makes the question moot: 136 KiB is not worth pooling.

**Against the other two things this choice has to answer to.** *Zero allocation on the frame thread*: the
reader never runs on the frame thread - decoding is loader-thread work (goal.md, *Decisions already made*:
"Loading may allocate (it is background work)"), so what the frame thread can see of this choice is not
allocation but collection pauses, and those are what the numbers above measure (worst pause inside one load
0.15 to 0.19 ms; the spin-loop thread's worst interval 0.84 ms, nothing over 13.9 ms). `Allocation.Measure`
counts the calling thread only, which is why T6 can measure a frame while loaders run. The streaming shape
helps here twice over: holding no large buffer is one fewer thing on the large object heap for a gen2
collection to walk, and the 568 bytes a decode does allocate are the inflater and the two stream wrappers,
all gen0. *NativeAOT*: `quality/Economicon.props:14` sets `IsAotCompatible` for every project, so the trim
and AOT analyzers are build errors everywhere and not only in CI's `native-aot` job
(`.github/workflows/ci.yml:109`), and the job republishes the CLI with `PublishAot=true` and compares its
JSON output byte for byte against the JIT build's. The chosen shape has nothing for those analyzers to
object to: arrays, spans, a `Stream` subclass (virtual calls, which AOT compiles like any other) and
`ZLibStream`, which `PngEncoder` in this same project already publishes through that job. No reflection, no
dynamic code, no generic instantiation over anything but `byte`. `ArrayPool<byte>.Shared` would also have
been AOT-clean, so AOT did not decide between the options - it only rules out shapes nobody proposed.

**Follow-up (not this goal):** inflating into a 64 KiB block and unfiltering rows out of it, instead of one
read a row, should recover most of the 2.6 ms while keeping everything off the large object heap. It needs
rows that straddle a block boundary handled, and the decode time is not budgeted, so it is not worth the code
now. Worth revisiting only if T7's scene misses its budget.

### Decision: does the reader check the zlib check value itself? (T1, 2026-12-11)

The question goal.md's risk list raises (".NET's zlib stream may not check the zlib checksum unless read to
the end"). Answered by experiment, output quoted verbatim from the prototype.

**What .NET actually does.** A 65,536-byte payload packed to a 1,236-byte zlib stream:

```
  a wrong check value, read to the end: InvalidDataException: The archive entry was compressed using an unsupported compression method.
  a wrong check value, stopping one byte short of the end: no exception, 65535 bytes out
  a corrupt deflate body (one byte in the middle flipped): InvalidDataException: The archive entry was compressed using an unsupported compression method.
  a wrong zlib header (CMF byte 0x99: window over 32768): InvalidDataException: The archive entry was compressed using an unsupported compression method.
  reading fewer bytes than the stream holds, then stopping: no exception, 16 bytes out
  asking for more bytes than the stream holds: no exception, 65536 bytes out
  trailing rubbish after a whole, valid zlib stream: no exception, 65536 bytes out
```

So `ZLibStream` **does** verify the check value — but only if the stream is read to its end, and its message
for every fault is the same misleading sentence about an unsupported compression method.

**Truncation it never reports at all.** Cutting bytes off the end of that same stream:

```
  last 1 of 1236 bytes cut: no exception, 65536 bytes out
  last 4 of 1236 bytes cut: no exception, 65536 bytes out
  last 8 of 1236 bytes cut: no exception, 65009 bytes out
  last 16 of 1236 bytes cut: no exception, 59333 bytes out
  last 64 of 1236 bytes cut: no exception, 26309 bytes out
  last 256 of 1236 bytes cut: no exception, 875 bytes out
  last 1200 of 1236 bytes cut: no exception, 0 bytes out
```

Not one depth threw. Cutting exactly 4 bytes removes the whole check value and `ZLibStream` still returned
all 65,536 bytes: **a missing check value is not an error to .NET, only a wrong one is.** A truncated file is
therefore invisible unless the reader counts what came out.

**What raw deflate gives instead.** `DeflateStream` (the same bytes without zlib's 2-byte header and 4-byte
trailer) has no check value to verify, and it shows: of the 1,230 bytes of that deflate stream flipped one at
a time, **71 threw, 627 returned a different length with no error, and 532 returned 65,536 bytes of silently
wrong data**. Raw deflate detects structural damage only (an invalid block type, a broken Huffman table):

```
  first byte set to 0x07 (an invalid block type)     InvalidDataException
  byte 40 set to 0xFF                                InvalidDataException
  byte 200 set to 0xFF                               no exception, 65536 bytes out
  every byte from 300 on set to 0xFF                 no exception, 7648 bytes out
```

**What the check value costs.** Over a 1024 x 1024 RGBA image's 4,195,328 filtered bytes:

```
  ZLibStream    inflate: median 0.84 ms (min 0.83, max 0.86)
  DeflateStream inflate: median 0.80 ms (min 0.80, max 0.95)
  DeflateStream inflate + Adler-32 here: median 1.71 ms (min 1.70, max 1.72)
  Adler-32 here alone: median 1.54 ms (min 0.93, max 1.61)
```

`ZLibStream`'s own verification costs **0.04 ms**; computing it here costs **1.54 ms**, nearly doubling the
decode. The spec never names the algorithm — §10.1 says only "The check value stored at the end of the zlib
datastream is calculated on the uncompressed data represented by the datastream" and that it "is not the same
as the CRC calculation used for PNG chunk CRC field values" — so the prototype settled it by arithmetic:
Adler-32 as RFC 1950 §9 defines it came to `0x4155E2F7` for the test payload and `0xE895DC4E` for the 4 MiB
one, matching each stream's own trailing four bytes exactly.

**Chosen: `ZLibStream` inflates, and the reader counts the bytes it produced.** The check value is verified
for free by .NET, so the reader does not compute it; what the reader must add is the count .NET does not
check. It reads exactly `height x (1 + width x channels)` bytes and then asks for one more: a short read is
"inflated data shorter than the header implies", a byte returned past the end is "longer than the header
implies". The prototype proves both, against a file whose `IHDR` height was edited by hand and its CRC
refixed:

```
  the honest file: decoded 64x64, 16384 bytes
  rows for 64x64 but IHDR saying 64x63 (data longer): InvalidDataException: inflated data longer than the header implies
  rows for 64x64 but IHDR saying 64x65 (data shorter): InvalidDataException: inflated data shorter than the header implies
```

Reading that one byte past the end is also what makes `ZLibStream` verify the check value, so the two
requirements are satisfied by the same read. Two consequences T3 inherits are recorded as A2 below.

### Decision: the limits (T1, 2026-12-11)

Enforced while reading, by counting what arrives, never from a declared size.

| Limit | Value | Where the number comes from |
|-------|-------|------------------------------|
| Widest and tallest | 16,384 pixels | The largest 2D texture dimension D3D12 and Vulkan guarantee at the feature levels this engine targets; past it no GPU could hold the texture the file decodes to. |
| Most pixels | 16,777,216 | Exactly `PngEncoder.MaxPixels` (`src/Economicon.Core/PngEncoder.cs:26`), so the reader reads back everything the encoder can write, and goal.md's floor of 4096 x 4096 is met exactly (4096 x 4096 = 16,777,216). Together with the dimension limit it also admits any non-square shape within that count. |
| One chunk's length | 67,108,864 bytes (64 MiB) | `ContentLimits.MaxFileBytes` (`src/Economicon.Content/ContentLimits.cs`), which defaults to 64 MiB: a chunk cannot be larger than the file holding it, so a tighter number would refuse files the pack layer admits and a looser one could not be reached. PNG's own ceiling is 2^31-1, which is what the limit is there to refuse. |
| Total inflated bytes | 67,125,248 bytes | The filtered rows of the largest image allowed: `MaxPixels x 4 + MaxHeight`, which is exactly a 4096 x 4096 RGBA image's `4096 x (1 + 4096 x 4)`. Per file the reader uses the tighter figure the header implies; this is the ceiling a header can ask for at all. |

The widest/tallest and pixel limits are checked in the header, before any pixel data is read, so a file
declaring a huge image is refused having allocated nothing (goal.md's *Untrusted input* item, which T4
proves with `Allocation.Measure`). The chunk-length limit is checked against the declared length before the
chunk is walked — and because the reader streams, no chunk is ever held, so the limit bounds the work rather
than an allocation. The inflated-byte limit is enforced by counting bytes out of the inflater: the prototype
showed 64 MiB of zeros packing to 65,246 bytes, a ratio of 1029:1, and a 1 MiB produced-byte limit stopping
that file after exactly 1,048,576 bytes with the rest left unread.

goal.md's risk about `m3-content-packs`' one-file limit is already answered by those two numbers: 64 MiB
admits the largest file the reader's limits allow (the 4096 x 4096 RGBA image the prototype decoded is
0.92 MiB as a file, and even stored uncompressed its rows would be 64 MiB). T8 records the comparison again
against whatever `ContentLimits` a host passes.

**Who sets them.** goal.md's *Moddability* asks that "engine numbers a game or mod would tune (the reader's
limits ...) are passed in by whoever creates the reader", so the limits are a record the caller may replace,
in the shape `ContentLimits` already uses (`public sealed record` with `init` properties and defaults), not
constants on the reader. T2 declares it.

### Decision: which ancillary chunks the reader reads (T1, 2026-12-11)

**Chosen: none. Every ancillary chunk is skipped, its CRC checked on the way past.** The reader recognises
four chunk types by a four-byte comparison — `IHDR`, `PLTE`, `IDAT`, `IEND`, the four critical ones §4.8.2
lists — and treats everything else by the case of its first letter: lowercase (ancillary) is skipped,
uppercase (an unknown critical chunk) is refused.

That follows the specification rather than a list of names, which matters because the list cannot be closed:
§13.2 says "An unknown chunk type is **not** to be treated as an error unless it is a critical chunk", §13.1
says "Encountering an unknown ancillary chunk is never an error. The chunk can simply be ignored" and
"Encountering an unknown critical chunk is a fatal condition", and §13.5 says "Decoders shall recognize chunk
types by a simple four-byte literal comparison; it is incorrect to perform case conversion on chunk types."

What that means for the chunks goal.md asks about by name:

- **`gAMA`, `cHRM`, `sRGB`, `iCCP`, `cICP` (gamma and colour profiles): read and ignored.** The pixels are
  taken as the bytes in the file. Windows' codec wrote `sRGB` and `gAMA` into all three test files on this
  PC, so these are not hypothetical; ignoring them means the engine treats art as already being in the colour
  space `m4-render-core`'s texture format samples, which is that goal's decision, not this one (T6 quotes it).
- **`pHYs`, `tIME`, `tEXt`/`iTXt`/`zTXt`, `bKGD`, `sBIT`, `eXIf`, `sPLT`, `hIST`, `tRNS`: ignored.** None
  changes the RGBA of a truecolour image. `tRNS` in a truecolour image names one fully-transparent colour;
  the repo's own art does not use it and goal.md's supported set does not include it, so it is ignored like
  the rest — listed here because ignoring it is a choice, not an oversight.
- **`acTL`, `fcTL`, `fdAT` (APNG): ignored**, which is what the spec intends — §4.9 says "a non-animated PNG
  decoder will ignore the ancillary APNG-specific chunks and display the static image". An animated PNG
  therefore decodes to its first frame rather than failing. Animation is out of scope (goal.md).
- **`PLTE` in a truecolour image: recognised and ignored.** It is critical (uppercase), so it has to be known
  by name or it would trip the unknown-critical-chunk refusal. §11.2.2 makes it optional for colour types 2
  and 6, and §4.4.2 explains why it can be there at all — a suggested palette "may be constructed even when
  the PNG image is not indexed-color" — with the spec recommending `sPLT` instead. The engine samples the
  image's own pixels, so a suggestion is nothing to act on.

### Sources opened in this session

- W3C PNG Specification Third Edition (Recommendation, 24 June 2025): https://www.w3.org/TR/png-3/ —
  §4.4.2 (suggested palette), §4.8.2 (the four critical chunks), §4.9 (APNG and static decoders), §5.3 and
  §5.5 (chunk layout and CRC: the CRC covers type and data but not the length, initialised to all ones,
  inverted out, stored most significant byte first), §5.4 (critical/ancillary by letter case), §5.6 Table 7
  (IHDR "Shall be first", "Multiple IDAT chunks shall be consecutive", IEND "Shall be last"), §6.1/§11.2.1
  (colour types and bit depths), §8.1 (interlace values), §9.2 Table 10 and 11 (the bytes x, a, b, c and the
  five filters' reconstruction formulas; "Filters are applied to bytes, not to pixels"; "the bytes 'to the
  left of' the first pixel in a scanline shall be treated as being zero"; "Unsigned arithmetic modulo 256 is
  used"), §9.3 (Average: "The sum Orig(a) + Orig(b) shall be performed without overflow (using at least
  nine-bit arithmetic)"), §9.4 (the PaethPredictor pseudocode; "The order in which the comparisons are
  performed is critical and shall not be altered"), §10.1 (zlib: "shall specify method code 8 (deflate
  compression) and an LZ77 window size of not more than 32768 bytes", "The additional flags shall not specify
  a preset dictionary", and the check value's wording quoted above), §10.2 ("The concatenation of the contents
  of all the IDAT chunks makes up a zlib datastream" and that the check value may be split across them),
  §11.2.2 (`PLTE` and colour type), §11.2.3 (trailing bytes in the final IDAT: "A decoder should ignore these
  trailing bytes"; zero-length chunk data), §13.1, §13.2 and §13.5 (error handling, quoted above).
- RFC 1950, zlib format: §2.2 (the CMF/FLG header, `(CMF*256+FLG) mod 31 = 0`, FDICT) and §9 (the Adler-32
  definition), checked by arithmetic in the prototype rather than read as a page.
- GIMP's default PNG export picking the most compact form: https://gimpchat.com/viewtopic.php?f=8&t=13677
- Experiments on this PC, all in `tmp/png-spike/`: three bitmaps through Windows' own PNG codec with their
  `IHDR` bytes read back; the prototype reader against those files and against `PngEncoder`'s output; the
  timing, allocation, large-object-heap and GC-pause runs quoted above; the `ZLibStream` and `DeflateStream`
  fault matrices; the Adler-32 arithmetic.

### How the outside-encoder test file was made (for T2)

On this PC, in PowerShell with `System.Drawing` (Windows' own PNG codec, no library this repo references):
a 64 x 64 `Format32bppArgb` bitmap filled with a 4 x 4 grid of 16-pixel tiles, alternating between an opaque
blue-ish colour whose red and green vary by tile column and row and a half-transparent red-ish one, saved
with `Bitmap.Save(..., ImageFormat.Png)`. It came out bit depth 8, colour type 6, interlace 0, with `sRGB`,
`gAMA` and `pHYs` chunks before a single `IDAT` — 511 bytes. Its expected pixels were dumped by asking
Windows to read the file back (`Bitmap.GetPixel` over all 4,096 pixels, written as straight RGBA), so the
test data and its expectation both come from outside this repo.

The prototype decoded it **exactly, all 4,096 pixels**, including the half-transparent tiles:
`(0,0) = R32 G64 B200 A255`, `(16,8) = R219 G69 B31 A128`, `(63,63) = R176 G184 B200 A255`. The 24-bit file
decoded to `R100 G149 B237 A255`, which is `Color.CornflowerBlue` with the alpha the reader supplies. T2
commits the colour-type-6 file and its expected pixels and generates the rest; this session's prototype and
its `outside/` folder are deleted with `tmp/`.

The prototype also round-tripped each of the five row filters alone and all five mixed in one image (one per
row, cycling), and `PngEncoder`'s own output read back exactly with alpha 255 — so the reader's shape is
proved against the encoder before T2 writes the real one.

## T2: the reader (2026-12-11)

`PngDecoder` in `Economicon.Core` reads a PNG from a stream or from bytes into `PngImage` (width, height and
eight-bit RGBA, row 0 at the top), with `PngChunks` walking the chunks and checking every CRC,
`IdatReadStream` serving the consecutive `IDAT` chunks to `ZLibStream` as one byte stream, and
`PngDecoder.Rows.cs` inflating a row at a time and reconstructing all five row filters. `PngFormatException`
is the one fault type; `PngLimits` is the record a caller may replace; `ReadOnlyMemoryStream` is what lets the
bytes overload read a pack's `ReadOnlyMemory<byte>` without copying it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 24.3s (build, fast tests, guard scan), with
87 tests under `FullyQualifiedName~PngDecoder` passing in 38 ms. The tests that carry the acceptance:
`Read_TruecolourWithAlpha_GivesTheSizeAndThePixels`, the five
`Read_RowFilter<None|Sub|Up|Average|Paeth>_ReconstructsThePixels` cases and
`Read_AllFiveRowFiltersInOneImage_ReconstructsThePixels`,
`Read_IdatDataCutAtEveryByteOffset_GivesTheSamePixels` (one case per cut of the deflated data, 1 byte to the
whole of it), `Read_AncillaryChunksAroundTheIdats_SkipsThem`,
`Read_PlteInATruecolourImage_IgnoresTheSuggestedPalette`, the four `Read_AtThisSize_GivesItsPixels` cases
(1 by 1, 7 by 3, 3 by 7, and a 5-pixel truecolour row of 15 bytes, a multiple of neither 4 nor 8),
`Read_WhatPngEncoderWrote_GivesBackThePixelsItWasGiven`, `Read_BytesRatherThanAStream_GivesTheSamePixels` and
`Read_AFileAnEncoderOutsideThisRepoWrote_GivesThePixelsThatEncoderReadsBack`.

**What I looked at, not only the tests.** A throwaway test (written, run and deleted in this session) decoded
`tests/Economicon.Core.Tests/outside/tiles-64.png` through `PngDecoder`, dropped the alpha and wrote the
pixels back out through `PngEncoder` to `tmp/look/decoded-tiles.png`. Opened side by side with the original in
the image viewer, both show the same 4 by 4 grid of 16-pixel tiles: the blue-ish tiles stepping redder across
the columns and greener down the rows, alternating with the red-ish tiles, and the gradient's direction, the
tile boundaries and the colours all match. The one difference is the red tiles, opaque in the re-encode
because `PngEncoder` writes no alpha channel and the original's are half-transparent - which is the
round trip working, not a fault. The reader is not reachable from the `econ` CLI yet; T5's bench option is
the first place it will be.

### How the outside-encoder test file was made

On this PC, in Windows PowerShell with `System.Drawing` (Windows' own PNG codec, which this repo neither
references nor ships): a 64 by 64 `Format32bppArgb` bitmap of 16-pixel tiles in a 4 by 4 grid. Where the tile
column and row sum to an even number the tile is opaque `ARGB(255, 32 + 48 x column, 64 + 40 x row, 200)`;
where it is odd the tile is `ARGB(128, 219, 69, 31)`. Saved with `Bitmap.Save(..., ImageFormat.Png)`, which
wrote bit depth 8, colour type 6, interlace 0, with `sRGB`, `gAMA` and `pHYs` chunks before a single 391-byte
`IDAT`: 498 bytes in all. The expectation beside it, `tiles-64.rgba`, is the file read back through that same
codec (`Bitmap.GetPixel` over all 4,096 pixels, written as straight RGBA), so the data and the expectation
both come from outside this repo. Both files are committed under `tests/Economicon.Core.Tests/outside/`; the
script that made them lived in `tmp/` and is gone with it. Spot checks, which match T1's prototype exactly:
`(0,0) = R32 G64 B200 A255`, `(16,8) = R219 G69 B31 A128`, `(63,63) = R176 G184 B200 A255`.

That file is the test that catches a decoder which only agrees with `PngBytes`, the test-side writer: both of
those read the specification through this repo's eyes, and a shared misreading of a filter or of the channel
count would cancel out between them. It decoded exactly on the first run, and it also exercises the ancillary
skip (three ancillary chunks) on a file nobody here wrote.

### Three places this task refined T1's record

- **Where the 64 KiB buffer went.** T1 chose "two row buffers and two 64 KiB staging buffers". The IDAT path
  needs neither of its own: `IdatReadStream` reads straight out of the file into the span the inflater asked
  it to fill, folding the CRC over that span on the way, so the compressed data is never copied. The one
  64 KiB buffer that remains is in `PngChunks`, for the bytes of a chunk that is skipped rather than read
  (an ancillary chunk, or the tail of a chunk the inflater did not need), whose CRC must still be folded.
  Strictly less memory held than the shape that was measured, with the same property: nothing the decoder
  keeps reaches the large object heap, and a row of the widest image the limits allow is 65,537 bytes, under
  the 85,000-byte threshold.
- **`PngLimits` declares the two limits it enforces now**, `MaxDimension` (16,384) and `MaxPixels`
  (`PngEncoder.MaxPixels`), both judged in the header before a byte of pixel data is read or the pixel array
  is allocated. T1's other two, one chunk's length and the total inflated bytes, land in T4 with the tests
  that prove them; declaring them here with nothing enforcing them would be code no test drives. The two
  tests here (`Read_AnImageWiderThanTheLimitAllows_IsRefused`,
  `Read_MorePixelsThanTheLimitAllows_IsRefused`) pass a tightened `PngLimits` rather than a huge file, so
  they prove the limit is the caller's to set, which is what goal.md's *Moddability* asks for.
- **The walk stops at `IEND`**, not at the end of the stream. The specification makes `IEND` the last chunk,
  and stopping there leaves a caller that reads a picture out of something larger with its stream positioned
  where the picture ended (`Read_AStreamHoldingMoreThanThePicture_LeavesItWhereThePictureEnds`). Bytes after
  `IEND` are therefore not the reader's business; none of goal.md's fourteen malformations is about them.

### Smaller choices

- **The name.** `PngDecoder` beside `PngEncoder`, rather than the "reader" goal.md calls it in prose: the two
  halves of one format are easier to find and to keep in step under one pair of names. goal.md leaves the
  public type names to agents.
- **The form checks happen in the header read**, before a byte of pixel data is touched, which is what T1's
  record asked for after the prototype refused a palette image with a message about the inflated data's
  length. Five cases prove it (`Read_SixteenBitsAChannel_IsRefused`, `Read_Greyscale_IsRefused`,
  `Read_APalette_IsRefused`, `Read_GreyscaleWithAnAlphaChannel_IsRefused`, `Read_Interlaced_IsRefused`); T3
  adds what each message has to say.
- **A chunk between two `IDAT`s is refused**, which is questions.md A4: goal.md asks both for ancillary
  chunks between `IDAT`s to be skipped and for non-consecutive `IDAT`s to be an error, and the specification
  settles it.
- **`PngFormatException` carries the inner exception** .NET threw about the compressed data, so a damaged
  file can still be debugged; the message says only what A3 settled it should say.

### Notes for review this task added

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: it declares the reader's public surface
  (`PngDecoder`, `PngImage`, `PngLimits`, `PngFormatException`), which T2's first acceptance criterion asks
  for. Nothing already declared was changed or removed.

### Follow-ups noticed (not this goal)

- The fast gate's one-second-a-test limit drifts when several goal lanes build and test at once: three runs
  of `check.ps1` in this session failed on tests this task never touched (`ClearAndReadFrame_...` in the
  render tests, and six scattered Cli, Profiler and hash-trail tests), a different set each time, with 68
  `dotnet` processes and three agent sessions on the PC at about 38% CPU; the same check passed in 24 s with
  nothing changed. Worth the owner knowing, since it makes an unattended lane look red for a reason that is
  not its own. Not this goal's to fix.

## T3: every refusal (2026-12-11)

The reader now turns away every form outside T1's set and every malformed file goal.md lists, each with one
`PngFormatException` whose message names the source it was given and what is wrong. The error paths were
built in T2; this task is what proves each of them, and it found one fault that escaped.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 23.0s (build, fast tests, guard scan), with
113 tests under `FullyQualifiedName~PngDecoder` passing in 26 ms. The tests that carry the acceptance:
`Read_AFormOutsideTheSupportedSet_IsRefused` (nine cases: bit depths 1, 2, 4 and 16, greyscale, greyscale
with an alpha channel, a palette, a colour type PNG does not define, and interlaced, each asserting the
message names the form found *and* the forms the engine reads) and
`PngDecoderRefusalTests.Read_AMalformedFile_IsRefusedSayingWhatIsWrong` (22 cases, one per malformation:
a bad signature, a CRC mismatch, IHDR missing, IHDR not first, no chunks at all, zero width, zero height, an
unknown compression method, an unknown filter method, an unknown interlace method, IDAT chunks that are not
consecutive, no IDAT, no IEND, an unknown critical chunk, a chunk cut off inside its data, a chunk cut off
inside its header, a corrupt deflate stream, a wrong check value, a zlib header that declares a preset
dictionary, a filter byte PNG does not define, and inflated data shorter and then longer than the header
implies). Every case asserts the exception type exactly, that the message begins with the source name the
test passed in, and the sentence that names the fault.

**What I looked at, not only the tests.** A throwaway test (written, run and deleted in this session) decoded
each malformed file under the name `packs/sunrise-mod/art/roof-tile.png` and wrote the 28 messages out to
`tmp/look/refusals.txt`, which I read. They read as one voice - "packs/sunrise-mod/art/roof-tile.png is not a
PNG this engine reads: ..." then the fault - and each one says enough to act on without opening code:
"its header says the image is 0 by 3 pixels, and an image is at least one by one"; "chunk IHDR carries CRC
0x4B0B5139, but its type and data give 0xB4F4AEC6"; "chunk IDAT says it holds 12 bytes, and the file ends
inside them"; "its pixels are bit depth 8, colour type 3 (a palette); this engine reads eight-bit images that
are not interlaced, whose pixels are red, green and blue with or without an alpha channel (PNG bit depth 8,
colour type 2 or 6)". The reader is still not reachable from the `econ` CLI; T5's bench option is the first
place it will be.

### Decision: how the reader catches damage .NET will not name (T3, 2026-12-11)

**The fault.** A sweep written in this session flipped every byte of a valid 9 by 7 picture (three ancillary
chunks, five row filters, 11-byte IDATs) to each of 0x00, 0x01, 0x20, 0x7F, 0x80 and 0xFF - 6,804 cases - and
asserted each gave a `PngFormatException` or an image. One escaped: byte 838 set to 0x20 threw
`ZLibException: The underlying compression routine returned an unexpected error code.` That byte is the zlib
stream's second header byte, and 0x20 happens to be a *legal* value there: bit 5 says a preset dictionary was
used (RFC 1950, 2.2) and 0x20 also satisfies the header's multiple-of-31 check against the 0x78 `ZLibStream`
writes. The dictionary is not in the file, so .NET's inflater cannot start.

**Options:**
- Catch `ZLibException` by its own type. **Not possible**: `System.IO.Compression.ZLibException` is internal
  to .NET - it is in no reference assembly (`grep` over
  `C:/Program Files/dotnet/packs/Microsoft.NETCore.App.Ref/10.0.16/.../System.IO.Compression.xml` finds
  nothing) and the compiler says `CS0246: The type or namespace name 'ZLibException' could not be found`.
- **Catch `IOException` beside `InvalidDataException`**, which `ZLibException` derives from. One extra catch
  clause on the inflate path. The cost: a genuine read failure of the stream the caller handed us (a disk
  error, a zip entry that will not decompress) is reported as damaged pixel data rather than let through,
  with what .NET said kept as the inner exception.
- Compare `GetType().FullName` against `"System.IO.Compression.ZLibException"`. Precise today, but it binds
  the engine to a type name .NET does not promise and reads as a workaround rather than a rule.
- Refuse the preset-dictionary bit in the header ourselves before inflating. It would need the zlib header
  parsed here, which is .NET's job, and it would still leave whatever else zlib reports this way.

**Chosen: catch `IOException` beside `InvalidDataException`** (`src/Economicon.Core/PngDecoder.Rows.cs`), both
through one `Damaged` helper so the two paths cannot drift. goal.md's *Clear errors* item asks that a
malformed file "is never another exception type", and that is what a loader and T4's fuzz target both rely
on; a type .NET keeps internal cannot be the thing standing between them and that promise. The two faults
mean the same to whoever has to fix it, which is A3's reasoning again.

**What it cost, and what the sweep says about the rest.** After the fix the same byte-flip sweep was clean,
and so were two more written in this session: every truncation of that picture (1,134 lengths), and 40,000
random mutations (one to three substitutions, deletions or insertions over three valid pictures, seed
20261211) plus 20,000 random byte strings behind a valid signature (seed 7). 60,000 cases, no escape and no
read past a limit. They are thrown away here - T4 builds the CsCheck target that keeps this property - but
they are why I believe the error surface is closed and not only covered.

### Smaller choices

- **"IHDR missing" and "IHDR not first" give the same sentence.** goal.md asks for a test each, and both
  tests are there, but a reader walking forward cannot tell an absent header from a late one: all it knows at
  the first chunk is that the chunk is not IHDR. So both say "its first chunk is <type>; the specification
  says IHDR is first", naming the chunk that is there instead, which is what section 5.6 requires. A file
  with no chunks at all gets its own sentence ("it holds no chunks at all, so it holds no header and no
  pixels") and its own case.
- **A chunk wedged into the middle of a run of IDATs** reports "its inflated pixel data is shorter than its
  header implies", not "its IDAT chunks are not consecutive": the pixel stream ends at that chunk, so the
  short data is what the reader meets first. The "not consecutive" sentence is what a file gets when the
  pixel data is complete and an IDAT appears after a gap, which is the case the test uses. Both are refusals
  naming the file (questions.md A5).
- **The test-side writer gained one knob per malformation** rather than the tests mutating built bytes:
  the two IHDR method bytes, a declared width and height that differ from the pixels written, chunks before
  IHDR, IHDR, IDAT and IEND each left out, a wrong CRC on a named chunk, and three ways to damage the zlib
  stream (an invalid deflate block type, a wrong check value, a legal preset-dictionary header). A knob
  computes the CRCs over the damaged bytes, so each file is wrong in exactly one way; mutating a built file
  would need every CRC refixed. The two faults that are truncations, and the bad signature, are still done by
  cutting or changing a built file, which is what they are.
- **A filter byte PNG does not define** is written by the test-side writer as that byte in front of an
  unfiltered row, so what the decoder meets is one illegal byte and nothing else.

### Notes for review this task added

None. T3 added no public surface and changed no setting, golden or declared-API file; the note the check still
lists is T2's `src/Economicon.Core/PublicAPI.Unshipped.txt`, reasoned in T2's entry above.

### Follow-ups noticed (not this goal)

- **A failure of the source stream is reported as damaged pixel data.** With `IOException` and
  `InvalidDataException` both caught on the inflate path, a disk error or a zip entry that will not
  decompress mid-read becomes "its compressed pixel data is damaged", with the real cause only in the inner
  exception. Nothing in the repo reaches it (T4's fuzz target reads from memory), and T6 owns what a failed
  load reports, so it is a follow-up: `PngChunks` could mark that the failure came from the caller's stream
  and let it through unchanged, about eight lines.
- **A host that raises `PngLimits.MaxDimension` far past its default could overflow the pixel array's
  length.** `width * height * 4` is an `int` multiply; at the default 16,384 the largest image is
  1,073,741,824 bytes, which fits, but a caller who raised both limits could pass that. T4 owns the limits
  and is where a check on the limits themselves belongs.

## T4: the limits, and the fuzz target that keeps them (2026-12-11)

The reader now holds a file to all five of T1's limits and a CsCheck target drives it with 10,000 random and
mutated files a run. `PngLimits` gained the two limits T2 left to this task, `MaxChunkBytes` (64 MiB) and
`MaxInflatedBytes` (67,125,248), and the decoder refuses limits it could not honour at all. Every refusal
names the limit it hit and the file it was given.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 39.4s and again in 41.8s. The fast tier
took 11.0s before this task and 11.0s then 13.6s after it, the spread being what else runs on the PC rather
than this task: the fuzz target is in the slow tier, and the five tests added to the fast tier take 0.2s
between them. 121 tests under `FullyQualifiedName~PngDecoder` pass. The tests that carry the acceptance:

- `Read_AnImageWiderThanTheLimitAllows_IsRefused` and `Read_MorePixelsThanTheLimitAllows_IsRefused` (T2's,
  for the two limits judged in the header), `Read_AChunkLongerThanTheLimitAllows_IsRefused` and
  `Read_MoreInflatedBytesThanTheLimitAllows_IsRefused` (new). Each passes a tightened `PngLimits` rather than
  a huge file, so each also proves the limit is the caller's to set (goal.md's *Moddability*).
- `PngDecoderAllocationTests.Read_AFileDeclaringFarMorePixelsThanTheLimit_IsRefusedWithoutAllocatingThem`: a
  file of a few hundred bytes whose header claims 16,000 by 16,000 pixels, which is 1,024,000,000 bytes of
  pixels. Refused having allocated **67,688 bytes a run** over four runs with `Allocation.Measure`, which is
  15,000 times under the claim; nearly all of it is the chunk walk's 64 KiB buffer for the bytes of a chunk
  it reads past. The test's allowance is 96 KiB.
- `PngDecoderAllocationTests.Read_AFileWhoseDataInflatesFarPastItsHeader_IsStoppedWithoutAllocatingWhatItInflatesTo`:
  a file whose header says 4 by 3 and whose deflate stream holds 16,781,312 bytes of rows, 329,045 times what
  the header implies. Stopped at the byte after the rows the header asks for, having allocated **67,832 bytes
  a run**, 247 times under what it inflates to.
- `PngDecoderTests.PngDecoder_MorePixelsThanAnArrayOfThemHolds_IsRefused` and
  `PngDecoder_AWiderImageThanARowOfItHolds_IsRefused`: the T3 follow-up, below.
- `PngDecoderFuzzTests.Read_AnyBytesAtAll_GivesAPictureWithinTheLimitsOrOneRefusal` (`[Category("Slow")]`,
  10,000 cases): **10,000 cases, 424 pictures decoded, 130 ms** for the whole sample, no escape. Every case
  gives a picture inside the limits (its size, its pixel count and four bytes a pixel all checked) or one
  `PngFormatException` whose message starts with the name the target passed in; anything else escapes the
  target, and the run is held to a tenth of a second a case.

**What I looked at, not only the tests.** The reader is still not reachable from the `econ` CLI (T5's bench
option is the first place it will be), so as in T3 a throwaway test (written, run and deleted in this
session) read seven files over the limits under the name `packs/sunrise-mod/art/roof-tile.png` and wrote the
messages to `tmp/look/limits.txt`, which I read. Each one names the limit as a number a modder can act on:
"chunk tEXt says it holds 40 bytes, and this engine reads chunks of at most 20 bytes"; "its header implies
264 bytes of inflated pixel data, 8 rows of 33, and this engine reads at most 64"; "its header says the
image is 16000 by 16000 pixels, which is 256000000 pixels, and this engine reads at most 16777216"; and for
limits no reader could honour, "MaxPixels is at most 536870911, 4 bytes a pixel in one array."

### Decision: where each limit is judged (T4, 2026-12-11)

T1 fixed the five values; this task had to choose where each is enforced so that no declared size is ever
believed. **Chosen: three places, each as early as the file lets it be judged.**

| Limit | Judged | Why there |
|-------|--------|-----------|
| Widest and tallest, most pixels | In the `IHDR` read, before the pixel array exists (T2) | The only numbers a header gives that bound an allocation. Measured above: a 1 GB claim costs 67,688 bytes. |
| One chunk's length | In `PngChunks.Next`, against the declared length, before a byte of the chunk is read | Nothing is sized by a chunk's length (the walk streams every chunk through one 64 KiB buffer), so the limit bounds the work, not an allocation. Comparing in long means a chunk declaring up to 2^32-1 is refused rather than read as a negative length. |
| Total inflated bytes | In `ReadPixels`, against what the header implies, before the row buffers and the pixel array | Each file is held to the tighter of its own implied size and the caller's ceiling; the row loop then reads exactly that many bytes out of the inflater and one more, so what stops a bomb is the bytes it actually produced. |

**Options weighed for the inflated-byte limit.** (a) A counting stream wrapped around `ZLibStream` that
throws at the ceiling. It would be the only place the count lives, but with the row loop already reading
exactly `height x stride` bytes and one probe byte, the wrapper could never fire on a file the loop did not
already stop: dead code with a test that could only drive it through a hand-made loop. (b) The pre-check
above plus the loop's own reads, which is what the loop was already doing for "longer than the header
implies" (T2). Chosen (b): one mechanism, no path without a test, and the pre-check is what keeps the
declared size from reaching an allocation at all - which is what the `Allocation.Measure` test needs.

### Decision: how the fuzz target reports a failing case (T4, 2026-12-11)

goal.md asks that a failing case print the seed that reproduces it. CsCheck shrinks a failing input and
throws `CsCheckException` with that seed, but **NUnit drops that message when the failure is an NUnit
assertion**: measured in this session with a target that asserted inside `Check.Sample`, the test's result
read "Multiple failures or warnings in test: 1) SEED EXPERIMENT ..." four times over, with no seed anywhere.
The same target throwing a plain exception instead reported:

```
System.AggregateException : One or more errors occurred. (Set seed: "aD1ErdYc7am1" or
-e CsCheck_Seed=aD1ErdYc7am1 to reproduce (3 shrinks, 3,675 skipped, 10,000 total).
L=206 [137, 80, 78, 71, 13, 10 ... 78, 68, 174, 66, 96, 130])
```

**Chosen: the fuzz target throws its own exception for every case it refuses**, with what the decoder gave
and the bytes that gave it, and NUnit's `Assert` is used only in the test method around the sample (cases
run, pictures decoded, the watchdog). Both messages reach the owner's log that way: CsCheck's seed and
shrunk input, and the target's sentence about what was wrong.

### Decision: the fuzz target's shape and its per-case timeout (T4, 2026-12-11)

**Six generators**, in the shape `ZipPackFuzzTests` and `ContentReaderFuzzTests` established: random bytes;
bytes drawn from a PNG alphabet (the signature, the chunk types the reader knows and some it does not, the
zlib header bytes); every truncation of a valid file; substitutions in a valid file; one byte of a valid file
taken out or put in (the damage that moves every chunk header after it, which a substitution never does);
and a whole file assembled from one drawn number - size, colour type, bit depth, interlace method, which of
seven filter runs, how its deflated data is cut into chunks, one of nine damages and an ancillary chunk or
not. The sixth is what reaches files the reader decodes all the way through: 424 of 10,000 cases.

**The limits the target uses are far under the defaults** (64 a side, 256 pixels, 1,024 bytes a chunk, 512
inflated bytes), so a case that would read or inflate without bound is stopped in microseconds, and all five
are reachable by a drawn or mutated file - the inflated-byte limit included, which is why it is 512 and not
4,096: the largest picture drawn is 8 by 8 four-byte pixels, 264 bytes of rows, so a mutated header asking
for more than 512 is refused by that limit rather than by the pixel count.

**The per-case timeout is a tenth of a second**, measured: 10,000 cases take 130 ms in a Debug build on the
owner's PC, which is 14.6 microseconds a case, so the timeout is some 6,800 times the work a case does. A
case reads bytes already in memory, so unlike the zip fuzz target (whose cases write and reopen a file, and
which had to read a slow case twice because the file system's stalls are not the reader's) there is nothing
in a case's time but the reader: a busy PC cannot reach a tenth of a second here, only a reader that has
stopped making progress. The whole-run watchdog is a minute, about 460 times the measured 130 ms.

### The T3 follow-up this task closed

**A host that raised the limits far past their defaults could overflow the pixel array's length.** The
decoder now refuses such limits when it is built: `MaxPixels` at most 536,870,911 (four bytes a pixel in one
array) and `MaxDimension` at most 536,870,911 (one row of that width in one array), each an
`ArgumentOutOfRangeException` naming the limit and the ceiling. The check is in the decoder's constructor
rather than in `PngLimits`' own `init` accessors: the constraint is the decoder's - what it could allocate -
the record stays a plain value a caller can build with `with`, and one method covers both limits. The
mistake is reported when the decoder is made, before any file is read.

### Smaller choices

- **The chunk-length refusal replaced the `int.MaxValue` check** `PngChunks` had, which no test drove: with
  `MaxChunkBytes` at most an int, a chunk over 2^31-1 is over the limit too, so one comparison and one
  message now cover both, and the message names the chunk type (the type is read before the check for that).
- **The two allocation tests measure four runs each and allow 96 KiB a run.** The measured 67,688 and 67,832
  bytes are nearly all the chunk walk's 64 KiB buffer, which is allocated per read; the allowance leaves
  room for a Debug build and a .NET that sizes the inflater differently while staying thousands of times
  under what either file declares.
- **`BytesAPixel` is named** in the decoder now that the ceiling arithmetic uses it twice.

### Notes for review this task added

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: it declares `PngLimits.MaxChunkBytes` and
  `PngLimits.MaxInflatedBytes`, the two limits goal.md's *Untrusted input* item asks for and T2 left to this
  task. Nothing already declared was changed or removed.

### Follow-ups noticed (not this goal)

- **The engine's other CsCheck targets hide the seed on a failing case.** `ZipPackFuzzTests`,
  `ContentReaderFuzzTests`, `PackManifestFuzzTests`, `DefSetFuzzTests`, `ByteFormatFuzzTests`,
  `CommandLogFuzzTests`, `PeerMessageFuzzTests` and `CommandPayloadFuzzTests` all assert inside
  `Check.Sample`, which is the shape measured above: NUnit reports the assertion and drops CsCheck's seed, so
  an unattended run that fails one of them cannot be reproduced from its log. The fix is the one this task
  took - throw from the target, assert outside it - and it is a few lines in each. Worth a small goal of its
  own; not this one's to fix.
- **The chunk walk's 64 KiB buffer is allocated per read, not per decoder.** T1's record says one decoder
  "holds two rows and a 64 KiB chunk buffer"; the rows are the decoder's and are reused across files, but
  `PngChunks` is made per `Read` and takes its buffer with it, so every decode allocates 64 KiB whatever the
  file's size. It is background work on a loader thread and nothing holds it, but T6 measures a loader's
  cost and may want it: the decoder would own the buffer and hand it to the walk, about five lines.

### Where the goal stands after T4 (2026-12-11)

T1 to T4 pass: the reader, its refusals and its limits are done and the fuzz target keeps them. **No task is
workable now.** T5 to T8 each wait on `m4-render-core` reaching main, and on main
`work/m4-render-core/` still holds only its `goal.md`, so that goal has not been merged: T5 needs its
offscreen targets, T6 its staging and blending record, T7 and T8 build on T6. Nothing in this goal is red and
nothing here needs changing; the next session can pick T5 the moment the drawing work lands.

## T5 (2026-12-12): any offscreen target reads back to a PNG, encoded off the frame thread

`econ bench <suite> --pictures <folder>` now saves what a drawing scenario's last frame drew, as a PNG
written by the one encoder the field images use, encoded on a thread of its own.

**What changed**

- `PngEncoder.WriteRgba` (`src/Economicon.Core/PngEncoder.cs`): the same encoder, writing colour type 6
  instead of 2. `Write`'s bytes and its refusal messages are unchanged byte for byte; both public methods
  are one line over a shared `WriteImage`. No second encoder exists under `src/`.
- `PictureWrites` (`src/Economicon.Render/PictureWrites.cs`): one slot, one background thread named
  `economicon:picture-writes`. `Save` reads the target's pixels on the calling thread (the readback needs
  the device) into a buffer it reuses, hands them over and returns; the encoding and the file write happen
  on the writer's thread. A failure is sticky and names the path; `Dispose` finishes the picture in flight.
- `SpritesLoad.SavePicture` (`src/Economicon.Cli/SpritesLoad.cs`) makes the writer on first use and waits
  for the picture before answering, so the path it returns is a file that is there.
- `BenchmarkScenario.SavePicture` (`src/Economicon.Core/`), `BenchOptions.Pictures`, `PictureFiles` and
  `ScenarioReport.Picture` carry the option through `econ bench`: the folder is made before the first tick,
  the picture is saved after the pass as the pass's other results are read, and its full path is reported.

**Evidence**

- `GREEN in 61.6s` - `[ok] build 23.0s`, `[ok] tests (fast) 34.0s`, `[ok] guard scan 4.5s`.
- Acceptance 1: `PngEncoderTests.WriteRgba_AnImage_RoundTripsEveryPixel`,
  `WriteRgba_PixelsWithEveryKindOfAlpha_RoundTripsTheAlphaChannel`; the field images' fingerprint and golden
  tests were not touched and pass.
- Acceptance 2: `PictureWriteTests.Save_ATargetJustDrawn_WritesAPngWhoseEveryPixelIsTheTargets` and
  `Save_ATargetDrawnWithTransparency_WritesThatAlphaAndNotAnOpaqueOne`; the size limit by
  `Save_TheLargestTargetTheRendererWillMake_IsWithinThePngEncodersLimit` with
  `PngEncoderErrorTests.WriteRgba_MorePixelsThanTheLimit_ThrowsNamingTheCountAndTheLimit` and the renderer's
  own refusal (questions.md, A6).
- Acceptance 3: `Save_APicture_EncodesItOnAThreadThatIsNotTheOneRunningFrames` and
  `Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread`.
- Acceptance 4: the six tests of `BenchPictureTests`, plus
  `SpritesLoadTests.SavePicture_AfterAFrame_WritesAPngOfTheSceneOurReaderDecodesToItsSize`.

**What I looked at (acceptance 5)**

`dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json --pictures <temp folder>`
wrote `engine-render-sprites-load.png`, 474,287 bytes, and reported
`"picture":"...\\engine-render-sprites-load.png"` beside `"produced":"106100000 sprites over 1061 frames on
direct3d12, NVIDIA GeForce RTX 3090"`. I opened that file with my image viewer: a 2,560 by 1,440 picture
filled edge to edge with 32-pixel squares in the eight texture tints - greens, teals, blues, oranges and
yellows - at even density with no banding, no torn or black rows, and a thin dark rim at the very edges
where the scene's clear colour shows through. It is the scene the scenario describes, not a blank or a
half-written frame.

That same pass reported a median of 5.03 ms against the 4 ms budget and no baseline for this machine. The
machine was running two builds and a test run at the time and the pass is the owner's to record on a quiet
machine (T8's note), so nothing here was changed for it; it is said here because the run is the evidence
above.

### Decision: where the encoding runs, and what carries the pixels to it (T5, 2026-12-12)
**Options:** (a) A writer of its own with one background thread, one slot and a reused buffer, modelled on
`TextureUploads`, which is how this repo already moves bulk work off a hot thread. The readback stays on
the calling thread because it needs the GPU device; only the deflate and the file write move. (b) The frame
thread encodes. Measured below: 9.5 ms for a 512-pixel side, 44.3 ms for 1,024, 92.4 ms for 2,048 - six to
sixty times a 1.4 ms frame, which is a visible hitch and breaks the goal's own item.
**Sources:** An experiment in this worktree: a temporary fixture drew a frame, saved it, and timed the
handover and the frames that ran beside it (owner's PC, under the agent job, with other work running):
`side 512: encode after handover 9.5 ms, 15 frames 1.8 ms`; `side 1024: 44.3 ms, 1.5 ms`;
`side 2048: 92.4 ms, 1.7 ms`. `src/Economicon.Render/TextureUploads.cs` for the thread and handshake shape.
**Chosen:** (a). The frame thread pays only the readback it cannot avoid, and
`Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread` proves it still allocates nothing
while a picture is being written. The overlap test uses a 1,024 side: 44 ms of encoding against 1.5 ms of
frames is a 29-fold margin, and it stays far under the 3 s fast-test ceiling even at the eight-fold slower
deflate this repo has measured on CI.

### Decision: whether readbacks keep alpha (T5, 2026-12-12)
**Options:** (a) Keep alpha and give the encoder RGBA input. The targets are `R8G8B8A8_UNORM` at four bytes
a pixel and `PngDecoder` always answers in four-byte RGBA, so "the decode equals the target's pixels
exactly" is only true if the fourth channel survives. (b) Drop alpha and write three channels. Smaller
files, but a target drawn with transparency would read back as something the target never held, and the
goal's own wording could not be met.
**Sources:** `src/Economicon.Render/OffscreenTarget.cs` (`BytesPerPixel = 4`, the format it creates);
`src/Economicon.Core/PngDecoder.cs` (always four channels out); W3C PNG 3 section 6.1 on colour type 6, as
already cited by T1's record.
**Chosen:** (a). `WriteRgba` is one new public method over the same chunk writer, filter and limits: the
smallest addition that makes the round trip exact. `Save_ATargetDrawnWithTransparency_...` fails under (b).

### Notes for review this task added

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: it declares `PngEncoder.WriteRgba`, the RGBA input
  the goal asks for, and `BenchmarkScenario.SavePicture`, the hook `econ bench --pictures` calls. Nothing
  already declared was changed or removed.
- `src/Economicon.Render/PublicAPI.Unshipped.txt` changed: it declares `PictureWrites` and its members.
  `Economicon.Render` grants no `InternalsVisibleTo`, so a writer the CLI can use has to be public.
- Test renamed: `Bench_AgainstACommitTogetherWithAnOptionAboutAStoredBaseline_ExitsTwo_AndMeasuresNothing`
  is now `...TogetherWithAnOptionThatSaysNothingInThatMode_...`. The guard it tests now also covers
  `--pictures`, which is not about a stored baseline, and the old name would have been a lie; the cases it
  had are all still there with one added.

### Follow-ups noticed (not this goal)

- **`PublicationAllocationTests.Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_...` is flaky
  under load.** It failed once during this task (`reader.Takes` was 0) and passed on its own and in every
  run after, including the green check above. Nothing in this task touches publications; the test waits on
  another thread getting a turn, which a busy build can deny it. Worth a wait with a deadline rather than a
  hope, in whatever goal next touches that file.

## T6 (2026-12-12): a texture asked for by its pack:name ID, read and decoded off the frame thread

A renderer handed an art source answers `LoadTexture(NamespacedId)` with a handle whose file a loading thread
reads, decodes and premultiplies before handing the pixels to the staging uploader. Frames never wait: the
sprites of a texture that is still loading, or that failed, are skipped and counted, and the frame report
carries how many textures are pending, loaded and failed.

**What changed**

- `ArtFile` and `ArtSource` (`src/Economicon.Render/`): the seam. An `ArtSource` is a delegate from a
  `NamespacedId` to an `ArtFile` (the name the pack calls the file, and a stream read once, forward only,
  which the loader disposes). Called on the loading thread alone.
- `ArtTexture` (`src/Economicon.Render/ArtTexture.cs`): the handle, which exists from the moment the ID is
  asked for. `Loaded`, `Failure` and `IsReady` are published with `Volatile`, written by the loading thread
  and read by the frame thread. Not disposable: the renderer owns the textures it loaded and releases them.
- `TextureLoads` (`src/Economicon.Render/TextureLoads.cs`): one background thread,
  `economicon:texture-loads`, one load at a time in the order asked for, over the same gate-and-pulse
  handover `PictureWrites` uses. It reads the file, decodes it through `PngDecoder` with
  `MaxDimension = MaxTargetSize`, premultiplies the alpha in the decoder's own buffer, makes the `Texture`
  and adds it to the uploader. An ID asked for twice gives back the same handle, so its file is read once.
- `Renderer` (`src/Economicon.Render/Renderer.cs`, `Renderer.Textures.cs`): a fourth constructor argument,
  `ArtSource? art = null`; with none, `LoadTexture` throws naming the ID. `DrawSprite(pass, ArtTexture, ...)`
  skips and counts a sprite whose handle has no texture yet (still checking the frame and the pass, so a draw
  outside a frame still throws). `WaitForEveryTexture` is for a loading screen, a benchmark or a test, never
  a frame. The texture surface moved into `Renderer.Textures.cs` to stay under the guard's file-length limit.
- `FrameReport`: `TexturesPending`, `TexturesLoaded`, `TexturesFailed`, in its JSON as
  `texturesPending`/`texturesLoaded`/`texturesFailed`.
- `TextureUploads.ThreadThatStagedTheLastTexture` and `Texture.Release`: the first so a test can see the copy
  into staging happen off the frame thread, the second so the renderer can release a texture it loaded after
  the uploader has stopped, which `Dispose` refuses for a texture still carrying pixels.
- `PngImage.Pixels` widened from `ReadOnlyMemory<byte>` to `Memory<byte>` so the loader can premultiply in
  the buffer the decoder already filled instead of copying every picture again.

**Evidence**

- `GREEN in 63.1s` - `[ok] build 37.6s`, `[ok] tests (fast) 22.3s`, `[ok] guard scan 3.2s`.
- Acceptance 1 (read and decoded off the frame thread, through the art source):
  `TextureLoadTests.LoadTexture_ReadsAndDecodesTheArtFile_OnAThreadThatIsNotTheOneRunningFrames` - the test's
  stream records the thread of every `Read`, and the test compares it, the loader's own thread id and the
  uploader's staging thread id with the thread that ran the frames.
- Acceptance 2 (the blending record's alpha, uploaded through staging):
  `LoadTexture_WithAHalfTransparentTexel_PremultipliesItSoItBlendsBySourcePlusDestinationTimesOneMinusSourceAlpha`
  draws white at alpha 128 over an opaque clear colour and reads back what
  `source.rgb + destination.rgb * (1 - source.a)` predicts, within 1 a channel.
- Acceptance 3 (frames keep running while a file is read, and the pixels arrive exactly):
  `LoadTexture_WhileItsArtFileIsStillBeingRead_RunsFramesAndSkipsItsSpritesUntilThePixelsArrive` and
  `LoadTexture_OnceItsPixelsHaveReachedTheGpu_DrawsTheArtFilesOwnPixels`.
- Acceptance 4 (one read per ID; a failure the caller and the log can read):
  `LoadTexture_AskedForTheSameIdTwice_ReadsTheArtFileOnceAndGivesBackTheSameTexture` (a counting source),
  `LoadTexture_WithAnArtFileThatIsNotAPicture_LeavesItFailedNamingTheIdAndTheFileAndGoesOnDrawing`,
  `LoadTexture_WithAPictureWiderThanTheLargestTextureTheRendererHolds_LeavesItFailedSayingTheLimit` and
  `LoadTexture_OnARendererGivenNoArtSource_ThrowsNamingTheId`.
- Acceptance 5 (the counts, and nothing allocated a frame):
  `Frames_DrawingSpritesWhileATextureLoads_AllocateNothingOnTheFrameThread` - 3 warm-up and 12 measured
  frames, each drawing a ready sprite and a loading one, `Allocation.Measure` returning 0 bytes on the frame
  thread while a load was in flight.

**What I looked at, not only the tests**

`dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json` on the owner's PC: the
scenario's `lastTick` now reads `"spritesSkipped":0,"uploadedBytes":0,"texturesPending":0,
"texturesLoaded":0,"texturesFailed":0`, so the three new counts reach `econ bench --json` for any drawing
scenario with no work per scene. They are all zero because `sprites-load` still makes its textures from
pixels it holds itself; the scene that loads art by ID is T7's.

That pass exited 1 on the budget: median 5.053 ms against the 4 ms budget, 99th percentile 7.122 ms against
6.9 ms, +34.9 % and +45.7 % on the baseline, 0 hitches, 0 bytes. The PC was not quiet - Steam, Discord, a
game and MSI Afterburner were all running, and T11 of `m4-render-core` already recorded that this scene's
median has no headroom on a shared PC (medians 3.5 to 6.69 ms under concurrent load, 1 of 5 misses in a
*quiet* window). Nothing in this task runs per frame for a renderer with no art source: the frame report
reads three counts through a null handle, the allocation test still measures 0 bytes, and `spritesDrawn`
is still the scene's full 100,000 over 1,061 frames. T7 measures its own scene in a quiet window.

### Decision: the shape of the art source (T6, 2026-12-12)
**Options:** (a) A delegate, `ArtSource(NamespacedId) -> ArtFile`. One method, one implementation today (the
tests'), and the pack loader of T8 is the second. (b) An interface, `IArtSource`, with the same one method.
Room for a second member later, at the cost of a type a mod author has to implement instead of a lambda.
**Sources:** `.claude/rules/code-quality.md`: "No interface, abstract base, factory or wrapper unless there
are already two real implementations or callers that need it... use a delegate for a single seam".
`src/Economicon.Render/IRenderer.cs` is the one interface here, and it exists because the renderer is the
engine's drawing API, not a seam.
**Chosen:** (a). The loader needs exactly one question answered - "give me the bytes for this ID" - and a
delegate makes both a test source and a pack source one expression. If a second question appears (a list of
what a pack holds, say), that is a type of its own and this delegate can be a member of it.

### Decision: a handle of its own, or the Texture the pixels end up in (T6, 2026-12-12)
**Options:** (a) `ArtTexture`, a handle that exists before the texture does and carries the ID, the texture
once it is decoded and the failure if it could not be. (b) Give back a `Texture` straight away, made empty
and filled in when the file is decoded: no second type, but a texture whose width and height are unknown
until the file is read, so `DrawSprite`'s check of the sprite's rectangle against the texture would have
nothing to check against and `Texture.IsReady` would mean two different things.
**Sources:** `src/Economicon.Render/Texture.cs` (`Width`, `Height` and the rectangle check they feed,
`IsReady` meaning the pixels have reached the GPU); `src/Economicon.Render/TextureUploads.cs` (the uploader
takes a texture whose pixel buffer it already holds).
**Chosen:** (a). A texture that does not know its own size yet would weaken a check every sprite goes
through. The handle keeps `Texture` what it is - pixels on the way to the GPU, of a known size - and gives
the ID, the pending state and the failure somewhere honest to live.

### Decision: how many loads run at once (T6, 2026-12-12)
**Options:** (a) One thread, one load at a time, in the order asked for. (b) A pool, several files decoding
at once. Faster for a hundred-file loading screen, at the cost of cores the game wants and of several
decoded pictures held in memory at once.
**Sources:** the decode measurements in this file's T1 entry (a 1024 by 1024 RGBA picture through the
streaming reader: 3.68 ms a texture over 100 textures, 4.36 ms median for a single decode on this PC)
against `RendererSettings.DefaultUploadBytesPerFrame` in `src/Economicon.Render/RendererSettings.cs`
(2 MiB of rows a frame, half a 1024 by 1024 RGBA texture): the decoder produces 4 MiB of pixels every
3.7 ms, about 1.1 MiB a ms, where the uploader carries 2 MiB every 6.9 ms frame, about 0.3 MiB a ms, so one
decoding thread already runs close to four times faster than the GPU can be fed.
**Chosen:** (a), and `TextureLoads`'s remarks say why. The uploader, not the decoder, is the narrow part;
a pool would only make the queue of decoded-but-not-uploaded pixels longer and take cores from the game.
Changing it later is confined to `LoadTextures`.

### Decision: where a picture's alpha is premultiplied (T6, 2026-12-12)
**Options:** (a) In the buffer the decoder filled, widening `PngImage.Pixels` to `Memory<byte>`. No second
copy of the picture, and the decoder stays a decoder: it answers with what the file says, and the renderer
premultiplies because that is what *it* needs. (b) A premultiplying option on `PngDecoder`. One pass over
the pixels instead of two, but a decoder with a rendering concern in it, which the field images and the
fuzz target would carry too. (c) Premultiply into a second buffer the loader owns: another 4 MiB per
1024 by 1024 picture for the collector, for nothing.
**Sources:** `work/m4-render-core/progress.md`, T3's blending record, quoted in `TextureLoads`:
"result.rgb = source.rgb + destination.rgb * (1 - source.a)"; `src/Economicon.Core/PngDecoder.cs` (it owns
the buffer it answers with and nothing else reads it); `src/Economicon.Core/PngImage.cs`.
**Chosen:** (a). Rounded to nearest - `(channel * alpha + 127) / 255` - so white at half alpha becomes the
128 the blending record's own numbers are written with, and texels already opaque are skipped.

### Decision: how a picture too large for the GPU is refused (T6, 2026-12-12)
**Options:** (a) Give the loader's decoder `MaxDimension = MaxTargetSize`, so the refusal comes from the
header before a byte of pixel data is inflated. (b) Decode first and let `new Texture(...)` refuse, which
inflates up to 64 MiB of pixels (`PngEncoder.MaxPixels`, 16,777,216 four-byte pixels, which `PngLimits`
takes as its own ceiling) to learn what the header already said.
**Sources:** `src/Economicon.Core/PngLimits.cs` and `PngDecoder.cs` (the dimension is checked against the
limit while the header is read, and its message names the limit); `src/Economicon.Render/Renderer.cs`
(`MaxTargetSize`, 4096 here, which is the largest texture this renderer makes).
**Chosen:** (a). `LoadTexture_WithAPictureWiderThanTheLargestTextureTheRendererHolds_LeavesItFailedSayingTheLimit`
asserts the failure message carries the renderer's own `MaxTargetSize`, so the two limits cannot drift apart
without a test failing.

### Notes for review this task added

- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: `PngImage.Pixels` is now `Memory<byte>` instead of
  `ReadOnlyMemory<byte>` (three lines: the property, the `Deconstruct` and the constructor), so the texture
  loader can premultiply in the decoder's buffer. Nothing was removed.
- `src/Economicon.Render/PublicAPI.Unshipped.txt` changed: it declares `ArtFile`, `ArtSource`, `ArtTexture`,
  the renderer's `LoadTexture`, its `DrawSprite` overload for an art texture, `WaitForEveryTexture`, the two
  thread-id properties and the frame report's three counts. The one line removed is the renderer's old
  three-argument constructor, replaced by the four-argument one whose art source defaults to none, which the
  analyzer reports as a declared symbol that no longer exists.
- The renamed bench test is T5's, already reasoned in that entry; this task did not touch it.

### Follow-ups noticed (not this goal)

- **An ID asked for after the renderer is disposed never loads.** `TextureLoads.Load` would queue a handle
  the stopped thread will not take, leaving it pending forever. Nothing reaches it - a renderer's textures
  are asked for while it is alive - and the goal's uses do not, so it is not a task; worth a refusal with a
  clear message in whatever goal gives the renderer a lifetime beyond a scene.
- **`Dispose` drops textures still queued.** The load in flight finishes, the rest are dropped, which is
  what a shutdown wants; `TexturesPending` is left non-zero on a renderer that no longer exists. Harmless
  today because the report dies with the renderer.

## T7 (2026-12-14): the load-while-drawing scene measured against its budget

`econ bench engine-render` holds the goal's *Performance* scene as `engine-render:art-load`: the
sprites-load scene (100,000 moving sprites at 2560 by 1440) with a hundred 1,024 by 1,024 pack textures
asked for at setup, so they are read, decoded, premultiplied and carried to the GPU over the frames that
follow. Its shape: 60 warm-up frames and 1,301 measured frames, of which about 1,250 come after the last
texture has reached the GPU - the whole load is drawn inside the first fifty or so, and the scene goes on
for a thousand frames beyond it, which is what the goal asks for. One load runs at a time on the renderer's
single loader thread (T6's decision), and the upload thread carries at most 2 MiB of rows into each frame.
The art is written into a temporary folder of the suite's own before the first frame and deleted with the
suite, so no picture is committed.

### What four Release runs measured, and where the slow frames sit

`dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json`, on the owner's PC
(AMD Ryzen 9 9950X3D, 16 cores, NVIDIA GeForce RTX 3090, direct3d12, Windows, the agent job pinned to
processors 16-31), four runs one after another:

| run | art-load median | p99 | maximum | hitches | bytes | sprites-load maximum |
|-----|-----------------|-----|---------|---------|-------|----------------------|
| 1 | 4.77 ms | 6.75 ms | **8.04 ms** | 0 | 0 | 7.00 ms |
| 2 | 5.89 ms | 26.92 ms | 51.90 ms | 62 | 0 | 25.03 ms |
| 3 | 5.13 ms | 7.92 ms | **9.78 ms** | 0 | 0 | 8.45 ms |
| 4 | 5.35 ms | 22.14 ms | 52.47 ms | 48 | 0 | 7.89 ms |

Other than the benchmark, the machine was running Windows Defender's scanner (33 % of a core while the
later runs were measured), the search indexer (12 %), Scapewatch (16 %), the desktop window manager (14 %), Chrome and MSI
Afterburner - about one core of the sixteen, none of it on the processors the agent job is pinned to.

The two runs that kept the 13.9 ms maximum did so with room to spare (8.04 and 9.78 ms). The two that did
not are not the load: the counts the scene now reports say the slowest frame of each was drawn *after* every
texture had reached the GPU (51.90 and 52.47 ms, against 28.67 and 11.03 ms for the slowest frame while the
art was still arriving), the garbage collector took 1.0 to 1.4 ms in total from the whole pass of 1,301
frames, and `sprites-load`, which loads nothing at all, hitched to 25.03 ms in the same process in run 2.
Both scenes spike together on a busy machine, with the loader and upload threads idle.

### The zero-byte and zero-wait criteria

Every run allocated 0 bytes over its measured frames, counting the upload thread's own bytes
(`BenchmarkScenario.AllocatedOnOtherThreads`), which is what `Frames_DrawingSpritesWhileATextureLoads_AllocateNothingOnTheFrameThread`
and `Frames_WhileTheLargestTextureIsStillUploading_AllocateNothingOnEitherThread` assert per frame in the
fast tier. The count the scene reports for the frame thread waiting on the texture handoff was 2, 3, 0 and 0
over 1,361 frames; A10 records what that count is and why it is not read as a frame waiting for a load.

### The decode time of one file

T1's record measured a single generated 1,024 by 1,024 RGBA picture: 71,264 bytes on disc, 4.00 MiB of
pixels, decoded in a median of 4.36 ms (min 4.33, max 6.68) with 568 bytes allocated. Under the scene's own
load the same decode takes a median of 5.36 ms (min 4.08, max 15.31 over the hundred of run 1), and a
texture's rows reach the GPU a median of 292 ms after its load began, because the uploader carries 2 MiB a
frame and a hundred textures queue behind one another.

### Twelve more runs, and whether this branch slowed the sprite scene

The four runs above left two questions open: whether the 13.9 ms maximum is really held, and whether the
`engine-render:sprites-load` median that the suite reports over its 4 ms budget is this branch's doing.
`bench engine-render --json --against origin/main` (base commit `52b50e4`, built for the occasion) answers
both over 12 pairs of interleaved runs, 24 passes of each scene, exit code 0
(`work/m4-pack-art/.against-main.json`):

- **`art-load` broke no budget in any of its 12 runs** and allocated nothing in any of them. It is listed
  under `notCompared` because `main` has no such scenario, but it is still measured and still judged against
  its own budget, so those 12 clean runs are the acceptance evidence for T7: no frame over 13.9 ms, 0 bytes.
  Together with the four runs above that makes 14 of 16 passes inside the maximum, and the two that were not
  were the two measured while Defender's scanner was sampling a core.
- **`sprites-load` is not slower on this branch**: median pair ratio 0.984 with a distribution-free interval
  of [0.956, 1.073] at 96.1 % coverage, inside the 5 % tolerance. Its median on `main` measured 4.696 ms
  against head's 4.623 ms, so the budget miss (4 ms) and the gap to its stored baseline (3.746 ms, recorded
  during `m4-render-core`) belong to `main` and the machine, not to the texture work. The suite also reports
  one run over the 13.9 ms maximum (14.02 ms) and one over the 6.9 ms 99th percentile for *that* scene, again
  on both sides of the comparison. Not a finding for this goal; it goes to the owner in the summary, because
  only he re-records a baseline or moves a budget.


## 2026-12-14 — T8: textures from pack art, a mod replaces one, and the scene's baseline

A texture ID now resolves to a file in a content pack through `m3-content-packs`' layered lookup, so a later
pack replaces an earlier pack's art for the same ID; `testmods/TestMod.Presentation` draws a base pack's sign
and a mod pack's banner by ID and reads back the mod's pixels for the replaced one; and the `art-load`
scenario's hundred textures are now a generated pack, read the same way, with the scene's baseline recorded.

### What changed

- `src/Economicon.Render/PackArt.cs` (new) is the art source the renderer is given: it turns a texture ID
  into a path, asks `ContentLookup.Find` for the file, and hands back an `ArtFile` naming the pack the file
  came from. A lookup or read fault becomes a `ContentException` whose message names the ID and the path and
  whose `ContentError` keeps the kind, stage and location the content system produced.
- `src/Economicon.Content/ContentException.cs` (new) carries a `ContentError` out of the loader as an
  exception, because the renderer's loading thread reports failures by throwing (T6).
- `src/Economicon.Render/ArtFile.cs` gained the pack the file came from, so a caller can see which pack won
  the lookup; `TextureLoads` now wraps a decode failure in a `ContentException` with the new
  `ContentErrorKind.PictureUnreadable`, the reading stage, and the pack and file as its location.
- `src/Economicon.Render` now references `Economicon.Content` (design §3: presentation sits above content).
- `testmods/TestMod.Presentation/WidgetShopfront.cs` (new) is a mod-side scene: it builds a renderer over a
  pack lookup, loads two textures by ID and paints them side by side into an offscreen target.
- `tests/TestMod.Presentation.Tests/WidgetShopfrontTests.cs` waits for the pictures to reach the GPU on the
  clock rather than on a count of frames, because the wait is work two other threads do (see below).
- `src/Economicon.Cli/GeneratedArt.cs` writes its hundred files as a folder pack and opens them through
  `FolderPack.Open` and `ContentLookup.Of`, so the scenario reads its art the way a game's and a mod's is
  read rather than through a path callback of its own.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 38.7 s (build 10.8 s, fast tests 24.7 s, guard scan
  3.1 s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 738.5 s (build 43.3 s, all tests 686.1 s, guard
  scan 9.0 s).
- Acceptance 5 (the game repo against this worktree): run from `../tradegame-game` with this worktree's
  `scripts/check.ps1 -Full` and `EngineRoot` pointing here, GREEN in 13.3 s. `dotnet msbuild src/Game/Game.csproj
  -getProperty:EngineRoot -getItem:ProjectReference` confirms the game compiles against this worktree's
  `Economicon.Core` and analyzers, and `git status --short` there is empty afterwards, so no file in that repo
  changed. Every project this goal touched builds under `m1-determinism-analyzers`' rules with no suppression:
  the branch adds no `#pragma warning disable` and no `[SuppressMessage]`.
- Acceptance 1 (the layered lookup, folder and zip alike): `PackArtTests`
  `Open_ForAnIdOnePackHoldsTheArtFor_GivesThatPacksPicture`,
  `Open_ForAnIdALaterPackAlsoHoldsTheArtFor_GivesTheLaterPacksPictureAndNamesThatPack`,
  `Open_ForTheSameArtInAFolderPackAndInAZipPack_GivesTheSamePixels`.
- Acceptance 2 (the two errors): `Open_ForAnIdNoPackHoldsTheArtFor_ThrowsNamingTheIdAndThePathItLookedFor`,
  `Open_ForArtPastThePacksOwnLimitOnAFile_ThrowsNamingThePackAndTheFile`, and in `TextureLoadTests` the two
  broken-file cases, which now expect a `ContentException`.
- Acceptance 3 (a mod replaces a texture and adds one, drawn and read back):
  `WidgetShopfrontTests.Paint_WhereAModPackShipsASignAtTheBasePacksPath_DrawsTheModPacksSign`,
  `Paint_WithAPictureOnlyTheModPackShips_DrawsItBesideTheSign`,
  `Paint_OnceBothPacksPicturesAreOnTheGpu_ReportsBothSpritesDrawn` — 3 of 3 in 32 ms.
  `grep -rniE "testmod|widget-sign|widget-banner" src/` finds nothing, so no file under `src/` names the test
  pack or the mod.
- Acceptance 4 (the scene reads from a pack): `GeneratedArtTests`
  `Source_ForOneOfTheGeneratedIds_ReadsItOutOfTheScenariosOwnPack`,
  `Source_ForEveryGeneratedId_ReadsAPictureOfTheSideItWasAskedFor`,
  `Source_ForAnIdNoGeneratedFileIsFor_SaysSoRatherThanReadingSomeOtherPacksArt`, and the two slow scenario
  tests in `tests/Economicon.Cli.Rendering.Tests/ArtLoadScenarioTests.cs` (2 of 2 in 6 s).

### The full check took three runs; one failure was this task's

The first full run was red on `PngDecoderFuzzTests.Read_AnyBytesAtAll_GivesAPictureWithinTheLimitsOrOneRefusal`
("the decoder gave no answer in 00:00:00.176"). Replaying the seed it named
(`CsCheck_Seed=eRGs4rVxBfQ3`) passed all 10,000 cases in 135 ms, so no case stalls the decoder: the
tenth-of-a-second per-case deadline T4 measured was reached by a busy machine, not by the reader.

The second full run was red on three things, and one of them was this task's doing.
`WidgetShopfrontTests`' fixture waited for the two pictures to reach the GPU by counting frames
(200 of them), and the nested gate `PublicApiGateTests` runs inside the full run ran out of them. That bound
is the wrong shape and `tests/Economicon.Render.Tests/Uploads.cs` says why: a picture is read and decoded on
the renderer's loading thread and only then carried to the GPU over frames, so neither part of the wait is
work the waiting thread does, and a count of frames bounds how often that thread spun rather than how long
the other had. The wait is now bounded by the clock at two seconds — some sixty times the 32 ms the whole
fixture measures on an idle PC — and fails early, naming how many pictures are still being read, if a
picture could not be read or decoded at all. The other two failures that run
(`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime` and the same
fuzz test with a different seed) are neither of them touched by this branch; both passed in the first and
third runs. No test, budget or baseline was loosened in any of this.

### Does a pack's limit on one file admit the largest art file the reader allows?

Yes, exactly. `ContentLimits.MaxFileBytes` is 64 MiB and `PngLimits.MaxChunkBytes` is the same 64 MiB, so the
largest picture the reader will take through one chunk is also the largest file a pack will hand it. Nothing
decodable is refused by the pack layer first, and nothing the pack admits is too large for the reader.

### The baseline of `engine-render:art-load`

`econ bench engine-render --record` six times in Release on the owner's PC (AMD Ryzen 9 9950X3D, x64,
windows, processors 16-31, NVIDIA GeForce RTX 3090, direct3d12). A baseline is the median of five runs, each
its own process, and a run counts only if it held its own budget: the fifth attempt hitched 28 times to
30.2 ms while something else used the machine and was refused, so a sixth run finished the five.

| run | median | 99th percentile | maximum | hitches | bytes |
|-----|--------|-----------------|---------|---------|-------|
| 1 | 4.76 ms | 6.63 ms | 8.41 ms | 0 | 0 |
| 2 | 4.54 ms | 6.07 ms | 6.81 ms | 0 | 0 |
| 3 | 4.41 ms | 5.94 ms | 6.77 ms | 0 | 0 |
| 4 | 4.80 ms | 6.54 ms | 8.12 ms | 0 | 0 |
| (refused) | 4.54 ms | 16.63 ms | 30.20 ms | 28 | 0 |
| 5 | 4.29 ms | 5.64 ms | 7.15 ms | 0 | 0 |

The baseline stored in `benchmarks/baselines.jsonl` is median 4,541,300 ns, 99th percentile 6,065,100 ns,
maximum 7,145,100 ns. A plain run afterwards passes against it: median 4.47 ms (-1.5 %), 0 hitches, 0 bytes,
100 of 100 textures on the GPU over 1,361 frames, the frame thread blocked on the texture handoff 0 times.
Reading the art through a pack cost the scene nothing measurable: T7's runs before the change had medians of
4.27 to 5.46 ms on the same machine.

`engine-render:sprites-load` still reports its median over its 4 ms budget (4.14 to 5.26 ms across these
runs). T7 established over 12 interleaved pairs against `origin/main` that this is `main`'s and the machine's,
not this branch's; it goes to the owner in the summary, because only he re-records a baseline or moves a
budget.

### Decision: how a texture ID becomes a path in a pack (T8, 2026-12-14)

**Options:**
- *The ID's pack is part of the path*: `pack:name` reads the file `art/` then the pack then the name with a
  `.png` extension. This is what Minecraft does — a resource location `namespace:path` is a file under
  `assets/`, the namespace, the kind of resource and then the path, each namespace its own folder inside a
  pack, and a later pack in the list wins a path conflict. A mod replaces a base texture by shipping a file
  under the base pack's own folder, which is deliberate rather than accidental, and two packs that both call
  a texture `stone` never collide.
- *A flat path, the pack implied by where the file came from*: `pack:name` reads `art/` then the name. This is
  RimWorld's shape — textures are identified by their path under `Textures/`, and if a mod ships a file at
  the same path as the base game's, the last mod loaded wins. It is one folder level shorter, but two mods
  that both ship a `stone` texture overwrite each other without either asking to, and nothing in the path
  says which pack's texture an ID means.

**Sources:** NeoForge, *Resources* (https://docs.neoforged.net/docs/resources); Minecraft Forge, *Resources*
(https://docs.minecraftforge.net/en/latest/concepts/resources/); RimWorld Wiki, *Modding Tutorials/Textures*
(https://rimworldwiki.com/wiki/Modding_Tutorials/Textures) and *Mod folder structure*
(https://rimworldwiki.com/wiki/Modding_Tutorials/Mod_folder_structure). Measured here: the longest ID the
rule has to carry is two 64-character halves, which comes to 136 characters of path, inside
`ContentLimits.MaxPathLength` of 200.

**Chosen:** the ID's pack is part of the path. `ContentLookup` already overrides by path and the later pack
wins, so putting the ID's own pack in the path gives replacement for free and makes it explicit: a mod that
means to replace `base:stone` writes the file under the base pack's folder, and one that means its own
texture writes it under its own. The flat form would make every pack's texture names one shared namespace,
which the engine's `pack:name` identity rule exists to avoid (moddability rule, *Stable, namespaced
identity*).

### Decision: where a broken art file becomes a content error (T8, 2026-12-14)

**Options:**
- *The art source throws, the decoder's failure is wrapped where it happens*: `PackArt` throws a
  `ContentException` for a lookup or read fault, and `TextureLoads` wraps the decoder's `PngFormatException`
  in one naming the pack and file it had just read. Decoding stays where T6 put it, off the frame thread, and
  both kinds of failure arrive at the loader's existing catch as the same type.
- *Move decoding behind the art source*, so every content error comes from one place. This undoes T6's
  split — the art source would have to know about texture formats, the alpha conversion and the decode buffer
  reuse — and the loader would lose the point where it records decode time per texture.
- *Leave `PngFormatException` as it is* and let the loader report it as before. It names neither pack nor
  file, which acceptance 2 asks for, and a mod author would see a message about a byte offset with no file.

**Sources:** the repo itself — `src/Economicon.Render/TextureLoads.cs` as T6 left it (decode and alpha
conversion on the loading thread, decode time recorded per texture), `src/Economicon.Content/ContentError.cs`
(kind, stage, location and message), and the moddability rule, *Mod input is untrusted external data*
("report the pack, file and line").

**Chosen:** the first. The art source throws for what it can see (no such file, too large, unreadable bytes)
and the decoder's failure is wrapped at the one place that knows both the file it came from and that it was
being decoded. `ContentErrorKind.PictureUnreadable` is the new kind for that, and the loader's catch passes a
`ContentException` through unchanged so the pack and file reach the frame report and the log.

### Notes for review this task added

- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `ContentException` and
  `ContentErrorKind.PictureUnreadable` are new public surface the renderer needs to report a content fault as
  one.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: `ReadOnlyMemoryStream` became public because the art source
  hands the renderer a stream over the bytes the pack read.
- `src/Economicon.Render/PublicAPI.Unshipped.txt`: `PackArt` and the pack on `ArtFile` are the art source
  this task adds.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: `WidgetShopfront` is the mod-side scene acceptance
  3 asks for.
- Test renamed: `EconomiconRender_DeclaresAReferenceToEconomiconPlatformAndEconomiconCore` is now
  `EconomiconRender_DeclaresAReferenceToEconomiconPlatformEconomiconCoreAndEconomiconContent`, because the
  task adds that reference and the test names the whole list.
- `benchmarks/baselines.jsonl` gained `engine-render:art-load`: the scene's first baseline, recorded once as
  acceptance 4 asks. No stored baseline was overwritten.

### Looked at through the CLI

`econ bench engine-render --json`: `engine-render:art-load` passes against its new baseline, reports
`"textures-on-the-gpu": 100` and `"frame-thread-blocked-on-the-texture-handoff": 0`, and its `produced` line
names the generated pack's folder, so the scenario's art is visibly coming from a pack on disk.

### Follow-ups

- `econ content validate` still does not decode art files, so a broken picture in a pack is found when a
  texture loads rather than when the pack is checked (goal.md lists this as out of scope).

## Adversary round 1 (2026-12-14)

**Verdict: FIX FIRST.** Two findings block, both about tests that judge the work by how fast a machine
happens to be rather than by a seam the test controls. Everything the goal set out to build held up: the
reviewer's mutation probes (inflated-byte limit, chunk CRC, alpha premultiplication, load dedupe, pack path
segment) were each caught by an existing test; limits are enforced on produced bytes before any allocation;
decode, premultiply, staging copies and every SDL call sit outside the frame thread's gate; the mod path
reaches textures through the public API alone; and `bench --json` carries the frame report, the handoff count
and per-texture decode and upload times.

### Findings that became tasks

- **T9** — `Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread`
  (`tests/Economicon.Render.Tests/PictureWriteTests.cs:132`) fails on CI's windows runner, and has in three
  runs on this branch (49394536286 job 152027552465, 49015136240, 49028687045: `writes.PicturesWritten`
  expected 0, was 1). The test assumes a 1024-side encode outlives twelve cleared frames. The margin recorded
  at progress.md:834 ("29-fold, 44 ms of encoding against 1.5 ms of frames") only allowed for a slower
  deflate; on a GPU-less runner the frames are the slow side, so the write finishes first. The *Gates* item
  ("CI on the goal branch is green: the three OS jobs and the NativeAOT job") is not met.
- **T10** — `PngDecoderFuzzTests` asserts a 0.1 s wall-clock deadline per case
  (`tests/Economicon.Core.Tests/PngDecoderFuzzTests.cs:64`), which a loaded PC reaches on scheduling noise.
  It has now gone red three times on this PC (progress.md:1160 seed `eRGs4rVxBfQ3`; the reviewer's run, seed
  `bAcT_3GAQwz6`), and each seed replays green in about 150 ms for all 10,000 cases, so the input is not slow
  — the machine was busy. The *Untrusted input* item asks for "a per-case timeout generous enough for a busy
  PC", and the workflow rule "a check that only holds on an idle PC is wrong" is broken.

### Findings recorded, not tasks

- The reader's limits and the loads-at-once number cannot be set by whoever creates the renderer:
  `TextureLoads.cs:57` builds `new PngDecoder(new PngLimits { MaxDimension = maxTextureSize })` and
  `RendererSettings` carries neither. `PngDecoder(PngLimits)` is public for a direct caller and both choices
  have decision records (progress.md:323, :968), so no mod is shut out; moving the knobs onto
  `RendererSettings` is a follow-up.
- A later pack can replace or add an art file but not remove an earlier pack's: `ContentLookup` has no
  removal for raw files. Outside this goal's *Done when*; a follow-up for when art becomes patchable content.
- `econ bench` has no per-scenario filter, so probing one scenario runs the other too (minutes per probe).
  A follow-up for the bench verb, not this goal.
- Frame budget on a loaded PC: the reviewer measured `art-load` at median 6.93 ms, max 54.3 ms against the
  13.9 ms maximum — but `main`'s own untouched `sprites-load` missed the same budget the same way (median
  6.16 ms, max 52.4 ms) on the same PC in the same hour. Machine load, not the goal, by progress.md's own
  re-measure rule. `allocatedBytes` was exactly 0 in every one of those runs.
- `frame-thread-blocked-on-the-texture-handoff` read 2 rather than 0 in the reviewer's loaded runs. A10
  reads goal.md's "the frame thread waits on a load 0 times" as a number the scene reports, and the code
  backs the intent (the gate is held for ring and index bookkeeping only), but nothing fails if that number
  rises. Left as A10 for the owner to reverse; it is not a wait on a load.

### Follow-ups this round added

- The full gate on this PC also hit `BaseBuildCacheTests.Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThat`
  (a base build took longer than the 2-minute bound under load). No file this goal touches is involved; it
  joins `FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_` and
  `PublicationAllocationTests.Advance_WithPublicationsSubscribed` as a load flake outside this goal.
- The macos CI job was cancelled by matrix fail-fast rather than run, so the next green run must be checked
  for all three OS jobs, not two.
- The fast gate also went red once this session on `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne`
  (5.6 s against the 3 s bound); run alone it takes 111 ms and the next fast gate was green in 44.2 s. The
  file is not one this goal touches, so it joins the load flakes above.

## 2026-12-14 — T9: the picture-write overlap test holds the write open itself

### What changed

`PictureWrites` now takes where its pictures go: `PictureDestination` (`src/Economicon.Render/PictureDestination.cs`),
a delegate from the path a save was given to the stream the PNG bytes are written to, defaulting to the file
at that path. Nothing else about the writer changed: the same thread, the same handover, the same buffer, the
same failure handling, and `econ bench --pictures` still writes files through the default.

`Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread` now gives the writer a destination
the test holds open (`tests/Economicon.Render.Tests/HeldPicture.cs`): the writer stops at the picture's first
write, the test waits until it has stopped there, measures its frames, then releases the write and decodes
what the writer produced. The test no longer needs a 1024-side target, so the fixture creates one small
target instead of two and the whole fixture now runs in 77 ms rather than ~250 ms.

### Decision: what seam holds the write open (T9, 2026-12-14)

**Options:**
(a) A picture destination the caller hands in, as the renderer already takes its art source
(`src/Economicon.Render/ArtSource.cs`, used by `TextureLoadTests`' held-load test). The file system is a true
boundary, which the tests rule allows a fake at, and the hold is then a property of the test's own stream: no
production code can tell it is under test, and the write is provably in flight however fast the machine is.
Cost: one public delegate type and an optional constructor parameter.
(b) An internal "pause here" flag with `InternalsVisibleTo` for the test project. Smaller public surface, but
it is a seam that exists only for the test, it opens all of `Economicon.Render`'s internals to its tests
(the project has no `InternalsVisibleTo` today), and the pause would sit in the write loop, where a reader
has to work out that it is never used in a real run.
(c) Keep the frame-count margin and widen it (a bigger target, fewer frames). This is what failed: the margin
assumed the encode is the slow side. On CI's windows runner there is no GPU, so a cleared frame costs more
than a 4 MB deflate and the write finished first, in three runs on this branch (49394536286 job
152027552465, 49015136240, 49028687045). Any margin is a guess about the ratio of two machine-dependent
times; a wider one only moves the machine that breaks it.

**Chosen:** (a). It is the shape the goal already uses for the one other overlap test, it removes the
machine-speed assumption rather than enlarging it, and the seam has a plain reading as production surface:
where a picture goes. The round trip through the held stream also proves more than the old test did — the
bytes the writer produced decode back to the target's pixels, which before was only checked for the file path.

**To change it later:** The destination parameter would come off the constructor and the default inline
again; the held-picture helper and this test's second half would go with it.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 32.7s (build 9.3s, fast tests 20.6s, guard scan 2.8s).
- `dotnet test tests/Economicon.Render.Tests --filter FullyQualifiedName~PictureWriteTests`: 7 passed,
  0 failed, 77 ms.
- The test still catches what it is for: with `held.Release()` moved before the measurement (the write then
  finishes, exactly the CI failure), it fails with `Assert.That(writes.PicturesWritten, Is.Zero) Expected: 0
  But was: 1`. Reverted after the run.
- The real file path is unchanged and still covered by `Save_ATargetJustDrawn_WritesAPngWhoseEveryPixelIsTheTargets`,
  `Save_ATargetDrawnWithTransparency_WritesThatAlphaAndNotAnOpaqueOne` and
  `WaitForEveryPicture_AfterSavingWhereNoFolderExists_ThrowsNamingThePath`, which all go through the default
  destination.

### Notes for review this task added

- `src/Economicon.Render/PublicAPI.Unshipped.txt`: `PictureDestination` and the constructor that takes one
  are the seam this task adds.

### Looked at, not only tested

`dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json --pictures tmp/t9-pictures`
exits 0 and reports `"picture": "...\tmp\t9-pictures\engine-render-art-load.png"`. Both pictures land on disk
(art load 449,468 bytes, sprites load 474,287 bytes) and open as the scene they should be: the pack's quads
over the tinted grid, the loaded art tiles across the top. So the default destination still writes real files
through the CLI; the seam only changes where the bytes go when a caller hands one in.

### CI on the branch head

Run 49404298390 (head `6ba8413`): success on all five jobs, none cancelled — `check (windows-latest)`,
`check (macos-latest)`, `check (ubuntu-latest)`, `native-aot` and `compare-trails`. Windows is the job where
the old overlap test failed three times (49394536286, 49015136240, 49028687045), so the seam does what T9
asked of it.

The fast gate went red once more this session on `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne`
(3.3 s against the 3 s bound) while a release build and the CI poll were running; the same gate was green in
38.7 s with the machine quiet. Same load flake as the entry above, in a file this goal does not touch.

## 2026-12-14 — T10: the fuzz target's per-case bound is one a busy PC cannot reach

### What changed

`PngDecoderFuzzTests` bounds a case at one second rather than a tenth of one, decodes the same bytes once
more when a case goes over it and fails only on a second slow decode, and reports the slowest case of the run
beside the cases run and the pictures decoded. Nothing about the decoder, the generators, the limits, the
10,000 cases, the slow tier or the whole-run watchdog changed.

### Decision: what bounds one fuzz case (T10, 2026-12-14)

**The measurement first.** The slowest case of a run, over 10,000 cases of the same six generators
(`dotnet test --filter FullyQualifiedName~PngDecoderFuzzTests`, Debug, owner's PC, 16 logical processors):

| What was running | Slowest case | Whole sample |
|------------------|--------------|--------------|
| nothing (four runs) | 42.5 ms, 21.8 ms, 23.0 ms, 13.9 ms | 211 ms |
| 24 spinners at normal priority (three runs) | **144.5 ms**, 14.7 ms, 13.7 ms | 242, 200, 251 ms |
| the same, the test host at below-normal priority (three runs) | 22.4 ms, 3.2 ms, 22.3 ms | 215–251 ms |

So the old tenth-of-a-second bound had 2.4 times' headroom on an *idle* PC and was passed outright by a loaded
one, which is exactly the three failures on record (progress.md:1166, seeds `eRGs4rVxBfQ3` and `bAcT_3GAQwz6`,
and the reviewer's run). T4's "6,800 times the work" compared the bound with the *mean* case, 14.6 µs; the
spread is what matters, and the spread is not the decoder's: the same seed's same cases ran 3 ms to 145 ms
depending only on what else had the processors. A collection, the jitter or one descheduling falls on whichever
case is running.

**Options:**
(a) Raise the bound to a second and decode a case that goes over it once more, failing only if the second
decode is also over. A second is some 70,000 times the work a case does and seven times the worst case ever
measured, so the clock alone is already past any stall seen; the re-decode then separates the two causes
outright, since a stall does not repeat on the immediately following decode of bytes already in memory while a
decoder doing too much work on them is slow every time. It is also the shape `ZipPackFuzzTests:51` already
uses for the same reason, and one second is what every other fuzz target in the repo bounds a case at
(`ContentReaderFuzzTests:44`, `DefSetFuzzTests:31`, `PackManifestFuzzTests:41`, `ZipPackFuzzTests:51`;
`DefResolvingFuzzTests:68` uses two) — the PNG target's tenth was the outlier.
(b) Drop the per-case clock and keep only the whole-run watchdog. The measurement says the sample is the
robust bound: 200–251 ms loaded against 211 ms quiet, because a stall falls on one case in 10,000 and not on
the sample, so the minute already stands at some 240 times the loaded sample. But a single case that
terminated after 30 seconds would then pass unnoticed and unattributed, and goal.md asks for a per-case
timeout.
(c) Count work instead of time — bytes inflated, rows reconstructed. The limits already bound every one of
those (64 a side, 256 pixels, 1,024 bytes a chunk, 512 inflated bytes) and the target already checks what came
back against them, so such a count would re-assert the limits and still say nothing about a decoder looping
without producing bytes, which is the failure a timeout is there for.

**Sources:** the measurements above, run in this session; the five sibling fuzz targets' bounds, read in this
session.

**Chosen:** (a). The clock is far above the machine's noise and the re-decode is what makes the judgement the
decoder's rather than the scheduler's, at the cost of one extra decode on a case that is rare by construction.
The whole-run watchdog stays a minute: the measurement shows the sample is the bound load does not move, and
it is what catches a decode that never returns at all.

**To change it later:** the constant and `ReadAgainForTheTime` would come out together; nothing outside this
test file reads either.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 31.2s (build, fast tests, guard scan) with the PC quiet.
- The fuzz test with the new bound, under the 24-spinner load: passed, 10,000 cases, 422 pictures decoded,
  slowest case 4.9 ms.
- **A case that is genuinely slow is still caught, with its seed.** With a busy spin of 1.2 s added to both
  the first decode and the re-decode for one drawn case (`source.Length == 7`), the test fails:
  `the decoder gave no answer in 00:00:01.2000636 and then in 00:00:01.2000550 on 0xC43E4A2C2F0F8A`, with
  `Set seed: "6eVbHtxJEJ21" or -e CsCheck_Seed=6eVbHtxJEJ21 to reproduce (2 shrinks, 9,322 skipped,
  10,000 total)`. Reverted after the run.
- **A decode that never returns is still caught by the watchdog, not by hanging the run.** With
  `while (true) { }` in place of that spin for the same case, the test fails in 1 minute with
  `the fuzz run did not finish in 00:01:00; one case is not making progress`. Reverted after the run.
- **The seeds that failed on a busy machine pass.** `CsCheck_Seed=eRGs4rVxBfQ3`: 10,000 cases, 426 pictures,
  slowest case 11.0 ms (138 ms quiet) and 15.8 ms under the 8-spinner load (215 ms).
  `CsCheck_Seed=bAcT_3GAQwz6`: 10,000 cases, 438 pictures, slowest case 11.4 ms (139 ms quiet) and 9.3 ms
  under load (135 ms).
- The test is still `[Category("Slow")]` and still runs `Cases = 10_000`, so the fast gate's time is unchanged
  (31.2 s here against 32.7 s at T9; the gate does not run this test).

### Looked at, not only tested

The test's own output line now carries the slowest case, which is what made every number above readable
without instrumenting anything: `cases run 10000, pictures decoded 422, slowest case 00:00:00.0048851`. Run
with `--logger "console;verbosity=detailed"`.

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 768.2s (build 20.6s, all tests 744.6s, guard scan
  2.9s), which is the run the 10,000 cases take part in.
- CI on the branch head (`7223ecc`): success on Windows, Linux and macOS, plus the ahead-of-time build and the
  trail comparison, none cancelled.
- The loaded full-gate run was abandoned, not failed by this change: with 8 spinners still at normal priority
  the *fast* tier timed out on `NoTestFileButTheSampleDataPacksOwn_NamesOne` (3.9s against its 3s bound) and,
  on a second attempt, on `Upload_AtTheSmallestPerFrameShare_IsCarriedOverAsManyFramesAsItTakes` (5.6s) while
  two gates were running at once. Both are the load flake already recorded twice here, in files this goal does
  not touch, and neither is the fuzz test - which passed under that same load. Eight spinners at normal
  priority are also a heavier load than the owner's, whose agents run below normal; the per-case evidence
  above was gathered under the load deliberately, and the gate itself was then run on a quiet PC.

### Follow-ups noticed

- The four other in-memory fuzz targets (`ContentReaderFuzzTests`, `DefSetFuzzTests`, `PackManifestFuzzTests`,
  `DefResolvingFuzzTests`) bound a case at one or two seconds with no re-decode and report no slowest case, so
  their headroom is unmeasured. The measurement here suggests a second is enough, but nothing in those tests
  would show it shrinking. Outside this goal; a follow-up for whoever owns them.

## Adversary round 2 (2026-12-14)

**Verdict: SHIP.** No findings. Round 2's scope was round 1's two blocking findings and whether their fixes
damaged anything round 1 had cleared.

- **T9 holds.** The reviewer confirmed the write is provably in flight whatever the machine does: the writer
  blocks inside `PngEncoder.WriteRgba`'s first `Stream.Write` until the test releases it, so the hold cannot
  close early. It broke the fix three ways in its own worktree and each went red: making `PictureWrites`
  ignore the handed-in destination (`Expected: 0 But was: 1`), allocating 8 bytes a frame in
  `Renderer.BeginFrame` (fails on the frame thread), and swapping width and height in `WriteOnePicture`
  (caught by the real-file-path test). The seam is not a test detector — `_destination = destination ??
  OpenTheFileAt` is read nowhere else and `src/Economicon.Cli/SpritesLoad.cs:220` is the only production
  caller, through the default. Residual dependence is the 2 s hold bound against a 15-frame window, measured
  at 1.75 ms quiet and 18.0-42.6 ms under 14 below-normal spinners: 47x to 1100x headroom, where the old test
  rested on the *ratio* of two machine-dependent times.
- **T10 holds, and can still fail.** The reviewer mutated `PngDecoder` to spin for seconds on 7-byte inputs;
  the target failed naming both decode times and printed `CsCheck_Seed=3vTKVbM5TRB1` to reproduce. Both
  previously failing seeds replay green quiet and loaded (`eRGs4rVxBfQ3` 20.9 ms, `bAcT_3GAQwz6` 31.3 ms
  under spinners, against the 1 s bound). `Cases = 10_000`, `[Category("Slow")]` and `check.ps1:142` are
  unchanged, so the 10,000 cases still run only under `-Full`.
- **Nothing round 1 cleared was damaged.** The three file-writing picture tests still go through the default
  destination; `../tradegame-game` builds against this branch head with 0 warnings and no file changed (the
  new constructor parameter is optional, so source-compatible); no process file moved.
- The five round-1 findings recorded but not fixed are untouched by T9 and T10 and stay as recorded.

### Follow-ups round 2 added

- `src/Economicon.Render/PictureWrites.cs:219`: a `PictureDestination` that throws anything but
  `IOException`/`UnauthorizedAccessException`, or returns null, escapes `WriteOnePicture` on the writer thread
  and takes the process down. The XML doc states the contract and nothing in the repo reaches it, but the
  class comment ("The write thread cannot throw") is now only true of the default destination. One
  `catch (Exception)` deferring it as the writer's other failures are deferred would close it.
- `tests/Economicon.Core.Tests/PngDecoderFuzzTests.cs:68`: the per-case detection floor moved from 0.1 s to
  1 s and the whole-run watchdog stayed at a minute, so a decoder regression in the 0.1-1 s band would pass
  silently (the reviewer made one spend 0.4 s a case; the test passed, printing `slowest case
  00:00:00.6059084` without asserting on it). Tightening the whole-run bound would restore that sensitivity
  without bringing back the per-case machine dependence.
- `tests/Economicon.Render.Tests/PictureWriteTests.cs:152`: the held round trip compares a solid-colour
  target, so a transposed encode round-trips identically there; width and height are caught only by the
  file-path test. The second half proves less than it appears to.
- `tests/Economicon.Render.Tests/HeldPicture.cs:31`: `WaitUntilTheWriteHasStarted` discards its `Wait`
  result, so a write that never starts is silent at that line (the later assertions still fail the test).

### The full gate at finish

`pwsh -NoProfile -File scripts/check.ps1 -Full` went red once this session on
`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
(frame time 14.35 ms against the 16.20 ms the assertion wanted). The file is not one this goal touches
(`git diff` against the merge base is empty for it) and it is the load flake round 1 already recorded; the
whole fixture re-ran alone in Release in 317 ms, 9 passed. Re-run of the gate recorded below.

The re-run, with the owner's usual load still on the machine, was GREEN in 726.6s (build 31.1s, all tests
692.6s, guard scan 2.8s), with the six notes for review each already carrying a reason above.

### CI at finish

Run 49420078513 on the branch head (`5ecfd87`) is green on every job, none cancelled: `check (windows-latest)`
(the job T9's test failed in three times), `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and
`compare-trails`.
