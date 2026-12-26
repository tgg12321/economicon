// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The binding and the command a layout file wrote on one widget, handed to that widget's kind so the kind
/// can bind the state it keeps (<see cref="WidgetType.Bind"/>). The names are already resolved against the
/// screen's view model at load, and they are carried here rather than read from the def again, so a kind
/// binds what was checked and nothing else.
/// </summary>
/// <remarks>
/// A widget the file bound nothing to is left as it was built: every call here does nothing when the file
/// wrote no name for it, so a kind binds whatever it was written with without asking what that was.
/// </remarks>
public readonly record struct WidgetBinding
{
    /// <summary>What the screen binds through, or nothing for a screen built with no bindings at all.</summary>
    public required ScreenBindings? Screen { get; init; }

    /// <summary>The name of the view model property this widget shows, or nothing when it shows none.</summary>
    public required string? Shown { get; init; }

    /// <summary>The name of the command a click on this widget gives, or nothing when it gives none.</summary>
    public required string? Given { get; init; }

    /// <summary>The text the widget says by ID, or nothing when it says a run of its own or none.</summary>
    public required NamespacedId? Said { get; init; }

    /// <summary>
    /// Whether the widget is being built ahead of its bindings (<see cref="ScreenLibrary.Build"/>), where there
    /// is no view model to read whatever the file named.
    /// </summary>
    internal bool BuildingAhead { get; init; }

    /// <summary>
    /// Has <paramref name="widget"/> say the text the file named on it, in the language in use, and say it
    /// again whenever the screen is reworded. A file that named none leaves the widget as it was built.
    /// </summary>
    /// <exception cref="InvalidOperationException">The screen was built with no bindings at all.</exception>
    public void Says(TextWidget widget)
    {
        if (Said is not { } text)
        {
            return;
        }

        ThrowIfBuildingAhead();
        var screen = Screen
            ?? throw new InvalidOperationException(
                $"This screen was built with no bindings, and one of its widgets says text '{text}'. A "
                + "screen whose layout names a text by ID is written against a view model, and is built "
                + "with that view model's bindings and the library the wordings were loaded into.");
        screen.Says(widget, text);
    }

    /// <summary>Has <paramref name="widget"/> show the property the file bound to it.</summary>
    public void Shows(TextWidget widget)
    {
        if (Shown is { } name)
        {
            TheScreen(name).Shows(widget, name);
        }
    }

    /// <summary>Has <paramref name="widget"/> show the truth property the file bound to it.</summary>
    public void Shows(CheckboxWidget widget)
    {
        if (Shown is { } name)
        {
            TheScreen(name).Shows(widget, name);
        }
    }

    /// <summary>
    /// The rows of the list property the file bound to this widget, for a kind built over them
    /// (<see cref="WidgetType.StateFrom"/>) rather than given them afterwards: a table reads its columns off
    /// its source as it is made, so the source has to be there first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file bound no list property to this widget.</exception>
    public RowSource Rows() =>
        Shown is { } name
            ? TheScreen(name).RowsOf(name)
            : throw new InvalidOperationException(
                "This widget's kind shows rows and its file bound no list property to it, which a load "
                + "reports rather than lets through.");

    /// <summary>
    /// Has <paramref name="series"/> record the view model property called <paramref name="name"/>. The name
    /// is one the file wrote beside this widget's series rather than the one binding it shows, because a line
    /// chart draws several series and binds each of them by a name of its own.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="series"/> is null.</exception>
    public void Charts(ChartSeries series, string name)
    {
        ArgumentNullException.ThrowIfNull(series);
        TheScreen(name).Charts(series, name);
    }

    /// <summary>
    /// Has <paramref name="chart"/> stand one bar for each row of the list property the file bound to this
    /// widget, reading column <paramref name="column"/> of those rows and drawing the bars in
    /// <paramref name="colour"/>, or in the theme's colour where the file wrote none.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file bound no list property to this widget.</exception>
    public void Charts(BarChartWidget chart, int column, Rgba? colour)
    {
        if (Shown is not { } name)
        {
            throw new InvalidOperationException(
                "This widget's kind stands bars for rows and its file bound no list property to it, which a "
                + "load reports rather than lets through.");
        }

        TheScreen(name).Charts(chart, name, column, colour);
    }

    /// <summary>Has a click on <paramref name="widget"/> give the command the file named on it.</summary>
    public void Gives(WidgetTree tree, int widget)
    {
        if (Given is { } name)
        {
            TheScreen(name).Gives(tree, widget, name);
        }
    }

    private ScreenBindings TheScreen(string name)
    {
        ThrowIfBuildingAhead();
        return Screen
            ?? throw new InvalidOperationException(
                $"This screen was built with no bindings, and one of its widgets is bound to '{name}'. "
                + "A screen whose file names a view model is built with the bindings of that view model.");
    }

    private void ThrowIfBuildingAhead()
    {
        if (BuildingAhead)
        {
            throw new InvalidOperationException(
                $"A widget kind read its binding in {nameof(WidgetType.StateFrom)} and answers false to "
                + $"{nameof(WidgetType.StateReadsTheViewModel)}, so its state is made where there is no view model "
                + $"to read. Bind the state in {nameof(WidgetType.Bind)} instead, or answer true.");
        }
    }
}
