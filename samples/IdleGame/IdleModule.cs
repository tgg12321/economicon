// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The idle game as a world's worth of parts: the stock of every good the loaded content holds, the
/// workshops that make them, and the two systems that found and work those workshops. Everything the game
/// knows comes from defs, so a pack added after it changes what the game is without a line of code.
/// </summary>
public sealed class IdleModule : IModule
{
    /// <summary>The column of <see cref="Stock"/> holding how many units of that good the game has.</summary>
    public const int StockCount = 0;

    /// <summary>
    /// The column of <see cref="Stock"/> tallying how many units of that good the run's workshops have made.
    /// </summary>
    public const int StockMade = 1;

    /// <summary>
    /// The column of <see cref="Stock"/> tallying how many units of that good the run's workshops have taken
    /// as the input of a recipe.
    /// </summary>
    public const int StockUsed = 2;

    /// <summary>The column of <see cref="Prices"/> holding what a unit of that good sells for.</summary>
    public const int GoodPrice = 0;

    /// <summary>
    /// The column of <see cref="Prices"/> holding what a sale of that good is paid over its price, one by
    /// default and more or less where an upgrade says so.
    /// </summary>
    public const int SaleBonus = 1;

    /// <summary>
    /// The column of <see cref="Prices"/> naming the good its row stands for. One of the four below: every
    /// row of a store the game keeps per def stands for one def of the loaded content, in that content's own
    /// order, and a dense content ID means nothing outside the run that gave it (design section 4.3). The
    /// reference is what puts the def's <c>pack:name</c> in a save's ID table, so a save read back where a
    /// pack it was made with is gone is refused naming that pack (design section 6) rather than restoring
    /// one good's numbers onto another. Written once when the world is built and never again.
    /// </summary>
    public const int PricedGood = 2;

    /// <summary>The column of <see cref="Coins"/> holding how many coins the game has to spend.</summary>
    public const int CoinCount = 0;

    /// <summary>The column of <see cref="Coins"/> tallying what the run has spent of what it earned.</summary>
    public const int CoinsSpent = 1;

    /// <summary>The column of <see cref="Sales"/> holding how many units of that good the run has sold.</summary>
    public const int SoldCount = 0;

    /// <summary>The column of <see cref="Sales"/> holding what selling that good has earned the run.</summary>
    public const int EarnedCoins = 1;

    /// <summary>
    /// The column of <see cref="AutoSell"/> holding whether that good is sold into the market every tick.
    /// </summary>
    public const int SellingEachTick = 0;

    /// <summary>The column of <see cref="Kinds"/> holding how many workshops of that kind stand.</summary>
    public const int WorkshopsOwned = 0;

    /// <summary>The column of <see cref="Kinds"/> holding what the next workshop of that kind costs.</summary>
    public const int NextCost = 1;

    /// <summary>The column of <see cref="Kinds"/> holding how many ticks a run of that kind's recipe takes.</summary>
    public const int WorkTicks = 2;

    /// <summary>The column of <see cref="Kinds"/> holding how many units a run of that kind's recipe makes.</summary>
    public const int RunOutput = 3;

    /// <summary>
    /// The column of <see cref="Kinds"/> holding how many workshops of that kind the game owes the world:
    /// bought or started with, and not yet stood. The founding of the next tick stands them and clears it.
    /// </summary>
    public const int WorkshopsOwed = 4;

    /// <summary>The column of <see cref="Kinds"/> naming the workshop kind its row stands for.</summary>
    public const int OwnedKind = 5;

    /// <summary>The column of <see cref="Owned"/> holding whether the player has bought that upgrade.</summary>
    public const int UpgradeOwned = 0;

    /// <summary>The column of <see cref="Owned"/> naming the upgrade its row stands for.</summary>
    public const int TheUpgrade = 1;

    /// <summary>The column of <see cref="Restarted"/> holding how often the player has taken that restart.</summary>
    public const int TimesTaken = 0;

    /// <summary>
    /// The column of <see cref="Restarted"/> holding which tick the last run taken on it ended, or
    /// <see cref="Restarts.NoTick"/> while no run has been.
    /// </summary>
    public const int LastRunEndedOn = 1;

    /// <summary>The column of <see cref="Restarted"/> naming the restart its row stands for.</summary>
    public const int TheRestart = 2;

