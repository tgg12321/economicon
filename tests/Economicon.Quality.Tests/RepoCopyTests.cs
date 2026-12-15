// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class RepoCopyTests
{
    private const string EngineInfo = "src/Economicon.Core/EngineInfo.cs";

    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    [Test]
    public async Task Create_CopiesTheTrackedFilesIntoACleanGitRepositoryOutsideTheWorktree()
    {
        using var copy = await RepoCopy.CreateAsync();

        var status = await Command.RunAsync(copy.Root, GitTimeout, "git", "status", "--porcelain");

        Assert.Multiple(() =>
        {
            Assert.That(copy.Root, Does.Not.StartWith(Worktree.Root));
            Assert.That(copy.PathOf("scripts/check.ps1"), Does.Exist);
            Assert.That(copy.PathOf("tests/Economicon.Quality.Tests/bin"), Does.Not.Exist);
            Assert.That(status, Is.EqualTo(new CommandResult(0, "", "")));
        });
    }

    [Test]
    public async Task Replace_ChangesTheFileInTheCopyAndNotInTheWorktree()
    {
        using var copy = await RepoCopy.CreateAsync();
        var inTheWorktree = File.ReadAllText(Path.Combine(Worktree.Root, EngineInfo));

        copy.Replace(EngineInfo, "ContractVersion = 0", "ContractVersion = 1");

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(copy.PathOf(EngineInfo)), Does.Contain("ContractVersion = 1"));
            Assert.That(File.ReadAllText(Path.Combine(Worktree.Root, EngineInfo)), Is.EqualTo(inTheWorktree));
        });
    }

    [Test]
    public async Task Replace_OfTextTheFileDoesNotHold_Throws()
    {
        using var copy = await RepoCopy.CreateAsync();

        Assert.That(
            () => copy.Replace(EngineInfo, "no such text", "anything"),
            Throws.InvalidOperationException.With.Message.Contains("no such text"));
    }

    [Test]
    public async Task Dispose_RemovesTheCopy()
    {
        var copy = await RepoCopy.CreateAsync();

        copy.Dispose();

        Assert.That(copy.Root, Does.Not.Exist);
    }
}
