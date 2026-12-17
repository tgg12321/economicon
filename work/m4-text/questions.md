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

**Answer:** Option 1, the recommended one (owner, 2026-12-11): `FontStashSharp.Base` 1.3.1 plus
`FontStashSharp.Rasterizers.StbTrueTypeNext` 1.3.1 (bringing `StbTrueTypeNext` 1.0.3). Nothing else from
the library.

## A1 (T3, 2026-12-11): Text can be laid out from 1 pixel tall up to 512, and no larger
**Question:** What range of pixel sizes may text be laid out at, and what happens outside it?
**Options:** No limit, and trust the caller; or a stated range, checked on every call.

An unbounded size is not harmless here. A glyph's coverage bitmap grows with the square of the size, and the
atlas (T4) has to fit a glyph in one page: at 512 pixels the face's own arithmetic gives a box of at most
512x512, which is 256 KB of coverage and still fits a 1024-pixel page beside other glyphs, while 2,048 would
need a page of its own. No font library offers a limit to copy: `stbtt_ScaleForPixelHeight` takes any
`float`, and `FontStashSharp.Base`'s `IFontSource.GetMetricsForSize(float fontSize, ...)` the same
(`tmp/t1-src-fss-base-1.3.1/src/FontStashSharp.Base/IFontLoader.cs`), so both would happily be asked for a
size that cannot be stored.

**Chosen:** 1 to 512 inclusive, as the public constant `TextLayout.LargestPixelSize`, with an
`ArgumentOutOfRangeException` naming the size and the bound outside it. 512 is about five times the largest
size any game UI draws text at, and it is the largest glyph a 1024-pixel atlas page can hold with room for
company. It is a constant and not a number passed in because it is the documented range of an argument to an
engine call, not a tunable of the text system: the atlas page size, the page count, the per-frame rasterizing
limit and the font data limit are the numbers goal.md says whoever builds the text system passes in, and they
stay that way (T4 to T6).

**To change it later:** one constant and the two test cases that pin it. Raising it needs the atlas to say a
page is at least as large as the biggest glyph, which is a check T4 adds anyway.

## A2 (T3, 2026-12-11): A tab or any other control character draws the font's missing-glyph box
**Question:** What does a control character that is not a line break lay out as?
**Options:** goal.md's own default - the missing glyph, counted; or silently dropped; or given a behaviour of
its own (a tab advancing to the next tab stop, for instance).

**Chosen:** the default. A control character is not special-cased anywhere: layout hands its code point to
`IFontFace.GlyphFor`, which returns the face's missing glyph for any code point it has no glyph for, and the
missing glyph is counted in `LaidOutText.MissingGlyphCount` like any other. So a tab, a `NUL`, a `BEL` and a
`DEL` all draw the face's `.notdef` box and all show up in the count. Dropping them silently would hide a bug
in whatever produced the text; a tab stop is a layout feature nothing in M4 asks for, and the wrapping
decision record in progress.md says what it would take.

**To change it later:** a tab stop would be a parameter of the layout call and a branch in `TextPen.Place`
beside the one for a space. Nothing else would move, because no code anywhere reads a character and decides
it is a control character.

## A3 (T3, 2026-12-11): The caller's glyph buffer holds only glyphs there is something to draw
**Question:** What does the caller's glyph buffer hold, how is it sized, and what happens when it is too
small?
**Options:** One entry per code point, so the buffer is sized by the text's length and the entries line up
with the characters; or only the glyphs that have coverage to draw, so the buffer is what a renderer walks.

