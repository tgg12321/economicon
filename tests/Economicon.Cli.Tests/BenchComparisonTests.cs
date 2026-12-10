// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The ways an A/B comparison ends before it has measured anything: a base build that cannot be had, and a
/// build of this engine with no econ.dll of its own to measure. Nothing here starts a process, so these are
/// in the fast tier; the comparison itself is driven end to end against two fixture builds, in
/// Economicon.Quality.Tests' ComparedBuildsTests.
/// </summary>
public class BenchComparisonTests
{
    // Design section 9: 0 ok, 1 a scenario failed, 2 a usage error, 3 an engine error.
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const int Seed = 4242;

    /// <summary>Never reached: every test here fails before a pass is run.</summary>
    private static readonly TimeSpan PassTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// A file that is really there, so the guard on this build's own econ passes and a test reaches what it
    /// is about. It is never run: no test here gets as far as a pass.
    /// </summary>
    private static readonly string AnEconThatExists = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    /// <summary>
    /// A tick maximum far heavier than any real scenario's, so that the limit <see cref="PassTimeLimit"/>
    /// derives from <see cref="TheSuite"/> is nowhere near the flat two minutes the verb used to hand over,
    /// nor near the engine suite's own derived limit: 110 ticks of two seconds, three times over for a
    /// slower machine, plus two minutes of cold start, is 13 minutes. With TestBench.Budget's 2 ms maximum
    /// the derived limit would be 120.66 s, two thirds of a second from the old constant, and the assertion
    /// below would hold against either of them.
    /// </summary>
    private static readonly TickBudget TwoSecondsATick = new(
        Median: TimeSpan.FromSeconds(2),
        Percentile99: TimeSpan.FromSeconds(2),
        Maximum: TimeSpan.FromSeconds(2));

    /// <summary>
    /// The suite the comparison holds the judged build's runs to. Never run: no test here measures, so
    /// nothing looks up a scenario's budget to judge a tick by. Its size and its maximum are read all the
    /// same, by the stuck-detector the verb derives from the suite it was handed.
    /// </summary>
    private static readonly BenchmarkScenario[] TheSuite =
        [new("engine:diag-load", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TwoSecondsATick, static _ => static _ => { })];

    // The one link the end-to-end tests cannot see: they build a comparison themselves, so nothing else
    // would notice if the verb handed its own facts to the wrong parameters.
    [Test]
    public void Against_ACommitish_IsAComparisonOfThatCommitCarryingTheMachineAndItsProcessors()
    {
        var comparison = BenchComparison.Against(
            "HEAD", "engine", TestBench.Machine, TestBench.AllowedProcessors, TheSuite);

        Assert.That(comparison.Suite, Is.EqualTo("engine"));
        Assert.That(comparison.Machine, Is.EqualTo(TestBench.Machine));
        Assert.That(comparison.AllowedProcessors, Is.EqualTo(TestBench.AllowedProcessors));
        Assert.That(comparison.Scenarios, Is.EqualTo(TheSuite));
        Assert.That(comparison.Pairs, Is.EqualTo(PairedRuns.DefaultPairs));

        // The stuck-detector is read off the suite the verb was handed, and not a flat two minutes: that
        // constant stopped healthy passes on hosted runners three pushes in a row (PassTimeLimit).
        Assert.That(comparison.PassTimeout, Is.EqualTo(PassTimeLimit.OfAPassOf(TheSuite)));
    }

    [Test]
    public void Run_ACommitishTheBaseBuildDoesNotKnow_SaysSoAndExitsTwo()
    {
        var comparison = ComparisonWhoseBaseBuild(
            static () => throw NotACommit("nosuchcommit"));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = comparison.Run(output, error, json: false);

        // The whole of what the owner is told, and not a part of it: what was printed here used to end with
        // " (Parameter 'commitish')", the name of a C# parameter of this engine's, which no reader of a
        // mistyped ref can make anything of (work/bench-ab/progress.md, T17).
        Assert.That(
            error.ToString(),
            Is.EqualTo(
                "'nosuchcommit' is not a commit that the repository at 'here' knows. Nothing was built."
                + Environment.NewLine));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(UsageError));
    }

    [Test]
    public void Run_ABaseBuildThatCouldNotBeMade_SaysSoAndExitsThree()
    {
        var comparison = ComparisonWhoseBaseBuild(
            static () => throw new InvalidOperationException("The build of 09c406d at 'there' failed."));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = comparison.Run(output, error, json: false);

        Assert.That(error.ToString(), Does.Contain("The build of 09c406d at 'there' failed."));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(EngineError));
    }

    // A published single-file or ahead-of-time econ has no econ.dll beside it, and a pass is `dotnet
    // econ.dll`: such a build can measure itself but cannot be measured in a process of its own. Said in
    // those words and not as a pass that measured nothing, which is what running one anyway would report.
    [Test]
    public void Run_ThisBuildHasNoEconOfItsOwn_SaysSoAndExitsThreeWithoutRunningAPass()
    {
        var comparison = new BenchComparison(
            "engine",
            TestBench.Machine,
            TestBench.AllowedProcessors,
            static () => new BaseBuild("09c406d", AnEconThatExists, Built: false),
            Path.Combine(Path.GetTempPath(), "no-such-econ-6f2a1c.dll"),
            TheSuite,
            PairedComparison.LeastPairs,
            Seed,
            PassTimeout);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = comparison.Run(output, error, json: false);

        Assert.That(
            error.ToString(),
            Does.Contain("needs its econ.dll").And.Contain("no-such-econ-6f2a1c.dll"));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(EngineError));
    }

    // What BaseBuildCache.Of throws for a commit-ish git does not know, word for word and carrying no
    // parameter name, as the real one carries none (BaseBuildCacheTests): its message is then the whole of
    // what the verb prints.
    private static NotACommitException NotACommit(string commitish) =>
        new($"'{commitish}' is not a commit that the repository at 'here' knows. Nothing was built.");

    private static BenchComparison ComparisonWhoseBaseBuild(Func<BaseBuild> baseBuild) =>
        new(
            "engine",
            TestBench.Machine,
            TestBench.AllowedProcessors,
            baseBuild,
            AnEconThatExists,
            TheSuite,
            PairedComparison.LeastPairs,
            Seed,
            PassTimeout);
}
