// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// The command line of the sample screen's program: what it takes, what it refuses and what it says about a
/// line it refuses. Every refusal names the part that was wrong and prints how the program is called, so
/// whoever started it knows what to write instead.
/// </summary>
public class SampleScreenArgumentsTests
{
    [Test]
    public void Parse_WithACaptureAlone_TakesTheDefaultsForEverythingElse()
    {
        var arguments = SampleScreenArguments.Parse(["--capture", "screen.png"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments, Is.EqualTo(new SampleScreenArguments(
                Capture: "screen.png",
                Screen: SampleScreenArguments.DefaultScreen,
                Tick: 0,
                Width: SampleScreenArguments.DefaultWidth,
                Height: SampleScreenArguments.DefaultHeight,
                Frames: SampleScreenArguments.DefaultFrames)));
        });
    }

    [Test]
    public void Parse_WithAWindowAndEveryOption_ReadsThemAll()
    {
        var arguments = SampleScreenArguments.Parse(
            ["--window", "--show", "--screen", "mod:other", "--tick", "7", "--size", "640x480", "--frames", "9"],
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments, Is.EqualTo(new SampleScreenArguments(
                Capture: null,
                Screen: "mod:other",
                Tick: 7,
                Width: 640,
                Height: 480,
                Frames: 9,
                Window: true,
                Show: true)));
        });
    }

    [TestCase(new string[0], "exactly one")]
    [TestCase(new[] { "--window", "--capture", "screen.png" }, "exactly one")]
    [TestCase(new[] { "--capture", "screen.png", "--show" }, "--show")]
    [TestCase(new[] { "--capture" }, "needs a value")]
    [TestCase(new[] { "--window", "--tick", "-1" }, "--tick")]
    [TestCase(new[] { "--window", "--tick", "half" }, "--tick")]
    [TestCase(new[] { "--window", "--frames", "0" }, "--frames")]
    [TestCase(new[] { "--window", "--size", "640" }, "--size")]
    [TestCase(new[] { "--window", "--size", "0x480" }, "--size")]
    [TestCase(new[] { "--window", "--screen", "nocolon" }, "--screen")]
    [TestCase(new[] { "--window", "--jump", "high" }, "not one a run takes")]
    public void Parse_OfALineARunDoesNotTake_IsRefused_AndSaysWhatWasWrong(string[] line, string says)
    {
        var arguments = SampleScreenArguments.Parse(line, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain(says));
            Assert.That(error, Does.Contain(SampleScreenArguments.Usage));
        });
    }
}
