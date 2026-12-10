// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The stable identity of anything a pack brings - a system, a metric, a benchmark scenario, later a def:
/// <c>pack:name</c>, one colon with lowercase ASCII letters, digits, <c>_</c>, <c>-</c> and <c>.</c> on each
/// side. The engine and every mod name their parts the same way, so one pack's names can never collide with
/// another's.
/// </summary>
public readonly struct NamespacedId : IEquatable<NamespacedId>, IComparable<NamespacedId>
{
    /// <summary>The most characters an ID's text holds, its colon included.</summary>
    public const int MaxLength = 128;

    /// <summary>
    /// The most characters a pack ID holds. Tighter than <see cref="MaxLength"/> on purpose, so that a pack
    /// whose ID is as long as it may be still leaves room for a name worth having after the colon. Forty-eight
    /// is past every mod name the largest mod ecosystem's own portal accepts (Factorio's limit is 49
    /// characters, lua-api.factorio.com/latest/auxiliary/mod-structure.html), and leaves 79 for a name.
    /// </summary>
    public const int MaxPackIdLength = 48;

    // FNV-1a, 64-bit, from draft-eastlake-fnv-21 (published as RFC 9923), section 5.
    private const ulong FnvOffsetBasis = 0xCBF2_9CE4_8422_2325;
    private const ulong FnvPrime = 0x0000_0100_0000_01B3;

    // Moremur, Pelle Evensen's 2019 mixer, the strongest of the Murmur3-shaped finalizers he measured.
    private const ulong MoremurFirstMultiplier = 0x3C79_AC49_2BA7_B653;
    private const ulong MoremurSecondMultiplier = 0x1C69_B3F7_4AC4_AE35;

    private readonly string? _text;
    private readonly string? _pack;
    private readonly string? _name;
    private readonly ulong _key;

    /// <summary>Reads an ID from its text, <c>pack:name</c>.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="text"/> is not <c>pack:name</c>: no colon, more than one colon, an empty pack, an empty
    /// name, a character the rule forbids, or longer than <see cref="MaxLength"/>.
    /// </exception>
    public NamespacedId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var reason = ReasonItIsNotAnId(text);
        if (reason is not null)
        {
            throw new ArgumentException($"Namespaced ID '{text}' must be 'pack:name': {reason}.", nameof(text));
        }

        var colon = text.IndexOf(':');
        _text = text;
        _pack = text[..colon];
        _name = text[(colon + 1)..];
        _key = KeyOf(text);
    }

    /// <summary>The pack the thing comes from: the text before the colon.</summary>
    public string Pack => _pack ?? "";

    /// <summary>The thing's name within its pack: the text after the colon.</summary>
    public string Name => _name ?? "";

    /// <summary>
    /// The ID as one 64-bit number, the same in every process and on every machine, so a random stream can be
    /// keyed by a system's identity and a tick never touches the text. The default value's key is 0.
    /// </summary>
    public ulong Key => _key;

    /// <summary>The ID as the text it was read from, <c>pack:name</c>.</summary>
    public override string ToString() => _text ?? "";

    // Ordinal, so two IDs are equal exactly when their texts are the same bytes: a name is an identity, never
    // something to compare by a language's rules.
    public bool Equals(NamespacedId other) => string.Equals(_text, other._text, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is NamespacedId other && Equals(other);

    /// <summary>
    /// Where one ID comes in the one order the engine has for them: byte by byte over the whole text, the
    /// colon included. The schedule breaks ties between systems by it (design section 4.4), so it may not
    /// depend on a language's rules or on which machine asks.
    /// </summary>
    public int CompareTo(NamespacedId other) => string.CompareOrdinal(_text, other._text);

    // The runtime salts its string hash per process, so an ID's hash code would differ between two runs and a
    // set of IDs would iterate in a different order in each. The key is the same number everywhere.
    public override int GetHashCode() => unchecked((int)(_key ^ (_key >> 32)));

    public static bool operator ==(NamespacedId left, NamespacedId right) => left.Equals(right);

    public static bool operator !=(NamespacedId left, NamespacedId right) => !left.Equals(right);

    public static bool operator <(NamespacedId left, NamespacedId right) => left.CompareTo(right) < 0;

    public static bool operator <=(NamespacedId left, NamespacedId right) => left.CompareTo(right) <= 0;

    public static bool operator >(NamespacedId left, NamespacedId right) => left.CompareTo(right) > 0;

    public static bool operator >=(NamespacedId left, NamespacedId right) => left.CompareTo(right) >= 0;

    /// <summary>
    /// The ID's 64-bit key: FNV-1a over the text's bytes, which the rule keeps to ASCII, then Moremur to
    /// spread the result over all 64 bits. FNV alone would not do: its lowest bit is the exclusive-or of the
    /// lowest bits of every byte (draft-eastlake-fnv-21, section 7.1), so two names a character apart would
    /// share most of their key. The constants and the reasoning are in work/m1-rng-ids/progress.md (T3).
    /// </summary>
    private static ulong KeyOf(string text)
    {
        // Mixing modulo 2^64: here the wrap is the arithmetic, not a quantity that could overflow.
        unchecked
        {
            var hash = FnvOffsetBasis;
            foreach (var c in text)
            {
                hash = (hash ^ c) * FnvPrime;
            }

            hash ^= hash >> 27;
            hash *= MoremurFirstMultiplier;
            hash ^= hash >> 33;
            hash *= MoremurSecondMultiplier;
            return hash ^ (hash >> 27);
        }
    }

    /// <summary>
    /// Why <paramref name="text"/> is not a pack ID - the part before the colon, which is what a pack's
    /// manifest declares itself by - as a phrase to put after a subject of the caller's own
    /// (<c>Pack ID 'My Mod' is not one: ' ' at 2 is not allowed...</c>), or null when it is one. Exactly the
    /// character rule <see cref="ReasonItIsNotAnId"/> applies to that part, so a pack ID this accepts can
    /// always stand before the colon of a real ID; the length it allows is <see cref="MaxPackIdLength"/>,
    /// which is tighter so a name fits too.
    /// </summary>
    public static string? ReasonItIsNotAPackId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 0)
        {
            return "it is empty";
        }

        if (text.Length > MaxPackIdLength)
        {
            return FormattableString.Invariant(
                $"it is {text.Length} characters, over the limit of {MaxPackIdLength}");
        }

        // No colon to skip: a pack ID is one part on its own, so a colon in it is a character like any other
        // the rule forbids.
        return ReasonACharacterIsForbidden(text, colon: -1);
    }

    /// <summary>
    /// Why <paramref name="text"/> is not an ID, as a phrase to put after a subject of the caller's own
    /// (<c>Benchmark scenario 'x' must be named 'pack:name': it has no colon</c>), or null when it is one.
    /// Every name the engine or a mod gives a part follows this one rule, and each says what is wrong with
    /// the name its own caller chose rather than only that it is wrong. External data names IDs as text - a
    /// scenario file today, a replay, a save and a pack's defs later - and a refusal has to say which part of
    /// the text is wrong, which is why this is public rather than a reason only the engine's own callers read.
    /// </summary>
    /// <remarks>
    /// Characters rather than a string, so a reader that has an ID in a buffer of its own - the content
    /// loader checking the references of 20,000 defs, say - can check it without making a string first
    /// (work/m3-defs-binding/progress.md, T10). A string is one of these, so every caller reads the same.
    /// </remarks>
    public static string? ReasonItIsNotAnId(ReadOnlySpan<char> text)
    {
        if (text.Length > MaxLength)
        {
            return FormattableString.Invariant($"it is {text.Length} characters, over the limit of {MaxLength}");
        }

        var colon = text.IndexOf(':');
        if (colon < 0)
        {
            return "it has no colon";
        }

        if (text[(colon + 1)..].Contains(':'))
        {
            return "it has more than one colon";
        }

        if (colon == 0)
        {
            return "its pack, before the colon, is empty";
        }

        if (colon == text.Length - 1)
        {
            return "its name, after the colon, is empty";
        }

        return ReasonACharacterIsForbidden(text, colon);
    }

    private static string? ReasonACharacterIsForbidden(ReadOnlySpan<char> text, int colon)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (i == colon || char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '_' or '-' or '.')
            {
                continue;
            }

            return FormattableString.Invariant(
                $"'{c}' at {i} is not allowed; only lowercase ASCII letters, digits, '_', '-' and '.' are");
        }

        return null;
    }
}
