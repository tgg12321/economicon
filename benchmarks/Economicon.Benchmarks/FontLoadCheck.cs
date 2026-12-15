// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Economicon.UI;

namespace Economicon.Benchmarks;

/// <summary>
/// Reads a real TrueType font through the engine's own reader and draws a sample of its glyphs, printing each
/// glyph's numbers and the checksum of its coverage, and nothing else, on standard output. CI's NativeAOT job
/// runs this in the native build and in the regular one and holds the two outputs to the same bytes: that is
/// how the rasterizer the published binary carries is shown to draw what the regular runtime draws, and how a
/// trimmed-away reader would be caught. No time is measured: a shared runner's times differ run to run.
/// </summary>
public static class FontLoadCheck
{
    /// <summary>
    /// The letters the check draws. Every one of them has ink in a text font, and A before T is a pair a
    /// text font kerns, so the kerning the two builds are compared on is not a column of zeroes.
    /// </summary>
    public const string Sample = "EconomiconAT";

    /// <summary>The size the sample is drawn at: big enough that a letter covers hundreds of pixels.</summary>
    private const int PixelSize = 32;

    // Exit codes, design section 9.
    private const int Ok = 0;
    private const int Failed = 1;

    /// <summary>
    /// Draws the sample from the font file at <paramref name="file"/>, the glyph lines on
    /// <paramref name="output"/> and what the run did on <paramref name="error"/>. A file that is no font
    /// this reader can read ends the run with the reader's own refusal; a letter that drew nothing is the
    /// exit code.
    /// </summary>
    public static int Run(string file, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        var bytes = File.ReadAllBytes(file);
        var face = TrueTypeFonts.Read(bytes);
        var metrics = face.Metrics(PixelSize);
        Say(output, $"face {bytes.Length} B at {PixelSize} px: ascent {metrics.Ascent}, descent {metrics.Descent}, line gap {metrics.LineGap}");

        var drawn = 0;
        var previous = face.MissingGlyph;
        foreach (var letter in Sample)
        {
            var glyph = face.GlyphFor(letter);
            var box = face.MetricsOf(glyph, PixelSize);
            var kerning = face.Kerning(previous, glyph, PixelSize);
            var coverage = new byte[box.Width * box.Height];
            face.Rasterize(glyph, PixelSize, coverage, box.Width);
            var ink = InkIn(coverage);
            Say(output, $"U+{(int)letter:X4} glyph {glyph}: advance {box.Advance}, kerning {kerning}, box {box.Left},{box.Top} {box.Width}x{box.Height}, ink {ink} of {coverage.Length}, sha256 {Convert.ToHexStringLower(SHA256.HashData(coverage))}");
            if (ink > 0)
            {
                drawn++;
            }

            previous = glyph;
        }

        Say(error, $"font-load: {drawn} of {Sample.Length} letters drawn at {PixelSize} px from {bytes.Length} B of font");
        return ExitCodeFor(drawn);
    }

    /// <summary>What a finished run's exit code is: a letter of the sample that drew nothing fails it.</summary>
    public static int ExitCodeFor(int drawn) => drawn == Sample.Length ? Ok : Failed;

    /// <summary>How many of a glyph's pixels the rasterizer covered at all.</summary>
    private static int InkIn(ReadOnlySpan<byte> coverage)
    {
        var ink = 0;
        foreach (var pixel in coverage)
        {
            if (pixel != 0)
            {
                ink++;
            }
        }

        return ink;
    }

    /// <summary>
    /// One line, with '\n' and not the machine's line end and in no machine's culture: the job compares the
    /// two builds' bytes.
    /// </summary>
    private static void Say(TextWriter writer, FormattableString line) =>
        writer.Write(line.ToString(CultureInfo.InvariantCulture) + "\n");
}
