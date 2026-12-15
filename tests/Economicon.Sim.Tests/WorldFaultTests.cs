// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A world whose tick failed remembers how it failed and refuses to run another tick: what the world itself
/// says about the fault, what the failing <see cref="World.Advance"/> still throws, and what the Advance
/// after it is refused with.
/// </summary>
public class WorldFaultTests
{
    // The tick the system of these worlds throws on, late enough that a fault naming tick 0 is not the
    // default of a field nobody set.
    private const long FailingTick = 2;

    // What ThrowingSystem throws, which the fault carries word for word.
    private const string Thrown = "This system cannot do its work.";
    private const string ThrownType = "System.InvalidOperationException";

    private static readonly NamespacedId Module = new("a:mod");
    private static readonly NamespacedId System = new("a:breaks");

    /// <summary>
    /// The bug this catches: a world reporting a fault it does not have, so every host of a healthy world
    /// reads one and refuses to go on.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseTicksAllFinished_IsNone()
    {
        using var host = new WorldHost();
        var world = host.Build([OneSystem(new NothingSystem())]);

        Advance(world, FailingTick + 1);

        Assert.That(world.Fault, Is.Null);
    }

    /// <summary>
    /// The bug this catches: a fault that names the tick about to run, the system that ran before the one
    /// that threw, or an exception's own wording lost, so a host cannot say where to look.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseSystemThrew_NamesTheTickTheSystemItsModuleAndWhatItThrew()
    {
        using var host = new WorldHost();
        var world = host.Build([OneSystem(new ThrowingSystem(FailingTick))]);
        Advance(world, FailingTick);

        Assert.Throws<InvalidOperationException>(world.Advance);

        var fault = world.Fault;
        Assert.That(fault, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(fault!.Tick, Is.EqualTo(FailingTick));
            Assert.That(fault.Source, Is.EqualTo(System));
            Assert.That(fault.Module, Is.EqualTo(Module));
            Assert.That(fault.ErrorType, Is.EqualTo(ThrownType));
            Assert.That(fault.ErrorMessage, Is.EqualTo(Thrown));
        });
    }

    /// <summary>
    /// The bug this catches: the fault taking the failing call's own exception over, so every host that
    /// reads the type or the message of what a tick threw reads the refusal instead.
    /// </summary>
    [Test]
    public void Advance_OfTheTickWhoseSystemThrew_StillThrowsWhatTheSystemThrewAndLeavesTheTickUnfinished()
    {
        using var host = new WorldHost();
        var world = host.Build([OneSystem(new ThrowingSystem(FailingTick))]);
        Advance(world, FailingTick);
        var trailed = world.HashTrail.Count;

        // Exactly the type the system threw: a WorldFaultedException, which derives from it, would not match.
        var failed = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Message, Is.EqualTo(Thrown));
            Assert.That(world.Tick, Is.EqualTo(FailingTick));
            Assert.That(world.HashTrail.Count, Is.EqualTo(trailed));
        });
    }

    /// <summary>
    /// The bug this catches: a faulted world running the failed tick again, which a host reads as a tick that
    /// happened on a world holding half of the failed one's writes.
    /// </summary>
    [Test]
    public void Advance_OfAFaultedWorld_IsRefusedWithTheFaultAndSaysToRestore()
    {
        using var host = new WorldHost();
        var world = host.Build([OneSystem(new ThrowingSystem(FailingTick))]);
        Advance(world, FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);

        var refused = Assert.Throws<WorldFaultedException>(world.Advance);

        Assert.Multiple(() =>
        {
            // Derived from InvalidOperationException, so a host that already catches one still catches this.
            Assert.That(refused, Is.InstanceOf<InvalidOperationException>());
            Assert.That(refused!.RefusedCall, Is.EqualTo(nameof(World.Advance)));
            Assert.That(refused.Fault, Is.SameAs(world.Fault));
            Assert.That(refused.InnerException, Is.InstanceOf<InvalidOperationException>());
            Assert.That(refused.InnerException!.Message, Is.EqualTo(Thrown));
            Assert.That(
                refused.Message,
                Is.EqualTo(
                    "Advance was refused: this world faulted on tick 2, where 'a:breaks' of module 'a:mod' "
                    + $"failed with {ThrownType}: {Thrown} Restore the world from a save or snapshot to run "
                    + "it on."));
            Assert.That(world.Tick, Is.EqualTo(FailingTick));
        });
    }

    /// <summary>
    /// The bug this catches: a world still faulted after a restore has put back the state the failed tick
    /// wrote over, so a host that did the one thing that gets a world back can never run it again.
    /// </summary>
    [Test]
    public void Fault_OfAWorldRestoredFromBeforeItFailed_IsNoneAndTheWorldRunsOn()
    {
        using var host = new WorldHost();
        var threw = false;
        var world = host.Build([OneSystem(new ContextSystem((in SystemContext _) =>
        {
            if (!threw)
            {
                threw = true;
                throw new InvalidOperationException(Thrown);
            }
        }))]);
        var saved = SavedWorldState.Of(world);
        Assert.Throws<InvalidOperationException>(world.Advance);

        world.Restore(saved);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault, Is.Null);
            Assert.That(world.Tick, Is.EqualTo(1));
        });
    }

    // The one system of the worlds above, under the module and ID their faults are read against.
    private static SystemsModule OneSystem(ISystem system) =>
        new(Module.ToString(), [new SystemDeclaration(System, SystemPhase.Update, system)]);

    private static void Advance(World world, long ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
