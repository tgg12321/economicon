// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// A watch is how an agent sees what a tick changed and which system changed it (visibility rule). It belongs
// to a development run: with the world's store-access checks off no watch can be set, and the tick then
// costs one comparison per system.
public class WatchTests
{
    private const string Ledger = "w:ledger";

    private const int Rows = 2;

    // The second column of the ledger, which the writing systems of these tests change.
    private const int Tally = 1;

    [Test]
    public void Watch_WhileTheWorldsChecksAreOff_IsRefusedSayingWhy()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var writers = new LedgerWriters();
        var world = host.Build([writers]);

        var refused = Assert.Throws<InvalidOperationException>(() => world.Watch(TheQuery($"{Ledger}/0/1")));

        Assert.That(refused!.Message, Does.Contain("store access"));
        Assert.That(refused.Message, Does.Contain("ChecksStoreAccess"));
    }

    [Test]
    public void Watch_OfAFieldTwoSystemsWriteOnDifferentTicks_LogsBothWithTheSystemThatWroteIt()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters(
            Writing("w:first", Tally, onTick: 0, value: 5),
            Writing("w:second", Tally, onTick: 1, value: 7));
        var world = host.Build([writers]);

        world.Watch(TheQuery($"{Ledger}/0/1"));
        world.Advance();
        world.Advance();

        string[] expected =
        [
            "tick 0 w:first (w:mod): w:ledger/0/1 0 -> 5",
            "tick 1 w:second (w:mod): w:ledger/0/1 5 -> 7",
        ];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
    }

    [Test]
    public void Watch_OfAFieldWrittenWithItsOwnValue_LogsTheFirstWriteOnly()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters(Writing("w:first", Tally, onTick: null, value: 5));
        var world = host.Build([writers]);

        world.Watch(TheQuery($"{Ledger}/0/1"));
        world.Advance();
        world.Advance();
        world.Advance();

        string[] expected = ["tick 0 w:first (w:mod): w:ledger/0/1 0 -> 5"];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
        Assert.That(world.WatchedChangesLogged, Is.EqualTo(1));
    }

    [Test]
    public void GetWatchedChange_OfALoggedChange_NamesTheTickTheSystemItsModuleAndBothValues()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters(Writing("w:first", Tally, onTick: 0, value: 5));
        var world = host.Build([writers]);

        var query = TheQuery($"{Ledger}/0/1");
        world.Watch(query);
        world.Advance();

        var change = world.GetWatchedChange(0);
        Assert.That(change.Tick, Is.Zero);
        Assert.That(change.System, Is.EqualTo(new NamespacedId("w:first")));
        Assert.That(change.Module, Is.EqualTo(new NamespacedId("w:mod")));
        Assert.That(change.Watched, Is.EqualTo(query));
        Assert.That(change.Changed, Is.EqualTo(query));
        Assert.That(change.Was, Is.EqualTo(StoredValue.OfAWholeNumber(0)));
        Assert.That(change.Now, Is.EqualTo(StoredValue.OfAWholeNumber(5)));
        Assert.That(change.Gone, Is.False);
    }

    [Test]
    public void Watch_OfARowTwoSystemsWrite_LogsEveryFieldOfItThatChanged()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters(
            Writing("w:first", column: 0, onTick: 0, value: 3),
            Writing("w:second", Tally, onTick: 1, value: 5));
        var world = host.Build([writers]);

        world.Watch(TheQuery($"{Ledger}/0"));
        world.Advance();
        world.Advance();

        string[] expected =
        [
            "tick 0 w:first (w:mod): w:ledger/0/0 0 -> 3",
            "tick 1 w:second (w:mod): w:ledger/0/1 0 -> 5",
        ];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
    }

    [Test]
    public void Watch_OfARow_SaysNothingOfTheRowsBesideIt()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters(EveryRow("w:first", Tally, value: 9));
        var world = host.Build([writers]);

        world.Watch(TheQuery($"{Ledger}/1"));
        world.Advance();

        string[] expected = ["tick 0 w:first (w:mod): w:ledger/1/1 0 -> 9"];
        Assert.That(ChangesOf(world), Is.EqualTo(expected));
    }

    [Test]
    public void Watch_OfAWholeStore_IsRefusedBecauseAWatchIsSetOnARowAFieldOrAnEntity()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters();
        var world = host.Build([writers]);

        var refused = Assert.Throws<ArgumentException>(() => world.Watch(TheQuery(Ledger)));

        Assert.That(refused!.Message, Does.Contain("whole store"));
    }

    [Test]
    public void Watch_OfAStoreTheWorldHasNot_IsRefusedWithWhatItHasInstead()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters();
        var world = host.Build([writers]);

        var refused = Assert.Throws<ArgumentException>(() => world.Watch(TheQuery("w:nothing/0/0")));

        Assert.That(refused!.Message, Does.Contain("has no store 'w:nothing'"));
        Assert.That(refused.Message, Does.Contain(Ledger));
    }

    [Test]
    public void Watch_OfARowTheStoreHasNot_IsRefusedWithHowManyRowsItHas()
    {
        using var host = new WorldHost();
        var writers = new LedgerWriters();
        var world = host.Build([writers]);

        var refused = Assert.Throws<ArgumentException>(() => world.Watch(TheQuery($"{Ledger}/{Rows}")));

        Assert.That(refused!.Message, Does.Contain("no row 2"));
    }

    // A system that writes one column of row 0 of the ledger, on one tick or on every tick.
    private static Func<TableStore, SystemDeclaration> Writing(
        string id, int column, long? onTick, long value) =>
        Declared(id, (ledger, tick) =>
        {
            if (onTick is null || tick == onTick)
            {
                ledger.Write<long>(column)[0] = value;
            }
        });

    private static Func<TableStore, SystemDeclaration> EveryRow(string id, int column, long value) =>
        Declared(id, (ledger, _) =>
        {
            var tallies = ledger.Write<long>(column);
            for (var row = 0; row < tallies.Length; row++)
            {
                tallies[row] = value;
            }
        });

    private static Func<TableStore, SystemDeclaration> Declared(string id, Action<TableStore, long> write) =>
        ledger => new SystemDeclaration(
            new NamespacedId(id),
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) => write(ledger, context.Tick)))
        {
            Writes = [new NamespacedId(Ledger)],
        };

    private static StateQuery TheQuery(string text)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(text, out var query), Is.Null, text);

        return query;
    }

    private static string[] ChangesOf(World world)
    {
        var changes = new string[world.WatchedChangeCount];
        for (var i = 0; i < changes.Length; i++)
        {
            changes[i] = world.GetWatchedChange(i).ToString();
        }

        return changes;
    }

    // A module with one two-column ledger and the systems the test hands it, each declaring the ledger to
    // write: the smallest world whose state a watch has something to say about.
    private sealed class LedgerWriters(params Func<TableStore, SystemDeclaration>[] systems) : IModule
    {
        public NamespacedId Id => new("w:mod");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            var ledger = builder.AddTableStore(new NamespacedId(Ledger), Rows, [typeof(long), typeof(long)]);
            foreach (var system in systems)
            {
                builder.AddSystem(system(ledger));
            }
        }
    }
}
