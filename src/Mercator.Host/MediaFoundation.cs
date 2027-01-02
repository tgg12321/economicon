// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Mercator.Host;

/// <summary>The few calls of Windows' Media Foundation a recording is written and read back with.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class MediaFoundation
{
    private const uint Version = 0x0002_0070;
    private const uint WithoutSockets = 1;
    private const int Win32Facility = 0x0007_0000;
    private const int FacilityBits = 0x07FF_0000;

    private const int SetUInt32Slot = 21;
    private const int SetUInt64Slot = 22;
    private const int SetGuidSlot = 24;

    internal static Guid MajorType => new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");

    internal static Guid Subtype => new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");

    internal static Guid Video => new("73646976-0000-0010-8000-00aa00389b71");

    internal static Guid H264 => FourLetters("H264");

    internal static Guid Nv12 => FourLetters("NV12");

    internal static Guid FrameSize => new("1652c33d-d6b2-4012-b834-72030849a37d");

    internal static Guid FrameRate => new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");

    private static Guid PixelShape => new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");

    private static Guid Interlacing => new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");

    private static Guid ColourMatrix => new("3e23d450-2c75-4d25-a00e-b91670d12327");

    private static Guid ColourPrimaries => new("dbfbe4d7-0740-4ee0-8192-850ab0e21935");

    private static Guid ColourCurve => new("5fb0fce9-be5c-4935-a811-ec838f8eed93");

    private static Guid BrightnessRange => new("c21b8ee5-b956-4071-8daf-325edf5cab11");

    internal static void Start()
    {
        Check(CoIncrementMTAUsage(out _), "join the system's shared objects");
        Check(MFStartup(Version, WithoutSockets), "start Windows' video support");
    }

    internal static void Stop() => _ = MFShutdown();

    /// <summary>A picture format with everything that must read the same on both sides of an encoder.</summary>
    internal static nint NewVideoType(Guid subtype, int width, int height, int rate)
    {
        Check(MFCreateMediaType(out var type), "describe a video");
        Set(type, MajorType, Video);
        Set(type, Subtype, subtype);
        Set(type, FrameSize, Pair(width, height));
        Set(type, FrameRate, Pair(rate, 1));
        Set(type, PixelShape, Pair(1, 1));
        const uint Progressive = 2;
        const uint Bt709Matrix = 1;
        const uint Bt709Primaries = 2;
        const uint Bt709Curve = 5;
        const uint From16To235 = 2;
        Set(type, Interlacing, Progressive);
        Set(type, ColourMatrix, Bt709Matrix);
        Set(type, ColourPrimaries, Bt709Primaries);
        Set(type, ColourCurve, Bt709Curve);
        Set(type, BrightnessRange, From16To235);
        return type;
    }

    internal static ulong Pair(int first, int second) => ((ulong)(uint)first << 32) | (uint)second;

    internal static void Set(nint attributes, Guid key, uint value) => Check(
        ((delegate* unmanaged<nint, Guid*, uint, int>)Slot(attributes, SetUInt32Slot))(attributes, &key, value),
        "set a video's number");

    internal static void Set(nint attributes, Guid key, ulong value) => Check(
        ((delegate* unmanaged<nint, Guid*, ulong, int>)Slot(attributes, SetUInt64Slot))(attributes, &key, value),
        "set a video's pair of numbers");

    internal static void Set(nint attributes, Guid key, Guid value) => Check(
        ((delegate* unmanaged<nint, Guid*, Guid*, int>)Slot(attributes, SetGuidSlot))(attributes, &key, &value),
        "set a video's kind");

    internal static void* Slot(nint instance, int slot) => (*(void***)instance)[slot];

    internal static void Release(ref nint instance)
    {
        if (instance != 0)
        {
            _ = Marshal.Release(instance);
            instance = 0;
        }
    }

    /// <summary>A failure of the encoder and a full disk reach a recording the same way: as a file not written.</summary>
    internal static void Check(int result, string action)
    {
        if (result >= 0)
        {
            return;
        }

        var reason = (result & FacilityBits) == Win32Facility
            ? new Win32Exception(result & 0xFFFF).Message
            : $"error 0x{result:X8}";
        throw new IOException($"Windows could not {action}: {reason}", result);
    }

    private static Guid FourLetters(string letters) => new(
        letters[0] | (uint)(letters[1] << 8) | (uint)(letters[2] << 16) | ((uint)letters[3] << 24),
        0, 0x10, 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71);

    [LibraryImport("ole32.dll")]
    private static partial int CoIncrementMTAUsage(out nint usage);

    [LibraryImport("mfplat.dll")]
    private static partial int MFStartup(uint version, uint flags);

    [LibraryImport("mfplat.dll")]
    private static partial int MFShutdown();

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateMediaType(out nint type);

    [LibraryImport("mfplat.dll")]
    internal static partial int MFCreateAttributes(out nint attributes, uint size);

    [LibraryImport("mfplat.dll")]
    internal static partial int MFCreateSample(out nint sample);

    [LibraryImport("mfplat.dll")]
    internal static partial int MFCreateMemoryBuffer(uint bytes, out nint buffer);

    [LibraryImport("mfreadwrite.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int MFCreateSinkWriterFromURL(string path, nint stream, nint attributes, out nint writer);
}
