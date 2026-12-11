# Questions for the owner

## Q1 (T1, 2026-12-11): Which parts of the font library should the game carry?
**Decision:** Should the game carry only the font library's letter-drawing part, or more of it?
**Why it matters:** The rest of the library is code we would ship and never use, two pieces of it without a
stated licence. The letter-drawing part also lets us pick the reader that survives a broken font file.
**Choices:**
- **Only the letter-drawing part** (recommended): Three small pieces, every one clearly licensed, and we can take the reader that raises a normal error on a broken font instead of closing the game.
- **The whole up-to-date library**: Those three plus three more, two of them only for a font format we will never use, and the reader that can close the game on a broken font.
- **The library as first granted**: Last updated nearly two years ago, two of its pieces state no licence at all, it is built for an older framework, and it has the same risky reader.
- **The letter-drawing code with no wrapper**: One piece only, but we write and keep the glue the library already gives us, and we are stuck with the reader that can close the game.
**Recommendation:** It ships the least code, every piece in it states its licence, and it is the only choice where a broken or hostile font file raises an error we can handle rather than closing the game.
**Question:** Which package set may `Economicon.UI`'s font rasterizer adapter reference: `FontStashSharp`
1.3.10 with everything it brings in, `FontStashSharp.PlatformAgnostic` 1.6.2, the rasterizing packages alone
(`FontStashSharp.Base` 1.3.1 plus one `FontStashSharp.Rasterizers.*` 1.3.1), or `StbTrueTypeSharp` 1.26.13
directly?
**Context:** The evidence is the T1 entry in `progress.md` (2026-12-11), all of it read, downloaded and built
in that session. The short version:

- The rasterizing does split cleanly from the library's atlas and drawing. `FontStashSharp.Base` is three
  files and nothing else: `IFontLoader.Load(byte[]) -> IFontSource`, and `IFontSource` is metrics, glyph ids,
  glyph metrics, an 8-bit coverage bitmap written into a caller-supplied `byte[]` at an offset and stride, an
  SDF variant and a kern advance (`tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Base/IFontLoader.cs:8-88`).
  The atlas, glyph cache, drawing and layout are all in the other assembly, the one the `FontStashSharp` and
  `FontStashSharp.PlatformAgnostic` packages ship (`tmp/t1-src-fss-pa-1.6.2/src/FontStashSharp/FontAtlas.cs`,
  `FontSystem.cs`, `Interfaces/ITexture2DManager.cs`, `RichText/`), and none of it is reachable from
  `IFontSource`. `StbImageSharp` and `Cyotek.Drawing.BitmapFont` are used by one file in that assembly,
  `StaticSpriteFont.cs` (the pre-baked bitmap-font format), so they are dead weight for us.
- No package in any route ships a native library: zero `runtimes/` entries anywhere.
- Every route is NativeAOT-clean. All six package sets published for `win-x64` with the trim and AOT analysers
  on and their warnings as errors, and produced **zero** warnings; each one's AOT glyph bitmap is byte for byte
  its JIT build's, and all six produce the same bitmap
  (`20D9181D7E497834AA4C298F9B7D957ED78E87EA1B04812833B676FCA5F1DA55`). A canary project with reflection in it
  fails the same settings with `IL2057`, `IL2026` and `IL3050`, so those zeroes are real.
- What separates the routes is what ships and how a malformed font behaves. `StbTrueTypeSharp` is an `unsafe`
  port of `stb_truetype.h` that copies the font into unmanaged memory and keeps a bare `byte*` with no length
  (`tmp/t1-src-stbtt-1.26.13/src/StbTrueType.cs:18-61`, `:63-77`, `:105-122`), then follows every table offset
  the file gives, unchecked (`src/StbTrueType.Generated.FontInfo.cs:1698-1770`). Of seven damaged fonts, three
  killed the process with an `AccessViolationException`; one of those gave three different outcomes over six
  runs of the same binary on the same bytes, once rasterizing a glyph out of heap memory past the buffer. Under
  NativeAOT the crash is not catchable at all. `StbTrueTypeNext` 1.0.3, the same algorithm with no `unsafe`
  anywhere and every read through a bounds-checked managed array
  (`tmp/t1-src-stbttnext-1.0.3/StbTrueTypeNext/FakePtr.cs:22-25`), turned all seven into a catchable
  `IndexOutOfRangeException`, identically on every run and under AOT, with no change to the glyph bitmap. It
  sits behind the same `IFontSource`, so our adapter is unchanged either way. Design §8 makes pack files
  untrusted input, and `StbTrueTypeSharp` cannot be made to honour that from outside, because the offsets it
  follows are inside the tables, not only in the directory an adapter could validate first.

