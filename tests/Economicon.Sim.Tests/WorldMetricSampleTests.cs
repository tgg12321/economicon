// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldMetricSampleTests
{
    private static readonly long[] TheLastTickOfEachTen = [9, 19, 29];

    [Test]
    public void Advance_WhenTheTickIsOver_HasSampledWhatEveryPhaseOfThatTickRecorded()
    {
        using var host = new WorldHost();
        var world = host.Build([new PhaseCountingModule()]);

        world.Advance();

        Assert.That(host.Metrics.SampleCount, Is.EqualTo(1));
        Assert.That(host.Metrics.GetSeriesName(0), Is.EqualTo(PhaseCountingModule.Counter));

        // One per phase, the last phase's own system included: a world that sampled before Publish's systems
        // would report four.
        Assert.That(host.Metrics.GetValue(series: 0, sample: 0), Is.EqualTo(PhaseCountingModule.Phases.Length));
    }

    [Test]
    public void Advance_Twice_GivesEachTickItsOwnSample()
    {
        using var host = new WorldHost();
        var world = host.Build([new PhaseCountingModule()]);

        world.Advance();
        world.Advance();

        Assert.That(host.Metrics.SampleCount, Is.EqualTo(2));
        Assert.That(host.Metrics.GetTick(0), Is.Zero);
        Assert.That(host.Metrics.GetTick(1), Is.EqualTo(1));
        Assert.That(host.Metrics.GetValue(series: 0, sample: 1), Is.EqualTo(PhaseCountingModule.Phases.Length));
    }

    /// <summary>
    /// How often a world's metrics are published is its host's to say, through the sampler it hands the
    /// world: with one of every ten ticks, thirty ticks publish three times, each sample what its ten ticks
    /// added, and nothing in between.
    /// </summary>
    [Test]
    public void Advance_WithASamplerOfEveryTenTicks_PublishesAtEveryTenthTickWhatThoseTenTicksAdded()
    {
        using var host = new WorldHost(ticksPerSample: 10);
        var world = host.Build([new PhaseCountingModule()]);

        AdvanceTicks(world, 30);

        Assert.That(host.Metrics.SampleCount, Is.EqualTo(3));
        Assert.That(SampledTicksOf(host), Is.EqualTo(TheLastTickOfEachTen));
        Assert.That(SampledValuesOf(host), Is.All.EqualTo(10 * PhaseCountingModule.Phases.Length));
    }

    [TestCase(9)]
    [TestCase(15)]
    public void Advance_WithASamplerOfEveryTenTicks_PublishesNothingBetweenTwoTenthTicks(int ticks)
    {
        using var host = new WorldHost(ticksPerSample: 10);
        var world = host.Build([new PhaseCountingModule()]);

        AdvanceTicks(world, ticks);

        Assert.That(host.Metrics.SampleCount, Is.EqualTo(ticks / 10));
    }

    [Test]
    public void Advance_OfAWorldWithNoSystems_StillSamplesTheTick()
    {
        using var host = new WorldHost();
        var world = host.Build([]);

        world.Advance();

        Assert.That(host.Metrics.SampleCount, Is.EqualTo(1));
        Assert.That(host.Metrics.GetTick(0), Is.Zero);
    }

    private static void AdvanceTicks(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    private static long[] SampledTicksOf(WorldHost host)
    {
        var ticks = new long[host.Metrics.SampleCount];
        for (var sample = 0; sample < ticks.Length; sample++)
        {
            ticks[sample] = host.Metrics.GetTick(sample);
        }

        return ticks;
    }

    private static long[] SampledValuesOf(WorldHost host)
    {
        var values = new long[host.Metrics.SampleCount];
        for (var sample = 0; sample < values.Length; sample++)
        {
            values[sample] = host.Metrics.GetValue(series: 0, sample);
        }

        return values;
    }
}
