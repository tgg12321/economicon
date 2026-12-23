// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb's suite dispatch (<see cref="BenchSuites"/>): every suite the engine's own scenarios declare is
/// a suite <c>econ bench</c> runs, and a name that is no suite says which they are. A suite whose scenarios
/// exist with no branch here is a scene nothing can run - which is what the first test below catches, for
/// <c>engine-render</c> and for the next suite a goal adds.
/// </summary>
// Nothing here measures or starts a suite's pass, so no fixture's clock or byte count is disturbed by it;
// it runs beside the others.
public class BenchSuitesTests
{
    private const int UsageError = 2;

    // A pass of any of these suites is minutes of ticks, a GPU or a window, and what is asked here is only
    // whether the name reaches one. So the run is stopped by a pair of options that say nothing together,
    // which the verb reads after the suite the command line named has been made and before anything is
    // measured - the same probe SdlStaysUnloadedTests uses, and refused in a Debug build as in a Release one.
    private static readonly string[] StoppedBeforeMeasuring = ["--against", "HEAD", "--record"];

    /// <summary>
    /// The suites of every scenario the engine brings, each named once: the dispatch below must reach all of
    /// them, and a suite added to either list without a branch arrives here on its own.
    /// </summary>
    public static IEnumerable<string> EverySuiteTheEnginesScenariosDeclare()
    {
        using var engine = new EngineSuite();
        using var idle = new IdleGameSuite();
        using var presentation = new PresentationSuite();
        using var acceptance = new PresentationAcceptance();

        return engine.Scenarios()
            .Concat(idle.Scenarios())
            .Concat(presentation.Scenarios())
            .Concat(acceptance.Scenarios())
            .Select(scenario => scenario.Name[..scenario.Name.IndexOf(':', StringComparison.Ordinal)])
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    [TestCaseSource(nameof(EverySuiteTheEnginesScenariosDeclare))]
    public void Bench_EverySuiteTheEnginesScenariosDeclare_ReachesThatSuiteAndNotTheUnknownSuiteMessage(
        string suite)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            [.. new[] { "bench", suite }, .. StoppedBeforeMeasuring], output, error, new StandingClock());

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Not.Contain("Unknown suite"));
            Assert.That(error.ToString(), Does.Contain("Nothing was measured"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    // Every suite, so a reader given a name the verb does not know is told all of what it does know - the
    // rendering suite among them, which is the one no option of the verb mentions.
    [Test]
    public void Bench_ANameThatIsNoSuite_NamesEverySuiteTheVerbRuns()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        // The overload the program itself calls: no scenario is handed in, so the suites it knows are the
        // engine's own. It measures nothing, so the clock standing still says nothing about the test.
        var exitCode = Program.Run(["bench", "nosuchsuite"], output, error, new StandingClock());

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(),
            Does.StartWith(
                $"Unknown suite 'nosuchsuite'. Suites: {EngineSuite.Name}, {EngineSuite.RenderSuiteName}, "
                + $"{IdleGameSuite.Name}, {PresentationSuite.Name}, {PresentationAcceptance.Name}"));
        Assert.That(output.ToString(), Is.Empty);
    }
}
