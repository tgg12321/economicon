// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// How many of the newest readings a chart keeps, which is the length of the history every one of its series
/// holds. A record of its own so the field holding it can be left out: a def file has no optional number,
/// only an optional record (<see cref="PixelsDef"/>), and only the kinds that keep a history read this one.
/// </summary>
public sealed record PointsDef
{
    /// <summary>How many readings the history holds; appending past it drops the oldest.</summary>
    public required long Points { get; init; }
}
