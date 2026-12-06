// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core;

/// <summary>
/// Writes log lines as JSON Lines to the host's stream: one JSON object and a line feed per line, each
/// carrying the log's world and the tick and system set at that moment, never a time. The stream is written
/// when the buffer is full and on <see cref="Flush"/>. One log is written by one thread.
/// </summary>
public sealed class JsonLinesLog
{
    private readonly LineBuffer _lines;
    private readonly long _world;
    private readonly LogLevel _minimumLevel;

    public JsonLinesLog(Stream output, long world, LogLevel minimumLevel)
    {
        ArgumentNullException.ThrowIfNull(output);

        _lines = new LineBuffer(output);
        _world = world;
        _minimumLevel = minimumLevel;
    }

    /// <summary>The tick the lines written from now on carry.</summary>
    public long Tick { get; set; }

    /// <summary>The system the lines written from now on carry.</summary>
    public string System { get; set; } = "";

    /// <summary>A logger whose lines carry <paramref name="category"/>.</summary>
    public JsonLinesLogger CreateLogger(string category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return new JsonLinesLogger(this, category);
    }

    /// <summary>Writes the lines still in the buffer to the stream.</summary>
    public void Flush() => _lines.Flush();

    internal bool IsEnabled(LogLevel level) => level >= _minimumLevel && level != LogLevel.None;

    internal void WriteLine(LogLevel level, string category, string message)
    {
        _lines.WriteRaw("{\"world\":"u8);
        _lines.WriteNumber(_world);
        _lines.WriteRaw(",\"tick\":"u8);
        _lines.WriteNumber(Tick);
        _lines.WriteRaw(",\"system\":\""u8);
        _lines.WriteText(System);
        _lines.WriteRaw("\",\"level\":\""u8);
        _lines.WriteRaw(LevelText(level));
        _lines.WriteRaw("\",\"category\":\""u8);
        _lines.WriteText(category);
        _lines.WriteRaw("\",\"message\":\""u8);
        _lines.WriteText(message);
        _lines.WriteRaw("\"}\n"u8);
    }

    private static ReadOnlySpan<byte> LevelText(LogLevel level) => level switch
    {
        LogLevel.Trace => "trace"u8,
        LogLevel.Debug => "debug"u8,
        LogLevel.Information => "info"u8,
        LogLevel.Warning => "warn"u8,
        LogLevel.Error => "error"u8,
        LogLevel.Critical => "critical"u8,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Not a level a line can be written at."),
    };
}
