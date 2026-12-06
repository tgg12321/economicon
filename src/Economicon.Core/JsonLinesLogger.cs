// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core;

/// <summary>A logger of one category of a <see cref="JsonLinesLog"/>, made by <see cref="JsonLinesLog.CreateLogger"/>.</summary>
public sealed class JsonLinesLogger : ILogger
{
    private readonly JsonLinesLog _log;
    private readonly string _category;

    internal JsonLinesLogger(JsonLinesLog log, string category)
    {
        _log = log;
        _category = category;
    }

    /// <summary>Does nothing: a line's context is its log's world, tick and system, not a scope.</summary>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => _log.IsEnabled(logLevel);

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        if (IsEnabled(logLevel))
        {
            _log.WriteLine(logLevel, _category, formatter(state, exception), exception);
        }
    }

    /// <summary>
    /// Writes a line whose message is <paramref name="template"/> with each <c>{Name}</c> hole replaced by the
    /// next of <paramref name="values"/>, without allocating. For messages with values on a tick path: a log
    /// method the logging package generates allocates its message there.
    /// </summary>
    public void Write(LogLevel level, string template, params ReadOnlySpan<LogValue> values)
    {
        ArgumentNullException.ThrowIfNull(template);

        if (IsEnabled(level))
        {
            _log.WriteLine(level, _category, template, values);
        }
    }
}
