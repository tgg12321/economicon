// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ replay --json</c> prints of a replay it refuses: a playback that did not pass, what differs
/// between the replay and this playback, both values, the whole fingerprint each side's content comes to,
/// and the line a person reads. It opens with
/// <c>pass</c>, as <see cref="ReplaySummary"/> does, so a tool reads whether a playback held from the same
/// field whichever answer it got. It names no path: two hosts handed the same replay print the same line.
/// </summary>
internal sealed record ReplayRefusal(
    bool Pass,
    string What,
    string Recorded,
    string Here,
    string? RecordedContent,
    string? ContentHere,
    string Message)
{
    /// <summary>The refusal a playback threw, as a tool reads it.</summary>
    public static ReplayRefusal Of(ReplayRecordedElsewhereException refused)
    {
        ArgumentNullException.ThrowIfNull(refused);
        return new(
            Pass: false,
            refused.What,
            refused.Recorded,
            refused.Here,
            refused.RecordedContent,
            refused.ContentHere,
            refused.Message);
    }
}
