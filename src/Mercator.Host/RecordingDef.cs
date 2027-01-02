// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

/// <summary>Pack fields of <see cref="RecordingSettings"/>.</summary>
public sealed class RecordingDef
{
    /// <inheritdoc cref="RecordingSettings.Width"/>
    public required long Width { get; init; }

    /// <inheritdoc cref="RecordingSettings.Height"/>
    public required long Height { get; init; }

    /// <inheritdoc cref="RecordingSettings.PicturesPerSecond"/>
    public required long PicturesPerSecond { get; init; }

    /// <inheritdoc cref="RecordingSettings.Quality"/>
    public required long Quality { get; init; }

    /// <inheritdoc cref="RecordingSettings.LargestFileMegabytes"/>
    public required long LargestFileMegabytes { get; init; }

    /// <inheritdoc cref="RecordingSettings.Encoder"/>
    public required string Encoder { get; init; }

    /// <inheritdoc cref="RecordingSettings.FramesHeldAtOnce"/>
    public required long FramesHeldAtOnce { get; init; }

    /// <inheritdoc cref="RecordingSettings.KeyframeSeconds"/>
    public required long KeyframeSeconds { get; init; }

    /// <inheritdoc cref="RecordingSettings.LongestWaitSeconds"/>
    public required long LongestWaitSeconds { get; init; }

    internal RecordingSettings Settings => new()
    {
        Width = Whole(Width),
        Height = Whole(Height),
        PicturesPerSecond = Whole(PicturesPerSecond),
        Quality = Whole(Quality),
        LargestFileMegabytes = Whole(LargestFileMegabytes),
        Encoder = EncoderNamed(Encoder),
        FramesHeldAtOnce = Whole(FramesHeldAtOnce),
        KeyframeSeconds = Whole(KeyframeSeconds),
        LongestWaitSeconds = Whole(LongestWaitSeconds),
    };

    private static int Whole(long value) => (int)Math.Clamp(value, int.MinValue, int.MaxValue);

    /// <summary>A name that is none of them becomes a value that is none of them, which the settings refuse.</summary>
    private static RecordingEncoder EncoderNamed(string name)
    {
        foreach (var encoder in Enum.GetValues<RecordingEncoder>())
        {
            if (string.Equals(encoder.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                return encoder;
            }
        }

        return (RecordingEncoder)(-1);
    }
}
