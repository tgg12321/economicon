// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// A picture on the GPU that sprites draw parts of, made from RGBA pixels given in code by
/// <see cref="IRenderer.CreateTexture"/>. Its pixels reach the GPU over the frames after it was made, so it
/// is drawn once <see cref="IsReady"/>; until then a sprite of it is skipped and counted in the frame's
/// report. Rows of it can be written again later (<see cref="IRenderer.WriteTexture"/>), which it keeps being
/// drawn through. Dispose it once it is ready and carrying no write, and before its <see cref="App"/>.
/// </summary>
public sealed unsafe class Texture : IDisposable, IWaitingToUpload<Texture>
{
    private readonly App _app;
    internal App DeviceOwner => _app;
    private Renderer? _owner;

    // The pixels the upload thread copies, which the caller leaves unchanged until they have reached the GPU.
    private ReadOnlyMemory<byte> _pixels;

    private SDL_GPUTexture* _texture;

    // The rows being carried to the GPU: the whole texture when it was made, the written rows afterwards.
    private int _firstRow;
    private int _rowsToCarry;

    // How much of them has reached the GPU: the rows the upload thread has copied into staging memory, which
    // only it touches, and the rows the GPU has copied in, which only a frame touches.
    private int _rowsStaged;
    private int _rowsUploaded;
    private bool _ready;

    // Writes the caller has given, counted by the thread that gives them, and writes a frame has had the GPU
    // copy in. They differ while one is being carried, which is what keeps a second write from overtaking it.
    private long _writesGiven;
    private long _writesFinished;

    // When it joined the upload thread's queue, and how long it took from there to be ready: one timestamp
    // and one elapsed time a texture, so a frame that finishes an upload pays no measurable cost for them.
    private long _queuedToUpload;
    private long _uploadTicks;

