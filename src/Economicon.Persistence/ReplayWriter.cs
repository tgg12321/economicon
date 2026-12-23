// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Records a replay of a world as it runs (design section 6): what the world was built from, the commands its
/// ticks applied and the state hash of every checkpoint tick, written as
/// <see cref="ReplayFormat"/> lays them out. A run that fails leaves everything up to the failure, because
/// nothing is written at close that a reader needs.
/// </summary>
/// <remarks>
/// The command log a replay carries is written by <see cref="CommandLogWriter"/> itself
/// (<see cref="CommandLog"/>), into chunks of this file rather than a file of its own, and a host that keeps
/// the log as a file as well is handed those same bytes as they are written: the log a replay holds is the
/// host's own log, byte for byte, and not a second copy that could drift from it. A command and a checkpoint
/// cost no allocation.
/// </remarks>
public sealed class ReplayWriter : IDisposable
{
    /// <summary>The version of the layout this build writes.</summary>
    public const int Format = ReplayFormat.Version;

    private readonly ByteWriter _checkpoint =
        new(ReplayFormat.ChunkHeaderBytes + ReplayFormat.CheckpointBytes,
            ReplayFormat.ChunkHeaderBytes + ReplayFormat.CheckpointBytes);

    private readonly Stream _output;
    private readonly FileChunks _chunks;
    private readonly CommandLogWriter _commands;

    /// <summary>
    /// Writes the head of a replay of a world built from <paramref name="inputs"/> and
    /// <paramref name="modules"/>, and stands ready for the run's first command.
    /// </summary>
    /// <param name="output">Where the replay is written; it stays open.</param>
    /// <param name="inputs">What the world was built from.</param>
    /// <param name="modules">The world's modules with their versions, in registration order.</param>
    /// <param name="commandTypes">The command types the run carries, as the command log names them.</param>
    /// <param name="commandLogCopy">
    /// Where the command log's own bytes go as well as into the replay, for a host that keeps the log as a
    /// file of its own; null to keep the log in the replay alone. It stays open.
    /// </param>
    /// <param name="start">
    /// The world's state at the tick the recording begins, for a run recorded from a snapshot rather than from
    /// the world's seed; null for a run recorded from tick zero. It is written here, before the run's first
    /// command, so a replay cannot carry a start the middle of its run reached.
    /// </param>
    /// <param name="content">
    /// The fingerprint of the content the run read, whose packs and content hash the head records beside
    /// <paramref name="modules"/>, which is its third part; null for a run that read no pack, which records
    /// the fingerprint of a load with none. A playback on other content is refused by it.
    /// </param>
    /// <exception cref="ByteFormatException">
    /// The modules and packs take more bytes to name than a head holds.
    /// </exception>
    public ReplayWriter(
        Stream output,
        ReplayWorldInputs inputs,
        IReadOnlyList<ReplayModule> modules,
        IReadOnlyList<NamespacedId> commandTypes,
        Stream? commandLogCopy,
        WorldSnapshot? start = null,
        ContentFingerprint? content = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(modules);

        _output = output;
        WriteTheHead(inputs, modules, content ?? ContentFingerprint.OfNoPacks([]));
        WriteTheStart(start);
        _chunks = new FileChunks(output, ReplayFormat.CommandLogChunk, commandLogCopy);
        _commands = new CommandLogWriter(
            _chunks,
            commandTypes,
            inputs.CommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity);
    }

    /// <summary>
    /// The log the run records its commands into, which the session that plays the world is given: every
    /// record it takes becomes a chunk of this replay, and a copy of the host's log file where it asked for
    /// one.
    /// </summary>
    public CommandLogWriter CommandLog => _commands;

    /// <summary>How many commands the replay has recorded.</summary>
    public long RecordedCommandCount => _commands.RecordedCommandCount;

    /// <summary>How many checkpoints the replay has recorded.</summary>
    public long CheckpointCount { get; private set; }

