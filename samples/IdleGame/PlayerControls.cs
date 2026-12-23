// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Everything a player may do to the game, as the commands that do it. A bot, a screen and a script all
/// reach the game through this and nothing else: a command is queued for the next tick to apply, in the
/// order it was sent, which is what makes a run of it replayable.
/// </summary>
public sealed class PlayerControls
{
    private readonly World _world;
    private readonly int _playerSlot;
    private long _sequence;

    /// <summary>Hands <paramref name="playerSlot"/>'s commands to <paramref name="world"/>.</summary>
    /// <param name="world">The world the commands are sent to.</param>
    /// <param name="playerSlot">Which player sends them, nought in a game of one.</param>
    public PlayerControls(World world, int playerSlot = 0)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _playerSlot = playerSlot;
    }

    /// <summary>Sells <paramref name="count"/> units of the good in row <paramref name="good"/>.</summary>
    public void Sell(int good, long count) =>
        _world.Submit(
            IdleModule.Sell,
            _playerSlot,
            _world.Tick,
            _sequence++,
            new Sale(good, count),
            Sale.Write);

    /// <summary>Has every unit of the good in row <paramref name="good"/> sold as it is made, or stops that.</summary>
    public void AutoSell(int good, bool on) =>
        _world.Submit(
            IdleModule.SwitchAutoSell,
            _playerSlot,
            _world.Tick,
            _sequence++,
            new StandingOrder(good, on),
            StandingOrder.Write);

    /// <summary>Buys one more workshop of the kind in row <paramref name="kind"/>.</summary>
    public void BuyWorkshop(int kind) => Buy(IdleModule.BuyWorkshop, kind);

    /// <summary>Buys the upgrade in row <paramref name="upgrade"/>.</summary>
    public void BuyUpgrade(int upgrade) => Buy(IdleModule.BuyUpgrade, upgrade);

    /// <summary>Clears the run away and starts again on the restart in row <paramref name="restart"/>.</summary>
    public void Restart(int restart) => Buy(IdleModule.Restart, restart);

    private void Buy(NamespacedId command, int row) =>
        _world.Submit(command, _playerSlot, _world.Tick, _sequence++, new Purchase(row), Purchase.Write);
}
