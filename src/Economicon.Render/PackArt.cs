// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Render;

/// <summary>
/// The renderer's art source over a load's content packs: a texture ID becomes the path
/// <c>art/&lt;pack&gt;/&lt;name&gt;.png</c>, which the layered lookup answers with the file from the last pack
/// in the load order that holds it. The ID's own pack is part of the path, so a mod replaces a base pack's
/// texture by shipping a file at the same path, and two packs' textures of the same name never collide.
/// Pass <see cref="Open"/> to the renderer as its <see cref="ArtSource"/>.
/// </summary>
public sealed class PackArt(ContentLookup lookup)
{
    /// <summary>
    /// The art file for <paramref name="id"/>, read into memory on the caller's thread (the renderer's
    /// loading thread). Throws <see cref="ContentException"/> when no pack holds the file or the pack refuses
    /// to read it, which leaves the texture failed with the pack and file on it.
    /// </summary>
    public ArtFile Open(NamespacedId id)
    {
        var path = PathOf(id);
        var found = lookup.Find(path);
        if (found.Error is { } missing)
        {
            throw Refused(id, path, missing);
        }

        var file = found.File!.Value;
        var read = file.Read();
        if (read.Error is { } unreadable)
        {
            throw Refused(id, path, unreadable);
        }

        return new ArtFile(file.Pack.Pack, path, new ReadOnlyMemoryStream(read.Bytes));
    }

    /// <summary>
    /// The file a texture of this ID is read from: the art folder, the pack that names the texture, and the
    /// texture's name. What a caller checks a pack holds before it asks the renderer for the texture.
    /// </summary>
    public static string PathOf(NamespacedId id) => $"art/{id.Pack}/{id.Name}.png";

    // The fault keeps its kind, pack and file; only the sentence grows, to name the texture that wanted the
    // file and the path its ID asked for, which a lookup fault does not carry a pack for.
    private static ContentException Refused(NamespacedId id, string path, ContentError error) =>
        new(new ContentError(
            error.Kind,
            error.Stage,
            error.Where,
            $"Could not read the art for the texture {id} at {path}: {error.Message}")
        {
            Also = error.Also,
            Ids = error.Ids,
        });
}
