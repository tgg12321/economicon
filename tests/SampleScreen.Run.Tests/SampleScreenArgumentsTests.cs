// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.UI;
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
            [
                "--window", "--show", "--screen", "mod:other", "--tick", "7", "--size", "640x480",
                "--frames", "9", "--display-scale", "4/3", "--player-scale", "125",
            ],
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
                Show: true)
            {
                DisplayScale = UiScale.OfRatio(4, 3),
                PlayerScalePercent = 125,
            }));
        });
    }

    [TestCase("1", 100, 1, 1)]
    [TestCase("4/3", 100, 4, 3)]
    [TestCase("2", 100, 2, 1)]
    [TestCase("1", 125, 5, 4)]
    [TestCase("4/3", 125, 5, 3)]
    public void Parse_OfADisplayScaleAndAPlayerScale_GivesTheOneScaleTheyMakeTogether(
        string display, int percent, int numerator, int denominator)
    {
        var arguments = SampleScreenArguments.Parse(
            ["--window", "--display-scale", display, "--player-scale", percent.ToString(CultureInfo.InvariantCulture)],
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Scale, Is.EqualTo(UiScale.OfRatio(numerator, denominator)));
        });
    }

    /// <summary>
    /// A served run is its own way of running: it draws offscreen, so no window is asked for, and it draws
    /// on and answers until a client stops it rather than writing a picture of its own.
    /// </summary>
    [Test]
    public void Parse_WithARunFolderToServeFrom_AsksForNoWindowAndNoPicture()
    {
        var arguments = SampleScreenArguments.Parse(["--control", "runs/one"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Control, Is.EqualTo("runs/one"));
            Assert.That(arguments.Capture, Is.Null);
            Assert.That(arguments.Window, Is.False);
            Assert.That(arguments.Show, Is.False);
        });
    }

    [Test]
    public void Parse_WithNoScaleAsked_LaysTheScreenOutAtTheScaleOfADisplayThatScalesNothing()
    {
        var arguments = SampleScreenArguments.Parse(["--window"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Scale, Is.EqualTo(UiScale.One));
        });
    }

    /// <summary>
    /// A capture can be asked to begin drawing late, which is how a machine that draws fast is held to what a
    /// slow one sees: the simulation must still be where the frames left it, however long they were away.
    /// </summary>
    [Test]
    public void Parse_WithTheFirstFrameAskedToBeLate_HoldsThatLongBeforeTheFramesBegin()
    {
        var arguments = SampleScreenArguments.Parse(
            ["--capture", "screen.png", "--late-first-frame", "750"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.LateFirstFrame, Is.EqualTo(TimeSpan.FromMilliseconds(750)));
        });
    }

    [Test]
    public void Parse_WithNoLatenessAsked_BeginsDrawingAtOnce()
    {
        var arguments = SampleScreenArguments.Parse(["--capture", "screen.png"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.LateFirstFrame, Is.EqualTo(TimeSpan.Zero));
        });
    }

    [TestCase(new string[0], "exactly one")]
    [TestCase(new[] { "--window", "--capture", "screen.png" }, "exactly one")]
    [TestCase(new[] { "--capture", "screen.png", "--control", "runs" }, "exactly one")]
    [TestCase(new[] { "--window", "--control", "runs" }, "exactly one")]
    [TestCase(new[] { "--control" }, "needs a value")]
    [TestCase(new[] { "--capture", "screen.png", "--show" }, "--show")]
    [TestCase(new[] { "--capture" }, "needs a value")]
    [TestCase(new[] { "--window", "--tick", "-1" }, "--tick")]
    [TestCase(new[] { "--window", "--tick", "half" }, "--tick")]
    [TestCase(new[] { "--window", "--frames", "0" }, "--frames")]
    [TestCase(new[] { "--window", "--size", "640" }, "--size")]
    [TestCase(new[] { "--window", "--size", "0x480" }, "--size")]
    [TestCase(new[] { "--window", "--screen", "nocolon" }, "--screen")]
    [TestCase(new[] { "--window", "--display-scale", "half" }, "--display-scale")]
    [TestCase(new[] { "--window", "--display-scale", "0" }, "--display-scale")]
    [TestCase(new[] { "--window", "--display-scale", "3/4" }, "--display-scale")]
    [TestCase(new[] { "--window", "--display-scale", "4/0" }, "--display-scale")]
    [TestCase(new[] { "--window", "--display-scale", "1001" }, "--display-scale")]
    [TestCase(new[] { "--window", "--display-scale", "4/3/2" }, "--display-scale")]
    [TestCase(new[] { "--window", "--player-scale", "49" }, "--player-scale")]
    [TestCase(new[] { "--window", "--player-scale", "301" }, "--player-scale")]
    [TestCase(new[] { "--window", "--player-scale", "half" }, "--player-scale")]
    [TestCase(new[] { "--window", "--size", "1x1", "--display-scale", "2" }, "logical unit")]
    [TestCase(new[] { "--window", "--late-first-frame", "-1" }, "--late-first-frame")]
    [TestCase(new[] { "--window", "--late-first-frame", "soon" }, "--late-first-frame")]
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
