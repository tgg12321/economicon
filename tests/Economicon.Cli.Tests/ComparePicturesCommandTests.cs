// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ compare-pictures</c> says about two pictures: that they are the same pixel for pixel, that
/// they differ and by how much, or that they cannot be compared at all. The rule it holds them to is exact
/// equality of the decoded pixels with no tolerance, chosen against the repeated captures and the
/// moved-sprite measurements in work/m4-sample-ci/progress.md (T2). Every picture here is generated: the
/// outcomes are what the rule says about pictures whose difference is known exactly.
/// </summary>
public class ComparePicturesCommandTests
{
    private const string Reference = "stored.png";
    private const string Actual = "drawn.png";
    private const string Difference = "difference.png";

    // A picture small enough to build in a test and still hold a sprite that can move: a dark background
    // with one block on it, as the sample's own captures are.
    private const int Width = 16;
    private const int Height = 12;
    private const int BlockSize = 4;
    private const int BlockTop = 4;
    private const int BlockLeft = 2;

    private static readonly byte[] Background = [12, 12, 12, 255];
    private static readonly byte[] Block = [200, 30, 30, 255];

    // What one channel of one pixel is nudged by, which is the smallest difference the rule has to catch.
    private const int ANudge = 5;

    // How far T7 will move a sprite, and what that does to this picture: the block leaves three columns
    // behind and covers three new ones, four rows tall, each differing by the block against the background.
    private const int AFewPixels = 3;
    private const int PixelsAMoveOfAFewChanges = 2 * AFewPixels * BlockSize;
    private const int TheBlockAgainstTheBackground = 200 - 12;

