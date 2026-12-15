// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Render;

// What the renderer does with textures: one made from pixels the caller already holds, one loaded by its
// pack:name ID from an art source, the sprites of a texture whose pixels are not on the GPU yet, and the
// counters that show both the decode and the copy happened away from the thread running frames.
public sealed unsafe partial class Renderer
{
    /// <summary>
    /// The bytes the renderer's upload thread had allocated when it started, or later when it last finished
    /// copying a texture's rows, so a measurement of a frame counts its bytes beside the frame thread's
    /// (<c>Economicon.Testing.Allocation.MeasureEveryThread</c>). It holds the thread's start from the moment
    /// the renderer exists, only ever rises, and a reading taken between two frames holds whatever the
    /// chunks before it allocated.
    /// </summary>
    public long BytesTheUploadThreadAllocated => _uploads.AllocatedOnTheUploadThread;

    /// <summary>
    /// The managed id of the thread that last read and decoded an art file, or 0 if none has been loaded yet,
    /// which a test compares with the thread running frames.
    /// </summary>
    public int ThreadThatLoadedTheLastTexture => _loads?.ThreadThatLoadedTheLastTexture ?? 0;

    /// <summary>
    /// The managed id of the thread that last copied a texture's pixels into staging memory, or 0 if no
    /// texture has been staged yet, which a test compares with the thread running frames.
    /// </summary>
    public int ThreadThatStagedTheLastTexture => _uploads.ThreadThatStagedTheLastTexture;

    /// <summary>
    /// The times a frame found the handoff of staged texture rows held by another thread. Nothing under that
    /// gate reads, decodes or copies pixels, so a frame never waits there for a load; a benchmark scene that
    /// loads while it draws reports the count as evidence.
    /// </summary>
    public long TimesAFrameBlockedOnTheTextureHandoff => _uploads.TimesAFrameBlockedOnTheHandoff;

    /// <summary>
    /// Waits, between frames, until the upload thread has staged a chunk for the next frame or has nothing
    /// left to stage, and says false if the time ran out first; for tests that count frames carrying nothing.
    /// </summary>
    internal bool WaitUntilATextureChunkIsStaged(TimeSpan timeout) => _uploads.WaitUntilAChunkIsStaged(timeout);

    /// <inheritdoc/>
    public Texture CreateTexture(int width, int height, ReadOnlyMemory<byte> pixels)
    {
        ThrowIfOverTheLimit("texture", width, height);
        var byteCount = checked(width * height * OffscreenTarget.BytesPerPixel);
        if (pixels.Length != byteCount)
        {
            throw new ArgumentException(
                $"A {width} by {height} texture is made from {byteCount} bytes, not {pixels.Length}.",
                nameof(pixels));
        }

        // The pixels are read on the upload thread alone, so nothing here touches them.
        var texture = new Texture(_app, width, height, pixels);
        _uploads.Add(texture);
        return texture;
    }

    /// <inheritdoc/>
    public ArtTexture LoadTexture(NamespacedId id)
    {
        if (_loads is null)
        {
            throw new InvalidOperationException(
                $"This renderer was given no art source, so it cannot load the texture {id}: hand one to its constructor to load textures by their ID.");
        }

        return _loads.Load(id);
    }

    /// <summary>
    /// Waits until every texture asked for by its ID has loaded or failed. For a loading screen, a benchmark
    /// or a test: a frame never waits for a load.
    /// </summary>
    public void WaitForEveryTexture() => _loads?.WaitForEveryTexture();

    /// <inheritdoc/>
    public void DrawSprite(RenderPass pass, ArtTexture art, Material material, in Sprite sprite)
    {
        ArgumentNullException.ThrowIfNull(art);

        // A texture still being loaded has no size yet, so there is nothing to check the sprite against: it
        // is skipped like one whose pixels have not reached the GPU, and so is one that failed to load, which
        // will never have pixels. The frame is still checked, so a draw outside a frame throws either way.
        if (art.Loaded is not { } texture)
        {
            ThrowIfNoFrameIsRunning();
            ThrowIfThePassDrawsNothing(pass);
            _spritesSkipped++;
            return;
        }

        DrawSprite(pass, texture, material, sprite);
    }
}
