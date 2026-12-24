// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Where the navigation packs sit once the build has copied them: the engine's own, committed under
/// <c>packs</c>, and the mod that rebinds it, committed under <c>testmods/packs</c> beside the other packs
/// the engine's tests load. Both are handed to the loading call as plain folders, which is how a game's load
/// order and a player's mod reach it.
/// </summary>
internal static class NavigationPacks
{
    /// <summary>The pack ID the engine's navigation keys and actions are named under.</summary>
    public const string Id = "economicon.ui";

    /// <summary>The pack ID of the mod that rebinds them, which every action of its own is named under.</summary>
    public const string ModId = "testpack.ui-rebind";

    /// <summary>The key the mod patches moving the focus on onto, off the key the engine's pack used.</summary>
    public const Key TheModsFocusKey = Key.F6;

    /// <summary>The pack the engine's navigation keys ship in, which a game adds to its load order.</summary>
    public static string TheEnginesOwn => Path.Combine(AppContext.BaseDirectory, "packs", "economicon.ui");

    /// <summary>The pack standing in for a player's rebinding mod, which loads after it.</summary>
    public static string TheMod =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-ui-rebinding-mod");
}
