// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.HotReload;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One reload of a run that watches its packs, as the run reports and logs it: the tick it landed on or was
/// settled on, which reload of the run it was, how it ended, the fingerprint of the content it carried and,
/// where the world did not take it, why the content it already had stays in use.
/// </summary>
/// <param name="Tick">The tick the new content came into use on, or the tick the attempt was settled on.</param>
/// <param name="Number">Which reload of this run it was, counted from one, whatever its result.</param>
/// <param name="Result">
/// <c>applied</c>, <c>failed</c>, <c>refused</c> or <c>superseded</c>: what became of the edit.
/// </param>
/// <param name="Fingerprint">
/// The <see cref="ContentFingerprint.Value"/> of the content it carried, or null where the edit never loaded
/// far enough to have one.
/// </param>
/// <param name="Reason">Why the world kept the content it had, or null where it took the new content.</param>
/// <param name="Refusals">What the engine's limits refused the edit for, empty unless it was refused.</param>
/// <param name="Errors">The faults the edited content holds, with their pack, file and line.</param>
internal sealed record RunReload(
    long Tick,
    int Number,
    string Result,
    ulong? Fingerprint,
    string? Reason,
    ImmutableArray<ReloadRefusal> Refusals,
    ImmutableArray<ContentError> Errors)
{
    private const string TheOldContentStays = " The world is still running on the content it had.";

    /// <summary>The content of an attempt the world now runs on, as the world said it came into use.</summary>
    public static RunReload Applied(int number, in AppliedReload applied) => new(
        applied.Tick, number, "applied", applied.Fingerprint, Reason: null, [], []);

    /// <summary>An attempt that never reached the world, with what the host knew when it was settled.</summary>
    public static RunReload Settled(long tick, ReloadAttempt attempt) => new(
        tick,
        attempt.Number,
        TheWordFor(attempt.Result),
        attempt.Candidate?.Fingerprint.Value,
        TheReasonFor(attempt),
        attempt.Refusals,
        attempt.Errors);

    private static string TheWordFor(ReloadAttemptResult result) => result switch
    {
        ReloadAttemptResult.Failed => "failed",
        ReloadAttemptResult.Refused => "refused",
        ReloadAttemptResult.Superseded => "superseded",
        _ => throw new ArgumentOutOfRangeException(
            nameof(result), result, "a prepared reload is staged and applied, not settled."),
    };

    // Each refusal's own message already ends in a sentence, so the refused reason reads as the engine's
    // own words with the host's note of what the world is still running on after them.
    private static string TheReasonFor(ReloadAttempt attempt) => attempt.Result switch
    {
        ReloadAttemptResult.Failed => "The edited content did not load." + TheOldContentStays,
        ReloadAttemptResult.Refused =>
            string.Join(' ', attempt.Refusals.Select(refusal => refusal.Message)) + TheOldContentStays,
        _ => "A newer edit replaced it before it was staged.",
    };
}
