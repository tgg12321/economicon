// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

/// <summary>
/// A texture asked for by its <c>pack:name</c> ID: a handle that exists from the moment it is asked for, while
/// its file is being read and decoded, and once its pixels are on the GPU. Sprites may be drawn through it at
/// any point; until it is ready they are skipped and counted.
/// </summary>
/// <remarks>
/// The renderer owns these and the textures they load, and releases them when it is disposed: an ID asked for
/// twice gives the same handle, so nothing has one texture of it to dispose on its own.
/// </remarks>
public sealed class ArtTexture
{
    // Written by the loading thread, read by the thread running frames, each on its own and once only.
    private Texture? _texture;
    private Exception? _failure;
    private long _decodeTicks;

    internal ArtTexture(NamespacedId id, bool mipmaps) => (Id, Mipmaps) = (id, mipmaps);

    internal bool Mipmaps { get; }

    /// <summary>The <c>pack:name</c> ID this was asked for under.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// The texture its file decoded to, or null while the file is still being read or if it could not be read.
    /// </summary>
    public Texture? Loaded => Volatile.Read(ref _texture);

    /// <summary>
    /// Why the load failed, naming the ID and the file, or null while it has not failed. The same message the
    /// log carries.
    /// </summary>
    public Exception? Failure => Volatile.Read(ref _failure);

    /// <summary>Whether a sprite drawn through this reaches the target: loaded, and its pixels on the GPU.</summary>
    public bool IsReady => Loaded is { IsReady: true };

    /// <summary>
    /// How long reading and decoding its file took, or zero while it has not finished loading. What a
    /// benchmark scene reports for each texture it loaded.
    /// </summary>
    public TimeSpan DecodeTime => new(Volatile.Read(ref _decodeTicks));

    internal void FinishedLoading(Texture texture, TimeSpan decode)
    {
        Volatile.Write(ref _decodeTicks, decode.Ticks);
        Volatile.Write(ref _texture, texture);
    }

    internal void CouldNotLoad(Exception failure) => Volatile.Write(ref _failure, failure);
}
