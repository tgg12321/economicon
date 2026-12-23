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
/// </remarks>
public sealed class BoundValues<TView>
    where TView : class, IBoundView
{
    private readonly TView _view;
    private ShownText[] _texts = [];
    private int _textCount;
    private ShownTruth[] _truths = [];
    private int _truthCount;

    public BoundValues(TView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        _view = view;
    }

    /// <summary>How many bound widgets this screen holds, over every kind.</summary>
    public int Count => _textCount + _truthCount;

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
        widget.Checked = truth(index);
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
    /// Writes the value of every bound property whose version moved into its widget, and answers how many
    /// widgets it wrote into. A widget it left alone is not stale, so the next layout skips it.
    /// </summary>
    public int Refresh() => RefreshedTexts() + RefreshedTruths();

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

    // The name is resolved once, here, and the index stands for it from then on. Both refusals name the view
    // model, because a screen binds several and the name alone would not say which one turned it down.
    private static int PropertyOf(string name, BoundKind shown, string widget)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!TView.TryPropertyNamed(name, out var index))
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "View model {0} has no bound property called {1}. It has {2}.",
                    TView.BoundViewName,
                    name,
                    TView.BoundPropertyNames.Length == 0 ? "none" : TView.BoundPropertyNames),
                nameof(name));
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

    private struct ShownTruth(CheckboxWidget widget, BoundTruth read, int index, int version)
    {
        internal readonly CheckboxWidget Widget = widget;
        internal readonly BoundTruth Read = read;
        internal readonly int Index = index;
        internal int Version = version;
    }
}
