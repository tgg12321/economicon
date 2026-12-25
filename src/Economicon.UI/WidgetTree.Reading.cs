// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

// What a reader of the screen asks every widget, whatever kind it is: what it says, whether it is turned on
// and what state it reports. Each is the kind's own answer, so a kind a mod registers is read by the same
// calls as the engine's own.
public sealed partial class WidgetTree
{
    /// <summary>
    /// What a widget says: the label of a button or a checkbox, the run a text widget lays out, the text in a
    /// field, the note of a tooltip. Nothing for a container, and nothing for a kind whose content is rows.
    /// The run belongs to the widget and is good only until it is next changed.
    /// </summary>
    public ReadOnlySpan<char> TextOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        var type = _types.TypeOf(_widgets[widget].Kind);
        return type is null ? default : type.TextOf(this, widget);
    }

    /// <summary>
    /// The screen a press on a widget asks to be opened (<see cref="WidgetDef.Opens"/>), or null where its
    /// file named none and for every kind that opens no screen at all. Whoever owns the screens reads this
    /// off the widget a click or an activation landed on and opens that screen between frames: building a
    /// screen reads the loaded defs and allocates, so it is never the tree's own step
    /// (design section 4.2).
    /// </summary>
    public NamespacedId? ScreenOpenedBy(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.ScreenOpenedBy(this, widget);
    }

    /// <summary>
    /// Whether a widget is turned on, so that the pointer and the keyboard reach it. A kind that cannot be
    /// turned off is always on, and so is a container.
    /// </summary>
    public bool IsEnabled(int widget)
    {
        ThrowIfNotAWidget(widget);
        var type = _types.TypeOf(_widgets[widget].Kind);
        return type is null || type.IsEnabled(this, widget);
    }

    /// <summary>
    /// The state a widget holds if it is a <typeparamref name="T"/>, and nothing when it holds something
    /// else: what a reader inside the engine takes when it has something to say about one kind of widget and
    /// nothing about the rest, where <see cref="StateOf{T}"/> would refuse the rest by name.
    /// </summary>
    internal T? StateIfItHolds<T>(int widget)
        where T : class
    {
        ThrowIfNotAWidget(widget);
        return _states[widget] as T;
    }

    /// <summary>
    /// The rows a widget's kind shows, or <c>default</c> for every kind whose content is not rows, which a
    /// reader of the screen carries beside the widget's own state.
    /// </summary>
    internal WidgetRows RowsOf(int widget)
    {
        ThrowIfNotAWidget(widget);
        var type = _types.TypeOf(_widgets[widget].Kind);
        return type is null ? default : type.RowsOf(this, widget);
    }

    /// <summary>Has every widget that draws text add what it shows to <paramref name="into"/>.</summary>
    internal void WriteShownText(ShownText into)
    {
        for (var drawn = 0; drawn < _drawnCount; drawn++)
        {
            var widget = _drawn[drawn];
            if (_states[widget] is not null)
            {
                var kind = _widgets[widget].Kind;
                into.StartAWidget(_types.IdOfKind(kind), _widgets[widget].StyleClass);
                _types.TypeOf(kind)!.WriteShownText(this, widget, into);
            }
        }
    }

    /// <summary>
    /// Has a widget's kind report the state an agent reads it by into <paramref name="state"/>. A container
    /// the tree lays out itself and no kind serves reports nothing of its own, bar a scroll container, whose
    /// offset belongs to the tree.
    /// </summary>
    internal void WriteTheStateOf(int widget, ReportedState state)
    {
        ThrowIfNotAWidget(widget);

        // A scroll container has no kind of its own, and where its content stands is the tree's state and not
        // a widget's, so the tree reports it: without it an agent that scrolled by ID could not see where the
        // container came to rest, nor how much further it can go.
        if (_widgets[widget].Kind == ScrollKind)
        {
            state.Write("scrollOffset", _widgets[widget].ScrollOffset);
            state.Write("scrollLimit", _widgets[widget].ScrollLimit);
        }

        // Which containers paint a backdrop is the theme's answer and no kind's, so the tree reports it:
        // without it an agent could not tell a panel from a container that draws nothing.
        if (_types.TypeOf(_widgets[widget].Kind) is null
            && _theme.Style(_widgets[widget].Style).Backdrop is not null)
        {
            state.Write("backdrop", true);
        }

        _types.TypeOf(_widgets[widget].Kind)?.WriteState(this, widget, state);
    }
}
