// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

// Apart from the fixtures that run in parallel: this one measures allocation, and the runtime charges a table
// it shares between threads to whichever thread is calling when another thread's calls fill it (progress.md, T16).
[NonParallelizable]
public class DiagLoadBenchmarkTests
{
    [Test]
    public void Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread()
    {
        // Far fewer ticks than the benchmark's 10,000, so a Debug build stays inside the fast tier's second.
        var cost = DiagLoadBenchmark.Run(warmUpTicks: 100, measuredTicks: 50);

        Assert.That(cost.ThreadBytes, Is.Zero);
        Assert.That(cost.Median, Is.GreaterThan(TimeSpan.Zero));
        Assert.That(cost.Percentile99, Is.GreaterThanOrEqualTo(cost.Median));
        Assert.That(cost.Maximum, Is.GreaterThanOrEqualTo(cost.Percentile99));
    }

    // The benchmark is a program of its own, so its numbers are econ's only while it runs with econ's settings
    // (the garbage collector's and the JIT's). Both files are beside these tests through the project references.
    [Test]
    public void RuntimeSettings_AreTheOnesEconRunsWith() =>
        Assert.That(RuntimeSettingsOf("Economicon.Benchmarks"), Is.EqualTo(RuntimeSettingsOf("econ")));

    private static string RuntimeSettingsOf(string program)
    {
        using var settings = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, $"{program}.runtimeconfig.json")));
        return settings.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties").GetRawText();
    }
}
