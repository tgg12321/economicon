// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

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
    private readonly Action<TextWidget, string>? _showsText;
    private readonly Action<CheckboxWidget, string>? _showsTruth;
    private readonly Func<string, RowSource>? _rowsOf;
    private readonly Action<WidgetTree, int, string>? _gives;

    private ScreenBindings(
        NamespacedId view,
        Action<TextWidget, string>? showsText,
        Action<CheckboxWidget, string>? showsTruth,
        Func<string, RowSource>? rowsOf,
        Action<WidgetTree, int, string>? gives)
    {
        View = view;
        _showsText = showsText;
        _showsTruth = showsTruth;
        _rowsOf = rowsOf;
        _gives = gives;
    }

    /// <summary>The view model these bindings read, which is the one the screen's file names.</summary>
    public NamespacedId View { get; }

    /// <summary>
    /// The bindings of a screen written against view model <typeparamref name="TView"/>: the values
    /// <paramref name="bound"/> keeps for it and the readers of the kinds that view model holds, each of
    /// which is a method of the view model itself (<c>view.Text</c>, <c>view.Truth</c>, <c>view.Rows</c>,
    /// <c>view.Give</c>).
    /// </summary>
    public static ScreenBindings Of<TView>(
        ViewModelType view,
        BoundValues<TView> bound,
        BoundText? text = null,
        BoundTruth? truth = null,
        BoundRows? rows = null,
        BoundCommand? gives = null)
        where TView : class, IBoundView
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(bound);
        return new ScreenBindings(
            view.Id,
            text is null ? null : (widget, name) => bound.Shows(widget, name, text),
            truth is null ? null : (widget, name) => bound.Shows(widget, name, truth),
            rows is null ? null : name => bound.Rows(name, rows),
            gives is null ? null : (tree, widget, name) => bound.Gives(tree, widget, name, gives));
    }

    internal void Shows(TextWidget widget, string name) =>
        (_showsText ?? throw NoReader(name, "text")).Invoke(widget, name);

    internal void Shows(CheckboxWidget widget, string name) =>
        (_showsTruth ?? throw NoReader(name, "truth")).Invoke(widget, name);

    internal RowSource RowsOf(string name) =>
        (_rowsOf ?? throw NoReader(name, "rows")).Invoke(name);

    internal void Gives(WidgetTree tree, int widget, string name) =>
        (_gives ?? throw NoReader(name, "command")).Invoke(tree, widget, name);

    // The load already proved the view model has a member of that name and kind, so a missing reader is the
    // game's own wiring: whoever built these bindings left out the reader that member is read through.
    private static InvalidOperationException NoReader(string name, string reader) =>
        new($"This screen binds '{name}' and was given no {reader} reader to read it through: hand the "
            + $"view model's own {reader} reader to ScreenBindings.Of.");
}
