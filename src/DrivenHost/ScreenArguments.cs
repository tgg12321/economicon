// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host showing a
// screen, as the rest of this folder is (src/DrivenHost/DrivenTicks.cs says why).

using System.Globalization;
using System.Text.Json;
using Economicon.Session;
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
    long? WheelNotches,
    long? SortedColumn,
    int From,
    int Limit,
    int FromRow,
    int RowLimit)
{
    /// <summary>The widget ID the input names, which every input method needs.</summary>
    public string Widget => NamedWidget ?? throw Needs("the widget to reach, named 'widget'");

    /// <summary>The text to type, which <see cref="ScreenControl.Type"/> needs.</summary>
    public string Text => TypedText ?? throw Needs("the text to type, named 'text'");

    /// <summary>How far the wheel turned, which <see cref="ScreenControl.Scroll"/> needs.</summary>
    public int Notches =>
        WholeThatFits(WheelNotches ?? throw Needs("how far the wheel turned, named 'notches'"), "notches");

    /// <summary>Which column to sort by, which <see cref="ScreenControl.Sort"/> needs.</summary>
    public int Column =>
        WholeThatFits(SortedColumn ?? throw Needs("which column to sort by, named 'column'"), "column");

    /// <summary>Reads what the request asked <paramref name="method"/> for.</summary>
    /// <exception cref="InvalidOperationException">
    /// The request named an argument that method does not take, or gave one a value of the wrong kind.
    /// </exception>
    public static ScreenArguments Of(in ControlRequest request, string method) =>
        string.Equals(method, ScreenControl.Tree, StringComparison.Ordinal)
            ? OfARead(request, method)
            : OfAnInput(request, method);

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
        if (!HostControl.TryOpenTheArguments(request, out var reader))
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
        long? notches = null;
        long? column = null;
        if (!HostControl.TryOpenTheArguments(request, out var reader))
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
