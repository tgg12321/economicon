// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What the game hands a screen to show: the coins in the purse, the stock and price of every good, the
/// workshops of every kind with what the next one costs, and whether each upgrade has been bought. Each is
/// copied at the tick boundary into buffers of the reader's own, so a screen shows them while a tick runs
/// and never reads the stores a tick writes (design section 4.2).
/// </summary>
[TestFixture]
internal sealed class ScreenPublicationTests
{
    // The founding tick stands the workshops a new game starts with, and an entity a tick asks for is there
    // from the next tick, so the second tick is the first whose publication holds a founded game whole.
    private const int TicksToTheFoundedWorkshops = 2;

    private const int Capacity = 16;

    [Test]
    public void Publication_OfThePurse_HoldsTheCoinsTheGameHasToSpend()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var purse = new Readings(Capacity);
        game.World.Subscribe(IdleModule.Purse, purse.Reader);

        game.Advance(TicksToTheFoundedWorkshops);

        Assert.Multiple(() =>
        {
            Assert.That(purse.Take(), Is.EqualTo(1), "the purse is one row");
            Assert.That(purse.Rows[0].Whole, Is.EqualTo(game.Coins));
        });
    }

    [Test]
    public void Publication_OfTheGoods_HoldsTheStockAndThePriceOfEachOfThem()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var goods = new Readings(Capacity);
        game.World.Subscribe(IdleModule.GoodsOnOffer, goods.Reader);

        game.Advance(TicksToTheFoundedWorkshops);

        var rows = goods.Take();
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(game.Defs.AllOf<GoodDef>().Length));
            for (var row = 0; row < rows; row++)
            {
                var good = game.Defs.AllOf<GoodDef>()[row].Id;
                Assert.That(goods.Rows[row].Whole, Is.EqualTo(game.Stock(good)), $"the stock of {good}");
                Assert.That(goods.Rows[row].Fraction, Is.EqualTo(game.Price(good)), $"the price of {good}");
            }
        });
    }

    [Test]
    public void Publication_OfTheWorkshopKinds_HoldsHowManyStandAndWhatTheNextOneCosts()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var kinds = new Readings(Capacity);
        game.World.Subscribe(IdleModule.KindsOwned, kinds.Reader);

        game.Advance(TicksToTheFoundedWorkshops);

        var rows = kinds.Take();
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(game.Defs.AllOf<WorkshopKindDef>().Length));
            for (var row = 0; row < rows; row++)
            {
                var kind = game.Defs.AllOf<WorkshopKindDef>()[row].Id;
                Assert.That(kinds.Rows[row].Whole, Is.EqualTo(game.Workshops(kind)), $"the workshops of {kind}");
                Assert.That(kinds.Rows[row].Other, Is.EqualTo(game.NextCost(kind)), $"the next cost of {kind}");
            }
        });
    }

    [Test]
    public void Publication_OfTheUpgrades_HoldsWhetherEachHasBeenBought()
    {
        // Unguarded: the purse is filled with no system running, which is what paying for an upgrade needs.
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        var upgrades = new Readings(Capacity);
        game.World.Subscribe(IdleModule.UpgradesBought, upgrades.Reader);
        var bought = game.Defs.AllOf<UpgradeDef>()[0].Id;
        game.SetCoins(game.UpgradeCost(bought));

        game.Advance(TicksToTheFoundedWorkshops, () => game.BuyUpgrade(bought));

        var rows = upgrades.Take();
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(game.Defs.AllOf<UpgradeDef>().Length));
            for (var row = 0; row < rows; row++)
            {
                var upgrade = game.Defs.AllOf<UpgradeDef>()[row].Id;
                Assert.That(
                    upgrades.Rows[row].Whole == 1,
                    Is.EqualTo(game.Upgraded(upgrade)),
                    $"whether {upgrade} was bought");
            }
        });
    }

    /// <summary>One row of a screen's publication, holding whichever of the three kinds of column it names.</summary>
    [StructLayout(LayoutKind.Auto)]
    private struct Reading
    {
        /// <summary>The first whole number of the row, which every one of these publications holds.</summary>
        public long Whole;

        /// <summary>The second whole number of the row, where the publication holds one.</summary>
        public long Other;

        /// <summary>The fractional number of the row, where the publication holds one.</summary>
        public Fixed64 Fraction;
    }

    /// <summary>
    /// The reader's side of a screen's publication, standing in for the view model's: the whole numbers of a
    /// row in the order the publication declares its columns, and its fractional number where it has one.
    /// </summary>
    private sealed class Readings : IPublicationWriter<Reading>
    {
        private const int SecondColumn = 1;

        private readonly PublicationHandover<Reading> _handover;

        internal Readings(int capacity)
        {
            _handover = new PublicationHandover<Reading>(
                PublicationHandover<Reading>.MinimumBufferCount, capacity);
            this.Reader = new Publication<Reading>(_handover, this);
        }

        internal Publication<Reading> Reader { get; }

        /// <summary>The rows of the publication last taken.</summary>
        internal Reading[] Rows { get; private set; } = [];

        /// <summary>Takes the newest publication and answers how many rows it held.</summary>
        internal int Take()
        {
            Assert.That(_handover.TryTake(out var published), Is.True, "the world published nothing");
            this.Rows = published.Rows.ToArray();
            _handover.Release();
            return this.Rows.Length;
        }

        public void Write(int column, ReadOnlySpan<long> values, Span<Reading> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                if (column == SecondColumn)
                {
                    rows[row].Other = values[row];
                }
                else
                {
                    rows[row].Whole = values[row];
                }
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<Reading> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Fraction = values[row];
            }
        }

        public void Write(ReadOnlySpan<EntityId> ids, Span<Reading> rows)
        {
        }
    }
}
