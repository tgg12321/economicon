// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static Mercator.Host.MediaFoundation;

namespace Mercator.Host;

/// <summary>H.264 in an .mp4 by the encoder Windows has: the graphics card's own, or the one on the processor.</summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class WindowsVideoEncoder : VideoEncoder
{
    private const long TicksASecond = 10_000_000;
    private const uint HighProfile = 100;
    private const uint VaryingUpToAPeak = 1;
    private const double PeakOverMean = 1.25;
    private const double LongestWaitForACount = 2;

    private nint _writer;
    private nint _held;
    private long _heldNumber;
    private long _given;
    private uint _stream;
    private bool _started;
    private (long Written, long MayFollow) _bytes;

    internal WindowsVideoEncoder(RecordingPlan plan, bool onTheGraphicsCard)
        : base(plan)
    {
        try
        {
            Start();
            _started = true;
            Open(onTheGraphicsCard);
            Name = EncoderInUse(out var hardware);
            if (onTheGraphicsCard && !hardware)
            {
                throw new IOException("The graphics card has no video encoder Windows can use.");
            }

            Check(
                ((delegate* unmanaged<nint, int>)Slot(_writer, WriterSlot.BeginWriting))(_writer),
                "start the video encoder");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal override string Name { get; }

    internal override (long Written, long MayFollow) Bytes => _bytes;

    internal override void Write(ReadOnlySpan<byte> rgba, long number)
    {
        var sample = SampleOf(rgba);
        WriteTheHeldPicture(number);
        _held = sample;
        _heldNumber = number;
        _given++;
        CountTheBytes();
    }

    internal override void Finish(long end)
    {
        WriteTheHeldPicture(end);
        Check(((delegate* unmanaged<nint, int>)Slot(_writer, WriterSlot.Finish))(_writer), "finish the video file");
        Release(ref _writer);
    }

    public override void Dispose()
    {
        Release(ref _held);
        Release(ref _writer);
        if (_started)
        {
            _started = false;
            Stop();
        }
    }

    private void Open(bool onTheGraphicsCard)
    {
        nint options = 0;
        nint encoded = 0;
        nint given = 0;
        nint encoding = 0;
        try
        {
            Check(MFCreateAttributes(out options, 2), "describe a video file");
            Set(options, Key.Container, Key.Mp4);
            Set(options, Key.HardwareAllowed, onTheGraphicsCard ? 1u : 0u);
            Check(
                MFCreateSinkWriterFromURL(Unfinished, 0, options, out _writer), $"create the video file {Unfinished}");

            encoded = NewVideoType(H264, Plan.Width, Plan.Height, Plan.Rate);
            Set(encoded, Key.MeanBitRateOfTheType, (uint)Plan.BitsPerSecond);
            Set(encoded, Key.Profile, HighProfile);
            Set(encoded, Key.KeyframeSpacing, (uint)Plan.KeyframeEvery);
            uint stream;
            Check(
                ((delegate* unmanaged<nint, nint, uint*, int>)Slot(_writer, WriterSlot.AddStream))(
                    _writer, encoded, &stream),
                "make an H.264 video of this size");
            _stream = stream;

            given = NewVideoType(Nv12, Plan.Width, Plan.Height, Plan.Rate);
            Set(given, Key.Stride, (uint)Plan.Width);
            encoding = HowToSpendTheBits();
            Check(
                ((delegate* unmanaged<nint, uint, nint, nint, int>)Slot(_writer, WriterSlot.SetInput))(
                    _writer, _stream, given, encoding),
                "find an encoder for this video");
        }
        finally
        {
            Release(ref options);
            Release(ref encoded);
            Release(ref given);
            Release(ref encoding);
        }
    }

    private nint HowToSpendTheBits()
    {
        Check(MFCreateAttributes(out var encoding, 6), "describe an encoder");
        var mean = (uint)Plan.BitsPerSecond;
        Set(encoding, Key.RateControl, VaryingUpToAPeak);
        Set(encoding, Key.MeanBitRate, mean);
        Set(encoding, Key.PeakBitRate, (uint)(mean * PeakOverMean));
        Set(encoding, Key.PicturesInAGroup, (uint)Plan.KeyframeEvery);
        Set(encoding, Key.PicturesShownBeforeTheyAreRead, 0u);
        Set(encoding, Key.NothingHeldBack, 1u);
        return encoding;
    }

    private nint SampleOf(ReadOnlySpan<byte> rgba)
    {
        var bytes = Nv12Picture.BytesOf(Plan.Width, Plan.Height);
        nint sample = 0;
        nint buffer = 0;
        try
        {
            Check(MFCreateMemoryBuffer((uint)bytes, out buffer), "hold a picture for the encoder");
            byte* memory;
            Check(
                ((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Slot(buffer, BufferSlot.Lock))(
                    buffer, &memory, null, null),
                "open a picture for the encoder");
            Nv12Picture.Convert(rgba, Plan.Width, Plan.Height, new Span<byte>(memory, bytes));
            _ = ((delegate* unmanaged<nint, int>)Slot(buffer, BufferSlot.Unlock))(buffer);
            Check(
                ((delegate* unmanaged<nint, uint, int>)Slot(buffer, BufferSlot.SetLength))(buffer, (uint)bytes),
                "close a picture for the encoder");
            Check(MFCreateSample(out sample), "make a picture for the encoder");
            Check(
                ((delegate* unmanaged<nint, nint, int>)Slot(sample, SampleSlot.AddBuffer))(sample, buffer),
                "fill a picture for the encoder");
            return sample;
        }
        catch
        {
            Release(ref sample);
            throw;
        }
        finally
        {
            Release(ref buffer);
        }
    }

    /// <summary>A picture is held until the next is here, so that it stays on screen over the ones left out.</summary>
    private void WriteTheHeldPicture(long until)
    {
        if (_held == 0)
        {
            return;
        }

        var from = TimeOf(_heldNumber);
        _ = ((delegate* unmanaged<nint, long, int>)Slot(_held, SampleSlot.SetTime))(_held, from);
        _ = ((delegate* unmanaged<nint, long, int>)Slot(_held, SampleSlot.SetDuration))(_held, TimeOf(until) - from);
        var written = ((delegate* unmanaged<nint, uint, nint, int>)Slot(_writer, WriterSlot.WriteSample))(
            _writer, _stream, _held);
        Release(ref _held);
        Check(written, "write the video");
    }

    private long TimeOf(long number) => number * TicksASecond / Plan.Rate;

    /// <summary>Near the largest size the encoder is let catch up, so that the count is close.</summary>
    private void CountTheBytes()
    {
        var reported = ReadTheBytes();
        if (Plan.LargestFileBytes == 0)
        {
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var wait = default(SpinWait);
        while (_given - reported > 1
            && _bytes.Written + _bytes.MayFollow >= Plan.LargestFileBytes
            && Stopwatch.GetElapsedTime(started).TotalSeconds < LongestWaitForACount)
        {
            wait.SpinOnce();
            reported = ReadTheBytes();
        }
    }

    private long ReadTheBytes()
    {
        var statistics = new WriterStatistics { Size = (uint)sizeof(WriterStatistics) };
        var read = ((delegate* unmanaged<nint, uint, WriterStatistics*, int>)Slot(_writer, WriterSlot.Statistics))(
            _writer, _stream, &statistics);
        if (read < 0)
        {
            return _given;
        }

        var written = (long)statistics.BytesProcessed;
        var reported = (long)statistics.SamplesProcessed;
        _bytes = (written, Plan.MostThatMayFollow(_given, reported, written));
        return reported;
    }

    private string EncoderInUse(out bool hardware)
    {
        nint transform = 0;
        nint attributes = 0;
        try
        {
            Guid category;
            var extended = Key.WriterWithTransforms;
            Check(Marshal.QueryInterface(_writer, in extended, out var writer), "name its video encoder");
            var found = ((delegate* unmanaged<nint, uint, uint, Guid*, nint*, int>)Slot(
                writer, WriterSlot.Transform))(writer, _stream, 0, &category, &transform);
            Release(ref writer);
            Check(found, "name its video encoder");
            hardware = ((delegate* unmanaged<nint, nint*, int>)Slot(transform, TransformSlot.Attributes))(
                transform, &attributes) >= 0 && TextOf(attributes, Key.HardwareAddress) is not null;
            return hardware
                ? $"{TextOf(attributes, Key.FriendlyName) ?? "H.264"} on the graphics card"
                : "Windows H.264 on the processor";
        }
        finally
        {
            Release(ref attributes);
            Release(ref transform);
        }
    }

    private static string? TextOf(nint attributes, Guid key)
    {
        char* text;
        uint length;
        var read = ((delegate* unmanaged<nint, Guid*, char**, uint*, int>)Slot(attributes, AttributeSlot.Text))(
            attributes, &key, &text, &length);
        if (read < 0)
        {
            return null;
        }

        var copied = new string(text, 0, (int)length);
        Marshal.FreeCoTaskMem((nint)text);
        return copied;
    }

    private static class Key
    {
        internal static Guid Container => new("150ff23f-4abc-478b-ac4f-e1916fba1cca");

        internal static Guid Mp4 => new("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a");

        internal static Guid HardwareAllowed => new("a634a91c-822b-41b9-a494-4de4643612b0");

        internal static Guid MeanBitRateOfTheType => new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");

        internal static Guid Profile => new("ad76a80b-2d5c-4e0b-b375-64e520137036");

        internal static Guid KeyframeSpacing => new("c16eb52b-73a1-476f-8d62-839d6a020652");

        internal static Guid Stride => new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");

        internal static Guid RateControl => new("1c0608e9-370c-4710-8a58-cb6181c42423");

        internal static Guid MeanBitRate => new("f7222374-2144-4815-b550-a37f8e12ee52");

        internal static Guid PeakBitRate => new("9651eae4-39b9-4ebf-85ef-d7f444ec7465");

        internal static Guid PicturesInAGroup => new("95f31b26-95a4-41aa-9303-246a7fc6eef1");

        internal static Guid PicturesShownBeforeTheyAreRead => new("8d390aac-dc5c-4200-b57f-814d04babab2");

        internal static Guid NothingHeldBack => new("9c27891a-ed7a-40e1-88e8-b22727a024ee");

        internal static Guid WriterWithTransforms => new("588d72ab-5bc1-496a-8714-b70617141b25");

        internal static Guid HardwareAddress => new("2fb866ac-b078-4942-ab6c-003d05cda674");

        internal static Guid FriendlyName => new("314ffbae-5b41-4c95-9c19-4e7d586face3");
    }

    private static class WriterSlot
    {
        internal const int AddStream = 3;
        internal const int SetInput = 4;
        internal const int BeginWriting = 5;
        internal const int WriteSample = 6;
        internal const int Finish = 11;
        internal const int Statistics = 13;
        internal const int Transform = 14;
    }

    private static class BufferSlot
    {
        internal const int Lock = 3;
        internal const int Unlock = 4;
        internal const int SetLength = 6;
    }

    private static class SampleSlot
    {
        internal const int SetTime = 36;
        internal const int SetDuration = 38;
        internal const int AddBuffer = 42;
    }

    private static class AttributeSlot
    {
        internal const int Text = 13;
    }

    private static class TransformSlot
    {
        internal const int Attributes = 8;
    }

    [StructLayout(LayoutKind.Explicit, Size = 112)]
    private struct WriterStatistics
    {
        [FieldOffset(0)]
        internal uint Size;

        [FieldOffset(64)]
        internal ulong SamplesProcessed;

        [FieldOffset(88)]
        internal ulong BytesProcessed;
    }
}
