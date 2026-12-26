// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Moments.Tests;

/// <summary>Where the packs these tests load beside the report's own travel, beside the test binary.</summary>
internal static class TestPackFolder
{
    /// <summary>The pack a game's own input bindings stand in as, which binds actions of its own to keys.</summary>
    internal static string GameBindings =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-bindings-base");

    /// <summary>
    /// A mod that patches the report's binding onto a key of its own and changes nothing else, which is how a
    /// player's or a modder's pack moves the report (goal.md, "The feature works through mods and across
    /// games").
    /// </summary>
    internal static string MomentKeyMod =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-moment-key-mod");
}
