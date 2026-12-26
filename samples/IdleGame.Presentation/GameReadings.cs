// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// The game as a screen shows it and as a player plays it: the coins in the purse, the stock and price of
/// every good, the workshops of every kind with what the next one costs, each upgrade with its cost and
/// whether it is bought, and the six commands a bound button gives. It is filled from the game's
/// publications on the first frame begun after each, so a screen shows what a tick left behind without ever
/// reading the stores a tick writes (design section 4.2).
/// </summary>
/// <remarks>
/// The values are bound with the engine's own attributes, so the build writes the by-name lookup and reports
/// a value as changed only when it really moved; a screen reads them through
/// <see cref="BoundValues{TView}"/> exactly as a mod's screen reads a mod's own.
/// </remarks>
[ViewModel]
public sealed partial class GameReadings
{
    /// <summary>The one row the game keeps its coins in.</summary>
    private const int ThePurse = 0;

    /// <summary>What an upgrade's bought column holds once the player has bought it.</summary>
    private const long Bought = 1;

    private readonly PurseReader _purse;
    private readonly GoodsReader _goods;
    private readonly KindsReader _kinds;
    private readonly UpgradesReader _upgrades;

    // The tick each publication was last read at, so a frame fills the bound values from a publication once:
    // every frame after it draws the same numbers, and a value that did not move is never reported as moved.
    private long _purseTick = NothingPublished;
    private long _goodsTick = NothingPublished;
    private long _kindsTick = NothingPublished;
    private long _upgradesTick = NothingPublished;

    private ActionCommands? _commands;
    private Action? _savesTheGame;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of each of the game's publications, with a row for every
    /// name in <paramref name="goods"/> and <paramref name="kinds"/> and for every one of
    /// <paramref name="upgrades"/>. What a good, a kind of workshop or an upgrade is called, and what an
    /// upgrade costs, are its def's own and no tick changes them, so they are handed over here rather than
    /// published every tick, and every row a screen shows is named by them.
    /// </summary>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="goods"/>, <paramref name="kinds"/> or <paramref name="upgrades"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than a hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>), or
    /// fewer than one good or kind.
    /// </exception>
    public GameReadings(
        int bufferCount,
        IReadOnlyList<string> goods,
        IReadOnlyList<string> kinds,
        IReadOnlyList<ShownUpgrade> upgrades)
    {
        ArgumentNullException.ThrowIfNull(goods);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(upgrades);
        ArgumentOutOfRangeException.ThrowIfLessThan(goods.Count, 1, nameof(goods));
        ArgumentOutOfRangeException.ThrowIfLessThan(kinds.Count, 1, nameof(kinds));
        _purse = new PurseReader(bufferCount);
        _goods = new GoodsReader(bufferCount, goods);
        _kinds = new KindsReader(bufferCount, kinds);
        _upgrades = new UpgradesReader(bufferCount, upgrades);
    }

    /// <summary>The tick a publication carries before the world has published one of it at all.</summary>
    public static long NothingPublished => -1;

    /// <summary>How many units a sale asks for until a screen says otherwise, which is the smallest one.</summary>
    public static long OneUnit => 1;

    /// <summary>The coins the player has to spend.</summary>
    [Bound]
    public partial long Purse { get; set; }

    /// <summary>Every good of the loaded content: how much is in stock and what a unit sells for.</summary>
    [Bound]
    public partial RowsOf<GoodRow> Goods { get; }

    /// <summary>Every kind of workshop: how many stand and what the next one costs.</summary>
    [Bound]
    public partial RowsOf<KindRow> Kinds { get; }

    /// <summary>Every upgrade: what it costs and whether the player has bought it.</summary>
    [Bound]
    public partial RowsOf<UpgradeRow> Upgrades { get; }

    /// <summary>
    /// The price of the good the market screen is showing, which is what its price chart follows. A chart
    /// series takes one number, so the history a screen plots is the history of the good it shows.
    /// </summary>
    [Bound]
    public partial Fixed64 ShownPrice { get; set; }

    /// <summary>
    /// Which good a sale, an auto-sell switch and the price chart are of: the row of the good the market
    /// screen shows, in the order the load numbers the goods.
    /// </summary>
    public int ChosenGood { get; set; }

    /// <summary>How many units the next sale asks for.</summary>
    public long UnitsToSell { get; set; } = OneUnit;

    /// <summary>Which kind of workshop the next purchase is of, by its row among the kinds.</summary>
    public int ChosenKind { get; set; }

    /// <summary>Which upgrade the next purchase is of, by its row among the upgrades.</summary>
    public int ChosenUpgrade { get; set; }

    /// <summary>Which restart the next one taken is, by its row among the restarts.</summary>
    public int ChosenRestart { get; set; }

    /// <summary>
    /// Whether the chosen good is on a standing order: what the last <see cref="SwitchAutoSell"/> asked the
    /// game for, which the next one turns the other way.
    /// </summary>
    public bool AutoSellOn { get; private set; }