    [Test]
    public void TwoPicturesWithTheSamePixels_AreTheSame()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), AtTheBlocksPlace);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual), "--json"], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok));
            Assert.That(Number(output, "pixelsDiffering"), Is.Zero);
            Assert.That(Number(output, "largestChannelDifference"), Is.Zero);
        });
    }

    [Test]
    public void OneChannelOfOnePixelNudged_Differs()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), NudgedAtTheBlocksCorner);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual), "--json"], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.DifferencesFound));
            Assert.That(Number(output, "pixelsDiffering"), Is.EqualTo(1));
            Assert.That(Number(output, "largestChannelDifference"), Is.EqualTo(ANudge));
        });
    }

    [Test]
    public void ASpriteMovedAFewPixels_Differs()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), AFewPixelsToTheRight);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual), "--json"], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.DifferencesFound));
            Assert.That(Number(output, "pixelsDiffering"), Is.EqualTo(PixelsAMoveOfAFewChanges));
            Assert.That(
                Number(output, "largestChannelDifference"), Is.EqualTo(TheBlockAgainstTheBackground));
        });
    }

    [Test]
    public void PicturesOfDifferentSizes_AreNotComparedPixelForPixel()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), AtTheBlocksPlace, Height - 1);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual)], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.DifferencesFound));
            Assert.That(output, Does.Contain($"{Width}x{Height}").And.Contain($"{Width}x{Height - 1}"));
            Assert.That(output, Does.Contain("different size"));
        });
    }

    [Test]
    public void AReferenceThatIsNotThere_SaysItIsTheReferenceThatIsMissing()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Actual), AtTheBlocksPlace);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual)], out _, out var complaint);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.EngineError));
            Assert.That(complaint, Does.Contain("reference").And.Contain(folder.Under(Reference)));
        });
    }

    [Test]
    public void AnActualPictureThatIsNotThere_SaysItIsTheRenderThatIsMissing()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual)], out _, out var complaint);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.EngineError));
            Assert.That(complaint, Does.Contain("rendered").And.Contain(folder.Under(Actual)));
        });
    }

    [Test]
    public void AReferenceThatIsNotAPicture_SaysWhatIsWrongWithIt()
    {
        using var folder = PicturesFolder.Create();
        File.WriteAllText(folder.Under(Reference), "this is not a PNG");
        WriteThePicture(folder.Under(Actual), AtTheBlocksPlace);

        var code = TheBinary([folder.Under(Reference), folder.Under(Actual)], out _, out var complaint);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.EngineError));
            Assert.That(complaint, Does.Contain("reference").And.Contain("eight bytes"));
        });
    }

    [Test]
    public void TheReport_NamesBothPicturesTheRuleAndTheMeasuredDifference()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), AFewPixelsToTheRight);

        TheBinary(
            [folder.Under(Reference), folder.Under(Actual), "--json", "--difference", folder.Under(Difference)],
            out var output,
            out _);

        var report = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("reference").GetString(), Is.EqualTo(folder.Under(Reference)));
            Assert.That(report.GetProperty("actual").GetString(), Is.EqualTo(folder.Under(Actual)));
            Assert.That(report.GetProperty("metric").GetString(), Is.EqualTo("exact-pixels"));
            Assert.That(report.GetProperty("tolerancePerChannel").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("pixelsCompared").GetInt32(), Is.EqualTo(Width * Height));
            Assert.That(report.GetProperty("pixelsDiffering").GetInt32(), Is.EqualTo(PixelsAMoveOfAFewChanges));
            Assert.That(
                report.GetProperty("differencePicture").GetString(), Is.EqualTo(folder.Under(Difference)));
        });
    }

    [Test]
    public void AComparisonThatFails_WritesTheDifferenceOfEveryChannel()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), NudgedAtTheBlocksCorner);

        TheBinary(
            [folder.Under(Reference), folder.Under(Actual), "--difference", folder.Under(Difference)],
            out _,
            out _);

        var difference = new PngDecoder().Read(File.ReadAllBytes(folder.Under(Difference)), Difference);
        Assert.Multiple(() =>
        {
            Assert.That(difference.Width, Is.EqualTo(Width));
            Assert.That(ThePixelAt(difference, BlockLeft, BlockTop), Is.EqualTo(new byte[] { ANudge, 0, 0, 255 }));
            Assert.That(ThePixelAt(difference, 0, 0), Is.EqualTo(new byte[] { 0, 0, 0, 255 }));
        });
    }

    [Test]
    public void AComparisonThatPasses_WritesNoDifferencePicture()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);
        WriteThePicture(folder.Under(Actual), AtTheBlocksPlace);

        var code = TheBinary(
            [folder.Under(Reference), folder.Under(Actual), "--difference", folder.Under(Difference)],
            out _,
            out _);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok));
            Assert.That(File.Exists(folder.Under(Difference)), Is.False);
        });
    }

    [Test]
    public void OnlyOnePictureToCompare_IsAUsageError()
    {
        using var folder = PicturesFolder.Create();
        WriteThePicture(folder.Under(Reference), AtTheBlocksPlace);

        var code = TheBinary([folder.Under(Reference)], out _, out var complaint);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.UsageError));
            Assert.That(complaint, Does.Contain("econ compare-pictures"));
        });
    }

    // The four bytes of one pixel of a decoded picture.
    private static byte[] ThePixelAt(PngImage picture, int x, int y) =>
        [.. picture.Pixels.Span.Slice((((y * picture.Width) + x) * 4), 4)];

    private static int Number(string json, string field) =>
        JsonDocument.Parse(json).RootElement.GetProperty(field).GetInt32();

    // The block where the reference draws it.
    private static byte[] AtTheBlocksPlace(int width, int height) => Painted(width, height, BlockLeft, null);

    // The same block moved right by the few pixels T7's deliberate move will shift a sprite.
    private static byte[] AFewPixelsToTheRight(int width, int height) =>
        Painted(width, height, BlockLeft + AFewPixels, null);

    // The same picture with one channel of the block's top left pixel raised: the smallest difference there is.
    private static byte[] NudgedAtTheBlocksCorner(int width, int height) =>
        Painted(width, height, BlockLeft, ANudge);

    // A dark background with the block drawn at the given column, and one channel of its corner nudged where
    // a nudge was asked for.
    private static byte[] Painted(int width, int height, int left, int? nudge)
    {
        var pixels = new byte[width * height * 4];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            var x = pixel % width;
            var y = pixel / width;
            var inside = x >= left && x < left + BlockSize && y >= BlockTop && y < BlockTop + BlockSize;
            (inside ? Block : Background).CopyTo(pixels.AsSpan(pixel * 4));
        }

        if (nudge is { } raised)
        {
            pixels[((BlockTop * width) + left) * 4] += (byte)raised;
        }

        return pixels;
    }

    private static void WriteThePicture(string path, Func<int, int, byte[]> paint, int height = Height)
    {
        using var file = File.Create(path);
        new PngEncoder().WriteRgba(file, Width, height, paint(Width, height));
    }

    private static int TheBinary(string[] options, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(["compare-pictures", .. options], written, problems);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
