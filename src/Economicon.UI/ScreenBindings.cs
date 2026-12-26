// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// What a screen built from a pack binds through: the <see cref="BoundValues{TView}"/> of the screen and the
/// view model's own readers, with the view model's type erased so a library that knows no view model type can
/// hand a widget to its kind to bind. Every call here is a call a screen written in code makes itself, so the
/// file-built path and the code-built path are one path.
/// </summary>
/// <remarks>
/// A reader is given for each kind of value the view model holds, and only for those: a view model with no
/// text property has no text reader to give, so a text binding against it cannot be wired up at all. A
/// binding the file wrote is already resolved against the same view model's names at load, so what arrives
/// here has been checked.
/// </remarks>
public sealed class ScreenBindings
{
    private readonly ViewModelType _view;
    private readonly Action<TextWidget, string>? _showsText;
    private readonly Action<CheckboxWidget, string>? _showsTruth;
    private readonly Action<WidgetTree, int, string>? _showsWhile;
    private readonly Func<string, RowSource>? _rowsOf;
    private readonly Action<WidgetTree, int, string>? _gives;
    private readonly Action<ChartSeries, string>? _chartsWhole;
    private readonly Action<ChartSeries, string>? _chartsFixedPoint;
    private readonly Action<BarChartWidget, string, int, Rgba?>? _chartsRows;
    private readonly Action<TextWidget, NamespacedId>? _says;
    private readonly Func<long, int> _refresh;
    private readonly Func<int> _reword;
    private readonly Func<WidgetTree, int, bool> _clicked;

    private ScreenBindings(
        ViewModelType view,
        Action<TextWidget, string>? showsText,
        Action<CheckboxWidget, string>? showsTruth,
        Action<WidgetTree, int, string>? showsWhile,
        Func<string, RowSource>? rowsOf,
        Action<WidgetTree, int, string>? gives,
        Action<ChartSeries, string>? chartsWhole,
        Action<ChartSeries, string>? chartsFixedPoint,
        Action<BarChartWidget, string, int, Rgba?>? chartsRows,
        Action<TextWidget, NamespacedId>? says,
        Func<long, int> refresh,
        Func<int> reword,
        Func<WidgetTree, int, bool> clicked)
    {
        _view = view;
        _showsText = showsText;
        _showsTruth = showsTruth;
        _showsWhile = showsWhile;
        _rowsOf = rowsOf;
        _gives = gives;
        _chartsWhole = chartsWhole;
        _chartsFixedPoint = chartsFixedPoint;
        _chartsRows = chartsRows;
        _says = says;
        _refresh = refresh;
        _reword = reword;
        _clicked = clicked;
    }

    /// <summary>The view model these bindings read, which is the one the screen's file names.</summary>
    public NamespacedId View => _view.Id;

    /// <summary>
    /// Writes into the widgets whose bound values have moved since the last refresh, and answers how many it
    /// wrote. This is <see cref="BoundValues{TView}.Refresh"/> with the view model's type erased, which is
    /// how a game refreshes a screen of a pack whose view model type it does not know: once a frame, before
    /// it draws. Allocates nothing.
    /// </summary>
    /// <param name="tick">
    /// The tick the values now held came from, which is what a bound chart records its points against.
    /// </param>
    public int Refresh(long tick) => _refresh(tick);

    /// <summary>
    /// Says every widget that names its text by ID again, in the language now in use, and answers how many
    /// were reworded. <see cref="BoundValues{TView}.Reword"/> with the view model's type erased, called by a
    /// game when the language or the look under this screen changed.
    /// </summary>
    public int Reword() => _reword();

    /// <summary>
    /// Gives the command bound to the widget a click landed on, and answers whether one was given.
    /// <see cref="BoundValues{TView}.Clicked"/> with the view model's type erased, so a press on a pack's own
    /// screen reaches that pack's command through the same call the game's own screens use. Allocates
    /// nothing.
    /// </summary>
    /// <param name="tree">The tree the screen is open in.</param>
    /// <param name="widget">
    /// The widget the click landed on, or <see cref="WidgetTree.NoWidget"/> for a frame none landed in.
    /// </param>
    public bool Clicked(WidgetTree tree, int widget) => _clicked(tree, widget);

