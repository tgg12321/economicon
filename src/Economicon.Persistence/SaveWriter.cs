// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Writes a save of a world and the session playing it (design section 6), as <see cref="SaveFormat"/> lays
/// it out: a head of what the world was built from, then the world snapshot's own bytes, then the session's
/// state.
/// </summary>
/// <remarks>
/// Nothing here starts a thread or touches a world. The world's own thread takes the snapshot at a tick
/// boundary (<see cref="WorldSnapshot.Of"/>, or a pooled copy from <see cref="SnapshotWriter"/>), and the
/// host calls this on the thread it keeps for saving, where the compressing and the writing happen - the
/// same division a snapshot writer is built on, so an autosave never takes time from a tick.
/// </remarks>
public static class SaveWriter
{
    /// <summary>
    /// The newest version of the layout this build writes, which is what a save carrying the code of its
    /// packs is written at. A save whose packs brought no code is written at the version before it.
    /// </summary>
    public const int Format = SaveFormat.Version;

    /// <summary>
    /// Writes <paramref name="contents"/> to <paramref name="output"/> as one save, and leaves the stream
    /// open for its owner to close.
    /// </summary>
    /// <param name="output">Where the save is written.</param>
    /// <param name="contents">The world and what a build has to have to load it again.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ByteFormatException">
    /// The modules and stores take more bytes to name than a head holds, or the session's state more than a
    /// session chunk holds.
    /// </exception>
    public static void Write(Stream output, SaveContents contents)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(contents);

        WriteTheHead(output, contents);
        WriteTheWorld(output, contents.Snapshot);
        WriteTheSession(output, contents.Session);
    }

    private static void WriteTheHead(Stream output, SaveContents contents)
    {
        var head = new ByteWriter(SaveFormat.HeadByteLimit);
        head.WriteRawBytes(SaveFormat.Magic);
        head.WriteByte(VersionOf(contents.Content));
        head.WriteUInt32(EngineInfo.SimulationVersion);

        // The snapshot carries the tick too; the head names it so that listing a folder of saves costs their
        // first bytes rather than the decompression of every world in it (SaveFormat).
        head.WriteInt64(contents.Snapshot.Tick);

        WriteTheContent(head, contents.Content);

        head.WriteCount(contents.Modules.Count);
        foreach (var module in contents.Modules)
        {
            head.WriteNamespacedId(module.Id);
            head.WriteInt32(module.Version.Major);
            head.WriteInt32(module.Version.Minor);
            head.WriteInt32(module.Version.Patch);
        }

        head.WriteCount(contents.Stores.Count);
        foreach (var store in contents.Stores)
        {
            head.WriteNamespacedId(store.Id);
            head.WriteInt32(store.Version);
        }

        output.Write(head.Written);
    }

    // The packs of the load and the hash over their defs. The fingerprint's third part is the module list
    // written below, so a save holds the one list of modules the world is built from. A host that
    // fingerprints no content writes no bytes and no packs, which is what a save browser reads as a save
    // naming no content and what every save written before a build computed a fingerprint holds.
    private static void WriteTheContent(ByteWriter head, ContentFingerprint? content)
    {
        if (content is null)
        {
            head.WriteBlock([]);
            head.WriteCount(0);
            return;
        }

        Span<byte> hash = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64LittleEndian(hash, content.ContentHash);
        head.WriteBlock(hash);
        head.WriteCount(content.Packs.Length);
        foreach (var pack in content.Packs)
        {
            head.WriteText(pack.Id);
            head.WriteInt32(pack.Version.Major);
            head.WriteInt32(pack.Version.Minor);
            head.WriteInt32(pack.Version.Patch);
        }

        if (content.Code.IsEmpty)
        {
            return;
        }

        head.WriteCount(content.Code.Length);
        foreach (var assembly in content.Code)
        {
            head.WriteText(assembly.PackId);
            head.WriteText(assembly.Path);
            head.WriteUInt64(assembly.Hash);
        }
    }

    // A save is written at the lowest version that can hold it, so one whose packs brought no code is the
    // save the version before the code part wrote, in every byte, and a game with no code mods sees nothing
    // of this at all (goal.md, "Nothing moves without code mods").
    private static byte VersionOf(ContentFingerprint? content) =>
        content is { Code.IsEmpty: false } ? (byte)SaveFormat.Version : (byte)SaveFormat.VersionBeforeCode;

    // The snapshot writes itself into chunks of this file, as it does into a replay: a reader joins the
    // snapshot chunks back into the bytes a saved world reads from, so one form serves a save and a replay.
    private static void WriteTheWorld(Stream output, WorldSnapshot snapshot)
    {
        using var chunks = new FileChunks(output, SaveFormat.SnapshotChunk, copy: null);
        snapshot.WriteTo(chunks, SaveFormat.SnapshotChunkSizeBytes);
    }

    private static void WriteTheSession(Stream output, SaveSession? session)
    {
        if (session is null)
        {
            return;
        }

        var written = new ByteWriter(SaveFormat.SessionByteLimit);
        written.WriteCount(session.SlotCount);
        for (var slot = 0; slot < session.SlotCount; slot++)
        {
            written.WriteInt64(session.NextSequenceFor(slot));
        }

        written.WriteBlock(session.Turn);
        written.WriteCount(session.CommandCount);
        for (var at = 0; at < session.CommandCount; at++)
        {
            var command = session.GetCommand(at);
            written.WriteNamespacedId(command.Type);
            written.WriteInt32(command.PlayerSlot);
            written.WriteInt64(command.TargetTick);
            written.WriteInt64(command.Sequence);
            written.WriteBlock(command.Payload);
        }

        using var chunks = new FileChunks(output, SaveFormat.SessionChunk, copy: null);
        chunks.Write(written.Written);
    }
}
