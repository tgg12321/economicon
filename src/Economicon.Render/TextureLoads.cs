// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;

namespace Economicon.Render;

/// <summary>
/// Turns <c>pack:name</c> IDs into textures on a thread of its own: it reads the art file, decodes it,
/// premultiplies its alpha and hands the pixels to the uploader, so no frame waits for a file or a decode.
/// </summary>
/// <remarks>
/// One load at a time, in the order they were asked for. A 1024 by 1024 picture decodes in 3.7 ms, 4 MiB of
/// pixels (the measurements in work/m4-pack-art/progress.md, T1), where the uploader carries 2 MiB a frame, so
/// one thread decodes close to four times faster than the GPU can be fed, and a second would only hold more
/// decoded pixels in memory at once and take another core from the game.
/// </remarks>
internal sealed partial class TextureLoads : IDisposable
{
    private readonly App _app;
    private readonly ArtSource _source;
    private readonly TextureUploads _uploads;
    private readonly PngDecoder _decoder;
    private readonly JsonLinesLogger _logger;

    // What the two threads share: the queue, the handles asked for so far and the counts the frame report
    // reads. Held for the handover alone, never while a file is read or decoded.
    private readonly object _gate = new();
    private readonly Queue<ArtTexture> _waiting = new();
    private readonly Dictionary<NamespacedId, ArtTexture> _asked = [];
    private readonly Thread _thread;

    private bool _started;
    private bool _stopping;

    // 1 while a texture is being loaded, so a wait knows the queue being empty is not the end of the work.
    private int _loading;

    private int _pending;
    private int _loaded;
    private int _failed;
    private int _threadThatLoaded;

    internal TextureLoads(
        App app, ArtSource source, TextureUploads uploads, int maxTextureSize, JsonLinesLogger logger)
    {
        _app = app;
        _source = source;
        _uploads = uploads;
        _logger = logger;

        // A picture larger than a texture this renderer could hold is refused from its header, before a byte
        // of its pixels is decoded.
        _decoder = new PngDecoder(new PngLimits { MaxDimension = maxTextureSize });

        _thread = new Thread(LoadTextures)
        {
            IsBackground = true,
            Name = "economicon:texture-loads",
        };
        _thread.Start();

        // Starting a thread allocates on it, once. Charged to the caller here, never to a measured frame
        // (PictureWrites has the same handshake and the reason behind it).
        lock (_gate)
        {
            while (!_started)
            {
                Monitor.Wait(_gate);
            }
        }
    }

    /// <summary>How many textures are waiting to be loaded or are being loaded now.</summary>
    internal int TexturesPending => Volatile.Read(ref _pending);

    /// <summary>How many textures have been decoded and handed to the uploader.</summary>
    internal int TexturesLoaded => Volatile.Read(ref _loaded);

    /// <summary>How many textures could not be loaded.</summary>
    internal int TexturesFailed => Volatile.Read(ref _failed);

    /// <summary>The managed id of the thread that last read and decoded an art file, which a test compares with its own.</summary>
    internal int ThreadThatLoadedTheLastTexture => Volatile.Read(ref _threadThatLoaded);

    /// <summary>
    /// The handle for <paramref name="id"/>, queued to be loaded if this is the first time it is asked for and
    /// the same handle every time after, so a file is read once however many sprites use it.
    /// </summary>
    internal ArtTexture Load(NamespacedId id)
    {
        lock (_gate)
        {
            if (_asked.TryGetValue(id, out var already))
            {
                return already;
            }

            var art = new ArtTexture(id);
            _asked.Add(id, art);
            _waiting.Enqueue(art);
            _pending = _waiting.Count + _loading;
            Monitor.Pulse(_gate);
            return art;
        }
    }

    /// <summary>Waits until every texture asked for has loaded or failed.</summary>
    internal void WaitForEveryTexture()
    {
        lock (_gate)
        {
            while (_waiting.Count + _loading > 0)
            {
                Monitor.Wait(_gate);
            }
        }
    }

