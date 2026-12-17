# Text on screen

## For the owner
**What changed for you:**
- Text draws on screen: 20,000 letters a frame, well inside its speed budget
- Wrapping, line breaks and the spacing fonts intend, with no stutter
- Mods can replace a font or add their own, and their letters draw

**Before you merge:**
- Take the speed numbers once while you're not playing; the details below name the command

## Details

### What was built

`Economicon.UI` is new. It holds the engine's font interface (`IFontFace`: one face per font file, the pixel
size a parameter on every call, one glyph rasterized into a caller-owned `Span<byte>` at an explicit stride),
the text layout (wrapping at a width at spaces, a too-long word broken between glyphs, `\n`, `\r\n` and a lone
`\r`, the font's own line height and kerning, the missing-glyph box for anything the font lacks), the glyph
atlas (8-bit coverage pages, our own skyline bottom-left packer, a glyph cache keyed by font, code point and a
stepped pixel size, statistics and the pages as PNG), `GlyphSupply` (rasterizing off the frame thread inside a
65,536-pixel-per-frame budget, with pending glyphs and a refill when a page fills up), `FontLibrary` (fonts by
`pack:name` ID, read off the frame thread, including from content packs through the layered lookup a mod's
pack overrides) and `TrueTypeFonts.Read`, the FontStashSharp-backed rasterizer behind that interface. Glyphs
draw as quads through `Economicon.Render`'s existing sprite path - no new shader, no new texture format -
batched per atlas page, and a page whose refill is still in flight is never drawn.
`testmods/TestMod.Presentation` gained a `Nameplate` that draws text, so the whole path is reachable from a mod.

The package set is the owner's answer to Q1 and nothing else: `FontStashSharp.Base` 1.3.1 and
`FontStashSharp.Rasterizers.StbTrueTypeNext` 1.3.1 (so `StbTrueTypeNext` 1.0.3), all AGPL-compatible, no
native libraries, NativeAOT-clean.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench presentation --json --pictures <an existing folder>
```

The `--json` report lists three scenarios. `presentation:text-load` and `presentation:text-load-refill` each
carry a `lastTick.text` block (glyphs drawn, glyphs pending, pages waiting for the GPU, and the atlas: pages,
fraction used, glyphs cached, rasterized, evicted, refills) and a `lastTick.text.atlasPages` path per page.
The pictures land in a folder of each scenario's own under the one asked for, named `atlas-page-0.png` and so
on, and open as the letters the measured pass cached, laid out in their page. `econ font-load <a .ttf>` prints
one line per letter of a face with the sha256 of its coverage, which is how the native build is proved to draw
the same glyphs as the ordinary one.

Measured on this PC (Ryzen 9 9950X3D pinned to processors 16-31, RTX 3090, direct3d12, Release), against a
budget of median 2 ms / 99th 6.9 ms / maximum 13.9 ms:

| scenario | median | 99th | maximum | bytes/frame |
|---|---|---|---|---|
| `presentation:text-load` | 1.3247 ms | 2.7075 ms | 3.4730 ms | 0 |
| `presentation:text-load-refill` | 1.7512 ms | 2.6371 ms | 3.2202 ms | reported, not judged |

Both baselines in `benchmarks/baselines.jsonl` are first baselines for scenarios this goal adds; none was
re-recorded. The adversary's own runs came in over the median budget (3.20 to 4.03 ms), every one of them with
Elden Ring active on the same GPU the scenario renders on; goal.md's *Provisional budgets* rule re-measures a
miss taken while the owner plays, which is the one *Before you merge* bullet.

### The adversary's verdict

Round 1 (2026-12-14, head `4e38188`): **FIX FIRST**, five findings. Four became tasks T11 to T14 and the Gates
item became T15; none was disputed.

Round 2 (2026-12-15, head `b894baac`): **SHIP**, no findings. All five are closed, each re-checked by reverting
the fix and watching a committed test fail: the corrupt-font refusal, the refill draw gate and the atlas's
re-send mark are all protected by tests now, the atlas pictures come out of the CLI, and the pack-font drawing
test really depends on the mod's file. It also probed 40,116 one-byte mutations across the whole committed
font and found no failure that was not a clear refusal. **No disagreements** were recorded in either round.

### Assumptions made (any of these can be reversed)

- **A1** Text can be laid out from 1 pixel tall up to 512, and no larger.
- **A2** A tab or any other control character draws the font's missing-glyph box.
- **A3** The caller's glyph buffer holds only glyphs there is something to draw.
- **A4** Text sizes over 64 pixels snap to one of 64 steps per doubling.
- **A5** Which font a cached glyph belongs to is a number the caller chooses.
- **A6** Whoever builds the text system gives the rasterizing a thread to run on.
- **A7** A glyph is asked for by its font's number, and the engine holds the face.
- **A8** A font too large is refused at once; a font the rasterizer cannot read is logged.
- **A9** A font is the file named after it in the fonts folder of the pack that names it.
- **A10** A damaged font is refused when it is opened, not while a letter is drawn.
- **A11** The build games ship as is checked by drawing the same letters twice.
- **A12** The measuring run reports the frame's numbers and the text's together.
- **A13** One font may be measured from two threads at once, and now is.
- **A14** The random font test is made repeatable by a fixed scan beside it, not a fixed seed.
- **A15** The real test fonts go inside the two font packs that are already committed.

### Decision records (progress.md)

- **T2** A face is one font file with the pixel size a parameter on every call, rasterizing into a
  caller-owned `Span<byte>` at an explicit stride.
- **T2** `econ info` names `Economicon.UI`, so the architecture test now says the CLI reaches only
  `Economicon.UI` of the presentation projects, and the headless list gained five projects.
- **T3** Glyph positions are whole pixels with no rounding step at all, because the interface already gives
  whole pixels.
- **T3** Where *Done when* is silent, wrapping follows UAX #14's own wording: a space is the only break
  opportunity, spaces hang at the break, a too-long word breaks between glyphs, a lone `\r` is a line break.
- **T4** A page holds 8-bit coverage, not RGBA: colour belongs on the quad, at a quarter of the memory and
  upload.
- **T4** Glyphs are packed skyline bottom-left (measured against two alternatives: near 90 % full on a mixed
  atlas, 691 ns a glyph, off the frame thread).
- **T4** The padding around a glyph is a constructor parameter; the engine's own text system passes 1.
- **T4** A pixel size becomes a cache key through a step that doubles with the size, 64 steps per doubling,
  every whole size up to 64 kept exactly.
- **T5** The per-frame limit is a pixel budget (65,536 pixels), passed in rather than a constant, with the
  rasterizing spread off the frame thread.
- **T5** When a page fills, it is emptied and the frames fill it again through the same bounded intake.
- **T6** The largest font file the engine takes is 64 MiB, and it is the caller's number.
- **T6** The `text-load` scene is 16 px body and 24 px heading text, two fonts, 25 headings and 500 rows making
  20,000 glyphs exactly, with 2,000 glyph identities changing every frame.
- **T8** A font ID `pack:name` is the font's name with the TrueType extension, under the fonts folder of the
  pack that names it.
- **T8** `Economicon.UI` reaches the pack layer itself and `RegisterFromPacks` takes the `ContentLookup` a game
  already has; a pack is untrusted input.
- **T7** A broken font fails at the read, so the pack loader turns one `InvalidDataException` into a
  `ContentError` naming the font, the pack and the file.
- **T7** The native build is proved by `econ font-load`, which prints per-letter metrics and the sha256 of the
  coverage, compared between the two builds.
- **T9** Text needs no shader, texture format or pipeline state of its own: it batches with sprites that share
  the page, so a mod reaches text through the sprite path it already has.
- **T10** The slow frame was per-glyph lookup, fixed as `GlyphMeasurements` (a block array of glyph ids, a
  per-size metrics array and one open-addressed kerning table per size, published with `Volatile.Write`).
- **T11** The fuzz test is made repeatable by a fixed deterministic scan of the table directory beside the
  random run, not by pinning a seed (A14).
- **T12** A frame knows a refilled page has reached the GPU from two integers the page carries, read on the
  frame thread through `Volatile`, with no new cross-thread signal from the renderer.
- **T13** `econ bench --pictures` calls a public `BenchmarkScenario.WritePictures` hook between the pass and
  the reading of its report, so a mod's own scenario can answer it too; it is refused together with
  `--against`, and refuses a folder that is not already there.
- **T14** The test packs hold Chewy (base) and Ultra (mod), the widest-apart pair of small Apache-2.0 fonts.

### Notes for review from `check.ps1 -Full`, with their reasons

- `.github/workflows/ci.yml:153` (a removed line) - the NativeAOT job greps `econ info --json`'s assembly
  lines, and the new `presentation` field moved what they matched. Both greps were extended and a third added
  for `Economicon.UI`; the comment above them gained a clause. Without it CI would have gone red. A later line
  changed again when the committed font moved out of `testmods/` into the CLI project.
- `quality/Packages.props:33-34` (changed package versions) - the two package lines the owner's answer to Q1
  allows, and only those; the comment above them names his answer and each licence.
- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:30` and
  `tests/Economicon.Quality.Tests/EconProcessTests.cs:36` (read as skips or retries) - neither is one: both
  compare the whole `econ info --json` line byte for byte and so carry the new `presentation` field. Both
  still compare the entire line.
- `test removed or renamed: PresentationAssembly_NamesNoSdlTypeInItsDeclaredPublicApi` - renamed to
  `..._NamesNoAdoptedLibraryTypeInItsDeclaredPublicApi`, because the pattern now covers `FontStashSharp`,
  `StbTrueTypeSharp` and `StbTrueTypeNext` as well as `SDL`. The same assemblies, a wider pattern.
- `test removed or renamed: Scenarios_OfThePresentationSuite_AreTheFrameOfInput` - renamed to
  `..._AreTheFrameOfInputAndTheTwoTextScenes`, because it now also asserts the two scenarios this goal adds.
- `.github/macos-gate.slnf` (changed, CI) - the new projects are added, because the filter holds every project
  but the three that need a GPU device, and the UI tests need none.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` - declares the `BenchmarkScenario.WritePictures` hook, public
  so a mod's scenario can answer `--pictures`.
- `src/Economicon.Render/PublicAPI.Unshipped.txt`, `src/Economicon.UI/PublicAPI.Shipped.txt`,
  `src/Economicon.UI/PublicAPI.Unshipped.txt` and `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` -
  declared public API, which the build requires before a public type compiles. `Economicon.UI` has not
  shipped, so nothing outside this goal used an older shape.

No test was skipped or loosened, no analyzer suppressed, no budget lowered and no stored baseline re-recorded
anywhere in this goal.

### Questions still parked

None. Q1 is answered (option 1, the recommended one).

### Follow-ups (not done here)

- The fast check's 3 s per-test limit tips over on repo-scanning tests while the owner plays: measured over
  seven gate runs, a different mix each time, all 150 ms or less on their own. It belongs to the goal that
  owns the gate's limit, not to this one. Those tests should also prune `bin`/`obj` from their walk and read
  the tree once between them.
- `InputBindingTests.Action_BoundToAGamepadAxisThatIsMoved_ReadsHowFarItIsPushed` reads the PC's own
  controller: `InputBindings.Resolve` merges an axis over every pad in the frame, so the owner's stick held
  hard right answered for the injected pad's -1 and the fast gate went red once at the end of this session
  (it passes on its own, and the full gate was green). Fixing it needs either test-side suppression of real
  devices or a seam that resolves bindings from one device - how the engine behaves for local co-op, so the
  owner's call. A follow-up for the input goal, not this one.
- `SequenceLock.ReadsAgain` (`tests/Economicon.Sim.Tests/PublicationHandoverScaleTests.cs:150`) is an `int`
  counting spins; under load it wraps negative and fails. A pre-existing flake in another goal's test.
- `PassBaselinesTests` and `EconsReleaseBuild_*` spawn `dotnet build` with a two-minute limit that is too
  tight on a loaded machine. The goal that owns them should raise it.
- The `text-load` bench scene reads its font from disk rather than through a content pack, so the measured
  path is not the one a mod uses.
- A page held back after a refill is invisible for as many frames as its upload takes, so a thrashing scene
  drops about a third of its glyphs in that one frame. Sending the rows the live glyphs occupy first would
  shorten the gap.
- Nothing stops `WritePage` writing a page while another thread rasterizes onto it.
- `LaidOutTextJson` and `FontLibraryJson` exist but no `econ` verb emits them; both are visible only inside a
  bench `lastTick`.
- `econ bench` has no per-scenario filter, so proving one text scenario in Release runs all three.
- A quick subset of the font fuzz scan (the table header's 12 bytes) would fit the fast tier; both fuzz tests
  are slow-tier today, so only CI and the full check cover the refusal path.
- `TryRasterize` walks the pages from the first on every miss; remembering the first page with room would pay
  off on an atlas with dozens of pages.
- `FolderPack.Read` throws `FileNotFoundException` for a file that vanished from disk after the pack was
  opened, where every other read fault is a returned `ContentError`. It belongs to `Economicon.Content`.
- The row and heading text is built twice, once in the CLI scene and once in the test scene; a shared sample
  text helper in `Economicon.Testing` would remove that when a third caller appears.
- `../tradegame-game/Directory.Packages.props:5` imports the engine's package versions by walking up to the
  main checkout rather than through `$(EngineRoot)`, so a worktree override points the build at the worktree
  but the versions at the main checkout. The goal that owns that repo's build wiring should fix it; this goal
  may not touch that repo.
- Tab stops, hyphen break opportunities and subpixel positioning of a whole run are features a later goal
  would add; the standard's wording for each is recorded in the T3 entry.
- The refill scenario reports about 69 MB of allocation under `MayAllocate`; that is the refill path's figure,
  not the picture writing's.
- Scratch folders `tmp/t14-metrics`, `tmp/t14-font-chewy` and `tmp/t14-font-ultra` are git-ignored and can be
  removed.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/m4-text`: **GREEN in 809.2s** - build 40.8s,
tests (all) 763.5s, guard scan 4.8s.

GitHub Actions on `c7380be3`, the branch head this summary was written at: all five jobs green -
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`
(run 49438059140).
