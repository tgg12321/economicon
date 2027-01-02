// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Render;

namespace Mercator.Host;

/// <summary>A run of frames for <see cref="GameHost.RecordFrames"/> to draw and record.</summary>
public sealed record FramesToRecord
{
    /// <summary>Where the .mp4 goes. Without a video encoder a folder of the same name is made instead.</summary>
    public required string Path { get; init; }

    /// <summary>How many frames.</summary>
    public required long Frames { get; init; }

    /// <summary>The colour behind everything drawn.</summary>
    public Rgba Clear { get; init; } = new(0, 0, 0, 255);

    /// <summary>How the video is made.</summary>
    public RecordingSettings Settings { get; init; } = new();

    /// <summary>
    /// Runs before each frame with its number and time: the place to move a camera, queue orders or inject input.
    /// </summary>
    public Action<long, TimeSpan>? BeforeFrame { get; init; }

    /// <summary>
    /// Names what the game itself is still making for the frame just drawn, or null. The frame is drawn again until
    /// it is null, so a view may draw one frame more than once.
    /// </summary>
    public Func<string?>? StillWaitingFor { get; init; }

    /// <summary>Told after each frame how far the recording is.</summary>
    public Action<RecordingStatus>? Progress { get; init; }
}
