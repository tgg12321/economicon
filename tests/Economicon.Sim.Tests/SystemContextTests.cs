// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class SystemContextTests
{
    private const string OneSystem = "a:one";

    [Test]
    public void Advance_WithASystem_HandsItTheWorldsSeed()
    {
        using var host = new WorldHost(seed: 11);
        var system = new RecordingSystem([]);
        var world = host.Build([ModuleOfOneSystem(system)]);

        world.Advance();

        Assert.That(system.LastSeed.Value, Is.EqualTo(host.Seed.Value));
    }

    // What the seed on the context is for: a draw a system takes through it is the stream keyed by the world's
    // seed, that system's ID, the entity and the tick, and nothing else.
    [Test]
    public void Advance_WithASystem_HandsItASeedThatDrawsItsOwnStream()
    {
        using var host = new WorldHost(seed: 11);
        var system = new RecordingSystem([]);
        var world = host.Build([ModuleOfOneSystem(system)]);

        world.Advance();

        var expected = RandomSource
            .ForEntity(host.Seed, new NamespacedId(OneSystem), RecordingSystem.DrawnEntity, tick: 0)
            .NextBits();
        Assert.That(system.LastDraw, Is.EqualTo(expected));
    }

    [Test]
    public void Advance_Twice_HandsTheSecondTickTheDrawOfThatTick()
    {
        using var host = new WorldHost(seed: 11);
        var system = new RecordingSystem([]);
        var world = host.Build([ModuleOfOneSystem(system)]);

        world.Advance();
        world.Advance();

        var expected = RandomSource
            .ForEntity(host.Seed, new NamespacedId(OneSystem), RecordingSystem.DrawnEntity, tick: 1)
            .NextBits();
        Assert.That(system.LastDraw, Is.EqualTo(expected));
    }

    private static SystemsModule ModuleOfOneSystem(ISystem system) =>
        new("a:mod", [new SystemDeclaration(new NamespacedId(OneSystem), SystemPhase.Update, system)]);
}
