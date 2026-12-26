// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host showing a
// screen, as the rest of this folder is (src/DrivenHost/DrivenTicks.cs says why).

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.UI;

namespace Economicon.DrivenHost;

/// <summary>
/// What a client asked one of <see cref="ScreenControl"/>'s methods for, read off the request itself. An
/// argument the method does not take is refused by name: an agent that misspells one is told what was wrong
/// rather than given an answer to something it did not ask.
/// </summary>
/// <param name="Method">The method these were read for, which every refusal names.</param>
/// <param name="NamedWidget">The widget ID an input was asked for, or null where none was named.</param>
/// <param name="TypedText">The text to type, or null where none was named.</param>
/// <param name="WheelNotches">How far the wheel turned, or null where it was not named.</param>
/// <param name="SortedColumn">Which column to sort by, or null where it was not named.</param>
/// <param name="From">Which widget of the screen a read starts at.</param>
/// <param name="Limit">How many widgets a read may answer.</param>
/// <param name="FromRow">Which row of a widget whose content is rows a read starts at.</param>
/// <param name="RowLimit">How many rows of any one widget a read may answer.</param>
internal readonly record struct ScreenArguments(
    string Method,
    string? NamedWidget,
    string? TypedText,
    int? WheelNotches,
    int? SortedColumn,
    int From,
    int Limit,
    int FromRow,
    int RowLimit)
{
    /// <summary>
    /// The action a key fired, as <see cref="ScreenControl.Navigate"/> and <see cref="ScreenControl.Edit"/>
    /// were asked for it. Null for every other method: those two are the inputs that name no widget.
    /// </summary>
    public string? NamedAction { get; init; }

    /// <summary>The widget ID the input names, which every input method but navigation needs.</summary>
    public string Widget => NamedWidget ?? throw Needs("the widget to reach, named 'widget'");

    /// <summary>
    /// Which navigation action fired, which <see cref="ScreenControl.Navigate"/> needs. The engine's own
    /// actions and no others: a game's action is not navigation and reaches the game, not the screen.
    /// </summary>
    public NavigationAction Action =>
        TheActionNamed(NamedAction ?? throw Needs("the navigation action, named 'action'"));

    /// <summary>
    /// Which editing action fired, which <see cref="ScreenControl.Edit"/> needs: what a key bound to
    /// selecting, deleting or the clipboard does to the text a field holds.
    /// </summary>
    public EditAction Editing =>
        TheEditNamed(NamedAction ?? throw Needs("the editing action, named 'action'"));

    /// <summary>The text to type, which <see cref="ScreenControl.Type"/> needs.</summary>
    public string Text => TypedText ?? throw Needs("the text to type, named 'text'");

    /// <summary>How far the wheel turned, which <see cref="ScreenControl.Scroll"/> needs.</summary>
    public int Notches => WheelNotches ?? throw Needs("how far the wheel turned, named 'notches'");

    /// <summary>Which column to sort by, which <see cref="ScreenControl.Sort"/> needs.</summary>
    public int Column => SortedColumn ?? throw Needs("which column to sort by, named 'column'");

    /// <summary>Reads what the request asked <paramref name="method"/> for.</summary>
    /// <exception cref="InvalidOperationException">
    /// The request named an argument that method does not take, or gave one a value of the wrong kind.
    /// </exception>
    public static ScreenArguments Of(in ControlRequest request, string method) =>
        string.Equals(method, ScreenControl.Tree, StringComparison.Ordinal) ? OfARead(request, method)
        : string.Equals(method, ScreenControl.Navigate, StringComparison.Ordinal)
            || string.Equals(method, ScreenControl.Edit, StringComparison.Ordinal)
                ? OfAnAction(request, method)
                : OfAnInput(request, method);

    // Which action fired is the whole of what navigating and editing take: no widget, because which widget
    // answers one is the focus's business and never the client's (NavigationAction, EditAction).
    private static ScreenArguments OfAnAction(in ControlRequest request, string method)
    {
        string? action = null;
        if (AskedArguments.TryOpen(request, out var reader))
        {
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var named = reader.GetString()!;
                if (!reader.Read())
                {
                    break;
                }

                action = string.Equals(named, "action", StringComparison.Ordinal)
                    ? TextRead(ref reader, method, named)
                    : throw NotAnArgumentOf(method, named, "'action'");
            }
        }

        return new ScreenArguments(method, null, null, null, null, 0, 0, 0, 0) { NamedAction = action };
    }

    // The action an ID names, or a failure naming every action there is: an agent driving a screen it cannot
    // see has no other way to learn which words the keyboard answers to.
    private static NavigationAction TheActionNamed(string named)
    {
        var id = TheIdNamed(named, ScreenControl.Navigate, "a navigation action's ID");
        if (!NavigationActions.TryOf(id, out var action))
        {
            var every = Enum.GetValues<NavigationAction>().Select(one => NavigationActions.IdOf(one).ToString());
            throw new InvalidOperationException(
                $"'{named}' is no navigation action of this engine. It answers to: {string.Join(", ", every)}.");
        }

        return action;
    }

    // And the editing action an ID names, read the same way and refused with the same list.
    private static EditAction TheEditNamed(string named)
    {
        var id = TheIdNamed(named, ScreenControl.Edit, "an editing action's ID");
        if (!EditActions.TryOf(id, out var action))
        {
            var every = Enum.GetValues<EditAction>().Select(one => EditActions.IdOf(one).ToString());
            throw new InvalidOperationException(
                $"'{named}' is no editing action of this engine. It answers to: {string.Join(", ", every)}.");
        }

        return action;
    }

    private static NamespacedId TheIdNamed(string named, string method, string what) =>
        NamespacedId.ReasonItIsNotAnId(named) is { } malformed
            ? throw new InvalidOperationException(
                $"'{method}' takes 'action' as {what}, and '{named}' is not an ID at all: {malformed}")
            : new NamespacedId(named);

    // A read is paged exactly as every other bounded answer of this engine is, and every part of the page is
    // optional: a client that names none reads the first page of the screen with the rows each widget shows.
    private static ScreenArguments OfARead(in ControlRequest request, string method)
    {
        var read = new ScreenArguments(
            method,
            null,
            null,
            null,
            null,
            From: 0,
            Limit: ScreenCopy.DefaultLimit,
            FromRow: ScreenCopy.TheRowsOnShow,
            RowLimit: ScreenCopy.DefaultRowLimit);
        if (!AskedArguments.TryOpen(request, out var reader))
        {
            return read;
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var named = reader.GetString()!;
            if (!reader.Read())
            {
                break;
            }

            read = named switch
            {
                "from" => read with { From = Whole(ref reader, method, named) },
                "limit" => read with { Limit = Whole(ref reader, method, named) },
                "fromRow" => read with { FromRow = Whole(ref reader, method, named) },
                "rowLimit" => read with { RowLimit = Whole(ref reader, method, named) },
                _ => throw NotAnArgumentOf(method, named, "'from', 'limit', 'fromRow' and 'rowLimit'"),
            };
        }

        return read;
    }

    // Every input names the widget it reaches; two of them name one thing more. Which arguments a method
    // takes is checked here and not by the widget: a misspelled name must be refused even on a screen that
    // has no such widget either.
    private static ScreenArguments OfAnInput(in ControlRequest request, string method)
    {
        string? widget = null;
        string? text = null;
        int? notches = null;
        int? column = null;
        if (!AskedArguments.TryOpen(request, out var reader))
        {
            return new ScreenArguments(method, null, null, null, null, 0, 0, 0, 0);
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var named = reader.GetString()!;
            if (!reader.Read())
            {
                break;
            }

            if (string.Equals(named, "widget", StringComparison.Ordinal))
            {
                widget = TextRead(ref reader, method, named);
            }
            else if (TheSecondArgumentOf(method) is not { } second
                || !string.Equals(named, second, StringComparison.Ordinal))
            {
                throw NotAnArgumentOf(method, named, NamesTaken(method));
            }
            else if (string.Equals(second, "text", StringComparison.Ordinal))
            {
                text = TextRead(ref reader, method, named);
            }
            else if (string.Equals(second, "notches", StringComparison.Ordinal))
            {
                notches = Whole(ref reader, method, named);
            }
            else
            {
                column = Whole(ref reader, method, named);
            }
        }

        return new ScreenArguments(method, widget, text, notches, column, 0, 0, 0, 0);
    }

    /// <summary>The one argument beside the widget that <paramref name="method"/> takes, or null for none.</summary>
    private static string? TheSecondArgumentOf(string method) => method switch
    {
        ScreenControl.Type => "text",
        ScreenControl.Scroll => "notches",
        ScreenControl.Sort => "column",
        _ => null,
    };

    private static string NamesTaken(string method) =>
        TheSecondArgumentOf(method) is { } second ? $"'widget' and '{second}'" : "'widget'";

    private static string TextRead(ref Utf8JsonReader reader, string method, string named) =>
        reader.TokenType == JsonTokenType.String
            ? reader.GetString()!
            : throw new InvalidOperationException(
                $"'{method}' takes '{named}' as text, and this request gave it something else.");

    private static int Whole(ref Utf8JsonReader reader, string method, string named) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var whole)
            ? WholeThatFits(whole, named)
            : throw new InvalidOperationException(
                $"'{method}' takes '{named}' as a whole number, and this request gave it something else.");

    // A screen is counted in whole widgets, rows, notches and columns, so a number too big to be one of them
    // is refused rather than cut down to whatever its low bits are.
    private static int WholeThatFits(long whole, string named) =>
        whole is >= int.MinValue and <= int.MaxValue
            ? (int)whole
            : throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The '{0}' of this request is {1}, more than a screen can count.",
                    named,
                    whole));

    private static InvalidOperationException NotAnArgumentOf(string method, string named, string takes) =>
        new($"'{method}' takes no argument called '{named}'; it takes {takes}.");

    private InvalidOperationException Needs(string what) => new($"'{Method}' needs {what}.");
}