    /// <summary>The tick the purse, the goods, the kinds and the upgrades now shown were published at.</summary>
    public long ShownTick { get; private set; } = NothingPublished;

    /// <summary>How many of the upgrades the player has bought, of the publication now shown.</summary>
    public int BoughtUpgrades { get; private set; }

    /// <summary>
    /// Maps the game's five simulation commands to the actions a bound button or a bound key gives, which a
    /// program does once, after it has started the simulation. A click and a key bound to the same action
    /// give the same command with the same payload, because both go through this map.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="commands"/> is null.</exception>
    /// <exception cref="ArgumentException">One of the actions already gives a command.</exception>
    public void MapCommands(ActionCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.Add(
            IdleModule.Sell,
            IdleModule.Sell,
            payload => Sale.Write(payload, new Sale(this.ChosenGood, this.UnitsToSell)));
        commands.Add(
            IdleModule.SwitchAutoSell,
            IdleModule.SwitchAutoSell,
            payload => StandingOrder.Write(payload, new StandingOrder(this.ChosenGood, this.AutoSellOn)));
        commands.Add(
            IdleModule.BuyWorkshop,
            IdleModule.BuyWorkshop,
            payload => Purchase.Write(payload, new Purchase(this.ChosenKind)));
        commands.Add(
            IdleModule.BuyUpgrade,
            IdleModule.BuyUpgrade,
            payload => Purchase.Write(payload, new Purchase(this.ChosenUpgrade)));
        commands.Add(
            IdleModule.Restart,
            IdleModule.Restart,
            payload => Purchase.Write(payload, new Purchase(this.ChosenRestart)));
        _commands = commands;
    }

    /// <summary>
    /// Says what a press on a save button asks the program for, which a program does once, after it has
    /// opened its slots. Saving is the program's own and never the world's - no tick of the simulation
    /// knows of it - so it is wired here rather than mapped to a command
    /// (work/m7-idle-game/questions.md, A9).
    /// </summary>
    /// <param name="askForASave">
    /// Asks for a save of the slot the program plays into, taken at the next tick boundary and written on a
    /// thread of its own, so a press waits for nothing.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="askForASave"/> is null.</exception>
    public void SavesWith(Action askForASave)
    {
        ArgumentNullException.ThrowIfNull(askForASave);
        _savesTheGame = askForASave;
    }

