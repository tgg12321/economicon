// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Economicon.Core;

public static partial class DMath
{
    // The scale the part of the mantissa past its table entry is counted in. Divided by its entry that part
    // is under 2⁻⁶, so six bits of the word are spare and 69 fraction bits fit where 63 would be the limit
    // for the mantissa itself.
    private const int BeyondTheEntryFractionBits = 69;

    // The scale the series' coefficients and its running value are counted in. The value is a logarithm
    // divided by its own argument, which is at most one, so one bit above the point is enough and 62 are
    // left below it in a signed word - signed because the series' terms alternate.
    private const int RatioFractionBits = 62;

    // The scale the table of logarithms is held at. Its rounding, half a step of 2⁻⁶⁴, is the largest single
    // term of this function's error and the reason the series has ten terms and not more
    // (work/m1-fixed-math/progress.md, T13).
    private const int EntryFractionBits = 64;

    /// <summary>
    /// The natural logarithm of <paramref name="value"/>, within one unit of the last place (2⁻³²) of the
    /// true result and exact at one. The value it rounds sits within 2⁻⁶⁴ of the true logarithm, so the
    /// answer is the nearest <see cref="Fixed64"/> unless the true logarithm lies nearer than that to
    /// exactly midway between two of them, where it may be the other neighbour. Over the 100,000 inputs
    /// measured in <c>DMathAccuracyTests</c> it is the nearest value every time; the measurements are in
    /// work/m1-fixed-math/progress.md, T13.
    /// </summary>
    /// <remarks>
    /// No logarithm a <see cref="Fixed64"/> can have leaves the range one can hold: the smallest value's is
    /// -22.18 and the largest value's is 21.49. So this is the one approximated function here that cannot
    /// overflow, and the only input it refuses is one with no real logarithm at all.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is zero or negative, which has no real logarithm.
    /// </exception>
    public static Fixed64 Log(Fixed64 value)
    {
        if (!TryLog(value, out var logarithm))
        {
            ThrowLogOutsideItsDomain(nameof(value));
        }

        return logarithm;
    }

    /// <summary>
    /// <see cref="Log"/> for a caller that may not throw: false, and a logarithm of zero, where that one
    /// throws.
    /// </summary>
    public static bool TryLog(Fixed64 value, out Fixed64 logarithm)
    {
        if (value.Raw <= 0)
        {
            logarithm = Fixed64.Zero;
            return false;
        }

        logarithm = Fixed64.FromRaw(StepsOfTheLogarithm(LogarithmOf(value.Raw)));
        return true;
    }

    /// <summary>
    /// The natural logarithm of the value whose raw count of 2⁻³² steps is <paramref name="raw"/>, counted
    /// in 2⁻⁹⁶ steps and so 33 bits finer than the answer <see cref="Log"/> rounds it to: the shared half of
    /// <see cref="Log"/> and <see cref="Pow"/>. <see cref="Pow"/> multiplies it by an exponent of up to 2³¹
    /// before raising e to it, which is why those 33 bits are kept rather than rounded away here
    /// (work/m1-fixed-math/questions.md, A26).
    /// </summary>
    /// <remarks><paramref name="raw"/> has to be above zero; both callers check first.</remarks>
    private static Int128 LogarithmOf(long raw)
    {
        // The value as a mantissa in [1, 2) and a power of two: the mantissa's logarithm plus that many
        // logarithms of two. Taking out the power of two is a shift, and it leaves a mantissa one table
        // lookup and one short series wide.
        var leadingBit = 63 - BitOperations.LeadingZeroCount((ulong)raw);
        var mantissa = (ulong)raw << (MantissaFractionBits - leadingBit);
        var powerOfTwo = leadingBit - FractionBits;

        // The mantissa splits once more: a whole number of 64ths, whose logarithm is a table entry, and what
        // is left past that entry. The mantissa's own whole one is above the six bits taken here, which is
        // what subtracting it leaves behind.
        var sixtyFourths = (int)(mantissa >> (MantissaFractionBits - SixtyFourthBits)) - (1 << SixtyFourthBits);
        var entry = MantissaOne | ((ulong)sixtyFourths << (MantissaFractionBits - SixtyFourthBits));

        // a times (1 + d) has the logarithm of a plus the logarithm of 1 + d, so the two add where Exp's two
        // multiply. The division by the entry that turns the leftover into d is a multiplication by its
        // reciprocal: a 128-bit divide costs far more than the table's 512 bytes.
        var beyondTheEntry = RoundedProduct(
            mantissa - entry,
            ReciprocalsOfSixtyFourths[sixtyFourths],
            (2 * MantissaFractionBits) - BeyondTheEntryFractionBits);

        return ((Int128)LogarithmsOfSixtyFourths[sixtyFourths]
                << (LogarithmFractionBits - EntryFractionBits))
            + LogarithmOfOnePlus(beyondTheEntry)
            + (powerOfTwo * (Int128)new UInt128(LogarithmOfTwoHigh, LogarithmOfTwoLow));
    }

