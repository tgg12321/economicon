// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// The version of a pack, or of the game a pack says it works with: <c>major.minor.patch</c>, three
/// non-negative numbers. This is Semantic Versioning's version core (semver.org/spec/v2.0.0.html, the
/// <c>&lt;version core&gt;</c> production) and nothing else: no pre-release, no build metadata and no
/// leading zeroes, so one version has exactly one spelling and two versions that compare equal are the same
/// text.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PackVersion : IComparable<PackVersion>
{
    /// <summary>The largest number a part may hold: nine digits, so reading a part can never overflow.</summary>
    public const int MaxPart = 999_999_999;

    private const int MaxDigits = 9;

    /// <summary>Reads a version from its three parts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A part is negative or over <see cref="MaxPart"/>.</exception>
    public PackVersion(int major, int minor, int patch)
    {
        ThrowIfNotAPart(major);
        ThrowIfNotAPart(minor);
        ThrowIfNotAPart(patch);
        Major = major;
        Minor = minor;
        Patch = patch;
    }

    /// <summary>The first part: a change to it may break what a pack built against an earlier one expects.</summary>
    public int Major { get; }

    /// <summary>The second part.</summary>
    public int Minor { get; }

    /// <summary>The third part.</summary>
    public int Patch { get; }

    /// <summary>
    /// Reads a version from its text, <c>major.minor.patch</c>. Says whether the text is one rather than
    /// throwing, because the text usually comes from a pack a player shares.
    /// </summary>
    public static bool TryRead(string text, out PackVersion version)
    {
        ArgumentNullException.ThrowIfNull(text);

        version = default;
        var rest = text.AsSpan();
        if (!TryTakePart(ref rest, out var major)
            || !TryTakePart(ref rest, out var minor)
            || !TryReadPart(rest, out var patch))
        {
            return false;
        }

        version = new PackVersion(major, minor, patch);
        return true;
    }

    /// <summary>The version as <c>major.minor.patch</c>.</summary>
    public override string ToString() => FormattableString.Invariant($"{Major}.{Minor}.{Patch}");

    /// <summary>
    /// Where one version comes relative to another: major, then minor, then patch, each compared as a number
    /// (semver.org/spec/v2.0.0.html, clause 11), so 1.2.10 comes after 1.2.9.
    /// </summary>
    public int CompareTo(PackVersion other)
    {
        if (Major != other.Major)
        {
            return Major < other.Major ? -1 : 1;
        }

        if (Minor != other.Minor)
        {
            return Minor < other.Minor ? -1 : 1;
        }

        return Patch == other.Patch ? 0 : Patch < other.Patch ? -1 : 1;
    }

    public static bool operator <(PackVersion left, PackVersion right) => left.CompareTo(right) < 0;

    public static bool operator <=(PackVersion left, PackVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >(PackVersion left, PackVersion right) => left.CompareTo(right) > 0;

    public static bool operator >=(PackVersion left, PackVersion right) => left.CompareTo(right) >= 0;

    private static void ThrowIfNotAPart(int part)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(part);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(part, MaxPart);
    }

    private static bool TryTakePart(ref ReadOnlySpan<char> rest, out int part)
    {
        part = 0;
        var dot = rest.IndexOf('.');
        if (dot < 0)
        {
            return false;
        }

        var digits = rest[..dot];
        rest = rest[(dot + 1)..];
        return TryReadPart(digits, out part);
    }

    private static bool TryReadPart(ReadOnlySpan<char> digits, out int part)
    {
        part = 0;
        if (digits.Length == 0 || digits.Length > MaxDigits)
        {
            return false;
        }

        // Semver's <numeric identifier> allows "0" but no other number starting with one, so a version has
        // one spelling and 1.02.0 is not a quieter way of writing 1.2.0.
        if (digits.Length > 1 && digits[0] == '0')
        {
            return false;
        }

        var value = 0;
        foreach (var digit in digits)
        {
            if (!char.IsAsciiDigit(digit))
            {
                return false;
            }

            value = (value * 10) + (digit - '0');
        }

        part = value;
        return true;
    }
}
