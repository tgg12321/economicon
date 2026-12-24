// SPDX-License-Identifier: AGPL-3.0-only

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

    /// <summary>Has a click on <paramref name="widget"/> give the command the file named on it.</summary>
    public void Gives(WidgetTree tree, int widget)
    {
        if (Given is { } name)
        {
            TheScreen(name).Gives(tree, widget, name);
        }
    }

    private ScreenBindings TheScreen(string name) =>
        Screen
        ?? throw new InvalidOperationException(
            $"This screen was built with no bindings, and one of its widgets is bound to '{name}'. "
            + "A screen whose file names a view model is built with the bindings of that view model.");
}
