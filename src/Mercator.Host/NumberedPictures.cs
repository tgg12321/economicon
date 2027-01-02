// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Mercator.Core;

namespace Mercator.Host;

/// <summary>A folder of numbered PNG files, for where there is no video encoder.</summary>
internal sealed class NumberedPictures : VideoEncoder
{
    private const uint Opaque = 0xFF00_0000;

    private readonly PngEncoder _encoder = new();
    private readonly uint[] _picture;
    private long _next;
    private long _written;

    internal NumberedPictures(RecordingPlan plan)
        : base(plan)
    {
        _picture = new uint[plan.Width * plan.Height];
        KeptAt = FirstFreeName(Path.ChangeExtension(plan.Path, null));
        Unfinished = KeptAt + UnfinishedEnding;
        Directory.CreateDirectory(Unfinished);
    }

    internal override string Name => "numbered PNG pictures";

    internal override string KeptAt { get; }

    internal override string Unfinished { get; }

    internal override string? Message => Plan.Settings.Encoder == RecordingEncoder.Pictures
        ? null
        : "There is no video encoder here, so the recording is a folder of numbered pictures. An ffmpeg makes them "
            + $"a video: ffmpeg -framerate {Plan.Rate.ToString(CultureInfo.InvariantCulture)} -i frame-%06d.png "
            + "-pix_fmt yuv420p video.mp4";

    internal override (long Written, long MayFollow) Bytes => (_written, 0);

    internal override void Write(ReadOnlySpan<byte> rgba, long number)
    {
        RepeatUpTo(number);
        var pixels = MemoryMarshal.Cast<byte, uint>(rgba)[.._picture.Length];
        for (var at = 0; at < pixels.Length; at++)
        {
            _picture[at] = pixels[at] | Opaque;
        }

        using var file = new FileStream(FileOf(_next), FileMode.CreateNew, FileAccess.Write);
        _encoder.WriteRgba(file, Plan.Width, Plan.Height, MemoryMarshal.AsBytes(_picture.AsSpan()));
        _written += file.Length;
        _next++;
    }

    internal override void Finish(long end) => RepeatUpTo(end);

    internal override void Keep() => Directory.Move(Unfinished, KeptAt);

    internal override void Abandon()
    {
        for (var number = 0L; number <= _next; number++)
        {
            File.Delete(FileOf(number));
        }

        Directory.Delete(Unfinished);
    }

    public override void Dispose()
    {
    }

    private string FileOf(long number) =>
        Path.Combine(Unfinished, string.Create(CultureInfo.InvariantCulture, $"frame-{number:D6}.png"));

    private void RepeatUpTo(long number)
    {
        for (; _next > 0 && _next < number; _next++)
        {
            File.Copy(FileOf(_next - 1), FileOf(_next));
            _written += new FileInfo(FileOf(_next)).Length;
        }
    }

    private static string FirstFreeName(string wanted)
    {
        var name = wanted;
        for (var number = 2; Path.Exists(name) || Path.Exists(name + UnfinishedEnding); number++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{wanted}-{number}");
        }

        return name;
    }
}
