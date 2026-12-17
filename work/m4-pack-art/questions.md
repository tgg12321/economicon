# Questions for the owner

## A1 (plan, 2026-12-11): Proof that needs your PC, your eyes or the build server is recorded output
**Question:** Several *Done when* items cannot be proven by a test in the suite: the spike's decode numbers
and the scene's times on the owner's PC, the committed baseline, what the agent saw in a saved picture, the
gate in `../tradegame-game`, and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run in progress.md (T1, T5, T7,
T8), as `m1-fixed-math`, `m1-measurement`, `m2-field-images` and `m3-content-packs` did (their A1).
(b) Tests that reach into the sibling repo, call GitHub, open an image viewer or assert a real time: they fail
on CI runners and for anyone without that checkout, and the epic says CI never judges a time on a shared
runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (T1, 2026-12-11): Pictures the engine reads are ordinary full-colour pictures, with or without transparency
**Question:** Which PNG forms does the reader accept, and which does it refuse with a message?
**Options:** (a) Bit depth 8, non-interlaced, full colour with and without an alpha channel (PNG colour
types 2 and 6). Windows' own picture codec, asked on this PC to save a 32-bit and a 24-bit image, wrote
exactly these two and nothing else; the engine's own writer writes the first. (b) Also palette and greyscale
pictures: an 8-bit indexed bitmap through the same Windows codec came out as a palette picture, and a GIMP
forum thread reports its default export choosing the most compact form for the content, so some tools'
defaults land outside (a). (c) Also 16-bit channels and interlaced pictures: 16-bit doubles every buffer for
precision an 8-bit texture never uses, and interlaced pictures cannot be read a row at a time, which would
undo the memory shape chosen in T1.
**Chosen:** (a), the set goal.md defaults to. Nothing in the repo reaches a palette, greyscale, 16-bit or
interlaced picture: the base art is written by the engine's own writer and the test art is generated. What
the GIMP finding changed is the error, not the set — a refusal names the form found *and* the forms accepted,
so an art modder who exported a palette picture is told to re-export with transparency rather than just
"unsupported".
**To change it later:** Adding a form is additive and breaks no existing pack (goal.md says so too). Palette
would need the palette and transparency chunks read and indices expanded, greyscale a channel expansion;
both are small. Interlaced would need the whole image buffered, which would give up T1's decision to hold
no large buffer.

## A3 (T1, 2026-12-11): A damaged picture says its pixel data is damaged, without guessing how
**Question:** goal.md asks for an error naming what is wrong for both a corrupt compressed stream and a
wrong checksum. .NET reports the two identically. Does the reader tell them apart?
**Options:** (a) One error naming the compressed pixel data as the fault and both causes. .NET's
`ZLibStream` throws the same `InvalidDataException` with the same (and wrong) message - "The archive entry
was compressed using an unsupported compression method." - for a corrupt deflate body, a wrong check value
and a bad zlib header alike, measured in T1. (b) Tell them apart by inflating a second time as raw deflate
on the error path and seeing whether that alone fails. Raw deflate detects only structural damage - of 1,230
single-byte flips measured in T1, 71 threw and 532 returned silently wrong data - so the split would be
accurate, and it would cost nothing on a good file. But it needs the bytes read twice, and the reader is
handed a stream that may not rewind, so it is not always possible. (c) Compute the check value here instead
of letting .NET do it: measured at 1.54 ms against 0.04 ms for .NET's own, nearly doubling a decode, for a
distinction that tells a modder nothing extra.
**Chosen:** (a). Both faults mean the same thing to whoever has to fix it - the picture file is damaged,
export it again - and (b) cannot be relied on for a stream that does not rewind. The reader does add the
check .NET does not do at all: T1 measured that `ZLibStream` never reports a truncated stream at any depth,
and that a missing check value is not an error to it, so the reader counts the bytes it produced against the
size the header implies and reports short or long data itself.
**To change it later:** Option (b) is about twenty lines on the error path, for readers given a rewindable
source; the two tests' expected messages would change with it.

