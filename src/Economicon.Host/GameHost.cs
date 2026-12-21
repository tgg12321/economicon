// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.Host;

/// <summary>Construct, run and dispose on the program's main thread. The caller owns the log.</summary>
public sealed class GameHost : IDisposable
{
    private readonly int _owner = Environment.CurrentManagedThreadId;
    private readonly JsonLinesLogger _logger;
    private readonly App _app;
    private readonly Renderer _renderer;
    private readonly EventPump _events;
    private readonly Window? _window;
    private readonly WindowTarget? _screen;
    private readonly OffscreenTarget? _offscreen;
    private bool _disposed;

    /// <summary>Use a null title for offscreen rendering. Windows start hidden unless requested.</summary>
    public GameHost(
        JsonLinesLog log, RendererSettings settings, int width, int height,
        string? windowTitle = null, bool visible = false, bool focusable = true)
    {
        ArgumentNullException.ThrowIfNull(log);
        _logger = log.CreateLogger("Host");
        // App defaults to offscreen on Windows and Linux, which cannot supply a swapchain.
        _app = new App(videoDriver: windowTitle is null ? null : "windows,cocoa,wayland,x11");
        try
        {
            _events = new EventPump(_app, _logger);
            _renderer = new Renderer(_app, settings, log);
            if (windowTitle is null)
            {
                _offscreen = _renderer.CreateOffscreenTarget(width, height);
            }
            else
            {
                _window = new Window(_app, windowTitle, width, height, visible, focusable, log: _logger);
                _screen = _renderer.CreateWindowTarget(_window);
            }

            _logger.Write(LogLevel.Information, "Host started on thread {Thread}", _owner);
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>Width and height in pixels of the last picture.</summary>
    public (int Width, int Height) Size
    {
        get
        {
            RequireOwner();
            return _screen is null ? (_offscreen!.Width, _offscreen.Height) : (_screen.Width, _screen.Height);
        }
    }

    /// <summary>Requests a new logical window size. The next frame uses the actual pixel size.</summary>
    public void Resize(int width, int height)
    {
        RequireOwner();
        (_window ?? throw new InvalidOperationException("An offscreen host has no window.")).Resize(width, height);
    }

    /// <summary>Pumps events and submits a picture. The report is reused on the next frame.</summary>
    public FrameReport NextFrame(Rgba clear)
    {
        RequireOwner();
        _events.NextFrame();
        if (_screen is null)
        {
            _renderer.BeginFrame(_offscreen!, clear, clears: 1);
        }
        else
        {
            _renderer.BeginFrame(_screen, clear, clears: 1);
        }

        return _renderer.EndFrame();
    }

    /// <summary>Downloads the last picture into an exactly sized RGBA buffer.</summary>
    public void ReadPixels(Span<byte> pixels)
    {
        RequireOwner();
        if (_screen is null)
        {
            _offscreen!.ReadPixels(pixels);
        }
        else
        {
            _screen.ReadPixels(pixels);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        RequireOwner();
        _disposed = true;
        Release();
        _logger.Write(LogLevel.Information, "Host stopped on thread {Thread}", _owner);
    }

    private void RequireOwner()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_owner != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException($"This host belongs to thread {_owner}.");
        }
    }

    private void Release()
    {
        // Drain GPU submissions before releasing the target. Construction may have failed partway.
        _renderer?.Dispose();
        _screen?.Dispose();
        _offscreen?.Dispose();
        _window?.Dispose();
        _app.Dispose();
    }
}
