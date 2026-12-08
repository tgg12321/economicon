// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Core;

/// <summary>
/// The stable identity of anything a pack brings - a system, a metric, a benchmark scenario, later a def:
/// <c>pack:name</c>, one colon with lowercase ASCII letters, digits, <c>_</c>, <c>-</c> and <c>.</c> on each
/// side. The engine and every mod name their parts the same way, so one pack's names can never collide with
/// another's.
/// </summary>
public readonly struct NamespacedId : IEquatable<NamespacedId>
{
    /// <summary>The most characters an ID's text holds, its colon included.</summary>
    public const int MaxLength = 128;

    private readonly string? _text;
    private readonly string? _pack;
    private readonly string? _name;

    /// <summary>Reads an ID from its text, <c>pack:name</c>.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="text"/> is not <c>pack:name</c>: no colon, more than one colon, an empty pack, an empty
    /// name, a character the rule forbids, or longer than <see cref="MaxLength"/>.
    /// </exception>
    public NamespacedId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var colon = ColonOfAnId(text);
        _text = text;
        _pack = text[..colon];
        _name = text[(colon + 1)..];
    }

    /// <summary>The pack the thing comes from: the text before the colon.</summary>
    public string Pack => _pack ?? "";

    /// <summary>The thing's name within its pack: the text after the colon.</summary>
    public string Name => _name ?? "";

    /// <summary>The ID as the text it was read from, <c>pack:name</c>.</summary>
    public override string ToString() => _text ?? "";

    // Ordinal, so two IDs are equal exactly when their texts are the same bytes: a name is an identity, never
    // something to compare by a language's rules.
    public bool Equals(NamespacedId other) => string.Equals(_text, other._text, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is NamespacedId other && Equals(other);

    public override int GetHashCode() => string.GetHashCode(_text, StringComparison.Ordinal);

    public static bool operator ==(NamespacedId left, NamespacedId right) => left.Equals(right);

    public static bool operator !=(NamespacedId left, NamespacedId right) => !left.Equals(right);

    /// <summary>Where the one colon of a legal ID sits, having checked that the text is one.</summary>
    private static int ColonOfAnId(string text)
    {
        if (text.Length > MaxLength)
        {
            ThrowNotAnId(text, FormattableString.Invariant(
                $"it is {text.Length} characters, over the limit of {MaxLength}"));
        }

        var colon = text.IndexOf(':');
        if (colon < 0)
        {
            ThrowNotAnId(text, "it has no colon");
        }

        if (text.IndexOf(':', colon + 1) >= 0)
        {
            ThrowNotAnId(text, "it has more than one colon");
        }

        if (colon == 0)
        {
            ThrowNotAnId(text, "its pack, before the colon, is empty");
        }

        if (colon == text.Length - 1)
        {
            ThrowNotAnId(text, "its name, after the colon, is empty");
        }

        ThrowOnAForbiddenCharacter(text, colon);
        return colon;
    }

    private static void ThrowOnAForbiddenCharacter(string text, int colon)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (i == colon || char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '_' or '-' or '.')
            {
                continue;
            }

            ThrowNotAnId(text, FormattableString.Invariant(
                $"'{c}' at {i} is not allowed; only lowercase ASCII letters, digits, '_', '-' and '.' are"));
        }
    }

    [DoesNotReturn]
    private static void ThrowNotAnId(string text, string reason) =>
        throw new ArgumentException($"Namespaced ID '{text}' must be 'pack:name': {reason}.", nameof(text));
}
