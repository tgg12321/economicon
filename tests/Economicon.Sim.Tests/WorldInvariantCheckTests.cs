// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// What a world does with its invariants once it is given a check interval: which ticks reach them, what they
// see when they get there, and what a broken rule does to the tick.
public class WorldInvariantCheckTests
{
    private const int Ticks = 30;
    private const string NoCulture = WhileTheCultureIs.Invariant;

    // Both rules TwoBrokenRules breaks, in check order, each as its invariant, module, tick and message.
    private static readonly string[] BothBrokenRules =
    [
        "core:money a:mod 0 money is not conserved",
        "mod:stock b:other 0 stock went negative",
    ];

    // Over 30 ticks, the ticks whose number is a multiple of seven.
    private static readonly long[] EverySeventhTick = [0, 7, 14, 21, 28];

    // The rule the tests below break; it keeps nothing, so one of it serves every world.
    private static readonly IInvariant Broken = new FailingInvariant("money is not conserved");

    [Test]
    public void Advance_WithACheckEveryTick_ChecksOnEveryTickOfTheRun()
    {
        using var host = new WorldHost(checkInterval: 1);
        var recording = new RecordingInvariant();
        var world = host.Build([OneInvariant(recording)]);

        Advance(world, Ticks);

        Assert.That(recording.CheckedOn, Is.EqualTo(Enumerable.Range(0, Ticks).Select(tick => (long)tick)));
    }

    [Test]
    public void Advance_WithACheckEverySeventhTick_ChecksOnTheTicksThatAreMultiplesOfSeven()
    {
        using var host = new WorldHost(checkInterval: 7);
        var recording = new RecordingInvariant();
        var world = host.Build([OneInvariant(recording)]);

        Advance(world, Ticks);

        Assert.That(recording.CheckedOn, Is.EqualTo(EverySeventhTick));
    }

    [Test]
    public void Advance_WithAnInvariantReadingWhatASystemWrote_ReadsThisTicksValue()
    {
        using var host = new WorldHost(checkInterval: 1);
        var witness = new SameTickWitness();
        var world = host.Build(
            [
                new SystemsModule("a:mod", [new SystemDeclaration(new("a:writes"), SystemPhase.Update, witness)]),
                OneInvariant(witness),
            ]);

        Advance(world, Ticks);

        // A check that read a tick-old value would have reported a failure, which would have thrown.
        Assert.That(witness.Checks, Is.EqualTo(Ticks));
    }


