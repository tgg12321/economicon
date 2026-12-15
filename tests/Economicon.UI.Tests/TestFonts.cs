// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The real font files the repo commits, copied beside the tests by the project file so a read gets the
/// same bytes on every machine and from a path no checkout layout decides.
/// </summary>
internal static class TestFonts
{
    /// <summary>
    /// Syncopate Regular (Apache-2.0), the font these tests read: see src/Economicon.Cli/fonts/syncopate/README.md
    /// for why this one.
    /// </summary>
    public static byte[] Syncopate() => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "testfonts", "syncopate", "Syncopate-Regular.ttf"));
}
