// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace Mercator.Host;

/// <summary>Where a recording stands.</summary>
public readonly record struct RecordingStatus
{
    /// <summary>How far it has come.</summary>
    public RecordingState State { get; init; }

    /// <summary>The file, or the folder of pictures, the recording ends up at.</summary>
    public string Path { get; init; }

    /// <summary>What is writing it, in the encoder's own words, or null while that is being found out.</summary>
    public string? Encoder { get; init; }

    /// <summary>What a player should be told: why it failed, ended early or fell back to another encoder.</summary>
    public string? Message { get; init; }

    /// <summary>The width of the video in pixels.</summary>
    public int Width { get; init; }

    /// <summary>The height of the video in pixels.</summary>
    public int Height { get; init; }

    /// <summary>How many pictures a second the video plays at.</summary>
    public int PicturesPerSecond { get; init; }

    /// <summary>How many pictures have been handed to the encoder.</summary>
    public long FramesWritten { get; init; }

    /// <summary>How many pictures were due while the encoder was still busy, and so were left out.</summary>
    public long FramesDropped { get; init; }

    /// <summary>How many pictures were asked for, or 0 for a recording that lasts until it is stopped.</summary>
    public long FramesAskedFor { get; init; }

    /// <summary>How many bytes of video have been written so far; the file's own size once it is finished.</summary>
    public long Bytes { get; init; }

    /// <summary>How long the video plays so far.</summary>
    public TimeSpan Length { get; init; }

    /// <summary>Whether nothing more will happen to it.</summary>
    public bool IsOver => State is RecordingState.Finished or RecordingState.Cancelled or RecordingState.Failed;

    /// <summary>The status in one plain line.</summary>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"{State}: {Path}, {Width}x{Height}, {FramesWritten} pictures, {Length.TotalSeconds:0.00} s, {Bytes} bytes, {FramesDropped} left out, by {Encoder ?? "no encoder"}{(Message is null ? string.Empty : $". {Message}")}");

    internal void WriteTo(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        json.WriteString("state", State.ToString());
        json.WriteString("path", Path);
        json.WriteString("encoder", Encoder);
        json.WriteString("message", Message);
        json.WriteNumber("width", Width);
        json.WriteNumber("height", Height);
        json.WriteNumber("picturesPerSecond", PicturesPerSecond);
        json.WriteNumber("framesWritten", FramesWritten);
        json.WriteNumber("framesDropped", FramesDropped);
        json.WriteNumber("framesAskedFor", FramesAskedFor);
        json.WriteNumber("bytes", Bytes);
        json.WriteNumber("lengthSeconds", Length.TotalSeconds);
        json.WriteEndObject();
    }
}
