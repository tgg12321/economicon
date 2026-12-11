// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A font file comes from a mod or a player's folder, so it is untrusted input (design section 8): whatever
/// its bytes are, the reader either refuses the file or gives a face whose glyphs can be measured and
/// rasterized. Never another exception, and never a case that does not finish.
/// </summary>
public class TrueTypeFontFuzzTests
{
    private const int Cases = 2_000;
    private const int PixelSize = 16;

    /// <summary>The largest glyph box this test rasterizes, so a broken font cannot ask for a huge buffer.</summary>
    private const int LargestBoxSide = 512;

    private static readonly byte[] Valid = TestFonts.Syncopate();

    // Nearly a minute of the run is the reader parsing the file again for each case, so this is a watchdog
    // against a case that has stopped, not a budget: a build runner may be several times slower.
    private static readonly TimeSpan WholeRun = TimeSpan.FromMinutes(10);

    private static int _casesRun;
    private static int _facesRead;

    private static readonly Gen<byte[]> Inputs = Gen.OneOf(
        Gen.Byte.Array[0, 64],
        Gen.Int[0, Valid.Length].Select(length => CorruptedFonts.Truncated(Valid, length)),
        Gen.Select(Gen.Int[0, Valid.Length - 1], Gen.Byte, (at, value) => CorruptedFonts.WithByteChanged(Valid, at, value)),
        Gen.Select(Gen.Int[0, 4096], Gen.Byte, (at, value) => CorruptedFonts.WithByteChanged(Valid, at, value)));

    [Test]
    [Category("Slow")]
    public void Read_AnyBytesAtAll_GivesAFaceThatRasterizesOrOneClearRefusal()
    {
        _casesRun = 0;
        _facesRead = 0;

        var run = Task.Run(() => Check.Sample(Inputs, ReadAndDraw, iter: Cases, threads: 1));
        if (!run.Wait(WholeRun))
        {
            Assert.Fail($"the fuzz run did not finish in {WholeRun}; one case is not making progress");
        }

        run.GetAwaiter().GetResult();
        Assert.That(_casesRun, Is.AtLeast(Cases), "the fuzz target must drive the reader with every case asked for");
        TestContext.Out.WriteLine($"cases run {_casesRun}, faces read {_facesRead}");

        // A generator that stopped reaching a readable font would leave every check on a face untested while
        // still passing.
        Assert.That(_facesRead, Is.AtLeast(100), "the fuzz target must reach files the reader accepts");
    }

    private static void ReadAndDraw(byte[] file)
    {
        _casesRun++;
        IFontFace face;
        try
        {
            face = TrueTypeFonts.Read(file);
        }
        catch (InvalidDataException)
        {
            // The one refusal the interface allows: these bytes are not a font this reader can read.
            return;
        }

        _facesRead++;
        try
        {
            Measure(face);
        }
        catch (InvalidDataException)
        {
            // A face whose tables go wrong deeper in says so the same way, at the glyph that reads them.
        }
    }

    private static void Measure(IFontFace face)
    {
        var metrics = face.Metrics(PixelSize);
        Assert.That(metrics.Ascent + metrics.Descent, Is.GreaterThan(0));

        var glyph = face.GlyphFor('A');
        var box = face.MetricsOf(glyph, PixelSize);
        Assert.That(box.Width, Is.AtLeast(0));
        Assert.That(box.Height, Is.AtLeast(0));

        // Half a box - a side of no width and a side with one - is nothing an atlas can place.
        Assert.That(box.Width == 0, Is.EqualTo(box.Height == 0), $"{box.Width} by {box.Height}");
        _ = face.Kerning(glyph, face.GlyphFor('T'), PixelSize);
        if (box.Width is 0 or > LargestBoxSide || box.Height is 0 or > LargestBoxSide)
        {
            return;
        }

        var coverage = new byte[box.Width * box.Height];
        face.Rasterize(glyph, PixelSize, coverage, box.Width);
    }
}
