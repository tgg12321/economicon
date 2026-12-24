// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One field of what a widget's kind reports about it, as a reader of a <see cref="ScreenCopy"/> takes it:
/// the name the kind gave it and the value behind it. A borrowed view into the copy's own buffers, so it is
/// good only while that copy stands.
/// </summary>
public readonly ref struct ReportedField
{
    internal ReportedField(ReadOnlySpan<char> name, ReportedFieldKind kind, ReadOnlySpan<char> text, long whole)
    {
        Name = name;
        Kind = kind;
        Text = text;
        Whole = whole;
    }

    /// <summary>What the kind calls this field, which is what the screen's JSON names it.</summary>
    public ReadOnlySpan<char> Name { get; }

    /// <summary>Which form holds this field's value: <see cref="Text"/> or <see cref="Whole"/>.</summary>
    public ReportedFieldKind Kind { get; }

    /// <summary>The characters of a <see cref="ReportedFieldKind.Text"/> field, and nothing for the rest.</summary>
    public ReadOnlySpan<char> Text { get; }

    /// <summary>The number of a <see cref="ReportedFieldKind.Whole"/> field, and 0 or 1 for a truth.</summary>
    public long Whole { get; }

    /// <summary>Whether a <see cref="ReportedFieldKind.Truth"/> field is true.</summary>
    public bool Truth => Whole != 0;
}
