// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// A bot that plays the game by asking for anything at all: each tick it draws one of the commands a player
/// may send and a row to send it about, a row past either end of the content included, so the game is held
/// to refusing what it should refuse as well as doing what it should do. Its draws come from the world's own
/// seed and tick, so two runs of one seed send the same commands.
/// </summary>
public sealed class RandomBot
{
    /// <summary>The stream the bot's draws come out of, kept apart from every system's own.</summary>
    private static readonly NamespacedId Drawing = new("idle:random-bot");

    /// <summary>The most units of a good one drawn sale asks for, far more than a young run holds.</summary>
    private const long MostUnitsSold = 1_000;

    private readonly World _world;
    private readonly PlayerControls _controls;
    private readonly int _goods;
    private readonly int _kinds;
    private readonly int _upgrades;
    private readonly int _restarts;

    /// <summary>Hands the bot a world to play and the content it was loaded with.</summary>
    /// <param name="world">The world the bot sends its commands to.</param>
    /// <param name="defs">The content that world holds, whose rows the bot draws from.</param>
    public RandomBot(World world, DefDatabase defs)
        : this(world, defs, new PlayerControls(world))
    {
    }

    /// <summary>
    /// Hands the bot a world to read, the content it was loaded with, and the controls it plays through:
    /// a peer's own in a shared game, where a command goes to the session rather than into the world.
    /// </summary>
    /// <param name="world">The world the bot draws from, by its seed and its tick.</param>
    /// <param name="defs">The content that world holds, whose rows the bot draws from.</param>
    /// <param name="controls">The player the bot plays as.</param>
    public RandomBot(World world, DefDatabase defs, PlayerControls controls)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(defs);
        ArgumentNullException.ThrowIfNull(controls);

        _world = world;
        _controls = controls;
        _goods = defs.AllOf<GoodDef>().Length;
        _kinds = defs.AllOf<WorkshopKindDef>().Length;
        _upgrades = defs.AllOf<UpgradeDef>().Length;
        _restarts = defs.AllOf<RestartDef>().Length;
    }

    /// <summary>Sends this tick's one drawn command, before the tick runs.</summary>
    public void Play()
    {
        var draws = RandomSource.ForEntity(_world.Seed, Drawing, entity: 0, _world.Tick);
        switch (draws.NextLong(0, 5))
        {
            case 0:
                _controls.Sell(Row(ref draws, _goods), draws.NextLong(1, MostUnitsSold + 1));
                break;
            case 1:
                _controls.AutoSell(Row(ref draws, _goods), draws.NextLong(0, 2) == 1);
                break;
            case 2:
                _controls.BuyWorkshop(Row(ref draws, _kinds));
                break;
            case 3:
                _controls.BuyUpgrade(Row(ref draws, _upgrades));
                break;
            default:
                _controls.Restart(Row(ref draws, _restarts));
                break;
        }
    }

    // One row below the first and one above the last as well, so a tick in twenty or so asks the game for a
    // row no content holds.
    private static int Row(ref RandomSource draws, int count) => (int)draws.NextLong(-1, count + 1);
}
