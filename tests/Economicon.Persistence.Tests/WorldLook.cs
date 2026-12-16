// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.IO.Hashing;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a snapshot test reads of a world and of a snapshot of one, so a world and the snapshot it came from
/// are compared in the same terms: every store's bytes, every store's written mark, the queued commands with
/// their payloads, the entity ID state and the state hash.
/// </summary>
internal static class WorldLook
{
    /// <summary>
    /// How many rows <paramref name="query"/> visits, over every table it matches: for a world whose query
    /// is of no components, every row the world holds.
    /// </summary>
    internal static int RowsVisitedBy(EntityQuery query)
    {
        var rows = 0;
        foreach (var table in query)
        {
            rows += table.Ids.Length;
        }

        return rows;
    }

    /// <summary>Every store of the world by ID with its byte form, in the world's store order.</summary>
    internal static string[] HexOfTheStores(World world)
    {
        var hex = new string[world.StoreCount];
        for (var at = 0; at < hex.Length; at++)
        {
            var store = world.GetStore(at);
            hex[at] = store.Id + " " + Convert.ToHexString(BytesOf(store));
        }

        return hex;
    }

    /// <summary>The same of a snapshot, which holds each store's bytes as they were written.</summary>
    internal static string[] HexOfTheStores(WorldSnapshot snapshot)
    {
        var hex = new string[snapshot.StoreCount];
        for (var at = 0; at < hex.Length; at++)
        {
            var store = snapshot.GetStore(at);
            hex[at] = store.Id + " " + Convert.ToHexString(store.Bytes);
        }

        return hex;
    }

    /// <summary>Each store's written-since-its-last-hash mark, in the world's store order.</summary>
    internal static bool[] MarksOf(World world)
    {
        var marks = new bool[world.StoreCount];
        for (var at = 0; at < marks.Length; at++)
        {
            marks[at] = world.GetStore(at).WrittenSinceItsLastHash;
        }

        return marks;
    }

    /// <summary>The same of a snapshot.</summary>
    internal static bool[] MarksOf(WorldSnapshot snapshot)
    {
        var marks = new bool[snapshot.StoreCount];
        for (var at = 0; at < marks.Length; at++)
        {
            marks[at] = snapshot.GetStore(at).WrittenSinceItsLastHash;
        }

        return marks;
    }

    /// <summary>The world's queued commands in apply order, each with its payload bytes.</summary>
    internal static string[] Queued(World world)
    {
        var queued = new string[world.QueuedCommandCount];
        for (var at = 0; at < queued.Length; at++)
        {
            queued[at] = Line(world.GetQueuedCommand(at));
        }

        return queued;
    }

    /// <summary>The same of a snapshot.</summary>
    internal static string[] Queued(WorldSnapshot snapshot)
    {
        var queued = new string[snapshot.QueuedCommandCount];
        for (var at = 0; at < queued.Length; at++)
        {
            queued[at] = Line(snapshot.GetQueuedCommand(at));
        }

        return queued;
    }

    /// <summary>
    /// Every piece of world state that lives outside the stores, as one line each: the tick, the seed, the
    /// entity ID allocator's reuse counters and free slots, the queued commands with their payloads, and
    /// each store's written-since-its-last-hash mark. A piece found later joins this list, and every test
    /// that carries a world through a snapshot, a save or a load compares worlds by it.
    /// </summary>
    internal static string[] EveryPieceOutsideTheStores(World world) =>
    [
        Piece("tick", world.Tick.ToString(CultureInfo.InvariantCulture)),
        Piece("seed", world.Seed.Value.ToString(CultureInfo.InvariantCulture)),
        Piece("reuse counters", string.Join(' ', world.Entities.ReuseCounters.ToArray())),
        Piece("free slots", string.Join(' ', FreeSlotsOf(world))),
        Piece("store marks", string.Join(' ', MarksOf(world))),
        .. Queued(world).Select(command => Piece("queued", command)),
    ];

    /// <summary>One piece of state as a line a failing comparison names the piece in.</summary>
    internal static string Piece(string name, string value) =>
        string.Create(CultureInfo.InvariantCulture, $"{name}: {value}");

    /// <summary>The world's free entity ID slots, in the order the next allocations take them.</summary>
    internal static int[] FreeSlotsOf(World world)
    {
        var free = new int[world.Entities.ReuseCounters.Length];
        return free.AsSpan(0, world.Entities.CopyFreeSlots(free)).ToArray();
    }

    /// <summary>
    /// Every store's hash as it stands, combined the way a hash tick's hashes are (<see cref="Economicon.Sim.HashTrail"/>):
    /// xxHash3 over them in the world's store order, each as its eight little-endian bytes. A world restored
    /// from a snapshot has closed no hash tick of its own, so this is how its state is compared with the
    /// trail of the run the snapshot came from.
    /// </summary>
    internal static ulong StateHashOf(World world)
    {
        var hashes = new byte[world.StoreCount * sizeof(ulong)];
        for (var at = 0; at < world.StoreCount; at++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(hashes.AsSpan(at * sizeof(ulong)), world.GetStore(at).Hash());
        }

        return XxHash3.HashToUInt64(hashes);
    }

    /// <summary>
    /// Every store of the world by ID with its hash as it stands, in the world's store order: what a load
    /// has to leave each store at, store for store, rather than only in the one hash the whole world comes to.
    /// </summary>
    internal static string[] HashesOfTheStores(World world)
    {
        var hashes = new string[world.StoreCount];
        for (var at = 0; at < hashes.Length; at++)
        {
            var store = world.GetStore(at);
            hashes[at] = string.Create(CultureInfo.InvariantCulture, $"{store.Id} {store.Hash():X16}");
        }

        return hashes;
    }

    /// <summary>
    /// Every store of the world by ID with how many bytes its form takes and the hash of those bytes: what
    /// a snapshot's summary reports, read straight off the world instead.
    /// </summary>
    internal static string[] LinesOfTheStores(World world)
    {
        var lines = new string[world.StoreCount];
        for (var at = 0; at < lines.Length; at++)
        {
            var bytes = BytesOf(world.GetStore(at));
            lines[at] = Line(world.GetStore(at).Id, bytes.Length, XxHash3.HashToUInt64(bytes));
        }

        return lines;
    }

    /// <summary>One store as those lines read it.</summary>
    internal static string Line(NamespacedId id, int byteCount, ulong hash) => string.Create(
        CultureInfo.InvariantCulture, $"{id} {byteCount} bytes {hash:X16}");

    /// <summary>A store's byte form, as a snapshot holds it.</summary>
    internal static byte[] BytesOf(IStateStore store)
    {
        var written = new ArrayBufferWriter<byte>();
        store.WriteBytes(written);
        return written.WrittenSpan.ToArray();
    }

    internal static string Line(in Command command) => string.Create(
        CultureInfo.InvariantCulture,
        $"{command.Type} slot {command.PlayerSlot} tick {command.TargetTick} sequence {command.Sequence} "
        + $"payload {Convert.ToHexString(command.Payload)}");
}
