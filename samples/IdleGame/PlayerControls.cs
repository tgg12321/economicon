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
    /// <summary>
    /// How much room the payload of one command is written in. The largest the game sends is a sale, a
    /// good's row and a count, which the byte format writes in twelve bytes; the buffer is a little wider so
    /// that the writer is made once and never grown.
    /// </summary>
    private const int MostPayloadBytes = 16;

    private readonly PlayerCommandSink _send;
    private readonly ByteWriter _payload = new(MostPayloadBytes);
    private readonly int _playerSlot;
    private long _sequence;

    /// <summary>Hands <paramref name="playerSlot"/>'s commands to <paramref name="world"/>.</summary>
    /// <param name="world">The world the commands are sent to.</param>
    /// <param name="playerSlot">Which player sends them, nought in a game of one.</param>
    public PlayerControls(World world, int playerSlot = 0)
    {
        ArgumentNullException.ThrowIfNull(world);
        _playerSlot = playerSlot;

        // A game of one machine numbers and times its own commands: the next tick applies them, in the order
        // the player sent them.
        _send = (type, slot, payload) =>
            world.Submit(new Command(type, slot, world.Tick, _sequence++, payload));
    }

    /// <summary>
    /// Hands <paramref name="playerSlot"/>'s commands to <paramref name="send"/>: the session of the peer
    /// that holds the slot in a shared game, which numbers and times them itself.
    /// </summary>
    /// <param name="send">Where the commands go.</param>
    /// <param name="playerSlot">Which player sends them.</param>
    public PlayerControls(PlayerCommandSink send, int playerSlot = 0)
    {
        ArgumentNullException.ThrowIfNull(send);
        _send = send;
        _playerSlot = playerSlot;
    }

    /// <summary>Sells <paramref name="count"/> units of the good in row <paramref name="good"/>.</summary>
    public void Sell(int good, long count) => Send(IdleModule.Sell, new Sale(good, count), Sale.Write);

    /// <summary>Has every unit of the good in row <paramref name="good"/> sold as it is made, or stops that.</summary>
    public void AutoSell(int good, bool on) =>
        Send(IdleModule.SwitchAutoSell, new StandingOrder(good, on), StandingOrder.Write);

    /// <summary>Buys one more workshop of the kind in row <paramref name="kind"/>.</summary>
    public void BuyWorkshop(int kind) => Buy(IdleModule.BuyWorkshop, kind);

    /// <summary>Buys the upgrade in row <paramref name="upgrade"/>.</summary>
    public void BuyUpgrade(int upgrade) => Buy(IdleModule.BuyUpgrade, upgrade);

    /// <summary>Clears the run away and starts again on the restart in row <paramref name="restart"/>.</summary>
    public void Restart(int restart) => Buy(IdleModule.Restart, restart);

    private void Buy(NamespacedId command, int row) => Send(command, new Purchase(row), Purchase.Write);

    private void Send<TInput>(NamespacedId type, in TInput input, CommandPayloadWriter<TInput> write)
        where TInput : unmanaged
    {
        _payload.Clear();
        write(_payload, in input);
        _send(type, _playerSlot, _payload.Written);
    }
}
