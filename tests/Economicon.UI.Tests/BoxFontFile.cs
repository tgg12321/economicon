// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.UI.Tests;

/// <summary>
/// The font file a <see cref="BoxFontFace"/> is read from, for the tests whose subject is where a font file
/// comes from rather than what a real font holds: one line of ASCII, <c>boxfont &lt;narrowest width in
/// sixths&gt;</c>. It is the smallest file that proves a font loaded from a pack is the file that pack holds
/// - two files with different numbers lay text out to different widths - and nothing here is a font format
/// of the engine's: the pack files carry it until the font library's own rasterizer can read a real font.
/// </summary>
internal static class BoxFontFile
{
    /// <summary>What a file that is not one of these says it was refused for.</summary>
    public const string Refusal = "A box font file is one line, 'boxfont <narrowest width in sixths>'.";

    private const string Begins = "boxfont ";

    /// <summary>Reads one box font file, as <see cref="FontFileReader"/> asks.</summary>
    public static IFontFace Read(ReadOnlyMemory<byte> file)
    {
        var line = Encoding.ASCII.GetString(file.Span).Trim();
        if (!line.StartsWith(Begins, StringComparison.Ordinal)
            || !int.TryParse(
                line[Begins.Length..],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var sixths)
            || sixths <= 0)
        {
            throw new InvalidOperationException(Refusal);
        }

        return new BoxFontFace(sixths);
    }
}
