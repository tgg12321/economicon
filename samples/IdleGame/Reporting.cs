// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// What a run of the game says about itself every tick: the coins it holds, how much of each good is in
/// stock and how many workshops are standing. They are gauges rather than counts of a tick's doings, so a
/// run read from the outside shows what the game is worth now, and what it was worth at its least and most.
/// </summary>
internal sealed class Reporting
{
    /// <summary>How many coins the game holds, and how many workshops are standing.</summary>
    private const string CoinsSeries = "idle:coins";
    private const string StandingSeries = "idle:workshops.standing";

    private readonly TableStore _stock;
    private readonly TableStore _coins;
    private readonly Workshops _workshops;
    private readonly Gauge<long> _purse;
    private readonly Gauge<long> _standing;

    // One gauge per good, in the order the load numbers the goods.
    private readonly Gauge<long>[] _held;

    /// <summary>
    /// Registers a series for the game's coins and workshops and one for the stock of every good the content
    /// holds, so a pack that brings a good of its own is reported like any other.
    /// </summary>
    internal Reporting(
        ModuleBuilder builder,
        TableStore stock,
        TableStore coins,
        Workshops workshops,
        IReadOnlyList<(NamespacedId Id, GoodDef Def)> goods)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _stock = stock;
        _coins = coins;
        _workshops = workshops;

        var meter = builder.Metrics.CreateMeter("idle");
        _purse = meter.CreateGauge<long>(CoinsSeries);
        _standing = meter.CreateGauge<long>(StandingSeries);
        _held = new Gauge<long>[goods.Count];
        for (var row = 0; row < _held.Length; row++)
        {
            _held[row] = meter.CreateGauge<long>(StockSeries(goods[row].Id));
        }
    }

    /// <summary>Records what the game is worth at the end of this tick.</summary>
    internal void Report()
    {
        _purse.Record(_coins.Read<long>(IdleModule.CoinCount)[0]);
        var counts = _stock.Read<long>(IdleModule.StockCount);
        for (var row = 0; row < counts.Length; row++)
        {
            _held[row].Record(counts[row]);
        }

        _standing.Record(_workshops.StandingCount());
    }

    // The series of one good's stock, named for the good itself: its pack and its own name, with the colon
    // between them written as a dot, because the name of a series is a pack and a name already.
    private static string StockSeries(NamespacedId good) =>
        FormattableString.Invariant($"idle:stock.{good.Pack}.{good.Name}");
}
