// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a child measuring one scenario of a suite is given of the line the run was started with, so the
/// scenario is measured, judged and recorded under what was asked for (goal.md, <c>Done when</c>, item 2).
/// Read off the command line each child was started with, which a child that could not be started at all
/// carries into the one failure its scenario is left with (<see cref="ScenarioPass"/>): no process is started
/// here, and every word the parent composed is still in the report.
/// </summary>
// Measured allocations need the same isolation as the other command tests, even with a fake clock.
[NonParallelizable]
internal sealed class BenchChildOptionsTests
{
    /// <summary>A launch no machine can start, so what is read is the line, not a child's answer.</summary>
    private static readonly EconLaunch NoChildCanStart = new("econ-that-is-on-no-machine-7a2c51", []);

    /// <summary>
    /// Every option of the verb that changes what a pass measures, how it is judged or where it writes
    /// reaches the child, and the baseline file reaches it as the absolute path the parent resolved, never as
    /// the relative one the line held. <c>--record</c> reaches only the scenario this machine has nowhere to
    /// record yet: a child asked to record a scenario that already has a baseline would refuse the whole line.
    /// </summary>
    [Test]
    public void Run_ARunThatAskedForEveryOption_GivesEachOfThemToEveryChild()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var pictures = folder.FilePath("pictures");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        BenchCommand.Run(
            [
                "test", "--baselines", path, "--record", "--pictures", pictures, "--hitch-over", "250",
                "--nightly", "--visible-window", "--frames-in-flight", "3", "--trace-fences",
            ],
            output,
            error,
            clock,
            TestBench.Host,
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ],
            NoChildCanStart,
            askedForOneProcess: false);

        var said = output.ToString();
        var asked = $"bench test --json --for-a-suite-run --baselines {path}";
        var shape = $"--pictures {pictures} --hitch-over 250 --nightly --visible-window "
            + "--frames-in-flight 3 --trace-fences";
        Assert.That(said, Does.Contain($"{asked} {shape} --only test:one"));
        Assert.That(said, Does.Contain($"{asked} --record {shape} --only test:two"));
    }

    /// <summary>
    /// A run that asked for nothing but a suite gives its children the baseline file alone: the default read
    /// under the folder econ was run in, as the absolute path the parent resolved and reported.
    /// </summary>
    [Test]
    public void Run_ARunThatAskedForNothing_GivesEveryChildTheBaselineFileAlone()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        BenchCommand.Run(
            ["test", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ],
            NoChildCanStart,
            askedForOneProcess: false);

        Assert.That(
            output.ToString(),
            Does.Contain($"bench test --json --for-a-suite-run --baselines {path} --only test:one")
                .And.Contain($"bench test --json --for-a-suite-run --baselines {path} --only test:two"));
    }
}