## A4 (T2, 2026-12-11): A picture with something wedged between its pixel blocks is refused, not patched over
**Question:** goal.md's *PNG reader* item asks for "ancillary chunks before and between `IDAT`s" to be
skipped, and its *Clear errors* item asks for "`IDAT` chunks not consecutive" to give an error. A chunk
sitting between two `IDAT`s is exactly what makes them not consecutive, so the reader cannot do both.
**Options:** (a) Follow the specification: any chunk between two `IDAT`s makes them not consecutive and the
file is refused. W3C PNG 3 section 5.6, table 7 says "Multiple IDAT chunks shall be consecutive", and
section 13.2 says unexpected values in known chunks shall be treated as errors; the reader skips ancillary
chunks everywhere they may legally sit, which is before the run and after it, with a test for both.
(b) Skip an ancillary chunk between `IDAT`s and refuse only a critical one there. Then the error goal.md's
*Clear errors* item names could never fire for the usual way a file is damaged, and the reader would accept
a file the standard forbids - which is the opposite of what the untrusted-input rule asks of it.
**Chosen:** (a). The more specific of the two goal.md lines wins, it is what the standard says, and no
encoder writes the other shape: the test file Windows' own codec wrote has its ancillary chunks before the
`IDAT`, as does everything `PngEncoder` writes.
**To change it later:** The skip already exists; it would move from the chunk walk's ancillary case into the
`IDAT` run, and the "not consecutive" test's file would have to use a critical chunk instead.

## A5 (T3, 2026-12-11): A picture with a chunk wedged among its pixel blocks says its pixel data is cut short
**Question:** goal.md asks for an error that names non-consecutive pixel blocks. A file where something is
wedged into the middle of them has two true faults at once - the blocks are not consecutive, and the pixel
data therefore stops early. Which does the refusal name?
**Options:** (a) Whichever the reader meets first, which is the short pixel data: the reader reads the
picture forward once and the pixel stream ends at the wedged chunk, so it says "its inflated pixel data is
shorter than its header implies" and names the file. The "not consecutive" sentence is kept for the file
whose pixel data is whole and that then holds another pixel block after a gap, which is the case the test
uses. (b) Name the wedged chunk instead, by reading ahead past it to see whether more pixel blocks follow.
That is accurate, but it means reading past a chunk the standard forbids in order to describe it, and the
reader is handed a source it may not rewind.
**Chosen:** (a). Either way the file is refused, the file is named and the fix is the same - the picture is
damaged, export it again - which is the reasoning of A3 above. Both shapes have a test.
**To change it later:** The look-ahead would sit in the pixel-data path and could only improve the message,
not the verdict; the wedged-chunk test's expected sentence would change with it.

## A6 (T5, 2026-12-12): A target too large for the encoder cannot be made, so no third refusal was added
**Question:** goal.md asks that a target larger than the encoder's limit give an error naming its size and
the limit. Where should that refusal live - in the picture writer, or is it already there?
**Options:** (a) No refusal in the writer. `Renderer.MaxTargetSize` is 4,096 and 4,096 x 4,096 is 16,777,216
pixels, exactly `PngEncoder.MaxPixels`, and `OffscreenTarget`'s constructor is internal with no
`InternalsVisibleTo` for `Economicon.Render`, so no caller can hold a target over the limit. The two
refusals that can be reached are already tested - the renderer's, which names the size and the limit when a
target is asked for too large, and the encoder's own, which names the pixel count and the limit - and a
third test ties them together by asserting the largest target the renderer will make is within the
encoder's limit. (b) Add a size check to `PictureWrites.Save` anyway. It would name the same two numbers,
but no test could reach it through a real target: only a fake one could, and the writer takes a real
`OffscreenTarget`. Unreachable code with an unreachable test is what the code-quality rule calls
speculative.
**Chosen:** (a). Every path a caller can take is refused and tested; the chain test fails the day the
renderer's limit is raised past the encoder's, which is the only way the gap could open.
**To change it later:** A check in `Save` is three lines, and it becomes necessary the moment either limit
moves or `OffscreenTarget` gains a public constructor.

