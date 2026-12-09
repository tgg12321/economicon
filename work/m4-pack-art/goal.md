# Pictures that mods can replace: our PNG reader, the shared PNG writer for readbacks, and textures from pack art by ID, loaded and uploaded off the frame thread

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 4). The epic reserves no choice for this child beyond its guardrails, so *Owner decides* holds only those
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Pictures that mods can replace
**Summary:** The engine reads picture files from the game's data and from mods, loading them in the background so the screen never pauses for one. A mod's picture replaces the original by name, and any drawn image can be saved as a picture file you or Claude can open.
**You'll get:**
- Mods replace the game's pictures or add their own, by name
- Pictures load in the background, with no stutter on screen
- Any drawn image saved as a picture file you or Claude can open
- A broken picture in a mod gives an error naming the mod and file

## Why
`m4-render-core` draws textures made from pixels in code, but nothing turns an art file into a texture, and
nothing turns a drawn image into a file. The epic places textures from pack art here and decides that PNG
reading and writing are our own on System.IO.Compression (§11): a reader for the PNG forms the repo uses that
fails with a clear message on any other, and one writer for readbacks, shared with M2's field images. Design
§4.2 says heavy one-off work such as loading and uploading textures never runs inside a frame, and §9 says no
frame may go over 13.9 ms. Design §7 and §8 say a later pack's file replaces an earlier one, every content
error names pack and file, and packs players share are untrusted input. `m4-meshes-materials` (texture IDs in
materials), `m4-text` (the atlas as a PNG), `m4-sample` (the data mod's replaced texture) and
`m4-control-screenshots` (screenshots to PNG) all stand on what this goal builds.

## Done when
Items marked *(waits on `<child>`)* need that child on `main`; see *Waiting on other lanes*.
- [ ] **PNG reader.** Our own reader in a headless project (*Agents decide*; default `Economicon.Core`,
      beside the field images' `PngEncoder`) reads a PNG from a stream or bytes into its width, height and
      8-bit RGBA pixels, row 0 at the top. It reads the forms the decision record lists (default:
      non-interlaced, bit depth 8, truecolour and truecolour with alpha; truecolour reads with alpha 255), so
      every file `PngEncoder` writes reads back exactly. It reconstructs all five row filters (None, Sub, Up,
      Average, Paeth), since an encoder may choose any of them per row; checks every chunk's CRC and the zlib
      checksum; inflates `IDAT` data split over any number of chunks at any byte; skips ancillary chunks; and
      accepts and ignores a `PLTE` chunk in a truecolour image (the PNG specification allows a suggested
      palette there). Tests, with a test-side writer that sets each row's filter by hand: each filter alone and
      all five mixed in one image; one small image's `IDAT` data split at every byte offset; ancillary chunks
      before and between `IDAT`s; a `PLTE` in a truecolour image; 1×1, non-square, and a row length that is a
      multiple of neither 4 nor 8; a file `PngEncoder` wrote reads back to the pixels it was given. At least
      one small generated image (checkerboard or numbered tiles) saved by an encoder outside this repo (for
      example Windows' own image codec), committed as test data with how it was made in progress.md, decodes
      to its expected pixels.
- [ ] **Clear errors.** Every form outside the supported set (with the default set: each other bit depth,
      greyscale, greyscale with alpha, palette, interlaced) gives an error naming the form and the forms
      supported. Every malformed file gives an error naming what is wrong, with a test each: a bad signature,
      a CRC mismatch, `IHDR` missing or not first, a header field out of range (zero width or height, an
      unknown compression, filter or interlace method), `IDAT` chunks not consecutive, no `IDAT`, no `IEND`,
      an unknown critical chunk, a truncated chunk, a corrupt deflate stream, a wrong zlib checksum, an
      invalid filter byte, and inflated data shorter or longer than the header's size implies. The error
      carries the name of the source it was given (pack and file once textures come from packs) and is never
      another exception type.
- [ ] **Untrusted input.** Limits on width, height, pixel count, one chunk's length and the total inflated
      bytes (values in the decision record; at least 4096×4096 pixels, the size `PngEncoder.MaxPixels`
      allows) are enforced while reading, by counting bytes actually produced, never by trusting the sizes a
      file declares. A small file whose header declares an image far over the limit, and one whose data
      inflates far past its declared size, are each stopped at the limit with an error naming it, without
      allocating the declared size (checked with `Allocation.Measure` in the test). CsCheck fuzz tests drive
      the reader with random inputs and with mutations of valid files: each case gives an image or the
      reader's error, never another exception and never a read past a limit, under a per-case timeout
      generous enough for a busy PC (agents set and record it). At least 10,000 cases run in
      `check.ps1 -Full`; a failing case prints the seed that reproduces it.
- [ ] **One shared writer, and readback to PNG** *(waits on `m2-field-images` and `m4-render-core`)*. Images
      are written by the `PngEncoder` that `m2-field-images` built; no second PNG encoder exists under `src/`.
      If the decision record keeps alpha in readbacks, the encoder gains RGBA input as a public addition, and
      the field images' fingerprint constant and golden pictures are unchanged. Any offscreen target within
      `PngEncoder.MaxPixels` reads back to a PNG file whose decode through our reader equals the target's
      pixels exactly (alpha as the record decides); a larger target gives an error naming its size and the
      limit (tested). The encoding runs off the frame thread (a test checks which thread), and the frame
      thread still allocates exactly 0 bytes per frame while it runs. An `econ bench` option (no new top-level
      verb) saves a scene's last frame as a PNG and prints its path in the JSON; progress.md records that the
      agent opened one such file with its image viewer and what it saw.
- [ ] **Textures by ID, loaded off the frame thread** *(waits on `m4-render-core`)*. Asking the renderer for a
      texture by its `pack:name` ID (`NamespacedId`) reads it through the art source the renderer was given
      (a test source until packs land), decodes and stages it on a thread that is not the frame thread (a
      test checks which), converts its alpha to what `m4-render-core`'s blending record requires, and uploads
      it through `m4-render-core`'s staging within its per-frame upload limit. A test holds a load open (a
      source that blocks until the test releases it): frames keep running and the texture's sprites draw as
      `m4-render-core` decided for a texture not yet uploaded (default: skipped and counted); once released,
      the sprite reads back exactly the file's pixels, with a half-transparent pixel matching the blending
      formula within 1 per channel. The same ID asked for twice loads once. A file that fails to load leaves
      the texture failed, with an error naming the ID and its source that the caller can read and the
      structured log records, and frames go on. The frame report counts textures pending, loaded and failed.
      With `Allocation.Measure`, a frame drawing sprites while textures load allocates exactly 0 bytes per
      frame on the frame thread after warm-up (fast test, small target).
- [ ] **Load while drawing** *(scene: waits on `m4-render-core`; baseline: waits on `m3-content-packs`)*.
      `econ bench` has the scene of *Performance*, its art generated before timing and never committed.
      Before packs land it is measured from generated files through the same loader, as evidence only; its
      baseline is recorded once, with the textures read from a generated pack. On the owner's PC in Release it
      exits 0 within its budget: no frame over 13.9 ms, the frame thread waits on a load 0 times (a count the
      scene reports), and the frame thread allocates 0 bytes per frame. Its `--json` carries the last frame's
      report and each texture's decode and upload time. The numbers are in progress.md.
- [ ] **Textures from packs; a mod replaces one** *(waits on `m3-content-packs`)*. A texture ID resolves to
      an art file through `m3-content-packs`' layered lookup (`ContentLookup`), by the rule the decision
      record sets, so a later pack's file for the same ID replaces the texture. The same texture from a folder
      pack and a zip pack gives the same pixels. An ID no pack provides gives an error naming the ID and the
      path looked for; a broken or unsupported art file gives a `ContentError` (the type `m3-content-packs`
      ships) naming pack and file. Through the public API alone, with synthetic test packs of generated art:
      a data mod pack replaces a base pack's texture and adds one of its own; `testmods/TestMod.Presentation`
      draws both by ID into an offscreen target, and the readback shows the mod's pixels for the replaced one.
      No file under `src/` names a test pack or mod.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and the
      NativeAOT job, with the GPU tests running the way `m4-gpu-spike` set them up. Every project this goal
      touches builds clean under `m1-determinism-analyzers`' rules with no suppression.

## Scope
**In:**
- The PNG reader (the supported forms, all five row filters, chunk, CRC and checksum checks, limits), its
  error messages, its fuzz target, and its declared public API.
- Use of the shared `PngEncoder` for readbacks, and the smallest public addition to it a readback needs.
- Readback of any offscreen target to a PNG file, encoded off the frame thread; the `econ bench` option that
  saves a scene's last frame.
- Textures by `pack:name` ID in `Economicon.Render`: the art source they are read through, loading, decoding
  and staging off the frame thread, the alpha conversion, upload through `m4-render-core`'s staging, load
  errors, the counts in the frame report.
- Textures from pack art through the layered lookup; the ID-to-file rule; load errors as content errors.
- The load-while-drawing scene in `econ bench` and its baseline for the owner's PC.
- `TestMod.Presentation` drawing textures by ID; synthetic test packs of generated art.
- Decision records for: the supported PNG forms, the reader's placement and its limits, ancillary chunks it
  ignores (gamma and colour profiles among them), whether readbacks keep alpha, the alpha conversion at load,
  the loader's threads and how many loads run at once, how decode buffers are reused, what a draw of a
  texture that failed to load does, the ID-to-file rule, the `econ bench` option's name and where files go.

**Out:**
- A second PNG encoder, PNG writing beyond what a readback needs, and changing the field images' output
  (`m2-field-images` owns the encoder). The field images' test-side PNG reader stays as it is (it checks the
  encoder independently of engine code).
- Interlaced, palette, greyscale and 16-bit PNGs, and any other image format, unless the repo's own art
  reaches one (then the decision record adds it). Mipmaps, compressed GPU texture formats, texture atlases
  and sprite sheets.
- Screenshots of the window and through the control API (`m4-control-screenshots`); the glyph atlas as a PNG
  (`m4-text` uses this writer); texture IDs in materials (`m4-meshes-materials`).
- Reloading or unloading textures while running (epic, *Out*); animation.
- `econ content validate` decoding art files (a follow-up for M3 or M5's mod tools if wanted).
- The sample and its data mod (`m4-sample`).
- Any change to `tradegame-game`.

## Decisions already made
- **PNG reading and writing are our own on System.IO.Compression** (epic; design §11): the reader handles the
  forms the repo uses and fails with a clear message on any other (workflow doc, *Keep the goal the size it was
  approved at*). The writer lives in a headless project and is shared with M2's field images.
- **The writer already exists.** Under the epic's rule "whichever gets there first builds it",
  `m2-field-images` got there first: on its branch (2026-12-09) `PngEncoder` sits in `Economicon.Core`, public,
  8-bit truecolour without alpha, at most `MaxPixels` (4096×4096) pixels, writing to a stream the caller owns.
  This goal builds no second encoder. Its readback task also needs `m4-render-core`, so waiting for the field
  images to reach `main` costs it little. Use the names that shipped.
- **Packs are untrusted input** (design §8): bounds-checked, size-limited, fuzz-tested. CsCheck already has
  its line in `quality/Packages.props`; the test project only references it.
- **Heavy one-off work never runs inside a frame** (§4.2): reading, decoding and staging run off the frame
  thread; the frame never waits on a load. Loading may allocate (it is background work); the frame thread
  allocates exactly 0 bytes per frame after warm-up (epic, *Performance*). `Allocation.Measure` counts the
  calling thread only, so it measures the frame thread while loaders run.
- **Textures are art files in packs, by ID; a later pack's file with the same ID replaces the texture** (epic,
  *Moddability*). Files override by path in `m3-content-packs`' layered lookup; the ID-to-file rule must fit it.
- **Every content error names pack and file** (design §7); a broken art file is one.
- **Presentation is tier P** (§5) for texture loading in `Economicon.Render`. If the reader goes in a tier L
  project (`Economicon.Core` is), tier L rules bind it: integers only, no `System.Math` (the Paeth predictor
  is written with integer comparisons), culture-invariant messages.
- **Every adopted library sits behind an engine interface; no SDL type in public API** (§11).
- **Sample and test art is generated or plain test data** (epic): checkerboards, solid colours, numbered tiles.
  No creative content, no image someone else made.
- **Dependencies.** To start: `m4-gpu-spike` on `main`. From M1: `m1-rng-ids` (`NamespacedId`) and
  `m1-measurement` (`econ bench`, baselines, `Allocation.Measure`), both on `main`. Readback to PNG: `m2-field-
  images` and `m4-render-core`. Textures by ID and the scene: `m4-render-core` (`IRenderer`, offscreen targets,
  readback, staging, the frame report, `sprites-load`, `TestMod.Presentation`). Textures from packs and the
  scene's baseline: `m3-content-packs` (the loading API, `ContentLookup`, zip packs, `ContentError`). Use the
  names they shipped, not the ones guessed here.
- **The GPU is shared with the owner's games**: fast tests render small offscreen targets (each at most 1 s);
  full-size runs are slow tests or `econ bench` runs, kept brief. Busy-PC rule as in the epic. One lane at a
  time across all epics records a baseline.
- **No new package.** **Native Windows only** for builds, tests and measurements; Linux and macOS in CI.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*): the PNG specification, the
  zlib and deflate RFCs, .NET's decompression APIs and what they allocate, and how established engines load
  textures in the background, as evidence, never copied.

