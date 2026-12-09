// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class WorldInvariantTests
{
    // Long enough that a world checking at any interval this repo uses would have checked many times over.
    private const int HundredTicks = 100;

    // Three invariants in two modules, with IDs that no module registers in ID order: check order is the
    // engine's, not the one the modules happened to add them in.
    private static readonly string[] InCheckOrder = ["core:money", "engine:bounds", "mod:stock"];

    [Test]
    public void Build_WithNoInvariants_ListsNone()
    {
        using var host = new WorldHost();

        var world = host.Build([new SystemsModule("a:mod", [])]);

        Assert.That(world.InvariantCount, Is.EqualTo(0));
    }

    [Test]
    public void Build_WithAModulesInvariants_ListsThemWithTheirIds()
    {
        using var host = new WorldHost();

        var world = host.Build(TwoModules());

        Assert.That(CheckOrder(world), Is.EqualTo(InCheckOrder));
    }

    [Test]
    public void Build_WithAnInvariant_NamesTheModuleThatRegisteredIt()
    {
        using var host = new WorldHost();

        var world = host.Build(TwoModules());

        Assert.Multiple(() =>
        {
            Assert.That(world.GetInvariant(0).Module, Is.EqualTo(new NamespacedId("a:mod")));
            Assert.That(world.GetInvariant(1).Module, Is.EqualTo(new NamespacedId("b:other")));
            Assert.That(world.GetInvariant(2).Module, Is.EqualTo(new NamespacedId("a:mod")));
        });
    }

    [Test]
    public void Build_WithTheInvariantsRegisteredInReverse_PutsThemInTheSameCheckOrder()
    {
        using var host = new WorldHost();

        var world = host.Build(TwoModules(inReverse: true));

        Assert.That(CheckOrder(world), Is.EqualTo(InCheckOrder));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(7)]
    public void Build_WithACheckInterval_GivesTheWorldThatInterval(int interval)
    {
        using var host = new WorldHost(checkInterval: interval);

        var world = host.Build(TwoModules());

        Assert.That(world.CheckInterval, Is.EqualTo(interval));
    }

    [Test]
    public void Build_WithNoCheckInterval_GivesTheWorldAWorldThatNeverChecks()
    {
        using var host = new WorldHost();

        var world = host.Build(TwoModules());

        Assert.That(world.CheckInterval, Is.EqualTo(0));
    }

    [Test]
    public void Advance_WithNoCheckInterval_ChecksNoInvariantEvenOneThatWouldFail()
    {
        using var host = new WorldHost();
        var broken = new BrokenInvariant();
        var world = host.Build(
            [new InvariantsModule("a:mod", [InvariantsModule.Invariant("core:money", broken)])]);

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => Advance(world, HundredTicks));
            Assert.That(broken.Checks, Is.EqualTo(0));
        });
    }

    [Test]
    public void GetInvariant_PastTheLastInvariant_IsRefused()
    {
        using var host = new WorldHost();
        var world = host.Build(TwoModules());

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => world.GetInvariant(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => world.GetInvariant(-1));
        });
    }

    // The two modules are handed over in the reverse of their own ID order as well, so neither the module
    // order nor the order inside a module can be what the list comes out in.
    private static IReadOnlyList<IModule> TwoModules(bool inReverse = false)
    {
        var mod = new InvariantsModule(
            "a:mod",
            [InvariantsModule.Invariant("mod:stock"), InvariantsModule.Invariant("core:money")],
            inReverse);
        var other = new InvariantsModule("b:other", [InvariantsModule.Invariant("engine:bounds")]);
        return inReverse ? [other, mod] : [mod, other];
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    private static string[] CheckOrder(World world)
    {
        var ids = new string[world.InvariantCount];
        for (var order = 0; order < ids.Length; order++)
        {
            ids[order] = world.GetInvariant(order).Id.ToString();
        }

        return ids;
    }
}
