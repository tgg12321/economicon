// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Economicon.Core.Tests;

/// <summary>
/// Log methods the build writes from their declarations (the engine's own generator), as a mod declares them:
/// one with values, one without, and one taking a value of every type a log line can hold.
/// </summary>
internal static partial class TypedLogMessages
{
    [LogMessage(LogLevel.Information, "Market cleared")]
    internal static partial void MarketCleared(JsonLinesLogger logger);

    [LogMessage(LogLevel.Information, "Built {Count} widgets for {Owner}")]
    internal static partial void WidgetsBuilt(JsonLinesLogger logger, long count, string owner);

    [LogMessage(LogLevel.Debug, "Considered every offer")]
    internal static partial void OffersConsidered(JsonLinesLogger logger);

    // Every type the typed call takes: a long, the smaller signed and unsigned integers that convert to one,
    // a char (which a line holds as its code point, exactly as the typed call does) and a string.
    [LogMessage(
        LogLevel.Information,
        "{Count} {Small} {Unsigned} {Short} {Byte} {Letter} {Owner} {Missing}")]
    internal static partial void EveryValue(
        JsonLinesLogger logger,
        long count,
        int small,
        uint unsigned,
        short tally,
        byte flag,
        char letter,
        string owner,
        string? missing);
}
