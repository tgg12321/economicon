// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core;

/// <summary>
/// Writes log lines as JSON Lines to the host's stream: one JSON object and a line feed per line, each
/// carrying the log's world and the tick and system of its logger's context at that moment, never a time. The
/// stream is written by a thread of the log's own, when a buffer is full and on <see cref="Flush"/>: a thread
/// that logs does not wait for the stream unless the stream has fallen behind by all the log's buffers hold.
/// A log made with a limit writes that many lines in a tick and no more: the rest are counted, and each tick
/// that dropped any gets one line of the log's own saying how many.
/// </summary>
/// <remarks>
/// Any thread may write a line: a line is written whole while its thread holds the log, so lines from chunks on several
/// threads never run into each other. Their order between threads is whichever thread came first; nothing
/// reads a log back into a result, so that order is not part of one (work/m1-jobs/progress.md, T5).
/// </remarks>
public sealed class JsonLinesLog : IDisposable
{
    // No tick reaches this many lines, so a log made without a limit never drops one.
    private const int NoLimit = int.MaxValue;

    private const string OwnCategory = "economicon.log";

    // Held for one whole line, and for handing the buffer over. Entered through Monitor and not as a
    // System.Threading.Lock: a thread's first wait on a Lock allocates (432 bytes, then 152 for each further
    // thread), which would land on a worker in the middle of a tick; a wait on a monitor allocates nothing,
    // and a line costs 4 ns either way while nobody else is writing (work/m1-jobs/progress.md, T5).
    private readonly object _gate = new();
    private readonly LogStreamWriter _writer;
    private readonly LineBuffer _lines;
    private readonly RecentLines? _recent;
    private bool _disposed;

    // The context of the thread the log belongs to: what Tick and System set, and what a logger made without
    // a context of its own carries.
    private readonly LogContext _own = new();
    private readonly long _world;
    private readonly LogLevel _minimumLevel;

    // The lines of the tick in progress, written and dropped. A tick is the log's own Tick: a job's lines
    // carry the tick of its context and count against the tick the log is in, which a world keeps the same.
    private readonly int _linesPerTick;
    private int _linesThisTick;
    private long _droppedThisTick;

    /// <summary>A log with no limit on its lines: for a host's own lines, not a tick's.</summary>
    public JsonLinesLog(Stream output, long world, LogLevel minimumLevel)
        : this(output, world, minimumLevel, NoLimit)
    {
    }

    /// <summary>
    /// A log that writes at most <paramref name="linesPerTick"/> lines while <see cref="Tick"/> stays the
    /// same, from every logger and thread together, so a tick's logging costs no more than that many lines
    /// however much a system or a mod has to say. The lines over the limit are dropped and counted.
    /// </summary>
    public JsonLinesLog(Stream output, long world, LogLevel minimumLevel, int linesPerTick)
        : this(output, world, minimumLevel, linesPerTick, recent: null)
    {
    }

    /// <summary>
    /// The same log, also keeping its most recent lines in <paramref name="recent"/>, which a crash report
    /// reads: the lines up to a crash are in memory, where a report reaches them without reading back a file
    /// the log's own writer thread may be in the middle of.
    /// </summary>
    public JsonLinesLog(
        Stream output, long world, LogLevel minimumLevel, int linesPerTick, RecentLines? recent)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(linesPerTick);

