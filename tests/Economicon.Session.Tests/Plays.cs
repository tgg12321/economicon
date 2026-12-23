// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Persistence.Tests;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What the session tests share: building a session over a loopback network, posting to it, running ticks,
/// reading a world's hash trail back, and writing the messages a peer sends by hand.
/// </summary>
internal static class Plays
{
    /// <summary>The kind byte of a command message (work/m2-play-sessions/progress.md, T1).</summary>
    internal const byte CommandKind = 1;

    /// <summary>The kind byte of a turn message.</summary>
    internal const byte TurnKind = 2;

    // The documented sizes, written out here rather than read from the session, so a change to the layout
    // fails these tests rather than hiding behind it: the fewest bytes one record of a turn takes, and room
    // for a turn of a handful of records.
    private const int SmallestRecordBytes = sizeof(ulong) + sizeof(int) + sizeof(long) + sizeof(uint);
    private const int TurnWritingBytes = 256;

    /// <summary>
    /// <paramref name="count"/> modules whose IDs are each as long as an ID may be, which is the claim of
    /// the most bytes a peer can send.
    /// </summary>
    internal static IModule[] LongestNamedModules(int count)
    {
        var modules = new IModule[count];
        var pack = "p" + new string('x', NamespacedId.MaxPackIdLength - 1);
        for (var module = 0; module < count; module++)
        {
            var number = module.ToString(CultureInfo.InvariantCulture);
            var name = new string('y', NamespacedId.MaxLength - pack.Length - 1 - number.Length) + number;
            modules[module] = new TradeRulesModule(new ModuleVersion(module, module + 1, module + 2))
            {
                Named = new NamespacedId(pack + ":" + name),
            };
        }

        return modules;
    }

    /// <summary>
    /// <paramref name="count"/> packs whose IDs are each as long as a pack ID may be and whose version
    /// parts are the largest one holds, which is the heaviest pack list a peer can claim.
    /// </summary>
    internal static FingerprintedPack[] LongestNamedPacks(int count)
    {
        var packs = new FingerprintedPack[count];
        for (var pack = 0; pack < count; pack++)
        {
            var number = pack.ToString(CultureInfo.InvariantCulture);
            var id = "p" + new string('x', NamespacedId.MaxPackIdLength - 1 - number.Length) + number;
            packs[pack] = new FingerprintedPack(
                id, new PackVersion(PackVersion.MaxPart, PackVersion.MaxPart, PackVersion.MaxPart));
        }

        return packs;
    }

    /// <summary>
    /// <paramref name="count"/> assemblies whose pack IDs and paths inside their pack are each as long as
    /// one may be, which is the heaviest code part a peer can claim.
    /// </summary>
    internal static FingerprintedCode[] LongestNamedCode(int count)
    {
        var code = new FingerprintedCode[count];
        for (var file = 0; file < count; file++)
        {
            var number = file.ToString(CultureInfo.InvariantCulture);
            var id = "c" + new string('x', NamespacedId.MaxPackIdLength - 1 - number.Length) + number;
            var path = new string('z', ContentLimits.MaxPathLength - number.Length) + number;
            code[file] = new FingerprintedCode(id, path, (ulong)file);
        }

        return code;
    }

    /// <summary>
    /// The largest claim a peer may send: as many packs, modules and assemblies as a claim carries, each
    /// named as long as a name may be.
    /// </summary>
    internal static ContentFingerprint TheHeaviestClaim(int packs, int modules, int codeFiles = 0) =>
        ContentFingerprint.Of(
            LongestNamedPacks(packs),
            Named(LongestNamedModules(modules)),
            LongestNamedCode(codeFiles),
            contentHash: 0xFEDC_BA98_7654_3210);

    /// <summary>These modules as a fingerprint names them, by ID and version.</summary>
    internal static FingerprintedModule[] Named(IReadOnlyList<IModule> modules)
    {
        var named = new FingerprintedModule[modules.Count];
        for (var at = 0; at < modules.Count; at++)
        {
            named[at] = new FingerprintedModule(modules[at].Id, modules[at].Version);
        }

        return named;
    }

    /// <summary>
    /// What one peer claims at the start. These tests load no packs, so a peer's content is the modules it
    /// runs.
    /// </summary>
    internal static ContentFingerprint FingerprintOf(params IModule[] modules) =>
        ContentFingerprint.OfNoPacks(modules);

    /// <summary>One claim per peer, in peer order.</summary>
    internal static ContentFingerprint[] FingerprintsOf(IReadOnlyList<IReadOnlyList<IModule>> claims)
    {
        var fingerprints = new ContentFingerprint[claims.Count];
        for (var peer = 0; peer < claims.Count; peer++)
        {
            fingerprints[peer] = ContentFingerprint.OfNoPacks(claims[peer]);
        }

        return fingerprints;
    }

    /// <summary>The command type of <see cref="OrdersModule"/>, read once as a host reads it.</summary>
    internal static readonly NamespacedId PostType = new(OrdersModule.Post);

