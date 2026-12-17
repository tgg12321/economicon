// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The session every world of the binary is played inside: one player slot over a loopback network of one
/// peer, at a turn delay of one tick, which is what single-player is (principle 6, design section 8). A
/// verb that plays a world builds it here, so <c>econ run</c>, <c>econ sweep</c>, <c>econ diag</c> and the
/// trail all take the path peers take and nothing in it goes untested; <c>econ bench</c>'s scenarios step
/// their worlds with <see cref="World.Advance"/>, which is what the session scenario is measured against.
/// </summary>
/// <remarks>
/// The peer that gathers the turns is this one, so a turn is never late and a tick never waits. Every
/// number a game or a mod would tune - the peer count, the slot count, the delay and the transport's limits
/// - is passed in rather than read from a constant inside the session itself.
/// </remarks>
internal static class OnePlayerSession
{
    /// <summary>The peers of a single-player run: one, which gathers its own turns.</summary>
    public const int PeerCount = 1;

    /// <summary>
    /// The player slots a world of a run has unless its scenario asks for more: one. A scenario that
    /// scripts orders from several players says how many it has, which is what lets one run stand in for a
    /// game of four (docs/formats/scenario-file.md).
    /// </summary>
    public const int SlotCount = 1;

    /// <summary>
    /// How many ticks ahead a command of a single-player run targets - k of design section 8 - which over
    /// loopback is the next tick (goal.md, <c>Decisions already made</c>).
    /// </summary>
    public const int TurnDelay = 1;

    /// <summary>
    /// How many orders one tick of a run carries: the commands the session's ordering peer holds for ticks
    /// to come, which at a turn delay of one tick is one tick's worth, and the same number as the commands
    /// the world's command queue holds at once. Neither can be asked to take one more once the tick has it
    /// in hand, so a scenario that scripts more than this after one tick is refused when its file is read
    /// (<see cref="ScenarioFile"/>).
    /// </summary>
    public const int OrdersOfOneTick = PlaySessionBuilder.DefaultGatheredCommandCapacity;

    /// <summary>
    /// How many payload bytes the orders of one tick carry, bounded for the same reason and by the same two
    /// things as <see cref="OrdersOfOneTick"/>.
    /// </summary>
    public const int PayloadBytesOfOneTick = PlaySessionBuilder.DefaultGatheredPayloadByteCapacity;

    /// <summary>
    /// A session over <paramref name="world"/> holding <paramref name="slotCount"/> player slots, carrying
    /// commands of up to <paramref name="commandPayloadByteLimit"/> payload bytes and the command types the
    /// world's modules registered, and recording every command of every turn in
    /// <paramref name="commandLog"/>, or none where that is null. The payload limit is the world's own: a
    /// world whose loaded content limits a command to fewer bytes than a session carries by default would
    /// otherwise be refused a session at all (work/m3-world-content/progress.md, T4).
    /// </summary>
    public static PlaySession Over(
        World world,
        CommandLogWriter? commandLog,
        int slotCount = SlotCount,
        int commandPayloadByteLimit = PlaySessionBuilder.DefaultCommandPayloadByteLimit)
    {
        ArgumentNullException.ThrowIfNull(world);

        var network = new LoopbackNetwork(
            PeerCount,
            PlaySessionBuilder.DefaultMessageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity);
        return new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = slotCount,
            TurnDelay = TurnDelay,
            CommandTypes = CommandTypesOf(world),
            CommandLog = commandLog,
            CommandPayloadByteLimit = commandPayloadByteLimit,
        }.Build();
    }

    /// <summary>
    /// The command types a world's modules registered, as a session is handed them and as a command log's
    /// header names them (<see cref="World.GetCommandType"/>).
    /// </summary>
    public static NamespacedId[] CommandTypesOf(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var types = new NamespacedId[world.CommandTypeCount];
        for (var order = 0; order < types.Length; order++)
        {
            types[order] = world.GetCommandType(order);
        }

        return types;
    }

    /// <summary>
    /// Plays one tick: the session gathers that tick's turn, puts it on the transport, polls it back and
    /// runs the tick with the commands it carried.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The turn had not arrived, which a peer that gathers its own turns cannot meet: the engine is wrong,
    /// not a late peer.
    /// </exception>
    public static void PlayOneTick(PlaySession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!session.TryAdvance())
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The session waited on the turn for tick {session.Tick}, which its own peer gathers."));
        }
    }
}
