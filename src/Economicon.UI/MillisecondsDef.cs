// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One length of time a style sets, in milliseconds. A record of its own for the reason
/// <see cref="PixelsDef"/> is: a def file has no optional number, only an optional record, and a time a style
/// does not set has to read as unset so the theme it is built on still decides it.
/// </summary>
public sealed record MillisecondsDef
{
    /// <summary>The time in milliseconds of the clock a frame's pointer is timed by.</summary>
    public required long Milliseconds { get; init; }
}
