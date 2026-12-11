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
