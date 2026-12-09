// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldServicesTests
{
    [Test]
    public void Register_WhileAWorldIsBuilt_IsHandedThatWorldsLog()
    {
        using var host = new WorldHost();
        var module = new CountingModule();

        host.Build([module]);

        Assert.That(module.Log, Is.SameAs(host.Log));
    }

    [Test]
    public void Register_WhileAWorldIsBuilt_IsHandedThatWorldsMetricSampler()
    {
        using var host = new WorldHost();
        var module = new CountingModule();

        host.Build([module]);

        Assert.That(module.Metrics, Is.SameAs(host.Metrics));
    }

    [Test]
    public void Register_WhileAWorldIsBuilt_IsHandedThatWorldsProfiler()
    {
        using var host = new WorldHost();
        var module = new CountingModule();

        host.Build([module]);

        Assert.That(module.Profiler, Is.SameAs(host.Profiler));
    }

    [Test]
    public void Build_TwiceFromTheSameModule_MakesEachWorldASystemOfItsOwn()
    {
        using var first = new WorldHost();
        using var second = new WorldHost();
        var module = new CountingModule();

        first.Build([module]);
        second.Build([module]);

        Assert.That(module.Made, Has.Count.EqualTo(2));
        Assert.That(module.Made[0], Is.Not.SameAs(module.Made[1]));
    }

    [Test]
    public void Advance_OfTwoWorldsBuiltFromTheSameModule_RecordsOnlyIntoTheSamplerOfTheWorldThatRan()
    {
        using var first = new WorldHost();
        using var second = new WorldHost();
        var module = new CountingModule();
        var one = first.Build([module]);
        var other = second.Build([module]);

        one.Advance();
        one.Advance();
        other.Advance();

        // Each tick closes its own world's sample, so a system recording on the other world's sampler would
        // show up as a tick that counted two runs, or none.
        Assert.That(first.Metrics.GetSeriesName(0), Is.EqualTo(CountingSystem.Runs));
        Assert.That(first.Metrics.SampleCount, Is.EqualTo(2));
        Assert.That(first.Metrics.GetValue(series: 0, sample: 0), Is.EqualTo(1));
        Assert.That(first.Metrics.GetValue(series: 0, sample: 1), Is.EqualTo(1));
        Assert.That(second.Metrics.SampleCount, Is.EqualTo(1));
        Assert.That(second.Metrics.GetValue(series: 0, sample: 0), Is.EqualTo(1));
    }
}
