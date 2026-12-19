// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the save tests share: the world a save is written of, the parts a writer is given beside its
/// snapshot, and where the head of such a save ends.
/// </summary>
internal static class Saves
{
    /// <summary>
    /// Where a save of a world of one module whose ID is seven characters long, and the five stores such a
    /// world holds, has its first chunk: what the head's documented bytes come to, written out by hand so a
    /// change to the layout fails a test rather than hiding behind it.
    /// </summary>
    internal const int HeadBytesOfSuchASave = 151;

    /// <summary>
    /// Which byte of a save its content fingerprint starts at: the opening bytes, the layout version, the
    /// simulation version and the tick, written out by hand so a change to the layout fails a test.
    /// </summary>
    internal const int FingerprintAt = 4 + sizeof(byte) + sizeof(uint) + sizeof(long);

    /// <summary>How many ticks the world a save is written of has run.</summary>
    internal const int FewTicks = 4;

    /// <summary>The one module the world is built of, as the head names it.</summary>
    internal static readonly SavedModule[] Modules =
    [
        new(new NamespacedId("a:trade"), new ModuleVersion(1, 0, 0)),
    ];

    /// <summary>The sequence number each slot's next command will carry, as a session hands it over.</summary>
    internal static readonly long[] NextSequencePerSlot = [4, 0, 9];

    /// <summary>The turn as a session hands it over: bytes the save carries and gives back unread.</summary>
    internal static readonly byte[] Turn = [0x07, 0x00, 0x00, 0x00];

    /// <summary>What a game reads a save under, where a test is not about the limits themselves.</summary>
    internal static SaveReadLimits Limits => new();

    internal static byte[] BytesOf(
        WorldSnapshot snapshot,
        IReadOnlyList<SavedStoreVersion> stores,
        SaveSession? session,
        ContentFingerprint? content = null) =>
        BytesOf(snapshot, Modules, stores, session, content);

    /// <summary>
    /// The same save, written as a save of a world of <paramref name="modules"/>: what a refusal test needs,
    /// since the head names the modules a build must have to load the save and the world it holds says
    /// nothing about them.
    /// </summary>
    internal static byte[] BytesOf(
        WorldSnapshot snapshot,
        IReadOnlyList<SavedModule> modules,
        IReadOnlyList<SavedStoreVersion> stores,
        SaveSession? session,
        ContentFingerprint? content = null)
    {
        using var written = new MemoryStream();
        SaveWriter.Write(
            written,
            new SaveContents
            {
                Snapshot = snapshot,
                Modules = modules,
                Stores = stores,
                Session = session,
                Content = content,
            });
        return written.ToArray();
    }

    /// <summary>The modules a save's head names, as the fingerprint of the same world holds them.</summary>
    internal static FingerprintedModule[] Fingerprinted(IReadOnlyList<SavedModule> modules)
    {
        var listed = new FingerprintedModule[modules.Count];
        for (var at = 0; at < modules.Count; at++)
        {
            listed[at] = new FingerprintedModule(modules[at].Id, modules[at].Version);
        }

        return listed;
    }

    /// <summary>
    /// The same save with a content fingerprint block of <paramref name="bytes"/> bytes spliced in where the
    /// block of a save that names no content sits: what a test of a fingerprint no writer would write needs.
    /// </summary>
    internal static byte[] WithAFingerprintOf(byte[] save, int bytes)
    {
        var spliced = new byte[save.Length + bytes];
        save.AsSpan(0, FingerprintAt).CopyTo(spliced);
        BinaryPrimitives.WriteUInt32LittleEndian(spliced.AsSpan(FingerprintAt), (uint)bytes);
        save.AsSpan(FingerprintAt + sizeof(uint)).CopyTo(spliced.AsSpan(FingerprintAt + sizeof(uint) + bytes));
        return spliced;
    }

    /// <summary>The modules a world was built from, as the head of a save of it names them.</summary>
    internal static SavedModule[] ModulesOf(World world) => SavedModule.AllOf(world);

    /// <summary>
    /// A session's state as it hands it over: three slots, a turn, and two commands it was sent for ticks
    /// the world has not run, the later tick first so the order a save keeps is the session's, not a sort.
    /// </summary>
    internal static SaveSession SessionOfThreeSlots()
    {
        var session = new SaveSession(NextSequencePerSlot, Turn);
        session.Add(new Command(TradeModule.PostId, playerSlot: 2, targetTick: FewTicks + 3, sequence: 8,
            [0x11, 0x22, 0x33]));
        session.Add(new Command(TradeModule.PostId, playerSlot: 0, targetTick: FewTicks + 1, sequence: 3, []));
        return session;
    }

    /// <summary>The commands a session was holding, in its own order, as one line each.</summary>
    internal static string[] CommandsOf(SaveSession session)
    {
        var commands = new string[session.CommandCount];
        for (var at = 0; at < commands.Length; at++)
        {
            commands[at] = WorldLook.Line(session.GetCommand(at));
        }

        return commands;
    }

    internal static long[] SequencesOf(SaveSession session)
    {
        var sequences = new long[session.SlotCount];
        for (var slot = 0; slot < sequences.Length; slot++)
        {
            sequences[slot] = session.NextSequenceFor(slot);
        }

        return sequences;
    }

    internal static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        return Advanced(world, ticks);
    }

    internal static World Advanced(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }
}