    /// <summary>
    /// Opens the game's four screen publications as views of <paramref name="host"/> and subscribes to each
    /// in <paramref name="world"/>. The world is handed over only so the subscriptions can be made and
    /// dropped; no frame reads it.
    /// </summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered one of the publications.</exception>
    public void Open(GameHost host, World world)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(world);
        host.OpenView(
            IdleModule.Purse,
            _purse.Handover,
            () => _purse.Subscribe(world),
            () => world.Unsubscribe(IdleModule.Purse),
            this.TakeThePurse);
        host.OpenView(
            IdleModule.GoodsOnOffer,
            _goods.Handover,
            () => _goods.Subscribe(world),
            () => world.Unsubscribe(IdleModule.GoodsOnOffer),
            this.TakeTheGoods);
        host.OpenView(
            IdleModule.KindsOwned,
            _kinds.Handover,
            () => _kinds.Subscribe(world),
            () => world.Unsubscribe(IdleModule.KindsOwned),
            this.TakeTheKinds);
        host.OpenView(
            IdleModule.UpgradesBought,
            _upgrades.Handover,
            () => _upgrades.Subscribe(world),
            () => world.Unsubscribe(IdleModule.UpgradesBought),
            this.TakeTheUpgrades);
    }

    /// <summary>Sells the units a screen asked for of the good it shows.</summary>
    [Bound]
    public void Sell() => this.Submit(IdleModule.Sell);

    /// <summary>
    /// Switches selling the good a screen shows on its own on, and off again where it is on. The switch
    /// itself is the command, so one button on a screen turns a standing order both ways and a player needs
    /// nothing outside the window to start one (work/m7-idle-game/questions.md, A7).
    /// </summary>
    [Bound]
    public void SwitchAutoSell()
    {
        this.AutoSellOn = !this.AutoSellOn;
        this.Submit(IdleModule.SwitchAutoSell);
    }

    /// <summary>Buys another workshop of the kind a screen chose.</summary>
    [Bound]
    public void BuyWorkshop() => this.Submit(IdleModule.BuyWorkshop);

    /// <summary>Buys the upgrade a screen chose.</summary>
    [Bound]
    public void BuyUpgrade() => this.Submit(IdleModule.BuyUpgrade);

    /// <summary>Starts the run over on the restart a screen chose.</summary>
    [Bound]
    public void Restart() => this.Submit(IdleModule.Restart);

    /// <summary>
    /// Asks the program to save the game into the slot it plays into, so a player saves by hand from the
    /// window alone (work/m7-idle-game/goal.md, <i>Saves</i>).
    /// </summary>
    /// <exception cref="InvalidOperationException">No program said where a save goes.</exception>
    [Bound]
    public void SaveGame() =>
        (_savesTheGame
            ?? throw new InvalidOperationException(
                "A save of this game reaches no slot until a program says where one goes; call SavesWith first."))
        .Invoke();

    /// <summary>
    /// Shows the purse of the publication at <paramref name="tick"/>, and answers how many bound values that
    /// moved. A tick already shown moves nothing: the values a screen reads stay as the publication left
    /// them, so a frame after the first one of a tick reports no change at all.
    /// </summary>
    /// <param name="tick">The publication's tick, <see cref="NothingPublished"/> before the first.</param>
    /// <param name="coins">The one row the game keeps its coins in.</param>
    public int ShowThePurse(long tick, ReadOnlySpan<long> coins)
    {
        if (tick == _purseTick)
        {
            return 0;
        }

        _purseTick = tick;
        this.ShownTick = tick;
        var moved = this.Purse != coins[ThePurse];
        this.Purse = coins[ThePurse];
        return moved ? 1 : 0;
    }

    /// <summary>
    /// Shows the goods of the publication at <paramref name="tick"/>, and answers how many of their rows
    /// moved. The price of the good <see cref="ChosenGood"/> names becomes <see cref="ShownPrice"/>, which is
    /// what a market screen's price chart follows.
    /// </summary>
    public int ShowTheGoods(long tick, ReadOnlySpan<GoodRow> goods)
    {
        if (tick == _goodsTick)
        {
            return 0;
        }

        _goodsTick = tick;
        this.Goods.Take(goods);
        // An unsigned comparison: a screen that chose a good this publication has no row of, which a pack
        // without that good leaves it with, shows the price it last had rather than reaching past the rows.
        if ((uint)this.ChosenGood < (uint)goods.Length)
        {
            this.ShownPrice = goods[this.ChosenGood].Price;
        }

        return this.Goods.ChangesApplied;
    }

    /// <summary>
    /// Shows the kinds of workshop of the publication at <paramref name="tick"/>, and answers how many of
    /// their rows moved.
    /// </summary>
    public int ShowTheKinds(long tick, ReadOnlySpan<KindRow> kinds)
    {
        if (tick == _kindsTick)
        {
            return 0;
        }

        _kindsTick = tick;
        this.Kinds.Take(kinds);
        return this.Kinds.ChangesApplied;
    }

    /// <summary>
    /// Shows the upgrades of the publication at <paramref name="tick"/>, and answers how many of their rows
    /// moved.
    /// </summary>
    public int ShowTheUpgrades(long tick, ReadOnlySpan<UpgradeRow> upgrades)
    {
        if (tick == _upgradesTick)
        {
            return 0;
        }

        _upgradesTick = tick;
        this.Upgrades.Take(upgrades);
        var bought = 0;
        foreach (var upgrade in upgrades)
        {
            bought += WasBought(upgrade) ? 1 : 0;
        }

        this.BoughtUpgrades = bought;
        return this.Upgrades.ChangesApplied;
    }

    /// <summary>Whether the player has bought the upgrade in <paramref name="row"/> of the upgrades.</summary>
    public static bool WasBought(UpgradeRow row) => row.Bought == Bought;

    // Queues one command, which the host counts as refused in its own frame report when the ring it goes into
    // is full: an order a frame could not queue is a number an agent reads, never a frame that threw. Named
    // apart from the Give the build writes for the bound commands, which is the one a click goes through.
    private void Submit(NamespacedId action)
    {
        if (_commands is null)
        {
            throw new InvalidOperationException(
                "The game's commands reach no simulation until they are mapped; call MapCommands first.");
        }

        _commands.Submit(action);
    }

    // Each frame's own view of a publication: the newest rows shown and what showing them cost, which an
    // agent reads out of the host's frame report as JSON.
    private void TakeThePurse(ViewFrame frame, ViewLease<long> lease) =>
        frame.ReportBinding(this.ShowThePurse(lease.Tick, lease.Rows), rowsCompared: 0, rowsRebuilt: 0);

    private void TakeTheGoods(ViewFrame frame, ViewLease<GoodRow> lease) =>
        frame.ReportBinding(this.ShowTheGoods(lease.Tick, lease.Rows), this.Goods.RowsCompared, rowsRebuilt: 0);

    private void TakeTheKinds(ViewFrame frame, ViewLease<KindRow> lease) =>
        frame.ReportBinding(this.ShowTheKinds(lease.Tick, lease.Rows), this.Kinds.RowsCompared, rowsRebuilt: 0);

    private void TakeTheUpgrades(ViewFrame frame, ViewLease<UpgradeRow> lease) =>
        frame.ReportBinding(
            this.ShowTheUpgrades(lease.Tick, lease.Rows), this.Upgrades.RowsCompared, rowsRebuilt: 0);
}