    /// <summary>
    /// The column of <see cref="Planted"/> holding which good the fault armed by
    /// <see cref="PlantAFault"/> is on, as its row among the goods plus one. A store opens at nought and
    /// nought is the first good's own row, so nought is <see cref="NothingPlanted"/> instead.
    /// </summary>
    public const int PlantedGood = 0;

    /// <summary>What <see cref="PlantedGood"/> holds while no fault is armed, which is how a run starts.</summary>
    public const long NothingPlanted = 0;

    /// <summary>The number of ticks a run of a workshop kind's recipe takes, which an upgrade may change.</summary>
    public const string WorkTicksValue = "idle.work.ticks";

    /// <summary>The number of units a run of a workshop kind's recipe makes, which an upgrade may change.</summary>
    public const string RunOutputValue = "idle.run.output";

    /// <summary>What a sale of a good is paid over its price, which an upgrade may change.</summary>
    public const string SaleBonusValue = "idle.sale.bonus";

    /// <summary>The store holding the game's stock, one row per good in the order the load numbers them.</summary>
    public static readonly NamespacedId Stock = new("idle:stock");

    /// <summary>The store holding the game's coins, in its one row.</summary>
    public static readonly NamespacedId Coins = new("idle:coins");

    /// <summary>The store holding what each good sells for, one row per good, numbered as the stock is.</summary>
    public static readonly NamespacedId Prices = new("idle:prices");

    /// <summary>The store tallying what each good has sold over the run, one row per good, numbered as the stock is.</summary>
    public static readonly NamespacedId Sales = new("idle:sales");

    /// <summary>
    /// The store holding which goods sell themselves every tick, one row per good, numbered as the stock is.
    /// </summary>
    public static readonly NamespacedId AutoSell = new("idle:auto-sell");

    /// <summary>
    /// The store holding what each kind of workshop stands at, one row per kind in the order the load
    /// numbers them.
    /// </summary>
    public static readonly NamespacedId Kinds = new("idle:kinds");

    /// <summary>
    /// The store holding which upgrades the player has bought, one row per upgrade in the order the load
    /// numbers them.
    /// </summary>
    public static readonly NamespacedId Owned = new("idle:upgrades");

    /// <summary>
    /// The store holding how often the player has started the game over each way the content offers, one row
    /// per restart in the order the load numbers them.
    /// </summary>
    public static readonly NamespacedId Restarted = new("idle:restarts");

    /// <summary>The action, and the command, that sells stock into the market at its price of the moment.</summary>
    public static readonly NamespacedId Sell = new("idle:sell");

    /// <summary>The action, and the command, that stands another workshop of a kind for its cost in coins.</summary>
    public static readonly NamespacedId BuyWorkshop = new("idle:buy-workshop");

    /// <summary>The action, and the command, that buys an upgrade for its cost in coins, once per run.</summary>
    public static readonly NamespacedId BuyUpgrade = new("idle:buy-upgrade");

    /// <summary>
    /// The action, and the command, that clears the run away for a bonus that holds from then on.
    /// </summary>
    public static readonly NamespacedId Restart = new("idle:restart");

    /// <summary>The action, and the command, that switches a good's auto-sell on or off.</summary>
    public static readonly NamespacedId SwitchAutoSell = new("idle:switch-auto-sell");

    /// <summary>
    /// The action, and the command, that arms the one fault the game can be asked to plant in itself: the
    /// tick it arrives on closes with one good's price a coin under its floor, which breaks
    /// <see cref="PricesInBand"/>. It is there so that a failure can be planted on purpose and the bundle
    /// the run leaves can be shown to reproduce it (design section 9). Nothing of the game's own content or
    /// play sends it: a run that never carries this command plants nothing.
    /// </summary>
    public static readonly NamespacedId PlantAFault = new("idle:plant-a-fault");

    /// <summary>The store a planted fault is armed in, in its one row.</summary>
    public static readonly NamespacedId Planted = new("idle:planted");

    /// <summary>The system that breaks the armed good's price at the close of the tick.</summary>
    public static readonly NamespacedId Planting = new("idle:planting");

    /// <summary>Why a sale of a good the loaded content does not hold is refused.</summary>
    public static readonly NamespacedId NoSuchGood = new("idle:no-such-good");

