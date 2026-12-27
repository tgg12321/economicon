// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The market the game sells into: one price per good, which opens at the good's resting price, recovers
/// towards it over the ticks after a sale pushed it down, and drifts by a little on every tick. Every number
/// of a price comes from the good's def, read once while the world is built into flat arrays a tick walks, so
/// no tick asks the content database anything and no tick allocates.
/// </summary>
internal sealed class Market
{
    /// <summary>
    /// The sweetest a sale may be made by upgrades. What a sale pays is held to the good's ceiling anyway, so
    /// this only keeps the number itself one a price can be multiplied by.
    /// </summary>
    private static readonly Fixed64 MostBonus = (Fixed64)1024;

    private readonly TableStore _market;
    private readonly PriceDrift _drift;

    // One entry per good, in the order the load numbers the goods.
    private readonly Fixed64[] _floor;
    private readonly Fixed64[] _resting;
    private readonly Fixed64[] _ceiling;
    private readonly Fixed64[] _recovery;
    private readonly Fixed64[] _driftSize;
    private readonly Fixed64[] _saleImpact;

    // How many units sold at once put the price of a good on its floor from anywhere in its band. A sale of
    // more moves the price no further, and stops at a count whose impact a price can still hold: an idle
    // game's stock runs to numbers that a count times an impact would leave the range of outright.
    private readonly long[] _unitsToTheFloor;

    /// <summary>Reads the market numbers of every good the content holds.</summary>
    /// <param name="market">The store holding the price of each good, one row per good.</param>
    /// <param name="goods">The goods of the load, in the order the market store numbers its rows.</param>
    /// <exception cref="ArgumentException">
    /// A good's prices are not a band a price can sit in (a floor below nothing, or a resting price outside
    /// the floor and the ceiling), it recovers by less than none or more than all of the way towards rest, or
    /// it drifts by less than nothing. The message names the good at fault.
    /// </exception>
    internal Market(TableStore market, IReadOnlyList<(NamespacedId Id, GoodDef Def)> goods)
    {
        _market = market;
        _drift = new PriceDrift(this);
        _floor = new Fixed64[goods.Count];
        _resting = new Fixed64[goods.Count];
        _ceiling = new Fixed64[goods.Count];
        _recovery = new Fixed64[goods.Count];
        _driftSize = new Fixed64[goods.Count];
        _saleImpact = new Fixed64[goods.Count];
        _unitsToTheFloor = new long[goods.Count];
        for (var row = 0; row < goods.Count; row++)
        {
            var (id, good) = goods[row];
            _floor[row] = Read(good.FloorPrice, id, "lowest price", Fixed64.Zero, Fixed64.MaxValue);
            _ceiling[row] = Read(good.CeilingPrice, id, "highest price", good.FloorPrice, Fixed64.MaxValue);
            _resting[row] = Read(good.RestingPrice, id, "resting price", good.FloorPrice, good.CeilingPrice);
            _recovery[row] = Read(good.RecoveryRate, id, "recovery rate", Fixed64.Zero, Fixed64.One);
            _driftSize[row] = Read(good.DriftSize, id, "drift", Fixed64.Zero, Fixed64.MaxValue);
            _saleImpact[row] = Read(good.SaleImpact, id, "sale impact", Fixed64.Zero, Fixed64.MaxValue);
            _unitsToTheFloor[row] = UnitsToTheFloor(_floor[row], _ceiling[row], _saleImpact[row]);
        }

        // Opened here and not on the first tick: commands are applied before the market's own system runs, so
        // a sale on the very first tick would be paid at a price of nothing.
        Open();
    }

    /// <summary>
    /// Moves every price for a tick: each price is drawn a little closer to its good's resting price and then
    /// off it again by a drift of the good's own size.
    /// </summary>
    internal void Trade(in SystemContext context)
    {
        _drift.Context = context;
        context.Jobs.Run(_drift, _market.RowCount, context.ChunkSize);
    }

    /// <summary>What a unit of each good sells for, in the order the store numbers its rows.</summary>
    internal ReadOnlySpan<Fixed64> Prices => _market.Read<Fixed64>(IdleModule.GoodPrice);

    /// <summary>
    /// Sells <paramref name="count"/> units of the good in <paramref name="row"/>, which pays the price of
    /// the moment for every one of them and pushes that price down by what the good's def says a unit sold
    /// moves it. The caller takes the stock and holds the coins; the market only prices the sale.
    /// </summary>
    /// <returns>The coins the sale pays, rounded to the whole coin the game's purse holds.</returns>
    internal long Sell(int row, long count)
    {
        var bonus = _market.Read<Fixed64>(IdleModule.SaleBonus)[row];
        var prices = _market.Write<Fixed64>(IdleModule.GoodPrice);
        var earned = DMath.Scale(count, Paid(prices[row], row, bonus));
        var sunk = count >= _unitsToTheFloor[row]
            ? _floor[row]
            : prices[row] - Fixed64.FromRaw(DMath.Multiply(count, _saleImpact[row].Raw));
        prices[row] = DMath.Clamp(sunk, _floor[row], _ceiling[row]);
        return earned;
    }

