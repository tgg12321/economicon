// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mercator.Core;
using Mercator.Render;
using static Mercator.Host.MediaFoundation;

namespace Mercator.Host.Tests;

/// <summary>
/// A finished recording read back: a video by Windows' own decoder, a folder of pictures file by file. It keeps
/// the colour of a few places of every frame and the time the frame is shown at.
/// </summary>
internal sealed unsafe partial class RecordedVideo
{
    private const uint FirstVideo = 0xFFFF_FFFC;
    private const uint EndOfFile = 2;

    internal int Width { get; private init; }

    internal int Height { get; private init; }

    internal List<TimeSpan> Times { get; } = [];

    internal List<Rgba[]> Colours { get; } = [];

    internal TimeSpan Length { get; private set; }

    internal static RecordedVideo Read(RecordingStatus recording, params (int X, int Y)[] places)
    {
        var video = new RecordedVideo { Width = recording.Width, Height = recording.Height };
        if (Directory.Exists(recording.Path))
        {
            video.ReadPictures(recording, places);
        }
        else if (OperatingSystem.IsWindows())
        {
            video.ReadTheFile(recording.Path, places);
        }

        return video;
    }

    private void ReadPictures(RecordingStatus recording, (int X, int Y)[] places)
    {
        foreach (var file in Directory.GetFiles(recording.Path).Order(StringComparer.Ordinal))
        {
            var picture = new PngDecoder().Read(File.ReadAllBytes(file), file);
            Times.Add(Length);
            Length = TimeSpan.FromTicks(Times.Count * TimeSpan.TicksPerSecond / recording.PicturesPerSecond);
            Colours.Add([.. places.Select(place =>
            {
                var at = ((place.Y * picture.Width) + place.X) * 4;
                var pixel = picture.Pixels.Span.Slice(at, 4);
                return new Rgba(pixel[0], pixel[1], pixel[2], pixel[3]);
            })]);
        }
    }

    [SupportedOSPlatform("windows")]
    private void ReadTheFile(string path, (int X, int Y)[] places)
    {
        Start();
        nint reader = 0;
        nint type = 0;
        try
        {
            Check(MFCreateSourceReaderFromURL(path, 0, out reader), "open the video");
            type = NewVideoType(Nv12, Width, Height, 1);
            Check(
                ((delegate* unmanaged<nint, uint, uint*, nint, int>)Slot(reader, 7))(reader, FirstVideo, null, type),
                "decode the video");
            while (ReadAFrame(reader, places))
            {
            }
        }
        finally
        {
            Release(ref type);
            Release(ref reader);
            Stop();
        }
    }

    [SupportedOSPlatform("windows")]
    private bool ReadAFrame(nint reader, (int X, int Y)[] places)
    {
        uint stream;
        uint flags;
        long time;
        nint sample = 0;
        Check(
            ((delegate* unmanaged<nint, uint, uint, uint*, uint*, long*, nint*, int>)Slot(reader, 9))(
                reader, FirstVideo, 0, &stream, &flags, &time, &sample),
            "read a frame");
        if (sample != 0)
        {
            long duration;
            Check(((delegate* unmanaged<nint, long*, int>)Slot(sample, 37))(sample, &duration), "time a frame");
            Times.Add(new TimeSpan(time));
            Length = new TimeSpan(time + duration);
            Colours.Add(ColoursOf(sample, places));
            Release(ref sample);
        }

        return (flags & EndOfFile) == 0;
    }

    [SupportedOSPlatform("windows")]
    private Rgba[] ColoursOf(nint sample, (int X, int Y)[] places)
    {
        nint buffer;
        Check(((delegate* unmanaged<nint, nint*, int>)Slot(sample, 41))(sample, &buffer), "join a frame");
        byte* memory;
        uint bytes;
        Check(
            ((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Slot(buffer, 3))(buffer, &memory, null, &bytes),
            "open a frame");
        var rows = (int)(bytes * 2 / 3 / Width);
        var colours = new Rgba[places.Length];
        for (var at = 0; at < places.Length; at++)
        {
            var (x, y) = places[at];
            var colour = memory + (rows * Width) + (y / 2 * Width) + (x & ~1);
            colours[at] = Colour(memory[(y * Width) + x], colour[0], colour[1]);
        }

        _ = ((delegate* unmanaged<nint, int>)Slot(buffer, 4))(buffer);
        Release(ref buffer);
        return colours;
    }

    private static Rgba Colour(byte brightness, byte u, byte v)
    {
        var y = (brightness - 16) * 255 / 219.0;
        var blue = (u - 128) * 255 / 224.0;
        var red = (v - 128) * 255 / 224.0;
        return new Rgba(
            Channel(y + (1.5748 * red)), Channel(y - (0.1873 * blue) - (0.4681 * red)), Channel(y + (1.8556 * blue)), 255);
    }

    private static byte Channel(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);

    [LibraryImport("mfreadwrite.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MFCreateSourceReaderFromURL(string path, nint attributes, out nint reader);
}
