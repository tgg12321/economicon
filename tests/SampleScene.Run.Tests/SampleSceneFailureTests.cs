// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace SampleScene.Run.Tests;

/// <summary>
/// What a run says when it cannot draw. Each refusal has to name what failed and end in a nonzero code, and
/// none of them may leave a picture behind: a file written by a run that drew nothing would read to whoever
/// started it as a scene that is simply empty.
/// </summary>
/// <remarks>
/// Not parallel: it takes the packs beside these binaries away for the length of one test, which every other
/// run in this assembly needs.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class SampleSceneFailureTests
{
    private const string PackFolder = "samples";

    [Test]
    public void Run_WithNoPacksBesideIt_NamesTheContentAndWritesNoPicture()
    {
        var packs = Path.Combine(AppContext.BaseDirectory, PackFolder);
        var asideFromTheRun = Path.Combine(AppContext.BaseDirectory, $"{PackFolder}-aside");
        var capture = CaptureFile();
        using var output = new StringWriter();
        using var error = new StringWriter();

        Directory.Move(packs, asideFromTheRun);
        int code;
        try
        {
            code = Program.Run(["--capture", capture], output, error);
        }
        finally
        {
            Directory.Move(asideFromTheRun, packs);
        }

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain(PackFolder));
            Assert.That(File.Exists(capture), Is.False, "A run that loaded no content wrote a picture.");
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
            Assert.That(error.ToString(), Does.Contain("--frames").And.Contain(SampleSceneArguments.Usage));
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

    [Test]
    public void Run_CapturingOverAFileItMayNotWrite_SaysSoAndLeavesTheFileAlone()
    {
        var capture = CaptureFile();
        File.WriteAllText(capture, "not a picture");
        File.SetAttributes(capture, FileAttributes.ReadOnly);
        using var output = new StringWriter();
        using var error = new StringWriter();

        int code;
        try
        {
            code = Program.Run(["--capture", capture], output, error);
        }
        finally
        {
            File.SetAttributes(capture, FileAttributes.Normal);
            File.Delete(capture);
        }

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain(capture));
            Assert.That(output.ToString(), Is.Empty, "A run that could not write its picture reported a frame.");
        });
    }

    // Somewhere no run ever writes on its own, so the absence of a file is the run's doing and not the folder's.
    internal static string CaptureFile() =>
        Path.Combine(Path.GetTempPath(), $"sample-scene-{Guid.NewGuid():n}.png");
}
