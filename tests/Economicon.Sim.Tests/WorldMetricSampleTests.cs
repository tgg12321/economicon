// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldMetricSampleTests
{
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

    [Test]
    public void Advance_OfAWorldWithNoSystems_StillSamplesTheTick()
    {
        using var host = new WorldHost();
        var world = host.Build([]);

        world.Advance();

        Assert.That(host.Metrics.SampleCount, Is.EqualTo(1));
        Assert.That(host.Metrics.GetTick(0), Is.Zero);
    }
}
