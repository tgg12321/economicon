// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>How a recording is made. A game that sets none of it gets a video phones and browsers play.</summary>
public sealed record RecordingSettings
{
    /// <summary>The widest and highest video that can be asked for, in pixels.</summary>
    public const int LargestSide = 4096;

    /// <summary>The narrowest and lowest video that can be asked for, in pixels.</summary>
    public const int SmallestSide = 64;

    /// <summary>The most pictures a second a video can have.</summary>
    public const int MostPicturesPerSecond = 120;

    /// <summary>The bytes in the megabyte <see cref="LargestFileMegabytes"/> counts in.</summary>
    public const int BytesPerMegabyte = 1_000_000;

    /// <summary>The video's width in pixels, 64 to 4096; 0 takes the width of the picture the game draws.</summary>
    public int Width { get; init; }

    /// <summary>The video's height in pixels, 64 to 4096; 0 takes the height of the picture the game draws.</summary>
    public int Height { get; init; }

    /// <summary>Pictures a second, 1 to 120.</summary>
    public int PicturesPerSecond { get; init; } = 30;

    /// <summary>How good it looks for its size, 1 to 100. Each 25 more doubles the size.</summary>
    public int Quality { get; init; } = 75;

    /// <summary>The largest video file in megabytes of a million bytes, 1 to 100,000; 0 for no limit.</summary>
    public int LargestFileMegabytes { get; init; }

    /// <summary>What makes the file.</summary>
    public RecordingEncoder Encoder { get; init; }

    /// <summary>The ffmpeg to use, as a path or a name to look for on PATH; null looks for "ffmpeg".</summary>
    public string? FfmpegProgram { get; init; }

    /// <summary>Pictures on their way from the graphics card at once, 2 to 16. Each holds a whole picture.</summary>
    public int FramesHeldAtOnce { get; init; } = 6;

    /// <summary>Seconds between the pictures a player can jump to, 1 to 10.</summary>
    public int KeyframeSeconds { get; init; } = 2;

    /// <summary>
    /// Seconds <see cref="GameHost.RecordFrames"/> waits, 1 to 3600, for one frame to be whole before it gives up.
    /// </summary>
    public int LongestWaitSeconds { get; init; } = 30;

    /// <summary>The first field out of its range and what is wrong with it, or null where all is well.</summary>
    public (string Field, string Message)? Fault
    {
        get
        {
            if (Width != 0 && Outside(Width, SmallestSide, LargestSide, "pixels, or 0") is { } width)
            {
                return ("width", width);
            }

            if (Height != 0 && Outside(Height, SmallestSide, LargestSide, "pixels, or 0") is { } height)
            {
                return ("height", height);
            }

            if (Outside(PicturesPerSecond, 1, MostPicturesPerSecond, "pictures a second") is { } rate)
            {
                return ("picturesPerSecond", rate);
            }

            if (Outside(Quality, 1, 100, "of 100") is { } quality)
            {
                return ("quality", quality);
            }

            if (Outside(LargestFileMegabytes, 0, 100_000, "megabytes, where 0 is no limit") is { } size)
            {
                return ("largestFileMegabytes", size);
            }

            return FaultInHowItIsMade;
        }
    }

    private (string Field, string Message)? FaultInHowItIsMade
    {
        get
        {
            if (!Enum.IsDefined(Encoder))
            {
                return ("encoder", $"expected one of {string.Join(", ", Enum.GetNames<RecordingEncoder>())}.");
            }

            if (Outside(FramesHeldAtOnce, 2, 16, "pictures") is { } held)
            {
                return ("framesHeldAtOnce", held);
            }

            if (Outside(KeyframeSeconds, 1, 10, "seconds") is { } keyframes)
            {
                return ("keyframeSeconds", keyframes);
            }

            return Outside(LongestWaitSeconds, 1, 3600, "seconds") is { } wait ? ("longestWaitSeconds", wait) : null;
        }
    }

    private static string? Outside(int value, int least, int most, string unit) =>
        value >= least && value <= most ? null : $"expected {least} to {most} {unit}, and it is {value}.";

    internal static void ThrowIfOutOfRange(RecordingSettings settings)
    {
        if (settings.Fault is var (field, message))
        {
            throw new ArgumentException($"Recording setting {field}: {message}", nameof(settings));
        }
    }
}