## Waiting on other lanes
The epic's *Parallel lanes* rule (owner, 2026-12-09) applies.
- The branch starts from `main` once `m4-gpu-spike` is there. Tasks 1 to 3 of *Approach* need nothing else.
- Task 4 needs `m2-field-images` and `m4-render-core` on `main`; tasks 5 and 6 need `m4-render-core`; task 7
  (with the scene's baseline) needs `m3-content-packs`. Plan them last, in that order. A task that needs
  another child's work merges `origin/main` first; if that work is not on `main` yet, the task is marked
  blocked with the reason "waits on `<child>` reaching main". That is not an owner question.
- **Clearing a wait.** At orientation, a session merges `origin/main` and clears `blocked_by` on each task whose
  "waits on" work is now on `main`. The autopilot skips blocked tasks and exits when none is workable; the
  orchestrating session restarts it when the work lands.
- **Health while waiting.** When the only tasks left wait on another lane, status.md says Health `slowed`, not
  `stuck`, with a `**Now:**` line saying the work waits for another part of the engine to land.

## Approach
1. Research and a spike: the forms common image editors write by default and what the repo's own art needs;
   decode time and allocation of a 1024×1024 RGBA file through .NET's decompressor; how buffers are reused; the
   reader's placement and limits. Decision records before the public surface is built.
2. The reader: chunks, CRC, header, inflate, the five filters, with the test-side writer, test-first; the
   `PngEncoder` round trip (once the field images are on `main`; until then the test-side writer) and the
   outside-encoder file.
3. The errors for every unsupported form and malformation, the limits, and the fuzz target.
4. *(waits on `m2-field-images` and `m4-render-core`)* Readback of any target to PNG through the shared encoder,
   off the frame thread; the `econ bench` option that saves a scene's last frame.
5. *(waits on `m4-render-core`)* Textures by ID: the art source, loader thread, decode, alpha conversion, staged
   upload, the held-load test, load errors, the frame report counts, the frame-thread allocation test.
6. *(waits on `m4-render-core`)* The load-while-drawing scene, measured from generated files as evidence.
7. *(waits on `m3-content-packs`)* Textures from packs by the ID-to-file rule, folder and zip, content errors,
   the mod replacement through `TestMod.Presentation`; then the scene reads from a generated pack and its
   baseline is recorded.

Rejected: an image decoder package (the epic decides our own; a reader for the forms the repo uses is a small,
closed piece of work with a clear error past it); `System.Drawing` or the OS's image codecs in the engine
(Windows only, and outside the headless stack); decoding or uploading on the frame thread (§4.2); trusting a
file's declared sizes (§8); a second encoder beside the field images' (two to keep in step); recording the
scene's baseline from loose files and again from a pack (re-recording a baseline is the owner's).