        _writer = new LogStreamWriter(output);
        _recent = recent;
        _lines = recent is null ? new LineBuffer(_writer) : new LineBuffer(_writer, recent);
        _world = world;
        _minimumLevel = minimumLevel;
        _linesPerTick = linesPerTick;
    }

    /// <summary>Lines written since the log was made, not counting its own lines about dropped ones.</summary>
    public long LinesWritten { get; private set; }

    /// <summary>Lines dropped since the log was made because their tick was over the limit.</summary>
    public long LinesDropped { get; private set; }

    /// <summary>
    /// The tick carried from now on by the lines of the loggers <see cref="CreateLogger(string)"/> made. Set
    /// and written by the thread the log belongs to; a chunk on another thread writes through a logger with
    /// a context of its job's (<see cref="CreateLogger(string, LogContext)"/>). Moving it on to another tick
    /// starts that tick's count of lines, and writes how many lines the tick before it dropped, if any.
    /// </summary>
    public long Tick
    {
        get => _own.Tick;
        set
        {
            if (value != _own.Tick)
            {
                Monitor.Enter(_gate);
                try
                {
                    CloseTick();
                }
                finally
                {
                    Monitor.Exit(_gate);
                }
            }

            _own.Tick = value;
        }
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
    /// The entity the lines of the same loggers carry from now on. The default ID, which no allocator hands
    /// out, is the "no entity" of a line about the world rather than about one thing in it. Set through
    /// <see cref="ForEntity"/> rather than by hand, so what is set is always taken back. A logger made with a
    /// context of a job's carries no entity: a job's context is shared by chunks on several threads, and an
    /// entity one of them set would land on another's lines.
    /// </summary>
    public EntityId Entity
    {
        get => _own.Entity;
        set => _own.Entity = value;
    }

    /// <summary>
    /// The scope in which the lines written carry <paramref name="entity"/>:
    /// <c>using var _ = log.ForEntity(cart);</c>. A system reaches it through its context.
    /// </summary>
    public LoggedEntity ForEntity(EntityId entity) => new(this, entity);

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
        try
        {
            // Under the gate, so no line is half written and none starts after it: the flush takes them all,
            // the last tick's count of dropped lines among them.
            Monitor.Enter(_gate);
            try
            {
                CloseTick();
            }
            finally
            {
                _disposed = true;
                Monitor.Exit(_gate);
            }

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
            if (!AdmitLine())
            {
                return;
            }

            BeginLine(level, category, context.Tick, context.System, context.Entity);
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
                FormattableString.Invariant(
                    $"Log template '{template}' has {holes} holes and was given {values.Length} values."),
                nameof(values));
        }

        Monitor.Enter(_gate);
        try
        {
            if (!AdmitLine())
            {
                return;
            }

            BeginLine(level, category, context.Tick, context.System, context.Entity);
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

    // Called with the gate held, before a line's first byte: whether the tick has room for one more line.
    private bool AdmitLine()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_linesThisTick == _linesPerTick)
        {
            _droppedThisTick++;
            LinesDropped++;
            return false;
        }

        _linesThisTick++;
        LinesWritten++;
        return true;
    }

    // Called with the gate held, when the tick moves on and when the log is closed. The line is the log's
    // own: it carries the tick that dropped the lines and no system, and no level filters it out.
    private void CloseTick()
    {
        if (_droppedThisTick > 0)
        {
            BeginLine(LogLevel.Warning, OwnCategory, _own.Tick, system: "", entity: default);
            _lines.WriteRaw("Lines dropped over the limit of "u8);
            _lines.WriteNumber(_linesPerTick);
            _lines.WriteRaw(" a tick: "u8);
            _lines.WriteNumber(_droppedThisTick);
            EndLine();
        }

        _linesThisTick = 0;
        _droppedThisTick = 0;
    }

    private void BeginLine(LogLevel level, string category, long tick, string system, EntityId entity)
    {
        _lines.WriteRaw("{\"world\":"u8);
        _lines.WriteNumber(_world);
        _lines.WriteRaw(",\"tick\":"u8);
        _lines.WriteNumber(tick);
        _lines.WriteRaw(",\"system\":\""u8);
        _lines.WriteText(system);

        // The one place the entity reaches a line (work/m1-entities/progress.md, T8): the ID's own two
        // numbers, never a text a caller formatted, and nothing at all for the default ID.
        _lines.WriteRaw("\",\"entity\":\""u8);
        if (entity != default)
        {
            entity.WriteTo(_lines);
        }

        _lines.WriteRaw("\",\"level\":\""u8);
        _lines.WriteRaw(LevelText(level));
        _lines.WriteRaw("\",\"category\":\""u8);
        _lines.WriteText(category);
        _lines.WriteRaw("\",\"message\":\""u8);
    }

    private void EndLine()
    {
        _lines.WriteRaw("\"}\n"u8);

        // After the line's last byte and under the gate, so the ring keeps whole lines and never a piece of
        // one, whichever thread wrote it.
        _recent?.LineEnded();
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