    [Test]
    public void Advance_WithTwoBrokenRules_ThrowsOneFailureListingBothInCheckOrder()
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build(TwoBrokenRules());

        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(failed!.Tick, Is.EqualTo(0));
            Assert.That(Reported(failed), Is.EqualTo(BothBrokenRules));
        });
    }

    [Test]
    public void Advance_WithARuleThatBreaksBetweenTwoChecks_ReportsTheTickThatCheckedIt()
    {
        using var host = new WorldHost(checkInterval: 7);
        var breaksAtFive = new FailingInvariant("money is not conserved", notBefore: 5);
        var world = host.Build(
            [new InvariantsModule("a:mod", [InvariantsModule.Invariant("core:money", breaksAtFive)])]);

        // Ticks 0 to 6: only tick 0 is checked, and the rule still held then.
        Advance(world, 7);
        var failed = Assert.Throws<InvariantFailedException>(world.Advance);

        // The next check is tick 7, so that is the tick the failure belongs to, not the tick it broke on.
        Assert.That(failed!.Tick, Is.EqualTo(7));
    }

    [TestCase(NoCulture)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Advance_WithBrokenRules_SaysTheSameInEveryRunAndCulture(string culture)
    {
        using var firstHost = new WorldHost(checkInterval: 1);
        using var secondHost = new WorldHost(checkInterval: 1);
        var first = firstHost.Build(TwoBrokenRules());
        var second = secondHost.Build(TwoBrokenRules());

        using var _ = new WhileTheCultureIs(culture);
        var one = Assert.Throws<InvariantFailedException>(first.Advance);
        var other = Assert.Throws<InvariantFailedException>(second.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(one!.Message, Is.EqualTo(
                "The world broke 2 of its rules on tick 0: invariant 'core:money' of module 'a:mod' says "
                + "\"money is not conserved\"; invariant 'mod:stock' of module 'b:other' says "
                + "\"stock went negative\"."));
            Assert.That(other!.Message, Is.EqualTo(one.Message));
        });
    }

    [Test]
    public void Advance_WithABrokenRule_LeavesTheTickUnfinished()
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build(TwoBrokenRules());

        Assert.Throws<InvariantFailedException>(world.Advance);

        // The tick did not finish, so it is still the tick the world would run next.
        Assert.That(world.Tick, Is.EqualTo(0));
    }

    [Test]
    public void Advance_WithAnInvariantThatThrows_IsAnEngineErrorNamingTheInvariantAndItsModule()
    {
        using var host = new WorldHost(checkInterval: 1);
        var broken = new BrokenInvariant();
        var world = host.Build(
            [new InvariantsModule("a:mod", [InvariantsModule.Invariant("core:money", broken)])]);

        var threw = Assert.Throws<InvariantThrewException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(threw!.Invariant, Is.EqualTo(new NamespacedId("core:money")));
            Assert.That(threw.Module, Is.EqualTo(new NamespacedId("a:mod")));
            Assert.That(threw.Tick, Is.EqualTo(0));
            Assert.That(threw.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(threw.Message, Is.EqualTo(
                "Invariant 'core:money' of module 'a:mod' threw on tick 0: "
                + "The rule this invariant checks is never kept."));
        });
    }

    // How many checks a run made is read off the world rather than worked out again from the interval and
    // the tick count, so a run report that says how often a world's rules were checked states a fact the
    // world kept (work/m2-invariants-bundles/progress.md, T7).
    [Test]
    public void ChecksRun_AfterARunCheckingEverySeventhTick_CountsTheChecksThatRan()
    {
        using var host = new WorldHost(checkInterval: 7);
        var world = host.Build([OneInvariant(new RecordingInvariant())]);

        Advance(world, Ticks);

        Assert.That(world.ChecksRun, Is.EqualTo(EverySeventhTick.Length));
    }

    [Test]
    public void ChecksRun_AfterARunWithChecksOff_IsZero()
    {
        using var host = new WorldHost(checkInterval: 0);
        var world = host.Build([OneInvariant(new RecordingInvariant())]);

        Advance(world, Ticks);

        Assert.That(world.ChecksRun, Is.Zero);
    }

    // The check that found a broken rule ran: a report saying how many checks a run made counts the one that
    // ended it, so the count and the failure's tick agree.
    [Test]
    public void ChecksRun_AfterACheckThatFoundABrokenRule_CountsThatCheck()
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build(TwoBrokenRules());

        Assert.Throws<InvariantFailedException>(world.Advance);

        Assert.That(world.ChecksRun, Is.EqualTo(1));
    }

    [Test]
    public void Fail_OutsideACheckTheWorldAskedFor_IsRefused()
    {
        var outsideAnyCheck = default(InvariantContext);

        Assert.Throws<InvalidOperationException>(() => outsideAnyCheck.Fail("money is not conserved"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void Fail_WithNothingToSay_IsRefused(string? message)
    {
        using var host = new WorldHost(checkInterval: 1);
        var world = host.Build(
            [new InvariantsModule("a:mod", [InvariantsModule.Invariant("core:money", new FailingInvariant(message!))])]);

        // Misusing the context is a bug in the invariant, so it reaches the caller as one.
        var threw = Assert.Throws<InvariantThrewException>(world.Advance);

        Assert.That(threw!.InnerException, Is.InstanceOf<ArgumentException>());
    }

    // Two modules, so the two broken rules come from different packs and check order is not registration order.
    private static IReadOnlyList<IModule> TwoBrokenRules() =>
        [
            new InvariantsModule(
                "b:other", [InvariantsModule.Invariant("mod:stock", new FailingInvariant("stock went negative"))]),
            new InvariantsModule(
                "a:mod", [InvariantsModule.Invariant("core:money", Broken)]),
        ];

    private static string[] Reported(InvariantFailedException failed)
    {
        var reported = new string[failed.Failures.Count];
        for (var i = 0; i < reported.Length; i++)
        {
            var failure = failed.Failures[i];
            reported[i] = FormattableString.Invariant(
                $"{failure.Invariant} {failure.Module} {failure.Tick} {failure.Message}");
        }

        return reported;
    }

    private static InvariantsModule OneInvariant(IInvariant invariant) =>
        new("b:other", [InvariantsModule.Invariant("core:money", invariant)]);

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
