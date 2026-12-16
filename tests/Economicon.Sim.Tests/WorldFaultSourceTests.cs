// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Every kind of tick failure faults the world, and the fault names where the tick was when it failed: the
/// system that threw, the engine step that threw outside any system, or the invariant whose rule failed. The
/// failing call still throws its own exception, and the first fault is the one the world keeps.
/// </summary>
public class WorldFaultSourceTests
{
    // The engine's own steps of a tick, as a fault names them: a step is not a system, so it carries the
    // engine's module rather than a pack's.
    private const string CommandStep = "engine:apply-commands";
    private const string CommandModule = "engine:commands";
    private const string StructuralChangeStep = "engine:apply-structural-changes";
    private const string EntitiesModule = "engine:entities";

    // Rows of the acting module's ledger the postings go to, and what each posts.
    private const int Row = 0;
    private const long Amount = 1;

    /// <summary>
    /// The bug this catches: a fault blaming the last system of the tick, or no source at all, for a failure
    /// in the step that applies commands, which sends a host looking at a system that did its work.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseActionThrewApplyingACommand_NamesTheCommandStepAndItsModule()
    {
        using var host = new WorldHost();
        var world = host.Build([new ActingModule((ledger, _) => new FailingPostingAction(ledger, failsOnApply: 1))]);
        Act(world, sequence: 0);

        var failed = Assert.Throws<InvalidOperationException>(world.Advance);
        var refused = Assert.Throws<WorldFaultedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Message, Is.EqualTo(FailingPostingAction.Failure));
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId(CommandStep)));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId(CommandModule)));
            Assert.That(refused!.Message, Does.Contain($"'{CommandStep}' of module '{CommandModule}'"));
        });
    }

    /// <summary>
    /// The bug this catches: a failure in the step that applies a tick's spawns and removals blamed on a
    /// system or on the tick at large, so a host reads a fault that names nothing it can look at.
    /// </summary>
    [Test]
    public void Fault_OfAWorldThatSpawnedPastTheEntityIdBound_NamesTheStructuralChangeStepAndNoSystem()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:spawning",
        [
            Herding.Declared("b:spawner", SystemPhase.Update, (in SystemContext context) =>
            {
                for (var each = 0; each <= WorldHost.MaximumLiveEntityIds; each++)
                {
                    context.Spawn(herd.Trees).Set(herd.Age, each);
                }
            }),
        ])]);

        Assert.Throws<InvalidOperationException>(world.Advance);
        var refused = Assert.Throws<WorldFaultedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId(StructuralChangeStep)));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId(EntitiesModule)));
            Assert.That(refused!.Message, Does.Contain($"'{StructuralChangeStep}' of module '{EntitiesModule}'"));
            Assert.That(refused.Message, Does.Not.Contain("b:spawner"));
        });
    }

    /// <summary>
    /// The bug this catches: a world whose tick failed on a capacity its own system asked past not faulting
    /// at all, or faulting under the engine's name, so the pack that overran a limit is never named.
    /// </summary>
    [Test]
    public void Fault_OfAWorldThatPublishedPastTheEventCapacity_NamesThePublishingSystemAndItsModule()
    {
        const int Capacity = 3;
        using var host = new WorldHost(eventCapacity: Capacity);
        var world = host.Build([new SignalsModule("a:signals", posted =>
        [
            new SystemDeclaration(
                new NamespacedId("a:publish"),
                SystemPhase.Update,
                new ContextSystem((in SystemContext context) =>
                {
                    for (var each = 0; each <= Capacity; each++)
                    {
                        posted.Publish(in context, new Signal(each, each));
                    }
                })),
        ])]);

        Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId("a:publish")));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId("a:signals")));
        });
    }

    /// <summary>
    /// The bug this catches: an invariant failure blamed on the engine's tick step, which hides the one thing
    /// a host wants from it: which rule the tick broke.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseInvariantFailed_NamesTheInvariantAndItsModule()
    {
        var ran = false;
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([
            Watching((in SystemContext _) => ran = true),
            new InvariantsModule(
                "a:rules",
                [InvariantsModule.Invariant("a:never-kept", new FailingInvariant("the rule the tick broke"))]),
        ]);

        Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId("a:never-kept")));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId("a:rules")));
            Assert.That(ran, Is.True);
            Assert.That(world.Fault.ErrorType, Is.EqualTo(typeof(InvariantFailedException).FullName));
        });
    }

    /// <summary>
    /// The bug this catches: an invariant that threw rather than reported leaving a fault that names no
    /// invariant, so the two ways a rule can fail do not read the same to a host.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseInvariantThrew_NamesTheInvariantAndItsModule()
    {
        var ran = false;
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([
            Watching((in SystemContext _) => ran = true),
            new InvariantsModule("a:rules", [InvariantsModule.Invariant("a:throws", new BrokenInvariant())]),
        ]);

        Assert.Throws<InvariantThrewException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId("a:throws")));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId("a:rules")));
            Assert.That(ran, Is.True);
            Assert.That(world.Fault.ErrorType, Is.EqualTo(typeof(InvariantThrewException).FullName));
        });
    }

    /// <summary>
    /// The bug this catches: arithmetic that overflowed in a system faulting under the engine's tick step
    /// because the engine turns it into an invariant failure on the way out, so the system that cannot hold
    /// its own numbers is never named.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseSystemOverflowed_NamesTheSystemAndItsModule(
        [Values(OverflowSource.Fixed64Arithmetic, OverflowSource.MoneyHelper, OverflowSource.CheckedLong)]
        OverflowSource source)
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([new SystemsModule(
            "a:sums",
            [new SystemDeclaration(new NamespacedId("a:adds"), SystemPhase.Update, new Overflowing(source))])]);

        Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId("a:adds")));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId("a:sums")));
        });
    }

    /// <summary>
    /// The bug this catches: arithmetic that overflowed while checking a rule named as a system or as the
    /// tick, so a host cannot tell which of the two overflowed.
    /// </summary>
    [Test]
    public void Fault_OfAWorldWhoseInvariantOverflowed_NamesTheInvariantAndItsModule()
    {
        var ran = false;
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build([
            Watching((in SystemContext _) => ran = true),
            new InvariantsModule(
                "a:rules",
                [InvariantsModule.Invariant("a:sums-up", new Overflowing(OverflowSource.CheckedLong))]),
        ]);

        Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId("a:sums-up")));
            Assert.That(world.Fault.Module, Is.EqualTo(new NamespacedId("a:rules")));
            Assert.That(ran, Is.True);
        });
    }

    /// <summary>
    /// The bug this catches: a refused call overwriting the fault with itself, so the world ends up blaming
    /// the refusal on the engine and the failure that really broke the world is lost.
    /// </summary>
    [Test]
    public void Fault_OfAWorldRefusedMoreThanOnce_IsStillTheFirstFailure()
    {
        using var host = new WorldHost();
        var world = host.Build([new SystemsModule(
            "a:mod",
            [new SystemDeclaration(new NamespacedId("a:breaks"), SystemPhase.Update, new ThrowingSystem(0))])]);
        Assert.Throws<InvalidOperationException>(world.Advance);
        var first = world.Fault;

        Assert.Throws<WorldFaultedException>(world.Advance);
        Assert.Throws<WorldFaultedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(world.Fault, Is.SameAs(first));
            Assert.That(world.Fault!.Source, Is.EqualTo(new NamespacedId("a:breaks")));
            Assert.That(world.Fault.ErrorType, Is.EqualTo("System.InvalidOperationException"));
            Assert.That(world.Fault.ErrorMessage, Is.EqualTo("This system cannot do its work."));
        });
    }

    // A module whose one system runs and does nothing, so a world's invariants are checked after a system
    // really ran: without it, a fault naming no system would prove nothing about where the fault came from.
    private static SystemsModule Watching(ContextSystem.Act act) =>
        new("a:watchers",
            [new SystemDeclaration(new NamespacedId("a:watches"), SystemPhase.Update, new ContextSystem(act))]);

    private static void Act(World world, long sequence) =>
        world.Submit(
            new NamespacedId(ActingModule.Act),
            playerSlot: 0,
            targetTick: 0,
            sequence,
            new Posting(Row, Amount),
            Posting.Write);
}