    /// <summary>
    /// The natural logarithm of one plus <paramref name="beyondTheEntry"/>, counted in 2⁻⁹⁶ steps: the
    /// Taylor series of the logarithm in Horner's form, run over the logarithm divided by its own argument
    /// so that the argument multiplies back in once at the end.
    /// </summary>
    /// <remarks>
    /// Ten terms is what the argument's size asks for. It is under 2⁻⁶, so the eleventh term is under
    /// 2⁻⁶⁹·⁴ - an absolute error, not a share of the answer - well below the table's own rounding at 2⁻⁶⁵,
    /// and a twelfth was measured to move the error not at all; with nine the series would be the largest
    /// term of the error instead of the table, at 2⁻⁶³·³ (work/m1-fixed-math/progress.md, T13).
    /// </remarks>
    private static Int128 LogarithmOfOnePlus(ulong beyondTheEntry)
    {
        var reciprocals = AlternatingReciprocals;
        var ratio = reciprocals[^1];
        for (var term = reciprocals.Length - 2; term >= 0; term--)
        {
            ratio = reciprocals[term]
                + SignedRoundedProduct(beyondTheEntry, ratio, BeyondTheEntryFractionBits);
        }

        // The product carries both scales, 2⁻⁶⁹ and 2⁻⁶², which the shift brings back to the 2⁻⁹⁶ the whole
        // logarithm is summed at.
        const int shift = BeyondTheEntryFractionBits + RatioFractionBits - LogarithmFractionBits;

        return (((Int128)beyondTheEntry * ratio) + (Int128.One << (shift - 1))) >> shift;
    }

    /// <summary>
    /// The 2⁻³² steps of a logarithm counted in 2⁻⁹⁶ steps, rounded to the nearest step with one exactly
    /// midway going to the even neighbour (goal.md, Decisions already made). Every logarithm a
    /// <see cref="Fixed64"/> can have fits, so there is nothing here to check.
    /// </summary>
    private static long StepsOfTheLogarithm(Int128 logarithm)
    {
        const int shift = LogarithmFractionBits - FractionBits;

        // An arithmetic shift floors, so what is dropped is never negative and one comparison decides both
        // signs, as the conversions out to a long do over 2⁻³² steps.
        var steps = logarithm >> shift;
        var dropped = (UInt128)(logarithm - (steps << shift));
        var half = UInt128.One << (shift - 1);

        if (dropped > half || (dropped == half && ((long)steps & 1) != 0))
        {
            steps++;
        }

        return (long)steps;
    }

    /// <summary>
    /// The product of a count of 2⁻⁶⁹ steps and a signed count of 2⁻⁶² steps, rounded back to the second of
    /// those scales. Named apart from the unsigned <see cref="RoundedProduct"/> rather than overloading it:
    /// the two differ only in the second argument's signedness, so an overload would be chosen silently by
    /// the type of a local, and reading a negative term as an unsigned one would be a vast error with no
    /// compiler word. A shift of a negative value floors, so the half step added here is what rounds it.
    /// </summary>
    private static long SignedRoundedProduct(ulong left, long right, int shift) =>
        (long)((((Int128)left * right) + (Int128.One << (shift - 1))) >> shift);

    /// <summary>
    /// One over each whole number of 64ths from one up to just under two, at 2⁻⁶³: what the part of the
    /// mantissa past its table entry is divided by. The first is one over one, which is the whole word.
    /// </summary>
    /// <remarks>
    /// Read once per call and never written, which is why a field holds it rather than a
    /// <see cref="ReadOnlySpan{T}"/> property: for a span of <see cref="ulong"/> the compiler hands out a
    /// fresh array on every call, which the allocation test caught on Exp's two tables. The field is an
    /// <see cref="ImmutableArray{T}"/> because a static array's elements can be changed through it, which
    /// ECON0102 reports: this one is a constant, and the wrapper is what says so.
    /// </remarks>
    private static readonly ImmutableArray<ulong> ReciprocalsOfSixtyFourths =
    [
        0x8000000000000000, 0x7E07E07E07E07E08, 0x7C1F07C1F07C1F08,
        0x7A44C6AFC2DD9CA8, 0x7878787878787878, 0x76B981DAE6076B98,
        0x7507507507507507, 0x73615A240E6C2B45, 0x71C71C71C71C71C7,
        0x70381C0E070381C1, 0x6EB3E45306EB3E45, 0x6D3A06D3A06D3A07,
        0x6BCA1AF286BCA1AF, 0x6A63BD81A98EF607, 0x6906906906906907,
        0x67B23A5440CF6475, 0x6666666666666666, 0x6522C3F35BA78195,
        0x63E7063E7063E706, 0x62B2E43DAFCEA68E, 0x6186186186186186,
        0x6060606060606060, 0x5F417D05F417D05F, 0x5E293205E293205E,
        0x5D1745D1745D1746, 0x5C0B81702E05C0B8, 0x5B05B05B05B05B06,
        0x5A05A05A05A05A06, 0x590B21642C8590B2, 0x5816058160581606,
        0x572620AE4C415C99, 0x563B48C20563B48C, 0x5555555555555555,
        0x54741FAB8BE05474, 0x5397829CBC14E5E1, 0x52BF5A814AFD6A05,
        0x51EB851EB851EB85, 0x511BE1958B67EBB9, 0x5050505050505050,
        0x4F88B2F392A409F1, 0x4EC4EC4EC4EC4EC5, 0x4E04E04E04E04E05,
        0x4D4873ECADE304D5, 0x4C8F8D28AC42FD9C, 0x4BDA12F684BDA12F,
        0x4B27ED3604B27ED3, 0x4A7904A7904A7905, 0x49CD42E2049CD42E,
        0x4924924924924925, 0x487EDE0487EDE048, 0x47DC11F7047DC11F,
        0x473C1AB68A0473C2, 0x469EE58469EE5847, 0x4604604604604604,
        0x456C797DD49C3411, 0x44D72044D72044D7, 0x4444444444444444,
        0x43B3D5AF9A723F79, 0x4325C53EF368EB04, 0x429A0429A0429A04,
        0x4210842108421084, 0x4189374BC6A7EF9E, 0x4104104104104104,
        0x4081020408102041,
    ];

