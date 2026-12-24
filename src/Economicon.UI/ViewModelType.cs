// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// One view model a layout file may bind a screen to, reachable without its type. The by-name lookup the
/// build writes into a view model is static (<see cref="IBoundView"/>), so a content load, which knows no view
/// model type at all, reads it through one of these: a game registers one per view model in a
/// <see cref="ViewModelTypes"/> and a screen names it by ID (<see cref="ScreenDef.View"/>). That is what lets
/// a load say a binding names nothing before a frame is drawn, rather than a screen opening blank.
/// </summary>
/// <remarks>
/// Nothing here runs on a frame: a name is resolved to an index at load and the index stands for it from then
/// on, which is what <see cref="BoundValues{TView}"/> does with the same lookup for a screen written in code.
/// </remarks>
public sealed class ViewModelType
{
    private readonly PropertyNamed _property;
    private readonly KindHeld _kindOf;
    private readonly ColumnsHeld _columnsOf;
    private readonly CommandNamed _command;

    private ViewModelType(
        NamespacedId id,
        string viewName,
        string propertyNames,
        string commandNames,
        PropertyNamed property,
        KindHeld kindOf,
        ColumnsHeld columnsOf,
        CommandNamed command)
    {
        Id = id;
        ViewName = viewName;
        PropertyNames = propertyNames;
        CommandNames = commandNames;
        _property = property;
        _kindOf = kindOf;
        _columnsOf = columnsOf;
        _command = command;
    }

    // The four static lookups of one view model, as seams a non-generic type can hold: an out parameter
    // keeps the resolution one call, as the generated lookup is, and a kind is read from the index it gave.
    private delegate bool PropertyNamed(string name, out int property);

    private delegate bool CommandNamed(string name, out int command);

    private delegate BoundKind KindHeld(int property);

    private delegate int ColumnsHeld(int property);

    /// <summary>The ID a layout file names this view model by.</summary>
    public NamespacedId Id { get; }

    /// <summary>The view model's own name, for a message about a name or a kind a screen could not bind.</summary>
    internal string ViewName { get; }

    /// <summary>Its bound properties' names in index order, comma-separated, for such a message.</summary>
    internal string PropertyNames { get; }

    /// <summary>Its bound commands' names in index order, comma-separated, for such a message.</summary>
    internal string CommandNames { get; }

    /// <summary>
    /// View model <typeparamref name="TView"/>'s lookup, under the ID layout files name it by. One of these
    /// per view model, made where the game starts; it holds no view model instance, so a tool checking content
    /// without running a game reads the same lookup a running game binds through.
    /// </summary>
    public static ViewModelType Of<TView>(NamespacedId id)
        where TView : class, IBoundView =>
        new(
            id,
            TView.BoundViewName,
            TView.BoundPropertyNames,
            TView.BoundCommandNames,
            (string name, out int property) => TView.TryPropertyNamed(name, out property),
            property => TView.KindOf(property),
            property => TView.ColumnsOf(property),
            (string name, out int command) => TView.TryCommandNamed(name, out command));

    /// <summary>The index of the bound property called <paramref name="name"/>, or false for a name it has none of.</summary>
    internal bool TryPropertyNamed(string name, out int property) => _property(name, out property);

    /// <summary>The index of the bound command called <paramref name="name"/>, or false for a name it has none of.</summary>
    internal bool TryCommandNamed(string name, out int command) => _command(name, out command);

    /// <summary>The kind of value the bound property at <paramref name="property"/> holds.</summary>
    internal BoundKind KindOf(int property) => _kindOf(property);

    /// <summary>
    /// How many columns the bound property at <paramref name="property"/> holds a row of, which a table's
    /// written columns are checked against; zero for a property holding no rows.
    /// </summary>
    internal int ColumnsOf(int property) => _columnsOf(property);
}
