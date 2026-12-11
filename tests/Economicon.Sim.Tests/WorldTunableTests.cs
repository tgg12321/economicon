// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a module registers as a tunable, where the values live, and what a host reads back (design
/// section 9). The rows of the tunables store are in ordinal ID order whatever order the modules registered
/// in, so two worlds of the same packs hash the same however their hosts handed the modules in.
/// </summary>
public class WorldTunableTests
{
    [Test]
    public void GetTunable_OfAWorldsTunables_ListsEachWithItsIdTypeRangeAndCurrentValue()
    {
        using var host = new WorldHost();
        var world = host.Build([new TunablesModule(withASystem: false)]);

        var listed = new TunableSetting[world.TunableCount];
        for (var i = 0; i < listed.Length; i++)
        {
            listed[i] = world.GetTunable(i);
        }

        Assert.That(listed, Is.EqualTo(new[]
        {
            new TunableSetting(
                new NamespacedId(TunablesModule.Rate),
                TunableValueType.Whole,
                TunablesModule.LowestRate,
                TunablesModule.HighestRate,
                TunablesModule.DefaultRate),
            new TunableSetting(
                new NamespacedId(TunablesModule.Share),
                TunableValueType.Fixed,
                Fixed64.Zero.Raw,
                Fixed64.One.Raw,
                Fixed64.One.Raw),
        }));
    }

    /// <summary>
    /// The rows are in the tunables' own ID order, not in the order the modules registered them: the claim
    /// module's ID sorts after the tunables module's, so it registers second, yet its tunable's ID sorts
    /// first and takes row 0.
    /// </summary>
    [Test]
    public void GetTunable_OfTunablesTwoModulesRegistered_ListsThemInTheirOwnIdOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new TunablesModule(withASystem: false), new TunableClaimModule()]);

        var ids = new NamespacedId[world.TunableCount];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = world.GetTunable(i).Id;
        }

        Assert.That(ids, Is.EqualTo(new[]
        {
            new NamespacedId(TunableClaimModule.Claimed),
            new NamespacedId(TunablesModule.Rate),
            new NamespacedId(TunablesModule.Share),
        }));
    }

    /// <summary>
    /// A host may hand the modules in in any order, and the tunables store it gets holds the same rows with
    /// the same hash: a value a save or a replay carries means the same tunable either way.
    /// </summary>
    [Test]
    public void Build_WithTheModulesHandedInEitherOrder_HashesTheTunablesStoreTheSame()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var world = host.Build([new TunablesModule(withASystem: false), new TunableClaimModule()]);
        var twin = twinHost.Build([new TunableClaimModule(), new TunablesModule(withASystem: false)]);

        var store = (TableStore)world.GetStore(new NamespacedId(Tunables.Store));
        var twinStore = (TableStore)twin.GetStore(new NamespacedId(Tunables.Store));

        Assert.That(twinStore.Hash(), Is.EqualTo(store.Hash()));
    }

    [Test]
    public void Value_OfATunableNoCommandHasSet_IsTheDefaultItsModuleNamed()
    {
        using var host = new WorldHost();
        var module = new TunablesModule(withASystem: false);
        host.Build([module]);

        Assert.Multiple(() =>
        {
            Assert.That(module.RateOfTheWorld!.Value, Is.EqualTo(TunablesModule.DefaultRate));
            Assert.That(module.ShareOfTheWorld!.Value, Is.EqualTo(Fixed64.One));
            Assert.That(module.RateOfTheWorld!.Minimum, Is.EqualTo(TunablesModule.LowestRate));
            Assert.That(module.RateOfTheWorld!.Maximum, Is.EqualTo(TunablesModule.HighestRate));
            Assert.That(module.RateOfTheWorld!.Default, Is.EqualTo(TunablesModule.DefaultRate));
        });
    }

    [Test]
    public void Build_WithADefaultOutsideItsRange_FailsNamingTheTunable()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new TunableClaimModule("z:too-high", minimum: 0, maximum: 10, @default: 11)]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(refusal!.Message, Does.Contain("z:too-high").And.Contain("11"));
    }

    /// <summary>
    /// A tunable's value is one of the two types a world's stores hold, so its value is hashed in the trail
    /// like any other state. A type a store cannot hold is refused at the registration, naming the tunable.
    /// </summary>
    [Test]
    public void Build_WithATunableOfATypeNoStoreHolds_FailsNamingTheTunableAndTheType()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new RegisteringModule(
            "e:tunables",
            module => module.AddTunable(new NamespacedId("e:count"), minimum: 0, maximum: 10, @default: 1))]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(refusal!.Message, Does.Contain("e:count").And.Contain("Int32"));
    }

    [Test]
    public void Build_WithTwoModulesRegisteringOneTunableId_FailsNamingItAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new TunablesModule(withASystem: false), new TunableClaimModule(TunablesModule.Rate)]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            refusal!.Message,
            Does.Contain(TunablesModule.Rate).And.Contain("a:tunables").And.Contain("z:claims"));
    }

    [Test]
    public void Build_WithASystemDeclaringAWriteToTheTunablesStore_FailsNamingTheSystem()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new TunableWritingModule()]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            refusal!.Message,
            Does.Contain(TunableWritingModule.System).And.Contain(Tunables.Store).And.Contain(Tunables.CommandType));
    }

    [Test]
    public void Build_WithAnActionDeclaringAWriteToTheTunablesStore_FailsNamingTheAction()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new TunableWritingModule(fromAnAction: true)]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(refusal!.Message, Does.Contain(TunableWritingModule.Action).And.Contain(Tunables.Store));
    }

    /// <summary>
    /// A system reads a tunable under a declared read of the tunables store, as it reads any store of the
    /// world: one that did not declare it is refused rather than quietly reading state the schedule may be
    /// running another system against.
    /// </summary>
    [Test]
    public void Value_ReadByASystemThatDidNotDeclareTheTunablesStore_IsRefused()
    {
        using var host = new WorldHost();
        Tunable<long>? rate = null;
        long read = 0;
        var module = new RegisteringModule("d:tunables", builder =>
        {
            rate = builder.AddTunable(new NamespacedId("d:rate"), 0L, 10L, 1L);
            builder.AddSystem(
                new SystemDeclaration(
                    new NamespacedId("d:reading"),
                    SystemPhase.Update,
                    new ContextSystem((in SystemContext _) => read = rate!.Value)));
        });
        var world = host.Build([module]);

        var refusal = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("d:reading").And.Contain(Tunables.Store));
            Assert.That(read, Is.Zero);
        });
    }
}
