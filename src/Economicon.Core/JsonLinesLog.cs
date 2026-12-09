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

    /// <summary>
    /// The entity the lines written from now on carry. The default ID, which no allocator hands out, is the
    /// "no entity" of a line about the world rather than about one thing in it. Set through
    /// <see cref="ForEntity"/> rather than by hand, so what is set is always taken back.
    /// </summary>
    public EntityId Entity { get; set; }

    /// <summary>
    /// The scope in which the lines written carry <paramref name="entity"/>:
    /// <c>using var _ = log.ForEntity(cart);</c>. A system reaches it through its context.
    /// </summary>
    public LoggedEntity ForEntity(EntityId entity) => new(this, entity);

    /// <summary>A logger whose lines carry <paramref name="category"/>.</summary>
    public JsonLinesLogger CreateLogger(string category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return new JsonLinesLogger(this, category);
    }

    /// <summary>Writes the lines still in the buffer to the stream.</summary>
    public void Flush() => _lines.Flush();

    internal bool IsEnabled(LogLevel level) => level >= _minimumLevel && level != LogLevel.None;

    internal void WriteLine(LogLevel level, string category, string message, Exception? exception)
    {
        BeginLine(level, category);
        _lines.WriteText(message);
        if (exception is not null)
        {
            _lines.WriteRaw("\",\"exception\":\""u8);
            _lines.WriteText(exception.ToString());
        }

        EndLine();
    }

    internal void WriteLine(LogLevel level, string category, string template, ReadOnlySpan<LogValue> values)
    {
        // Checked before the first byte, so a refused call leaves no half line behind.
        var holes = LogTemplate.CountHoles(template);
        if (holes != values.Length)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Log template '{template}' has {holes} holes and was given {values.Length} values."),
                nameof(values));
        }

        BeginLine(level, category);
        var rest = template.AsSpan();
        foreach (var value in values)
        {
            _lines.WriteText(rest[..rest.IndexOf('{')]);
            value.WriteTo(_lines);
            rest = rest[(rest.IndexOf('}') + 1)..];
        }

        _lines.WriteText(rest);
        EndLine();
    }

    private void BeginLine(LogLevel level, string category)
    {
        _lines.WriteRaw("{\"world\":"u8);
        _lines.WriteNumber(_world);
        _lines.WriteRaw(",\"tick\":"u8);
        _lines.WriteNumber(Tick);
        _lines.WriteRaw(",\"system\":\""u8);
        _lines.WriteText(System);

        // The one place the entity reaches a line (work/m1-entities/progress.md, T8): the ID's own two
        // numbers, never a text a caller formatted, and nothing at all for the default ID.
        _lines.WriteRaw("\",\"entity\":\""u8);
        if (Entity != default)
        {
            Entity.WriteTo(_lines);
        }

        _lines.WriteRaw("\",\"level\":\""u8);
        _lines.WriteRaw(LevelText(level));
        _lines.WriteRaw("\",\"category\":\""u8);
        _lines.WriteText(category);
        _lines.WriteRaw("\",\"message\":\""u8);
    }

    private void EndLine() => _lines.WriteRaw("\"}\n"u8);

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
