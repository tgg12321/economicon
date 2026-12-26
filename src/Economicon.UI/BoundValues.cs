// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The widgets of one screen bound to a view model's properties by name. A screen binds once, at setup: the
/// name is resolved to an index there and then, and the kind it holds is checked against the kind the widget
/// shows, so a screen that names a value wrongly says so before a frame is drawn. Every frame afterwards it
/// is asked to refresh, and writes into a widget only where its property's version moved, so a frame in which
/// nothing was published leaves every bound widget as it was and the tree lays none of them out again.
/// </summary>
/// <remarks>
/// The reader of each kind comes in as a method of the view model (<c>view.Text</c>, <c>view.Truth</c>,
/// <c>view.Rows</c>): a view model holding no property of a kind has no reader of it, so binding a widget to
/// a kind it could never hold does not compile.
/// <para>
/// One of these serves one building of one screen. It keeps every widget bound through it, so a screen built
/// again, in a tree of its own or in the same one, is bound through a new one and the old one is let go with
/// the old widgets: bound through the old one too, both screens' widgets would be kept and refreshed every
/// frame.
/// </para>
/// </remarks>
public sealed partial class BoundValues<TView>
    where TView : class, IBoundView
{
    private readonly TView _view;
    private ShownText[] _texts = [];
    private int _textCount;
    private ShownTruth[] _truths = [];
    private int _truthCount;
    private ShownWidget[] _showings = [];
    private int _showingCount;
    private GivenCommand[] _commands = [];
    private int _commandCount;

    public BoundValues(TView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        _view = view;
    }

    /// <summary>
    /// Has <paramref name="widget"/> show the text property called <paramref name="name"/>, starting with
    /// what it holds now.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no text property of that name.</exception>
    public void Shows(TextWidget widget, string name, BoundText text)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(text);
        var index = PropertyOf(name, BoundKind.Text, "a text widget");
        Room(ref _texts, _textCount);
        _texts[_textCount++] = new ShownText(widget, text, index, _view.VersionOf(index));
        widget.BoundTo = name;
        widget.Text = text(index);
    }

    /// <summary>
    /// Has <paramref name="widget"/> show the truth property called <paramref name="name"/>, starting with
    /// what it holds now.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no truth property of that name.</exception>
    public void Shows(CheckboxWidget widget, string name, BoundTruth truth)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(truth);
        var index = PropertyOf(name, BoundKind.Truth, "a checkbox");
        Room(ref _truths, _truthCount);
        _truths[_truthCount++] = new ShownTruth(widget, truth, index, _view.VersionOf(index));
        widget.BoundTo = name;
        widget.Checked = truth(index);
    }

    /// <summary>
    /// Has the screen show <paramref name="widget"/> only while the truth property called
    /// <paramref name="name"/> is true, starting with what it holds now: a widget that reading hides takes no
    /// space in the container it sits in, is not drawn, and takes neither a click nor the keyboard
    /// (<see cref="WidgetTree.IsShown"/>). Any kind may be shown this way, a container included, so a line and
    /// the button beside it are hidden together by hiding the container that holds them. The widget is held as
    /// a handle, so whatever took its index after a rebuild is not shown or hidden in its place.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no truth property of that name.</exception>
    public void ShowsWhile(WidgetTree tree, int widget, string name, BoundTruth truth)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(truth);
        var index = PropertyOf(name, BoundKind.Truth, "a widget on the screen while a reading says so");
        Room(ref _showings, _showingCount);
        _showings[_showingCount++] =
            new ShownWidget(tree, tree.HandleOf(widget), truth, index, _view.VersionOf(index));
        tree.ShowOrHide(widget, truth(index));
    }

    /// <summary>
    /// The rows of the list property called <paramref name="name"/>, for a table or a list built over them.
    /// Nothing is refreshed for these: the rows report their own changes to whatever reads them.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no list property of that name.</exception>
    public RowSource Rows(string name, BoundRows rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows(PropertyOf(name, BoundKind.Rows, "a table or a list"));
    }

    /// <summary>
    /// Has a click on <paramref name="widget"/> give the command called <paramref name="name"/>. The widget
    /// is held as a handle, so a click on whatever took its index after a rebuild gives nothing.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no command of that name.</exception>
    public void Gives(WidgetTree tree, int widget, string name, BoundCommand give)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(give);
        if (!TView.TryCommandNamed(name, out var index))
        {
            throw NoneCalled(name, "command", TView.BoundCommandNames);
        }

        Room(ref _commands, _commandCount);
        _commands[_commandCount++] = new GivenCommand(tree, tree.HandleOf(widget), give, index);
        // Only a button reports what it submits, and a command bound to another kind is left as it was
        // rather than refused: binding is not what says which kinds a click reaches.
        if (tree.StateIfItHolds<ButtonWidget>(widget) is { } button)
        {
            button.Submits = name;
        }
    }

    /// <summary>
    /// Gives the command bound to the widget a click landed on, and answers whether one was given. A screen
    /// hands over what reporting the pointer answered, including <see cref="WidgetTree.NoWidget"/> for a
    /// frame no click landed in. Allocates nothing.
    /// </summary>
    public bool Clicked(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (widget == WidgetTree.NoWidget)
        {
            return false;
        }

        for (var given = 0; given < _commandCount; given++)
        {
            ref var bound = ref _commands[given];

            // A handle is one tree's: another tree numbers its widgets from the start too, so the same handle
            // is some widget of its own there.
            if (!ReferenceEquals(tree, bound.Tree) || tree.WidgetOf(bound.Widget) != widget)
            {
                continue;
            }

            bound.Give(bound.Index);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Writes the value of every bound property whose version moved into its widget, and answers how many
    /// widgets it wrote into. A widget it left alone is not stale, so the next layout skips it. Allocates
    /// nothing.
    /// </summary>
    /// <param name="tick">
    /// The tick of the publication this frame is drawing, which is where a charted series puts the point it
    /// records. A frame drawing a publication the charts already hold records none, and so does -1, the tick
    /// before the world has published once. Widgets that are not charts pay it no attention.
    /// </param>
    public int Refresh(long tick) =>
        RefreshedTexts()
        + RefreshedTruths()
        + RefreshedShowings()
        + RefilledTexts()
        + AppendedPoints(tick)
        + ShownBarCharts();

    private int RefreshedTexts()
    {
        var written = 0;
        for (var shown = 0; shown < _textCount; shown++)
        {
            ref var bound = ref _texts[shown];
            var version = _view.VersionOf(bound.Index);
            if (version == bound.Version)
            {
                continue;
            }

            bound.Version = version;
            bound.Widget.Text = bound.Read(bound.Index);
            written++;
        }

        return written;
    }

    private int RefreshedTruths()
    {
        var written = 0;
        for (var shown = 0; shown < _truthCount; shown++)
        {
            ref var bound = ref _truths[shown];
            var version = _view.VersionOf(bound.Index);
            if (version == bound.Version)
            {
                continue;
            }

            bound.Version = version;
            bound.Widget.Checked = bound.Read(bound.Index);
            written++;
        }

        return written;
    }

    private int RefreshedShowings()
    {
        var written = 0;
        for (var shown = 0; shown < _showingCount; shown++)
        {
            ref var bound = ref _showings[shown];
            var version = _view.VersionOf(bound.Index);
            if (version == bound.Version)
            {
                continue;
            }

            bound.Version = version;

            // A handle is one tree's, and a rebuild gives the index to another widget: a reading that moved
            // while the widget it showed is gone shows and hides nothing.
            var widget = bound.Tree.WidgetOf(bound.Widget);
            if (widget != WidgetTree.NoWidget)
            {
                bound.Tree.ShowOrHide(widget, bound.Read(bound.Index));
            }

            written++;
        }

        return written;
    }

    // The name is resolved once, here, and the index stands for it from then on. Both refusals name the view
    // model, because a screen binds several and the name alone would not say which one turned it down.
    private static int PropertyOf(string name, BoundKind shown, string widget)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!TView.TryPropertyNamed(name, out var index))
        {
            throw NoneCalled(name, "property", TView.BoundPropertyNames);
        }

        var holds = TView.KindOf(index);
        if (holds != shown)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "View model {0}'s bound property {1} holds {2}, and {3} shows {4}.",
                    TView.BoundViewName,
                    name,
                    holds,
                    widget,
                    shown),
                nameof(name));
        }

        return index;
    }

    // Both refusals name the view model, because a screen binds several and the name alone would not say
    // which one turned it down, and the names it does have, because that is what the author is looking for.
    private static ArgumentException NoneCalled(string name, string member, string names) =>
        new(
            string.Format(
                CultureInfo.InvariantCulture,
                "View model {0} has no bound {1} called {2}. It has {3}.",
                TView.BoundViewName,
                member,
                name,
                names.Length == 0 ? "none" : names),
            nameof(name));

    // Binding happens at setup, never in a frame, so the array is grown then rather than sized by a caller.
    private static void Room<TBound>(ref TBound[] bound, int count)
    {
        if (bound.Length == count)
        {
            Array.Resize(ref bound, count == 0 ? 4 : count * 2);
        }
    }

    private struct ShownText(TextWidget widget, BoundText read, int index, int version)
    {
        internal readonly TextWidget Widget = widget;
        internal readonly BoundText Read = read;
        internal readonly int Index = index;
        internal int Version = version;
    }

    private readonly struct GivenCommand(WidgetTree tree, WidgetHandle widget, BoundCommand give, int index)
    {
        internal readonly WidgetTree Tree = tree;
        internal readonly WidgetHandle Widget = widget;
        internal readonly BoundCommand Give = give;
        internal readonly int Index = index;
    }

    private struct ShownTruth(CheckboxWidget widget, BoundTruth read, int index, int version)
    {
        internal readonly CheckboxWidget Widget = widget;
        internal readonly BoundTruth Read = read;
        internal readonly int Index = index;
        internal int Version = version;
    }

    private struct ShownWidget(
        WidgetTree tree, WidgetHandle widget, BoundTruth read, int index, int version)
    {
        internal readonly WidgetTree Tree = tree;
        internal readonly WidgetHandle Widget = widget;
        internal readonly BoundTruth Read = read;
        internal readonly int Index = index;
        internal int Version = version;
    }
}
