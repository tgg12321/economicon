// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ replay --json</c> prints of a recording it played up to a content reload and then stopped
/// at: a playback that did not pass, the tick the swap applied at, the content the recording was made over
/// and the content the reload put in use, and the line a person reads. It opens with <c>pass</c>, as
/// <see cref="ReplaySummary"/> and <see cref="ReplayRefusal"/> do, so a tool reads whether a playback held
/// from the same field whichever answer it got. It names no path: two hosts handed the same replay print the
/// same line.
/// </summary>
internal sealed record ReplayReloadRefusal(
    bool Pass,
    long Tick,
    string ContentBefore,
    string ContentAfter,
    string Message)
{
    /// <summary>The reload a playback stopped at, as a tool reads it.</summary>
    public static ReplayReloadRefusal Of(ReplayStoppedAtAReloadException stopped)
    {
        ArgumentNullException.ThrowIfNull(stopped);
        return new(Pass: false, stopped.Tick, stopped.ContentBefore, stopped.ContentAfter, stopped.Message);
    }
}
