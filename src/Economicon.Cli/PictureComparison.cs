// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ compare-pictures</c> reports: which two pictures were compared, the rule they were held to,
/// how far apart they actually are and what that makes of them. The rule is exact equality of the decoded
/// pixels, chosen in work/m4-sample-ci/progress.md (T2) against repeated captures that came out byte for byte
/// the same and against a sprite moved a few pixels, which every averaged metric considered there is blind to
/// at the size the sample renders. The measured difference is reported whatever the verdict, so a backend
/// that disagrees with a reference leaves the numbers a tolerance would have to be argued from.
/// </summary>
/// <param name="Reference">The stored picture the render was held against.</param>
/// <param name="Actual">The picture that was rendered now.</param>
/// <param name="Metric">The rule the two were held to, named so a report says it rather than implying it.</param>
/// <param name="TolerancePerChannel">How far one channel of one pixel may be out: none.</param>
/// <param name="ReferenceWidth">The reference's width in pixels.</param>
/// <param name="ReferenceHeight">The reference's height in pixels.</param>
/// <param name="ActualWidth">The render's width in pixels.</param>
/// <param name="ActualHeight">The render's height in pixels.</param>
/// <param name="PixelsCompared">How many pixels stood against each other, and none where the sizes differ.</param>
/// <param name="PixelsDiffering">How many of those hold different bytes.</param>
/// <param name="LargestChannelDifference">
/// The largest any one channel of any one pixel is out by, which is how a difference of a few sprite pixels
/// is told from a frame that is faintly wrong everywhere.
/// </param>
/// <param name="DifferencePicture">
/// Where the per-channel difference of the two was written, or null where none was written: a passing
/// comparison has nothing to draw, and pictures of different sizes cannot be subtracted.
/// </param>
/// <param name="Verdict">What the rule made of them.</param>
internal sealed record PictureComparison(
    string Reference,
    string Actual,
    string Metric,
    int TolerancePerChannel,
    int ReferenceWidth,
    int ReferenceHeight,
    int ActualWidth,
    int ActualHeight,
    int PixelsCompared,
    int PixelsDiffering,
    int LargestChannelDifference,
    string? DifferencePicture,
    PictureVerdict Verdict)
{
    /// <summary>The rule, as the report names it: every channel of every pixel equal, with no tolerance.</summary>
    public const string ExactPixels = "exact-pixels";

    /// <summary>How far one channel of one pixel may be out under <see cref="ExactPixels"/>.</summary>
    public const int NoTolerance = 0;

    private const int BytesPerPixel = 4;

    /// <summary>What the rule makes of these two pictures, with nothing written yet.</summary>
    public static PictureComparison Of(string reference, string actual, PngImage stored, PngImage drawn)
    {
        if (stored.Width != drawn.Width || stored.Height != drawn.Height)
        {
            return new PictureComparison(
                reference,
                actual,
                ExactPixels,
                NoTolerance,
                stored.Width,
                stored.Height,
                drawn.Width,
                drawn.Height,
                PixelsCompared: 0,
                PixelsDiffering: 0,
                LargestChannelDifference: 0,
                DifferencePicture: null,
                PictureVerdict.SizesDiffer);
        }

        var (differing, largest) = HowFarApart(stored.Pixels.Span, drawn.Pixels.Span);

        return new PictureComparison(
            reference,
            actual,
            ExactPixels,
            NoTolerance,
            stored.Width,
            stored.Height,
            drawn.Width,
            drawn.Height,
            stored.Width * stored.Height,
            differing,
            largest,
            DifferencePicture: null,
            differing == 0 ? PictureVerdict.Same : PictureVerdict.PixelsDiffer);
    }

    /// <summary>The exit code this verdict leaves behind.</summary>
    public int TheExitCode() =>
        Verdict == PictureVerdict.Same ? ExitCode.Ok : ExitCode.DifferencesFound;

    /// <summary>The same report as text: both pictures, the rule, what was measured and the verdict.</summary>
    public void WriteTo(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.WriteLine($"reference {Reference} {ReferenceWidth}x{ReferenceHeight}");
        output.WriteLine($"rendered {Actual} {ActualWidth}x{ActualHeight}");
        output.WriteLine($"rule: {Metric}, tolerance {TolerancePerChannel} per channel");
        if (Verdict == PictureVerdict.SizesDiffer)
        {
            output.WriteLine("the pictures are a different size, so their pixels were not compared");
            return;
        }

        output.WriteLine(
            $"measured: {PixelsDiffering} of {PixelsCompared} pixels differ, largest channel difference "
            + $"{LargestChannelDifference}");
        if (DifferencePicture is { } difference)
        {
            output.WriteLine($"difference picture: {difference}");
        }

        output.WriteLine(Verdict == PictureVerdict.Same
            ? "the pictures are the same"
            : "the pictures differ");
    }

    // How many pixels differ and by how much at their worst channel. The whole-buffer equality test first is
    // what a passing comparison costs: an equal 1440p pair is the common case and is answered without walking
    // the pixels one at a time.
    private static (int Differing, int Largest) HowFarApart(
        ReadOnlySpan<byte> stored, ReadOnlySpan<byte> drawn)
    {
        if (stored.SequenceEqual(drawn))
        {
            return (0, 0);
        }

        var differing = 0;
        var largest = 0;
        for (var pixel = 0; pixel < stored.Length; pixel += BytesPerPixel)
        {
            var worst = 0;
            for (var channel = 0; channel < BytesPerPixel; channel++)
            {
                var apart = Apart(stored[pixel + channel], drawn[pixel + channel]);
                if (apart > worst)
                {
                    worst = apart;
                }
            }

            if (worst > 0)
            {
                differing++;
                largest = worst > largest ? worst : largest;
            }
        }

        return (differing, largest);
    }

    // The distance between two channel values, without System.Math: the engine bans it in its simulation
    // assemblies and the same subtraction reads no worse here.
    private static int Apart(byte stored, byte drawn) => stored > drawn ? stored - drawn : drawn - stored;
}
