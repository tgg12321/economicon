// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// What a run says on a machine that cannot render: the game has to name rendering as what failed and exit
/// nonzero. This is the one failure that no test with a working GPU could otherwise reach.
/// </summary>
/// <remarks>
/// <see cref="NativeLibrary.SetDllImportResolver"/> holds for the whole process once set, so nothing else in
/// this assembly may reach a GPU and these tests run on their own thread.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class IdleGameWithoutSdlTests
{
    [OneTimeSetUp]
    public void MakeSdlUnloadable() =>
        NativeLibrary.SetDllImportResolver(
            typeof(SDL.SDL3).Assembly,
            (library, _, _) => throw new DllNotFoundException(
                $"This test made '{library}' unloadable: a run that cannot render must say so."));

    [Test]
    public void Run_WithRenderingUnavailable_SaysSoAndWritesNoReport()
    {
        var report = Path.Combine(Path.GetTempPath(), $"economicon-idle-no-sdl-{Guid.NewGuid():N}.json");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--report", report], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.SdlFailed));
            Assert.That(error.ToString(), Does.Contain("render"));
            Assert.That(File.Exists(report), Is.False, "A run that could not render wrote a report.");
            Assert.That(output.ToString(), Is.Empty);
        });
    }
}