    /// <summary>Why a sale of under one unit is refused.</summary>
    public static readonly NamespacedId NoUnitsSold = new("idle:no-units-sold");

    /// <summary>Why a sale of more than the game holds is refused.</summary>
    public static readonly NamespacedId NotInStock = new("idle:not-in-stock");

    /// <summary>Why buying a kind of workshop the loaded content does not hold is refused.</summary>
    public static readonly NamespacedId NoSuchWorkshop = new("idle:no-such-workshop");

    /// <summary>Why buying anything the game cannot pay for is refused.</summary>
    public static readonly NamespacedId TooFewCoins = new("idle:too-few-coins");

    /// <summary>Why buying a workshop of a kind that already stands as often as it may is refused.</summary>
    public static readonly NamespacedId NoRoomForMore = new("idle:no-room-for-more");

    /// <summary>Why buying an upgrade the loaded content does not hold is refused.</summary>
    public static readonly NamespacedId NoSuchUpgrade = new("idle:no-such-upgrade");

    /// <summary>Why buying an upgrade the player already owns is refused.</summary>
    public static readonly NamespacedId AlreadyUpgraded = new("idle:already-upgraded");

    /// <summary>Why starting over a way the loaded content does not hold is refused.</summary>
    public static readonly NamespacedId NoSuchRestart = new("idle:no-such-restart");

    /// <summary>Why starting over before the run has earned what the restart asks for is refused.</summary>
    public static readonly NamespacedId TooLittleEarned = new("idle:too-little-earned");

    /// <summary>Which kind of workshop an entity is, as the number the load gives that kind.</summary>
    public static readonly NamespacedId WorkshopKind = new("idle:workshop-kind");

    /// <summary>How many ticks a workshop has worked on the run it is part way through.</summary>
    public static readonly NamespacedId WorkshopProgress = new("idle:workshop-progress");

    /// <summary>
    /// What a view draws the workshops from: one row per standing workshop, carrying the kind it is, copied
    /// at every tick boundary into buffers of the reader's own. A view reads those and never the stores a
    /// tick writes, which is what lets a frame be drawn while a tick runs.
    /// </summary>
    public static readonly NamespacedId StandingWorkshops = new("idle:workshops");

    /// <summary>
    /// What a screen shows the purse from: the coins the player has to spend, in the one row the game keeps
    /// them in. A screen reads this and never the store a tick writes, as every reader of a publication does.
    /// </summary>
    public static readonly NamespacedId Purse = new("idle:purse");

    /// <summary>
    /// What a screen shows the market from: one row per good in the order the load numbers them, carrying
    /// how many units are in stock and what one of them sells for now.
    /// </summary>
    public static readonly NamespacedId GoodsOnOffer = new("idle:goods");

    /// <summary>
    /// What a screen shows the workshops from: one row per kind of workshop, carrying how many of that kind
    /// stand and what the next one costs.
    /// </summary>
    public static readonly NamespacedId KindsOwned = new("idle:workshop-kinds");

    /// <summary>
    /// What a screen shows the upgrades from: one row per upgrade the content holds, carrying whether the
    /// player has bought it. What it costs is the def's own and never changes, so it is not published.
    /// </summary>
    public static readonly NamespacedId UpgradesBought = new("idle:bought-upgrades");

    /// <summary>The system that records the workshops a new game starts with.</summary>
    public static readonly NamespacedId Founding = new("idle:founding");

    /// <summary>The system that lays every owned upgrade over the numbers the content gives.</summary>
    public static readonly NamespacedId Upgrading = new("idle:upgrading");

    /// <summary>The system that works every standing workshop for a tick.</summary>
    public static readonly NamespacedId Working = new("idle:working");

    /// <summary>The system that sells a tick's stock of every good whose auto-sell is on.</summary>
    public static readonly NamespacedId AutoSelling = new("idle:auto-selling");

    /// <summary>The system that opens the market and moves every price for a tick.</summary>
    public static readonly NamespacedId Trading = new("idle:trading");

    /// <summary>The system that records what the game is worth at the end of a tick.</summary>
    public static readonly NamespacedId Reports = new("idle:reports");

    /// <summary>The rule that no price ever leaves the band its good's def gives it.</summary>
    public static readonly NamespacedId PricesInBand = new("idle:prices-in-band");