    /// <summary>Finishes the load in flight, so no texture is left half decoded, and stops the thread.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _stopping = true;
            Monitor.PulseAll(_gate);
        }

        _thread.Join();
    }

    /// <summary>
    /// Releases every texture loaded, which the renderer owns. Called once the uploader has stopped, so no
    /// texture is released while its pixels are still being carried to the GPU.
    /// </summary>
    internal void ReleaseEveryTexture()
    {
        foreach (var art in _asked.Values)
        {
            art.Loaded?.Release();
        }
    }

    // The loading thread: one texture at a time, in the order they were asked for, until it is disposed.
    private void LoadTextures()
    {
        lock (_gate)
        {
            _started = true;
            Monitor.PulseAll(_gate);
        }

        while (true)
        {
            ArtTexture art;
            lock (_gate)
            {
                while (!_stopping && _waiting.Count == 0)
                {
                    Monitor.Wait(_gate);
                }

                if (_stopping)
                {
                    return;
                }

                art = _waiting.Dequeue();
                _loading = 1;
                _pending = _waiting.Count + _loading;
            }

            var failed = LoadOneTexture(art);

            lock (_gate)
            {
                _loading = 0;
                _pending = _waiting.Count;
                if (failed)
                {
                    _failed++;
                }
                else
                {
                    _loaded++;
                }

                Volatile.Write(ref _threadThatLoaded, Environment.CurrentManagedThreadId);
                Monitor.PulseAll(_gate);
            }
        }
    }

    // True if the texture could not be loaded. This thread cannot throw: an exception on it would take the
    // process down, and everything it touches here comes from outside the engine (the art source is the
    // host's own code and the file is untrusted pack data), so whatever either raises is left on the handle
    // for the caller to read and in the log, and the frames carry on without that texture's sprites.
    private bool LoadOneTexture(ArtTexture art)
    {
        var file = "(none)";
        try
        {
            var artFile = _source(art.Id);
            file = artFile.Name;

            var started = Stopwatch.GetTimestamp();
            PngImage picture;
            using (artFile.Bytes)
            {
                picture = _decoder.Read(artFile.Bytes, artFile.Name);
            }

            Premultiply(picture.Pixels.Span);
            var decoded = Stopwatch.GetElapsedTime(started);

            var texture = new Texture(_app, picture.Width, picture.Height, picture.Pixels);
            art.FinishedLoading(texture, decoded);
            _uploads.Add(texture);
            TextureLoaded(
                _logger,
                art.Id.ToString(),
                art.Id.Pack,
                file,
                picture.Width,
                picture.Height,
                (long)decoded.TotalMicroseconds);
            return false;
        }
        catch (Exception failed)
        {
            art.CouldNotLoad(
                new InvalidOperationException(
                    $"Could not load the texture {art.Id} from {file}: {failed.Message}", failed));
            TextureLoadFailed(_logger, art.Id.ToString(), art.Id.Pack, file, failed.Message);
            return true;
        }
    }

    // PNG files carry straight alpha and every colour this engine draws is premultiplied (the blending record
    // in work/m4-render-core/progress.md, T3), so each channel is multiplied by its texel's alpha here, in the
    // decoder's own buffer: a second buffer would be another copy of every picture loaded for the collector.
    private static void Premultiply(Span<byte> pixels)
    {
        for (var texel = 0; texel < pixels.Length; texel += OffscreenTarget.BytesPerPixel)
        {
            var alpha = pixels[texel + 3];
            if (alpha == 255)
            {
                continue;
            }

            pixels[texel] = Multiplied(pixels[texel], alpha);
            pixels[texel + 1] = Multiplied(pixels[texel + 1], alpha);
            pixels[texel + 2] = Multiplied(pixels[texel + 2], alpha);
        }
    }

    // Rounded to nearest, so white at half alpha premultiplies to the 128 the blending record's own numbers
    // are written with.
    private static byte Multiplied(byte channel, byte alpha) => (byte)(((channel * alpha) + 127) / 255);

    [LogMessage(
        LogLevel.Information,
        "Loaded the texture {Id} from pack {Pack}, file {File}: {Width} by {Height} pixels, decoded in {DecodeMicroseconds} microseconds")]
    private static partial void TextureLoaded(
        JsonLinesLogger logger,
        string id,
        string pack,
        string file,
        long width,
        long height,
        long decodeMicroseconds);

    [LogMessage(
        LogLevel.Error,
        "Could not load the texture {Id} from pack {Pack}, file {File}: {Reason}")]
    private static partial void TextureLoadFailed(
        JsonLinesLogger logger, string id, string pack, string file, string reason);
}
