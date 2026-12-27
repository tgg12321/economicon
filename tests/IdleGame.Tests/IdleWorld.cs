// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace IdleGame.Tests;

/// <summary>
/// A world of the idle game with everything a host hands one, made once for a test and disposed with it: the
/// game's own pack and whatever packs a test loads after it, a seed, a log nobody reads, and the job
/// scheduler its systems split their work with. It checks the world's rules every tick, and guards its
/// stores unless a test asks it not to: a test that puts the game in a state only a bug could reach has to
/// write a store with no system running, which a guarded world refuses.
/// </summary>
internal sealed class IdleWorld : IDisposable
{
    private readonly MemoryStream _written = new();
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly JobScheduler _jobs;
    private long _sales;
    private long _purchases;
    private long _orders;

    internal IdleWorld(
        GameContent content,
        ulong seed = 20_261_222,
        int threads = 1,
        int chunkSize = 16,
        int mostLiveEntityIds = 256,
        bool guardsItsStores = true)
    {
        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8, ticksPerSample: 1);
        _jobs = new JobScheduler(threads);
        Defs = content.Defs;
        World = new WorldBuilder([new IdleModule()])
        {
            Seed = new WorldSeed(seed),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = _jobs,
            Defs = content.Defs,
            Rules = content.Rules,
            ChunkSize = chunkSize,
            MaximumLiveEntityIds = mostLiveEntityIds,
            ChecksStoreAccess = guardsItsStores,
            CheckInterval = 1,
            TimedTickCapacity = 8,
        }.Build();
    }

    internal World World { get; }

    internal DefDatabase Defs { get; }

    /// <summary>How many commands the ticks this world has advanced refused in all.</summary>
    internal long Refusals { get; private set; }

    /// <summary>The game's own pack, with whatever packs a test loads after it, each named by its folder.</summary>
    internal static GameContent Content(params string[] folders)
    {
        IModule[] modules = [new IdleModule()];
        using var packs = PackSet.Open([IdlePack.Folder, .. folders]);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        return new GameContent(
            load.Database
                ?? throw new InvalidOperationException(
                    "The idle game's content did not load: " + string.Join("; ", load.Errors)),
            load.Rules);
    }

    /// <summary>A fixture pack of this test project, copied beside the binaries.</summary>
    internal static string Pack(string name) => Path.Combine(AppContext.BaseDirectory, "packs", name);

    internal void Advance(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            World.Advance();
            Refusals += World.RejectedCommandCount;
        }
    }

    /// <summary>
    /// Advances the world, letting <paramref name="play"/> send the commands of each tick before it runs:
    /// how a host hands a bot the game.
    /// </summary>
    internal void Advance(int ticks, Action play)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            play();
            World.Advance();
            Refusals += World.RejectedCommandCount;
        }
    }

    /// <summary>How many units of <paramref name="good"/> the game holds.</summary>
    internal long Stock(NamespacedId good)
    {
        var stock = (TableStore)World.GetStore(IdleModule.Stock);
        return stock.Read<long>(IdleModule.StockCount)[RowOf(Defs, good)];
    }

    /// <summary>Puts the game's stock of <paramref name="good"/> at <paramref name="count"/>.</summary>
    internal void SetStock(NamespacedId good, long count)
    {
        var stock = (TableStore)World.GetStore(IdleModule.Stock);
        stock.Write<long>(IdleModule.StockCount)[RowOf(Defs, good)] = count;
    }

    /// <summary>How many units of <paramref name="good"/> the run's workshops have made.</summary>
    internal long Made(NamespacedId good)
    {
        var stock = (TableStore)World.GetStore(IdleModule.Stock);
        return stock.Read<long>(IdleModule.StockMade)[RowOf(Defs, good)];
    }

    /// <summary>How many units of <paramref name="good"/> the run's workshops have used as an input.</summary>
    internal long Used(NamespacedId good)
    {
        var stock = (TableStore)World.GetStore(IdleModule.Stock);
        return stock.Read<long>(IdleModule.StockUsed)[RowOf(Defs, good)];
    }

    /// <summary>What a unit of <paramref name="good"/> sells for right now.</summary>
    internal Fixed64 Price(NamespacedId good)
    {
        var market = (TableStore)World.GetStore(IdleModule.Prices);
        return market.Read<Fixed64>(IdleModule.GoodPrice)[RowOf(Defs, good)];
    }

    /// <summary>Puts the price of <paramref name="good"/> at <paramref name="price"/>.</summary>
    internal void SetPrice(NamespacedId good, Fixed64 price)
    {
        var market = (TableStore)World.GetStore(IdleModule.Prices);
        market.Write<Fixed64>(IdleModule.GoodPrice)[RowOf(Defs, good)] = price;
    }

    /// <summary>The def of <paramref name="good"/>, for the numbers a test checks a price against.</summary>
    internal GoodDef Good(NamespacedId good) => Defs.AllOf<GoodDef>()[RowOf(Defs, good)].Def;

    /// <summary>How many coins the game has.</summary>
    internal long Coins => ((TableStore)World.GetStore(IdleModule.Coins)).Read<long>(IdleModule.CoinCount)[0];

    /// <summary>What the run has spent of the coins it earned.</summary>
    internal long Spent => ((TableStore)World.GetStore(IdleModule.Coins)).Read<long>(IdleModule.CoinsSpent)[0];

    /// <summary>How many units of <paramref name="good"/> the game has sold over the whole run.</summary>
    internal long Sold(NamespacedId good)
    {
        var sales = (TableStore)World.GetStore(IdleModule.Sales);
        return sales.Read<long>(IdleModule.SoldCount)[RowOf(Defs, good)];
    }

    /// <summary>What selling <paramref name="good"/> has earned over the whole run.</summary>
    internal long Earned(NamespacedId good)
    {
        var sales = (TableStore)World.GetStore(IdleModule.Sales);
        return sales.Read<long>(IdleModule.EarnedCoins)[RowOf(Defs, good)];
    }

    /// <summary>Puts what selling <paramref name="good"/> has earned at <paramref name="coins"/>.</summary>
    internal void SetEarned(NamespacedId good, long coins)
    {
        var sales = (TableStore)World.GetStore(IdleModule.Sales);
        sales.Write<long>(IdleModule.EarnedCoins)[RowOf(Defs, good)] = coins;
    }

    /// <summary>Asks the next tick to sell <paramref name="count"/> units of <paramref name="good"/>.</summary>
    internal void Sell(NamespacedId good, long count) => SellRow(RowOf(Defs, good), count);

    /// <summary>Asks the next tick to sell from a row of the market, whether a good holds that row or not.</summary>
    internal void SellRow(int good, long count) =>
        World.Submit(
            IdleModule.Sell,
            playerSlot: 0,
            World.Tick,
            sequence: _sales++,
            new Sale(good, count),
            Sale.Write);

    /// <summary>Asks the next tick to switch <paramref name="good"/>'s auto-sell on or off.</summary>
    internal void AutoSell(NamespacedId good, bool on) => AutoSellRow(RowOf(Defs, good), on);

    /// <summary>Asks the next tick to switch a row of the goods, whether a good holds that row or not.</summary>
    internal void AutoSellRow(int good, bool on) =>
        World.Submit(
            IdleModule.SwitchAutoSell,
            playerSlot: 0,
            World.Tick,
            sequence: _orders++,
            new StandingOrder(good, on),
            StandingOrder.Write);

    /// <summary>How many workshops of <paramref name="kind"/> the game has standing.</summary>
    internal long Workshops(NamespacedId kind)
    {
        var kinds = (TableStore)World.GetStore(IdleModule.Kinds);
        return kinds.Read<long>(IdleModule.WorkshopsOwned)[RowOf<WorkshopKindDef>(Defs, kind)];
    }

    /// <summary>Puts the count of workshops <paramref name="kind"/> says it owns at <paramref name="owned"/>.</summary>
    internal void SetWorkshops(NamespacedId kind, long owned)
    {
        var kinds = (TableStore)World.GetStore(IdleModule.Kinds);
        kinds.Write<long>(IdleModule.WorkshopsOwned)[RowOf<WorkshopKindDef>(Defs, kind)] = owned;
    }

    /// <summary>How many workshops stand in the world now, as the game reports it at the end of a tick.</summary>
    internal long Standing => Metric("idle:workshops.standing");

    /// <summary>How many workshops a new game or a restart stands, over every kind the content holds.</summary>
    internal long StartingWorkshops()
    {
        var starting = 0L;
        foreach (var (_, kind) in Defs.AllOf<WorkshopKindDef>())
        {
            starting += kind.StartingCount;
        }

        return starting;
    }

    /// <summary>What the next workshop of <paramref name="kind"/> costs the game.</summary>
    internal long NextCost(NamespacedId kind)
    {
        var kinds = (TableStore)World.GetStore(IdleModule.Kinds);
        return kinds.Read<long>(IdleModule.NextCost)[RowOf<WorkshopKindDef>(Defs, kind)];
    }

    /// <summary>Asks the next tick to stand another workshop of <paramref name="kind"/>.</summary>
    internal void Buy(NamespacedId kind) => BuyRow(RowOf<WorkshopKindDef>(Defs, kind));

    /// <summary>Asks the next tick to buy a row of the workshop kinds, whether a kind holds that row or not.</summary>
    internal void BuyRow(int kind) =>
        World.Submit(
            IdleModule.BuyWorkshop,
            playerSlot: 0,
            World.Tick,
            sequence: _purchases++,
            new Purchase(kind),
            Purchase.Write);

    /// <summary>How many ticks a run of <paramref name="kind"/>'s recipe takes, upgrades counted.</summary>
    internal long WorkTicks(NamespacedId kind)
    {
        var kinds = (TableStore)World.GetStore(IdleModule.Kinds);
        return kinds.Read<long>(IdleModule.WorkTicks)[RowOf<WorkshopKindDef>(Defs, kind)];
    }

    /// <summary>How much a run of <paramref name="kind"/>'s recipe makes, upgrades counted.</summary>
    internal long RunOutput(NamespacedId kind)
    {
        var kinds = (TableStore)World.GetStore(IdleModule.Kinds);
        return kinds.Read<long>(IdleModule.RunOutput)[RowOf<WorkshopKindDef>(Defs, kind)];
    }

    /// <summary>Whether the game owns <paramref name="upgrade"/>.</summary>
    internal bool Upgraded(NamespacedId upgrade)
    {
        var upgrades = (TableStore)World.GetStore(IdleModule.Owned);
        return upgrades.Read<long>(IdleModule.UpgradeOwned)[RowOf<UpgradeDef>(Defs, upgrade)] != 0;
    }

    /// <summary>What <paramref name="upgrade"/> costs, as its def says.</summary>
    internal long UpgradeCost(NamespacedId upgrade) =>
        Defs.AllOf<UpgradeDef>()[RowOf<UpgradeDef>(Defs, upgrade)].Def.Cost;

    /// <summary>Asks the next tick to buy <paramref name="upgrade"/>.</summary>
    internal void BuyUpgrade(NamespacedId upgrade) => BuyUpgradeRow(RowOf<UpgradeDef>(Defs, upgrade));

    /// <summary>Asks the next tick to buy every upgrade the loaded content holds.</summary>
    internal void BuyEveryUpgrade()
    {
        for (var upgrade = 0; upgrade < Defs.AllOf<UpgradeDef>().Length; upgrade++)
        {
            BuyUpgradeRow(upgrade);
        }
    }

    /// <summary>Asks the next tick to buy a row of the upgrades, whether an upgrade holds that row or not.</summary>
    internal void BuyUpgradeRow(int upgrade) =>
        World.Submit(
            IdleModule.BuyUpgrade,
            playerSlot: 0,
            World.Tick,
            sequence: _purchases++,
            new Purchase(upgrade),
            Purchase.Write);

    /// <summary>How many times the player has started over on <paramref name="restart"/>.</summary>
    internal long TimesRestarted(NamespacedId restart)
    {
        var restarts = (TableStore)World.GetStore(IdleModule.Restarted);
        return restarts.Read<long>(IdleModule.TimesTaken)[RowOf<RestartDef>(Defs, restart)];
    }

    /// <summary>What <paramref name="restart"/> asks a run to have earned before it may be started over.</summary>
    internal long RestartThreshold(NamespacedId restart) =>
        Defs.AllOf<RestartDef>()[RowOf<RestartDef>(Defs, restart)].Def.Threshold;

    /// <summary>Asks the next tick to start the run over on <paramref name="restart"/>.</summary>
    internal void Restart(NamespacedId restart) => RestartRow(RowOf<RestartDef>(Defs, restart));

    /// <summary>Asks the next tick to start over on a row of the restarts, whether one holds that row or not.</summary>
    internal void RestartRow(int restart) =>
        World.Submit(
            IdleModule.Restart,
            playerSlot: 0,
            World.Tick,
            sequence: _purchases++,
            new Purchase(restart),
            Purchase.Write);

    /// <summary>Asks the next tick to plant the game's one fault on <paramref name="good"/>.</summary>
    internal void Plant(NamespacedId good) => PlantRow(RowOf(Defs, good));

    /// <summary>Asks the next tick to plant it on a row of the goods, whether a good holds that row or not.</summary>
    internal void PlantRow(int good) =>
        World.Submit(
            IdleModule.PlantAFault,
            playerSlot: 0,
            World.Tick,
            sequence: _purchases++,
            new PlantedFault(good),
            PlantedFault.Write);

    /// <summary>Which good a fault is armed on, as the game writes it, or nothing where none is.</summary>
    internal long ArmedPlant() =>
        ((TableStore)World.GetStore(IdleModule.Planted)).Read<long>(IdleModule.PlantedGood)[0];

    /// <summary>Why the last tick that ran refused the one command it refused.</summary>
    internal NamespacedId Refusal() =>
        World.RejectedCommandCount == 1
            ? World.GetRejectedCommand(0).Reason
            : throw new InvalidOperationException(
                $"The last tick refused {World.RejectedCommandCount} commands, not one.");

    /// <summary>Puts the game's coins at <paramref name="coins"/>.</summary>
    internal void SetCoins(long coins)
    {
        var purse = (TableStore)World.GetStore(IdleModule.Coins);
        purse.Write<long>(IdleModule.CoinCount)[0] = coins;
    }

    /// <summary>What the series called <paramref name="series"/> held on the last tick sampled.</summary>
    internal long Metric(string series)
    {
        for (var found = 0; found < World.Metrics.SeriesCount; found++)
        {
            if (string.Equals(World.Metrics.GetSeriesName(found), series, StringComparison.Ordinal))
            {
                return World.Metrics.GetValue(found, World.Metrics.SampleCount - 1);
            }
        }

        throw new InvalidOperationException($"The world records no metric called '{series}'.");
    }

    /// <summary>
    /// The row of the stock store that holds <paramref name="good"/>: the goods of the whole load in slot
    /// order, which is how the game numbers its rows.
    /// </summary>
    internal static int RowOf(DefDatabase defs, NamespacedId good) => RowOf<GoodDef>(defs, good);

    // The row a def of one type holds: the defs of that type in slot order, which is how the game numbers
    // the rows of the stores it keeps one row per good or per workshop kind in.
    private static int RowOf<TDef>(DefDatabase defs, NamespacedId id)
        where TDef : class
    {
        var defsOfType = defs.AllOf<TDef>();
        for (var row = 0; row < defsOfType.Length; row++)
        {
            if (defsOfType[row].Id == id)
            {
                return row;
            }
        }

        throw new InvalidOperationException($"The loaded content holds nothing called '{id}'.");
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }
}
