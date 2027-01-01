// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

public sealed partial class FrameCaptures
{
    /// <summary>
    /// Captures the pixels <paramref name="source"/> holds for <paramref name="arrived"/>, scaled onto
    /// <paramref name="scaledOnto"/> where one is given. False when every slot is busy: no frame waits.
    /// </summary>
    public bool TryCapturePixels(
        OffscreenTarget source, long number, FramePixelsArrived arrived, OffscreenTarget? scaledOnto = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(arrived);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fits = scaledOnto is null || (scaledOnto.Width == source.Width && scaledOnto.Height == source.Height);
        return TryTake(
            fits ? source : scaledOnto!, fits ? null : source, string.Empty, captured: null, arrived, number);
    }

    /// <summary>The pixels of the frame a window shows, as <see cref="TryCapturePixels"/> takes them.</summary>
    public bool TryCapturePixelsOfTheFrameShown(
        WindowTarget window, long number, FramePixelsArrived arrived, OffscreenTarget? scaledOnto = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        return TryCapturePixels(window.PictureJustPresented, number, arrived, scaledOnto);
    }

    /// <summary>Waits until a capture begun on this thread would be taken. For a caller with no frame to keep.</summary>
    public void WaitForASlot()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            while (_outstanding == _slots.Length)
            {
                Monitor.Wait(_gate);
            }
        }
    }
}
