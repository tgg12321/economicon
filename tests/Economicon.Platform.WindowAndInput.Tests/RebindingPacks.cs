// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Where the two packs this project loads sit once the build has copied them: folders committed under
/// <c>testmods/packs</c>, beside the other packs the engine's tests load, in folders named nothing like the
/// IDs they declare. Neither is named by any file the engine ships (Economicon.Quality.Tests,
/// TestPackNamesTests).
/// </summary>
internal static class RebindingPacks
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "testpacks");

    /// <summary>The pack standing in for a game's own bindings, which is a source like any other.</summary>
    public static string TheGamesOwn => Path.Combine(Root, "testpack-bindings-base");

    /// <summary>The pack standing in for a player's rebinding mod, which loads after it.</summary>
    public static string TheMod => Path.Combine(Root, "testpack-rebinding-mod");
}
