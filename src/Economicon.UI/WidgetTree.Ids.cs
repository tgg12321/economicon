// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

public sealed partial class WidgetTree
{
    /// <summary>
    /// What separates the steps of the place in the tree a widget added without an ID is named by, and what
    /// such an ID starts with. A given ID may not start with it, so the two can never name the same widget.
    /// </summary>
    private const char Downwards = '/';

    /// <summary>The place of the widget every screen starts with, which nothing is above.</summary>
    private const string TheRootsPlace = "/";

    /// <summary>
    /// The ID a widget is named by inside this screen: the one the screen gave it when it was added, or, for
    /// a widget added without one, its place in the tree - which child it is of each widget down from the
    /// root, after a leading <c>/</c>, so that the root is <c>/</c> and the first child of the second child
    /// of the root is <c>/1/0</c>. A place is derived when it is asked for rather than kept, so a screen
    /// that names none of its widgets costs no strings while nobody reads it.
    /// </summary>
    public string IdOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _ids[widget] ?? ThePlaceOf(widget);
    }

    /// <summary>
    /// The widget an ID names, or <see cref="NoWidget"/> when this screen has no such widget. Both kinds of
    /// ID are answered: one the screen gave, and a place in the tree as <see cref="IdOf"/> writes it.
    /// </summary>
    public int WidgetOf(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return id.StartsWith(Downwards)
            ? TheWidgetAtThePlace(id)
            : _named.GetValueOrDefault(id, NoWidget);
    }

    /// <summary>
    /// How many characters <see cref="IdOf"/> would answer for a widget, so that a reader can take a run of
    /// its own buffer for the ID and have <see cref="WriteTheIdOf"/> fill it, rather than being handed a
    /// string the reader would then have to keep.
    /// </summary>
    internal int TheIdLengthOf(int widget)
    {
        if (_ids[widget] is { } given)
        {
            return given.Length;
        }

        var length = 0;
        for (var step = widget; step != Root; step = _widgets[step].Parent)
        {
            length += 1 + DigitsOf(step - _widgets[_widgets[step].Parent].FirstChild);
        }

        return length == 0 ? TheRootsPlace.Length : length;
    }

    /// <summary>
    /// Writes what <see cref="IdOf"/> would answer into a run exactly <see cref="TheIdLengthOf"/> long. A
    /// place is written back to front, because the walk that derives it goes up from the widget.
    /// </summary>
    internal void WriteTheIdOf(int widget, Span<char> into)
    {
        if (_ids[widget] is { } given)
        {
            given.CopyTo(into);
            return;
        }

        if (widget == Root)
        {
            TheRootsPlace.CopyTo(into);
            return;
        }

        var end = into.Length;
        for (var step = widget; step != Root; step = _widgets[step].Parent)
        {
            // A widget's children sit in one span, so which child a widget is, is how far it is from the
            // first.
            var child = step - _widgets[_widgets[step].Parent].FirstChild;
            var digits = DigitsOf(child);
            child.TryFormat(into.Slice(end - digits, digits), out _, provider: CultureInfo.InvariantCulture);
            end -= digits + 1;
            into[end] = Downwards;
        }
    }

    private static int DigitsOf(int child)
    {
        var digits = 1;
        for (var rest = child / 10; rest > 0; rest /= 10)
        {
            digits++;
        }

        return digits;
    }

    private string ThePlaceOf(int widget) =>
        string.Create(
            TheIdLengthOf(widget),
            (Tree: this, Widget: widget),
            static (into, of) => of.Tree.WriteTheIdOf(of.Widget, into));

    private int TheWidgetAtThePlace(string place)
    {
        if (place.Length == 1)
        {
            return Root;
        }

        var widget = Root;
        var rest = place.AsSpan(1);
        while (true)
        {
            var end = rest.IndexOf(Downwards);
            var step = end < 0 ? rest : rest[..end];
            if (!int.TryParse(step, NumberStyles.None, CultureInfo.InvariantCulture, out var child)
                || child >= _widgets[widget].ChildCount)
            {
                return NoWidget;
            }

            widget = _widgets[widget].FirstChild + child;
            if (end < 0)
            {
                return widget;
            }

            rest = rest[(end + 1)..];
        }
    }

    private void TakeTheId(int widget, string? id)
    {
        _ids[widget] = id;
        if (id is not null)
        {
            _named[id] = widget;
        }
    }

    private void ThrowIfNotAnId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException(
                "A widget's ID names it inside its screen, so it cannot be blank.", nameof(id));
        }

        if (id.StartsWith(Downwards))
        {
            throw new ArgumentException(
                $"'{id}' starts with '{Downwards}', which is how this screen writes the ID of a widget added "
                + "without one: its place in the tree. A given ID starts with something else.",
                nameof(id));
        }

        if (_named.TryGetValue(id, out var already))
        {
            throw new ArgumentException(
                $"Widget {already} of this screen is named '{id}' already, so widget {Count} cannot be added "
                + "under it: one ID names one widget of a screen.",
                nameof(id));
        }
    }
}
