# Progress

## 2026-12-11 — Planned 10 tasks

`plan.json` holds the goal's nine *Done when* items as its outcomes, copied verbatim, and 10 tasks whose
acceptance criteria trace back to them.

**Why 10 and not 6 to 8.** The goal carries nine *Done when* items, three of which are mechanisms of their own
(layout, the atlas, font loading) and two of which only exist once another lane lands. Two items alone could
not be one session each: item 2 builds a new project, a public interface, a generated rasterizer, the
architecture test and the `econ info` listing; item 4 has ten sub-bullets covering packing, the cache, the
per-frame limit, off-thread rasterizing, the refill, the too-many-glyphs error, font loading and statistics.
Item 4 is therefore split into three tasks along the seams the goal itself draws (the static atlas, the
per-frame update, fonts by ID), and item 7's CPU half rides with the task that first has layout, the cache and
the per-frame update together. The goal's own *Risks* asks for this ("Context size. Plan the day-one research,
the packer measurement and each later piece as separate tasks").

**Where the recurring pieces went.** The packer measurement is inside T4, the first task that uses its answer,
rather than a spike of its own; the `text-load` CPU timing and the CPU allocation test are inside T6; the
scene's first baseline is inside T10 with the scene it measures. No task only re-runs a gate: `finish-goal`
confirms `check.ps1 -Full` and CI once at the end (outcome 9).

**Which waits are already clear, checked against `origin/main` at 4ecb488.**

- The shared PNG writer is on `main` as `Economicon.Core.PngEncoder`
  (`src/Economicon.Core/PublicAPI.Unshipped.txt:294`), so the atlas picture is not blocked and sits in T4; only
  its paths in the frame report wait for the renderer, in T9.
- `m3-content-packs` is on `main`: `ContentLookup.Find`, `LayeredFileResult` and `PackFileResult` are declared
  public (`src/Economicon.Content/PublicAPI.Unshipped.txt:272`), so fonts from packs and the data mod (T8) are
  not blocked.
- `m4-gpu-spike` is on `main`: `Economicon.Platform` and `Economicon.Render` are in `Economicon.slnx`, and
  `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` is the architecture test T2 extends.
- `m4-render-core` is **not** on `main`: `src/Economicon.Render/PublicAPI.Unshipped.txt` carries only the spike's
  surface (`OffscreenTarget`, `TexturedQuad`, `CompiledShader`, `FrameStamps`) — no renderer, passes, batching,
  staged uploads or frame report. T9 and T10 are blocked "waits on `m4-render-core` reaching main".
- `m4-platform-input` is **not** on `main`, so T2 adds the presentation listing in `econ info` rather than
  extending one, and T10 creates the presentation bench suite unless that goal has landed by then.
- T7 carries `blocked_by` `Q1` from the start, as goal.md requires; T1 parks that question.

**Files outside `src/` and `tests/` the plan expects to change, each an agent's with a reason at the time:**
`Economicon.slnx` and the new `PublicAPI.*.txt` files (T2), `quality/Packages.props` for the package set the
owner's answer allows and `.github/workflows/ci.yml` for the NativeAOT publish (T7), `benchmarks/baselines.jsonl`
for the new scenarios' first baselines (T10). No process file is needed by any task.

## 2026-12-11 — T1: the font library's packages, the NativeAOT trial, and Q1 parked

Nothing under `src/` or `tests/` changed. All of this was read, downloaded and built in this session under the
git-ignored `tmp/`, each download in its own new empty folder. `origin/main` was merged first: it is still at
4ecb488, so no `blocked_by` cleared (T9 and T10 still wait on `m4-render-core`).

### What the packages are, read from the packages themselves

Every `.nupkg` below was fetched from nuget.org's flat-container API (`https://api.nuget.org/v3-flatcontainer/`)
and its `.nuspec` and file list read directly, into `tmp/t1-pkg-<id>-<version>/`. Versions were confirmed latest
against each package's `index.json` on that API; publish dates come from nuget.org's registration API
(`https://api.nuget.org/v3/registration5-gz-semver2/`).

| Package | Version | Licence in the package | On §11's list (MIT, BSD, zlib, Apache)? | Published | Ships in a game? |
|---|---|---|---|---|---|
| `FontStashSharp` | 1.3.10 | `Zlib` | yes (zlib) | 2025-01-07 | yes, `lib/netstandard2.0/FontStashSharp.dll` |
| `FontStashSharp.PlatformAgnostic` | 1.6.2 | `Zlib` | yes | 2026-10-17 | yes, `lib/net8.0` and `lib/netstandard2.0` |
| `FontStashSharp.Base` | 1.1.9 | `Zlib` | yes | — | yes |
| `FontStashSharp.Base` | 1.2.9 | `Zlib` | yes | — | yes |
| `FontStashSharp.Base` | 1.3.1 | `Zlib` | yes | 2026-11-12 | yes |
| `FontStashSharp.Rasterizers.StbTrueTypeSharp` | 1.1.9 / 1.2.9 / 1.3.1 | `Zlib` | yes | 1.3.1: 2026-11-12 | yes |
| `FontStashSharp.Rasterizers.StbTrueTypeNext` | 1.3.1 | `Zlib` | yes | 2026-11-12 | yes |
| `StbTrueTypeSharp` | 1.26.13 | `Unlicense OR MIT` | yes (MIT) | 2026-08-08 | yes |
| `StbTrueTypeSharp` | 1.26.12 | **none declared** | cannot tell from the package | 2023-12-16 | yes |
| `StbTrueTypeNext` | 1.0.3 | `Unlicense OR MIT` | yes | — | yes |
| `StbImageSharp` | 2.30.16 | `Unlicense OR MIT` | yes | 2026-08-08 | yes |
| `StbImageSharp` | 2.30.15 | **none declared** | cannot tell from the package | 2024-09-16 | yes |
| `Cyotek.Drawing.BitmapFont` | 2.0.4 | `MIT` | yes | 2022-01-06 | yes |
| `System.Numerics.Vectors` | 4.5.0 | `licenseUrl` only (corefx `LICENSE.TXT`, MIT) | no SPDX expression in the package | — | **no**: it drops out of the graph on net10.0 (see the resolved graphs below) |

**Native libraries.** None. `unzip -Z1` over every package above found **zero** `runtimes/` entries and no
`.so`/`.dylib`/native `.dll` outside `lib/`. Every one is pure managed IL. That is the whole answer to "every
native library each ships under `runtimes/`": there are none, in any of the three packages goal.md names or in
anything they bring in.

**Dependency groups, transitively, as the `.nuspec` files state them.** The group that applies on net10.0 is the
newest one at or below it (`net8.0` where present, otherwise `.NETStandard2.0`).

- `FontStashSharp` 1.3.10 → `Cyotek.Drawing.BitmapFont` 2.0.4, `FontStashSharp.Base` 1.1.9,
  `FontStashSharp.Rasterizers.StbTrueTypeSharp` 1.1.9, `StbImageSharp` 2.30.15, `System.Numerics.Vectors` 4.5.0.
  `Rasterizers` 1.1.9 → `FontStashSharp.Base` 1.1.9 + `StbTrueTypeSharp` **1.26.12**. `Base` 1.1.9,
  `StbTrueTypeSharp`, `StbImageSharp` and `System.Numerics.Vectors` (its net46/netstandard2.0 groups) bring in
  nothing further; `Cyotek` has dependencies only in its `.NETStandard1.3` group (`CoreCompat.System.Drawing`,
  `NETStandard.Library`, two `System.Xml.*`), which does not apply here — its `.NETStandard2.0` group is empty.
- `FontStashSharp.PlatformAgnostic` 1.6.2 → the same five ids, at `Base`/`Rasterizers` 1.2.9 and `StbImageSharp`
  2.30.16; `Rasterizers` 1.2.9 → `Base` 1.2.9 + `StbTrueTypeSharp` 1.26.13.
- `FontStashSharp.Rasterizers.StbTrueTypeSharp` 1.3.1 → `FontStashSharp.Base` 1.3.1 + `StbTrueTypeSharp` 1.26.13.
  Both leaves are dependency-free.
- `FontStashSharp.Rasterizers.StbTrueTypeNext` 1.3.1 → `FontStashSharp.Base` 1.3.1 + `StbTrueTypeNext` 1.0.3,
  both dependency-free.

**What each route actually resolves to on net10.0**, read from each trial project's `obj/project.assets.json`
(`Microsoft.DotNet.ILCompiler` and `Microsoft.NET.ILLink.Tasks` are the AOT toolchain and ship nothing):

| Route | Assemblies that would ship |
|---|---|
| A `FontStashSharp` 1.3.10 | `FontStashSharp`, `FontStashSharp.Base` 1.1.9, `FontStashSharp.Rasterizers.StbTrueTypeSharp` 1.1.9, `StbTrueTypeSharp` **1.26.12**, `StbImageSharp` 2.30.15, `Cyotek.Drawing.BitmapFont` — 6 |
| B `FontStashSharp.PlatformAgnostic` 1.6.2 | `FontStashSharp.PlatformAgnostic`, `Base` 1.2.9, `Rasterizers.StbTrueTypeSharp` 1.2.9, `StbTrueTypeSharp` 1.26.13, `StbImageSharp` 2.30.16, `Cyotek.Drawing.BitmapFont` — 6 |
| C `Base` 1.3.1 + `Rasterizers.StbTrueTypeSharp` 1.3.1 | those two + `StbTrueTypeSharp` 1.26.13 — 3 |
| C′ `Base` 1.3.1 + `Rasterizers.StbTrueTypeNext` 1.3.1 | those two + `StbTrueTypeNext` 1.0.3 — 3 |
| D `StbTrueTypeSharp` 1.26.13 alone | `StbTrueTypeSharp` — 1 |

`System.Numerics.Vectors` 4.5.0 appears in no resolved graph: on net10.0 NuGet drops it, because its
`netcoreapp2.0` assets are `_._` and the types are in the framework. It is a dependency on paper only.

Two packages that **route A alone** would ship, `StbTrueTypeSharp` 1.26.12 and `StbImageSharp` 2.30.15, carry no
licence declaration of any kind in their `.nuspec` — no `<license>`, no `licenseUrl`. Their repositories declare
`Unlicense OR MIT`, but the artefacts we would ship do not say so. Later versions of both do.

### Can the rasterizing be used apart from the library's atlas and drawing?

Yes, and it takes exactly two packages. The split is in the library's own project layout, read from the source at
the commits the `.nuspec` files pin.

- `FontStashSharp.Base` holds nothing but the abstraction: three files,
  `tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Base/{IFontLoader.cs,ITextShaper.cs,ShapedText.cs}` (commit
  `55d5212` of `github.com/FontStashSharp/FontStashSharp.Base`). `IFontLoader.Load(byte[]) -> IFontSource`
  (`IFontLoader.cs:80-88`), and `IFontSource` (`IFontLoader.cs:8-75`) is metrics, codepoint-to-glyph, glyph
  metrics, an 8-bit coverage bitmap into a caller-supplied `byte[]` at an offset and stride, an SDF variant and a
  kern advance. No atlas, no texture, no drawing, no layout anywhere in the assembly.
- `FontStashSharp.Rasterizers.StbTrueTypeSharp` is two files implementing it
  (`src/FontStashSharp.Rasterizers.StbTrueTypeSharp/StbTrueTypeSharpLoader.cs`, `…Source.cs`), and
  `…StbTrueTypeNext/` the same for the other rasterizer.
- The atlas, the glyph cache, the drawing and the layout all live in the *other* assembly, the one the
  `FontStashSharp` / `FontStashSharp.PlatformAgnostic` package ships:
  `tmp/t1-src-fss-pa-1.6.2/src/FontStashSharp/` holds `FontAtlas.cs`, `FontAtlasNode.cs`, `FontSystem.cs`,
  `DynamicSpriteFont.cs`, `Interfaces/{IFontStashRenderer,IFontStashRenderer2,ITexture2DManager}.cs`, `RichText/`
  and `StaticSpriteFont.cs`. None of it is reachable from `IFontSource`.
- `StbImageSharp` and `Cyotek.Drawing.BitmapFont` are used by exactly one file in that assembly,
  `src/FontStashSharp/StaticSpriteFont.cs` (a `grep -rln` over `src/` found no other user) — the BMFont path, a
  pre-baked bitmap-font format with PNG pages. Nothing text needs here touches it.

So routes C and C′ are the design's "FontStashSharp for rasterization only" exactly: the same `IFontSource` our
adapter implements against, and three shipped assemblies instead of six.

**The interface is not stable across `FontStashSharp.Base` versions.** In 1.1.9 and 1.2.9,
`IFontSource.RasterizeGlyphBitmap` takes `(int, float, byte[], int, int, int, int)` — glyph, size, buffer, start,
`outWidth`, `outHeight`, stride; in 1.3.1 it is `(int, float, byte[], int, int)`, stride only. Compiling the same
trial file against 1.1.9 or 1.2.9 fails with `CS7036 … required parameter 'outHeight'`. Our adapter is one file,
so this costs little, but it says the library's public surface still moves between minor versions.

### How the rasterizer reads a malformed font file

**Source.** `StbTrueTypeSharp` is a generated C# port of `stb_truetype.h` and is `unsafe` throughout
(`tmp/t1-src-stbtt-1.26.13/src/StbTrueTypeSharp.csproj` sets `AllowUnsafeBlocks`; commit `5985efc` of
`github.com/StbSharp/StbTrueTypeSharp`). `CreateFont` copies the caller's `byte[]` into unmanaged memory with
`CRuntime.malloc` and keeps a bare `byte*` (`src/StbTrueType.cs:105-122`). `stbtt_fontinfo` stores that pointer
and the table offsets and **no length** (`src/StbTrueType.cs:18-61`). Nothing bounds-checks: `stbtt__find_table`
walks `num_tables` 16-byte records read straight out of the file with no limit (`src/StbTrueType.cs:63-77`), and
`stbtt_InitFont_internal` follows every table offset the file gives, including
`info.cff = stbtt__new_buf(data + cff, 512 * 1024 * 1024)` — a half-gigabyte window declared over whatever
follows the buffer (`src/StbTrueType.Generated.FontInfo.cs:1698-1770`). The adapter adds only a null check and a
bare `throw new Exception("stbtt_InitFont failed")` when init returns null
(`tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Rasterizers.StbTrueTypeSharp/StbTrueTypeSharpSource.cs:25-46`),
and `RasterizeGlyphBitmap` pins `&buffer[startIndex]` and writes `outWidth × outHeight` at the caller's stride
without checking that the buffer holds it (`…Source.cs:122-138`).

**Measured.** `tmp/t1-aot-trial/setM-malformed` feeds seven damaged versions of the trial font through
`FontStashSharp.Base`/`Rasterizers.StbTrueTypeSharp` 1.2.9, and `tmp/t1-aot-trial/setM-next` the same seven
through `Rasterizers.StbTrueTypeNext` 1.3.1, each case in its own process:

| Case | StbTrueTypeSharp | StbTrueTypeNext |
|---|---|---|
| empty array | `Exception: stbtt_InitFont failed` | `IndexOutOfRangeException` |
| 16 garbage bytes | `Exception: stbtt_InitFont failed` | `IndexOutOfRangeException` |
| first 200 bytes of a good font | `Exception: stbtt_InitFont failed` | `IndexOutOfRangeException` |
| first 1 KB of a good font | **process killed**, exit 139, `AccessViolationException` in `ttULONG` — or a thrown exception, or success; see below | `IndexOutOfRangeException`, every run |
| one table offset set to `0x7FFF0000` | **process killed**, exit 139, `AccessViolationException` in `ttSHORT` via `stbtt_GetGlyphBox` | `IndexOutOfRangeException` |
| `numTables` set to `0xFFFF` | **process killed**, exit 139, `AccessViolationException` in `stbtt__find_table` | `IndexOutOfRangeException` |
| `head` table zeroed | survived, rasterized 18×18 | survived, rasterized 18×18 |

The 1 KB case is undefined behaviour, not a stable failure: six runs of the same binary on the same bytes gave
exit 139 (crash) three times, a thrown `Exception` twice and "survived" once — the last meaning it rasterized a
glyph out of heap memory past the end of the buffer. Under NativeAOT every crashing case ends
`Process terminated. Access Violation … this platform does not support throwing an AccessViolationException`, so
there is no `catch` to write: a corrupt font file closes the game. Design §8 calls pack files untrusted input, and
`StbTrueTypeSharp` cannot be made to honour that from outside, because the offsets it follows are inside the
tables, not only in the directory an adapter could validate first.

**`StbTrueTypeNext` 1.0.3** ("Safe fork of StbTrueTypeSharp", `Unlicense OR MIT`, commit `288c0bb` of
`github.com/StbSharp/StbTrueTypeNext`) is the same algorithm with no `unsafe` at all: a `grep -rn` for `unsafe`,
`byte*`, `stackalloc` and `Marshal.` over `tmp/t1-src-stbttnext-1.0.3/StbTrueTypeNext/*.cs` found nothing, its
`.csproj` does not set `AllowUnsafeBlocks`, and every read goes through `FakePtr<T>`, a struct over a managed
`T[]` whose indexer is `_data[index + _offset]` (`tmp/t1-src-stbttnext-1.0.3/StbTrueTypeNext/FakePtr.cs:22-25`).
Out of range is therefore a catchable `IndexOutOfRangeException`, identically on every run and under AOT, as the
table shows. It sits behind the same `IFontSource`, so our adapter is the same either way.

### The NativeAOT trial

`tmp/t1-aot-trial/`, one project per package set, all net10.0 / `win-x64`, `PublishAot`, with
`EnableTrimAnalyzer`, `EnableAotAnalyzer`, `EnableSingleFileAnalyzer`, `TrimmerSingleWarn=false`,
`SuppressTrimAnalysisWarnings=false`, `ILLinkTreatWarningsAsErrors=true` and `TreatWarningsAsErrors=true`
(`tmp/t1-aot-trial/common.props`). Each rasterizes `A` from the trial font at size 32 through `IFontSource`
(route D through `StbTrueTypeSharp` directly), prints the metrics and a SHA-256 of the coverage bitmap and writes
the raw bytes out; the JIT build's bytes are then compared with the AOT build's with `cmp`.

The trial font is Roboto Slab (`RobotoSlab[wght].ttf` from the `google/fonts` repository, `apache/robotoslab/`,
Apache-2.0 — the `LICENSE.txt` beside it is the Apache 2.0 text), downloaded to `tmp/t1-font-robotoslab/`.
Apache is on §11's list.

| Set | Packages | Trim/AOT warnings | AOT bitmap == JIT bitmap | Publish size |
|---|---|---|---|---|
| A | `FontStashSharp` 1.3.10 | **0** | yes, 324/324 bytes | 1,224,192 B |
| B | `FontStashSharp.PlatformAgnostic` 1.6.2 | **0** | yes | 1,222,144 B |
| B2 | B, with `FontSystem` and `StaticSpriteFont` also reachable (its atlas and BMFont paths, which is what makes `Cyotek` and `StbImageSharp` live) | **0** | yes | 1,306,112 B |
| C | `Base` 1.3.1 + `Rasterizers.StbTrueTypeSharp` 1.3.1 | **0** | yes | 1,222,144 B |
| C′ | `Base` 1.3.1 + `Rasterizers.StbTrueTypeNext` 1.3.1 | **0** | yes | 1,240,064 B |
| D | `StbTrueTypeSharp` 1.26.13 alone | **0** | yes | 1,216,000 B |

Zero warnings everywhere, named or otherwise. All six print the same bitmap hash
`20D9181D7E497834AA4C298F9B7D957ED78E87EA1B04812833B676FCA5F1DA55` and the same metrics, so neither the adapter
layers nor the safe rasterizer change a pixel. The library helps here: `FontStashSharp.Base`, both rasterizer
adapters, `StbTrueTypeSharp` and `StbTrueTypeNext` all set `IsAotCompatible` for `net8.0`, and both `Stb*`
projects also set `VerifyReferenceAotCompatibility`. Route A is the exception: `FontStashSharp` 1.3.10 targets
`netstandard2.0` only and sets neither (`tmp/t1-src-fss-1.3.10/src/FontStashSharp/FontStashSharp.csproj`), as do
`Base`/`Rasterizers` 1.1.9 — it comes out clean, but nothing upstream is checking that it stays clean.

**The trial's warnings-as-errors really fires.** `tmp/t1-aot-trial/setZ-canary` is the same `common.props` with a
`Type.GetType(args[0])` and a reflection-based `JsonSerializer.Serialize`; publishing it fails with
`error IL2057`, `error IL2026` and `error IL3050`. The six zeroes above are measurements, not a switched-off
analyser.

### Kerning: what this rasterizer actually reads

`stbtt_GetGlyphKernAdvance` takes `GPOS` when the font has one and falls back to the legacy `kern` table otherwise
(`tmp/t1-src-stbtt-1.26.13/src/StbTrueType.Generated.FontInfo.cs:1401-1409`). Its `GPOS` reader
(`stbtt__GetGlyphGPOSInfoAdvance`, same file) accepts only version 1.0, only lookup type 2 (pair adjustment),
formats 1 and 2, and only `valueFormat1 == 4 && valueFormat2 == 0`; anything else returns 0, and it never looks
at extension lookups (type 9), scripts, languages or features.

Measured on the trial font: `AV`, `AT`, `To`, `LT` and `Av` all return 0, at size 32 and at size 320, through
both rasterizers. Parsing Roboto Slab's `GPOS` directly says why: its one pair-adjustment lookup has
`valueFormat1 = 68` (`XAdvance | XAdvDevice`), not 4, so stb's reader skips the whole font, and Roboto Slab has no
legacy `kern` table at all. **Follow-up for T3 and T7:** the test font this goal commits must have kerning this
rasterizer reads — a legacy `kern` table, or a `GPOS` pair lookup with `valueFormat1 == 4` — and the kerning test
must assert a non-zero advance, so a font that silently kerns nothing cannot pass. Roboto Slab is not that font.
Note too that the adapter returns `int`: `(int)(raw * scale)` truncates, so kerning below a whole pixel is lost at
normal sizes whatever the font (`StbTrueTypeSharpSource.cs:170-176`).

