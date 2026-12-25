// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The two real TrueType files the committed font packs hold under one ID, read into faces: the base pack's
/// and the one a mod puts in its place. They number and measure their glyphs differently, so text laid out in
/// one and drawn from the other shows other letters than it says.
/// </summary>
internal static class PackFaces
{
    internal static IFontFace OfTheBasePack() => Read("testpack-base-game-fonts");

    internal static IFontFace OfTheMod() => Read("testpack-mod-fonts");

    private static IFontFace Read(string pack) => TrueTypeFonts.Read(File.ReadAllBytes(
        Path.Combine(
            AppContext.BaseDirectory, "testpacks", pack, "fonts", "testpack.fonts-base", "real.ttf")));
}
