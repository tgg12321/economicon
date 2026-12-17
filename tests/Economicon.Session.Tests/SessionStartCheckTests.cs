// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using TestMod.Authority;

namespace Economicon.Session.Tests;

/// <summary>
/// What a group of peers refuses before any peer has ticked: a world that runs a system of the authority
/// tier or holds decimal numbers, whose results hold on one machine alone, and peers that do not run the
/// same modules at the same versions (goal.md, Done when 3).
/// </summary>
[TestFixture]
internal sealed class SessionStartCheckTests
{
    private const int ScenarioTicks = 5;

    // One more module than a claim carries (SessionStartClaim.MostModules, internal to the engine).
    private const int TooManyModules = 257;

    private static readonly ModuleVersion Patched = new(1, 1, 0);

    [Test]
    public void Build_AWorldRunningAnAuthorityTierSystem_RefusesTheGroupNamingTheSystem()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new ClimateModule()), other.Build(new ClimateModule())],
            [[new ClimateModule()], [new ClimateModule()]]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.That(refused!.Message, Does.Contain("authority:warming").And.Contains("tier A"));
    }

    /// <summary>
    /// Catches a session that only looks at the tier a system comes from: a world whose stores hold decimal
    /// numbers gives the same results on the one machine that ran it, so peers of it would drift apart
    /// whatever tier their systems are stamped with.
    /// </summary>
    [Test]
    public void Build_AWorldWhoseStoreHoldsDecimalNumbers_RefusesTheGroupNamingTheStore()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new TideModule()), other.Build(new TideModule())],
            [[new TideModule()], [new TideModule()]]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("play:tide-heights").And.Contains("decimal numbers"));
            Assert.That(refused.Peer, Is.EqualTo(0));
            Assert.That(refused.What, Is.EqualTo("a store of decimal numbers"));
            Assert.That(refused.Found, Is.EqualTo("play:tide-heights"));
            Assert.That(refused.Expected, Is.Null);
        });
    }

    [Test]
    public void Build_APeerAtAnotherVersionOfAModule_RefusesTheGroupNamingTheModuleAndBothVersions()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule(), new TradeRulesModule()),
             other.Build(new DriftModule(), new TradeRulesModule(Patched))],
            [[new DriftModule(), new TradeRulesModule()],
             [new DriftModule(), new TradeRulesModule(Patched)]]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("play:traderules").And.Contains("1.0.0").And.Contains("1.1.0"));
            Assert.That(refused.Peer, Is.EqualTo(1));
            Assert.That(refused.Expected, Does.Contain("1.0.0"));
            Assert.That(refused.Found, Does.Contain("1.1.0"));
        });
    }

    [Test]
    public void Build_APeerMissingAModuleTheOrderingPeerLoaded_RefusesTheGroupNamingTheOneVersion()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule(), new TradeRulesModule()), other.Build(new DriftModule())],
            [[new DriftModule(), new TradeRulesModule()], [new DriftModule()]]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.Expected, Is.EqualTo("module \'play:traderules\' version 1.0.0"));
            Assert.That(refused.Found, Is.EqualTo("no module \'play:traderules\'"));
        });
    }

    [Test]
    public void Build_APeerLoadingAModuleTheOrderingPeerDidNot_RefusesTheGroupNamingTheOneVersion()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule()), other.Build(new DriftModule(), new TradeRulesModule())],
            [[new DriftModule()], [new DriftModule(), new TradeRulesModule()]]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.Expected, Is.EqualTo("no module \'play:traderules\'"));
            Assert.That(refused.Found, Is.EqualTo("module \'play:traderules\' version 1.0.0"));
        });
    }

    [Test]
    public void Build_APeerLoadingMoreModulesThanAClaimCarries_RefusesTheGroupNamingTheLimit()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var crowd = ManyTradeRules(TooManyModules);
        var setup = Setup(
            [ordering.Build(new DriftModule()), other.Build(new DriftModule())],
            [[new DriftModule()], crowd]);

        var refused = Assert.Throws<ArgumentException>(() => setup.Build());
        Assert.That(refused!.Message, Does.Contain("257").And.Contains("256"));
    }

    [Test]
    public void TryAdvance_PeersOfWholeNumberStoresAndNoAuthorityTierSystem_RunsEveryTickOnEveryPeer()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var worlds = new[]
        {
            ordering.Build(new DriftModule(), new TradeRulesModule()),
            other.Build(new DriftModule(), new TradeRulesModule()),
        };
        var group = Setup(
            worlds,
            [[new DriftModule(), new TradeRulesModule()], [new DriftModule(), new TradeRulesModule()]]).Build();

        for (var tick = 0; tick < ScenarioTicks; tick++)
        {
            Assert.That(group.TryAdvance(), Is.True);
        }

        Assert.Multiple(() =>
        {
            Assert.That(group.PeerAt(0).Tick, Is.EqualTo(ScenarioTicks));
            Assert.That(group.PeerAt(1).Tick, Is.EqualTo(ScenarioTicks));
            Assert.That(group.Mismatches, Is.Empty);
            Assert.That(worlds[1].FinalStateHash(), Is.EqualTo(worlds[0].FinalStateHash()));
        });
    }

    // One content module over and over, each at the same version: the count is what the claim refuses, not
    // what the modules are.
    private static IModule[] ManyTradeRules(int count)
    {
        var modules = new IModule[count];
        for (var module = 0; module < count; module++)
        {
            modules[module] = new TradeRulesModule();
        }

        return modules;
    }

    private static PeerGroupBuilder Setup(World[] worlds, IReadOnlyList<IReadOnlyList<IModule>> modules) =>
        new(worlds)
        {
            SlotCount = worlds.Length,
            TurnDelay = 2,
            CommandTypes = [],
            Modules = modules,
        };
}
