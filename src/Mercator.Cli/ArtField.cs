// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Render;

namespace Mercator.Cli;

/// <summary>
/// The grid of art sprites the drawn benchmarks load under: one sprite per texture asked for by its
/// <c>pack:name</c> ID, drawn from the first frame whether its pixels have arrived or not. A texture still
/// loading is skipped by the renderer and counted in the frame's report, which is what the load is measured
/// by (docs/design, section 4.2). The same field is the art of <see cref="SpritesLoad"/>'s scene and one part
/// of the combined <c>frame-load</c> frame (work/m4-frame-bench/goal.md).
/// </summary>
/// <remarks>
/// The loads may be asked for on the frame thread, before the first frame, or on a thread of the caller's
/// while the frames draw: <see cref="IRenderer.LoadTexture"/> queues the ID for the renderer's own loading
/// thread and reads no file itself. A frame draws the textures asked for as of the last
/// <see cref="AskForThem"/> that finished, so a frame never sees half an ask.
/// </remarks>
internal sealed class ArtField
{
    /// <summary>The side of the corner of an art texture each of its sprites draws, in pixels.</summary>
    internal const int SpriteSide = 64;

    // One sprite's worth of space between two art sprites, so each is drawn whole over the scene below it.
    private const int Spacing = SpriteSide * 2;

    // Opaque white: an art sprite's pixels are then the texture's own, which is what the scene is drawn to
    // show (progress.md, T3 on premultiplied alpha).
    private static readonly Rgba Tint = new(255, 255, 255, 255);

    private readonly NamespacedId[] _ids;
    private readonly ArtTexture?[] _textures;

    // Written by the thread that asks and read by the frame thread, so a frame draws whole asks alone.
    private int _asked;

    /// <summary>A field of one sprite for each of <paramref name="ids"/>, with no load asked for yet.</summary>
    internal ArtField(IReadOnlyList<NamespacedId> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);

        _ids = [.. ids];
        _textures = new ArtTexture[_ids.Length];
    }

    /// <summary>The textures the field draws, which is how many sprites one whole frame of it holds.</summary>
    internal int Textures => _ids.Length;

    /// <summary>
    /// The textures asked for, in the order they were asked for, each saying whether it has loaded, whether
    /// it failed, and what its decode and its upload took. Empty until <see cref="AskForThem"/> has run.
    /// </summary>
    internal IReadOnlyList<ArtTexture> AskedFor => _textures[..Volatile.Read(ref _asked)]!;

    /// <summary>How many of the textures asked for have reached the GPU.</summary>
    internal int OnTheGpu => HowMany(static texture => texture.IsReady);

    /// <summary>How many of them have been read and decoded, whether or not the GPU holds them yet.</summary>
    internal int Decoded => HowMany(static texture => texture.Loaded is not null);

    private int HowMany(Func<ArtTexture, bool> are)
    {
        var many = 0;
        foreach (var texture in this.AskedFor)
        {
            if (are(texture))
            {
                many++;
            }
        }

        return many;
    }

    /// <summary>
    /// The textures the last <see cref="Draw"/> drew or had skipped for want of their pixels, so a frame's
    /// own report can be read against the sprites this field asked it for. Zero before the first frame that
    /// followed an ask.
    /// </summary>
    internal int AskedWhenItLastDrew { get; private set; }

    /// <summary>
    /// Queues every one of the field's textures to be loaded, once, and answers once they are all queued.
    /// Neither the file nor the decode happens here: both are the renderer's loading thread's
    /// (<see cref="IRenderer.LoadTexture"/>), so this may be called on a thread of the caller's while the
    /// frames draw.
    /// </summary>
    internal void AskForThem(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        if (Volatile.Read(ref _asked) == _ids.Length)
        {
            return;
        }

        for (var texture = 0; texture < _ids.Length; texture++)
        {
            _textures[texture] = renderer.LoadTexture(_ids[texture]);
        }

        // Last, so a frame reading this count finds every handle behind it already written.
        Volatile.Write(ref _asked, _ids.Length);
    }

    /// <summary>
    /// One sprite an art texture, a grid of them over a <paramref name="width"/> by
    /// <paramref name="height"/> target, each drawing the texture's own corner at one texel to the pixel: the
    /// scene never needs to know how large an art file is. <paramref name="firstSortKey"/> is the sort key of
    /// the first of them, so the caller's own sprites keep theirs. Nothing here allocates.
    /// </summary>
    internal void Draw(
        IRenderer renderer, RenderPass pass, Material material, int width, int height, int firstSortKey)
    {
        ArgumentNullException.ThrowIfNull(renderer);

        var asked = Volatile.Read(ref _asked);
        this.AskedWhenItLastDrew = asked;
        var columns = Math.Max(1, width / Spacing);
        var slots = columns * Math.Max(1, height / Spacing);
        for (var texture = 0; texture < asked; texture++)
        {
            var slot = texture % slots;
            renderer.DrawSprite(
                pass,
                _textures[texture]!,
                material,
                new Sprite(
                    new Vector2(slot % columns * Spacing, slot / columns * Spacing),
                    new Vector2(SpriteSide, SpriteSide),
                    new TexelRect(0, 0, SpriteSide, SpriteSide),
                    Tint,
                    firstSortKey + texture));
        }
    }
}
