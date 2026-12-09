// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core;

/// <summary>
/// Declares a log method the build writes: a <c>static partial void</c> method whose first parameter is a
/// <see cref="JsonLinesLogger"/> and whose remaining parameters are the values of <see cref="Template"/>'s
/// <c>{Name}</c> holes. The generated body is one <see cref="JsonLinesLogger.Write"/> call, so the line costs
/// no allocation even on a tick path, and a value of a type a line cannot hold fails the build.
/// </summary>
/// <example>
/// <code>
/// [LogMessage(LogLevel.Information, "Built {Count} widgets for {Owner}")]
/// internal static partial void WidgetsBuilt(JsonLinesLogger logger, long count, string owner);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method)]
public sealed class LogMessageAttribute(LogLevel level, string template) : Attribute
{
    /// <summary>The level every line this method writes carries. <see cref="LogLevel.None"/> writes nothing, so it is refused.</summary>
    public LogLevel Level { get; } = level;

    /// <summary>The message, as text with <c>{Name}</c> holes: one hole per value parameter, in order.</summary>
    public string Template { get; } = template;
}