**Chosen:** only the glyphs with coverage. A space has an empty box and nothing to draw, so it takes no entry,
and neither does any other glyph a face reports as empty. The scene the goal is held to is 20,000 glyphs on
screen (goal.md, *Performance*), and text has a space between every two words, so the
one-entry-per-code-point shape would make the buffer the drawing task walks longer than the work in it and
make every reader of it skip entries; `LaidOutText.GlyphCount` is instead exactly the number of quads T9 has
to build. The cost is that an entry no
longer tells you which character it came from, which nothing in this goal needs (text selection and the caret
are M5's text entry, out of scope).

A buffer too small throws an `ArgumentException` naming the buffer's length, the characters laid out so far
and the text's length, and the documentation states the rule that makes it impossible to hit: a buffer as long
as the text in characters is always enough, because every glyph takes at least one character. The buffer's
contents after that exception are not defined, which is said in no documentation because the call gives no
result to use them with.

**To change it later:** the entries a caller gets would gain the code-point index, which is a field on
`LaidOutGlyph` and one line in `TextPen`. The empty glyphs would be a separate decision, and the drawing task
would have to skip them.

## A4 (T4, 2026-12-11): Text sizes over 64 pixels snap to one of 64 steps per doubling

**Question:** What size does the atlas rasterize and keep a glyph at when someone asks for a pixel size?

**Options:** the exact size asked for, which is what FontStashSharp does (it keys fonts by the float's own
bits) and which rasterizes a fresh set of glyphs for every distinct size a run passes through; a tenth of a
pixel, fontstash's key; a fixed step of 2 or 4 pixels, whose error is a larger fraction at the small sizes
where legibility matters most; or a step that doubles as the size doubles, so the error stays a bounded
fraction of the size. The sources are in progress.md's decision record for T4.

**Chosen:** a step that doubles with the size, 64 steps between one size and twice it. Every whole size up to
64 pixels is kept exactly, which is nearly all text on screen; above that the size kept is never more than a
sixty-fourth away from the size asked for, so a label zooming from 64 to 512 pixels rasterizes about 60 sets
of glyphs instead of 448. The rounding is public (`GlyphAtlas.PixelSizeFor`) and the caller lays text out at
the size it returns, so the metrics a layout used and the glyph the atlas holds are always the same size and
nothing is ever drawn at a size its layout did not measure.

**To change it later:** one expression in `PixelSizeFor` and the sizes its test cases pin. Making the steps
finer costs atlas room and rasterizing time; making them coarser is visible as text snapping between sizes
while it is animated. Callers are unaffected either way, because they already ask `PixelSizeFor` what size to
lay out at.

## A5 (T4, 2026-12-11): Which font a cached glyph belongs to is a number the caller chooses

**Question:** How does the atlas tell one font's glyphs from another's?

**Options:** the atlas keeps a registry of fonts and the caller hands in an ID it registered; or the atlas
takes a number that means whatever the caller means by it, and the caller hands in the matching face on the
call that may rasterize.

**Chosen:** the number is the caller's, and the face comes with it. Registering fonts by ID, loading them and
keeping the ID-to-face pairing is the next task's job (plan.json T6), and building half of it here would mean
writing it twice. The cost until then is that nothing stops a caller passing one font's number with another
font's face, which would cache the second font's glyph under the first font's number.

**To change it later:** the registry T6 builds becomes the only place the pair is held, and the atlas's two
calls take the ID alone and ask the registry for the face. That is a change to the two signatures and their
callers, no change to the cache, the packing or the pages.

## A6 (T5, 2026-12-11): Whoever builds the text system gives the rasterizing a thread to run on

**Question:** Where does the thread that rasterizes glyphs come from: does the engine's atlas start one of
its own, or does the caller run the rasterizing on a thread it chooses?

**Options:** the atlas owns a thread and starts it when it is built, the way the engine's log writer owns the
thread that writes to the file, so text works with nothing else wired up; or the atlas offers one call that
does one frame's worth of rasterizing and the caller runs it wherever it likes, which the engine's own job
threads already give it. A third way, the engine's job scheduler, was rejected on reading it: its runs are
fork-join and the caller waits for them to finish, which is the one thing a frame must never do.

**Chosen:** the caller's thread, and the atlas refuses to rasterize on the thread that draws the frames. The
promise the design makes - heavy one-off work never runs inside a frame - then holds by construction instead
of by convention, and a game that already has worker threads does not get a thread it did not ask for. It
also makes every test exact rather than a race: a test runs a frame, rasterizes on a thread of its own,
joins it and knows what the frame saw. Until the text system is built (plan.json T6 and T9), nothing in the
engine runs that call, so text appears only for a caller that runs it.

**To change it later:** the atlas would start and stop a thread of its own, which makes it something that
has to be disposed, and every test would have to wait for that thread instead of driving it.

## A7 (T6, 2026-12-11): A glyph is asked for by its font's number, and the engine holds the face

**Question:** now that fonts are registered, does the per-frame call still take the face beside the font
number (A5), or does it take the number alone and ask the library for the face?

**Options:** keep the face parameter, which costs nothing per glyph because the caller already has the face
for the layout; or take the number alone, which costs one array read a glyph and makes it impossible to pass
one font's number with another font's face.

**Chosen:** the number alone, as A5 said T6 would. The pairing of a number and a face now lives in exactly
one place, so the bug A5 left open - caching one font's glyph under another font's number, which the refill
run's second font would have reached - cannot be written. Measured cost: the whole frame of 20,000 glyphs
takes 0.39 ms, 19.7 ns a glyph, so the extra read is inside the noise. It also means a glyph of a font that
is still loading counts as pending in the same number as a glyph nothing has rasterized yet, which is what a
frame report wants to show.

**To change it later:** the face goes back on the call and the library keeps only the ID-to-number mapping;
the cache, the packing and the pages are untouched either way.

## A8 (T6, 2026-12-11): A font too large is refused at once, a font the rasterizer cannot read is logged

**Question:** a pack can hand over bytes that are not a font. Where does that fail, and how loudly?

**Options:** both failures throw, so nothing is ever ignored; both are logged and the font is left
undrawable, so one bad font never stops a game starting; or one each.

**Chosen:** one each, on where the caller still knows what to blame. A file that is empty or over the limit
is refused by `Register`, which throws naming the font ID - the caller is the pack loader and still knows the
pack and the file, which is what a bad mod has to be told. A file the rasterizer rejects is found by `Load`,
on a thread of its own with no caller to tell and a frame running beside it; that throws nothing, logs at
error level with the ID and the rasterizer's own reason, leaves the font unreadable, and goes on to the next
font, so one damaged font cannot keep the others from being read. Either way the font's state is in the
fonts JSON, so an agent can see it without reading the log.

**To change it later:** making `Load` throw instead would mean deciding what a half-read library is and what
the thread that called it should do with a font error; making `Register` log instead would lose the pack and
file in the message.

## A9 (T8, 2026-12-11): A font is the file named after it in the fonts folder of the pack that names it

**Question:** which file in a pack does a font's name stand for, and how does a mod replace that font?

**Options:** the name stands for a file whose extension the engine fixes, and a later pack replaces the font
by holding the same file (the way the largest modding ecosystem's resource packs work); or the name stands
for any file with that name whatever its extension, so an author may ship either font format under it.

**Chosen:** the first. A font called `base:body` is the file named `body` in the fonts folder of the pack
`base`, under the common font extension, and a mod replaces it by holding a file at that same place, or adds
a font of its own by holding one under its own pack's folder. One place per font means replacing works
whatever the file inside is, and the engine reads a font file's contents rather than trusting its name, so a
font saved in the other common format still works where it is put. The cost is that an author with the other
format renames the file.

**To change it later:** accepting a second extension needs the packs to be compared for which one loads
later, a small addition to the content loading; no font already in a pack would move.

## A10 (T7, 2026-12-11): A damaged font is refused when it is opened, not while a letter is drawn

**Question:** the font reader fails in its own ways on a damaged file. Where should that become our error?

**Options:** let the reader fail where it will and wrap every call site, which would mean catching every kind
of failure there is and finding out a font is broken in the middle of a frame; or check the file's own table
of contents before the reader sees it, so a bad file is refused at the moment it is handed over.

**Chosen:** the second. Opening a font checks that every part the file claims lies inside the file, that its
head numbers are sane, that the parts the reader needs are all there, and that it holds at least one letter;
and the one remaining way the reader can fail is turned into the same single error. A font that comes out of
a player's mod is refused at load, with the font, the pack and the file named, which is what a bad mod has to
be told; nothing can fail later while the game is drawing. A fuzz run over two thousand damaged copies gives
either that one error or a letter that draws, and nothing else.

**To change it later:** the checks live in one place, so accepting a kind of font file we do not draw today
means adding to that list; no caller changes.

## A11 (T7, 2026-12-11): The build games ship as is checked by drawing the same letters twice

**Question:** how do we know the font reader survives the build games ship as, and draws the same letters?

**Options:** a new small program whose letters are recorded in a file we compare against, which pins the
pixels exactly but records them on this PC and compares them on a different kind of machine, so a fair
difference between the two would read as a failure only the owner could clear; or extend the measuring
program that is already built both ways on every push, and compare its two builds of the same code against
each other.

**Chosen:** the second. The program prints every letter's numbers and a checksum of its pixels and fails if
any letter drew nothing, and the two builds must print the same bytes. On this PC the build games ship as
came out with no warnings at all and the two runs matched to the byte; the same comparison now runs on every
push.

**To change it later:** nothing else depends on it; a recorded file could be added beside the comparison if
we ever want the exact pixels pinned per machine.

## A12 (T10, 2026-12-14): The measuring run reports the frame's numbers and the text's together

**Question:** the measuring run hands back one block of numbers per frame; should the text's own counts go
inside the frame's block, beside it, or in a block of their own?

**Options:** fold the text counts into the frame's block, which reads as one flat list but mixes two things
that are measured by different parts of the engine and would collide the moment both count something with the
same name; or keep the frame's block as it is and put the text's counts beside it under their own name, so a
reader of the measuring run's output sees `frame` and `text` side by side and anything that reads one is
unaffected by the other.

**Chosen:** beside it. The last frame of a text run reports both, each under its own name, and a reader asks
for whichever it wants. The frame's block is untouched, so everything that already reads it keeps working.

**To change it later:** the shape is produced in one place and read by one test, so flattening it would be a
small change; anything already reading the output would have to follow.

## A13 (T10, 2026-12-14): One font may be measured from two threads at once, and now is

**Question:** the font reader says a font must not be used from two threads at the same time, but the engine
itself asks a font for a letter's size on the drawing thread and on the background thread that prepares
letters. Which is right?

**Options:** make the drawing side keep its own copy of each font, which doubles the memory a font costs and
means two answers that must agree; or let one font answer size questions from both threads safely, which is
what the engine already does, and make that true rather than forbidden.

**Chosen:** the second. The remembered measurements added in this task are built so two threads may read and
add at the same time without seeing anything half-built, and the measuring run exercises exactly that - the
background thread prepares letters for 1,001 frames while the drawing thread lays them out. The reader's
written note is now stricter than what the engine does; nothing is wrong, but the note should be relaxed when
the font reader is next touched.

**To change it later:** nothing depends on the stricter reading. Relaxing the note is a wording change; going
the other way would mean a font per thread and the memory that costs.

## A14 (T11, 2026-12-14): The random font test is made repeatable by a fixed scan beside it, not a fixed seed

**Question:** the random run over broken font files draws a fresh set of files on every run, so a run that
finds a crash cannot be repeated. The review asked for it to be made repeatable, either by fixing the number
the random files are drawn from or by putting a fixed set of files beside it. Which?

**Options:** fix the number the run starts from, which looks like the smaller change; or add a fixed set of
broken files that is the same on every machine and every run, and leave the random run to cover new ground.

**Chosen:** the second, because the first does not work. The number only fixes the first file of a run: with
the same number set, two runs read 990 and then 960 of the files as fonts, so the rest of the run is drawn
fresh either way (measured in this session). The fixed set walks every byte a reader follows to find a table
in the font the tests ship with, three values each, and it caught all three crashes the review reported. It
reads 900 files in half a second on an idle PC, and runs with the longer tests, so a crash of this kind cannot
reach the owner again.

**To change it later:** nothing depends on it. The random run is untouched and still covers whole files,
files cut short and single bytes anywhere; dropping the fixed set would only give back half a second.

## A15 (T14, 2026-12-15): The real test fonts go inside the two font packs that are already committed

**Question:** the drawing test needs a real font that comes out of a pack and a second, visibly different one
that a mod puts in its place. Where do those two files live?

**Options:** copy the font already committed for the other tests into both packs, which is 174 KB twice over
and gives two files that measure the same, so nothing would prove the replacement was used; add two new packs,
which means editing two unrelated tests that each hold a written list of every committed pack; or add one real
font to each of the two font packs that are already there, under a new font name, leaving their existing files
alone.

**Chosen:** the third. Two free fonts under a licence the design list allows were measured against each other
and the pair that differs most was picked: the same two letters come out 10 wide from the base pack's font and
18 wide from the mod's, which no rounding could explain away. Each font sits beside its own licence and a note
saying where it came from, the day it was downloaded and a fingerprint of the file. The eight older pack tests
keep reading the cheap stand-in files and did not change.

**To change it later:** swapping either font means re-measuring two widths in one test file. Nothing else
depends on which fonts they are.
