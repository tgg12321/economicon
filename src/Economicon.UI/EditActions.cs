// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The IDs the editing actions are bound by, read exactly as <see cref="NavigationActions"/> is: a host
/// resolves a frame's bindings, hands each ID it got to <see cref="TryOf"/>, and tells the screen whatever
/// came back (<see cref="WidgetTree.Edit"/>).
/// </summary>
public static class EditActions
{
    /// <summary>The pack the engine's own editing actions and the keys on them are named under.</summary>
    private const string ThePack = "economicon.ui";

    // How many actions there are, which is what a lookup by name walks. The round-trip over every value of
    // the enum is tested, so an action added past the last one here is caught the day it is written.
    private const int Count = (int)EditAction.Paste + 1;

    /// <summary>The ID a pack binds one editing action by.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No editing action has that value.</exception>
    public static NamespacedId IdOf(EditAction action)
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)action, nameof(action));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)action, Count, nameof(action));

        // Built here rather than kept in a table, as the navigation IDs are: a presentation assembly holds no
        // static state of its own. Nothing on the frame path calls this; a frame's lookup is TryOf.
        return new NamespacedId($"{ThePack}:{NameOf(action)}");
    }

    /// <summary>
    /// Which editing action an ID names, false for an ID that names none. Allocates nothing, so a host may
    /// ask per key event of a frame.
    /// </summary>
    public static bool TryOf(NamespacedId id, out EditAction action)
    {
        if (string.Equals(id.Pack, ThePack, StringComparison.Ordinal))
        {
            for (var at = 0; at < Count; at++)
            {
                if (string.Equals(id.Name, NameOf((EditAction)at), StringComparison.Ordinal))
                {
                    action = (EditAction)at;
                    return true;
                }
            }
        }

        action = default;
        return false;
    }

    // The name an action is bound by, after its pack: one place says what each of them is called, so the ID a
    // host looks an action up by and the ID it compares against can never drift apart.
    private static string NameOf(EditAction action) => action switch
    {
        EditAction.ExtendLeft => "extend-left",
        EditAction.ExtendRight => "extend-right",
        EditAction.MoveWordLeft => "move-word-left",
        EditAction.MoveWordRight => "move-word-right",
        EditAction.ExtendWordLeft => "extend-word-left",
        EditAction.ExtendWordRight => "extend-word-right",
        EditAction.ExtendToTheFirst => "extend-to-the-first",
        EditAction.ExtendToTheLast => "extend-to-the-last",
        EditAction.DeleteBack => "delete-back",
        EditAction.DeleteForward => "delete-forward",
        EditAction.SelectAll => "select-all",
        EditAction.Copy => "copy",
        EditAction.Cut => "cut",
        EditAction.Paste => "paste",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No editing action has that value."),
    };
}
