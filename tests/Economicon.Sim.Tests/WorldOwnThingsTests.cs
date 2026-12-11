// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldOwnThingsTests
{
    [Test]
    public void Build_WithTheWorldsSeed_GivesTheWorldThatSeed()
    {
        using var host = new WorldHost(seed: 7);

        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(world.Seed.Value, Is.EqualTo(7UL));
    }

    [Test]
    public void Build_WithTheWorldsLog_GivesTheWorldThatLog()
    {
        using var host = new WorldHost();

        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(world.Log, Is.SameAs(host.Log));
    }

    [Test]
    public void Build_WithTheWorldsMetricSampler_GivesTheWorldThatSampler()
    {
        using var host = new WorldHost();

        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(world.Metrics, Is.SameAs(host.Metrics));
    }

    [Test]
    public void Build_WithTheWorldsProfiler_GivesTheWorldThatProfiler()
    {
        using var host = new WorldHost();

        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(world.Profiler, Is.SameAs(host.Profiler));
    }

    [Test]
    public void Build_WithTheHostsClock_TakesItsTimestampFrequencyFromIt()
    {
        using var host = new WorldHost();

        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(world.TimestampFrequency, Is.EqualTo(host.Time.Frequency));
    }

    [Test]
    public void Build_WithAnEntityIdBound_GivesTheWorldAnAllocatorOfItsOwn()
    {
        using var host = new WorldHost();

        var world = host.Build([new SystemsModule("a:mod", [])]);
        var allocated = world.Entities.Allocate();

        Assert.That(allocated.Slot, Is.Zero);
        Assert.That(world.Entities.LiveCount, Is.EqualTo(1));
    }

    [Test]
    public void Build_WithAnEntityIdBound_BoundsTheWorldsAllocatorByIt()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule("a:mod", [])]);
        for (var i = 0; i < WorldHost.MaximumLiveEntityIds; i++)
        {
            world.Entities.Allocate();
        }

        Assert.Throws<InvalidOperationException>(() => world.Entities.Allocate());
    }

    [Test]
    public void Build_TwiceFromTheSameModules_GivesEachWorldItsOwnEntityIds()
    {
        using var host = new WorldHost();
        using var secondHost = new WorldHost();
        var modules = new IModule[] { new SystemsModule("a:mod", []) };

        var first = host.Build(modules);
        var second = secondHost.Build(modules);

        first.Entities.Allocate();
        Assert.That(second.Entities.LiveCount, Is.Zero);
    }
}
