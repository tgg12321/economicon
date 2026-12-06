// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core.Tests;

/// <summary>Log methods written by the logging package's source generator, as a mod would declare them.</summary>
internal static partial class LogMessages
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Market cleared")]
    public static partial void MarketCleared(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Considered every offer")]
    public static partial void OffersConsidered(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Built {Count} widgets for {Owner}")]
    public static partial void WidgetsBuilt(ILogger logger, long count, string owner);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Note: {Text}")]
    public static partial void Note(ILogger logger, string text);

    [LoggerMessage(Level = LogLevel.Error, Message = "Trade failed")]
    public static partial void TradeFailed(ILogger logger, Exception exception);
}
