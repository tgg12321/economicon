// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What a screen binds its widgets to: a view model the build wrote a by-name lookup into. Only what every
/// view model has is here. The reader of each kind of value is written only for the kinds that view model
/// actually holds, so a widget bound to a kind it has none of is a build error; a binding takes that reader
/// as a method of the view model it was written into.
/// </summary>
public interface IBoundView
{
    /// <summary>The view model's own name, for a message about a name or a kind a screen could not bind.</summary>
    public static abstract string BoundViewName { get; }

    /// <summary>Its bound properties' names in index order, comma-separated, for such a message.</summary>
    public static abstract string BoundPropertyNames { get; }

    /// <summary>Its bound commands' names in index order, comma-separated, for such a message.</summary>
    public static abstract string BoundCommandNames { get; }

    /// <summary>The index of the bound property called <paramref name="name"/>, or false and -1 for a name none has.</summary>
    public static abstract bool TryPropertyNamed(string name, out int index);

    /// <summary>The index of the bound command called <paramref name="name"/>, or false and -1 for a name none has.</summary>
    public static abstract bool TryCommandNamed(string name, out int index);

    /// <summary>The kind of value the bound property at <paramref name="index"/> holds.</summary>
    public static abstract BoundKind KindOf(int index);

    /// <summary>
    /// How many columns the bound property at <paramref name="index"/> holds a row of, or zero for a property
    /// that holds no rows. A content load reads it to check a table's written columns against the rows it is
    /// bound to, before any screen is built from them.
    /// </summary>
    public static abstract int ColumnsOf(int index);

    /// <summary>
    /// How often the bound property at <paramref name="index"/> has been set to a value other than the one it
    /// held. A binding writes into its widget when this moved, and leaves it alone when it did not.
    /// </summary>
    public int VersionOf(int index);
}