## Performance
Measured on the owner's PC by `econ bench`, Release build, offscreen at 2560×1440. **Frame time** is the epic's:
the interval between consecutive frames, taken where the GPU finishes each frame. Every frame path allocates
exactly 0 bytes after warm-up (epic); loader threads may allocate.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `sprites-load` while 100 pack textures (1024×1024) load and upload | no frame over 13.9 ms; first draw of a texture never waits for its load | §4.2, §9 (hitch); provisional (sizes) |

The scene's shape within those numbers (how many frames it runs beyond the time every texture takes to load and
be drawn, at least 1,000; how many loads run at once) is the agents' choice, recorded. Provisional budgets
follow the epic's rule: agents may tighten one from their measurements, never loosen it; one that cannot be met
is parked as a question with the measurements, and tasks that do not depend on it go on. A budget measured
while other lanes run or while the owner plays is judged as measured: a pass stands, a miss is re-measured on a
quieter PC before it counts. The decode time of one 1024×1024 file is recorded as evidence, not budgeted.
Developer loop: no new limit; each fast test stays within the gate's 1 s; fuzz runs over the fast gate's time
go in the slow tier. The summary states the full gate's time before and after.

## Moddability
Textures are art files in packs, by `pack:name` ID: a data mod adds a texture under its own pack's IDs, or
replaces one of an earlier pack's by providing the same ID's file, through the same layered lookup the base
game uses. A presentation mod draws textures by ID through the same public render API the engine uses
(`TestMod.Presentation` plays that mod). Errors name the pack and file, so a modder can fix a broken picture
without reading code. Engine numbers a game or mod would tune (the reader's limits, how many loads run at once)
are passed in by whoever creates the reader or the renderer, so they can move into content without a rewrite.
No hooks, callbacks or options for modders. Proof: the *Done when* item "Textures from packs; a mod replaces
one".

## Visibility
- Readback of any offscreen target to a PNG file Claude opens with its image viewer; `econ bench`'s option saves
  a scene's last frame and prints its path in the JSON.
- The frame report counts textures pending, loaded and failed; the scene's `--json` carries each texture's
  decode and upload time and the frame thread's wait count.
- The structured log records each texture load (ID, pack, file, size, decode and upload time) and each failure
  with its reason, pack and file.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the supported PNG forms beyond the default; the reader's
project (headless, within the dependency rule; default `Economicon.Core`); its public types and names; the
limit values; which ancillary chunks are read or ignored; how decode buffers are reused; whether readbacks keep
alpha and the smallest encoder addition that needs; the shape of the art source textures are read through; the
alpha conversion at load (following `m4-render-core`'s blending record); the colour space textures are sampled
in (following `m4-render-core`'s texture format); the loader's threads and how many loads run at once; what a
draw of a texture that failed to load does (default: skipped and counted, like one not yet uploaded); the
ID-to-file rule within the layered lookup; the `econ bench` option's name and where it writes files; the
scene's name and shape within *Performance*; how the outside-encoder test file is made; fuzz input generation
and the per-case timeout; exception types; internal naming and file layout. The supported PNG forms (what art
modders can export) and the ID-to-file rule (where modders put their art) are decided under the 2026-12-09
delegation and listed in the summary for the owner's review after the fact.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package (a PNG
decoder package among them); committing an image someone else made; any change to the field images' output,
fingerprint or goldens; anything that weakens a check; any owner-controlled file not granted below; any
departure from the design doc beyond what the epic already parked.

## Owner files this goal may change
None. Declared public API files (`src/**/PublicAPI.*.txt`, including the encoder's if readbacks need an
addition), settings and CI are changes agents make with a reason (workflow doc, *Settings and test changes are
yours*).

## Risks and unknowns
- **Other lanes ship different surfaces than guessed here** (`m2-field-images`' encoder, `m4-render-core`'s
  staging and frame report, `m3-content-packs`' lookup and content error). Follow what shipped.
- **Editors write forms the reader refuses** (palette images from optimizers, 16-bit, interlaced). The
  boundary is deliberate; the error names the form and the supported set, so a modder knows what to export.
  Adding a form later breaks no pack.
- **.NET's zlib stream may not check the zlib checksum** unless read to the end; the reader reads to the end
  (it must, to catch data longer than the header implies) and checks it itself if .NET does not.
- **`m3-content-packs`' one-file size limit** must admit the largest art file the reader's limits allow; if it
  is lower, the texture error names that limit and the decision record says so.
- **Garbage collection from large decode buffers.** 100 files of 4 MB each land on the large object heap; a
  full collection can pause the frame thread. The spike measures it, decode buffers are reused, and the scene
  is the proof.
- **.NET 10's decompressor allocates per stream** (as `m2-field-images` found for compression). Loading is
  background work, so this is allowed; it must not reach the frame thread.
- **Uploads from a loader thread** follow SDL_gpu's thread rules as `m4-render-core` settled them.
- **Pixel-exact readback across D3D12, Vulkan and Metal.** Tests use point sampling and pixel-aligned sprites,
  as `m4-render-core` does; any tolerance is stated with its reason.
- **The GPU and CPU are shared with the owner's games and other lanes.** Loader threads run below the frame's
  priority; full-size runs are brief; one lane at a time records a baseline.
- **Context size.** Plan the spike, the reader and its errors, and each waiting task separately.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, the load-while-drawing scene listed with no frame over 13.9 ms and its baseline.
3. The same with the option that saves the last frame: open the PNG it names and see the scene.
4. Read in `work/m4-pack-art/progress.md`: the decision records (the supported forms, the ID-to-file rule), the
   spike's decode and allocation numbers, and what the agent saw in the saved frame.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
