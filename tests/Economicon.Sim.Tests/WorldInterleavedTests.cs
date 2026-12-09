// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldInterleavedTests
{
    private const int Ticks = 3;

    /// <summary>
    /// Two worlds of the same modules, advanced turn and turn about in one process, each have to come out
    /// exactly as the one world advanced on its own: nothing a tick touches may be shared between them, and
    /// nothing may depend on which world ran last.
    /// </summary>
    [Test]
    public void Advance_OfTwoWorldsTurnAndTurnAbout_GivesEachWhatOneWorldAdvancedAloneGives()
    {
        IReadOnlyList<IModule> modules = [new LoggingModule(), new CountingModule()];
        using var aloneHost = NewHost();
        using var firstHost = NewHost();
        using var secondHost = NewHost();
        var alone = aloneHost.Build(modules);
        var first = firstHost.Build(modules);
        var second = secondHost.Build(modules);

        AdvanceTicks(alone);
        AdvanceInTurn(first, second);

        var wanted = FactsOf(aloneHost, alone);
        AssertSameAs(wanted, FactsOf(firstHost, first));
        AssertSameAs(wanted, FactsOf(secondHost, second));
    }

    // A clock that moves on every reading, so the per-system times a world records are not all zero and a
    // world reading another world's clock would show up as a different time.
    private static WorldHost NewHost() => new(timedTicks: Ticks, clockStep: 3);

    private static void AdvanceTicks(World world)
    {
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
        }
    }

    private static void AdvanceInTurn(World first, World second)
    {
        for (var tick = 0; tick < Ticks; tick++)
        {
            first.Advance();
            second.Advance();
        }
    }

    private static WorldFacts FactsOf(WorldHost host, World world)
    {
        var order = new NamespacedId[world.SystemCount];
        var times = new long[world.SystemCount * world.TimedTickCount];
        for (var at = 0; at < world.SystemCount; at++)
        {
            order[at] = world.GetSystem(at);
            for (var tick = 0; tick < world.TimedTickCount; tick++)
            {
                times[(tick * world.SystemCount) + at] = world.GetSystemTime(at, tick);
            }
        }

        var samples = new long[host.Metrics.SampleCount];
        var sampledTicks = new long[host.Metrics.SampleCount];
        for (var sample = 0; sample < samples.Length; sample++)
        {
            samples[sample] = host.Metrics.GetValue(series: 0, sample);
            sampledTicks[sample] = host.Metrics.GetTick(sample);
        }

        return new WorldFacts(order, host.Lines(), samples, sampledTicks, times);
    }

    private static void AssertSameAs(WorldFacts wanted, WorldFacts got)
    {
        Assert.That(got.Order, Is.EqualTo(wanted.Order));
        Assert.That(got.Lines, Is.EqualTo(wanted.Lines));
        Assert.That(got.Samples, Is.EqualTo(wanted.Samples));
        Assert.That(got.SampledTicks, Is.EqualTo(wanted.SampledTicks));
        Assert.That(got.Times, Is.EqualTo(wanted.Times));

        // A world that had recorded nothing would pass every comparison above.
        Assert.That(got.Lines, Is.Not.Empty);
        Assert.That(got.Times, Has.Some.GreaterThan(0));
    }

    private sealed record WorldFacts(
        NamespacedId[] Order, string[] Lines, long[] Samples, long[] SampledTicks, long[] Times);
}
