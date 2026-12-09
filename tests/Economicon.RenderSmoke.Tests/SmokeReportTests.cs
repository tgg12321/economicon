// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

public class SmokeReportTests
{
    // Design section 9: 0 ok, 1 a failed check, 3 an engine error.
    private const int CheckFailed = 1;
    private const int SdlFailed = 3;

    // Of the twelve bytes below, from sha256sum: another program's arithmetic, not the one under test.
    private const string Sha256OfThreePixels = "580cef8d1b07457c7fa4f305dd6aca90dc878f1b96ccf26df001222825623479";

    private static readonly PixelCheck Right = new("right", Pixels: 4, WrongPixels: 0, Sha256OfThreePixels);
    private static readonly PixelCheck Wrong = new("wrong", Pixels: 4, WrongPixels: 1, Sha256OfThreePixels);

    // The pictures of a quad below, one character per pixel: '.' is the clear colour, a letter the texel of
    // that name in a texture of two by two (A B above C D), and '?' a colour that is nowhere right.
    private static readonly byte[] ClearColour = [9, 8, 7, 6];
    private static readonly byte[] Texture = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160];
    private static readonly FrameTiming QuadTiming = new("fence-wait", ClearsPerFrame: 1, [0.25, 0.5], [1.5, 2.5]);

    [Test]
    public void OfOneColour_WithEveryPixelThatColour_PassesHavingCountedThePixels()
    {
        byte[] pixels = [32, 64, 128, 255, 32, 64, 128, 255, 32, 64, 128, 255];

        var check = PixelCheck.OfOneColour("clear", pixels, 32, 64, 128, 255);

        Assert.That(
            check,
            Is.EqualTo(new PixelCheck("clear", Pixels: 3, WrongPixels: 0, Sha256OfThreePixels)).And.Property("Passed").True);
    }

    // The checksum is of the bytes read back, right or wrong: two builds drew the same pixels when theirs agree.
    [Test]
    public void OfOneColour_WithOneByteDifferent_CarriesTheSha256OfThoseBytes()
    {
        byte[] pixels = [32, 64, 128, 255, 31, 64, 128, 255, 32, 64, 128, 255];

        var check = PixelCheck.OfOneColour("clear", pixels, 32, 64, 128, 255);

        Assert.That(check.Sha256, Is.EqualTo("2487abd99a559433ec38e4cc726f194b31af9d94b2ed4345031a8c2c47e2bd3e"));
    }

    // One channel off in one pixel, for each channel: a check that compared fewer than four bytes would pass.
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    public void OfOneColour_WithOneChannelOfOnePixelOff_FailsCountingThatPixel(int offByOne)
    {
        byte[] pixels = [32, 64, 128, 255, 32, 64, 128, 255, 32, 64, 128, 255];
        pixels[offByOne]--;

        var check = PixelCheck.OfOneColour("clear", pixels, 32, 64, 128, 255);

        Assert.Multiple(() =>
        {
            Assert.That(check, Has.Property("Pixels").EqualTo(3).And.Property("WrongPixels").EqualTo(1).And.Property("Passed").False);
            Assert.That(check.Sha256, Is.Not.EqualTo(Sha256OfThreePixels));
        });
    }

    // The quad fills the middle of its target, a quarter in from each edge: here pixels 2 to 5 each way, every
    // texel a block of two by two.
    [Test]
    public void OfAQuad_WithEveryPixelRight_PassesUnderAndAroundTheQuadHavingCountedThePixelsOfEach()
    {
        var pixels = Picture(
            "........",
            "........",
            "..AABB..",
            "..AABB..",
            "..CCDD..",
            "..CCDD..",
            "........",
            "........");

        var (under, around) = PixelCheck.OfAQuad(pixels, width: 8, Texture, textureWidth: 2, ClearColour);

        var sha256 = Convert.ToHexStringLower(SHA256.HashData(pixels));
        Assert.Multiple(() =>
        {
            Assert.That(under, Is.EqualTo(new PixelCheck(under.Name, Pixels: 16, WrongPixels: 0, sha256)));
            Assert.That(around, Is.EqualTo(new PixelCheck(around.Name, Pixels: 48, WrongPixels: 0, sha256)));
            Assert.That(under.Name, Is.Not.Empty.And.Not.EqualTo(around.Name));
        });
    }

    [TestCase(2, 2, 1, 0, TestName = "{m}(under the quad)")]
    [TestCase(5, 5, 1, 0, TestName = "{m}(under the quad's last texel)")]
    [TestCase(1, 2, 0, 1, TestName = "{m}(beside the quad)")]
    [TestCase(7, 7, 0, 1, TestName = "{m}(in the last corner)")]
    public void OfAQuad_WithOnePixelOneChannelOff_FailsTheCheckOfWhereThatPixelIs(int x, int y, int wrongUnder, int wrongAround)
    {
        var pixels = Picture(
            "........",
            "........",
            "..AABB..",
            "..AABB..",
            "..CCDD..",
            "..CCDD..",
            "........",
            "........");
        pixels[(((y * 8) + x) * 4) + 3]--;

        var (under, around) = PixelCheck.OfAQuad(pixels, width: 8, Texture, textureWidth: 2, ClearColour);

        Assert.That((under.WrongPixels, around.WrongPixels), Is.EqualTo((wrongUnder, wrongAround)));
    }

    // A texture drawn mirrored, or with its rows the other way up, has the right colours in the wrong places.
    [TestCase("..BBAA..", "..DDCC..", TestName = "{m}(mirrored)")]
    [TestCase("..CCDD..", "..AABB..", TestName = "{m}(upside down)")]
    public void OfAQuad_WithTheTextureTheWrongWayRound_FailsUnderTheQuadInEveryPixel(string upper, string lower)
    {
        var pixels = Picture("........", "........", upper, upper, lower, lower, "........", "........");

        var (under, around) = PixelCheck.OfAQuad(pixels, width: 8, Texture, textureWidth: 2, ClearColour);

        Assert.That((under.WrongPixels, around.WrongPixels), Is.EqualTo((16, 0)));
    }

    // Six rows: the quad's upper and lower edges run through the centres of rows 1 and 4, where a GPU may
    // draw either colour. Those pixels are in neither check; every other pixel still is.
    [Test]
    public void OfAQuad_WherePixelCentresLieOnTheQuadsEdge_JudgesEveryPixelButThose()
    {
        var pixels = Picture(
            "........",
            "..????..",
            "..AABB..",
            "..CCDD..",
            "..????..",
            "........");

        var (under, around) = PixelCheck.OfAQuad(pixels, width: 8, Texture, textureWidth: 2, ClearColour);

        Assert.That(
            (under.Pixels, under.WrongPixels, around.Pixels, around.WrongPixels),
            Is.EqualTo((8, 0, 32, 0)));
    }

    [Test]
    public void ExitCodeFor_WithEveryCheckPassedAndNothingAllocated_IsZero()
    {
        Assert.That(Program.ExitCodeFor(ReportOf([Right, Right], allocatedBytesPerFrame: 0, error: null)), Is.Zero);
    }

    [Test]
    public void ExitCodeFor_WithEveryCheckOfTheQuadPassedTooAndNothingAllocated_IsZero()
    {
        var run = ReportOf([Right], allocatedBytesPerFrame: 0, error: null) with { Quad = QuadOf([Right, Right], 0) };

        Assert.That(Program.ExitCodeFor(run), Is.Zero);
    }

    [Test]
    public void ExitCodeFor_WithAFailedPixelCheckOfTheQuad_IsOne()
    {
        var run = ReportOf([Right], allocatedBytesPerFrame: 0, error: null) with { Quad = QuadOf([Right, Wrong], 0) };

        Assert.That(Program.ExitCodeFor(run), Is.EqualTo(CheckFailed));
    }

    [Test]
    public void ExitCodeFor_WithBytesAllocatedPerFrameOfTheQuad_IsOne()
    {
        var run = ReportOf([Right], allocatedBytesPerFrame: 0, error: null) with { Quad = QuadOf([Right, Right], 2.5) };

        Assert.That(Program.ExitCodeFor(run), Is.EqualTo(CheckFailed));
    }

    [Test]
    public void ToJson_OfARunWithAQuad_CarriesTheQuadsPixelChecksItsFrameTimesAndItsBytesPerFrame()
    {
        var run = ReportOf([Right], allocatedBytesPerFrame: 0, error: null) with { Quad = QuadOf([Right, Wrong], 2.5) };

        var quad = JsonNode.Parse(run.ToJson())!["quad"]!;

        Assert.Multiple(() =>
        {
            Assert.That(quad["textureWidth"]!.GetValue<int>(), Is.EqualTo(4));
            Assert.That(quad["textureHeight"]!.GetValue<int>(), Is.EqualTo(2));
            Assert.That(quad["pixelChecks"]!.AsArray().Select(check => check!["name"]!.GetValue<string>()), Is.EqualTo(["right", "wrong"]));
            Assert.That(quad["pixelChecks"]!.AsArray().Select(check => check!["passed"]!.GetValue<bool>()), Is.EqualTo([true, false]));
            Assert.That(quad["pixelChecks"]![1]!["wrongPixels"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(quad["pixelChecks"]![1]!["sha256"]!.GetValue<string>(), Is.EqualTo(Sha256OfThreePixels));
            Assert.That(quad["allocatedBytesPerFrame"]!.GetValue<double>(), Is.EqualTo(2.5));
            Assert.That(quad["frameTiming"]!["method"]!.GetValue<string>(), Is.EqualTo("fence-wait"));
            Assert.That(quad["frameTiming"]!["submitMilliseconds"]!.AsArray().Select(time => time!.GetValue<double>()), Is.EqualTo([0.25, 0.5]));
            Assert.That(quad["frameTiming"]!["frameMilliseconds"]!.AsArray().Select(time => time!.GetValue<double>()), Is.EqualTo([1.5, 2.5]));
        });
    }

    [Test]
    public void ExitCodeFor_WithAFailedPixelCheck_IsOne()
    {
        Assert.That(Program.ExitCodeFor(ReportOf([Right, Wrong], allocatedBytesPerFrame: 0, error: null)), Is.EqualTo(CheckFailed));
    }

    // Less than a byte per frame is still an allocation: one object in the whole loop.
    [Test]
    public void ExitCodeFor_WithBytesAllocatedPerFrame_IsOne()
    {
        Assert.That(Program.ExitCodeFor(ReportOf([Right], allocatedBytesPerFrame: 0.375, error: null)), Is.EqualTo(CheckFailed));
    }

    [Test]
    public void ExitCodeFor_OfARunSdlStopped_IsThree()
    {
        var stopped = ReportOf([], allocatedBytesPerFrame: null, error: "SDL could not create a GPU device");

        Assert.That(Program.ExitCodeFor(stopped), Is.EqualTo(SdlFailed));
    }

    private static SmokeReport ReportOf(PixelCheck[] checks, double? allocatedBytesPerFrame, string? error) =>
        new("3.5.0 (revision)", "vulkan", "a device", 160, 90, checks, 8, 64, allocatedBytesPerFrame, FrameTiming: null, Quad: null, error);

    private static QuadReport QuadOf(PixelCheck[] checks, double allocatedBytesPerFrame) =>
        new(TextureWidth: 4, TextureHeight: 2, checks, allocatedBytesPerFrame, QuadTiming);

    private static byte[] Picture(params string[] rows) =>
        [.. rows.SelectMany(row => row).SelectMany(ColourOf)];

    private static byte[] ColourOf(char pixel) => pixel switch
    {
        '.' => ClearColour,
        '?' => [1, 2, 3, 4],
        _ => Texture[((pixel - 'A') * 4)..((pixel - 'A' + 1) * 4)],
    };
}
