// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class RepoCopyTests
{
    private const string EngineInfo = "src/Economicon.Core/EngineInfo.cs";

    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // One copy for the tests that only read or change a finished one; its state is read before any of them runs.
    private RepoCopy _copy = null!;
    private CommandResult _statusOnceMade = null!;

    [OneTimeSetUp]
    public async Task CopyTheRepo()
    {
        _copy = await RepoCopy.CreateAsync();
        _statusOnceMade = await Command.RunAsync(_copy.Root, GitTimeout, "git", "status", "--porcelain");
    }

    [OneTimeTearDown]
    public void RemoveTheCopy() => _copy.Dispose();

    [Test]
    public void Create_CopiesTheTrackedFilesIntoACleanGitRepositoryOutsideTheWorktree()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_copy.Root, Does.Not.StartWith(Worktree.Root));
            Assert.That(_copy.PathOf("scripts/check.ps1"), Does.Exist);
            Assert.That(_copy.PathOf("tests/Economicon.Quality.Tests/bin"), Does.Not.Exist);
            Assert.That(_statusOnceMade, Is.EqualTo(new CommandResult(0, "", "")));
        });
    }

    [Test]
    public void Replace_ChangesTheFileInTheCopyAndNotInTheWorktree()
    {
        var inTheWorktree = File.ReadAllText(Path.Combine(Worktree.Root, EngineInfo));

        _copy.Replace(EngineInfo, "ContractVersion = 0", "ContractVersion = 1");

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(_copy.PathOf(EngineInfo)), Does.Contain("ContractVersion = 1"));
            Assert.That(File.ReadAllText(Path.Combine(Worktree.Root, EngineInfo)), Is.EqualTo(inTheWorktree));
        });
    }

    [Test]
    public void Replace_OfTextTheFileDoesNotHold_Throws()
    {
        Assert.That(
            () => _copy.Replace(EngineInfo, "no such text", "anything"),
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
