// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools.Tests;

/// <summary>Where the packs these tests load beside the tools' own travel, beside the test binary.</summary>
internal static class TestPackFolder
{
    /// <summary>A mod that patches the tools' open binding onto another key and changes nothing else.</summary>
    internal static string RebindingMod =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-devtools-rebinding-mod");

    /// <summary>A data mod that restyles the tools: one style of their theme and one widget of their console.</summary>
    internal static string RestyleMod =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-devtools-restyle-mod");

    /// <summary>A mod that adds a panel of its own, built of its own widget kind, to the tools' screen.</summary>
    internal static string ModPanel =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-devtools-mod-panel");

    /// <summary>The pack a game's own input bindings stand in as, which binds actions of its own to keys.</summary>
    internal static string GameBindings =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-bindings-base");
}
