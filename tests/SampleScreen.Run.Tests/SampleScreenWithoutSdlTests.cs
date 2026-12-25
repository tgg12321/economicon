// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What a run says on a machine that cannot render: the sample has to name rendering as what failed and exit
/// nonzero, never write a picture nothing was drawn into. This is the one failure of the four that no test
/// with a working GPU could otherwise reach.
/// </summary>
/// <remarks>
/// <see cref="NativeLibrary.SetDllImportResolver"/> holds for the whole process once set, so nothing else in
/// this assembly may reach a GPU and these tests run on their own thread.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class SampleScreenWithoutSdlTests
{
    [OneTimeSetUp]
    public void MakeSdlUnloadable() =>
        NativeLibrary.SetDllImportResolver(
            typeof(SDL.SDL3).Assembly,
            (library, _, _) => throw new DllNotFoundException(
                $"This test made '{library}' unloadable: a run that cannot render must say so."));

    [Test]
    public void Run_WithRenderingUnavailable_SaysSoAndWritesNoPicture()
    {
        var capture = SampleScreenFailureTests.CaptureFile();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--capture", capture], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.SdlFailed));
            Assert.That(error.ToString(), Does.Contain("render"));
            Assert.That(File.Exists(capture), Is.False, "A run that could not render wrote a picture.");
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// A name no pack publishes is a mistake in the command line, not in the machine, so a run has to name it
    /// even where nothing can be drawn: on macOS a test holds no main thread and so no device, and a run that
    /// asked for a device first would report rendering as what failed and hide the mistake (CI run
    /// 51765688128, macOS gate).
    /// </summary>
    [Test]
    public void Run_WithAScreenNameNoPackPublishes_SaysSoWhereNoDeviceCanBeMade()
    {
        var capture = SampleScreenFailureTests.CaptureFile();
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
}
