// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The build of the commit <c>--against</c> names, made in a throwaway worktree and kept per commit. Driven
/// against this repository's own commits, because that is what a comparison on this machine will ask for, and
/// against a throwaway copy of it (<see cref="RepoCopy"/>) where a commit that cannot build can be made.
/// </summary>
[Category("Slow")]
public class BaseBuildCacheTests
{
    /// <summary>
    /// A cold base build measured 4.0 s on the owner's PC inside the agent job (work/bench-ab/progress.md,
    /// T5). Two minutes is for a machine that has to restore packages first, and still says "stuck" rather
    /// than "slow".
    /// </summary>
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Long enough for a built econ to start the runtime and print what it knows.</summary>
    private static readonly TimeSpan EconTimeout = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Outside every checkout, as the production default is and for the same reason: a worktree under the
    /// repo's own tmp/ is still inside the tree the gate walks (work/bench-ab/progress.md, T5).
    /// </summary>
    private string _folder = null!;

    [SetUp]
    public void MakeAnEmptyCacheFolder() =>
        _folder = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-base-build-tests", Guid.NewGuid().ToString("N"))).FullName;

    [TearDown]
    public void RemoveTheCacheFolder() => FolderRemoval.Delete(_folder);

    [Test]
    public async Task Of_TwoCommitsOfThisRepo_BuildsAnEconOfEachUnderItsOwnSha()
    {
        var cache = new BaseBuildCache(Worktree.Root, _folder, BuildTimeout);

        var head = cache.Of("HEAD");
        var before = cache.Of("HEAD~1");

        Assert.Multiple(() =>
        {
            Assert.That(head.Sha, Is.Not.EqualTo(before.Sha));
            Assert.That(head.Built, Is.True);
            Assert.That(before.Built, Is.True);
            Assert.That(head.Econ, Is.EqualTo(Path.Combine(_folder, head.Sha, "econ.dll")).And.Exist);
            Assert.That(before.Econ, Is.EqualTo(Path.Combine(_folder, before.Sha, "econ.dll")).And.Exist);
        });

        // A path to an assembly is not a build that runs: each one is started the way a bench pass starts it.
        var headRan = await Command.RunAsync(_folder, EconTimeout, "dotnet", head.Econ, "info", "--json");
        var beforeRan = await Command.RunAsync(_folder, EconTimeout, "dotnet", before.Econ, "info", "--json");

        Assert.Multiple(() =>
        {
            Assert.That(headRan.ExitCode, Is.Zero, $"The econ built for {head.Sha} did not run: {headRan.Output}");
            Assert.That(beforeRan.ExitCode, Is.Zero, $"The econ built for {before.Sha} did not run: {beforeRan.Output}");
        });
    }

    [Test]
    public void Of_TheSameCommitTwice_ReusesTheBuildWithoutBuildingAgain()
    {
        var cache = new BaseBuildCache(Worktree.Root, _folder, BuildTimeout);

        var building = Stopwatch.StartNew();
        var first = cache.Of("HEAD");
        building.Stop();
        var written = File.GetLastWriteTimeUtc(first.Econ);
        var reusing = Stopwatch.StartNew();
        var second = cache.Of("HEAD");
        reusing.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(second.Sha, Is.EqualTo(first.Sha));
            Assert.That(second.Econ, Is.EqualTo(first.Econ));
            Assert.That(second.Built, Is.False);
            Assert.That(File.GetLastWriteTimeUtc(second.Econ), Is.EqualTo(written));

            // The one folder of the one commit: a second build would have made its own beside it, and a
            // throwaway worktree left behind would show up here too.
            Assert.That(Directory.GetFileSystemEntries(_folder), Is.EqualTo(new[] { Path.Combine(_folder, first.Sha) }));

            // Independent of what the cache reports about itself: reusing a build cannot cost a share of
            // building one. The measured ratio is about 1 in 200; a quarter leaves room for a busy PC.
            Assert.That(
                reusing.Elapsed,
                Is.LessThan(building.Elapsed / 4),
                $"Reusing took {reusing.Elapsed} against {building.Elapsed} to build: that is a second build.");
        });
    }

    [Test]
    public void Of_ACommitishGitDoesNotKnow_ThrowsNamingItAndBuildsNothing()
    {
        var cache = new BaseBuildCache(Worktree.Root, _folder, BuildTimeout);

        Assert.That(
            () => cache.Of("no-such-commit"),
            Throws.ArgumentException.With.Message.Contains("no-such-commit"));
        Assert.That(Directory.GetFileSystemEntries(_folder), Is.Empty);
    }

    [Test]
    public async Task Of_ACommitThatDoesNotBuild_ThrowsCarryingTheBuildsOwnErrorLines()
    {
        using var repository = await RepoCopy.CreateAsync();
        repository.Replace("src/Economicon.Core/EngineInfo.cs", "ContractVersion = 0", "ContractVersion = \"nought\"");
        var cannotBuild = await repository.CommitAsync("A commit that does not build");
        var cache = new BaseBuildCache(repository.Root, _folder, BuildTimeout);

        Assert.That(
            () => cache.Of(cannotBuild),
            Throws.InvalidOperationException
                .With.Message.Contains(cannotBuild)
                .And.Message.Contains("CS0029")
                .And.Message.Contains("EngineInfo.cs"));
    }

    [Test]
    public async Task Of_ACommit_LeavesNothingInTheWorktreeItRanIn()
    {
        var statusBefore = await GitAsync("status", "--porcelain");
        var worktreesBefore = await GitAsync("worktree", "list", "--porcelain");
        var cache = new BaseBuildCache(Worktree.Root, _folder, BuildTimeout);

        cache.Of("HEAD");

        var statusAfter = await GitAsync("status", "--porcelain");
        var worktreesAfter = await GitAsync("worktree", "list", "--porcelain");

        Assert.Multiple(() =>
        {
            Assert.That(statusAfter, Is.EqualTo(statusBefore));

            // The registration a throwaway worktree leaves lives in the common git dir, which every worktree
            // of this repository shares, so a build that forgot to remove its worktree would show up here.
            Assert.That(worktreesAfter, Is.EqualTo(worktreesBefore));
        });
    }

    private static async Task<string> GitAsync(params string[] arguments)
    {
        var git = await Command.RunAsync(Worktree.Root, GitTimeout, "git", arguments);
        return git.ExitCode == 0
            ? git.StandardOutput
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {git.Output}");
    }
}
