// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.Host;

/// <summary>
/// Looking at the picture the host is showing: reading its pixels here, or writing the frame it last
/// submitted to a file while the frames go on. Neither draws a frame of its own.
/// </summary>
public sealed partial class GameHost
{
    // One screenshot at a time: a second slot would only hold another copy of the same frame, and a host that
    // is never asked for one starts no capture thread at all.
    private FrameCaptures? _captures;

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

    /// <summary>
    /// Begins writing the frame this host last submitted to <paramref name="path"/> as a PNG, answering
    /// whether a capture was free to take it. No frame is drawn for it: what the host last showed is what the
    /// file gets, at that frame's own pixel size even if the window is resized before it is written.
    /// <paramref name="captured"/> is called on the capture's own thread once the file is complete.
    /// </summary>
    /// <param name="path">Where the PNG is written.</param>
    /// <param name="captured">What the capture tells once the file is complete, on its own thread.</param>
    /// <param name="frame">
    /// Which submitted frame the file holds, so an answer naming the picture names the frame it is of.
    /// </param>
    /// <exception cref="InvalidOperationException">No frame has been drawn to capture.</exception>
    public bool TryCaptureFrame(string path, FrameCaptured captured, out long frame)
    {
        RequireOwner();
        if (Report.Render is null)
        {
            throw new InvalidOperationException("Draw a frame before capturing one.");
        }

        frame = Report.Render.SubmittedFrame;

        _captures ??= new FrameCaptures(_app, capacity: 1);
        return _screen is null
            ? _captures.TryCapture(_offscreen!, path, captured)
            : _captures.TryCaptureTheFrameShown(_screen, path, captured);
    }
}
