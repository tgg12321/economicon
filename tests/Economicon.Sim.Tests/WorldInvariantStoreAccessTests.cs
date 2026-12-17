// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A rule declares the stores it reads, as a system does, and it never writes one: a run that checks its
/// rules has to leave the same world behind as a run that does not (design section 9). The world's access
/// check holds a rule to that, and a rule that reaches further is named along with the store it reached for.
/// </summary>
public class WorldInvariantStoreAccessTests
{
    private const string Module = "a:mod";
    private const string Store = "a:ledger";
    private const int HundredTicks = 100;

    [Test]
    public void Advance_WithARuleThatReadsTheStoreItDeclared_ChecksIt()
    {
        using var host = new WorldHost();
        var module = Ruled(LedgerRuleAccess.ReadsWhatItDeclared);
        var world = host.Build([module]);

        Advance(world, ticks: 3);

        Assert.That(module.Rule!.Checks, Is.EqualTo(3));
    }

    [Test]
    public void Advance_WithARuleThatReadsAStoreItDidNotDeclare_FailsNamingTheRuleAndTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([Ruled(LedgerRuleAccess.ReadsWithoutDeclaringIt)]);

        var failure = Assert.Throws<InvariantThrewException>(world.Advance);

        Assert.That(failure.Invariant, Is.EqualTo(new NamespacedId("a:mod-rule")));
        Assert.That(failure.Module, Is.EqualTo(new NamespacedId(Module)));
        Assert.That(
            failure.InnerException,
            Is.TypeOf<StoreAccessException>().With.Message.Contains("a:mod-rule").And.Message.Contains(Store));
    }

    [Test]
    public void Advance_WithARuleThatWritesTheStoreItDeclared_FailsNamingTheRuleAndTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([Ruled(LedgerRuleAccess.WritesIt)]);

        var failure = Assert.Throws<InvariantThrewException>(world.Advance);

        Assert.That(failure.Invariant, Is.EqualTo(new NamespacedId("a:mod-rule")));
        Assert.That(
            failure.InnerException,
            Is.TypeOf<StoreAccessException>().With.Message.Contains("a:mod-rule").And.Message.Contains(Store));
    }

    [Test]
    public void Build_WithARuleThatDeclaresAStoreNoModuleRegistered_FailsNamingTheRuleAndTheStore()
    {
        using var host = new WorldHost();
        var module = new InvariantsModule(
            Module, [InvariantsModule.Invariant("a:rule", new NothingInvariant(), "a:nothing")]);

        var failure = Assert.Throws<WorldLoadException>(() => host.Build([module]));

        Assert.That(
            failure.Message,
            Does.Contain("a:rule").And.Contain("a:nothing").And.Contain("no module registered"));
    }

    // A rule that only reads leaves nothing behind, so the stores hash the same whether the world checked
    // them or not: the one proof that a debug run and a released run of the same world agree.
    [Test]
    public void Advance_WithTheRulesCheckedAndWithThemOff_LeavesTheSameHashTrail()
    {
        using var checking = new WorldHost();
        using var notChecking = new WorldHost(checkInterval: 0);
        var debugRun = checking.Build([Ruled(LedgerRuleAccess.ReadsWhatItDeclared)]);
        var releasedRun = notChecking.Build([Ruled(LedgerRuleAccess.ReadsWhatItDeclared)]);

        var trailOfTheDebugRun = WorldTrail.After(debugRun, HundredTicks);

        Assert.That(debugRun.CheckInterval, Is.EqualTo(1));
        Assert.That(WorldTrail.After(releasedRun, HundredTicks), Is.EqualTo(trailOfTheDebugRun));
    }

    private static LedgerModule Ruled(LedgerRuleAccess access) =>
        new(Module, Store, ruleAccess: access);

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
