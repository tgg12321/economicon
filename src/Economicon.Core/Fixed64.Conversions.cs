// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Core;

public readonly partial struct Fixed64
{
    /// <summary>The whole number <paramref name="value"/>, exactly.</summary>
    public static implicit operator Fixed64(int value) => FromRaw((long)value << 32);

    /// <summary>The whole number <paramref name="value"/>, exactly.</summary>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is outside the whole numbers a <see cref="Fixed64"/> holds.
    /// </exception>
    public static explicit operator Fixed64(long value)
    {
        // Q32.32 leaves 32 bits for the whole number, sign included, so the whole numbers it holds are exactly
        // the ints - which is why the conversion in from int needs no check at all.
        if (value < int.MinValue || value > int.MaxValue)
        {
            ThrowOutsideTheRange(value);
        }

        return FromRaw(value << 32);
    }

    [DoesNotReturn]
    private static void ThrowOutsideTheRange(long value)
    {
        // Invariant, so the message reads the same wherever it is thrown.
        var range = FormattableString.Invariant($"{int.MinValue} to {int.MaxValue}");
        throw new OverflowException(FormattableString.Invariant(
            $"Fixed64 conversion from long overflowed: {value} is outside {range}, the whole numbers it holds."));
    }
}
