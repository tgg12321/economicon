// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module registers its table stores by ID while a world is built, and the world owns them: it gives each
/// by its ID, no two worlds share one, and two stores under one ID are a load error (design sections 4.3 and
/// 4.6).
/// </summary>
public class WorldStoreTests
{
    private const string Ledger = "a:ledger";
    private const int Rows = 4;

    [Test]
    public void GetStore_WithTheIdAModuleRegisteredATableStoreUnder_GivesTheStoreTheModuleWasHandedBack()
    {
        using var host = new WorldHost();
        var module = new LedgerModule("a:bank", Ledger, Rows);

        var world = host.Build([module]);
        var store = world.GetStore(new NamespacedId(Ledger));

        Assert.That(store, Is.SameAs(module.Made[0]));
        Assert.That(store.Id, Is.EqualTo(new NamespacedId(Ledger)));
        Assert.That(module.Made[0].RowCount, Is.EqualTo(Rows));
    }

    [Test]
    public void GetStore_AmongTheStoresOfSeveralModules_GivesEachByItsOwnId()
    {
        using var host = new WorldHost();
        var bank = new LedgerModule("b:bank", "b:ledger");
        var mint = new LedgerModule("a:mint", "c:coins");
        var port = new LedgerModule("c:port", "a:cargo");

        var world = host.Build([bank, mint, port]);

        Assert.That(world.GetStore(new NamespacedId("b:ledger")), Is.SameAs(bank.Made[0]));
        Assert.That(world.GetStore(new NamespacedId("c:coins")), Is.SameAs(mint.Made[0]));
        Assert.That(world.GetStore(new NamespacedId("a:cargo")), Is.SameAs(port.Made[0]));
    }

    [Test]
    public void GetStore_WithAnIdNoModuleRegistered_ThrowsNamingTheId()
    {
        using var host = new WorldHost();
        var world = host.Build([new LedgerModule("a:bank", Ledger)]);

        var failure = Assert.Throws<ArgumentException>(() => world.GetStore(new NamespacedId("a:absent")));

        Assert.That(failure.Message, Does.Contain("'a:absent'"));
    }

    // The bug this catches: a store made once and handed to every world built from the same module objects,
    // so one world's tick changes another world's state and the two can never be compared.
    [Test]
    public void Build_TwiceFromTheSameModules_GivesEachWorldAStoreTheOtherWorldsTicksDoNotWrite()
    {
        using var host = new WorldHost();
        using var secondHost = new WorldHost();
        var modules = new IModule[] { new LedgerModule("a:bank", Ledger, Rows) };
        var first = host.Build(modules);
        var second = secondHost.Build(modules);
        var untouched = (TableStore)second.GetStore(new NamespacedId(Ledger));
        var hashBefore = untouched.Hash();

        first.Advance();

        var written = (TableStore)first.GetStore(new NamespacedId(Ledger));
        Assert.That(written, Is.Not.SameAs(untouched));
        Assert.That(written.Read<long>(LedgerModule.TickColumn).ToArray(), Is.All.EqualTo(1L));
        Assert.That(untouched.Read<long>(LedgerModule.TickColumn).ToArray(), Is.All.Zero);
        Assert.That(untouched.Hash(), Is.EqualTo(hashBefore));
        Assert.That(written.Hash(), Is.Not.EqualTo(hashBefore));
    }

    [Test]
    public void Build_WithTwoStoresOfTheSameId_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new LedgerModule("a:bank", "a:same"), new LedgerModule("a:mint", "a:same")]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("store").And.Contain("'a:same'")
            .And.Contain("'a:bank'").And.Contain("'a:mint'"));
    }

    // A mod's table is external input: a column type off the list fails the load, naming the pack to blame.
    [Test]
    public void Build_WithATableStoreOfAColumnTypeNotOnTheList_FailsNamingTheModuleTheStoreAndTheType()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new LedgerModule("a:bank", Ledger, Rows, [typeof(long), typeof(ulong)])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:bank'").And.Contain("'a:ledger'")
            .And.Contain(typeof(ulong).ToString()));
    }
}
