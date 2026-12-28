// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// A window a frame draws into and which shows what was drawn, in step with the display's refresh. Made by
/// <see cref="IRenderer.CreateWindowTarget"/>; dispose it before its <see cref="Window"/>.
/// </summary>
/// <remarks>
/// A frame draws into a picture of the window's own pixel size and that picture is copied onto the window at
/// the end of the frame, so the frame's passes, camera and batches are the offscreen ones and the last frame
/// shown can be read back (progress.md, T10). The window's images cannot be read from themselves.
/// </remarks>
public sealed unsafe class WindowTarget : IDisposable
{
    internal delegate bool AcquireImage(SDL_GPUCommandBuffer* commands, SDL_Window* window, SDL_GPUTexture** image, uint* width, uint* height);

    private readonly AcquireImage _acquire;
    private readonly App _app;
    private readonly SDL_GPUTextureFormat _depthFormat;
    private readonly Window _window;
    private OffscreenTarget? _picture;

    /// <summary>
    /// Claims the window for the App's GPU device and makes the first picture. The renderer has already
    /// judged the window's pixel size against its limit.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not give the window a swapchain.</exception>
    internal WindowTarget(App app, Window window, SDL_GPUTextureFormat depthFormat, AcquireImage? acquire = null)
    {
        _app = app;
        _depthFormat = depthFormat;
        _window = window;
        _acquire = acquire ?? (static (commands, handle, image, width, height) =>
            SDL_WaitAndAcquireGPUSwapchainTexture(commands, handle, image, width, height));
        if (!SDL_ClaimWindowForGPUDevice(app.Device, window.ForTheGpu))
        {
            throw GpuCommands.Failure("give the window a swapchain on the GPU device");
        }

        _picture = new OffscreenTarget(app, window.WidthInPixels, window.HeightInPixels, copiedOn: true, depthFormat);
    }

    /// <summary>The width in pixels of the window's drawing area, as of the last frame begun.</summary>
    public int Width => Picture.Width;

    /// <summary>The height in pixels of the window's drawing area, as of the last frame begun.</summary>
    public int Height => Picture.Height;

    /// <summary>
    /// How many pixels the window's display puts on a point, so a caller that cannot see the window can size
    /// interface by it.
    /// </summary>
    /// <exception cref="PlatformException">SDL does not know the window's display.</exception>
    public float DisplayScale => _window.DisplayScale;

    // The window's own pixel size right now, which a frame reads to judge against the renderer's limit and
    // to make this frame's picture. The public size above is the picture's, so it keeps agreeing with the
    // buffer ReadPixels asks for.
    internal int WidthInPixels => _window.WidthInPixels;

    internal int HeightInPixels => _window.HeightInPixels;

    /// <summary>
    /// Copies the pixels of the frame the window last showed, top row first, into a buffer of exactly
    /// <see cref="Width"/> by <see cref="Height"/> by <see cref="OffscreenTarget.BytesPerPixel"/> bytes.
    /// </summary>
    /// <exception cref="ArgumentException">The buffer is not the window's size.</exception>
    /// <exception cref="PlatformException">SDL could not download the pixels.</exception>
    public void ReadPixels(Span<byte> pixels) => Picture.ReadPixels(pixels);

    /// <summary>Releases the window's swapchain, after which the window can be disposed.</summary>
    public void Dispose()
    {
        if (_picture is null)
        {
            return;
        }

        _picture.Dispose();
        _picture = null;
        SDL_ReleaseWindowFromGPUDevice(_app.Device, _window.ForTheGpu);
    }

    /// <summary>
    /// The picture holding the frame the window last showed, for a capture to read. Never remade here: a
    /// capture answers the picture that was presented, so a resize since then belongs to the next frame.
    /// </summary>
    internal OffscreenTarget PictureJustPresented => Picture;

    /// <summary>
    /// The picture the frame draws into, made again whenever the window's pixel size has changed since the
    /// last frame. SDL rebuilds the window's own images from the resize event, so nothing here does.
    /// </summary>
    internal OffscreenTarget PictureOfTheWindow()
    {
        var picture = Picture;
        var width = _window.WidthInPixels;
        var height = _window.HeightInPixels;
        if (picture.Width == width && picture.Height == height)
        {
            return picture;
        }

        _picture = null;
        picture.Dispose();
        _picture = new OffscreenTarget(_app, width, height, copiedOn: true, _depthFormat);
        return _picture;
    }

    /// <summary>
    /// Puts the frame just drawn on the window, which SDL shows when the command buffer is submitted, and
    /// answers how long the frame blocked waiting for the window to hand it that image. A window with no
    /// image to give (one that is minimized, or that already has every frame in flight) is not an error:
    /// that frame is simply not shown, and the wait for the answer still counts.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not reach the window's swapchain.</exception>
    internal TimeSpan Present(SDL_GPUCommandBuffer* commands)
    {
        SDL_GPUTexture* image;
        uint width;
        uint height;

        // The acquire blocks until the display has an image free, which is the display's pacing and not the
        // engine's work, so it is timed here and nowhere wider: everything else in the frame would be in the
        // span as well (FrameReport.WaitedForTheWindowsNextImage, and the T1 decision record).
        var blocked = Stopwatch.GetTimestamp();
        var acquired = _acquire(commands, _window.ForTheGpu, &image, &width, &height);
        var waited = Stopwatch.GetElapsedTime(blocked);
        if (!acquired)
        {
            throw GpuCommands.Failure("wait for the window's next image");
        }

        if (image is not null)
        {
            Picture.BlitOnto(commands, image, (int)width, (int)height);
        }

        return waited;
    }

    private OffscreenTarget Picture
    {
        get
        {
            ObjectDisposedException.ThrowIf(_picture is null, this);
            return _picture;
        }
    }
}