    /// <summary>Records the state hash the run was at after <paramref name="tick"/>.</summary>
    public void Checkpoint(long tick, ulong hash)
    {
        _checkpoint.Clear();
        _checkpoint.WriteByte(ReplayFormat.CheckpointChunk);
        _checkpoint.WriteUInt32(ReplayFormat.CheckpointBytes);
        _checkpoint.WriteInt64(tick);
        _checkpoint.WriteUInt64(hash);
        _output.Write(_checkpoint.Written);
        CheckpointCount++;
    }

    /// <summary>Writes out the commands the replay holds buffered, so the file is whole as far as the run got.</summary>
    public void Flush()
    {
        _commands.Flush();
        _chunks.Flush();
        _output.Flush();
    }

    /// <summary>Writes out what is buffered. The stream stays open for its owner to close.</summary>
    public void Dispose() => _commands.Dispose();

    private void WriteTheHead(
        ReplayWorldInputs inputs, IReadOnlyList<ReplayModule> modules, ContentFingerprint content)
    {
        var head = new ByteWriter(ReplayFormat.HeadByteLimit);
        head.WriteRawBytes(ReplayFormat.Magic);
        head.WriteByte(VersionOf(content));
        head.WriteUInt32(EngineInfo.SimulationVersion);
        head.WriteCount(modules.Count);
        foreach (var module in modules)
        {
            head.WriteNamespacedId(module.Id);
            head.WriteInt32(module.Version.Major);
            head.WriteInt32(module.Version.Minor);
            head.WriteInt32(module.Version.Patch);
        }

        // The packs of the load and the hash over its defs: the fingerprint's third part is the module
        // list above, so the one list the world is built from is the one the fingerprint is taken over.
        head.WriteCount(content.Packs.Length);
        foreach (var pack in content.Packs)
        {
            head.WriteText(pack.Id);
            head.WriteInt32(pack.Version.Major);
            head.WriteInt32(pack.Version.Minor);
            head.WriteInt32(pack.Version.Patch);
        }

        WriteTheCode(head, content);
        head.WriteUInt64(content.ContentHash);
        head.WriteUInt64(inputs.Seed.Value);
        head.WriteInt32(inputs.ChunkSize);
        head.WriteInt32(inputs.MaximumLiveEntityIds);
        head.WriteInt32(inputs.StartingEntityRows);
        head.WriteInt32(inputs.StartingEntityCommands);
        head.WriteInt32(inputs.CheckpointInterval);
        head.WriteInt32(inputs.CommandCapacity);
        head.WriteInt32(inputs.CommandPayloadByteCapacity);
        head.WriteInt32(inputs.CommandPayloadByteLimit);
        head.WriteInt32(inputs.EventCapacity);
        head.WriteInt32(inputs.DefCount);
        _output.Write(head.Written);
    }

    // Every assembly the run's packs brought, with the hash of the bytes it was loaded from: what tells one
    // build of a mod from another under the same version. Written only where there is code, because a
    // replay with none is written at the version before the part existed.
    private static void WriteTheCode(ByteWriter head, ContentFingerprint content)
    {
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

    // A replay is written at the lowest version that can hold it, so one whose packs brought no code is the
    // replay the version before the code part wrote, in every byte, and a game with no code mods sees
    // nothing of this at all (goal.md, "Nothing moves without code mods").
    private static byte VersionOf(ContentFingerprint content) =>
        content.Code.IsEmpty ? (byte)ReplayFormat.VersionBeforeCode : (byte)ReplayFormat.Version;

    // The snapshot writes itself the way a save does, into chunks of this file: a reader joins the snapshot
    // chunks back into the bytes a saved world reads from, so one form serves a save and a replay.
    private void WriteTheStart(WorldSnapshot? start)
    {
        if (start is null)
        {
            return;
        }

        using var chunks = new FileChunks(_output, ReplayFormat.SnapshotChunk, copy: null);
        start.WriteTo(chunks, ReplayFormat.SnapshotChunkSizeBytes);
    }
}
