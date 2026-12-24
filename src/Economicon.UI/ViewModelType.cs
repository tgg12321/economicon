// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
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

    /// <summary>
    /// The view model a pack declared in data (<see cref="ViewDef"/>), under the ID its screens name it by.
    /// It holds no lookup the build wrote and so binds nothing: it stands for a game's registration where
    /// there is no game, so a tool reading content checks the same names against what the pack says it reads.
    /// A registration of the same ID is the truth and is used instead wherever there is one.
    /// </summary>
    /// <param name="id">The <c>pack:name</c> the screens of the pack name this view model by.</param>
    /// <param name="names">Its values' names, in the order the pack declared them.</param>
    /// <param name="kinds">The kind each of those values holds, one per name.</param>
    /// <param name="columns">How many columns each holds a row of, one per name, zero for no rows.</param>
    /// <param name="commands">Its commands' names, in the order the pack declared them.</param>
    internal static ViewModelType Declared(
        NamespacedId id,
        ImmutableArray<string> names,
        ImmutableArray<BoundKind> kinds,
        ImmutableArray<int> columns,
        ImmutableArray<string> commands) =>
        new(
            id,
            id.ToString(),
            string.Join(", ", names),
            string.Join(", ", commands),
            (string name, out int property) => Found(names, name, out property),
            property => kinds[property],
            property => columns[property],
            (string name, out int command) => Found(commands, name, out command));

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

    // The by-name lookup of a declared view model, which is a walk of the names the pack wrote: the lists are
    // as long as one view model's members and are read at load and never on a frame. Ordinal, so the same
    // name resolves to the same index on every machine.
    private static bool Found(ImmutableArray<string> names, string name, out int at)
    {
        for (var index = 0; index < names.Length; index++)
        {
            if (string.Equals(names[index], name, StringComparison.Ordinal))
            {
                at = index;
                return true;
            }
        }

        at = -1;
        return false;
    }
}
