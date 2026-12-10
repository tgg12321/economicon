// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// How often a world built without a check interval checks its rules. The switch the access check on stores
/// uses is the only one there is: a world that checks what its systems touch checks its rules every tick,
/// and a world built for a measured or a released run checks neither unless whoever built it asked for an
/// interval. The same assertions run in Debug (the fast gate) and in Release (the full gate and CI), which is
/// what "whatever the build configuration" means: nothing in the engine reads a build symbol.
/// </summary>
public class WorldInvariantDefaultTests
{
    // Long enough that a world checking at any interval this repo uses would have checked many times over.
    private const int HundredTicks = 100;

    [Test]
    public void Build_WithNoCheckInterval_ChecksEveryTick()
    {
        using var host = new WorldHost();

        var world = host.Build([OneRule(new NothingInvariant())]);

        Assert.That(world.CheckInterval, Is.EqualTo(1));
    }

    [Test]
    public void Advance_WithNoCheckInterval_ChecksTheRulesOnEveryTick()
    {
        using var host = new WorldHost();
        var rule = new RecordingInvariant();
        var world = host.Build([OneRule(rule)]);

        Advance(world, ticks: 5);

        Assert.That(rule.CheckedOn, Is.EqualTo(new long[] { 0, 1, 2, 3, 4 }));
    }

    [Test]
    public void Build_WithNoCheckIntervalAndTheStoreAccessCheckOff_NeverChecks()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var broken = new BrokenInvariant();

        var world = host.Build([OneRule(broken)]);

        Assert.Multiple(() =>
        {
            Assert.That(world.CheckInterval, Is.EqualTo(0));
            Assert.DoesNotThrow(() => Advance(world, HundredTicks));
            Assert.That(broken.Checks, Is.EqualTo(0));
        });
    }

    [Test]
    public void Build_WithACheckIntervalAndTheStoreAccessCheckOff_ChecksAtThatInterval()
    {
        using var host = new WorldHost(checksStoreAccess: false, checkInterval: 7);
        var rule = new RecordingInvariant();

        var world = host.Build([OneRule(rule)]);
        Advance(world, ticks: 8);

        Assert.Multiple(() =>
        {
            Assert.That(world.CheckInterval, Is.EqualTo(7));
            Assert.That(rule.CheckedOn, Is.EqualTo(new long[] { 0, 7 }));
        });
    }

    [Test]
    public void Build_WithACheckIntervalOfZero_NeverChecksThoughTheStoreAccessCheckIsOn()
    {
        using var host = new WorldHost(checkInterval: 0);
        var broken = new BrokenInvariant();

        var world = host.Build([OneRule(broken)]);

        Assert.Multiple(() =>
        {
            Assert.That(world.CheckInterval, Is.EqualTo(0));
            Assert.DoesNotThrow(() => Advance(world, HundredTicks));
            Assert.That(broken.Checks, Is.EqualTo(0));
        });
    }

    private static InvariantsModule OneRule(IInvariant rule) =>
        new InvariantsModule("a:mod", [InvariantsModule.Invariant("a:rule", rule)]);

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