    /// <summary>
    /// A loopback network of <paramref name="peerCount"/> peers carrying the messages a session of the
    /// engine's own capacities needs, unless a test names its own numbers.
    /// </summary>
    internal static LoopbackNetwork Network(
        int peerCount = 1,
        int messageByteLimit = PlaySessionBuilder.DefaultMessageByteLimit,
        int inboxByteCapacity = LoopbackNetwork.DefaultInboxByteCapacity) =>
        new(peerCount, messageByteLimit, inboxByteCapacity);

    /// <summary>
    /// A builder of a session over <paramref name="transport"/> carrying the orders module's command type,
    /// with everything a test does not name set to what a one-player session uses.
    /// </summary>
    internal static PlaySessionBuilder Builder(
        World world,
        ITransport transport,
        int slotCount = 1,
        int turnDelay = 1,
        int orderingPeer = 0,
        IReadOnlyList<NamespacedId>? commandTypes = null,
        int payloadByteLimit = PlaySessionBuilder.DefaultCommandPayloadByteLimit,
        CommandLogWriter? commandLog = null,
        int gatheredCommandCapacity = PlaySessionBuilder.DefaultGatheredCommandCapacity,
        int gatheredPayloadByteCapacity = PlaySessionBuilder.DefaultGatheredPayloadByteCapacity) =>
        new(world, transport)
        {
            SlotCount = slotCount,
            TurnDelay = turnDelay,
            OrderingPeer = orderingPeer,
            CommandTypes = commandTypes ?? [PostType],
            CommandPayloadByteLimit = payloadByteLimit,
            CommandLog = commandLog,
            GatheredCommandCapacity = gatheredCommandCapacity,
            GatheredPayloadByteCapacity = gatheredPayloadByteCapacity,
        };

    /// <summary>A session whose own peer gathers the turns, over a loopback network of its own.</summary>
    internal static PlaySession Loopback(
        World world, int slotCount = 1, int turnDelay = 1, CommandLogWriter? commandLog = null) =>
        Builder(world, Network().PeerAt(0), slotCount, turnDelay, commandLog: commandLog).Build();

    /// <summary>
    /// A writer of the command log of a run carrying the orders module's command type, and any further type
    /// a test's commands carry.
    /// </summary>
    internal static CommandLogWriter LogWriter(
        Stream into,
        int payloadByteLimit = PlaySessionBuilder.DefaultCommandPayloadByteLimit,
        IReadOnlyList<NamespacedId>? alsoCarrying = null) =>
        new(into, [PostType, .. alsoCarrying ?? []], payloadByteLimit, CommandLogWriter.DefaultBufferByteCapacity);

    /// <summary>
    /// Every command of <paramref name="log"/> targeting <paramref name="fromTick"/> or a later tick, as one
    /// line of text each: the tick, the player slot, the sequence, the command type and the payload, which is
    /// everything a record of the log holds.
    /// </summary>
    internal static string[] CommandsLoggedIn(byte[] log, long fromTick = 0)
    {
        var read = new List<string>();
        var reader = new CommandLogReader(log);
        while (reader.TryReadNext(out var command))
        {
            if (command.TargetTick < fromTick)
            {
                continue;
            }

            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Type} payload {Convert.ToHexString(command.Payload)}"));
        }

