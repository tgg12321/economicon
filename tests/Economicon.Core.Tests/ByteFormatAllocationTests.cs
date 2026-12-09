// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class ByteFormatAllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;

    private const int LargeLimit = 64 * 1024 * 1024;

    // What a writer may cost before its first byte: the object and a first buffer, far under the limit.
    private const int SmallWriterBytes = 4 * 1024;

    private static readonly EntityId AnEntity = EntityId.Parse("7#3");

    private int _runsReadBackAsWritten;

    /// <summary>
    /// Orders are written and read every tick, so a byte on the heap for any fixed-size kind would be a byte
    /// per order per tick - a collection, and a collection is the hitch the performance rule forbids. The
    /// writer is cleared and reused, as a command log reuses its own.
    /// </summary>
    [Test]
    public void WriteAndRead_OfEveryFixedSizeKind_AfterWarmUpAllocateNothing()
    {
        var writer = new ByteWriter(limit: 256);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => WriteAndReadEveryKind(writer, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Nothing was skipped: every run read back every value it wrote.
            Assert.That(_runsReadBackAsWritten, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        });
    }

    // The limit is the most a caller will accept, not what it expects: a writer that took its limit's worth
    // of memory up front would make every generous limit a 64 MB allocation.
    [Test]
    public void Write_UnderALargeLimit_AllocatesForWhatIsWrittenAndNotForTheLimit()
    {
        var allocated = Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            static _ => new ByteWriter(LargeLimit).WriteInt64(1));

        Assert.That(allocated, Is.LessThan(SmallWriterBytes));
    }

    private void WriteAndReadEveryKind(ByteWriter writer, int run)
    {
        var small = (byte)(run & 0x7F);
        var isOdd = (run & 1) == 1;
        var price = Fixed64.FromRaw(run);

        writer.Clear();
        writer.WriteByte(small);
        writer.WriteSByte((sbyte)small);
        writer.WriteInt16(small);
        writer.WriteUInt16(small);
        writer.WriteInt32(run);
        writer.WriteUInt32((uint)run);
        writer.WriteInt64(-run);
        writer.WriteUInt64((ulong)run);
        writer.WriteBool(isOdd);
        writer.WriteFixed64(price);
        writer.WriteEntityId(AnEntity);

        var reader = new ByteReader(writer.Written);
        var readBack = reader.ReadByte("Byte") == small
            && reader.ReadSByte("SByte") == small
            && reader.ReadInt16("Int16") == small
            && reader.ReadUInt16("UInt16") == small
            && reader.ReadInt32("Int32") == run
            && reader.ReadUInt32("UInt32") == run
            && reader.ReadInt64("Int64") == -run
            && reader.ReadUInt64("UInt64") == (ulong)run
            && reader.ReadBool("Bool") == isOdd
            && reader.ReadFixed64("Fixed64") == price
            && reader.ReadEntityId("EntityId") == AnEntity;
        reader.ExpectEnd();

        _runsReadBackAsWritten += readBack ? 1 : 0;
    }
}
