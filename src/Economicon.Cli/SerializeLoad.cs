// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>serialize-load</c> scenario: a tick that writes 1,000 command-sized records into a buffer it keeps
/// and reads every one back, each compared with the record that was written. It is the shape a tick's
/// commands have on their way into a command log and out of one (design section 4.7). The records go through
/// the writer and reader the build generates for a marked struct and through Economicon.Core's public API,
/// as a mod's do. Public so the tests and the suite can run it, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class SerializeLoad
{
    /// <summary>
    /// The records one tick writes and reads back (work/m2-binary-format/goal.md, <c>Performance</c>).
    /// </summary>
    public const int RecordsPerTick = 1_000;

    // A record in the byte format: the header's three 4-byte integers and 8-byte tick, and the 32-byte
    // payload. Every kind in it is written at its full width, so every record is this long.
    private const int RecordBytes = 52;

    // How many command types and players the records are spread over, and the whole part of the lowest
    // price. A value's size on the wire does not depend on the value, so these change nothing the tick
    // costs: they only keep a record from looking like no command a game would send.
    private const int CommandTypes = 16;
    private const int Players = 8;
    private const long LowestPrice = 100;

    private readonly SerializeLoadRecord[] _records = new SerializeLoadRecord[RecordsPerTick];

    // Exactly a tick's records and not a byte more: a writer that wrote anything else would be refused.
    private readonly ByteWriter _writer = new(RecordsPerTick * RecordBytes);

    /// <summary>A tick's records made, ready for the first tick to stamp and write.</summary>
    public SerializeLoad()
    {
        // No two records alike, in the header or in the payload: a record read in another's place, or a
        // member read in another's, is then a difference the tick's own check sees.
        var subjects = new EntityIdAllocator(RecordsPerTick);
        for (var sequence = 0; sequence < _records.Length; sequence++)
        {
            var payload = new SerializeLoadPayload(
                Subject: subjects.Allocate(),
                Price: Fixed64.FromRaw(((LowestPrice + sequence) << 32) + sequence),
                Quantity: sequence % 2 == 0 ? sequence : -sequence,
                Option: sequence % 3,
                Flags: ~sequence);
            _records[sequence] = new SerializeLoadRecord(
                sequence % CommandTypes, sequence % Players, TargetTick: 0, sequence, payload);
        }
    }

    /// <summary>
    /// How many records the ticks so far read back as they were written; none until the first tick. Read
    /// after a pass to prove the pass ran: every tick adds <see cref="RecordsPerTick"/> and nothing else.
    /// </summary>
    public long RecordsReadBack { get; private set; }

    /// <summary>The bytes the latest tick wrote: its records one after another, nothing between them.</summary>
    public ReadOnlySpan<byte> Written => _writer.Written;

    /// <summary>
    /// Stamps every record with <paramref name="tick"/> as its target tick, writes them all into the buffer
    /// the load keeps and reads them back.
    /// </summary>
    /// <exception cref="InvalidOperationException">A record was not read back as it was written.</exception>
    /// <exception cref="ByteFormatException">The bytes written were not a tick's records and nothing more.</exception>
    public void RunTick(long tick)
    {
        var records = _records;
        var writer = _writer;

        writer.Clear();
        for (var sequence = 0; sequence < records.Length; sequence++)
        {
            // The tick number goes into the bytes, so no two ticks of a pass write the same ones.
            records[sequence].TargetTick = tick;
            SerializeLoadRecord.Write(writer, in records[sequence]);
        }

        var reader = new ByteReader(writer.Written);
        for (var sequence = 0; sequence < records.Length; sequence++)
        {
            // Every member of every record is compared, so no read can be skipped or left unused.
            var read = SerializeLoadRecord.Read(ref reader);
            if (read != records[sequence])
            {
                throw new InvalidOperationException(
                    $"Record {sequence} of tick {tick} was written as {records[sequence]} and read back as {read}.");
            }
        }

        reader.ExpectEnd();
        RecordsReadBack += records.Length;
    }
}