        return [.. read];
    }

    /// <summary>
    /// Runs <paramref name="ticks"/> ticks with one command from every slot the session holds submitted
    /// before each: the shape of a run whose hash trail a log must not change.
    /// </summary>
    internal static void PostAndRun(PlaySession session, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            for (var slot = 0; slot < session.SlotCount; slot++)
            {
                Post(session, slot, row: slot, amount: slot + 1);
            }

            Run(session, ticks: 1);
        }
    }

    /// <summary>Submits an order of the orders module's command type from <paramref name="slot"/>.</summary>
    internal static void Post(PlaySession session, int slot, int row, long amount) =>
        session.Submit(slot, PostType, PayloadOf(new Order(row, amount)));

    /// <summary>The payload bytes of <paramref name="order"/>, the form a command crosses the transport in.</summary>
    internal static byte[] PayloadOf(in Order order)
    {
        var writer = new ByteWriter(Order.ByteCount);
        Order.Write(writer, in order);
        return writer.Written.ToArray();
    }

    /// <summary>
    /// A command message as a peer sends one, written by hand so a test can send one the session must
    /// refuse. The layout is the documented one, so a change to it fails these tests rather than hiding.
    /// </summary>
    internal static byte[] CommandMessage(ulong typeKey, int playerSlot, long targetTick, long sequence)
    {
        var writer = new ByteWriter(64);
        writer.WriteByte(CommandKind);
        writer.WriteUInt64(typeKey);
        writer.WriteInt32(playerSlot);
        writer.WriteInt64(targetTick);
        writer.WriteInt64(sequence);
        writer.WriteBlock(PayloadOf(new Order(Row: 0, Amount: 1)));
        return writer.Written.ToArray();
    }

    /// <summary>
    /// A turn message as the peer that gathers sends one, written by hand so a test can send one the session
    /// must refuse. Every record carries the orders module's command type and one order as its payload.
    /// </summary>
    internal static byte[] TurnMessage(long tick, params (int Slot, long Sequence)[] records)
    {
        var writer = new ByteWriter(TurnWritingBytes);
        writer.WriteByte(TurnKind);
        writer.WriteInt64(tick);
        writer.WriteCount(records.Length);
        foreach (var (slot, sequence) in records)
        {
            writer.WriteUInt64(PostType.Key);
            writer.WriteInt32(slot);
            writer.WriteInt64(sequence);
            writer.WriteBlock(PayloadOf(new Order(Row: 0, Amount: 1)));
        }

        return writer.Written.ToArray();
    }

    /// <summary>
    /// The turns waiting for <paramref name="peer"/>, each read back as one line of text: the tick it is for
    /// and how many commands it carries, which is what the peer that gathers puts on the wire.
    /// </summary>
    internal static string[] TurnsSentTo(ITransport peer)
    {
        var read = new List<string>();
        var into = new byte[peer.MessageByteLimit];
        while (peer.TryReceive(into, out _, out var byteCount))
        {
            var reader = new ByteReader(into.AsSpan(0, byteCount));
            Assert.That(reader.ReadByte("message kind"), Is.EqualTo(TurnKind));
            var tick = reader.ReadInt64("turn tick");
            var count = reader.ReadCount("turn commands", int.MaxValue, SmallestRecordBytes);
            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"turn for tick {tick} with {count} commands in {byteCount} bytes"));
        }

        return [.. read];
    }

    /// <summary>
    /// The command messages waiting for <paramref name="peer"/>, each read back as one line of text: its
    /// player slot, the tick it targets and its sequence, which is what a session puts on the wire.
    /// </summary>
    internal static string[] CommandsSentTo(ITransport peer)
    {
        var read = new List<string>();
        var into = new byte[peer.MessageByteLimit];
        while (peer.TryReceive(into, out _, out var byteCount))
        {
            var reader = new ByteReader(into.AsSpan(0, byteCount));
            Assert.That(reader.ReadByte("message kind"), Is.EqualTo(CommandKind));
            Assert.That(reader.ReadUInt64("command type"), Is.EqualTo(PostType.Key));
            var playerSlot = reader.ReadInt32("player slot");
            var targetTick = reader.ReadInt64("target tick");
            var sequence = reader.ReadInt64("sequence");
            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"slot {playerSlot} tick {targetTick} sequence {sequence}"));
        }

        return [.. read];
    }

    /// <summary>
    /// Every piece of session state that lives outside the world, as one line each, read the way a save
    /// reads it: the slot count, the next sequence number of each slot, the turn the session was sent and
    /// has not run, and the commands it was sent for ticks that have not come. A piece found later joins
    /// this list, beside the world's own (<see cref="WorldLook.EveryPieceOutsideTheStores"/>).
    /// </summary>
    internal static string[] EveryPieceOfTheSession(PlaySession session)
    {
        var saved = session.StateToSave();
        var pieces = new string[saved.SlotCount + saved.CommandCount + 2];
        pieces[0] = WorldLook.Piece("slots", saved.SlotCount.ToString(CultureInfo.InvariantCulture));
        pieces[1] = WorldLook.Piece("turn", Convert.ToHexString(saved.Turn));
        for (var slot = 0; slot < saved.SlotCount; slot++)
        {
            pieces[2 + slot] = WorldLook.Piece(
                string.Create(CultureInfo.InvariantCulture, $"slot {slot} next sequence"),
                saved.NextSequenceFor(slot).ToString(CultureInfo.InvariantCulture));
        }

        for (var at = 0; at < saved.CommandCount; at++)
        {
            pieces[2 + saved.SlotCount + at] = WorldLook.Piece("kept", WorldLook.Line(saved.GetCommand(at)));
        }

        return pieces;
    }

    /// <summary>Runs <paramref name="ticks"/> ticks, each of which must have its turn.</summary>
    internal static void Run(PlaySession session, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            if (!session.TryAdvance())
            {
                throw new InvalidOperationException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The session waited on the turn for tick {session.Tick}, which it gathers itself."));
            }
        }
    }

    /// <summary>The world's hash trail as one line of text per entry: its tick, its store and its hash.</summary>
    internal static string[] TrailOf(World world)
    {
        var trail = new string[world.HashTrail.Count];
        for (var i = 0; i < trail.Length; i++)
        {
            var (tick, store, hash) = world.HashTrail[i];
            trail[i] = string.Create(CultureInfo.InvariantCulture, $"tick {tick} {store} {hash:x16}");
        }

        return trail;
    }
}
