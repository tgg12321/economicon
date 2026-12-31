// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Cli;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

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
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    /// <summary>
    /// Long enough for a base build to start the runtime cold and measure the whole <c>engine</c> suite,
    /// read off that suite itself, as <c>BenchComparison</c> reads it in production
    /// (<see cref="EngineSuitePass"/>). A flat two minutes stopped a healthy pass of the suite here on a
    /// hosted Linux runner once it had sixteen scenarios (work/m1-jobs/progress.md, T11).
    /// </summary>
    private static readonly TimeSpan PassTimeout = ChildProcessTimeout.Of(EngineSuitePass.Limit);

    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// Outside every checkout, as the production default is and for the same reason: a worktree under the
    /// repo's own tmp/ is still inside the tree the gate walks (work/bench-ab/progress.md, T5).
    /// </summary>
    private string _folder = null!;

    private string? _link;

    /// <summary>
    /// One build of HEAD for every test that only looks at a finished one, with what was seen around the making of
    /// it. Each test building its own was three more builds of the same commit on every run of the full gate.
    /// </summary>
    private string _keptFolder = null!;

    private BaseBuild _kept = null!;
    private TimeSpan _building;
    private string[] _entriesOnceBuilt = null!;
    private (string Before, string After) _status;
    private string _worktreesOnceBuilt = null!;

    [OneTimeSetUp]
    public async Task BuildHeadOnce()
    {
        _keptFolder = MakeACacheFolder();
        var before = await GitAsync("status", "--porcelain");

        // Taken before the clock starts: what is timed is the build and not the wait for its turn.
        using var turn = await BuildTurns.ForABuild.TakeAsync();
        var building = Stopwatch.StartNew();
        _kept = new BaseBuildCache(Worktree.Root, _keptFolder, BuildTimeout).Of("HEAD");
        _building = building.Elapsed;

        _status = (before, await GitAsync("status", "--porcelain"));
        _worktreesOnceBuilt = await GitAsync("worktree", "list", "--porcelain");
        _entriesOnceBuilt = Directory.GetFileSystemEntries(_keptFolder);
    }

    [OneTimeTearDown]
    public void RemoveTheKeptBuild() => FolderRemoval.Delete(_keptFolder);

    [SetUp]
    public void MakeAnEmptyCacheFolder() => _folder = MakeACacheFolder();

    [TearDown]
    public void RemoveTheCacheFolder()
    {
        LinkedFolder.Delete(_link);
        _link = null;
        FolderRemoval.Delete(_folder);
    }

    // A program econ cannot start at all - no git on the machine, or a folder to run it in that is not there
    // - is an engine error naming it and the command line, and not a Win32Exception out of the top of econ
    // (work/bench-ab/progress.md, T5, follow-ups).
    [Test]
    public void Of_ARepositoryFolderThatIsNotThere_ThrowsNamingGitAndTheCommandLineAndTheFolder()
    {
        var notThere = Path.Combine(_folder, "no-such-checkout");
        var cache = new BaseBuildCache(notThere, _folder, BuildTimeout);

        Assert.That(
            () => cache.Of("HEAD"),
            Throws.InvalidOperationException
                .With.Message.Contains("'git' could not be started")
                .And.Message.Contains("git rev-parse --verify --end-of-options HEAD^{commit}")
                .And.Message.Contains(notThere));
    }

    [Test]
    public async Task Of_TwoCommitsOfThisRepo_BuildsAnEconOfEachUnderItsOwnSha()
    {
        var head = _kept;
        var before = await BuiltInItsTurnAsync(
            new BaseBuildCache(Worktree.Root, _keptFolder, BuildTimeout), "HEAD~1");

        Assert.Multiple(() =>
        {
            Assert.That(head.Sha, Is.Not.EqualTo(before.Sha));
            Assert.That(head.Built, Is.True);
            Assert.That(before.Built, Is.True);
            Assert.That(head.Econ, Is.EqualTo(Path.Combine(_keptFolder, head.Sha, "econ.dll")).And.Exist);
            Assert.That(before.Econ, Is.EqualTo(Path.Combine(_keptFolder, before.Sha, "econ.dll")).And.Exist);
        });

        // A path to an assembly is not a base build. Each one is measured by what will measure it - which is
        // also the only thing that says the configuration was Release: econ refuses to measure a build that
        // was not optimised and exits 2 with no report, which BenchPass reports as having measured nothing
        // (BenchCommand.RunSuite, work/m1-measurement/progress.md, T7).
        Assert.Multiple(() =>
        {
            Assert.That(MeasuredBy(head), Is.Not.Empty.And.All.Positive);
            Assert.That(MeasuredBy(before), Is.Not.Empty.And.All.Positive);
        });
    }

    // Every base build on macOS is this case: Path.GetTempPath() there answers $TMPDIR under /var, a link to
    // private/var, so the worktree's path is spelled through a link. Given an absolute project path spelled
    // that way, a restore records no project reference at all - measured: "projectReferences": {} - and the
    // package Mercator.Cli gets through Mercator.Core never reaches the compile, which fails with CS0234
    // on Microsoft.Extensions (work/bench-ab/progress.md, T14).
    [Test]
    public async Task Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures()
    {
        _link = await LinkedFolder.ToAsync(_folder);
        var cache = new BaseBuildCache(Worktree.Root, _link, BuildTimeout);

        var built = await BuiltInItsTurnAsync(cache, "HEAD");

        Assert.That(MeasuredBy(built), Is.Not.Empty.And.All.Positive);
    }

    [Test]
    public void Of_TheSameCommitTwice_ReusesTheBuildWithoutBuildingAgain()
    {
        var written = File.GetLastWriteTimeUtc(_kept.Econ);
        var reusing = Stopwatch.StartNew();
        var second = new BaseBuildCache(Worktree.Root, _keptFolder, BuildTimeout).Of("HEAD");
        reusing.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(second.Sha, Is.EqualTo(_kept.Sha));
            Assert.That(second.Econ, Is.EqualTo(_kept.Econ));
            Assert.That(second.Built, Is.False);
            Assert.That(File.GetLastWriteTimeUtc(second.Econ), Is.EqualTo(written));

            // Independent of what the cache reports about itself: reusing a build cannot cost a share of
            // building one. The measured ratio is about 1 in 200; a quarter leaves room for a busy PC.
            Assert.That(
                reusing.Elapsed,
                Is.LessThan(_building / 4),
                $"Reusing took {reusing.Elapsed} against {_building} to build: that is a second build.");
        });
    }

    [Test]
    public void Of_ACommitishGitDoesNotKnow_ThrowsNamingItAndBuildsNothing()
    {
        var cache = new BaseBuildCache(Worktree.Root, _folder, BuildTimeout);

        var notACommit = Assert.Throws<NotACommitException>(() => cache.Of("no-such-commit"))!;

        Assert.Multiple(() =>
        {
            Assert.That(
                notACommit.Message,
                Does.StartWith(
                    $"'no-such-commit' is not a commit that the repository at '{Worktree.Root}' knows. "
                    + "Nothing was built. git said "));

            // What the verb prints is this message and nothing else (BenchComparison.Run). It used to be an
            // ArgumentException, whose Message .NET ends with " (Parameter '<name>')": the owner who mistyped
            // a ref was told the name of a C# parameter of this engine's (work/bench-ab/progress.md, T17).
            Assert.That(notACommit, Is.Not.InstanceOf<ArgumentException>());
            Assert.That(notACommit.Message, Does.Not.Contain("Parameter"));
            Assert.That(Directory.GetFileSystemEntries(_folder), Is.Empty);
        });
    }

    [Test]
    public async Task Of_ACommitThatDoesNotBuild_ThrowsCarryingTheBuildsOwnErrorLines()
    {
        using var repository = await RepoCopy.CreateAsync();
        repository.Replace("src/Mercator.Core/EngineInfo.cs", "ContractVersion = 0", "ContractVersion = \"nought\"");
        var cannotBuild = await repository.CommitAsync("A commit that does not build");
        var cache = new BaseBuildCache(repository.Root, _folder, BuildTimeout);

        var failed = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BuiltInItsTurnAsync(cache, cannotBuild));

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Message, Does.Contain(cannotBuild).And.Contain("EngineInfo.cs"));

            // Once, not twice: MSBuild's console logger prints every error where it happened and again in its
            // summary, and a message that repeated each of them would be twice the length for nothing.
            Assert.That(
                failed.Message.Split("CS0029", StringSplitOptions.None),
                Has.Length.EqualTo(2),
                $"The build's one error is not carried exactly once: {failed.Message}");
        });
    }

    [Test]
    public void Of_ACommit_LeavesNothingInTheWorktreeItRanIn_AndOneFolderInTheCache()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_status.After, Is.EqualTo(_status.Before));

            // The one folder of the one commit: a throwaway worktree left behind would show up here too.
            Assert.That(_entriesOnceBuilt, Is.EqualTo(new[] { Path.Combine(_keptFolder, _kept.Sha) }));

            // The registration a throwaway worktree leaves lives in the common git dir, which every worktree
            // of this repository shares - including other agents' checkouts, whose own gate runs register and
            // unregister throwaway worktrees of their own while this assertion reads the list
            // (work/bench-ab/progress.md, T14). So what is asserted is this cache folder's own name, a guid
            // no other run can be using, and not the whole list. The name and not the path, because git
            // registers a worktree under the path it resolved, which is not always the path it was given.
            Assert.That(_worktreesOnceBuilt, Does.Not.Contain(Path.GetFileName(_keptFolder)));
        });
    }

    /// <summary>
    /// The race the cache documents, from the losing side: another run already holds the folder of this
    /// commit, so the rename finds the name taken and what is there is not a build this cache can use. What
    /// the caller reads is that, and not whatever the cleanup after it had to say - a cleanup that throws
    /// while a failure is on its way out replaces it, which is how git's "Filename too long" came back from a
    /// comparison whose real failure was elsewhere (work/m4-platform-input/progress.md, T10).
    /// </summary>
    [Test]
    public async Task Of_ACommitWhoseKeptBuildHasNoEcon_ThrowsNamingThatAndLeavesNoWorktree()
    {
        var sha = (await GitAsync("rev-parse", "HEAD")).Trim();
        var alreadyThere = Directory.CreateDirectory(Path.Combine(_folder, sha)).FullName;
        await File.WriteAllTextAsync(Path.Combine(alreadyThere, "not-an-econ.txt"), "what the other run kept");
        var cache = new BaseBuildCache(Worktree.Root, _folder, BuildTimeout);

        var failed = (await Assert.ThrowsAsync<InvalidOperationException>(
            () => BuiltInItsTurnAsync(cache, sha)))!;

        var worktreesAfter = await GitAsync("worktree", "list", "--porcelain");

        Assert.Multiple(() =>
        {
            Assert.That(failed.Message, Is.EqualTo($"The build kept at '{alreadyThere}' has no econ.dll."));

            // This cache folder's own name and not the whole list, for the reason
            // Of_ACommit_LeavesNothingInTheWorktreeItRanIn_AndOneFolderInTheCache gives: other checkouts register worktrees of their
            // own while this reads it.
            Assert.That(worktreesAfter, Does.Not.Contain(Path.GetFileName(_folder)));
            Assert.That(
                Directory.GetFileSystemEntries(_folder),
                Is.EqualTo(new[] { alreadyThere }),
                "The throwaway worktree the failed build ran in is still in the cache folder.");
        });
    }

    private static async Task<BaseBuild> BuiltInItsTurnAsync(BaseBuildCache cache, string commit)
    {
        using var turn = await BuildTurns.ForABuild.TakeAsync();
        return cache.Of(commit);
    }

    // The medians of what a build measured, which is what a pair is made of. One scenario says all these tests ask
    // of a build - it starts, it was optimised, and it answers with a time - and the whole suite, which runs one
    // scenario after another on one core, took minutes a pass on every run of the full gate.
    private static IEnumerable<long> MeasuredBy(BaseBuild build) =>
        new BenchPass(build.Econ, EngineSuite.Name, PassTimeout) { Only = ["engine:diag-load"] }.Measure().Values
            .Select(static measured => measured.MedianNanoseconds);

    private static string MakeACacheFolder() =>
        Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "mercator-base-build-tests", Guid.NewGuid().ToString("N"))).FullName;

    private static async Task<string> GitAsync(params string[] arguments)
    {
        var git = await Command.RunAsync(Worktree.Root, GitTimeout, "git", arguments);
        return git.ExitCode == 0
            ? git.StandardOutput
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {git.Output}");
    }
}
