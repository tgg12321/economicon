// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What the player was in the middle of doing on a screen, kept while that screen is built again from a layout
/// read again: which widget holds the keyboard, how far each scroll container had been scrolled, and the line
/// standing in each field. Every one of them is kept by its widget ID, so a widget the edit left alone takes
/// its own back and one the edit renamed or removed simply has nothing waiting for it
/// (work/m5-mod-dev-mode/goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// Taken on the frame thread, from the tree that thread draws, and put back on the frame thread at the end of
/// <see cref="BuiltScreen.Bind"/>, after the bindings have shown each field the value the view model holds:
/// what the player typed over that value is theirs until they leave the field, so it goes back on top of it.
/// </remarks>
internal sealed class KeptWidgets
{
    private readonly string? _focused;
    private readonly List<(string Id, int Offset)> _scrolled = [];
    private readonly List<TypedLine> _typed = [];

    private KeptWidgets(WidgetTree showing)
    {
        var focused = showing.Focused;
        _focused = focused == WidgetTree.NoWidget ? null : showing.IdOf(focused);
        var scrolls = showing.KindFor(WidgetTree.Scroll);
        for (var widget = 0; widget < showing.Count; widget++)
        {
            if (showing.KindOf(widget) == scrolls)
            {
                _scrolled.Add((showing.IdOf(widget), showing.ScrollOffsetOf(widget)));
            }
            else if (showing.StateIfItHolds<TextFieldWidget>(widget) is { } field)
            {
                _typed.Add(new TypedLine(
                    showing.IdOf(widget),
                    field.Editable.Text.ToString(),
                    field.Editable.Caret,
                    field.Editable.Changed));
            }
        }
    }

    /// <summary>What the widgets of the screen on view keep. Called on the thread that draws its frames.</summary>
    internal static KeptWidgets Of(WidgetTree showing)
    {
        ArgumentNullException.ThrowIfNull(showing);
        return new KeptWidgets(showing);
    }

    /// <summary>
    /// Puts back into a tree built again whatever each of its widgets was keeping. The focus goes back first,
    /// because giving the keyboard to a widget scrolls it into view and would otherwise undo the offset the
    /// container it sits in had been left at.
    /// </summary>
    internal void PutBackInto(WidgetTree built)
    {
        if (_focused is { } focused)
        {
            var widget = built.WidgetOf(focused);
            if (widget != WidgetTree.NoWidget && built.TakesFocus(widget))
            {
                built.Focus(widget);
            }
        }

        var scrolls = built.KindFor(WidgetTree.Scroll);
        foreach (var (id, offset) in _scrolled)
        {
            var scroll = built.WidgetOf(id);
            if (scroll != WidgetTree.NoWidget && built.KindOf(scroll) == scrolls)
            {
                built.ScrollTo(scroll, offset);
            }
        }

        foreach (var line in _typed)
        {
            var field = built.WidgetOf(line.Id);
            if (field != WidgetTree.NoWidget && built.StateIfItHolds<TextFieldWidget>(field) is { } holding)
            {
                holding.Editable.PutBackWhatWasTyped(line.Text, line.Caret, line.Changed);
            }
        }
    }

    // One field's line as the player left it: the characters, where the caret stood in them, and whether the
    // game's view has yet to read the change, which is what tells it the line is the player's and not its own.
    private readonly record struct TypedLine(string Id, string Text, int Caret, bool Changed);
}
