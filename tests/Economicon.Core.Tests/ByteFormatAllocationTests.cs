// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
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

    // What refusing an input may cost, whatever size the input claims: the exception, its message and its
    // stack trace.
    private const int RefusalBytes = 16 * 1024;

    private static readonly EntityId AnEntity = EntityId.Parse("7#3");

    private int _runsReadBackAsWritten;
    private int _refusals;

    private delegate void ReadUnderTheWidestLimit(ref ByteReader reader);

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

    // Orders are structs the build writes the writer and reader of, so the generated code is on the same
    // every-tick path as the calls it is made of and may cost no more than they do.
    [Test]
    public void WriteAndRead_OfAMarkedStruct_AfterWarmUpAllocateNothing()
    {
        var writer = new ByteWriter(limit: 256);
        var runsReadBackAsWritten = 0;

        var allocated = Allocation.Measure(
            WarmUpRuns,
            MeasuredRuns,
            run => runsReadBackAsWritten += ReadsBackAMarkedStruct(writer, run) ? 1 : 0);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(runsReadBackAsWritten, Is.EqualTo(WarmUpRuns + MeasuredRuns));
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

    // A block, raw bytes and a count are read as views of the input and numbers, so they cost nothing either.
    [Test]
    public void WriteAndRead_OfBlocksRawBytesAndCounts_AfterWarmUpAllocateNothing()
    {
        var writer = new ByteWriter(limit: 256);
        byte[] payload = [1, 2, 3, 4, 5, 6, 7, 8];
        var runsReadBackAsWritten = 0;

        var allocated = Allocation.Measure(
            WarmUpRuns,
            MeasuredRuns,
            _ => runsReadBackAsWritten += ReadsBackABlockRawBytesAndACount(writer, payload) ? 1 : 0);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(runsReadBackAsWritten, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        });
    }

    // Sixteen bytes that say a text or a block of two gigabytes follows. The claim is checked against the
    // bytes that are there before anything is made for it, so the refusal costs an exception and its
    // message, whatever the claim; one byte under 2 GB is the most the widest limit lets through to the
    // check against the bytes left, 2 GB itself is over every limit there can be.
    [TestCase(0x7FFF_FFFFu, TestName = "{m}(one byte under 2 GB)")]
    [TestCase(0x8000_0000u, TestName = "{m}(2 GB)")]
    public void ReadText_OfSixteenBytesClaimingTwoGigabytes_IsRefusedAllocatingUnder16Kb(uint claimed)
    {
        var allocated = BytesAllocatedRefusing(
            claimed, static (ref reader) => reader.ReadText("Save.Name", maxBytes: int.MaxValue));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.LessThan(RefusalBytes));
            Assert.That(_refusals, Is.EqualTo(2));
        });
    }

    [TestCase(0x7FFF_FFFFu, TestName = "{m}(one byte under 2 GB)")]
    [TestCase(0x8000_0000u, TestName = "{m}(2 GB)")]
    public void ReadBlock_OfSixteenBytesClaimingTwoGigabytes_IsRefusedAllocatingUnder16Kb(uint claimed)
    {
        var allocated = BytesAllocatedRefusing(
            claimed, static (ref reader) => reader.ReadBlock("Save.Thumbnail", maxBytes: int.MaxValue));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.LessThan(RefusalBytes));
            Assert.That(_refusals, Is.EqualTo(2));
        });
    }

    // One warm-up read and one measured read, each of which must be refused.
    private long BytesAllocatedRefusing(uint claimed, ReadUnderTheWidestLimit read)
    {
        var input = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(input, claimed);
        _refusals = 0;

        return Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            _ =>
            {
                try
                {
                    var reader = new ByteReader(input);
                    read(ref reader);
                }
                catch (ByteFormatException)
                {
                    _refusals++;
                }
            });
    }

    private static bool ReadsBackAMarkedStruct(ByteWriter writer, int run)
    {
        var order = new Order
        {
            Lane = (byte)(run & 0x7F),
            Batch = run,
            Quantity = -run,
            Rush = (run & 1) == 1,
            Price = Fixed64.FromRaw(run),
            Buyer = AnEntity,
            Crate = new Crate(AnEntity, run),
        };

        writer.Clear();
        Order.Write(writer, order);

        var reader = new ByteReader(writer.Written);
        var read = Order.Read(ref reader);
        reader.ExpectEnd();
        return read == order;
    }

    private static bool ReadsBackABlockRawBytesAndACount(ByteWriter writer, byte[] payload)
    {
        writer.Clear();
        writer.WriteBlock(payload);
        writer.WriteRawBytes(payload);
        writer.WriteCount(payload.Length);
        writer.WriteRawBytes(payload);

        var reader = new ByteReader(writer.Written);
        var readBack = reader.ReadBlock("Block", payload.Length).SequenceEqual(payload)
            && reader.ReadRawBytes("RawBytes", payload.Length).SequenceEqual(payload)
            && reader.ReadCount("Count", payload.Length, smallestElementSize: 1) == payload.Length
            && reader.ReadRawBytes("Elements", payload.Length).SequenceEqual(payload);
        reader.ExpectEnd();
        return readBack;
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
