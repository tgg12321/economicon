// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Render;

namespace Economicon.Host;

/// <summary>The last submission, updated in place. Copy values before the next pump.</summary>
public sealed class HostFrameReport
{
    internal HostFrameReport()
    {
    }

    internal FrameReport? Render { get; set; }

    /// <summary>One-based pump count.</summary>
    public long HostFrame { get; internal set; }

    /// <summary>The frame receiving a key or mouse press, null on other frames.</summary>
    public long? PumpedFrame { get; internal set; }

    /// <summary>The frame where a view reported a visible response, null without one.</summary>
    public long? ResponseFrame { get; internal set; }

    /// <summary>Serialize outside the frame loop. No publication is represented by null.</summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteNumber("hostFrame", HostFrame);
            json.WriteNull("publicationTick");
            WriteFrame(json, "pumpedFrame", PumpedFrame);
            WriteFrame(json, "responseFrame", ResponseFrame);
            json.WritePropertyName("render");
            json.WriteRawValue(Render?.ToJson() ?? "null");
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    private static void WriteFrame(Utf8JsonWriter json, string name, long? frame)
    {
        if (frame.HasValue)
        {
            json.WriteNumber(name, frame.Value);
        }
        else
        {
            json.WriteNull(name);
        }
    }
}
