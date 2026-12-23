// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.Cli;

// The art the art-load scenario loads: a content pack written to a folder of its own before the scene draws
// its first frame, so nothing an image of is committed to the repository (goal.md, "Load while drawing") and
// the scenario's textures are found the way a game's and a mod's are, through the layered lookup. The pixels
// are the ones the decode was measured on (progress.md, T1): tiles over a gradient, each tile with an alpha
// of its own, so a file compresses like art rather than like a flat colour.
internal sealed class GeneratedArt : IDisposable
{
    // The pack the IDs belong to: the scenario asks for its art as any mod's content is asked for, by its
    // pack:name ID through the renderer's art source.
    internal const string Pack = "bench";

    // The side of a tile, in texels, and the alphas the tiles are given.
    private const int TileSide = 64;
    private const int Alphas = 128;

    private readonly string _folder;
    private readonly NamespacedId[] _ids;
    private readonly ContentPack _pack;
    private readonly PackArt _art;

    /// <summary>Writes the files, which are there from the moment this exists.</summary>
    /// <exception cref="IOException">The folder or one of the files could not be written.</exception>
    internal GeneratedArt(int textures, int side)
    {
        var encoder = new PngEncoder();
        _folder = Directory.CreateTempSubdirectory("economicon-bench-art-").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "art", Pack));
        _ids = new NamespacedId[textures];
        var pixels = new byte[side * side * OffscreenTarget.BytesPerPixel];
        for (var texture = 0; texture < textures; texture++)
        {
            _ids[texture] = new NamespacedId($"{Pack}:art-{texture}");
            Paint(pixels, side, texture);
            using var file = File.Create(Path.Combine(_folder, "art", Pack, $"{_ids[texture].Name}.png"));
            encoder.WriteRgba(file, side, side, pixels);
        }

        var opened = FolderPack.Open(Pack, _folder);
        _pack = opened.Pack ?? throw new InvalidOperationException(
            $"The generated art in {_folder} could not be opened as a pack: {opened.Error?.Message}");
        _art = new PackArt(ContentLookup.Of(ImmutableArray.Create(_pack)));
    }

    /// <summary>The IDs of the files, in the order they were written.</summary>
    internal IReadOnlyList<NamespacedId> Ids => _ids;

    /// <summary>Where the files are, which the scenario's report names so a reader can look at them.</summary>
    internal string Folder => _folder;

    /// <summary>
    /// Reads a texture's file out of the pack by its ID, which is what the renderer's loading thread calls;
    /// never the thread drawing frames.
    /// </summary>
    internal ArtSource Source => _art.Open;

    public void Dispose()
    {
        _pack.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // A gradient across and down, a colour of the tile's own and an alpha of the tile's own: the gradient
    // keeps neighbouring pixels close without making them equal, and the tiles break the file into bands a
    // filter cannot predict, which is where the decode's measured shape comes from (progress.md, T1).
    private static void Paint(Span<byte> pixels, int side, int texture)
    {
        var tilesPerSide = side / TileSide;
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var tile = ((y / TileSide) * tilesPerSide) + (x / TileSide);
                var at = ((y * side) + x) * OffscreenTarget.BytesPerPixel;
                pixels[at] = (byte)(x * byte.MaxValue / (side - 1));
                pixels[at + 1] = (byte)(y * byte.MaxValue / (side - 1));
                pixels[at + 2] = (byte)((tile * 7) + texture);
                pixels[at + 3] = (byte)(byte.MaxValue - (tile % Alphas));
            }
        }
    }
}
