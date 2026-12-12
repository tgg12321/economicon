// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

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
    private readonly Chunks _chunks;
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
    /// <exception cref="ByteFormatException">The modules take more bytes to name than a head holds.</exception>
    public ReplayWriter(
        Stream output,
        ReplayWorldInputs inputs,
        IReadOnlyList<ReplayModule> modules,
        IReadOnlyList<NamespacedId> commandTypes,
        Stream? commandLogCopy,
        WorldSnapshot? start = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(modules);

        _output = output;
        WriteTheHead(inputs, modules);
        WriteTheStart(start);
        _chunks = new Chunks(output, ReplayFormat.CommandLogChunk, commandLogCopy);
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

    private void WriteTheHead(ReplayWorldInputs inputs, IReadOnlyList<ReplayModule> modules)
    {
        var head = new ByteWriter(ReplayFormat.HeadByteLimit);
        head.WriteRawBytes(ReplayFormat.Magic);
        head.WriteByte(ReplayFormat.Version);
        head.WriteUInt32(EngineInfo.SimulationVersion);
        head.WriteCount(modules.Count);
        foreach (var module in modules)
        {
            head.WriteNamespacedId(module.Id);
            head.WriteInt32(module.Version.Major);
            head.WriteInt32(module.Version.Minor);
            head.WriteInt32(module.Version.Patch);
        }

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
        _output.Write(head.Written);
    }

    // The snapshot writes itself the way a save does, into chunks of this file: a reader joins the snapshot
    // chunks back into the bytes a saved world reads from, so one form serves a save and a replay.
    private void WriteTheStart(WorldSnapshot? start)
    {
        if (start is null)
        {
            return;
        }

        using var chunks = new Chunks(_output, ReplayFormat.SnapshotChunk, copy: null);
        start.WriteTo(chunks, ReplayFormat.SnapshotChunkSizeBytes);
    }

    /// <summary>
    /// A stream that frames what is written to it as chunks of one kind: every write becomes one chunk of the
    /// replay, and the same bytes unframed in the copy where the host asked for one, so the writer's own
    /// buffer is the only one in the way and its bytes reach both files unchanged.
    /// </summary>
    private sealed class Chunks(Stream output, byte kind, Stream? copy) : Stream
    {
        private readonly ByteWriter _header =
            new(ReplayFormat.ChunkHeaderBytes, ReplayFormat.ChunkHeaderBytes);

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (buffer.IsEmpty)
            {
                return;
            }

            _header.Clear();
            _header.WriteByte(kind);
            _header.WriteUInt32((uint)buffer.Length);
            output.Write(_header.Written);
            output.Write(buffer);
            copy?.Write(buffer);
        }

        public override void Write(byte[] buffer, int offset, int count) =>
            Write(buffer.AsSpan(offset, count));

        public override void Flush()
        {
            output.Flush();
            copy?.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
