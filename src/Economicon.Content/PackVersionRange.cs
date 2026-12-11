// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// A range of pack versions, written in the bracket notation NuGet documents
/// (learn.microsoft.com/en-us/nuget/concepts/package-versioning, <em>Version ranges</em>): a square bracket
/// includes its bound, a round one excludes it, a missing bound is open, and <c>[1.2.3]</c> pins one version
/// exactly. A bare version is refused, because a minimum and an exact pin would read the same.
/// <para>
/// This is the one notation a pack writes versions in: the game versions a pack says it works with and the
/// versions of another pack a dependency says it needs are the same text read by this one reader, so a
/// modder learns it once and the two can never drift apart.
/// </para>
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PackVersionRange
{
    // The text it was read from, which is also what a fault shows the modder. Null in the default value, so
    // a range nobody read allows nothing rather than quietly allowing every version.
    private readonly string? _text;

    // What the brackets and the open sides work out to: a version is inside the range when it is one of
    // these or between them. Holding the bounds this way rather than as written, with a flag each for the
    // brackets, is what makes "no version could match" one comparison - a range nothing fits has its
    // smallest above its largest.
    private readonly PackVersion _smallest;
    private readonly PackVersion _largest;

    private PackVersionRange(string text, PackVersion smallest, PackVersion largest)
    {
        _text = text;
        _smallest = smallest;
        _largest = largest;
    }

    /// <summary>The largest version there is, which is how far an open high side reaches.</summary>
    private static PackVersion Largest { get; } =
        new(PackVersion.MaxPart, PackVersion.MaxPart, PackVersion.MaxPart);

    /// <summary>
    /// Reads a range from its text. Says whether the text is one rather than throwing, because the text
    /// comes from a pack a player shares. A range no version at all could match is refused here, so a pack
    /// can never declare one and then be refused by every game that loads it.
    /// </summary>
    public static bool TryRead(string text, out PackVersionRange range)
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

        if (!TrySmallestAllowed(low, lowestIncluded, out var smallest)
            || !TryLargestAllowed(high, highestIncluded, out var largest)
            || smallest > largest)
        {
            return false;
        }

        range = new PackVersionRange(text, smallest, largest);
        return true;
    }

    /// <summary>Whether a game running <paramref name="version"/> is one this pack says it works with.</summary>
    public bool Allows(PackVersion version) =>
        _text is not null && version >= _smallest && version <= _largest;

    /// <summary>The range as the text it was read from, which is what a fault shows the modder.</summary>
    public override string ToString() => _text ?? "";

    private static bool OpensARange(char character) => character is '[' or '(';

    private static bool ClosesARange(char character) => character is ']' or ')';

    // One version and no comma pins it exactly, which only square brackets can say: NuGet's own table lists
    // the round-bracket form as invalid.
    private static bool TryPin(
        string text, ReadOnlySpan<char> inside, bool lowestIncluded, bool highestIncluded, out PackVersionRange range)
    {
        range = default;
        if (!lowestIncluded || !highestIncluded || !PackVersion.TryRead(inside.ToString(), out var pinned))
        {
            return false;
        }

        range = new PackVersionRange(text, pinned, pinned);
        return true;
    }

    // An absent bound is open, and an open bound cannot be included in anything, so the bracket beside it
    // must be the round one. A version's parts are whole numbers, so an excluded bound rules out every
    // version up to and including itself and the range starts at the next version there is - which is why
    // '(1.0.0,1.0.1)' holds nothing at all although its bounds differ.
    private static bool TrySmallestAllowed(ReadOnlySpan<char> text, bool included, out PackVersion smallest)
    {
        smallest = default;
        if (text.Length == 0)
        {
            return !included;
        }

        if (!PackVersion.TryRead(text.ToString(), out var bound))
        {
            return false;
        }

        if (included)
        {
            smallest = bound;
            return true;
        }

        return TryAfter(bound, out smallest);
    }

    private static bool TryLargestAllowed(ReadOnlySpan<char> text, bool included, out PackVersion largest)
    {
        largest = Largest;
        if (text.Length == 0)
        {
            return !included;
        }

        if (!PackVersion.TryRead(text.ToString(), out var bound))
        {
            return false;
        }

        if (included)
        {
            largest = bound;
            return true;
        }

        return TryBefore(bound, out largest);
    }

    // The version just above this one, with none in between: the patch goes up by one unless it is already
    // as large as a part may be, when the minor does and the patch starts again, and so on.
    private static bool TryAfter(PackVersion version, out PackVersion after)
    {
        after = default;
        if (version.Patch < PackVersion.MaxPart)
        {
            after = new PackVersion(version.Major, version.Minor, version.Patch + 1);
        }
        else if (version.Minor < PackVersion.MaxPart)
        {
            after = new PackVersion(version.Major, version.Minor + 1, 0);
        }
        else if (version.Major < PackVersion.MaxPart)
        {
            after = new PackVersion(version.Major + 1, 0, 0);
        }
        else
        {
            return false;
        }

        return true;
    }

    // The version just below this one, with none in between.
    private static bool TryBefore(PackVersion version, out PackVersion before)
    {
        before = default;
        if (version.Patch > 0)
        {
            before = new PackVersion(version.Major, version.Minor, version.Patch - 1);
        }
        else if (version.Minor > 0)
        {
            before = new PackVersion(version.Major, version.Minor - 1, PackVersion.MaxPart);
        }
        else if (version.Major > 0)
        {
            before = new PackVersion(version.Major - 1, PackVersion.MaxPart, PackVersion.MaxPart);
        }
        else
        {
            return false;
        }

        return true;
    }
}
