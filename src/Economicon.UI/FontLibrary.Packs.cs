// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>Fonts as pack files: a font's ID names the file it is read from.</summary>
public sealed partial class FontLibrary
{
    /// <summary>The folder inside a pack that holds its fonts, beside <c>data</c> and <c>code</c>.</summary>
    public const string FontFolder = "fonts";

    /// <summary>
    /// What a font file inside a pack is called. The extension belongs to the loader and not to the ID, so a
    /// font a pack adds and the font a later pack replaces it with sit at one path and the layered lookup
    /// overrides by ID without the two packs having to agree on a file format. An OpenType font is carried
    /// at this path too: a rasterizer reads the bytes and not the name.
    /// </summary>
    public const string FontFileExtension = ".ttf";

    /// <summary>
    /// The file a font of this ID is read from: the font folder, the pack that names the font, and the
    /// font's name. Both the pack a game ships its fonts in and a mod that replaces one hold that path.
    /// </summary>
    public static string FileOf(NamespacedId font) =>
        $"{FontFolder}/{font.Pack}/{font.Name}{FontFileExtension}";

    /// <summary>
    /// Registers the font <paramref name="font"/> names in the packs loaded, by the same lookup every other
    /// pack file goes through, and answers the number its glyphs are asked for by. The file's bytes are read
    /// here; reading them into a face is <see cref="Load"/>'s, off the frame thread.
    /// </summary>
    /// <param name="files">The packs in load order, seen as files.</param>
    /// <param name="font">The font's <c>pack:name</c>, which names the file it is read from.</param>
    /// <returns>
    /// The font's number, or the fault that stopped it: no pack holds the file, the pack could not be read,
    /// or the file holds more bytes than a font file may. A pack a player installed is untrusted input
    /// (design section 8), so none of those is an exception.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="files"/> is null.</exception>
    /// <exception cref="ArgumentException">Another font is registered under <paramref name="font"/>.</exception>
    public PackFontResult RegisterFromPacks(ContentLookup files, NamespacedId font)
    {
        ArgumentNullException.ThrowIfNull(files);

        var path = FileOf(font);
        var found = files.Find(path);
        if (found.Error is { } nowhere)
        {
            return Faulted(
                font,
                nowhere.Kind,
                nowhere.Where,
                $"Font '{font}' is read from '{path}', and {nowhere.Message}.");
        }

        var file = found.File!.Value;
        var read = file.Read();
        if (read.Error is { } unread)
        {
            return Faulted(font, unread.Kind, unread.Where, $"Font '{font}' could not be read: {unread.Message}.");
        }

        if (read.Bytes.Length > _largestFontBytes)
        {
            return Faulted(
                font,
                ContentErrorKind.FileTooLarge,
                new ContentLocation(file.Pack.Pack, file.Path, 0, 0),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Font '{0}' holds {1} bytes, and a font file holds at most {2}.",
                    font,
                    read.Bytes.Length,
                    _largestFontBytes));
        }

        return new PackFontResult(Add(font, read.Bytes, file), null);
    }

    private static PackFontResult Faulted(
        NamespacedId font, ContentErrorKind kind, ContentLocation where, string message) =>
        new(
            PackFontResult.NoFont,
            new ContentError(kind, ContentStage.Reading, where, message) { Ids = [font.ToString()] });
}
