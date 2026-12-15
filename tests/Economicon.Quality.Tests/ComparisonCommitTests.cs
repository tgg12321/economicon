// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The nightly job's own code (<c>.github/comparison-commit.ps1</c>): which commit of the main line the
/// nightly benchmark judges the head commit against. Driven over a history whose dates this test chose,
/// because the one way the answer can be quietly wrong - the run's own head commit, which is what a log
/// lookup answers in a fresh clone - is only visible against known dates.
/// </summary>
[Category("Slow")]
public class ComparisonCommitTests
{
    private const int Resolved = 0;

    private const int NothingOldEnough = 1;

    /// <summary>Starting pwsh takes about a second; a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    /// <summary>How old a commit must be to be compared against, as the nightly job asks for it.</summary>
    private const int ADay = 24;

    [Test]
    public async Task ComparisonCommit_OfABranchWhoseNewestCommitIsTooYoung_AnswersTheNewestOneOldEnough()
    {
        using var history = await ThreeCommitsAsync();

        var resolved = await ResolveAsync(history.Repository, "main", ADay, head: history.Shas[2]);

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Run.ExitCode, Is.EqualTo(Resolved), resolved.Run.Output);
            Assert.That(resolved.Against, Is.EqualTo(history.Shas[1]));
            Assert.That(resolved.Skip, Is.False);

            // The log of the job names the commit it resolved (goal.md, *Done when*).
            Assert.That(resolved.Run.StandardOutput, Does.Contain(history.Shas[1]));
        });
    }

    // The mistake this script exists to avoid (goal.md, *Approach*, Rejected): a CI clone's log of where a
    // ref pointed holds a single entry, the clone itself, so a log lookup answers the clone's own head and
    // the nightly benchmark would compare the main line with itself and never go red.
    [Test]
    public async Task ComparisonCommit_InACloneWhoseLogOnlyKnowsTheClone_AnswersFromHistoryAndNotFromTheLog()
    {
        using var history = await ThreeCommitsAsync();
        var clone = await history.CloneAsync();

        var resolved = await ResolveAsync(clone, "origin/main", ADay, head: history.Shas[2]);
        var fromTheLog = await Command.RunAsync(
            clone, RunTimeout, "git", "rev-parse", "main@{24.hours.ago}");

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Against, Is.EqualTo(history.Shas[1]), resolved.Run.Output);
            Assert.That(fromTheLog.StandardOutput.Trim(), Is.EqualTo(history.Shas[2]), fromTheLog.Output);
        });
    }

    // goal.md, *Done when*, **Nothing new**: a scheduled run whose main line has gained nothing in a day
    // would measure one commit twice, which says nothing about a slowdown.
    [Test]
    public async Task ComparisonCommit_WhenTheCommitItAnswersIsTheRunsOwnHead_OnAScheduledRun_SkipsAndSaysSo()
    {
        using var history = await ThreeCommitsAsync();

        var resolved = await ResolveAsync(
            history.Repository, "main", ADay, head: history.Shas[1], skipWhenItIsTheHead: true);

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Run.ExitCode, Is.EqualTo(Resolved), resolved.Run.Output);
            Assert.That(resolved.Skip, Is.True);
            Assert.That(resolved.Run.StandardOutput, Does.Contain("Nothing new"));
            Assert.That(resolved.Against, Is.EqualTo(history.Shas[1]));
        });
    }

    // A run started by hand, or on a branch the job is being tried on, is asked for: measuring one commit
    // twice is then what the person asking wants to see, and the pairs' ratio says what the noise is.
    [Test]
    public async Task ComparisonCommit_WhenTheCommitItAnswersIsTheRunsOwnHead_AndNothingAsksToSkip_DoesNot()
    {
        using var history = await ThreeCommitsAsync();

        var resolved = await ResolveAsync(history.Repository, "main", ADay, head: history.Shas[1]);

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Run.ExitCode, Is.EqualTo(Resolved), resolved.Run.Output);
            Assert.That(resolved.Skip, Is.False);
            Assert.That(resolved.Against, Is.EqualTo(history.Shas[1]));
        });
    }

    // A checkout with too little history - the depth a job fetches is one line of the workflow - would leave
    // the benchmark nothing to compare against. It is a failure and not a skip: nothing was measured and
    // nobody asked for that.
    [Test]
    public async Task ComparisonCommit_WhenNoCommitOfTheBranchIsOldEnough_ExitsRed_NamingTheBranchAndTheAge()
    {
        using var history = await ThreeCommitsAsync();

        var resolved = await ResolveAsync(history.Repository, "main", ADay * 365, head: history.Shas[2]);

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Run.ExitCode, Is.EqualTo(NothingOldEnough));
            Assert.That(resolved.Run.Output, Does.Contain("main").And.Contain("8760 hours"));
            Assert.That(resolved.Against, Is.Null);
        });
    }

    // One commit three days old, one a day and a half old, one an hour old. Against a day, the middle one is
    // the only right answer: the oldest is not the newest one old enough, and the newest is not old enough.
    private static Task<GitHistory> ThreeCommitsAsync() =>
        GitHistory.OfAsync(
            ("three days before now", TimeSpan.FromHours(72)),
            ("a day and a half before now", TimeSpan.FromHours(36)),
            ("an hour before now", TimeSpan.FromHours(1)));

    private static async Task<Resolution> ResolveAsync(
        string repository, string branch, int hoursOld, string head, bool skipWhenItIsTheHead = false)
    {
        var outputs = Path.Combine(
            Path.GetTempPath(), $"economicon-nightly-outputs-{Guid.NewGuid():N}.txt");
        List<string> arguments =
        [
            "-NoProfile",
            "-File",
            Path.Combine(Worktree.Root, ".github", "comparison-commit.ps1"),
            "-Repository",
            repository,
            "-Branch",
            branch,
            "-HoursOld",
            hoursOld.ToString(CultureInfo.InvariantCulture),
            "-Head",
            head,
            "-Outputs",
            outputs,
        ];
        if (skipWhenItIsTheHead)
        {
            arguments.Add("-SkipWhenItIsTheHead");
        }

        var run = await Command.RunAsync(Worktree.Root, RunTimeout, "pwsh", [.. arguments]);
        try
        {
            var written = File.Exists(outputs) ? File.ReadAllLines(outputs) : [];
            var skip = string.Equals(ValueOf(written, "skip"), "true", StringComparison.Ordinal);
            return new Resolution(run, ValueOf(written, "against"), skip);
        }
        finally
        {
            File.Delete(outputs);
        }
    }

    // The job's outputs as GitHub reads them back: one `name=value` a line.
    private static string? ValueOf(string[] written, string name) =>
        written
            .FirstOrDefault(line => line.StartsWith($"{name}=", StringComparison.Ordinal))
            ?[(name.Length + 1)..];

    /// <summary>What one run of the script said: what it printed, and the two outputs it wrote.</summary>
    private sealed record Resolution(CommandResult Run, string? Against, bool Skip);
}