### What was parked and what was not

`Q1` is in questions.md with the four routes. Nothing was added to `quality/Packages.props`; T7 keeps
`blocked_by` `Q1`. Health is `slowed`: T2 to T6 and T8 are unblocked, and T2 is next.

Two more follow-ups noticed, neither earning a task:

- The first `scripts/check.ps1` of the session was red on six pre-existing fast tests that each took 1.0–1.2 s
  against the 1 s limit (two in the logging sink, four in the job/chunk runner). The immediate re-run was green
  (21.0 s), and so was every run after. Nothing in this session touched them, so it reads as a cold-start effect
  on a busy PC rather than a regression; it is noted rather than chased, because a check that only holds on an
  idle PC is the wrong check. If it recurs on CI it earns a task of its own.
- `FontStashSharp.Base` 1.3.1 also ships `Rasterizers.FreeType`, `Rasterizers.SharpAstro` and a HarfBuzz text
  shaper. The HarfBuzz one is the shaping the design defers; worth knowing it is behind the same `Base` package
  when complex scripts come up.

## 2026-12-11 — T2: `Economicon.UI`, the font interface, the generated rasterizer

### Decision: how a font face at a pixel size is described, and how one glyph reaches a caller-owned buffer (T2, 2026-12-11)

Written before the interface was built, as T2's first acceptance criterion asks.

**Options**

1. **The size belongs to the face** (FreeType's model). `FT_Set_Pixel_Sizes(FT_Face, FT_UInt pixel_width,
   FT_UInt pixel_height)` changes the face's one *active* size, and every later call takes no size:
   "An `FT_Face` has one _active_ `FT_Size` object that is used by functions like `FT_Load_Glyph`", and
   `FT_Load_Glyph(FT_Face face, FT_UInt glyph_index, FT_Int32 load_flags)` has no size parameter. The glyph's
   metrics and bitmap then live in a slot the face owns — "A face object also owns a single `FT_GlyphSlot`
   object", reached as `face->glyph`, and "each time you call `FT_Load_Glyph` or `FT_Load_Char`, the slot's
   content is erased by the new glyph data". There is no call that renders into a buffer the caller gives:
   "Note that the address and content of the bitmap buffer can change between calls of `FT_Load_Glyph`", so a
   caller that wants its own 8-bit buffer copies out of `slot->bitmap` after every render. FreeType does say
   the bitmap it produces is coverage: "When FreeType outputs a bitmap of a glyph, it really outputs an alpha
   coverage map."

2. **The size is a per-call scale, and the caller owns the destination** (stb_truetype's model). `stbtt_fontinfo`
   has no size field ("you should treat it as opaque"); the size arrives per call as a scale from
   `float stbtt_ScaleForPixelHeight(const stbtt_fontinfo *info, float pixels)`. Rasterizing writes into the
   caller's memory with an explicit stride:
   `void stbtt_MakeCodepointBitmap(const stbtt_fontinfo *info, unsigned char *output, int out_w, int out_h,
   int out_stride, float scale_x, float scale_y, int codepoint)` — "the same as stbtt_GetCodepointBitmap, but
   you pass in storage for the bitmap" "in the form of 'output', with row spacing of 'out_stride' bytes", and
   "the bitmap is clipped to out_w/out_h bytes". Vertical metrics come as three separate numbers,
   `void stbtt_GetFontVMetrics(const stbtt_fontinfo *info, int *ascent, int *descent, int *lineGap)`, but
   "these are expressed in unscaled coordinates, so you must multiply by the scale factor for a given size",
   and the caller is told to "advance the vertical position by `*ascent - *descent + *lineGap`". A code point
   the font lacks has no special glyph: `stbtt_FindGlyphIndex` "Returns 0 if the character codepoint is not
   defined in the font."

3. **The size is a per-call `float`, the destination is a `byte[]` with an offset and a stride**
   (`FontStashSharp.Base`'s `IFontSource`, the interface the adapter of T7 will sit on). One source per font
   file; `GetMetricsForSize(float fontSize, out int ascent, out int descent, out int lineHeight)`,
   `int? GetGlyphId(int codepoint)` (null for a code point the font lacks),
   `GetGlyphMetrics(int glyphId, float fontSize, out int advance, out int x0, out int y0, out int x1, out int y1)`,
   `RasterizeGlyphBitmap(int glyphId, float fontSize, byte[] buffer, int startIndex, int outStride)` and
   `int GetGlyphKernAdvance(int previousGlyphId, int glyphId, float fontSize)`
   (`tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Base/IFontLoader.cs:8-88`). Its `stb` implementation keeps
   the unscaled vertical metrics from `stbtt_GetFontVMetrics` and scales them per call, rounding ascent up and
   descent down, and reports no line gap of its own: it returns `lineHeight = ascent - descent + lineGap`
   scaled (`tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Rasterizers.StbTrueTypeSharp/StbTrueTypeSharpSource.cs:38-85`).

**Sources** (all opened in this session)

- https://freetype.org/freetype2/docs/reference/ft2-sizing_and_scaling.html — `FT_Set_Pixel_Sizes`,
  `FT_Set_Char_Size`, the one active `FT_Size` per face.
- https://freetype.org/freetype2/docs/reference/ft2-face_creation.html — the face's own glyph slot, the
  default size, and the thread-safety sentences quoted below.
- https://freetype.org/freetype2/docs/reference/ft2-glyph_retrieval.html — `FT_Load_Glyph`, `FT_Render_Glyph`,
  the slot's bitmap and metrics, the moving bitmap buffer, the coverage wording.
- https://freetype.org/freetype2/docs/reference/ft2-library_setup.html — `FT_Library` per thread.
- https://raw.githubusercontent.com/nothings/stb/master/stb_truetype.h — `stbtt_ScaleForPixelHeight`,
  `stbtt_GetFontVMetrics`, `stbtt_GetCodepointHMetrics`, `stbtt_MakeCodepointBitmap`,
  `stbtt_FindGlyphIndex` and their doc comments.
- `tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Base/IFontLoader.cs` and
  `.../FontStashSharp.Rasterizers.StbTrueTypeSharp/StbTrueTypeSharpSource.cs`, the sources downloaded in T1
  and re-read here.

**Chosen.** `IFontFace`: one face per font file, the pixel size an `int` parameter on every call, and
rasterizing into a caller-owned `Span<byte>` with an explicit stride — option 2's shape, with three
departures from all three options.

- **The size stays out of the face.** Option 1 would need one face object per (font, size) pair, because our
  atlas keys glyphs by font, size and glyph and holds several sizes of one font at once; a face per size is an
  object to allocate, own and dispose per size, and FreeType's own answer to that (`FT_New_Size` /
  `FT_Activate_Size`) is mutable state on a shared face, which the frame thread and the rasterizing thread
  cannot both hold. A size on every call keeps the face immutable after loading, which is what lets the
  threading contract below be as weak as it is.
- **The caller owns the destination, with a stride.** This is the one thing option 1 cannot do at all: its
  bitmap lives in a slot the library owns and may move, so every glyph costs a copy. With option 2's shape the
  atlas hands `Rasterize` a span into the page it is filling and the glyph lands in the atlas with no copy and
  no allocation, which is what outcome 7 ("Looking up cached glyphs and the per-frame update allocate exactly
  0 bytes") needs. `Span<byte>` rather than option 3's `byte[] buffer, int startIndex`: a span carries its own
  length, so "a buffer too small" is a check the implementation can actually make, and it does not tie the
  destination to an array (an atlas page could later be a pinned or native buffer).
- **Whole pixels at the size asked for, and a line gap of its own.** Options 2 and 3 both leak the font's own
  units: stb returns unscaled metrics and expects the caller to multiply, and `IFontSource` reports a line
  height with the gap already folded in. Our *Done when* asks for "ascent, descent and line gap", so
  `FontMetrics` carries the three separately, in whole pixels at the requested size, with ascent and descent
  both positive distances from the baseline (stb's descent is negative — "it is typically negative" — and
  folding the sign in here is one subtraction nobody has to remember). Line height is then
  `Ascent + Descent + LineGap`, which T3 computes; the adapter of T7 recovers the gap as
  `lineHeight - (ascent - descent)` from `GetMetricsForSize`'s three numbers. Whole pixels, not floats: every
  glyph position the layout produces is snapped to a pixel anyway, and integers give the same bytes on every
  machine without a word about rounding modes.
- **A missing code point maps to the face's own missing glyph**, not to null (option 3) or to a bare 0
  (option 2). `MissingGlyph` is a member of the face, because glyph 0 being `.notdef` is a TrueType fact and
  not a fact about every rasterizer, and `GlyphFor` returning it means layout has one path and not two:
  outcome 3 wants a lone surrogate and an absent code point "both laid out as the missing glyph and counted".

**The threading contract it promises.** A face may be called from any thread, and that thread need not be the
one the frame runs on — which is the whole point, since §4.2 keeps rasterizing off the frame thread. One face
may not be called from two threads at the same time: the caller serializes calls on a face. Nothing else is
promised, and in particular a face is not required to be free of internal scratch state, which is what lets
T7's adapter keep one reusable `byte[]` for the library's `byte[]`-shaped rasterize call. This is exactly the
contract FreeType documents for the same job — "An `FT_Face` object can only be safely used from one thread at
a time" (ft2-face_creation.html) — and it is enough for the atlas, which rasterizes on one background worker.
Two faces, or two sizes of two faces, may be rasterized on two threads at once. `FontFaceThreadTests` holds it:
every member answers the same on a thread that is not the test's own as on the test's.

**The test rasterizer.** `BoxFontFace`, in `tests/Economicon.UI.Tests`, shared with other test projects by
`<Compile Include="../Economicon.UI.Tests/BoxFontFace.cs" Link="BoxFontFace.cs" />` — the way
`Economicon.Cli.Tests` already borrows `WhileTheCultureIs.cs` from `Economicon.Core.Tests`. It is test code and
not `Economicon.Testing`, because the architecture test forbids that headless assembly from reaching
`Economicon.UI` at all. Everything it reports is integer arithmetic on the glyph and the pixel size, so a test
can write the expected numbers as literals:

- it covers code points 32 to 126 and 0x1F600 to 0x1F60F (the second range so a surrogate pair has somewhere
  to land in T3), and maps them to glyphs 1 to 95 and 96 to 111; every other code point gives glyph 0, the
  missing glyph;
- at pixel size `p`: `Ascent = 3p/4`, `Descent = p/4`, `LineGap = p/8`;
- the space glyph (1) has advance `p/2` and an empty box; every other glyph `g` has a box
  `Width = p(2 + g % 3)/6`, `Height = p(3 + g % 2)/6`, `Left = 1`, `Top = -Height` (the box sits on the
  baseline) and `Advance = Width + 2`;
- coverage is a patterned box: 255 on the box's edge, `(byte)(2g + 1)` inside, so two glyphs never rasterize
  the same bytes and no covered pixel is ever 0;
- kerning is `-(p/8)` for `A` before `V` or `T`, `+(p/16)` for `o` before `o`, and 0 for every other pair —
  one negative and one positive pair, so T3 can test both directions.

### What T2 built

`src/Economicon.UI` and `tests/Economicon.UI.Tests`, both in `Economicon.slnx` and in the macOS gate's filter
(it needs no GPU device). The project sets no `EconomiconSimTier`, takes `IsAotCompatible` from
`quality/Economicon.props` like every other project, declares its public API in `PublicAPI.Shipped.txt` and
`PublicAPI.Unshipped.txt`, and references no other project at all — not Core, not a presentation project.

`IFontFace`, `FontMetrics(Ascent, Descent, LineGap)` and
`GlyphMetrics(Advance, Left, Top, Width, Height)` are the whole public surface, as the decision record above
describes them. `BoxFontFace` in the test project implements it with no font file.

`econ info --json` now names four assemblies, each with a `presentation` flag:

```
{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L","presentation":false},{"name":"Economicon.Sim","tier":"L","presentation":false},{"name":"Economicon.UI","tier":null,"presentation":true},{"name":"econ","tier":null,"presentation":false}],"jobThreads":15}
```

`m4-platform-input` had not reached `main` (its goal folder holds only `goal.md`), so `OfPresentationHolding`
and the `Presentation` flag are added here in the shape the plan's note describes, for that child to extend.
The anchor is `typeof(IFontFace)`: an interface, so reaching its assembly runs none of its code and a verb
that does not draw loads no rasterizer.

**Looked at, not only tested.** `dotnet run --project src/Economicon.Cli -- info --json` prints the line above,
and `econ info` with no `--json` still prints the three lines for a person. The same binary published
NativeAOT for `win-x64` (`dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true`) exited 0
with no trim or AOT warning — they are errors in this repo — and the native `econ info --json` printed the same
bytes as the JIT build's, `Economicon.UI` among them. That is what CI's NativeAOT job compares, so the new line
was checked here before it got there. The scratch publish folder was removed afterwards.

### Decision: Economicon.Cli reaches a presentation project, and what replaced the case that forbade it (T2, 2026-12-11)

`econ info` names each engine assembly through a type it defines rather than by name, so that trimming and
NativeAOT keep it (`src/Economicon.Cli/EngineAssembly.cs`). Naming `Economicon.UI` therefore means
`Economicon.Cli` references it, and `Economicon.Cli` could no longer be one of the headless projects the
architecture test holds to "reaches no presentation project". The plan's note for T2 foresaw this. Rather than
delete the guarantee, the test now says something stronger and still true: of the presentation projects,
`Economicon.Cli` and `Economicon.Benchmarks` (a host that runs through the CLI) reach **only**
`Economicon.UI` — no project that opens a window or a GPU device, because no verb of `econ` draws. The
headless list gained five projects that were never in it and belong there:
`Economicon.Content`, `Economicon.Persistence`, `Economicon.Net`, `Economicon.Session` and `testmods/TestMod`
(outcome 2 asks for "each later headless project as it appears" and for no tier L or A assembly). Nine headless
cases now, against five before. T9 puts `Economicon.Render` behind `Economicon.UI` and will have to change the
host case again; the comment on it says so, which is the point — that is a reference a task should take
deliberately and not inherit.

### The notes the gate lists for review, with their reasons

- `.github/macos-gate.slnf` — the two new projects are added to it, because `GateSolutionTests` holds the
  filter to every project of the solution but the three that need a GPU device, and `Economicon.UI.Tests`
  needs none.
- `.github/workflows/ci.yml` (three removed lines) — the NativeAOT job greps the assembly lines of
  `econ info --json` with `grep -F`, and the two it grepped for ended in `}` right after the tier, which the
  new `presentation` field moves. Both greps were extended with the new field and a third added for
  `Economicon.UI`; the comment above them gained a clause and so counts as a removed line. Without this CI's
  NativeAOT job would have gone red on the next push.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:17` and `:55` — not skips or retries: line
  17 is `PresentationAssemblies` gaining `Economicon.UI`, and line 55 is the test of what
  `Economicon.Render.Tests` reaches, whose expectation was written as `[.. PresentationAssemblies, ...]` and
  is now the three names spelled out, because adding a presentation assembly must not change what that test
  claims about one test project's references.
- `PresentationAssembly_NamesNoSdlTypeInItsDeclaredPublicApi` renamed to
  `PresentationAssembly_NamesNoAdoptedLibraryTypeInItsDeclaredPublicApi` — the task adds a second kind of
  adopted library to guard against, so the pattern it matches now covers `SDL`, `FontStashSharp`,
  `StbTrueTypeSharp` and `StbTrueTypeNext` and the name had to follow. Nothing was weakened: the same
  assemblies are checked against a wider pattern.
- `src/Economicon.UI/PublicAPI.*.txt` — a new project's declared public API, which the build requires before
  any public type compiles.

`tests/Economicon.Quality.Tests/EconProcessTests.cs` and `tests/Economicon.Cli.Tests/InfoCommandTests.cs` both
compare the whole `econ info --json` line byte for byte, so both carry the new field. That is the task
changing behaviour those tests pin, not a loosened expectation: both still compare the entire line.

### Follow-up noticed: the fast gate's 1 s limit under load

T1 saw six fast tests cross the 1 s limit once and pass on every later run. It happened again here, four runs
in a row, with a **different** set of tests each time (a GPU allocation test, a hash-trail section, two
command-queue allocation tests, a job allocation measurement at 6.2 s, a scenario build, a chunk-zone report)
and none of them in a project this task touches. Every one of them measures time or allocation.

What the runs were competing with matters, and part of it was this session: a `dotnet publish` with NativeAOT,
then `dotnet test` on single projects, and for two of the four runs a second `check.ps1` retrying in the
background at the same time — all on a PC also running a QEMU virtual machine, two Steam helpers, a game and
Chrome. Run alone, with nothing else of this session's going, the same check was **GREEN in 28.1 s**, as it had
been at 61.3 s and 32.5 s earlier in the session. So the limit holds on this PC even with the owner playing;
what breaks it is a second build or test run of our own beside it.

Two things come out of that, both follow-ups rather than tasks (nothing in `m4-text` causes them and no
*Done when* item needs them changed):

- Never run `check.ps1` while another build or test run of this session is going. That is a working rule for
  agents, not a code change.
- There are now at least ten fast tests whose pass depends on how loaded the machine is. A test that measures
  wall-clock time inside a 1 s gate limit is measuring the machine as much as the code. Worth a goal of its
  own to decide whether those belong in the fast tier at all; not this goal's to make.

## 2026-12-11 — T3: text layout, with wrapping, line breaks, kerning and missing glyphs

### Decision: whole-pixel glyph positions, or a fractional pen snapped at the quad (T3, 2026-12-11)

**Options**

1. **A fractional pen, snapped per glyph when it is turned into a quad.** This is `stb_truetype`'s model. The
   pen is a `float`, every advance adds `b->xadvance` to it unrounded, and the destination rectangle is
   rounded only when the quad is produced, and only on request:
   `stbtt_GetPackedQuad(..., int align_to_integer)` does
   `float x = (int)CRuntime.floor(*xpos + b->xoff + 0.5f);` and `q->x1 = x + b->xoff2 - b->xoff;` when
   `align_to_integer` is set, and otherwise `q->x0 = *xpos + b->xoff;` with no rounding at all; either way
   `*xpos += b->xadvance;` keeps the fractional pen
   (`tmp/t1-src-stbtt-1.26.13/src/StbTrueType.Generated.Common.cs:901-928`, read in this session). Line
   spacing is fractional too: the header tells the caller to "advance the vertical position by
   `*ascent - *descent + *lineGap`" from `stbtt_GetFontVMetrics`, whose values "are expressed in unscaled
   coordinates, so you must multiply by the scale factor for a given size".
2. **A fractional pen, snapped once at the run's origin.** Dear ImGui's model. `ImFont::RenderText` starts
   with `float x = pos.x; float y = pos.y;` and, unless `ImDrawFlags_TextNoPixelSnap` is set, does
   `x = IM_TRUNC(x); y = IM_TRUNC(y);` under the comment `// Align to be pixel perfect`. Inside the loop the
   pen takes `glyph->AdvanceX * scale` as a float and is never rounded again, and the quad corners are
   fractional: `float x1 = x + glyph->X0 * scale;`. The snapping that does happen per glyph happens at bake
   time instead: `ImGui_ImplStbTrueType_FontBakedLoadGlyph` does
   `float font_off_x = ImFloor(src->GlyphOffset.x * offsets_scale + 0.5f); // Snap scaled offset.`, and with
   `src->PixelSnapH` set `ImFontAtlasBakedAddFontGlyph` does `advance_x = IM_ROUND(advance_x);`
   (imgui_draw.cpp, v1.93.2 WIP, read in this session).