    /// <summary>
    /// Writes the sale bonus every good is sold at before any upgrade is laid over it, which is the price
    /// itself: the number the upgrades of the tick start from.
    /// </summary>
    internal void WriteBaseBonus() => _market.Write<Fixed64>(IdleModule.SaleBonus).Fill(Fixed64.One);

    /// <summary>
    /// Holds the bonus the upgrades left to a number a sale can be made at: no sale ever pays the seller
    /// less than nothing, however a pack writes its upgrades.
    /// </summary>
    internal void SettleBonus()
    {
        var bonus = _market.Write<Fixed64>(IdleModule.SaleBonus);
        for (var row = 0; row < bonus.Length; row++)
        {
            bonus[row] = DMath.Clamp(bonus[row], Fixed64.Zero, MostBonus);
        }
    }

    /// <summary>The band the good in <paramref name="row"/> keeps its price inside.</summary>
    internal (Fixed64 Floor, Fixed64 Ceiling) Band(int row) => (_floor[row], _ceiling[row]);

    /// <summary>
    /// Puts the price of the good in <paramref name="row"/> a coin under the floor of its band, which is a
    /// price no sale and no drift could have left it at: the one fault the game can be asked to plant in
    /// itself (<see cref="IdleModule.PlantAFault"/>). Under the floor and not over the ceiling because a
    /// floor is at least nothing, so a coin under one is always a price the type can hold, whatever a pack
    /// writes.
    /// </summary>
    internal void PlantAFaultIn(int row) =>
        _market.Write<Fixed64>(IdleModule.GoodPrice)[row] = _floor[row] - Fixed64.One;

    // What a unit of a good pays a seller who holds the upgrades the bonus comes from: the price sweetened by
    // that bonus, and never more than what the good's def says a unit can fetch. The ceiling is what keeps a
    // sweetened sale inside the sales invariant, and what a bonus too big to multiply a price by falls back
    // to: a pack's ceiling may sit anywhere in the range a price can hold.
    private Fixed64 Paid(Fixed64 price, int row, Fixed64 bonus) =>
        Fixed64.TryMultiply(price, bonus, out var paid) ? DMath.Min(paid, _ceiling[row]) : _ceiling[row];

    // A market nobody has sold into yet: every good at the price an untouched market pays for it, and no
    // sale sweetened until a tick has laid the upgrades over it.
    private void Open()
    {
        WriteBaseBonus();
        var prices = _market.Write<Fixed64>(IdleModule.GoodPrice);
        for (var row = 0; row < prices.Length; row++)
        {
            prices[row] = _resting[row];
        }
    }

    // One chunk's share of a tick: each price moves the share of the way to rest its good recovers by, and
    // then by a drift of up to its good's drift either way, taken from the chunk's own stream in row order.
    // Both steps are bounded by the good's band, so the band holds whatever the draws are.
    private void Drift(in Chunk chunk, ref RandomSource draws)
    {
        // Taken inside the chunk: a span cannot wait in a field for the threads that run the chunks.
        var prices = _market.Write<Fixed64>(IdleModule.GoodPrice);
        for (var row = chunk.Start; row < chunk.End; row++)
        {
            var price = prices[row] + (_recovery[row] * (_resting[row] - prices[row]));
            price += _driftSize[row] * ((draws.NextFraction() * (Fixed64)2) - Fixed64.One);
            prices[row] = DMath.Clamp(price, _floor[row], _ceiling[row]);
        }
    }

    // Counted in raw fixed-point, because a count of units times a price per unit is exactly a raw product:
    // casting the count to Fixed64 first would refuse the millions of units an idle game's stock reaches.
    private static long UnitsToTheFloor(Fixed64 floor, Fixed64 ceiling, Fixed64 impact) =>
        impact == Fixed64.Zero ? long.MaxValue : ((ceiling - floor).Raw / impact.Raw) + 1;

    private static Fixed64 Read(Fixed64 number, NamespacedId good, string what, Fixed64 least, Fixed64 most) =>
        number >= least && number <= most
            ? number
            : throw new ArgumentException(
                FormattableString.Invariant(
                    $"The {what} of the good '{good}' is {number}, and it must be at least {least} and at most {most}."),
                nameof(good));

    // A tick's drift, chunk by chunk: each chunk writes only the prices of its own rows and draws only from
    // its own stream, so the prices of a tick are the same however many threads ran its chunks.
    private sealed class PriceDrift(Market market) : ChunkJob
    {
        public SystemContext Context { get; set; }

        public override void RunChunk(in Chunk chunk)
        {
            var draws = Context.ChunkStream(chunk);
            market.Drift(in chunk, ref draws);
        }
    }
}
