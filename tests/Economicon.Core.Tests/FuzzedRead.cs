// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// One read the fuzz tests run on bytes that may come from anyone: a kind of the byte format, the generated
/// reader of a marked struct, or a record of all of them, with the bytes the writer gives for generated
/// values of it, which the tests then damage.
/// </summary>
public sealed record FuzzedRead(string Name, CopyKind Copy, Gen<WrittenSample> Samples)
{
    // Raw bytes say nothing of their own size; this is the size the caller of the fuzzed read knows.
    private const int RawBytesLength = 16;

    private const int SlotSignByte = 3;

    private const int MostElements = 8;

    // A length or a count stands between values of a fixed size, so one that is wrong moves every read after
    // it, and a byte added or lost before it moves the length itself.
    private static readonly FuzzedRead[] KindsInRecordOrder =
    [
        Of(FixedSizeKind.OfByte),
        Of(VariableSizeKind.OfText),
        Of(FixedSizeKind.OfSByte),
        Of(FixedSizeKind.OfInt16),
        Of(VariableSizeKind.OfBlock),
        Of(FixedSizeKind.OfUInt16),
        Of(FixedSizeKind.OfInt32),
        Of(VariableSizeKind.OfCount),
        Of(FixedSizeKind.OfUInt32),
        OfACountOfInt64s,
        Of(FixedSizeKind.OfInt64),
        Of(VariableSizeKind.OfNamespacedId),
        Of(FixedSizeKind.OfUInt64),
        OfAMarkedStruct,
        Of(FixedSizeKind.OfBool),
        OfRawBytes,
        Of(FixedSizeKind.OfFixed64),
        Of(FixedSizeKind.OfEntityId),
    ];

    private static FuzzedRead OfRawBytes
    {
        get
        {
            var kind = VariableSizeKind.OfRawBytes(RawBytesLength);
            return new(kind.Name, kind.Copy, kind.Encodings.Select(static bytes => new WrittenSample(bytes, [])));
        }
    }

    // The count kind again, as a loader reads a list: under the widest limit, with the list made for the
    // count before any element is read. Only the check against the bytes left then stands between a count
    // the input chose and the memory taken for it, and with elements of eight bytes that check has a real
    // division to get right.
    private static FuzzedRead OfACountOfInt64s => new(
        "CountOfInt64s",
        static (ref reader, name, writer) =>
        {
            var elements = new long[reader.ReadCount(name, limit: int.MaxValue, smallestElementSize: sizeof(long))];
            for (var index = 0; index < elements.Length; index++)
            {
                elements[index] = reader.ReadInt64(name);
            }

            writer.WriteCount(elements.Length);
            foreach (var element in elements)
            {
                writer.WriteInt64(element);
            }
        },
        ByteFormatGens.Written(
            Gen.Long.Array[0, MostElements],
            static (writer, elements) =>
            {
                writer.WriteCount(elements.Length);
                foreach (var element in elements)
                {
                    writer.WriteInt64(element);
                }
            }).Select(static bytes => new WrittenSample(bytes, [0])));

    // The reader the build writes for a marked struct (Order, with a Crate inside it), which a loader hands
    // the same bytes from anyone as it hands a read written by hand.
    private static FuzzedRead OfAMarkedStruct => new(
        "MarkedStruct",
        static (ref reader, _, writer) => Order.Write(writer, Order.Read(ref reader)),
        ByteFormatGens.Written(ByteFormatGens.AnyOrder, static (writer, order) => Order.Write(writer, order))
            .Select(static bytes => new WrittenSample(bytes, [])));

    /// <summary>
    /// A value of every kind, one after another, and then the end of the input: what a hand-written reader of
    /// a save or an order does.
    /// </summary>
    private static FuzzedRead OfARecord => new(
        "Record",
        static (ref reader, name, writer) =>
        {
            foreach (var kind in KindsInRecordOrder)
            {
                kind.Copy(ref reader, name, writer);
            }

            reader.ExpectEnd();
        },
        KindsInRecordOrder
            .Select(static kind => kind.Samples)
            .Aggregate(static (record, next) => Gen.Select(record, next, WrittenSample.Then)));

    public static IEnumerable<TestCaseData> All() =>
        KindsInRecordOrder
            .Append(OfARecord)
            .Select(static read => new TestCaseData(read).SetArgDisplayNames(read.Name));

    public override string ToString() => Name;

    private static FuzzedRead Of(FixedSizeKind kind) =>
        new(kind.Name, kind.Copy, WrittenBytesOf(kind).Select(static bytes => new WrittenSample(bytes, [])));

    // A kind with a prefix starts with it.
    private static FuzzedRead Of(VariableSizeKind kind) =>
        new(kind.Name, kind.Copy, kind.Encodings.Select(static bytes => new WrittenSample(bytes, [0])));

    // Any bytes of a kind's size are a value of it, but for the two kinds with a rule: a bool is 0 or 1, and
    // an ID's slot is not negative.
    private static Gen<byte[]> WrittenBytesOf(FixedSizeKind kind)
    {
        if (kind == FixedSizeKind.OfBool)
        {
            return Gen.OneOf<byte>(0, 1).Array[kind.Size];
        }

        var anyBytes = Gen.Byte.Array[kind.Size];
        return kind == FixedSizeKind.OfEntityId
            ? anyBytes.Select(static bytes => (byte[])[.. bytes[..SlotSignByte], (byte)(bytes[SlotSignByte] & 0x7F), .. bytes[(SlotSignByte + 1)..]])
            : anyBytes;
    }
}
