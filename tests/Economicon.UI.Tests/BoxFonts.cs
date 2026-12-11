// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// Libraries of fonts already read, for the tests whose subject is not the loading. The fonts are numbered
/// 0 upwards in the order they were registered.
/// </summary>
internal static class BoxFonts
{
    /// <summary>
    /// A file size limit no test font comes near, so a test that is not about the limit never trips over it.
    /// The 64 MiB the engine recommends, and the fonts measured behind it, are in
    /// work/m4-text/progress.md (T6).
    /// </summary>
    public const int LargestFontBytes = 64 * 1024 * 1024;

    /// <summary>
    /// A library of <paramref name="count"/> fonts, all read, all over one face: a
    /// <see cref="BoxFontFace"/> unless the test needs to hold the face itself. One face serves every font
    /// because a box font holds no state, and what these tests are about is the font number in a glyph's
    /// cache key, not the font.
    /// </summary>
    public static FontLibrary Ready(JsonLinesLogger logger, int count = 1, IFontFace? face = null)
    {
        var shared = face ?? new BoxFontFace();
        var faces = new IFontFace[count];
        Array.Fill(faces, shared);
        return Ready(logger, new FontFiles(), faces);
    }

    /// <summary>A library with one font per face given, all read, in the order the faces were given.</summary>
    public static FontLibrary Ready(JsonLinesLogger logger, FontFiles files, params IFontFace[] faces)
    {
        var fonts = new FontLibrary(files.Read, LargestFontBytes, logger);
        for (var number = 0; number < faces.Length; number++)
        {
            fonts.Register(
                new NamespacedId(FormattableString.Invariant($"testpack:font-{number}")),
                files.Of(faces[number]));
        }

        // On a thread of its own, because the library refuses to read a font on the thread that draws the
        // frames, and a test's own thread becomes that one as soon as it opens a frame.
        var loading = new ThreadOfItsOwn(() => fonts.Load());
        loading.Join();
        return fonts;
    }
}
