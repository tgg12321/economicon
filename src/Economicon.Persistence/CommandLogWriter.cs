// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// The command log of one run: every command of every turn, rejected ones included, in the order the ticks
/// applied them (design section 4.7). A replay is a snapshot or seed plus this log plus checkpoint hashes
/// (design section 6), so what is written here is what makes a run repeatable.
/// </summary>
/// <remarks>
/// The writer keeps the records of the ticks just run in a buffer of the size it was built with and puts
/// them in the stream whenever the next record would not fit, so what it holds never grows with the run and
/// no tick waits for a stream write of more than that buffer. The bytes are
/// <see cref="CommandLogFormat"/>'s, written through <see cref="ByteWriter"/>, and the stream stays the
/// host's: <see cref="Dispose"/> writes what is buffered and leaves the stream open.
/// </remarks>
public sealed class CommandLogWriter : IDisposable
{
    /// <summary>
    /// 65,536 bytes, which is 2,048 records of a command with no payload: the size M0 measured for a log's
    /// buffers, where a write to the stream per line or per tick cost more than the lines themselves
    /// (work/m1-jobs/progress.md, T6).
    /// </summary>
    public const int DefaultBufferByteCapacity = 64 * 1024;

    /// <summary>The version of the layout this build writes a command log in.</summary>
    public const int Format = CommandLogFormat.Version;

    private readonly Stream _output;
    private readonly ByteWriter _buffered;

    public CommandLogWriter(
        Stream output,
        IReadOnlyList<NamespacedId> commandTypes,
        int commandPayloadByteLimit,
        int bufferByteCapacity)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(commandTypes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(commandPayloadByteLimit);
        RefuseABufferNoRecordFitsIn(commandPayloadByteLimit, bufferByteCapacity);
        _output = output;
        _buffered = new ByteWriter(bufferByteCapacity, bufferByteCapacity);
        BufferByteCapacity = bufferByteCapacity;
        CommandPayloadByteLimit = commandPayloadByteLimit;
        WriteTheHeader(commandTypes);
    }

    /// <summary>The most bytes the writer holds before it puts them in the stream.</summary>
    public int BufferByteCapacity { get; }

    /// <summary>The most payload bytes one command of this log may carry.</summary>
    public int CommandPayloadByteLimit { get; }

    /// <summary>
    /// The bytes written and not yet in the stream. Never <see cref="BufferByteCapacity"/> or more, however
    /// many commands the log holds: what a host reads to see that a long run costs the log no more memory
    /// than a short one.
    /// </summary>
    public int BufferedByteCount => _buffered.Written.Length;

    /// <summary>How many commands the log holds, the ones still buffered included.</summary>
    public long RecordedCommandCount { get; private set; }

    /// <summary>
    /// Writes <paramref name="command"/> as the next record of the log. Its caller records a tick's commands
    /// in the order that tick applies them, which is the order the log is read back in, and the command's
    /// type is one of those the writer was built with: a record names its type by key, and a key the log's
    /// header does not name is a log no reader takes.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The payload is over <see cref="CommandPayloadByteLimit"/>, the most a command of this log may carry.
    /// </exception>
    public void Record(in Command command)
    {
        if (command.Payload.Length > CommandPayloadByteLimit)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The payload of the command of type '{command.Type}' from player slot "
                    + $"{command.PlayerSlot} is {command.Payload.Length} bytes, over the "
                    + $"{CommandPayloadByteLimit} bytes a command of this log may carry."),
                BufferedByteCount,
                "payload");
        }

        if (CommandLogFormat.RecordHeaderBytes + command.Payload.Length > BufferByteCapacity - BufferedByteCount)
        {
            Flush();
        }

        _buffered.WriteInt64(command.TargetTick);
        _buffered.WriteInt32(command.PlayerSlot);
        _buffered.WriteInt64(command.Sequence);
        _buffered.WriteUInt64(command.Type.Key);
        _buffered.WriteBlock(command.Payload);
        RecordedCommandCount++;
    }

    /// <summary>Puts every record written so far in the stream. The stream itself is the host's to flush.</summary>
    public void Flush()
    {
        if (BufferedByteCount == 0)
        {
            return;
        }

        _output.Write(_buffered.Written);
        _buffered.Clear();
    }

    /// <summary>Writes what is buffered. The stream stays the host's, open.</summary>
    public void Dispose() => Flush();

    private static void RefuseABufferNoRecordFitsIn(int commandPayloadByteLimit, int bufferByteCapacity)
    {
        var mostBytesOneRecordTakes = CommandLogFormat.RecordHeaderBytes + commandPayloadByteLimit;
        if (bufferByteCapacity < mostBytesOneRecordTakes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bufferByteCapacity),
                bufferByteCapacity,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A command of {commandPayloadByteLimit} payload bytes is a record of "
                    + $"{mostBytesOneRecordTakes} bytes, which the buffer must hold whole."));
        }
    }

    // Written straight to the stream rather than through the buffer: it is written once, before any record,
    // and a run whose types fill the buffer would otherwise have no room for a record.
    private void WriteTheHeader(IReadOnlyList<NamespacedId> commandTypes)
    {
        var header = new ByteWriter(HeaderBytesOf(commandTypes));
        header.WriteRawBytes(CommandLogFormat.Magic);
        header.WriteByte(CommandLogFormat.Version);
        header.WriteUInt32((uint)CommandPayloadByteLimit);
        header.WriteCount(commandTypes.Count);
        for (var i = 0; i < commandTypes.Count; i++)
        {
            header.WriteNamespacedId(commandTypes[i]);
        }

        _output.Write(header.Written);
    }

    private static int HeaderBytesOf(IReadOnlyList<NamespacedId> commandTypes) =>
        CommandLogFormat.Magic.Length
        + sizeof(byte)
        + sizeof(uint)
        + sizeof(uint)
        + (commandTypes.Count * (sizeof(uint) + NamespacedId.MaxLength));
}
