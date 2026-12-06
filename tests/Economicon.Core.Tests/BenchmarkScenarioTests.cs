// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class BenchmarkScenarioTests
{
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMilliseconds(2));

    [Test]
    public void Constructor_ANameTickCountsAndABudget_KeepsThem()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 100, measuredTicks: 10_000, Budget, static _ => static _ => { });

        Assert.That(
            (scenario.Name, scenario.WarmUpTicks, scenario.MeasuredTicks, scenario.Budget),
            Is.EqualTo(("testmod:workshop", 100, 10_000, Budget)));
    }

    [Test]
    public void Start_HandedAClock_ReturnsTheTickTheScenarioMadeWithIt()
    {
        var clock = new FakeTime();
        TimeProvider? handed = null;
        var ticksRun = new List<long>();
        var scenario = new BenchmarkScenario(
            "testmod:workshop",
            warmUpTicks: 0,
            measuredTicks: 1,
            Budget,
            time =>
            {
                handed = time;
                return ticksRun.Add;
            });

        var runTick = scenario.Start(clock);
        runTick(7);

        Assert.That(handed, Is.SameAs(clock));
        Assert.That(ticksRun, Is.EqualTo([7L]));
    }

    [TestCase("workshop")]
    [TestCase(":workshop")]
    [TestCase("testmod:")]
    [TestCase("testmod:workshop:cold")]
    public void Constructor_NameNotPackName_ThrowsNamingTheScenario(string name)
    {
        Assert.That(
            () => new BenchmarkScenario(name, warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.ArgumentException.With.Message.StartsWith($"Benchmark scenario '{name}' must be named 'pack:name'."));
    }

    [Test]
    public void Constructor_NoName_ThrowsNamingName()
    {
        Assert.That(
            () => new BenchmarkScenario(name: null!, warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("name"));
    }

    [Test]
    public void Constructor_NoStart_ThrowsNamingStart()
    {
        Assert.That(
            () => new BenchmarkScenario("testmod:workshop", warmUpTicks: 0, measuredTicks: 1, Budget, start: null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("start"));
    }

    // The median of no tick is no number.
    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_NoMeasuredTick_ThrowsNamingMeasuredTicks(int measuredTicks)
    {
        Assert.That(
            () => new BenchmarkScenario("testmod:workshop", warmUpTicks: 0, measuredTicks, Budget, static _ => static _ => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("measuredTicks"));
    }

    [Test]
    public void Constructor_FewerWarmUpTicksThanNone_ThrowsNamingWarmUpTicks()
    {
        Assert.That(
            () => new BenchmarkScenario(
                "testmod:workshop", warmUpTicks: -1, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("warmUpTicks"));
    }
}