    /// <summary>
    /// The natural logarithm of each whole number of 64ths from one up to just under two, at 2⁻⁶⁴. Each is
    /// the true value rounded half to even over exact integers, and <c>DMathLogTests</c> holds all 64 to the
    /// reference at the arguments where the table is the whole answer. A field, and an
    /// <see cref="ImmutableArray{T}"/>, for the same reasons as above.
    /// </summary>
    private static readonly ImmutableArray<ulong> LogarithmsOfSixtyFourths =
    [
        0x0000000000000000, 0x03F815161F807C7A, 0x07E0A6C39E0CC013,
        0x0BBA2C7B196E7E23, 0x0F85186008B15331, 0x1341D7961BD1D093,
        0x16F0D28AE56B4B9C, 0x1A926D3A4AD56365, 0x1E27076E2AF2E5EA,
        0x21AEFCF9A11CB2CD, 0x252AA5F03FEA4698, 0x289A56D996FA3CD0,
        0x2BFE60E14F27A791, 0x2F57120421B21238, 0x32A4B539E8AD68ED,
        0x35E7929D017FE5B2, 0x391FEF8F35344358, 0x3C4E0EDC55E5CBD4,
        0x3F7230DABC7C551B, 0x428C9389CE438D7E, 0x459D72AEAE98380E,
        0x48A507EF3DE59689, 0x4BA38AEB8474C271, 0x4E993155A517A71D,
        0x51862F08717B09F4, 0x546AB61CB7E0B427, 0x5746F6FD60272942,
        0x5A1B207A6C52BB11, 0x5CE75FDAEF401A74, 0x5FABE0EE0ABF0D93,
        0x6268CE1B05096AD7, 0x651E5070845BEAE9, 0x67CC8FB2FE612FCB,
        0x6A73B26A68212635, 0x6D13DDEF323D8A33, 0x6FAD36769C6DEFDE,
        0x723FDF1E6A6886B1, 0x74CBF9F803AF5587, 0x7751A813071282FC,
        0x79D109875A1E1F8E, 0x7C4A3D7EBC1BB2CD, 0x7EBD623DE3CC7B67,
        0x812A952D2E87F635, 0x8391F2E0E6FA0273, 0x85F39721295415B5,
        0x884F9CF16A64B7EF, 0x8AA61E97A6AF4D4C, 0x8CF735A33E4B7663,
        0x8F42FAF3820681EF, 0x918986BDF5FA1417, 0x93CAF0944D88D75C,
        0x96074F6A24745DCC, 0x983EB99A7885F0FE, 0x9A7144ECE70E98B7,
        0x9C9F069AB150CD4E, 0x9EC813538AB7D520, 0xA0EC7F4233957323,
        0xA30C5E10E2F613E8, 0xA527C2ED81F5D811, 0xA73EC08DBADD84E6,
        0xA9516932DE2D5774, 0xAB5FCEAD9F9CCA09, 0xAD6A0261ACF967D9,
        0xAF70154920B3AB87,
    ];

    /// <summary>
    /// One over each of the first ten whole numbers, at 2⁻⁶², with the sign the series gives it: the
    /// coefficients of <see cref="LogarithmOfOnePlus"/> in order, so the first is one over one. A field,
    /// and an <see cref="ImmutableArray{T}"/>, for the same reasons as above.
    /// </summary>
    private static readonly ImmutableArray<long> AlternatingReciprocals =
    [
        4611686018427387904L, -2305843009213693952L, 1537228672809129301L,
        -1152921504606846976L, 922337203685477581L, -768614336404564651L,
        658812288346769701L, -576460752303423488L, 512409557603043100L,
        -461168601842738790L,
    ];

    // The parameter name is passed in rather than written here, as DMath's other guards do it: the name an
    // ArgumentOutOfRangeException carries has to be a parameter of the method that throws it.
    [DoesNotReturn]
    private static void ThrowLogOutsideItsDomain(string parameter) =>
        throw new ArgumentOutOfRangeException(
            parameter,
            "DMath Log is defined above zero: zero and negative values have no real logarithm.");
}
