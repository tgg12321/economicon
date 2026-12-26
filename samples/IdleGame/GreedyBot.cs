// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// A bot that plays the game as well as a simple rule can: it has every good its own workshops do not need
/// sold as it is made, spends what that earns on the cheapest thing it can afford, and starts the run over
/// the moment it has earned what a restart asks for. It reaches the game only through
/// <see cref="PlayerControls"/>, so a run of it is a run of a player's commands.
/// </summary>
public sealed class GreedyBot
{
    private readonly PlayerControls _controls;
    private readonly TableStore _coins;
    private readonly TableStore _sales;
    private readonly TableStore _kinds;
    private readonly TableStore _upgrades;

    // The content's own numbers, read once: a tick of play asks the database nothing.
    private readonly long[] _mostOwned;
    private readonly long[] _upgradeCost;
    private readonly long[] _threshold;
    private readonly int[] _toSell;

    private bool _ordered;

    /// <summary>Hands the bot a world to play and the content it was loaded with.</summary>
    /// <param name="world">The world the bot sends its commands to.</param>
    /// <param name="defs">The content that world holds, whose costs, caps and recipes the bot plays by.</param>
    public GreedyBot(World world, DefDatabase defs)
        : this(world, defs, new PlayerControls(world))
    {
    }

    /// <summary>
    /// Hands the bot a world to read, the content it was loaded with, and the controls it plays through:
    /// a peer's own in a shared game, where a command goes to the session rather than into the world.
    /// </summary>
    /// <param name="world">The world the bot reads its state from.</param>
    /// <param name="defs">The content that world holds, whose costs, caps and recipes the bot plays by.</param>
    /// <param name="controls">The player the bot plays as.</param>
    public GreedyBot(World world, DefDatabase defs, PlayerControls controls)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(defs);
        ArgumentNullException.ThrowIfNull(controls);

        _controls = controls;
        _coins = (TableStore)world.GetStore(IdleModule.Coins);
        _sales = (TableStore)world.GetStore(IdleModule.Sales);
        _kinds = (TableStore)world.GetStore(IdleModule.Kinds);
        _upgrades = (TableStore)world.GetStore(IdleModule.Owned);

        var kinds = defs.AllOf<WorkshopKindDef>();
        _mostOwned = new long[kinds.Length];
        for (var kind = 0; kind < kinds.Length; kind++)
        {
            _mostOwned[kind] = kinds[kind].Def.MostOwned;
        }

        var upgrades = defs.AllOf<UpgradeDef>();
        _upgradeCost = new long[upgrades.Length];
        for (var upgrade = 0; upgrade < upgrades.Length; upgrade++)
        {
            _upgradeCost[upgrade] = upgrades[upgrade].Def.Cost;
        }

        var restarts = defs.AllOf<RestartDef>();
        _threshold = new long[restarts.Length];
        for (var restart = 0; restart < restarts.Length; restart++)
        {
            _threshold[restart] = restarts[restart].Def.Threshold;
        }

        _toSell = GoodsNoRecipeUses(defs);
    }

    /// <summary>Sends this tick's commands, before the tick runs.</summary>
    public void Play()
    {
        SellWhatNothingNeeds();
        if (StartsTheRunOver())
        {
            return;
        }

        BuysTheCheapestItCanAfford();
    }

    // The goods of the content that no recipe takes as an input, as the rows the game numbers them: what a
    // run has nothing to do with but sell. Read from the content, so a pack that adds a recipe taking a good
    // the base game sells leaves the bot holding it back instead.
    private static int[] GoodsNoRecipeUses(DefDatabase defs)
    {
        var goods = defs.AllOf<GoodDef>();
        var rowOfSlot = new Dictionary<int, int>(goods.Length);
        for (var row = 0; row < goods.Length; row++)
        {
            if (defs.TryGetSlot(goods[row].Id, out var slot))
            {
                rowOfSlot[slot] = row;
            }
        }

        var used = new bool[goods.Length];
        foreach (var (_, recipe) in defs.AllOf<RecipeDef>())
        {
            foreach (var input in recipe.Inputs ?? [])
            {
                if (rowOfSlot.TryGetValue(input.Good.DenseId, out var row))
                {
                    used[row] = true;
                }
            }
        }

        var toSell = new List<int>(goods.Length);
        for (var row = 0; row < goods.Length; row++)
        {
            if (!used[row])
            {
                toSell.Add(row);
            }
        }

        return [.. toSell];
    }

    // A standing order holds for the rest of the world's life, a restart and all: one tick of orders is all
    // the selling the bot ever has to ask for.
    private void SellWhatNothingNeeds()
    {
        if (_ordered)
        {
            return;
        }

        foreach (var good in _toSell)
        {
            _controls.AutoSell(good, on: true);
        }

        _ordered = true;
    }

    private bool StartsTheRunOver()
    {
        var earned = 0L;
        var sales = _sales.Read<long>(IdleModule.EarnedCoins);
        for (var good = 0; good < sales.Length; good++)
        {
            earned = DMath.Add(earned, sales[good]);
        }

        for (var restart = 0; restart < _threshold.Length; restart++)
        {
            if (earned >= _threshold[restart])
            {
                _controls.Restart(restart);
                return true;
            }
        }

        return false;
    }

    private void BuysTheCheapestItCanAfford()
    {
        var coins = _coins.Read<long>(IdleModule.CoinCount)[0];
        var kind = CheapestKind(coins, out var kindCost);
        var upgrade = CheapestUpgrade(coins, out var upgradeCost);
        if (kind >= 0 && (upgrade < 0 || kindCost <= upgradeCost))
        {
            _controls.BuyWorkshop(kind);
        }
        else if (upgrade >= 0)
        {
            _controls.BuyUpgrade(upgrade);
        }
    }

    private int CheapestKind(long coins, out long cheapest)
    {
        var owned = _kinds.Read<long>(IdleModule.WorkshopsOwned);
        var cost = _kinds.Read<long>(IdleModule.NextCost);
        var found = -1;
        cheapest = 0;
        for (var kind = 0; kind < owned.Length; kind++)
        {
            if (owned[kind] < _mostOwned[kind] && cost[kind] <= coins && (found < 0 || cost[kind] < cheapest))
            {
                found = kind;
                cheapest = cost[kind];
            }
        }

        return found;
    }

    private int CheapestUpgrade(long coins, out long cheapest)
    {
        var owned = _upgrades.Read<long>(IdleModule.UpgradeOwned);
        var found = -1;
        cheapest = 0;
        for (var upgrade = 0; upgrade < _upgradeCost.Length; upgrade++)
        {
            if (owned[upgrade] == 0
                && _upgradeCost[upgrade] <= coins
                && (found < 0 || _upgradeCost[upgrade] < cheapest))
            {
                found = upgrade;
                cheapest = _upgradeCost[upgrade];
            }
        }

        return found;
    }
}
