// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What a widget kind writes its own state into while a screen is being copied: the fields an agent reads
/// that widget by, each under a name of the kind's own
/// (<see cref="WidgetType.WriteState"/>). A mod's kind reports through this exactly as the engine's kinds do.
///
/// <para>
/// A kind writes nothing but what it already holds: the names are its own constants and the text is a run of
/// the widget's own state, so reporting a screen's state allocates nothing. A kind with nothing to report
/// writes no field and its widget carries none.
/// </para>
/// </summary>
public sealed class ReportedState
{
    private readonly ScreenCopy _copy;

    internal ReportedState(ScreenCopy copy) => _copy = copy;

    /// <summary>Reports <paramref name="name"/> as a run of text, such as a property a widget is bound to.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// This widget's kind has reported more than <see cref="ScreenCopy.MostFieldsAKindReports"/> fields.
    /// </exception>
    public void Write(string name, ReadOnlySpan<char> text) =>
        _copy.TakeAField(name, ReportedFieldKind.Text, text, whole: 0);

    /// <summary>Reports <paramref name="name"/> as a whole number, such as which row is picked.</summary>
    /// <inheritdoc cref="Write(string, ReadOnlySpan{char})"/>
    public void Write(string name, long whole) =>
        _copy.TakeAField(name, ReportedFieldKind.Whole, default, whole);

    /// <summary>Reports <paramref name="name"/> as a yes or no, such as whether a button is pressed.</summary>
    /// <inheritdoc cref="Write(string, ReadOnlySpan{char})"/>
    public void Write(string name, bool truth) =>
        _copy.TakeAField(name, ReportedFieldKind.Truth, default, truth ? 1 : 0);
}
