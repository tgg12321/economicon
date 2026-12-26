// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// What a run that cannot play says, and that it writes nothing when it could not. These failures are all
/// reached before any device is asked for, so they need no GPU.
/// </summary>
public class IdleGameFailureTests
{
    [Test]
    public void Run_WithALineItDoesNotTake_RefusesWithTheUsageAndWritesNothing()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--colour", "red"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.UsageError));
            Assert.That(error.ToString(), Does.Contain(IdleGameArguments.Usage));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    // The pack is opened before the window and the device, so a run pointed at a folder holding no pack
    // fails naming the folder rather than failing on whatever a renderer would have said.
    [Test]
    public void Run_WithNoPackInItsContentFolder_NamesTheFolderItLookedIn()
    {
        var empty = Path.Combine(Path.GetTempPath(), $"economicon-idle-no-pack-{Guid.NewGuid():N}");
        Directory.CreateDirectory(empty);
        using var output = new StringWriter();
        using var error = new StringWriter();
        try
        {
            var code = Program.Run([], output, error, empty);

            Assert.Multiple(() =>
            {
                Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
                Assert.That(error.ToString(), Does.Contain(empty));
                Assert.That(output.ToString(), Is.Empty);
            });
        }
        finally
        {
            Directory.Delete(empty, recursive: true);
        }
    }

    // A player types the folder of a mod himself. The bug this catches: a line naming a folder with no pack
    // in it reaching the window and the device, so what a player is told is whatever the renderer said
    // rather than which folder of his own could not be read.
    [Test]
    public void Run_WithAModFolderThatHoldsNoPack_NamesThatFolderAndWritesNothing()
    {
        var nowhere = Path.Combine(Path.GetTempPath(), $"economicon-idle-no-mod-{Guid.NewGuid():N}");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--mod", nowhere], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain(nowhere));
            Assert.That(output.ToString(), Is.Empty);
        });
    }
}
