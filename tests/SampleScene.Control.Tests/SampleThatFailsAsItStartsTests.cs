// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using NUnit.Framework;
using SampleScene.Run;

namespace SampleScene.Control.Tests;

/// <summary>
/// What a run says that fails while its first text is still on its way to the graphics card. The run lets go
/// of everything it made as the failure passes through, and none of that may put a complaint of its own in
/// place of the failure: whoever reads the run is told what went wrong and not what the clean-up met.
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide. Slow: the first device of a
/// process alone takes two seconds to make.
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class SampleThatFailsAsItStartsTests
{
    private string _folder = null!;

    [SetUp]
    public void NameARunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-failing-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void RemoveTheRunFolder() => Directory.Delete(_folder, recursive: true);

    // Given no time at all, the run gives up on the frame that asked for the tools' first characters, with
    // the pass that sends their page woken and no frame left to carry it.
    [Test]
    public void ARunGivenNoTimeToDrawItsTools_SaysThatAndNotThatAPageWasStillOnItsWay()
    {
        var arguments = SampleSceneArguments.Parse(
            [
                "--capture", Path.Combine(_folder, "scene.png"), "--seed", "1", "--tick", "5",
                "--size", "1024x768", ModDevelopmentMode.LaunchOption, "--open-the-tools", "--scrub", _folder,
            ],
            out var refusal);
        Assert.That(arguments, Is.Not.Null, refusal);
        var mode = new ModDevelopmentMode(new PlayerSettings());
        _ = mode.TurnOn();

        var failed = Assert.Throws<InvalidOperationException>(() => SampleSceneRun.Draw(
            arguments!, Program.Frames, TimeSpan.Zero, TextWriter.Null, SampleSceneRun.BesideTheProgram, mode: mode));

        Assert.That(failed!.Message, Does.StartWith("The tools were opened, but their text was not drawn"));
    }
}
