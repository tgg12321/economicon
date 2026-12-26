// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

// Measured allocations need the same isolation as the other command tests, even with a fake clock.
[NonParallelizable]
internal sealed class BenchOnlyTests
{
    [TestCase("test:one")]
    [TestCase("test:two", "test:one")]
    public void Of_OnlyOptions_PreservesEveryFullScenarioName(params string[] names)
    {
        var arguments = new List<string>();
        foreach (var name in names)
        {
            arguments.Add("--only");
            arguments.Add(name);
        }

        var options = BenchOptions.Of("test", arguments.ToArray());

        Assert.That(options, Is.Not.Null);
        Assert.That(options!.Value.Only, Is.EqualTo(names));
    }

    [TestCase("test:missing")]
    [TestCase("one")]
    [TestCase("other:one")]
    [TestCase("test:ONE")]
    public void Bench_UnknownOnlyName_ExitsTwoAndListsTheSuitesScenarios(string name)
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--only", "test:one", "--only", name], output, error, clock,
            static () => throw new InvalidOperationException("The host must not be read."),
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            TestBench.FiftyMicrosecondTicks(clock, "other:one"));

        Assert.That(exitCode, Is.EqualTo(2));
        Assert.That(error.ToString(), Is.EqualTo(
            $"Unknown scenario '{name}'. Scenarios: test:one, test:two{Environment.NewLine}"));
        Assert.That(output.ToString(), Is.Empty);
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void Bench_OnlySelectedScenarios_RunsAndReportsThoseScenariosAlone(bool json, bool several)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        // A run that selects one scenario measures it in a process of its own and looks its baseline up under
        // the plain identity; a run that selects two measures them in one process here, because a scenario
        // handed in by code has no child to be measured in, and looks them up under that pass's own shape
        // (TestBench.BesideTheRestOfItsSuite).
        var measuredUnder = several ? TestBench.BesideTheRestOfItsSuite : null;
        foreach (var name in new[] { "test:one", "test:two", "test:skipped" })
        {
            baselines.Record(
                TestBench.Machine, name, new ScenarioBaseline(50_000, 50_000, 50_000), measuredUnder);
        }

        string[] format = json ? ["--json"] : [];
        string[] extra = several ? ["--only", "test:two"] : [];
        var run = TestBench.Run(
            ["bench", "test", "--baselines", path, .. format, .. extra,
                "--only", "test:one", "--only", "test:one"],
            clock =>
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                new BenchmarkScenario(
                    "test:skipped", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    static _ => throw new InvalidOperationException("An unselected scenario ran.")),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ]);

        Assert.That(run.ExitCode, Is.Zero);
        Assert.That(run.Error, Is.Empty);
        Assert.That(run.Output, Does.Contain("test:one").And.Not.Contain("test:skipped"));
        Assert.That(run.Output.Contains("test:two", StringComparison.Ordinal), Is.EqualTo(several));
        if (json)
        {
            using var report = JsonDocument.Parse(run.Output);
            Assert.That(report.RootElement.GetProperty("scenarios").GetArrayLength(), Is.EqualTo(several ? 2 : 1));
            Assert.That(report.RootElement.GetProperty("scenarios")[0].GetProperty("scenario").GetString(),
                Is.EqualTo("test:one"));
            Assert.That(report.RootElement.GetProperty("failed").GetInt32(), Is.Zero);
        }
    }
}
