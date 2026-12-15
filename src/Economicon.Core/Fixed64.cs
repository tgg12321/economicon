// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A fixed-point number for prices, rates and ratios: 32 bits of whole number and 32 bits of fraction
/// (Q32.32), held as a <see cref="long"/> of 2⁻³² steps. Every result is the same bits on every machine, and
/// one that does not fit throws instead of wrapping.
/// </summary>
public readonly partial struct Fixed64 : IEquatable<Fixed64>, IComparable<Fixed64>
{
    // 2^32 steps to the whole number. The format's scale, so it names the step the raw value counts in.
    private const long RawOne = 1L << 32;

    private Fixed64(long raw) => Raw = raw;

    /// <summary>The value as its raw count of 2⁻³² steps.</summary>
    public long Raw { get; }

    public static Fixed64 Zero => default;

    public static Fixed64 One => FromRaw(RawOne);

    /// <summary>The smallest step between two values, 2⁻³².</summary>
    public static Fixed64 Epsilon => FromRaw(1);

    public static Fixed64 MinValue => FromRaw(long.MinValue);

    public static Fixed64 MaxValue => FromRaw(long.MaxValue);

    /// <summary>The value that counts <paramref name="raw"/> steps of 2⁻³².</summary>
    public static Fixed64 FromRaw(long raw) => new(raw);

    // Two values are equal and ordered exactly as their raw counts of steps are: the point sits in a fixed
    // place, so a value has one spelling and there is nothing to normalise before comparing.
    public bool Equals(Fixed64 other) => Raw == other.Raw;

    public int CompareTo(Fixed64 other) => Raw.CompareTo(other.Raw);

    public override bool Equals(object? obj) => obj is Fixed64 other && Equals(other);

    // Own the fold so runtime changes to long.GetHashCode cannot change the engine's hash values.
    public override int GetHashCode() => unchecked((int)Raw ^ (int)(Raw >> 32));

    public static bool operator ==(Fixed64 left, Fixed64 right) => left.Raw == right.Raw;

    public static bool operator !=(Fixed64 left, Fixed64 right) => left.Raw != right.Raw;

    public static bool operator <(Fixed64 left, Fixed64 right) => left.Raw < right.Raw;

    public static bool operator <=(Fixed64 left, Fixed64 right) => left.Raw <= right.Raw;

    public static bool operator >(Fixed64 left, Fixed64 right) => left.Raw > right.Raw;

    public static bool operator >=(Fixed64 left, Fixed64 right) => left.Raw >= right.Raw;
}
