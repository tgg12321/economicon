// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// Which value of a world's state something names: the <c>pack:name</c> of a store, a row of it, and a field
/// of that row, written <c>pack:name/row/field</c>. A table store's fields are numbered from 0 in the order
/// its module registered its columns, as a field image names one (<c>GridStoreImage</c>). One form names
/// state for every verb that reads it, and <c>m2-queries-watches</c> grows it into the query form
/// (progress.md, T3).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct StateSelector(NamespacedId Store, int Row, int Field)
{
    /// <summary>The form a selector is written in, which a refusal quotes back.</summary>
    public const string Form = "pack:name/row/field";

    private const char Separator = '/';
    private const int PartsOfASelector = 3;

    /// <summary>
    /// Why <paramref name="text"/> is not a selector, naming the part of it that is wrong, or null when it
    /// is one - and then <paramref name="selector"/> is the state it names.
    /// </summary>
    public static string? ReasonItIsNotASelector(string text, out StateSelector selector)
    {
        ArgumentNullException.ThrowIfNull(text);

        selector = default;
        var parts = text.Split(Separator, StringSplitOptions.None);
        if (parts.Length != PartsOfASelector)
        {
            return FormattableString.Invariant(
                $"it is in {parts.Length} parts and a selector is in {PartsOfASelector}, '{Form}'");
        }

        if (NamespacedId.ReasonItIsNotAnId(parts[0]) is { } reason)
        {
            return $"its store '{parts[0]}' must be a 'pack:name' ID: {reason}";
        }

        if (!AWholeNumberFromZero(parts[1], out var row))
        {
            return $"its row '{parts[1]}' must be a whole number from 0";
        }

        if (!AWholeNumberFromZero(parts[2], out var field))
        {
            return $"its field '{parts[2]}' must be a whole number from 0";
        }

        selector = new StateSelector(new NamespacedId(parts[0]), row, field);
        return null;
    }

    /// <summary>The selector as the text it is written in, which is what a report carries.</summary>
    public override string ToString() => FormattableString.Invariant($"{Store}{Separator}{Row}{Separator}{Field}");

    // NumberStyles.None: digits alone, so no sign, no space and no separator passes for a row or a field.
    private static bool AWholeNumberFromZero(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