    /// <summary>
    /// Creates the texture on the App's GPU device, its pixels still to be carried there. The renderer has
    /// already judged the size against its limit and the pixels against the size.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the texture.</exception>
    internal Texture(
        App app, int width, int height, ReadOnlyMemory<byte> pixels, Renderer? owner = null, bool mipmaps = false)
    {
        _owner = owner;
        _app = app;
        Width = width;
        Height = height;
        TexelsAcross = 1f / width;
        TexelsDown = 1f / height;
        _pixels = pixels;
        _rowsToCarry = height;
        HasMipmaps = mipmaps;

        var texture = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = OffscreenTarget.Format,
            usage = mipmaps
                ? SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET
                : SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = mipmaps ? (uint)BitOperations.Log2((uint)Math.Max(width, height)) + 1 : 1,
        };
        _texture = SDL_CreateGPUTexture(app.Device, &texture);
        if (_texture is null)
        {
            throw GpuCommands.Failure($"create a {width} by {height} texture");
        }
    }

    internal bool HasMipmaps { get; }

    internal bool IsLastToCarry(int row) => row == _firstRow + _rowsToCarry;

    public int Width { get; }

    public int Height { get; }

    // One texel as a fraction of the texture, kept rather than divided for: a frame of 100,000 sprites turns
    // four texel edges into texture coordinates for every one of them, and four divisions a sprite cost
    // 0.14 ms of the frame where four multiplications cost nothing measurable (progress.md, T8).
    internal float TexelsAcross { get; }

    internal float TexelsDown { get; }

    /// <summary>
    /// Whether all of the texture's pixels have reached the GPU, which is when a sprite draws it. A frame
    /// carries at most the renderer's per-frame share of an upload
    /// (<see cref="RendererSettings.UploadBytesPerFrame"/>), so a large texture becomes ready some frames
    /// after it was made.
    /// </summary>
    public bool IsReady => Volatile.Read(ref _ready);

    /// <summary>
    /// Whether rows written by <see cref="IRenderer.WriteTexture"/> are still on their way to the GPU. The
    /// texture goes on being drawn while they are, from the pixels it held before them, so a write shows a
    /// frame or two after it was given; the next write waits until this is false.
    /// </summary>
    public bool IsCarryingAWrite => Volatile.Read(ref _writesGiven) != Volatile.Read(ref _writesFinished);

    /// <summary>How many writes have reached the GPU, for a caller that keeps a texture's rows up to date.</summary>
    public long WritesFinished => Volatile.Read(ref _writesFinished);

    /// <summary>
    /// How long its pixels took to reach the GPU, from joining the upload queue to being ready, or zero
    /// while it is not ready. What a benchmark scene reports for each texture it loaded.
    /// </summary>
    public TimeSpan UploadTime => new(Volatile.Read(ref _uploadTicks));

    /// <summary>Releases the texture's GPU memory.</summary>
    /// <exception cref="InvalidOperationException">Pixels of it are still being carried to the GPU.</exception>
    public void Dispose()
    {
        if (_texture is null)
        {
            return;
        }

        // Submitted rows can be retired here. Rows not yet submitted still need future frames.
        if ((!IsReady || IsCarryingAWrite) && _owner?.UploadsStopped != true)
        {
            _owner?.WaitForSubmittedFrames();
        }

        // The upload thread may be reading these pixels into staging memory right now, and a frame may hold
        // a copy of them for the GPU to run: releasing the texture under either would read freed memory.
        if ((!IsReady || IsCarryingAWrite) && _owner?.UploadsStopped != true)
        {
            throw new InvalidOperationException(
                $"Pixels of this {Width} by {Height} texture are still being carried to the GPU: run frames until it is ready and carrying no write before disposing it.");
        }

        Release();
    }

    // What Dispose does once it is safe, and what the renderer does to the textures it loaded itself: there
    // the uploader has already stopped and every frame it submitted has finished, so a texture still carrying
    // pixels is as safe to release as a ready one.
    internal void Release()
    {
        if (_texture is null)
        {
            return;
        }

        SDL_ReleaseGPUTexture(_app.Device, _texture);
        _texture = null;
    }

    internal SDL_GPUTexture* Handle => _texture;

    internal int BytesPerRow => Width * OffscreenTarget.BytesPerPixel;

    /// <summary>Starts the clock on its upload, as it joins the upload thread's queue.</summary>
    internal void QueuedToUpload() => Volatile.Write(ref _queuedToUpload, Stopwatch.GetTimestamp());

    /// <summary>Rows whose pixels the upload thread has still to copy into staging memory.</summary>
    internal int RowsLeftToStage => _rowsToCarry - _rowsStaged;

    /// <summary>The next texture waiting for the upload thread, which queues them without allocating.</summary>
    Texture? IWaitingToUpload<Texture>.NextWaitingToUpload { get; set; }

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_texture is null, this);

    /// <summary>Whether the rectangle lies inside the texture and covers at least one texel.</summary>
    internal bool Holds(TexelRect rect) =>
        rect.Left >= 0 && rect.Top >= 0 && rect.Width > 0 && rect.Height > 0
        && rect.Left + rect.Width <= Width && rect.Top + rect.Height <= Height;

    /// <summary>
    /// Copies the next rows of the texture's pixels into the GPU's staging memory, on the upload thread, and
    /// says which row of the texture they start at.
    /// </summary>
    internal int StageNextRows(Span<byte> staging, int rows)
    {
        var staged = _rowsStaged;
        _pixels.Span.Slice(staged * BytesPerRow, rows * BytesPerRow).CopyTo(staging);
        _rowsStaged = staged + rows;
        return _firstRow + staged;
    }

    /// <summary>
    /// Takes rows to carry to the GPU in place of the ones there, on the thread that runs frames, which has
    /// seen the texture ready and carrying no write. The renderer has judged the rows and the pixels.
    /// </summary>
    internal void Write(Renderer owner, int firstRow, int rows, ReadOnlyMemory<byte> pixels)
    {
        _pixels = pixels;
        _owner = owner;
        _firstRow = firstRow;
        _rowsToCarry = rows;
        _rowsStaged = 0;
        _rowsUploaded = 0;

        // Written last: the upload thread is handed the texture after this, and the count is what tells the
        // caller and Dispose that a write is in flight.
        Volatile.Write(ref _writesGiven, _writesGiven + 1);
    }

    /// <summary>
    /// Takes the rows a frame has now had the GPU copy in. Once they are all in, the texture is ready (or its
    /// write has landed) and its pixels are let go: the caller may change or free them from then on.
    /// </summary>
    internal void RowsUploaded(int rows)
    {
        _rowsUploaded += rows;
        if (_rowsUploaded < _rowsToCarry)
        {
            return;
        }

        _pixels = default;
        if (!_ready)
        {
            Volatile.Write(ref _uploadTicks, Stopwatch.GetElapsedTime(Volatile.Read(ref _queuedToUpload)).Ticks);
            Volatile.Write(ref _ready, true);
            return;
        }

        Volatile.Write(ref _writesFinished, _writesFinished + 1);
    }
}
