// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// The game versions a pack says it works with, written in the bracket notation NuGet documents
/// (learn.microsoft.com/en-us/nuget/concepts/package-versioning, <em>Version ranges</em>): a square bracket
/// includes its bound, a round one excludes it, a missing bound is open, and <c>[1.2.3]</c> pins one version
/// exactly. A bare version is refused, because a minimum and an exact pin would read the same.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct GameVersionRange
{
    // The text it was read from, which is also what a fault shows the modder. Null in the default value, so
    // a range nobody read allows nothing rather than quietly allowing every version.
    private readonly string? _text;
    private readonly PackVersion _lowest;
    private readonly PackVersion _highest;
    private readonly bool _hasLowest;
    private readonly bool _hasHighest;
    private readonly bool _lowestIncluded;
    private readonly bool _highestIncluded;

    private GameVersionRange(
        string text,
        PackVersion lowest,
        bool hasLowest,
        bool lowestIncluded,
        PackVersion highest,
        bool hasHighest,
        bool highestIncluded)
    {
        _text = text;
        _lowest = lowest;
        _hasLowest = hasLowest;
        _lowestIncluded = lowestIncluded;
        _highest = highest;
        _hasHighest = hasHighest;
        _highestIncluded = highestIncluded;
    }

    /// <summary>
    /// Reads a range from its text. Says whether the text is one rather than throwing, because the text
    /// comes from a pack a player shares. A range no version at all could match is refused here, so a pack
    /// can never declare one and then be refused by every game that loads it.
    /// </summary>
    public static bool TryRead(string text, out GameVersionRange range)
    {
        ArgumentNullException.ThrowIfNull(text);

        range = default;
        if (text.Length < 3 || !OpensARange(text[0]) || !ClosesARange(text[^1]))
        {
            return false;
        }

        var lowestIncluded = text[0] == '[';
        var highestIncluded = text[^1] == ']';
        var inside = text.AsSpan(1, text.Length - 2);
        var comma = inside.IndexOf(',');
        if (comma < 0)
        {
            return TryPin(text, inside, lowestIncluded, highestIncluded, out range);
        }

        var low = inside[..comma];
        var high = inside[(comma + 1)..];
        if (high.IndexOf(',') >= 0)
        {
            return false;
        }

        if (!TryBound(low, lowestIncluded, out var lowest, out var hasLowest)
            || !TryBound(high, highestIncluded, out var highest, out var hasHighest))
        {
            return false;
        }

        if (hasLowest && hasHighest && !AnyVersionFitsBetween(lowest, lowestIncluded, highest, highestIncluded))
        {
            return false;
        }

        range = new GameVersionRange(
            text, lowest, hasLowest, lowestIncluded, highest, hasHighest, highestIncluded);
        return true;
    }

    /// <summary>Whether a game running <paramref name="version"/> is one this pack says it works with.</summary>
    public bool Allows(PackVersion version)
    {
        if (_text is null)
        {
            return false;
        }

        if (_hasLowest && (_lowestIncluded ? version < _lowest : version <= _lowest))
        {
            return false;
        }

        return !_hasHighest || (_highestIncluded ? version <= _highest : version < _highest);
    }

    /// <summary>The range as the text it was read from, which is what a fault shows the modder.</summary>
    public override string ToString() => _text ?? "";

    private static bool OpensARange(char character) => character is '[' or '(';

    private static bool ClosesARange(char character) => character is ']' or ')';

    // One version and no comma pins it exactly, which only square brackets can say: NuGet's own table lists
    // the round-bracket form as invalid.
    private static bool TryPin(
        string text, ReadOnlySpan<char> inside, bool lowestIncluded, bool highestIncluded, out GameVersionRange range)
    {
        range = default;
        if (!lowestIncluded || !highestIncluded || !PackVersion.TryRead(inside.ToString(), out var pinned))
        {
            return false;
        }

        range = new GameVersionRange(text, pinned, true, true, pinned, true, true);
        return true;
    }

    // An absent bound is open, and an open bound cannot be included in anything, so the bracket beside it
    // must be the round one.
    private static bool TryBound(ReadOnlySpan<char> text, bool included, out PackVersion bound, out bool has)
    {
        bound = default;
        has = text.Length > 0;
        return has ? PackVersion.TryRead(text.ToString(), out bound) : !included;
    }

    private static bool AnyVersionFitsBetween(
        PackVersion lowest, bool lowestIncluded, PackVersion highest, bool highestIncluded)
    {
        var order = lowest.CompareTo(highest);
        return order < 0 || (order == 0 && lowestIncluded && highestIncluded);
    }
}
