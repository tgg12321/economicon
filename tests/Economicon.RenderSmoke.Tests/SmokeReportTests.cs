// SPDX-License-Identifier: AGPL-3.0-only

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

    [Test]
    public void ExitCodeFor_WithEveryCheckPassedAndNothingAllocated_IsZero()
    {
        Assert.That(Program.ExitCodeFor(ReportOf([Right, Right], allocatedBytesPerFrame: 0, error: null)), Is.Zero);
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
        new("3.5.0 (revision)", "vulkan", "a device", 160, 90, checks, 8, 64, allocatedBytesPerFrame, FrameTiming: null, error);
}