    /// <summary>The rule that what the game earned selling a good is what its sales could have paid.</summary>
    public static readonly NamespacedId SalesAddUp = new("idle:sales-add-up");

    /// <summary>The rule that the game never holds less than nothing of a good or in coins.</summary>
    public static readonly NamespacedId NothingOwed = new("idle:nothing-owed");

    /// <summary>The rule that every kind stands exactly as many workshops as it says it owns.</summary>
    public static readonly NamespacedId WorkshopsStandAsOwned = new("idle:workshops-stand-as-owned");

    /// <summary>The stock row of a def that is no good, and so holds no stock.</summary>
    internal const int NoStockRow = -1;

    /// <inheritdoc />
    public NamespacedId Id { get; } = new("idle:game");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Adds the stock of every good the content holds, the workshops that work its recipes, and the systems
    /// that found and work them.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var goods = builder.Defs.AllOf<GoodDef>();
        var stock = builder.AddTableStore(Stock, goods.Length, typeof(long), typeof(long), typeof(long));
        var coins = builder.AddTableStore(Coins, 1, typeof(long), typeof(long));
        var prices = TheRowsOfEachDef<GoodDef>(
            builder, Prices, PricedGood, typeof(Fixed64), typeof(Fixed64));
        var market = new Market(prices, goods);
        var sales = builder.AddTableStore(Sales, goods.Length, typeof(long), typeof(long));
        var orders = builder.AddTableStore(AutoSell, goods.Length, typeof(long));
        var kinds = TheRowsOfEachDef<WorkshopKindDef>(
            builder,
            Kinds,
            OwnedKind,
            typeof(long),
            typeof(long),
            typeof(long),
            typeof(long),
            typeof(long));
        var workshops = new Workshops(
            builder, stock, kinds, StockRowOfEachDef(builder.Defs, goods), GoodIds(goods));
        var (upgrades, restarts) = AddEarnedNumbers(builder, workshops, market, kinds, prices, goods.Length);
        var selling = new SellAction(market, stock, coins, sales);
        AddSystems(
            builder,
            workshops,
            restarts,
            market,
            new AutoSelling(selling, orders, stock),
            new Reporting(builder, stock, coins, workshops, goods));
        AddCommands(builder, selling, workshops, upgrades, coins, orders);
        AddRestart(builder, new RestartAction(restarts, workshops, upgrades, stock, coins, sales));
        AddThePlant(builder, builder.AddTableStore(Planted, rowCount: 1, typeof(long)), market, goods.Length);
        AddRules(builder, market, workshops, stock, coins, sales, kinds, goods);
        builder.AddPublication(
            new PublicationDeclaration(StandingWorkshops)
            {
                Components = [WorkshopKind],
                Reads = [WorkshopKind],
            });
        AddScreenPublications(builder);
    }

    // What a screen of the game shows, one publication per shape of row: the purse is one row, the goods are
    // a row each, the kinds of workshop are a row each and so are the upgrades. They are apart because a
    // publication's rows are the rows of the stores it copies, and these stores are of four different
    // lengths; a screen subscribes to whichever of them it shows.
    private static void AddScreenPublications(ModuleBuilder builder)
    {
        builder.AddPublication(
            new PublicationDeclaration(Purse, new PublishedColumn(Coins, CoinCount)) { Reads = [Coins] });
        builder.AddPublication(
            new PublicationDeclaration(
                GoodsOnOffer, new PublishedColumn(Stock, StockCount), new PublishedColumn(Prices, GoodPrice))
            {
                Reads = [Stock, Prices],
            });
        builder.AddPublication(
            new PublicationDeclaration(
                KindsOwned, new PublishedColumn(Kinds, WorkshopsOwned), new PublishedColumn(Kinds, NextCost))
            {
                Reads = [Kinds],
            });
        builder.AddPublication(
            new PublicationDeclaration(UpgradesBought, new PublishedColumn(Owned, UpgradeOwned))
            {
                Reads = [Owned],
            });
    }

    /// <summary>
    /// Registers the numbers of the game an upgrade may change, so a pack can write effects on them without
    /// a line of code.
    /// </summary>
    public void RegisterRuleValues(RuleValueRegistry values)
    {
        ArgumentNullException.ThrowIfNull(values);
        values.Add(new RuleValue(WorkTicksValue, RuleValueType.Whole) { Readable = true, Writable = true });
        values.Add(new RuleValue(RunOutputValue, RuleValueType.Whole) { Readable = true, Writable = true });
        values.Add(new RuleValue(SaleBonusValue, RuleValueType.Fixed64) { Readable = true, Writable = true });
    }

    // The numbers an upgrade or a restart may change, bound to the columns they live in so the content's own
    // effects reach them, and the system that lays what the player has earned over those numbers before a
    // tick's work reads them.
    private static (Upgrades Upgrades, Restarts Restarts) AddEarnedNumbers(
        ModuleBuilder builder,
        Workshops workshops,
        Market market,
        TableStore kinds,
        TableStore prices,
        int goods)
    {
        builder.BindRuleValue(WorkTicksValue, kinds, WorkTicks);
        builder.BindRuleValue(RunOutputValue, kinds, RunOutput);
        builder.BindRuleValue(SaleBonusValue, prices, SaleBonus);
        (string Value, int Rows)[] targets =
            [(WorkTicksValue, kinds.RowCount), (RunOutputValue, kinds.RowCount), (SaleBonusValue, goods)];
        var upgrades = new Upgrades(
            builder,
            TheRowsOfEachDef<UpgradeDef>(builder, Owned, TheUpgrade, typeof(long)),
            targets);
        var restarts = new Restarts(
            builder,
            TheRowsOfEachDef<RestartDef>(builder, Restarted, TheRestart, typeof(long), typeof(long)),
            targets);
        builder.AddSystem(
            new SystemDeclaration(
                Upgrading, SystemPhase.PreUpdate, new UpgradingSystem(upgrades, restarts, workshops, market))
            {
                Reads = [Owned, Restarted],
                Writes = [Kinds, Prices],
            });
        return (upgrades, restarts);
    }

    // The systems of a tick, in the order they run: the workshops a new game starts with, a tick's work in
    // every standing one, what the tick's standing orders sell, the drift of the prices after it, and the
    // reading the tick leaves behind.
    private static void AddSystems(
        ModuleBuilder builder,
        Workshops workshops,
        Restarts restarts,
        Market market,
        AutoSelling autoSelling,
        Reporting reporting)
    {
        builder.AddSystem(
            new SystemDeclaration(Founding, SystemPhase.PreUpdate, new FoundingSystem(workshops))
            {
                Writes = [Kinds, WorkshopKind, WorkshopProgress],
            });
        builder.AddSystem(
            new SystemDeclaration(Working, SystemPhase.Update, new WorkingSystem(workshops, restarts))
            {
                After = [Founding],
                Reads = [WorkshopKind, Restarted],
                Writes = [WorkshopProgress, Stock],
            });
        builder.AddSystem(
            new SystemDeclaration(AutoSelling, SystemPhase.PostUpdate, new AutoSellingSystem(autoSelling))
            {
                Reads = [AutoSell],
                Writes = [Stock, Coins, Sales, Prices],
            });
        builder.AddSystem(
            new SystemDeclaration(Trading, SystemPhase.PostUpdate, new TradingSystem(market))
            {
                After = [AutoSelling],
                Writes = [Prices],
            });
        builder.AddSystem(
            new SystemDeclaration(Reports, SystemPhase.Publish, new ReportingSystem(reporting))
            {
                Reads = [Stock, Coins, WorkshopKind, WorkshopProgress],
            });
    }

    // Everything a player can ask of a tick: selling stock, standing another workshop, and switching a
    // good's auto-sell on or off.
    private void AddCommands(
        ModuleBuilder builder,
        SellAction selling,
        Workshops workshops,
        Upgrades upgrades,
        TableStore coins,
        TableStore orders)
    {
        var sell = builder.AddAction(
            new ActionDeclaration<Sale>(Sell, selling)
            {
                Reads = [Prices],
                Writes = [Prices, Stock, Coins, Sales],
            });
        builder.AddCommandType(Sell, sell, ReadSale);
        var buy = builder.AddAction(
            new ActionDeclaration<Purchase>(BuyWorkshop, new BuyWorkshopAction(workshops, coins))
            {
                Reads = [Kinds, Coins],
                Writes = [Kinds, Coins],
            });
        builder.AddCommandType(BuyWorkshop, buy, ReadPurchase);
        var upgrade = builder.AddAction(
            new ActionDeclaration<Purchase>(BuyUpgrade, new BuyUpgradeAction(upgrades, coins))
            {
                Reads = [Owned, Coins],
                Writes = [Owned, Coins],
            });
        builder.AddCommandType(BuyUpgrade, upgrade, ReadPurchase);
        var switchAutoSell = builder.AddAction(
            new ActionDeclaration<StandingOrder>(SwitchAutoSell, new SwitchAutoSellAction(orders))
            {
                Writes = [AutoSell],
            });
        builder.AddCommandType(SwitchAutoSell, switchAutoSell, ReadStandingOrder);
    }

    // Starting the run over, declared apart from the rest only because it writes nearly every store the game
    // keeps: a run is everything the player built up.
    private void AddRestart(ModuleBuilder builder, RestartAction restarting)
    {
        var restart = builder.AddAction(
            new ActionDeclaration<Purchase>(Restart, restarting)
            {
                Reads = [Sales, Restarted],
                Writes = [Stock, Coins, Sales, Owned, Kinds, Restarted, WorkshopKind, WorkshopProgress],
            });
        builder.AddCommandType(Restart, restart, ReadPurchase);
    }

    // The one fault the game can be asked to plant in itself, declared apart from the player's commands
    // because planting one is nothing a player may do: PlayerControls carries no plant, so a bot, a screen
    // and a script cannot send one. A scenario file and a test can, which is what a planted failure is for.
    private void AddThePlant(ModuleBuilder builder, TableStore planted, Market market, int goods)
    {
        var plant = builder.AddAction(
            new ActionDeclaration<PlantedFault>(PlantAFault, new PlantFaultAction(planted, goods))
            {
                Writes = [Planted],
            });
        builder.AddCommandType(PlantAFault, plant, ReadPlantedFault);
        builder.AddSystem(
            new SystemDeclaration(Planting, SystemPhase.Publish, new PlantingSystem(planted, market))
            {
                Reads = [Planted],
                Writes = [Planted, Prices],
            });
    }

    // The rules a tick of the game must leave standing, each naming the good whose numbers went wrong.
    private static void AddRules(
        ModuleBuilder builder,
        Market market,
        Workshops workshops,
        TableStore stock,
        TableStore coins,
        TableStore sales,
        TableStore kinds,
        IReadOnlyList<(NamespacedId Id, GoodDef Def)> goods)
    {
        builder.AddInvariant(
            new InvariantDeclaration(SalesAddUp, new SalesAddUpInvariant(market, sales, GoodIds(goods)))
            {
                Reads = [Sales],
            });
        builder.AddInvariant(
            new InvariantDeclaration(PricesInBand, new PricesInBandInvariant(market, GoodIds(goods)))
            {
                Reads = [Prices],
            });
        builder.AddInvariant(
            new InvariantDeclaration(NothingOwed, new NothingOwedInvariant(stock, coins, GoodIds(goods)))
            {
                Reads = [Stock, Coins],
            });
        builder.AddInvariant(
            new InvariantDeclaration(
                WorkshopsStandAsOwned, new WorkshopsStandAsOwnedInvariant(workshops, kinds))
            {
                Reads = [Kinds, WorkshopKind, WorkshopProgress],
            });
    }

    // The payload reader of the module's command type, as a method of the module rather than the struct's
    // generated static one: Roslyn keeps the delegate it makes of a static method in a static field of the
    // assembly the conversion is written in, and a simulation assembly holds no static state a world could
    // reach (the determinism rule).
    private Sale ReadSale(ref ByteReader reader) => Sale.Read(ref reader);

    private Purchase ReadPurchase(ref ByteReader reader) => Purchase.Read(ref reader);

    private StandingOrder ReadStandingOrder(ref ByteReader reader) => StandingOrder.Read(ref reader);

    private PlantedFault ReadPlantedFault(ref ByteReader reader) => PlantedFault.Read(ref reader);

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes) => IdlePack.Register(defTypes);

    // Which row of the stock store each def of the whole load holds, so a recipe's reference to a good
    // becomes an index into the store once, while the world is built, and never on a tick.
    private static int[] StockRowOfEachDef(
        DefDatabase defs,
        IReadOnlyList<(NamespacedId Id, GoodDef Def)> goods)
    {
        var rows = new int[defs.Count];
        Array.Fill(rows, NoStockRow);
        for (var row = 0; row < goods.Count; row++)
        {
            rows[defs.TryGetSlot(goods[row].Id, out var slot) ? slot : throw Missing(goods[row].Id)] = row;
        }

        return rows;
    }

    // The goods in stock row order, so a broken rule can name the good whose count went wrong.
    private static NamespacedId[] GoodIds(IReadOnlyList<(NamespacedId Id, GoodDef Def)> goods)
    {
        var ids = new NamespacedId[goods.Count];
        for (var row = 0; row < ids.Length; row++)
        {
            ids[row] = goods[row].Id;
        }

        return ids;
    }

    private static InvalidOperationException Missing(NamespacedId good) =>
        new($"The good '{good}' is in the loaded content but has no slot of its own.");

    // A store of one row per def of TDef, with a last column naming the def each row stands for
    // (PricedGood): the stores whose rows are the content's own order and whose other columns the game
    // writes as it plays.
    private static TableStore TheRowsOfEachDef<TDef>(
        ModuleBuilder builder, NamespacedId id, int naming, params ReadOnlySpan<Type> columnTypes)
        where TDef : class
    {
        var store = builder.AddTableStore(
            id, builder.Defs.AllOf<TDef>().Length, [.. columnTypes, typeof(ContentRef)]);
        NameTheDefOfEachRow<TDef>(builder.Defs, store, naming);
        return store;
    }

    // Writes into naming the def each row of store stands for, which is the def of TDef at that row of the
    // load's own order. Once, as the world is built: the content of a world never changes under it, and a
    // save read into it rewrites the column to this run's numbers for the names the save gave them.
    private static void NameTheDefOfEachRow<TDef>(DefDatabase defs, TableStore store, int naming)
        where TDef : class
    {
        var references = store.Write<ContentRef>(naming);
        var all = defs.AllOf<TDef>();
        for (var row = 0; row < all.Length; row++)
        {
            references[row] = defs.TryGetSlot(all[row].Id, out var slot)
                ? ContentRef.Of(slot)
                : throw new InvalidOperationException(
                    $"The def '{all[row].Id}' is in the loaded content but has no slot of its own.");
        }
    }

    // The system that stands the workshops the game owes the world: what a new game or a restart starts
    // with, and what the player bought.
    private sealed class FoundingSystem(Workshops workshops) : ISystem
    {
        public void Run(in SystemContext context) => workshops.StandWhatIsOwed(in context);
    }

    // The system that lays everything the player has earned over the numbers the content gives, so a tick's
    // work and the tick's sales read the numbers he has earned rather than the ones the packs wrote. The
    // bonus of every restart he has taken goes down first: it is the floor the run he is in is built on.
    private sealed class UpgradingSystem(
        Upgrades upgrades, Restarts restarts, Workshops workshops, Market market) : ISystem
    {
        public void Run(in SystemContext context)
        {
            workshops.WriteBaseWork();
            market.WriteBaseBonus();
            restarts.Apply(in context);
            upgrades.Apply(in context);
            workshops.SettleWork();
            market.SettleBonus();
        }
    }

    // The system that works every standing workshop for a tick.
    private sealed class WorkingSystem(Workshops workshops, Restarts restarts) : ISystem
    {
        public void Run(in SystemContext context)
        {
            // Not on the tick the player started over on: the workshops of the run he just cleared away are
            // only taken out of the world at the end of that tick, so working them would pour the output of a
            // run that is over into a stockroom the restart has just emptied.
            if (!restarts.EndedARunOn(context.Tick))
            {
                workshops.Work(in context);
            }
        }
    }

    // The system that sells a tick's stock of every good whose auto-sell is on.
    private sealed class AutoSellingSystem(AutoSelling selling) : ISystem
    {
        public void Run(in SystemContext context) => selling.Sell(in context);
    }

    // The system that opens the market and moves every price for a tick.
    private sealed class TradingSystem(Market market) : ISystem
    {
        public void Run(in SystemContext context) => market.Trade(in context);
    }

    // The system that records what the game is worth at the end of a tick.
    private sealed class ReportingSystem(Reporting reporting) : ISystem
    {
        public void Run(in SystemContext context) => reporting.Report();
    }

    // Breaking the armed good's price, at the close of the tick whose commands armed it. In Publish and not
    // in the action itself because everything that moves a price clamps it to the good's band and the
    // market's own drift runs in PostUpdate: a price written earlier in the tick would be back inside the
    // band before the rules are checked. Publish is a tick's last phase and the rules are checked after it
    // (design section 4.4), so what this writes is what the rule sees. A tick nothing armed reads one number
    // and writes nothing, so the store is not hashed again and nothing is paid for a fault nobody planted.
    private sealed class PlantingSystem(TableStore planted, Market market) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var armed = planted.Read<long>(PlantedGood)[0];
            if (armed == NothingPlanted)
            {
                return;
            }

            market.PlantAFaultIn((int)(armed - 1));
            planted.Write<long>(PlantedGood)[0] = NothingPlanted;
        }
    }

    // The rule that a price stays inside the band its good's def gives. Everything that moves a price clamps
    // it to that band, so a price outside it is a sale or a drift that got past the clamp, and the world is
    // stopped rather than left paying coins the game's own content says the good is not worth.
    private sealed class PricesInBandInvariant(Market market, NamespacedId[] goods) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            var prices = market.Prices;
            for (var row = 0; row < prices.Length; row++)
            {
                var (floor, ceiling) = market.Band(row);
                if (prices[row] < floor || prices[row] > ceiling)
                {
                    context.Fail(
                        FormattableString.Invariant(
                            $"A unit of the good '{goods[row]}' sells for {prices[row]}, outside {floor} to {ceiling}."));
                }
            }
        }
    }

    // The rule that the coins a good has earned are coins its own sales could have paid: every unit sold at
    // no more than the ceiling of its band, and nothing earned on a good nothing was sold of. A sale rounds
    // to the whole coin the purse holds, which can round up by half a coin, and only a sale of a unit or
    // more is accepted, so the units sold cover every rounding the run can have done.
    private sealed class SalesAddUpInvariant(Market market, TableStore sales, NamespacedId[] goods) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            var sold = sales.Read<long>(SoldCount);
            var earned = sales.Read<long>(EarnedCoins);
            for (var row = 0; row < sold.Length; row++)
            {
                var most = DMath.Add(DMath.Scale(sold[row], market.Band(row).Ceiling), sold[row]);
                if (sold[row] < 0 || earned[row] < 0 || earned[row] > most)
                {
                    context.Fail(
                        FormattableString.Invariant(
                            $"Selling {sold[row]} of the good '{goods[row]}' earned {earned[row]}, over {most}."));
                }
            }
        }
    }

    // The rule that ties what stands to what the game says it owns: a workshop stands because a kind owes
    // one, so a tick that leaves the two apart has lost a workshop or stood one nothing paid for.
    private sealed class WorkshopsStandAsOwnedInvariant(Workshops workshops, TableStore kinds) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            var owned = kinds.Read<long>(WorkshopsOwned);
            var claimed = 0L;
            for (var kind = 0; kind < owned.Length; kind++)
            {
                claimed = DMath.Add(claimed, owned[kind]);
            }

            var standing = workshops.StandingCount();
            if (standing != claimed)
            {
                context.Fail(
                    FormattableString.Invariant(
                        $"The game stands {standing} workshops and says it owns {claimed}."));
            }
        }
    }

    // The rule that nothing the game holds ever falls below nothing. A count only goes negative where the
    // game has given away what it never had, so the world is stopped rather than left to carry the mistake.
    private sealed class NothingOwedInvariant(TableStore stock, TableStore coins, NamespacedId[] goods)
        : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            var counts = stock.Read<long>(StockCount);
            for (var row = 0; row < counts.Length; row++)
            {
                if (counts[row] < 0)
                {
                    context.Fail(
                        FormattableString.Invariant(
                            $"The game holds {counts[row]} of the good '{goods[row]}'."));
                }
            }

            var purse = coins.Read<long>(CoinCount)[0];
            if (purse < 0)
            {
                context.Fail(FormattableString.Invariant($"The game holds {purse} coins."));
            }
        }
    }
}
