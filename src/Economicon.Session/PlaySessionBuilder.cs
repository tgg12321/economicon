// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// Builds a <see cref="PlaySession"/> from the one world it runs, the transport its peer talks through, and
/// the numbers a game or a mod tunes: how many player slots it holds, how many ticks ahead a command targets,
/// which peer gathers the turns, and the command types its peers may carry.
/// </summary>
public sealed class PlaySessionBuilder
{
    /// <summary>
    /// 4,096 commands: as many as a world's command queue holds at once by default
    /// (Economicon.Sim's WorldBuilder), so the ordering peer can hold a queue's worth for ticks to come.
    /// </summary>
    public const int DefaultGatheredCommandCapacity = 4096;

    /// <summary>
    /// 65,536 bytes of payload: the bytes a world's command queue holds at once by default, for the same
    /// reason as <see cref="DefaultGatheredCommandCapacity"/>.
    /// </summary>
    public const int DefaultGatheredPayloadByteCapacity = 65_536;

    /// <summary>
    /// 1,024 bytes: the most payload a world's command carries by default, and the bound the session reads a
    /// peer's payload under.
    /// </summary>
    public const int DefaultCommandPayloadByteLimit = 1024;

    /// <summary>
    /// The bytes one message of the transport must carry for a session of the capacities above: 163,853, the
    /// turn a whole pile makes when every command in it targets one tick - the turn's own header, a record
    /// header a command and <see cref="DefaultGatheredPayloadByteCapacity"/> payload bytes. A turn carries a
    /// whole pile or the session could gather one it could not send, so a host that tunes the capacities
    /// passes its transport the number its own pile makes; <see cref="Build"/> refuses a session whose
    /// transport carries less than that.
    /// </summary>
    public const int DefaultMessageByteLimit = PeerMessage.TurnHeaderBytes
        + (DefaultGatheredCommandCapacity * PeerMessage.SmallestRecordBytes)
        + DefaultGatheredPayloadByteCapacity;

    private readonly World _world;
    private readonly ITransport _transport;

    /// <summary>
    /// Declares the world <paramref name="world"/> a session runs and the view
    /// <paramref name="transport"/> of the network its peer talks through. Nothing is checked until
    /// <see cref="Build"/>.
    /// </summary>
    public PlaySessionBuilder(World world, ITransport transport)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(transport);
        _world = world;
        _transport = transport;
    }

    /// <summary>How many player slots the session holds: a command's slot is one of these.</summary>
    public required int SlotCount { get; init; }

    /// <summary>
    /// How many ticks ahead a submitted command targets: k of design section 8. A command submitted after
    /// tick T targets tick T + k, so k = 1 applies it on the next tick.
    /// </summary>
    public required int TurnDelay { get; init; }

    /// <summary>
    /// The command types the session's peers may carry, in any order. A command message naming any other
    /// type is refused as a bad message, so a peer cannot name a type this run does not have. None is a
    /// world whose modules register no command type - the engine's benchmark worlds are such worlds - whose
    /// session carries no command at all.
    /// </summary>
    public required IReadOnlyList<NamespacedId> CommandTypes { get; init; }

    /// <summary>
    /// The peer that gathers every tick's turn and sends it to every peer. Peer 0 by default, which is the
    /// one peer of a one-player session.
    /// </summary>
    public int OrderingPeer { get; init; }

    /// <summary>How many commands for ticks to come the ordering peer may hold.</summary>
    public int GatheredCommandCapacity { get; init; } = DefaultGatheredCommandCapacity;

    /// <summary>How many payload bytes of commands for ticks to come the ordering peer may hold.</summary>
    public int GatheredPayloadByteCapacity { get; init; } = DefaultGatheredPayloadByteCapacity;

    /// <summary>The most payload bytes one command may carry, the bound a peer's payload is read under.</summary>
    public int CommandPayloadByteLimit { get; init; } = DefaultCommandPayloadByteLimit;

    /// <summary>
    /// Where the session records every command of every turn, in the order the ticks apply them (design
    /// section 4.7), or null for a session that records none: a test of the session itself, or a world
    /// stepped for a benchmark. The writer stays the host's to flush and dispose.
    /// </summary>
    public CommandLogWriter? CommandLog { get; init; }

    /// <summary>The session these things describe. Every byte it needs is taken here.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// There is no player slot, no tick of turn delay, no room for a command, the ordering peer is not a
    /// peer of the transport's network, or the command log carries less payload than the session does.
    /// </exception>
    /// <exception cref="ArgumentException">Two of the command types have one key.</exception>
    public PlaySession Build() => new(_world, _transport, this);
}
