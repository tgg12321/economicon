// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The IDs the navigation actions are bound by, which is the whole of what a host needs to join a frame's
/// input to a screen: it resolves its bindings as it does any other action, hands each ID it got to
/// <see cref="TryOf"/>, and tells the screen whatever came back. The interface holds no reference to the
/// platform and so reads no key, which is also what leaves every navigation key in the pack that binds it.
/// </summary>
public static class NavigationActions
{
    /// <summary>The pack the engine's own navigation actions and the keys on them are named under.</summary>
    private const string ThePack = "economicon.ui";

    // How many actions there are, which is what a lookup by name walks. The round-trip over every value of
    // the enum is tested, so an action added past the last one here is caught the day it is written.
    private const int Count = (int)NavigationAction.Cancel + 1;

    /// <summary>The ID a pack binds one navigation action by.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No navigation action has that value.</exception>
    public static NamespacedId IdOf(NavigationAction action)
    {
        ThrowIfNotAnAction(action);

        // Built here rather than kept in a table, as the kinds a tree can show are: a presentation assembly
        // holds no static state of its own, so that one process can show many worlds. Nothing on the frame
        // path calls this; a frame's own lookup is TryOf, which compares names and builds nothing.
        return new NamespacedId($"{ThePack}:{NameOf(action)}");
    }

    /// <summary>
    /// Which navigation action an ID names, false for an ID that names none: a game's own actions go to the
    /// game, and a screen is told only of the ones it navigates by. Allocates nothing, so a host may ask per
    /// key event of a frame.
    /// </summary>
    public static bool TryOf(NamespacedId id, out NavigationAction action)
    {
        if (string.Equals(id.Pack, ThePack, StringComparison.Ordinal))
        {
            for (var at = 0; at < Count; at++)
            {
                if (string.Equals(id.Name, NameOf((NavigationAction)at), StringComparison.Ordinal))
                {
                    action = (NavigationAction)at;
                    return true;
                }
            }
        }

        action = default;
        return false;
    }

    /// <summary>
    /// The name an action is bound by, after its pack: one place says what each of them is called, so the ID
    /// a host looks an action up by and the ID it compares against can never drift apart.
    /// </summary>
    private static string NameOf(NavigationAction action) => action switch
    {
        NavigationAction.FocusTheNext => "focus-the-next",
        NavigationAction.FocusThePrevious => "focus-the-previous",
        NavigationAction.MoveUp => "move-up",
        NavigationAction.MoveDown => "move-down",
        NavigationAction.MoveLeft => "move-left",
        NavigationAction.MoveRight => "move-right",
        NavigationAction.MoveToTheFirst => "move-to-the-first",
        NavigationAction.MoveToTheLast => "move-to-the-last",
        NavigationAction.MoveUpAPage => "move-up-a-page",
        NavigationAction.MoveDownAPage => "move-down-a-page",
        NavigationAction.Activate => "activate",
        NavigationAction.Cancel => "cancel",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No navigation action has that value."),
    };

    private static void ThrowIfNotAnAction(NavigationAction action)
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)action, nameof(action));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)action, Count, nameof(action));
    }
}
