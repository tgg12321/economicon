// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>Run each host rate with exclusive access to SDL and the allocation counter.</summary>
[NonParallelizable]
public class HostLoadScenarioTests
{
    [Test]
    [Category("Slow")]
    public void HostGpu([Values(10, 20, 40, 0)] int rate)
    {
        using var suite = new PresentationSuite();
        var name = rate == 0 ? "presentation:host-paused" : FormattableString.Invariant($"presentation:host-{rate}");
        var scenario = suite.Scenarios().Single(one => string.Equals(one.Name, name, StringComparison.Ordinal));
        var run = scenario.Start(TimeProvider.System);
        var bytes = Testing.Allocation.Measure(scenario.WarmUpTicks, scenario.MeasuredTicks, i => run(i));
        Assert.That(bytes, Is.Zero);
        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        Assert.That(report.GetProperty("backend").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("device").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("sdlVersion").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("requestedRate").GetInt32(), Is.EqualTo(rate));
        Assert.That(report.GetProperty("appliedRate").GetInt32(), Is.EqualTo(rate));
        Assert.That(report.GetProperty("paused").GetBoolean(), Is.EqualTo(rate == 0));
        Assert.That(report.GetProperty("publicationWaits").GetInt64(), Is.Zero);
        Assert.That(report.GetProperty("responses").GetInt32(), Is.Positive);
        if (rate != 0)
        {
            Assert.That(report.GetProperty("slowTickMilliseconds").GetDouble(), Is.GreaterThanOrEqualTo(50));
        }

        var frame = report.GetProperty("frame");
        var id = frame.GetProperty("hostFrame").GetInt64();
        Assert.That(frame.GetProperty("publicationTicks").GetProperty("bench:host").GetInt64(), Is.GreaterThanOrEqualTo(0));
        Assert.That(frame.GetProperty("responseFrame").GetInt64(), Is.EqualTo(id));
        Assert.That(frame.GetProperty("pumpedFrame").GetInt64(), Is.EqualTo(id));
        Assert.That(frame.GetProperty("responseLatencyMilliseconds").GetDouble(), Is.Positive);
        Assert.That(frame.GetProperty("render").GetProperty("completedFrame").GetInt64(), Is.EqualTo(id));
    }
}
