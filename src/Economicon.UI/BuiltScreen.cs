// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// A screen whose widgets are built (<see cref="ScreenLibrary.Build"/>) and not bound yet: what one thread
/// made and the frame thread puts on view with <see cref="Bind"/>.
/// </summary>
public sealed class BuiltScreen
{
    private readonly PackScreen _published;
    private readonly WidgetTypes _types;
    private readonly IFontFace _face;
    private readonly int _pixelSize;

    // The widgets of a kind with state, in the order they were added, which is the order they are bound in.
    private readonly List<(PackWidget Widget, int At)> _toBind;

    // The widgets whose layout file put them on the screen only while a reading says so, kept apart from the
    // list above because every kind reads that field, a container included, and a container has no kind
    // object to bind through.
    private readonly List<(string Reading, int At)> _shownWhile = [];

    // What the widgets of the screen this one is built again over were keeping, or nothing for a screen being
    // opened rather than built again.
    private readonly KeptWidgets? _kept;

    internal BuiltScreen(
        WidgetTree tree,
        PackScreen published,
        WidgetTypes types,
        int widgets,
        IFontFace face,
        int pixelSize,
        KeptWidgets? kept = null)
    {
        Tree = tree;
        _published = published;
        _types = types;
        _toBind = new List<(PackWidget Widget, int At)>(widgets);
        _face = face;
        _pixelSize = pixelSize;
        _kept = kept;
    }

    /// <summary>The tree the widgets are in, which a frame may draw once <see cref="Bind"/> has run.</summary>
    public WidgetTree Tree { get; }

    /// <summary>The <c>pack:name</c> of the screen that was built.</summary>
    public NamespacedId Screen => _published.Id;

    /// <summary>
    /// Binds every widget to what its file named, reading each value as it is now, and has <see cref="Tree"/>
    /// show the screen: the first frame that lays the tree out shows the view model as it stood at this call.
    /// </summary>
    /// <remarks>
    /// The frame thread's, because it reads the view model and the wordings in use and writes into the
    /// <see cref="BoundValues{TView}"/> behind <paramref name="bindings"/>, all of which are that thread's. It
    /// also makes the state of every widget whose kind reads the view model for it
    /// (<see cref="WidgetType.StateReadsTheViewModel"/>), so it uses the font face the screen was built with,
    /// which no other thread may be using then. A theme put in use since the build reaches the tree as it reaches
    /// any other, through <see cref="WidgetTree.Restyle(ResolvedTheme, IFontFace)"/>, before this call or after it.
    /// </remarks>
    /// <param name="bindings">
    /// What the widgets are bound through, of the view model the screen's file names, or null for a screen that
    /// names none. Over a new <see cref="BoundValues{TView}"/> for each screen built, because one keeps, and
    /// refreshes every frame, every widget ever bound through it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The bindings are of another view model than the one the screen names. Nothing was bound, and this may be
    /// called again with the right ones.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The screen was bound already, or its tree was emptied or built into again since.
    /// </exception>
    public void Bind(ScreenBindings? bindings = null)
    {
        _published.ThrowIfTheBindingsAreOfAnotherViewModel(bindings);
        Tree.ThrowIfNotWaitingFor(this);
        foreach (var (widget, at) in _toBind)
        {
            var type = _types.TypeOf(widget.Kind)!;
            var binding = BindingOf(widget, bindings, buildingAhead: false);
            if (type.StateReadsTheViewModel)
            {
                Tree.TakeTheState(at, type.StateFrom(widget.Written, binding, _face, _pixelSize));
            }

            type.Bind(Tree, at, binding);
        }

        ShowEachWidgetWhileItsOwnReadingSaysSo(bindings);
        TellEachWidgetWhatItIsAbout();
        Tree.NowShowing(Screen);

        // Last of all: the bindings above have just shown each field the value the view model holds, and a
        // line the player typed over that value is theirs until they leave the field.
        _kept?.PutBackInto(Tree);
    }

    /// <summary>
    /// The state of a widget about to be added, or nothing for a container and for a kind whose state waits for
    /// the view model.
    /// </summary>
    internal object? StateBuiltAheadFor(PackWidget widget) =>
        _types.TypeOf(widget.Kind) is { StateReadsTheViewModel: false } type
            ? type.StateFrom(widget.Written, BindingOf(widget, bindings: null, buildingAhead: true), _face, _pixelSize)
            : null;

    internal void Added(PackWidget widget, int at)
    {
        if (_types.TypeOf(widget.Kind) is not null)
        {
            _toBind.Add((widget, at));
        }

        if (widget.Written.ShownWhile is { } reading)
        {
            _shownWhile.Add((reading, at));
        }
    }

    // Each widget the file put on the screen only while a reading says so is bound to that reading and takes
    // what it holds now, so the first frame shows the screen as the view model stood at the bind. The load
    // already proved the reading is a truth of the screen's own view model.
    private void ShowEachWidgetWhileItsOwnReadingSaysSo(ScreenBindings? bindings)
    {
        foreach (var (reading, at) in _shownWhile)
        {
            (bindings
                ?? throw new InvalidOperationException(
                    $"This screen was built with no bindings, and one of its widgets is on the screen while "
                    + $"reading '{reading}' says so. A screen whose layout names a reading is written "
                    + "against a view model, and is built with that view model's bindings."))
                .ShowsWhile(Tree, at, reading);
        }
    }

    // The widget a tooltip is about may be declared after the tooltip itself, and a kind may read the state of
    // either, so every widget has its state before any of them is told what it is about.
    private void TellEachWidgetWhatItIsAbout()
    {
        foreach (var (widget, at) in _toBind)
        {
            if (widget.BelongsTo is { } about)
            {
                _types.TypeOf(widget.Kind)!.BelongsTo(Tree, at, Tree.WidgetOf(about.ToString()));
            }
        }
    }

    private static WidgetBinding BindingOf(PackWidget widget, ScreenBindings? bindings, bool buildingAhead) =>
        new()
        {
            Screen = bindings,
            Shown = widget.Written.Binding,
            Given = widget.Written.Command,
            Said = widget.Said,
            BuildingAhead = buildingAhead,
        };
}