    /// <summary>
    /// The bindings of a screen written against view model <typeparamref name="TView"/>: the values
    /// <paramref name="bound"/> keeps for it and the readers of the kinds that view model holds, each of
    /// which is a method of the view model itself (<c>view.Text</c>, <c>view.Truth</c>, <c>view.Rows</c>,
    /// <c>view.Give</c>, <c>view.Whole</c>, <c>view.FixedPoint</c>). <paramref name="texts"/> is the
    /// library the load's wordings went into, for a screen whose widgets name a text by ID.
    /// </summary>
    public static ScreenBindings Of<TView>(
        ViewModelType view,
        BoundValues<TView> bound,
        BoundText? text = null,
        BoundTruth? truth = null,
        BoundRows? rows = null,
        BoundCommand? gives = null,
        BoundWhole? whole = null,
        BoundFixedPoint? point = null,
        TextLibrary? texts = null)
        where TView : class, IBoundView
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(bound);
        return new ScreenBindings(
            view,
            text is null ? null : (widget, name) => bound.Shows(widget, name, text),
            truth is null ? null : (widget, name) => bound.Shows(widget, name, truth),
            truth is null ? null : (tree, widget, name) => bound.ShowsWhile(tree, widget, name, truth),
            rows is null ? null : name => bound.Rows(name, rows),
            gives is null ? null : (tree, widget, name) => bound.Gives(tree, widget, name, gives),
            whole is null ? null : (series, name) => bound.Charts(series, name, whole),
            point is null ? null : (series, name) => bound.Charts(series, name, point),
            rows is null
                ? null
                : (chart, name, column, colour) => bound.Charts(chart, name, column, colour, rows),
            texts is null ? null : (widget, text) => bound.Says(widget, texts, text),
            bound.Refresh,
            bound.Reword,
            bound.Clicked);
    }

    internal void Shows(TextWidget widget, string name) =>
        (_showsText ?? throw NoReader(name, "text")).Invoke(widget, name);

    internal void Shows(CheckboxWidget widget, string name) =>
        (_showsTruth ?? throw NoReader(name, "truth")).Invoke(widget, name);

    internal void ShowsWhile(WidgetTree tree, int widget, string name) =>
        (_showsWhile ?? throw NoReader(name, "truth")).Invoke(tree, widget, name);

    internal RowSource RowsOf(string name) =>
        (_rowsOf ?? throw NoReader(name, "rows")).Invoke(name);

    internal void Gives(WidgetTree tree, int widget, string name) =>
        (_gives ?? throw NoReader(name, "command")).Invoke(tree, widget, name);

    /// <summary>
    /// Has <paramref name="series"/> record the property called <paramref name="name"/>, through the reader
    /// of whichever of the two exact numbers the view model holds it as. The load already proved the name is
    /// one of the view model's and that it holds a number, so the kind is read here rather than asked for.
    /// </summary>
    internal void Charts(ChartSeries series, string name)
    {
        _view.TryPropertyNamed(name, out var property);
        var reader = _view.KindOf(property) == BoundKind.Whole ? _chartsWhole : _chartsFixedPoint;
        (reader ?? throw NoReader(name, "number")).Invoke(series, name);
    }

    /// <summary>
    /// Has <paramref name="chart"/> stand one bar for each row of the list property called
    /// <paramref name="name"/>, reading column <paramref name="column"/> of it.
    /// </summary>
    internal void Charts(BarChartWidget chart, string name, int column, Rgba? colour) =>
        (_chartsRows ?? throw NoReader(name, "rows")).Invoke(chart, name, column, colour);

    /// <summary>
    /// Has <paramref name="widget"/> say the text of <paramref name="text"/> in the language in use, and say
    /// it again whenever the screen is reworded. The load already proved a wording def of the load words it.
    /// </summary>
    internal void Says(TextWidget widget, NamespacedId text) =>
        (_says
            ?? throw new InvalidOperationException(
                $"This screen's layout has a widget say text '{text}' and was given no text library to read "
                + "the wording from: hand the library the load's wordings went into to ScreenBindings.Of."))
            .Invoke(widget, text);

    // The load already proved the view model has a member of that name and kind, so a missing reader is the
    // game's own wiring: whoever built these bindings left out the reader that member is read through.
    private static InvalidOperationException NoReader(string name, string reader) =>
        new($"This screen binds '{name}' and was given no {reader} reader to read it through: hand the "
            + $"view model's own {reader} reader to ScreenBindings.Of.");
}
