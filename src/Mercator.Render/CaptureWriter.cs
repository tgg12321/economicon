// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;

namespace Mercator.Render;

/// <summary>
/// Turns a capture whose pixels have come back from the GPU into a PNG file, on the capture thread.
/// </summary>
/// <remarks>
/// It never throws: an exception on the capture thread would take the process down, so what SDL or the file
/// system said is returned for the thread that asked for the capture to throw at its next wait.
/// </remarks>
internal sealed unsafe class CaptureWriter(App app, PictureDestination destination)
{
    private readonly PngEncoder _encoder = new();

    /// <summary>
    /// Maps <paramref name="slot"/>'s downloaded pixels, encodes them and writes them where its path says,
    /// or returns why that could not be done.
    /// </summary>
    internal Exception? Write(CaptureSlot slot)
    {
        try
        {
            var downloaded = slot.Map(app.Device);
            if (downloaded is null)
            {
                return GpuCommands.Failure("map a capture's download buffer");
            }

            try
            {
                var bytes = slot.Width * slot.Height * OffscreenTarget.BytesPerPixel;
                var pixels = new ReadOnlySpan<byte>(downloaded, bytes);
                if (slot.Arrived is { } arrived)
                {
                    arrived(pixels, slot.Width, slot.Height, slot.Number);
                    return null;
                }

                using var picture = destination(slot.Path);
                _encoder.WriteRgba(picture, slot.Width, slot.Height, pixels);
            }
            finally
            {
                slot.Unmap(app.Device);
            }

            return null;
        }
        catch (IOException failed)
        {
            return failed;
        }
        catch (UnauthorizedAccessException failed)
        {
            return failed;
        }
        catch (PlatformException failed)
        {
            return failed;
        }
    }

    /// <summary>The default destination: the file at the path the capture was given, created or overwritten.</summary>
    internal static FileStream OpenTheFileAt(string path) =>
        new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
}
