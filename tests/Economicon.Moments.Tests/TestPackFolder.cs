// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Moments.Tests;

/// <summary>Where the packs these tests load beside the report's own travel, beside the test binary.</summary>
internal static class TestPackFolder
{
    /// <summary>The pack a game's own input bindings stand in as, which binds actions of its own to keys.</summary>
    internal static string GameBindings =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-bindings-base");
}
