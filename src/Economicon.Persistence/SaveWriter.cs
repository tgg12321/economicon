// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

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
    /// <summary>The version of the layout this build writes.</summary>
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
        head.WriteByte(SaveFormat.Version);
        head.WriteUInt32(EngineInfo.SimulationVersion);

        // The snapshot carries the tick too; the head names it so that listing a folder of saves costs their
        // first bytes rather than the decompression of every world in it (SaveFormat).
        head.WriteInt64(contents.Snapshot.Tick);

        // No bytes and no packs until M3 loads content packs and hashes them into a fingerprint; the slots
        // are written now so that filling them is not a change a reader of this version has to be told about.
        head.WriteBlock([]);
        head.WriteCount(0);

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
