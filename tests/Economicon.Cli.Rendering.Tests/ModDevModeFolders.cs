// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// Where the two <c>mod-dev-mode</c> fixtures keep the pack they read and save over: a folder each, beside
/// the one the measured row uses, so a fixture never saves into the pack a bench pass is reading. Each is
/// still under the prefix the scene's own fixture checks before it writes or removes anything
/// (<c>BenchPackFixture</c>).
/// </summary>
internal static class ModDevModeFolders
{
    /// <summary>The folder the fixture with the mode on reads its pack from and saves into.</summary>
    public static string ForTheModeOn => $"{ModDevModeLoad.Folder}-on-test";

    /// <summary>The folder the fixture with the mode off reads its pack from.</summary>
    public static string ForTheModeOff => $"{ModDevModeLoad.Folder}-off-test";
}
