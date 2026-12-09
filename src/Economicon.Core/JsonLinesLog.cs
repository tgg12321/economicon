// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core;

/// <summary>
/// Writes log lines as JSON Lines to the host's stream: one JSON object and a line feed per line, each
/// carrying the log's world and the tick and system of its logger's context at that moment, never a time. The
/// stream is written by a thread of the log's own, when a buffer is full and on <see cref="Flush"/>: a thread
/// that logs does not wait for the stream unless the stream has fallen behind by all the log's buffers hold.
/// </summary>
/// <remarks>
/// Any thread may write a line: a line is written whole while its thread holds the log, so lines from chunks on several
/// threads never run into each other. Their order between threads is whichever thread came first; nothing
/// reads a log back into a result, so that order is not part of one (work/m1-jobs/progress.md, T5).
/// </remarks>
public sealed class JsonLinesLog : IDisposable
{
    // Held for one whole line, and for handing the buffer over. Entered through Monitor and not as a
    // System.Threading.Lock: a thread's first wait on a Lock allocates (432 bytes, then 152 for each further
    // thread), which would land on a worker in the middle of a tick; a wait on a monitor allocates nothing,
    // and a line costs 4 ns either way while nobody else is writing (work/m1-jobs/progress.md, T5).
    private readonly object _gate = new();
    private readonly LogStreamWriter _writer;
    private readonly LineBuffer _lines;
    private bool _disposed;

    // The context of the thread the log belongs to: what Tick and System set, and what a logger made without
    // a context of its own carries.
    private readonly LogContext _own = new();
    private readonly long _world;
    private readonly LogLevel _minimumLevel;

    public JsonLinesLog(Stream output, long world, LogLevel minimumLevel)
    {
        ArgumentNullException.ThrowIfNull(output);

        _writer = new LogStreamWriter(output);
        _lines = new LineBuffer(_writer);
        _world = world;
        _minimumLevel = minimumLevel;
    }

    /// <summary>
    /// The tick carried from now on by the lines of the loggers <see cref="CreateLogger(string)"/> made. Set
    /// and written by the thread the log belongs to; a chunk on another thread writes through a logger with
    /// a context of its job's (<see cref="CreateLogger(string, LogContext)"/>).
    /// </summary>
    public long Tick
    {
        get => _own.Tick;
        set => _own.Tick = value;
    }

    /// <summary>The system carried from now on by the lines of the same loggers.</summary>
    public string System
    {
        get => _own.System;
        set => _own.System = value;
    }

    /// <summary>A logger whose lines carry <paramref name="category"/> and the log's own tick and system.</summary>
    public JsonLinesLogger CreateLogger(string category) => CreateLogger(category, _own);

    /// <summary>
    /// A logger whose lines carry <paramref name="category"/> and the tick and system of
    /// <paramref name="context"/>, whichever thread writes them: what a job hands its chunks, so that a line
    /// from a worker carries its job's context and not one another thread set.
    /// </summary>
    public JsonLinesLogger CreateLogger(string category, LogContext context)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(context);

        return new JsonLinesLogger(this, category, context);
    }

    /// <summary>Returns once every line written before the call is in the stream.</summary>
    public void Flush()
    {
        Monitor.Enter(_gate);
        try
        {
            _lines.HandOver();
        }
        finally
        {
            Monitor.Exit(_gate);
        }

        // Outside the gate: other threads go on writing lines while this one waits for the stream.
        _writer.WaitUntilWritten();
    }

    /// <summary>Writes every line to the stream and ends the thread that writes it. The stream stays the host's.</summary>
    public void Dispose()
    {
        // Under the gate, so no line is half written and none starts after it: the flush takes them all.
        Monitor.Enter(_gate);
        _disposed = true;
        Monitor.Exit(_gate);

        try
        {
            Flush();
        }
        finally
        {
            _writer.Dispose();
        }
    }

    internal bool IsEnabled(LogLevel level) => level >= _minimumLevel && level != LogLevel.None;

    internal void WriteLine(
        LogLevel level, string category, LogContext context, string message, Exception? exception)
    {
        // Made into text before the lock is taken: it is the one step of a line that can take long.
        var exceptionText = exception?.ToString();
        Monitor.Enter(_gate);
        try
        {
            BeginLine(level, category, context);
            _lines.WriteText(message);
            if (exceptionText is not null)
            {
                _lines.WriteRaw("\",\"exception\":\""u8);
                _lines.WriteText(exceptionText);
            }

            EndLine();
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    internal void WriteLine(
        LogLevel level, string category, LogContext context, string template, ReadOnlySpan<LogValue> values)
    {
        // Checked before the first byte, so a refused call leaves no half line behind.
        var holes = LogTemplate.CountHoles(template);
        if (holes != values.Length)
        {
            throw new ArgumentException(
                $"Log template '{template}' has {holes} holes and was given {values.Length} values.", nameof(values));
        }

        Monitor.Enter(_gate);
        try
        {
            BeginLine(level, category, context);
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
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    private void BeginLine(LogLevel level, string category, LogContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _lines.WriteRaw("{\"world\":"u8);
        _lines.WriteNumber(_world);
        _lines.WriteRaw(",\"tick\":"u8);
        _lines.WriteNumber(context.Tick);
        _lines.WriteRaw(",\"system\":\""u8);
        _lines.WriteText(context.System);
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
