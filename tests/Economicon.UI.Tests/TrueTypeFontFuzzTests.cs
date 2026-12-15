// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A font file comes from a mod or a player's folder, so it is untrusted input (design section 8): whatever
/// its bytes are, the reader either refuses the file or gives a face whose glyphs can be measured and
/// rasterized. Never another exception, and never a case that does not finish.
/// <para>
/// The fuzz run covers fresh ground every run: CsCheck's seed pins only the first iteration, so the same
/// seed gave 990 and then 960 readable files over two runs (progress.md, T11). The scan beside it is the
/// repeatable half, and the one that holds a fix a run has found.
/// </para>
/// </summary>
public class TrueTypeFontFuzzTests
{
    private const int Cases = 2_000;
    private const int PixelSize = 16;

    /// <summary>The largest glyph box this test rasterizes, so a broken font cannot ask for a huge buffer.</summary>
    private const int LargestBoxSide = 512;

    private static readonly byte[] Valid = TestFonts.Syncopate();

    // The whole run takes about half a second now that a face remembers what it measured (progress.md,
    // T10), so this is a watchdog against a case that has stopped, not a budget: it has room to spare.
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

    /// <summary>
    /// The values a byte of the directory is tried with: zero and one, which point a table's offset at the
    /// front of the file, where the bytes are there and are not that table; and 0xFF, which points it past
    /// the end. All three crashing changes found at the goal's review were a zero or a one in the third
    /// byte of an offset (work/m4-text/progress.md, 2026-12-14).
    /// </summary>
    private static readonly byte[] TellingValues = [0x00, 0x01, 0xFF];

    /// <summary>
    /// The deterministic half of the same invariant: the same cases on every machine and every run, over
    /// the bytes a reader follows to find a table, which is where a damaged font sends it reading at the
    /// wrong place inside a file that is whole.
    ///
    /// <para>
    /// It reads 900 files, half a second on an idle PC but 3.7 s on a loaded one, so it sits in the slow tier
    /// beside the fuzz run rather than flaking against the 3 s limit on a fast test (progress.md, T11).
    /// </para>
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Read_OneByteOfTheTableDirectoryChanged_GivesAFaceOrOneClearRefusal()
    {
        var directory = CorruptedFonts.TableDirectoryBytes(Valid);
        var wrong = new List<string>();
        for (var at = 0; at < directory; at++)
        {
            foreach (var value in TellingValues)
            {
                if (WhatGoesWrong(CorruptedFonts.WithByteChanged(Valid, at, value)) is { } failure)
                {
                    wrong.Add($"byte {at} = 0x{value:X2}: {failure}");
                }
            }
        }

        Assert.That(wrong, Is.Empty, $"over {directory} bytes of the table directory");
    }

    /// <summary>
    /// What a file did other than read or refuse, or null when it did one of those. Reading a face is only
    /// half of it: the reads a face makes are the other half, so this measures the face as the fuzz run does.
    /// </summary>
    private static string? WhatGoesWrong(byte[] file)
    {
        try
        {
            Measure(TrueTypeFonts.Read(file));
            return null;
        }
        catch (InvalidDataException)
        {
            // The one refusal the interface allows.
            return null;
        }
        catch (Exception threw)
        {
            return $"{threw.GetType().Name}: {threw.Message}";
        }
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
