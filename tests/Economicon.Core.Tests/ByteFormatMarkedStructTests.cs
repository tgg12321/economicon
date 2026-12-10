// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// A struct marked [ByteFormat] gets its writer and reader from the build. What they must do is what
// hand-written calls in the order of the declaration would do: the same bytes, and a refusal that says which
// member of which struct the input went wrong in.
public class ByteFormatMarkedStructTests
{
    private const int Limit = 256;

    // Every member of an Order in the order it is declared, a Crate's own members in place of the Crate: what
    // a refusal calls it, and its size in bytes.
    private static readonly (string What, int Size)[] Members =
    [
        ("Order.Lane (Byte)", 1),
        ("Order.Shift (SByte)", 1),
        ("Order.Floor (Int16)", 2),
        ("Order.Bench (UInt16)", 2),
        ("Order.Batch (Int32)", 4),
        ("Order.Serial (UInt32)", 4),
        ("Order.Quantity (Int64)", 8),
        ("Order.Stamp (UInt64)", 8),
        ("Order.Rush (Bool)", 1),
        ("Order.Price (Fixed64)", 8),
        ("Order.Buyer (EntityId)", 8),
        ("Crate.Holder (EntityId)", 8),
        ("Crate.Weight (Int64)", 8),
    ];

    // The member order is the format: these are the calls an author would write by hand, top to bottom as
    // Order and Crate declare their members, and the generated writer must give exactly their bytes.
    [Test]
    public void Write_OfAnyValue_GivesTheBytesOfHandWrittenCallsInDeclarationOrder() =>
        ByteFormatGens.AnyOrder.Sample(static order =>
        {
            var generated = new ByteWriter(Limit);
            var byHand = new ByteWriter(Limit);

            Order.Write(generated, order);
            WriteByHand(byHand, order);

            return generated.Written.SequenceEqual(byHand.Written);
        });

    // A file that stops inside a struct must be turned away at the member the cut falls in, named with its
    // struct, so whoever reads the error knows what the bytes were meant to be.
    [Test]
    public void Read_OfAValueCutShortAtAnyByte_IsRefusedNamingTheStructAndMemberTheCutFallsIn()
    {
        var written = Written(AnOrder());

        Assert.That(CutsNotRefusedInTheMemberTheyFallIn(written), Is.Empty);
    }

    [Test]
    public void Read_OfAValueCutShortInsideAMember_SaysWhereWhatAndHowManyBytes()
    {
        var written = Written(AnOrder());

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOrder(written.AsSpan(0, 35)));

        Assert.That(refusal.Message, Is.EqualTo("At byte 31, reading Order.Price (Fixed64): needs 8 bytes, 4 left."));
    }

    // A marked struct inside another reports under its own name; the offset places it in the outer value.
    [Test]
    public void Read_OfAValueCutShortInsideANestedStruct_NamesTheNestedStructAndItsMember()
    {
        var written = Written(AnOrder());

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOrder(written.AsSpan(0, 60)));

        Assert.That(refusal.Message, Is.EqualTo("At byte 55, reading Crate.Weight (Int64): needs 8 bytes, 5 left."));
    }

    private static Order AnOrder() =>
        new()
        {
            Lane = 1,
            Shift = -2,
            Floor = -3,
            Bench = 4,
            Batch = -5,
            Serial = 6,
            Quantity = -7,
            Stamp = 8,
            Rush = true,
            Price = Fixed64.One,
            Buyer = EntityId.Parse("9#10"),
            Crate = new Crate(EntityId.Parse("11#12"), 13),
        };

    private static byte[] Written(Order order)
    {
        var writer = new ByteWriter(Limit);
        Order.Write(writer, order);
        return writer.Written.ToArray();
    }

    private static Order ReadOrder(ReadOnlySpan<byte> input)
    {
        var reader = new ByteReader(input);
        return Order.Read(ref reader);
    }

    private static void WriteByHand(ByteWriter writer, Order order)
    {
        writer.WriteByte(order.Lane);
        writer.WriteSByte(order.Shift);
        writer.WriteInt16(order.Floor);
        writer.WriteUInt16(order.Bench);
        writer.WriteInt32(order.Batch);
        writer.WriteUInt32(order.Serial);
        writer.WriteInt64(order.Quantity);
        writer.WriteUInt64(order.Stamp);
        writer.WriteBool(order.Rush);
        writer.WriteFixed64(order.Price);
        writer.WriteEntityId(order.Buyer);
        writer.WriteEntityId(order.Crate.Holder);
        writer.WriteInt64(order.Crate.Weight);
    }

    // Which member holds each byte of a written Order, and the byte that member starts at.
    private static (string What, int Start)[] MemberEachByteIsIn()
    {
        var members = new List<(string, int)>();
        var start = 0;
        foreach (var (what, size) in Members)
        {
            members.AddRange(Enumerable.Repeat((what, start), size));
            start += size;
        }

        return [.. members];
    }

    private static List<int> CutsNotRefusedInTheMemberTheyFallIn(byte[] written)
    {
        var memberOf = MemberEachByteIsIn();
        var notRefused = new List<int>();
        for (var cut = 0; cut < written.Length; cut++)
        {
            try
            {
                ReadOrder(written.AsSpan(0, cut));
                notRefused.Add(cut);
            }
            catch (ByteFormatException refusal)
                when (refusal.Offset == memberOf[cut].Start
                    && string.Equals(refusal.What, memberOf[cut].What, StringComparison.Ordinal))
            {
                // Refused in the member the cut falls in.
            }
        }

        return notRefused;
    }
}