3. **Whole pixels throughout, because every number the font interface reports is one.** `IFontFace`
   (T2's decision record) reports `FontMetrics` and `GlyphMetrics` in whole pixels at the requested size and
   `Kerning` as a whole-pixel `int`, so a pen that starts at 0 and adds only advances and kernings is an
   integer at every glyph. FontStashSharp's own layout is the same shape: `FontGlyph.XAdvance`,
   `RenderRectangle` and `GetKerning` are all `int`, and `SpriteFontBase.GetGlyphs` accumulates them into a
   `Vector2 pos` only to cast it straight back with `rect.Offset((int)pos.X, (int)pos.Y)`
   (`tmp/t1-src-fss-1.3.10/src/FontStashSharp/SpriteFontBase.cs:148-212`, read in this session).

**Sources** (all opened in this session)

- `tmp/t1-src-stbtt-1.26.13/src/StbTrueType.Generated.Common.cs:842-928` — `stbtt_GetBakedQuad` and
  `stbtt_GetPackedQuad`, the `floor(x + 0.5f)` snap and the fractional pen.
- https://raw.githubusercontent.com/nothings/stb/master/stb_truetype.h — the vertical-metrics and scaling
  doc comments quoted above (also cited in T2's record).
- https://raw.githubusercontent.com/ocornut/imgui/master/imgui_draw.cpp — `ImFont::RenderText`'s
  `IM_TRUNC`/`ImDrawFlags_TextNoPixelSnap`, `ImFont::RenderChar`, and the bake-time `ImFloor(... + 0.5f)`
  and `IM_ROUND(advance_x)` snaps.
- `tmp/t1-src-fss-1.3.10/src/FontStashSharp/SpriteFontBase.cs:148-212` — the integer pen and integer
  advances FontStashSharp's own layout uses.

**Chosen.** Option 3: positions are whole pixels, and there is no rounding step at all. The interface already
gives whole pixels, so snapping is not a thing layout *does* — it is a thing layout cannot avoid. That matters
for three reasons this project cares about more than the other two do.

- **It is what the goal asks for and it is free.** *Done when* says "Glyph positions are snapped to whole
  pixels unless the decision record chooses otherwise". A coverage-bitmap glyph drawn at a fractional offset is
  resampled, and text at UI sizes blurs; options 1 and 2 both pay for subpixel positioning with filtering we
  have no use for, since the design puts distance-field text out of scope.
- **Nothing to get wrong twice.** A word that does not fit moves to the next line by subtracting where the
  word began from each of its glyph positions (`TextPen.MoveWordToTheNextLine`). With integers that is exact:
  the moved word's positions are bit-for-bit what laying it out at the left edge would have given. With a
  fractional pen the shifted positions would differ from a fresh layout by a rounding step, so a word's
  pixels would depend on where on the previous line it had started out — the kind of difference that shows up
  as a one-pixel jitter when a label's wrap point changes.
- **It costs no `float` at all.** Presentation is tier P and floats are allowed, but a layout with no float in
  it gives the same bytes on every machine for free, which is what the `--json` layout output and the pixel
  tests of T9 rest on. Options 1 and 2 would both need a statement about rounding mode somewhere.

What this gives up is real and small: text cannot be positioned or animated at subpixel precision, and
`Kerning` loses the fraction of a pixel a real font's kern pair carries (FontStashSharp's own
`GetGlyphKernAdvance` already rounds it, so nothing is lost against the rasterizer we are adopting). If a
later goal wants smooth sub-pixel scrolling of text, the fix is a fractional *offset applied to the whole
laid-out run* at draw time, which needs no change here.

### Decision: how wrapping behaves where *Done when* does not say (T3, 2026-12-11)

*Done when* fixes wrapping at a width at spaces, a too-long word broken between glyphs, `\n` and `\r\n`, the
line height, and kerning. Four things it leaves open: which characters are break opportunities, what happens
to the spaces at a break, exactly where a too-long word breaks, and whether a lone `\r` is a line break.

**Options**

1. **The Unicode Line Breaking Algorithm (UAX #14).** The standard answer. It is "a tailorable set of rules
   that uses these line breaking properties in context to determine line break opportunities" (section 1),
   with a line-break property per code point and a rule table; its own conformance section says "There is no
   single method for determining line breaks; the rules may differ based on user preference and document
   layout" (section 4), and tailoring "must be disclosed" (section 4.1, UAX14-C1). Implementing it means
   carrying the `LineBreak.txt` property table for every assigned code point and a rule engine over it.
2. **A space-only break opportunity, with the standard's rules for the parts we do implement.** What game UI
   layers do. Dear ImGui's own comment is "Simple word-wrapping for English, not full-featured. Please submit
   failing cases!", and its classifier is a hardcoded ASCII set: blanks `" \t"`, punctuation `".,;!?\""`, plus
   one CJK range (`imgui_draw.cpp`, `ImFontCalcWordWrapPositionEx` and `ImTextInitClassifiers`).
   FontStashSharp's rich-text layout breaks on `char.IsWhiteSpace(c) || c == '.'`
   (`tmp/t1-src-fss-1.3.10/src/FontStashSharp/RichText/LayoutBuilder.cs:449`).

**Sources** (all opened in this session)

- https://www.unicode.org/reports/tr14/ — UAX #14, Unicode 18.0.0, revision 57. Quoted verbatim below:
  section 1 ("a tailorable set of rules…"), section 2 rule LD8, section 3 (emergency mode), section 4
  (conformance), section 5.1 (the SP, BK, CR, LF, NL and BA/Tabs entries), section 6 (the notation and rules
  LB4, LB5, LB6, LB7, LB18). Rule LB31 was not read verbatim and is not relied on here.
- https://raw.githubusercontent.com/ocornut/imgui/master/imgui_draw.cpp —
  `ImFontCalcWordWrapPositionEx`, `ImTextCalcWordWrapNextLineStart`, `ImTextInitClassifiers`.
- `tmp/t1-src-fss-1.3.10/src/FontStashSharp/RichText/LayoutBuilder.cs:352-456` — `GetNextChunk`'s
  `lastBreakMeasure`/`lastBreakIndex` wrapping.

**Chosen.** Option 2, with each of the four open points settled from the standard's own wording, and the
boundary stated in the interface's own documentation (the workflow doc's rule: a mechanism whose inputs cannot
all be listed gets a boundary, not completeness).

- **The break opportunity is `U+0020 SPACE` and nothing else.** The standard's own note for SP is "By
  default, SPACE, but none of the other breaking spaces, is used in determining an indirect break", and
  rule LB18 is "Break after spaces" (`SP ÷`). Everything else — a tab, a no-break space, the fixed-width
  spaces, a hyphen, a CJK ideograph — is laid out as whatever glyph the face gives it and is never a break
  point. A tab is the one the standard would put nearest a space ("Except for the effect of the location of
  the tab stops, the tab character acts similarly to a space for the purpose of line breaking", section 5.1
  under BA), but tab stops are a layout feature nothing in M4 asks for, and goal.md's own default for
  control characters settles it the other way (see A2). UAX #14 proper is what a shaping engine brings with
  it, and the design leaves complex scripts to a later goal; carrying a property table for every code point
  now would be a mechanism whose inputs cannot be listed.
- **The spaces at a break stay on the line they ended, and add nothing to its width.** Verbatim from section
  5.1: "However, spaces at the end of a line are ordinarily not measured for fit", and "any number of space
  characters are kept together invisibly on the previous line" with the first non-space starting the next
  line. Section 2's LD8 says the same for the break's position: "If they are separated by one or more space
  characters, a break opportunity exists instead after the last space." So `LaidOutText.Width` is the pen
  after a line's last non-space glyph — which is also what makes the acceptance test
  `Of_SpacesAtAWrapPoint_DoNotCountTowardTheLinesWidth` exact — and a space is never a reason to wrap: only a
  non-space glyph that would pass the width is.
- **A word wider than the width breaks before the first glyph that would pass it, and every line gets at
  least one glyph.** The standard puts this outside itself twice: "text layout systems may support an
  emergency mode that handles the case of an unusual line that contains no otherwise permitted line break
  opportunities… The details of such an emergency mode are outside the scope of this annex" (section 3), and
  "Emergency line breaking behavior usually also allows line breaks anywhere on the line if a legal line
  break cannot be found" (section 6.1). Dear ImGui does exactly this and says why — "Force displaying 1
  character to minimize the height discontinuity" — and without that floor a glyph wider than the whole width
  would loop forever. So a single glyph wider than the width is placed anyway, which is the one case where
  `LaidOutText.Width` can pass the wrapping width; it is said so in the public documentation.
- **A lone `\r` is a line break.** Rule LB5 is "Treat CR followed by LF, as well as CR, LF, and NL as hard
  line breaks": `CR × LF`, `CR !`, `LF !`. Section 5.1 adds "A CR indicates a mandatory break after, unless
  followed by a LF". `\n` and `\r\n` are what goal.md names; a lone `\r` is the same character in the same
  rule, and laying it out as a visible missing-glyph box would put a stray box in the middle of text read
  from a file with old Mac line endings. `NEL` (U+0085), `VT`, `FF`, `LS` and `PS` are **not** breaks here:
  the standard itself says "implementations are not required to support the VT character" and the same for
  NEL, and they do not appear in text this engine reads.

Also settled, as the shape the tests pin: the first line's baseline is the face's ascent and each later one is
a line height further down (FontStashSharp starts at `new Vector2(0, ascent)` and adds the line height,
`SpriteFontBase.cs:160-180`); kerning is dropped wherever a glyph starts a line, because there is no glyph
before it; the empty string is 0 lines, 0 wide and 0 tall, so an empty label takes no room, while `"a\n"` is
two lines because the break is *after* the character (LB4, `BK !`).

### What T3 built

`src/Economicon.UI` gains `TextLayout.Of`, `LaidOutText`, `LaidOutGlyph`, `LaidOutTextJson` and the internal
`TextPen` the layout walks. Layout reads `IFontFace` alone and knows nothing of an atlas, so the generated
face's computed numbers make every expected position in the tests a literal.

One call lays out a `ReadOnlySpan<char>` in a face at a pixel size into a `Span<LaidOutGlyph>` the caller
owns, with an optional line-height override, and returns the pixel size, the width, the height, the lines, the
glyphs written and the missing-glyph count. Only a glyph with coverage takes a buffer entry (A3), so the
buffer is what a renderer walks; a buffer as long as the text in characters is always enough. Positions are
whole pixels throughout, with no rounding step, for the reasons in the snapping record above.

`TextPen` writes a word's glyphs straight into the caller's buffer and slides them left and down if the word
turns out not to fit, so no glyph is measured twice: one pass, one `MetricsOf` and one `Kerning` call per code
point. That shift is exact only because every number is an integer, which is the second reason the snapping
record gives.

**Tests** (`tests/Economicon.UI.Tests`, 75 tests in the project now, all fast): `TextLayoutTests` holds the
exact-position cases outcome 3 lists - `Of_TextThatFitsOneLine_...`,
`Of_AWordThatPassesTheWidth_MovesTheWholeWordToTheNextLineAtTheLeftEdge`,
`Of_AWordWiderThanTheWidth_BreaksItBetweenGlyphs`,
`Of_ALineBreakAndACarriageReturnLineBreak_BothStartTheNextLineAtTheLeftEdge`,
`Of_ALoneCarriageReturn_IsALineBreakOfItsOwn`, `Of_ConsecutiveSpacesInsideALine_EachAdvanceThePen`,
`Of_SpacesAtAWrapPoint_DoNotCountTowardTheLinesWidth`, `Of_TheEmptyString_IsNoLinesAndNoSize`,
`Of_TwoLines_SpacesTheirBaselinesByTheFacesOwnLineHeight`,
`Of_ALineHeightTheCallerPasses_SpacesTheBaselinesByItInsteadOfTheFaces`,
`Of_APairTheFaceKernsCloser_...` and `Of_APairTheFaceKernsApart_...` (one negative pair and one positive),
`Of_AKerningPairSplitByAWrap_LosesTheKerningBecauseTheSecondGlyphStartsALine`,
`Of_ASurrogatePair_IsOneCodePointAndOneGlyph`, and
`Of_ACodePointTheFaceCannotDraw_LaysOutTheMissingGlyphAndCountsIt` over a lone high surrogate, a code point
the face lacks and a tab. The three refusals have a test each
(`Of_AWidthOfZeroOrBelow_...`, `Of_APixelSizeOutsideTheLimit_...`, `Of_AGlyphBufferTooSmallForTheText_...`),
each checking the parameter name and that the message carries the value and the bound.
`TextLayoutAllocationTests.Of_RunAgainAfterWarmUp_AllocatesNothing` measures a wrapping paragraph over 64
runs after warm-up at exactly 0 bytes. `LaidOutTextJsonTests` parses the JSON back and compares every
position with the numbers layout gave.

A lone surrogate cannot be carried in an `[TestCase]` string: a custom attribute blob is UTF-8, which has no
encoding for half a surrogate pair, and the value that comes back out is replacement characters. The case
passes the code unit as a number and builds the string in the test.

**Looked at, not only tested.** A throwaway program under `tmp/t3-scratch/look` compiles `Economicon.UI`'s
sources beside the generated face, lays out a two-sentence paragraph at size 24 with a wrap width of 200, and
prints both the layout JSON and a picture: every glyph rasterized through `IFontFace.Rasterize` into a
character grid at the position layout gave it, with a `|` drawn at x = 200. The picture shows ten
left-aligned lines of boxes, none of them crossing the margin, the gap between lines, the wider gap where the
text has two spaces, the explicit line break honoured, and the thirty-character unbroken word split between
glyphs at the margin and continued on the next line. Its JSON header was
`{"pixelSize":24,"width":198,"height":270,"lines":10,"glyphs":100,"missingGlyphs":0,...}` - 198 inside the
200 it was given, and no missing glyph in a paragraph of plain ASCII.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 41.6s` (build 27.3s, fast tests 12.6s,
guard scan 1.7s). No slow test was added or changed, so the full check was left to CI.

### The notes the gate lists for review, with their reasons

- `src/Economicon.UI/PublicAPI.Unshipped.txt` - the declared public API gains `TextLayout`, `LaidOutText`,
  `LaidOutGlyph` and `LaidOutTextJson`, which the build requires before a public type compiles. No note is
  listed for `tests/Economicon.UI.Tests/Economicon.UI.Tests.csproj`, but it changed for a reason worth the
  same line: it sets `ConcurrentGarbageCollection` to false and references `Economicon.Testing`, because an
  allocation test cannot get an exact byte count in a host that collects in the background
  (work/m1-measurement/progress.md, T2), exactly as `Economicon.Render.Tests` does.

### Follow-ups noticed, not done here

- Tab stops. A tab is the missing glyph (A2). If a later goal wants columns of text, tab stops are the
  feature, and UAX #14's own tab wording is the note to start from.
- A hyphen is not a break opportunity. UAX #14 section 5.1 (HH) describes hyphens as measured on the
  preceding line, which is the behaviour to implement if a goal asks for hyphen breaks.
- Subpixel positioning of a whole laid-out run, if smooth text scrolling is ever wanted (see the snapping
  record).

## 2026-12-11, T4: the atlas - pages, our own packing, the glyph cache, its statistics and its pages as PNG

`GlyphAtlas` in `Economicon.UI` caches rasterized glyphs on square pages of 8-bit coverage. The page size,
the page count and the padding are the caller's, and the atlas holds no static of its own.

- `TryFind(font, pixelSize, glyph, out AtlasGlyph)` is the frame thread's call: it finds a cached glyph and
  never rasterizes, never allocates.
- `TryRasterize(font, pixelSize, glyph, face, out AtlasGlyph)` is the background call: it rasterizes a glyph
  the atlas does not hold yet, straight into the page's bytes through `IFontFace.Rasterize`, and answers
  false when no page has room.
- `Statistics` and `AtlasStatisticsJson.Write` give the seven numbers goal.md's *Visibility* names.
- `WritePage(page, stream)` writes one page as a grey PNG through `Economicon.Core.PngEncoder`.
- `AtlasPage` holds one page's coverage and its skyline. Its bytes are allocated when the first glyph lands
  on it, so pages a run never opens cost nothing.

### Decision: what a page holds, 8-bit coverage or RGBA (T4, 2026-12-11)

**Options:** *8-bit coverage*, one byte a pixel, is exactly what the font interface produces
(`IFontFace.Rasterize` writes 8-bit coverage, `src/Economicon.UI/IFontFace.cs`) and what both rasterizers the
day-one question weighs produce: FontStashSharp's `FontGlyph` path and `stb_truetype`'s bitmaps are single
channel. A 2048-pixel page costs 4 MiB. *RGBA* would cost four times that per page and four times the upload
bandwidth every time a page changes, and the only thing it buys is colour in the glyph itself - colour emoji
and multi-layer `COLR` faces - which no part of this goal or its epic asks for, and which the font interface
could not carry anyway without changing its `Span<byte>` coverage contract.

**Sources:** `src/Economicon.UI/IFontFace.cs` (the interface T2 settled, whose `Rasterize` writes 8-bit
coverage at a stride); `tmp/t1-src-fss-pa-1.6.2/src/FontStashSharp/FontAtlas.cs` read in this session, whose
`_byteBuffer` is the single-channel form it rasterizes into before expanding it for a coloured texture.

**Chosen:** 8-bit coverage. Text colour belongs on the quad, not in the atlas, so a single channel loses
nothing a game here needs and costs a quarter of the memory and the upload. If a later goal wants colour
glyphs, they are a second page format beside this one, not a change to this one.

### Decision: how glyphs are packed onto a page (T4, 2026-12-11)

**Options:** three online packers, measured against each other. Online is the constraint that rules the
choice: glyphs arrive one at a time as text asks for them, so the sorting that `stb_rect_pack`'s
`stbrp_pack_rects` does (descending height, then width, restoring the caller's order afterwards) is not
available to us at all.

- *Shelf (row)*, the naive packer `stb_truetype` ships and `stb_rect_pack.h` says it exists to replace: fill
  a row left to right, start a new row at the tallest glyph of the one below.
- *Skyline bottom-left*, what both references actually use: keep the filled profile as spans, rest a
  rectangle on the highest span it covers, take the placement whose top edge ends up lowest.
- *Skyline best-fit by waste*, `stb_rect_pack`'s `STBRP_HEURISTIC_Skyline_BF_sortHeight`: among placements,
  lowest resting y first, then least area wasted under the rectangle, trying the right-aligned position at
  each span as well as the left-aligned one.

**Sources:** `https://raw.githubusercontent.com/nothings/stb/master/stb_rect_pack.h`, read in this session -
"This library currently uses the Skyline Bottom-Left algorithm", "Not necessarily the awesomest packing
method, but better than the totally naive one in stb_truetype (which is primarily what this is meant to
replace)", "Does not do rotation", and the code comment that best-fit's extra right-aligned scan "makes BF
take about 2x the time". `https://github.com/memononen/fontstash/blob/master/src/fontstash.h`, read in this
session: its atlas carries "Atlas based on Skyline Bin Packer by Jukka Jylanki", keeps `FONSatlasNode { short
x, y, width; }` spans, and `fons__atlasAddRect` takes the candidate with the lowest `y + rh`, narrowest span
on a tie - the bottom-left heuristic, with no padding anywhere in its atlas code.
`https://github.com/juj/RectangleBinPack`, read in this session, the code behind "A Thousand Ways to Pack the
Bin": Shelf, Skyline, Guillotine and MaxRects implementations, all approximations, with no ranking of
skyline against shelf in its README.

**The measurement** is a throwaway program in the git-ignored `tmp/t4-packer-spike/`, each packer written
to the same interface and checked for overlaps and off-page placements before it is timed. It offers each
glyph set in order and stops at the first glyph that will not fit, the way an atlas fills while a game runs.
Glyph boxes are generated at a quarter to three quarters of the em wide and two fifths to a full em tall, the
spread of a Latin text face between a comma and a capital. A 1024 by 1024 page, 1 pixel of padding on every
side, Release, this PC (16 cores, other lanes running), best of 15 runs after 3 warm-ups:

| glyph set | packer | placed | occupancy | wasted | ns/glyph | peak spans |
|---|---|---|---|---|---|---|
| one size, 16 px ASCII x 40 (3,800 offered) | shelf (row) | 3,800 | 43.4 % | 593,058 px | 7 | n/a |
| | skyline bottom-left | 3,800 | 43.4 % | 593,058 px | 890 | 138 |
| | skyline best-fit (waste) | 3,800 | 43.4 % | 593,058 px | 23,414 | 195 |
| UI sizes 12/14/16/18/24 (3,800 offered) | shelf (row) | 3,800 | 50.0 % | 524,526 px | 7 | n/a |
| | skyline bottom-left | 3,800 | 50.0 % | 524,526 px | 816 | 143 |
| | skyline best-fit (waste) | 3,800 | 50.0 % | 524,526 px | 26,910 | 178 |
| mixed 10..48 px (3,420 offered) | shelf (row) | 2,484 | 67.1 % | 345,487 px | 11 | n/a |
| | skyline bottom-left | **3,321** | **90.2 %** | 102,331 px | 691 | 147 |
| | skyline best-fit (waste) | 3,290 | 88.3 % | 122,970 px | 14,944 | 155 |
| headline-heavy 32/48/64 px (1,710 offered) | shelf (row) | 769 | 65.8 % | 358,110 px | 1 | n/a |
| | skyline bottom-left | **1,024** | **89.1 %** | 114,101 px | 262 | 74 |
| | skyline best-fit (waste) | 994 | 87.0 % | 136,807 px | 3,293 | 94 |

The first two sets fit entirely and only show that nothing is lost on uniform text. The mixed sets are the
comparison: skyline bottom-left placed a third more glyphs than the shelf packer (3,321 against 2,484; 1,024
against 769) and left a third of the wasted area. Best-fit cost 15 to 22 times bottom-left's time for
packing that was slightly *worse* here - on a stream that cannot be sorted its right-aligned candidates
fragment the profile - which matches the header's own "about 2x" warning being about the scan alone.

**Chosen:** skyline bottom-left. It is the method both references settled on, it is the only one of the three
that keeps a mixed-size atlas near 90 % full, and at 691 ns a glyph it costs nothing that matters: glyphs are
packed off the frame thread, and the per-frame limit T5 sets is tens of glyphs, not thousands.

The spans are kept in three parallel `int` arrays sized `page + 2`. Spans partition the page's width and
each is at least a pixel wide, so there are never more than `page` of them, with one more held for the moment
a new span is inserted before the spans it overlaps are shrunk away. So the arrays are never grown, reserving
a glyph never allocates, and unlike both references the packer can never run out of spans: fontstash
reallocates its node array, and `stb_rect_pack` quantizes rectangle widths to avoid the same problem
("widths will be quantized to multiples of small integers to guarantee the algorithm doesn't run out of
temporary storage"). The measurement's peak span counts, 74 to 195 on a 1024 page, say how much slack the
bound leaves.

### Decision: the padding around a glyph (T4, 2026-12-11)

**Options:** *none*, what fontstash's atlas does - its atlas code adds nothing to a rectangle's width or
height. *One pixel on every side*, the atlas reserving `width + 2` by `height + 2` and placing the glyph in
the middle. *More than one*, which only matters where glyphs are sampled at a scale, which this goal does not
do: text is drawn at 1:1 with point sampling (goal.md, *Risks*).

**Sources:** `https://github.com/memononen/fontstash/blob/master/src/fontstash.h`, read in this session: no
padding in the atlas path, and a 2 by 2 white rectangle reserved at the origin.
`https://raw.githubusercontent.com/nothings/stb/master/stb_rect_pack.h`, read in this session: the packer has
no notion of padding at all, so it is the caller's business in both references.

**Chosen:** the padding is a constructor parameter, because goal.md's *Moddability* says the engine numbers a
game would tune are passed in; the engine's own text system will pass 1. One pixel of coverage that nothing
ever writes between two glyphs means a half-pixel offset, a bilinear tap at the edge of a quad or a rounding
difference between two GPU backends cannot reach a neighbour's ink, which is the artefact fontstash's
zero-padding atlas is known for. Symmetric padding costs 12 % more area for a 16-pixel glyph than putting one
pixel on two sides only, which the 90 % occupancy above leaves room for, and it makes the rule a test can
state in one line: inflate every glyph's rectangle by the padding and none of them overlap or leave the page.

### Decision: how a pixel size becomes a cache key (T4, 2026-12-11)

**Options:** *the exact size*, which is what FontStashSharp does - `FontSystem.GetStandardFont` keys its fonts
by `fontSize.FloatAsInt()`, the float's own bits - and it rasterizes a whole fresh set of glyphs for every
distinct size, offering `FontResolutionFactor` so a caller can opt out by rasterizing at one size and scaling.
*A tenth of a pixel*, fontstash's key (`isize = size * 10`). *A fixed step*, every size rounded to a multiple
of 2 or 4, whose error is worst at the small sizes where legibility matters most. *A step that grows with the
size*, so the error is bounded as a fraction.

**Sources:** `tmp/t1-src-fss-pa-1.6.2/src/FontStashSharp/FontSystem.cs:285-303`, read in this session.
`https://github.com/memononen/fontstash/blob/master/src/fontstash.h`, read in this session.

**Chosen:** a step that doubles with the size, 64 sizes kept between one size and twice it:
`PixelSizeFor(wanted)` rounds up to the next multiple of
`max(1, RoundUpToPowerOf2(wanted) / 64)`. Every whole size up to 64 pixels is kept exactly, where nearly all
text on screen lives; above that the size drawn is never more than a sixty-fourth away from the size asked
for (65 keeps 66, 129 keeps 132, 500 keeps 504). A label zooming from 64 to 512 pixels then rasterizes about
60 sets of glyphs instead of 448. `PixelSizeFor` is public because the quantization must not be a secret: the
caller asks for it first and lays the text out at that size, so the metrics the layout used and the glyph the
atlas holds are always the same size, and nothing is ever drawn at a size its layout did not measure.

### How this was proved

`GlyphAtlasTests` pins where glyphs land against numbers worked out from `BoxFontFace`'s metrics, so a
change in placement fails rather than following the code:
`TryRasterize_AGlyphNotCachedYet_PutsItOnTheFirstPageInsideThePadding`,
`TryRasterize_ASecondGlyph_PutsItBesideTheFirstWithThePaddingBetweenThem`,
`TryRasterize_TheSameGlyphTwice_RasterizesItOnceAndPlacesItOnce`,
`TryRasterize_TwoSizesThatQuantizeToOneSize_ShareTheGlyphRasterizedOnce` and
`..._TwoSizesThatQuantizeApart_EachGetTheirOwnGlyph` (the counting test the acceptance asks for, over a
`CountingFontFace` that records every glyph and size it was asked to rasterize),
`TryRasterize_OneGlyphUnderTwoFonts_KeepsThemApart`,
`TryRasterize_AGlyphWithNothingToDraw_CachesAnEmptyRectangleAndRasterizesNothing`,
`TryRasterize_AGlyphThatNoPageHasRoomFor_AnswersFalseAndCachesNothing`,
`TryRasterize_AGlyphTheFirstPageIsFullFor_OpensTheNextPage`, the three `TryFind_...` cases, and
`PixelSizeFor_...` over eleven sizes, five idempotence cases and three refusals.

`GlyphAtlasPackingTests` is the property test: 200 CsCheck samples of up to 120 random (glyph, size) pairs
over a 256-pixel page.
`TryRasterize_AnyGlyphsAtAnySizes_PlacesNoTwoOverTheSamePixel` and
`..._LeavesThePaddingAroundEveryGlyph` compare every pair of distinct placements, the second after inflating
both rectangles by the padding, and check each one is inside its page by the padding on every side. Both run
inside the fast tier.

`GlyphAtlasStatisticsTests` checks the counts, the fraction (two 8 by 8 glyphs reserving 10 by 10 over two
16-pixel pages is exactly 200/512), the frame counter resetting at `StartFrame`, and parses the JSON back
field by field, including that it names the seven fields once each and nothing else.
`GlyphAtlasAllocationTests.TryFind_CachedGlyphsLookedUpAgainAfterWarmUp_AllocatesNothing` measures 90 cached
glyphs looked up over 64 runs after warm-up at exactly 0 bytes, and `Statistics_ReadAgainAfterWarmUp_...`
does the same for the statistics.

`GlyphAtlasPageImageTests` writes a page from a thread that is not the test's, reads it back with the PNG
reader `Economicon.Core.Tests` already has (linked into this test project rather than copied), and finds
every cached glyph's own coverage bytes at its atlas rectangle, the padding around it clear, and a page
nothing has landed on written as a page of no coverage.

**Looked at, not only tested.** A throwaway case cached "The quick brown fox jumps over the lazy dog!
0123456789" at sizes 11, 16, 24 and 48 into a 256-pixel atlas and wrote its pages and statistics to
`tmp/t4-scratch/`. The statistics came out
`{"pages":1,"fractionUsed":0.688201904296875,"glyphsCached":156,"rasterizedThisFrame":152,"pending":0,
"evicted":0,"refills":0}` - 156 cached, 152 of them rasterized, because four of the sizes' spaces have
nothing to draw. Opening `atlas-page-0.png` shows all 156 boxes on one page: the two small sizes packed
tight across the top, the 24s through the middle and the 48s along the bottom, each box its own interior
shade inside its white edge, a clear pixel between every pair of them, and the unused area a single band at
the bottom right - the skyline profile filling from the bottom left, as the measurement said it would.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 23.6s` (build 8.2s, fast tests 13.5s,
guard scan 1.8s). No slow test was added or changed, so the full check was left to CI.

### The notes the gate lists for review, with their reasons

- `src/Economicon.UI/PublicAPI.Unshipped.txt` - the declared public API gains `GlyphAtlas`, `AtlasGlyph`,
  `AtlasStatistics` and `AtlasStatisticsJson`, which the build requires before a public type compiles.
- Not listed, but changed for reasons worth the same line: `src/Economicon.UI/Economicon.UI.csproj` now
  references `Economicon.Core`, because the atlas writes its pages through the shared `PngEncoder` rather
  than a second encoder of its own; and `tests/Economicon.UI.Tests/Economicon.UI.Tests.csproj` gains CsCheck
  for the packing property test and links `Economicon.Core.Tests/PngFile.cs` rather than copying a PNG
  reader, the way `Economicon.Cli.Tests` and `Economicon.Session.Tests` already link helpers from other test
  projects.

### Follow-ups noticed, not done here

- The atlas has no way to be asked for a page from the `econ` CLI yet. goal.md puts the paths in the frame
  report, which arrives with drawing (T9); until then `WritePage` is reached from code and from tests.
- `TryRasterize` walks the pages from the first every time a glyph misses. With the handful of pages a text
  atlas has that is nothing, but if a later goal gives an atlas dozens of pages, remembering the first page
  with room would save the walk.
- Nothing yet stops two threads rasterizing onto one page at the same time, or writing a page while one
  rasterizes onto it. T5 owns how rasterizing is spread off the frame thread and is where that belongs.

## 2026-12-11, T5: rasterizing off the frame thread within a per-frame limit

`GlyphSupply` is the atlas's per-frame update. The frame thread opens a frame (`StartFrame`), takes the place
of every glyph the atlas holds (`TryGet`) and asks for the ones it does not; a thread of the caller's
rasterizes what one frame's budget allows (`Rasterize`), refills the atlas when it has no room left, and
leaves an error where a frame asks for more than the whole atlas can hold. The frame thread and the
rasterizing thread hand work over through two rings, one written by each, so the frame never waits and never
allocates.

### Decision: the per-frame limit, and how rasterizing is spread off the frame thread (T5, 2026-12-11)

**Options for the limit.** *A glyph count*, the number everything in the field counts: fontstash has no limit
at all and rasterizes inside the draw call, so its "limit" is whatever the frame asks for; Skia's CPU cache
counts strikes (`SK_DEFAULT_FONT_CACHE_COUNT_LIMIT 2048`) and bytes (`SK_DEFAULT_FONT_CACHE_LIMIT`, 2 MiB).
*A pixel budget*, each glyph charged the pixels it reserves, padding counted in.

**The measurement** (tmp/t5-intake-spike, Release, this PC, other lanes running, best of 9 runs after 3
warm-ups, a 1024-pixel page, 1 pixel of padding, the generated box rasterizer):

| glyph size | glyphs | pixels | ns a glyph | ns a pixel |
|---|---|---|---|---|
| 8 | 1,520 | 25,024 | 801 | 48.6 |
| 12 | 1,520 | 63,744 | 742 | 17.7 |
| 16 | 1,520 | 104,704 | 739 | 10.7 |
| 24 | 1,520 | 254,976 | 644 | 3.8 |
| 32 | 1,520 | 439,808 | 424 | 1.5 |
| 48 | 1,520 | 1,019,904 | 393 | 0.6 |
| 64 | 1,520 | 1,778,176 | 437 | 0.4 |

and, on an atlas whose pages are already allocated, with 12, 16 and 24 pixel glyphs mixed: a budget of 16,384
pixels is 121 glyphs a frame at 0.375 ms, 65,536 pixels is 481 glyphs at 0.196 ms, 262,144 pixels is 1,953
glyphs at 0.298 ms (best of 36 frames; the worst frame of the second row was 18 ms, which is the page's first
1 MiB being allocated and zeroed with a collection on top of it). A cached lookup on the frame thread is
66.7 ns a glyph.

The cost of a glyph through the atlas is a fixed cost (a dictionary, the skyline packer) plus a cost per
pixel. With the generated rasterizer the fixed cost swamps the other: a 64-pixel glyph has 71 times the ink
of an 8-pixel one and costs about half as much per glyph. A real rasterizer inverts that - the ink is what it
draws - so neither term is negligible for the rasterizer T7 puts behind the interface.

**Chosen: a pixel budget, 65,536 pixels a frame as the engine's own number, passed in by whoever builds the
text system** (goal.md, *Moddability*). Pixels, because the term that will dominate with a real rasterizer is
the ink, and because the one piece of this that lands on the frame thread later - T9 uploading what was
rasterized - is strictly per pixel: 65,536 pixels is 64 KiB of coverage a frame. The fixed cost is bounded
too, by the ring: a frame hands over at most 1,024 new glyphs. What the number buys: about 480 glyphs of UI
text a frame (0.2 ms of the measurement above), a 20,000 glyph screen filled in about 42 frames (0.3 s at
144 fps), and a 1024-pixel page at 90 % occupancy filled again in 15 frames. A rasterizer 10 times slower a
pixel than the generated one would spend 2 ms of a 6.9 ms frame on its own thread, and T10 re-measures the
number with FontStashSharp behind the interface.

**Options for spreading the work.** *On demand inside the frame*, which is what fontstash does -
`fons__getGlyph` is called from `fonsDrawText` and `fonsTextIterNext`, and rasterizes on the calling thread -
and what design section 4.2 forbids. *A rasterizing thread the atlas owns*, like `LogStreamWriter` in
Economicon.Core, which works out of the box but hides the thread from the game and makes every test wait on
it. *The engine's `JobScheduler`*, whose `Run` is fork-join and returns when the work is done: a frame that
called it would wait for the rasterizing, which is the thing being avoided. *A pump the caller runs on a
thread of its own*: `Rasterize()` does one frame's budget and returns.

**Chosen: the pump, with the frame thread refused.** `StartFrame` claims the thread that calls it, and
`Rasterize` throws on that thread, so "rasterizing never runs inside a frame" is a promise the engine keeps
rather than a convention. The game or the engine's text system (T6, T9) decides where the work runs, which
is what the engine's own job system is for. It also makes every test here exact instead of timing-dependent:
a test runs a frame, rasterizes on a thread of its own, joins it, and knows precisely what the frame saw. A
face that throws leaves its exception on that thread, never on a frame, and the glyph it threw on is dropped
so one bad glyph cannot hold up the ones behind it.

**What a pending glyph does: it is skipped and counted** (goal.md's default). `TryGet` answers false and the
glyph is not drawn this frame; the frame asks for it again next frame, because text is laid out again every
frame. That is why both rings may drop what they cannot hold: an ask the ring has no room for, or a placement
the frame thread has not taken yet, costs nothing but a frame's delay, and the rasterizing answers a glyph it
has already placed straight from the cache.

### Decision: the refill policy (T5, 2026-12-11)

**Options.** *Throw one glyph out at a time, least recently used*, which is what Skia's CPU strike cache does
(`internalPurge`: "Start at the tail and proceed backwards deleting; the list is in LRU order", freeing at
least a quarter of the cache at a time) - but Skia evicts a whole strike (a font at a size), never one glyph,
and a skyline packer cannot take a rectangle back out of the middle of a page, so this would mean a different
packer than the one T4 measured. *Open another page*, which is what FontStashSharp does
(`FontSystem.RenderGlyphOnAtlas`: on `!atlas.AddRect` it raises `CurrentAtlasFull` and otherwise creates a
new atlas texture) - the atlas here already fills its pages in turn, and page count is the caller's, because
the pages become GPU textures. *Empty the atlas and fill it again*, fontstash's `fonsResetAtlas`
(`fons__atlasReset` sets `nnodes = 0` and re-inserts one full-width node), after which the application's next
frames re-rasterize what they draw.

**Chosen: empty it, and let the frames fill it again through the same bounded intake.** The glyphs in recent
use are exactly the glyphs the next frames ask for, so no separate record of recent use is needed, and
nothing is rasterized back that nothing draws any more. At most one refill a frame, so a frame can never
empty an atlas it has just filled. The pages keep the memory they have taken, so an atlas that has been full
once does not pay for its pages again.

**The promise this makes about glyphs on screen**, which `GlyphSupplyRefillTests` holds: a glyph is never
drawn with another glyph's pixels. The frame thread drops every place it knew the moment it sees the refill,
and a placement made on the other side of a refill is dropped rather than believed, so `TryGet` answers false
for a glyph whose place is gone and the glyph is counted pending. The glyphs the frames still ask for are
back within the frames their pixels take at the budget; with the engine's 65,536 pixels a frame, a screen of
20,000 glyphs of UI text is whole again in about 42 frames, under a third of a second at 144 fps.

**What it does not do.** An atlas too small for the text on one screen refills over and over: each refill
leaves a line in the log and `pending` stays high, which is what an agent reads, but the text keeps coming
and going. The answer is a bigger atlas or more pages, which is the caller's number. Making the engine say
so once, rather than through repeated refill lines, is a follow-up.

### How this was proved

`GlyphSupplyTests` holds the handover: a glyph the atlas does not hold yet is answered false and counted
pending (`TryGet_AGlyphTheAtlasDoesNotHoldYet_...`), it is where the rasterizing put it the frame after
(`TryGet_AfterTheRasterizingHasRun_...`), it is rasterized on the rasterizing thread and on no other
(`Rasterize_AGlyphTheFrameAskedFor_RasterizesItOnTheRasterizingThreadAndNotTheFrameThread`, over
`WatchedFontFace`, which records the thread of every glyph), the frame thread is refused
(`Rasterize_OnTheThreadThatStartsTheFrames_IsRefused`), the same glyph twice in a frame is asked for once,
and - with the face held inside `Rasterize` - a frame opens, asks and answers while the rasterizing sits
inside the face (`TryGet_WithTheRasterizingHeldOnAGlyph_AnswersAtOnceAndCountsThePendingGlyphs`).

`GlyphSupplyBudgetTests.Rasterize_FiveThousandNewGlyphsInOneFrame_...` asks for 5,000 glyphs of one shape
(the same glyph under 5,000 fonts, so every one costs the same 100 pixels) every frame at a budget of 50,000
pixels: no frame rasterizes more than the budget, and all 5,000 are there after the ten frames the budget
implies, with nothing pending. `..._AGlyphWiderThanTheWholeBudget_RasterizesItOnItsOwn` holds the one
exception, so no glyph is ever stuck.

`GlyphSupplyRefillTests` fills a 64-pixel page with the 36 glyphs it holds and asks for one more: the atlas
is emptied once and 36 are counted evicted; the frame after answers false rather than with a place that is
gone; the glyphs the frames keep asking for come back; and `..._HoldsEveryGlyphsOwnPixelsAndNoTwoOverTheSamePlace`
writes the page out and finds every cached glyph's own coverage at its rectangle, with no two rectangles
within a pixel of each other. The refill leaves a line naming the frame it happened in and what it threw out.

`GlyphSupplyTooManyGlyphsTests` asks for 30 glyphs in one frame on a page that holds 9: one error line for
the frame, not one a glyph, naming the glyphs asked for, the glyph with nowhere to go and the atlas's pages
and size; a page's worth is drawn and the rest are pending; a glyph bigger than a whole page is reported
without emptying an atlas that has nothing to make room with; and a face that cannot rasterize leaves its
exception on the rasterizing thread while the frames after it go on drawing.

`GlyphSupplyAllocationTests` measures the per-frame update over 64 runs after warm-up at exactly 0 bytes,
both with every glyph in the atlas and with none of them there (the first frame of every screen of text).

**Looked at, not only tested.** `tmp/t5-scratch` runs 24 frames of a line of text at up to five sizes
through a 128-pixel page at 2,000 pixels a frame, printing the statistics as JSON every frame. The text
arrives over frames instead of in one (frame 1: 26 glyphs rasterized, 40 pending; frame 2: 12 more; frame 3:
nothing left to do), more text on screen fills the page (frame 14: 80 % used, 75 glyphs), and the frame it
has no room for empties it - `Refilled the glyph atlas at frame 15, 75 glyphs thrown out`, `"evicted":75`,
`"refills":1` - after which the glyphs still asked for come back a few a frame. `atlas-filled.png` at frame
11 shows the 60 boxes the first frames cached, packed up from the bottom left, each in its own shade with a
clear pixel around it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 50.2s` (build 16.3s, fast tests 28.9s,
guard scan 4.9s). No slow test was added or changed, so the full check was left to CI.

### Notes for review added here, with their reasons

- `src/Economicon.UI/PublicAPI.Unshipped.txt` - the declared public API gains `GlyphSupply` and its members,
  and `GlyphAtlas.Clear()` and `GlyphAtlas.PageCount`, which the build requires before a public type compiles.

A commit in this session (`5deed11`) was pushed red: the gate's fast-test limit caught the five-thousand-glyph
test at 1.1 s. The next commit (`e79f42a`) cut it to ten frames and the gate is green; the test takes 40 ms
on its own. Two gate runs between them were red only because the machine was loaded - six tests of other
projects were over the one-second limit in the same run - and the next run on a quiet machine was green.

### Follow-ups noticed, not done here

- An atlas too small for the text on screen refills over and over (above). A later goal could report that
  condition once, and the frame report could carry it.
- The frame thread pays 66.7 ns a glyph to find a glyph it has: 20,000 glyphs on screen is 1.3 ms of a 6.9 ms
  frame before anything is drawn. T9 draws from laid-out runs, so it can look a glyph up once per run rather
  than once per frame; if it cannot, this lookup is the first thing to make faster.
- Emptying an atlas zeroes every page it has taken (4 MiB for four 1024-pixel pages). That runs on the
  rasterizing thread and is not charged to the budget; if it ever matters, it can be spread like the glyphs.

## 2026-12-11, T6: fonts by ID, read off the frame thread, and the CPU cost of `text-load`

### Decision: how large a font file the engine takes (T6, 2026-12-11)

**The question:** `Register` is handed a pack's bytes before anything has looked at them. What is the most it
should accept, and what else is worth refusing before the rasterizer sees it?

**Options:**

- *No limit, let the rasterizer decide.* The rasterizer is a port of C code that reads table offsets out of
  the file with no bounds of its own (T1 above), so "let it decide" means handing arbitrary bytes to code
  that can walk off the end of them. A limit does not make that safe, but it does keep a pack from making the
  engine hold and parse something that is plainly not a font.
- *A limit from the format.* A web search of the OpenType spec this session
  (`learn.microsoft.com/en-us/typography/opentype/spec/otff`) reports table offsets are `Offset32`, so the
  format itself bounds a file at about 4 GiB. That is no limit worth having.
- *A limit from real fonts.* Measured on this PC this session: of the 159 font files in `C:\Windows\Fonts`,
  the largest is `mingliub.ttc` at 36 MB, then `simsunb.ttf` at 21 MB, `msjh.ttc` at 21 MB and `msyh.ttc` at
  19 MB - all CJK. `NotoSerifJP-VF.ttf`, a variable font, is 13 MB. The largest font file in circulation at
  all is the Noto CJK Mega OTC, which a web search this session reports as 285,763,672 bytes in Adobe's
  `source-han-super-otc` repository (`github.com/adobe-fonts/source-han-super-otc`); that is 64 fonts in one
  file, not one font.

**Chosen: 64 MiB, and the caller's number, not a constant in the engine.** It is 1.8 times the largest font
on this machine, so it takes every single-family CJK file and every variable font measured above, and refuses
the multi-family super collections, which a game would not ship behind one ID. It is a constructor parameter
like the atlas's page size, so a game that really ships a larger font raises it without a rewrite
(goal.md, *Moddability*: engine numbers a game would tune are passed in).

A file with no bytes in it is refused too. Both refusals throw from `Register`, naming the ID, because
`Register` is where the caller still knows which pack and file the bytes came from - which is what a bad mod
has to be told (moddability rule: validate at load and report the pack and file).

### Decision: what the `text-load` scene is made of (T6, 2026-12-11)

**The question:** the epic fixes 20,000 glyphs on screen with 2,000 changing every frame and leaves the shape
inside those numbers to us (goal.md, *Scene shape and run length*): glyph sizes, how many fonts and sizes,
and how the 2,000 change.

**Options and what decided each:**

- *Glyph size.* Measured against the screen the budget is written for: at 16 pixels the box rasterizer's
  glyphs advance about 9 pixels and lines sit 20 apart, so 2560 x 1440 holds roughly 280 columns by 72 rows,
  about 20,000 glyphs. So 16 pixels is the size at which "20,000 glyphs" means "a screen nearly full of
  text", and at 24 it would mean a screen half full. Body text is 16, headings 24.
- *How many fonts and sizes.* One font and one size would never exercise the font number or the size in a
  glyph's cache key, and the refill run has to load a second font while drawing anyway (goal.md). Two fonts
  at two sizes: a body font at 16 and a heading font at 24. That is 52 letters in each font plus the ten
  digits in the body font - 114 distinct glyphs, measured, which is what the atlas ends up holding.
- *How the 2,000 change.* The honest reading of "2,000 glyphs changing" is 2,000 glyph *identities*
  changing, not 500 numbers being redrawn: two four-digit counts can share three digits. So each of the 500
  rows carries a four-digit count whose every digit advances by one each frame (the thousands walk 1 to 9 so
  the count never narrows). 500 x 4 = 2,000 glyphs that are a different glyph every frame, and a test
  compares two consecutive frames digit by digit and counts exactly 2,000.
- *The rest of the 20,000.* 25 headings of 40 letters and 500 rows of 34 letters and 4 digits:
  25 x 40 + 500 x 38 = 20,000 exactly. Letters are drawn from both cases so the atlas holds the whole
  alphabet rather than one word's worth. Words are 8 letters, and the panel wraps at 420 pixels, so a row
  fits one line and a heading takes two: a measured frame walks the wrapping path as well as the plain one.
- *Where it lives.* `tests/Economicon.UI.Tests/TextLoadScene.cs`, because the only rasterizer that exists is
  the generated one and it is test code (goal.md, *Agents decide*). T10 builds the `econ bench` scenario
  beside the other loads in `src/Economicon.Cli`, where it uses the FontStashSharp rasterizer as goal.md
  requires; the shape and the numbers above are what it carries over.

### The CPU cost of `text-load` on this PC

Evidence, not a budget: the goal's 2 ms median is the whole frame once the renderer draws the glyphs, and
this is everything text does on the frame thread before it exists - writing 500 counts with
`int.TryFormat` into a span, laying out 525 runs, and 20,000 atlas lookups.
`TextLoadSceneTimingTests` (slow tier, Release, 100 warm-up frames then 1,000 measured):

| run | machine's state | median | 99th percentile | maximum | minimum |
|-----|-----------------|--------|-----------------|---------|---------|
| 1 | nothing else of this session's | 0.388 ms | 0.398 ms | 0.681 ms | 0.382 ms |
| 2 | a build of this session's beside it | 0.726 ms | 0.808 ms | 4.194 ms | 0.674 ms |
| 3 | the same, settling | 0.413 ms | 0.806 ms | 0.884 ms | 0.403 ms |
| 4 | nothing else of this session's, no build | 0.394 ms | 0.417 ms | 0.680 ms | 0.389 ms |

**Machine:** AMD Ryzen 9 9950X3D, 16 cores / 32 threads, 31.1 GB, Windows 11 Pro 10.0.26300.
**Also running throughout:** Chrome (two processes, the heavier at 1,831 s of CPU), MSI Afterburner, Discord,
a Steam web helper, the Jagex launcher and a remoting service; the PC reported 3 % CPU use at rest.

**What it says.** 0.39 ms for 20,000 glyphs is 19.7 ns a glyph, and about a fifth of the scene's 2 ms median
budget, which leaves the renderer four fifths of it. The spread between the quiet runs is under 7 %, and the
maximum on a quiet run is 1.7 times the median. The 4.194 ms maximum in run 2 is the one number worth
keeping: the frame allocates nothing, so that hitch is the operating system taking the thread away while a
build ran beside it, which is exactly what the workflow doc means by not assuming a quiet machine. Nothing
here is a finding to act on - the CPU side has room - and T10 measures the real budget with the renderer and
the FontStashSharp rasterizer.

### What T6 built

- `FontLibrary` (`src/Economicon.UI/FontLibrary.cs`): fonts registered by `NamespacedId`, each given the
  dense number its glyphs are asked for by. `Register` is the setup thread's and costs a slot;
  `Load` reads every file not read yet on a thread of its own and refuses the thread that draws the frames,
  as `GlyphSupply.Rasterize` does. `TryFace`, `Count` and `Registered` are the frame thread's and allocate
  nothing. Registering is amortized constant time: entries double rather than copying the whole array each
  time, and the array and how much of it is filled are published together as one value, so no frame can read
  a count its array is not that long.
- `FontFileReader`, a delegate: the one seam between the engine and a rasterizer. T7's FontStashSharp
  adapter is one of these, and the tests' generated reader is another.
- `GlyphSupply` now takes the library and `TryGet` takes the font number alone. A glyph of a font still being
  read, or of one the rasterizer could not read, is counted pending and nothing is asked for it; a font
  number nobody registered is refused. This finishes A5: the pair of font number and face is held in one
  place, so no caller can cache one font's glyph under another's number.
- `FontLibraryJson`: every registered font as JSON with its ID, whether it is loading, ready or unreadable,
  and how long it took to read.
- The structured log records every font read (`Read font testpack:body in 159 us`) and every font refused
  (`Font testpack:damaged cannot be read: ... (InvalidOperationException)`).
- `TextLoadScene` and its tests: the scene above, its zero-allocation proof and its timing.
- `GlyphSupply.cs` was split in two at 410 lines (the gate's limit is 400): the frame thread's half stayed,
  and the rasterizing thread's half moved to `GlyphSupply.Rasterizing.cs`. The split is the thread boundary,
  which is the class's real seam.

### How this was proved

`pwsh scripts/check.ps1`: **GREEN in 40.3 s** (build 26.9 s, fast tests 11.5 s, guard scan 1.9 s). The UI
project's 165 tests pass in 114 ms.

Against each acceptance item:

- *Registered by ID, read off the frame thread, pending meanwhile, logged with the time.*
  `FontLibraryTests.Register_AFontFile_GivesBackTheNumberItsGlyphsAreAskedForBy`,
  `Load_OnAThreadOfItsOwn_ReadsEveryFontRegisteredAndNotReadYet`,
  `Load_AFontFile_RecordsItsIdAndHowLongItTook`, and
  `GlyphSupplyFontLoadTests.TryGet_AGlyphOfAFontStillBeingRead_AnswersAtOnceAndCountsItPending`, which holds
  the reader inside the font file (the artificial load delay the acceptance asks for) and shows the frame
  returning with the glyph counted pending while the reading thread sits in it.
  `Load_OnTheThreadThatDrawsTheFrames_Refuses` is the guardrail.
- *A file over the limit and a file the rasterizer rejects each give an error naming the ID and never crash.*
  `Register_AFontFileOverTheSizeLimit_ThrowsNamingTheFontAndTheSizes` (and
  `Register_AFontFileOfTheSizeLimitExactly_IsRegistered` for the boundary),
  `Register_AFontFileWithNoBytesInIt_ThrowsNamingTheFont`,
  `Load_AFileTheReaderRejects_LeavesTheFontUnreadableAndNeverThrows`,
  `Load_AFileTheReaderRejects_ReadsTheFontsAfterItAllTheSame` and
  `TryGet_AGlyphOfAFontTheReaderRejected_IsNeverThereAndStaysPending`.
- *20,000 cached glyphs, 2,000 changing, 0 bytes a frame.*
  `TextLoadSceneTests.RunFrame_TwentyThousandCachedGlyphsAFrameAfterWarmUp_AllocatesNothing` measures 0 bytes
  over 16 frames after 2 warm-ups, with the last frame finding all 20,000 glyphs and nothing pending.
  `RunFrame_TheSceneOnceItsFontsAreRead_LaysOutTwentyThousandGlyphsAndFindsThemAll` pins the 20,000 and the
  114 distinct glyphs, and `CountFor_OneFrameAndTheNext_ChangesEveryDigitOfEveryRow` counts exactly 2,000
  glyph identities changing between consecutive frames.
- *The CPU timing recorded.* The table above.

**Looked at, not only tested.** The scene's atlas page was written out as a PNG and opened: 114 box glyphs
shelf-packed, the 24-pixel heading glyphs along the top shelf and the 16-pixel body glyphs on the shelves
under it, each with its own interior shade, on 7.0 % of one 512-pixel page. The atlas statistics JSON read
`{"pages":1,"fractionUsed":0.0697...,"glyphsCached":114,"rasterizedThisFrame":114,"pending":0,"evicted":0,"refills":0}`,
and the font JSON read back a font `ready` with its microseconds, one `unreadable` and one still `loading`.
The scratch files were deleted afterwards.

### Notes for review added here, with their reasons

- `src/Economicon.UI/PublicAPI.Unshipped.txt`: the declared public API gains `FontLibrary`,
  `FontFileReader`, `FontState`, `RegisteredFont` and `FontLibraryJson`, and `GlyphSupply`'s constructor and
  `TryGet` change shape because the font number now carries the face. No member was removed that anything
  outside this goal uses: `Economicon.UI` has not shipped.
- No test was removed, skipped or loosened. `GlyphSupplyTests`, `GlyphSupplyBudgetTests`,
  `GlyphSupplyRefillTests`, `GlyphSupplyTooManyGlyphsTests` and `GlyphSupplyAllocationTests` were rewritten
  only where `TryGet` lost its face parameter; every assertion they made, they still make.
  `GlyphSupplyRefillTests` lost a private `Lines` helper to the shared `LoggedLines`, which both it and the
  new tests use.
- `FontLibrary.ReadOne` catches `Exception`. T1 measured what the two candidate rasterizers throw on damaged
  fonts - a bare `Exception` from one port and `IndexOutOfRangeException` from the other - and a reader is a
  seam a game or a mod fills, so the types cannot be listed. A font file is untrusted input (design §8) and a
  font the engine cannot read must never close the game, so every refusal is logged at error level with the
  font's ID and the exception's type and message, and the font is left unreadable. Nothing is swallowed.

### Follow-ups noticed, not done here

- The fast gate's 1 s limit went red once at the start of this session on two whole-`src/` scanning tests in
  `Economicon.Quality.Tests` (`EngineSources_NameTheStandInModNowhere` and `NoFileTheEngineShips_NamesATestPack`,
  1.0 s each); run on their own they take 70 ms and 159 ms, and the next gate run was green. This is the same
  machine-load effect T2 recorded, with two more tests on the list. Still a goal of its own, not this one's.
- `TextLoadScene` lives in test code and T10 will want the same shape in `src/Economicon.Cli` beside the
  other loads. The shape, the sizes and the counts are recorded above so T10 carries them over rather than
  inventing them again.

## 2026-12-11 - T8: fonts as pack files, and a data mod that replaces one and adds another

A font is now read from the packs a game and its mods load, by its ID alone, through the same layered lookup
every other pack file goes through. `FontLibrary.RegisterFromPacks(lookup, id)` finds the file the ID names,
reads its bytes and registers it; `FontLibrary.Load` reads it into a face off the frame thread as before. A
font that came from a pack carries the pack and the file it came from, so every line written about it - the
read, the rasterizer's refusal, the fonts JSON - names them.

New: `src/Economicon.UI/FontLibrary.Packs.cs` (the rule and the registration), `PackFontResult.cs`,
`testmods/packs/testpack-base-game-fonts` and `testmods/packs/testpack-mod-fonts` (the data mod),
`tests/Economicon.UI.Tests/BoxFontFile.cs` (the file the test rasterizer reads) and `PackFontTests.cs`.
`Economicon.UI` now references `Economicon.Content`.

### Decision: how a font ID names the file it is read from (T8, 2026-12-11)

**Options:**
- *The ID names the file, the loader appends the extension.* Minecraft resolves an identifier
  `namespace:path` to `pack_type/namespace/object_type/name.suffix`, with the suffix taken from a per-kind
  table and not from the identifier (`my_texture_pack:diamonds` resolves to the file
  `assets/my_texture_pack/textures/diamonds.png`), and a pack higher in the selected list "replaces or
  merges loaded assets with ones it contains" - that is, by the same path. One extension per kind: textures
  are PNG, nothing else.
- *Several extensions tried in order.* A font author could ship either TrueType or OpenType under its own
  name. It needs one lookup per extension, and the extension order then beats the pack order: a mod shipping
  an OpenType `body` file would silently fail to replace a base pack's TrueType `body` file, unless the
  lookup also compared which pack each candidate came from, which `ContentLookup` gives no way to do (it
  exposes the winning pack for a path, not that pack's place in the order).
- *The ID names a file with no extension at all.* No ambiguity and no table, but a font file nobody can
  double-click, and nothing else in a pack is written that way (`data/*.json`, `code/<pack-id>.dll`).

**Sources:** minecraft.wiki/w/Identifier and minecraft.wiki/w/Resource_pack, read this session (the quotes
above); `src/Economicon.Content/ContentLookup.cs:58` for what the layered lookup answers; design section 7
for "a file in a later pack overrides the same ID in an earlier one".

**Chosen:** the first. A font ID `pack:name` is the pack file under the font folder, the pack that names the
font, and the font's name with the TrueType extension (`FontLibrary.FontFolder`,
`FontLibrary.FontFileExtension`, `FontLibrary.FileOf`). The folder comes first, as `data/` and `code/`
already do in this repo's packs, and the pack that names the font comes next, so a mod replacing a base
pack's font puts it under that pack's own folder and the intent reads off the path. The extension is the
loader's and not part of the ID, so one path identifies the font and the layered lookup overrides by ID with
no second mechanism; a rasterizer reads a file's bytes and not its name, so an OpenType font is carried at
the same path. `m4-pack-art` can take the same rule for textures by changing the folder and the extension.

**Consequence if it is wrong:** an author with an OpenType file renames it. Accepting a second extension
later needs the pack-order comparison above, which is a small addition to `Economicon.Content`, and no
change to the ID or to any pack that already resolves.

### Decision: does Economicon.UI reach the pack layer, or does the caller hand it bytes? (T8, 2026-12-11)

**Options:**
- *The caller resolves the ID and hands over bytes.* `Economicon.UI` would keep no content dependency, and
  every game and mod would write the ID-to-file rule again. The error a bad mod font has to give - the font
  ID, the pack and the file - would be each caller's to write, and the engine could not be tested for it.
- *`Economicon.UI` reaches the lookup itself.* One rule, one call for the base pack and for a mod, and the
  engine owns the error. The design's dependency rule (section 3: "a project may reference only projects in
  rows below its own") puts presentation above content, so the reference is the allowed direction; the
  architecture test already holds the other direction (nothing headless reaches presentation).

**Sources:** design sections 3 and 7; `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:17`
for which direction is tested; `src/Economicon.Content/PackFile.cs:14` for the read a pack file answers.

**Chosen:** the second. `Economicon.UI` references `Economicon.Content` and `RegisterFromPacks` takes the
`ContentLookup` a game already has. A pack a player installed is untrusted input (design section 8), so a
font the packs do not hold, one the pack itself refuses and one over the engine's font limit come back as a
`ContentError` naming the font ID, the pack and the file, not as an exception - the convention the content
layer already follows for a file a mod may or may not carry. `Register(id, bytes)` keeps throwing for the
same cases, because there the caller is the engine's own code and a wrong call is a programming mistake
(questions.md A8 chose that; this adds the pack path beside it rather than changing it).

### What proves T8

- *The rule.* `PackFontTests.FileOf_AFontId_IsTheFontUnderThePackThatNamesIt`.
- *A font loads from a pack by its ID, by the same call for the base pack and a mod.*
  `RegisterFromPacks_AFontTheBasePackHolds_LaysOutWithThatFilesMetrics` (text 42 pixels wide, the base
  pack's file), `RegisterFromPacks_AFontAModReplaces_LaysOutWithTheModsFileAndNotTheBasePacks` (54 pixels,
  the replacement's, and not 42) and `RegisterFromPacks_AFontAModAddsUnderItsOwnId_LaysOutWithTheModsFile`
  (66 pixels). The three widths are the three box font files' own arithmetic, so a width says which file was
  read.
- *The errors name the font, the pack and the file.*
  `RegisterFromPacks_AFontNoPackHolds_GivesAnErrorNamingTheFontAndTheFileItLookedFor` (no pack holds it, so
  there is no pack to name: the ID and the path it looked for),
  `RegisterFromPacks_AFontFileOverTheLimit_GivesAnErrorNamingTheFontThePackAndTheFile` and
  `Load_AFontFileTheRasterizerRejects_LogsAnErrorNamingTheFontThePackAndTheFile`.
- *Where a font came from is visible.* `Load_AFontFromAPack_LogsThePackAndTheFileItWasReadFrom` reads the log
  line back, and `FontLibraryJsonTests.Write_AFontRegisteredFromAPack_NamesThePackAndTheFileItCameFrom` the
  JSON.
- *The test packs are a modder's packs as far as the engine is concerned.*
  `TestPackNamesTests.NoFileTheEngineShips_NamesATestPack` passes with the two new packs in its scan, and
  `CommittedPackTests` loads both through the one public loading call.
- The fast gate: `GREEN in 21.8s` (build 8.0s, fast tests 11.8s, guard scan 2.0s).

**Looked at, not only tested.** `econ content file` was asked for the base pack's body font path over the two
packs in load order and answered `"found":true,"pack":"testpack.fonts-mod","overrides":["testpack.fonts-base"]`:
the mod's file wins and the base pack is listed as the pack it overrides, which is the moddability claim read
off the CLI rather than out of a test.

### Notes for review added here, with their reasons

- `src/Economicon.UI/PublicAPI.Unshipped.txt`: gains `FontLibrary.FileOf`, `FontFolder`,
  `FontFileExtension`, `RegisterFromPacks` and `PackFontResult`, and `RegisteredFont` gains the pack file a
  font came from. `Economicon.UI` has not shipped, so nothing outside this goal used the old shape.
- `tests/Economicon.Quality.Tests/TestPackNamesTests.cs` and `CommittedPackTests.cs`: the two new test packs
  are added to the inventories those tests pin, which is what makes them scanned and loaded. Neither guard
  itself was touched: `NoFileTheEngineShips_NamesATestPack` now scans `src/` for two more names, and
  `CommittedPackTests` asserts two more places in the load order.
- No test was removed, skipped or loosened. `BoxFontFace` gained one optional constructor parameter and no
  existing test's numbers changed.

### Follow-ups noticed, not done here

- `FolderPack.Read` throws `FileNotFoundException` for a file the pack listed when it was opened and that is
  gone from disk by the time it is read (a player deleting a mod's file while the game runs). Every other
  read fault is a returned `ContentError`; this one escapes as an exception. It belongs to
  `Economicon.Content`, not to text, and `RegisterFromPacks` already passes a returned read fault through
  with the font named. A probe test written for it is not committed, because the exception is the content
  layer's to fix.
- A pack's own largest-file limit is enforced when the pack is opened, so a file over it is not in the pack's
  file list at all and a font at that path reports "no pack holds it" rather than "too large". The engine's
  own font limit still reports the size. Worth one sentence in whatever documents pack limits.

## 2026-12-11 - T7: a real TrueType font behind the font interface, and the same glyphs in the native build

The owner's answer to Q1 (2026-12-11) allowed `FontStashSharp.Base` 1.3.1 (Zlib) and
`FontStashSharp.Rasterizers.StbTrueTypeNext` 1.3.1 (Zlib, bringing `StbTrueTypeNext` 1.0.3,
`Unlicense OR MIT`) for `Economicon.UI` alone. `TrueTypeFonts.Read` is the whole seam: it hands back an
`IFontFace`, so the library's types appear in no public signature and
`PresentationAssembly_NamesNoAdoptedLibraryTypeInItsDeclaredPublicApi` (its pattern already covers
`FontStashSharp` and `StbTrueTypeNext`) holds for `Economicon.UI`.

### The test font, and which kerning the rasterizer actually reads (T7, 2026-12-11)

`testmods/fonts/syncopate/Syncopate-Regular.ttf` from Google Fonts, Apache-2.0, licence text committed
beside it, 174,132 bytes, sha256 `fcbb10798b80c981afabaa1055bde2ee29b283069b44cdfc68457e903a056ac1`.
Picked over an OFL font because the design's licence list (MIT, BSD, zlib, Apache) does not include OFL and
an OFL font would have been a new owner question.

The font's own table directory, read this session, holds 18 tables including both kerning sources: `GPOS`
(16,948 B) and a legacy `kern` (19,758 B; version 0, one subtable, format 0, horizontal, 3,290 pairs).
Which one the reader uses was settled by experiment rather than from memory: the committed `--font-load`
program prints every sample letter's kerning against the letter before it, and three copies of the font were
run through it, each with one table's tag renamed so the reader cannot find it.

| Copy | Kerning of T after A at 32 px |
|------|-------------------------------|
| the font as committed | -3 |
| `GPOS` renamed away | -3 |
| `kern` renamed away | -3 |
| both renamed away | 0 |

So the reader reads both paths and either one alone carries this font's kerning; with neither, kerning is
flat zero, which is what proves the -3 in the tests comes out of the font's data and not out of our layout.
Every glyph's coverage checksum was identical in all four runs, so removing a kerning table moves advances
only, not pixels.

### Decision: where a broken font fails (T7, 2026-12-11)

**Options:**
- *Let the reader fail where it will.* `StbTrueTypeNext` reports damage as whatever it happens to hit:
  `IndexOutOfRangeException` from reading past the end of the file, and a bare `System.Exception` whose
  message is one of `Could not find 'CFF '`, `'cmap'`, `'head'`, `'hhea'`, `'htmx'` (its own spelling) or
  `'loca'`. Catching those at the call sites would mean catching `Exception`, which the code-quality rule
  bans, and the font would fail at some later glyph rather than when it was handed over.
- *Check the file ourselves before the reader sees it, then translate what is left.* `Read` walks the whole
  sfnt table directory and refuses a file whose records do not fit inside it, whose `head` magic or
  units-per-em is wrong, which is missing a table the reader needs (`maxp`, `head`, `hhea`, `hmtx`, `cmap`,
  and either `glyf` with `loca` or `CFF `), or which says it holds no glyphs. Only
  `IndexOutOfRangeException` is left to translate into `InvalidDataException`, and it is caught by its own
  type.

**Sources:** the reader's own failure messages, read off failing runs of the refusal tests in this session;
`.claude/rules/code-quality.md` ("Never catch `Exception` except at a top-level host boundary");
`.claude/rules/moddability.md` ("Mod input is untrusted external data... A bad mod fails loudly at load").
The sfnt directory layout was read off the committed font with a script in this session (table count at
offset 4, 16-byte records from offset 12, offset at +8 and length at +12).

**Chosen:** the second. A font file is untrusted input from a pack, and the pack loader (T8) turns one
`InvalidDataException` into a `ContentError` naming the font, the pack and the file. A font that fails only
when some glyph is drawn would surface in the middle of a frame instead, where there is nobody to tell.

### Decision: how the native build is proved to draw the same glyphs (T7, 2026-12-11)

**Options:**
- *A new small program under `src/`, published NativeAOT, with its glyph bitmap committed as a golden file.*
  A golden would pin the pixels exactly, but it would be recorded on this PC (win-x64) and compared on CI
  (linux-x64); the rasterizer works in floats, so a legitimate difference between those two platforms would
  read as a failure the owner alone could clear by re-recording a baseline. It also means a new project in
  `src/` whose only purpose is a check.
- *Extend the benchmark host that CI already publishes NativeAOT, and compare the two builds of the same
  commit on the same machine.* `benchmarks/Economicon.Benchmarks` is already published with
  `-p:PublishAot=true` and warnings as errors by the `native-aot` job, already has `--serialize-load` as the
  precedent for exactly this shape of check, and an architecture test already asserts it reaches
  `Economicon.UI`, so the adapter is rooted and the trimmer must keep it. Comparing the regular-runtime run
  against the native run of the same commit asks the question the goal asks - does compiling ahead of time
  change the glyphs - without pinning platform-dependent pixels.

**Sources:** `.github/workflows/ci.yml` lines 180-215 (the `native-aot` job and the `--serialize-load`
comparison it already runs); `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:17` (the
benchmark host is asserted to reach `Economicon.UI`); this session's publish and runs, below.

**Chosen:** the second. `--font-load <file>` prints one face line and one line per letter of
`EconomiconAT` - glyph id, advance, kerning against the letter before it, outline box, ink pixels and the
sha256 of the whole coverage buffer - and exits non-zero if any letter drew nothing. The sample ends in
`AT` on purpose: `Economicon` alone has no pair this font kerns, so the kerning column was all zeroes and
the comparison would not have covered kerning at all. The font path is an argument rather than content
copied into the publish, because a published binary stands outside the checkout - the same way
`core-load.json` is passed to the other checks.

### What T7 built

- `src/Economicon.UI/TrueTypeFonts.cs`: `Read(ReadOnlyMemory<byte>)` validates the file as above and returns
  the face. The only public member added.
- `src/Economicon.UI/TrueTypeFace.cs`: the `IFontFace` implementation over the library's face - metrics,
  `GlyphFor`, `MetricsOf`, `Kerning`, `Rasterize` - scaling the library's numbers to whole pixels, clamping
  an inside-out or empty outline box to nothing to draw, and refusing a glyph id past the glyph count the
  font declares. The library is pure managed (no `Marshal`, no `GCHandle`, no finalizer), so a face needs no
  disposal.
- `benchmarks/Economicon.Benchmarks/FontLoadCheck.cs` and the `--font-load` flag in its `Program`.
- `.github/workflows/ci.yml`: three steps in the `native-aot` job that build the host for the regular
  runtime, run both builds over the committed font and `cmp` the two outputs.

### How this was proved

- *Code points, the missing glyph, kerning and coverage.* `GlyphFor_ACodePointTheFontHas_IsNotTheMissingGlyph`,
  `GlyphFor_ACodePointTheFontLacks_IsTheMissingGlyph`, `Kerning_APairTheFontKerns_PullsTheGlyphsTogether`
  (A then T), `Kerning_APairTheFontLeavesAlone_IsZero` (H then H),
  `Of_TwoGlyphsTheFontKerns_PutsTheSecondInsideTheFirstsAdvance` (the kerning arrives through our own
  layout, not only through the face), and
  `Rasterize_AGlyphWithCoverage_FillsPixelsAndWritesNothingPastTheGlyph` (coverage is not empty and nothing
  is written outside the reported box).
- *Every malformed shape the acceptance names.* `TrueTypeFontRefusalTests`: an empty file, a truncated file,
  random bytes, a file over the engine's font limit, a table whose offset or length lies outside the file, a
  zeroed table, a swapped glyph-location format, and
  `Load_AFontMissingATableTheReaderNeeds_LeavesTheFontUnreadableAndNamesIt` over each of `cmap`, `hhea`,
  `hmtx`, `head`, `maxp`, `loca` and `glyf`. `dotnet test tests/Economicon.UI.Tests --filter
  FullyQualifiedName~TrueType`: 32 passed, 0 failed.
- *The fuzz run.* `TrueTypeFontFuzzTests.Read_AnyBytesAtAll_GivesAFaceThatRasterizesOrOneClearRefusal`
  (slow tier, CsCheck, 2,000 cases a run over random bytes, truncations and single-byte changes of the real
  font): every case must either refuse with `InvalidDataException` or give a face that measures and
  rasterizes; nothing else may escape. It asserts it ran its 2,000 cases and that at least 100 of them still
  read as a font, so a run that only ever hit garbage cannot pass quietly. Nine runs this session, about
  240 ms each: one found a real defect (below), eight green after the fix, including a replay of the failing
  seed (`CsCheck_Seed=6dcJQOfbTOw1`).
- *The native build.* `dotnet publish benchmarks/Economicon.Benchmarks -c Release -r win-x64
  -p:PublishAot=true` on this PC: zero warnings of any kind, none from inside the library, so none to record
  as unsuppressed. The native binary and the regular-runtime build then drew the sample from the committed
  font: both exited 0, both reported `font-load: 12 of 12 letters drawn at 32 px from 174132 B of font`, and
  `cmp` called the two outputs identical at 1,794 bytes.
- *The adapter stays invisible from outside.* `PresentationAssembly_NamesNoAdoptedLibraryTypeInItsDeclaredPublicApi`
  and `PresentationAssembly_HasNoStaticFieldOfItsOwn` (9 passed in that file).
- `dotnet test tests/Economicon.Benchmarks.Tests`: 35 passed, 0 failed.
- The fast gate: `GREEN in 42.7s` (build 28.6s, fast tests 11.9s, guard scan 2.2s).

**Looked at, not only tested.** The `--font-load` output is the engine's own answer about a font read off a
real file, and it is what the native-build check compares. The first lines of this run:
`face 174132 B at 32 px: ascent 25, descent 7, line gap 2`, then
`U+0045 glyph 38: advance 25, kerning 0, box 3,-23 20x23, ink 202 of 460, sha256 396fba95...`,
`U+0041 glyph 34: advance 27, kerning 0, box 0,-23 27x23, ink 198 of 621, sha256 62baf103...`,
`U+0054 glyph 53: advance 23, kerning -3, box 0,-23 23x23, ink 129 of 529, sha256 5fe27769...`. Ink well
inside the box on every letter, ascent and descent positive, and the one kerned pair pulling T 3 px back:
the acceptance read off the program instead of out of a test.

### What the fuzz run found

Seed `6dcJQOfbTOw1`: `ArgumentOutOfRangeException : glyph ('34') must be less than '9'`. A damaged `maxp`
left the font declaring 9 glyphs while its `cmap` still mapped A to glyph 34, so the face handed out an id it
would then refuse to measure - the two numbers come from different tables and a damaged file can leave them
disagreeing. Fixed the way the cycle asks: `CorruptedFonts.WithGlyphCountChanged`, then the failing test
`GlyphFor_AFontWhoseCodePointsPointPastItsGlyphCount_SaysTheFontIsUnreadable`, then the bound in `GlyphFor`,
which now refuses such a file with `InvalidDataException` instead of handing out an id it cannot keep.

### Notes for review added here, with their reasons

- `quality/Packages.props:33-34`: the two package lines the owner's answer allows, and only those; the
  comment above them names his answer, each licence and that nothing else of the library is used.
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: gains `TrueTypeFonts` and its `Read`. `Economicon.UI` has not
  shipped, and these two lines are the entire public surface this task adds.
- `.github/workflows/ci.yml`: three steps added to the `native-aot` job (acceptance item 5 asks for the
  rasterizer to be in CI's NativeAOT publish). Nothing existing was changed or removed; `.github/` is an
  open file for this goal by the task's own notes.
- `tests/Economicon.Benchmarks.Tests/Economicon.Benchmarks.Tests.csproj`: copies the test font beside the
  test binary, the same include the UI test project already uses, so the check's own tests can read a real
  font.
- No test was removed, skipped or loosened here, no analyzer or budget was touched, and no warning was
  suppressed.

### Follow-ups noticed, not done here

- The refusal messages name what was wrong with the file and the pack layer adds the font, pack and file
  around them. A file that is a valid font of a kind we do not draw (a `CFF ` font) is accepted by the
  directory check and would fail further in; nothing in the repo reaches it, and the fuzz run never built
  one, so it is a boundary rather than a gap.
- `NoFileTheEngineShips_NamesATestPack` and `EngineSources_NameTheStandInModNowhere` both scan all of `src/`
  and sit close to the 1 s fast-tier limit when the disk is busy. Caching one read between them would halve
  that I/O.

## 2026-12-14 - T9: draw glyphs as quads, see them in pixels and in the frame report, and draw text from a presentation mod

Parts of T9 landed over earlier sessions (`b0b9fa2`, `8722ebb`, `9622a89`, `2a6b6e6`, `c96c2e4`): the atlas
pages upload through the renderer's staged uploads, `TextDrawer` draws laid-out glyphs as tinted quads with a
sort key, the two-line pixel test and the crossed-sort-key test read the pixels back, 1,000 glyphs from one
page are one draw call with nothing allocated, and the frame report carries glyphs drawn, glyphs pending and
the atlas statistics, with JSON a test parses back and atlas pages written as pictures.

This session closed the last two acceptance items.

**The committed font inks only its laid-out boxes** (`1c03ba8`). `TextDrawerTests` gained
`Draw_TextFromTheCommittedFont_ChangesPixelsOnlyInsideTheBoxesTheLayoutMeasured`, which reads Syncopate with
`TrueTypeFonts.Read`, lays a string out, draws it and counts changed pixels inside each glyph's measured box
against all changed pixels of the target. A real font's curves, unlike the test rasterizer's filled squares,
would show any drift between where layout says a glyph sits and where the atlas page puts it; the test fails
if a glyph inks a pixel outside its own box.

**The stand-in presentation mod draws text** (`6691720`). `testmods/TestMod.Presentation/Nameplate.cs` is a
96x24 plate that registers Syncopate under its own ID `testmod:nameplate`, lays a name out inside its margins
and draws it, using only the engine's public API (`FontLibrary`, `GlyphAtlas`, `GlyphSupply`, `TextLayout`,
`TextDrawer`, `Renderer`). The mod's off-frame work is exposed as `ReadItsFont()` and
`RasterizeAndCarryGlyphs()`, documented to be called on a thread of the caller's own, because the engine
refuses both on the frame thread; the test owns that thread (`ThreadOfItsOwn`). `NameplateTests` registers
the font, carries the glyphs to the GPU, paints and reads the pixels back. No engine file names the mod -
the architecture tests `EngineSources_NameTheStandInModNowhere` and `NoFileTheEngineShips_NamesATestPack`
already enforce that over all of `src/`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 35.5s (build 12.6s, tests (fast) 19.7s,
guard scan 3.1s). Key tests: `NameplateTests.ReadItsFont_OfTheModsOwnFile_LeavesTheFontReadyUnderTheModsOwnId`,
`NameplateTests.Paint_AName_DrawsEveryGlyphTheLayoutMeasuredAndWaitsForNone`,
`NameplateTests.Paint_AName_ChangesPixelsOnlyInsideTheTextTheLayoutMeasured`,
`TextDrawerTests.Draw_TextFromTheCommittedFont_ChangesPixelsOnlyInsideTheBoxesTheLayoutMeasured`.

**Looked at it, not only the tests.** `econ` has no text verb yet (that is T10's `text-load` scene), so the
look was a throwaway test in the mod's own test project that painted the plate, wrote it with `PngEncoder`
and wrote its `TextFrameReport` with `TextFrameReportJson`. The picture reads "WIDGETS" in the tint, inside
the margins, on the plate's background; the report says `glyphsDrawn: 7` (one per character of "Widgets"),
`glyphsPending: 0`, `pagesWaitingForTheGpu: 0`, and the atlas holds 7 glyphs on 1 page at 5.7% used. The
throwaway test and its scratch folder were deleted afterwards.

### Decision: does text need its own shader or texture format in `Economicon.Render`? (T9, 2026-12-14)
**Options:** (a) a text shader and a single-channel coverage texture, the usual way an engine draws SDF or
alpha glyph atlases, which adds a pipeline, a format and a batch key the renderer does not have; (b) reuse
the sprite shader and the RGBA page the renderer already batches, with `TextDrawer` expanding each glyph's
coverage into premultiplied white in every channel so a sprite tint multiplies it to the ink colour.
**Sources:** the experiment is this task's own pixel tests - `Draw_TextFromTheCommittedFont_...` and
`NameplateTests.Paint_AName_ChangesPixelsOnlyInsideTheTextTheLayoutMeasured` both read back exact tinted
pixels inside the laid-out boxes and the background everywhere else, and the 1,000-glyph test shows one draw
call with zero bytes allocated, so option (b) costs neither correctness nor a batch break.
**Chosen:** (b). It adds no shader, no texture format and no pipeline state to `Economicon.Render`, text
batches with sprites that share the page, and a mod reaches text through exactly the sprite path it already
has. Option (a) buys nothing until glyphs need an effect the sprite shader cannot do (an outline, an SDF
scale), and can be added then without changing what `TextDrawer` promises.

### Notes for review added here, with their reasons

- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: the mod's new `Nameplate` and its members. The
  mod is a public-API-analyzed project, so every member it exposes has to be declared; these lines are the
  whole surface this task adds and nothing was removed.
- `tests/Economicon.UI.Rendering.Tests/*.csproj` and `tests/TestMod.Presentation.Tests/*.csproj` link test
  helpers the engine's own test projects already own (`ThreadOfItsOwn`, `TestFonts`, `Pixels`, `PixelBlock`)
  and copy the committed font files beside the tests, rather than duplicating either.
- No test was removed, skipped or loosened here, no analyzer, budget or setting was touched, and no warning
  was suppressed.

### Follow-ups noticed, not done here

- The mod takes its font file as bytes from its caller, so the test owns the file. The pack path
  (`RegisteredFromPacks`) is proven separately by T8's `PackFontTests`; a mod that loads its own font from
  its pack folder would be the fuller demonstration, and costs a pack fixture this goal does not need.
- `Nameplate` paints one line of one size with one font. Nothing in the goal reaches more, and the engine's
  own tests cover wrapping and sizes, so this stays a boundary rather than a gap.
- The fast check went red once in this session on time alone: `On_ASmallTarget_ReportsTheSdlTheBackendTheDeviceAndTheSize` (3.3s) and
  `HoldingTheBoundKey_SubmitsNoMoreCommands_AndTheLaneStaysWhereTheFirstTickLeftIt` (3.5s) crossed the 3 s
  fast-tier limit while the machine was busy, and both were well under it on the next run (GREEN in 32.6s).
  Neither is this task's; both spin up a window or a real tick loop, so they are the two most load-sensitive
  tests in the suite and the likeliest to make a busy run red.

## 2026-12-14 - T10: the `text-load` scene as two `econ bench` scenarios, inside its budget, with baselines

**What was built** (`c2ae2c4`, `0050c7b`, `d37c7a4`, `d2c64e9`, `9701676`, `4520be5`, `758164d`).

`src/Economicon.Cli/TextLoad.cs` with `TextLoad.Scene.cs` and `TextLoad.Text.cs` beside it is the scene the
goal describes: a window-less `App`, a `Renderer`, an `OffscreenTarget` at the asked-for size, a `FontLibrary`
holding two fonts read from the one committed file (body 16 px, heading 24 px) and a `TextDrawer`. Each frame
lays out and draws 20,000 glyphs - 500 rows of a label, a changing count and a unit, plus two headings - and
hands back a `TextFrameReport` beside the frame's own numbers. `PresentationSuite.TextLoad.cs` runs it as
`presentation:text-load` (2560x1440, 60 warm-up and 1,001 measured frames) and `presentation:text-load-refill`
(an atlas sized so the glyphs cannot all fit, so pages refill throughout, and a second font read while
drawing, at frame 160).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 44.5s (build 12.1s, tests (fast) 27.2s,
guard scan 5.2s). Key tests: `TextLoadTests.RunTick_AfterWarmUp_AllocatesNothing` (item 1: the 20,000-glyph
frame into a small offscreen target at 0 bytes under `Allocation.Measure`),
`TextLoadScenarioTests.TextLoadScenario_StartedAndTicked_DrawsTheSceneAtItsOwnSizeAndReportsItsTextBesideTheFrame`,
`TextLoadScenarioTests.BenchJson_OverTheTextScene_CarriesItsTextFieldsUnderTheLastTick` (item 4: the verb's
own `--json` report, parsed back, carrying `lastTick.text`),
`TextLoadScenarioTests.Scenarios_StartedOneAfterAnother_EachGetSdlFromThePassBeforeThem`,
`PresentationSuiteTests.Scenarios_OfThePresentationSuite_AreTheFrameOfInputAndTheTwoTextScenes`,
`GlyphMeasurementsTests` (12 cases over the new per-glyph cache).

**The numbers** (item 3). AMD Ryzen 9 9950X3D (16 cores / 32 threads), 31.1 GB, Windows 11 Pro 10.0.26300,
RTX 3090 on direct3d12, Release build, the run pinned to processors 16-31 as `econ bench` always pins it, the
rasterizer FontStashSharp's StbTrueTypeNext one from T7 (there is no other: `TrueTypeFace` is the only
`IFontFace` the scene can use). Other load: the PC was in ordinary use throughout, which is why six runs were
taken rather than one. Budget: median 2 ms, 99th percentile 6.9 ms, maximum 13.9 ms.

| scenario | median | 99th | maximum | bytes/frame |
|---|---|---|---|---|
| `presentation:text-load` | 1.3247 ms | 2.7075 ms | 3.4730 ms | 0 |
| `presentation:text-load-refill` | 1.7512 ms | 2.6371 ms | 3.2202 ms | reported, not judged |

Both exit 0 and both sit inside every part of the budget, the refill and the second font load included. The
six `--record` runs spread 1.3542-2.0819 ms and 1.7077-1.8032 ms respectively; the one run over the median
budget (2.0819 ms) was taken while the machine was busiest and `--record` refused it, as it refuses any run
outside its own budget. Nothing was loosened and nothing needed parking.

**The baselines** (item 4). `benchmarks/baselines.jsonl` gained one line per scenario, each the median of five
in-budget zero-byte runs as `--record` writes it: `text-load` 1455200 / 2929900 / 4916100 ns and
`text-load-refill` 1788900 / 2814500 / 4431300 ns. Both are first baselines for scenarios this task adds; no
stored baseline was re-recorded.

**Looked at it, not only the tests.** `econ bench presentation --json` in Release: three scenarios, three
passed, none failed. `text-load`'s last frame says `glyphsDrawn: 20000`, `glyphsPending: 0`,
`pagesWaitingForTheGpu: 0`, one atlas page 12.7% used holding 114 glyphs with nothing rasterized that frame.
`text-load-refill`'s says `glyphsDrawn: 6923`, `glyphsPending: 13077`, one page 89.9% used holding 48 glyphs,
48 rasterized that frame, 20,115 evicted and 480 refills over the run - the refill the goal asks for, visibly
happening, with the frame still inside the budget while it does.

### Decision: why the 5.83 ms frame was slow, and where the fix belongs (T10, 2026-12-14)
**Options:** (a) cache the laid-out text in the scene and draw the same glyph list every frame - fastest, and
a lie: it measures the benchmark rather than the engine, and a game's text changes; (b) a caching decorator
over `IFontFace` owned by the frame thread and handed to `TextLayout.Of` - no change to existing types, but
it leaves every other caller (the rasterizing thread, mods, games) paying the full cost, and the engine's own
`GlyphSupply`/`GlyphAtlas` call the face off the frame thread, so one thread's cache would not cover them;
(c) cache inside `TrueTypeFace` itself, where the dense glyph ids already are, made safe for two threads.
**Sources:** an experiment in this session. Removing each per-character call in turn showed `MetricsOf`,
`Kerning` and `GlyphFor` re-reading the font through FontStashSharp cost about 4.8 ms of the 5.83 ms frame.
A `Dictionary` lookup measured 47-67 ns here, the same order as the stb call it would replace, so the cache
had to be arrays and open addressing, not a dictionary. Measured after the change, by a throwaway probe over
a 20,000-glyph frame: kerning 0.3523 ms (17.6 ns a call), metrics 0.1939 ms (9.7 ns a call), 0.54 ms together.
A second probe showed the font's distinct pairs (3,945) all fit the 8,192-entry kerning table with no
displacement, so no tuning was needed.
**Chosen:** (c), as `GlyphMeasurements`: a per-code-point block array for glyph ids, a per-size array of
metrics, and one open-addressed table of kerned pairs per size, published with `Volatile.Write` so a thread
adding a size cannot be seen half-built. Every caller benefits, including mods, and no public API changed.
`Metrics(pixelSize)` is left uncached: 525 calls a frame is about 0.05 ms.

### Notes for review added here, with their reasons

- `.github/workflows/ci.yml`: one path, because the committed font moved out of `testmods/` into the CLI
  project. The architecture test `EngineSources_NameTheStandInModNowhere` is right that a file `econ` ships
  must not come from the stand-in mod's folder; the font now lives in `src/Economicon.Cli/fonts/` and the CI
  step that checks it is there follows it. Nothing else in the workflow changed.
- `tests/Economicon.UI.Tests/GlyphAtlasStatisticsTests.cs:97`: `null!` became `(Stream)null!` at one call.
  Making `Economicon.UI`'s internals visible to its own test project brought an internal overload into scope
  and the untyped `null` became ambiguous (CS0121). The test's behaviour is unchanged.
- `src/Economicon.UI/Economicon.UI.csproj`: `InternalsVisibleTo` for `Economicon.UI.Tests`, so the new
  `GlyphMeasurements` can stay internal and still be tested directly. The alternative was making a cache
  public, which no caller outside the face needs.
- `tests : test removed or renamed: Scenarios_OfThePresentationSuite_AreTheFrameOfInput`: renamed to
  `..._AreTheFrameOfInputAndTheTwoTextScenes` because this task adds the two scenarios it now also asserts.
- No test was skipped or loosened, no analyzer or budget was touched, no warning was suppressed, and no
  stored baseline was re-recorded.

### Follow-ups noticed, not done here

- The scene's row and heading text is built in `TextLoad.Text.cs` and something close to it exists in
  `tests/Economicon.UI.Tests/TextLoadScene.cs` (about 80 lines). Neither can reference the other today (a
  test project and the CLI), so a shared sample-text helper in `Economicon.Testing` would remove the
  duplication whenever a third caller wants it.
- `IFontFace` still says one face may not be called from two threads at once, while the engine's own
  rasterizing path calls `MetricsOf` off the frame thread. `GlyphMeasurements` makes that safe for
  `TrueTypeFace`, so the remark is now stricter than the engine's own use (questions.md, A13).
- `econ bench` has no per-scenario filter, so proving one text scenario in Release means running all three.
  Minutes, not seconds, and only for an agent taking numbers by hand.

## 2026-12-14 - Adversary round 1

**Verdict: FIX FIRST.** Five findings, four of them tied to a *Done when* item the goal does not meet. Run on
branch head `4e38188` by the `adversary` agent in its own worktree; its probe tests stayed there.

Gate at that head in this session: **RED in 997.8s** - `[ok] build 44.8s`, `[FAIL] tests (all) 948.6s`,
`[ok] guard scan 4.4s`. The one failure was
`Economicon.Sim.Tests.PublicationHandoverScaleTests.SequenceLock_AtPublishLoadsSize_MakesItsReaderReadAgain`
(`Is.GreaterThan(0)` saw `-1242257067`), which is not this goal's: the file is untouched on this branch
(`git diff main...HEAD -- tests/Economicon.Sim.Tests/` is empty) and its `ReadsAgain` is a plain `int`
incremented once per spin of a single reader's retry loop, so a long enough spin wraps it negative. It passed
on its own on re-run (`Passed 1, Failed 0, 573 ms`). Logged as a follow-up below, not a task.
The adversary's own `-Full` run on an idle machine was also red, but on this goal's font fuzz test, which is
finding 1.

### The findings, and what was done with each

1. **`TrueTypeFonts.Read` lets a corrupt font throw out of the rasterizer** (bug, `src/Economicon.UI/TrueTypeFonts.cs:46-50`).
   `Directory()` checks only that each table's `offset + length` lands inside the file, so an offset that
   points at the wrong place inside the file passes, and the loader then indexes past its array:
   `IndexOutOfRangeException` from `StbTrueTypeNext.Utility.ttULONG`, or a bare
   `Exception("Could not find 'CFF '")`. `Read`'s contract and goal.md's malformed-font *Done when* item both
   say the only failure is an `InvalidDataException` with a clear message. The engine's own pack path survives
   because `FontLibrary.ReadOne` catches `Exception`, but a module or mod calling the public `Read` does not.
   Evidence: the goal's own `Read_AnyBytesAtAll_GivesAFaceThatRasterizesOrOneClearRefusal` failed in the
   adversary's `-Full` run (`CsCheck_Seed=aL3pj6IaQzE3`), and a deterministic single-byte scan of the
   committed Syncopate font found three crashing changes (byte 70 = 0x00 or 0x01, the third byte of `cmap`'s
   offset; byte 134 = 0x00, the third byte of `glyf`'s). **Task T11.**
2. **A glyph placed by a refill is drawn from the evicted glyphs' texels** (bug,
   `src/Economicon.UI/TextDrawer.cs:132-137`). `Draw` gates only on `!texture.IsReady` and never on
   `texture.IsCarryingAWrite`, so a cleared page whose refill is still in flight is drawn from its stale
   contents. That contradicts `GlyphAtlas.Clear`'s stated invariant (`GlyphAtlas.cs:216-218`) and the T5
   decision record's promise above ("a glyph is never drawn with another glyph's pixels"). The adversary's
   probe drew one glyph while its page was still waiting and found 449 pixels differing from the settled
   glyph. `presentation:text-load-refill` reaches this path about once every two frames (465 refills over
   1,061 frames). **Task T12**, which also carries finding 3.
3. **Nothing tests drawing across a refill** (untested, `src/Economicon.UI/GlyphAtlas.cs:216-218`).
   goal.md:109 asks for a test of what the refill decision promises. Deleting `MarkWritten(page, 0, _pageSize)`
   from `GlyphAtlas.Clear()` - the whole re-send mechanism - left the fast gate green in 65.0s with all 244
   tests passing. Folded into **T12**, whose probe test closes both.
4. **The atlas PNG cannot be asked for from `econ`** (visibility, `src/Economicon.Cli/`). `TextDrawer.WritePages`
   is called only from its own tests; `econ bench presentation --json` always reports `"atlasPages":[]`. Three
   goal.md items need it: :137, :263 and the owner's own check step :324 ("Open the atlas PNG the summary
   names"). goal.md:285 leaves *how* it is requested to agents, and no decision record for it exists; the T4
   entry logged it as a follow-up, which was the wrong call for a *Done when* item. **Task T13.**
5. **No test draws a font that came from a pack, and no test pack holds a real font file** (untested,
   `tests/Economicon.UI.Tests/PackFontTests.cs`). goal.md's data-mod item asks that "layout **and drawing**
   use the replacement", and that the test packs "hold files the rasterizer in use reads: the committed test
   fonts once the FontStashSharp item is in". All eight pack-font tests are layout-only, and the four testpack
   `.ttf` files are still the short strings only the generated test rasterizer reads. **Task T14.**

Beyond the five, goal.md's Gates item asks that the full check be green in `../tradegame-game` built against
this worktree, and nothing in this goal recorded that evidence. The adversary could not run it from its own
worktree. **Task T15.**

### Findings recorded rather than acted on

None of the five is disputed. The adversary's non-blocking notes are either follow-ups below or already
covered: the "`allocatedBytes` beside `bytesAllowed 0`" reporting convention is `EngineSuite`'s, pre-existing
on five scenarios, and goal.md promises 0 bytes per frame only once glyphs are cached; the glyph whose own
fresh rows have not landed yet is drawn from blank padding, which is why T12 must withhold only the write that
followed a *clear*, not every incremental glyph write.

### Follow-ups noticed in review, not done here

- `SequenceLock.ReadsAgain` in `tests/Economicon.Sim.Tests/PublicationHandoverScaleTests.cs:150` is an `int`
  counting spins; under load it wraps negative and fails `Is.GreaterThan(0)`. A pre-existing flake in another
  goal's test, outside this goal's scope.
- `PassBaselinesTests` and `EconsReleaseBuild_*` spawn `dotnet build` with a 00:02:00 limit, and
  `PassBaselinesTests` already takes 1 m 14 s of it idle. Five of them timed out on the adversary's first
  `-Full` run on a loaded machine. The limit wants raising, in the goal that owns those tests.
- The `text-load` bench scene reads its font with `File.ReadAllBytes` and `fonts.Register`, not through a
  content pack, so the measured path is not the one a mod uses.
- `LaidOutTextJson` and `FontLibraryJson` exist but no `econ` verb emits them; laid-out text and the font
  library are visible only inside a bench `lastTick`.
- Nothing guards a page being written by `WritePage` while another thread rasterizes into it (already a T4
  follow-up).
- For the owner's information, the scene scales about linearly and holds its budget well past the approved
  size: at 3x (60,000 glyphs, 6,000 changing) it was median 4.365 ms, 99th percentile 8.369 ms, maximum
  10.863 ms, 0 bytes, 0 hitches.

### The goal's size after round 1

Ten tasks were planned and five were added here, so the goal has grown by half. From now on only a *Done when*
item that is not met earns a new task (workflow doc, *Keep the goal the size it was approved at*); all four of
T11 to T14 are such items, and T15 is the Gates item itself.

The fast gate also went red once in this session on
`Economicon.Quality.Tests.SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` (3.8 s against the
3 s limit for a fast test) while the full gate was still finishing, and was green on the next run. That is the
load sensitivity the T2 entry already logged as a follow-up, in a test this branch only inherited through the
merge from `main`.

## 2026-12-14 - T11: a damaged font refuses at the read, instead of throwing out of the rasterizer

Review finding 1. `TrueTypeFonts.Directory()` checks only that a table lies inside the file
(`offset + length <= file.Length`), so a single changed byte that leaves an offset in range but pointing at
the wrong place passed the check and threw out of FontStashSharp: `IndexOutOfRangeException` from
`StbTrueTypeNext.Utility.ttULONG`, or a bare `Exception("Could not find 'CFF '")`. `FontLibrary.ReadOne`
survived because it catches `Exception`; a module or mod calling the public `Read` did not.

**What changed**

- `src/Economicon.UI/TrueTypeFonts.cs`: `Read` now reads the face through a new `FaceReadFrom`, which wraps
  the loader, the metrics read and a probe read of the not-defined glyph in one `try` and turns anything that
  is not already an `InvalidDataException` into one, keeping the original as the inner exception. The
  exception summary on `Read` says this is the only failure a caller sees, and that a file whose offsets point
  at the wrong place fails at the read and not at the first glyph a frame wants. The rasterizer's own bounds
  checking is untouched (T11's note), and `FontLibrary.ReadOne` and its log line are unchanged (acceptance 4).
- `tests/Economicon.UI.Tests/TrueTypeFontFuzzTests.cs`: a deterministic scan,
  `Read_OneByteOfTheTableDirectoryChanged_GivesAFaceOrOneClearRefusal`, walks every byte of the table
  directory (header plus one record per table, 300 bytes here), tries 0x00, 0x01 and 0xFF at each, and asserts
  that every one of the 900 files either reads and measures or raises `InvalidDataException`. Reading is only
  half of it, so `WhatGoesWrong` measures the face as the fuzz run does.
- `tests/Economicon.UI.Tests/CorruptedFonts.cs`: `TableDirectoryBytes`, how many bytes of a file its table
  directory takes.
- `work/m4-text/questions.md`: assumption A14.

**Evidence**

- Red first: the new scan failed on exactly the three cases the review reported - `byte 70 = 0x00` and
  `byte 70 = 0x01` with `IndexOutOfRangeException`, `byte 134 = 0x00` with `Exception: Could not find 'CFF '`
  (acceptance 1). Green after the fix, 509 ms.
- `dotnet test tests/Economicon.UI.Tests --filter "FullyQualifiedName~TrueTypeFont"`: 20 of 20 passed, 646 ms.
- `Read_AnyBytesAtAll_GivesAFaceThatRasterizesOrOneClearRefusal` passes with `CsCheck_Seed=aL3pj6IaQzE3`
  (476 ms, 2000 cases, 992 faces read) (acceptance 3).
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 62.4s` (acceptance 4). It went red once in between on
  the known load flake, `NoTestFileButTheSampleDataPacksOwn_NamesOne` at 3.8 s against the 3 s fast limit, the
  same test and the same cause already logged at the end of the round 1 entry; green on the next run with no
  change to the tree.
- Looked at it, not only the tests: no `econ` verb loads an arbitrary font file, so a throwaway console project
  in `tmp/t11-refusal` (deleted) called the public `TrueTypeFonts.Read` on the three damaged copies of the
  committed Syncopate font and printed what came back. All three gave
  `InvalidDataException: these bytes are not a font this reader can read: reading its tables failed with ...`,
  naming the original failure. That is the message the summary promises (acceptance 2).

**Decision: a fixed scan, not a fixed seed, makes the fuzz test repeatable (A14)**

Acceptance 3 allows either. A pinned seed was tried first and measured: with `seed:` set and
`CsCheck_Seed=aL3pj6IaQzE3`, two runs read 990 and then 960 of 2000 files as fonts, because CsCheck's `seed`
is "The initial seed to use for the first iteration" and pins only iteration 1. The pin was reverted; the
deterministic scan beside it is the repeatable half and caught all three crashes the review found. It reads
900 files, half a second on an idle PC, so it runs in the slow tier with the fuzz run it accompanies: on a
loaded machine it took 3.7 s and the fast gate holds a fast test to 3 s. Marking it `[Category("Slow")]` is
the tests rule's own route for a test this size, and it still runs in `check.ps1 -Full` and on CI.

**Follow-ups**

- Both font fuzz tests are `[Category("Slow")]`. A quick subset of the scan (the table header's own bytes,
  12 of the 300) would fit the fast tier and still catch a crash of this shape early.
- `Directory()` could reject an offset that points inside another table's bytes, which would refuse these files
  earlier and with a better message. Not needed: the boundary catch already refuses them clearly.

### The load-sensitive quality tests, measured over five gate runs (T11)

The flake logged at the end of round 1 is not one test but a family. While the owner was playing, five fast
gate runs in a row tipped a different mix of the repo-scanning tests over the 3 s limit for a fast test:
`NoTestFileButTheSampleDataPacksOwn_NamesOne` (3.8, 3.4, 3.7 s), `NoFileTheEngineShips_NamesATestPack` (3.3,
3.0 s) and `NoFileTheEngineShips_NamesASampleDataPack` (3.1 s). Each reads every file under `src/` or `tests/`
and looks for pack names in the text, about 800 files a pass, and `TestPackNamesTests.EngineFiles` walks
`src/` with `SearchOption.AllDirectories` and then filters build output out, so it enumerates 1,879 files to
read 788. The same gate was green on the sixth run, in 75.5 s, with nothing changed. They hold on an idle PC
and not on a busy one, which the workflow says a check must not do, but they belong to another goal and this
goal's work never touches them: a follow-up for whoever owns them, who should prune `bin`/`obj` from that walk
and read the tree once for all of these tests rather than once per test.

A seventh run, on the same clean tree two minutes after the green one, tipped two tests from other projects
instead: `TryParse_RulesWrittenFromTheGrammar_AllParseAndPrintBackToTheSameGrouping` (3.4 s) and
`Advance_WithEveryTicksCommandsRejectedAfterWarmUp_AllocatesNothing` (3.1 s), with the build at 92.9 s against
its usual 14 s. So the sensitivity is not confined to the scanning family: with the machine loaded about
sevenfold, any test near a second can cross 3 s, and which one does is chance. The gate's own fast-test limit
is what the owner may want to look at, not these tests one at a time.

## 2026-12-14 - T12: never draw a refilled page before its pixels reach the GPU

**What was built** (`b6479b4c`, `6cd37802`). `GlyphAtlas.Clear` already marked every in-use page written
whole; it now also stamps the page with the refill that cleared it (`_pageRefill`, read back through
`internal int RefillOf(int page)`). `TextDrawer` keeps two arrays beside its pages: `_sendingRefill`, the
refill the page on its way to the GPU will leave it at, set only when the rows taken are the whole page
(`firstRow == 0 && rows == PageSize`) or when the page's texture is first created, and `_landedRefill`,
promoted to it on the sending thread once the renderer says the write it was given has gone. `Draw` and
`Report` go through `MayDrawFrom`: a page is drawable when its texture is ready and `_landedRefill` has caught
up with the atlas's `RefillOf`. A write still on its way is deliberately *not* a reason to hold a glyph back,
so the incremental case keeps drawing in the frame it was placed (acceptance 3).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 67.7s (build 23.1s, tests (fast) 32.9s,
guard scan 11.7s). New fixture `tests/Economicon.UI.Rendering.Tests/TextDrawerRefillTests.cs`:
- `Draw_AcrossARefill_ShowsTheRefilledGlyphAndNotTheGlyphItReplaced` - one letter settled, a second letter
  that cannot fit forces exactly one refill, and the first frame that draws it is compared pixel for pixel
  with the frame where its page has settled. Before the fix: 1,465 of the target's pixels differed (the
  adversary measured 449 on its own probe); after: 0, with the settled frame's 4,096 changed pixels asserted
  so the comparison is between two pictures of a letter and not two empty frames.
- `Draw_AGlyphAddedToAPageTheGpuHas_DrawsItInTheFrameItWasPlaced` - a smaller letter added beside the first,
  on a page the GPU already holds, is drawn (1 drawn, 0 pending) in the frame it was placed while its own rows
  are still on their way (1 page waiting, 0 refills). This is acceptance 3 held apart from the refill case.
The fixture's page is 96 pixels square against a per-frame upload limit of 16,384 bytes (one row of the
largest texture a renderer allows, which is the smallest limit `Renderer` accepts), so a page takes three
frames to reach the GPU, as a real page far larger than the limit does.

**Acceptance 2, measured.** Deleting `MarkWritten(page, 0, _pageSize)` from `GlyphAtlas.Clear()` and
re-running the fixture: `Draw_AcrossARefill_...` fails, `Draw_AGlyphAddedToAPageTheGpuHas_...` still passes.
Without the whole-page re-send the page never reaches its refill, so the letter is withheld for all 64
frames the fixture waits. The re-send is covered. The line was restored with `git checkout --`.

**The numbers.** `econ bench presentation --against 49703197` (the commit before this fix), Release, 12 pairs
of runs a scenario on the same machine under the same load, AMD Ryzen 9 9950X3D, RTX 3090 on direct3d12:
3 scenarios, 3 passed, 0 failed. `presentation:text-load` ratio 0.941 (interval 0.746-1.417, base median
1,158,700 ns, head median 1,089,900 ns); `presentation:text-load-refill` ratio 0.939 (interval 0.843-1.160,
base median 1,510,400 ns, head median 1,418,200 ns). No slowdown: the gate `Draw` gained is two volatile array
reads a glyph and allocates nothing. Single `econ bench presentation` runs on both commits were over the
median budget tonight on the loaded PC (`text-load` 2.92 ms on the unchanged commit, 3.73 ms on another run of
it), which is why the paired `--against` mode is the evidence here and not a single pass; the paired base
medians are inside the 2 ms budget on both commits. `text-load` reported 0 bytes a frame throughout, which is
the zero-byte rule for this path; `text-load-refill` declares `MayAllocate = true` (it rasterizes a thrashing
atlas and reads a font while drawing), so its bytes are reported and judged by no rule, as at T10.

**What the fix costs the refilling scene.** `presentation:text-load-refill` drew 5,215,564 glyphs over 1,061
frames after the fix against 7,788,803 before. The scene refills about every other frame (481-663 refills over
the run) and its page needs four frames at 65,536 bytes a frame to reach the GPU again, so a third of the
glyphs now wait for their page instead of being drawn from the evicted glyphs' pixels. That is the fix doing
what the goal asks: the alternative is wrong pixels on screen.

**Looked at it, not only the tests.** `econ bench presentation --json` in Release on both commits. After the
fix the refilling scene's last frame says `glyphsDrawn: 0`, `glyphsPending: 20000`,
`pagesWaitingForTheGpu: 1`, `refills: 506` - the frame caught mid-handover, holding its glyphs back, which is
the new behaviour visible from the CLI. Before the fix the same frame said `glyphsDrawn: 8242` with
`pagesWaitingForTheGpu: 0` while its page had just been cleared. The cached scene's last frame is unchanged:
`glyphsDrawn: 20000`, `glyphsPending: 0`, `pagesWaitingForTheGpu: 0`, `refills: 0`.

**A test the behaviour change required.** `TextLoadRefillTests.RunTick_WithGlyphsItsAtlasCannotHold_StillDrawsTheOnesItHas`
asserted that the run's *last* frame drew glyphs. With a refilled page held back, whether any one frame draws
depends on where in the handover it falls, so the test now asserts the same property over the run
(`_load.GlyphsDrawn`), which is what "still draws the ones it has" means. Nothing was loosened: the run still
has to draw, and the per-frame claim it replaced was already luck of the loop's last frame.
`TextFrameReport.PagesWaitingForTheGpu`'s documentation was updated for the same reason: a page can now be
waiting while glyphs on it draw, and a cleared page is not drawn from at all.

### Decision: how a frame knows a refilled page has reached the GPU (T12, 2026-12-14)
**Options:** (a) hold back every page carrying a write (`!texture.IsCarryingAWrite` in `Draw`) - one line, and
wrong: a glyph whose own fresh rows are on their way would stall every glyph on its page for the three or four
frames the upload takes, which is what the atlas's per-glyph write exists to avoid (and acceptance 3 forbids
it); (b) `Texture.WritesFinished` alone - does not close the window between `Clear()` and the first `Send`,
where the texture is ready, carries no write and still holds the evicted glyphs' pixels; (c) stamp the page
with the atlas's refill count and compare it against the refill that has landed, promoted only on the thread
that sends pages, after the renderer says the write has gone. **Sources:** experiments in this session.
`TextDrawerRefillTests` measures (a)'s cost directly - it is the second test, which fails under (a) and passes
under (c) - and measures the bug (b) leaves: 1,465 differing pixels before the fix. `econ bench presentation
--against` over 12 pairs a scenario shows (c) costs nothing measurable (ratios 0.941 and 0.939).
**Chosen:** (c). It is the shape the adversary suggested, it needs no new cross-thread signal from the
renderer (the sending thread already reads `IsCarryingAWrite`), and the two integers a page carries are read
on the frame thread through `Volatile`, so the frame never waits and nothing allocates.

**Follow-up noticed** (not a task: nothing in the goal's *Done when* needs it). A page held back after a
refill is invisible for as many frames as its upload takes, so a scene that thrashes its atlas drops a third
of its glyphs a frame. Drawing the glyph from the page's *previous* contents is not an option, but sending the
rows a refilled page's live glyphs occupy before the rest of the page would shorten the gap.

## 2026-12-15 - T13: econ bench --pictures writes the atlas pages and names them

**What changed.** `BenchmarkScenario` gained one public hook, `Action<string>? WritePictures`: the pictures a
scenario can draw of what its latest pass left behind, written into the folder it is handed. `econ bench`
gained `--pictures` with a folder (`BenchOptions`, `Verbs`, usage line), and `ScenarioPictures` asks each
scenario for them right after its pass and before `LastTickJson` is read, so the paths the writing left behind
are in the report the scenario hands out and nothing the writing costs is measured. The text scene answers
through `TextLoad.WriteAtlasPages`, which queues the write as a pass of its own work thread (off the frame
thread, with nothing rasterizing beside it) and then re-reads the drawer's report. `TextLoad`'s report surface
moved to `TextLoad.Report.cs` and the picture plumbing out of `BenchCommand.cs` into `ScenarioPictures.cs`, to
stay under the 400-line file limit.

**Evidence.** `GREEN in 46.4s` (build 21.1s, tests (fast) 21.5s, guard scan 3.8s). Fast:
`Bench_AskedForPictures_HandsEachScenarioAFolderOfItsOwn_BeforeItsReportIsRead`,
`Bench_AskedForPicturesInAFolderThatIsNotThere_ExitsTwo_NamingIt_AndMeasuresNothing`,
`Bench_AgainstACommitTogetherWithPictures_ExitsTwo_AndMeasuresNothing`. Slow, over a real atlas:
`BenchJson_AskedForPictures_WritesEveryAtlasPageAndNamesItUnderTheLastTick`,
`TextLoadScenario_AskedForItsPictures_WritesTheAtlasPagesAndNamesThemInItsReport`
(`dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~TextLoad"` -> 16 passed, 3 s).
A run that does not ask writes nothing and names nothing:
`BenchJson_OverTheTextScene_CarriesItsTextFieldsUnderTheLastTick` now asserts `atlasPages` is empty.

**Looked at (the real CLI).** `dotnet run -c Release --project src/Economicon.Cli -- bench presentation --json
--pictures <a scratch folder>` on the owner's PC (Ryzen 9 9950X3D, allowed processors 16-31, direct3d12, RTX
3090): 3 scenarios, 3 passed. `presentation:text-load` median 1,214,000 ns, p99 1,839,800 ns, max 3,833,800 ns,
0 bytes, and its `lastTick.text.atlasPages` held the absolute path of the page picture under its own folder
(23,230 bytes; atlas 1 page, 114 glyphs cached). `presentation:text-load-refill` median 1,032,800 ns, p99
1,889,500 ns, max 2,270,400 ns, naming its own page picture (11,021 bytes; 480 refills, 18,990 evicted).
`presentation:input-frame`, which draws no picture, named none. All three came in under their baselines
(text-load median -16.6 %, refill median -42.3 %). Both pictures opened as PNGs with the glyphs' coverage in
them.

### Decision: how `econ` is asked for the atlas pages as pictures (T13, 2026-12-15)
**Options:** (a) a new top-level verb that builds a scene and writes its pages - goal.md asks for no new verb,
and it would rasterize a second atlas that no measured run ever saw; (b) write inside the last measured tick -
the tick runs on the frame thread, where `GlyphSupply` refuses to rasterize and `TextDrawer.WritePages` may
not be called, and the cost would land in the measurement; (c) write after `BenchCommand.Run` returns - the
report JSON has been emitted by then, so the paths could not be in it; (d) a hook on `BenchmarkScenario` that
`econ bench` with `--pictures` calls between the pass and the reading of `LastTickJson`.
**Sources:** the engine's own code and an experiment: `GlyphSupply` claims the frame thread's id and throws
when asked to rasterize there (`tests/Economicon.UI.Rendering.Tests/GlyphSupplyTests.cs`); the run above,
whose `allocatedBytes: 0` for `presentation:text-load` shows the writing stays outside what is measured.
**Chosen:** (d). It is the only place where the pictures can hold what the measured pass cached *and* be named
in that pass's own report, it costs a run that does not ask nothing (the hook is not called), and because it
is a hook on the public `BenchmarkScenario` a mod's own scenario can answer `--pictures` the same way the
engine's text scene does. `--pictures` is refused together with `--against` (each build measures in a process
of its own, so both would write over each other) and refuses a folder that is not already there (a mistyped
path should say so, not leave a folder behind).

**Fixed before finishing (found by looking at the real run).** Both text scenarios name their pages alike, so
in one folder the second pass wrote over the first and `presentation:text-load`'s report named a picture of
what the refill scene had cached. Each scenario now gets a folder of its own under the one asked for, nested
as its ID is (pack folder, then name folder), which cannot collide and holds no colon. The test helper
`BaselinesFolder` allows empty folders in its cleanup guard for the same reason, and `AtlasPagesFolder` allows
page pictures in folders under it; both still refuse to delete a folder holding anything else.

**Reasons for the notes for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares the new
`BenchmarkScenario.WritePictures` hook, which is public because a mod's scenario answers `--pictures` through
it. `tests/Economicon.Cli.Tests/BenchJsonReportTests.cs`: its usage-line constant had to grow the new option,
because this task changes what `econ bench` prints for a usage error.

**Follow-up noticed** (not a task): the refill scenario still reports `allocatedBytes` of about 69 MB under
`MayAllocate`; the pictures hook adds nothing to it, but the figure is the refill path's, not the writing's.

## 2026-12-15 - T14: a real font out of a pack is drawn, and the mod's replacement draws instead

Both font test packs now hold a real TrueType file under the font name `real`, and a new drawing test reads
the font out of the packs, lays "Hi" out at 16 px and draws it through `TextDrawer`, asserting the pixels. The
base pack's file is Chewy (Apache-2.0, 41,248 bytes), the mod's is Ultra (Apache-2.0, 52,472 bytes); each pack
folder carries the font's `LICENSE.txt` and a `README.md` with the source URL, the download date and the
file's sha256. Both sit at `fonts/testpack.fonts-base/real.ttf`, so the layered lookup replaces the base
pack's file by ID exactly as it does for the box fonts, and the font under test is `testpack.fonts-base:real`
whichever packs are open.

`tests/Economicon.UI.Rendering.Tests/PackFontDrawingTests.cs` (new, 2 fast tests):
- `Draw_AFontTheBasePackHolds_PutsItsCoverageOnlyInsideTheBoxesItsOwnMetricsMeasured` - the layout is 1 line
  10 px wide, both glyphs draw, coverage appears inside the two glyph boxes, and the whole target changed in
  exactly as many pixels as those two boxes hold together (nothing is drawn outside the metrics' boxes).
- `Draw_AFontAModReplaces_LaysOutAndDrawsWithTheModsFileAndNotTheBasePacks` - with the mod pack after the base
  pack the same text lays out 18 px wide, not 10, the same containment holds, and pixels change past where the
  base pack's font would have ended, so both the layout and the drawing used the replacement's file.

The test project now copies `testmods/packs/**` beside the tests (`LinkBase="testpacks"`), as
`Economicon.UI.Tests` already did, so the drawing test reads the same committed pack files the layout tests
read.

**Evidence.** `dotnet test tests/Economicon.UI.Rendering.Tests --filter "FullyQualifiedName~PackFontDrawing"`
was red first with both tests reporting `file-not-in-pack: Font 'testpack.fonts-base:real' is read from
'fonts/testpack.fonts-base/real.ttf', and no pack in the load order has a file at that path.`, and green once
the two fonts were committed: `Passed! - Failed: 0, Passed: 2`, 137 ms. `pwsh -NoProfile -File
scripts/check.ps1`: GREEN in 45.0s (build 8.5s, fast tests 23.9s, guard scan 12.6s); the notes for review are
unchanged from the start of the session - this task added none.

**Looked at, not only tested.** `econ content file --path fonts/testpack.fonts-base/real.ttf` over the base
pack alone answers `"pack":"testpack.fonts-base","overrides":[]`, and over both packs
`"pack":"testpack.fonts-mod","overrides":["testpack.fonts-base"]`, so the replacement is visible from the CLI.
`econ content validate` over both packs is `"ok":true` with 0 errors, so the licence and readme files beside
the fonts do not upset pack validation. A scratch program off `src/Economicon.UI` printed each font's "Hi" at
16 px as a coverage picture: both are legible letterforms, and the mod's are plainly heavier and wider
(Chewy `width=10 asc=12 desc=4`, Ultra `width=18 asc=13 desc=3`).

### Decision: which real fonts the test packs hold, and where (T14, 2026-12-15)
**Options:** (a) reuse the committed Syncopate for both packs - the two files must differ visibly, so the mod
would need a second font anyway, and a copy of Syncopate's 174 KB would be committed twice; (b) add two new
pack folders holding the real fonts - every new committed pack has to be listed in the hard-coded lists of
`tests/Economicon.Quality.Tests/CommittedPackTests.cs` and `TestPackNamesTests.cs`, so this spends edits in
unrelated tests to say nothing new; (c) put a real font in each of the two existing font packs under a new
font name, leaving the box fonts alone. Font choice, measured in this session with a scratch program over the
Google Fonts Apache-2.0 set, "abc" at 24 px: Syncopate 65, Aclonica 46, Ultra 41, Chewy 27, ComingSoon 25,
Schoolbell 24, Rancho 21, Satisfy 20.
**Sources:** https://github.com/google/fonts/tree/main/apache/chewy and
https://github.com/google/fonts/tree/main/apache/ultra, both opened this session; each `METADATA.pb` names
`license: "APACHE2"` and ships the Apache 2.0 text, and Apache is on the design doc's section 11 list. The
widths above are the engine's own layout, run over each candidate.
**Chosen:** (c), with Chewy in the base pack and Ultra in the mod. The two are the widest-apart pair among the
small files (10 px against 18 px for "Hi" at 16 px, a 1.8x difference no rounding can explain away), they are
41 KB and 52 KB rather than Syncopate's 174 KB, and putting them inside the existing packs means the eight
pack-font tests over the box fonts keep running untouched and no quality test's pack list has to move.

**Reason for the one test file changed.** `tests/Economicon.UI.Tests/PackFontTests.cs`: its class summary said
the packs hold box font files "until a real font rasterizer lands" - the rasterizer has landed and the packs
now hold both kinds, so the sentence names which tests read which. No test or expectation changed.

**Follow-ups noticed** (not tasks): the gamepad and input-state tests read the PC's own controllers, so the
fast check went red the moment the owner plugged a pad in mid-session; they now read only the devices they
plugged in themselves (`fix: read only the pads a test plugged in, not the PC's`, this session). The scratch
folders `tmp/t14-metrics`, `tmp/t14-font-chewy` and `tmp/t14-font-ultra` are git-ignored and can be removed.

## 2026-12-15 - T15: the game repo's full gate is green against this worktree

No code changed: this task is evidence. `pwsh scripts/check.ps1 -Full` was run with its working directory in
`../tradegame-game` and the engine pointed at this worktree through `EngineRoot`, twice:

1. this worktree's gate script, with `$env:EngineRoot =
   'C:/Users/Trenton/source/repos/economicon--m4-text/'`: `GREEN in 14.7s` (build 10.1s, tests (all) 4.5s,
   guard scan 0.2s), exit 0, no notes for review - a fresh Release build of `Economicon.Core` out of this
   worktree.
2. the game repo's own `scripts/check.ps1 -Full` (which forwards to the gate script in the `economicon`
   checkout beside it) with the same `EngineRoot`: `GREEN in 5.3s` (build 1.7s, incremental over the first
   run's output, tests (all) 3.4s, guard scan 0.1s), exit 0.

`git status --short` in `../tradegame-game` is empty after both runs, so no file in that repo changed (the
`bin/` and `obj/` folders the build leaves are git-ignored). The repo was on `main` and clean before the runs.

**The engine really was this worktree.** `dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot
-getItem:ProjectReference` answers `EngineRoot: C:/Users/Trenton/source/repos/economicon--m4-text/`, and both
project references it brings in - the analyzers (through `quality/Economicon.props`) and
`src/Economicon.Core/Economicon.Core.csproj` - resolve under that path. `Economicon.Core.dll` sits in
`src/Game/bin/Release/net10.0/` and `tests/Game.Tests/bin/Release/net10.0/`.

**Machine.** The owner's PC (Ryzen 9 9950X3D, RTX 3090, Windows 11), the owner not playing, no other lane
running; the engine's own fast check in this worktree immediately before was `GREEN in 35.5s` (build 8.6s,
fast tests 22.7s, guard scan 4.0s) with the notes for review unchanged from the start of the session.

**Nothing failed, so no task and no fix.** The game references only `Economicon.Core`, and this branch's
only change there is `BenchmarkScenario.WritePictures` (T13), an addition of two public API lines that nothing
in the game calls; the gate above built that worktree's `Economicon.Core` fresh in Release, so it is this
branch's Core the game was checked against. `quality/Packages.props` changed only
by adding two package versions (`git diff main -- quality/Packages.props` is six added lines: the two
`FontStashSharp` entries and their comment), neither of which `Economicon.Core` references
(`Microsoft.CodeAnalysis.PublicApiAnalyzers` and `Microsoft.Extensions.Logging.Abstractions` are all it has).

**Follow-up for the game repo** (not this goal's, not a task here): `../tradegame-game/Directory.Packages.props:5`
imports the engine's `quality/Packages.props` by walking up to the `economicon` checkout beside the repo
instead of going through `$(EngineRoot)`, so an `EngineRoot` override points the build and the project
reference at a worktree but leaves the central package versions coming from the main checkout. It did not
matter here (the two files differ only by the additive entries above, and the game resolves neither), but a
worktree that changes a version the game does use would be checked against the wrong one. The one-line fix
belongs to whichever goal owns that repo's build wiring; goal.md:186 forbids any change to `tradegame-game`
from here.

## 2026-12-15 - Adversary round 2

**Verdict: SHIP.** No findings. Round 2 re-checked round 1's five findings only (workflow doc: round 2
re-checks round 1). Run on branch head `b894baac` by the `adversary` agent in its own detached probe worktree,
which it removed afterwards; nothing was committed or pushed from it and this worktree stayed clean.

Gate at that head in this session: `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 809.2s**
(`[ok] build 40.8s`, `[ok] tests (all) 763.5s`, `[ok] guard scan 4.8s`), with the notes for review listed in
summary.md's Details.

### The five findings, re-checked

1. **Corrupt font escaping `TrueTypeFonts.Read` (T11) - closed.** The three bytes round 1 found each read or
   raise `InvalidDataException` now. Reverting `FaceReadFrom`'s wrapper to `catch (InvalidDataException)
   { throw; }` makes `Read_OneByteOfTheTableDirectoryChanged_GivesAFaceOrOneClearRefusal` fail in 425 ms,
   naming exactly those three cases, so the committed test protects the fix. The directory-only scan's hole was
   probed wider than the committed test: 40,116 one-byte mutations over the whole 174 KB font (stride 13,
   0x00/0x01/0xFF), each read *and* measured (`Metrics`, then `GlyphFor`/`MetricsOf`/`Kerning`/`Rasterize` over
   six code points) - `wrong 0`. The *Done when* item is met beyond the committed coverage.
2. **A refilled page drawn from the evicted glyphs' texels (T12) - closed.** `TextDrawerRefillTests` passes
   2 of 2 in 203 ms; reverting `TextDrawer.MayDrawFrom` to the `IsReady`-only gate reproduces round 1's bug and
   the new test catches it (1,465 differing pixels). The incremental case still draws rather than withholding:
   a glyph added to a page the GPU already has is drawn in the frame it was placed.
3. **Nothing tested drawing across a refill (T12) - closed.** Round 1's exact mutation (deleting
   `MarkWritten(page, 0, _pageSize)` from `GlyphAtlas.Clear()`), which left 244 tests green in round 1, now
   fails `Draw_AcrossARefill_...`: it never settles.
4. **The atlas PNG unreachable from `econ` (T13) - closed.** The adversary ran it:
   `dotnet run -c Release --project src/Economicon.Cli -- bench presentation --json --pictures <folder>` wrote
   `presentation/text-load/atlas-page-0.png` (23,230 B) and `presentation/text-load-refill/atlas-page-0.png`
   (11,364 B), `lastTick.text.atlasPages` carried the absolute path per scenario, and the first PNG opens as
   real Syncopate letterforms.
5. **No pack-font drawing test, no real font in a test pack (T14) - closed.** `PackFontDrawingTests` passes
   2 of 2 in 148 ms through `PackSet.Open` + `FontLibrary.RegisterFromPacks` + `TrueTypeFonts.Read`; both pack
   files are real TrueType (`00 01 00 00`, 41,248 B and 52,472 B). Copying the base pack's font over the mod
   pack's breaks the mod-replacement test, so the layered lookup is really exercised.

**Gates item (T15) - evidence judged real and sufficient, read rather than re-run** (re-running writes build
output into `../tradegame-game`, outside a probe worktree). Every checkable claim held read-only: the game's
`Directory.Build.props` resolves and documents `EngineRoot`, `src/Game/Game.csproj` references only
`Economicon.Core`, that repo's `check.ps1` forwards to the engine checkout's gate, its tree is clean at
`89dfc51`, and the recorded `Directory.Packages.props:5` follow-up is accurate. Its one wrong sentence (that
this branch does not touch `Economicon.Core`) is corrected in the T15 entry above: the branch adds
`BenchmarkScenario.WritePictures`, and the gate built that worktree's Core fresh in Release, so the evidence
stands.

### Non-blocking notes from round 2

- Both font-corruption fuzz tests are `[Category("Slow")]` (assumption A14), so the fast gate does not cover
  the refusal path; CI and `-Full` do.
- Every "Notes for review" line has a reason in progress.md and none hides a failure (the adversary checked
  each).
- The T12 fix costs the refilling scene about a third of its drawn glyphs in the one handover frame
  (`glyphsDrawn 0, glyphsPending 20000` at the exact mid-handover frame): the recorded, intended behaviour.
- Under the owner's gaming load the fast gate's 3 s per-test cap trips on tests that take 0.1 s alone
  (`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` at 4.7 s,
  `PackFontTests.RegisterFromPacks_AFontAModAddsUnderItsOwnId_LaysOutWithTheModsFile` at 4.7 s, both 150 ms or
  less on their own). Pre-existing gate design, already a T2 follow-up; it means the fast gate is not reliable
  while he plays.
- The adversary's three `econ bench presentation --json` runs of `text-load` came in over budget (median 4.03,
  3.32, 3.20 ms against 2 ms), every one with Elden Ring on the same RTX 3090 the scenario renders on and
  another lane running tests. goal.md's *Provisional budgets* rule re-measures a miss taken while the owner
  plays; T10's own six recorded runs pass (`presentation:text-load` median 1.3247 ms, 99th 2.7075 ms, maximum
  3.4730 ms; the refill scenario 1.7512 / 2.6371 / 3.2202 ms), and
  `allocatedBytes` was 0 in every run including the adversary's. A quiet re-run was not possible in this
  session either: the owner was playing throughout it (`eldenring` used 35.2 CPU seconds over 10 s of wall
  clock while this was written, on the same GPU the scenario renders on). Rather than record a number taken
  under that load, the summary asks the owner to run the one command himself once he is not playing. No task:
  the budget is provisional by goal.md's own rule and its quiet measurement already passes.

### Follow-up noticed at finish: a sixth test still reads the PC's own pad

The fast check the stop gate runs at the end of this session went red once on
`InputBindingTests.Action_BoundToAGamepadAxisThatIsMoved_ReadsHowFarItIsPushed`: it pushed its injected pad's
left stick to -1 and read 1, exactly full travel the other way. `InputBindings.ReadInto` resolves an axis
binding over every pad in the frame's state and keeps the furthest pushed, so the owner's real controller,
held hard right in his game, answered for the action. The test passed on its own immediately afterwards
(`dotnet test --filter Action_BoundToAGamepadAxisThatIsMoved`: 1 passed, 111 ms), and the full gate that this
goal finished on was green over the whole suite.

`fix: read only the pads a test plugged in, not the PC's` (this session, earlier) fixed the five tests of
`GamepadInputTests` and `InputStateJsonTests` that counted pads; this one cannot be fixed the same way,
because it asserts on a value that `InputBindings.Resolve` merges across pads before the test can see it. The
options are a test-side way to keep real devices out of the fixture's SDL (hints or environment variables per
Windows backend - fragile, platform-specific, and only verifiable while the owner happens to be pushing a
stick) or a seam that resolves bindings from one device. The second is how the engine behaves for players
(local co-op, who drives a bound action), so it is the owner's call, not this goal's: recorded as a follow-up
for the input goal, not a task here. Nothing in m4-text's *Done when* reaches it.