**Options:** licences below are the ones declared in the packages themselves; all of Zlib, MIT, Unlicense and
Apache-2.0 are AGPL-3.0-compatible.

1. **The rasterizing packages alone — recommended.** `FontStashSharp.Base` 1.3.1 (`Zlib`) plus
   `FontStashSharp.Rasterizers.StbTrueTypeNext` 1.3.1 (`Zlib`), which brings `StbTrueTypeNext` 1.0.3
   (`Unlicense OR MIT`). Three shipped assemblies, no native libraries, nothing with an undeclared licence.
   NativeAOT: 0 warnings, AOT bitmap identical to JIT, 1,240,064 B published. Malformed fonts: all seven cases
   a catchable `IndexOutOfRangeException`, same result every run. All three packages set `IsAotCompatible` and
   both `Stb*` projects also set `VerifyReferenceAotCompatibility`. Published 2026-11-12 and still moving.
   The same route with `Rasterizers.StbTrueTypeSharp` 1.3.1 instead (so `StbTrueTypeSharp` 1.26.13,
   `Unlicense OR MIT`) also ships three assemblies and also publishes with 0 warnings at 1,222,144 B, but keeps
   the crashing reader; it is the fallback inside this option if adding `StbTrueTypeNext` is unwanted.
2. **`FontStashSharp.PlatformAgnostic` 1.6.2** (`Zlib`, published 2026-10-17). Brings
   `FontStashSharp.Base` 1.2.9 and `Rasterizers.StbTrueTypeSharp` 1.2.9 (both `Zlib`), `StbTrueTypeSharp`
   1.26.13, `StbImageSharp` 2.30.16 (`Unlicense OR MIT`) and `Cyotek.Drawing.BitmapFont` 2.0.4 (`MIT`):
   six shipped assemblies, two of them (`StbImageSharp`, `Cyotek`) reachable only through the bitmap-font
   format we will never use. `System.Numerics.Vectors` 4.5.0 is listed as a dependency but resolves to nothing
   on net10.0. NativeAOT: 0 warnings, AOT == JIT, 1,222,144 B; 1,306,112 B with its atlas and bitmap-font paths
   forced live, also 0 warnings. Keeps the crashing reader. We would ship its atlas, glyph cache, drawing
   interfaces and rich-text layout as dead code, all of which the design makes ours.
3. **`FontStashSharp` 1.3.10, the granted package** (`Zlib`, published 2025-01-07 — the oldest of the four).
   Same six ids but older: `Base`/`Rasterizers` 1.1.9, `StbTrueTypeSharp` **1.26.12** and `StbImageSharp`
   **2.30.15**, and those last two declare **no licence at all** in the artefacts we would ship (their
   repositories say `Unlicense OR MIT`; the packages say nothing). `FontStashSharp` 1.3.10 and `Base` 1.1.9
   target `netstandard2.0` only and set neither `IsAotCompatible` nor `VerifyReferenceAotCompatibility`, so
   nothing upstream guards their AOT-cleanliness. NativeAOT here: 0 warnings, AOT == JIT, 1,224,192 B. Keeps
   the crashing reader. This package is the earlier name of option 2's assembly, from before the project moved
   repositories; it is not a different library, only a stale copy of it.
4. **`StbTrueTypeSharp` 1.26.13 alone** (`Unlicense OR MIT`). One shipped assembly, 1,216,000 B, 0 warnings,
   AOT == JIT. But we write and keep the metrics, scaling, kerning and bitmap glue that
   `Rasterizers.StbTrueTypeSharp` already provides — small, but it is the adapter the design's library table
   says we adopt — and we are stuck with the crashing reader, since the safe fork lives behind the
   `FontStashSharp.Rasterizers.*` packages' interface.

Not offered, because goal.md fixes the four routes: the same `FontStashSharp.Base` 1.3.1 also has
`Rasterizers.FreeType` (a native dependency) and `Rasterizers.SharpAstro`, and a HarfBuzz text shaper for the
complex-script work the design defers.

**Answer:** _(owner)_
