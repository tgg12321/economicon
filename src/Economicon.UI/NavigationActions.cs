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
    // Built once rather than answered as a fresh ID per call, because a frame looks an ID up per key event
    // and building one slices its text. Shared and never written, so it is no state of a screen's: the
    // kinds a tree can show are properties for that reason and these are not.
    private static readonly NamespacedId[] Ids =
    [
        new("economicon.ui:focus-the-next"),
        new("economicon.ui:focus-the-previous"),
        new("economicon.ui:move-up"),
        new("economicon.ui:move-down"),
        new("economicon.ui:move-left"),
        new("economicon.ui:move-right"),
        new("economicon.ui:move-to-the-first"),
        new("economicon.ui:move-to-the-last"),
        new("economicon.ui:move-up-a-page"),
        new("economicon.ui:move-down-a-page"),
        new("economicon.ui:activate"),
        new("economicon.ui:cancel"),
    ];

    /// <summary>The ID a pack binds one navigation action by.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No navigation action has that value.</exception>
    public static NamespacedId IdOf(NavigationAction action)
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)action, nameof(action));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)action, Ids.Length, nameof(action));
        return Ids[(int)action];
    }

    /// <summary>
    /// Which navigation action an ID names, false for an ID that names none: a game's own actions go to the
    /// game, and a screen is told only of the ones it navigates by. Allocates nothing, so a host may ask per
    /// key event of a frame.
    /// </summary>
    public static bool TryOf(NamespacedId id, out NavigationAction action)
    {
        for (var at = 0; at < Ids.Length; at++)
        {
            if (Ids[at] == id)
            {
                action = (NavigationAction)at;
                return true;
            }
        }

        action = default;
        return false;
    }
}
