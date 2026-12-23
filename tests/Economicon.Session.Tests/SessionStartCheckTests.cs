// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;
using TestMod.Authority;

namespace Economicon.Session.Tests;

/// <summary>
/// What a group of peers refuses before any peer has ticked: a world that runs a system of the authority
/// tier or holds decimal numbers, whose results hold on one machine alone, and peers whose content is not
/// the same game: another pack, another load order, the same packs and modules with something edited inside
/// one of them, or another version of a module (goal.md, Done when 3).
/// </summary>
[TestFixture]
internal sealed class SessionStartCheckTests
{
    private const int ScenarioTicks = 5;

    // One more module than a claim carries (SessionStartClaim.MostModules, internal to the engine).
    private const int TooManyModules = 257;

    private static readonly ModuleVersion Patched = new(1, 1, 0);

    private static readonly FingerprintedPack SampleMod =
        new("testpack.mod", new PackVersion(1, 0, 0));

    private static readonly FingerprintedPack Core = new("core", new PackVersion(2, 0, 0));

    // The one assembly that mod's pack brings, and the two builds of it under the same version, as the hash
    // over the bytes each was loaded from.
    private const string TheModsAssembly = "code/TestMod.dll";
    private const ulong TheFirstBuild = 0x0A77_196A_8F3F_31F7;
    private const ulong TheRebuild = 0x8899_459E_4853_F7C3;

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

    [Test]
    public void Build_APeerMissingAPackTheOrderingPeerLoaded_RefusesTheGroupNamingThePackAndItsVersion()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule()), other.Build(new DriftModule())],
            [Loaded([Core, SampleMod]), Loaded([Core])]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo(ContentDifference.ThePackList));
            Assert.That(refused.Peer, Is.EqualTo(1));
            Assert.That(refused.Expected, Is.EqualTo("pack \'testpack.mod\' 1.0.0"));
            Assert.That(refused.Found, Is.EqualTo("pack \'testpack.mod\' missing"));
        });
    }

    [Test]
    public void Build_APeerLoadingTheSamePacksInAnotherOrder_RefusesTheGroupNamingThePosition()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule()), other.Build(new DriftModule())],
            [Loaded([Core, SampleMod]), Loaded([SampleMod, Core])]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo(ContentDifference.ThePackList));
            Assert.That(refused.Expected, Does.Contain("\'core\'").And.Contains("position 1 of 2"));
            Assert.That(refused.Found, Does.Contain("\'testpack.mod\'").And.Contains("position 1 of 2"));
        });
    }

    /// <summary>
    /// Catches a session that compares only the names of what was loaded: two peers with the same packs at
    /// the same versions, one of them with a number edited inside a def, play two different games.
    /// </summary>
    [Test]
    public void Build_APeerWhoseDefsDifferUnderTheSamePacks_RefusesTheGroupNamingTheContentHash()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule()), other.Build(new DriftModule())],
            [Loaded([SampleMod], contentHash: 0x1111_1111_1111_1111),
             Loaded([SampleMod], contentHash: 0x2222_2222_2222_2222)]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo(ContentDifference.TheContentHash));
            Assert.That(refused.Expected, Is.EqualTo("0x1111111111111111"));
            Assert.That(refused.Found, Is.EqualTo("0x2222222222222222"));
        });
    }

    /// <summary>
    /// The one thing a version number cannot catch: two peers on the same packs, the same modules and the
    /// same defs, one of them running a mod rebuilt under its old version. Refused before either peer ticks,
    /// naming the mod, its assembly and both hashes.
    /// </summary>
    [Test]
    public void Build_APeerRunningAnotherBuildOfAModsCode_RefusesTheGroupNamingTheModAndBothHashes()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new DriftModule()), other.Build(new DriftModule())],
            [LoadedWithCodeHashedTo(TheFirstBuild), LoadedWithCodeHashedTo(TheRebuild)]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo(ContentDifference.ThePackCode), "what differs");
            Assert.That(refused.Peer, Is.EqualTo(1), "the peer that claimed the other build");
            Assert.That(
                refused.Expected,
                Does.Contain(SampleMod.Id).And.Contain(TheModsAssembly).And.Contain("0A77196A8F3F31F7"),
                "the build the ordering peer runs");
            Assert.That(refused.Found, Does.Contain("8899459E4853F7C3"), "the build the other peer runs");
            Assert.That(refused.Message, Does.Contain(SampleMod.Id), "the message names the mod");
        });
    }

    [Test]
    public void Build_APeerClaimingOtherContent_CarriesBothWholeFingerprintsInTheRefusal()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var loaded = new[] { Loaded([Core, SampleMod]), Loaded([Core]) };
        var setup = Setup([ordering.Build(new DriftModule()), other.Build(new DriftModule())], loaded);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.ExpectedContent, Is.EqualTo(loaded[0].WithItsParts()));
            Assert.That(refused.FoundContent, Is.EqualTo(loaded[1].WithItsParts()));
            Assert.That(refused.Message, Does.Contain(loaded[0].WithItsParts()));
            Assert.That(refused.Message, Does.Contain(loaded[1].WithItsParts()));
        });
    }

    // What a peer claims when that mod's pack brought code: the same packs, modules and defs on both sides,
    // and one assembly whose bytes hashed to what the case names.
    private static ContentFingerprint LoadedWithCodeHashedTo(ulong hash) =>
        ContentFingerprint.Of(
            [SampleMod],
            Plays.Named([new DriftModule()]),
            [new FingerprintedCode(SampleMod.Id, TheModsAssembly, hash)],
            contentHash: 0xABCD_EF01_2345_6789);

    // What a peer claims when it loaded packs: the modules of these tests, under the packs the case names.
    private static ContentFingerprint Loaded(
        IReadOnlyList<FingerprintedPack> packs, ulong contentHash = 0xABCD_EF01_2345_6789) =>
        ContentFingerprint.Of(packs, Plays.Named([new DriftModule()]), [], contentHash);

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
        Setup(worlds, Plays.FingerprintsOf(modules));

    private static PeerGroupBuilder Setup(World[] worlds, IReadOnlyList<ContentFingerprint> fingerprints) =>
        new(worlds)
        {
            SlotCount = worlds.Length,
            TurnDelay = 2,
            CommandTypes = [],
            Fingerprints = fingerprints,
        };
}
