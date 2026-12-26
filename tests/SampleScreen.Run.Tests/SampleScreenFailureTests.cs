// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What a run says when it cannot draw the screen. Each refusal has to name what failed and end in a nonzero
/// code, and none of them may leave a picture behind: a file written by a run that drew nothing would read to
/// whoever started it as a screen that is simply empty.
/// </summary>
[TestFixture]
public sealed class SampleScreenFailureTests
{
    [Test]
    public void Run_WithNoPackInTheContentFolderItWasGiven_NamesTheContentAndWritesNoPicture()
    {
        var empty = Directory.CreateTempSubdirectory("sample-screen-no-pack-").FullName;
        var capture = CaptureFile();
        using var output = new StringWriter();
        using var error = new StringWriter();

        int code;
        try
        {
            code = Program.Run(["--capture", capture, "--content", empty], output, error);
        }
        finally
        {
            Directory.Delete(empty);
        }

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain(empty));
            Assert.That(File.Exists(capture), Is.False, "A run that loaded no content wrote a picture.");
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Run_WithAScreenNameNoPackPublishes_NamesItAndTheOnesTheyDo_AndWritesNoPicture()
    {
        var capture = CaptureFile();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--capture", capture, "--screen", "samplescreen:nowhere"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain("samplescreen:nowhere"));
            Assert.That(error.ToString(), Does.Contain(SampleScreenArguments.DefaultScreen));
            Assert.That(File.Exists(capture), Is.False, "A run with no screen to open wrote a picture.");
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Run_WithArgumentsItDoesNotTake_SaysSoBeforeItLoadsAnything()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--frames", "4"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.UsageError));
            Assert.That(error.ToString(), Does.Contain("--frames").And.Contain(SampleScreenArguments.Usage));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// A size or a scale the run cannot draw is refused by the program itself, with its own message and its
    /// own code, before a device, a world or a frame costs anything: a picture 4,096 pixels on a side is the
    /// largest every supported GPU takes as a texture, a display never scales a screen down, the player's
    /// own range is the engine's, and a picture at a scale too large for it holds no whole logical unit to
    /// lay a screen out in.
    /// </summary>
    [TestCase("--size", "8192x1080", "--size")]
    [TestCase("--display-scale", "1/2", "--display-scale")]
    [TestCase("--player-scale", "400", "--player-scale")]
    [TestCase("--player-scale", "40", "--player-scale")]
    public void Run_WithASizeOrAScaleItCannotDraw_SaysSoBeforeItLoadsAnything(
        string option, string value, string says)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--window", option, value], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.UsageError));
            Assert.That(error.ToString(), Does.Contain(says).And.Contain(SampleScreenArguments.Usage));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Run_WithAPictureTooSmallToHoldOneLogicalUnitAtItsScale_SaysSoBeforeItLoadsAnything()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--window", "--size", "1x1", "--display-scale", "2"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.UsageError));
            Assert.That(
                error.ToString(),
                Does.Contain("1x1").And.Contain("2/1").And.Contain("logical unit")
                    .And.Contain(SampleScreenArguments.Usage));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Run_CapturingToAFolder_SaysSoAndDrawsNothing()
    {
        var folder = Directory.CreateDirectory(CaptureFile()).FullName;
        using var output = new StringWriter();
        using var error = new StringWriter();

        int code;
        try
        {
            code = Program.Run(["--capture", folder], output, error);
        }
        finally
        {
            Directory.Delete(folder);
        }

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain(folder));
            Assert.That(output.ToString(), Is.Empty, "A run that could not write its picture reported a frame.");
        });
    }

    // Somewhere no run ever writes on its own, so the absence of a file is the run's doing and not the folder's.
    internal static string CaptureFile() =>
        Path.Combine(Path.GetTempPath(), $"sample-screen-{Guid.NewGuid():n}.png");
}