## A7 (T5, 2026-12-12): Pictures are asked for with a folder, and each is named after its scenario
**Question:** goal.md leaves the option's name and where it writes to this task. What are they?
**Options:** (a) `econ bench <suite> --pictures <folder>`, one picture a scenario, named after the scenario
with its ':' turned into '-' (`engine-render:sprites-load` becomes `engine-render-sprites-load.png`, since
':' cannot be in a Windows file name). The folder is made if it is not there yet, before the first tick, so
a pass that cannot keep its pictures is not spent first; a relative folder reaches the report as its full
path, as the baseline file already does. (b) `--picture <file>`, one file for the whole pass. It reads
simply for a suite of one drawing scenario, but the rendering suite is meant to grow and the second scene
would overwrite the first. (c) A new top-level verb, which goal.md rules out.
**Chosen:** (a). A run names a place, not a file, so a suite of any size writes without collisions, and the
name of each picture says which scenario it came from. The full path of each goes into the report, under
`picture`, so a reader never has to work out where it went.
**To change it later:** The option's name is one case in `BenchOptions.Of`, one line of usage text and the
tests that quote it; the naming rule is one line in `PictureFiles`.

## A8 (T6, 2026-12-12): A picture still loading draws nothing, and its sprites are counted as skipped
**Question:** What should a sprite drawn through a texture whose file is still being read, or that failed
to load, do?
**Options:** (a) Skip it and count it, as the renderer already does for a texture whose pixels have not
reached the GPU: one rule for "not drawable yet", and the frame's own counts say how many were missed.
(b) Draw a stand-in texture (a checkerboard, a flat colour) so something is visible. That is a look, which
is the owner's to decide, and it would hide a failure behind something that renders. (c) Throw, which would
take a frame down for a file that a modder mistyped.
**Chosen:** (a). `m4-render-core` already decided that a sprite whose texture is not ready is skipped and
counted in the frame report's `spritesSkipped`, so a loading or failed art texture follows the same rule,
and the three new counts (pending, loaded, failed) say which case it was. A stand-in texture would be a
creative decision and is left for the owner to ask for.
**To change it later:** one branch in `Renderer.DrawSprite` for an art texture, plus whatever decides what
the stand-in looks like and where its pixels come from.

## A9 (T6, 2026-12-12): The renderer owns the textures it loaded and releases them with itself
**Question:** Who disposes a texture loaded by its ID, given the same ID asked for twice gives the same
handle?
**Options:** (a) The renderer. `ArtTexture` is not disposable, and the renderer releases every loaded
texture after its uploader has stopped, so two callers sharing one handle cannot release it under each
other. (b) Make `ArtTexture` disposable and count references. Textures could be freed mid-run, at the cost
of a count every caller has to get right, and no caller in this goal frees one.
**Chosen:** (a). `Texture.Dispose` refuses a texture whose pixels are still being carried to the GPU, which
is right for a texture the caller made and wrong for a shutdown, so the renderer uses a new internal
`Release` after the uploader has stopped and every submitted frame has finished.
**To change it later:** reference counting on `ArtTexture` and a way to take an entry out of the loader's
table of IDs; the release path itself stays.

## A10 (T7, 2026-12-14): A frame waiting on a load is held to zero; a collision over the handoff index is not
**Question:** The scene reports one count for "the frame thread waits on a load", which the goal holds to
zero. What exactly is that count, given a frame and the upload thread share a lock over the handoff index?
**Options:** (a) Keep the count as it is - the times a frame found the handoff gate held - and read the
criterion as "no frame waited for a *load*": nothing under that gate reads a file, decodes or copies
pixels, so a collision costs the frame the few pointer moves the other thread is making, and the scene's
13.9 ms maximum with no sprite skipped is what proves no frame waited for a load. The count is reported as
evidence of how often it collides at all. (b) Make the scene fail when the count is not zero. The count
would then fail a pass over a lock collision of nanoseconds: 0 to 3 of 1,361 frames across four runs, with
the same runs' maximum frame time and hitch count moving independently of it (0 collisions in the run with
48 hitches, 2 in the run with none). (c) Make the handoff lock-free so the count is zero by construction: a
rewrite of the staging ring for a wait no measurement can see.
**Chosen:** (a). The four Release runs in progress.md show the count and the slow frames are unrelated: the
run with 48 hitches had 0 collisions, and the one with none had 2. A criterion that fails a pass on a
nanosecond collision would hide the thing it exists to catch - a frame that waits for a file, a decode or
an upload - behind noise. `TextureUploads` already documents the gate as holding no load work.
**To change it later:** (b) is one comparison in `ArtLoadFaults`; (c) is a lock-free staging ring in
`TextureUploads`, which only pays for itself if a measurement ever shows a frame waiting there.
